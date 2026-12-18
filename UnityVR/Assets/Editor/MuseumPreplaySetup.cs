using System.Collections.Generic;
using System.IO;
using Museum.Preview;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 一键搭建"第一人称预览 + 可交互门"。
///
/// 关键动作：
/// 1) 把南立面两块门扇玻璃（EP012 单开、EP013 双开）从原网格里"抽"出来做成独立网格，
///    原网格去掉这些三角面后另存并赋回，于是门洞变成真的洞（原来门只是贴在墙上的玻璃片）。
/// 2) 双开门那一整片四边形按世界 x = -0.65 切成左右两扇，UV 一起插值，贴图不错位。
/// 3) 生成 _VR_Player：CharacterController + 相机 + 输入路由 + 交互器 + HUD。
///
/// 可重复执行：原始网格第一次抽前会备份成 EP012_Original.asset / EP013_Original.asset，
/// 之后每次都从备份读，所以反复搭建不会"抽空"。
/// </summary>
public static class MuseumPreplaySetup
{
    const string GeneratedRoot = "Assets/Generated";
    const string MeshDir = "Assets/Generated/DoorMeshes";
    const float DoorPlaneZ = -65.4f;

    const string SingleWallName = "3d66-Editable_Poly-23572205-012";
    const string DoubleWallName = "3d66-Editable_Poly-23572205-013";

    // 门的三角面筛选范围（世界坐标，米）
    const float SingleDoorXMin = -21.2f;
    const float SingleDoorXMax = -18.9f;
    const float DoubleDoorXMin = -2.6f;
    const float DoubleDoorXMax = 1.3f;
    const float DoubleSplitX = -0.65f;

    const float SingleHingeX = -20.8f;
    const float SingleCenterX = -20.05f;
    const float DoubleLeftHingeX = -2.4f;
    const float DoubleRightHingeX = 1.1f;

    const string SingleLeafAsset = MeshDir + "/Door_Single_Leaf.asset";
    const string DoubleLeftAsset = MeshDir + "/Door_Double_LeafL.asset";
    const string DoubleRightAsset = MeshDir + "/Door_Double_LeafR.asset";

    struct Vtx
    {
        public Vector3 p;
        public Vector3 n;
        public Vector4 t;
        public Vector2 uv;
    }

    struct Tri
    {
        public Vtx a, b, c;
    }

    // ------------------------------------------------------------------ 菜单

    [MenuItem("Tools/宁波博物馆/③ 搭建第一人称预览（桌面键鼠）", false, 33)]
    public static void BuildAll()
    {
        var report = new System.Text.StringBuilder();
        report.AppendLine("=== 第一人称预览搭建 ===");

        EnsureFolder(GeneratedRoot);
        EnsureFolder(MeshDir);

        var setup = GameObject.Find("_VR_Setup");
        if (setup == null)
        {
            setup = new GameObject("_VR_Setup");
            report.AppendLine("新建 _VR_Setup");
        }

        int leafCount = BuildDoors(setup.transform, report);
        BuildEntranceRamps(setup.transform, report);
        BuildPlayer(setup.transform, report);

        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        report.AppendLine("门扇数=" + leafCount + " | 场景保存=" + saved);
        Debug.Log(report.ToString());
    }

    [MenuItem("Tools/宁波博物馆/④ 移除预览装置", false, 34)]
    public static void RemoveAll()
    {
        var report = new System.Text.StringBuilder();
        report.AppendLine("=== 移除预览装置 ===");

        DestroyIfExists("_VR_Player");
        DestroyIfExists("_VR_EntranceRamp");
        DestroyIfExists("_VR_EntranceRamp_W");

        var setup = GameObject.Find("_VR_Setup");
        if (setup != null)
        {
            var doors = setup.transform.Find("Doors");
            if (doors != null)
            {
                Object.DestroyImmediate(doors.gameObject);
                report.AppendLine("移除 Doors");
            }
        }

        RestoreWallMesh(SingleWallName, "EP012_Original", report);
        RestoreWallMesh(DoubleWallName, "EP013_Original", report);

        var oldCam = GameObject.Find("Main Camera");
        if (oldCam != null && !oldCam.activeSelf)
        {
            oldCam.SetActive(true);
            report.AppendLine("恢复 Main Camera");
        }

        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        report.AppendLine("场景保存=" + EditorSceneManager.SaveScene(scene));
        Debug.Log(report.ToString());
    }

