using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// 宁波博物馆内部场景还原 · 阶段 1/2 的幂等场景生成器（Editor-only）。
///
/// 读取 backend/content/museum_interior_layout.json，在场景根创建 _VR_InteriorMood：
/// - 7 个 Zone_<id> 分区根；
/// - 按 47 个 placements 生成轻量占位与挂点（内置 Primitive，无碰撞、无外部模型）；
/// - 阶段 2：按 prefab.shared_material 给 Visual_* 赋 Assets/Materials/Interior/M_Int_* 共享材质，
///   并创建 ≤2 盏无阴影实时灯（冷白/暖光对比）；
/// - 重复执行先清理自己创建的 _VR_InteriorMood，再重建，不触碰 nbbwg.fbx、_VR_Setup、_VR_Tour、Doors 或既有展品对象；
/// - ⑦b 只移除 _VR_InteriorMood，用于一键回退到基线。
/// 约定：占位根节点在 JSON 世界坐标 y=0；可视子节点按现有室内地面顶面 y=-0.7 对齐，仅作布局预览，
/// 阶段 3 再接运行时分区加载与预算控制。
/// </summary>
public static class MuseumInteriorSetup
{
    public const string RootName = "_VR_InteriorMood";
    public const float InteriorFloorY = -0.7f;
    public const string MaterialDirectory = "Assets/Materials/Interior";
    public const string InteriorMeshFolder = "Assets/Generated/InteriorMeshes";
    public const int MaxRealtimeLights = 2;
    const string LayoutRelativePath = "backend/content/museum_interior_layout.json";

    static readonly string[] ExpectedZoneIds =
    {
        "zone_architecture",
        "zone_hemudu",
        "zone_celadon",
        "zone_port",
        "zone_tianyi",
        "zone_reddowry",
        "zone_rooftop"
    };

    [Serializable]
    class PrefabEntry
    {
        public string id;
        public string category;
        public string name;
        public string description;
        public string lod_tier;
        public int triangle_budget;
        public string shared_material;
        public string collider;
    }

    [Serializable]
    class PlacementEntry
    {
        public string id;
        public string prefab_id;
        public float[] position;
        public float yaw;
        public float scale = 1f;
    }

    [Serializable]
    class ZoneEntry
    {
        public string id;
        public string name;
        public string theme;
        public float[] center;
        public float[] size;
        public int maxVisiblePedestals;
        public int heroExhibits;
        public int standardExhibits;
        public int maxRealtimeLights;
        public int glassCases;
        public int screens;
        public float keepAisleWidth;
        public PlacementEntry[] placements;
    }

    [Serializable]
    class LayoutFile
    {
        public int schema_version;
        public string id;
        public string title;
        public string disclaimer;
        public PrefabEntry[] prefab_library;
        public ZoneEntry[] zones;
    }

    // ------------------------------------------------------------------ 菜单

