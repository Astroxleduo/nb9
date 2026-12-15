using System.Collections.Generic;
using System.IO;
using Museum.Preview;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// ⑥ 搭建参观动线：把 3d66 外观级模型改造成"可完整漫游"的内部空间。
///
/// 做的事情（全部可重复执行，原始网格首次运行会备份到 Assets/Generated/TourMeshes/）：
/// 1) 一层南厅与中庭、中庭与北厅之间（模型里是两堵整面实墙）各开两个门洞，加门套；
///    中庭抬高的 0.85 m 石台和二层门前的 0.65 m 台坎用缓坡补平。
/// 2) 在南厅西侧修一座 6 m 宽大楼梯（z -32 → -10.2，上到二层 13.26），含休息平台、
///    栏杆、踏步、踢面与底梁，碰撞用平滑斜面（走起来不抖，符合防晕动偏好）。
/// 3) 二层东展厅西墙、二层西侧展厅斜墙上各开门洞，使二层全部展厅连成一片。
/// 4) 模型外立面上的 4 扇蓝色门（EP012/EP013 残留的贴图门扇）抽成真门，背后墙体开门洞，
///    装门套，并给每扇门外修一个带栏杆的小平台/外坡道（不会一脚踩进虚空）。
/// 5) 二层补 6 盏暖色点光。
/// 6) 玩家身上挂 PanoramaHUD（全景式场景导航），替换旧 PreviewHUD。
/// </summary>
public static class MuseumTourSetup
{
    const string TourName = "_VR_Tour";
    const string MeshDir = "Assets/Generated/TourMeshes";
    const string DoorMeshDir = "Assets/Generated/DoorMeshes";
    const string MatDir = "Assets/Materials";

    const float Floor1Y = -0.65f;
    const float Floor2Y = 13.26f;

    // 地面层高度（实测）
    const float TerraceBandY = 0.20f;   // 中庭抬高石台 z 7.7~17.74
    const float W2LedgeY = 0.22f;       // 二层门洞门槛平台顶（盖住 z 23.0 的 0.65 m 台坎）

    // 大楼梯
    const float StairXMin = -31f;
    const float StairXMax = -25f;
    const float StairZBottom = -32f;
    const float StairZTop = -10.2f;
    const float StairTopY = 13.255f;
    const float StairLandingZEnd = -5.8f;
    const int StairSteps = 80;

    // ------------------------------------------------------------------ 数据类型

    class TVtx
    {
        public Vector3 p;
        public Vector3 n;
        public Vector4 t;
        public Vector2 uv;
    }

    class TTri
    {
        public TVtx a, b, c;
    }

    class Hole
    {
        public string id;
        public Vector3 origin; // (x, 0, z)
        public Vector3 uDir;   // 水平
        public Vector3 nDir;   // 水平法线
        public float band;     // 平面两侧裁剪厚度
        public float hw;       // 洞口半宽（已含门套余量）
        public float v0, v1;   // 洞口上下沿 y（已含余量）
        public float floorY;   // 该门洞的行走地面高度（用于区分"走的地板"和"挡路的墙脚横板"）
    }

    class Endpoint
    {
        public string id;
        public string title;
        public Vector3 position; // 脚底位置
        public float yaw;
    }

    // ------------------------------------------------------------------ 菜单

    [MenuItem("Tools/宁波博物馆/⑥ 搭建参观动线（楼梯 + 门洞 + 蓝色门 + 全景导航）", false, 36)]
    public static void BuildAll()
    {
        var report = new System.Text.StringBuilder();
        report.AppendLine("=== 搭建参观动线 ===");

        EnsureFolder("Assets/Generated");
        EnsureFolder(MeshDir);
        EnsureFolder(MatDir);

        var holes = BuildHoleList();

        // ---- 1) 给墙体网格开洞（EP012/EP013 单独做门，不参与裁剪）
        var touched = new List<string>();
        var skip = new HashSet<string> { "3d66-Editable_Poly-23572205-012", "3d66-Editable_Poly-23572205-013" };
        var root = GameObject.Find("宁波博物馆");
        if (root == null)
        {
            Debug.LogError("[Tour] 找不到 宁波博物馆 根物体");
            return;
        }
        foreach (Transform child in root.transform)
        {
            if (skip.Contains(child.name)) continue;
            var mf = child.GetComponent<MeshFilter>();
            var mc = child.GetComponent<MeshCollider>();
            if (mf == null || mf.sharedMesh == null) continue;
            string log = ClipMeshAsset(child.gameObject, mf, mc, holes);
            if (!string.IsNullOrEmpty(log)) touched.Add(log);
        }
        report.AppendLine("开洞网格 " + touched.Count + " 个：");
        foreach (var t in touched) report.AppendLine("  " + t);

        // ---- 2) 材质
        var matStone = GetOrCreateMat("M_TourTravertine", new Color(0.80f, 0.75f, 0.66f, 1f), 0.16f, 0f);
        var matTerrace = GetOrCreateMat("M_TourTerraceStone", new Color(0.60f, 0.56f, 0.50f, 1f), 0.12f, 0f);
        var matTrim = GetOrCreateMat("M_TourPortalBronze", new Color(0.17f, 0.14f, 0.11f, 1f), 0.32f, 0.35f);
        var matWood = GetOrCreateMat("M_TourStairWood", new Color(0.30f, 0.20f, 0.13f, 1f), 0.28f, 0f);

        // ---- 3) 清掉旧的 _VR_Tour，整体重建
        var old = GameObject.Find(TourName);
        if (old != null) Object.DestroyImmediate(old);
        var setup = GameObject.Find("_VR_Setup");
        if (setup == null)
        {
            setup = new GameObject("_VR_Setup");
            report.AppendLine("新建 _VR_Setup");
        }
        var tourRoot = new GameObject(TourName);
        tourRoot.transform.SetParent(setup.transform, false);

        var portalsRoot = new GameObject("Portals");
        portalsRoot.transform.SetParent(tourRoot.transform, false);
        var floorsRoot = new GameObject("FloorsAndRamps");
        floorsRoot.transform.SetParent(tourRoot.transform, false);
        var stairRoot = new GameObject("GrandStair");
        stairRoot.transform.SetParent(tourRoot.transform, false);
        var terraceRoot = new GameObject("Terraces");
        terraceRoot.transform.SetParent(tourRoot.transform, false);
        var doorsRoot = new GameObject("BlueDoors");
        doorsRoot.transform.SetParent(tourRoot.transform, false);
        var lightsRoot = new GameObject("InteriorLights2F");
        lightsRoot.transform.SetParent(tourRoot.transform, false);

        // ---- 4) 门套（无门扇的通道）
        BuildPortalFrame(portalsRoot.transform, "Portal_MainAxis_1F", new Vector3(-0.65f, 0f, -0.12f), Vector3.forward,
            Floor1Y, 3.8f, 2.80f, 1.0f, matTrim);
        BuildPortalFrame(portalsRoot.transform, "Portal_WestAxis_1F", new Vector3(-30.2f, 0f, -0.12f), Vector3.forward,
            Floor1Y, 3.2f, 2.50f, 1.0f, matTrim);
        BuildPortalFrame(portalsRoot.transform, "Portal_MainAxis_North", new Vector3(-0.65f, 0f, 25.05f), Vector3.forward,
            W2LedgeY, 3.8f, 3.50f, 1.0f, matTrim);
        BuildPortalFrame(portalsRoot.transform, "Portal_WestAxis_North", new Vector3(-30.2f, 0f, 25.05f), Vector3.forward,
            W2LedgeY, 3.2f, 3.20f, 1.0f, matTrim);
        BuildPortalFrame(portalsRoot.transform, "Portal_2F_EastHall", new Vector3(6.19f, 0f, -30.0f), new Vector3(-1f, 0f, 0f),
            Floor2Y, 3.2f, 16.45f, 1.7f, matTrim);
        BuildPortalFrame(portalsRoot.transform, "Portal_2F_WestRoom", new Vector3(-33.5f, 0f, -2.1675f), new Vector3(0.238f, 0f, -0.971f),
            Floor2Y, 2.7f, 16.40f, 1.5f, matTrim);
        // 大楼梯顶部通向西侧环廊的门套（墙体是斜的，深度取 0.9 m 盖住瓦爿墙厚度）
        BuildPortalFrame(portalsRoot.transform, "Portal_2F_StairLanding", new Vector3(-28f, 0f, -7.26f), new Vector3(-0.218f, 0f, 0.976f),
            Floor2Y, 2.4f, Floor2Y + 2.60f, 0.9f, matTrim);
        report.AppendLine("门套 7 个");

        // ---- 5) 门槛平台与缓坡（中庭石台、北厅台坎）
        BuildThresholdAndRamps(floorsRoot.transform, matStone, matTerrace, report);

        // ---- 6) 大楼梯（一层南厅 → 二层西廊）
        BuildGrandStair(stairRoot.transform, matStone, matWood, report);

        // ---- 7) 四扇蓝色门 + 门套 + 室外小平台
        BuildAllBlueDoors(doorsRoot.transform, terraceRoot.transform, portalsRoot.transform, matStone, matTerrace, report);

        // ---- 8) 二层补光
        Add2FLights(lightsRoot.transform, report);

        // ---- 9) 玩家 HUD 换成全景导航
        UpgradePlayer(report);

        Physics.SyncTransforms();

        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        report.AppendLine("场景保存=" + saved);
        Debug.Log(report.ToString());
    }

