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

                GameObject visual = BuildPlaceholderVisual(prefab, sharedMaterial);
                visual.name = "Visual_" + prefab.id;
                visual.transform.SetParent(marker.transform, false);
                visual.transform.localPosition = ComputeVisualLocalPosition(prefab);
                visual.transform.localRotation = Quaternion.identity;
                visualCount++;
            }
        }

        int lightCount = BuildInteriorLights(root, layout);
        int stripCount = BuildEmissiveStrips(root, layout, sharedMaterials);

        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log(string.Format(
            "[InteriorSetup] 已生成 {0}：分区={1}（期望 7），摆放点={2}（期望 47），占位可视体={3}，共享材质={4}（期望 9），自发光灯槽={5}，实时灯={6}（≤2·无阴影），保存场景={7}，布局={8}",
            RootName, zoneCount, placementCount, visualCount, sharedMaterials.Count, stripCount, lightCount, saved, LayoutRelativePath));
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
        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        Debug.Log("[InteriorSetup] 已移除 " + RootName + "，保存场景=" + saved + "（其余对象与材质未改动）。");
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

    // ------------------------------------------------------------------ 轻量占位

    static Vector3 ComputeVisualLocalPosition(PrefabEntry prefab)
    {
        Vector3 size = GetPlaceholderSize(prefab);
        float bottomOffset = 0f;
        if (prefab.category == "装饰" && (prefab.id == "signage_hanging" || prefab.id == "lighting_strip_emissive"))
            bottomOffset = -0.25f; // 吊牌/灯槽：略高于地面，仅作布局挂点示意
        if (prefab.category == "电子屏")
            bottomOffset = 0.6f;
        return new Vector3(0f, InteriorFloorY + bottomOffset + size.y * 0.5f, 0f);
    }

    static Vector3 GetPlaceholderSize(PrefabEntry prefab)
    {
        if (prefab == null) return Vector3.one * 0.5f;
        switch (prefab.id)
        {
            case "pedestal_standard":
            case "pedestal_sloped":
            case "pedestal_sandbox":
                return new Vector3(0.75f, 0.88f, 0.75f);
            case "case_glass_independent":
                return new Vector3(0.85f, 1.55f, 0.85f);
            case "case_long":
                return new Vector3(2.4f, 1.15f, 0.65f);
            case "wapan_wall_segment":
                return new Vector3(3.5f, 2.6f, 0.18f);
            case "bamboo_concrete_column":
                return new Vector3(0.48f, 3.2f, 0.48f);
            case "bench_wood":
                return new Vector3(1.8f, 0.45f, 0.55f);
            case "planter_bamboo":
                return new Vector3(0.9f, 0.95f, 0.9f);
            case "theme_wall_panel":
                return new Vector3(3.0f, 2.4f, 0.12f);
            case "signage_hanging":
                return new Vector3(1.4f, 0.42f, 0.08f);
            case "lighting_strip_emissive":
                return new Vector3(1.8f, 0.08f, 0.12f);
            case "screen_static_poster":
                return new Vector3(1.5f, 0.9f, 0.12f);
            default:
                return Vector3.one * 0.5f;
        }
    }

    static GameObject BuildPlaceholderVisual(PrefabEntry prefab, Material sharedMaterial)
    {
        PrimitiveType type = (prefab != null && prefab.id == "bamboo_concrete_column")
            ? PrimitiveType.Cylinder
            : PrimitiveType.Quad;
        if (type == PrimitiveType.Quad)
        {
            // Quad 只有立面，无法表达展台/长椅/花池的体块；统一改用 Cube 作轻量占位。
            type = PrimitiveType.Cube;
        }

        GameObject go = GameObject.CreatePrimitive(type);
        Collider col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);

        Vector3 size = GetPlaceholderSize(prefab);
        if (type == PrimitiveType.Cylinder)
        {
            // Unity Cylinder 默认高 2（y 轴半高 1），localScale.y = 高度/2。
            go.transform.localScale = new Vector3(size.x, size.y * 0.5f, size.z);
        }
        else
        {
            go.transform.localScale = size;
        }

        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            if (sharedMaterial != null) r.sharedMaterial = sharedMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        GameObjectUtility.SetStaticEditorFlags(go,
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
        return go;
    }
}