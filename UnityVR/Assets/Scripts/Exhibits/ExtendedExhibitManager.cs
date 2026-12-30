using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;
using UnityEngine.Networking;

namespace NB9.Exhibits
{
    // ------------------------------------------------------------------ C-2 特别展数据模型（GET /exhibits/extended）
    [Serializable]
    public class ExtendedItemDto
    {
        public string id;
        public string name;
        public string group;
        public string category;
        public string glb;
        public string model;
        public string model_url;
        public string cover;
        public string cover_rel;
        public string cover_url;
        public string license;
        public string source;
        public string source_url;
        public string period;
        public string attribution;
        public string notes;
        public string suggested_use;
        public string recommendation;
        public string readme;
        public string teaching_label;
        public string zone;
        public int tris;
        public int bytes;
    }

    [Serializable]
    public class ExtendedGroupDto
    {
        public string id;
        public string title;
        public int count;
        public List<ExtendedItemDto> items;
    }

    [Serializable]
    public class ExtendedIndexDto
    {
        public int version;
        public string generated;
        public string note;
        public int group_count;
        public int total_items;
        public int total_tris;
        public int total_bytes;
        public List<ExtendedGroupDto> groups;
    }

    /// <summary>
    /// C-2：Unity 特别展独立区域。
    ///
    /// 设计原则：
    ///   - 与主厅完全解耦：独立脚本 / 独立数据源 GET /exhibits/extended / 独立缓存 cache/extended / 独立批次（≤7 件/批，共 3 批）/ 独立根节点 _ExtendedExhibits；
    ///   - 不写入 SampleScene、不读取 exhibit_batches.json、不修改 ExhibitManager；运行时 AutoBootstrap 自动挂载，移除脚本即可回退；
    ///   - 位置选大厅西侧（主厅 32 件与 12 展板之外）：早期组 3×2=6 槽，开放许可组 4×4=16 槽取前 14；阶段 G 与任务 15 共用 4×16=64 槽（按入口距离排序后阶段 G 用前 49 槽、任务 15 顺延剩余最近 8 槽），行列间距 ≥3.5 m；
    ///   - 统一朝向入口（yaw 180°）、统一展台/铭牌/导览牌/署名条；信息面板与 T25 放大观察复用 ExhibitInfo；
    ///   - 已接入 com.unity.cloud.draco（glTFast 6.4.0）时，8 件 Zenodo Draco 模型直接解码加载；解码包缺失/解码失败时退回「Draco 解码失败」占位牌并保留展签/许可/署名，不静默丢失。
    /// </summary>
    public class ExtendedExhibitManager : MonoBehaviour
    {
        [Header("后端接口（C-1 只读扩展索引）")]
        public string baseUrl = Nb9Backend.BaseUrl;
        public string extendedPath = "/exhibits/extended";
        public float requestTimeoutSeconds = 30f;
        [Tooltip("拉取扩展索引的超时秒数（不影响首屏；后端不可达时尽快回落到本地缓存）")]
        public float manifestTimeoutSeconds = 6f;

        [Header("加载")]
        public bool loadOnStart = true;
        [Tooltip("是否在开场立即预载特别展展品首批；默认关闭，走近特别展区再按需加载")]
        public bool preloadFirstBatch = false;
        [Tooltip("特别展展品每批件数（默认 3，减少一次加载量）")]
        [Range(1, 8)]
        public int exhibitBatchSize = 3;
        [Tooltip("正常漫游时特别展展品最多驻留 1 批（约 3 件）；关闭后回退到 maxLoadedBatches")]
        public bool limitOneBatchInNormalTour = true;
        [Tooltip("同时驻留的特别展展品批次上限（默认 2 批 ≈ 6 件；关闭 limitOneBatchInNormalTour 后作为回退上限）")]
        [Range(1, 4)]
        public int maxLoadedBatches = 2;
        public float loadRadius = 8f;
        public float unloadRadius = 11f;
        public float batchCheckInterval = 0.4f;

        [Header("入口大厅场景陈设（早期咖啡机×2 / 落地摆钟，非展品）")]
        public bool placeDecorProps = true;
        public float decorLoadRadius = 8f;
        public float decorUnloadRadius = 12f;
        public float decorCounterHeight = 0.88f;

        [Header("展陈")]
        public bool createPedestals = true;
        [Tooltip("展台高度基准（米），实际高度按台型变化；扩展展区与主展区共用同一套展台家族")]
        public float pedestalHeight = 0.85f;
        [Tooltip("按展品自动混搭四种展台造型（圆台 / 方形阶梯台 / 宽矮鼓台 / 高脚细柱台）")]
        public bool varyPedestals = true;
        [Tooltip("按展品自动调整展示尺寸（大件更大、小件更小巧，避免全部同一尺寸）")]
        public bool varyDisplayScale = true;
        public float groundY = -0.7f;
        public bool addColliders = true;
        public bool addSpotlights = true;
        public int maxActiveSpotlights = 1;
        public float spotlightIntensity = 2.2f;
        public float spotlightRange = 8f;
        public float spotlightAngle = 50f;
        public float targetMaxExtent = 1.15f;
        public float minScale = 0.0001f;
        public float maxScale = 5.5f;
        public float turntableRpm = 0.55f;
        public float plaqueWidth = 0.74f;
        [Tooltip("青瓷显釉：对越窑青瓷/青瓷类展品的釉面材质做温和粗糙度校准（仅运行时材质，不改源文件）")]
        public bool tuneCeladonGlaze = true;

        [Header("加载过渡动画")]
        [Tooltip("展品加载完成后是否播放轻柔升起/入场过渡（只动 Model 根节点，不改展台/铭牌/碰撞体）")]
        public bool playLoadAnimation = true;
        [Tooltip("入场过渡时长（秒）；0 表示关闭动画")]
        public float loadAnimationDuration = 0.45f;
        [Tooltip("起始下沉偏移（米），ease-out 升到最终位置")]
        public float loadAnimationRise = 0.035f;
        [Range(0.8f, 1f)]
        [Tooltip("起始缩放倍数，平滑恢复到 1.0")]
        public float loadAnimationStartScale = 0.97f;

        public const string RootName = "_ExtendedExhibits";
        public const string SignsRootName = "_ExtendedSigns";
        public const string ManagerObjectName = "_ExtendedExhibitManager";

        public string Status { get; private set; }
        public int IndexVersion { get; private set; }
        public int TotalCount { get; private set; }
        public int LoadedCount { get; private set; }
        public int ModelLoadedCount { get; private set; }
        public int PlaceholderCount { get; private set; }
        public int DracoSkippedCount { get; private set; }
        public int FailedCount { get; private set; }
        public int BatchCount { get { return _batches.Count; } }
        public int LoadedBatchCount { get; private set; }
        public int EffectiveMaxLoadedBatches { get { return limitOneBatchInNormalTour ? 1 : Mathf.Max(1, maxLoadedBatches); } }
        public bool IsRunning { get; private set; }
        public static ExtendedExhibitManager Instance { get; private set; }

        // ---- 固定展区落位（与 docs/validate_extended_layout.py 保持一致） ----
        // 大厅地面 y=-0.7；主厅 19 件占 x∈[-11,11] z∈[-47,-30.5]，兽首专题区 z=-24.2/-18.8；
        // 展板 x=±13.5 / z=-50.8/-27.8；特别展区选西侧 x∈[-38,-26.5]，z∈[-43,-19.5]，与主展区最小净距 > 13 m。
        public static readonly Vector3 EntryRef = new Vector3(-0.65f, -0.7f, -55f);
        public static readonly float[] EarlyX = { -33.5f, -30f, -26.5f };
        public static readonly float[] EarlyZ = { -43f, -38.5f };
        public static readonly float[] OpenX = { -38f, -34.5f, -31f, -27.5f };
        public static readonly float[] OpenZ = { -33f, -28.5f, -24f, -19.5f };
        // 阶段 G 新增开放许可（3 批导入后最多 49 件）：大厅西侧北段独立槽位，4 列 × 16 行，行列间距 ≥3.5/4.5 m
        public static readonly float[] StageGX = { -38f, -34.5f, -31f, -27.5f };
        public static readonly float[] StageGZ = { -15f, -10.5f, -6f, -1.5f, 3f, 7.5f, 12f, 16.5f, 21f, 25.5f, 30f, 34.5f, 39f, 43.5f, 48f, 52.5f };
        public static readonly string[] BatchNames = { "EXT-1 课程早期展品（3）", "EXT-2 开放许可 A（3）", "EXT-3 开放许可 B（3）", "EXT-4 开放许可 C（3）", "EXT-5 开放许可 D（3）", "EXT-6 开放许可 E（2）", "EXT-7 阶段 G 新增 A（3）", "EXT-8 阶段 G 新增 B（3）", "EXT-9 阶段 G 新增 C（1）" };
        public const string DecorGroupTitle = "入口大厅 · 场景陈设（非展品）";

