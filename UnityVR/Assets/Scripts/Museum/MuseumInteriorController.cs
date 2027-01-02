using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Style = NB9.Exhibits.ExhibitStyle;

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
    [Header("室外连通区域白模压曝（R42，可回退）")]
    [Tooltip("true：对北大厅/二层平台/连接桥区域原始 3d66 白模做运行时 MPB 压曝（不改共享材质/场景）")]
    public bool tuneOpenAirMassing = true;
    [Range(0.45f, 1f)]
    [Tooltip("白模 _Color 亮度缩放（越小越暗，建议 0.68–0.78）")]
    public float openAirColorScale = 0.72f;
    [Tooltip("压曝后叠的暖灰色调（避免纯蓝白，贴近石材/米灰）")]
    public Color openAirWarmTint = new Color(0.98f, 0.94f, 0.88f, 1f);
    [Header("R103 二层平台/中庭顶棚压曝（可回退）")]
    [Tooltip("3d66 顶棚大字面材质名包含此关键字时，不受体积门槛限制，按独立比例压暗（R103 定位：23572205-031_DS 顶棚在光照下裁到全白）")]
    public string openAirRoofMaterialHint = "23572205-031_DS";
    [Range(0.15f, 1f)]
    [Tooltip("顶棚 _Color 亮度缩放（越小越暗；0.45 实测由奶油白裁切回到可见纹理的暖灰）")]
    public float openAirRoofColorScale = 0.45f;
    public int OpenAirMassingTunedCount { get; private set; }
    [Header("R60 大楼梯默认出生视角收口（可回退）")]
    [Tooltip("true：压暗 M_TourTravertine 踏步并给大楼梯导视牌背面补默认视角可见的导览面（仅运行时，不改场景/共享材质）")]
    public bool tuneGrandStairFocal = true;
    [Range(0.55f, 1f)]
    [Tooltip("大楼梯踏步 _Color 亮度缩放（越小越暗，避免仰视时发白过曝）")]
    public float grandStairStepScale = 0.72f;
    [Tooltip("大楼梯踏步压暗后叠的暖色调（保持洞石暖米色，不发灰）")]
    public Color grandStairStepWarmTint = new Color(1.0f, 0.95f, 0.88f, 1f);
    public int GrandStairStepsTuned { get; private set; }
    public bool GrandStairSignBackFilled { get; private set; }
    [Header("R66 入口门厅蓝门坡道收口（可回退）")]
    [Tooltip("true：把入口门厅南侧 _VR_EntranceRamp 收窄到 2.5m 并改成暖石材色，避免巨大深灰斜板挡门")]
    public bool tuneEntranceRamp = true;
    public bool EntranceRampTuned { get; private set; }

    public int ZoneCount { get; private set; }
    /// <summary>逻辑关注分区数（≤maxActiveZones；keepZonesResident=true 时不再代表视觉可见分区数）。</summary>
    public int ActiveZoneCount { get; private set; }
    /// <summary>当前实际处于激活显示状态的分区数（固定层常驻时应等于 ZoneCount）。</summary>
    public int ResidentZoneCount { get; private set; }
    public string ActiveZoneIds { get; private set; }
    public string CurrentZoneId { get; private set; }
    public string PreloadedZoneId { get; private set; }
    public int PanelMountCount { get; private set; }
    public int HemuduNarrativeNodeCount { get; private set; }
    public int ThreeHallNarrativeNodeCount { get; private set; }
    public int NorthHallWayfindingNodeCount { get; private set; }
    public const string HemuduNarrativeRootName = "Hemudu_NarrativeNodes";
    public const string ThreeHallNarrativeRootName = "ThreeHall_NarrativeNodes";
    public const string NorthHallWayfindingRootName = "NorthHall_Wayfinding";
    const float HemuduFloorY = -0.7f;
    const float NorthHallFloorY = -0.65f;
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
        HemuduNarrativeNodeCount = EnsureHemuduNarrativeNodes(transform);
        ThreeHallNarrativeNodeCount = EnsureThreeHallNarrativeNodes(transform);
        NorthHallWayfindingNodeCount = EnsureNorthHallWayfinding(transform);
        CombineInteriorMoodStatics();
        // R83：北馆展亭聚落（放在静态合并之后创建，自带合并，不并入既有分区）
        NorthWingGalleryController.Ensure(transform);
        GameObject partitions = GameObject.Find("_HallPartitions");
        if (partitions != null)
        {
            // 隔断由数百块静态墙片/门洞/灯带组成但只共用少量材质，运行时按材质合并可显著降低批次。
            NB9.Exhibits.ExhibitMeshCombiner.CombineByMaterial(partitions, "_HallPartitions");
            TunePartitionClerestory(partitions);
        }
        CombineTourStatics();
        TuneGrandStairFocal();
        TuneEntranceRamp();
        TuneOpenAirMassing();
        EvaluateNow();
    }

    /// <summary>
    /// R78 性能：_VR_Setup/_VR_Tour 由 251 个小 MeshRenderer（楼梯踏步/门框/平台等，合计仅约 3k 三角形）
    /// 组成，但每帧约占 250 个 DrawCall。按子组 + 材质合并可压到约 10 组；BoxCollider 与 DoorController
    /// 保留在原子节点上，带脚本的 BlueDoors 不参与合并。
    /// </summary>
    /// <summary>
    /// R82 性能：_VR_InteriorMood 下 7 个 Zone_* 装饰分区（含未激活分区）与叙事节点/导视仍由
    /// 433 个单材质静态小 Renderer 组成（多数仅 1~20 面），逐个子组（含未激活）按材质合并；
    /// 合并网格留在原分区根下，随分区 SetActive 显隐；带脚本节点与不可读网格跳过。
    /// </summary>
    void CombineInteriorMoodStatics()
    {
        Transform mood = transform;
        int groups = 0;
        int children = 0;
        for (int i = 0; i < mood.childCount; i++)
        {
            Transform child = mood.GetChild(i);
            if (child == null) continue;
            children++;
            groups += NB9.Exhibits.ExhibitMeshCombiner.CombineByMaterial(child.gameObject, "_VR_InteriorMood/" + child.name, true, true, true);
        }
        Nb9Log.V("[Perf] _VR_InteriorMood 静态合并完成：" + children + " 个子组 → " + groups + " 组（带脚本/不可读跳过）");
    }

    void CombineTourStatics()
    {
        GameObject setup = GameObject.Find("_VR_Setup");
        if (setup == null) return;
        Transform tour = setup.transform.Find("_VR_Tour");
        if (tour == null) return;
        string[] groupNames = { "Portals", "FloorsAndRamps", "GrandStair", "Terraces" };
        int groups = 0;
        for (int i = 0; i < groupNames.Length; i++)
        {
            Transform g = tour.Find(groupNames[i]);
            if (g == null) continue;
            groups += NB9.Exhibits.ExhibitMeshCombiner.CombineByMaterial(g.gameObject, "_VR_Tour/" + groupNames[i], true, true);
        }
        Nb9Log.V("[Perf] _VR_Tour 静态合并完成：" + groups + " 组（BlueDoors 跳过）");
    }

    /// <summary>
    /// R66：入口门厅南侧蓝门前的 _VR_EntranceRamp 原始宽 3.9m、深灰材质，平视时会像一块巨大灰斜板挡在门前。
    /// 运行时收窄到 2.5m（仍覆盖 1.6m 双开门）并用 MaterialPropertyBlock 调成与地面洞石接近的暖石材色，不改场景与共享材质。
    /// </summary>
    public int TuneEntranceRamp()
    {
        EntranceRampTuned = false;
        if (!tuneEntranceRamp) return 0;
        GameObject ramp = GameObject.Find("_VR_EntranceRamp");
        if (ramp == null) return 0;
        Vector3 s = ramp.transform.localScale;
        if (s.x > 2.5f)
        {
            s.x = 2.5f;
            ramp.transform.localScale = s;
        }
        Renderer r = ramp.GetComponent<Renderer>();
        if (r != null)
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor("_Color", new Color(0.60f, 0.54f, 0.46f, 1f));
            r.SetPropertyBlock(block);
        }
        EntranceRampTuned = true;
        Nb9Log.V("[InteriorMood] 入口蓝门坡道收口：宽度 2.5m，暖石材色");
        return 1;
    }

    /// <summary>
    /// R42 室外连通区域白模压曝：仅用 MaterialPropertyBlock 对北大厅/二层平台/连接桥区域的
    /// 原始 3d66 白模 Renderer 压暗并叠暖灰（不改 sharedMaterial、不新增材质/灯光/碰撞，
    /// 跳过天空/透明/文字/展品与超大跨区地面），关掉 tuneOpenAirMassing 即可回退。
    /// </summary>
    public int TuneOpenAirMassing()
    {
        OpenAirMassingTunedCount = 0;
        if (!tuneOpenAirMassing) return 0;
        Renderer[] renderers = FindObjectsOfType<Renderer>();
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        float scale = Mathf.Clamp(openAirColorScale, 0.45f, 1f);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            Bounds b = r.bounds;
            Vector3 p = b.center;
            Material m = r.sharedMaterial;
            if (m == null || !m.HasProperty("_Color")) continue;
            string mn = m.name ?? string.Empty;
            bool roofLike = !string.IsNullOrEmpty(openAirRoofMaterialHint) && mn.IndexOf(openAirRoofMaterialHint, StringComparison.Ordinal) >= 0;
            if (!roofLike)
            {
                bool north = p.x >= -25f && p.x <= 25f && p.z >= -1.5f && p.z <= 25f && p.y <= 12f;
                bool upper = p.y > 9.5f && p.x >= -36f && p.x <= 24f && p.z >= -16f && p.z <= 24f;
                if (!north && !upper) continue;
                if (b.size.x > 60f || b.size.z > 60f || b.size.y > 25f) continue;
            }
            if (m.renderQueue >= 3000) continue;
            if (r.GetComponent<TextMesh>() != null || r.GetComponentInParent<NB9.Exhibits.ExhibitInfo>() != null) continue;
            if (mn.IndexOf("3d66-", StringComparison.Ordinal) != 0) continue;
            Color c = m.GetColor("_Color");
            float lum = c.r * 0.3f + c.g * 0.6f + c.b * 0.1f;
            if ((!roofLike && lum < 0.78f) || c.a < 0.8f) continue;
            r.GetPropertyBlock(block);
            float useScale = roofLike ? Mathf.Clamp(openAirRoofColorScale, 0.15f, 1f) : scale;
            Color tuned = new Color(
                c.r * useScale * openAirWarmTint.r,
                c.g * useScale * openAirWarmTint.g,
                c.b * useScale * openAirWarmTint.b,
                c.a);
            block.SetColor("_Color", tuned);
            if (m.HasProperty("_EmissionColor"))
            {
                Color e = m.GetColor("_EmissionColor");
                if (e.maxColorComponent > 0.05f) block.SetColor("_EmissionColor", e * 0.5f);
            }
            r.SetPropertyBlock(block);
            OpenAirMassingTunedCount++;
        }
        Nb9Log.V("[InteriorMood] 室外白模压曝：MPB 处理 " + OpenAirMassingTunedCount + " 个 Renderer（scale=" + scale +
                 "，开关=" + tuneOpenAirMassing + "）");
        return OpenAirMassingTunedCount;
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

    /// <summary>
    /// R60：默认出生点（-28, -0.63, -38.5，面向 +Z 大楼梯）的视觉收口：
    /// 1）M_TourTravertine 楼梯踏面在仰视+暖光下接近奶油白，用 MPB 压暗到 0.72 并叠轻微暖色，恢复洞石质感；
    /// 2）楼梯口导视牌 GrandStair_Sign_Totem 在 R28 改为面向北侧来客后，南侧（默认出生视角）只剩一块空白深色背板，
    ///    在背面补一套金线+标题+两行指引的世界空间文字（面向出生视角，Z 略高于立柱正面避免被立柱遮挡）。
    /// 只在运行时生成，不改场景/共享材质；重建 Play 时完全可复现。
    /// </summary>
    void TuneGrandStairFocal()
    {
        GrandStairStepsTuned = 0;
        GrandStairSignBackFilled = false;
        if (!tuneGrandStairFocal) return;

        float scale = Mathf.Clamp(grandStairStepScale, 0.55f, 1f);
        Color warm = grandStairStepWarmTint;
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        GameObject grandStair = GameObject.Find("GrandStair");
        if (grandStair != null)
        {
            // R78：_VR_Tour 静态合并后踏步在 GrandStair/CombinedMeshes 下，同时覆盖旧 Steps 子树，
            // 保证合并后仍能对 M_TourTravertine 套用压暗 MPB。
            Renderer[] renderers = grandStair.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Material m = r.sharedMaterial;
                if (m == null || m.name != "M_TourTravertine") continue;
                if (!m.HasProperty("_Color")) continue;
                Color c = m.GetColor("_Color");
                r.GetPropertyBlock(block);
                block.SetColor("_Color", new Color(c.r * scale * warm.r, c.g * scale * warm.g, c.b * scale * warm.b, c.a));
                r.SetPropertyBlock(block);
                GrandStairStepsTuned++;
            }
        }

        GameObject totem = GameObject.Find("GrandStair_Sign_Totem");
        if (totem == null) return;
        Transform totemT = totem.transform;
        if (totemT.Find("SpawnFace") != null)
        {
            GrandStairSignBackFilled = true;
            return;
        }
        Material gold = null;
        Material dark = null;
        Material[] allMats = Resources.FindObjectsOfTypeAll<Material>();
        for (int i = 0; i < allMats.Length; i++)
        {
            Material mm = allMats[i];
            if (mm == null) continue;
            if (gold == null && mm.name == "M_HallPartition_LobbyGoldTrim") gold = mm;
            if (dark == null && mm.name == "M_Hall_SignBack") dark = mm;
        }
        if (gold == null) gold = Style.PlaqueTrimMat;
        if (dark == null) dark = Style.SignBackMat;

        Transform face = new GameObject("SpawnFace").transform;
        face.SetParent(totemT, false);
        face.localPosition = Vector3.zero;
        face.localRotation = Quaternion.identity;
        face.localScale = Vector3.one;
        // 原立柱（0.10m 厚）比背板（0.06m 厚）还靠外 2cm，会在南侧牌面中央露出一条木柱；
        // 先铺一块与牌面同尺寸的深色衬板（略盖住立柱正面），再放金线与文字，保证南侧是一整块干净的导览牌。
        const float faceZ = 0.068f; // 衬板外表面在局部 z≈0.063，文字/金线再靠外 5mm

        AddGrandStairBackPlate(face, "BackFacePlate", new Vector3(0f, 1.45f, 0.056f),
            new Vector3(1.95f, 0.82f, 0.014f), dark);
        AddGrandStairBackPlate(face, "BackAccentBar", new Vector3(0.895f, 1.50f, faceZ),
            new Vector3(0.028f, 0.66f, 0.016f), gold);
        AddGrandStairBackPlate(face, "BackRule", new Vector3(0.135f, 1.385f, faceZ),
            new Vector3(1.30f, 0.012f, 0.010f), gold);

        AddGrandStairBackText(face, "BackEyebrow", "宁波博物馆 · 一层展厅", Style.TextAmberColor, 1.665f, 0.085f, faceZ);
        AddGrandStairBackText(face, "BackHeadline", "由此进入 · 参观展厅", Style.TextMainColor, 1.520f, 0.200f, faceZ);
        AddGrandStairBackText(face, "BackNote1", "登梯上行　→　二层 · 圆明园兽首厅", Style.TextDimColor, 1.278f, 0.105f, faceZ);
        AddGrandStairBackText(face, "BackNote2", "两侧通道 · 一层五厅与特别展 A–D 区", Style.TextDimColor, 1.152f, 0.105f, faceZ);
        GrandStairSignBackFilled = true;
        Nb9Log.V("[InteriorMood] 大楼梯默认视角收口：踏步 MPB " + GrandStairStepsTuned + " 个（scale=" + scale +
                 "），导视牌背面补齐=" + GrandStairSignBackFilled);
    }

    static void AddGrandStairBackPlate(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        go.transform.localScale = localScale;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
    }

    static void AddGrandStairBackText(Transform parent, string name, string text, Color color,
        float localY, float maxHeight, float localZ)
    {
        TextMesh tm = Style.CreateText(name, text, color, TextAnchor.MiddleLeft, TextAlignment.Left);
        Style.Fit(tm, 1.55f, maxHeight);
        Style.Attach(tm, parent, new Vector3(0.80f, localY, localZ));
        // 父节点（导视牌根）旋转 180°，子文字再转 180° 后世界朝向与出生视角相对，正读
        tm.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        MeshRenderer mr = tm.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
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
    /// 河姆渡·民俗厅中后段轻量叙事节点（R40 试点，运行时可回退且不写场景 YAML）：
    /// 中段东墙 z=-34.2 低矮长凳 + 墙面窄叙事牌（干栏式建筑与稻作生活）；
    /// 北段西墙 z=-14.0 低矮骨耜示意展台 + 墙面窄叙事牌（骨耜与稻作）；
    /// 全部复用 ExhibitStyle 共享材质/无碰撞，约 18 个 Renderer，不挡中轴与展品。
    /// </summary>
    public static int EnsureHemuduNarrativeNodes(Transform root)
    {
        if (root == null) return 0;
        Transform nodeRoot = root.Find(HemuduNarrativeRootName);
        if (nodeRoot == null)
        {
            GameObject go = new GameObject(HemuduNarrativeRootName);
            go.transform.SetParent(root, false);
            nodeRoot = go.transform;
            BuildHemuduNarrativeNodes(nodeRoot);
        }
        return nodeRoot.childCount > 0 ? 2 : 0;
    }

    static void BuildHemuduNarrativeNodes(Transform root)
    {
        // 中段东墙：长凳 + 「干栏与稻作」窄叙事牌（面向厅内西侧）
        GameObject mid = new GameObject("Hemudu_Mid_BenchPlaque");
        mid.transform.SetParent(root, false);
        mid.transform.position = new Vector3(-0.95f, HemuduFloorY, -34.2f);
        Transform mt = mid.transform;
        Style.CreatePlate(mt, "BenchBase", 1.55f, 0.07f, 0.42f, Style.SignBackMat).localPosition = new Vector3(0f, 0.035f, 0.02f);
        Style.CreatePlate(mt, "BenchSeat", 1.55f, 0.10f, 0.46f, Style.PlaqueBackMat).localPosition = new Vector3(0f, 0.44f, 0.02f);
        Style.CreatePlate(mt, "BenchLegL", 0.09f, 0.40f, 0.38f, Style.SignBackMat).localPosition = new Vector3(-0.64f, 0.22f, 0.02f);
        Style.CreatePlate(mt, "BenchLegR", 0.09f, 0.40f, 0.38f, Style.SignBackMat).localPosition = new Vector3(0.64f, 0.22f, 0.02f);

        CreateNarrativePlaque(mt, "Plaque_Mid_DwellingRice",
            new Vector3(0.52f, 1.70f, 0f), 90f, "CHAPTER · 干栏与稻作", "干栏式建筑与稻作生活",
            "河姆渡先民临水架屋、以稻为食；干栏木构抬离潮湿地面，榫卯与木板拼成七千年前的聚落日常。",
            1.28f, 0.84f);

        // 北段西墙：骨耜示意展台（无碰撞）+ 「骨耜与稻作」窄叙事牌（面向厅内东侧）
        GameObject north = new GameObject("Hemudu_North_BoneSi");
        north.transform.SetParent(root, false);
        north.transform.position = new Vector3(-9.55f, HemuduFloorY, -14.0f);
        Transform nt = north.transform;
        Style.CreatePlate(nt, "Plinth", 0.82f, 0.62f, 0.54f, Style.SignBackMat).localPosition = new Vector3(0f, 0.31f, 0f);
        Style.CreatePlate(nt, "PlinthCap", 0.92f, 0.05f, 0.62f, Style.PlaqueBackMat).localPosition = new Vector3(0f, 0.645f, 0f);
        Transform handle = Style.CreateCylinder(nt, "BoneSiHandle", 0.026f, 0.68f, new Vector3(0f, 1.02f, 0f), Style.SignBackMat);
        handle.localRotation = Quaternion.Euler(0f, 0f, -32f);
        Transform blade = Style.CreatePlate(nt, "BoneSiBlade", 0.26f, 0.36f, 0.045f, Style.SignTrimMat);
        blade.localPosition = new Vector3(0.02f, 1.04f, 0f);
        blade.localRotation = Quaternion.Euler(0f, 90f, 0f);

        CreateNarrativePlaque(nt, "Plaque_North_BoneSi",
            new Vector3(-1.15f, 1.70f, 0f), -90f, "CHAPTER · 骨耜与稻作", "骨耜 · 七千年前的农具",
            "以兽骨修磨成刃、绑于木柄，河姆渡先民用它翻土、开沟；稻谷与农具一起，留下了长江下游最早的稻作记忆。",
            1.28f, 0.84f);
        Nb9Log.V("[InteriorMood] 河姆渡中后段轻量叙事节点已生成：2 处（长凳+立牌、骨耜展台+立牌）");
    }

    static GameObject CreateNarrativePlaque(Transform parent, string name, Vector3 localPos, float yaw,
        string eyebrow, string title, string body, float width, float height)
    {
        GameObject node = new GameObject(name);
        node.transform.SetParent(parent, false);
        node.transform.localPosition = localPos;
        node.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Transform t = node.transform;
        Style.CreatePlate(t, "Board", width, height, 0.05f, Style.SignBackMat);
        Style.CreatePlate(t, "Accent", 0.045f, height - 0.04f, 0.02f, Style.SignTrimMat)
            .localPosition = new Vector3(-width * 0.5f + 0.045f, 0f, -0.034f);
        float left = -width * 0.5f + 0.12f, maxW = width - 0.22f;
        TextMesh eb = Style.CreateText("Eyebrow", eyebrow, Style.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
        Style.Fit(eb, maxW, 0.050f);
        Style.Attach(eb, t, new Vector3(left, height * 0.5f - 0.11f, -0.036f));
        TextMesh ti = Style.CreateText("Title", title, Style.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
        Style.Fit(ti, maxW, 0.138f);
        Style.Attach(ti, t, new Vector3(left, height * 0.5f - 0.25f, -0.036f));
        TextMesh bo = Style.CreateText("Body", WrapNarrativeText(body, 17), Style.TextDimColor, TextAnchor.UpperLeft, TextAlignment.Left);
        bo.lineSpacing = 1.14f;
        Style.Fit(bo, maxW, height - 0.34f);
        Style.Attach(bo, t, new Vector3(left, height * 0.5f - 0.30f, -0.036f));
        return node;
    }

    static string WrapNarrativeText(string text, int maxChars)
    {
        if (string.IsNullOrEmpty(text) || maxChars <= 0) return text ?? string.Empty;
        StringBuilder sb = new StringBuilder();
        string forbiddenStarts = "，。；、：？！）】》」";
        int line = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch == '\n')
            {
                sb.Append(ch);
                line = 0;
                continue;
            }
            if (line >= maxChars && forbiddenStarts.IndexOf(ch) < 0)
            {
                sb.Append('\n');
                line = 0;
            }
            sb.Append(ch);
            line++;
        }
        return sb.ToString();
    }

    /// <summary>
    /// R41：把河姆渡试点推广到越窑青瓷/青铜银器/明清竹刻三厅（运行时生成，不改场景 YAML、无碰撞）：
    /// 每厅北段侧墙 1 处轻量主题节点（窄叙事牌 + 低矮长凳或小型示意展台），每厅 ≤10 Renderer。
    /// </summary>
    public static int EnsureThreeHallNarrativeNodes(Transform root)
    {
        if (root == null) return 0;
        Transform nodeRoot = root.Find(ThreeHallNarrativeRootName);
        if (nodeRoot == null)
        {
            GameObject go = new GameObject(ThreeHallNarrativeRootName);
            go.transform.SetParent(root, false);
            nodeRoot = go.transform;
            BuildThreeHallNarrativeNodes(nodeRoot);
        }
        return nodeRoot.childCount > 0 ? 3 : 0;
    }

    static void BuildThreeHallNarrativeNodes(Transform root)
    {
        // 越窑青瓷厅（x -22..-11）：北段东墙 z=-14.5，窑火与青釉牌 + 低矮长凳
        GameObject celadon = new GameObject("Celadon_NarrativeNode");
        celadon.transform.SetParent(root, false);
        celadon.transform.position = new Vector3(-11.95f, HemuduFloorY, -14.5f);
        Transform ct = celadon.transform;
        CreateLowNarrativeBench(ct, "CeladonBench", new Vector3(0f, 0f, 0f), 90f, 1.55f);
        CreateNarrativePlaque(ct, "Plaque_Celadon_KilnGlaze",
            new Vector3(0.52f, 1.70f, 0f), 90f, "CHAPTER · 窑火与青釉", "窑火与青釉 · 越窑秘色",
            "九秋风露越窑开，夺得千峰翠色来；西晋鸡头壶、五代秘色碗与唐宋茶事，在明州窑火里连成一线。",
            1.28f, 0.84f);

        // 青铜银器厅（x 0..11）：北段东墙 z=-14.0，铜钺与银塔牌 + 铜钺低模示意展台
        GameObject bronze = new GameObject("Bronze_NarrativeNode");
        bronze.transform.SetParent(root, false);
        bronze.transform.position = new Vector3(9.55f, HemuduFloorY, -14.0f);
        Transform bt = bronze.transform;
        Style.CreatePlate(bt, "Plinth", 0.82f, 0.62f, 0.54f, Style.SignBackMat).localPosition = new Vector3(0f, 0.31f, 0f);
        Style.CreatePlate(bt, "PlinthCap", 0.92f, 0.05f, 0.62f, Style.PlaqueBackMat).localPosition = new Vector3(0f, 0.645f, 0f);
        Transform yue = Style.CreatePlate(bt, "BronzeYue", 0.26f, 0.34f, 0.045f, Style.SignTrimMat);
        yue.localPosition = new Vector3(0f, 0.86f, 0f);
        yue.localRotation = Quaternion.Euler(0f, -90f, 0f);
        CreateNarrativePlaque(bt, "Plaque_Bronze_RitesFaith",
            new Vector3(1.15f, 1.70f, 0f), 90f, "CHAPTER · 礼器与信仰", "铜钺与银塔 · 礼器与信仰",
            "羽人竞渡纹铜钺记录古越人的水行与仪礼；南宋银殿、银塔以锤揲镂刻供奉信仰，也把建筑缩进掌中。",
            1.28f, 0.84f);

        // 明清竹刻厅（x 11..22）：北段西墙 z=-14.5，竹影文房牌 + 低矮长凳
        GameObject bamboo = new GameObject("Bamboo_NarrativeNode");
        bamboo.transform.SetParent(root, false);
        bamboo.transform.position = new Vector3(11.95f, HemuduFloorY, -14.5f);
        Transform bt2 = bamboo.transform;
        CreateLowNarrativeBench(bt2, "BambooBench", new Vector3(0f, 0f, 0f), 90f, 1.55f);
        CreateNarrativePlaque(bt2, "Plaque_Bamboo_CarvingStudy",
            new Vector3(-0.52f, 1.70f, 0f), -90f, "CHAPTER · 竹影文房", "竹影入境 · 以刀代笔",
            "明清竹人取竹筠为纸、刻刀为笔；笔筒、杯盏与留青山水中，透着文房清玩与士人风骨。",
            1.28f, 0.84f);
        Nb9Log.V("[InteriorMood] 青瓷/青铜/竹刻三厅中后段轻量叙事节点已生成：3 处（各 8–9 Renderer/0 Collider）");
    }

    static void CreateLowNarrativeBench(Transform parent, string name, Vector3 localPos, float yaw, float width)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Transform t = go.transform;
        Style.CreatePlate(t, "BenchBase", width, 0.07f, 0.42f, Style.SignBackMat).localPosition = new Vector3(0f, 0.035f, 0.02f);
        Style.CreatePlate(t, "BenchSeat", width, 0.10f, 0.46f, Style.PlaqueBackMat).localPosition = new Vector3(0f, 0.44f, 0.02f);
        Style.CreatePlate(t, "BenchLegL", 0.09f, 0.40f, 0.38f, Style.SignBackMat).localPosition = new Vector3(-0.64f, 0.22f, 0.02f);
        Style.CreatePlate(t, "BenchLegR", 0.09f, 0.40f, 0.38f, Style.SignBackMat).localPosition = new Vector3(0.64f, 0.22f, 0.02f);
    }

    /// <summary>
    /// R43 北大厅地面动线（运行时不封墙、无碰撞、不改场景 YAML）。
    /// R81：按用户要求清空中轴石带，不再生成两块落地导视牌（展会/导视牌均不进入中轴），
    /// 仅保留 1 条低矮无碰撞的金色中轴引导地贴+双斜杠箭头；共 3 Renderer、0 Collider。
    /// </summary>
    public const string NorthHallWayfindingRoot = NorthHallWayfindingRootName;
    public static int EnsureNorthHallWayfinding(Transform root)
    {
        if (root == null) return 0;
        Transform nodeRoot = root.Find(NorthHallWayfindingRootName);
        if (nodeRoot == null)
        {
            GameObject go = new GameObject(NorthHallWayfindingRootName);
            go.transform.SetParent(root, false);
            nodeRoot = go.transform;
            BuildNorthHallWayfinding(nodeRoot);
        }
        return 0;
    }

    static void BuildNorthHallWayfinding(Transform root)
    {
        // R81：中轴两侧为纯通行连接带，不放置任何落地导视牌/展牌/展品；仅保留地面引导线。
        // 中轴引导地贴：金色长条 + 端头双斜杠箭头，沿中轴出口向北，低矮无碰撞
        GameObject guide = new GameObject("NorthHall_FloorGuide");
        guide.transform.SetParent(root, false);
        guide.transform.position = new Vector3(-0.65f, NorthHallFloorY, 3.40f);
        Transform gt = guide.transform;
        Transform strip = Style.CreatePlate(gt, "GuideStrip", 0.30f, 0.018f, 5.40f, Style.SignTrimMat);
        strip.localPosition = new Vector3(0f, 0.016f, 0f);
        Transform chL = Style.CreatePlate(gt, "GuideArrowL", 0.42f, 0.018f, 0.09f, Style.SignTrimMat);
        chL.localPosition = new Vector3(-0.11f, 0.017f, 2.55f);
        chL.localRotation = Quaternion.Euler(0f, 42f, 0f);
        Transform chR = Style.CreatePlate(gt, "GuideArrowR", 0.42f, 0.018f, 0.09f, Style.SignTrimMat);
        chR.localPosition = new Vector3(0.11f, 0.017f, 2.55f);
        chR.localRotation = Quaternion.Euler(0f, -42f, 0f);
        Nb9Log.V("[InteriorMood] 北大厅中轴净空：0 块落地导视牌 + 1 条中轴引导地贴（3 Renderer/0 Collider）");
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