    // ------------------------------------------------------------------ 洞口定义

    static Hole ZHole(string id, float zPlane, float xCenter, float zBand, float floorY, float clearW, float clearTop)
    {
        return new Hole
        {
            id = id, origin = new Vector3(xCenter, 0f, zPlane), uDir = Vector3.right, nDir = Vector3.forward,
            band = zBand, hw = clearW * 0.5f + 0.12f, v0 = floorY - 0.02f, v1 = clearTop + 0.12f, floorY = floorY
        };
    }

    static Hole XHole(string id, float xPlane, float zCenter, float xBand, float floorY, float clearW, float clearTop)
    {
        return new Hole
        {
            id = id, origin = new Vector3(xPlane, 0f, zCenter), uDir = Vector3.forward, nDir = Vector3.right,
            band = xBand, hw = clearW * 0.5f + 0.12f, v0 = floorY - 0.02f, v1 = clearTop + 0.12f, floorY = floorY
        };
    }

    static Hole CustomHole(string id, float cx, float cz, Vector3 nDir, float band, float floorY, float clearW, float clearTop)
    {
        Vector3 n = new Vector3(nDir.x, 0f, nDir.z).normalized;
        Vector3 u = Vector3.Cross(Vector3.up, n).normalized;
        return new Hole
        {
            id = id, origin = new Vector3(cx, 0f, cz), uDir = u, nDir = n,
            band = band, hw = clearW * 0.5f + 0.12f, v0 = floorY - 0.02f, v1 = clearTop + 0.12f, floorY = floorY
        };
    }

    static List<Hole> BuildHoleList()
    {
        var list = new List<Hole>();

        // 一层：南厅 ↔ 中庭 ↔ 北厅（主轴线 x=-0.65，西侧副轴线 x=-30.2）
        list.Add(ZHole("P1_W1_Main", -0.12f, -0.65f, 0.55f, Floor1Y, 3.8f, 2.80f));
        list.Add(ZHole("P2_W1_West", -0.12f, -30.2f, 0.55f, Floor1Y, 3.2f, 2.50f));
        list.Add(ZHole("P3_W2_Main", 25.05f, -0.65f, 0.55f, W2LedgeY, 3.8f, 3.50f));
        list.Add(ZHole("P4_W2_West", 25.05f, -30.2f, 0.55f, W2LedgeY, 3.2f, 3.20f));

        // 二层：东展厅西墙、西侧展厅斜墙
        list.Add(XHole("P5_2F_EastHall", 6.19f, -30.0f, 0.80f, Floor2Y, 3.2f, 16.45f));
        list.Add(CustomHole("P6_2F_WestRoom", -33.5f, -2.1675f, new Vector3(0.238f, 0f, -0.971f), 0.70f,
            Floor2Y, 2.7f, 16.40f));

        // 二层大楼梯顶部：模型里有一道斜向瓦爿墙（PM016 / EP003 / EP006 内壁）正好横在休息平台上方，
        // 必须开一个正对楼梯的门洞，否则上到二层就被墙迎面挡住。
        // 墙面走向约 (-31,-7.93) -> (-25,-6.59)：方向 (0.976,0,0.218)，法线 (-0.218,0,0.976)。
        list.Add(CustomHole("P7_2F_StairLanding", -28f, -7.26f, new Vector3(-0.218f, 0f, 0.976f), 0.62f,
            Floor2Y, 2.4f, Floor2Y + 2.60f));

        // 四扇外立面蓝色门
        list.Add(XHole("D_A_East", 24.2f, -30.26f, 0.45f, 0.02f, 1.04f, 2.80f));
        list.Add(ZHole("D_B_North", 78.57f, -20.16f, 0.45f, 1.00f, 1.54f, 4.11f));
        list.Add(XHole("D_C_WestSouth", -40.86f, -22.445f, 0.62f, 0.10f, 1.51f, 2.40f));
        list.Add(XHole("D_D_WestNorth", -40.45f, 49.645f, 0.78f, 0.02f, 2.83f, 4.14f));

        return list;
    }

    // ------------------------------------------------------------------ 网格开洞

    static string ShortName(string n)
    {
        if (n.StartsWith("3d66-Editable_Poly-23572205-")) return "EP" + n.Substring("3d66-Editable_Poly-23572205-".Length);
        if (n.StartsWith("3d66-PolyMeshObject-23572205-")) return "PM" + n.Substring("3d66-PolyMeshObject-23572205-".Length);
        if (n == "3d66diban-001") return "DJB001";
        var sb = new System.Text.StringBuilder();
        foreach (char c in n) if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString();
    }

