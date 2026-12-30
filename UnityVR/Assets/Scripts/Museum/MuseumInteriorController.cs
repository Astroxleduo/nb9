using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 宁波博物馆内部场景还原 · 阶段 3：运行时分区延迟加载与展陈落位（Runtime-only）。
///
/// 挂在 _VR_InteriorMood 根节点（或由 AutoBootstrap 在进入 SampleScene Play 时自动挂载）：
/// - 固定场景层默认常驻显示（keepZonesResident=true）：7 个分区/47 个轻量占位不随玩家走远整区消失，避免墙、展台、展板、装饰突然弹出/消失；
/// - 仍按玩家位置计算“逻辑关注分区”（预加载 14 m 内当前分区与最近邻区，同时关注上限 2；离开 20 m 后不再关注），用于日志/探针与灯光管理；
/// - 仅当 keepZonesResident=false 时才恢复旧的分区 SetActive 延迟加载/卸载行为（便于回退对照）；
/// - 同步控制 EmissiveStrip_&lt;zone&gt; 灯槽与根下 2 盏无阴影实时灯的启停；固定层常驻时灯槽保持亮起、2 盏灯保持启用；
/// - 在 _VR_InteriorMood/Mood_PanelMounts 下补齐 12 个展板挂点空物体（仅坐标/朝向/尺寸标记，无碰撞、无渲染器）；
/// - 不触碰 _VR_* / Doors / ExhibitManager / ExhibitSignage，不占用 Exhibit_* 命名，不新增碰撞体或材质实例。
/// </summary>
public class MuseumInteriorController : MonoBehaviour
{
    public const string RootName = "_VR_InteriorMood";
    public const string ZonePrefix = "Zone_";
    public const string EmissiveStripPrefix = "EmissiveStrip_";
    public const string PanelMountRootName = "Mood_PanelMounts";
    public const int HardMaxActiveZones = 2;
    public const float HardPreloadMeters = 14f;
    public const float HardUnloadMeters = 20f;

    [Header("运行时预算（与 museum_interior_layout.json 一致）")]
    public float preloadMeters = HardPreloadMeters;
    public float unloadMeters = HardUnloadMeters;
    public int maxActiveZones = HardMaxActiveZones;
    public float updateInterval = 0.2f;
    public bool manageLights = true;
    [Header("固定物常驻（避免整区突然出现/消失）")]
    [Tooltip("true：7 个分区与灯槽常驻显示，仅计算逻辑关注分区；false：回退为旧的按距离 SetActive 分区延迟加载")]
    public bool keepZonesResident = true;
    public bool createPanelMounts = true;

    public int ZoneCount { get; private set; }
    /// <summary>逻辑关注分区数（≤maxActiveZones；keepZonesResident=true 时不再代表视觉可见分区数）。</summary>
    public int ActiveZoneCount { get; private set; }
    /// <summary>当前实际处于激活显示状态的分区数（固定层常驻时应等于 ZoneCount）。</summary>
    public int ResidentZoneCount { get; private set; }
    public string ActiveZoneIds { get; private set; }
    public string CurrentZoneId { get; private set; }
    public string PreloadedZoneId { get; private set; }
    public int PanelMountCount { get; private set; }
    public Vector3 LastViewerPosition { get; private set; }
    public string ZoneDistances { get; private set; }

    class ZoneRuntime
    {
        public string id;
        public Transform root;
        public Vector3 center;
        public Vector2 sizeXZ;
        public float distance;
        public bool active;
    }

    class PanelMountSpec
    {
        public readonly string id;
        public readonly Vector3 position;
        public readonly Vector3 rotation;
        public readonly float width;
        public readonly float height;

        public PanelMountSpec(string id, Vector3 position, Vector3 rotation, float width, float height)
        {
            this.id = id;
            this.position = position;
            this.rotation = rotation;
            this.width = width;
            this.height = height;
        }
    }

