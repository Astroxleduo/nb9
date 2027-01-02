using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;
using UnityEngine.Networking;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展品管理器（T6）：清单驱动地生成展厅里的展品。
    ///
    /// 流程：
    ///   1) GET {baseUrl}/exhibits 拉清单，对比本地缓存 version；网络失败则退回最近一次本地缓存清单；
    ///   2) 逐件确保 /assets/&lt;glb&gt; 已下载到 persistentDataPath/cache/exhibits/v&lt;version&gt;/models/ ，
    ///      已缓存不重复下载；
    ///   3) 用 glTFast 加载并实例化到清单给的 position / rotation / scale，统一按展陈规范摆放：
    ///      小件自动放大到便于观看的展示尺寸、圆形展台（深色台身 + 浅色台面）、前倾铭牌（编号 / 名称 / 年代 · 类型）、
    ///      每件一盏聚光灯（只点亮离观众最近的几盏）、单盒碰撞体供 T7 射线拾取；
    ///   4) 全部装完后生成导视：入口总导览牌 + 每条展线上方的吊牌（ExhibitSignage）；
    ///   5) 都失败（无网、无缓存、无兜底文件）时输出告警并保持空展厅，不影响漫游。
    ///
    /// 缓存目录与回退策略详见 ExhibitCache.cs 与 docs/design/unity-exhibits.md。
    /// </summary>
    public class ExhibitManager : MonoBehaviour
    {
        [Header("后端接口")]
        [Tooltip("后端地址。本机调试用 127.0.0.1；PICO 真机联调改成电脑局域网 IP")]
        public string baseUrl = Nb9Backend.BaseUrl;
        public string exhibitsPath = "/exhibits";
        [Tooltip("拉取清单与下载单个 glb 的超时时间（秒）")]
        public float requestTimeoutSeconds = 30f;
        [Tooltip("拉取展品清单的超时秒数（后端不可达时不长时间等待，失败自动回落本地缓存/内置兜底）")]
        public float manifestTimeoutSeconds = 6f;

        [Header("加载")]
        public bool loadOnStart = true;
        [Tooltip("同一时刻最多并行加载的展品数（下载 + 实例化）")]
        [Range(1, 6)]
        public int maxConcurrentLoads = 2;

        [Header("展陈")]
        public bool createPedestals = true;
        [Tooltip("展台与铭牌作为固定物常驻场景（按展品只创建一次，展品批次卸载时保留，避免展台/铭牌随批次突然消失）")]
        public bool keepPedestalShells = true;
        [Tooltip("展台高度基准（米），实际高度按台型变化；清单里的 position 视为展台底面中心的落地坐标")]
        public float pedestalHeight = 0.85f;
        [Tooltip("按展品自动混搭四种展台造型（圆台 / 方形阶梯台 / 宽矮鼓台 / 高脚细柱台）")]
        public bool varyPedestals = true;
        [Tooltip("按展品自动调整展示尺寸（大件更大、小件更小巧，避免全部同一视觉尺寸）")]
        public bool varyDisplayScale = true;
        [Tooltip("转台默认转速（rpm，每分钟转数；1 rpm ≈ 6°/s）")]
        public float turntableRpm = 0.8f;
        public bool addColliders = true;
        [Tooltip("展示尺寸下限（米，取展品长边）。小件等比放大到便于观看，0 表示完全按清单缩放")]
        public float minDisplayExtent = 0.62f;
        [Tooltip("展示尺寸自动放大的上限倍数，避免把微小件拉得过大")]
        public float maxDisplayBoost = 1.8f;
        [Tooltip("青瓷显釉：对越窑青瓷/青瓷类展品的釉面材质做温和粗糙度校准（仅运行时材质，不改源文件）")]
        public bool tuneCeladonGlaze = true;

        [Header("加载过渡动画")]
        [Tooltip("展品加载完成后是否播放轻柔升起/入场过渡（只动 Model 根节点，不改展台/铭牌/碰撞体）")]
        public bool playLoadAnimation = true;
        [Tooltip("入场过渡时长（秒）；0 表示关闭动画")]
        public float loadAnimationDuration = 0.55f;
        [Tooltip("起始下沉偏移（米），ease-out 升到最终位置")]
        public float loadAnimationRise = 0.08f;
        [Range(0.8f, 1f)]
        [Tooltip("起始缩放倍数，平滑恢复到 1.0")]
        public float loadAnimationStartScale = 0.90f;

        [Header("铭牌")]
        [Tooltip("铭牌宽度（米）；字号自动缩放适配，不超过展台直径")]
        public float plaqueWidth = 0.84f;
        [Range(0f, 70f)]
        [Tooltip("铭牌后仰角度（度），越大越接近斜面讲台")]
        public float plaqueTilt = 36f;

        [Header("聚光")]
        public bool addSpotlights = true;
        [Tooltip("同一时刻最多点亮的展品聚光灯数量（默认 1 盏，另 1 盏相机随动补光，兼顾 Neo3 性能）")]
        [Range(1, 8)]
        public int maxActiveSpotlights = 1;
        public float spotlightIntensity = 2.8f;
        public float spotlightRange = 9f;
        [Range(20f, 80f)]
        public float spotlightAngle = 50f;

        [Header("内置兜底（后端与缓存都不可用时）")]
        [Tooltip("兜底展品放在哪里；默认放在入口外广场")]
        public Vector3 fallbackPosition = new Vector3(-0.65f, 0.20f, -68.0f);
        public float fallbackScale = 1f;

        [Header("分批按需加载（T19）")]
        [Tooltip("是否启用分批按需加载（关闭时保持旧行为：一次性加载全部）")]
        public bool enableBatching = true;
        [Tooltip("每批件数（默认 3；用户反馈一次加载太多会卡，已从 7 下调）")]
        [Range(1, 19)]
        public int batchSize = 3;
        [Tooltip("观众距某批最近展品小于该半径（米）时提前加载该批，避免走到眼前才突然出现；首批在进入时总是加载")]
        public float batchLoadRadius = 15f;
        [Tooltip("观众距某批最近展品大于该半径（米）且不在视野内时才卸载该批（滞回，避免眼前消失）")]
        public float batchUnloadRadius = 26f;
        [Tooltip("同时驻留的主厅批次上限（默认 1 批 ≈ 3 件；视野内/近处批次不会被驱逐，必要时延后加载前方新批）")]
        [Range(1, 6)]
        public int maxLoadedBatches = 1;
        [Tooltip("后端换展预设接口路径（保持既有契约，T19 不改；供后续 UI/切换入口复用）")]
        public string presetsPath = "/exhibitions/presets";
        public string switchPresetPath = "/exhibitions/switch";

        [Header("多展厅按需加载")]
        [Tooltip("是否等待 HallManager 应用当前展厅过滤后再加载（开启后首轮只加载当前展厅的展品）")]
        public bool waitForHallManager = true;

        public const string ExhibitRootName = "_Exhibits";
        public const string ShellRootName = "_ExhibitShells";
        public const string ShellPrefix = "ExhibitShell_";

        /// <summary>当前状态（中文短句），方便调试与后续 UI 显示。</summary>
        public string Status { get; private set; }
        public int CurrentVersion { get; private set; }
        public int TotalCount { get; private set; }
        public int LoadedCount { get; private set; }
        public int FailedCount { get; private set; }
        public bool IsRunning { get; private set; }
        /// <summary>分批总数（未启用分批时为 1）。</summary>
        public int BatchCount { get; private set; }
        /// <summary>当前已加载批次数。</summary>
        public int LoadedBatchCount { get; private set; }
        /// <summary>当前距观众最近的批次索引（从 0 开始；无分批时为 0）。</summary>
        public int VisibleBatchIndex { get; private set; }
        /// <summary>当前已加载批次掩码/摘要，供 HUD 或调试读取（如 "已加载 7/19 · 批次 1/3"）。</summary>
        public string BatchSummary { get; private set; }

        Transform _root;
        Transform _shellRoot;

        // R80：外馆开放数据/教学复原展品原始原点不在几何中心，上展台前把水平包围盒中心对回摆位点，
        // 避免模型偏出展台、铭牌与准星命中框错位（仍沿用原 GLB，不改模型文件）。
        static readonly HashSet<string> OriginCenteredExhibitIds = new HashSet<string>
        {
            "si_gong_F1961.33", "si_fangyi_F1930.54", "lianhe_fanghu", "bronze_jianfou",
            "si_incense_burner_F1947.15", "si_kneeling_winged_monster_F1916.345"
        };
        ExhibitListResponse _manifest;
        int _version;
        string _source = "network";
        readonly List<List<int>> _batches = new List<List<int>>();
        bool[] _batchLoaded;
        bool[] _batchLoading;
        readonly HashSet<string> _loadedIds = new HashSet<string>();
        readonly Dictionary<string, int> _idToBatch = new Dictionary<string, int>();
        float _lastBatchUpdate;
        int _totalBatchLoading;
        readonly List<Light> _spots = new List<Light>();
        float _lastSpotUpdate;
        float[] _spotDistances;
        float _signFloorY = float.NaN;
        // 多展厅：当前只加载 _hallFilter 内的展品（null = 全部）；_restartPending 让正在跑的加载在件与件之间优雅收尾并重启
        HashSet<string> _hallFilter;
        string _hallFilterId;
        bool _restartPending;
        bool _hallFilterApplied;
        // 动态展厅（P1）：按 layout 覆盖坐标/朝向/缩放/台型/故事；静态台持久缓存在 DynamicShells_<hallId>，动态台随展品重建
        Dictionary<string, ExhibitPlacementOverride> _placementOverrides;
        readonly Dictionary<string, Transform> _dynamicShellRoots = new Dictionary<string, Transform>();
        readonly Dictionary<string, string> _dynamicShellSignatures = new Dictionary<string, string>();
        public const string DynamicShellRootPrefix = "DynamicShells_";
        // 动态展台对象池（按 厅 + 展品 + 台型/尺寸 复用隐藏展台，避免每次切厅/重载重建整座展台）
        readonly Dictionary<string, Stack<GameObject>> _dynamicPedestalPool = new Dictionary<string, Stack<GameObject>>();
        readonly Dictionary<string, Transform> _dynamicPedestalPoolRoots = new Dictionary<string, Transform>();
        readonly Dictionary<string, int> _dynamicPedestalPoolCounts = new Dictionary<string, int>();
        readonly Dictionary<GameObject, string> _dynamicPedestalKeys = new Dictionary<GameObject, string>();
        public const string DynamicPedestalPoolRootPrefix = "DynamicPedestalPool_";
        public const int MaxPooledDynamicPedestalsPerHall = 12;
        public int DynamicPedestalPoolHitCount { get; private set; }
        public int DynamicPedestalPoolMissCount { get; private set; }
        public int DynamicPedestalPooledCount
        {
            get
            {
                int total = 0;
                foreach (KeyValuePair<string, int> kv in _dynamicPedestalPoolCounts) total += kv.Value;
                return total;
            }
        }

        /// <summary>当前展厅过滤 id（未启用多展厅过滤时为 null）。</summary>
        public string HallFilterId { get { return _hallFilterId; } }
        public bool HasHallFilter { get { return _hallFilter != null; } }

        public const string ExhibitManagerObjectName = "_ExhibitManager";

        /// <summary>当前场景的展品管理器（供交互器按需刷新缓存，避免每帧全场景查找）。</summary>
        public static ExhibitManager Instance { get; private set; }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (!loadOnStart) return;
            if (IsRunning) return;
            if (waitForHallManager && !_hallFilterApplied)
            {
                StartCoroutine(DeferredStartRoutine());
                return;
            }
            StartLoad();
        }

        // 等 HallManager.Start（同帧稍后）应用展厅过滤；一帧后仍没有展厅过滤（例如没挂 HallManager）再加载全部
        IEnumerator DeferredStartRoutine()
        {
            yield return null;
            if (IsRunning || _restartPending) yield break;
            if (!_hallFilterApplied && loadOnStart) StartLoad();
        }

        /// <summary>
        /// 场景加载后自动创建 _ExhibitManager（不改场景文件）。
        /// 进 SampleScene 的方式无论是编辑器直接 Play 还是真机启动都会触发。
        /// 若场景里已经手工放了 ExhibitManager，则不会重复创建。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "SampleScene") return;
            if (FindObjectOfType<ExhibitManager>() != null) return;
            GameObject go = new GameObject(ExhibitManagerObjectName);
            ExhibitManager manager = go.AddComponent<ExhibitManager>();
            manager.baseUrl = Nb9Backend.BaseUrl;
            manager.loadOnStart = true;
            Nb9Log.V("[Exhibit] 自动创建 " + ExhibitManagerObjectName + "（场景 " + scene.name + "）");
            // 多展厅：与展品管理器一起创建，保证 HallManager.Start 在本帧稍后先给出当前展厅过滤
            if (FindObjectOfType<HallManager>() == null)
            {
                GameObject hallGo = new GameObject(HallManager.HallManagerObjectName);
                HallManager hm = hallGo.AddComponent<HallManager>();
                hm.baseUrl = Nb9Backend.BaseUrl;
                hm.loadOnStart = true;
            }
        }

        /// <summary>开始（或重新开始）一轮加载；正在跑时忽略。</summary>
        public void StartLoad()
        {
            if (IsRunning) return;
            StartCoroutine(LoadRoutine());
        }

        /// <summary>
        /// 多展厅：设置当前展厅的展品白名单并重新加载（只加载该展厅的展品，卸载其他展厅的展品/展台/导视）。
        /// 若当前正在加载，会在当前这件展品结束后收尾重启。ids 为 null 表示取消过滤（加载全部）。
        /// </summary>
        public void SetHallFilter(string hallId, IEnumerable<string> exhibitIds, bool restart)
        {
            _hallFilterId = hallId;
            _hallFilter = exhibitIds != null ? new HashSet<string>(exhibitIds) : null;
            _hallFilterApplied = _hallFilter != null;
            _placementOverrides = null;
            SetActiveDynamicShellRoot(null);
            Nb9Log.V("[Exhibit] 应用展厅过滤 hall=" + (hallId ?? "(all)") + " 展品数=" + (_hallFilter != null ? _hallFilter.Count : -1));
            if (restart) RestartLoad();
        }

        /// <summary>
        /// 动态展厅：同时应用展品白名单与 layout 摆位覆盖（坐标/朝向/缩放/台型/故事）。
        /// 静态台缓存在 DynamicShells_&lt;hallId&gt;，切回同一厅直接复用；动态台随展品实例重建。
        /// </summary>
        public void SetHallFilterWithPlacements(string hallId, IEnumerable<string> exhibitIds,
            Dictionary<string, ExhibitPlacementOverride> placements, bool restart)
        {
            _hallFilterId = hallId;
            _hallFilter = exhibitIds != null ? new HashSet<string>(exhibitIds) : null;
            _hallFilterApplied = _hallFilter != null;
            _placementOverrides = placements;
            if (!string.IsNullOrEmpty(hallId))
            {
                string signature = PlacementSignature(placements);
                Transform existing;
                if (_dynamicShellSignatures.TryGetValue(hallId, out string oldSignature) &&
                    oldSignature != signature && _dynamicShellRoots.TryGetValue(hallId, out existing) && existing != null)
                {
                    Destroy(existing.gameObject);
                    _dynamicShellRoots.Remove(hallId);
                }
                if (_dynamicShellSignatures.TryGetValue(hallId, out oldSignature) && oldSignature != signature)
                {
                    // 布局/台型变化：丢弃该厅空闲的旧尺寸展台，避免旧规格展台占池
                    ClearInactiveDynamicPedestalPool(hallId);
                }
                _dynamicShellSignatures[hallId] = signature;
            }
            SetActiveDynamicShellRoot(placements != null ? hallId : null);
            Nb9Log.V("[Exhibit] 应用动态展厅摆位 hall=" + (hallId ?? "(all)") + " 展品数=" + (_hallFilter != null ? _hallFilter.Count : -1) +
                      " 覆盖=" + (placements != null ? placements.Count : 0));
            if (restart) RestartLoad();
        }

        /// <summary>
        /// 动态展厅仅故事文案变化时：原地更新已加载展品的 ExhibitInfo.description 与当前信息卡，
        /// 不重启加载、不重载模型/展台（阶段 30：后台 AI 重写文案后的实时同步）。
        /// </summary>
        public int UpdateDynamicStoryTexts(HallDto hall)
        {
            if (hall == null || hall.layout == null || _hallFilterId != hall.id) return 0;
            var stories = new Dictionary<string, string>();
            for (int i = 0; i < hall.layout.Count; i++)
            {
                DynamicHallLayoutItemDto it = hall.layout[i];
                if (it == null || string.IsNullOrEmpty(it.exhibit_id) || string.IsNullOrEmpty(it.story)) continue;
                stories[it.exhibit_id] = it.story;
            }
            if (stories.Count == 0) return 0;
            Transform root = _root != null ? _root : transform;
            ExhibitWorldUI worldUI = FindObjectOfType<ExhibitWorldUI>();
            int updated = 0;
            ExhibitInfo[] infos = root.GetComponentsInChildren<ExhibitInfo>(true);
            for (int i = 0; i < infos.Length; i++)
            {
                ExhibitInfo info = infos[i];
                if (info == null || string.IsNullOrEmpty(info.exhibitId)) continue;
                string story;
                if (!stories.TryGetValue(info.exhibitId, out story) || info.description == story) continue;
                info.description = story;
                updated++;
                if (worldUI != null) worldUI.RefreshInfoText(info);
            }
            if (updated > 0) Nb9Log.V("[Exhibit] 动态厅故事文字原地更新 " + updated + " 件（未重载模型）");
            return updated;
        }

        static string PlacementSignature(Dictionary<string, ExhibitPlacementOverride> placements)
        {
            if (placements == null || placements.Count == 0) return string.Empty;
            var ids = new List<string>(placements.Keys);
            ids.Sort(StringComparer.Ordinal);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < ids.Count; i++)
            {
                ExhibitPlacementOverride p = placements[ids[i]];
                if (p == null) continue;
                sb.Append(ids[i]).Append('@')
                  .Append(p.worldPosition.x.ToString("F2")).Append(',')
                  .Append(p.worldPosition.z.ToString("F2")).Append(',')
                  .Append(p.rotationY.ToString("F1")).Append(',')
                  .Append(p.scaleMultiplier.ToString("F2")).Append(',')
                  .Append(p.pedestalMode).Append(',')
                  .Append((int)p.pedestalStyle).Append(',')
                  .Append(p.pedestalRadius.ToString("F2")).Append(',')
                  .Append(p.pedestalHeight.ToString("F2")).Append(',')
                  .Append(p.voiceoverId).Append(';');
            }
            return sb.ToString();
        }

        void SetActiveDynamicShellRoot(string activeHallId)
        {
            foreach (KeyValuePair<string, Transform> kv in _dynamicShellRoots)
            {
                if (kv.Value == null) continue;
                bool on = !string.IsNullOrEmpty(activeHallId) && kv.Key == activeHallId;
                if (kv.Value.gameObject.activeSelf != on) kv.Value.gameObject.SetActive(on);
            }
        }

        /// <summary>取消展厅过滤（恢复加载全部展品）。</summary>
        public void ClearHallFilter(bool restart)
        {
            _hallFilter = null;
            _hallFilterId = null;
            _hallFilterApplied = false;
            _placementOverrides = null;
            SetActiveDynamicShellRoot(null);
            if (restart) RestartLoad();
        }

        /// <summary>重新按当前展厅过滤加载；正在加载时等当前展品结束再重启。</summary>
        public void RestartLoad()
        {
            if (IsRunning)
            {
                _restartPending = true;
                Status = "切换展厅，准备重新加载…";
                return;
            }
            StartLoad();
        }

        // 在加载协程的安全点调用：有待处理的重启则结束本轮并立即按新过滤重新开始
        bool HandleRestart()
        {
            if (!_restartPending) return false;
            _restartPending = false;
            IsRunning = false;
            Status = "按展厅重新加载…";
            StartLoad();
            return true;
        }

        /// <summary>T19：读取后端换展预设列表（GET /exhibitions/presets），返回原始 JSON，不改契约。</summary>
        public IEnumerator FetchPresetsJson(Action<string> onDone)
        {
            string url = (baseUrl ?? string.Empty).TrimEnd('/') + presetsPath;
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = Mathf.Max(3, Mathf.RoundToInt(requestTimeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                    onDone?.Invoke(req.downloadHandler.text);
                else
                {
                    Debug.LogWarning("[Exhibit] 读取换展预设失败：" + req.error + " HTTP " + req.responseCode);
                    onDone?.Invoke(null);
                }
            }
        }

        /// <summary>T19：切换后端换展预设（POST /exhibitions/switch），成功后重新拉取清单并按新批次加载。</summary>
        public IEnumerator SwitchPreset(string presetId, Action<bool> onDone = null)
        {
            if (string.IsNullOrEmpty(presetId)) { onDone?.Invoke(false); yield break; }
            string url = (baseUrl ?? string.Empty).TrimEnd('/') + switchPresetPath;
            byte[] body = System.Text.Encoding.UTF8.GetBytes("{\"preset\":\"" + presetId + "\"}");
            using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(body);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = Mathf.Max(3, Mathf.RoundToInt(requestTimeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    Nb9Log.V("[Exhibit] 换展预设已切换：" + presetId + " 响应=" + req.downloadHandler.text);
                    RestartLoad();
                    onDone?.Invoke(true);
                }
                else
                {
                    Debug.LogWarning("[Exhibit] 切换换展预设失败：" + req.error + " HTTP " + req.responseCode);
                    onDone?.Invoke(false);
                }
            }
        }

        /// <summary>清掉已生成的展品（含导视牌）与本地对象。</summary>
        public void ClearExhibits()
        {
            // 先把正在使用的动态展台回收进对象池，再销毁展品根节点（池根挂在管理器自身，不随 _root 销毁）
            ReclaimAllDynamicPedestals();
            if (_root != null)
            {
                Destroy(_root.gameObject);
                _root = null;
            }
            _shellRoot = null;
            _spots.Clear();
            _signFloorY = float.NaN;
            _manifest = null;
            _batches.Clear();
            _batchLoaded = null;
            _batchLoading = null;
            _loadedIds.Clear();
            _idToBatch.Clear();
            BatchCount = 0; LoadedBatchCount = 0; VisibleBatchIndex = 0; BatchSummary = null;
            // 展品卸载后回收运行时创建的 Mesh / Material / Texture（glTFast 实例化的资源不随 GameObject 自动销毁），
            // 避免反复切厅时显存与内存越用越多。
            Resources.UnloadUnusedAssets();
        }

        /// <summary>
        /// 聚光灯按距离按需点亮：只让离观众最近的 maxActiveSpotlights 盏工作，
        /// 其余保持关闭，减少实时光源数量（对 Neo3 的帧率与发热更友好）。
        /// </summary>
        void Update()
        {
            if (enableBatching && _manifest != null && _batches.Count > 0 && !_restartPending &&
                Time.unscaledTime - _lastBatchUpdate >= 0.35f)
            {
                _lastBatchUpdate = Time.unscaledTime;
                UpdateBatchVisibility();
            }
            int n = _spots.Count;
            if (n == 0) return;
            if (Time.unscaledTime - _lastSpotUpdate < 0.25f) return;
            _lastSpotUpdate = Time.unscaledTime;

            Camera cam = Camera.main;
            if (cam == null)
            {
                for (int i = 0; i < n; i++) if (_spots[i] != null) _spots[i].enabled = false;
                return;
            }
            if (_spotDistances == null || _spotDistances.Length != n) _spotDistances = new float[n];
            Vector3 viewer = cam.transform.position;
            for (int i = 0; i < n; i++)
            {
                Light l = _spots[i];
                _spotDistances[i] = l != null ? (l.transform.position - viewer).sqrMagnitude : float.MaxValue;
            }

            int active = Mathf.Clamp(maxActiveSpotlights, 0, n);
            for (int i = 0; i < n; i++)
            {
                Light l = _spots[i];
                if (l == null) continue;
                bool on = false;
                if (active > 0)
                {
                    // 统计严格比它近的灯数；并列时用索引决定先后，保证结果稳定
                    int closer = 0;
                    for (int j = 0; j < n; j++)
                    {
                        if (j == i || _spots[j] == null) continue;
                        if (_spotDistances[j] < _spotDistances[i] ||
                            (_spotDistances[j] == _spotDistances[i] && j < i)) closer++;
                    }
                    on = closer < active;
                }
                if (l.enabled != on) l.enabled = on;
                // 展品聚光灯恒不投射实时阴影（P0 性能：阴影只保留场景根 Directional Light）
                if (l.shadows != LightShadows.None) l.shadows = LightShadows.None;
            }
        }

        Transform GetOrCreateRoot()
        {
            if (_root != null) return _root;
            GameObject go = new GameObject(ExhibitRootName);
            go.transform.SetParent(transform, false);
            _root = go.transform;
            return _root;
        }

        // ------------------------------------------------------------------ 主流程
        bool _manifestFromBundle;

        IEnumerator LoadRoutine()
        {
            IsRunning = true;
            _manifestFromBundle = false;
            LoadedCount = 0;
            FailedCount = 0;
            TotalCount = 0;
            CurrentVersion = 0;
            Status = "准备中";
            ClearExhibits();
            Transform root = GetOrCreateRoot();

            // 1) 拉清单
            ExhibitListResponse manifest = null;
            int version = 0;
            string source = "network";
            string json = null;
            string manifestUrl = (baseUrl ?? string.Empty).TrimEnd('/') + exhibitsPath;
            Status = "拉取展品清单…";

            using (UnityWebRequest req = UnityWebRequest.Get(manifestUrl))
            {
                req.timeout = Mathf.Max(3, Mathf.RoundToInt(manifestTimeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    json = req.downloadHandler.text;
                }
                else
                {
                    Debug.LogWarning("[Exhibit] 拉取清单失败（" + req.error + "，HTTP " + req.responseCode +
                                     "），改用本地缓存");
                }
            }

            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    manifest = JsonUtility.FromJson<ExhibitListResponse>(json);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Exhibit] 清单 JSON 解析失败：" + ex.Message);
                    manifest = null;
                }
                if (manifest != null && manifest.exhibits != null && manifest.exhibits.Count > 0)
                {
                    version = manifest.version;
                    // 写本地缓存失败（磁盘满 / 权限）不应中断本轮加载：内存里的清单仍可继续使用
                    try
                    {
                        ExhibitCache.SaveManifest(version, json);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[Exhibit] 写入本地清单缓存失败（不影响本次展示）：" + ex.Message);
                    }
                }
                else
                {
                    manifest = null;
                }
            }

            // 多展厅：加载途中收到新的展厅过滤 → 放弃本轮，立即按新过滤重新加载
            if (HandleRestart()) yield break;

            // R91：网络失败且本地缓存也没有时，读取 APK 内置离线清单（38 件全量主展品）
            if (manifest == null)
            {
                string bundleJson = null;
                yield return Nb9OfflineBundle.ReadTextRoutine("exhibits.json", delegate(string t, string e) { bundleJson = t; });
                if (!string.IsNullOrEmpty(bundleJson))
                {
                    try
                    {
                        ExhibitListResponse bm = JsonUtility.FromJson<ExhibitListResponse>(bundleJson);
                        if (bm != null && bm.exhibits != null && bm.exhibits.Count > 0)
                        {
                            manifest = bm;
                            version = manifest.version;
                            source = "bundle";
                            _manifestFromBundle = true;
                            try { ExhibitCache.SaveManifest(version, bundleJson); } catch (Exception) { }
                            Nb9Log.V("[Exhibit] 使用 APK 内置离线清单 version=" + version + " count=" + manifest.exhibits.Count);
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[Exhibit] 离线清单解析失败：" + ex.Message);
                    }
                }
            }

            // 2) 网络失败 → 最近一次本地缓存清单
            if (manifest == null)
            {
                source = "cache";
                if (ExhibitCache.TryLoadLatestManifest(out manifest))
                {
                    version = manifest.version;
                    Nb9Log.V("[Exhibit] 使用本地缓存清单 version=" + version + " count=" + manifest.exhibits.Count);
                }
            }

            // 3) 连缓存也没有 → 内置兜底 1 件
            if (manifest == null || manifest.exhibits == null || manifest.exhibits.Count == 0)
            {
                // 多展厅：当前展厅不包含内置兜底展品（万工轿）时不显示它，避免把别的厅的展品放进本厅
                if (_hallFilter != null && !_hallFilter.Contains("sedan_chair"))
                {
                    SyncFixedShells(null);
                    Status = "离线：本展厅暂无缓存展品";
                    Debug.LogWarning("[Exhibit] 无可用清单且当前展厅（" + _hallFilterId + "）无内置兜底，保持空展厅");
                    IsRunning = false;
                    yield break;
                }
                Debug.LogWarning("[Exhibit] 无可用清单，启用内置兜底展品");
                SyncFixedShells(null);
                yield return SpawnBuiltinFallback(root);
                Status = "离线：仅内置兜底（" + LoadedCount + " 件）";
                Nb9Log.V("[Exhibit] 总结：离线兜底，成功=" + LoadedCount);
                IsRunning = false;
                yield break;
            }

            // 多展厅：只保留当前展厅 exhibit_ids 内的展品（本地缓存里仍保存完整清单，便于离线切换展厅）
            if (_hallFilter != null)
            {
                int fullCount = manifest.exhibits.Count;
                var subset = new List<ExhibitDto>();
                for (int i = 0; i < manifest.exhibits.Count; i++)
                {
                    ExhibitDto d = manifest.exhibits[i];
                    if (d != null && !string.IsNullOrEmpty(d.id) && _hallFilter.Contains(d.id)) subset.Add(d);
                }
                if (subset.Count > 0)
                {
                    manifest = new ExhibitListResponse { version = manifest.version, exhibits = subset };
                    Nb9Log.V("[Exhibit] 展厅过滤 hall=" + _hallFilterId + " 本厅=" + subset.Count + "/" + fullCount);
                }
                else
                {
                    Debug.LogWarning("[Exhibit] 展厅过滤后无展品 hall=" + _hallFilterId + "（目录 version=" + manifest.version + "，本厅清单为空）");
                    TotalCount = 0;
                    CurrentVersion = manifest.version;
                    _manifest = null;
                    _batches.Clear();
                    BatchCount = 0; LoadedBatchCount = 0; VisibleBatchIndex = 0; BatchSummary = "本展厅暂无展品";
                    SyncFixedShells(new HashSet<string>());
                    Status = "本展厅暂无展品";
                    IsRunning = false;
                    yield break;
                }
            }

            CurrentVersion = version;
            TotalCount = manifest.exhibits.Count;
            _manifest = manifest; _version = version; _source = source;
            // 固化外壳随当前清单显隐：换展预设过滤掉的展品不留下空展台/旧铭牌，恢复清单时重新显示。
            var visibleIds = new HashSet<string>();
            for (int i = 0; i < manifest.exhibits.Count; i++)
            {
                ExhibitDto md = manifest.exhibits[i];
                if (md != null && !string.IsNullOrEmpty(md.id)) visibleIds.Add(md.id);
            }
            SyncFixedShells(visibleIds);
            Nb9Log.V("[Exhibit] 清单就绪 source=" + source + " version=" + version + " count=" + TotalCount);

            int total = manifest.exhibits.Count;
            // 多展厅模式下，进入展厅即为一个加载单元：本厅展品一次加载完整，
            // 避免同一厅内 4 件展品被拆成 3+1 批导致最后一件在与展厅切换不同步地延迟出现。
            bool runBatching = enableBatching && _hallFilter == null;
            if (runBatching)
            {
                // 4) T19：按观众初始位置（入口）距离排序分批，首批立即加载，其余按距离阈值按需加载
                BuildBatchPlan(manifest);
                Status = "分批加载首批 " + (TotalCount > 0 ? "1/" + BatchCount : "");
                if (BatchCount > 0)
                {
                    yield return LoadBatchRoutine(root, 0, true);
                    if (HandleRestart()) yield break;
                }
            }
            else
            {
                // 兼容旧行为 / 多展厅单厅加载：逐件一次性加载本厅全部展品
                BatchCount = 1; LoadedBatchCount = 0; VisibleBatchIndex = 0;
                for (int i = 0; i < total; i++)
                {
                    ExhibitDto dto = manifest.exhibits[i];
                    if (dto == null || string.IsNullOrEmpty(dto.id) || string.IsNullOrEmpty(dto.model_url))
                    {
                        FailedCount++;
                        Debug.LogWarning("[Exhibit] 跳过非法条目：" + (dto != null ? dto.id : "null"));
                        continue;
                    }
                    yield return LoadOne(root, dto, version, i + 1, total);
                    if (HandleRestart()) yield break;
                }
                LoadedBatchCount = total > 0 ? 1 : 0;
                BatchSummary = "已加载 " + LoadedCount + "/" + TotalCount + "（本厅全量）";
            }

            ExhibitCache.PruneVersions(version, 1);

            // 5) 导视：入口总导览牌 + 各展线吊牌（不依赖全部展品已实例化）
            // 动态展厅由 DynamicHallBuilder + HallSignage 提供独立导视，不再在默认馆坐标生成总导览牌
            if (!float.IsNaN(_signFloorY) && _placementOverrides == null)
            {
                try
                {
                    ExhibitSignage.Build(root, manifest.exhibits, _signFloorY);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Exhibit] 生成导视牌失败（不影响展品展示）：" + ex.Message);
                }
            }

            Status = "完成首批 " + LoadedCount + "/" + TotalCount + "（version " + version + "，" + source + "，批次 1/" + Mathf.Max(1, BatchCount) + "）";