    static string ClipMeshAsset(GameObject go, MeshFilter mf, MeshCollider mc, List<Hole> holes)
    {
        string shortName = ShortName(go.name);
        string backupPath = MeshDir + "/" + shortName + "_Original.asset";
        var backup = AssetDatabase.LoadAssetAtPath<Mesh>(backupPath);
        if (backup == null)
        {
            Mesh src = null;
            try
            {
                src = Object.Instantiate(mf.sharedMesh);
                var _ = src.vertices;
            }
            catch (System.Exception)
            {
                return null; // 读不了的网格跳过（例如无碰撞装饰线）
            }
            src.name = shortName + "_Original";
            AssetDatabase.CreateAsset(src, backupPath);
            backup = src;
        }

        var tr = go.transform;
        var localTris = ReadLocalTris(backup);
        var outTris = new List<TTri>(localTris.Count);
        int hitCount = 0;
        var hitIds = new HashSet<string>();

        for (int i = 0; i < localTris.Count; i++)
        {
            TTri w = ToWorld(localTris[i], tr);
            var cur = new List<TTri> { w };
            for (int h = 0; h < holes.Count; h++)
            {
                var next = new List<TTri>();
                bool any = false;
                for (int k = 0; k < cur.Count; k++)
                {
                    if (ClipTriByHole(cur[k], holes[h], next)) any = true;
                    else next.Add(cur[k]);
                }
                if (any)
                {
                    hitCount++;
                    hitIds.Add(holes[h].id);
                }
                cur = next;
                if (cur.Count == 0) break;
            }
            for (int k = 0; k < cur.Count; k++) outTris.Add(BackToLocal(cur[k], tr));
        }

        if (hitIds.Count == 0) return null;

        string cutPath = MeshDir + "/" + shortName + "_Cut.asset";
        var cut = AssetDatabase.LoadAssetAtPath<Mesh>(cutPath);
        if (cut == null)
        {
            cut = new Mesh { name = shortName + "_Cut" };
            AssetDatabase.CreateAsset(cut, cutPath);
        }
        WriteMesh(cut, outTris);
        EditorUtility.SetDirty(cut);

        mf.sharedMesh = cut;
        if (mc != null) mc.sharedMesh = cut;

        var ids = new List<string>(hitIds);
        ids.Sort();
        return go.name + " | tris " + localTris.Count + " -> " + outTris.Count + " | cutBy " + string.Join(",", ids.ToArray());
    }

    static List<TTri> ReadLocalTris(Mesh mesh)
    {
        var result = new List<TTri>();
        var verts = mesh.vertices;
        var norms = mesh.normals;
        var tans = mesh.tangents;
        var uvs = mesh.uv;
        var tris = mesh.triangles;
        for (int i = 0; i + 2 < tris.Length; i += 3)
        {
            result.Add(new TTri
            {
                a = MakeVtx(verts, norms, tans, uvs, tris[i]),
                b = MakeVtx(verts, norms, tans, uvs, tris[i + 1]),
                c = MakeVtx(verts, norms, tans, uvs, tris[i + 2])
            });
        }
        return result;
    }

    static TVtx MakeVtx(Vector3[] verts, Vector3[] norms, Vector4[] tans, Vector2[] uvs, int i)
    {
        return new TVtx
        {
            p = verts[i],
            n = (norms != null && norms.Length > i) ? norms[i] : Vector3.up,
            t = (tans != null && tans.Length > i) ? tans[i] : new Vector4(1f, 0f, 0f, -1f),
            uv = (uvs != null && uvs.Length > i) ? uvs[i] : Vector2.zero
        };
    }

    static TTri ToWorld(TTri t, Transform tr)
    {
        Matrix4x4 m = tr.localToWorldMatrix;
        Matrix4x4 nm = m.inverse.transpose;
        return new TTri { a = ToWorld(t.a, m, nm), b = ToWorld(t.b, m, nm), c = ToWorld(t.c, m, nm) };
    }

    static TVtx ToWorld(TVtx v, Matrix4x4 m, Matrix4x4 nm)
    {
        Vector3 dir = nm.MultiplyVector(new Vector3(v.t.x, v.t.y, v.t.z)).normalized;
        return new TVtx
        {
            p = m.MultiplyPoint3x4(v.p),
            n = nm.MultiplyVector(v.n).normalized,
            t = new Vector4(dir.x, dir.y, dir.z, v.t.w),
            uv = v.uv
        };
    }

    static TTri BackToLocal(TTri t, Transform tr)
    {
        Matrix4x4 m = tr.localToWorldMatrix;
        Matrix4x4 mt = m.transpose;
        return new TTri { a = BackToLocal(t.a, m, mt, tr), b = BackToLocal(t.b, m, mt, tr), c = BackToLocal(t.c, m, mt, tr) };
    }

    static TVtx BackToLocal(TVtx v, Matrix4x4 m, Matrix4x4 mt, Transform tr)
    {
        Vector3 lp = m.inverse.MultiplyPoint3x4(v.p);
        Vector3 ln = mt.MultiplyVector(v.n).normalized;
        Vector3 lt = tr.InverseTransformDirection(new Vector3(v.t.x, v.t.y, v.t.z)).normalized;
        return new TVtx { p = lp, n = ln, t = new Vector4(lt.x, lt.y, lt.z, v.t.w), uv = v.uv };
    }

    static float PlaneDist(TVtx v, Hole h)
    {
        return (v.p.x - h.origin.x) * h.nDir.x + (v.p.z - h.origin.z) * h.nDir.z;
    }

    static float PlaneU(TVtx v, Hole h)
    {
        return (v.p.x - h.origin.x) * h.uDir.x + (v.p.z - h.origin.z) * h.uDir.z;
    }

    /// <summary>若三角面属于该洞口所在的墙面且与洞口矩形相交，返回 true 并把裁剪后的多边形写入 output。</summary>
    static bool ClipTriByHole(TTri t, Hole h, List<TTri> output)
    {
        if (Mathf.Abs(PlaneDist(t.a, h)) > h.band + 0.001f) return false;
        if (Mathf.Abs(PlaneDist(t.b, h)) > h.band + 0.001f) return false;
        if (Mathf.Abs(PlaneDist(t.c, h)) > h.band + 0.001f) return false;

        Vector3 ab = t.b.p - t.a.p;
        Vector3 ac = t.c.p - t.a.p;
        Vector3 n = Vector3.Cross(ab, ac).normalized;
        float faceWall = Mathf.Abs(n.x * h.nDir.x + n.z * h.nDir.z);
        if (faceWall < 0.6f)
        {
            // 非墙面朝向的三角面：只处理墙脚横板/压顶等"横在门洞里挡路"的薄板。
            // 地面高度附近（floorY ± 0.08）的三角面是真正要走的地板，必须保留。
            if (Mathf.Abs(n.y) < 0.6f) return false;
            float cy = (t.a.p.y + t.b.p.y + t.c.p.y) / 3f;
            if (Mathf.Abs(cy - h.floorY) <= 0.08f) return false;
            float cyMin = Mathf.Min(t.a.p.y, Mathf.Min(t.b.p.y, t.c.p.y));
            float cyMax = Mathf.Max(t.a.p.y, Mathf.Max(t.b.p.y, t.c.p.y));
            // 只裁掉完全落在洞口高度范围内的横板
            if (cyMin < h.v0 - 0.05f || cyMax > h.v1 + 0.05f) return false;
        }

        float ua = PlaneU(t.a, h), ub = PlaneU(t.b, h), uc = PlaneU(t.c, h);
        float uMin = Mathf.Min(ua, Mathf.Min(ub, uc));
        float uMax = Mathf.Max(ua, Mathf.Max(ub, uc));
        if (uMax <= -h.hw || uMin >= h.hw) return false;
        float vMin = Mathf.Min(t.a.p.y, Mathf.Min(t.b.p.y, t.c.p.y));
        float vMax = Mathf.Max(t.a.p.y, Mathf.Max(t.b.p.y, t.c.p.y));
        if (vMax <= h.v0 || vMin >= h.v1) return false;

        var tri = new List<TVtx> { t.a, t.b, t.c };
        // 左块 u <= -hw
        EmitRegion(ClipHalfPlane(tri, true, -h.hw, true, h), output);
        // 右块 u >= hw
        EmitRegion(ClipHalfPlane(tri, true, h.hw, false, h), output);
        // 下块 v <= v0 且 -hw <= u <= hw
        var rb = ClipHalfPlane(tri, false, h.v0, true, h);
        rb = ClipHalfPlane(rb, true, -h.hw, false, h);
        rb = ClipHalfPlane(rb, true, h.hw, true, h);
        EmitRegion(rb, output);
        // 上块 v >= v1 且 -hw <= u <= hw
        var rt = ClipHalfPlane(tri, false, h.v1, false, h);
        rt = ClipHalfPlane(rt, true, -h.hw, false, h);
        rt = ClipHalfPlane(rt, true, h.hw, true, h);
        EmitRegion(rt, output);
        return true;
    }

