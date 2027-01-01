using System.Collections.Generic;
using UnityEngine;
using NB9.Exhibits;

/// <summary>
/// R83 北馆（一层北侧大厅）展亭聚落：在不封顶、不切四条直廊的前提下，
/// 围绕既有钢琴中庭布置四座形态各异的低矮展亭：
///   A 海丝瓷路 · 环厅（圆形环廊）      B 竹木百工 · 曲院（错位院落）
///   C 吉金重光 · 弧厅（背景屏后半圆壁龛） D 红妆院 · 月洞门（四合小院）
/// 展品复用主清单的数字复本，仅在观众进入对应展亭时通过 ExhibitManager 动态摆位；
/// 离开北馆（z&lt;24）后恢复 HallManager 当前常设厅的展品过滤。
/// </summary>
public class NorthWingGalleryController : MonoBehaviour
{
    public const string RootName = "_NorthWingGalleries";
    public const float FloorY = -0.7f;

    public static string ActivePavilionId { get; private set; }
    public static string ActivePavilionName { get; private set; }

    class PavilionDef
    {
        public string id;
        public string shortName;
        public string title;
        public string eyebrow;
        public string subtitle;
        public string[] ids;
        public Dictionary<string, ExhibitPlacementOverride> placements;
    }

    readonly Dictionary<string, PavilionDef> _defs = new Dictionary<string, PavilionDef>();
    readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
    ExhibitManager _em;
    HallManager _hm;
    string _activeId;
    float _nextScan;

    Material wood, pedestal, signMat, wapan, concrete, lightStrip, glassMat, planterMat;
    Material accentA, accentB, accentC, accentD, plasterA, plasterB, plasterC, plasterD, redCarpet, redLacquer;

    public static void Ensure(Transform moodRoot)
    {
        if (moodRoot == null) return;
        Transform old = moodRoot.Find(RootName);
        if (old != null) return;
        GameObject go = new GameObject(RootName);
        go.transform.SetParent(moodRoot, false);
        go.AddComponent<NorthWingGalleryController>();
    }

    void Start()
    {
        BuildAll();
    }

