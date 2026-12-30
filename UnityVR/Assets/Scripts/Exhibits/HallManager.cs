using System;
using System.Collections;
using System.Collections.Generic;
using NB9.AI;
using NB9.Audio;
using Museum.Preview;
using UnityEngine;
using UnityEngine.Networking;

namespace NB9.Exhibits
{
    /// <summary>
    /// 多展厅管理器（运行时自动挂到 _HallManager，不改场景文件）：
    ///   1) 启动即用内置展厅目录（离线可用）确定当前展厅，并让 ExhibitManager 只加载该展厅的展品；
    ///   2) 随后拉取后端 GET /halls 刷新目录（主题/故事线/外观/入口/展品清单）；
    ///   3) 观众走进另一个展厅边界 → 自动切换：卸载旧厅展品、只加载新厅展品，应用主题装饰与故事线；
    ///   4) AI 工具 switch_hall 或语音/文字模糊指令 → 语义判断后切换，并自动传送到目标展厅入口；
    ///   5) 切换时关闭检视/信息面板、停止 AI 移动，切换到目标厅后 Toast + 语音播报该厅介绍。
    /// </summary>
    public class HallManager : MonoBehaviour
    {
        [Header("后端接口")]
        public string baseUrl = Nb9Backend.BaseUrl;
        public string hallsPath = "/halls";
        public string dynamicHallsPath = "/dynamic-halls";
        public string dynamicHallsVersionPath = "/dynamic-halls/version";
        public bool enableDynamicHalls = true;
        public bool useDynamicVersionProbe = true;
        [Tooltip("后台保存动态展厅后，Unity 运行时自动轮询同步的间隔（秒）；0 表示关闭自动同步")]
        public float dynamicRefreshIntervalSeconds = 2.5f;
        public float requestTimeoutSeconds = 8f;

        [Header("行为")]
        public bool loadOnStart = true;
        [Tooltip("观众步行进入另一个展厅边界时自动切换并加载该厅展品")]
        public bool autoSwitchOnWalk = true;
        [Tooltip("检测观众所在展厅的间隔（秒）")]
        public float walkDetectInterval = 0.3f;
        [Tooltip("切换后等待新展厅展品首批加载完成的最长时间（秒）")]
        public float switchWaitSeconds = 25f;

        public const string HallManagerObjectName = "_HallManager";
        /// <summary>场景里静态展厅的根节点名（其下 Hall_&lt;id&gt; 挂 HallStaticMarker）。</summary>
        public const string HallStaticRootName = "_Halls";

        public static HallManager Instance { get; private set; }

        public List<HallDto> Halls { get; private set; } = new List<HallDto>();
        public HallDto Current { get; private set; }
        public int CurrentIndex { get; private set; } = -1;
        public bool IsSwitching { get; private set; }
        public bool IsReady { get { return Halls != null && Halls.Count > 0; } }
        public int HallCount { get { return Halls != null ? Halls.Count : 0; } }
        /// <summary>目录来源：builtin（内置离线）/ network（后端 GET /halls）。</summary>
        public string CatalogSource { get; private set; } = "builtin";
        /// <summary>展厅外观是否来自场景里的静态资源（_Halls）；false 表示场景未固化，运行时临时生成。</summary>
        public bool UsesStaticSceneHalls { get; private set; }
        public string Status { get; private set; } = "未初始化";

        /// <summary>展厅切换完成（previous, current）。</summary>
        public event Action<HallDto, HallDto> OnHallChanged;