    static void EmitRegion(List<TVtx> poly, List<TTri> output)
    {
        if (poly == null || poly.Count < 3) return;
        for (int i = 1; i + 1 < poly.Count; i++)
            output.Add(new TTri { a = poly[0], b = poly[i], c = poly[i + 1] });
    }

    static List<TVtx> ClipHalfPlane(List<TVtx> poly, bool isU, float bound, bool keepLess, Hole h)
    {
        var result = new List<TVtx>();
        if (poly == null || poly.Count == 0) return result;
        TVtx prev = poly[poly.Count - 1];
        float dPrev = HalfDist(prev, isU, bound, h);
        bool inPrev = keepLess ? dPrev >= 0f : dPrev <= 0f;
        for (int i = 0; i < poly.Count; i++)
        {
            TVtx cur = poly[i];
            float dCur = HalfDist(cur, isU, bound, h);
            bool inCur = keepLess ? dCur >= 0f : dCur <= 0f;
            if (inCur != inPrev)
            {
                float denom = dPrev - dCur;
                float t = Mathf.Approximately(denom, 0f) ? 0f : dPrev / denom;
                result.Add(LerpVtx(prev, cur, t));
            }
            if (inCur) result.Add(cur);
            prev = cur;
            dPrev = dCur;
            inPrev = inCur;
        }
        return result;
    }

    /// <summary>ClipHalfPlane 的半空间：keepLess 时保留 coord &lt;= bound，否则保留 coord &gt;= bound。</summary>
    static float HalfDist(TVtx v, bool isU, float bound, Hole h)
    {
        if (isU) return bound - PlaneU(v, h);
        return bound - v.p.y;
    }

    static TVtx LerpVtx(TVtx a, TVtx b, float t)
    {
        return new TVtx
        {
            p = Vector3.Lerp(a.p, b.p, t),
            n = Vector3.Slerp(a.n, b.n, t).normalized,
            t = Vector4.Lerp(a.t, b.t, t),
            uv = Vector2.Lerp(a.uv, b.uv, t)
        };
    }

    static void WriteMesh(Mesh mesh, List<TTri> tris)
    {
        int n = tris.Count;
        var verts = new Vector3[n * 3];
        var norms = new Vector3[n * 3];
        var tans = new Vector4[n * 3];
        var uvs = new Vector2[n * 3];
        var idx = new int[n * 3];
        for (int i = 0; i < n; i++)
        {
            int o = i * 3;
            verts[o] = tris[i].a.p; verts[o + 1] = tris[i].b.p; verts[o + 2] = tris[i].c.p;
            norms[o] = tris[i].a.n; norms[o + 1] = tris[i].b.n; norms[o + 2] = tris[i].c.n;
            tans[o] = tris[i].a.t; tans[o + 1] = tris[i].b.t; tans[o + 2] = tris[i].c.t;
            uvs[o] = tris[i].a.uv; uvs[o + 1] = tris[i].b.uv; uvs[o + 2] = tris[i].c.uv;
            idx[o] = o; idx[o + 1] = o + 1; idx[o + 2] = o + 2;
        }
        mesh.Clear();
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.vertices = verts;
        mesh.normals = norms;
        mesh.tangents = tans;
        mesh.uv = uvs;
        mesh.triangles = idx;
        mesh.RecalculateBounds();
    }

    // ------------------------------------------------------------------ 通用几何工具

    static Material GetOrCreateMat(string name, Color c, float gloss, float metal)
    {
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.color = c;
        m.SetFloat("_Glossiness", gloss);
        m.SetFloat("_Metallic", metal);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject AddBoxLocal(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat,
        bool collider, Quaternion? localRot = null)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot.HasValue ? localRot.Value : Quaternion.identity;
        go.transform.localScale = size;
        if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (!collider)
        {
            var bc = go.GetComponent<BoxCollider>();
            if (bc != null) Object.DestroyImmediate(bc);
        }
        return go;
    }

    static GameObject AddBoxWorld(Transform parent, string name, Vector3 worldPos, Vector3 size, Quaternion rot,
        Material mat, bool collider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;
        go.transform.rotation = rot;
        go.transform.localScale = size;
        if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (!collider)
        {
            var bc = go.GetComponent<BoxCollider>();
            if (bc != null) Object.DestroyImmediate(bc);
        }
        return go;
    }

    /// <summary>沿 z 方向的坡道（顶面经过 (z0,y0)->(z1,y1)）。内部统一成 +z 方向旋转，避免大角度翻转把坡面抬高。</summary>
    static GameObject AddRampZ(Transform parent, string name, float cx, float width, float z0, float y0,
        float z1, float y1, float thick, Material mat, bool collider)
    {
        float dz = z1 - z0, dy = y1 - y0;
        if (dz < 0f) { dz = -dz; dy = -dy; }
        float ang = Mathf.Atan2(dy, dz) * Mathf.Rad2Deg; // -90..90
        float len = Mathf.Sqrt(dz * dz + dy * dy);
        var rot = Quaternion.Euler(-ang, 0f, 0f);
        var mid = new Vector3(cx, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.rotation = rot;
        go.transform.localScale = new Vector3(width, thick, len);
        go.transform.position = mid - rot * Vector3.up * (thick * 0.5f);
        if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (!collider)
        {
            var bc = go.GetComponent<BoxCollider>();
            if (bc != null) Object.DestroyImmediate(bc);
        }
        return go;
    }

    /// <summary>沿 x 方向的坡道（顶面经过 (x0,y0)->(x1,y1)）。统一成 +x 方向旋转（角度 -90..90），保证厚度永远压在坡面下方。</summary>
    static GameObject AddRampX(Transform parent, string name, float cz, float width, float x0, float y0,
        float x1, float y1, float thick, Material mat, bool collider)
    {
        float dx = x1 - x0, dy = y1 - y0;
        if (dx < 0f) { dx = -dx; dy = -dy; }
        float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg; // -90..90
        float len = Mathf.Sqrt(dx * dx + dy * dy);
        var rot = Quaternion.Euler(0f, 0f, ang);
        var mid = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, cz);
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.rotation = rot;
        go.transform.localScale = new Vector3(len, thick, width);
        go.transform.position = mid - rot * Vector3.up * (thick * 0.5f);
        if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (!collider)
        {
            var bc = go.GetComponent<BoxCollider>();
            if (bc != null) Object.DestroyImmediate(bc);
        }
        return go;
    }

    // ------------------------------------------------------------------ 门套