if (!runBatching) Status = "完成 " + LoadedCount + "/" + TotalCount + "（version " + version + "，" + source + "）";
            Nb9Log.V("[Exhibit] 总结：首批成功=" + LoadedCount + " 失败=" + FailedCount +
                      " version=" + version + " source=" + source + " 批次=" + LoadedBatchCount + "/" + Mathf.Max(1, BatchCount) +
                      (runBatching ? " 说明=其余批次将随观众位置接近按需加载" : " 说明=当前展厅展品已全部加载"));
            IsRunning = false;
        }

        // ------------------------------------------------------------------ T19 分批按需加载
        Vector3 GetViewerPosition()
        {
            GameObject player = GameObject.Find("_VR_Player");
            if (player != null) return player.transform.position;
            Camera cam = Camera.main;
            if (cam != null) return cam.transform.position;
            return fallbackPosition;
        }

        void BuildBatchPlan(ExhibitListResponse manifest)
        {
            _batches.Clear(); _idToBatch.Clear(); _loadedIds.Clear();
            Vector3 origin = GetViewerPosition();
            List<int> order = new List<int>();
            for (int i = 0; i < manifest.exhibits.Count; i++)
            {
                ExhibitDto dto = manifest.exhibits[i];
                if (dto != null && !string.IsNullOrEmpty(dto.id) && !string.IsNullOrEmpty(dto.model_url)) order.Add(i);
            }
            order.Sort((a, b) =>
            {
                float da = (manifest.exhibits[a].Position - origin).sqrMagnitude;
                float db = (manifest.exhibits[b].Position - origin).sqrMagnitude;
                if (Mathf.Abs(da - db) > 0.0001f) return da.CompareTo(db);
                return a.CompareTo(b);
            });
            int bs = Mathf.Clamp(batchSize, 1, 19);
            for (int start = 0; start < order.Count; start += bs)
            {
                List<int> batch = new List<int>();
                for (int k = start; k < Mathf.Min(start + bs, order.Count); k++)
                {
                    batch.Add(order[k]);
                    _idToBatch[manifest.exhibits[order[k]].id] = _batches.Count;
                }
                _batches.Add(batch);
            }
            BatchCount = _batches.Count;
            _batchLoaded = new bool[BatchCount];
            _batchLoading = new bool[BatchCount];
            LoadedBatchCount = 0; VisibleBatchIndex = 0;
            BatchSummary = "已加载 0/" + TotalCount + " · 批次 0/" + BatchCount;
            Nb9Log.V("[Exhibit] 分批计划 batchSize=" + bs + " batches=" + BatchCount +
                      " loadRadius=" + batchLoadRadius + "m unloadRadius=" + batchUnloadRadius +
                      "m maxLoadedBatches=" + maxLoadedBatches);
        }

        float BatchNearestDistance(int batchIndex, Vector3 viewer)
        {
            if (_manifest == null || batchIndex < 0 || batchIndex >= _batches.Count) return float.MaxValue;
            float best = float.MaxValue;
            List<int> batch = _batches[batchIndex];
            for (int i = 0; i < batch.Count; i++)
            {
                ExhibitDto dto = _manifest.exhibits[batch[i]];
                if (dto == null) continue;
                float d = Vector3.Distance(viewer, dto.Position);
                if (d < best) best = d;
            }
            return best;
        }

        void RefreshBatchSummary()
        {
            LoadedBatchCount = 0;
            if (_batchLoaded != null)
            {
                for (int i = 0; i < _batchLoaded.Length; i++) if (_batchLoaded[i]) LoadedBatchCount++;
            }
            LoadedCount = _loadedIds.Count;
            BatchSummary = "已加载 " + LoadedCount + "/" + TotalCount + " · 批次 " + LoadedBatchCount + "/" + BatchCount +
                           (LoadedBatchCount > 0 ? " · 最近批次 " + (VisibleBatchIndex + 1) : "");
        }

        void UpdateBatchVisibility()
        {
            if (_manifest == null || _batches.Count == 0 || _restartPending) return;
            Vector3 viewer = GetViewerPosition();
            int nb = _batches.Count;
            float[] dists = new float[nb];
            int nearest = 0; float nearestDist = float.MaxValue;
            for (int b = 0; b < nb; b++)
            {
                dists[b] = BatchNearestDistance(b, viewer);
                if (dists[b] < nearestDist) { nearestDist = dists[b]; nearest = b; }
            }
            VisibleBatchIndex = nearest;
            Camera viewCam = Camera.main;
            Plane[] frustumPlanes = (viewCam != null && viewCam.isActiveAndEnabled)
                ? GeometryUtility.CalculateFrustumPlanes(viewCam) : null;
            // 先卸载远离观众且不在视野内的批次，避免眼前突然消失；视野内/近处批次保留
            for (int b = 0; b < nb; b++)
            {
                if (!_batchLoaded[b] || _batchLoading[b] || b == nearest) continue;
                if (dists[b] > batchUnloadRadius && !IsBatchVisibleOrNear(b, dists[b], frustumPlanes, viewCam))
                    TryUnloadBatch(b);
            }
            // 同一时刻只允许一个批次加载（下载/解析串行），优先最近的未加载批次
            if (_totalBatchLoading == 0)
            {
                int pick = -1;
                float pickDist = float.MaxValue;
                for (int b = 0; b < nb; b++)
                {
                    if (_batchLoaded[b] || _batchLoading[b]) continue;
                    float d = dists[b];
                    if ((b == nearest || d <= batchLoadRadius) && d < pickDist)
                    {
                        pick = b;
                        pickDist = d;
                    }
                }
                if (pick >= 0)
                {
                    int loadedBatches = 0;
                    for (int b = 0; b < nb; b++) if (_batchLoaded[b]) loadedBatches++;
                    if (loadedBatches >= maxLoadedBatches)
                    {
                        int farBatch = -1;
                        float farDist = -1f;
                        for (int b = 0; b < nb; b++)
                        {
                            if (!_batchLoaded[b] || _batchLoading[b]) continue;
                            if (dists[b] > farDist) { farDist = dists[b]; farBatch = b; }
                        }
                        if (farBatch >= 0 && farDist > pickDist + 0.5f &&
                            !IsBatchVisibleOrNear(farBatch, farDist, frustumPlanes, viewCam))
                        {
                            TryUnloadBatch(farBatch);
                            RefreshBatchSummary();
                        }
                        // 最远批次仍在视野内/近处时暂不驱逐，本轮也不加载新批，等待其离开视野后再腾位。
                    }
                    else
                    {
                        StartCoroutine(LoadBatchRoutine(_root, pick, false));
                    }
                }
            }
            RefreshBatchSummary();
        }

        /// <summary>批次是否在相机视野内或离观众太近（近处即使暂时没看向也要保留，避免转身瞬间消失）。</summary>
        bool IsBatchVisibleOrNear(int batchIndex, float distance, Plane[] frustumPlanes, Camera viewCam)
        {
            if (distance < 4.5f) return true;
            if (frustumPlanes == null || viewCam == null || _manifest == null || _root == null) return false;
            if (batchIndex < 0 || batchIndex >= _batches.Count) return false;
            List<int> batch = _batches[batchIndex];
            for (int i = 0; i < batch.Count; i++)
            {
                ExhibitDto dto = _manifest.exhibits[batch[i]];
                if (dto == null || string.IsNullOrEmpty(dto.id)) continue;
                Transform tr = _root.Find("Exhibit_" + dto.id);
                if (tr == null) continue;
                Renderer[] renderers = tr.GetComponentsInChildren<Renderer>(false);
                for (int r = 0; r < renderers.Length; r++)
                {
                    Renderer renderer = renderers[r];
                    if (renderer == null || !renderer.enabled) continue;
                    if (GeometryUtility.TestPlanesAABB(frustumPlanes, renderer.bounds)) return true;
                }
            }
            return false;
        }

        IEnumerator LoadBatchRoutine(Transform root, int batchIndex, bool initial)
        {
            if (_manifest == null || batchIndex < 0 || batchIndex >= _batches.Count) yield break;
            if (_batchLoaded[batchIndex] || _batchLoading[batchIndex]) yield break;
            _batchLoading[batchIndex] = true; _totalBatchLoading++;
            float t0 = Time.realtimeSinceStartup;
            int before = _loadedIds.Count;
            List<int> batch = _batches[batchIndex];
            int ok = 0;
            for (int i = 0; i < batch.Count; i++)
            {
                int manifestIndex = batch[i];
                ExhibitDto dto = _manifest.exhibits[manifestIndex];
                if (dto == null || string.IsNullOrEmpty(dto.id) || string.IsNullOrEmpty(dto.model_url)) continue;
                if (_loadedIds.Contains(dto.id)) { ok++; continue; }
                Status = "加载批次 " + (batchIndex + 1) + "/" + BatchCount + "：" + dto.id + "…";
                yield return LoadOne(root, dto, _version, manifestIndex + 1, TotalCount);
                if (_restartPending)
                {
                    // 切换展厅：本件已结束，交回 LoadRoutine 统一按新过滤重启
                    _batchLoading[batchIndex] = false; _totalBatchLoading--;
                    RefreshBatchSummary();
                    yield break;
                }
                if (_loadedIds.Contains(dto.id)) ok++;
                // 每件之间空一帧，避免小批次连续实例化仍然占满单帧
                yield return null;
            }
            _batchLoading[batchIndex] = false; _totalBatchLoading--;
            _batchLoaded[batchIndex] = true;
            RefreshBatchSummary();
            Status = "已加载 " + LoadedCount + "/" + TotalCount + "（批次 " + LoadedBatchCount + "/" + BatchCount + "）";
            Nb9Log.V("[Exhibit] 批次加载 batch=" + (batchIndex + 1) + "/" + BatchCount + " 本批成功=" + ok +
                      "/" + batch.Count + " 新增=" + (_loadedIds.Count - before) + " 累计加载=" + LoadedCount + "/" + TotalCount +
                      " 耗时=" + (Time.realtimeSinceStartup - t0).ToString("F2") + "s" + (initial ? " [首批]" : ""));
        }

        bool IsExhibitProtected(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            ExhibitInfoPanel panel = FindObjectOfType<ExhibitInfoPanel>();
            if (panel != null && panel.IsShown && panel.CurrentInfo != null && panel.CurrentInfo.exhibitId == id) return true;
            ExhibitInspectController inspect = FindObjectOfType<ExhibitInspectController>();
            if (inspect != null && inspect.IsInspecting && inspect.CurrentInfo != null && inspect.CurrentInfo.exhibitId == id) return true;
            ExhibitDisassemblyController dis = FindObjectOfType<ExhibitDisassemblyController>();
            if (dis != null && dis.IsEngaged && dis.CurrentInfo != null && dis.CurrentInfo.exhibitId == id) return true;
            return false;
        }

        bool TryUnloadBatch(int batchIndex)
        {
            if (_manifest == null || batchIndex < 0 || batchIndex >= _batches.Count) return false;
            if (!_batchLoaded[batchIndex] || _batchLoading[batchIndex]) return false;
            List<int> batch = _batches[batchIndex];
            for (int i = 0; i < batch.Count; i++)
            {
                ExhibitDto dto = _manifest.exhibits[batch[i]];
                if (dto != null && IsExhibitProtected(dto.id))
                {
                    Nb9Log.V("[Exhibit] 延迟卸载批次 " + (batchIndex + 1) + "：展品 " + dto.id + " 正在查看/放大观察/拆解中");
                    return false;
                }
            }
            int removed = 0;
            for (int i = 0; i < batch.Count; i++)
            {
                ExhibitDto dto = _manifest.exhibits[batch[i]];
                if (dto == null || string.IsNullOrEmpty(dto.id)) continue;
                Transform tr = _root != null ? _root.Find("Exhibit_" + dto.id) : null;
                if (tr != null) { ReleaseDynamicPedestal(tr); Destroy(tr.gameObject); removed++; }
                if (_loadedIds.Remove(dto.id)) { }
            }
            _spots.RemoveAll(l => l == null);
            _batchLoaded[batchIndex] = false;
            RefreshBatchSummary();
            Nb9Log.V("[Exhibit] 批次卸载 batch=" + (batchIndex + 1) + "/" + BatchCount + " removed=" + removed +
                      " 累计加载=" + LoadedCount + "/" + TotalCount);
            return true;
        }

        /// <summary>当前版本目录里没有该模型时，从其他版本的缓存复制一份过来（换展复用）。</summary>
        bool TryReuseFromOtherVersion(string exhibitId, string modelUrl, int version, string localPath)
        {
            try
            {
                if (!ExhibitCache.TryFindModelInOtherVersions(modelUrl, version, out int foundVersion, out string foundPath))
                {
                    return false;
                }
                string dir = Path.GetDirectoryName(localPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string tmp = localPath + ".part";
                File.Copy(foundPath, tmp, true);
                if (File.Exists(localPath)) File.Delete(localPath);
                File.Move(tmp, localPath);
                Nb9Log.V("[Exhibit] 跨版本复用缓存 " + exhibitId + " from v" + foundVersion);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Exhibit] 跨版本复用缓存失败 " + exhibitId + "：" + ex.Message);
                return false;
            }
        }

        IEnumerator LoadOne(Transform root, ExhibitDto dto, int version, int displayIndex, int displayTotal)
        {
            string localPath = null;
            try
            {
                localPath = ExhibitCache.ModelPath(version, dto.model_url);
            }
            catch (Exception ex)
            {
                FailedCount++;
                Debug.LogError("[Exhibit] " + dto.id + " " + ex.Message);
                yield break;
            }

            if (ExhibitCache.HasModel(version, dto.model_url))
            {
                Nb9Log.V("[Exhibit] 缓存命中 " + dto.id);
            }
            else if (TryReuseFromOtherVersion(dto.id, dto.model_url, version, localPath))
            {
                // 换展时模型文件没变：直接从旧版本缓存复制过来，不联网下载
            }
            else
            {
                Status = "加载 " + dto.id + "…";
                byte[] data = null;
                string error = null;

                // R91：离线清单优先读 APK 内置模型；在线清单先网络下载、失败再回退内置模型
                if (_manifestFromBundle)
                {
                    byte[] bdata = null;
                    string berr = null;
                    yield return Nb9OfflineBundle.ReadBytesRoutine("models/" + dto.id + ".glb", delegate(byte[] b, string e) { bdata = b; berr = e; });
                    if (bdata != null && bdata.Length > 0) data = bdata;
                    else error = berr ?? "offline_model_missing";
                }

                if (data == null || data.Length == 0)
                {
                    string downloadUrl = (baseUrl ?? string.Empty).TrimEnd('/') + dto.model_url;
                    using (UnityWebRequest req = UnityWebRequest.Get(downloadUrl))
                    {
                        req.timeout = Mathf.Max(5, Mathf.RoundToInt(requestTimeoutSeconds));
                        yield return req.SendWebRequest();
                        if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                        {
                            data = req.downloadHandler.data;
                        }
                        else
                        {
                            error = req.error + " (HTTP " + req.responseCode + ")";
                        }
                    }
                }

                if (data == null || data.Length == 0)
                {
                    byte[] bdata = null;
                    string berr = null;
                    yield return Nb9OfflineBundle.ReadBytesRoutine("models/" + dto.id + ".glb", delegate(byte[] b, string e) { bdata = b; berr = e; });
                    if (bdata != null && bdata.Length > 0) data = bdata;
                    else if (string.IsNullOrEmpty(error)) error = berr ?? "model_unavailable";
                }

                if (data != null && data.Length > 0)
                {
                    string writeErr;
                    if (TryWriteModelCache(localPath, data, out writeErr))
                        Nb9Log.V("[Exhibit] 模型就绪 " + dto.id + " " + data.Length + " 字节" + (_manifestFromBundle ? "（离线包）" : "") + " → " + localPath);
                    else
                    {
                        Debug.LogWarning("[Exhibit] " + dto.id + " 写入缓存失败：" + writeErr);
                        localPath = null;
                    }
                }
                else
                {
                    localPath = null;
                }

                if (localPath == null)
                {
                    // 单件回退：旧版本缓存里有没有同 model_url 的文件
                    if (ExhibitCache.TryFindOlderModel(dto.model_url, version, out int oldVersion, out string oldPath))
                    {
                        Debug.LogWarning("[Exhibit] " + dto.id + " 加载失败（" + error + "），回退旧缓存 v" + oldVersion);
                        localPath = oldPath;
                    }
                    else
                    {
                        FailedCount++;
                        Debug.LogWarning("[Exhibit] " + dto.id + " 加载失败且无旧缓存可回退：" + error);
                        yield break;
                    }
                }
            }

            yield return InstantiateExhibit(root, dto, version, localPath, displayIndex, displayTotal);
        }

        static bool TryWriteModelCache(string localPath, byte[] data, out string error)
        {
            error = null;
            try
            {
                string dir = Path.GetDirectoryName(localPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string tmp = localPath + ".part";
                File.WriteAllBytes(tmp, data);
                if (File.Exists(localPath)) File.Delete(localPath);
                File.Move(tmp, localPath);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        IEnumerator InstantiateExhibit(Transform root, ExhibitDto dto, int version, string localModelPath,
            int displayIndex = 0, int displayTotal = 0)
        {
            Status = "实例化 " + dto.id + "…";
            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(localModelPath);
            }
            catch (Exception ex)
            {
                FailedCount++;
                Debug.LogWarning("[Exhibit] " + dto.id + " 读取本地模型失败：" + ex.Message);
                yield break;
            }

            GltfImport gltf = new GltfImport();
            Task<bool> loadTask;
            try
            {
                loadTask = gltf.Load(bytes);
            }
            catch (Exception ex)
            {
                FailedCount++;
                gltf.Dispose();
                Debug.LogWarning("[Exhibit] " + dto.id + " glTF 加载异常：" + ex.Message);
                yield break;
            }
            while (!loadTask.IsCompleted) yield return null;
            if (loadTask.IsFaulted || loadTask.IsCanceled || !loadTask.Result)
            {
                FailedCount++;
                string reason = loadTask.Exception != null ? loadTask.Exception.Message : "Load 返回 false";
                gltf.Dispose();
                Debug.LogWarning("[Exhibit] " + dto.id + " glTF 解析失败：" + reason);
                yield break;
            }

            GameObject holder = new GameObject("Exhibit_" + dto.id);
            holder.transform.SetParent(root, false);
            ExhibitPlacementOverride placement = null;
            bool hasPlacement = _placementOverrides != null && _placementOverrides.TryGetValue(dto.id, out placement) && placement != null;
            Vector3 groundPos = hasPlacement ? placement.worldPosition : dto.Position;
            holder.transform.position = groundPos;
            holder.transform.rotation = hasPlacement
                ? Quaternion.Euler(0f, placement.rotationY, 0f)
                : Quaternion.Euler(dto.RotationEuler);

            GameObject model = new GameObject("Model");
            model.transform.SetParent(holder.transform, false);
            Task<bool> instTask;
            try
            {
                instTask = gltf.InstantiateMainSceneAsync(model.transform);
            }
            catch (Exception ex)
            {
                FailedCount++;
                Destroy(holder);
                gltf.Dispose();
                Debug.LogWarning("[Exhibit] " + dto.id + " 实例化异常：" + ex.Message);
                yield break;
            }
            while (!instTask.IsCompleted) yield return null;
            if (instTask.IsFaulted || instTask.IsCanceled || !instTask.Result)
            {
                FailedCount++;
                string reason = instTask.Exception != null ? instTask.Exception.Message : "Instantiate 返回 false";
                Destroy(holder);
                gltf.Dispose();
                Debug.LogWarning("[Exhibit] " + dto.id + " 实例化失败：" + reason);
                yield break;
            }
            // 注意：glTFast 的 Dispose() 会销毁它创建的 Mesh / Material 资源，
            // 实例化成功后调用会让模型变成不可见的空壳，所以这里不调用（失败分支才 Dispose）。
            // 按材质合并数百个静态子网格，显著减少批次与阴影投射体（拆解界面使用独立 explode 模型，不受影响）。
            ExhibitMeshCombiner.CombineByMaterial(model, dto.id);
            ExhibitDisplayPolish.Apply(model, dto.id);
            // 运行时贴图预算：把 2K/4K 贴图缩到上限以内并生成 mipmap，降低显存占用与带宽压力。
            yield return ExhibitTextureBudget.ApplyRoutine(model, dto.id);
            bool dynamicPlacement = hasPlacement && _placementOverrides != null;
            bool featuredMain = dynamicPlacement
                ? placement.featured
                : ExhibitPedestalBuilder.IsFeaturedMainExhibit(dto.id);
            PedestalStyle pedestalStyle = dynamicPlacement
                ? placement.pedestalStyle
                : (featuredMain
                    ? PedestalStyle.FeaturedGrand
                    : (varyPedestals ? ExhibitPedestalBuilder.PickStyle(dto.id, dto.category, dto.name, displayIndex, false) : PedestalStyle.RoundClassic));
            float pedH = dynamicPlacement && placement.pedestalHeight > 0.001f
                ? placement.pedestalHeight
                : ((createPedestals && pedestalHeight > 0.001f)
                    ? ExhibitPedestalBuilder.HeightFor(pedestalStyle, pedestalHeight, displayIndex)
                    : 0f);
            float displayMult = dynamicPlacement
                ? Mathf.Max(0.1f, placement.scaleMultiplier)
                : (varyDisplayScale
                    ? ExhibitPedestalBuilder.DisplayScaleMultiplier(dto.id, dto.category, dto.name, displayIndex, false)
                    : 1f);
            float scale = dto.SafeScale * displayMult;
            model.transform.localScale = Vector3.one * scale;
            Bounds bounds = ComputeBounds(model);

            // 展示尺寸下限：开启尺寸多样性时把统一保底调低到 0.40m，保留小件与大件的相对差异。
            float maxExtent = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            float effectiveMinExtent = varyDisplayScale ? Mathf.Min(minDisplayExtent, 0.40f) : minDisplayExtent;
            float boost = 1f;
            if (effectiveMinExtent > 0.01f && maxExtent > 0.0001f && maxExtent < effectiveMinExtent)
            {
                boost = Mathf.Min(effectiveMinExtent / maxExtent, Mathf.Max(1f, maxDisplayBoost));
            }
            if (boost > 1.001f)
            {
                scale *= boost;
                model.transform.localScale = Vector3.one * scale;
                bounds = ComputeBounds(model);
            }

            // 模型原点在底部，缩放后把模型底面对齐到展台顶面（清单 position 视为展台落地点）
            float deltaY = (groundPos.y + pedH) - bounds.min.y;
            model.transform.position += Vector3.up * deltaY;
            bounds = ComputeBounds(model);
            if (OriginCenteredExhibitIds.Contains(dto.id))
            {
                // 注意不能移动 Model 根节点本身：展台转盘会绕 Model 原点旋转，移动根节点只会让几何体继续偏心摇摆；
                // 应平移 Model 的直接子节点，让几何中心回到旋转轴上。
                Vector3 centerShift = new Vector3(groundPos.x - bounds.center.x, 0f, groundPos.z - bounds.center.z);
                if (centerShift.sqrMagnitude > 0.0001f)
                {
                    for (int ci = 0; ci < model.transform.childCount; ci++)
                        model.transform.GetChild(ci).position += centerShift;
                    bounds = ComputeBounds(model);
                }
            }

            if (tuneCeladonGlaze)
            {
                ExhibitMaterialTuning.ApplyCeladonTuning(model, dto.id, dto.name, dto.category);
            }

            if (playLoadAnimation)
            {
                ExhibitTransitionController.PlayOnModel(model, dto.id, loadAnimationDuration, loadAnimationRise, loadAnimationStartScale);
            }

            float radius = 0f;
            if (createPedestals)
            {
                // 半径按“缩放后的实际水平尺寸”与台型计算（宽矮台更大、高脚台更细、方台留方沿）；动态布局可直接指定。
                float footprint = Mathf.Max(bounds.size.x, bounds.size.z);
                if (dynamicPlacement && placement.pedestalRadius > 0.001f)
                {
                    radius = placement.pedestalRadius;
                }
                else
                {
                    radius = (varyPedestals || featuredMain)
                        ? ExhibitPedestalBuilder.RadiusFor(pedestalStyle, footprint, false)
                        : Mathf.Clamp(footprint * 0.5f + 0.17f, 0.42f, 0.95f);
                }
                if (dynamicPlacement && string.Equals(placement.pedestalMode, "static", StringComparison.OrdinalIgnoreCase))
                {
                    // 静态展台：挂到 DynamicShells_<hallId> 常驻复用，切回同一动态厅不重建。
                    EnsureDynamicPedestalShell(placement, dto, groundPos, radius, pedH, pedestalStyle, displayIndex);
                }
                else if (dynamicPlacement)
                {
                    // 动态展台：按厅/展品/台型规格做对象池复用；切厅、批次卸载、布局重载时回收隐藏，避免反复重建整座展台。
                    CreateDynamicPedestal(placement, dto, holder.transform, groundPos, radius, pedH, pedestalStyle);
                    CreatePlaque(holder.transform, groundPos, radius, pedH, dto, displayIndex);
                }
                else if (keepPedestalShells)
                {
                    // 固定展台/铭牌独立挂到 _ExhibitShells 常驻：展品批次走远卸载时只销毁 Model/Hitbox/Spot/Info，
                    // 展台与铭牌留在场景中，不会随批次突然出现或消失；也避免挡住拾取（台体不加碰撞，拾取用 Hitbox）。
                    EnsurePedestalShell(root, dto, groundPos, radius, pedH, pedestalStyle, displayIndex);
                }
                else
                {
                    CreatePedestal(holder.transform, groundPos, radius, pedH, pedestalStyle, dto.id);
                    CreatePlaque(holder.transform, groundPos, radius, pedH, dto, displayIndex);
                }
            }

            if (addColliders)
            {
                AddDisplayColliders(holder, bounds);
            }

            if (addSpotlights)
            {
                CreateSpotlight(holder.transform, groundPos, radius, pedH, bounds, featuredMain);
            }

            // 清单里的 y 比展厅地面低约 5 cm（展台底座埋入地面），地面 = 落地点 + 0.05
            if (float.IsNaN(_signFloorY)) _signFloorY = groundPos.y + 0.05f;

            Turntable turntable = model.AddComponent<Turntable>();
            turntable.rpm = turntableRpm;

            int lane = ExhibitSignage.LaneOf(dto);
            ExhibitInfo info = holder.AddComponent<ExhibitInfo>();
            info.Set(dto, version, displayIndex, displayTotal, lane,
                lane >= 0 ? ExhibitSignage.Lanes[lane].title : null);
            if (dynamicPlacement && placement != null && !string.IsNullOrEmpty(placement.story))
            {
                info.description = placement.story;
            }
            if (dynamicPlacement && placement != null)
            {
                info.voiceoverId = placement.voiceoverId;
            }

            _loadedIds.Add(dto.id);
            LoadedCount = _loadedIds.Count;
            int triCount = CountTriangles(model);
            Nb9Log.V("[Exhibit] 实例化完成 " + dto.id + "（" + dto.name + "） tris=" + triCount +
                      " pos=" + groundPos + " scale=" + scale.ToString("F2") + " boost=" + boost.ToString("F2") +
                      " pedestal=" + ExhibitPedestalBuilder.StyleLabel(pedestalStyle) +
                      " pedestalH=" + pedH.ToString("F2") + " pedestalR=" + radius.ToString("F2") +
                      " size=" + bounds.size.ToString("F2"));
        }

        // ------------------------------------------------------------------ 内置兜底
        IEnumerator SpawnBuiltinFallback(Transform root)
        {
            string path = FindBuiltinFallbackFile();
            if (string.IsNullOrEmpty(path))
            {
                Status = "离线：无缓存也无兜底模型";
                Debug.LogWarning("[Exhibit] 未找到内置兜底模型（persistentDataPath/fallback_exhibit.glb 或仓库 assets/models/sedan_chair）");
                yield break;
            }

            ExhibitDto dto = new ExhibitDto
            {
                id = "fallback_sedan_chair",
                name = "万工轿（内置兜底）",
                description = "后端与本地缓存都不可用时的内置兜底展品，仅用于确认展厅仍可进入。",
                model_url = "/assets/fallback_sedan_chair.glb",
                era = "清末民初",
                category = "民俗器物",
                position = new[] { fallbackPosition.x, fallbackPosition.y, fallbackPosition.z },
                rotation = new[] { 0f, 0f, 0f },
                scale = fallbackScale
            };
            Nb9Log.V("[Exhibit] 内置兜底模型：" + path);
            yield return InstantiateExhibit(root, dto, 0, path);
        }

        static string FindBuiltinFallbackFile()
        {
            string[] candidates =
            {
                Path.Combine(Application.persistentDataPath, "fallback_exhibit.glb"),
                Path.Combine(Application.streamingAssetsPath, "fallback_exhibit.glb"),
                // 编辑器 / 开发机：直接读仓库里的 assets/models（真机上该路径不存在）
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "assets", "models",
                    "sedan_chair", "sedan_chair.glb"))
            };
            foreach (string c in candidates)
            {
                if (!string.IsNullOrEmpty(c) && File.Exists(c)) return c;
            }
            return null;
        }

        // ------------------------------------------------------------------ 展台 / 铭牌 / 聚光 / 碰撞体 / 统计
        Transform GetOrCreateShellRoot(Transform root)
        {
            if (_shellRoot != null) return _shellRoot;
            if (root == null) return null;
            Transform existing = root.Find(ShellRootName);
            if (existing == null)
            {
                GameObject go = new GameObject(ShellRootName);
                go.transform.SetParent(root, false);
                existing = go.transform;
            }
            _shellRoot = existing;
            return _shellRoot;
        }

        /// <summary>幂等创建固定展台/铭牌外壳（无碰撞体，随 _Exhibits 场景常驻；展品批次卸载时不销毁）。</summary>
        void EnsurePedestalShell(Transform root, ExhibitDto dto, Vector3 groundPos, float radius, float pedH,
            PedestalStyle style, int displayIndex)
        {
            if (dto == null || string.IsNullOrEmpty(dto.id)) return;
            // 场景固化外壳（吉金礼器厅等常设厅）：直接复用 _Halls/.../FixedExhibitShells 下的静态展台与铭牌，
            // 不再运行时重建；模型照常加载到支架上，换展时只刷新铭牌文字。
            Transform fixedShell = FindFixedShell(dto.id);
            if (fixedShell != null)
            {
                if (!fixedShell.gameObject.activeSelf) fixedShell.gameObject.SetActive(true);
                RefreshPlaque(fixedShell, dto, displayIndex);
                return;
            }
            Transform shellRoot = GetOrCreateShellRoot(root);
            if (shellRoot == null) return;
            string name = ShellPrefix + dto.id;
            Transform shell = shellRoot.Find(name);
            if (shell == null)
            {
                GameObject go = new GameObject(name);
                go.transform.SetParent(shellRoot, false);
                go.transform.position = groundPos;
                go.transform.rotation = Quaternion.identity;
                shell = go.transform;
                ExhibitPedestalBuilder.Build(shell, groundPos, radius, pedH, false, style, dto.id);
                CreatePlaque(shell, groundPos, radius, pedH, dto, displayIndex);
                return;
            }
            RefreshPlaque(shell, dto, displayIndex);
        }

        /// <summary>原地刷新固定外壳上的铭牌文字（名称 / 年代信息），不重建牌体。</summary>
        void RefreshPlaque(Transform shell, ExhibitDto dto, int displayIndex)
        {
            if (shell == null || dto == null) return;
            Transform plaque = shell.Find("Plaque");
            if (plaque == null) return;
            // 若此前自由换展改过铭牌文字，这里恢复原展品名称/年代信息，避免重载后残留旧文字。
            TextMesh ntm = plaque.Find("PlaqueName") != null ? plaque.Find("PlaqueName").GetComponent<TextMesh>() : null;
            TextMesh mtm = plaque.Find("PlaqueMeta") != null ? plaque.Find("PlaqueMeta").GetComponent<TextMesh>() : null;
            string displayName = string.IsNullOrEmpty(dto.name) ? dto.id : dto.name;
            string meta = BuildMeta(dto, displayIndex);
            if (mtm != null) mtm.text = meta;
            if (ntm == null) return;
            // R101：场景固化的固定展台铭牌是按原展品名称烘焙过字号/换行的（如「春秋·莲鹤方壶（教学复原）」为两行）。
            // 此前这里无条件写回单行原始 displayName，字号仍是两行版的大字号，导致单行名字撑出牌面、
            // 白字浮在展台上方并挡住拆解底栏。名称未变时保留烘焙排版；确实换了名称（换展）才重新适配字号与换行。
            string currentFlat = (ntm.text ?? string.Empty).Replace("\r", string.Empty).Replace("\n", string.Empty);
            if (currentFlat == displayName) return;
            RefitPlaqueName(plaque, ntm, mtm, displayName, meta);
        }

        static Vector2 LocalTextSize(TextMesh tm, float characterSize)
        {
            tm.characterSize = characterSize;
            MeshFilter mf = tm.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return new Vector2(0.1f, 0.05f);
            Bounds b = mf.sharedMesh.bounds;
            return new Vector2(Mathf.Max(b.size.x, 1e-5f), Mathf.Max(b.size.y, 1e-5f));
        }

        /// <summary>按固定外壳铭牌的实际牌面尺寸重新适配名称字号/两行换行，并重排名称与年代行位置。与 ExhibitPlaqueBuilder 同一套阈值。</summary>
        static void RefitPlaqueName(Transform plaque, TextMesh ntm, TextMesh mtm, string displayName, string meta)
        {
            Transform face = plaque.Find("Face");
            float plateW = face != null ? face.localScale.x : 0.78f;
            float plateH = face != null ? face.localScale.y : 0.34f;
            const float padX = 0.055f, padY = 0.042f, gap = 0.030f, baseCs = 0.05f;
            float maxTextW = Mathf.Max(0.2f, plateW - padX * 2f);

            float metaH = 0.03f;
            if (mtm != null)
            {
                mtm.text = meta;
                Vector2 ms = LocalTextSize(mtm, baseCs);
                float mk = Mathf.Min(maxTextW / ms.x, 0.066f / ms.y);
                mtm.characterSize = baseCs * mk;
                metaH = ms.y * mk;
                Vector3 mp = mtm.transform.localPosition;
                mp.x = 0f;
                mp.y = padY + metaH * 0.5f - plateH * 0.5f;
                mtm.transform.localPosition = mp;
            }

            ntm.text = displayName ?? string.Empty;
            Vector2 single = LocalTextSize(ntm, baseCs);
            float singleK = Mathf.Min(maxTextW / single.x, 0.130f / single.y);
            float singleH = single.y * singleK;
            float nameH;
            if (singleH < 0.090f && !string.IsNullOrEmpty(displayName) && displayName.Length >= 4)
            {
                ntm.text = ExhibitStyle.SplitBalanced(displayName, true);
                Vector2 two = LocalTextSize(ntm, baseCs);
                float k = Mathf.Min(maxTextW / two.x, 0.260f / two.y);
                ntm.characterSize = baseCs * k;
                nameH = two.y * k;
            }
            else
            {
                ntm.characterSize = baseCs * singleK;
                nameH = singleH;
            }
            Vector3 np = ntm.transform.localPosition;
            np.x = 0f;
            np.y = padY + metaH + gap + nameH * 0.5f - plateH * 0.5f;
            ntm.transform.localPosition = np;
        }

        /// <summary>查找场景固化的固定展台外壳：_Halls/Hall_&lt;id&gt;/FixedExhibitShells/ExhibitShell_&lt;exhibitId&gt;（含未激活厅）。</summary>
        public static Transform FindFixedShell(string exhibitId)
        {
            if (string.IsNullOrEmpty(exhibitId)) return null;
            GameObject hallsGo = GameObject.Find("_Halls");
            if (hallsGo == null) return null;
            Transform halls = hallsGo.transform;
            for (int i = 0; i < halls.childCount; i++)
            {
                Transform fixedRoot = halls.GetChild(i).Find("FixedExhibitShells");
                if (fixedRoot == null) continue;
                Transform shell = fixedRoot.Find("ExhibitShell_" + exhibitId);
                if (shell != null) return shell;
            }
            return null;
        }

        /// <summary>
        /// 按当前清单/展厅过滤同步固化外壳显隐：visibleIds 为 null 表示全部保留（离线/无清单），
        /// 空集合表示全部隐藏（例如后端换展预设过滤掉了这些展品）。
        /// </summary>
        void SyncFixedShells(HashSet<string> visibleIds)
        {
            GameObject hallsGo = GameObject.Find("_Halls");
            if (hallsGo == null) return;
            Transform halls = hallsGo.transform;
            for (int i = 0; i < halls.childCount; i++)
            {
                Transform fixedRoot = halls.GetChild(i).Find("FixedExhibitShells");
                if (fixedRoot == null) continue;
                for (int c = fixedRoot.childCount - 1; c >= 0; c--)
                {
                    Transform shell = fixedRoot.GetChild(c);
                    if (shell == null) continue;
                    FixedExhibitShellMarker marker = shell.GetComponent<FixedExhibitShellMarker>();
                    string id = marker != null ? marker.exhibitId : null;
                    if (string.IsNullOrEmpty(id) && shell.name.StartsWith(ShellPrefix, StringComparison.Ordinal))
                        id = shell.name.Substring(ShellPrefix.Length);
                    bool on = visibleIds == null || (!string.IsNullOrEmpty(id) && visibleIds.Contains(id));
                    if (shell.gameObject.activeSelf != on) shell.gameObject.SetActive(on);
                }
            }
        }

        void EnsureDynamicPedestalShell(ExhibitPlacementOverride placement, ExhibitDto dto, Vector3 groundPos,
            float radius, float pedH, PedestalStyle style, int displayIndex)
        {
            if (placement == null || dto == null || string.IsNullOrEmpty(dto.id)) return;
            string hallId = placement.hallId ?? "dynamic";
            Transform shellRoot;
            if (!_dynamicShellRoots.TryGetValue(hallId, out shellRoot) || shellRoot == null)
            {
                GameObject rootGo = new GameObject(DynamicShellRootPrefix + hallId);
                rootGo.transform.SetParent(transform, false);
                shellRoot = rootGo.transform;
                _dynamicShellRoots[hallId] = shellRoot;
            }
            if (!shellRoot.gameObject.activeSelf) shellRoot.gameObject.SetActive(true);

            string name = "DynamicShell_" + dto.id;
            Transform shell = shellRoot.Find(name);
            if (shell == null)
            {
                GameObject go = new GameObject(name);
                go.transform.SetParent(shellRoot, false);
                go.transform.position = groundPos;
                go.transform.rotation = Quaternion.identity;
                shell = go.transform;
                // R55：静态动态厅展台同样加物理碰撞，避免入口直行穿进展品/展台（此前恒为 false 导致穿模）。
                ExhibitPedestalBuilder.Build(shell, groundPos, radius, pedH, addColliders, style, dto.id);
                CreatePlaque(shell, groundPos, radius, pedH, dto, displayIndex);
                return;
            }
            // 复用已有静态台：刷新铭牌文字（展品名称/年代）
            Transform plaque = shell.Find("Plaque");
            if (plaque != null)
            {
                TextMesh ntm = plaque.Find("PlaqueName") != null ? plaque.Find("PlaqueName").GetComponent<TextMesh>() : null;
                TextMesh mtm = plaque.Find("PlaqueMeta") != null ? plaque.Find("PlaqueMeta").GetComponent<TextMesh>() : null;
                string displayName = string.IsNullOrEmpty(dto.name) ? dto.id : dto.name;
                if (ntm != null) ntm.text = displayName;
                if (mtm != null) mtm.text = BuildMeta(dto, displayIndex);
            }
        }

        void CreatePedestal(Transform parent, Vector3 groundPos, float radius, float height, PedestalStyle style, string exhibitId)
        {
            // 共用展台家族：圆台 / 方形阶梯台 / 宽矮鼓台 / 高脚细柱台 / 主展品华丽大展台；碰撞体合并到根节点 BoxCollider。
            ExhibitPedestalBuilder.Build(parent, groundPos, radius, height, addColliders, style, exhibitId);
        }

        // ------------------------------------------------------------------ 动态展台对象池
        string DynamicPedestalPoolKey(string hallId, string exhibitId, float radius, float height, PedestalStyle style)
        {
            return (string.IsNullOrEmpty(hallId) ? "dynamic" : hallId) + "|" +
                   (exhibitId ?? "-") + "|" + (int)style + "|" +
                   Mathf.RoundToInt(radius * 1000f) + "|" +
                   Mathf.RoundToInt(height * 1000f) + "|" +
                   (addColliders ? "1" : "0");
        }

        static string HallIdFromPedestalKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return "dynamic";
            int sep = key.IndexOf('|');
            return sep > 0 ? key.Substring(0, sep) : key;
        }

        Transform GetOrCreateDynamicPedestalPoolRoot(string hallId)
        {
            Transform root;
            if (_dynamicPedestalPoolRoots.TryGetValue(hallId, out root) && root != null) return root;
            GameObject go = new GameObject(DynamicPedestalPoolRootPrefix + hallId);
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            root = go.transform;
            _dynamicPedestalPoolRoots[hallId] = root;
            return root;
        }

        void CreateDynamicPedestal(ExhibitPlacementOverride placement, ExhibitDto dto, Transform holder,
            Vector3 groundPos, float radius, float height, PedestalStyle style)
        {
            string hallId = placement != null && !string.IsNullOrEmpty(placement.hallId) ? placement.hallId : "dynamic";
            string exhibitId = dto != null ? dto.id : null;
            string key = DynamicPedestalPoolKey(hallId, exhibitId, radius, height, style);
            Stack<GameObject> stack;
            if (_dynamicPedestalPool.TryGetValue(key, out stack))
            {
                while (stack.Count > 0)
                {
                    GameObject pooled = stack.Pop();
                    if (pooled == null) continue;
                    pooled.transform.SetParent(holder, true);
                    pooled.transform.position = groundPos;
                    pooled.transform.rotation = Quaternion.identity;
                    pooled.transform.localScale = Vector3.one;
                    if (!pooled.activeSelf) pooled.SetActive(true);
                    int count;
                    if (_dynamicPedestalPoolCounts.TryGetValue(hallId, out count))
                        _dynamicPedestalPoolCounts[hallId] = Mathf.Max(0, count - 1);
                    DynamicPedestalPoolHitCount++;
                    return;
                }
            }
            DynamicPedestalPoolMissCount++;
            GameObject created = ExhibitPedestalBuilder.Build(holder, groundPos, radius, height, addColliders, style, exhibitId);
            if (created != null) _dynamicPedestalKeys[created] = key;
        }

        void ReleaseDynamicPedestal(Transform holder)
        {
            if (holder == null) return;
            Transform pedestal = holder.Find("Pedestal");
            if (pedestal == null) return;
            GameObject go = pedestal.gameObject;
            string key;
            if (!_dynamicPedestalKeys.TryGetValue(go, out key)) return;
            ReturnDynamicPedestalToPool(go, key);
        }

        void ReturnDynamicPedestalToPool(GameObject go, string key)
        {
            if (go == null) return;
            string hallId = HallIdFromPedestalKey(key);
            int count;
            _dynamicPedestalPoolCounts.TryGetValue(hallId, out count);
            if (count >= MaxPooledDynamicPedestalsPerHall)
            {
                _dynamicPedestalKeys.Remove(go);
                Destroy(go);
                return;
            }
            Transform poolRoot = GetOrCreateDynamicPedestalPoolRoot(hallId);
            go.transform.SetParent(poolRoot, true);
            if (go.activeSelf) go.SetActive(false);
            Stack<GameObject> stack;
            if (!_dynamicPedestalPool.TryGetValue(key, out stack))
            {
                stack = new Stack<GameObject>();
                _dynamicPedestalPool[key] = stack;
            }
            stack.Push(go);
            _dynamicPedestalPoolCounts[hallId] = count + 1;
        }

        void ReclaimAllDynamicPedestals()
        {
            if (_dynamicPedestalKeys.Count == 0) return;
            var snapshot = new List<KeyValuePair<GameObject, string>>(_dynamicPedestalKeys);
            for (int i = 0; i < snapshot.Count; i++)
            {
                GameObject go = snapshot[i].Key;
                if (go == null || !go.activeSelf) continue; // 已在池中（隐藏）
                ReturnDynamicPedestalToPool(go, snapshot[i].Value);
            }
        }

        void ClearInactiveDynamicPedestalPool(string hallId)
        {
            if (string.IsNullOrEmpty(hallId)) return;
            string prefix = hallId + "|";
            Transform poolRoot;
            if (_dynamicPedestalPoolRoots.TryGetValue(hallId, out poolRoot))
            {
                if (poolRoot != null) Destroy(poolRoot.gameObject);
                _dynamicPedestalPoolRoots.Remove(hallId);
            }
            foreach (string key in new List<string>(_dynamicPedestalPool.Keys))
            {
                if (key.StartsWith(prefix, StringComparison.Ordinal)) _dynamicPedestalPool.Remove(key);
            }
            _dynamicPedestalPoolCounts.Remove(hallId);
            var drop = new List<GameObject>();
            foreach (KeyValuePair<GameObject, string> kv in _dynamicPedestalKeys)
            {
                if (kv.Key == null || (!kv.Key.activeSelf && kv.Value.StartsWith(prefix, StringComparison.Ordinal))) drop.Add(kv.Key);
            }
            for (int i = 0; i < drop.Count; i++) _dynamicPedestalKeys.Remove(drop[i]);
        }

        /// <summary>多厅缓存清理：动态厅被删除后释放其静态台根、动态展台对象池与池化对象。</summary>
        public void PruneDynamicCaches(ICollection<string> activeHallIds)
        {
            var keep = activeHallIds != null ? new HashSet<string>(activeHallIds) : new HashSet<string>();
            int removedHalls = 0;
            foreach (string hallId in new List<string>(_dynamicShellRoots.Keys))
            {
                if (keep.Contains(hallId)) continue;
                Transform root;
                if (_dynamicShellRoots.TryGetValue(hallId, out root) && root != null) Destroy(root.gameObject);
                _dynamicShellRoots.Remove(hallId);
                _dynamicShellSignatures.Remove(hallId);
                removedHalls++;
            }
            foreach (string hallId in new List<string>(_dynamicShellSignatures.Keys))
            {
                if (!keep.Contains(hallId)) _dynamicShellSignatures.Remove(hallId);
            }
            foreach (string hallId in new List<string>(_dynamicPedestalPoolRoots.Keys))
            {
                if (keep.Contains(hallId)) continue;
                ClearInactiveDynamicPedestalPool(hallId);
            }
            foreach (string hallId in new List<string>(_dynamicPedestalPoolCounts.Keys))
            {
                if (!keep.Contains(hallId)) ClearInactiveDynamicPedestalPool(hallId);
            }
            // 清掉指向已随池根销毁/已删除厅的残留映射
            var staleKeys = new List<GameObject>();
            foreach (KeyValuePair<GameObject, string> kv in _dynamicPedestalKeys)
            {
                if (kv.Key == null) { staleKeys.Add(kv.Key); continue; }
                string hallId = HallIdFromPedestalKey(kv.Value);
                if (!keep.Contains(hallId)) staleKeys.Add(kv.Key);
            }
            for (int i = 0; i < staleKeys.Count; i++) _dynamicPedestalKeys.Remove(staleKeys[i]);
            if (removedHalls > 0 || staleKeys.Count > 0)
                Nb9Log.V("[Exhibit] 动态厅缓存清理：移除厅=" + removedHalls + " 动态展台池=" + DynamicPedestalPooledCount +
                          " 命中=" + DynamicPedestalPoolHitCount + " 新建=" + DynamicPedestalPoolMissCount);
        }

        /// <summary>
        /// 展签：贴在展台正前方（-Z，朝入口方向）的斜面铭牌。
        /// 深色牌面 + 琥珀衬边 + 两行文字（名称 / 编号 · 年代 · 类型）。字号按牌宽自动缩放，
        /// 保证 19 块铭牌尺寸一致、在 2–3 m 处即可读清。
        /// </summary>
        void CreatePlaque(Transform parent, Vector3 groundPos, float radius, float height, ExhibitDto dto, int displayIndex)
        {
            string displayName = string.IsNullOrEmpty(dto.name) ? dto.id : dto.name;
            string meta = BuildMeta(dto, displayIndex);
            ExhibitPlaqueBuilder.Build(parent, groundPos, radius, height, displayName, meta, plaqueWidth, plaqueTilt);
        }

        static string BuildMeta(ExhibitDto dto, int displayIndex)
        {
            string meta = displayIndex > 0 ? displayIndex.ToString("00") : string.Empty;
            if (!string.IsNullOrEmpty(dto.era)) meta = meta.Length > 0 ? meta + " · " + dto.era : dto.era;
            if (!string.IsNullOrEmpty(dto.category)) meta = meta.Length > 0 ? meta + " · " + dto.category : dto.category;
            return meta;
        }

        /// <summary>每件展品一盏暖白聚光灯（左前上方斜照，最近一盏投柔和阴影），实际点亮数量由 Update 按距离控制；
        /// 展品默认参数见 spotlightIntensity / spotlightRange / spotlightAngle。</summary>
        void CreateSpotlight(Transform parent, Vector3 groundPos, float radius, float height, Bounds modelBounds, bool featuredMain = false)
        {
            GameObject go = new GameObject("Spot");
            go.transform.SetParent(parent, false);
            float topY = groundPos.y + height;
            float targetY = Mathf.Lerp(topY, modelBounds.max.y, 0.55f);
            Vector3 target = new Vector3(groundPos.x, targetY, groundPos.z);
            // 左前上方斜照：让展品有明暗过渡与体积感，而不是正面打平
            float side = Mathf.Max(0.42f, radius * 0.52f);
            Vector3 pos = new Vector3(groundPos.x - side, topY + 2.75f, groundPos.z - radius - 0.85f);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation((target - pos).normalized, Vector3.up);

            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = featuredMain ? Mathf.Min(70f, spotlightAngle + 5f) : spotlightAngle;
            l.range = spotlightRange;
            l.intensity = spotlightIntensity * (featuredMain ? 1.24f : 1f);
            l.color = featuredMain ? new Color(1f, 0.86f, 0.68f, 1f) : new Color(1f, 0.89f, 0.78f, 1f);
            l.shadows = LightShadows.None;
            l.shadowStrength = 0.62f;
            l.shadowBias = 0.05f;
            l.shadowNormalBias = 0.4f;
            l.shadowNearPlane = 0.2f;
            // R100：设为 ForcePixel，避免被画质 pixelLightCount 挤成顶点光（Standard/glTF PBR 不显示顶点光）
            l.renderMode = LightRenderMode.ForcePixel;
            l.enabled = false;
            _spots.Add(l);
        }

        /// <summary>
        /// 展品本体只放一个包住模型的世界对齐盒，替代逐网格 MeshCollider：
        /// 以 silver_pagoda 为例，碰撞体从 319 个降到 1 个，拾取射线与物理查询都轻量得多。
        /// </summary>
        static void AddDisplayColliders(GameObject holder, Bounds modelBounds)
        {
            GameObject hit = new GameObject("Hitbox");
            hit.transform.SetParent(holder.transform, false);
            hit.transform.position = modelBounds.center;
            hit.transform.rotation = Quaternion.identity;
            BoxCollider bc = hit.AddComponent<BoxCollider>();
            bc.size = modelBounds.size + new Vector3(0.04f, 0.04f, 0.04f);
        }

        static Bounds ComputeBounds(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        static int CountTriangles(GameObject root)
        {
            int tris = 0;
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                // 旧实现读 mesh.triangles：每次都会把整张网格的索引数组复制一份（只用于日志统计），
                // 19 件高面数模型一次性分配几十 MB 临时数组造成加载卡顿；GetIndexCount 不产生托管分配。
                Mesh mesh = filters[i].sharedMesh;
                if (mesh == null) continue;
                int subMeshes = mesh.subMeshCount;
                for (int s = 0; s < subMeshes; s++) tris += (int)(mesh.GetIndexCount(s) / 3u);
            }
            return tris;
        }
    }
}