    // 与 backend/content/exhibits.json 的 panels 一致；仅在装饰层预留空挂点，不改展品/换展协议。
    static readonly PanelMountSpec[] PanelSpecs =
    {
        new PanelMountSpec("p01-intro", new Vector3(-6f, 1.6f, -50.8f), new Vector3(0f, 0f, 0f), 1.8f, 1.2f),
        new PanelMountSpec("p02-bronze", new Vector3(-13.5f, 1.6f, -47f), new Vector3(0f, 90f, 0f), 1.8f, 1.2f),
        new PanelMountSpec("p03-celadon-jar", new Vector3(-13.5f, 1.6f, -42.5f), new Vector3(0f, 90f, 0f), 1.8f, 1.2f),
        new PanelMountSpec("p04-celadon-tea", new Vector3(-13.5f, 1.6f, -38f), new Vector3(0f, 90f, 0f), 1.8f, 1.2f),
        new PanelMountSpec("p05-celadon-pillow", new Vector3(-13.5f, 1.6f, -33.5f), new Vector3(0f, 90f, 0f), 1.8f, 1.2f),
        new PanelMountSpec("p06-changsha", new Vector3(13.5f, 1.6f, -46f), new Vector3(0f, -90f, 0f), 1.8f, 1.2f),
        new PanelMountSpec("p07-silver", new Vector3(13.5f, 1.6f, -38f), new Vector3(0f, -90f, 0f), 1.8f, 1.2f),
        new PanelMountSpec("p08-hemudu", new Vector3(13.5f, 1.6f, -31f), new Vector3(0f, -90f, 0f), 1.8f, 1.2f),
        new PanelMountSpec("p09-sedan", new Vector3(-4f, 1.6f, -27.8f), new Vector3(0f, 180f, 0f), 1.8f, 1.2f),
        new PanelMountSpec("p10-bamboo", new Vector3(4f, 1.6f, -27.8f), new Vector3(0f, 180f, 0f), 1.8f, 1.2f),
        new PanelMountSpec("p11-visit", new Vector3(0f, 1.6f, -50.8f), new Vector3(0f, 0f, 0f), 1.8f, 1.2f),
        new PanelMountSpec("p12-credits", new Vector3(6f, 1.6f, -50.8f), new Vector3(0f, 0f, 0f), 1.8f, 1.2f)
    };

    ZoneRuntime[] _zones;
    readonly Dictionary<string, GameObject> _strips = new Dictionary<string, GameObject>(StringComparer.Ordinal);
    Light[] _lights;
    Transform _viewer;
    float _lastUpdateTime = -999f;
    bool _initialized;
    bool _evaluatedOnce;
    bool _loggedOnce;
    bool _suppressLegacyHallProps;
    string _lastLoggedSignature = "";