    static GameObject BuildPortalFrame(Transform parent, string name, Vector3 centerXZ, Vector3 nDir,
        float floorY, float clearW, float clearTop, float depth, Material mat)
    {
        Vector3 n = new Vector3(nDir.x, 0f, nDir.z).normalized;
        var root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(centerXZ.x, 0f, centerXZ.z);
        root.transform.rotation = Quaternion.LookRotation(n, Vector3.up);

        float jamb = 0.28f;
        float lintelH = 0.30f;
        float yBottom = floorY - 0.10f;
        float jambH = clearTop - yBottom;
        float jambY = (clearTop + yBottom) * 0.5f;
        AddBoxLocal(root.transform, "Jamb_L", new Vector3(-(clearW * 0.5f + jamb * 0.5f), jambY, 0f),
            new Vector3(jamb, jambH, depth), mat, true);
        AddBoxLocal(root.transform, "Jamb_R", new Vector3(clearW * 0.5f + jamb * 0.5f, jambY, 0f),
            new Vector3(jamb, jambH, depth), mat, true);
        AddBoxLocal(root.transform, "Lintel", new Vector3(0f, clearTop + lintelH * 0.5f, 0f),
            new Vector3(clearW + jamb * 2f + 0.04f, lintelH, depth), mat, true);
        return root;
    }

    // ------------------------------------------------------------------ 门槛平台 / 缓坡

    static void BuildThresholdAndRamps(Transform parent, Material matStone, Material matTerrace, System.Text.StringBuilder report)
    {
        // (a) 中庭抬高石台（z 7.50~17.95，顶 0.20）两侧缓坡：主轴线与西侧轴线各一对。
        //     关键：坡顶必须在石台边沿（z=7.50 / 17.98）之前就达到 0.21（略高于台面 0.20），
        //     再用平顶盖板接到石台上；否则坡面在台边仍低于 0.20，会撞上石台的直角踢面（卡住上不去）。
        const float TerraceTopY = 0.21f;
        const float padThick = 0.18f;
        // 南侧：坡 6.00(-0.65) -> 7.42(0.21)，平顶 7.42 -> 7.76(0.21，盖住 EP006 台边 7.50)
        AddRampZ(parent, "Ramp_Terrace_S_Main", -0.65f, 3.4f, 6.00f, Floor1Y, 7.42f, TerraceTopY, padThick, matStone, true);
        AddBoxLocal(parent, "Pad_Terrace_S_Main", new Vector3(-0.65f, TerraceTopY - padThick * 0.5f, 7.59f),
            new Vector3(3.4f, padThick, 0.34f), matStone, true);
        AddRampZ(parent, "Ramp_Terrace_S_West", -30.2f, 3.2f, 6.00f, Floor1Y, 7.42f, TerraceTopY, padThick, matStone, true);
        AddBoxLocal(parent, "Pad_Terrace_S_West", new Vector3(-30.2f, TerraceTopY - padThick * 0.5f, 7.59f),
            new Vector3(3.2f, padThick, 0.34f), matStone, true);
        // 北侧：平顶 17.68 -> 18.04(0.21，盖住 EP006 台边 17.95/18.00)，坡 18.00(0.21) -> 19.50(-0.65)
        AddBoxLocal(parent, "Pad_Terrace_N_Main", new Vector3(-0.65f, TerraceTopY - padThick * 0.5f, 17.86f),
            new Vector3(3.4f, padThick, 0.36f), matStone, true);
        AddRampZ(parent, "Ramp_Terrace_N_Main", -0.65f, 3.4f, 18.00f, TerraceTopY, 19.50f, Floor1Y, padThick, matStone, true);
        AddBoxLocal(parent, "Pad_Terrace_N_West", new Vector3(-30.2f, TerraceTopY - padThick * 0.5f, 17.86f),
            new Vector3(3.2f, padThick, 0.36f), matStone, true);
        AddRampZ(parent, "Ramp_Terrace_N_West", -30.2f, 3.2f, 18.00f, TerraceTopY, 19.50f, Floor1Y, padThick, matStone, true);

        // (b) 北厅门洞前的门槛平台（盖住 z≈23.0 的 0.65 m 台坎 + z 23.3 的 0.2 m 地面）
        BuildW2Threshold(parent, "W2_Main", -0.65f, 4.2f, matStone, matTerrace);
        BuildW2Threshold(parent, "W2_West", -30.2f, 3.8f, matStone, matTerrace);
        report.AppendLine("中庭缓坡 4 条 + 北侧门槛台 2 组");
    }

    static void BuildW2Threshold(Transform parent, string tag, float cx, float width, Material matStone, Material matTerrace)
    {
        const float z0 = 22.90f;   // 平台南沿
        const float z1 = 25.30f;   // 平台北沿（过墙 0.1 m）
        float topY = W2LedgeY;
        AddBoxLocal(parent, "ThresholdPlatform_" + tag, new Vector3(cx, topY - 0.18f, (z0 + z1) * 0.5f),
            new Vector3(width, 0.36f, z1 - z0), matTerrace, true);
        AddRampZ(parent, "Ramp_Threshold_S_" + tag, cx, width - 0.2f, 21.50f, Floor1Y, 22.92f, topY, 0.16f, matStone, true);
        AddRampZ(parent, "Ramp_Threshold_N_" + tag, cx, width - 0.2f, 25.28f, topY, 26.70f, Floor1Y, 0.16f, matStone, true);
    }

    // ------------------------------------------------------------------ 大楼梯

    static void BuildGrandStair(Transform parent, Material matStone, Material matWood, System.Text.StringBuilder report)
    {
        float x0 = StairXMin, x1 = StairXMax;
        float width = x1 - x0;
        float cx = (x0 + x1) * 0.5f;
        float run = StairZTop - StairZBottom;
        float riseTotal = StairTopY - Floor1Y;
        float ang = Mathf.Atan2(riseTotal, run) * Mathf.Rad2Deg;
        float len = Mathf.Sqrt(run * run + riseTotal * riseTotal);
        var rotUp = Quaternion.Euler(-ang, 0f, 0f);
        Vector3 nrm = rotUp * Vector3.up;
        var planeMid = new Vector3(cx, (Floor1Y + StairTopY) * 0.5f, (StairZBottom + StairZTop) * 0.5f);

        // (1) 碰撞斜面：顶面经过 (z=-32, y=-0.65) -> (z=-10.2, y=13.255)，厚 0.32
        var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ramp.name = "StairRampCollider";
        ramp.transform.SetParent(parent, false);
        ramp.transform.rotation = rotUp;
        ramp.transform.localScale = new Vector3(width - 0.02f, 0.32f, len);
        ramp.transform.position = planeMid - nrm * 0.16f;
        // 碰撞体保留，只关掉渲染器
        var rr = ramp.GetComponent<MeshRenderer>();
        if (rr != null) rr.enabled = false;

        // (2) 顶面休息平台（衔接二层楼板 y=13.26，顶 13.255 避免与楼板共面闪烁）
        float landLen = StairLandingZEnd - StairZTop;
        AddBoxLocal(parent, "Landing", new Vector3(cx, StairTopY - 0.16f, (StairZTop + StairLandingZEnd) * 0.5f),
            new Vector3(width, 0.32f, landLen), matStone, true);

        // (3) 视觉踏步（无碰撞，走路靠斜面）+ 踢面
        float rise = riseTotal / StairSteps;
        float tread = run / StairSteps;
        var stepsRoot = new GameObject("Steps");
        stepsRoot.transform.SetParent(parent, false);
        for (int i = 1; i <= StairSteps; i++)
        {
            float topY = Floor1Y + i * rise;
            float zFront = StairZBottom + (i - 1) * tread;
            AddBoxLocal(stepsRoot.transform, "Tread_" + i,
                new Vector3(cx, topY - 0.03f, zFront + tread * 0.5f - 0.01f),
                new Vector3(width, 0.06f, tread + 0.02f), matStone, false);
            AddBoxLocal(stepsRoot.transform, "Riser_" + i,
                new Vector3(cx, topY - rise * 0.5f, zFront - 0.025f),
                new Vector3(width, rise + 0.02f, 0.05f), matStone, false);
        }

        // (4) 底面斜梁（从下方看是实心的）
        AddBoxLocal(parent, "Soffit", planeMid - nrm * 0.34f, new Vector3(width, 0.14f, len + 0.25f), matStone, true, rotUp);

        // (5) 两侧斜向栏板 + 平台栏板 + 端柱
        float railH = 1.04f;
        foreach (float xEdge in new[] { x0 + 0.11f, x1 - 0.11f })
        {
            Vector3 c = planeMid + nrm * (railH * 0.5f - 0.10f);
            c.x = xEdge;
            AddBoxLocal(parent, "StairParapet", c, new Vector3(0.22f, railH, len + 0.18f), matStone, true, rotUp);
            AddBoxLocal(parent, "NewelBottom", new Vector3(xEdge, Floor1Y + 0.62f, StairZBottom - 0.16f),
                new Vector3(0.36f, 1.32f, 0.36f), matWood, true);
            AddBoxLocal(parent, "NewelTop", new Vector3(xEdge + (xEdge < cx ? -0.11f : 0.11f), StairTopY + 0.68f, StairLandingZEnd + 0.05f),
                new Vector3(0.38f, 1.40f, 0.38f), matWood, true);
            AddBoxLocal(parent, "LandingParapet", new Vector3(xEdge + (xEdge < cx ? -0.11f : 0.11f), StairTopY + railH * 0.5f - 0.02f,
                (StairZTop + StairLandingZEnd) * 0.5f), new Vector3(0.22f, railH + 0.04f, landLen + 0.02f), matStone, true);
            AddBoxLocal(parent, "LandingColumn", new Vector3(xEdge + (xEdge < cx ? -0.16f : 0.16f), 6.14f, StairLandingZEnd - 0.55f),
                new Vector3(0.46f, 13.56f, 0.46f), matStone, true);
        }

        report.AppendLine("大楼梯：宽 " + width + " m，斜长 " + len.ToString("F2") + " m，坡度 " + ang.ToString("F1") +
                          "°，踏步 " + StairSteps + " 级（踏面 " + tread.ToString("F3") + "，踢面 " + rise.ToString("F3") + "），顶面 " +
                          StairZTop + " / y=" + StairTopY + "，平台到 z=" + StairLandingZEnd);
    }