    // ------------------------------------------------------------------ 区域与切换
    static float Dist2D(float x, float z, float cx, float cz)
    {
        float dx = x - cx, dz = z - cz;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>返回观众所在展亭 id（不在任何展亭内返回 null）。供控制器与 HUD 共用。</summary>
    public static string PavilionIdAt(float x, float z)
    {
        if (z < 24.2f) return null;
        // C：钢琴背景屏后方的半圆壁龛厅
        if (x >= -19.8f && x <= -1.4f && z >= 53.8f && z <= 63.0f && Dist2D(x, z, -10.5f, 54.0f) <= 8.7f)
            return "north_c";
        // D：东北红妆院（月洞门内）
        if (x >= 2.0f && x <= 20.0f && z >= 45.9f && z <= 63.1f)
            return "north_d";
        // A：西南环厅
        if (Dist2D(x, z, -15.5f, 31.6f) <= 5.2f)
            return "north_a";
        // B：东南曲院
        if (x >= 0.9f && x <= 18.6f && z >= 27.4f && z <= 36.6f)
            return "north_b";
        return null;
    }

    public static string PavilionNameAt(float x, float z)
    {
        switch (PavilionIdAt(x, z))
        {
            case "north_a": return "北馆 A · 海丝瓷路厅";
            case "north_b": return "北馆 B · 竹木百工院";
            case "north_c": return "北馆 C · 吉金重光厅";
            case "north_d": return "北馆 D · 红妆院";
            default: return null;
        }
    }

    void Update()
    {
        if (Time.unscaledTime < _nextScan) return;
        _nextScan = Time.unscaledTime + 0.25f;
        GameObject player = GameObject.Find("_VR_Player");
        if (player == null) return;
        Vector3 p = player.transform.position;
        string id = PavilionIdAt(p.x, p.z);
        if (id != null)
        {
            if (id == _activeId) return;
            TryActivate(id);
        }
        else if (_activeId != null && p.z < 24.0f)
        {
            RestoreCurrentHall();
        }
    }

    void TryActivate(string id)
    {
        if (_em == null) _em = ExhibitManager.Instance;
        if (_em == null) _em = FindObjectOfType<ExhibitManager>();
        if (_em == null) return;
        PavilionDef def;
        if (!_defs.TryGetValue(id, out def)) return;
        _em.SetHallFilterWithPlacements(def.id, def.ids, def.placements, true);
        _activeId = id;
        ActivePavilionId = id;
        ActivePavilionName = def.title;
        Nb9Log.V("[NorthWing] 进入展亭 " + def.id + " (" + def.title + ") 展品=" + def.ids.Length);
    }

    void RestoreCurrentHall()
    {
        if (_em == null) _em = ExhibitManager.Instance;
        if (_hm == null) _hm = HallManager.Instance;
        string from = _activeId;
        _activeId = null;
        ActivePavilionId = null;
        ActivePavilionName = null;
        if (_em == null || _hm == null || _hm.Current == null) return;
        HallDto h = _hm.Current;
        _em.SetHallFilter(h.id, h.exhibit_ids, true);
        Nb9Log.V("[NorthWing] 离开北馆展亭(" + from + ")，恢复常设厅 " + h.id);
    }

    // ------------------------------------------------------------------ 构建入口
    void BuildAll()
    {
        LoadSharedMaterials();
        DefinePavilions();
        BuildPavilionA();
        BuildPavilionB();
        BuildPavilionC();
        BuildPavilionD();
        Nb9Log.V("[NorthWing] 北馆展亭聚落建成：A 环厅 / B 曲院 / C 弧厅 / D 红妆院");
    }

    Material Shared(string key)
    {
        Material m;
        if (_mats.TryGetValue(key, out m) && m != null) return m;
        // 从既有 V4 北厅合并材质取共享引用，保证与场景内装饰同一质感
        Transform v4 = transform.root != null ? transform.root.Find("V4_NorthHall") : null;
        if (v4 != null)
        {
            foreach (Transform c in v4.GetComponentsInChildren<Transform>(true))
            {
                if (c.name.Contains("Combined") && c.name.Contains(key))
                {
                    MeshRenderer mr = c.GetComponent<MeshRenderer>();
                    if (mr != null && mr.sharedMaterial != null)
                    {
                        _mats[key] = mr.sharedMaterial;
                        return mr.sharedMaterial;
                    }
                }
            }
        }
        _mats[key] = null;
        return null;
    }

    void LoadSharedMaterials()
    {
        wood = Shared("M_Int_Wood");
        pedestal = Shared("M_Int_Pedestal");
        // 展亭导视牌统一用哑黑牌面（M_Int_Sign 为既有条纹装饰材质，不适合做牌面）
        signMat = ExhibitStyle.SignBackMat;
        wapan = Shared("M_Int_WapanWall");
        concrete = Shared("M_Int_ConcreteBamboo");
        lightStrip = Shared("M_Int_LightStrip");
        glassMat = Shared("M_Int_GlassCase");
        planterMat = Shared("M_Int_Planter");

        if (wood == null) wood = ExhibitStyle.Mat("NW_Wood", new Color(0.20f, 0.13f, 0.08f, 1f), 0.22f);
        if (pedestal == null) pedestal = ExhibitStyle.PedestalMat;
        if (signMat == null) signMat = ExhibitStyle.SignBackMat;
        if (wapan == null) wapan = ExhibitStyle.Mat("NW_Wapan", new Color(0.36f, 0.35f, 0.33f, 1f), 0.1f);
        if (concrete == null) concrete = ExhibitStyle.Mat("NW_Concrete", new Color(0.55f, 0.53f, 0.49f, 1f), 0.12f);
        if (lightStrip == null) lightStrip = ExhibitStyle.Mat("NW_Light", new Color(0.98f, 0.80f, 0.48f, 1f), 0.1f);
        if (glassMat == null) glassMat = ExhibitStyle.Mat("NW_Glass", new Color(0.45f, 0.62f, 0.62f, 1f), 0.75f);
        if (planterMat == null) planterMat = ExhibitStyle.Mat("NW_Planter", new Color(0.25f, 0.26f, 0.20f, 1f), 0.15f);

        accentA = ExhibitStyle.Mat("NW_AccentA_Celadon", new Color(0.28f, 0.47f, 0.40f, 1f), 0.38f);
        accentB = ExhibitStyle.Mat("NW_AccentB_Bamboo", new Color(0.34f, 0.44f, 0.24f, 1f), 0.28f);
        accentC = ExhibitStyle.Mat("NW_AccentC_Bronze", new Color(0.62f, 0.44f, 0.18f, 1f), 0.48f, 0.55f);
        accentD = ExhibitStyle.Mat("NW_AccentD_Cinnabar", new Color(0.48f, 0.12f, 0.09f, 1f), 0.3f);
        plasterA = ExhibitStyle.Mat("NW_PlasterA", new Color(0.78f, 0.82f, 0.78f, 1f), 0.12f);
        plasterB = ExhibitStyle.Mat("NW_PlasterB", new Color(0.80f, 0.77f, 0.67f, 1f), 0.10f);
        plasterC = ExhibitStyle.Mat("NW_PlasterC", new Color(0.71f, 0.68f, 0.63f, 1f), 0.12f);
        plasterD = ExhibitStyle.Mat("NW_PlasterD", new Color(0.84f, 0.80f, 0.73f, 1f), 0.14f);
        redCarpet = ExhibitStyle.Mat("NW_RedCarpet", new Color(0.36f, 0.08f, 0.07f, 1f), 0.06f);
        redLacquer = ExhibitStyle.Mat("NW_RedLacquer", new Color(0.52f, 0.13f, 0.08f, 1f), 0.42f);
    }

    // ------------------------------------------------------------------ 展品摆位表
    void DefinePavilions()
    {
        // A 海丝瓷路 · 环厅：8 件越窑/长沙窑系青瓷与彩瓷，沿环内弧面向东侧入口
        AddDef("north_a", "A 环厅", "北馆 A · 海丝瓷路厅", "NORTH WING · PAVILION A",
            "越窑青瓷 · 长沙窑彩瓷 · 环廊八品",
            new[]
            {
                P("celadon_stack_jar", -18.55f, 33.00f, 20f, 1.0f, PedestalStyle.RoundClassic, 0f, 0f, false),
                P("celadon_chicken_ewer", -17.35f, 34.62f, 45f, 1.0f, PedestalStyle.RoundClassic, 0f, 0f, false),
                P("celadon_lotus_cup_saucer", -15.50f, 35.35f, 0f, 1.05f, PedestalStyle.SquareStepped, 0f, 0f, false),
                P("celadon_begonia_cup", -13.65f, 34.62f, -35f, 1.1f, PedestalStyle.SquareStepped, 0f, 0f, false),
                P("celadon_pillow", -12.45f, 33.00f, -20f, 1.0f, PedestalStyle.RoundClassic, 0f, 0f, false),
                P("celadon_mise_bowl", -13.15f, 29.90f, 0f, 1.0f, PedestalStyle.RoundClassic, 0f, 0f, false),
                P("celadon_crane_ewer", -15.50f, 28.65f, 0f, 1.0f, PedestalStyle.RoundClassic, 0f, 0f, false),
                P("changsha_ewer", -17.85f, 29.90f, 35f, 1.0f, PedestalStyle.RoundClassic, 0f, 0f, false),
            });

        // B 竹木百工 · 曲院：左室四件海丝/乐舞，右室四件竹刻，中间错位隔墙折转
        AddDef("north_b", "B 曲院", "北馆 B · 竹木百工院", "NORTH WING · PAVILION B",
            "竹刻 · 木器 · 海丝风物 · 曲院回游",
            new[]
            {
                P("wood_clog", 3.0f, 29.1f, 0f, 1.0f, PedestalStyle.SquareStepped, 0f, 0f, false),
                P("pottery_eagle_dou", 5.9f, 29.1f, 0f, 1.0f, PedestalStyle.RoundClassic, 0f, 0f, false),
                P("bronze_yue_rowing", 3.1f, 34.6f, 0f, 1.0f, PedestalStyle.RoundClassic, 0f, 0f, false),
                P("bronze_mirror_chariot", 5.9f, 34.6f, 0f, 1.0f, PedestalStyle.SquareStepped, 0f, 0f, false),
                P("bamboo_maitreya", 9.9f, 29.0f, -25f, 1.0f, PedestalStyle.RoundClassic, 0f, 0f, false),
                P("bamboo_pine_cup", 11.6f, 29.0f, 0f, 1.05f, PedestalStyle.SquareStepped, 0f, 0f, false),
                P("bamboo_brushpot", 13.1f, 28.9f, 15f, 1.0f, PedestalStyle.RoundClassic, 0f, 0f, false),
                P("bamboo_deer_cup", 16.9f, 34.4f, -30f, 1.0f, PedestalStyle.RoundClassic, 0f, 0f, false),
            });

        // C 吉金重光 · 弧厅：背景屏背后半圆壁龛，八件吉金礼器与银器沿弧对称陈列
        AddDef("north_c", "C 弧厅", "北馆 C · 吉金重光厅", "NORTH WING · PAVILION C",
            "吉金礼器 · 银楼工艺 · 半圆壁龛",
            new[]
            {
                P("si_gong_F1961.33", -5.11f, 56.51f, 180f, 0.88f, PedestalStyle.RoundClassic, 0.78f, 0.85f, false),
                P("si_fangyi_F1930.54", -6.15f, 58.06f, 180f, 0.88f, PedestalStyle.RoundClassic, 0.78f, 0.85f, false),
                P("lianhe_fanghu", -7.62f, 59.20f, 180f, 0.86f, PedestalStyle.RoundClassic, 0.78f, 0.85f, false),
                P("bronze_jianfou", -9.37f, 59.84f, 180f, 0.88f, PedestalStyle.RoundClassic, 0.78f, 0.85f, false),
                P("si_incense_burner_F1947.15", -11.23f, 59.90f, 180f, 0.82f, PedestalStyle.RoundClassic, 0.78f, 0.85f, false),
                P("si_kneeling_winged_monster_F1916.345", -13.02f, 59.39f, 180f, 0.86f, PedestalStyle.RoundClassic, 0.78f, 0.85f, false),
                P("silver_palace", -14.56f, 58.35f, 180f, 0.95f, PedestalStyle.SquareStepped, 0.72f, 0.85f, false),
                P("silver_pagoda", -15.70f, 56.89f, 180f, 0.95f, PedestalStyle.SquareStepped, 0.72f, 0.85f, false),
            });

        // D 红妆院 · 月洞门：万工轿与千工床两件大件，低矮宽鼓台展示
        AddDef("north_d", "D 红妆院", "北馆 D · 红妆院", "NORTH WING · PAVILION D",
            "万工轿 · 千工床 · 月洞门小院",
            new[]
            {
                P("sedan_chair", 8.1f, 52.6f, -90f, 1.0f, PedestalStyle.WideDrum, 0f, 0.18f, false),
                P("qiangong_bed", 14.6f, 52.4f, -90f, 1.0f, PedestalStyle.WideDrum, 0f, 0.18f, false),
            });
    }

    static ExhibitPlacementOverride P(string id, float x, float z, float rotY, float scale,
        PedestalStyle style, float radius, float height, bool featured)
    {
        return new ExhibitPlacementOverride
        {
            hallId = "north_wing",
            exhibitId = id,
            worldPosition = new Vector3(x, FloorY, z),
            rotationY = rotY,
            scaleMultiplier = scale,
            pedestalMode = "static",
            pedestalStyle = style,
            pedestalRadius = radius,
            pedestalHeight = height,
            featured = featured,
        };
    }

    void AddDef(string id, string shortName, string title, string eyebrow, string subtitle, ExhibitPlacementOverride[] items)
    {
        PavilionDef def = new PavilionDef();
        def.id = id;
        def.shortName = shortName;
        def.title = title;
        def.eyebrow = eyebrow;
        def.subtitle = subtitle;
        def.ids = new string[items.Length];
        def.placements = new Dictionary<string, ExhibitPlacementOverride>();
        for (int i = 0; i < items.Length; i++)
        {
            items[i].hallId = id;
            def.ids[i] = items[i].exhibitId;
            def.placements[items[i].exhibitId] = items[i];
        }
        _defs[id] = def;
    }

    // ------------------------------------------------------------------ 通用几何/文字工具
    Transform NewGroup(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        return go.transform;
    }

    GameObject Box(Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material mat, bool collider)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(x, y, z);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(sx, sy, sz);
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null) mr.sharedMaterial = mat;
        if (!collider)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }
        return go;
    }

    GameObject BoxRot(Transform parent, string name, Vector3 pos, Vector3 size, Quaternion rot, Material mat, bool collider)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = size;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null) mr.sharedMaterial = mat;
        if (!collider)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }
        return go;
    }

    GameObject Cylinder(Transform parent, string name, float x, float y, float z, float radius, float height, Material mat, bool collider)
    {
        // Unity 圆柱默认直径 1、高 2 → 缩放 (2r, h/2, 2r)
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(x, y, z);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null) mr.sharedMaterial = mat;
        if (!collider)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }
        return go;
    }

    GameObject Sphere(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null) mr.sharedMaterial = mat;
        Collider c = go.GetComponent<Collider>();
        if (c != null) Destroy(c);
        return go;
    }

    /// <summary>带木压顶和深色墙裙的直墙段（沿 X 或 Z，可旋转）。</summary>
    void Wall(Transform g, string name, float cx, float cz, float len, float yaw, float height, float thick,
        Material wallMat, Material trimMat, Material capMat)
    {
        Vector3 pos = new Vector3(cx, FloorY + height * 0.5f, cz);
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        BoxRot(g, name, pos, new Vector3(len, height, thick), rot, wallMat, true);
        // 压顶（不碰撞，略出挑）
        BoxRot(g, name + "_Cap", new Vector3(cx, FloorY + height + 0.055f, cz),
            new Vector3(len + 0.12f, 0.11f, thick + 0.16f), rot, capMat, false);
        // 墙裙
        BoxRot(g, name + "_Skirt", new Vector3(cx, FloorY + 0.18f, cz),
            new Vector3(len + 0.02f, 0.36f, thick + 0.05f), rot, trimMat, false);
    }

    void Combine(Transform g, string label)
    {
        ExhibitMeshCombiner.CombineByMaterial(g.gameObject, "NorthWing/" + label, true, true, false);
    }

    void SignBoard(Transform parent, string name, string eyebrow, string title, string subtitle,
        float x, float z, float yaw, Material accent, float width = 2.35f)
    {
        const float H = 1.12f, Cy = 1.55f;
        GameObject go = new GameObject(name);
        Transform t = go.transform;
        t.SetParent(parent, false);
        t.position = new Vector3(x, FloorY, z);
        t.rotation = Quaternion.Euler(0f, yaw, 0f);

        ExhibitStyle.CreatePlate(t, "Base", 0.92f, 0.07f, 0.48f, signMat).localPosition = new Vector3(0f, 0.035f, 0.02f);
        ExhibitStyle.CreatePlate(t, "Post", 0.14f, 0.86f, 0.12f, signMat).localPosition = new Vector3(0f, 0.46f, 0.03f);
        ExhibitStyle.CreatePlate(t, "Board", width, H, 0.07f, signMat).localPosition = new Vector3(0f, Cy, 0f);
        ExhibitStyle.CreatePlate(t, "Accent", 0.07f, H, 0.03f, accent).localPosition = new Vector3(-width * 0.5f + 0.06f, Cy, -0.048f);

        float left = -width * 0.5f + 0.16f;
        float maxW = width - 0.30f;
        float top = Cy + H * 0.5f;

        TextMesh eb = ExhibitStyle.CreateText("Eyebrow", eyebrow, ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
        ExhibitStyle.Fit(eb, maxW, 0.06f);
        ExhibitStyle.Attach(eb, t, new Vector3(left, top - 0.135f, -0.048f));

        TextMesh ti = ExhibitStyle.CreateText("Title", title, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
        ExhibitStyle.Fit(ti, maxW, 0.165f);
        ExhibitStyle.Attach(ti, t, new Vector3(left, top - 0.365f, -0.048f));

        TextMesh su = ExhibitStyle.CreateText("Subtitle", subtitle, ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
        ExhibitStyle.Fit(su, maxW, 0.075f);
        ExhibitStyle.Attach(su, t, new Vector3(left, top - 0.70f, -0.048f));

        TextMesh ft = ExhibitStyle.CreateText("Footer", "数字复本 · 走近展品查看详情", ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
        ExhibitStyle.Fit(ft, maxW, 0.055f);
        ExhibitStyle.Attach(ft, t, new Vector3(left, top - 0.90f, -0.048f));
    }

    // ------------------------------------------------------------------ A 海丝瓷路 · 环厅
    void BuildPavilionA()
    {
        Transform pRoot = NewGroup("Pavilion_A_CeladonRing");
        Transform g = new GameObject("Geometry").transform;
        g.SetParent(pRoot, false);

        const float cx = -15.5f, cz = 31.6f, R = 5.0f, H = 3.15f, T = 0.28f;
        const int segs = 36;
        for (int i = 0; i < segs; i++)
        {
            float a = i * 10f + 5f;
            float diffEntry = Mathf.Abs(Mathf.DeltaAngle(a, 0f));
            float diffExit = Mathf.Abs(Mathf.DeltaAngle(a, 80f));
            if (diffEntry <= 22f) continue; // 东侧主入口
            if (diffExit <= 16f) continue;  // 东北出口（通往中庭北）
            float rad = a * Mathf.Deg2Rad;
            float x = cx + R * Mathf.Cos(rad);
            float z = cz + R * Mathf.Sin(rad);
            float yaw = -(a + 90f);
            float chord = 2f * R * Mathf.Tan(5f * Mathf.Deg2Rad) + 0.05f;
            Wall(g, "A_Wall_" + i, x, z, chord, yaw, H, T, plasterA, pedestal, wood);
            // 每段内侧灯带洗墙（贴墙内侧、不碰撞）
            float lr = (R - T * 0.5f - 0.03f) * Mathf.Cos(5f * Mathf.Deg2Rad);
            float lx = cx + lr * Mathf.Cos(rad);
            float lz = cz + lr * Mathf.Sin(rad);
            BoxRot(g, "A_Light_" + i, new Vector3(lx, FloorY + H - 0.22f, lz),
                new Vector3(chord * 0.55f, 0.05f, 0.05f), Quaternion.Euler(0f, yaw, 0f), lightStrip, false);
        }

        // 入口东亚门框：木立柱 + 顶部横楣
        Vector3 e1 = new Vector3(cx + (R + 0.10f) * Mathf.Cos(-23f * Mathf.Deg2Rad), 0f, cz + (R + 0.10f) * Mathf.Sin(-23f * Mathf.Deg2Rad));
        Vector3 e2 = new Vector3(cx + (R + 0.10f) * Mathf.Cos(24f * Mathf.Deg2Rad), 0f, cz + (R + 0.10f) * Mathf.Sin(24f * Mathf.Deg2Rad));
        Box(g, "A_PostS", e1.x, FloorY + 1.65f, e1.z, 0.42f, 3.3f, 0.42f, wood, true);
        Box(g, "A_PostN", e2.x, FloorY + 1.65f, e2.z, 0.42f, 3.3f, 0.42f, wood, true);
        Box(g, "A_PostS_Accent", e1.x - 0.22f, FloorY + 1.65f, e1.z, 0.05f, 3.0f, 0.16f, accentA, false);
        Box(g, "A_PostN_Accent", e2.x - 0.20f, FloorY + 1.65f, e2.z - 0.05f, 0.05f, 3.0f, 0.16f, accentA, false);

        // 东北出口木门框
        Vector3 x1 = new Vector3(cx + (R + 0.08f) * Mathf.Cos(63f * Mathf.Deg2Rad), 0f, cz + (R + 0.08f) * Mathf.Sin(63f * Mathf.Deg2Rad));
        Vector3 x2 = new Vector3(cx + (R + 0.08f) * Mathf.Cos(98f * Mathf.Deg2Rad), 0f, cz + (R + 0.08f) * Mathf.Sin(98f * Mathf.Deg2Rad));
        Box(g, "A_ExitPostW", x1.x, FloorY + 1.55f, x1.z, 0.34f, 3.1f, 0.34f, wood, true);
        Box(g, "A_ExitPostN", x2.x, FloorY + 1.55f, x2.z, 0.34f, 3.1f, 0.34f, wood, true);

        // 环心低矮瓷片灯台（不置展品，只做环厅视觉中心）
        Cylinder(g, "A_CenterBase", cx, FloorY + 0.17f, cz, 1.45f, 0.34f, pedestal, true);
        Cylinder(g, "A_CenterTop", cx, FloorY + 0.36f, cz, 1.22f, 0.06f, accentA, false);
        Cylinder(g, "A_CenterGlow", cx, FloorY + 0.43f, cz, 0.92f, 0.08f, lightStrip, false);
        Cylinder(g, "A_CenterPedestal", cx, FloorY + 0.58f, cz, 0.48f, 0.26f, pedestal, true);

        // 环内地面环形嵌条
        for (int i = 0; i < 24; i++)
        {
            if (i % 2 == 1) continue;
            float a = i * 15f;
            float rad = a * Mathf.Deg2Rad;
            float rr = 3.55f;
            BoxRot(g, "A_FloorLine_" + i, new Vector3(cx + rr * Mathf.Cos(rad), FloorY + 0.012f, cz + rr * Mathf.Sin(rad)),
                new Vector3(0.95f, 0.02f, 0.07f), Quaternion.Euler(0f, -(a + 90f), 0f), accentA, false);
        }

        Combine(g, "Pavilion_A");

        Transform signs = new GameObject("Signs").transform;
        signs.SetParent(pRoot, false);
        PavilionDef def = _defs["north_a"];
        SignBoard(signs, "Sign_A", def.eyebrow, def.title, def.subtitle, -10.15f, 29.1f, -68f, accentA);
    }

    // ------------------------------------------------------------------ B 竹木百工 · 曲院
    void BuildPavilionB()
    {
        Transform pRoot = NewGroup("Pavilion_B_CraftCourtyard");
        Transform g = new GameObject("Geometry").transform;
        g.SetParent(pRoot, false);

        const float H = 3.05f, T = 0.28f;
        const float xMin = 1.2f, xMax = 18.2f, zMin = 27.8f, zMax = 36.2f;

        // 南、东外墙
        Wall(g, "B_South", (xMin + xMax) * 0.5f, zMin, xMax - xMin, 0f, H, T, plasterB, pedestal, wood);
        Wall(g, "B_East", xMax, (zMin + zMax) * 0.5f, zMax - zMin, 90f, H, T, plasterB, pedestal, wood);

        // 北墙留出口 x∈[14.2,16.6]
        Wall(g, "B_NorthW", (xMin + 14.2f) * 0.5f, zMax, 14.2f - xMin, 0f, H, T, plasterB, pedestal, wood);
        Wall(g, "B_NorthE", (16.6f + xMax) * 0.5f, zMax, xMax - 16.6f, 0f, H, T, plasterB, pedestal, wood);
        // 出口木门框
        Box(g, "B_ExitPostW", 14.05f, FloorY + 1.6f, zMax, 0.34f, 3.2f, 0.42f, wood, true);
        Box(g, "B_ExitPostE", 16.75f, FloorY + 1.6f, zMax, 0.34f, 3.2f, 0.42f, wood, true);
        Box(g, "B_ExitLintel", 15.4f, FloorY + H + 0.10f, zMax, 3.0f, 0.26f, 0.40f, wood, false);

        // 西墙：入口 z∈[30.7,33.5]（2.8m 宽），上方设门楣
        Wall(g, "B_WestS", xMin, (zMin + 30.7f) * 0.5f, 30.7f - zMin, 90f, H, T, plasterB, pedestal, wood);
        Wall(g, "B_WestN", xMin, (33.5f + zMax) * 0.5f, zMax - 33.5f, 90f, H, T, plasterB, pedestal, wood);
        Box(g, "B_GateHeader", xMin, FloorY + 2.675f, 32.1f, 0.36f, 0.75f, 3.15f, plasterB, false);
        Box(g, "B_GateHeaderCap", xMin, FloorY + H + 0.055f, 32.1f, 0.46f, 0.11f, 3.3f, wood, false);
        Box(g, "B_GateHeaderBeam", xMin - 0.07f, FloorY + 2.32f, 32.1f, 0.22f, 0.16f, 3.28f, wood, false);
        Box(g, "B_GatePostS", xMin, FloorY + 1.52f, 30.60f, 0.44f, 3.05f, 0.36f, wood, true);
        Box(g, "B_GatePostN", xMin, FloorY + 1.52f, 33.60f, 0.44f, 3.05f, 0.36f, wood, true);
        Box(g, "B_GateAccent", xMin - 0.18f, FloorY + 2.88f, 32.1f, 0.05f, 0.14f, 2.65f, accentB, false);

        // 室内错位隔墙 I1：x=8.2，z∈[27.8,34.2]，北端留 2.0m 绕行口
        Wall(g, "B_InnerI1", 8.2f, (zMin + 34.2f) * 0.5f, 34.2f - zMin, 90f, 2.85f, 0.24f, plasterB, pedestal, wood);
        // 隔墙西面做竹影浮雕框景（入口正对的端景墙，避免大片空墙）
        Box(g, "B_I1Frame", 8.06f, FloorY + 1.60f, 30.4f, 0.12f, 2.40f, 3.05f, wood, false);
        Box(g, "B_I1Panel", 7.99f, FloorY + 1.60f, 30.4f, 0.05f, 2.08f, 2.73f, accentB, false);
        Box(g, "B_I1LightTop", 7.96f, FloorY + 2.52f, 30.4f, 0.04f, 0.06f, 2.45f, lightStrip, false);
        for (int i = 0; i < 5; i++)
            Box(g, "B_I1Batten_" + i, 7.95f, FloorY + 1.60f, 29.25f + i * 0.58f, 0.06f, 2.04f, 0.07f, wood, false);
        Box(g, "B_InnerI1_EndPost", 8.2f, FloorY + 1.48f, 34.25f, 0.36f, 2.95f, 0.36f, wood, true);
        // 竹影屏（独立屏风，制造“移步换景”，不挡主要通行）
        BoxRot(g, "B_Screen", new Vector3(13.35f, FloorY + 1.42f, 32.7f), new Vector3(4.3f, 2.84f, 0.20f),
            Quaternion.Euler(0f, 8f, 0f), wood, true);
        BoxRot(g, "B_ScreenFace", new Vector3(13.35f, FloorY + 1.42f, 32.54f), new Vector3(3.7f, 2.30f, 0.05f),
            Quaternion.Euler(0f, 8f, 0f), accentB, false);
        BoxRot(g, "B_ScreenFace2", new Vector3(13.35f, FloorY + 1.42f, 32.86f), new Vector3(3.7f, 2.30f, 0.05f),
            Quaternion.Euler(0f, 8f, 0f), accentB, false);
        BoxRot(g, "B_ScreenPostA", new Vector3(11.25f, FloorY + 1.50f, 32.99f), new Vector3(0.22f, 3.0f, 0.40f),
            Quaternion.Euler(0f, 8f, 0f), wood, true);
        BoxRot(g, "B_ScreenPostB", new Vector3(15.45f, FloorY + 1.50f, 32.41f), new Vector3(0.22f, 3.0f, 0.40f),
            Quaternion.Euler(0f, 8f, 0f), wood, true);
        // 竹影屏双面木棂条（避免大块纯色屏面）
        float tX = Mathf.Cos(8f * Mathf.Deg2Rad), tZ = -Mathf.Sin(8f * Mathf.Deg2Rad);
        float nX = Mathf.Sin(8f * Mathf.Deg2Rad), nZ = Mathf.Cos(8f * Mathf.Deg2Rad);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int k = -2; k <= 2; k++)
            {
                float off = k * 0.66f;
                Vector3 p = new Vector3(13.35f + tX * off + nX * side * 0.182f, FloorY + 1.42f, 32.7f + tZ * off + nZ * side * 0.182f);
                BoxRot(g, "B_ScreenSlat_" + side + "_" + k, p, new Vector3(0.065f, 2.32f, 0.05f),
                    Quaternion.Euler(0f, 8f, 0f), wood, false);
            }
        }

        // 右室竹石小院：用低矮圆形竹池围边把现有竹盆 (15.5,30) 衬出来（不新增碰撞，不遮挡通行）
        Cylinder(g, "B_CourtPebble", 15.3f, FloorY + 0.035f, 30.4f, 1.75f, 0.07f, concrete, false);
        Cylinder(g, "B_CourtEdge", 15.3f, FloorY + 0.075f, 30.4f, 1.88f, 0.05f, accentB, false);

        // 墙面洗墙灯带（北墙内侧、隔墙两侧）
        Box(g, "B_LightSouth", (xMin + xMax) * 0.5f, FloorY + 2.78f, zMin + 0.18f, 13.5f, 0.05f, 0.05f, lightStrip, false);
        Box(g, "B_LightInnerE", 8.38f, FloorY + 2.55f, 31.0f, 0.05f, 0.05f, 4.2f, lightStrip, false);
        Box(g, "B_LightEast", xMax - 0.18f, FloorY + 2.72f, 32.0f, 0.05f, 0.05f, 6.6f, lightStrip, false);

        // 入口木牌坊横额（轻量）
        Box(g, "B_GateBeam", xMin - 0.05f, FloorY + 2.38f, 32.1f, 0.18f, 0.16f, 2.8f, wood, false);

        Combine(g, "Pavilion_B");

        Transform signs = new GameObject("Signs").transform;
        signs.SetParent(pRoot, false);
        TextAnchor ta = TextAnchor.MiddleCenter;
        TextMesh bTitle = ExhibitStyle.CreateText("B_GateTitle", "竹木百工院", ExhibitStyle.TextMainColor, ta, TextAlignment.Center);
        ExhibitStyle.Fit(bTitle, 2.15f, 0.30f);
        GameObject bTitleAnchor = new GameObject("B_GateTitleAnchor");
        bTitleAnchor.transform.SetParent(signs, false);
        bTitleAnchor.transform.position = new Vector3(xMin - 0.225f, FloorY + 2.70f, 32.1f);
        bTitleAnchor.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        ExhibitStyle.Attach(bTitle, bTitleAnchor.transform, Vector3.zero);

        TextMesh bPanel = ExhibitStyle.CreateText("B_PanelTitle", "竹木百工", ExhibitStyle.TextMainColor, TextAnchor.MiddleCenter, TextAlignment.Center);
        ExhibitStyle.Fit(bPanel, 2.05f, 0.36f);
        GameObject bPanelAnchor = new GameObject("B_PanelTitleAnchor");
        bPanelAnchor.transform.SetParent(signs, false);
        bPanelAnchor.transform.position = new Vector3(7.94f, FloorY + 1.68f, 30.4f);
        bPanelAnchor.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        ExhibitStyle.Attach(bPanel, bPanelAnchor.transform, Vector3.zero);

        PavilionDef def = _defs["north_b"];
        SignBoard(signs, "Sign_B", def.eyebrow, def.title, def.subtitle, 0.25f, 35.85f, 52f, accentB, 2.25f);
    }

    // ------------------------------------------------------------------ C 吉金重光 · 弧厅
    void BuildPavilionC()
    {
        Transform pRoot = NewGroup("Pavilion_C_BronzeApse");
        Transform g = new GameObject("Geometry").transform;
        g.SetParent(pRoot, false);

        const float cx = -10.5f, cz = 54.0f, R = 8.3f, H = 3.45f, T = 0.28f;
        const int segs = 18;
        for (int i = 0; i < segs; i++)
        {
            float a = i * 10f + 5f; // 5..175 度，南侧开放
            float rad = a * Mathf.Deg2Rad;
            float x = cx + R * Mathf.Cos(rad);
            float z = cz + R * Mathf.Sin(rad);
            float yaw = -(a + 90f);
            float chord = 2f * R * Mathf.Tan(5f * Mathf.Deg2Rad) + 0.05f;
            Wall(g, "C_Wall_" + i, x, z, chord, yaw, H, T, plasterC, pedestal, wood);
            // 半圆墙顶压顶木带
            float lr = R - T * 0.5f - 0.04f;
            float lx = cx + lr * Mathf.Cos(rad);
            float lz = cz + lr * Mathf.Sin(rad);
            BoxRot(g, "C_Light_" + i, new Vector3(lx, FloorY + H - 0.28f, lz),
                new Vector3(chord * 0.58f, 0.055f, 0.055f), Quaternion.Euler(0f, yaw, 0f), lightStrip, false);
            if (i % 3 == 0)
            {
                float px = cx + (R - 0.05f) * Mathf.Cos(rad);
                float pz = cz + (R - 0.05f) * Mathf.Sin(rad);
                BoxRot(g, "C_Column_" + i, new Vector3(px, FloorY + H * 0.5f, pz),
                    new Vector3(0.34f, H + 0.25f, 0.42f), Quaternion.Euler(0f, yaw, 0f), wood, true);
                BoxRot(g, "C_ColumnAccent_" + i, new Vector3(px - 0.20f * Mathf.Cos(rad), FloorY + 2.15f, pz - 0.20f * Mathf.Sin(rad)),
                    new Vector3(0.05f, 1.5f, 0.18f), Quaternion.Euler(0f, yaw, 0f), accentC, false);
            }
        }

        // 弧厅南口两侧门柱
        Box(g, "C_EastPost", cx + (R - 0.05f) * Mathf.Cos(2f * Mathf.Deg2Rad), FloorY + H * 0.5f, cz + (R - 0.05f) * Mathf.Sin(2f * Mathf.Deg2Rad),
            0.42f, H + 0.2f, 0.42f, wood, true);
        Box(g, "C_WestPost", cx + (R - 0.05f) * Mathf.Cos(178f * Mathf.Deg2Rad), FloorY + H * 0.5f, cz + (R - 0.05f) * Mathf.Sin(178f * Mathf.Deg2Rad),
            0.42f, H + 0.2f, 0.42f, wood, true);

        // 弧心低台与环形地面铜线
        Cylinder(g, "C_CenterBase", cx, FloorY + 0.10f, cz + 0.35f, 2.1f, 0.20f, pedestal, true);
        Cylinder(g, "C_CenterRing", cx, FloorY + 0.21f, cz + 0.35f, 1.72f, 0.05f, accentC, false);
        Cylinder(g, "C_CenterGlow", cx, FloorY + 0.27f, cz + 0.35f, 1.15f, 0.06f, lightStrip, false);
        Cylinder(g, "C_CenterPlinth", cx, FloorY + 0.45f, cz + 0.35f, 0.62f, 0.32f, pedestal, true);
        for (int i = 0; i < 16; i++)
        {
            if (i % 2 == 1) continue;
            float a = i * 11.25f + 11.25f;
            float rad = a * Mathf.Deg2Rad;
            float rr = 4.15f;
            BoxRot(g, "C_FloorLine_" + i, new Vector3(cx + rr * Mathf.Cos(rad), FloorY + 0.012f, cz + rr * Mathf.Sin(rad)),
                new Vector3(1.15f, 0.02f, 0.075f), Quaternion.Euler(0f, -(a + 90f), 0f), accentC, false);
        }

        Combine(g, "Pavilion_C");

        Transform signs = new GameObject("Signs").transform;
        signs.SetParent(pRoot, false);
        PavilionDef def = _defs["north_c"];
        // 背景屏东侧前沿立牌，指向屏后弧厅
        SignBoard(signs, "Sign_C", def.eyebrow, def.title, def.subtitle, -2.15f, 51.9f, -22f, accentC, 2.15f);
    }

    // ------------------------------------------------------------------ D 红妆院 · 月洞门
    void BuildPavilionD()
    {
        Transform pRoot = NewGroup("Pavilion_D_RedWeddingCourtyard");
        Transform g = new GameObject("Geometry").transform;
        g.SetParent(pRoot, false);

        const float H = 3.25f, T = 0.30f;
        const float xMin = 2.5f, xMax = 19.5f, zMin = 46.5f, zMax = 62.5f;
        const float gateZ = 55.2f, gateHalf = 1.30f;

        // 南、东、北三面院墙
        Wall(g, "D_South", (xMin + xMax) * 0.5f, zMin, xMax - xMin, 0f, H, T, plasterD, pedestal, wood);
        Wall(g, "D_East", xMax, (zMin + zMax) * 0.5f, zMax - zMin, 90f, H, T, plasterD, pedestal, wood);
        Wall(g, "D_North", (xMin + xMax) * 0.5f, zMax, xMax - xMin, 0f, H, T, plasterD, pedestal, wood);

        // 西墙留月洞门
        Wall(g, "D_WestS", xMin, (zMin + gateZ - gateHalf) * 0.5f, (gateZ - gateHalf) - zMin, 90f, H, T, plasterD, pedestal, wood);
        Wall(g, "D_WestN", xMin, (gateZ + gateHalf + zMax) * 0.5f, zMax - (gateZ + gateHalf), 90f, H, T, plasterD, pedestal, wood);
        // 月洞门上方填充墙
        Box(g, "D_GateTop", xMin, FloorY + 2.98f, gateZ, T, 0.54f, gateHalf * 2f + 0.1f, plasterD, false);
        Box(g, "D_GateTopCap", xMin, FloorY + H + 0.055f, gateZ, T + 0.16f, 0.11f, gateHalf * 2f + 0.5f, wood, false);
        Box(g, "D_GateAccent", xMin - 0.17f, FloorY + 2.95f, gateZ, 0.05f, 0.18f, 1.65f, accentD, false);

        // 月洞门木环：28 段围成半径 1.34 的圆环，位于 x≈2.44 平面
        const float ringR = 1.34f, ringY = 1.36f;
        const int ringSegs = 28;
        float ringChord = 2f * Mathf.PI * ringR / ringSegs + 0.015f;
        for (int i = 0; i < ringSegs; i++)
        {
            float a = i * (360f / ringSegs);
            float rad = a * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(xMin - 0.06f, FloorY + ringY + ringR * Mathf.Sin(rad), gateZ + ringR * Mathf.Cos(rad));
            Quaternion rot = Quaternion.Euler(-a, 0f, 0f);
            BoxRot(g, "D_MoonRing_" + i, pos, new Vector3(0.24f, ringChord, 0.15f), rot, redLacquer, false);
        }
        // 月洞门门槛石（低矮，不阻挡）
        Box(g, "D_Threshold", xMin, FloorY + 0.025f, gateZ, 0.62f, 0.05f, 2.55f, concrete, false);

        // 院内红毯与木台（低矮不挡路）
        Box(g, "D_Carpet", 11.0f, FloorY + 0.014f, 54.0f, 11.5f, 0.028f, 8.2f, redCarpet, false);
        Box(g, "D_CarpetEdgeE", 16.55f, FloorY + 0.022f, 54.0f, 0.10f, 0.032f, 8.2f, accentD, false);

        // 靠墙长凳（不挡展品动线）
        Box(g, "D_BenchSouth_A", 6.2f, FloorY + 0.23f, 47.35f, 2.4f, 0.46f, 0.52f, wood, true);
        Box(g, "D_BenchSouth_B", 14.2f, FloorY + 0.23f, 47.35f, 2.4f, 0.46f, 0.52f, wood, true);
        Box(g, "D_BenchNorth", 11.0f, FloorY + 0.23f, 61.65f, 2.8f, 0.46f, 0.52f, wood, true);

        // 四角木柱 + 檐下红灯笼
        AddLanternCorner(g, "D_Corner_SW", xMin + 0.45f, zMin + 0.45f, wood, redLacquer);
        AddLanternCorner(g, "D_Corner_SE", xMax - 0.45f, zMin + 0.45f, wood, redLacquer);
        AddLanternCorner(g, "D_Corner_NE", xMax - 0.45f, zMax - 0.45f, wood, redLacquer);
        AddLanternCorner(g, "D_Corner_NW", xMin + 0.45f, zMax - 0.45f, wood, redLacquer);

        // 院内西墙月洞门两侧暖光灯带
        Box(g, "D_LightWestS", xMin + 0.19f, FloorY + 2.85f, 50.3f, 0.05f, 0.05f, 6.4f, lightStrip, false);
        Box(g, "D_LightWestN", xMin + 0.19f, FloorY + 2.85f, 59.5f, 0.05f, 0.05f, 5.2f, lightStrip, false);
        Box(g, "D_LightEast", xMax - 0.19f, FloorY + 2.85f, 54.5f, 0.05f, 0.05f, 12.0f, lightStrip, false);

        Combine(g, "Pavilion_D");

        Transform signs = new GameObject("Signs").transform;
        signs.SetParent(pRoot, false);
        PavilionDef def = _defs["north_d"];
        SignBoard(signs, "Sign_D", def.eyebrow, def.title, def.subtitle, 1.85f, 52.25f, 72f, accentD, 2.25f);

        TextMesh dTitle = ExhibitStyle.CreateText("D_GateTitle", "红妆院", ExhibitStyle.TextMainColor, TextAnchor.MiddleCenter, TextAlignment.Center);
        ExhibitStyle.Fit(dTitle, 1.45f, 0.16f);
        GameObject dTitleAnchor = new GameObject("D_GateTitleAnchor");
        dTitleAnchor.transform.SetParent(signs, false);
        dTitleAnchor.transform.position = new Vector3(xMin - 0.20f, FloorY + 2.95f, gateZ);
        dTitleAnchor.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        ExhibitStyle.Attach(dTitle, dTitleAnchor.transform, Vector3.zero);
    }

    void AddLanternCorner(Transform g, string name, float x, float z, Material woodMat, Material redMat)
    {
        Box(g, name + "_Post", x, FloorY + 1.6f, z, 0.26f, 3.2f, 0.26f, woodMat, true);
        Box(g, name + "_Arm", x, FloorY + 2.78f, z, 0.06f, 0.06f, 0.62f, woodMat, false);
        Sphere(g, name + "_Lantern", new Vector3(x, FloorY + 2.55f, z + 0.22f), new Vector3(0.36f, 0.44f, 0.36f), redMat);
        Cylinder(g, name + "_Tassel", x, FloorY + 2.32f, z + 0.22f, 0.035f, 0.22f, lightStrip, false);
    }
}