        // 早期咖啡机×2 与落地摆钟不进特别展展台，作为入口大厅场景陈设按需加载：
        // 咖啡机放在大厅西侧入口旁的矮柜上，落地摆钟立在东侧靠墙处，均不挡主入口/导览牌/展线。
        static readonly DecorSpec[] DecorSpecs =
        {
            new DecorSpec("early_e61_espresso", new Vector3(-8.78f, -0.7f, -56.2f), 180f, 0.56f, true),
            new DecorSpec("early_e61_espresso2", new Vector3(-7.52f, -0.7f, -56.2f), 180f, 0.56f, true),
            new DecorSpec("early_longcase_clock", new Vector3(8.3f, -0.7f, -55.8f), 180f, 2.05f, false)
        };
        const float DecorCounterWidth = 2.15f;
        const float DecorCounterDepth = 0.66f;
        const float DecorCounterCenterX = -8.15f;
        const float DecorCounterCenterZ = -56.2f;

        class DecorSpec
        {
            public string id;
            public Vector3 pos;
            public float yaw;
            public float targetExtent;
            public bool onCounter;
            public DecorSpec(string id, Vector3 pos, float yaw, float targetExtent, bool onCounter)
            {
                this.id = id; this.pos = pos; this.yaw = yaw; this.targetExtent = targetExtent; this.onCounter = onCounter;
            }
        }

        class SlotState
        {
            public ExtendedItemDto dto;
            public Vector3 pos;
            public int displayIndex;
            public string groupTitle;
            public int batch;
            public GameObject holder;
            public bool modelLoaded;
            public bool dracoSkipped;
            public bool placeholder;
            public bool failed;
            public bool isDecor;
            public bool onCounter;
            public float yaw = 180f;
            public float targetExtent;
            public int exhibitTotal;
        }

        class SpotEntry
        {
            public Light light;
            public Vector3 pos;
        }