    // ------------------------------------------------------------------ 蓝色门

    static void BuildAllBlueDoors(Transform doorsRoot, Transform terraceRoot, Transform portalsRoot,
        Material matStone, Material matTerrace, System.Text.StringBuilder report)
    {
        var ep012 = GameObject.Find("3d66-Editable_Poly-23572205-012");
        var ep013 = GameObject.Find("3d66-Editable_Poly-23572205-013");
        if (ep012 == null || ep013 == null)
        {
            report.AppendLine("错误：找不到 EP012/EP013");
            return;
        }

        string path012 = DoorMeshDir + "/EP012_Original.asset";
        string path013 = DoorMeshDir + "/EP013_Original.asset";

        // A 东墙单扇：x=24.16, z∈[-30.75,-29.77], y∈[0,2.74]
        BuildBlueDoor(doorsRoot, ep012.transform, path012, "Door_Blue_East",
            new Vector3(24.16f, 1.37f, -30.26f), new Vector3(0.2f, 1.42f, 0.52f),
            ep012.GetComponent<MeshRenderer>().sharedMaterial, report);
        // B 北墙单扇：z=78.59, x∈[-20.90,-19.42], y∈[1.0,4.05]
        BuildBlueDoor(doorsRoot, ep012.transform, path012, "Door_Blue_North",
            new Vector3(-20.16f, 2.525f, 78.59f), new Vector3(0.77f, 1.55f, 0.15f),
            ep012.GetComponent<MeshRenderer>().sharedMaterial, report);
        // C 西墙南段单扇：x=-40.93, z∈[-23.17,-21.72], y∈[0.10,2.34]
        BuildBlueDoor(doorsRoot, ep012.transform, path012, "Door_Blue_WestSouth",
            new Vector3(-40.93f, 1.22f, -22.445f), new Vector3(0.15f, 1.15f, 0.76f),
            ep012.GetComponent<MeshRenderer>().sharedMaterial, report);
        // D 西墙北段大扇：x=-40.04, z∈[48.26,51.03], y∈[0,4.11]
        BuildBlueDoor(doorsRoot, ep013.transform, path013, "Door_Blue_WestNorth",
            new Vector3(-40.04f, 2.055f, 49.645f), new Vector3(0.15f, 2.08f, 1.42f),
            ep013.GetComponent<MeshRenderer>().sharedMaterial, report);

        // EP012/EP013 的 4 片门已全部抽走，网格清空并隐藏
        HideEmptiedWall(ep012);
        HideEmptiedWall(ep013);

        // ---- 门套
        BuildPortalFrame(portalsRoot, "Frame_Blue_East", new Vector3(24.2f, 0f, -30.26f), new Vector3(1f, 0f, 0f),
            0.02f, 1.04f, 2.80f, 1.05f, matStone);
        BuildPortalFrame(portalsRoot, "Frame_Blue_North", new Vector3(-20.16f, 0f, 78.57f), new Vector3(0f, 0f, 1f),
            1.00f, 1.54f, 4.11f, 1.05f, matStone);
        BuildPortalFrame(portalsRoot, "Frame_Blue_WestSouth", new Vector3(-40.86f, 0f, -22.445f), new Vector3(-1f, 0f, 0f),
            0.10f, 1.51f, 2.40f, 1.30f, matStone);
        BuildPortalFrame(portalsRoot, "Frame_Blue_WestNorth", new Vector3(-40.45f, 0f, 49.645f), new Vector3(-1f, 0f, 0f),
            0.02f, 2.83f, 4.14f, 1.65f, matStone);

        // ---- 室内坡道与门槛
        // A 东门：室内 x 21.55(-0.65) → 24.25(0.02)
        AddRampX(terraceRoot, "Ramp_DoorBlue_East_Inside", -30.26f, 1.9f, 21.55f, Floor1Y, 24.25f, 0.02f, 0.18f, matStone, true);
        // C 西门：室内缓坡 x -38.0(-0.65) → -39.6(0.02) + 门槛平台（盖住墙根） + 跨门槛石（顶 0.10，对齐门扇下沿）
        AddRampX(terraceRoot, "Ramp_DoorBlue_WestSouth_Inside", -22.445f, 1.8f, -38.0f, Floor1Y, -39.6f, 0.02f, 0.18f, matStone, true);
        AddBoxWorld(terraceRoot, "Platform_DoorBlue_WestSouth_Inside", new Vector3(-40.28f, 0.02f - 0.12f, -22.445f),
            new Vector3(1.40f, 0.24f, 1.66f), Quaternion.identity, matStone, true);
        AddBoxWorld(terraceRoot, "Threshold_DoorBlue_WestSouth", new Vector3(-40.92f, 0.0f, -22.445f),
            new Vector3(0.30f, 0.20f, 1.62f), Quaternion.identity, matStone, true);
        // D 西门：室内缓坡 x -37.7(-0.65) → -39.3(0.02) + 门槛平台（一直铺到墙内，压住馆外 EP017 的 y=0 地面）
        AddRampX(terraceRoot, "Ramp_DoorBlue_WestNorth_Inside", 49.645f, 3.0f, -37.7f, Floor1Y, -39.3f, 0.02f, 0.18f, matStone, true);
        AddBoxWorld(terraceRoot, "Platform_DoorBlue_WestNorth_Inside", new Vector3(-40.15f, 0.02f - 0.13f, 49.645f),
            new Vector3(1.75f, 0.26f, 2.96f), Quaternion.identity, matStone, true);
        // B 北门：室内坡道 z 73.45(-0.65) → 76.65(1.0) + 高位平台（穿门洞，顶 1.0 与室外坡顶对接）
        AddRampZ(terraceRoot, "Ramp_DoorBlue_North_Inside", -20.16f, 2.2f, 73.45f, Floor1Y, 76.65f, 1.00f, 0.20f, matStone, true);
        AddBoxWorld(terraceRoot, "Platform_DoorBlue_North", new Vector3(-20.15f, 0.84f, 78.01f),
            new Vector3(2.4f, 0.32f, 2.82f), Quaternion.identity, matTerrace, true);
        // 室外坡道：模型自带的坡在 z 79.6~79.8 有一个 0.19 m 的陡坎，上面再盖一条平滑坡（顶面略高于原地形）
        AddRampZ(terraceRoot, "Ramp_DoorBlue_North_Outside", -20.16f, 1.5f, 79.42f, 1.02f, 81.12f, 0.08f, 0.26f, matStone, true);

        // ---- 室外小平台
        BuildEastTerrace(terraceRoot, matTerrace, matStone);
        BuildWestTerrace(terraceRoot, "WestSouth", -22.45f, 1.8f, matTerrace, matStone, report);
        BuildWestTerrace(terraceRoot, "WestNorth", 49.65f, 8.9f, matTerrace, matStone, report);
        BuildNorthViewDeck(terraceRoot, matStone, matTerrace);

        report.AppendLine("蓝色门 4 扇 + 门套 4 组 + 室内坡道 4 + 室外平台 4");
    }