    [MenuItem("Tools/宁波博物馆/⑤ 出生点在广场 / 馆内之间切换", false, 35)]
    public static void ToggleSpawn()
    {
        var player = GameObject.Find("_VR_Player");
        if (player == null)
        {
            Debug.LogWarning("[Preplay] 还没有玩家装置，请先执行 ③");
            return;
        }

        var plaza = GameObject.Find("_PlayerSpawn_Plaza");
        var inside = GameObject.Find("_PlayerSpawn");
        if (plaza == null || inside == null)
        {
            Debug.LogWarning("[Preplay] 缺少出生点标记");
            return;
        }

        var fpc = player.GetComponent<FirstPersonController>();
        bool nearPlaza = Vector3.Distance(player.transform.position, plaza.transform.position) <
                         Vector3.Distance(player.transform.position, inside.transform.position);

        var target = nearPlaza ? inside : plaza;
        Vector3 pos = new Vector3(target.transform.position.x, target.transform.position.y + 0.1f,
            target.transform.position.z);

        if (Application.isPlaying && fpc != null)
        {
            fpc.Teleport(pos);
            fpc.SetLook(target.transform.eulerAngles.y, 0f);
        }
        else
        {
            player.transform.position = pos;
            player.transform.rotation = Quaternion.Euler(0f, target.transform.eulerAngles.y, 0f);
            var cc = player.GetComponent<CharacterController>();
            if (cc != null)
            {
                bool was = cc.enabled;
                cc.enabled = false;
                player.transform.position = pos;
                cc.enabled = was;
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        Debug.Log("[Preplay] 出生点切到 " + target.name + " " + pos.ToString("F2"));
    }

    // ------------------------------------------------------------------ 门

    static int BuildDoors(Transform setup, System.Text.StringBuilder report)
    {
        var oldDoors = setup.Find("Doors");
        if (oldDoors != null) Object.DestroyImmediate(oldDoors.gameObject);

        var singleWall = GameObject.Find(SingleWallName);
        var doubleWall = GameObject.Find(DoubleWallName);
        if (singleWall == null || doubleWall == null)
        {
            report.AppendLine("错误：找不到门所在的墙面物体（" + SingleWallName + " / " + DoubleWallName + "）");
            return 0;
        }

        var root = new GameObject("Doors");
        root.transform.SetParent(setup, false);

        int count = 0;

        // ---- 单开门：整片作为一个门扇，铰链在西侧
        var singleTris = ExtractDoorTris(singleWall, SingleDoorXMin, SingleDoorXMax, "EP012", report);
        if (singleTris != null)
        {
            var singleMesh = BuildLeafMesh("Door_Single_Leaf", SingleLeafAsset, singleTris,
                new Vector3(SingleHingeX, 0f, DoorPlaneZ), report);
            if (singleMesh != null)
            {
                var mat = singleWall.GetComponent<MeshRenderer>().sharedMaterial;
                CreateDoor("Door_Single", root.transform, SingleCenterX,
                    new[] { SingleHingeX }, new[] { singleMesh }, new[] { -1f }, mat, report);
                count++;
            }
        }

        // ---- 双开门：一整片四边形按 x 切两扇，铰链在东西两侧
        var doubleTris = ExtractDoorTris(doubleWall, DoubleDoorXMin, DoubleDoorXMax, "EP013", report);
        if (doubleTris != null)
        {
            var leftTris = ClipTris(doubleTris, DoubleSplitX, true);
            var rightTris = ClipTris(doubleTris, DoubleSplitX, false);

            var leftMesh = BuildLeafMesh("Door_Double_LeafL", DoubleLeftAsset, leftTris,
                new Vector3(DoubleLeftHingeX, 0f, DoorPlaneZ), report);
            var rightMesh = BuildLeafMesh("Door_Double_LeafR", DoubleRightAsset, rightTris,
                new Vector3(DoubleRightHingeX, 0f, DoorPlaneZ), report);

            if (leftMesh != null && rightMesh != null)
            {
                var mat = doubleWall.GetComponent<MeshRenderer>().sharedMaterial;
                CreateDoor("Door_Double", root.transform, DoubleSplitX,
                    new[] { DoubleLeftHingeX, DoubleRightHingeX },
                    new[] { leftMesh, rightMesh },
                    new[] { -1f, 1f }, mat, report);
                count += 2;
            }
        }

        return count;
    }

    /// <summary>
    /// 从墙面网格中取出指定 x 区间、位于门平面上的三角面（世界坐标），
    /// 并把墙面网格去掉这些三角面后重新赋回（门洞于是真的空了）。
    /// </summary>
    static List<Tri> ExtractDoorTris(GameObject wallGo, float xMin, float xMax, string tag,
        System.Text.StringBuilder report)
    {
        var mf = wallGo.GetComponent<MeshFilter>();
        var mr = wallGo.GetComponent<MeshRenderer>();
        if (mf == null || mf.sharedMesh == null || mr == null)
        {
            report.AppendLine("错误：" + wallGo.name + " 缺少 MeshFilter/Renderer");
            return null;
        }

        var tr = wallGo.transform;

        // 原始网格备份（只做一次，之后都从这里取）
        string origPath = MeshDir + "/" + tag + "_Original.asset";
        Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(origPath);
        if (source == null)
        {
            source = Object.Instantiate(mf.sharedMesh);
            source.name = tag + "_Original";
            AssetDatabase.CreateAsset(source, origPath);
            report.AppendLine("备份原始网格 -> " + origPath);
        }

        var localTris = ReadTris(source);
        if (localTris.Count == 0)
        {
            report.AppendLine("错误：" + wallGo.name + " 的网格读不到数据（isReadable=false？）");
            return null;
        }

        var doorTris = new List<Tri>();
        var keepTris = new List<Tri>();
        foreach (var t in localTris)
        {
            if (IsDoorTriangle(t, tr, xMin, xMax)) doorTris.Add(t);
            else keepTris.Add(t);
        }

        if (doorTris.Count == 0)
        {
            report.AppendLine("错误：" + wallGo.name + " 里没有找到门的三角面");
            return null;
        }

        // 墙面去掉门扇
        string noDoorPath = MeshDir + "/" + tag + "_NoDoor.asset";
        var noDoor = GetOrCreateMeshAsset(noDoorPath, tag + "_NoDoor");
        FillMesh(noDoor, keepTris, Vector3.zero);
        EditorUtility.SetDirty(noDoor);

        mf.sharedMesh = noDoor;
        var mc = wallGo.GetComponent<MeshCollider>();
        if (mc != null) mc.sharedMesh = noDoor;

        report.AppendLine(wallGo.name + " 去掉门扇三角面 " + doorTris.Count + "，保留 " + keepTris.Count);

        // 门扇转到世界坐标
        var world = new List<Tri>(doorTris.Count);
        foreach (var t in doorTris) world.Add(ToWorld(t, tr));
        return world;
    }

    static Mesh BuildLeafMesh(string meshName, string assetPath, List<Tri> worldTris, Vector3 hinge,
        System.Text.StringBuilder report)
    {
        if (worldTris == null || worldTris.Count == 0) return null;

        var mesh = GetOrCreateMeshAsset(assetPath, meshName);
        FillMesh(mesh, worldTris, hinge);
        EditorUtility.SetDirty(mesh);

        report.AppendLine(meshName + "：尺寸 " + mesh.bounds.size.ToString("F2") + "，三角面 " + worldTris.Count);
        return mesh;
    }

    static void CreateDoor(string name, Transform parent, float centerX, float[] hingeXs, Mesh[] meshes,
        float[] signs, Material mat, System.Text.StringBuilder report)
    {
        var doorGo = new GameObject(name);
        doorGo.transform.SetParent(parent, false);
        doorGo.transform.position = new Vector3(centerX, 0f, DoorPlaneZ);
        doorGo.transform.rotation = Quaternion.identity;

        var leaves = new Transform[meshes.Length];
        for (int i = 0; i < meshes.Length; i++)
        {
            var leafGo = new GameObject(meshes[i].name);
            leafGo.transform.SetParent(doorGo.transform, false);
            leafGo.transform.localPosition = new Vector3(hingeXs[i] - centerX, 0f, 0f);
            leafGo.transform.localRotation = Quaternion.identity;

            var mf = leafGo.AddComponent<MeshFilter>();
            mf.sharedMesh = meshes[i];

            var mr = leafGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;

            var bc = leafGo.AddComponent<BoxCollider>();
            var b = meshes[i].bounds;
            bc.center = b.center;
            bc.size = new Vector3(b.size.x, b.size.y, Mathf.Max(0.06f, b.size.z));

            leaves[i] = leafGo.transform;
        }

        var door = doorGo.AddComponent<DoorController>();
        door.leaves = leaves;
        door.swingSigns = signs;
        door.openAngle = 95f;
        door.duration = 0.9f;

        report.AppendLine(name + "：门扇 " + meshes.Length + "，铰链 x=" + string.Join("/", System.Array.ConvertAll(hingeXs, v => v.ToString("F2"))));
    }

    static void RestoreWallMesh(string wallName, string originalName, System.Text.StringBuilder report)
    {
        var go = GameObject.Find(wallName);
        var original = AssetDatabase.LoadAssetAtPath<Mesh>(MeshDir + "/" + originalName + ".asset");
        if (go == null || original == null) return;

        var mf = go.GetComponent<MeshFilter>();
        var mc = go.GetComponent<MeshCollider>();
        if (mf != null) mf.sharedMesh = original;
        if (mc != null) mc.sharedMesh = original;
        report.AppendLine("恢复 " + wallName);
    }

    // ------------------------------------------------------------------ 门口坡道

    /// <summary>
    /// 门外地面 y=0.20、馆内地板 y=-0.65，差 0.85 m，超过角色能迈的台阶高度。
    /// 两条坡道补平这个落差（藏在门内，外观不变）。
    /// 宽度覆盖整个门洞，否则门洞一侧会留下 0.85 m 的坑（进去容易、出不来）。
    /// </summary>
    static void BuildEntranceRamps(Transform setup, System.Text.StringBuilder report)
    {
        const float rise = 0.85f;
        const float run = 2.2f;
        const float thick = 0.16f;
        const float southZ = -65.60f; // 步道实际只到 -65.54，重叠 6 cm 盖住门口空槽
        const float northZ = -63.40f;

        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_EntranceRamp.mat");
        if (mat == null)
        {
            EnsureFolder("Assets/Materials");
            mat = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(mat, "Assets/Materials/M_EntranceRamp.mat");
            report.AppendLine("新建材质 M_EntranceRamp");
        }
        mat.color = new Color(0.33f, 0.32f, 0.30f, 1f);
        mat.SetFloat("_Glossiness", 0.08f);
        mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);

        float ang = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
        float len = Mathf.Sqrt(rise * rise + run * run);

        // 东侧双开门：门洞 x -2.4 ~ 1.1，坡道加宽到 -2.6 ~ 1.3 全覆盖
        CreateRamp("_VR_EntranceRamp", setup, -0.65f, 3.90f, ang, len, thick, southZ, northZ, mat, report);
        // 西侧单开门：门洞 x -21.2 ~ -18.9
        CreateRamp("_VR_EntranceRamp_W", setup, -20.05f, 2.80f, ang, len, thick, southZ, northZ, mat, report);

        Physics.SyncTransforms();
    }

    static void CreateRamp(string name, Transform setup, float centerX, float width,
        float ang, float len, float thick, float southZ, float northZ, Material mat,
        System.Text.StringBuilder report)
    {
        DestroyIfExists(name);

        var topA = new Vector3(centerX, 0.20f, southZ);
        var topB = new Vector3(centerX, -0.65f, northZ);
        var mid = (topA + topB) * 0.5f;

        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(setup, false);
        go.transform.rotation = Quaternion.Euler(ang, 0f, 0f);
        go.transform.localScale = new Vector3(width, thick, len);
        go.transform.position = mid - go.transform.up * (thick * 0.5f);
        go.GetComponent<Renderer>().sharedMaterial = mat;

        report.AppendLine(name + "：宽 " + width.ToString("F2") + " m，" + ang.ToString("F1") + "°，" +
                          topA.ToString("F2") + " -> " + topB.ToString("F2"));
    }

    // ------------------------------------------------------------------ 玩家

    static void BuildPlayer(Transform setup, System.Text.StringBuilder report)
    {
        DestroyIfExists("_VR_Player");

        var spawn = GameObject.Find("_PlayerSpawn_Plaza");
        Vector3 pos = spawn != null ? spawn.transform.position : new Vector3(-20f, 0.3f, -92f);
        Quaternion rot = spawn != null ? spawn.transform.rotation : Quaternion.identity;

        var playerGo = new GameObject("_VR_Player");
        playerGo.transform.SetParent(setup, false);
        playerGo.transform.position = new Vector3(pos.x, pos.y + 0.1f, pos.z);
        playerGo.transform.rotation = rot;

        var cc = playerGo.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.3f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        // 0.35：台坎都用缓坡补平了，不需要跨大步；stepOffset 若接近门洞净高（门楣下沿约 2.4 m，头顶 1.8 m），
        // 角色在门楣底下会被 PhysX 的"抬脚试探"卡住（实测 0.86 会卡在蓝门门楣前，0.35 正常通过）
        cc.stepOffset = 0.35f;
        cc.slopeLimit = 45f;
        cc.skinWidth = 0.02f;
        cc.minMoveDistance = 0f;

        var router = playerGo.AddComponent<PlayerInputRouter>();
        router.mode = InputMode.Desktop;
        router.xrInteractButton = XrInteractButton.Trigger;
        router.xrPrimaryButton = XrInteractButton.PrimaryButton;
        router.xrBackButton = XrInteractButton.SecondaryButton;

        var pivot = new GameObject("CameraPivot");
        pivot.transform.SetParent(playerGo.transform, false);
        pivot.transform.localPosition = new Vector3(0f, 1.6f, 0f);

        var camGo = new GameObject("PlayerCamera");
        camGo.transform.SetParent(pivot.transform, false);
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 62f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 800f;
        camGo.AddComponent<AudioListener>();

        var fpc = playerGo.AddComponent<FirstPersonController>();
        fpc.cameraPivot = pivot.transform;
        fpc.eyeHeight = 1.6f;
        fpc.walkSpeed = 4.0f;
        fpc.runSpeed = 7.0f;
        fpc.acceleration = 30f;
        fpc.jumpHeight = 0.9f;
        fpc.respawnPoint = spawn != null ? spawn.transform : null;

        var interactor = playerGo.AddComponent<DoorInteractor>();
        interactor.view = cam;
        // 与场景里调好的参数保持一致：4.0 m / 26° 视线锥（大空间里门距远一点也选得中）
        interactor.distance = 4.0f;
        interactor.assistAngle = 26f;

        // 全景式场景导航 HUD（替换旧 PreviewHUD；旧脚本仍保留，不删）
        var hud = playerGo.AddComponent<PanoramaHUD>();
        hud.interactor = interactor;
        hud.controller = fpc;

        var oldCam = GameObject.Find("Main Camera");
        if (oldCam != null && oldCam.transform.parent != playerGo.transform)
        {
            oldCam.SetActive(false);
            report.AppendLine("停用原空相机 Main Camera");
        }

        report.AppendLine("玩家就位：" + playerGo.transform.position.ToString("F2") + "（_PlayerSpawn_Plaza）");
    }

    static void DestroyIfExists(string name)
    {
        var go = GameObject.Find(name);
        if (go != null) Object.DestroyImmediate(go);
    }

    // ------------------------------------------------------------------ 网格工具

    static List<Tri> ReadTris(Mesh mesh)
    {
        var result = new List<Tri>();
        var verts = mesh.vertices;
        var norms = mesh.normals;
        var tans = mesh.tangents;
        var uvs = mesh.uv;
        var tris = mesh.triangles;

        for (int i = 0; i + 2 < tris.Length; i += 3)
        {
            result.Add(new Tri
            {
                a = MakeVtx(verts, norms, tans, uvs, tris[i]),
                b = MakeVtx(verts, norms, tans, uvs, tris[i + 1]),
                c = MakeVtx(verts, norms, tans, uvs, tris[i + 2])
            });
        }
        return result;
    }

    static Vtx MakeVtx(Vector3[] verts, Vector3[] norms, Vector4[] tans, Vector2[] uvs, int i)
    {
        return new Vtx
        {
            p = verts[i],
            n = (norms != null && norms.Length > i) ? norms[i] : Vector3.up,
            t = (tans != null && tans.Length > i) ? tans[i] : new Vector4(1f, 0f, 0f, -1f),
            uv = (uvs != null && uvs.Length > i) ? uvs[i] : Vector2.zero
        };
    }

    static Tri ToWorld(Tri t, Transform tr)
    {
        var m = tr.localToWorldMatrix;
        var nm = m.inverse.transpose;
        return new Tri
        {
            a = ToWorld(t.a, m, nm),
            b = ToWorld(t.b, m, nm),
            c = ToWorld(t.c, m, nm)
        };
    }

    static Vtx ToWorld(Vtx v, Matrix4x4 m, Matrix4x4 nm)
    {
        return new Vtx
        {
            p = m.MultiplyPoint3x4(v.p),
            n = nm.MultiplyVector(v.n).normalized,
            t = ToTangent(nm, v.t),
            uv = v.uv
        };
    }

    static Vector4 ToTangent(Matrix4x4 nm, Vector4 t)
    {
        Vector3 dir = nm.MultiplyVector(new Vector3(t.x, t.y, t.z)).normalized;
        return new Vector4(dir.x, dir.y, dir.z, t.w);
    }

    static bool IsDoorTriangle(Tri t, Transform tr, float xMin, float xMax)
    {
        var m = tr.localToWorldMatrix;
        Vector3 a = m.MultiplyPoint3x4(t.a.p);
        Vector3 b = m.MultiplyPoint3x4(t.b.p);
        Vector3 c = m.MultiplyPoint3x4(t.c.p);
        Vector3 center = (a + b + c) / 3f;

        if (Mathf.Abs(center.z - DoorPlaneZ) > 0.25f) return false;
        if (center.x < xMin || center.x > xMax) return false;

        Vector3 n = Vector3.Cross(b - a, c - a).normalized;
        return Mathf.Abs(n.z) > 0.7f;
    }

    static List<Tri> ClipTris(List<Tri> source, float planeX, bool keepLess)
    {
        var result = new List<Tri>();
        foreach (var t in source)
        {
            var poly = ClipPolygon(new List<Vtx> { t.a, t.b, t.c }, planeX, keepLess);
            if (poly.Count < 3) continue;
            for (int i = 1; i + 1 < poly.Count; i++)
                result.Add(new Tri { a = poly[0], b = poly[i], c = poly[i + 1] });
        }
        return result;
    }

    static List<Vtx> ClipPolygon(List<Vtx> poly, float planeX, bool keepLess)
    {
        var result = new List<Vtx>();
        for (int i = 0; i < poly.Count; i++)
        {
            Vtx cur = poly[i];
            Vtx nxt = poly[(i + 1) % poly.Count];

            float dCur = keepLess ? planeX - cur.p.x : cur.p.x - planeX;
            float dNxt = keepLess ? planeX - nxt.p.x : nxt.p.x - planeX;

            bool inCur = dCur >= 0f;
            bool inNxt = dNxt >= 0f;

            if (inCur) result.Add(cur);
            if (inCur != inNxt)
            {
                float denom = dCur - dNxt;
                float t = Mathf.Approximately(denom, 0f) ? 0f : dCur / denom;
                result.Add(new Vtx
                {
                    p = Vector3.Lerp(cur.p, nxt.p, t),
                    n = Vector3.Slerp(cur.n, nxt.n, t).normalized,
                    t = Vector4.Lerp(cur.t, nxt.t, t),
                    uv = Vector2.Lerp(cur.uv, nxt.uv, t)
                });
            }
        }
        return result;
    }

    static Mesh GetOrCreateMeshAsset(string path, string name)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = name };
            AssetDatabase.CreateAsset(mesh, path);
        }
        return mesh;
    }

    static void FillMesh(Mesh mesh, List<Tri> tris, Vector3 origin)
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
            verts[o] = tris[i].a.p - origin;
            verts[o + 1] = tris[i].b.p - origin;
            verts[o + 2] = tris[i].c.p - origin;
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

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