        Transform _root;
        ExtendedIndexDto _index;
        readonly List<List<SlotState>> _batches = new List<List<SlotState>>();
        bool[] _batchLoaded;
        bool[] _batchLoading;
        readonly List<SlotState> _decorSlots = new List<SlotState>();
        int _earlyCount, _openCount, _stageGCount, _task15Count;
        bool[] _decorLoaded;
        bool[] _decorLoading;
        readonly List<SpotEntry> _spots = new List<SpotEntry>();
        float _lastBatchCheck;
        float _lastSpotUpdate;
        int[] _spotChoice = new int[0];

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
            if (loadOnStart) StartLoad();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "SampleScene") return;
            if (FindObjectOfType<ExtendedExhibitManager>() != null) return;
            GameObject go = new GameObject(ManagerObjectName);
            ExtendedExhibitManager manager = go.AddComponent<ExtendedExhibitManager>();
            manager.baseUrl = Nb9Backend.BaseUrl;
            manager.loadOnStart = true;
            Nb9Log.V("[Extended] 自动创建 " + ManagerObjectName + "（场景 " + scene.name + "）");
        }

        public void StartLoad()
        {
            if (IsRunning) return;
            StartCoroutine(LoadRoutine());
        }

        Transform GetOrCreateRoot()
        {
            if (_root != null) return _root;
            GameObject existing = GameObject.Find(RootName);
            if (existing != null) _root = existing.transform;
            else _root = new GameObject(RootName).transform;
            return _root;
        }

        public void ClearExhibits()
        {
            if (_root != null)
            {
                Destroy(_root.gameObject);
                _root = null;
            }
            _spots.Clear();
            _batches.Clear();
            _decorSlots.Clear();
            _batchLoaded = null;
            _batchLoading = null;
            _decorLoaded = null;
            _decorLoading = null;
            _index = null;
            TotalCount = 0; LoadedCount = 0; ModelLoadedCount = 0; PlaceholderCount = 0;
            DracoSkippedCount = 0; FailedCount = 0; LoadedBatchCount = 0;
        }

        // ------------------------------------------------------------------ 加载主流程
        IEnumerator LoadRoutine()
        {
            IsRunning = true;
            Status = "特别展 准备中…";
            ClearExhibits();
            Transform root = GetOrCreateRoot();

            string json = null;
            string manifestUrl = (baseUrl ?? string.Empty).TrimEnd('/') + extendedPath;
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
                    Debug.LogWarning("[Extended] 拉取 " + extendedPath + " 失败（" + req.error + " HTTP " + req.responseCode + "），尝试本地缓存");
                }
            }

            if (string.IsNullOrEmpty(json))
            {
                try
                {
                    if (File.Exists(IndexCachePath)) json = File.ReadAllText(IndexCachePath, Encoding.UTF8);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Extended] 读取扩展索引缓存失败：" + ex.Message);
                }
            }

            if (string.IsNullOrEmpty(json))
            {
                Status = "特别展不可用（无网络且无缓存）";
                Debug.LogWarning("[Extended] 无可用扩展索引，特别展区保持空置（不影响主厅）");
                IsRunning = false;
                yield break;
            }

            ExtendedIndexDto index = null;
            try
            {
                index = JsonUtility.FromJson<ExtendedIndexDto>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Extended] 扩展索引 JSON 解析失败：" + ex.Message);
            }
            if (index == null || index.groups == null || index.groups.Count == 0)
            {
                Status = "特别展不可用（索引为空）";
                Debug.LogWarning("[Extended] 扩展索引为空，跳过特别展加载");
                IsRunning = false;
                yield break;
            }

            try
            {
                string dir = Path.GetDirectoryName(IndexCachePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(IndexCachePath, json, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Extended] 写入扩展索引缓存失败（不影响展示）：" + ex.Message);
            }

            _index = index;
            IndexVersion = index.version;
            BuildPlan(index);
            BuildSigns(root);
            if (placeDecorProps && _decorSlots.Count > 0) CreateDecorCounter(root);

            int exhibitCount = 0;
            for (int i = 0; i < _batches.Count; i++) exhibitCount += _batches[i].Count;
            TotalCount = exhibitCount + (placeDecorProps ? _decorSlots.Count : 0);
            if (TotalCount == 0)
            {
                Status = "特别展：无可展示条目";
                Debug.LogWarning("[Extended] 扩展索引没有可用条目");
                IsRunning = false;
                yield break;
            }

            Nb9Log.V("[Extended] 索引就绪 version=" + IndexVersion + " items=" + TotalCount +
                      " batches=" + BatchCount + " decor=" + _decorSlots.Count + "（展品每批 " + exhibitBatchSize +
                      " 件、最多驻留 " + EffectiveMaxLoadedBatches + " 批，陈设按需单件加载）");

            if (preloadFirstBatch)
            {
                Status = "特别展 加载首批 1/" + BatchCount;
                yield return LoadBatchRoutine(0);
            }

            RefreshCounts();
            Status = "特别展就绪：已显示 " + LoadedCount + "/" + TotalCount + "（模型 " + ModelLoadedCount +
                     " · 占位 " + PlaceholderCount + " · 批次 " + LoadedBatchCount + "/" + BatchCount + " · 按需加载）";
            Nb9Log.V("[Extended] 总结：显示=" + LoadedCount + "/" + TotalCount + " 模型=" + ModelLoadedCount +
                      " 占位=" + PlaceholderCount + "（Draco 未解码=" + DracoSkippedCount + "） 失败=" + FailedCount +
                      " 批次=" + LoadedBatchCount + "/" + BatchCount + " 陈设=" + _decorSlots.Count);
            IsRunning = false;
        }

        // ------------------------------------------------------------------ 布局与批次
        static List<Vector3> SortByEntryDistance(List<Vector3> slots)
        {
            slots.Sort((a, b) =>
            {
                float da = (a.x - EntryRef.x) * (a.x - EntryRef.x) + (a.z - EntryRef.z) * (a.z - EntryRef.z);
                float db = (b.x - EntryRef.x) * (b.x - EntryRef.x) + (b.z - EntryRef.z) * (b.z - EntryRef.z);
                return da.CompareTo(db);
            });
            return slots;
        }

        List<Vector3> BuildEarlySlots()
        {
            List<Vector3> list = new List<Vector3>();
            for (int zi = 0; zi < EarlyZ.Length; zi++)
                for (int xi = 0; xi < EarlyX.Length; xi++)
                    list.Add(new Vector3(EarlyX[xi], groundY, EarlyZ[zi]));
            return SortByEntryDistance(list);
        }

        List<Vector3> BuildOpenSlots()
        {
            List<Vector3> list = new List<Vector3>();
            for (int zi = 0; zi < OpenZ.Length; zi++)
                for (int xi = 0; xi < OpenX.Length; xi++)
                    list.Add(new Vector3(OpenX[xi], groundY, OpenZ[zi]));
            return SortByEntryDistance(list);
        }

        List<Vector3> BuildStageGSlots()
        {
            List<Vector3> list = new List<Vector3>();
            for (int zi = 0; zi < StageGZ.Length; zi++)
                for (int xi = 0; xi < StageGX.Length; xi++)
                    list.Add(new Vector3(StageGX[xi], groundY, StageGZ[zi]));
            return SortByEntryDistance(list);
        }

        void BuildPlan(ExtendedIndexDto index)
        {
            List<ExtendedItemDto> early = new List<ExtendedItemDto>();
            List<ExtendedItemDto> open = new List<ExtendedItemDto>();
            List<ExtendedItemDto> stageG = new List<ExtendedItemDto>();
            List<ExtendedItemDto> task15 = new List<ExtendedItemDto>();
            string earlyTitle = "课程早期机械/器物资产（教学扩展）";
            string openTitle = "开放许可特别展（原样展示）";
            string stageGTitle = "阶段 G 新增开放许可（原样展示）";
            string task15Title = "任务池第 15 项开放许可候选（8 件，教学示意）";
            for (int gi = 0; gi < index.groups.Count; gi++)
            {
                ExtendedGroupDto g = index.groups[gi];
                if (g == null || g.items == null) continue;
                if (g.id == "early_assets")
                {
                    early.AddRange(g.items);
                    if (!string.IsNullOrEmpty(g.title)) earlyTitle = g.title;
                }
                else if (g.id == "open_license")
                {
                    open.AddRange(g.items);
                    if (!string.IsNullOrEmpty(g.title)) openTitle = g.title;
                }
                else if (g.id == "stage_g")
                {
                    stageG.AddRange(g.items);
                    if (!string.IsNullOrEmpty(g.title)) stageGTitle = g.title;
                }
                else if (g.id == "task15_open_license")
                {
                    task15.AddRange(g.items);
                    if (!string.IsNullOrEmpty(g.title)) task15Title = g.title;
                }
                else
                {
                    // 未来分组兜底：归入开放许可块，不丢条目（task15 已显式分支，不走此兜底）
                    open.AddRange(g.items);
                }
            }

            _batches.Clear();
            _decorSlots.Clear();
            List<ExtendedItemDto> earlyExhibits = new List<ExtendedItemDto>();
            for (int i = 0; i < early.Count; i++)
            {
                ExtendedItemDto dto = early[i];
                if (dto == null || string.IsNullOrEmpty(dto.id)) continue;
                DecorSpec spec = placeDecorProps ? FindDecorSpec(dto.id) : null;
                if (spec != null)
                {
                    _decorSlots.Add(new SlotState
                    {
                        dto = dto,
                        pos = spec.pos,
                        batch = -1,
                        groupTitle = DecorGroupTitle,
                        isDecor = true,
                        onCounter = spec.onCounter,
                        yaw = spec.yaw,
                        targetExtent = spec.targetExtent
                    });
                }
                else
                {
                    earlyExhibits.Add(dto);
                }
            }

            List<Vector3> earlySlots = BuildEarlySlots();
            List<Vector3> openSlots = BuildOpenSlots();
            List<Vector3> allStageGSlots = BuildStageGSlots();
            int stageGSlotCount = Mathf.Min(stageG.Count, allStageGSlots.Count);
            List<Vector3> stageGSlots = allStageGSlots.GetRange(0, stageGSlotCount);
            int task15Remaining = Mathf.Max(0, allStageGSlots.Count - stageGSlotCount);
            int task15SlotCount = Mathf.Min(task15.Count, task15Remaining);
            List<Vector3> task15Slots = allStageGSlots.GetRange(stageGSlotCount, task15SlotCount);

            int bs = Mathf.Clamp(exhibitBatchSize, 1, 8);
            int exhibitTotal = earlyExhibits.Count + open.Count + stageG.Count + task15.Count;
            _earlyCount = earlyExhibits.Count;
            _openCount = open.Count;
            _stageGCount = stageG.Count;
            _task15Count = task15.Count;
            int display = 1;

            // 早期展品（3 件：行星齿轮整机/剖切、旧版越窑茶盏）单独成批；咖啡机×2 与摆钟已转为大厅陈设
            for (int start = 0; start < earlyExhibits.Count; start += bs)
            {
                List<SlotState> batch = new List<SlotState>();
                for (int i = start; i < Mathf.Min(start + bs, earlyExhibits.Count); i++)
                {
                    ExtendedItemDto dto = earlyExhibits[i];
                    Vector3 pos = i < earlySlots.Count ? earlySlots[i] : FallbackSlot(i);
                    batch.Add(new SlotState
                    {
                        dto = dto, pos = pos, batch = _batches.Count, groupTitle = earlyTitle,
                        displayIndex = display++, exhibitTotal = exhibitTotal
                    });
                }
                _batches.Add(batch);
            }

            // 开放许可 14 件按小批次拆分（默认每批 3 件：3/3/3/3/2）
            for (int start = 0; start < open.Count; start += bs)
            {
                List<SlotState> batch = new List<SlotState>();
                for (int i = start; i < Mathf.Min(start + bs, open.Count); i++)
                {
                    ExtendedItemDto dto = open[i];
                    if (dto == null || string.IsNullOrEmpty(dto.id)) continue;
                    Vector3 pos = i < openSlots.Count ? openSlots[i] : FallbackSlot(earlyExhibits.Count + i);
                    if (i >= openSlots.Count)
                    {
                        Debug.LogWarning("[Extended] 槽位不足，第 " + i + " 件使用备用位置");
                    }
                    batch.Add(new SlotState
                    {
                        dto = dto, pos = pos, batch = _batches.Count, groupTitle = openTitle,
                        displayIndex = display++, exhibitTotal = exhibitTotal
                    });
                }
                if (batch.Count > 0) _batches.Add(batch);
            }

            // 阶段 G 新增开放许可（第 1 批 7 件，后续分批追加至 49 件）：独立北段槽位、独立小批次
            for (int start = 0; start < stageG.Count; start += bs)
            {
                List<SlotState> batch = new List<SlotState>();
                for (int i = start; i < Mathf.Min(start + bs, stageG.Count); i++)
                {
                    ExtendedItemDto dto = stageG[i];
                    if (dto == null || string.IsNullOrEmpty(dto.id)) continue;
                    Vector3 pos = i < stageGSlots.Count ? stageGSlots[i] : FallbackSlot(earlyExhibits.Count + open.Count + i);
                    if (i >= stageGSlots.Count)
                    {
                        Debug.LogWarning("[Extended] 阶段 G 槽位不足，第 " + i + " 件使用备用位置");
                    }
                    batch.Add(new SlotState
                    {
                        dto = dto, pos = pos, batch = _batches.Count, groupTitle = stageGTitle,
                        displayIndex = display++, exhibitTotal = exhibitTotal
                    });
                }
                if (batch.Count > 0) _batches.Add(batch);
            }

            // 任务 15 开放许可候选（8 件教学示意）：顺延阶段 G 排序后的剩余最近 8 槽，独立小批次（3/3/2）
            for (int start = 0; start < task15.Count; start += bs)
            {
                List<SlotState> batch = new List<SlotState>();
                for (int i = start; i < Mathf.Min(start + bs, task15.Count); i++)
                {
                    ExtendedItemDto dto = task15[i];
                    if (dto == null || string.IsNullOrEmpty(dto.id)) continue;
                    Vector3 pos = i < task15Slots.Count ? task15Slots[i] : FallbackSlot(earlyExhibits.Count + open.Count + stageG.Count + i);
                    if (i >= task15Slots.Count)
                    {
                        Debug.LogWarning("[Extended] 任务 15 槽位不足，第 " + i + " 件使用备用位置");
                    }
                    batch.Add(new SlotState
                    {
                        dto = dto, pos = pos, batch = _batches.Count, groupTitle = task15Title,
                        displayIndex = display++, exhibitTotal = exhibitTotal
                    });
                }
                if (batch.Count > 0) _batches.Add(batch);
            }

            // 陈设不占展品编号；若被关闭，则仍回落到展品批次
            for (int i = 0; i < _decorSlots.Count; i++)
            {
                _decorSlots[i].displayIndex = 0;
                _decorSlots[i].exhibitTotal = exhibitTotal;
            }

            _batchLoaded = new bool[_batches.Count];
            _batchLoading = new bool[_batches.Count];
            _decorLoaded = new bool[_decorSlots.Count];
            _decorLoading = new bool[_decorSlots.Count];
        }

        static DecorSpec FindDecorSpec(string id)
        {
            for (int i = 0; i < DecorSpecs.Length; i++)
                if (DecorSpecs[i].id == id) return DecorSpecs[i];
            return null;
        }

        static Vector3 FallbackSlot(int index)
        {
            int col = index % 4;
            int row = (index / 4) % 5;
            return new Vector3(-25.0f + col * 1.5f, -0.7f, -44.0f - row * 1.5f);
        }

        // ------------------------------------------------------------------ 分批按需加载（独立于主厅）
        Vector3 GetViewerPosition()
        {
            GameObject player = GameObject.Find("_VR_Player");
            if (player != null) return player.transform.position;
            Camera cam = Camera.main;
            if (cam != null) return cam.transform.position;
            return EntryRef;
        }

        float BatchNearestDistance(int batchIndex, Vector3 viewer)
        {
            float best = float.MaxValue;
            List<SlotState> batch = _batches[batchIndex];
            for (int i = 0; i < batch.Count; i++)
            {
                Vector3 p = batch[i].pos;
                float dx = p.x - viewer.x, dz = p.z - viewer.z;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < best) best = d;
            }
            return best;
        }

        void Update()
        {
            if (_index != null && (_batches.Count > 0 || _decorSlots.Count > 0) &&
                Time.unscaledTime - _lastBatchCheck >= batchCheckInterval)
            {
                _lastBatchCheck = Time.unscaledTime;
                Vector3 viewer = GetViewerPosition();
                Camera viewCam = Camera.main;
                Plane[] frustumPlanes = viewCam != null ? GeometryUtility.CalculateFrustumPlanes(viewCam) : null;

                // 先卸载远离观众的展品批次与陈设，控制同时驻留的模型数量
                for (int b = 0; b < _batches.Count; b++)
                {
                    if (!_batchLoaded[b] || _batchLoading[b]) continue;
                    float dist = BatchNearestDistance(b, viewer);
                    if (dist > unloadRadius && !IsBatchProtected(b) &&
                        !IsBatchVisibleOrNear(b, dist, frustumPlanes, viewCam))
                    {
                        StartCoroutine(UnloadBatchRoutine(b));
                    }
                }
                if (placeDecorProps)
                {
                    for (int i = 0; i < _decorSlots.Count && i < _decorLoaded.Length; i++)
                    {
                        if (!_decorLoaded[i] || _decorLoading[i]) continue;
                        if (SlotDistance(_decorSlots[i], viewer) > decorUnloadRadius)
                        {
                            StartCoroutine(UnloadDecorSlotRoutine(i));
                        }
                    }
                }

                // 同一时刻只加载一批或一件陈设：优先加载离观众最近、且进入加载半径的目标
                if (!AnySlotLoading())
                {
                    int pickBatch = -1;
                    float pickBatchDist = float.MaxValue;
                    for (int b = 0; b < _batches.Count; b++)
                    {
                        if (_batchLoaded[b] || _batchLoading[b]) continue;
                        float d = BatchNearestDistance(b, viewer);
                        if (d <= loadRadius && d < pickBatchDist)
                        {
                            pickBatch = b;
                            pickBatchDist = d;
                        }
                    }
                    int pickDecor = -1;
                    float pickDecorDist = float.MaxValue;
                    if (placeDecorProps)
                    {
                        for (int i = 0; i < _decorSlots.Count && i < _decorLoaded.Length; i++)
                        {
                            if (_decorLoaded[i] || _decorLoading[i]) continue;
                            float d = SlotDistance(_decorSlots[i], viewer);
                            if (d <= decorLoadRadius && d < pickDecorDist)
                            {
                                pickDecor = i;
                                pickDecorDist = d;
                            }
                        }
                    }
                    if (pickDecor >= 0 && (pickBatch < 0 || pickDecorDist <= pickBatchDist))
                    {
                        StartCoroutine(LoadDecorSlotRoutine(pickDecor));
                    }
                    else if (pickBatch >= 0)
                    {
                        int loadedBatches = 0;
                        for (int b = 0; b < _batches.Count; b++) if (_batchLoaded[b]) loadedBatches++;
                        if (loadedBatches >= EffectiveMaxLoadedBatches)
                        {
                            // 驻留批次达到上限：先把离观众最远的已加载批次卸掉，下一拍再加载最近的未加载批次
                            int farBatch = -1;
                            float farDist = -1f;
                            for (int b = 0; b < _batches.Count; b++)
                            {
                                if (!_batchLoaded[b] || _batchLoading[b]) continue;
                                float d = BatchNearestDistance(b, viewer);
                                if (d > farDist) { farDist = d; farBatch = b; }
                            }
                            if (farBatch >= 0 && farDist > pickBatchDist + 0.5f && farDist >= 6f &&
                                !IsBatchProtected(farBatch) &&
                                !IsBatchVisibleOrNear(farBatch, farDist, frustumPlanes, viewCam))
                            {
                                StartCoroutine(UnloadBatchRoutine(farBatch));
                            }
                        }
                        else
                        {
                            StartCoroutine(LoadBatchRoutine(pickBatch));
                        }
                    }
                }
            }
            UpdateSpotlights();
        }

        bool AnySlotLoading()
        {
            if (_batchLoading != null)
                for (int i = 0; i < _batchLoading.Length; i++) if (_batchLoading[i]) return true;
            if (_decorLoading != null)
                for (int i = 0; i < _decorLoading.Length; i++) if (_decorLoading[i]) return true;
            return false;
        }

        static float SlotDistance(SlotState slot, Vector3 viewer)
        {
            if (slot == null) return float.MaxValue;
            float dx = slot.pos.x - viewer.x, dz = slot.pos.z - viewer.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>批次是否在相机视野内或离观众太近（避免限 1 批时把眼前展品卸载）。</summary>
        bool IsBatchVisibleOrNear(int batchIndex, float distance, Plane[] frustumPlanes, Camera viewCam)
        {
            if (distance < 4.5f) return true;
            if (frustumPlanes == null || viewCam == null) return false;
            if (batchIndex < 0 || batchIndex >= _batches.Count) return false;
            List<SlotState> batch = _batches[batchIndex];
            for (int i = 0; i < batch.Count; i++)
            {
                SlotState slot = batch[i];
                if (slot == null || slot.holder == null) continue;
                Renderer[] renderers = slot.holder.GetComponentsInChildren<Renderer>(false);
                for (int r = 0; r < renderers.Length; r++)
                {
                    Renderer renderer = renderers[r];
                    if (renderer == null || !renderer.enabled) continue;
                    if (GeometryUtility.TestPlanesAABB(frustumPlanes, renderer.bounds)) return true;
                }
            }
            return false;
        }

        bool IsSlotProtected(string id)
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

        bool IsBatchProtected(int batchIndex)
        {
            if (batchIndex < 0 || batchIndex >= _batches.Count) return false;
            List<SlotState> batch = _batches[batchIndex];
            for (int i = 0; i < batch.Count; i++)
            {
                SlotState slot = batch[i];
                if (slot != null && slot.dto != null && IsSlotProtected(slot.dto.id)) return true;
            }
            return false;
        }

        IEnumerator LoadDecorSlotRoutine(int index)
        {
            if (index < 0 || index >= _decorSlots.Count || _decorLoading[index]) yield break;
            _decorLoading[index] = true;
            SlotState slot = _decorSlots[index];
            Status = "入口大厅陈设加载：" + slot.dto.name;
            Nb9Log.V("[Extended] 开始加载场景陈设 " + slot.dto.id + "（" + slot.dto.name + "）");
            yield return LoadSlotRoutine(slot);
            _decorLoaded[index] = true;
            _decorLoading[index] = false;
            RefreshCounts();
            Nb9Log.V("[Extended] 场景陈设完成：" + slot.dto.id + " 显示=" + LoadedCount + "/" + TotalCount +
                      " 模型=" + ModelLoadedCount + " 占位=" + PlaceholderCount + " 失败=" + FailedCount);
        }

        IEnumerator UnloadDecorSlotRoutine(int index)
        {
            if (index < 0 || index >= _decorSlots.Count || _decorLoading[index]) yield break;
            _decorLoading[index] = true;
            SlotState slot = _decorSlots[index];
            if (slot.holder != null)
            {
                Destroy(slot.holder);
                slot.holder = null;
            }
            slot.modelLoaded = false;
            slot.placeholder = false;
            slot.dracoSkipped = false;
            slot.failed = false;
            _spots.RemoveAll(s => s == null || s.light == null);
            _decorLoaded[index] = false;
            _decorLoading[index] = false;
            RefreshCounts();
            Nb9Log.V("[Extended] 卸载场景陈设 " + slot.dto.id + "（离开半径 " + decorUnloadRadius + " m）");
            yield break;
        }

        void UpdateSpotlights()
        {
            if (!addSpotlights || _spots.Count == 0) return;
            if (Time.unscaledTime - _lastSpotUpdate < 0.3f) return;
            _lastSpotUpdate = Time.unscaledTime;
            if (_spotChoice.Length < _spots.Count) _spotChoice = new int[_spots.Count];
            for (int i = 0; i < _spots.Count; i++)
            {
                _spotChoice[i] = -1;
                if (_spots[i] != null && _spots[i].light != null) _spots[i].light.enabled = false;
            }
            Vector3 viewer = GetViewerPosition();
            int active = Mathf.Min(maxActiveSpotlights, _spots.Count);
            for (int k = 0; k < active; k++)
            {
                int best = -1;
                float bestDist = float.MaxValue;
                for (int i = 0; i < _spots.Count; i++)
                {
                    if (_spots[i] == null || _spots[i].light == null) continue;
                    bool used = false;
                    for (int j = 0; j < k; j++) if (_spotChoice[j] == i) { used = true; break; }
                    if (used) continue;
                    float d = (_spots[i].pos - viewer).sqrMagnitude;
                    if (d < bestDist) { bestDist = d; best = i; }
                }
                if (best < 0) break;
                _spotChoice[k] = best;
                _spots[best].light.enabled = true;
            }
        }

        IEnumerator LoadBatchRoutine(int batchIndex)
        {
            if (batchIndex < 0 || batchIndex >= _batches.Count) yield break;
            if (_batchLoading[batchIndex]) yield break;
            _batchLoading[batchIndex] = true;
            List<SlotState> batch = _batches[batchIndex];
            Status = "特别展 加载批次 " + (batchIndex + 1) + "/" + BatchCount + "（" + batch.Count + " 件）";
            Nb9Log.V("[Extended] 开始加载批次 " + (batchIndex + 1) + "/" + BatchCount + "（" + batch.Count + " 件，独立批次）");
            for (int i = 0; i < batch.Count; i++)
            {
                if (batch[i].holder != null) continue;
                yield return LoadSlotRoutine(batch[i]);
                yield return null; // 每件之间让出一帧，避免小批次连续加载卡顿
            }
            _batchLoaded[batchIndex] = true;
            _batchLoading[batchIndex] = false;
            RefreshCounts();
            Nb9Log.V("[Extended] 批次 " + (batchIndex + 1) + " 完成：显示 " + LoadedCount + "/" + TotalCount +
                      " 模型=" + ModelLoadedCount + " 占位=" + PlaceholderCount + " 失败=" + FailedCount);
        }

        IEnumerator UnloadBatchRoutine(int batchIndex)
        {
            if (batchIndex < 0 || batchIndex >= _batches.Count) yield break;
            if (_batchLoading[batchIndex]) yield break;
            if (IsBatchProtected(batchIndex))
            {
                Nb9Log.V("[Extended] 延迟卸载批次 " + (batchIndex + 1) + "：特别展品正在查看/放大观察/拆解中");
                yield break;
            }
            _batchLoading[batchIndex] = true;
            List<SlotState> batch = _batches[batchIndex];
            for (int i = 0; i < batch.Count; i++)
            {
                SlotState slot = batch[i];
                if (slot.holder != null)
                {
                    Destroy(slot.holder);
                    slot.holder = null;
                }
                slot.modelLoaded = false;
                slot.placeholder = false;
                slot.dracoSkipped = false;
                slot.failed = false;
            }
            _spots.RemoveAll(s => s == null || s.light == null);
            _batchLoaded[batchIndex] = false;
            _batchLoading[batchIndex] = false;
            RefreshCounts();
            Nb9Log.V("[Extended] 卸载批次 " + (batchIndex + 1) + "（离开半径 " + unloadRadius + " m）");
            yield break;
        }

        void RefreshCounts()
        {
            int held = 0, models = 0, placeholders = 0, draco = 0, failed = 0;
            for (int b = 0; b < _batches.Count; b++)
            {
                List<SlotState> batch = _batches[b];
                for (int i = 0; i < batch.Count; i++)
                {
                    SlotState s = batch[i];
                    if (s.holder == null) continue;
                    held++;
                    if (s.modelLoaded) models++;
                    if (s.placeholder) placeholders++;
                    if (s.dracoSkipped) draco++;
                    if (s.failed) failed++;
                }
            }
            for (int i = 0; i < _decorSlots.Count; i++)
            {
                SlotState s = _decorSlots[i];
                if (s.holder == null) continue;
                held++;
                if (s.modelLoaded) models++;
                if (s.placeholder) placeholders++;
                if (s.dracoSkipped) draco++;
                if (s.failed) failed++;
            }
            LoadedCount = held;
            ModelLoadedCount = models;
            PlaceholderCount = placeholders;
            DracoSkippedCount = draco;
            FailedCount = failed;
            int loadedBatches = 0;
            if (_batchLoaded != null) for (int i = 0; i < _batchLoaded.Length; i++) if (_batchLoaded[i]) loadedBatches++;
            LoadedBatchCount = loadedBatches;
        }

        // ------------------------------------------------------------------ 单件加载
        string ExtendedCacheRoot { get { return Path.Combine(Application.persistentDataPath, "cache", "extended"); } }
        string IndexCachePath { get { return Path.Combine(ExtendedCacheRoot, "index.json"); } }

        string ModelCachePath(string modelUrl, string fallbackId)
        {
            string rel = (modelUrl ?? string.Empty).Trim();
            const string marker = "/assets/";
            int idx = rel.IndexOf(marker, StringComparison.Ordinal);
            if (idx >= 0) rel = rel.Substring(idx + marker.Length);
            else rel = rel.TrimStart('/');
            rel = rel.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            string modelsRoot = Path.GetFullPath(Path.Combine(ExtendedCacheRoot, "models"));
            string full;
            try
            {
                full = Path.GetFullPath(Path.Combine(modelsRoot, rel));
            }
            catch (Exception)
            {
                full = string.Empty;
            }
            if (string.IsNullOrEmpty(full) || !full.StartsWith(modelsRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                full = Path.GetFullPath(Path.Combine(modelsRoot, (fallbackId ?? "model") + ".glb"));
            }
            return full;
        }

        static string ResolveModelUrl(ExtendedItemDto dto)
        {
            if (dto == null) return string.Empty;
            string u = dto.model_url;
            if (!string.IsNullOrEmpty(u)) return u.StartsWith("/", StringComparison.Ordinal) ? u : "/" + u;
            string g = (dto.glb ?? string.Empty).TrimStart('/');
            const string prefix = "assets/models/";
            if (g.StartsWith(prefix, StringComparison.Ordinal)) return "/assets/" + g.Substring(prefix.Length);
            if (g.StartsWith("assets/", StringComparison.Ordinal)) return "/" + g;
            return "/assets/" + g;
        }

        static bool RequiresDraco(byte[] data)
        {
            if (data == null || data.Length < 20) return false;
            if (data[0] != (byte)'g' || data[1] != (byte)'l' || data[2] != (byte)'T' || data[3] != (byte)'F') return false;
            int jsonLen = BitConverter.ToInt32(data, 12);
            int start = 20;
            if (jsonLen <= 0 || start >= data.Length) return false;
            int max = Mathf.Min(jsonLen, data.Length - start);
            string json = Encoding.UTF8.GetString(data, start, max);
            return json.IndexOf("KHR_draco_mesh_compression", StringComparison.Ordinal) >= 0;
        }

        IEnumerator LoadSlotRoutine(SlotState slot)
        {
            ExtendedItemDto dto = slot.dto;
            Vector3 groundPos = slot.pos;
            bool decor = slot.isDecor;
            PedestalStyle pedestalStyle = (!decor && createPedestals && varyPedestals)
                ? ExhibitPedestalBuilder.PickStyle(dto.id, dto.category, dto.name, slot.displayIndex, true)
                : PedestalStyle.RoundClassic;
            float pedH = (!decor && createPedestals && pedestalHeight > 0.001f)
                ? ExhibitPedestalBuilder.HeightFor(pedestalStyle, Mathf.Max(0f, pedestalHeight), slot.displayIndex)
                : 0f;
            float baseY = decor
                ? (slot.onCounter ? groundPos.y + Mathf.Max(0.1f, decorCounterHeight) : groundPos.y)
                : groundPos.y + pedH;
            GameObject holder = new GameObject("Ext_" + dto.id);
            holder.transform.SetParent(_root, false);
            holder.transform.position = new Vector3(groundPos.x, baseY, groundPos.z);
            holder.transform.rotation = Quaternion.Euler(0f, slot.yaw, 0f);
            slot.holder = holder;

            string modelUrl = ResolveModelUrl(dto);
            string localPath = ModelCachePath(modelUrl, dto.id);
            byte[] bytes = null;
            string failReason = null;

            if (File.Exists(localPath) && new FileInfo(localPath).Length > 0)
            {
                try { bytes = File.ReadAllBytes(localPath); }
                catch (Exception ex) { failReason = "读取缓存失败：" + ex.Message; }
            }
            else
            {
                string url = (baseUrl ?? string.Empty).TrimEnd('/') + modelUrl;
                using (UnityWebRequest req = UnityWebRequest.Get(url))
                {
                    req.timeout = Mathf.Max(5, Mathf.RoundToInt(requestTimeoutSeconds));
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                    {
                        bytes = req.downloadHandler.data;
                        try
                        {
                            string dir = Path.GetDirectoryName(localPath);
                            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                            string tmp = localPath + ".part";
                            File.WriteAllBytes(tmp, bytes);
                            if (File.Exists(localPath)) File.Delete(localPath);
                            File.Move(tmp, localPath);
                            Nb9Log.V("[Extended] 下载完成 " + dto.id + " " + bytes.Length + " 字节");
                        }
                        catch (Exception ex)
                        {
                            Debug.LogWarning("[Extended] " + dto.id + " 写入本地缓存失败（仍使用内存数据）：" + ex.Message);
                        }
                    }
                    else
                    {
                        failReason = "下载失败 HTTP " + req.responseCode;
                    }
                }
            }

            if (bytes == null) failReason = failReason ?? "模型文件不可用";
            bool draco = bytes != null && RequiresDraco(bytes);
            GameObject model = null;
            float placeRadius = ExhibitPedestalBuilder.DefaultRadius(pedestalStyle);
            Bounds modelBounds = new Bounds();
            float scale = 1f;

            if (bytes != null)
            {
                GltfImport gltf = new GltfImport();
                Task<bool> loadTask = null;
                try { loadTask = gltf.Load(bytes); }
                catch (Exception ex) { failReason = "glTF 异常：" + ex.Message; }
                if (loadTask != null)
                {
                    while (!loadTask.IsCompleted) yield return null;
                    if (loadTask.IsFaulted || loadTask.IsCanceled || !loadTask.Result)
                    {
                        failReason = "glTF 解析失败" + (loadTask.Exception != null ? "：" + loadTask.Exception.Message : "");
                    }
                    else
                    {
                        GameObject modelGo = new GameObject("Model");
                        modelGo.transform.SetParent(holder.transform, false);
                        Task<bool> instTask = null;
                        try { instTask = gltf.InstantiateMainSceneAsync(modelGo.transform); }
                        catch (Exception ex) { failReason = "glTF 实例化异常：" + ex.Message; }
                        if (instTask != null)
                        {
                            while (!instTask.IsCompleted) yield return null;
                            if (instTask.IsFaulted || instTask.IsCanceled || !instTask.Result)
                            {
                                failReason = "glTF 实例化失败";
                            }
                            else
                            {
                                model = modelGo;
                            }
                        }
                    }
                }
                if (model == null)
                {
                    if (holder != null)
                    {
                        Transform old = holder.transform.Find("Model");
                        if (old != null) Destroy(old.gameObject);
                    }
                    try { gltf.Dispose(); } catch (Exception) { }
                }
            }
            if (model != null)
            {
                ExhibitMeshCombiner.CombineByMaterial(model, dto.id);
                ExhibitDisplayPolish.Apply(model, dto.id);
                float wantedExtent = decor && slot.targetExtent > 0.001f
                    ? slot.targetExtent
                    : ((!decor && varyDisplayScale)
                        ? ExhibitPedestalBuilder.DisplayTargetExtent(dto.id, dto.category, dto.name, slot.displayIndex, targetMaxExtent)
                        : targetMaxExtent);
                Vector3 worldPivot = new Vector3(groundPos.x, baseY, groundPos.z);
                modelBounds = ExhibitModelNormalizer.NormalizeForPedestal(
                    model, wantedExtent, worldPivot, minScale, maxScale > 0f ? maxScale : 8f, slot.yaw);
                Transform normalizedContent = model.transform.Find(ExhibitModelNormalizer.ContentName);
                scale = normalizedContent != null ? normalizedContent.localScale.x : 1f;
                float footprint = Mathf.Max(modelBounds.size.x, modelBounds.size.z);
                placeRadius = (!decor && createPedestals && varyPedestals)
                    ? ExhibitPedestalBuilder.RadiusFor(pedestalStyle, footprint, true)
                    : Mathf.Clamp(footprint * 0.5f + 0.14f, 0.36f, 0.68f);
                if (!decor && tuneCeladonGlaze)
                {
                    ExhibitMaterialTuning.ApplyCeladonTuning(model, dto.id, dto.name, dto.category);
                }
                if (!decor && playLoadAnimation)
                {
                    ExhibitTransitionController.PlayOnModel(model, dto.id, loadAnimationDuration, loadAnimationRise, loadAnimationStartScale);
                }
                slot.modelLoaded = true;
            }
            else
            {
                slot.placeholder = true;
                slot.failed = !draco;
                if (draco) slot.dracoSkipped = true;
            }

            if (!decor && createPedestals)
            {
                CreatePedestal(holder.transform, groundPos, placeRadius, pedH, pedestalStyle);
                CreatePlaque(holder.transform, groundPos, placeRadius, pedH, dto, slot.displayIndex);
            }

            if (model != null)
            {
                if (addColliders) AddDisplayColliders(holder, modelBounds);
                if (!decor)
                {
                    if (addSpotlights) CreateSpotlight(holder.transform, groundPos, placeRadius, pedH, modelBounds, slot.pos);
                    Turntable turntable = model.AddComponent<Turntable>();
                    turntable.rpm = turntableRpm;
                }
            }
            else
            {
                float phPedH = decor ? (slot.onCounter ? decorCounterHeight : 0f) : pedH;
                GameObject ph = CreatePlaceholderCard(holder, slot, groundPos, phPedH, draco, failReason);
                Bounds phBounds = ComputeBounds(ph);
                if (addColliders) AddDisplayColliders(holder, phBounds);
                if (!decor && addSpotlights) CreateSpotlight(holder.transform, groundPos, placeRadius, pedH, phBounds, slot.pos);
            }

            ExhibitInfo info = holder.AddComponent<ExhibitInfo>();
            info.SetExtended(dto, IndexVersion, slot.displayIndex, slot.exhibitTotal, slot.groupTitle);

            if (model != null)
            {
                int triCount = CountTriangles(model);
                if (decor)
                {
                    Nb9Log.V("[Extended] 场景陈设实例化完成 " + dto.id + "（" + dto.name + "） model_tris=" + triCount +
                              " pos=" + groundPos.ToString("F1") + " baseY=" + baseY.ToString("F2") +
                              " scale=" + scale.ToString("F2") + " counter=" + slot.onCounter);
                }
                else
                {
                    Nb9Log.V("[Extended] 实例化完成 " + dto.id + "（" + dto.name + "） model_tris=" + triCount +
                              " pos=" + groundPos.ToString("F1") + " scale=" + scale.ToString("F2") +
                              " pedestal=" + ExhibitPedestalBuilder.StyleLabel(pedestalStyle) +
                              " pedestalH=" + pedH.ToString("F2") + " pedestalR=" + placeRadius.ToString("F2") +
                              " batch=" + (slot.batch + 1) + " display=" + slot.displayIndex + "/" + slot.exhibitTotal);
                }
            }
            else
            {
                Debug.LogWarning("[Extended] " + dto.id + "（" + dto.name + "）使用占位牌：" +
                                 (draco ? ("Draco 解码失败" + (string.IsNullOrEmpty(failReason) ? "" : "：" + failReason)) : (failReason ?? "未知原因")));
            }
            yield break;
        }

        // ------------------------------------------------------------------ 占位牌
        GameObject CreatePlaceholderCard(GameObject holder, SlotState slot, Vector3 groundPos, float pedH, bool draco, string reason)
        {
            GameObject ph = new GameObject("Placeholder");
            ph.transform.SetParent(holder.transform, false);
            ph.transform.position = new Vector3(groundPos.x, groundPos.y + pedH + 0.66f, groundPos.z);
            ph.transform.rotation = Quaternion.identity;
            Transform t = ph.transform;

            const float bw = 0.88f, bh = 0.58f;
            ExhibitStyle.CreatePlate(t, "Board", bw, bh, 0.03f, ExhibitStyle.SignBackMat);
            ExhibitStyle.CreatePlate(t, "Accent", 0.05f, bh, 0.02f, ExhibitStyle.SignTrimMat)
                .localPosition = new Vector3(-bw * 0.5f + 0.055f, 0f, -0.022f);

            string title = draco ? "Draco 解码失败" : "模型未加载";
            string sub = draco
                ? "未能解码 Draco 压缩模型\n展签 / 许可 / 署名仍可查看"
                : ((string.IsNullOrEmpty(reason) ? "请稍后重试" : reason) + "\n展签 / 许可 / 署名仍可查看");
            TextMesh tm = ExhibitStyle.CreateText("Title", title, ExhibitStyle.TextAmberColor, TextAnchor.MiddleCenter, TextAlignment.Center);
            ExhibitStyle.Fit(tm, bw - 0.22f, 0.10f);
            ExhibitStyle.Attach(tm, t, new Vector3(0.03f, 0.14f, -0.028f));
            TextMesh subTm = ExhibitStyle.CreateText("Sub", sub, ExhibitStyle.TextMainColor, TextAnchor.MiddleCenter, TextAlignment.Center);
            ExhibitStyle.Fit(subTm, bw - 0.22f, 0.26f);
            ExhibitStyle.Attach(subTm, t, new Vector3(0.03f, -0.09f, -0.028f));
            return ph;
        }

        // ------------------------------------------------------------------ 展台 / 铭牌 / 聚光 / 碰撞
        void CreatePedestal(Transform parent, Vector3 groundPos, float radius, float height, PedestalStyle style)
        {
            // 与主展区共用同一套展台家族（圆台 / 方形阶梯台 / 宽矮鼓台 / 高脚细柱台）。
            ExhibitPedestalBuilder.Build(parent, groundPos, radius, height, addColliders, style);
        }

        void CreatePlaque(Transform parent, Vector3 groundPos, float radius, float height, ExtendedItemDto dto, int displayIndex)
        {
            string displayName = string.IsNullOrEmpty(dto.name) ? dto.id : dto.name;
            string meta = "EX" + displayIndex.ToString("00") +
                          (string.IsNullOrEmpty(dto.category) ? "" : " · " + dto.category) +
                          (string.IsNullOrEmpty(dto.license) ? "" : " · " + ShortLicense(dto.license));
            float plateW = Mathf.Min(Mathf.Max(plaqueWidth, 0.56f), radius * 2f);
            const float padX = 0.045f, padY = 0.040f, gap = 0.028f;
            float maxTextW = plateW - padX * 2f;
            const float baseCs = 0.05f;

            TextMesh nameTm = ExhibitStyle.CreateText("PlaqueName", displayName, ExhibitStyle.TextMainColor, TextAnchor.MiddleCenter, TextAlignment.Center);
            const float maxSingleNameH = 0.125f, minSingleNameH = 0.085f, maxTwoLineNameH = 0.24f;
            Vector2 single = ExhibitStyle.Measure(nameTm, baseCs);
            float singleK = Mathf.Min(maxTextW / single.x, maxSingleNameH / single.y);
            float singleH = single.y * singleK;
            Vector2 nameSize;
            if (singleH < minSingleNameH && displayName.Length >= 4)
            {
                nameTm.text = ExhibitStyle.SplitBalanced(displayName, true);
                nameSize = ExhibitStyle.Fit(nameTm, maxTextW, maxTwoLineNameH, baseCs);
            }
            else
            {
                nameTm.characterSize = baseCs * singleK;
                nameSize = single * singleK;
            }
            TextMesh metaTm = ExhibitStyle.CreateText("PlaqueMeta", meta, ExhibitStyle.TextAmberColor, TextAnchor.MiddleCenter, TextAlignment.Center);
            Vector2 metaSize = ExhibitStyle.Fit(metaTm, maxTextW, 0.062f, baseCs);

            float plateH = padY * 2f + nameSize.y + gap + metaSize.y;
            const float thickness = 0.022f;
            GameObject plaque = new GameObject("Plaque");
            plaque.transform.SetParent(parent, false);
            Transform pt = plaque.transform;
            const float tiltDeg = 36f;
            float tilt = tiltDeg * Mathf.Deg2Rad;
            float topY = groundPos.y + height;
            float zFront = groundPos.z - radius - 0.012f;
            Vector3 c;
            c.x = groundPos.x;
            c.y = topY + 0.035f - (plateH * 0.5f) * Mathf.Cos(tilt) - (thickness * 0.5f) * Mathf.Sin(tilt);
            c.z = zFront - (plateH * 0.5f) * Mathf.Sin(tilt) + (thickness * 0.5f) * Mathf.Cos(tilt);
            pt.position = c;
            pt.rotation = Quaternion.Euler(tiltDeg, 0f, 0f);

            ExhibitStyle.CreatePlate(pt, "Trim", plateW + 0.026f, plateH + 0.026f, 0.012f, ExhibitStyle.PlaqueTrimMat)
                .localPosition = new Vector3(0f, 0f, 0.012f);
            ExhibitStyle.CreatePlate(pt, "Face", plateW, plateH, thickness, ExhibitStyle.PlaqueBackMat)
                .localPosition = new Vector3(0f, 0f, 0.002f);
            float faceZ = -(thickness * 0.5f) - 0.006f;
            float nameY = padY + metaSize.y + gap + nameSize.y * 0.5f - plateH * 0.5f;
            ExhibitStyle.Attach(nameTm, pt, new Vector3(0f, nameY, faceZ));
            float metaY = padY + metaSize.y * 0.5f - plateH * 0.5f;
            ExhibitStyle.Attach(metaTm, pt, new Vector3(0f, metaY, faceZ));
        }

        static string ShortLicense(string license)
        {
            if (string.IsNullOrEmpty(license)) return "";
            if (license.IndexOf("CC BY-NC-ND", StringComparison.OrdinalIgnoreCase) >= 0) return "CC BY-NC-ND";
            if (license.IndexOf("CC BY-SA", StringComparison.OrdinalIgnoreCase) >= 0) return "CC BY-SA 4.0";
            if (license.IndexOf("CC BY", StringComparison.OrdinalIgnoreCase) >= 0) return "CC BY 4.0";
            if (license.IndexOf("CC0", StringComparison.OrdinalIgnoreCase) >= 0) return "CC0";
            if (license.IndexOf("课程", StringComparison.Ordinal) >= 0) return "课程自建";
            return license.Length > 12 ? license.Substring(0, 12) : license;
        }

        void CreateSpotlight(Transform parent, Vector3 groundPos, float radius, float height, Bounds modelBounds, Vector3 slotPos)
        {
            GameObject go = new GameObject("Spot");
            go.transform.SetParent(parent, false);
            float topY = groundPos.y + height;
            float targetY = Mathf.Lerp(topY, modelBounds.max.y, 0.55f);
            Vector3 target = new Vector3(groundPos.x, targetY, groundPos.z);
            float side = Mathf.Max(0.38f, radius * 0.52f);
            Vector3 pos = new Vector3(groundPos.x - side, topY + 2.35f, groundPos.z - radius - 0.75f);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation((target - pos).normalized, Vector3.up);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = spotlightAngle;
            l.range = spotlightRange;
            l.intensity = spotlightIntensity;
            l.color = new Color(1f, 0.89f, 0.78f, 1f);
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.Auto;
            l.enabled = false;
            _spots.Add(new SpotEntry { light = l, pos = slotPos });
        }

        static void AddDisplayColliders(GameObject holder, Bounds bounds)
        {
            GameObject hit = new GameObject("Hitbox");
            hit.transform.SetParent(holder.transform, false);
            hit.transform.position = bounds.center;
            hit.transform.rotation = Quaternion.identity;
            BoxCollider bc = hit.AddComponent<BoxCollider>();
            bc.size = bounds.size + new Vector3(0.04f, 0.04f, 0.04f);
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
                Mesh mesh = filters[i].sharedMesh;
                if (mesh == null) continue;
                for (int s = 0; s < mesh.subMeshCount; s++) tris += (int)(mesh.GetIndexCount(s) / 3u);
            }
            return tris;
        }

        // ------------------------------------------------------------------ 入口大厅场景陈设（非展品）
        void CreateDecorCounter(Transform root)
        {
            float floorY = groundY;
            const float topT = 0.06f;
            float counterTop = Mathf.Max(0.3f, decorCounterHeight);
            float bodyH = Mathf.Max(0.1f, counterTop - topT);
            Material bodyMat = ExhibitStyle.Mat("DecorCounterBody", new Color(0.135f, 0.105f, 0.085f, 1f), 0.18f);
            Material topMat = ExhibitStyle.Mat("DecorCounterTop", new Color(0.30f, 0.25f, 0.20f, 1f), 0.28f);

            GameObject counter = new GameObject("Decor_CafeCounter");
            counter.transform.SetParent(root, false);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(counter.transform, false);
            body.transform.position = new Vector3(DecorCounterCenterX, floorY + bodyH * 0.5f, DecorCounterCenterZ);
            body.transform.localScale = new Vector3(DecorCounterWidth - 0.08f, bodyH, DecorCounterDepth - 0.06f);
            MeshRenderer br = body.GetComponent<MeshRenderer>();
            if (br != null) { br.sharedMaterial = bodyMat; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; br.receiveShadows = true; }

            GameObject top = GameObject.CreatePrimitive(PrimitiveType.Cube);
            top.name = "Top";
            top.transform.SetParent(counter.transform, false);
            top.transform.position = new Vector3(DecorCounterCenterX, floorY + counterTop - topT * 0.5f, DecorCounterCenterZ);
            top.transform.localScale = new Vector3(DecorCounterWidth, topT, DecorCounterDepth);
            MeshRenderer tr = top.GetComponent<MeshRenderer>();
            if (tr != null) { tr.sharedMaterial = topMat; tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; tr.receiveShadows = true; }

            // 前沿细琥珀条，呼应展厅导视语言
            ExhibitStyle.CreatePlate(counter.transform, "FrontTrim", DecorCounterWidth - 0.16f, 0.025f, 0.012f, ExhibitStyle.SignTrimMat)
                .position = new Vector3(DecorCounterCenterX, floorY + counterTop - topT - 0.06f, DecorCounterCenterZ - DecorCounterDepth * 0.5f - 0.012f);
            Nb9Log.V("[Extended] 入口大厅咖啡陈设矮柜已生成 pos=(" + DecorCounterCenterX + "," + floorY + "," + DecorCounterCenterZ + ")");
        }

        // ------------------------------------------------------------------ 导览牌 / 署名条 / 分区吊牌
        void BuildSigns(Transform root)
        {
            GameObject signs = new GameObject(SignsRootName);
            signs.transform.SetParent(root, false);
            CreateGuideBoard(signs.transform);
            CreateZoneBanner(signs.transform);
            Nb9Log.V("[Extended] 特别展导视已生成：导览牌 1 块（含许可署名条）+ 分区吊牌 1 块");
        }

        void CreateGuideBoard(Transform parent)
        {
            // 西侧特别展区入口，面向南（入口方向）；从主厅向西步行即可看到。
            GameObject node = new GameObject("Sign_ExtendedGuide");
            node.transform.SetParent(parent, false);
            node.transform.position = new Vector3(-24.4f, groundY, -45.8f);
            node.transform.rotation = Quaternion.identity;
            Transform t = node.transform;

            const float boardW = 2.16f, boardH = 1.62f, boardCy = 1.52f, padX = 0.17f, textZ = -0.036f;
            float left = -boardW * 0.5f + padX;
            float maxW = boardW - padX * 2f;
            float top = boardCy + boardH * 0.5f;

            ExhibitStyle.CreatePlate(t, "Base", 0.92f, 0.07f, 0.48f, ExhibitStyle.SignBackMat).localPosition = new Vector3(0f, 0.035f, 0.02f);
            ExhibitStyle.CreatePlate(t, "Post", 0.16f, 0.86f, 0.12f, ExhibitStyle.SignBackMat).localPosition = new Vector3(0f, 0.47f, 0.03f);
            ExhibitStyle.CreatePlate(t, "Board", boardW, boardH, 0.06f, ExhibitStyle.SignBackMat).localPosition = new Vector3(0f, boardCy, 0f);
            ExhibitStyle.CreatePlate(t, "Accent", 0.055f, boardH, 0.02f, ExhibitStyle.SignTrimMat)
                .localPosition = new Vector3(-boardW * 0.5f + 0.04f, boardCy, -0.04f);
            // 底部许可署名条
            ExhibitStyle.CreatePlate(t, "AttributionStrip", boardW - 0.12f, 0.24f, 0.02f, ExhibitStyle.PlaqueBackMat)
                .localPosition = new Vector3(0f, boardCy - boardH * 0.5f + 0.16f, -0.035f);
            ExhibitStyle.CreatePlate(t, "AttributionAccent", 0.035f, 0.24f, 0.015f, ExhibitStyle.SignTrimMat)
                .localPosition = new Vector3(-boardW * 0.5f + 0.085f, boardCy - boardH * 0.5f + 0.16f, -0.047f);

            TextMesh eyebrow = ExhibitStyle.CreateText("Eyebrow", "SPECIAL EXHIBITION · 特别展区", ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(eyebrow, maxW, 0.055f);
            ExhibitStyle.Attach(eyebrow, t, new Vector3(left, top - 0.145f, textZ));

            TextMesh title = ExhibitStyle.CreateText("Title", "早期机械与开放许可馆藏", ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(title, maxW, 0.140f);
            ExhibitStyle.Attach(title, t, new Vector3(left, top - 0.300f, textZ));

            int totalAssets = _earlyCount + _openCount + _stageGCount + _task15Count;
            int exhibitBatches = 0;
            for (int i = 0; i < _batches.Count; i++) exhibitBatches += _batches[i].Count > 0 ? 1 : 0;
            TextMesh sub = ExhibitStyle.CreateText("Sub", totalAssets + " 件资产 · " + exhibitBatches + " 个展品小批次 + 入口大厅陈设 · 按需加载", ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(sub, maxW, 0.065f);
            ExhibitStyle.Attach(sub, t, new Vector3(left, top - 0.425f, textZ));

            ExhibitStyle.CreatePlate(t, "Divider", maxW, 0.008f, 0.012f, ExhibitStyle.SignTrimMat)
                .localPosition = new Vector3(0f, top - 0.510f, -0.034f);

            TextMesh lines = ExhibitStyle.CreateText("Lines",
                "A　课程早期机械/器物（" + _earlyCount + " 件；咖啡机×2、摆钟位于入口大厅）\nB　开放许可 · 原馆藏（" + _openCount + " 件，CC0 / CC BY-NC-ND）\nC　阶段 G 新增开放许可（" + _stageGCount + " 件，北段展区）\nD　任务 15 教学示意候选（" + _task15Count + " 件，同类器物 / 非馆藏真品）\n返回主厅：沿南侧通道向东步行",
                ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            lines.lineSpacing = 1.20f;
            ExhibitStyle.Fit(lines, maxW, 0.50f);
            ExhibitStyle.Attach(lines, t, new Vector3(left, top - 0.82f, textZ));

            TextMesh strip = ExhibitStyle.CreateText("AttributionText",
                "开放许可资产按许可展示 · CC BY-NC-ND 原样展示 / CC BY·CC BY-SA 标注改编与署名 / CC0 保留署名",
                ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(strip, maxW - 0.04f, 0.085f);
            ExhibitStyle.Attach(strip, t, new Vector3(left + 0.02f, boardCy - boardH * 0.5f + 0.165f, -0.050f));
        }

        void CreateZoneBanner(Transform parent)
        {
            GameObject node = new GameObject("Sign_ExtendedZone");
            node.transform.SetParent(parent, false);
            // 贴装在特别展区西侧主题立面导览板上方，面向展区内部（朝东）；不再悬在楼梯口上方遮挡视线
            node.transform.position = new Vector3(-39.455f, groundY + 3.05f, -28f);
            node.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            Transform t = node.transform;

            const float bw = 4.4f, bh = 0.56f;
            ExhibitStyle.CreatePlate(t, "Plate", bw, bh, 0.05f, ExhibitStyle.SignBackMat);
            ExhibitStyle.CreatePlate(t, "Accent", 0.06f, bh, 0.02f, ExhibitStyle.SignTrimMat)
                .localPosition = new Vector3(-bw * 0.5f + 0.075f, 0f, -0.034f);
            float left = -bw * 0.5f + 0.20f, maxW = bw - 0.40f;
            TextMesh title = ExhibitStyle.CreateText("Title", "SPECIAL EXHIBITION · 特别展区", ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(title, maxW, 0.17f);
            ExhibitStyle.Attach(title, t, new Vector3(left, 0.075f, -0.036f));
            TextMesh sub = ExhibitStyle.CreateText("Sub", "早期机械 " + _earlyCount + " 件 · 开放许可 " + (_openCount + _stageGCount + _task15Count) + " 件（含任务 15 教学示意）", ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(sub, maxW, 0.080f);
            ExhibitStyle.Attach(sub, t, new Vector3(left, -0.145f, -0.036f));
            for (int i = 0; i < 2; i++)
            {
                float rx = (i == 0 ? -1f : 1f) * (bw * 0.5f - 0.30f);
                ExhibitStyle.CreateCylinder(t, "Rod", 0.016f, 1.7f, new Vector3(rx, bh * 0.5f + 0.85f, 0f), ExhibitStyle.RodMat);
            }
        }
    }
}