    static void GetBlueMat(Transform tr, string path, Vector3 centerWorld, Vector3 halfExtents, out List<TTri> pickedWorld, out int leftover)
    {
        var src = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        pickedWorld = new List<TTri>();
        leftover = 0;
        if (src == null) return;
        var tris = ReadLocalTris(src);
        for (int i = 0; i < tris.Count; i++)
        {
            var w = ToWorld(tris[i], tr);
            Vector3 c = (w.a.p + w.b.p + w.c.p) / 3f;
            if (Mathf.Abs(c.x - centerWorld.x) <= halfExtents.x &&
                Mathf.Abs(c.y - centerWorld.y) <= halfExtents.y &&
                Mathf.Abs(c.z - centerWorld.z) <= halfExtents.z)
                pickedWorld.Add(w);
            else leftover++;
        }
    }

    static void BuildBlueDoor(Transform parent, Transform srcTr, string backupPath, string doorName,
        Vector3 centerWorld, Vector3 halfExtents, Material mat, System.Text.StringBuilder report)
    {
        List<TTri> tris;
        int leftover;
        GetBlueMat(srcTr, backupPath, centerWorld, halfExtents, out tris, out leftover);
        if (tris.Count == 0)
        {
            report.AppendLine("错误：" + doorName + " 没抽到三角面");
            return;
        }

        // 世界法线
        Vector3 zDir = Vector3.zero;
        foreach (var t in tris)
            zDir += Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p);
        zDir = new Vector3(zDir.x, 0f, zDir.z).normalized;
        Vector3 xDir = Vector3.Cross(Vector3.up, zDir).normalized;

        float uMin = float.MaxValue, uMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
        TVtx anchor = tris[0].a;
        foreach (var t in tris)
        {
            foreach (var v in new[] { t.a, t.b, t.c })
            {
                float u = (v.p.x - centerWorld.x) * xDir.x + (v.p.z - centerWorld.z) * xDir.z;
                if (u < uMin) { uMin = u; anchor = v; }
                if (u > uMax) uMax = u;
                if (v.p.y < yMin) yMin = v.p.y;
                if (v.p.y > yMax) yMax = v.p.y;
            }
        }
        Vector3 hinge = new Vector3(anchor.p.x, yMin, anchor.p.z);
        // 让 anchor 的 u 精确落在 xDir 上：用 plane 投影重新计算铰链平面位置
        float planeU = uMin;
        // 以 centerWorld 的平面投影为基准
        Vector3 baseP = new Vector3(centerWorld.x, yMin, centerWorld.z);
        hinge = baseP + xDir * planeU;

        var localTris = new List<TTri>(tris.Count);
        foreach (var t in tris)
        {
            localTris.Add(new TTri { a = ToLeafLocal(t.a, hinge, xDir, yMin), b = ToLeafLocal(t.b, hinge, xDir, yMin), c = ToLeafLocal(t.c, hinge, xDir, yMin) });
        }

        string meshPath = MeshDir + "/" + doorName + "_Leaf.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (mesh == null)
        {
            mesh = new Mesh { name = doorName + "_Leaf" };
            AssetDatabase.CreateAsset(mesh, meshPath);
        }
        WriteMesh(mesh, localTris);
        EditorUtility.SetDirty(mesh);
        float w = uMax - uMin;
        float h = yMax - yMin;

        var root = new GameObject(doorName);
        root.transform.SetParent(parent, false);
        root.transform.position = hinge;
        root.transform.rotation = Quaternion.LookRotation(zDir, Vector3.up);

        var leafGo = new GameObject("Leaf");
        leafGo.transform.SetParent(root.transform, false);
        leafGo.transform.localPosition = Vector3.zero;
        leafGo.transform.localRotation = Quaternion.identity;
        var mf = leafGo.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = leafGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.On;

        var bc = leafGo.AddComponent<BoxCollider>();
        bc.center = new Vector3(w * 0.5f, h * 0.5f, 0f);
        bc.size = new Vector3(w, h, 0.08f);

        var door = root.AddComponent<DoorController>();
        door.leaves = new[] { leafGo.transform };
        door.swingSigns = new[] { -1f }; // 向室外摆开，不挡室内
        door.openAngle = 95f;
        door.duration = 0.9f;