    /// <summary>
    /// 进入 SampleScene Play 时若 _VR_InteriorMood 存在则自动挂载本控制器（不改场景文件）。
    /// 未生成内部场景层时不报错、不创建任何对象。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBootstrap()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != "SampleScene") return;
        GameObject root = GameObject.Find(RootName);
        if (root == null) return;
        MuseumInteriorController controller = root.GetComponent<MuseumInteriorController>();
        if (controller == null)
        {
            controller = root.AddComponent<MuseumInteriorController>();
            Nb9Log.V("[InteriorMood] 自动挂载 MuseumInteriorController（场景 " + scene.name + "）");
        }
    }

    void Awake()
    {
        Initialize();
    }

    void Start()
    {
        if (createPanelMounts) PanelMountCount = EnsurePanelMounts(transform);
        GameObject partitions = GameObject.Find("_HallPartitions");
        if (partitions != null)
        {
            // 隔断由数百块静态墙片/门洞/灯带组成但只共用少量材质，运行时按材质合并可显著降低批次。
            NB9.Exhibits.ExhibitMeshCombiner.CombineByMaterial(partitions, "_HallPartitions");
            TunePartitionClerestory(partitions);
        }
        EvaluateNow();
    }

    /// <summary>高窗（Clerestory）原发光过曝成白色矩形，压成低亮暖灰嵌板，保留建筑层次。</summary>
    static void TunePartitionClerestory(GameObject partitions)
    {
        if (partitions == null) return;
        Renderer[] renderers = partitions.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            Material mat = r.sharedMaterial;
            if (mat == null || mat.name != "M_HallPartition_Clerestory") continue;
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", new Color(0.14f, 0.11f, 0.07f, 1f));
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.35f, 0.33f, 0.30f, 1f));
            return;
        }
    }

    void Update()
    {
        float interval = Mathf.Max(0.05f, updateInterval);
        if (Time.unscaledTime - _lastUpdateTime < interval) return;
        EvaluateNow();
    }

    void Initialize()
    {
        if (_initialized) return;
        _initialized = true;
        preloadMeters = Mathf.Clamp(preloadMeters, 1f, HardPreloadMeters);
        unloadMeters = Mathf.Clamp(unloadMeters, preloadMeters, HardUnloadMeters);
        maxActiveZones = Mathf.Clamp(maxActiveZones, 1, HardMaxActiveZones);

        List<ZoneRuntime> zones = new List<ZoneRuntime>();
        _strips.Clear();
        foreach (Transform child in transform)
        {
            if (child.name.StartsWith(ZonePrefix, StringComparison.Ordinal))
            {
                string id = child.name.Substring(ZonePrefix.Length);
                Vector3 pos = child.position;
                zones.Add(new ZoneRuntime
                {
                    id = id,
                    root = child,
                    center = new Vector3(pos.x, 0f, pos.z),
                    sizeXZ = ResolveZoneSize(id, child),
                    active = child.gameObject.activeSelf
                });
            }
            else if (child.name.StartsWith(EmissiveStripPrefix, StringComparison.Ordinal))
            {
                string zoneId = child.name.Substring(EmissiveStripPrefix.Length);
                if (!_strips.ContainsKey(zoneId)) _strips[zoneId] = child.gameObject;
            }
        }
        _zones = zones.ToArray();
        ZoneCount = _zones.Length;
        _lights = GetComponentsInChildren<Light>(true);
        ActiveZoneCount = 0;
        ResidentZoneCount = 0;
        ActiveZoneIds = "";
        CurrentZoneId = "";
        PreloadedZoneId = "";
        ZoneDistances = "";

        // 多展厅隔断已把原大厅切成五个独立展厅：旧主题分区里的展台、玻璃柜、长凳、花槽等
        // 是旧开放大厅布景，放在新展厅内会与新展位/动线重叠，进入常驻状态时统一停用（仅保留入口建筑区）。
        _suppressLegacyHallProps = GameObject.Find("_HallPartitions") != null;
        if (_suppressLegacyHallProps)
        {
            // 旧开放大厅按材质合并的整层布景会穿过新展厅，改由 _HallPartitions 的展厅墙、吊顶与灯带呈现。
            Transform legacyAtmo = transform.Find("AtmosphereFill");
            if (legacyAtmo != null && legacyAtmo.gameObject.activeSelf) legacyAtmo.gameObject.SetActive(false);
            Transform legacyAtrium = transform.Find("V2_CentralAtrium");
            if (legacyAtrium != null && legacyAtrium.gameObject.activeSelf) legacyAtrium.gameObject.SetActive(false);
            GameObject legacySecondFloor = GameObject.Find("V2_SecondFloor");
            if (legacySecondFloor != null && legacySecondFloor.activeSelf) legacySecondFloor.SetActive(false);
            for (int i = 0; i < _zones.Length; i++)
            {
                ZoneRuntime z = _zones[i];
                if (z.root == null) continue;
                if (z.id != "zone_architecture")
                {
                    if (z.root.gameObject.activeSelf) z.root.gameObject.SetActive(false);
                }
                else
                {
                    Transform screen = z.root.Find("P_arch_screen");
                    if (screen != null && screen.gameObject.activeSelf) screen.gameObject.SetActive(false);
                }
            }
        }
    }

    static Vector2 ResolveZoneSize(string id, Transform zoneRoot)
    {
        switch (id)
        {
            case "zone_architecture": return new Vector2(28f, 14f);
            case "zone_hemudu": return new Vector2(16f, 20f);
            case "zone_celadon": return new Vector2(16f, 20f);
            case "zone_port": return new Vector2(14f, 19f);
            case "zone_tianyi": return new Vector2(14f, 17f);
            case "zone_reddowry": return new Vector2(14f, 12f);
            case "zone_rooftop": return new Vector2(14f, 18f);
        }

        Bounds bounds = new Bounds(zoneRoot.position, Vector3.zero);
        bool any = false;
        foreach (Renderer renderer in zoneRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (!any)
            {
                bounds = renderer.bounds;
                any = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }
        if (!any) return new Vector2(4f, 4f);
        return new Vector2(Mathf.Max(2f, bounds.size.x), Mathf.Max(2f, bounds.size.z));
    }

    static float DistanceToZoneXZ(Vector2 point, ZoneRuntime zone)
    {
        float halfX = zone.sizeXZ.x * 0.5f;
        float halfZ = zone.sizeXZ.y * 0.5f;
        float dx = Mathf.Max(Mathf.Abs(point.x - zone.center.x) - halfX, 0f);
        float dz = Mathf.Max(Mathf.Abs(point.y - zone.center.z) - halfZ, 0f);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    Vector3 ResolveViewerPosition()
    {
        if (_viewer == null)
        {
            GameObject player = GameObject.Find("_VR_Player");
            if (player != null)
            {
                _viewer = player.transform;
            }
            else
            {
                Camera cam = Camera.main;
                if (cam != null) _viewer = cam.transform;
            }
        }
        if (_viewer != null) return _viewer.position;
        return new Vector3(-0.65f, 0.3f, -73.5f);
    }

    /// <summary>立即按当前玩家位置评估分区激活状态。</summary>
    public void EvaluateNow()
    {
        EvaluateInternal(ResolveViewerPosition());
    }

    /// <summary>按指定位置评估（供 Play 回归/探针使用，不改变玩家真实位置）。</summary>
    public int EvaluateAt(Vector3 viewerPosition)
    {
        EvaluateInternal(viewerPosition);
        return ActiveZoneCount;
    }

    void EvaluateInternal(Vector3 viewerPosition)
    {
        Initialize();
        LastViewerPosition = viewerPosition;
        _lastUpdateTime = Time.unscaledTime;
        if (_zones == null || _zones.Length == 0)
        {
            ActiveZoneCount = 0;
            ActiveZoneIds = "";
            CurrentZoneId = "";
            PreloadedZoneId = "";
            ZoneDistances = "";
            return;
        }

        float preload = Mathf.Clamp(preloadMeters, 1f, HardPreloadMeters);
        float unload = Mathf.Clamp(unloadMeters, preload, HardUnloadMeters);
        int limit = Mathf.Clamp(maxActiveZones, 1, HardMaxActiveZones);
        bool firstEvaluation = !_evaluatedOnce;
        Vector2 point = new Vector2(viewerPosition.x, viewerPosition.z);

        List<int> candidates = new List<int>();
        int nearest = -1;
        for (int i = 0; i < _zones.Length; i++)
        {
            ZoneRuntime z = _zones[i];
            float d = DistanceToZoneXZ(point, z);
            z.distance = d;
            bool wasActive = !firstEvaluation && (z.active || (z.root != null && z.root.gameObject.activeSelf));
            if (d <= preload || (wasActive && d <= unload)) candidates.Add(i);
            if (nearest < 0 || d < _zones[nearest].distance ||
                (Mathf.Approximately(d, _zones[nearest].distance) && string.CompareOrdinal(z.id, _zones[nearest].id) < 0))
            {
                nearest = i;
            }
        }
        candidates.Sort(delegate(int a, int b)
        {
            int c = _zones[a].distance.CompareTo(_zones[b].distance);
            if (c != 0) return c;
            return string.CompareOrdinal(_zones[a].id, _zones[b].id);
        });

        bool[] desired = new bool[_zones.Length];
        int picked = 0;
        for (int k = 0; k < candidates.Count && picked < limit; k++)
        {
            desired[candidates[k]] = true;
            picked++;
        }

        bool changed = false;
        int residentCount = 0;
        List<int> activeIndices = new List<int>();
        for (int i = 0; i < _zones.Length; i++)
        {
            ZoneRuntime z = _zones[i];
            bool on = desired[i];
            // 固定物常驻：分区根与灯槽始终显示，不再因离开 20 m 整区 SetActive(false) 造成眼前消失；
            // 逻辑关注分区（desired）仍按 14/20 m 与上限 2 计算，供日志/探针与兼容旧回归使用。
            bool visualOn = keepZonesResident || on;
            if (_suppressLegacyHallProps && z.id != "zone_architecture") visualOn = false;
            if (z.root != null && z.root.gameObject.activeSelf != visualOn)
            {
                z.root.gameObject.SetActive(visualOn);
                changed = true;
            }
            if (z.active != on)
            {
                z.active = on;
                changed = true;
            }
            if (visualOn) residentCount++;
            GameObject strip;
            if (_strips.TryGetValue(z.id, out strip) && strip != null && strip.activeSelf != visualOn)
            {
                strip.SetActive(visualOn);
                changed = true;
            }
            if (on) activeIndices.Add(i);
        }
        ResidentZoneCount = residentCount;

        activeIndices.Sort(delegate(int a, int b)
        {
            int c = _zones[a].distance.CompareTo(_zones[b].distance);
            if (c != 0) return c;
            return string.CompareOrdinal(_zones[a].id, _zones[b].id);
        });

        List<string> activeIds = new List<string>();
        for (int i = 0; i < activeIndices.Count; i++) activeIds.Add(_zones[activeIndices[i]].id);
        ActiveZoneCount = activeIds.Count;
        ActiveZoneIds = string.Join(",", activeIds.ToArray());
        CurrentZoneId = (ActiveZoneCount > 0 && nearest >= 0) ? _zones[nearest].id : "";
        PreloadedZoneId = activeIds.Count > 1 ? activeIds[1] : "";

        bool anyActive = keepZonesResident ? ResidentZoneCount > 0 : ActiveZoneCount > 0;
        if (manageLights && _lights != null)
        {
            for (int i = 0; i < _lights.Length; i++)
            {
                Light l = _lights[i];
                if (l != null && l.enabled != anyActive) l.enabled = anyActive;
            }
        }

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < _zones.Length; i++)
        {
            if (i > 0) sb.Append(";");
            sb.Append(_zones[i].id).Append(":").Append(_zones[i].distance.ToString("F1"));
            if (desired[i]) sb.Append("*");
        }
        ZoneDistances = sb.ToString();
        _evaluatedOnce = true;

        string signature = ActiveZoneIds + "|" + CurrentZoneId + "|" + ActiveZoneCount;
        if (!_loggedOnce || changed || signature != _lastLoggedSignature)
        {
            Nb9Log.V("[InteriorMood] 当前分区=" + (string.IsNullOrEmpty(CurrentZoneId) ? "无" : CurrentZoneId) +
                      " 关注分区=[" + ActiveZoneIds + "] 数量=" + ActiveZoneCount + "/" + limit +
                      " 常驻显示分区=" + ResidentZoneCount + "/" + ZoneCount + " 常驻=" + keepZonesResident +
                      " 预加载=" + preload + "m 卸载=" + unload + "m 距离=" + ZoneDistances);
            _lastLoggedSignature = signature;
            _loggedOnce = true;
        }
    }

    /// <summary>
    /// 幂等创建/刷新 _VR_InteriorMood/Mood_PanelMounts 下的 12 个展板挂点空物体（无碰撞、无渲染器）。
    /// 仅记录 backend/content/exhibits.json 的 position/rotation/width/height，不改变展品或换展协议。
    /// </summary>
    public static int EnsurePanelMounts(Transform root)
    {
        if (root == null) return 0;
        Transform mountRoot = root.Find(PanelMountRootName);
        if (mountRoot == null)
        {
            GameObject rootGo = new GameObject(PanelMountRootName);
            rootGo.transform.SetParent(root, false);
            mountRoot = rootGo.transform;
        }
        int count = 0;
        for (int i = 0; i < PanelSpecs.Length; i++)
        {
            PanelMountSpec spec = PanelSpecs[i];
            string childName = "PanelMount_" + spec.id;
            Transform child = mountRoot.Find(childName);
            if (child == null)
            {
                GameObject go = new GameObject(childName);
                go.transform.SetParent(mountRoot, false);
                child = go.transform;
            }
            child.position = spec.position;
            child.rotation = Quaternion.Euler(spec.rotation);
            child.localScale = new Vector3(Mathf.Max(0.3f, spec.width), Mathf.Max(0.2f, spec.height), 1f);
            count++;
        }
        return count;
    }
}