        Transform _stageRoot;
        Transform _staticRoot;
        readonly Dictionary<string, GameObject> _staticHalls = new Dictionary<string, GameObject>();
        // 动态展厅（P1）：静态五厅与动态厅分开缓存，HallCatalog / AI 使用的是合并后的 Halls
        readonly List<HallDto> _baseHalls = new List<HallDto>();
        readonly List<HallDto> _dynamicHalls = new List<HallDto>();
        readonly Dictionary<string, Transform> _dynamicStages = new Dictionary<string, Transform>();
        readonly Dictionary<string, string> _dynamicStageSignatures = new Dictionary<string, string>();
        bool _staticResolved;
        bool _staticTextStyled;
        bool _facadeScreensAttached;
        float _nextWalkCheck;
        bool _initialized;
        bool _dynamicFetchInFlight;
        bool _dynamicFetchFailedOnce;
        bool _hasDynamicSnapshot;
        bool _versionProbeFailedOnce;
        int _lastDynamicVersion = -1;
        int _lastDynamicCount = -1;
        // 多轮澄清上下文：上一轮“澄清/推荐候选”给出的候选厅，用户在 3 分钟内回“第二个/就青瓷吧”可直接选中
        readonly List<HallDto> _pendingHalls = new List<HallDto>();
        float _pendingUntil;
        const float PendingChoiceSeconds = 180f;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_stageRoot != null) Destroy(_stageRoot.gameObject);
        }

        void Start()
        {
            if (loadOnStart) Initialize();
        }

        /// <summary>与 ExhibitManager 相同的自动创建机制（若 ExhibitManager 已提前创建则不会重复）。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "SampleScene") return;
            if (FindObjectOfType<HallManager>() != null) return;
            GameObject go = new GameObject(HallManagerObjectName);
            HallManager hm = go.AddComponent<HallManager>();
            hm.baseUrl = Nb9Backend.BaseUrl;
            hm.loadOnStart = true;
            Nb9Log.V("[Hall] 自动创建 " + HallManagerObjectName + "（场景 " + scene.name + "）");
        }

        // ------------------------------------------------------------------ 初始化
        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            HallCatalogResponse builtin = HallCatalog.Builtin();
            ApplyCatalog(builtin.halls, true);
            HallDto start = ResolveStartHall(builtin.default_hall);
            if (start != null)
            {
                Current = start;
                CurrentIndex = IndexOf(start.id);
                ApplyExhibits(start);
                BuildStage(start);
                ApplyEnvironment(start);
                Status = "已在「" + start.name + "」（内置目录）";
                Nb9Log.V("[Hall] 初始化：默认展厅=" + start.name + "（" + start.id + "）展品=" + start.ExhibitCount() + " 来源=builtin");
            }
            StartCoroutine(FetchCatalogRoutine());
            if (enableDynamicHalls)
            {
                StartCoroutine(FetchDynamicHallsRoutine());
                if (dynamicRefreshIntervalSeconds > 0.1f) StartCoroutine(PollDynamicHallsRoutine());
            }
        }

        IEnumerator PollDynamicHallsRoutine()
        {
            while (enableDynamicHalls)
            {
                yield return new WaitForSecondsRealtime(Mathf.Max(0.5f, dynamicRefreshIntervalSeconds));
                if (_dynamicFetchInFlight) continue;
                // 多厅优化：先请求轻量版本探针（仅 version/hall_count），未变化就不下载完整动态厅配置；
                // 探针不可用（旧版后端/网络失败）时自动退回完整拉取，行为与旧版一致。
                if (useDynamicVersionProbe && _hasDynamicSnapshot)
                {
                    string probeUrl = (baseUrl ?? string.Empty).TrimEnd('/') + dynamicHallsVersionPath;
                    bool probeOk = false;
                    bool unchanged = false;
                    using (UnityWebRequest req = UnityWebRequest.Get(probeUrl))
                    {
                        req.timeout = Mathf.Max(3, Mathf.RoundToInt(requestTimeoutSeconds));
                        yield return req.SendWebRequest();
                        if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                        {
                            try
                            {
                                DynamicHallsVersionResponse ver = JsonUtility.FromJson<DynamicHallsVersionResponse>(req.downloadHandler.text);
                                if (ver != null && ver.version > 0)
                                {
                                    probeOk = true;
                                    unchanged = ver.version == _lastDynamicVersion && ver.hall_count == _lastDynamicCount;
                                    if (!unchanged)
                                        Nb9Log.V("[DynamicHall] 版本探针检测到变化 v" + _lastDynamicVersion + "→v" + ver.version + "，拉取完整配置");
                                }
                            }
                            catch (Exception ex)
                            {
                                if (!_versionProbeFailedOnce) Debug.LogWarning("[DynamicHall] 版本探针 JSON 解析失败：" + ex.Message);
                            }
                        }
                        else if (!_versionProbeFailedOnce)
                        {
                            Nb9Log.V("[DynamicHall] 版本探针不可用（" + req.error + "，HTTP " + req.responseCode + "），回退完整轮询");
                        }
                    }
                    if (probeOk) _versionProbeFailedOnce = false;
                    else _versionProbeFailedOnce = true;
                    if (probeOk && unchanged) continue;
                }
                yield return FetchDynamicHallsRoutine();
            }
        }

        IEnumerator FetchCatalogRoutine()
        {
            string url = (baseUrl ?? string.Empty).TrimEnd('/') + hallsPath;
            string json = null;
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = Mathf.Max(3, Mathf.RoundToInt(requestTimeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200) json = req.downloadHandler.text;
                else Debug.LogWarning("[Hall] 拉取展厅目录失败（" + req.error + "，HTTP " + req.responseCode + "），继续使用内置目录");
            }
            if (string.IsNullOrEmpty(json)) { Status = "离线：使用内置展厅目录"; yield break; }

            HallCatalogResponse resp = null;
            try { resp = JsonUtility.FromJson<HallCatalogResponse>(json); }
            catch (Exception ex) { Debug.LogWarning("[Hall] 展厅目录 JSON 解析失败：" + ex.Message); }
            if (resp == null || resp.halls == null || resp.halls.Count == 0)
            {
                Debug.LogWarning("[Hall] 展厅目录为空，继续使用内置目录");
                yield break;
            }

            string prevId = Current != null ? Current.id : null;
            string prevSignature = prevId != null ? ExhibitSignature(Current) : string.Empty;
            ApplyCatalog(resp.halls, false);
            CatalogSource = "network";
            if (string.IsNullOrEmpty(resp.default_hall)) resp.default_hall = resp.halls[0].id;
            Nb9Log.V("[Hall] 展厅目录已刷新：version=" + resp.version + " 共 " + resp.halls.Count + " 厅 source=network");

            HallDto next = FindById(prevId);
            if (next == null)
            {
                next = ResolveStartHall(resp.default_hall);
                if (next != null)
                {
                    Current = next;
                    CurrentIndex = IndexOf(next.id);
                    ApplyExhibits(next);
                    BuildStage(next);
                    ApplyEnvironment(next);
                }
                Status = next != null ? "已在「" + next.name + "」" : Status;
                yield break;
            }

            // 同 id：如果展品清单或外观有变化，重新应用
            Current = next;
            CurrentIndex = IndexOf(next.id);
            if (ExhibitSignature(next) != prevSignature)
            {
                Nb9Log.V("[Hall] 展厅展品清单已更新，重新加载「" + next.name + "」");
                ApplyExhibits(next);
            }
            BuildStage(next);
            ApplyEnvironment(next);
            Status = "已在「" + next.name + "」";
        }

        void ApplyCatalog(List<HallDto> halls, bool fromBuiltin)
        {
            if (halls == null || halls.Count == 0) return;
            _baseHalls.Clear();
            _baseHalls.AddRange(halls);
            CombineHalls();
            if (fromBuiltin) CatalogSource = "builtin";
        }

        void CombineHalls()
        {
            var all = new List<HallDto>(_baseHalls.Count + _dynamicHalls.Count);
            var seen = new HashSet<string>();
            for (int i = 0; i < _baseHalls.Count; i++)
            {
                HallDto h = _baseHalls[i];
                if (h == null || string.IsNullOrEmpty(h.id) || !seen.Add(h.id)) continue;
                h.is_dynamic = false;
                all.Add(h);
            }
            for (int i = 0; i < _dynamicHalls.Count; i++)
            {
                HallDto h = _dynamicHalls[i];
                if (h == null || string.IsNullOrEmpty(h.id) || !seen.Add(h.id)) continue;
                h.is_dynamic = true;
                all.Add(h);
            }
            if (all.Count == 0) return;
            Halls = all;
            HallCatalog.SetActive(Halls);
        }

        IEnumerator FetchDynamicHallsRoutine()
        {
            if (!enableDynamicHalls || _dynamicFetchInFlight) yield break;
            _dynamicFetchInFlight = true;
            yield return FetchDynamicHallsOnce();
            _dynamicFetchInFlight = false;
        }

        IEnumerator FetchDynamicHallsOnce()
        {
            string url = (baseUrl ?? string.Empty).TrimEnd('/') + dynamicHallsPath;
            string json = null;
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = Mathf.Max(3, Mathf.RoundToInt(requestTimeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    json = req.downloadHandler.text;
                    _dynamicFetchFailedOnce = false;
                }
                else if (!_dynamicFetchFailedOnce)
                {
                    _dynamicFetchFailedOnce = true;
                    Nb9Log.V("[DynamicHall] 拉取动态展厅失败（" + req.error + "，HTTP " + req.responseCode + "），仅使用默认展厅");
                }
            }
            if (string.IsNullOrEmpty(json)) yield break;

            DynamicHallsResponse resp = null;
            try { resp = JsonUtility.FromJson<DynamicHallsResponse>(json); }
            catch (Exception ex) { Debug.LogWarning("[DynamicHall] 动态展厅 JSON 解析失败：" + ex.Message); }
            if (resp == null || resp.halls == null)
            {
                Debug.LogWarning("[DynamicHall] 动态展厅目录为空/非法，仅使用默认展厅");
                yield break;
            }

            HallDto prevCurrent = Current;
            string prevId = Current != null ? Current.id : null;
            string prevLayoutSig = prevCurrent != null ? ExhibitLayoutSignature(prevCurrent) : string.Empty;
            string prevStorySig = prevCurrent != null ? ExhibitStorySignature(prevCurrent) : string.Empty;
            string prevVisualSig = prevCurrent != null ? DynamicStageVisualSignature(prevCurrent) : string.Empty;
            string prevStageSig = prevCurrent != null ? DynamicStageSignature(prevCurrent) : string.Empty;
            _dynamicHalls.Clear();
            var activeDynamicIds = new HashSet<string>();
            for (int i = 0; i < resp.halls.Count; i++)
            {
                HallDto hall = resp.halls[i];
                if (hall == null || string.IsNullOrEmpty(hall.id)) continue;
                ApplyDynamicWorld(hall, i);
                _dynamicHalls.Add(hall);
                activeDynamicIds.Add(hall.id);
            }
            CombineHalls();
            // 多厅优化：清理已删除动态厅的舞台根/静态展台缓存/动态展台对象池，避免多轮增删后残留占用内存与遍历开销
            PruneDynamicStagesAndCaches(activeDynamicIds);
            bool dynamicCatalogChanged = resp.version != _lastDynamicVersion || _dynamicHalls.Count != _lastDynamicCount;
            _lastDynamicVersion = resp.version;
            _lastDynamicCount = _dynamicHalls.Count;
            _hasDynamicSnapshot = true;
            if (dynamicCatalogChanged)
            {
                Nb9Log.V("[DynamicHall] 动态展厅目录已同步：version=" + resp.version + " 共 " + _dynamicHalls.Count + " 厅；总展厅=" + HallCount);
            }

            HallDto next = FindById(prevId);
            if (next != null && prevCurrent != null && next.id == prevCurrent.id)
            {
                Current = next;
                CurrentIndex = IndexOf(next.id);
                if (next.is_dynamic)
                {
                    bool layoutChanged = prevLayoutSig != ExhibitLayoutSignature(next);
                    bool storyChanged = prevStorySig != ExhibitStorySignature(next);
                    bool visualChanged = prevVisualSig != DynamicStageVisualSignature(next);
                    bool stageSigChanged = prevStageSig != DynamicStageSignature(next);
                    Transform stage;
                    string stageSig;
                    bool stageReady = _dynamicStages.TryGetValue(next.id, out stage) && stage != null &&
                                      stage.gameObject.activeSelf &&
                                      _dynamicStageSignatures.TryGetValue(next.id, out stageSig);
                    if (layoutChanged)
                    {
                        Nb9Log.V("[DynamicHall] 当前动态厅布局/配音已更新，实时刷新「" + next.name + "」");
                        ApplyExhibits(next);
                        BuildStage(next);
                        ApplyEnvironment(next);
                    }
                    else if (visualChanged)
                    {
                        Nb9Log.V("[DynamicHall] 当前动态厅外观配置已更新，重建舞台「" + next.name + "」");
                        if (storyChanged) ApplyDynamicStoryTextsOnly(next);
                        BuildStage(next);
                        ApplyEnvironment(next);
                    }
                    else
                    {
                        // 仅文案变化：原地刷新展品故事与名牌/故事牌，不重建厅壳、不重启加载模型。
                        if (storyChanged) ApplyDynamicStoryTextsOnly(next);
                        if (stageReady && stageSigChanged)
                        {
                            if (HallSignage.RefreshTexts(stage, next, CurrentIndex, HallCount))
                            {
                                _dynamicStageSignatures[next.id] = DynamicStageSignature(next);
                                Nb9Log.V("[DynamicHall] 当前动态厅文案已原地刷新（不重建厅壳/不重载模型）「" + next.name + "」");
                            }
                            else
                            {
                                BuildStage(next);
                            }
                        }
                        else if (!stageReady)
                        {
                            BuildStage(next);
                        }
                    }
                }
            }
            else if (Current == null && next != null)
            {
                Current = next;
                CurrentIndex = IndexOf(next.id);
                ApplyExhibits(next);
                BuildStage(next);
                ApplyEnvironment(next);
            }
            else if (next == null && prevId != null)
            {
                // 正在观看的动态厅被后台删除：回退到默认常设厅并传送到入口
                HallDto fallback = _baseHalls.Count > 0 ? FindById(_baseHalls[0].id) : (Halls.Count > 0 ? Halls[0] : null);
                if (fallback != null)
                {
                    Current = fallback;
                    CurrentIndex = IndexOf(fallback.id);
                    ApplyExhibits(fallback);
                    BuildStage(fallback);
                    ApplyEnvironment(fallback);
                    TeleportToEntry(fallback);
                    Status = "已在「" + fallback.name + "」";
                    Nb9Log.V("[DynamicHall] 当前展厅 " + prevId + " 已被删除，回退到「" + fallback.name + "」");
                }
            }
            if (Current != null) Status = "已在「" + Current.name + "」";
        }

        void ApplyDynamicWorld(HallDto hall, int dynamicIndex)
        {
            if (hall == null) return;
            Vector3 origin = DynamicHallBuilder.OriginForIndex(dynamicIndex);
            hall.is_dynamic = true;
            hall.dynamic_origin_x = origin.x;
            hall.dynamic_origin_z = origin.z;
            hall.dynamic_floor_y = origin.y;
            if (hall.entry != null)
            {
                hall.entry.x += origin.x;
                hall.entry.z += origin.z;
                hall.entry.y = origin.y + 0.06f;
            }
            if (hall.bounds != null)
            {
                hall.bounds.min_x += origin.x;
                hall.bounds.max_x += origin.x;
                hall.bounds.min_z += origin.z;
                hall.bounds.max_z += origin.z;
            }
            if (hall.exhibit_ids == null || hall.exhibit_ids.Length == 0)
            {
                var ids = new List<string>();
                if (hall.layout != null)
                {
                    for (int i = 0; i < hall.layout.Count; i++)
                    {
                        DynamicHallLayoutItemDto item = hall.layout[i];
                        if (item != null && !string.IsNullOrEmpty(item.exhibit_id)) ids.Add(item.exhibit_id);
                    }
                }
                hall.exhibit_ids = ids.ToArray();
                hall.exhibit_count = ids.Count;
            }
            if (hall.exhibits == null)
            {
                var refs = new List<HallExhibitRef>();
                if (hall.layout != null)
                {
                    for (int i = 0; i < hall.layout.Count; i++)
                    {
                        DynamicHallLayoutItemDto item = hall.layout[i];
                        if (item == null || string.IsNullOrEmpty(item.exhibit_id)) continue;
                        refs.Add(new HallExhibitRef { id = item.exhibit_id, name = string.IsNullOrEmpty(item.exhibit_name) ? item.exhibit_id : item.exhibit_name });
                    }
                }
                hall.exhibits = refs;
            }
            if (string.IsNullOrEmpty(hall.intro)) hall.intro = hall.theme;
        }

        static PedestalStyle ParsePedestalStyle(string raw)
        {
            PedestalStyle style;
            if (!string.IsNullOrEmpty(raw) && Enum.TryParse(raw, true, out style)) return style;
            return PedestalStyle.RoundClassic;
        }

        Dictionary<string, ExhibitPlacementOverride> BuildDynamicPlacements(HallDto hall)
        {
            var map = new Dictionary<string, ExhibitPlacementOverride>();
            if (hall == null || !hall.is_dynamic || hall.layout == null) return map;
            for (int i = 0; i < hall.layout.Count; i++)
            {
                DynamicHallLayoutItemDto item = hall.layout[i];
                if (item == null || string.IsNullOrEmpty(item.exhibit_id) || item.position == null) continue;
                string mode = item.pedestal_mode;
                if (string.IsNullOrEmpty(mode)) mode = string.IsNullOrEmpty(hall.default_pedestal_mode) ? "static" : hall.default_pedestal_mode;
                var ov = new ExhibitPlacementOverride
                {
                    hallId = hall.id,
                    exhibitId = item.exhibit_id,
                    worldPosition = new Vector3(hall.dynamic_origin_x + item.position.x, hall.dynamic_floor_y, hall.dynamic_origin_z + item.position.z),
                    rotationY = item.rotation_y,
                    scaleMultiplier = item.scale > 0.01f ? item.scale : 1f,
                    pedestalMode = mode,
                    pedestalStyle = ParsePedestalStyle(item.pedestal_style),
                    pedestalRadius = item.pedestal_radius,
                    pedestalHeight = item.pedestal_height,
                    featured = item.featured,
                    storyTitle = item.story_title,
                    story = item.story,
                    voiceoverId = item.voiceover_id,
                };
                map[item.exhibit_id] = ov;
            }
            return map;
        }

        /// <summary>展品布局/台型/配音签名（不含故事文案；文案变化可原地刷新，不重载模型）。</summary>
        static string ExhibitLayoutSignature(HallDto hall)
        {
            if (hall == null || hall.exhibit_ids == null) return string.Empty;
            string sig = hall.id + ":" + string.Join(",", hall.exhibit_ids);
            if (hall.is_dynamic && hall.layout != null)
            {
                var sb = new System.Text.StringBuilder(sig);
                for (int i = 0; i < hall.layout.Count; i++)
                {
                    DynamicHallLayoutItemDto it = hall.layout[i];
                    if (it == null || it.position == null) continue;
                    sb.Append('|').Append(it.exhibit_id).Append('@')
                      .Append(it.position.x.ToString("F2")).Append(',')
                      .Append(it.position.z.ToString("F2")).Append(',')
                      .Append(it.rotation_y.ToString("F1")).Append(',')
                      .Append(it.scale.ToString("F2")).Append(',')
                      .Append(it.pedestal_mode).Append(',')
                      .Append(it.pedestal_style).Append(',')
                      .Append(it.pedestal_radius.ToString("F2")).Append(',')
                      .Append(it.pedestal_height.ToString("F2")).Append(',')
                      .Append(it.featured ? "1" : "0").Append(',')
                      .Append(it.voiceover_id);
                }
                return sb.ToString();
            }
            return sig;
        }

        /// <summary>展品故事文案签名（仅用于判断是否需要原地刷新标签/故事）。</summary>
        static string ExhibitStorySignature(HallDto hall)
        {
            if (hall == null || hall.exhibit_ids == null || !hall.is_dynamic || hall.layout == null) return string.Empty;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < hall.layout.Count; i++)
            {
                DynamicHallLayoutItemDto it = hall.layout[i];
                if (it == null) continue;
                sb.Append('|').Append(it.exhibit_id).Append('@').Append(it.story_title).Append(',').Append(it.story);
            }
            return sb.ToString();
        }

        static string ExhibitSignature(HallDto hall)
        {
            return ExhibitLayoutSignature(hall) + "||" + ExhibitStorySignature(hall);
        }

        void ApplyDynamicStoryTextsOnly(HallDto hall)
        {
            ExhibitManager em = ExhibitManager.Instance != null ? ExhibitManager.Instance : FindObjectOfType<ExhibitManager>();
            if (em != null) em.UpdateDynamicStoryTexts(hall);
        }

        HallDto ResolveStartHall(string defaultHallId)
        {
            Vector3 p = PlayerPosition();
            HallDto inside = FindHallAt(p.x, p.z, p.y);
            if (inside != null) return inside;
            HallDto def = FindById(defaultHallId);
            if (def != null) return def;
            return IsReady ? Halls[0] : null;
        }

        public HallDto FindById(string hallId)
        {
            return HallCatalog.Find(Halls, hallId);
        }

        public bool TryGetHall(string hallId, out HallDto hall)
        {
            hall = FindById(hallId);
            return hall != null;
        }

        int IndexOf(string hallId)
        {
            if (Halls == null || string.IsNullOrEmpty(hallId)) return -1;
            for (int i = 0; i < Halls.Count; i++)
            {
                if (Halls[i] != null && Halls[i].id == hallId) return i;
            }
            return -1;
        }

        /// <summary>坐标落在哪个展厅边界内（按玩家高度区分一层/二层，多厅重叠时取中心最近的）。</summary>
        public HallDto FindHallAt(float x, float z, float y = float.NaN)
        {
            if (Halls == null) return null;
            if (float.IsNaN(y)) y = PlayerPosition().y;
            bool atUpper = y > 6f;
            HallDto best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < Halls.Count; i++)
            {
                HallDto h = Halls[i];
                if (h == null || h.bounds == null || !h.bounds.Contains(x, z)) continue;
                bool hallUpper = h.entry != null && h.entry.y > 6f;
                if (hallUpper != atUpper) continue;
                Vector3 c = h.bounds.Center();
                float dx = x - c.x, dz = z - c.z;
                float d = dx * dx + dz * dz;
                if (d < bestDist) { bestDist = d; best = h; }
            }
            return best;
        }

        Vector3 PlayerPosition()
        {
            FirstPersonController controller = FindController();
            if (controller != null) return controller.transform.position;
            GameObject player = GameObject.Find("_VR_Player");
            if (player != null) return player.transform.position;
            return Vector3.zero;
        }

        static FirstPersonController FindController()
        {
            if (RuntimeAiManager.Instance != null && RuntimeAiManager.Instance.Controller != null) return RuntimeAiManager.Instance.Controller;
            return FindObjectOfType<FirstPersonController>();
        }

        // ------------------------------------------------------------------ 步行探测
        void Update()
        {
            if (!IsReady || IsSwitching || !autoSwitchOnWalk) return;
            if (Time.unscaledTime < _nextWalkCheck) return;
            _nextWalkCheck = Time.unscaledTime + Mathf.Max(0.1f, walkDetectInterval);
            if (Current == null) return;
            Vector3 p = PlayerPosition();
            HallDto inside = FindHallAt(p.x, p.z, p.y);
            if (inside == null || inside.id == Current.id) return;
            Nb9Log.V("[Hall] 观众走进「" + inside.name + "」边界 → 自动切换并按需加载");
            StartCoroutine(SwitchRoutine(inside, false, true, "进入「" + inside.name + "」：" + GuidedIntro(inside), "walk"));
        }

        // ------------------------------------------------------------------ 切换（AI 工具 / 模糊指令调用）
        /// <summary>
        /// 切换到指定展厅：卸载旧厅展品、只加载目标厅展品、应用主题装饰与故事线，teleport=true 时把玩家定位到该厅入口。
        /// 返回 false 时 errorCode 为 HALL_UNAVAILABLE / HALL_NOT_FOUND / HALL_SWITCH_BUSY。
        /// </summary>
        public bool SwitchHall(string hallId, bool teleport, out HallDto hall, out string errorCode, out string errorMessage)
        {
            hall = null; errorCode = null; errorMessage = null;
            if (!IsReady) { errorCode = "HALL_UNAVAILABLE"; errorMessage = "展厅目录尚未就绪"; return false; }
            HallDto target = FindById(hallId);
            if (target == null) { errorCode = "HALL_NOT_FOUND"; errorMessage = "展厅不在目录中：" + hallId; return false; }
            if (IsSwitching) { errorCode = "HALL_SWITCH_BUSY"; errorMessage = "正在切换展厅，请稍候"; return false; }
            hall = target;
            string reply = "好的，带您去「" + target.name + "」：" + GuidedIntro(target);
            StartCoroutine(SwitchRoutine(target, teleport, true, reply, "tool"));
            return true;
        }

        static string GuidedIntro(HallDto hall)
        {
            if (hall == null) return string.Empty;
            string text = string.IsNullOrEmpty(hall.intro) ? hall.theme : hall.intro;
            if (!string.IsNullOrEmpty(hall.question)) text += " 本章问题：" + hall.question;
            return text;
        }

        IEnumerator SwitchRoutine(HallDto target, bool teleport, bool announce, string reply, string source)
        {
            if (target == null) yield break;
            IsSwitching = true;
            ClearPendingChoices();
            HallDto previous = Current;
            PrepareForSwitch();

            Current = target;
            CurrentIndex = IndexOf(target.id);
            ApplyExhibits(target);
            BuildStage(target);
            bool teleported = teleport && TeleportToEntry(target);
            ApplyEnvironment(target);
            Status = "正在进入「" + target.name + "」…";

            ExhibitWorldUI.Toast(target.name + " · " + target.theme, 2.6f);
            if (announce && !string.IsNullOrEmpty(reply))
            {
                PresentReply(reply, true, source == "walk" || source == "intent");
            }
            try { if (OnHallChanged != null) OnHallChanged(previous, target); }
            catch (Exception ex) { Debug.LogWarning("[Hall] OnHallChanged 回调异常：" + ex.Message); }

            Nb9Log.V("[Hall] 切换展厅 " + (previous != null ? previous.id : "(none)") + " → " + target.id +
                      " 展品=" + target.ExhibitCount() + " teleport=" + teleported + " source=" + source);

            ExhibitManager em = ExhibitManager.Instance != null ? ExhibitManager.Instance : FindObjectOfType<ExhibitManager>();
            float t0 = Time.realtimeSinceStartup;
            float limit = Mathf.Max(3f, switchWaitSeconds);
            // 等新展厅首批展品加载完成（ExhibitManager 会先结束旧厅加载再按新过滤重新加载）
            yield return null;
            while (em != null && em.IsRunning && Time.realtimeSinceStartup - t0 < limit) yield return null;
            yield return null;

            ApplyEnvironment(target);
            Status = "已在「" + target.name + "」";
            IsSwitching = false;
            _nextWalkCheck = Time.unscaledTime + 0.4f;
            Nb9Log.V("[Hall] 已进入「" + target.name + "」展品加载=" + (em != null ? em.LoadedCount + "/" + em.TotalCount : "n/a") +
                      " 耗时=" + (Time.realtimeSinceStartup - t0).ToString("F1") + "s");
        }

        void PrepareForSwitch()
        {
            try
            {
                RuntimeAiManager ai = RuntimeAiManager.Instance != null ? RuntimeAiManager.Instance : FindObjectOfType<RuntimeAiManager>();
                if (ai != null && ai.IsAiMoving) ai.StopAiMove("switch_hall");
                ExhibitInfoPanel panel = FindObjectOfType<ExhibitInfoPanel>();
                if (panel != null && panel.IsShown) panel.Hide(false);
                ExhibitInspectController inspect = FindObjectOfType<ExhibitInspectController>();
                if (inspect != null && inspect.IsInspecting) inspect.End();
                ExhibitDisassemblyController dis = FindObjectOfType<ExhibitDisassemblyController>();
                if (dis != null && dis.IsEngaged) dis.End();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Hall] 切换前收尾异常（不影响切换）：" + ex.Message);
            }
        }

        void ApplyExhibits(HallDto hall)
        {
            ExhibitManager em = ExhibitManager.Instance != null ? ExhibitManager.Instance : FindObjectOfType<ExhibitManager>();
            if (em == null || hall == null) return;
            if (hall.is_dynamic)
            {
                em.SetHallFilterWithPlacements(hall.id, hall.exhibit_ids, BuildDynamicPlacements(hall), true);
            }
            else
            {
                em.SetHallFilter(hall.id, hall.exhibit_ids, true);
            }
        }

        void BuildStage(HallDto hall)
        {
            if (hall == null) return;
            if (hall.is_dynamic)
            {
                UsesStaticSceneHalls = false;
                Transform staticRootForDynamic = ResolveStaticRoot();
                if (staticRootForDynamic != null)
                {
                    foreach (KeyValuePair<string, GameObject> kv in _staticHalls)
                    {
                        if (kv.Value != null && kv.Value.activeSelf) kv.Value.SetActive(false);
                    }
                }
                if (_stageRoot != null) { Destroy(_stageRoot.gameObject); _stageRoot = null; }
                ActivateDynamicStage(hall);
                return;
            }
            DeactivateDynamicStages();
            // 优先使用场景里预先生成并保存的静态展厅（_Halls）：只切换激活状态，运行时不再创建装饰
            Transform staticRoot = ResolveStaticRoot();
            if (staticRoot != null && ActivateStaticHall(staticRoot, hall.id))
            {
                UsesStaticSceneHalls = true;
                if (_stageRoot != null) { Destroy(_stageRoot.gameObject); _stageRoot = null; }
                Nb9Log.V("[Hall] 静态展厅已切换：" + hall.name + "（" + hall.id + "）");
                return;
            }

            // 兼容回退：场景尚未固化该展厅时，才在运行时临时生成外观
            UsesStaticSceneHalls = false;
            if (staticRoot != null)
            {
                foreach (KeyValuePair<string, GameObject> kv in _staticHalls)
                {
                    if (kv.Value != null && kv.Value.activeSelf) kv.Value.SetActive(false);
                }
            }
            if (_stageRoot != null) { Destroy(_stageRoot.gameObject); _stageRoot = null; }
            try { _stageRoot = HallSignage.Build(transform, hall, Mathf.Max(0, CurrentIndex), Mathf.Max(1, HallCount)); }
            catch (Exception ex) { Debug.LogWarning("[Hall] 生成展厅外观失败（不影响展品）：" + ex.Message); }
        }

        void PruneDynamicStagesAndCaches(HashSet<string> activeDynamicIds)
        {
            var stale = new List<string>();
            foreach (KeyValuePair<string, Transform> kv in _dynamicStages)
            {
                if (kv.Value == null || activeDynamicIds == null || !activeDynamicIds.Contains(kv.Key)) stale.Add(kv.Key);
            }
            for (int i = 0; i < stale.Count; i++)
            {
                Transform root;
                if (_dynamicStages.TryGetValue(stale[i], out root) && root != null) Destroy(root.gameObject);
                _dynamicStages.Remove(stale[i]);
                _dynamicStageSignatures.Remove(stale[i]);
            }
            foreach (string id in new List<string>(_dynamicStageSignatures.Keys))
            {
                if (activeDynamicIds == null || !activeDynamicIds.Contains(id)) _dynamicStageSignatures.Remove(id);
            }
            if (stale.Count > 0) Nb9Log.V("[DynamicHall] 已清理 " + stale.Count + " 个失效动态厅舞台");
            ExhibitManager em = ExhibitManager.Instance != null ? ExhibitManager.Instance : FindObjectOfType<ExhibitManager>();
            if (em != null) em.PruneDynamicCaches(activeDynamicIds);
        }

        void DeactivateDynamicStages()
        {
            foreach (KeyValuePair<string, Transform> kv in _dynamicStages)
            {
                if (kv.Value != null && kv.Value.gameObject.activeSelf) kv.Value.gameObject.SetActive(false);
            }
        }

        /// <summary>动态厅舞台几何/配色签名（不含任意文案；文案变化无需重建厅壳）。</summary>
        static string DynamicStageVisualSignature(HallDto hall)
        {
            if (hall == null) return string.Empty;
            return hall.id + "|" + hall.color + "|" + hall.ambient + "|" + hall.fog + "|" + hall.floor_color + "|" +
                   (hall.entry != null ? hall.entry.x.ToString("F2") + "," + hall.entry.y.ToString("F2") + "," + hall.entry.z.ToString("F2") + "," + hall.entry.yaw.ToString("F1") : "") + "|" +
                   (hall.bounds != null ? hall.bounds.min_x.ToString("F2") + "," + hall.bounds.max_x.ToString("F2") + "," + hall.bounds.min_z.ToString("F2") + "," + hall.bounds.max_z.ToString("F2") : "");
        }

        static string DynamicStageSignature(HallDto hall)
        {
            if (hall == null) return string.Empty;
            return ExhibitSignature(hall) + "|" + DynamicStageVisualSignature(hall) + "|" + hall.name + "|" + hall.theme + "|" +
                   hall.story_title + "|" + hall.storyline;
        }

        void ActivateDynamicStage(HallDto hall)
        {
            if (hall == null) return;
            foreach (KeyValuePair<string, Transform> kv in _dynamicStages)
            {
                if (kv.Value == null) continue;
                bool on = kv.Key == hall.id;
                if (kv.Value.gameObject.activeSelf != on) kv.Value.gameObject.SetActive(on);
            }
            string sig = DynamicStageSignature(hall);
            Transform root;
            if (_dynamicStages.TryGetValue(hall.id, out root) && root != null)
            {
                string oldSig;
                if (_dynamicStageSignatures.TryGetValue(hall.id, out oldSig) && oldSig != sig)
                {
                    Destroy(root.gameObject);
                    root = null;
                }
            }
            if (root == null)
            {
                try
                {
                    root = DynamicHallBuilder.Build(transform, hall, Mathf.Max(0, CurrentIndex), Mathf.Max(1, HallCount));
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[DynamicHall] 搭建动态展厅失败：" + ex.Message);
                }
                if (root != null)
                {
                    _dynamicStages[hall.id] = root;
                    _dynamicStageSignatures[hall.id] = sig;
                }
            }
            if (root != null && !root.gameObject.activeSelf) root.gameObject.SetActive(true);
        }

        /// <summary>在场景根节点里查找静态展厅根 _Halls（含未激活子节点），按 HallStaticMarker.hallId 建立映射。</summary>
        Transform ResolveStaticRoot()
        {
            if (_staticResolved) return _staticRoot;
            _staticResolved = true;
            _staticRoot = null;
            _staticHalls.Clear();
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.IsValid()) return null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].name == HallStaticRootName) { _staticRoot = roots[i].transform; break; }
            }
            if (_staticRoot == null) return null;

            HallStaticMarker[] markers = _staticRoot.GetComponentsInChildren<HallStaticMarker>(true);
            for (int i = 0; i < markers.Length; i++)
            {
                HallStaticMarker m = markers[i];
                if (m == null || string.IsNullOrEmpty(m.hallId) || m.gameObject == _staticRoot.gameObject) continue;
                if (!_staticHalls.ContainsKey(m.hallId)) _staticHalls[m.hallId] = m.gameObject;
            }
            if (_staticHalls.Count == 0)
            {
                // 兜底：按 Hall_<id> 命名识别
                for (int i = 0; i < _staticRoot.childCount; i++)
                {
                    Transform c = _staticRoot.GetChild(i);
                    if (c != null && c.name.StartsWith("Hall_"))
                    {
                        string id = c.name.Substring(5);
                        if (!string.IsNullOrEmpty(id) && !_staticHalls.ContainsKey(id)) _staticHalls[id] = c.gameObject;
                    }
                }
            }
            Nb9Log.V("[Hall] 检测到场景静态展厅根 " + HallStaticRootName + "，共 " + _staticHalls.Count + " 个展厅");
            return _staticRoot;
        }

        bool ActivateStaticHall(Transform staticRoot, string hallId)
        {
            if (staticRoot == null || string.IsNullOrEmpty(hallId)) return false;
            GameObject target;
            if (!_staticHalls.TryGetValue(hallId, out target) || target == null) return false;
            foreach (KeyValuePair<string, GameObject> kv in _staticHalls)
            {
                if (kv.Value == null) continue;
                bool on = kv.Key == hallId;
                if (kv.Value.activeSelf != on) kv.Value.SetActive(on);
            }
            EnsureStaticTextStyle(staticRoot);
            TryAttachStaticHallScreen(target, hallId);
            return true;
        }

        /// <summary>静态厅场景已固化，运行时把主题电子屏挂到名牌同侧墙更深处（无视频时显示静态占位）。</summary>
        void TryAttachStaticHallScreen(GameObject hallRoot, string hallId)
        {
            if (hallRoot == null || string.IsNullOrEmpty(hallId)) return;
            string screenId = HallSignage.ScreenIdForHall(hallId);
            if (string.IsNullOrEmpty(screenId)) return;
            Transform titleBoard = hallRoot.transform.Find("HallTitleBoard");
            if (titleBoard == null) return;
            NB9.Screens.ScreenManager screens = FindObjectOfType<NB9.Screens.ScreenManager>();
            if (screens == null)
            {
                GameObject smGo = new GameObject(NB9.Screens.ScreenManager.ObjectName);
                screens = smGo.AddComponent<NB9.Screens.ScreenManager>();
                screens.baseUrl = Nb9Backend.BaseUrl;
                screens.loadOnStart = true;
            }
            if (screens == null) return;
            Vector3 pos = titleBoard.position + Vector3.forward * 3.6f;
            pos.y = titleBoard.position.y + 1.92f;
            screens.EnsureScreen(screenId, pos, 90f, hallRoot.transform);
            TryAttachFacadeScreens(screens);
        }

        /// <summary>入口立面挂「瓦爿墙拆解屏」，并在入口大厅两侧隔墙挂「大厅主屏」「公共同步屏」；父级为常驻 ScreenManager，不随切厅销毁。</summary>
        void TryAttachFacadeScreens(NB9.Screens.ScreenManager screens)
        {
            if (_facadeScreensAttached || screens == null) return;
            _facadeScreensAttached = true;
            // 入口大厅南侧墙面（z=-59，朝南面向入口广场）：左·瓦爿墙拆解屏、中·大厅主屏、右·公共同步屏
            screens.EnsureScreen("screen_wall", new Vector3(-11f, 1.35f, -59.18f), 0f, null);
            screens.EnsureScreen("screen_lobby", new Vector3(0f, 1.55f, -59.18f), 0f, null);
            screens.EnsureScreen("screen_sync", new Vector3(11f, 1.55f, -59.18f), 0f, null);
        }

        /// <summary>静态展厅文字引用持久化字体资源；运行时统一换成 NB9/Text3D 立体安全材质并绑定 NB9Sans。</summary>
        void EnsureStaticTextStyle(Transform staticRoot)
        {
            if (_staticTextStyled || staticRoot == null) return;
            _staticTextStyled = true;
            try
            {
                Font font = ExhibitStyle.Typeface;
                if (font == null) return;
                TextMesh[] texts = staticRoot.GetComponentsInChildren<TextMesh>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    TextMesh tm = texts[i];
                    if (tm == null) continue;
                    if (tm.font != font) tm.font = font;
                    MeshRenderer mr = tm.GetComponent<MeshRenderer>();
                    if (mr != null && font.material != null && mr.sharedMaterial != font.material) mr.sharedMaterial = font.material;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Hall] 静态展厅文字样式修正失败（不影响显示）：" + ex.Message);
            }
        }

        void ApplyEnvironment(HallDto hall)
        {
            if (hall == null) return;
            Color ambient = HallCatalog.ParseHex(hall.ambient, RenderSettings.ambientLight);
            Color fog = HallCatalog.ParseHex(hall.fog, new Color(0.12f, 0.12f, 0.14f, 1f));
            // 环境光实际由 ExhibitLighting 统一管理（氛围/亮度叠加层会乘在其上），直接写 RenderSettings 会被它覆盖回去
            ExhibitLighting lighting = ExhibitLighting.Instance != null ? ExhibitLighting.Instance : FindObjectOfType<ExhibitLighting>();
            if (lighting != null)
            {
                lighting.SetHallAmbient(ambient, 1.0f);
            }
            else
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = ambient;
                RenderSettings.ambientIntensity = 1.0f;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = 22f;
            RenderSettings.fogEndDistance = 85f;
            ApplyHallMusic(hall);
        }

        void ApplyHallMusic(HallDto hall)
        {
            if (hall == null || string.IsNullOrEmpty(hall.music)) return;
            MuseumMusicController music = MuseumMusicController.Instance != null
                ? MuseumMusicController.Instance
                : FindObjectOfType<MuseumMusicController>();
            // 仅在用户已开启音乐播放时随展厅切歌，不强制自动播放音频
            if (music != null && music.IsPlaying && music.CurrentTrack != null && music.CurrentTrack.id != hall.music)
            {
                music.PlayById(hall.music);
            }
        }

        bool TeleportToEntry(HallDto hall)
        {
            if (hall == null || hall.entry == null) return false;
            FirstPersonController controller = FindController();
            if (controller == null)
            {
                Debug.LogWarning("[Hall] 未找到玩家控制器，无法定位到展厅入口");
                return false;
            }
            Vector3 dest = new Vector3(hall.entry.x, hall.entry.y + 0.06f, hall.entry.z);
            controller.Teleport(dest);
            controller.SetLook(hall.entry.yaw, 0f);
            return true;
        }

        // ------------------------------------------------------------------ 多轮澄清上下文
        public bool HasPendingChoices
        {
            get { return _pendingHalls.Count > 0 && Time.unscaledTime <= _pendingUntil; }
        }

        void RememberChoices(List<HallDto> candidates)
        {
            _pendingHalls.Clear();
            if (candidates == null) return;
            for (int i = 0; i < candidates.Count && _pendingHalls.Count < 5; i++)
            {
                HallDto h = candidates[i];
                if (h != null && !_pendingHalls.Contains(h)) _pendingHalls.Add(h);
            }
            _pendingUntil = Time.unscaledTime + PendingChoiceSeconds;
        }

        void ClearPendingChoices()
        {
            _pendingHalls.Clear();
            _pendingUntil = 0f;
        }

        /// <summary>解析用户对上一轮候选展厅的简短选择（“第二个”“就青瓷吧”“青铜”）。</summary>
        public bool TryResolvePendingChoice(string text, out HallDto hall)
        {
            hall = null;
            if (IsSwitching || _pendingHalls.Count == 0) return false;
            if (Time.unscaledTime > _pendingUntil) { _pendingHalls.Clear(); return false; }
            HallDto chosen;
            if (!HallCatalog.TryResolveCandidateChoice(text, _pendingHalls, out chosen) || chosen == null) return false;
            ClearPendingChoices();
            hall = chosen;
            return true;
        }

        // ------------------------------------------------------------------ 语音/文字模糊指令（本地语义判断）
        /// <summary>处理“想看更古老的东西”“带我去有故事的地方”“去青瓷”“换个展厅”等表达；返回给用户的回复。</summary>
        public string HandleHallIntent(string rawText)
        {
            if (!IsReady)
            {
                string notReady = "展厅目录尚未就绪，请稍后再试。";
                PresentReply(notReady, true, true);
                return notReady;
            }
            HallDecision decision = HallCatalog.Decide(rawText, Halls, Current, CurrentIndex);
            string reply = HallCatalog.BuildReply(decision, Current, Halls);
            Nb9Log.V("[Hall] 语义指令 \"" + (rawText ?? string.Empty) + "\" → kind=" + decision.Kind + " reason=" + decision.Reason +
                      " target=" + (decision.Target != null ? decision.Target.id : "-") + " 候选=" + decision.Candidates.Count);

            if (decision.Kind == "switch" && decision.Target != null)
            {
                if (IsSwitching)
                {
                    string busy = "正在切换展厅，请稍候再试。";
                    PresentReply(busy, false, true);
                    return busy;
                }
                ClearPendingChoices();
                StartCoroutine(SwitchRoutine(decision.Target, true, true, reply, "intent"));
                return reply;
            }

            if (decision.Candidates.Count > 1) RememberChoices(decision.Candidates);
            ExhibitWorldUI.Toast("请选择想去的展厅", 2.2f);
            PresentReply(reply, true, true);
            return reply;
        }

        void PresentReply(string reply, bool speak, bool addUi)
        {
            if (string.IsNullOrEmpty(reply)) return;
            RuntimeAiManager ai = RuntimeAiManager.Instance != null ? RuntimeAiManager.Instance : FindObjectOfType<RuntimeAiManager>();
            if (addUi && ai != null) ai.AddUiMessage("assistant", reply);
            if (speak && ai != null && ai.Voice != null) ai.Voice.Speak(reply);
        }
    }
}