        report.AppendLine(doorName + "：扇宽 " + w.ToString("F2") + " 高 " + h.ToString("F2") + " | 铰链 " + hinge.ToString("F2") +
                          " | 法线 " + zDir.ToString("F1") + " | 未选三角 " + leftover);
    }

    static TVtx ToLeafLocal(TVtx v, Vector3 hinge, Vector3 xDir, float yMin)
    {
        float lx = (v.p.x - hinge.x) * xDir.x + (v.p.z - hinge.z) * xDir.z;
        float ly = v.p.y - yMin;
        return new TVtx
        {
            p = new Vector3(lx, ly, 0f),
            n = new Vector3(0f, 0f, 1f),
            t = new Vector4(1f, 0f, 0f, -1f),
            uv = v.uv
        };
    }

    static void HideEmptiedWall(GameObject go)
    {
        var mf = go.GetComponent<MeshFilter>();
        var mr = go.GetComponent<MeshRenderer>();
        var mc = go.GetComponent<MeshCollider>();
        string emptyPath = MeshDir + "/EmptyWall.asset";
        var empty = AssetDatabase.LoadAssetAtPath<Mesh>(emptyPath);
        if (empty == null)
        {
            empty = new Mesh { name = "EmptyWall" };
            AssetDatabase.CreateAsset(empty, emptyPath);
        }
        if (mf != null) mf.sharedMesh = empty;
        if (mc != null)
        {
            mc.sharedMesh = null;
            mc.enabled = false;
        }
        if (mr != null) mr.enabled = false;
    }

    // ---- 室外平台

    static void BuildEastTerrace(Transform parent, Material matTerrace, Material matStone)
    {
        // 东门平台：避开 z≥-29.4 的 EP023 高台（1.8 m 挡墙天然作为北界）
        float x0 = 23.95f, x1 = 29.75f, z0 = -33.30f, z1 = -29.62f, top = 0.02f, th = 0.42f;
        AddBoxWorld(parent, "Terrace_East", new Vector3((x0 + x1) * 0.5f, top - th * 0.5f, (z0 + z1) * 0.5f),
            new Vector3(x1 - x0, th, z1 - z0), Quaternion.identity, matTerrace, true);
        float railH = 1.05f, railT = 0.26f;
        float railY = top + railH * 0.5f;
        // 东栏板
        AddBoxWorld(parent, "Terrace_East_RailE", new Vector3(x1 - railT * 0.5f, railY, (z0 + z1) * 0.5f),
            new Vector3(railT, railH, z1 - z0), Quaternion.identity, matStone, true);
        // 南栏板（临虚空）
        AddBoxWorld(parent, "Terrace_East_RailS", new Vector3((23.95f + x1) * 0.5f, railY, z0 + railT * 0.5f),
            new Vector3(x1 - 23.95f, railH, railT), Quaternion.identity, matStone, true);
        // 北栏板（贴着 EP023 高台）
        AddBoxWorld(parent, "Terrace_East_RailN", new Vector3((23.95f + x1) * 0.5f, railY, z1 - railT * 0.5f),
            new Vector3(x1 - 23.95f, railH, railT), Quaternion.identity, matStone, true);
    }

    static void BuildWestTerrace(Transform parent, string tag, float zc, float depth, Material matTerrace, Material matStone, System.Text.StringBuilder report)
    {
        float x0 = -47.2f, x1 = -40.86f, top = 0.02f, th = 0.5f;
        float z0 = zc - depth * 0.5f, z1 = zc + depth * 0.5f;
        AddBoxWorld(parent, "Terrace_" + tag, new Vector3((x0 + x1) * 0.5f, top - th * 0.5f, zc),
            new Vector3(x1 - x0, th, depth), Quaternion.identity, matTerrace, true);
        float railH = 1.05f, railT = 0.26f, railY = top + railH * 0.5f;
        AddBoxWorld(parent, "Terrace_" + tag + "_RailW", new Vector3(x0 + railT * 0.5f, railY, zc),
            new Vector3(railT, railH, depth), Quaternion.identity, matStone, true);
        AddBoxWorld(parent, "Terrace_" + tag + "_RailS", new Vector3((x0 + x1) * 0.5f, railY, z0 + railT * 0.5f),
            new Vector3(x1 - x0, railH, railT), Quaternion.identity, matStone, true);
        AddBoxWorld(parent, "Terrace_" + tag + "_RailN", new Vector3((x0 + x1) * 0.5f, railY, z1 - railT * 0.5f),
            new Vector3(x1 - x0, railH, railT), Quaternion.identity, matStone, true);
        report.AppendLine("西平台 " + tag + "：x[" + x0 + "," + x1 + "] z[" + z0.ToString("F2") + "," + z1.ToString("F2") + "]");
    }

    static void BuildNorthViewDeck(Transform parent, Material matStone, Material matTerrace)
    {
        // 门外坡道（模型自带 x -21.2..-19.4，y 1.0→0.08）两侧加护栏，再接北侧栈桥，栈桥尽头做观景平台栏板
        float railX1 = -21.05f, railX2 = -19.55f;
        // 坡道段斜栏板：顶面距坡面约 1.0 m
        AddRampZ(parent, "DeckRail_Ramp_L", railX1, 0.14f, 79.45f, 2.04f, 81.08f, 1.10f, 1.02f, matStone, true);
        AddRampZ(parent, "DeckRail_Ramp_R", railX2, 0.14f, 79.45f, 2.04f, 81.08f, 1.10f, 1.02f, matStone, true);
        // 栈桥段平栏板
        float z0 = 81.05f, z1 = 89.78f;
        float railTop = 1.10f, railH = 1.12f;
        AddBoxWorld(parent, "DeckRail_Bridge_L", new Vector3(railX1, railTop - railH * 0.5f, (z0 + z1) * 0.5f),
            new Vector3(0.14f, railH, z1 - z0), Quaternion.identity, matStone, true);
        AddBoxWorld(parent, "DeckRail_Bridge_R", new Vector3(railX2, railTop - railH * 0.5f, (z0 + z1) * 0.5f),
            new Vector3(0.14f, railH, z1 - z0), Quaternion.identity, matStone, true);
        // 尽头栏板（观景台封口）
        AddBoxWorld(parent, "DeckRail_End", new Vector3((railX1 + railX2) * 0.5f, railTop - railH * 0.5f, z1 - 0.07f),
            new Vector3(railX2 - railX1 + 0.14f, railH, 0.14f), Quaternion.identity, matStone, true);
        // 平台面补一块薄石板，压住栈桥拼接缝（顶 0.065）
        AddBoxWorld(parent, "DeckFloor", new Vector3(-20.2f, 0.0f, 85.4f), new Vector3(1.75f, 0.13f, 8.6f), Quaternion.identity, matTerrace, true);
    }

    // ------------------------------------------------------------------ 灯光 / 玩家

    static void Add2FLights(Transform parent, System.Text.StringBuilder report)
    {
        var pts = new[]
        {
            new Vector3(-28f, 17.4f, -6.0f),
            new Vector3(-27f, 17.4f, 12f),
            new Vector3(1.5f, 17.4f, 25f),
            new Vector3(2f, 17.4f, -6f),
            new Vector3(15f, 17.4f, -40f),
            new Vector3(15f, 17.4f, -58f)
        };
        for (int i = 0; i < pts.Length; i++)
        {
            var go = new GameObject("L_Interior2F_0" + (i + 1));
            go.transform.SetParent(parent, false);
            go.transform.position = pts[i];
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.95f, 0.88f, 1f);
            l.intensity = 1.5f;
            l.range = 28f;
            l.shadows = LightShadows.None;
        }
        report.AppendLine("二层补光 6 盏");
    }

    static void UpgradePlayer(System.Text.StringBuilder report)
    {
        var player = GameObject.Find("_VR_Player");
        if (player == null)
        {
            report.AppendLine("警告：找不到 _VR_Player");
            return;
        }
        var oldHud = player.GetComponent<PreviewHUD>();
        if (oldHud != null) Object.DestroyImmediate(oldHud);
        var hud = player.GetComponent<PanoramaHUD>();
        if (hud == null) hud = player.AddComponent<PanoramaHUD>();
        var inter = player.GetComponent<DoorInteractor>();
        var fpc = player.GetComponent<FirstPersonController>();
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.stepOffset = 0.35f; // 0.86 会在门楣下被 PhysX 抬脚试探卡住，统一降到 0.35
        hud.interactor = inter;
        hud.controller = fpc;
        if (inter != null)
        {
            inter.distance = 4.0f;
            inter.assistAngle = 26f;
        }
        EditorUtility.SetDirty(hud);
        report.AppendLine("玩家挂载 PanoramaHUD；交互距离 4.0 / 视线锥 26° / stepOffset 0.35");
    }

    // ------------------------------------------------------------------ 文件夹

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