    [MenuItem("Tools/宁波博物馆/⑦ 生成内部场景层（阶段2·共享材质与灯光）", false, 40)]
    public static void BuildAll()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[InteriorSetup] 请先退出 Play 再生成内部场景层。");
            return;
        }

        string dataPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", LayoutRelativePath));
        if (!File.Exists(dataPath))
        {
            Debug.LogError("[InteriorSetup] 找不到布局文件：" + dataPath);
            return;
        }

        LayoutFile layout;
        try
        {
            layout = JsonUtility.FromJson<LayoutFile>(File.ReadAllText(dataPath, Encoding.UTF8));
        }
        catch (Exception ex)
        {
            Debug.LogError("[InteriorSetup] 解析布局 JSON 失败：" + ex.Message);
            return;
        }

        List<string> errors;
        Dictionary<string, PrefabEntry> prefabMap;
        if (!ValidateLayout(layout, out errors, out prefabMap))
        {
            Debug.LogError("[InteriorSetup] 布局校验失败（未生成场景层）：\n - " + string.Join("\n - ", errors));
            return;
        }

        Dictionary<string, Material> sharedMaterials;
        List<string> missingMaterials;
        if (!LoadSharedMaterials(prefabMap.Values, out sharedMaterials, out missingMaterials))
        {
            Debug.LogError("[InteriorSetup] 缺少共享材质（未生成场景层）：\n - " + string.Join("\n - ", missingMaterials));
            return;
        }

        GameObject existing = GameObject.Find(RootName);
        if (existing != null)
        {
            UnityEngine.Object.DestroyImmediate(existing);
        }

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create " + RootName);
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.identity;

        int zoneCount = 0;
        int placementCount = 0;
        int visualCount = 0;
        foreach (ZoneEntry zone in layout.zones)
        {
            GameObject zoneRoot = new GameObject("Zone_" + zone.id);
            zoneRoot.transform.SetParent(root.transform, false);
            zoneRoot.transform.position = zone.center != null && zone.center.Length >= 3
                ? new Vector3(zone.center[0], zone.center[1], zone.center[2])
                : Vector3.zero;
            zoneCount++;

            if (zone.placements == null) continue;
            foreach (PlacementEntry placement in zone.placements)
            {
                PrefabEntry prefab;
                prefabMap.TryGetValue(placement.prefab_id, out prefab);

                GameObject marker = new GameObject("P_" + placement.id);
                marker.transform.SetParent(zoneRoot.transform, false);
                marker.transform.position = new Vector3(placement.position[0], placement.position[1], placement.position[2]);
                marker.transform.rotation = Quaternion.Euler(0f, placement.yaw, 0f);
                marker.transform.localScale = Vector3.one * Mathf.Clamp(placement.scale <= 0f ? 1f : placement.scale, 0.5f, 2f);
                placementCount++;

                Material sharedMaterial = null;
                if (prefab != null) sharedMaterials.TryGetValue(prefab.shared_material, out sharedMaterial);

                GameObject visual = BuildPlaceholderVisual(prefab, sharedMaterials, sharedMaterial);
                visual.name = "Visual_" + prefab.id;
                visual.transform.SetParent(marker.transform, false);
                visual.transform.localPosition = ComputeVisualLocalPosition(prefab);
                visual.transform.localRotation = Quaternion.identity;
                visualCount++;
            }
        }

        int lightCount = BuildInteriorLights(root, layout);
        int stripCount = BuildEmissiveStrips(root, layout, sharedMaterials);
        int fillCount = BuildAtmosphereFill(root, sharedMaterials);
        int v2SecondFloorCount = BuildV2SecondFloor(root, sharedMaterials);
        int v2AtriumCount = BuildV2_CentralAtrium(root, sharedMaterials);
        int v3LandmarkCount = BuildV3HallLandmark(root, sharedMaterials);
        int v4NorthHallCount = BuildV4NorthHall(root, sharedMaterials);

        int rootBeforeMerge = root.GetComponentsInChildren<Renderer>(true).Length;
        int meshAssetCount = 0;
        int mergedFill, mergedSecond, mergedAtrium, mergedNorth;
        DeleteInteriorMeshes();
        EnsureAssetFolder(InteriorMeshFolder);
        CombineStaticDecor(root, "AtmosphereFill", out mergedFill, ref meshAssetCount);
        CombineStaticDecor(root, "V2_SecondFloor", out mergedSecond, ref meshAssetCount);
        CombineStaticDecor(root, "V2_CentralAtrium", out mergedAtrium, ref meshAssetCount);
        CombineStaticDecor(root, "V4_NorthHall", out mergedNorth, ref meshAssetCount);
        int mergedLandmark = CombineLandmarkModules(root, "V3_HallLandmark", ref meshAssetCount);
        int rootAfterMerge = root.GetComponentsInChildren<Renderer>(true).Length;

        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log(string.Format(
            "[InteriorSetup] 已生成 {0}：分区={1}（期望 7），摆放点={2}（期望 47），占位可视体={3}，共享材质={4}（期望 9），自发光灯槽={5}，实时灯={6}（≤2·无阴影），氛围陈设部件={7}，V2二层部件={8}，V2中庭部件={9}，V3大厅主装置原始件={10}→合并后={11}，V4北侧大厅原始件={12}→合并后={13}，合并后组渲染件={14}/{15}/{16}/{17}，合并网格资产={18}，根渲染件合并前={19}→合并后={20}（减少 {21}），保存场景={22}，布局={23}",
            RootName, zoneCount, placementCount, visualCount, sharedMaterials.Count, stripCount, lightCount, fillCount,
            v2SecondFloorCount, v2AtriumCount, v3LandmarkCount, mergedLandmark, v4NorthHallCount, mergedNorth,
            mergedFill, mergedSecond, mergedAtrium, mergedNorth,
            meshAssetCount, rootBeforeMerge, rootAfterMerge, rootBeforeMerge - rootAfterMerge, saved, LayoutRelativePath));
    }

    [MenuItem("Tools/宁波博物馆/⑦b 移除内部场景层（回退基线）", false, 41)]
    public static void RemoveAll()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[InteriorSetup] 请先退出 Play 再移除内部场景层。");
            return;
        }

        GameObject root = GameObject.Find(RootName);
        if (root == null)
        {
            Debug.Log("[InteriorSetup] 场景中没有 " + RootName + "，无需移除。");
            return;
        }

        UnityEngine.Object.DestroyImmediate(root);
        bool removedMeshes = DeleteInteriorMeshes();
        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[InteriorSetup] 已移除 " + RootName + "，清理合并网格=" + removedMeshes + "，保存场景=" + saved + "（其余对象与材质未改动）。");
    }

    // ------------------------------------------------------------------ 校验

    static bool ValidateLayout(LayoutFile layout, out List<string> errors, out Dictionary<string, PrefabEntry> prefabMap)
    {
        errors = new List<string>();
        prefabMap = new Dictionary<string, PrefabEntry>(StringComparer.Ordinal);

        if (layout == null)
        {
            errors.Add("LayoutFile 为空");
            return false;
        }
        if (layout.schema_version != 1) errors.Add("schema_version 必须为 1");
        if (layout.prefab_library == null || layout.prefab_library.Length == 0)
        {
            errors.Add("prefab_library 为空");
        }
        else
        {
            foreach (PrefabEntry p in layout.prefab_library)
            {
                if (p == null || string.IsNullOrEmpty(p.id))
                {
                    errors.Add("prefab_library 存在空 id");
                    continue;
                }
                if (prefabMap.ContainsKey(p.id))
                {
                    errors.Add("prefab id 重复：" + p.id);
                    continue;
                }
                prefabMap[p.id] = p;
                if (string.IsNullOrEmpty(p.shared_material) || !p.shared_material.StartsWith("M_Int_", StringComparison.Ordinal))
                    errors.Add("prefab " + p.id + " 的 shared_material 必须以 M_Int_ 开头");
                if (string.IsNullOrEmpty(p.category))
                    errors.Add("prefab " + p.id + " 缺少 category");
            }
        }

        if (layout.zones == null)
        {
            errors.Add("zones 为空");
            return false;
        }
        if (layout.zones.Length != ExpectedZoneIds.Length)
            errors.Add("分区数量应为 " + ExpectedZoneIds.Length + "，实际 " + layout.zones.Length);

        HashSet<string> zoneIds = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string> placementIds = new HashSet<string>(StringComparer.Ordinal);
        int totalPlacements = 0;
        foreach (ZoneEntry zone in layout.zones)
        {
            if (zone == null || string.IsNullOrEmpty(zone.id))
            {
                errors.Add("存在空分区 id");
                continue;
            }
            if (!zoneIds.Add(zone.id)) errors.Add("分区 id 重复：" + zone.id);
            if (Array.IndexOf(ExpectedZoneIds, zone.id) < 0) errors.Add("未知分区 id：" + zone.id);
            if (zone.center == null || zone.center.Length < 3 || zone.size == null || zone.size.Length < 3)
            {
                errors.Add("分区 " + zone.id + " 缺少 center/size");
                continue;
            }

            int pedestals = 0, glasses = 0, screens = 0;
            int placements = zone.placements == null ? 0 : zone.placements.Length;
            for (int i = 0; i < placements; i++)
            {
                PlacementEntry pl = zone.placements[i];
                if (pl == null || string.IsNullOrEmpty(pl.id))
                {
                    errors.Add("分区 " + zone.id + " 第 " + i + " 个摆放点缺少 id");
                    continue;
                }
                if (!placementIds.Add(pl.id)) errors.Add("摆放点 id 重复：" + pl.id);
                totalPlacements++;
                PrefabEntry prefab;
                if (string.IsNullOrEmpty(pl.prefab_id) || !prefabMap.TryGetValue(pl.prefab_id, out prefab))
                {
                    errors.Add("摆放点 " + pl.id + " 引用未知 prefab：" + pl.prefab_id);
                    continue;
                }
                if (prefab.category == "展台") pedestals++;
                else if (prefab.category == "展柜") glasses++;
                else if (prefab.category == "电子屏") screens++;

                if (pl.position == null || pl.position.Length < 3)
                {
                    errors.Add("摆放点 " + pl.id + " 缺少 position");
                }
                else
                {
                    float halfX = zone.size[0] * 0.5f;
                    float halfZ = zone.size[2] * 0.5f;
                    if (Mathf.Abs(pl.position[0] - zone.center[0]) > halfX + 1e-3f ||
                        Mathf.Abs(pl.position[2] - zone.center[2]) > halfZ + 1e-3f)
                    {
                        errors.Add("摆放点 " + pl.id + " 超出分区 " + zone.id + " 边界");
                    }
                    if (pl.position[1] < 0f) errors.Add("摆放点 " + pl.id + " 的 y 不能为负");
                }
            }

            if (pedestals > zone.maxVisiblePedestals)
                errors.Add("分区 " + zone.id + " 展台数 " + pedestals + " 超出预算 " + zone.maxVisiblePedestals);
            if (glasses > zone.glassCases)
                errors.Add("分区 " + zone.id + " 展柜数 " + glasses + " 超出预算 " + zone.glassCases);
            if (screens > zone.screens)
                errors.Add("分区 " + zone.id + " 电子屏数 " + screens + " 超出预算 " + zone.screens);
            if (zone.keepAisleWidth < 1.2f)
                errors.Add("分区 " + zone.id + " 通道宽度不足 1.2m");
        }

        foreach (string expected in ExpectedZoneIds)
        {
            if (!zoneIds.Contains(expected)) errors.Add("缺少分区：" + expected);
        }
        if (totalPlacements != 47)
            errors.Add("摆放点总数应为 47，实际 " + totalPlacements);

        return errors.Count == 0;
    }

    // ------------------------------------------------------------------ 共享材质与灯光（阶段 2）

    static bool LoadSharedMaterials(IEnumerable<PrefabEntry> prefabs, out Dictionary<string, Material> materials, out List<string> missing)
    {
        materials = new Dictionary<string, Material>(StringComparer.Ordinal);
        missing = new List<string>();
        foreach (PrefabEntry prefab in prefabs)
        {
            if (prefab == null || string.IsNullOrEmpty(prefab.shared_material)) continue;
            if (materials.ContainsKey(prefab.shared_material)) continue;
            string assetPath = MaterialDirectory + "/" + prefab.shared_material + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                missing.Add(assetPath);
                continue;
            }
            materials[prefab.shared_material] = material;
        }
        return missing.Count == 0 && materials.Count > 0;
    }

    static int BuildInteriorLights(GameObject root, LayoutFile layout)
    {
        if (root == null || layout == null || layout.zones == null) return 0;
        int created = 0;
        foreach (ZoneEntry zone in layout.zones)
        {
            if (created >= MaxRealtimeLights) break;
            if (zone == null || zone.center == null || zone.center.Length < 3) continue;
            if (zone.maxRealtimeLights <= 0) continue;

            bool cool = created == 0;
            GameObject lightGo = new GameObject(cool ? "Light_Interior_Cool" : "Light_Interior_Warm");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.position = new Vector3(zone.center[0], zone.center[1] + 3.2f, zone.center[2]);
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = cool ? new Color(0.86f, 0.92f, 1.0f) : new Color(1.0f, 0.84f, 0.64f);
            light.intensity = cool ? 0.9f : 1.0f;
            light.range = 16f;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
            light.bounceIntensity = 0f;
            created++;
        }
        return created;
    }

    static int BuildEmissiveStrips(GameObject root, LayoutFile layout, Dictionary<string, Material> sharedMaterials)
    {
        if (root == null || layout == null || layout.zones == null) return 0;
        Material stripMaterial;
        if (!sharedMaterials.TryGetValue("M_Int_LightStrip", out stripMaterial) || stripMaterial == null) return 0;

        int created = 0;
        foreach (ZoneEntry zone in layout.zones)
        {
            if (zone == null || zone.center == null || zone.center.Length < 3 || zone.size == null || zone.size.Length < 3) continue;
            GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = "EmissiveStrip_" + zone.id;
            Collider col = strip.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            float width = Mathf.Clamp(zone.size[0] * 0.35f, 2.2f, 5.0f);
            strip.transform.localScale = new Vector3(width, 0.08f, 0.14f);
            strip.transform.SetParent(root.transform, false);
            strip.transform.position = new Vector3(zone.center[0], 3.0f, zone.center[2]);
            Renderer r = strip.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = stripMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            GameObjectUtility.SetStaticEditorFlags(strip,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            created++;
        }
        return created;
    }

    // ------------------------------------------------------------------ 占位可视体（组合式轻量低模）

    static Vector3 ComputeVisualLocalPosition(PrefabEntry prefab)
    {
        if (prefab == null) return new Vector3(0f, InteriorFloorY, 0f);
        switch (prefab.id)
        {
            case "signage_hanging":
                return new Vector3(0f, InteriorFloorY + 3.35f, 0f);
            case "lighting_strip_emissive":
                return new Vector3(0f, InteriorFloorY + 4.95f, 0f);
            case "screen_static_poster":
                return new Vector3(0f, InteriorFloorY + 1.55f, 0f);
            default:
                return new Vector3(0f, InteriorFloorY, 0f);
        }
    }

    static Material Mat(Dictionary<string, Material> mats, string key)
    {
        Material m = null;
        if (mats != null && !string.IsNullOrEmpty(key)) mats.TryGetValue(key, out m);
        return m;
    }

    static void MarkStatic(GameObject go)
    {
        if (go == null) return;
        GameObjectUtility.SetStaticEditorFlags(go,
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
    }

    static GameObject NewGroup(Transform parent, string name, Vector3 localPos, float yaw = 0f)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one;
        return go;
    }

    static GameObject AddBox(Transform parent, string name, Vector3 center, Vector3 size, Material mat,
        float eulerX = 0f, float eulerY = 0f, float eulerZ = 0f)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Collider col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.transform.localRotation = Quaternion.Euler(eulerX, eulerY, eulerZ);
        go.transform.localScale = size;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        MarkStatic(go);
        return go;
    }

    static GameObject AddCylinder(Transform parent, string name, Vector3 bottomCenter, float diameter, float height, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Collider col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = bottomCenter + new Vector3(0f, height * 0.5f, 0f);
        go.transform.localRotation = Quaternion.identity;
        // Unity Cylinder 默认高 2、直径 1：y 缩放 = height / 2。
        go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        MarkStatic(go);
        return go;
    }

    static GameObject AddSphere(Transform parent, string name, Vector3 center, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Collider col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = size;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        MarkStatic(go);
        return go;
    }

    static void AddVase(Transform parent, string name, Vector3 basePos, float h, Material body, Material accent)
    {
        GameObject g = NewGroup(parent, name, basePos);
        AddCylinder(g.transform, "Foot", Vector3.zero, h * 0.34f, h * 0.10f, accent);
        AddCylinder(g.transform, "Body", new Vector3(0f, h * 0.10f, 0f), h * 0.56f, h * 0.50f, body);
        AddSphere(g.transform, "Shoulder", new Vector3(0f, h * 0.58f, 0f), new Vector3(h * 0.60f, h * 0.28f, h * 0.60f), body);
        AddCylinder(g.transform, "Neck", new Vector3(0f, h * 0.70f, 0f), h * 0.20f, h * 0.24f, body);
        AddCylinder(g.transform, "Rim", new Vector3(0f, h * 0.94f, 0f), h * 0.30f, h * 0.05f, accent);
    }

    static void AddJar(Transform parent, string name, Vector3 basePos, float h, Material body, Material accent)
    {
        GameObject g = NewGroup(parent, name, basePos);
        AddCylinder(g.transform, "Foot", Vector3.zero, h * 0.46f, h * 0.12f, accent);
        AddSphere(g.transform, "Belly", new Vector3(0f, h * 0.40f, 0f), new Vector3(h * 0.92f, h * 0.62f, h * 0.92f), body);
        AddCylinder(g.transform, "Mouth", new Vector3(0f, h * 0.68f, 0f), h * 0.34f, h * 0.18f, body);
        AddCylinder(g.transform, "Rim", new Vector3(0f, h * 0.86f, 0f), h * 0.42f, h * 0.06f, accent);
    }

    static void AddSlatPanel(Transform parent, string name, Vector3 bottomCenter, float width, float height,
        float yaw, Material slatMat, Material frameMat)
    {
        GameObject g = NewGroup(parent, name, bottomCenter, yaw);
        Transform t = g.transform;
        AddBox(t, "RailBottom", new Vector3(0f, 0.06f, 0f), new Vector3(width, 0.12f, 0.12f), frameMat);
        AddBox(t, "RailTop", new Vector3(0f, height - 0.06f, 0f), new Vector3(width, 0.12f, 0.12f), frameMat);
        AddBox(t, "RailMid", new Vector3(0f, height * 0.52f, 0f), new Vector3(width, 0.06f, 0.10f), frameMat);
        int count = Mathf.Max(3, Mathf.FloorToInt(width / 0.24f));
        float step = width / count;
        for (int i = 0; i < count; i++)
        {
            float x = -width * 0.5f + step * (i + 0.5f);
            AddBox(t, "Slat_" + i, new Vector3(x, height * 0.5f, 0f),
                new Vector3(0.085f, height - 0.24f, 0.075f), slatMat);
        }
    }

    static void AddPlanterProp(Transform parent, string name, Vector3 floorPos, float scale,
        Material concrete, Material wood, Material planter)
    {
        GameObject g = NewGroup(parent, name, floorPos);
        Transform t = g.transform;
        AddBox(t, "PlanterBox", new Vector3(0f, 0.28f * scale, 0f), new Vector3(0.90f, 0.56f, 0.90f) * scale, concrete);
        AddBox(t, "Rim", new Vector3(0f, 0.58f * scale, 0f), new Vector3(0.98f, 0.08f, 0.98f) * scale, wood);
        AddBox(t, "Soil", new Vector3(0f, 0.635f * scale, 0f), new Vector3(0.80f, 0.03f, 0.80f) * scale, planter);
        float[] ox = { -0.20f, 0.16f, -0.05f, 0.24f, -0.25f, 0.06f, 0.19f };
        float[] oz = { -0.18f, 0.14f, 0.22f, -0.20f, 0.10f, -0.24f, 0.02f };
        float[] hh = { 1.45f, 1.78f, 1.25f, 1.62f, 1.15f, 1.88f, 1.38f };
        for (int i = 0; i < ox.Length; i++)
        {
            Vector3 b = new Vector3(ox[i] * scale, 0.63f * scale, oz[i] * scale);
            AddCylinder(t, "Bamboo_" + i, b, 0.042f * scale, hh[i] * scale, planter);
            AddBox(t, "Leaf_" + i, new Vector3(ox[i] * scale + 0.10f * scale, (0.63f + hh[i] * 0.78f) * scale, oz[i] * scale),
                new Vector3(0.42f, 0.018f, 0.10f) * scale, planter, 0f, 20f + i * 27f, 14f);
            AddBox(t, "LeafB_" + i, new Vector3(ox[i] * scale - 0.09f * scale, (0.63f + hh[i] * 0.66f) * scale, oz[i] * scale),
                new Vector3(0.34f, 0.016f, 0.09f) * scale, planter, 0f, -35f + i * 19f, -12f);
        }
    }

    static GameObject BuildPlaceholderVisual(PrefabEntry prefab, Dictionary<string, Material> mats, Material fallback)
    {
        GameObject root = new GameObject("Visual");
        if (prefab == null) return root;
        Transform t = root.transform;
        Material concrete = Mat(mats, "M_Int_ConcreteBamboo") ?? fallback;
        Material wapan = Mat(mats, "M_Int_WapanWall") ?? concrete;
        Material wood = Mat(mats, "M_Int_Wood") ?? concrete;
        Material pedestal = Mat(mats, "M_Int_Pedestal") ?? concrete;
        Material glass = Mat(mats, "M_Int_GlassCase") ?? fallback;
        Material planter = Mat(mats, "M_Int_Planter") ?? concrete;
        Material sign = Mat(mats, "M_Int_Sign") ?? pedestal;
        Material light = Mat(mats, "M_Int_LightStrip") ?? sign;
        Material poster = Mat(mats, "M_Int_ScreenPoster") ?? sign;

        switch (prefab.id)
        {
            case "pedestal_standard":
                AddBox(t, "Plinth", new Vector3(0f, 0.05f, 0f), new Vector3(0.94f, 0.10f, 0.94f), pedestal);
                AddBox(t, "Body", new Vector3(0f, 0.44f, 0f), new Vector3(0.74f, 0.68f, 0.74f), pedestal);
                AddBox(t, "Reveal", new Vector3(0f, 0.795f, 0f), new Vector3(0.78f, 0.025f, 0.78f), light);
                AddBox(t, "Cap", new Vector3(0f, 0.84f, 0f), new Vector3(0.90f, 0.08f, 0.90f), concrete);
                AddBox(t, "Label", new Vector3(0f, 0.47f, 0.372f), new Vector3(0.46f, 0.16f, 0.012f), sign);
                break;

            case "pedestal_sloped":
                AddBox(t, "Plinth", new Vector3(0f, 0.05f, 0f), new Vector3(0.94f, 0.10f, 0.94f), pedestal);
                AddBox(t, "Body", new Vector3(0f, 0.42f, 0f), new Vector3(0.74f, 0.64f, 0.74f), pedestal);
                AddBox(t, "Reveal", new Vector3(0f, 0.755f, 0f), new Vector3(0.78f, 0.025f, 0.78f), light);
                AddBox(t, "SlopedCap", new Vector3(0f, 0.79f, 0f), new Vector3(0.84f, 0.06f, 0.72f), concrete, 18f, 0f, 0f);
                AddBox(t, "FrontLip", new Vector3(0f, 0.72f, 0.34f), new Vector3(0.78f, 0.06f, 0.06f), wood);
                AddBox(t, "Label", new Vector3(0f, 0.45f, 0.372f), new Vector3(0.46f, 0.16f, 0.012f), sign);
                break;

            case "pedestal_sandbox":
                AddBox(t, "Base", new Vector3(0f, 0.10f, 0f), new Vector3(1.50f, 0.20f, 1.02f), pedestal);
                AddBox(t, "Body", new Vector3(0f, 0.45f, 0f), new Vector3(1.36f, 0.50f, 0.90f), wood);
                AddBox(t, "Reveal", new Vector3(0f, 0.705f, 0f), new Vector3(1.38f, 0.020f, 0.92f), light);
                AddBox(t, "Top", new Vector3(0f, 0.73f, 0f), new Vector3(1.44f, 0.06f, 0.96f), concrete);
                AddBox(t, "MapBoard", new Vector3(0f, 0.775f, 0f), new Vector3(1.20f, 0.035f, 0.74f), wapan);
                AddBox(t, "Model_A", new Vector3(-0.36f, 0.85f, -0.12f), new Vector3(0.22f, 0.14f, 0.18f), wood);
                AddBox(t, "Model_B", new Vector3(0.02f, 0.83f, 0.08f), new Vector3(0.16f, 0.10f, 0.24f), pedestal);
                AddBox(t, "Model_C", new Vector3(0.36f, 0.86f, -0.06f), new Vector3(0.24f, 0.15f, 0.16f), wood);
                AddBox(t, "Model_D", new Vector3(0.12f, 0.81f, -0.22f), new Vector3(0.12f, 0.06f, 0.12f), concrete);
                break;

            case "case_glass_independent":
                AddBox(t, "Plinth", new Vector3(0f, 0.04f, 0f), new Vector3(0.96f, 0.08f, 0.96f), concrete);
                AddBox(t, "Base", new Vector3(0f, 0.34f, 0f), new Vector3(0.86f, 0.60f, 0.86f), pedestal);
                AddBox(t, "Glass", new Vector3(0f, 1.16f, 0f), new Vector3(0.72f, 1.06f, 0.72f), glass);
                AddBox(t, "Shelf", new Vector3(0f, 0.68f, 0f), new Vector3(0.66f, 0.04f, 0.66f), wood);
                AddBox(t, "LightTop", new Vector3(0f, 1.64f, 0f), new Vector3(0.66f, 0.025f, 0.66f), light);
                AddBox(t, "Cap", new Vector3(0f, 1.72f, 0f), new Vector3(0.84f, 0.06f, 0.84f), pedestal);
                AddBox(t, "BackPanel", new Vector3(0f, 1.18f, -0.30f), new Vector3(0.68f, 0.90f, 0.04f), sign);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        AddBox(t, "Post", new Vector3(sx * 0.36f, 1.16f, sz * 0.36f), new Vector3(0.045f, 1.06f, 0.045f), wood);
                AddVase(t, "Artifact_A", new Vector3(0f, 0.70f, 0f), 0.46f, concrete, wood);
                AddPlaqueHelper(t, "Plaque", new Vector3(0f, 0.71f, 0.28f), 0.30f, sign, concrete);
                break;

            case "case_long":
                AddBox(t, "Plinth", new Vector3(0f, 0.04f, 0f), new Vector3(2.48f, 0.08f, 0.76f), concrete);
                AddBox(t, "Base", new Vector3(0f, 0.34f, 0f), new Vector3(2.40f, 0.60f, 0.68f), pedestal);
                AddBox(t, "Shelf", new Vector3(0f, 0.68f, 0f), new Vector3(2.08f, 0.04f, 0.44f), wood);
                AddBox(t, "Glass", new Vector3(0f, 1.02f, 0f), new Vector3(2.16f, 0.62f, 0.50f), glass);
                AddBox(t, "LightTop", new Vector3(0f, 1.30f, 0f), new Vector3(2.08f, 0.025f, 0.44f), light);
                AddBox(t, "Cap", new Vector3(0f, 1.37f, 0f), new Vector3(2.44f, 0.07f, 0.72f), pedestal);
                AddBox(t, "BackPanel", new Vector3(0f, 1.02f, -0.20f), new Vector3(2.08f, 0.50f, 0.035f), sign);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        AddBox(t, "Post", new Vector3(sx * 1.08f, 1.02f, sz * 0.25f), new Vector3(0.045f, 0.62f, 0.045f), wood);
                AddVase(t, "Artifact_A", new Vector3(-0.66f, 0.70f, 0f), 0.38f, concrete, wood);
                AddJar(t, "Artifact_B", new Vector3(0f, 0.70f, 0f), 0.30f, pedestal, wood);
                AddVase(t, "Artifact_C", new Vector3(0.66f, 0.70f, 0f), 0.32f, concrete, pedestal);
                break;

            case "wapan_wall_segment":
                AddBox(t, "Base", new Vector3(0f, 0.07f, 0f), new Vector3(3.50f, 0.14f, 0.30f), pedestal);
                AddBox(t, "Core", new Vector3(0f, 1.25f, 0f), new Vector3(3.10f, 2.35f, 0.16f), wapan);
                AddBox(t, "PilasterL", new Vector3(-1.55f, 1.30f, 0f), new Vector3(0.32f, 2.60f, 0.26f), concrete);
                AddBox(t, "PilasterR", new Vector3(1.55f, 1.30f, 0f), new Vector3(0.32f, 2.60f, 0.26f), concrete);
                AddBox(t, "TopBeam", new Vector3(0f, 2.56f, 0f), new Vector3(3.50f, 0.20f, 0.30f), concrete);
                AddBox(t, "Reveal", new Vector3(0f, 2.42f, 0f), new Vector3(2.78f, 0.035f, 0.20f), light);
                AddBox(t, "Patch_A", new Vector3(-0.72f, 1.78f, 0.095f), new Vector3(0.46f, 0.22f, 0.035f), concrete);
                AddBox(t, "Patch_B", new Vector3(0.42f, 1.24f, 0.095f), new Vector3(0.58f, 0.20f, 0.035f), pedestal);
                AddBox(t, "Patch_C", new Vector3(-0.18f, 0.72f, -0.095f), new Vector3(0.72f, 0.24f, 0.035f), concrete);
                break;

            case "bamboo_concrete_column":
                AddBox(t, "Base", new Vector3(0f, 0.07f, 0f), new Vector3(0.66f, 0.14f, 0.66f), concrete);
                AddBox(t, "Plinth", new Vector3(0f, 0.17f, 0f), new Vector3(0.54f, 0.06f, 0.54f), pedestal);
                AddCylinder(t, "Shaft", new Vector3(0f, 0.20f, 0f), 0.42f, 3.00f, concrete);
                AddCylinder(t, "Band", new Vector3(0f, 2.66f, 0f), 0.48f, 0.07f, wood);
                AddBox(t, "CapTrim", new Vector3(0f, 3.15f, 0f), new Vector3(0.56f, 0.035f, 0.56f), wood);
                AddBox(t, "Capital", new Vector3(0f, 3.24f, 0f), new Vector3(0.64f, 0.16f, 0.64f), concrete);
                break;

            case "bench_wood":
                AddBox(t, "SupportL", new Vector3(-0.70f, 0.18f, 0f), new Vector3(0.10f, 0.36f, 0.50f), pedestal);
                AddBox(t, "SupportR", new Vector3(0.70f, 0.18f, 0f), new Vector3(0.10f, 0.36f, 0.50f), pedestal);
                AddBox(t, "Stretcher", new Vector3(0f, 0.20f, 0f), new Vector3(1.45f, 0.06f, 0.08f), wood);
                AddBox(t, "SeatBack", new Vector3(0f, 0.43f, -0.17f), new Vector3(1.80f, 0.055f, 0.135f), wood);
                AddBox(t, "SeatMid", new Vector3(0f, 0.43f, 0f), new Vector3(1.80f, 0.055f, 0.135f), wood);
                AddBox(t, "SeatFront", new Vector3(0f, 0.43f, 0.17f), new Vector3(1.80f, 0.055f, 0.135f), wood);
                break;

            case "planter_bamboo":
                AddPlanterProp(t, "Planter", Vector3.zero, 1f, concrete, wood, planter);
                break;

            case "theme_wall_panel":
                AddBox(t, "Back", new Vector3(0f, 1.32f, 0f), new Vector3(3.24f, 2.64f, 0.12f), concrete);
                AddBox(t, "Face", new Vector3(0f, 1.36f, 0.075f), new Vector3(2.82f, 2.10f, 0.035f), sign);
                AddBox(t, "FaceBack", new Vector3(0f, 1.36f, -0.075f), new Vector3(2.82f, 2.10f, 0.035f), sign);
                AddBox(t, "TopFrame", new Vector3(0f, 2.53f, 0f), new Vector3(3.30f, 0.12f, 0.20f), wood);
                AddBox(t, "BottomFrame", new Vector3(0f, 0.12f, 0f), new Vector3(3.30f, 0.12f, 0.20f), wood);
                AddBox(t, "SideL", new Vector3(-1.58f, 1.32f, 0f), new Vector3(0.12f, 2.64f, 0.20f), wood);
                AddBox(t, "SideR", new Vector3(1.58f, 1.32f, 0f), new Vector3(0.12f, 2.64f, 0.20f), wood);
                AddBox(t, "TitleBar", new Vector3(0f, 2.18f, 0.105f), new Vector3(2.10f, 0.055f, 0.025f), light);
                AddBox(t, "Info_A", new Vector3(0f, 1.68f, 0.105f), new Vector3(1.82f, 0.045f, 0.02f), concrete);
                AddBox(t, "Info_B", new Vector3(0f, 1.48f, 0.105f), new Vector3(1.56f, 0.045f, 0.02f), concrete);
                AddBox(t, "Info_C", new Vector3(0f, 1.28f, 0.105f), new Vector3(1.30f, 0.045f, 0.02f), concrete);
                AddBox(t, "TitleBarBack", new Vector3(0f, 2.18f, -0.105f), new Vector3(2.10f, 0.055f, 0.025f), light);
                break;

            case "signage_hanging":
                AddBox(t, "Board", Vector3.zero, new Vector3(1.40f, 0.42f, 0.07f), sign);
                AddBox(t, "TrimTop", new Vector3(0f, 0.22f, 0f), new Vector3(1.46f, 0.035f, 0.09f), wood);
                AddBox(t, "TrimBottom", new Vector3(0f, -0.22f, 0f), new Vector3(1.46f, 0.035f, 0.09f), wood);
                AddBox(t, "TrimL", new Vector3(-0.71f, 0f, 0f), new Vector3(0.03f, 0.44f, 0.09f), wood);
                AddBox(t, "TrimR", new Vector3(0.71f, 0f, 0f), new Vector3(0.03f, 0.44f, 0.09f), wood);
                AddBox(t, "Accent", new Vector3(0f, 0.13f, 0.04f), new Vector3(1.10f, 0.025f, 0.015f), light);
                AddCylinder(t, "RodL", new Vector3(-0.48f, 0.22f, 0f), 0.022f, 2.10f, wood);
                AddCylinder(t, "RodR", new Vector3(0.48f, 0.22f, 0f), 0.022f, 2.10f, wood);
                AddBox(t, "CeilPlate", new Vector3(0f, 2.34f, 0f), new Vector3(0.16f, 0.035f, 0.16f), wood);
                break;

            case "lighting_strip_emissive":
                AddBox(t, "Housing", Vector3.zero, new Vector3(1.95f, 0.09f, 0.20f), sign);
                AddBox(t, "Glow", new Vector3(0f, -0.045f, 0f), new Vector3(1.82f, 0.045f, 0.12f), light);
                AddCylinder(t, "RodL", new Vector3(-0.72f, 0.045f, 0f), 0.02f, 0.72f, wood);
                AddCylinder(t, "RodR", new Vector3(0.72f, 0.045f, 0f), 0.02f, 0.72f, wood);
                break;

            case "screen_static_poster":
                AddBox(t, "Frame", Vector3.zero, new Vector3(1.62f, 1.02f, 0.10f), sign);
                AddBox(t, "PosterFront", new Vector3(0f, 0f, 0.058f), new Vector3(1.48f, 0.86f, 0.025f), poster);
                AddBox(t, "PosterBack", new Vector3(0f, 0f, -0.058f), new Vector3(1.48f, 0.86f, 0.025f), poster);
                AddBox(t, "Accent", new Vector3(0f, 0.46f, 0f), new Vector3(1.32f, 0.025f, 0.125f), light);
                break;

            default:
                AddBox(t, "Fallback", new Vector3(0f, 0.25f, 0f), new Vector3(0.5f, 0.5f, 0.5f), fallback);
                break;
        }
        return root;
    }

    static void AddPlaqueHelper(Transform parent, string name, Vector3 center, float width, Material sign, Material trim)
    {
        GameObject g = NewGroup(parent, name, center);
        AddBox(g.transform, "Plate", Vector3.zero, new Vector3(width, width * 0.55f, 0.035f), sign, -32f, 0f, 0f);
        AddBox(g.transform, "Trim", new Vector3(0f, -width * 0.28f, 0.02f), new Vector3(width * 0.8f, 0.025f, 0.05f), trim, -32f, 0f, 0f);
    }

    // ------------------------------------------------------------------ 常驻氛围陈设（填补大厅与侧翼的空旷感）

    static int BuildAtmosphereFill(GameObject root, Dictionary<string, Material> mats)
    {
        if (root == null) return 0;
        Material concrete = Mat(mats, "M_Int_ConcreteBamboo");
        Material wapan = Mat(mats, "M_Int_WapanWall") ?? concrete;
        Material wood = Mat(mats, "M_Int_Wood") ?? concrete;
        Material pedestal = Mat(mats, "M_Int_Pedestal") ?? concrete;
        Material planter = Mat(mats, "M_Int_Planter") ?? concrete;
        Material sign = Mat(mats, "M_Int_Sign") ?? pedestal;
        Material light = Mat(mats, "M_Int_LightStrip") ?? sign;
        Material poster = Mat(mats, "M_Int_ScreenPoster") ?? sign;

        float f = InteriorFloorY;
        GameObject fill = NewGroup(root.transform, "AtmosphereFill", Vector3.zero, 0f);
        Transform t = fill.transform;

        // 1) 入口大厅：悬浮梁格 + 四条洗墙线性灯
        float[] archBeamZ = { -61.2f, -59.2f, -57.2f, -55.2f, -53.2f, -51.2f };
        for (int i = 0; i < archBeamZ.Length; i++)
            AddBox(t, "ArchBeam_" + i, new Vector3(0f, 4.95f, archBeamZ[i]), new Vector3(26.4f, 0.20f, 0.20f), wood);
        float[] archBeamX = { -9f, -4.5f, 0f, 4.5f, 9f };
        for (int i = 0; i < archBeamX.Length; i++)
            AddBox(t, "ArchLongBeam_" + i, new Vector3(archBeamX[i], 5.09f, -56.2f), new Vector3(0.18f, 0.18f, 11.4f), concrete);
        float[] archStripX = { -9f, -3f, 3f, 9f };
        for (int i = 0; i < archStripX.Length; i++)
        {
            float x = archStripX[i];
            AddBox(t, "ArchLightHousing_" + i, new Vector3(x, 4.68f, -56.2f), new Vector3(0.16f, 0.10f, 10.2f), sign);
            AddBox(t, "ArchLightGlow_" + i, new Vector3(x, 4.615f, -56.2f), new Vector3(0.07f, 0.04f, 9.9f), light);
            float[] rodZ = { -60.4f, -57.4f, -54.4f, -51.4f };
            for (int j = 0; j < rodZ.Length; j++)
                AddBox(t, "ArchLightRod_" + i + "_" + j, new Vector3(x, 4.82f, rodZ[j]), new Vector3(0.025f, 0.36f, 0.025f), wood);
        }

        // 2) 入口大厅两侧：混凝土壁柱 + 木格栅墙（只占入口近端，留出侧翼通道）
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 13.55f;
            float[] pz = { -61.8f, -59.3f, -57.0f, -50.3f };
            for (int i = 0; i < pz.Length; i++)
            {
                AddBox(t, "ArchPilaster_" + side + "_" + i, new Vector3(x, f + 2.60f, pz[i]), new Vector3(0.34f, 5.2f, 0.40f), concrete);
                AddBox(t, "ArchPilasterBase_" + side + "_" + i, new Vector3(x, f + 0.14f, pz[i]), new Vector3(0.42f, 0.28f, 0.50f), pedestal);
                AddBox(t, "ArchPilasterCap_" + side + "_" + i, new Vector3(x, f + 5.26f, pz[i]), new Vector3(0.44f, 0.18f, 0.50f), wood);
            }
            AddSlatPanel(t, "ArchSlatA_" + side, new Vector3(side * 13.68f, f, -60.55f), 2.15f, 4.4f, 90f, wood, concrete);
            AddSlatPanel(t, "ArchSlatB_" + side, new Vector3(side * 13.68f, f, -58.15f), 1.90f, 4.4f, 90f, wood, concrete);
        }

        // 3) 入口内侧：两座接待/导览台、两盆竹子、一对入口门柱
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject desk = NewGroup(t, "InfoDesk_" + side, new Vector3(side * 8.0f, f, -53.8f), 0f);
            Transform d = desk.transform;
            AddBox(d, "Body", new Vector3(0f, 0.43f, 0f), new Vector3(2.0f, 0.86f, 0.60f), wood);
            AddBox(d, "Plinth", new Vector3(0f, 0.06f, 0f), new Vector3(2.12f, 0.12f, 0.70f), pedestal);
            AddBox(d, "Top", new Vector3(0f, 0.89f, 0f), new Vector3(2.12f, 0.06f, 0.72f), concrete);
            AddBox(d, "FrontPanel", new Vector3(0f, 0.49f, -0.315f), new Vector3(1.74f, 0.46f, 0.025f), sign);
            AddBox(d, "FrontAccent", new Vector3(0f, 0.71f, -0.335f), new Vector3(1.50f, 0.03f, 0.015f), light);
            AddBox(d, "DeskSign", new Vector3(side * -0.42f, 1.12f, -0.06f), new Vector3(0.62f, 0.34f, 0.05f), sign);
            AddBox(d, "DeskSignAccent", new Vector3(side * -0.42f, 1.05f, -0.09f), new Vector3(0.50f, 0.025f, 0.015f), light);
            AddCylinder(d, "LampBase", new Vector3(0.55f, 0.92f, 0.05f), 0.16f, 0.03f, pedestal);
            AddCylinder(d, "LampStem", new Vector3(0.55f, 0.95f, 0.05f), 0.025f, 0.24f, wood);
            AddCylinder(d, "LampGlow", new Vector3(0.55f, 1.19f, 0.05f), 0.18f, 0.045f, light);
            AddBox(d, "Leaflet_A", new Vector3(0.05f, 0.945f, 0.12f), new Vector3(0.34f, 0.03f, 0.24f), poster);
            AddBox(d, "Leaflet_B", new Vector3(0.08f, 0.975f, 0.10f), new Vector3(0.30f, 0.025f, 0.21f), concrete);

            AddPlanterProp(t, "EntryPlanter_" + side, new Vector3(side * 5.6f, f, -61.3f), 1f, concrete, wood, planter);

            float px = side * 4.8f;
            AddBox(t, "EntryPylon_" + side, new Vector3(px, f + 2.1f, -62.3f), new Vector3(0.34f, 4.2f, 0.34f), concrete);
            AddBox(t, "EntryPylonBase_" + side, new Vector3(px, f + 0.15f, -62.3f), new Vector3(0.48f, 0.30f, 0.48f), pedestal);
            AddBox(t, "EntryPylonSlot_" + side, new Vector3(px - side * 0.18f, f + 2.2f, -62.3f), new Vector3(0.02f, 2.8f, 0.10f), light);
        }

        // 4) 四周外墙墙裙、压顶与混凝土壁柱（西翼/东翼）
        AddBox(t, "WestWallBase", new Vector3(-29.42f, f + 0.58f, -42f), new Vector3(0.14f, 1.16f, 40f), pedestal);
        AddBox(t, "WestWallCap", new Vector3(-29.34f, f + 1.18f, -42f), new Vector3(0.20f, 0.08f, 40f), wood);
        AddBox(t, "WestWallTrimHi", new Vector3(-29.42f, f + 4.35f, -42f), new Vector3(0.12f, 0.10f, 40f), wood);
        float[] westPilZ = { -60.2f, -55.2f, -48.2f, -43.2f, -37.4f, -27.2f, -23.2f };
        for (int i = 0; i < westPilZ.Length; i++)
        {
            AddBox(t, "WestPilaster_" + i, new Vector3(-29.30f, f + 2.45f, westPilZ[i]), new Vector3(0.30f, 4.9f, 0.36f), concrete);
            AddBox(t, "WestPilBase_" + i, new Vector3(-29.30f, f + 0.16f, westPilZ[i]), new Vector3(0.38f, 0.32f, 0.44f), pedestal);
        }
        AddBox(t, "EastWallBase", new Vector3(13.42f, f + 0.58f, -32f), new Vector3(0.14f, 1.16f, 36f), pedestal);
        AddBox(t, "EastWallCap", new Vector3(13.34f, f + 1.18f, -32f), new Vector3(0.20f, 0.08f, 36f), wood);
        AddBox(t, "EastWallTrimHi", new Vector3(13.42f, f + 4.35f, -32f), new Vector3(0.12f, 0.10f, 36f), wood);
        float[] eastPilZ = { -48.6f, -44.4f, -35.2f, -30.0f, -25.4f, -21.0f, -17.2f };
        for (int i = 0; i < eastPilZ.Length; i++)
        {
            AddBox(t, "EastPilaster_" + i, new Vector3(13.30f, f + 2.45f, eastPilZ[i]), new Vector3(0.30f, 4.9f, 0.36f), concrete);
            AddBox(t, "EastPilBase_" + i, new Vector3(13.30f, f + 0.16f, eastPilZ[i]), new Vector3(0.38f, 0.32f, 0.44f), pedestal);
        }

        // 5) 墙面壁龛展陈（西墙 3 组、东墙 3 组，填补大面空墙）
        AddWallNiche(t, "WestNiche_A", new Vector3(-29.15f, f, -57.8f), 90f, concrete, pedestal, wood, sign, light);
        AddWallNiche(t, "WestNiche_B", new Vector3(-29.15f, f, -46.2f), 90f, concrete, pedestal, wood, sign, light);
        AddWallNiche(t, "WestNiche_C", new Vector3(-29.15f, f, -25.2f), 90f, concrete, pedestal, wood, sign, light);
        AddWallNiche(t, "EastNiche_A", new Vector3(13.15f, f, -42.6f), -90f, concrete, pedestal, wood, sign, light);
        AddWallNiche(t, "EastNiche_B", new Vector3(13.15f, f, -34.2f), -90f, concrete, pedestal, wood, sign, light);
        AddWallNiche(t, "EastNiche_C", new Vector3(13.15f, f, -24.2f), -90f, concrete, pedestal, wood, sign, light);

        // 6) 两翼顶部：悬浮梁格 + 线性灯带（压低高挑空白）
        float[] westCloudZ = { -59.5f, -56f, -52.5f, -49f, -45.5f, -42f, -38.5f, -35f, -31.5f, -28f, -24.5f };
        for (int i = 0; i < westCloudZ.Length; i++)
            AddBox(t, "WestCloudBeam_" + i, new Vector3(-19.2f, 5.20f, westCloudZ[i]), new Vector3(11.6f, 0.18f, 0.18f), wood);
        AddBox(t, "WestCloudLongBeam", new Vector3(-19.2f, 5.33f, -42f), new Vector3(0.18f, 0.18f, 36f), concrete);
        float[] westStripX = { -22.5f, -16.0f };
        for (int i = 0; i < westStripX.Length; i++)
            AddCloudStrip(t, "WestStrip_" + i, new Vector3(westStripX[i], 4.95f, -42f), 33f, 0f, sign, light, wood);

        float[] eastCloudZ = { -47.5f, -44f, -40.5f, -37f, -33.5f, -30f, -26.5f, -23f, -19.5f, -16.5f };
        for (int i = 0; i < eastCloudZ.Length; i++)
            AddBox(t, "EastCloudBeam_" + i, new Vector3(0f, 5.40f, eastCloudZ[i]), new Vector3(25.6f, 0.18f, 0.18f), wood);
        float[] eastLongX = { -8f, 0f, 8f };
        for (int i = 0; i < eastLongX.Length; i++)
            AddBox(t, "EastCloudLongBeam_" + i, new Vector3(eastLongX[i], 5.53f, -32f), new Vector3(0.18f, 0.18f, 33f), concrete);
        float[] eastStripX = { -9f, -3f, 3f, 9f };
        for (int i = 0; i < eastStripX.Length; i++)
            AddCloudStrip(t, "EastStrip_" + i, new Vector3(eastStripX[i], 5.12f, -32f), 31f, 0f, sign, light, wood);

        // 7) 吊灯（仅几何自发光，不新增实时灯）
        float[] pendantX = { -6.5f, 0f, 6.5f, -19f, -6f, 6f, -22.5f, -16f };
        float[] pendantZ = { -58f, -59f, -58f, -44f, -41f, -28f, -51f, -34f };
        for (int i = 0; i < pendantX.Length; i++)
            AddPendant(t, "Pendant_" + i, pendantX[i], pendantZ[i], 5.05f, sign, light, wood);

        // 8) 地面拼花导览线（无碰撞，略高于既有地面顶面，不改变可行走高度）
        float inlayY = f + 0.011f;
        AddBox(t, "FloorAxisLine", new Vector3(0f, inlayY, -39f), new Vector3(0.08f, 0.014f, 46f), pedestal);
        AddBox(t, "FloorArchL", new Vector3(-3.25f, inlayY, -56f), new Vector3(0.10f, 0.014f, 11.2f), pedestal);
        AddBox(t, "FloorArchR", new Vector3(3.25f, inlayY, -56f), new Vector3(0.10f, 0.014f, 11.2f), pedestal);
        AddBox(t, "FloorArchN", new Vector3(0f, inlayY, -50.6f), new Vector3(6.6f, 0.014f, 0.10f), pedestal);
        AddBox(t, "FloorArchS", new Vector3(0f, inlayY, -61.4f), new Vector3(6.6f, 0.014f, 0.10f), pedestal);
        AddBox(t, "FloorMedallion", new Vector3(0f, inlayY + 0.002f, -56f), new Vector3(1.30f, 0.014f, 1.30f), wood, 0f, 45f, 0f);
        AddBox(t, "FloorMedallionInner", new Vector3(0f, inlayY + 0.004f, -56f), new Vector3(0.74f, 0.014f, 0.74f), concrete, 0f, 45f, 0f);
        float[] dotX = { -3.25f, 3.25f, -3.25f, 3.25f };
        float[] dotZ = { -60.7f, -60.7f, -51.3f, -51.3f };
        for (int i = 0; i < dotX.Length; i++)
            AddBox(t, "FloorDot_" + i, new Vector3(dotX[i], inlayY + 0.006f, dotZ[i]), new Vector3(0.14f, 0.012f, 0.14f), light);

        // 9) 高处垂幅，增加入口大厅的层次与尺度
        float[] bannerX = { -8.8f, 8.8f, -8.8f, 8.8f };
        float[] bannerZ = { -58.2f, -58.2f, -53.2f, -53.2f };
        for (int i = 0; i < bannerX.Length; i++)
            AddBanner(t, "Banner_" + i, bannerX[i], bannerZ[i], 3.35f, poster, wood, concrete);

        return fill.GetComponentsInChildren<Renderer>().Length;
    }

    static void AddCloudStrip(Transform parent, string name, Vector3 center, float length, float yaw,
        Material housingMat, Material lightMat, Material rodMat)
    {
        GameObject g = NewGroup(parent, name, center, yaw);
        Transform t = g.transform;
        AddBox(t, "Housing", Vector3.zero, new Vector3(0.12f, 0.08f, length), housingMat);
        AddBox(t, "Glow", new Vector3(0f, -0.04f, 0f), new Vector3(0.06f, 0.035f, length - 0.6f), lightMat);
        int rods = Mathf.Max(2, Mathf.RoundToInt(length / 6f));
        for (int i = 0; i < rods; i++)
        {
            float z = -length * 0.5f + length * (i + 0.5f) / rods;
            AddBox(t, "Rod_" + i, new Vector3(0f, 0.14f, z), new Vector3(0.025f, 0.22f, 0.025f), rodMat);
        }
    }

    static void AddWallNiche(Transform parent, string name, Vector3 floorPos, float yaw,
        Material concrete, Material pedestal, Material wood, Material sign, Material light)
    {
        GameObject g = NewGroup(parent, name, floorPos, yaw);
        Transform t = g.transform;
        // 以壁龛背面为局部 z≈-0.10，向室内一侧（+Z）凸出约 0.42m
        AddBox(t, "BackSlab", new Vector3(0f, 1.42f, -0.08f), new Vector3(1.98f, 2.35f, 0.10f), concrete);
        AddBox(t, "InnerBack", new Vector3(0f, 1.55f, 0.00f), new Vector3(1.72f, 1.72f, 0.04f), sign);
        AddBox(t, "UprightL", new Vector3(-0.96f, 1.35f, 0.06f), new Vector3(0.14f, 2.50f, 0.36f), wood);
        AddBox(t, "UprightR", new Vector3(0.96f, 1.35f, 0.06f), new Vector3(0.14f, 2.50f, 0.36f), wood);
        AddBox(t, "Lintel", new Vector3(0f, 2.56f, 0.06f), new Vector3(2.06f, 0.16f, 0.44f), wood);
        AddBox(t, "BaseCabinet", new Vector3(0f, 0.42f, 0.10f), new Vector3(1.76f, 0.84f, 0.42f), pedestal);
        AddBox(t, "BaseCap", new Vector3(0f, 0.87f, 0.12f), new Vector3(1.88f, 0.06f, 0.50f), wood);
        AddBox(t, "Reveal", new Vector3(0f, 2.34f, 0.22f), new Vector3(1.60f, 0.035f, 0.06f), light);
        AddBox(t, "Label_A", new Vector3(-0.42f, 0.52f, 0.315f), new Vector3(0.60f, 0.06f, 0.012f), wood);
        AddBox(t, "Label_B", new Vector3(0.34f, 0.36f, 0.315f), new Vector3(0.42f, 0.04f, 0.012f), concrete);
        AddVase(t, "Vase_A", new Vector3(-0.48f, 0.90f, 0.10f), 0.62f, concrete, wood);
        AddJar(t, "Jar_B", new Vector3(0.02f, 0.90f, 0.10f), 0.36f, pedestal, wood);
        AddVase(t, "Vase_C", new Vector3(0.50f, 0.90f, 0.10f), 0.48f, concrete, pedestal);
    }

    static void AddPendant(Transform parent, string name, float x, float z, float ceilingY,
        Material shadeMat, Material lightMat, Material rodMat)
    {
        GameObject g = NewGroup(parent, name, new Vector3(x, 0f, z), 0f);
        Transform t = g.transform;
        float shadeBottom = 3.82f;
        AddCylinder(t, "Rod", new Vector3(0f, shadeBottom + 0.16f, 0f), 0.024f, Mathf.Max(0.2f, ceilingY - shadeBottom - 0.16f), rodMat);
        AddCylinder(t, "Shade", new Vector3(0f, shadeBottom, 0f), 0.30f, 0.16f, shadeMat);
        AddCylinder(t, "Glow", new Vector3(0f, shadeBottom - 0.025f, 0f), 0.20f, 0.03f, lightMat);
    }

    static void AddBanner(Transform parent, string name, float x, float z, float centerY,
        Material panelMat, Material frameMat, Material accentMat)
    {
        GameObject g = NewGroup(parent, name, new Vector3(x, centerY, z), 0f);
        Transform t = g.transform;
        AddBox(t, "Panel", Vector3.zero, new Vector3(0.95f, 2.35f, 0.035f), panelMat);
        AddBox(t, "TopRail", new Vector3(0f, 1.19f, 0f), new Vector3(1.05f, 0.07f, 0.07f), frameMat);
        AddBox(t, "BottomRail", new Vector3(0f, -1.19f, 0f), new Vector3(1.05f, 0.07f, 0.07f), frameMat);
        AddBox(t, "AccentFront", new Vector3(0f, 0.78f, 0.022f), new Vector3(0.62f, 0.035f, 0.012f), accentMat);
        AddCylinder(t, "RodL", new Vector3(-0.36f, 1.22f, 0f), 0.02f, 0.62f, frameMat);
        AddCylinder(t, "RodR", new Vector3(0.36f, 1.22f, 0f), 0.02f, 0.62f, frameMat);
    }

    // ------------------------------------------------------------------ V2 大改造：二层展厅 + 中庭/动线

    static GameObject V2Prop(Transform parent, string name, string prefabId, Vector3 floorPos, float yaw,
        Dictionary<string, Material> mats, float scale = 1f)
    {
        PrefabEntry prefab = new PrefabEntry { id = prefabId, shared_material = "M_Int_Pedestal" };
        GameObject go = BuildPlaceholderVisual(prefab, mats, Mat(mats, "M_Int_ConcreteBamboo"));
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = floorPos;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * scale;
        return go;
    }

    static void AddV2Lantern(Transform parent, string name, Vector3 center, Material shade, Material light, Material rod)
    {
        GameObject g = NewGroup(parent, name, center);
        Transform t = g.transform;
        AddCylinder(t, "Hang", new Vector3(0f, 0.29f, 0f), 0.025f, 0.34f, rod);
        AddCylinder(t, "CapTop", new Vector3(0f, 0.24f, 0f), 0.26f, 0.05f, rod);
        AddCylinder(t, "Shade", new Vector3(0f, -0.18f, 0f), 0.24f, 0.42f, shade);
        AddCylinder(t, "Glow", new Vector3(0f, -0.08f, 0f), 0.13f, 0.22f, light);
        AddCylinder(t, "Tassel", new Vector3(0f, -0.42f, 0f), 0.03f, 0.22f, rod);
    }

    static void AddV2ShopFront(Transform parent, string name, Vector3 floorPos, float yaw,
        Dictionary<string, Material> mats)
    {
        Material concrete = Mat(mats, "M_Int_ConcreteBamboo");
        Material wapan = Mat(mats, "M_Int_WapanWall");
        Material wood = Mat(mats, "M_Int_Wood");
        Material pedestal = Mat(mats, "M_Int_Pedestal");
        Material sign = Mat(mats, "M_Int_Sign");
        Material light = Mat(mats, "M_Int_LightStrip");

        GameObject g = NewGroup(parent, name, floorPos, yaw);
        Transform t = g.transform;
        AddBox(t, "Step", new Vector3(0f, 0.08f, 0.20f), new Vector3(4.00f, 0.16f, 1.35f), pedestal);
        AddBox(t, "BackWall", new Vector3(0f, 1.55f, -0.15f), new Vector3(3.60f, 3.00f, 0.18f), wapan);
        AddBox(t, "PostL", new Vector3(-1.74f, 1.55f, 0.22f), new Vector3(0.16f, 3.10f, 0.16f), wood);
        AddBox(t, "PostR", new Vector3(1.74f, 1.55f, 0.22f), new Vector3(0.16f, 3.10f, 0.16f), wood);
        AddSlatPanel(t, "DoorL", new Vector3(-0.82f, 0.17f, 0.16f), 1.42f, 2.35f, 0f, wood, pedestal);
        AddSlatPanel(t, "DoorR", new Vector3(0.82f, 0.17f, 0.16f), 1.42f, 2.35f, 0f, wood, pedestal);
        AddBox(t, "Lintel", new Vector3(0f, 2.72f, 0.22f), new Vector3(3.86f, 0.18f, 0.32f), wood);
        AddBox(t, "SignBoard", new Vector3(0f, 3.00f, 0.25f), new Vector3(2.85f, 0.50f, 0.10f), sign);
        AddBox(t, "SignAccent", new Vector3(0f, 3.00f, 0.31f), new Vector3(2.20f, 0.05f, 0.02f), light);
        AddBox(t, "SignTrimL", new Vector3(-1.46f, 3.00f, 0.25f), new Vector3(0.06f, 0.54f, 0.12f), wood);
        AddBox(t, "SignTrimR", new Vector3(1.46f, 3.00f, 0.25f), new Vector3(0.06f, 0.54f, 0.12f), wood);
        AddBox(t, "EaveRoof", new Vector3(0f, 3.35f, 0.25f), new Vector3(4.10f, 0.10f, 0.98f), wapan, 16f, 0f, 0f);
        AddBox(t, "EaveEdge", new Vector3(0f, 3.21f, 0.72f), new Vector3(4.14f, 0.10f, 0.12f), wood);
        AddBox(t, "Counter", new Vector3(0.86f, 0.52f, 0.86f), new Vector3(1.45f, 0.88f, 0.58f), wood);
        AddBox(t, "CounterTop", new Vector3(0.86f, 1.00f, 0.86f), new Vector3(1.56f, 0.08f, 0.68f), pedestal);
        AddJar(t, "GoodsJar", new Vector3(0.48f, 1.04f, 0.86f), 0.34f, concrete, wood);
        AddVase(t, "GoodsVase", new Vector3(1.05f, 1.04f, 0.86f), 0.42f, concrete, pedestal);
        AddV2Lantern(t, "LanternL", new Vector3(-1.48f, 2.32f, 0.58f), wapan, light, wood);
        AddV2Lantern(t, "LanternR", new Vector3(1.48f, 2.32f, 0.58f), wapan, light, wood);
        AddV2Rail(t, "CounterStool", new Vector3(0.0f, 0.16f, 1.28f), 2.7f, 0f, 0.52f, wood, wood);
    }

    static void AddV2Rail(Transform parent, string name, Vector3 floorPos, float width, float yaw,
        float height, Material rail, Material post)
    {
        GameObject g = NewGroup(parent, name, floorPos, yaw);
        Transform t = g.transform;
        int posts = Mathf.Max(2, Mathf.CeilToInt(width / 1.8f) + 1);
        for (int i = 0; i < posts; i++)
        {
            float x = -width * 0.5f + width * i / (posts - 1);
            AddBox(t, "Post_" + i, new Vector3(x, height * 0.5f, 0f), new Vector3(0.07f, height, 0.07f), post);
        }
        AddBox(t, "TopRail", new Vector3(0f, height + 0.04f, 0f), new Vector3(width + 0.1f, 0.08f, 0.10f), rail);
        AddBox(t, "MidRail", new Vector3(0f, height * 0.55f, 0f), new Vector3(width, 0.045f, 0.07f), rail);
        AddBox(t, "Kick", new Vector3(0f, 0.12f, 0f), new Vector3(width, 0.10f, 0.05f), post);
    }

    static void AddV2PortalFrame(Transform parent, string name, Vector3 floorPos, float yaw, float width,
        float height, Dictionary<string, Material> mats)
    {
        Material concrete = Mat(mats, "M_Int_ConcreteBamboo");
        Material wood = Mat(mats, "M_Int_Wood");
        Material pedestal = Mat(mats, "M_Int_Pedestal");
        Material sign = Mat(mats, "M_Int_Sign");
        Material light = Mat(mats, "M_Int_LightStrip");

        GameObject g = NewGroup(parent, name, floorPos, yaw);
        Transform t = g.transform;
        AddBox(t, "PylonBaseL", new Vector3(-width * 0.5f, 0.25f, 0f), new Vector3(0.52f, 0.50f, 0.58f), pedestal);
        AddBox(t, "PylonBaseR", new Vector3(width * 0.5f, 0.25f, 0f), new Vector3(0.52f, 0.50f, 0.58f), pedestal);
        AddBox(t, "PylonL", new Vector3(-width * 0.5f, height * 0.5f, 0f), new Vector3(0.36f, height, 0.42f), concrete);
        AddBox(t, "PylonR", new Vector3(width * 0.5f, height * 0.5f, 0f), new Vector3(0.36f, height, 0.42f), concrete);
        AddBox(t, "Lintel", new Vector3(0f, height - 0.20f, 0f), new Vector3(width + 0.36f, 0.34f, 0.48f), wood);
        AddBox(t, "TopCap", new Vector3(0f, height + 0.08f, 0f), new Vector3(width + 0.64f, 0.12f, 0.56f), concrete);
        AddBox(t, "SignPanel", new Vector3(0f, height - 0.60f, 0.25f), new Vector3(width * 0.62f, 0.55f, 0.10f), sign);
        AddBox(t, "SignAccent", new Vector3(0f, height - 0.60f, 0.31f), new Vector3(width * 0.50f, 0.05f, 0.02f), light);
        AddBox(t, "PylonGlowL", new Vector3(-width * 0.5f + 0.20f, height * 0.52f, 0.23f), new Vector3(0.05f, height * 0.60f, 0.03f), light);
        AddBox(t, "PylonGlowR", new Vector3(width * 0.5f - 0.20f, height * 0.52f, 0.23f), new Vector3(0.05f, height * 0.60f, 0.03f), light);
    }

    static void AddV2TimelineWall(Transform parent, string name, Vector3 floorPos, float yaw, float width,
        float height, Dictionary<string, Material> mats)
    {
        Material concrete = Mat(mats, "M_Int_ConcreteBamboo");
        Material wapan = Mat(mats, "M_Int_WapanWall");
        Material wood = Mat(mats, "M_Int_Wood");
        Material sign = Mat(mats, "M_Int_Sign");
        Material light = Mat(mats, "M_Int_LightStrip");

        GameObject g = NewGroup(parent, name, floorPos, yaw);
        Transform t = g.transform;
        AddBox(t, "Back", new Vector3(0f, height * 0.5f + 0.15f, 0f), new Vector3(width, height, 0.18f), concrete);
        AddBox(t, "TitleBand", new Vector3(0f, height - 0.38f, 0.105f), new Vector3(width - 0.70f, 0.32f, 0.045f), sign);
        AddBox(t, "TitleGlow", new Vector3(0f, height - 0.64f, 0.115f), new Vector3(width - 1.00f, 0.045f, 0.022f), light);
        for (int i = 0; i < 5; i++)
        {
            float x = -width * 0.5f + width * (i + 0.5f) / 5f;
            Material segMat = (i % 2 == 0) ? wapan : sign;
            AddBox(t, "Seg_" + i, new Vector3(x, 1.55f, 0.11f), new Vector3(width / 5f - 0.18f, 1.30f, 0.035f), segMat);
            AddBox(t, "InfoA_" + i, new Vector3(x, 1.92f, 0.135f), new Vector3(width / 5f - 0.55f, 0.05f, 0.02f), concrete);
            AddBox(t, "InfoB_" + i, new Vector3(x, 1.72f, 0.135f), new Vector3(width / 5f - 0.75f, 0.04f, 0.02f), concrete);
            AddBox(t, "InfoC_" + i, new Vector3(x, 1.26f, 0.135f), new Vector3(width / 5f - 0.62f, 0.04f, 0.02f), concrete);
            AddBox(t, "YearDot_" + i, new Vector3(x - width / 10f + 0.25f, 0.72f, 0.13f), new Vector3(0.14f, 0.14f, 0.05f), light);
        }
        AddBox(t, "BaseRail", new Vector3(0f, 0.20f, 0.10f), new Vector3(width, 0.24f, 0.24f), wood);
        AddBox(t, "TopFrame", new Vector3(0f, height + 0.12f, 0.05f), new Vector3(width + 0.24f, 0.16f, 0.32f), wood);
        AddBox(t, "SideL", new Vector3(-width * 0.5f, height * 0.5f + 0.10f, 0.03f), new Vector3(0.14f, height + 0.20f, 0.30f), wood);
        AddBox(t, "SideR", new Vector3(width * 0.5f, height * 0.5f + 0.10f, 0.03f), new Vector3(0.14f, height + 0.20f, 0.30f), wood);
    }

    static void AddV2StiltHouseDiorama(Transform parent, string name, Vector3 floorPos, float yaw,
        Dictionary<string, Material> mats)
    {
        Material concrete = Mat(mats, "M_Int_ConcreteBamboo");
        Material wapan = Mat(mats, "M_Int_WapanWall");
        Material wood = Mat(mats, "M_Int_Wood");
        Material glass = Mat(mats, "M_Int_GlassCase");
        Material planter = Mat(mats, "M_Int_Planter");
        Material pedestal = Mat(mats, "M_Int_Pedestal");
        Material light = Mat(mats, "M_Int_LightStrip");

        GameObject g = NewGroup(parent, name, floorPos, yaw);
        Transform t = g.transform;
        AddBox(t, "Plinth", new Vector3(0f, 0.18f, 0f), new Vector3(4.60f, 0.36f, 2.50f), concrete);
        AddBox(t, "Reveal", new Vector3(0f, 0.375f, 0f), new Vector3(4.30f, 0.03f, 2.20f), light);
        AddBox(t, "SandBed", new Vector3(0f, 0.42f, 0f), new Vector3(4.20f, 0.08f, 2.10f), planter);
        float[] px = { -1.45f, -1.45f, 0.20f, 0.20f };
        float[] pz = { -0.68f, 0.68f, -0.68f, 0.68f };
        for (int i = 0; i < 4; i++)
            AddCylinder(t, "Stilt_" + i, new Vector3(px[i], 0.44f, pz[i]), 0.15f, 1.40f, wood);
        AddBox(t, "FloorPlank", new Vector3(-0.62f, 1.88f, 0f), new Vector3(2.35f, 0.14f, 1.70f), wood);
        AddBox(t, "HouseBody", new Vector3(-0.62f, 2.40f, 0f), new Vector3(1.98f, 0.95f, 1.45f), wapan);
        AddBox(t, "RoofL", new Vector3(-0.62f, 3.10f, -0.42f), new Vector3(2.55f, 0.10f, 1.15f), wapan, 26f, 0f, 0f);
        AddBox(t, "RoofR", new Vector3(-0.62f, 3.10f, 0.42f), new Vector3(2.55f, 0.10f, 1.15f), wapan, -26f, 0f, 0f);
        AddBox(t, "Ridge", new Vector3(-0.62f, 3.38f, 0f), new Vector3(2.62f, 0.10f, 0.12f), wood);
        AddBox(t, "LadderA", new Vector3(0.80f, 1.00f, 0.88f), new Vector3(0.09f, 1.55f, 0.08f), wood, 0f, 0f, -16f);
        AddBox(t, "LadderB", new Vector3(1.05f, 1.00f, 0.88f), new Vector3(0.09f, 1.55f, 0.08f), wood, 0f, 0f, -16f);
        for (int i = 0; i < 4; i++)
            AddBox(t, "Rung_" + i, new Vector3(0.82f + i * 0.052f, 0.52f + i * 0.30f, 0.88f), new Vector3(0.34f, 0.05f, 0.07f), wood);
        AddBox(t, "WaterTray", new Vector3(1.18f, 0.48f, 0.05f), new Vector3(1.25f, 0.06f, 1.55f), glass);
        for (int i = 0; i < 6; i++)
        {
            float rx = 0.66f + (i % 3) * 0.40f;
            float rz = -0.42f + (i / 3) * 0.78f;
            AddCylinder(t, "Rice_" + i, new Vector3(rx, 0.52f, rz), 0.05f, 0.52f + (i % 2) * 0.16f, planter);
        }
        AddBox(t, "FenceA", new Vector3(1.18f, 0.82f, -0.82f), new Vector3(1.75f, 0.08f, 0.06f), wood);
        AddBox(t, "FenceB", new Vector3(1.18f, 0.82f, 0.92f), new Vector3(1.75f, 0.08f, 0.06f), wood);
        AddBox(t, "Plaque", new Vector3(-1.55f, 0.62f, 1.20f), new Vector3(0.78f, 0.30f, 0.04f), pedestal, -20f, 0f, 0f);
    }

    static void AddV2BoatDiorama(Transform parent, string name, Vector3 floorPos, float yaw,
        Dictionary<string, Material> mats)
    {
        Material concrete = Mat(mats, "M_Int_ConcreteBamboo");
        Material wapan = Mat(mats, "M_Int_WapanWall");
        Material wood = Mat(mats, "M_Int_Wood");
        Material pedestal = Mat(mats, "M_Int_Pedestal");
        Material poster = Mat(mats, "M_Int_ScreenPoster");
        Material glass = Mat(mats, "M_Int_GlassCase");

        GameObject g = NewGroup(parent, name, floorPos, yaw);
        Transform t = g.transform;
        AddBox(t, "Plinth", new Vector3(0f, 0.20f, 0f), new Vector3(4.80f, 0.40f, 2.50f), pedestal);
        AddBox(t, "Water", new Vector3(0f, 0.43f, 0f), new Vector3(4.40f, 0.06f, 2.10f), glass);
        AddBox(t, "HullBottom", new Vector3(0f, 0.62f, 0f), new Vector3(1.40f, 0.28f, 3.60f), wood);
        AddBox(t, "HullL", new Vector3(-0.72f, 0.86f, 0f), new Vector3(0.18f, 0.55f, 3.70f), wapan, 0f, 0f, -18f);
        AddBox(t, "HullR", new Vector3(0.72f, 0.86f, 0f), new Vector3(0.18f, 0.55f, 3.70f), wapan, 0f, 0f, 18f);
        AddBox(t, "Bow", new Vector3(0f, 0.86f, -1.95f), new Vector3(0.90f, 0.50f, 0.70f), wood, 25f, 0f, 0f);
        AddBox(t, "Stern", new Vector3(0f, 0.90f, 1.95f), new Vector3(1.10f, 0.60f, 0.80f), wood);
        AddBox(t, "Deck", new Vector3(0f, 1.04f, 0f), new Vector3(1.25f, 0.09f, 3.20f), concrete);
        AddCylinder(t, "Mast", new Vector3(0f, 1.05f, -0.25f), 0.10f, 2.35f, wood);
        AddBox(t, "Boom", new Vector3(0f, 2.06f, -0.95f), new Vector3(0.07f, 0.07f, 1.50f), wood);
        AddBox(t, "Sail", new Vector3(0.04f, 1.85f, -0.95f), new Vector3(0.035f, 1.55f, 1.35f), poster);
        AddBox(t, "SailStripe", new Vector3(0.066f, 1.66f, -0.95f), new Vector3(0.025f, 0.06f, 1.10f), wapan);
        AddBox(t, "Cabin", new Vector3(0f, 1.34f, 0.95f), new Vector3(0.78f, 0.55f, 1.00f), wood);
        AddBox(t, "CabinRoof", new Vector3(0f, 1.66f, 0.95f), new Vector3(0.98f, 0.08f, 1.20f), wapan);
        AddBox(t, "Rudder", new Vector3(0.35f, 0.72f, 2.25f), new Vector3(0.08f, 0.75f, 0.55f), wood, 0f, 0f, -10f);
        AddBox(t, "WaveA", new Vector3(-1.45f, 0.48f, -0.55f), new Vector3(0.95f, 0.05f, 0.10f), concrete);
        AddBox(t, "WaveB", new Vector3(1.50f, 0.48f, 0.55f), new Vector3(0.85f, 0.05f, 0.10f), concrete);
        AddBox(t, "Plaque", new Vector3(-1.72f, 0.64f, 1.16f), new Vector3(0.82f, 0.30f, 0.04f), pedestal, -20f, 0f, 0f);
    }

    static void AddV2HangingBoat(Transform parent, string name, Vector3 anchor, float yaw,
        Dictionary<string, Material> mats)
    {
        Material concrete = Mat(mats, "M_Int_ConcreteBamboo");
        Material wapan = Mat(mats, "M_Int_WapanWall");
        Material wood = Mat(mats, "M_Int_Wood");
        Material poster = Mat(mats, "M_Int_ScreenPoster");
        Material light = Mat(mats, "M_Int_LightStrip");

        GameObject g = NewGroup(parent, name, anchor, yaw);
        Transform t = g.transform;
        AddBox(t, "Keel", new Vector3(0f, 0.30f, 0f), new Vector3(1.00f, 0.40f, 4.80f), wood);
        AddBox(t, "HullL", new Vector3(-0.68f, 0.70f, 0f), new Vector3(0.20f, 0.85f, 4.90f), wapan, 0f, 0f, -22f);
        AddBox(t, "HullR", new Vector3(0.68f, 0.70f, 0f), new Vector3(0.20f, 0.85f, 4.90f), wapan, 0f, 0f, 22f);
        AddBox(t, "Bow", new Vector3(0f, 0.72f, -2.55f), new Vector3(0.90f, 0.55f, 0.80f), wood, 22f, 0f, 0f);
        AddBox(t, "Stern", new Vector3(0f, 0.80f, 2.55f), new Vector3(1.15f, 0.70f, 0.90f), wood);
        AddBox(t, "Deck", new Vector3(0f, 1.06f, 0f), new Vector3(1.45f, 0.10f, 4.20f), concrete);
        AddBox(t, "Cabin", new Vector3(0f, 1.42f, 1.00f), new Vector3(0.92f, 0.62f, 1.20f), wood);
        AddBox(t, "CabinRoof", new Vector3(0f, 1.78f, 1.00f), new Vector3(1.15f, 0.08f, 1.42f), wapan);
        AddBox(t, "CabinWindow", new Vector3(0.47f, 1.46f, 1.00f), new Vector3(0.03f, 0.30f, 0.62f), light);
        AddCylinder(t, "Mast", new Vector3(0f, 1.06f, -0.45f), 0.12f, 2.55f, wood);
        AddBox(t, "Boom", new Vector3(0f, 2.42f, -0.70f), new Vector3(0.08f, 0.08f, 1.50f), wood);
        AddBox(t, "Sail", new Vector3(0.05f, 2.08f, -0.70f), new Vector3(0.035f, 1.65f, 1.35f), poster);
        AddBox(t, "SailPatch", new Vector3(0.075f, 1.95f, -0.70f), new Vector3(0.02f, 0.50f, 0.65f), wapan);
        AddBox(t, "JibSail", new Vector3(0.05f, 1.95f, 0.72f), new Vector3(0.03f, 0.88f, 0.80f), poster);
        AddBox(t, "Rudder", new Vector3(0.36f, 0.72f, 2.48f), new Vector3(0.08f, 0.80f, 0.58f), wood, 0f, 0f, -10f);
        float[] ropeX = { -0.66f, 0.66f, -0.66f, 0.66f };
        float[] ropeZ = { -1.90f, -1.90f, 1.90f, 1.90f };
        for (int i = 0; i < 4; i++)
            AddCylinder(t, "Rope_" + i, new Vector3(ropeX[i], 1.08f, ropeZ[i]), 0.022f, 1.82f, wood);
        AddBox(t, "HullBanner", new Vector3(0.62f, 0.86f, 0.30f), new Vector3(0.025f, 0.42f, 1.05f), light);
    }

    static void AddV2EchoWall(Transform parent, string name, Vector3 floorPos, float side,
        Dictionary<string, Material> mats)
    {
        Material concrete = Mat(mats, "M_Int_ConcreteBamboo");
        Material wapan = Mat(mats, "M_Int_WapanWall");
        Material wood = Mat(mats, "M_Int_Wood");
        Material pedestal = Mat(mats, "M_Int_Pedestal");
        Material light = Mat(mats, "M_Int_LightStrip");

        GameObject g = NewGroup(parent, name, floorPos, 0f);
        Transform t = g.transform;
        for (int i = 0; i < 3; i++)
        {
            float z = -1.35f + i * 1.35f;
            float jitter = (i == 1 ? 0.12f : 0f) * side;
            float top = 4.50f + (i == 1 ? 0.35f : 0f);
            AddBox(t, "Cliff_" + i, new Vector3(jitter + side * 0.18f, top * 0.5f + 0.15f, z),
                new Vector3(0.55f, top, 1.28f), concrete, 0f, (i == 1 ? -4f * side : 2f * side), 0f);
            AddBox(t, "Base_" + i, new Vector3(jitter + side * 0.26f, 0.34f, z),
                new Vector3(0.76f, 0.68f, 1.30f), pedestal);
            AddBox(t, "Cap_" + i, new Vector3(jitter + side * 0.20f, top + 0.22f, z),
                new Vector3(0.72f, 0.18f, 1.32f), wood);
            AddBox(t, "Patch_" + i, new Vector3(jitter - side * 0.12f, 1.55f + i * 0.42f, z),
                new Vector3(0.04f, 0.26f, 0.55f), wapan);
        }
        AddBox(t, "InnerGlow", new Vector3(-side * 0.16f, 2.28f, 0f), new Vector3(0.05f, 4.20f, 0.22f), light);
        AddBox(t, "TopGlow", new Vector3(side * 0.02f, 4.86f, 0f), new Vector3(0.30f, 0.06f, 4.10f), light);
    }

    static int BuildV2SecondFloor(GameObject root, Dictionary<string, Material> sharedMaterials)
    {
        if (root == null) return 0;
        Material concrete = Mat(sharedMaterials, "M_Int_ConcreteBamboo");
        Material wapan = Mat(sharedMaterials, "M_Int_WapanWall");
        Material wood = Mat(sharedMaterials, "M_Int_Wood");
        Material pedestal = Mat(sharedMaterials, "M_Int_Pedestal");
        Material planter = Mat(sharedMaterials, "M_Int_Planter");
        Material sign = Mat(sharedMaterials, "M_Int_Sign");
        Material light = Mat(sharedMaterials, "M_Int_LightStrip");
        Material poster = Mat(sharedMaterials, "M_Int_ScreenPoster");

        const float f = 13.30f;
        GameObject v2 = NewGroup(root.transform, "V2_SecondFloor", Vector3.zero);
        Transform v = v2.transform;

        // A. 望楼到达平台：门架、导览、垂幅、竹盆、地面导视与灯带
        GameObject landing = NewGroup(v, "Landing", Vector3.zero);
        AddV2PortalFrame(landing.transform, "LandingPortal", new Vector3(-28.5f, f, -2.2f), 0f, 4.4f, 3.6f, sharedMaterials);
        AddBanner(landing.transform, "LandingBannerL", -34.7f, 2.0f, f + 3.05f, poster, wood, concrete);
        AddBanner(landing.transform, "LandingBannerR", -24.9f, 4.0f, f + 3.05f, poster, wood, concrete);
        AddPlanterProp(landing.transform, "LandingPlanterL", new Vector3(-31.2f, f, -5.2f), 0.92f, concrete, wood, planter);
        AddPlanterProp(landing.transform, "LandingPlanterR", new Vector3(-25.2f, f, -5.0f), 0.92f, concrete, wood, planter);
        AddBox(landing.transform, "LandingGuide", new Vector3(-28.5f, f + 0.012f, 2.4f), new Vector3(0.26f, 0.016f, 5.4f), light);
        AddBox(landing.transform, "LandingGuideCross", new Vector3(-28.5f, f + 0.014f, 0.4f), new Vector3(5.0f, 0.016f, 0.18f), light);
        AddBox(landing.transform, "LandingKickL", new Vector3(-30.4f, f + 0.55f, -2.2f), new Vector3(0.10f, 1.10f, 0.35f), pedestal);
        AddBox(landing.transform, "LandingKickR", new Vector3(-26.6f, f + 0.55f, -2.2f), new Vector3(0.10f, 1.10f, 0.35f), pedestal);
        AddCloudStrip(landing.transform, "LandingStripL", new Vector3(-32.4f, f + 3.95f, 2.5f), 7.5f, 0f, sign, light, wood);
        AddCloudStrip(landing.transform, "LandingStripR", new Vector3(-25.0f, f + 3.95f, 2.5f), 7.5f, 0f, sign, light, wood);

        // B. 西厅「老街民俗」：老街店面 + 街巷沙盘 + 展墙 + 展柜 + 吊牌/梁格灯带
        GameObject westHall = NewGroup(v, "WestHall_OldStreet", Vector3.zero);
        Transform w = westHall.transform;
        AddV2ShopFront(w, "Shop_Tea", new Vector3(-35.2f, f, 4.6f), 90f, sharedMaterials);
        AddV2ShopFront(w, "Shop_Cloth", new Vector3(-35.2f, f, 17.8f), 90f, sharedMaterials);
        V2Prop(w, "StreetSandbox", "pedestal_sandbox", new Vector3(-26.8f, f, 16.0f), 0f, sharedMaterials);
        V2Prop(w, "OldStreetWall_A", "theme_wall_panel", new Vector3(-24.7f, f, 7.2f), -90f, sharedMaterials);
        V2Prop(w, "OldStreetWall_B", "theme_wall_panel", new Vector3(-24.7f, f, 16.8f), -90f, sharedMaterials);
        V2Prop(w, "OldStreetCase", "case_glass_independent", new Vector3(-25.2f, f, 12.0f), 0f, sharedMaterials);
        V2Prop(w, "OldStreetBench", "bench_wood", new Vector3(-30.4f, f, 12.2f), 90f, sharedMaterials);
        V2PlaceHangingSign(w, "WestSign_A", new Vector3(-29.6f, f + 3.35f, 6.8f), 0f, sharedMaterials);
        V2PlaceHangingSign(w, "WestSign_B", new Vector3(-29.6f, f + 3.35f, 15.2f), 0f, sharedMaterials);
        AddBox(w, "WestBeam_A", new Vector3(-30.0f, f + 4.72f, 4.0f), new Vector3(11.0f, 0.16f, 0.22f), wood);
        AddBox(w, "WestBeam_B", new Vector3(-30.0f, f + 4.72f, 11.0f), new Vector3(11.0f, 0.16f, 0.22f), wood);
        AddBox(w, "WestBeam_C", new Vector3(-30.0f, f + 4.72f, 18.0f), new Vector3(11.0f, 0.16f, 0.22f), wood);
        AddBox(w, "WestBeamLongL", new Vector3(-33.2f, f + 4.86f, 11.0f), new Vector3(0.22f, 0.18f, 21.0f), concrete);
        AddBox(w, "WestBeamLongR", new Vector3(-26.8f, f + 4.86f, 11.0f), new Vector3(0.22f, 0.18f, 21.0f), concrete);
        AddCloudStrip(w, "WestLinear_A", new Vector3(-33.0f, f + 4.42f, 11.0f), 18.0f, 0f, sign, light, wood);
        AddCloudStrip(w, "WestLinear_B", new Vector3(-27.0f, f + 4.42f, 11.0f), 18.0f, 0f, sign, light, wood);
        AddBanner(w, "WestHallBanner", -33.8f, 14.2f, f + 3.15f, poster, wood, pedestal);

        // C. 东厅「东方神舟·宁波史迹」：门户 + 年代展墙 + 干栏屋/帆船沙盘 + 展柜展台 + 吊牌灯带
        GameObject eastHall = NewGroup(v, "EastHall_NingboHistory", Vector3.zero);
        Transform e = eastHall.transform;
        AddV2PortalFrame(e, "EastHallPortal", new Vector3(11.2f, f, -21.6f), 0f, 7.6f, 4.1f, sharedMaterials);
        AddV2TimelineWall(e, "TimelineWall", new Vector3(7.05f, f, -45.0f), 90f, 27.0f, 3.2f, sharedMaterials);
        AddV2StiltHouseDiorama(e, "HemuduStiltHouse", new Vector3(18.35f, f, -32.0f), -90f, sharedMaterials);
        AddV2BoatDiorama(e, "MingzhouPortBoat", new Vector3(18.25f, f, -45.0f), -90f, sharedMaterials);
        V2Prop(e, "CeladonLongCase", "case_long", new Vector3(18.5f, f, -55.8f), 90f, sharedMaterials);
        V2Prop(e, "EastPedestal_A", "pedestal_standard", new Vector3(12.2f, f, -28.5f), 0f, sharedMaterials);
        AddVase(e, "EastPedestalVase", new Vector3(12.2f, f + 0.88f, -28.5f), 0.62f, concrete, wood);
        V2Prop(e, "EastPedestal_B", "pedestal_standard", new Vector3(12.0f, f, -52.0f), 0f, sharedMaterials);
        AddJar(e, "EastPedestalJar", new Vector3(12.0f, f + 0.88f, -52.0f), 0.48f, pedestal, wood);
        V2Prop(e, "EastBench", "bench_wood", new Vector3(15.8f, f, -37.5f), 0f, sharedMaterials);
        V2PlaceHangingSign(e, "EastSign_A", new Vector3(11.2f, f + 3.35f, -26.2f), 0f, sharedMaterials);
        V2PlaceHangingSign(e, "EastSign_B", new Vector3(11.2f, f + 3.35f, -38.0f), 0f, sharedMaterials);
        V2PlaceHangingSign(e, "EastSign_C", new Vector3(11.2f, f + 3.35f, -51.0f), 0f, sharedMaterials);
        AddBox(e, "EastBeam_A", new Vector3(12.7f, f + 4.72f, -27.0f), new Vector3(13.6f, 0.16f, 0.22f), wood);
        AddBox(e, "EastBeam_B", new Vector3(12.7f, f + 4.72f, -34.0f), new Vector3(13.6f, 0.16f, 0.22f), wood);
        AddBox(e, "EastBeam_C", new Vector3(12.7f, f + 4.72f, -41.0f), new Vector3(13.6f, 0.16f, 0.22f), wood);
        AddBox(e, "EastBeam_D", new Vector3(12.7f, f + 4.72f, -48.0f), new Vector3(13.6f, 0.16f, 0.22f), wood);
        AddBox(e, "EastBeam_E", new Vector3(12.7f, f + 4.72f, -55.0f), new Vector3(13.6f, 0.16f, 0.22f), wood);
        AddBox(e, "EastBeamLongA", new Vector3(9.0f, f + 4.86f, -42.0f), new Vector3(0.22f, 0.18f, 36.0f), concrete);
        AddBox(e, "EastBeamLongB", new Vector3(16.6f, f + 4.86f, -42.0f), new Vector3(0.22f, 0.18f, 36.0f), concrete);
        AddCloudStrip(e, "EastLinear_A", new Vector3(9.6f, f + 4.42f, -42.0f), 33.0f, 0f, sign, light, wood);
        AddCloudStrip(e, "EastLinear_B", new Vector3(16.0f, f + 4.42f, -42.0f), 30.0f, 0f, sign, light, wood);
        AddBanner(e, "EastBanner_A", 6.4f, -36.5f, f + 3.25f, poster, wood, pedestal);
        AddBanner(e, "EastBanner_B", 6.4f, -52.5f, f + 3.25f, poster, wood, pedestal);

        return v2.GetComponentsInChildren<Renderer>().Length;
    }

    static void V2PlaceHangingSign(Transform parent, string name, Vector3 center, float yaw,
        Dictionary<string, Material> mats)
    {
        V2Prop(parent, name, "signage_hanging", center, yaw, mats);
    }

    static int BuildV2_CentralAtrium(GameObject root, Dictionary<string, Material> sharedMaterials)
    {
        if (root == null) return 0;
        Material concrete = Mat(sharedMaterials, "M_Int_ConcreteBamboo");
        Material wapan = Mat(sharedMaterials, "M_Int_WapanWall");
        Material wood = Mat(sharedMaterials, "M_Int_Wood");
        Material pedestal = Mat(sharedMaterials, "M_Int_Pedestal");
        Material sign = Mat(sharedMaterials, "M_Int_Sign");
        Material light = Mat(sharedMaterials, "M_Int_LightStrip");

        const float fy = InteriorFloorY;
        GameObject v2 = NewGroup(root.transform, "V2_CentralAtrium", Vector3.zero);
        Transform t = v2.transform;

        // 1) 折板吊顶 + 交叉天光条（位于既有 AtmosphereFill 梁格上方）
        GameObject ceiling = NewGroup(t, "FoldedCeiling", Vector3.zero);
        for (int i = 0; i < 11; i++)
        {
            float z = -47.6f + i * 2.86f;
            float tilt = (i % 2 == 0) ? 10f : -10f;
            Material panelMat = (i % 3 == 0) ? wood : concrete;
            AddBox(ceiling.transform, "Fold_" + i, new Vector3(0f, 5.93f, z), new Vector3(22.4f, 0.10f, 2.38f), panelMat, tilt, 0f, 0f);
        }
        AddBox(ceiling.transform, "FoldSpineL", new Vector3(-6.4f, 5.86f, -33.0f), new Vector3(0.20f, 0.16f, 29.0f), wood);
        AddBox(ceiling.transform, "FoldSpineR", new Vector3(6.4f, 5.86f, -33.0f), new Vector3(0.20f, 0.16f, 29.0f), wood);
        float[] longStripX = { -7.8f, -2.7f, 2.7f, 7.8f };
        for (int i = 0; i < longStripX.Length; i++)
            AddBox(ceiling.transform, "SkyLong_" + i, new Vector3(longStripX[i], 5.64f, -33.0f), new Vector3(0.22f, 0.05f, 27.0f), light);
        float[] crossStripZ = { -26.0f, -31.0f, -36.0f, -41.0f, -46.0f };
        for (int i = 0; i < crossStripZ.Length; i++)
            AddBox(ceiling.transform, "SkyCross_" + i, new Vector3(0f, 5.68f, crossStripZ[i]), new Vector3(16.8f, 0.05f, 0.20f), light);

        // 2) 中庭上方悬吊木船（低模；位于入口主轴上方、悬挂指示牌之前，避开入口视线与展线吊牌）
        AddV2HangingBoat(t, "HangingBoat", new Vector3(0f, 2.65f, -52.5f), 22f, sharedMaterials);

        // 3) 入口内侧「一线天」峡口双墙/导流墙（留出中央与两侧通道）
        AddV2EchoWall(t, "EchoWall_L", new Vector3(-4.02f, fy, -59.4f), -1f, sharedMaterials);
        AddV2EchoWall(t, "EchoWall_R", new Vector3(4.02f, fy, -59.4f), 1f, sharedMaterials);

        // 4) 地面引导线/节点（与 AtmosphereFill 入口轴线衔接，指向两翼）
        float inlayY = fy + 0.010f;
        AddBox(t, "GuideCrossEast", new Vector3(10.4f, inlayY, -36.0f), new Vector3(16.8f, 0.014f, 0.14f), light);
        AddBox(t, "GuideCrossWest", new Vector3(-10.4f, inlayY, -36.0f), new Vector3(16.8f, 0.014f, 0.14f), light);
        AddBox(t, "GuideSideEast", new Vector3(12.0f, inlayY, -24.0f), new Vector3(0.14f, 0.014f, 16.0f), concrete);
        AddBox(t, "GuideSideWest", new Vector3(-12.0f, inlayY, -24.0f), new Vector3(0.14f, 0.014f, 16.0f), concrete);
        AddBox(t, "NodeCenterOuter", new Vector3(0f, inlayY + 0.004f, -36.0f), new Vector3(1.05f, 0.014f, 1.05f), concrete, 0f, 45f, 0f);
        AddBox(t, "NodeCenterInner", new Vector3(0f, inlayY + 0.008f, -36.0f), new Vector3(0.34f, 0.014f, 0.34f), light, 0f, 45f, 0f);
        float[] nodeX = { -3.25f, 3.25f, -3.25f, 3.25f };
        float[] nodeZ = { -36.0f, -36.0f, -46.0f, -46.0f };
        for (int i = 0; i < 4; i++)
            AddBox(t, "NodeDot_" + i, new Vector3(nodeX[i], inlayY + 0.008f, nodeZ[i]), new Vector3(0.18f, 0.012f, 0.18f), light);

        // 5) 4–6 条壁洗墙线性灯带
        AddCloudStrip(t, "WashStrip_L1", new Vector3(-12.0f, 4.68f, -34.0f), 10.0f, 0f, sign, light, wood);
        AddCloudStrip(t, "WashStrip_R1", new Vector3(12.0f, 4.68f, -34.0f), 10.0f, 0f, sign, light, wood);
        AddCloudStrip(t, "WashStrip_L2", new Vector3(-12.0f, 4.68f, -45.0f), 9.0f, 0f, sign, light, wood);
        AddCloudStrip(t, "WashStrip_R2", new Vector3(12.0f, 4.68f, -45.0f), 9.0f, 0f, sign, light, wood);
        AddCloudStrip(t, "WashStrip_L3", new Vector3(-10.0f, 4.68f, -26.0f), 7.0f, 0f, sign, light, wood);
        AddCloudStrip(t, "WashStrip_R3", new Vector3(10.0f, 4.68f, -26.0f), 7.0f, 0f, sign, light, wood);

        // 6) 一层侧翼辅助视觉栏杆（无碰撞）：贴中庭边缘但不占主通道
        AddV2Rail(t, "AtriumVisualRail_L", new Vector3(-12.2f, fy, -34.0f), 13.0f, 90f, 0.92f, wood, pedestal);
        AddV2Rail(t, "AtriumVisualRail_R", new Vector3(12.2f, fy, -34.0f), 13.0f, 90f, 0.92f, wood, pedestal);

        return v2.GetComponentsInChildren<Renderer>().Length;
    }

    // ------------------------------------------------------------------ 大厅巨型瓦爿墙切片主装置（V3）

    static int BuildV3HallLandmark(GameObject root, Dictionary<string, Material> sharedMaterials)
    {
        if (root == null) return 0;
        Material concrete = Mat(sharedMaterials, "M_Int_ConcreteBamboo");
        Material wapan = Mat(sharedMaterials, "M_Int_WapanWall") ?? concrete;
        Material wood = Mat(sharedMaterials, "M_Int_Wood") ?? concrete;
        Material pedestal = Mat(sharedMaterials, "M_Int_Pedestal") ?? concrete;
        Material sign = Mat(sharedMaterials, "M_Int_Sign") ?? pedestal;
        Material light = Mat(sharedMaterials, "M_Int_LightStrip") ?? sign;

        // 位于入口大厅尽端/中庭入口前的中央轴线：巨型瓦爿墙建筑切片（宽约 9m、高约 5.6m、深约 1.6m）。
        // 正面朝入口（-Z），背后是中庭；两侧各保留 >8m 通道，不堵主入口动线。
        GameObject landmark = NewGroup(root.transform, "V3_HallLandmark", new Vector3(0f, InteriorFloorY, -49.0f));
        Transform anchor = landmark.transform;
        const float wallBottom = 0.45f;
        const float wallTop = 5.30f;
        const float wallMidY = (wallBottom + wallTop) * 0.5f;
        const float wallHeight = wallTop - wallBottom;
        const float cutL = -3.35f;
        const float cutR = -0.95f;
        const float cutB = 1.05f;
        const float cutT = 3.75f;
        const float cutCx = (cutL + cutR) * 0.5f;
        const float cutCy = (cutB + cutT) * 0.5f;
        const float cutW = cutR - cutL;
        const float cutH = cutT - cutB;

        // 1) 基座：深色展台基座 + 前踏步 + 压顶
        GameObject baseM = NewGroup(anchor, "BasePlinth", Vector3.zero);
        Transform b = baseM.transform;
        AddBox(b, "Plinth", new Vector3(0f, 0.20f, 0f), new Vector3(9.20f, 0.40f, 1.55f), pedestal);
        AddBox(b, "PlinthStepFront", new Vector3(0f, 0.07f, -0.82f), new Vector3(7.40f, 0.14f, 0.30f), concrete);
        AddBox(b, "PlinthCapFront", new Vector3(0f, 0.42f, -0.56f), new Vector3(8.78f, 0.06f, 0.22f), concrete);
        AddBox(b, "PlinthCapBack", new Vector3(0f, 0.42f, 0.56f), new Vector3(8.78f, 0.06f, 0.22f), concrete);

        // 2) 主体：围绕剖开窗口的混凝土/竹模墙体框架
        GameObject coreM = NewGroup(anchor, "CoreBody", Vector3.zero);
        Transform c = coreM.transform;
        float leftW = cutL - (-4.20f);
        float rightW = 4.20f - cutR;
        AddBox(c, "CoreLeft", new Vector3((-4.20f + cutL) * 0.5f, wallMidY, 0f),
            new Vector3(leftW, wallHeight, 0.50f), concrete);
        AddBox(c, "CoreRight", new Vector3((cutR + 4.20f) * 0.5f, wallMidY, 0f),
            new Vector3(rightW, wallHeight, 0.50f), concrete);
        AddBox(c, "CoreSill", new Vector3(cutCx, (wallBottom + cutB) * 0.5f, 0f),
            new Vector3(cutW, cutB - wallBottom, 0.50f), concrete);
        AddBox(c, "CoreLintel", new Vector3(cutCx, (cutT + wallTop) * 0.5f, 0f),
            new Vector3(cutW, wallTop - cutT, 0.50f), concrete);

        // 3) 瓦爿面层：前后分缝挂板，绕开剖切窗口，避免整块大盒子
        GameObject claddingM = NewGroup(anchor, "TileCladding", Vector3.zero);
        Transform cl = claddingM.transform;
        const int rightCourses = 5;
        float courseH = wallHeight / rightCourses;
        for (int i = 0; i < rightCourses; i++)
        {
            float cy = wallBottom + (i + 0.5f) * courseH;
            float cz = -0.34f + ((i % 2 == 0) ? 0f : -0.015f);
            AddBox(cl, "FrontRightCourse_" + i, new Vector3((cutR + 4.20f) * 0.5f, cy, cz),
                new Vector3(rightW, courseH - 0.04f, 0.16f), wapan);
            AddBox(cl, "FrontLeftCourse_" + i, new Vector3((-4.20f + cutL) * 0.5f, cy, cz),
                new Vector3(leftW, courseH - 0.04f, 0.16f), wapan);
        }
        const int topCourses = 2;
        float topCourseH = (wallTop - cutT) / topCourses;
        for (int i = 0; i < topCourses; i++)
        {
            float cy = cutT + (i + 0.5f) * topCourseH;
            AddBox(cl, "FrontTopCourse_" + i, new Vector3(cutCx, cy, -0.34f),
                new Vector3(cutW, topCourseH - 0.04f, 0.16f), wapan);
        }
        AddBox(cl, "FrontBottomCourse", new Vector3(cutCx, (wallBottom + cutB) * 0.5f, -0.34f),
            new Vector3(cutW, cutB - wallBottom - 0.04f, 0.16f), wapan);

        // 背面（朝中庭）同样分层，保证从二层/中庭回看也有细节
        for (int i = 0; i < 3; i++)
        {
            float h = wallHeight / 3f;
            float cy = wallBottom + (i + 0.5f) * h;
            AddBox(cl, "BackRightCourse_" + i, new Vector3((cutR + 4.20f) * 0.5f, cy, 0.34f),
                new Vector3(rightW, h - 0.05f, 0.16f), wapan);
            AddBox(cl, "BackLeftCourse_" + i, new Vector3((-4.20f + cutL) * 0.5f, cy, 0.34f),
                new Vector3(leftW, h - 0.05f, 0.16f), wapan);
        }
        AddBox(cl, "BackTopCourse", new Vector3(cutCx, (cutT + wallTop) * 0.5f, 0.34f),
            new Vector3(cutW, wallTop - cutT - 0.04f, 0.16f), wapan);
        AddBox(cl, "BackBottomCourse", new Vector3(cutCx, (wallBottom + cutB) * 0.5f, 0.34f),
            new Vector3(cutW, cutB - wallBottom - 0.04f, 0.16f), wapan);

        // 瓦片/砖块修补补丁（复用共享材质，不新增贴图）
        AddBox(cl, "PatchConcreteA", new Vector3(2.70f, 1.90f, -0.445f), new Vector3(0.72f, 0.20f, 0.04f), concrete);
        AddBox(cl, "PatchBrickA", new Vector3(1.10f, 2.80f, -0.445f), new Vector3(0.46f, 0.26f, 0.045f), pedestal);
        AddBox(cl, "PatchWoodA", new Vector3(3.30f, 3.70f, -0.445f), new Vector3(0.90f, 0.14f, 0.035f), wood);
        AddBox(cl, "PatchConcreteB", new Vector3(-3.72f, 2.60f, -0.445f), new Vector3(0.26f, 0.52f, 0.04f), concrete);
        AddBox(cl, "PatchBrickB", new Vector3(-3.72f, 4.40f, -0.445f), new Vector3(0.30f, 0.26f, 0.045f), pedestal);
        AddBox(cl, "PatchConcreteC", new Vector3(-2.80f, 4.65f, -0.445f), new Vector3(0.50f, 0.18f, 0.04f), concrete);
        AddBox(cl, "PatchWoodB", new Vector3(0.20f, 1.35f, -0.445f), new Vector3(0.45f, 0.16f, 0.035f), wood);

        // 4) 剖切窗口：露出的砖瓦层 + 剖切边框 + 细发光引导
        GameObject cutM = NewGroup(anchor, "CutawayExpose", Vector3.zero);
        Transform cu = cutM.transform;
        AddBox(cu, "CutBacking", new Vector3(cutCx, cutCy, 0.12f),
            new Vector3(cutW, cutH + 0.02f, 0.18f), pedestal);
        AddBox(cu, "RevealL", new Vector3(cutL - 0.04f, cutCy, -0.30f), new Vector3(0.08f, cutH + 0.08f, 0.14f), concrete);
        AddBox(cu, "RevealR", new Vector3(cutR + 0.04f, cutCy, -0.30f), new Vector3(0.08f, cutH + 0.08f, 0.14f), concrete);
        AddBox(cu, "RevealBottom", new Vector3(cutCx, cutB - 0.04f, -0.30f), new Vector3(cutW + 0.08f, 0.08f, 0.14f), concrete);
        AddBox(cu, "RevealTop", new Vector3(cutCx, cutT + 0.04f, -0.30f), new Vector3(cutW + 0.08f, 0.08f, 0.14f), concrete);

        // 9 道砖/瓦/木拉结层：交错叠压，像墙体切片被剥开的一角
        float[] rowY = { 1.22f, 1.51f, 1.80f, 2.09f, 2.38f, 2.67f, 2.96f, 3.25f, 3.54f };
        float[] rowW = { 2.16f, 2.22f, 2.10f, 2.20f, 2.14f, 2.08f, 2.18f, 2.10f, 2.22f };
        float[] rowX = { -2.18f, -2.12f, -2.16f, -2.11f, -2.19f, -2.10f, -2.15f, -2.18f, -2.12f };
        float[] rowRz = { -2f, 1f, 2f, -1f, 1f, -2f, 2f, -1f, 1f };
        for (int i = 0; i < rowY.Length; i++)
        {
            Material rowMat = (i == 3 || i == 8) ? wood : ((i == 2 || i == 6) ? wapan : pedestal);
            AddBox(cu, "BrickLayer_" + i, new Vector3(rowX[i], rowY[i], -0.11f),
                new Vector3(rowW[i], 0.18f, 0.16f), rowMat, 0f, 0f, rowRz[i]);
        }
        AddBox(cu, "BrickTie_A", new Vector3(-2.93f, cutCy, -0.02f), new Vector3(0.10f, cutH - 0.20f, 0.10f), wood);
        AddBox(cu, "BrickTie_B", new Vector3(-1.37f, cutCy, -0.02f), new Vector3(0.10f, cutH - 0.20f, 0.10f), wood);
        AddBox(cu, "CutGlowV", new Vector3(cutL + 0.07f, cutCy, -0.36f), new Vector3(0.035f, cutH - 0.22f, 0.05f), light);
        AddBox(cu, "CutGlowT", new Vector3(cutCx, cutT - 0.07f, -0.36f), new Vector3(cutW - 0.22f, 0.035f, 0.05f), light);

        // 5) 竹模混凝土边柱、木质压顶与展牌
        GameObject frameM = NewGroup(anchor, "FrameAndCap", Vector3.zero);
        Transform fr = frameM.transform;
        AddBox(fr, "PilasterL", new Vector3(-4.39f, wallMidY, 0f), new Vector3(0.34f, wallHeight, 0.86f), concrete);
        AddBox(fr, "PilasterR", new Vector3(4.39f, wallMidY, 0f), new Vector3(0.34f, wallHeight, 0.86f), concrete);
        AddBox(fr, "PilasterBaseL", new Vector3(-4.39f, 0.58f, 0f), new Vector3(0.52f, 0.36f, 1.15f), pedestal);
        AddBox(fr, "PilasterBaseR", new Vector3(4.39f, 0.58f, 0f), new Vector3(0.52f, 0.36f, 1.15f), pedestal);
        AddBox(fr, "CapConcrete", new Vector3(0f, 5.37f, 0f), new Vector3(8.95f, 0.14f, 0.86f), concrete);
        AddBox(fr, "CapWood", new Vector3(0f, 5.51f, 0f), new Vector3(9.35f, 0.14f, 1.02f), wood);
        AddBox(fr, "SignPlaque", new Vector3(2.85f, 0.93f, -0.44f), new Vector3(1.55f, 0.52f, 0.06f), sign);
        AddBox(fr, "SignAccent", new Vector3(2.85f, 0.63f, -0.475f), new Vector3(1.25f, 0.04f, 0.02f), light);

        // 单盒状碰撞体：只挡中央 8.9m 宽墙体，不挡两侧主通道；不引入 MeshCollider
        BoxCollider blocker = landmark.AddComponent<BoxCollider>();
        blocker.center = new Vector3(0f, 2.68f, 0f);
        blocker.size = new Vector3(8.90f, 5.36f, 1.10f);

        return landmark.GetComponentsInChildren<Renderer>().Length;
    }

    // ------------------------------------------------------------------ V4 北侧大厅：钢琴岛与城市音乐客厅

    static int BuildV4NorthHall(GameObject root, Dictionary<string, Material> sharedMaterials)
    {
        if (root == null) return 0;
        Material concrete = Mat(sharedMaterials, "M_Int_ConcreteBamboo");
        Material wapan = Mat(sharedMaterials, "M_Int_WapanWall") ?? concrete;
        Material wood = Mat(sharedMaterials, "M_Int_Wood") ?? concrete;
        Material pedestal = Mat(sharedMaterials, "M_Int_Pedestal") ?? concrete;
        Material sign = Mat(sharedMaterials, "M_Int_Sign") ?? pedestal;
        Material light = Mat(sharedMaterials, "M_Int_LightStrip") ?? sign;
        Material poster = Mat(sharedMaterials, "M_Int_ScreenPoster") ?? sign;
        Material planter = Mat(sharedMaterials, "M_Int_Planter") ?? concrete;

        const float f = InteriorFloorY;
        const float pianoX = -10.5f;
        const float pianoZ = 46.0f;
        GameObject hall = NewGroup(root.transform, "V4_NorthHall", Vector3.zero);
        Transform h = hall.transform;

        // 1) 钢琴岛：圆形低台 + 艺术三角钢琴 + 展牌；台下灯缝用自发光条，不新增实时灯
        GameObject island = NewGroup(h, "PianoIsland", new Vector3(pianoX, f, pianoZ));
        Transform s = island.transform;
        AddCylinder(s, "StageBase", Vector3.zero, 7.60f, 0.070f, pedestal);
        AddCylinder(s, "StageReveal", new Vector3(0f, 0.070f, 0f), 7.40f, 0.025f, light);
        AddCylinder(s, "StageTop", new Vector3(0f, 0.095f, 0f), 7.10f, 0.105f, wood);
        // 键盘正对 8 号热点「北侧大厅」(-20,30) 方向，既在热点正前方视野内，也避开西侧 x=-20 的南北通道
        AddV4GrandPiano(s, "GrandPiano", new Vector3(0f, 0.20f, 0f), 30f, sharedMaterials);

        GameObject easel = NewGroup(s, "PianoPlaque", new Vector3(-2.35f, 0.20f, -1.95f), 26f);
        Transform et = easel.transform;
        AddCylinder(et, "Post", Vector3.zero, 0.075f, 1.00f, wood);
        AddBox(et, "Foot", new Vector3(0f, 0.035f, 0f), new Vector3(0.54f, 0.07f, 0.36f), wood);
        GameObject easelBoard = NewGroup(et, "Board", new Vector3(0f, 1.12f, 0f), 0f);
        easelBoard.transform.localRotation = Quaternion.Euler(-24f, 0f, 0f);
        Transform eb = easelBoard.transform;
        AddBox(eb, "Frame", Vector3.zero, new Vector3(0.68f, 0.46f, 0.05f), wood);
        AddBox(eb, "Face", new Vector3(0f, 0f, -0.035f), new Vector3(0.56f, 0.34f, 0.02f), sign);
        AddBox(eb, "Caption", new Vector3(0f, 0.07f, -0.05f), new Vector3(0.40f, 0.035f, 0.012f), light);
        AddBox(eb, "Caption2", new Vector3(0f, -0.02f, -0.05f), new Vector3(0.30f, 0.025f, 0.012f), pedestal);

        // 2) 琴后台景：瓦爿墙翼 + 中央海报/灯光壁龛，偏离 x=-20 主通道，不堵北向动线
        GameObject backdrop = NewGroup(h, "PianoBackdrop", new Vector3(pianoX, f, 53.4f));
        Transform b = backdrop.transform;
        const float wallW = 12.40f;
        const float plinthH = 0.30f;
        const float wallH = 6.50f;
        float wallMid = plinthH + wallH * 0.5f;
        AddBox(b, "Plinth", new Vector3(0f, 0.15f, 0f), new Vector3(12.80f, 0.30f, 0.80f), pedestal);
        AddBox(b, "Core", new Vector3(0f, wallMid, 0f), new Vector3(wallW, wallH, 0.42f), concrete);
        AddBox(b, "Cap", new Vector3(0f, plinthH + wallH + 0.07f, 0f), new Vector3(12.90f, 0.14f, 0.64f), wood);
        const float faceBottom = 0.42f;
        const float faceTop = 6.72f;
        const float nicheW = 4.90f;
        float wingW = (wallW - nicheW) * 0.5f;
        float courseH = (faceTop - faceBottom) / 4f;
        for (int side = -1; side <= 1; side += 2)
        {
            float wx = side * (nicheW * 0.5f + wingW * 0.5f);
            for (int i = 0; i < 4; i++)
            {
                float cy = faceBottom + (i + 0.5f) * courseH;
                float jitter = (i % 2 == 0) ? 0.01f : -0.01f;
                AddBox(b, "TileFront_" + side + "_" + i, new Vector3(wx, cy, -0.30f + jitter),
                    new Vector3(wingW - 0.08f, courseH - 0.05f, 0.14f), wapan);
                AddBox(b, "TileBack_" + side + "_" + i, new Vector3(wx, cy, 0.30f - jitter),
                    new Vector3(wingW - 0.08f, courseH - 0.05f, 0.14f), wapan);
            }
            AddBox(b, "SideGlow_" + side, new Vector3(side * 5.42f, wallMid, -0.40f),
                new Vector3(0.055f, 2.70f, 0.035f), light);
        }
        AddBox(b, "NicheBack", new Vector3(0f, wallMid, -0.235f), new Vector3(nicheW, wallH - 0.50f, 0.12f), wood);
        AddBox(b, "NichePanel", new Vector3(0f, wallMid + 0.04f, -0.305f), new Vector3(4.25f, 5.15f, 0.035f), poster);
        AddBox(b, "NicheGlowTop", new Vector3(0f, 6.34f, -0.335f), new Vector3(4.35f, 0.06f, 0.045f), light);
        AddBox(b, "NicheGlowBottom", new Vector3(0f, 0.88f, -0.335f), new Vector3(4.35f, 0.05f, 0.045f), light);
        AddBox(b, "PilasterL", new Vector3(-2.62f, wallMid, -0.02f), new Vector3(0.22f, 6.56f, 0.66f), wood);
        AddBox(b, "PilasterR", new Vector3(2.62f, wallMid, -0.02f), new Vector3(0.22f, 6.56f, 0.66f), wood);
        AddBox(b, "OuterPilasterL", new Vector3(-6.14f, wallMid, 0f), new Vector3(0.28f, 6.60f, 0.70f), wood);
        AddBox(b, "OuterPilasterR", new Vector3(6.14f, wallMid, 0f), new Vector3(0.28f, 6.60f, 0.70f), wood);
        AddBox(b, "BaseGlow", new Vector3(0f, 0.37f, -0.43f), new Vector3(11.20f, 0.055f, 0.06f), light);
        AddBox(b, "TopGlow", new Vector3(0f, 6.79f, -0.43f), new Vector3(11.80f, 0.05f, 0.055f), light);

        // 3) 东墙木格栅声学墙：3 跨，嵌壁灯槽
        for (int bay = 0; bay < 3; bay++)
        {
            float zc = 34f + bay * 10f;
            AddBox(h, "EastSlatBack_" + bay, new Vector3(22.74f, f + 2.55f, zc), new Vector3(0.10f, 4.60f, 7.40f), wapan);
            AddBox(h, "EastSlatTop_" + bay, new Vector3(22.65f, f + 4.90f, zc), new Vector3(0.24f, 0.16f, 7.56f), wood);
            AddBox(h, "EastSlatBottom_" + bay, new Vector3(22.65f, f + 0.25f, zc), new Vector3(0.24f, 0.16f, 7.56f), wood);
            for (int i = 0; i < 23; i++)
            {
                float z = zc - 3.52f + i * 0.32f;
                AddBox(h, "EastSlat_" + bay + "_" + i, new Vector3(22.55f, f + 2.55f, z), new Vector3(0.12f, 4.40f, 0.12f), wood);
            }
            AddBox(h, "EastSlatGlow_" + bay, new Vector3(22.48f, f + 4.72f, zc), new Vector3(0.055f, 0.055f, 6.80f), light);
        }

        // 4) 西墙壁画展板：3 幅木框（两幅展板海报 + 一幅瓦爿肌理）
        float[] westZ = { 34f, 44f, 54f };
        for (int i = 0; i < westZ.Length; i++)
        {
            Material insetMat = (i == 1) ? wapan : poster;
            AddBox(h, "WestFrame_" + i, new Vector3(-40.50f, f + 2.55f, westZ[i]), new Vector3(0.18f, 3.80f, 3.40f), wood);
            AddBox(h, "WestInset_" + i, new Vector3(-40.39f, f + 2.60f, westZ[i]), new Vector3(0.05f, 3.14f, 2.76f), insetMat);
            AddBox(h, "WestGlow_" + i, new Vector3(-40.35f, f + 4.36f, westZ[i]), new Vector3(0.045f, 0.06f, 2.62f), light);
            AddBox(h, "WestLedge_" + i, new Vector3(-40.28f, f + 0.52f, westZ[i]), new Vector3(0.48f, 0.10f, 3.55f), wood);
            AddBox(h, "WestLabel_" + i, new Vector3(-40.33f, f + 0.86f, westZ[i]), new Vector3(0.04f, 0.20f, 1.55f), pedestal);
        }

        // 5) 坐具：西墙两张、东墙一张靠墙长椅 + 钢琴岛两侧两张面向钢琴的观演长椅
        AddV4Bench(h, "WestBench_A", new Vector3(-38.40f, f, 38.50f), 90f, 2.30f, 0.52f, true, sharedMaterials);
        AddV4Bench(h, "WestBench_B", new Vector3(-38.40f, f, 49.50f), 90f, 2.30f, 0.52f, true, sharedMaterials);
        AddV4Bench(h, "EastBench", new Vector3(21.00f, f, 45.50f), -90f, 2.30f, 0.52f, true, sharedMaterials);
        AddV4Bench(h, "AudienceBench_W", new Vector3(-22.00f, f, 48.50f), 102f, 2.00f, 0.50f, true, sharedMaterials);
        AddV4Bench(h, "AudienceBench_E", new Vector3(2.00f, f, 40.00f), -64f, 2.00f, 0.50f, true, sharedMaterials);

        // 6) 东侧展柜、四角竹盆与侧区盆栽
        V2Prop(h, "EastCase_A", "case_long", new Vector3(21.35f, f, 36.0f), 90f, sharedMaterials);
        V2Prop(h, "EastCase_B", "case_long", new Vector3(21.35f, f, 54.0f), 90f, sharedMaterials);
        AddPlanterProp(h, "NorthPlanter_A", new Vector3(-36.20f, f, 31.00f), 1.25f, concrete, wood, planter);
        AddPlanterProp(h, "NorthPlanter_B", new Vector3(-36.20f, f, 59.00f), 1.25f, concrete, wood, planter);
        AddPlanterProp(h, "NorthPlanter_C", new Vector3(16.50f, f, 61.00f), 1.25f, concrete, wood, planter);
        AddPlanterProp(h, "NorthPlanter_D", new Vector3(15.50f, f, 30.00f), 1.10f, concrete, wood, planter);
        AddPlanterProp(h, "NorthPlanter_E", new Vector3(-27.50f, f, 57.50f), 1.00f, concrete, wood, planter);
        AddPlanterProp(h, "NorthPlanter_F", new Vector3(6.50f, f, 57.50f), 1.00f, concrete, wood, planter);

        // 7) 高顶梁格与线性灯带
        float[] beamZ = { 33f, 42f, 51f, 60f };
        for (int i = 0; i < beamZ.Length; i++)
        {
            AddBox(h, "NorthBeam_" + i, new Vector3(-9f, f + 7.20f, beamZ[i]), new Vector3(54f, 0.24f, 0.28f), wood);
            AddCloudStrip(h, "NorthLinear_" + i, new Vector3(-9f, f + 6.88f, beamZ[i]), 42f, 90f, wood, light, wood);
        }
        AddBox(h, "NorthBeamLong_A", new Vector3(-27f, f + 6.95f, 45.5f), new Vector3(0.24f, 0.20f, 37f), concrete);
        AddBox(h, "NorthBeamLong_B", new Vector3(6f, f + 6.95f, 45.5f), new Vector3(0.24f, 0.20f, 37f), concrete);
        AddCloudStrip(h, "NorthLinearLong_A", new Vector3(-24f, f + 6.55f, 45f), 32f, 0f, wood, light, wood);
        AddCloudStrip(h, "NorthLinearLong_B", new Vector3(9f, f + 6.55f, 45f), 32f, 0f, wood, light, wood);

        // 8) 钢琴岛上方悬浮声学云（木格栅 + 周边灯带 + 4 根细吊杆到屋顶檐口）
        GameObject canopy = NewGroup(h, "PianoCanopy", new Vector3(pianoX, f + 6.35f, pianoZ), 30f);
        Transform c = canopy.transform;
        AddBox(c, "FrameFront", new Vector3(0f, 0f, -3.10f), new Vector3(10.0f, 0.20f, 0.24f), wood);
        AddBox(c, "FrameBack", new Vector3(0f, 0f, 3.10f), new Vector3(10.0f, 0.20f, 0.24f), wood);
        AddBox(c, "FrameL", new Vector3(-4.88f, 0f, 0f), new Vector3(0.24f, 0.20f, 6.20f), wood);
        AddBox(c, "FrameR", new Vector3(4.88f, 0f, 0f), new Vector3(0.24f, 0.20f, 6.20f), wood);
        for (int i = 0; i < 12; i++)
        {
            float z = -2.72f + i * 0.494f;
            AddBox(c, "Slat_" + i, new Vector3(0f, -0.03f, z), new Vector3(9.20f, 0.10f, 0.16f), wood);
        }
        AddBox(c, "GlowFront", new Vector3(0f, -0.135f, -2.86f), new Vector3(9.00f, 0.045f, 0.06f), light);
        AddBox(c, "GlowBack", new Vector3(0f, -0.135f, 2.86f), new Vector3(9.00f, 0.045f, 0.06f), light);
        AddBox(c, "GlowL", new Vector3(-4.56f, -0.135f, 0f), new Vector3(0.06f, 0.045f, 5.35f), light);
        AddBox(c, "GlowR", new Vector3(4.56f, -0.135f, 0f), new Vector3(0.06f, 0.045f, 5.35f), light);
        AddCylinder(c, "SuspensionA", new Vector3(-3.80f, 0.10f, -2.60f), 0.032f, 6.95f, pedestal);
        AddCylinder(c, "SuspensionB", new Vector3(3.80f, 0.10f, -2.60f), 0.032f, 6.95f, pedestal);
        AddCylinder(c, "SuspensionC", new Vector3(-3.80f, 0.10f, 2.60f), 0.032f, 6.95f, pedestal);
        AddCylinder(c, "SuspensionD", new Vector3(3.80f, 0.10f, 2.60f), 0.032f, 6.95f, pedestal);

        // 9) 垂幅与吊灯
        float[] bannerX = { -25.2f, 3.6f };
        float[] bannerZ = { 36.5f, 49.0f };
        int bannerIndex = 0;
        for (int ix = 0; ix < bannerX.Length; ix++)
            for (int iz = 0; iz < bannerZ.Length; iz++)
                AddBanner(h, "NorthBanner_" + (bannerIndex++), bannerX[ix], bannerZ[iz], f + 5.45f, poster, wood, light);
        float[] lanternX = { -27.0f, 4.5f };
        float[] lanternZ = { 33f, 43f, 53f, 61f };
        int lanternIndex = 0;
        for (int ix = 0; ix < lanternX.Length; ix++)
            for (int iz = 0; iz < lanternZ.Length; iz++)
                AddV2Lantern(h, "NorthLantern_" + (lanternIndex++), new Vector3(lanternX[ix], f + 5.20f, lanternZ[iz]), wood, light, pedestal);

        // 10) 地面导引灯线：从 8 号热点与东入口引向钢琴岛
        AddBox(h, "FloorGuideWest", new Vector3(-20.00f, f + 0.018f, 35.5f), new Vector3(0.12f, 0.02f, 10.6f), light);
        AddBox(h, "FloorGuideEast", new Vector3(-0.65f, f + 0.018f, 36.0f), new Vector3(0.12f, 0.02f, 12.0f), light);
        AddBox(h, "FloorGuideCross", new Vector3(-17.6f, f + 0.016f, 40.8f), new Vector3(6.8f, 0.018f, 0.12f), light);

        return hall.GetComponentsInChildren<Renderer>().Length;
    }

    static void AddV4GrandPiano(Transform parent, string name, Vector3 localPos, float yaw,
        Dictionary<string, Material> mats)
    {
        // R87：优先使用 CC0 轻量三角钢琴 grand-piano-light.fbx（17,678 面 / 1024px PBR 贴图）；缺失时回退旧程序化钢琴。
        if (Nb9PianoAsset.TrySpawn(parent, name, localPos, yaw, 1.18f) != null) return;
        AddV4ProceduralGrandPiano(parent, name, localPos, yaw, mats);
    }

    static void AddV4ProceduralGrandPiano(Transform parent, string name, Vector3 localPos, float yaw,
        Dictionary<string, Material> mats)
    {
        Material wood = Mat(mats, "M_Int_Wood");
        Material pedestal = Mat(mats, "M_Int_Pedestal");
        Material sign = Mat(mats, "M_Int_Sign") ?? pedestal;
        Material concrete = Mat(mats, "M_Int_ConcreteBamboo") ?? pedestal;

        GameObject g = NewGroup(parent, name, localPos, yaw);
        g.transform.localScale = Vector3.one * 1.18f;
        Transform p = g.transform;

        // 三条琴腿 + 金属脚轮
        float[] legX = { -0.56f, 0.56f, 0f };
        float[] legZ = { -0.34f, -0.34f, 1.02f };
        for (int i = 0; i < legX.Length; i++)
        {
            AddCylinder(p, "LegFoot_" + i, new Vector3(legX[i], 0f, legZ[i]), 0.18f, 0.05f, pedestal);
            AddCylinder(p, "Leg_" + i, new Vector3(legX[i], 0.04f, legZ[i]), 0.115f, 0.65f, wood);
        }

        // 踏板架与三枚踏板
        AddBox(p, "LyreColumn", new Vector3(0f, 0.45f, -0.34f), new Vector3(0.10f, 0.44f, 0.10f), wood);
        AddBox(p, "PedalBlock", new Vector3(0f, 0.20f, -0.50f), new Vector3(0.44f, 0.07f, 0.28f), pedestal);
        for (int i = -1; i <= 1; i++)
            AddBox(p, "Pedal_" + (i + 1), new Vector3(i * 0.13f, 0.155f, -0.63f), new Vector3(0.06f, 0.03f, 0.18f), pedestal);

        // 键盘床、白键与黑键
        AddBox(p, "Keybed", new Vector3(0f, 0.83f, -0.56f), new Vector3(1.38f, 0.18f, 0.46f), wood);
        AddBox(p, "KeySlip", new Vector3(0f, 0.79f, -0.82f), new Vector3(1.42f, 0.12f, 0.06f), wood);
        AddBox(p, "CheekL", new Vector3(-0.68f, 0.90f, -0.56f), new Vector3(0.12f, 0.20f, 0.46f), wood);
        AddBox(p, "CheekR", new Vector3(0.68f, 0.90f, -0.56f), new Vector3(0.12f, 0.20f, 0.46f), wood);
        AddBox(p, "WhiteKeys", new Vector3(0f, 0.945f, -0.58f), new Vector3(1.14f, 0.05f, 0.32f), pedestal);
        int[] blackIdx = { 1, 2, 4, 5, 6, 8, 9, 11, 12, 13 };
        for (int i = 0; i < blackIdx.Length; i++)
        {
            float x = -0.56f + blackIdx[i] * 0.08f;
            AddBox(p, "BlackKey_" + i, new Vector3(x, 0.985f, -0.545f), new Vector3(0.055f, 0.045f, 0.18f), sign);
        }
        AddBox(p, "FrontBoard", new Vector3(0f, 0.99f, -0.39f), new Vector3(1.36f, 0.14f, 0.08f), wood);

        // 琴身：主箱体 + 两段斜肩 + 圆尾，形成三角钢琴轮廓
        AddBox(p, "CaseMain", new Vector3(0f, 0.86f, 0.22f), new Vector3(1.42f, 0.38f, 1.48f), wood);
        AddBox(p, "CaseShoulderL", new Vector3(-0.42f, 0.86f, 0.97f), new Vector3(0.62f, 0.38f, 0.62f), wood, 0f, 28f, 0f);
        AddBox(p, "CaseShoulderR", new Vector3(0.42f, 0.86f, 0.97f), new Vector3(0.62f, 0.38f, 0.62f), wood, 0f, -28f, 0f);
        AddBox(p, "CaseTail", new Vector3(0f, 0.86f, 1.24f), new Vector3(0.84f, 0.38f, 0.44f), wood);
        AddBox(p, "CaseTrimL", new Vector3(-0.715f, 0.88f, 0.22f), new Vector3(0.05f, 0.30f, 1.40f), pedestal);
        AddBox(p, "CaseTrimR", new Vector3(0.715f, 0.88f, 0.22f), new Vector3(0.05f, 0.30f, 1.40f), pedestal);

        // 音板与五根琴弦
        AddBox(p, "SoundboardMain", new Vector3(0f, 1.065f, 0.22f), new Vector3(1.24f, 0.025f, 1.36f), pedestal);
        AddBox(p, "SoundboardTail", new Vector3(0f, 1.065f, 1.18f), new Vector3(0.70f, 0.025f, 0.42f), pedestal);
        for (int i = 0; i < 5; i++)
        {
            float x = -0.34f + i * 0.17f;
            AddBox(p, "String_" + i, new Vector3(x, 1.086f, 0.38f), new Vector3(0.020f, 0.012f, 1.48f), sign);
        }

        // 谱架：倾斜木框 + 浅色谱页 + 深色谱线
        GameObject desk = NewGroup(p, "MusicDesk", new Vector3(0f, 1.26f, -0.40f), 0f);
        desk.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
        Transform d = desk.transform;
        AddBox(d, "Board", Vector3.zero, new Vector3(0.90f, 0.44f, 0.055f), wood);
        AddBox(d, "Sheet", new Vector3(0f, 0f, -0.040f), new Vector3(0.70f, 0.30f, 0.025f), concrete);
        AddBox(d, "Note_A", new Vector3(0f, 0.07f, -0.057f), new Vector3(0.46f, 0.022f, 0.012f), sign);
        AddBox(d, "Note_B", new Vector3(0f, 0.00f, -0.057f), new Vector3(0.54f, 0.022f, 0.012f), sign);
        AddBox(d, "Note_C", new Vector3(0f, -0.07f, -0.057f), new Vector3(0.40f, 0.022f, 0.012f), sign);

        // 打开的琴盖：左缘铰接，向 +X 抬起 22°；内侧浅色衬板 + 支撑杆
        AddBox(p, "LidHinge", new Vector3(-0.73f, 1.065f, 0.35f), new Vector3(0.055f, 0.05f, 1.96f), pedestal);
        AddBox(p, "Lid", new Vector3(-0.08f, 1.37f, 0.36f), new Vector3(1.42f, 0.055f, 2.04f), wood, 0f, 0f, 22f);
        AddBox(p, "LidInner", new Vector3(-0.065f, 1.325f, 0.36f), new Vector3(1.26f, 0.028f, 1.80f), pedestal, 0f, 0f, 22f);
        AddBox(p, "LidProp", new Vector3(0.54f, 1.31f, 0.50f), new Vector3(0.045f, 0.55f, 0.045f), wood);

        // 琴凳（无靠背）
        AddV4Bench(p, "PianoBench", new Vector3(0f, 0f, -1.33f), 0f, 1.02f, 0.42f, false, mats);
    }

    static void AddV4Bench(Transform parent, string name, Vector3 pos, float yaw, float width, float depth,
        bool withBack, Dictionary<string, Material> mats)
    {
        Material wood = Mat(mats, "M_Int_Wood");
        Material pedestal = Mat(mats, "M_Int_Pedestal") ?? wood;
        GameObject g = NewGroup(parent, name, pos, yaw);
        Transform t = g.transform;
        AddBox(t, "SeatRail", new Vector3(0f, 0.41f, 0f), new Vector3(width, 0.08f, depth), wood);
        for (int i = 0; i < 3; i++)
        {
            float z = (i - 1) * (depth / 3f);
            AddBox(t, "SeatSlat_" + i, new Vector3(0f, 0.47f, z), new Vector3(width, 0.055f, depth / 3f - 0.02f), wood);
        }
        float lx = width * 0.42f;
        float lz = depth * 0.36f;
        AddCylinder(t, "Leg_A", new Vector3(-lx, 0f, -lz), 0.075f, 0.40f, pedestal);
        AddCylinder(t, "Leg_B", new Vector3(lx, 0f, -lz), 0.075f, 0.40f, pedestal);
        AddCylinder(t, "Leg_C", new Vector3(-lx, 0f, lz), 0.075f, 0.40f, pedestal);
        AddCylinder(t, "Leg_D", new Vector3(lx, 0f, lz), 0.075f, 0.40f, pedestal);
        AddBox(t, "StretcherFront", new Vector3(0f, 0.16f, lz), new Vector3(lx * 2f, 0.04f, 0.05f), wood);
        AddBox(t, "StretcherBack", new Vector3(0f, 0.16f, -lz), new Vector3(lx * 2f, 0.04f, 0.05f), wood);
        if (withBack)
        {
            float backZ = -depth * 0.5f + 0.04f;
            AddBox(t, "BackPostL", new Vector3(-width * 0.5f + 0.10f, 0.80f, backZ), new Vector3(0.07f, 0.72f, 0.07f), wood);
            AddBox(t, "BackPostR", new Vector3(width * 0.5f - 0.10f, 0.80f, backZ), new Vector3(0.07f, 0.72f, 0.07f), wood);
            AddBox(t, "BackSlat_A", new Vector3(0f, 1.00f, backZ), new Vector3(width - 0.14f, 0.17f, 0.055f), wood);
            AddBox(t, "BackSlat_B", new Vector3(0f, 0.80f, backZ), new Vector3(width - 0.14f, 0.15f, 0.055f), wood);
            AddBox(t, "BackTop", new Vector3(0f, 1.17f, backZ), new Vector3(width, 0.06f, 0.08f), wood);
        }
    }

    // ------------------------------------------------------------------ 常驻静态陈设按材质合并网格（性能优化）

    static bool DeleteInteriorMeshes()
    {
        if (!AssetDatabase.IsValidFolder(InteriorMeshFolder)) return false;
        AssetDatabase.DeleteAsset(InteriorMeshFolder);
        return true;
    }

    static void EnsureAssetFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        string leaf = Path.GetFileName(folder);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureAssetFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }

    static void CombineStaticDecor(GameObject root, string groupName, out int afterCount, ref int assetCount)
    {
        afterCount = 0;
        if (root == null) return;
        Transform group = root.transform.Find(groupName);
        if (group == null) return;

        EnsureAssetFolder(InteriorMeshFolder);

        Renderer[] renderers = group.GetComponentsInChildren<Renderer>(true);
        Dictionary<string, Material> buckets = new Dictionary<string, Material>(StringComparer.Ordinal);
        Dictionary<string, List<CombineInstance>> lists = new Dictionary<string, List<CombineInstance>>(StringComparer.Ordinal);
        Matrix4x4 worldToGroup = group.worldToLocalMatrix;

        foreach (Renderer r in renderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            Material mat = r.sharedMaterial;
            if (mat == null) continue;
            string key = string.IsNullOrEmpty(mat.name) ? "M_Unknown" : mat.name;

            List<CombineInstance> list;
            if (!lists.TryGetValue(key, out list))
            {
                list = new List<CombineInstance>();
                lists[key] = list;
                buckets[key] = mat;
            }
            CombineInstance ci = new CombineInstance();
            ci.mesh = mf.sharedMesh;
            ci.subMeshIndex = 0;
            ci.transform = worldToGroup * r.transform.localToWorldMatrix;
            list.Add(ci);
        }

        if (lists.Count == 0)
        {
            afterCount = group.GetComponentsInChildren<Renderer>(true).Length;
            return;
        }

        foreach (KeyValuePair<string, List<CombineInstance>> kv in lists)
        {
            List<CombineInstance> list = kv.Value;
            string matKey = kv.Key;
            long totalVertices = 0;
            foreach (CombineInstance ci in list) totalVertices += ci.mesh.vertexCount;

            Mesh combined = new Mesh();
            combined.name = groupName + "_" + matKey;
            if (totalVertices > 60000) combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            combined.CombineMeshes(list.ToArray(), true, true);
            combined.RecalculateBounds();

            string assetPath = InteriorMeshFolder + "/" + groupName + "_" + matKey + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(assetPath) != null) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(combined, assetPath);
            assetCount++;

            GameObject child = new GameObject("Combined_" + matKey);
            child.transform.SetParent(group, false);
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;
            MeshFilter newMf = child.AddComponent<MeshFilter>();
            newMf.sharedMesh = combined;
            MeshRenderer newMr = child.AddComponent<MeshRenderer>();
            newMr.sharedMaterial = buckets[matKey];
            newMr.shadowCastingMode = ShadowCastingMode.Off;
            newMr.receiveShadows = false;
            MarkStatic(child);
        }

        List<GameObject> oldChildren = new List<GameObject>();
        for (int i = 0; i < group.childCount; i++)
        {
            Transform child = group.GetChild(i);
            if (child != null && !child.name.StartsWith("Combined_", StringComparison.Ordinal))
                oldChildren.Add(child.gameObject);
        }
        foreach (GameObject old in oldChildren) UnityEngine.Object.DestroyImmediate(old);

        afterCount = group.GetComponentsInChildren<Renderer>(true).Length;
    }

    static int CombineLandmarkModules(GameObject root, string groupName, ref int assetCount)
    {
        if (root == null) return 0;
        Transform group = root.transform.Find(groupName);
        if (group == null) return 0;
        EnsureAssetFolder(InteriorMeshFolder);

        List<Transform> modules = new List<Transform>();
        for (int i = 0; i < group.childCount; i++)
        {
            Transform child = group.GetChild(i);
            if (child != null) modules.Add(child);
        }
        foreach (Transform module in modules)
            CombineGroupChildren(module, "Landmark_" + module.name, ref assetCount);

        return group.GetComponentsInChildren<Renderer>(true).Length;
    }

    static void CombineGroupChildren(Transform group, string assetPrefix, ref int assetCount)
    {
        if (group == null) return;
        Renderer[] renderers = group.GetComponentsInChildren<Renderer>(true);
        Dictionary<string, Material> buckets = new Dictionary<string, Material>(StringComparer.Ordinal);
        Dictionary<string, List<CombineInstance>> lists = new Dictionary<string, List<CombineInstance>>(StringComparer.Ordinal);
        Matrix4x4 worldToGroup = group.worldToLocalMatrix;

        foreach (Renderer r in renderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            Material mat = r.sharedMaterial;
            if (mat == null) continue;
            string key = string.IsNullOrEmpty(mat.name) ? "M_Unknown" : mat.name;
            List<CombineInstance> list;
            if (!lists.TryGetValue(key, out list))
            {
                list = new List<CombineInstance>();
                lists[key] = list;
                buckets[key] = mat;
            }
            CombineInstance ci = new CombineInstance();
            ci.mesh = mf.sharedMesh;
            ci.subMeshIndex = 0;
            ci.transform = worldToGroup * r.transform.localToWorldMatrix;
            list.Add(ci);
        }
        if (lists.Count == 0) return;

        foreach (KeyValuePair<string, List<CombineInstance>> kv in lists)
        {
            List<CombineInstance> list = kv.Value;
            string matKey = kv.Key;
            long totalVertices = 0;
            foreach (CombineInstance ci in list) totalVertices += ci.mesh.vertexCount;

            Mesh combined = new Mesh();
            combined.name = assetPrefix + "_" + matKey;
            if (totalVertices > 60000) combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            combined.CombineMeshes(list.ToArray(), true, true);
            combined.RecalculateBounds();

            string assetPath = InteriorMeshFolder + "/" + assetPrefix + "_" + matKey + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(assetPath) != null) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(combined, assetPath);
            assetCount++;

            GameObject child = new GameObject("Combined_" + matKey);
            child.transform.SetParent(group, false);
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;
            MeshFilter newMf = child.AddComponent<MeshFilter>();
            newMf.sharedMesh = combined;
            MeshRenderer newMr = child.AddComponent<MeshRenderer>();
            newMr.sharedMaterial = buckets[matKey];
            newMr.shadowCastingMode = ShadowCastingMode.Off;
            newMr.receiveShadows = false;
            MarkStatic(child);
        }

        List<GameObject> oldChildren = new List<GameObject>();
        for (int i = 0; i < group.childCount; i++)
        {
            Transform child = group.GetChild(i);
            if (child != null && !child.name.StartsWith("Combined_", StringComparison.Ordinal))
                oldChildren.Add(child.gameObject);
        }
        foreach (GameObject old in oldChildren) UnityEngine.Object.DestroyImmediate(old);
    }
}
