using System.Collections.Generic;
using System.IO;
using System.Text;
using NB9.Exhibits;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ⑧ 固化展厅为静态资源：
/// 把 5 个展厅的外观（展厅名牌、故事线牌、主题色地毯、立柱、主题色点光源）
/// 预先生成为场景根节点 _Halls/Hall_&lt;id&gt; 下的普通静态物体（每个节点挂 HallStaticMarker），
/// 材质保存为 Assets/Materials/Halls 下的 .mat 资源，文字用 Resources/Fonts/NB9Sans 持久化字体；
/// 并保存场景文件。运行时 HallManager 只按当前展厅激活/隐藏对应静态节点，
/// 展厅里的文物模型仍由 ExhibitManager 从后端 /exhibits 动态加载。
/// 可重复执行（会先清掉旧的 _Halls 再重建）；改了 backend/content/exhibition_halls.json 后重新执行即可。
/// </summary>
public static class MuseumHallStaticBuilder
{
    public const string RootName = "_Halls";
    const string MatDir = "Assets/Materials/Halls";
    const string SignBackMatName = "M_Hall_SignBack";

    [MenuItem("Tools/宁波博物馆/⑧ 固化展厅为静态资源", false, 38)]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("固化展厅为静态资源", "请先退出 Play 模式，再执行本操作。", "好");
            return;
        }
        string report = BuildStaticHalls();
        Debug.Log("[HallStatic] " + report);
        EditorUtility.DisplayDialog("固化展厅为静态资源", report, "好");
    }

    /// <summary>生成/更新场景里的静态展厅并保存场景；返回摘要文本（可供 MCP 调用）。</summary>
    public static string BuildStaticHalls()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            string msg = "处于 Play 模式，未执行固化（请先退出 Play 模式）。";
            Debug.LogWarning("[HallStatic] " + msg);
            return msg;
        }

        HallCatalogResponse catalog = LoadCatalog();
        if (catalog == null || catalog.halls == null || catalog.halls.Count == 0)
        {
            string msg = "展厅目录为空，未生成静态展厅。";
            Debug.LogError("[HallStatic] " + msg);
            return msg;
        }
        EnsureFolders();

        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            string msg = "当前没有有效场景，未生成静态展厅。";
            Debug.LogError("[HallStatic] " + msg);
            return msg;
        }

        // 先移除旧的静态展厅根（可重复执行）
        GameObject oldRoot = FindRoot(scene, RootName);
        if (oldRoot != null) Object.DestroyImmediate(oldRoot);

        GameObject root = new GameObject(RootName);
        EditorUtility.SetDirty(root);

        string defaultHallId = string.IsNullOrEmpty(catalog.default_hall) ? catalog.halls[0].id : catalog.default_hall;
        Material signBackMat = GetOrCreateMat(SignBackMatName, ExhibitStyle.SignBackColor, 0.04f, 0f);

        int nodeCount = 0;
        int textCount = 0;
        int lightCount = 0;
        var report = new StringBuilder();
        report.Append("已固化 ").Append(catalog.halls.Count).Append(" 个展厅静态资源到场景「").Append(scene.name).Append("」：");

        for (int i = 0; i < catalog.halls.Count; i++)
        {
            HallDto hall = catalog.halls[i];
            if (hall == null || string.IsNullOrEmpty(hall.id)) continue;
            Color accent = HallCatalog.ParseHex(hall.color, ExhibitStyle.TextAmberColor);
            Material accentMat = GetOrCreateMat("M_Hall_" + hall.id + "_Accent", accent, 0.28f, 0.18f);
            Material carpetMat = GetOrCreateMat("M_Hall_" + hall.id + "_Carpet", Color.Lerp(accent, Color.black, 0.55f), 0.08f, 0f);

            Transform stage = HallSignage.Build(root.transform, hall, i, catalog.halls.Count, accentMat, carpetMat, signBackMat);
            if (stage == null) continue;
            stage.name = "Hall_" + hall.id;
            if (hall.id == "hall_bronze_ritual")
            {
                int shellCount = BuildFixedExhibitShells(stage, hall);
                report.Append("\n  · 吉金礼器厅固定展台/铭牌=").Append(shellCount).Append(" 个（场景固化、带碰撞，换展只换模型与铭牌文字）");
            }
            stage.gameObject.SetActive(hall.id == defaultHallId);

            HallStaticMarker marker = stage.gameObject.AddComponent<HallStaticMarker>();
            marker.hallId = hall.id;
            marker.hallName = hall.name;
            marker.hallIndex = i;
            EditorUtility.SetDirty(stage.gameObject);

            int count = stage.GetComponentsInChildren<Transform>(true).Length - 1;
            int texts = stage.GetComponentsInChildren<TextMesh>(true).Length;
            int lights = stage.GetComponentsInChildren<Light>(true).Length;
            nodeCount += count;
            textCount += texts;
            lightCount += lights;
            report.Append("\n  · ").Append(hall.id).Append("「").Append(hall.name).Append("」 节点=").Append(count)
                  .Append(" 文字=").Append(texts).Append(" 灯=").Append(lights).Append(hall.id == defaultHallId ? "（默认显示）" : "");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        report.Append("\n合计节点=").Append(nodeCount).Append(" 文字=").Append(textCount).Append(" 灯=").Append(lightCount)
              .Append("；材质目录=").Append(MatDir).Append("；场景已保存=").Append(saved).Append("。");
        report.Append("\n运行时由 HallManager 按当前展厅激活/隐藏 Hall_<id>，展厅内文物模型仍动态加载。");
        return report.ToString();
    }

    static HallCatalogResponse LoadCatalog()
    {
        // 优先读仓库内容文件（与后端 exhibition_halls.json 保持唯一数据源），读不到则用内置目录
        try
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../backend/content/exhibition_halls.json"));
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                HallCatalogResponse resp = JsonUtility.FromJson<HallCatalogResponse>(json);
                if (resp != null && resp.halls != null && resp.halls.Count > 0)
                {
                    Debug.Log("[HallStatic] 展厅配置来源：" + path);
                    return resp;
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[HallStatic] 读取 exhibition_halls.json 失败，改用内置目录：" + ex.Message);
        }
        return HallCatalog.Builtin();
    }

    static GameObject FindRoot(UnityEngine.SceneManagement.Scene scene, string name)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].name == name) return roots[i];
        }
        return null;
    }

    static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Materials", "Halls");
    }

    static Material GetOrCreateMat(string name, Color color, float smoothness, float metallic)
    {
        string path = MatDir + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Standard");
        if (mat == null)
        {
            mat = new Material(shader);
            mat.name = name;
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.shader != shader) mat.shader = shader;
        mat.color = color;
        mat.SetFloat("_Glossiness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ------------------------------------------------------------------ 固定展台 / 铭牌（二层吉金礼器厅）
    const string FixedShellFolder = "FixedExhibitShells";
    const string FixedShellMatDir = "Assets/Materials/Halls/FixedShells";

    struct FixedShellSpec
    {
        public string id, name, era, category;
        public Vector3 position;
        public PedestalStyle style;
        public float radius, height;

        public FixedShellSpec(string id, string name, string era, string category, Vector3 position,
            PedestalStyle style, float radius, float height)
        {
            this.id = id; this.name = name; this.era = era; this.category = category;
            this.position = position; this.style = style; this.radius = radius; this.height = height;
        }
    }

    // 与 ExhibitManager 运行时实测的台型/尺寸/落点一致（R80 日志：pedestal=R/H）；顺序与 backend/content/exhibits.json 中本厅 6 件一致。
    static readonly FixedShellSpec[] BronzeRitualFixedShells =
    {
        new FixedShellSpec("si_gong_F1961.33", "商周·青铜觥", "商周", "青铜器",
            new Vector3(-36.80f, 13.26f, 5.20f), PedestalStyle.TallSlim, 0.47f, 1.11f),
        new FixedShellSpec("si_fangyi_F1930.54", "商周·青铜方彝", "商周", "青铜器",
            new Vector3(-30.20f, 13.26f, 5.20f), PedestalStyle.RoundClassic, 0.64f, 0.89f),
        new FixedShellSpec("lianhe_fanghu", "春秋·莲鹤方壶（教学复原）", "春秋", "青铜器",
            new Vector3(-36.80f, 13.26f, 10.40f), PedestalStyle.SquareStepped, 0.64f, 0.81f),
        new FixedShellSpec("bronze_jianfou", "战国·曾侯乙铜鉴缶（教学复原）", "战国", "青铜器",
            new Vector3(-30.20f, 13.26f, 10.40f), PedestalStyle.WideDrum, 0.87f, 0.58f),
        new FixedShellSpec("si_incense_burner_F1947.15", "汉代·青铜博山炉式带盖香炉", "汉代", "青铜器",
            new Vector3(-36.80f, 13.26f, 15.60f), PedestalStyle.SquareStepped, 0.44f, 0.81f),
        new FixedShellSpec("si_kneeling_winged_monster_F1916.345", "青铜跪姿翼兽", "古代", "青铜器",
            new Vector3(-30.20f, 13.26f, 15.60f), PedestalStyle.TallSlim, 0.50f, 1.11f),
    };

    /// <summary>只重建当前已打开场景里二层吉金礼器厅的固定展台/铭牌（不重建其它静态展厅），并保存场景。</summary>
    public static string BuildFixedShellsForCurrentScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return "处于 Play 模式，未执行固定展台固化。";
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        {
            scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        }
        EnsureFolders();
        EnsureFixedShellMatFolder();
        GameObject halls = FindRoot(scene, RootName);
        if (halls == null) return "场景中没有 _Halls，未生成固定展台。";
        Transform stage = halls.transform.Find("Hall_hall_bronze_ritual");
        if (stage == null) return "_Halls 下没有 Hall_hall_bronze_ritual，未生成固定展台。";
        bool wasActive = stage.gameObject.activeSelf;
        if (!wasActive) stage.gameObject.SetActive(true);
        int count = BuildFixedExhibitShells(stage, null);
        if (!wasActive) stage.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "已固化吉金礼器厅固定展台/铭牌 " + count + " 套；场景已保存=" + saved + "。";
    }

    static int BuildFixedExhibitShells(Transform stage, HallDto hall)
    {
        if (stage == null) return 0;
        EnsureFolders();
        EnsureFixedShellMatFolder();
        Transform old = stage.Find(FixedShellFolder);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        GameObject root = new GameObject(FixedShellFolder);
        root.transform.SetParent(stage, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;
        int built = 0;
        for (int i = 0; i < BronzeRitualFixedShells.Length; i++)
        {
            FixedShellSpec spec = BronzeRitualFixedShells[i];
            if (hall != null && hall.exhibit_ids != null && hall.exhibit_ids.Length > 0 &&
                System.Array.IndexOf(hall.exhibit_ids, spec.id) < 0) continue;
            GameObject shellGo = new GameObject("ExhibitShell_" + spec.id);
            shellGo.transform.SetParent(root.transform, false);
            shellGo.transform.position = spec.position;
            shellGo.transform.rotation = Quaternion.identity;
            // 固定台带 BoxCollider（运行时原外壳无碰撞，固化后观众不会再穿进展台）。
            ExhibitPedestalBuilder.Build(shellGo.transform, spec.position, spec.radius, spec.height, true, spec.style, spec.id);
            string meta = (i + 1).ToString("00") + " · " + spec.era + " · " + spec.category;
            ExhibitPlaqueBuilder.Build(shellGo.transform, spec.position, spec.radius, spec.height,
                spec.name, meta, 0.84f, 36f);
            ReplaceWithPersistentMaterials(shellGo);
            FixedExhibitShellMarker marker = shellGo.AddComponent<FixedExhibitShellMarker>();
            marker.hallId = hall != null ? hall.id : "hall_bronze_ritual";
            marker.exhibitId = spec.id;
            marker.pedestalStyle = (int)spec.style;
            marker.pedestalRadius = spec.radius;
            marker.pedestalHeight = spec.height;
            EditorUtility.SetDirty(shellGo);
            built++;
        }
        EditorUtility.SetDirty(root);
        return built;
    }

    static void EnsureFixedShellMatFolder()
    {
        EnsureFolders();
        if (!AssetDatabase.IsValidFolder(FixedShellMatDir))
            AssetDatabase.CreateFolder(MatDir, "FixedShells");
    }

    static Dictionary<string, Material> BuildFixedShellMaterialMap()
    {
        var map = new Dictionary<string, Material>();
        AddFixedShellMat(map, "Pedestal", ExhibitStyle.PedestalColor, 0.16f, 0f);
        AddFixedShellMat(map, "PedestalDark", ExhibitStyle.PedestalDarkColor, 0.08f, 0f);
        AddFixedShellMat(map, "PedestalSlate", ExhibitStyle.PedestalSlateColor, 0.14f, 0f);
        AddFixedShellMat(map, "PedestalWarm", ExhibitStyle.PedestalWarmColor, 0.18f, 0f);
        AddFixedShellMat(map, "PedestalTrim", ExhibitStyle.PedestalTrimColor, 0.38f, 0.55f);
        AddFixedShellMat(map, "PlinthTop", ExhibitStyle.PlinthTopColor, 0.04f, 0f);
        AddFixedShellMat(map, "PlinthTopSlate", ExhibitStyle.PlinthTopSlateColor, 0.04f, 0f);
        AddFixedShellMat(map, "PlinthTopWarm", ExhibitStyle.PlinthTopWarmColor, 0.04f, 0f);
        AddFixedShellMat(map, "PlaqueTrim", ExhibitStyle.PlaqueTrimColor, 0.08f, 0f);
        AddFixedShellMat(map, "PlaqueBack", ExhibitStyle.PlaqueBackColor, 0f, 0f);
        return map;
    }

    static void AddFixedShellMat(Dictionary<string, Material> map, string key, Color color, float smoothness, float metallic)
    {
        string path = FixedShellMatDir + "/M_FixedShell_" + key + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Standard");
        if (mat == null)
        {
            mat = new Material(shader);
            mat.name = "M_FixedShell_" + key;
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.shader != shader) mat.shader = shader;
        mat.color = color;
        mat.SetFloat("_Glossiness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        map["M_Exhibit_" + key] = mat;
    }

    /// <summary>运行时 ExhibitStyle.Mat 生成的材质带 HideAndDontSave，不能随场景保存；固化前替换为 FixedShells 下的持久材质资源。</summary>
    static void ReplaceWithPersistentMaterials(GameObject root)
    {
        Dictionary<string, Material> map = BuildFixedShellMaterialMap();
        MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            MeshRenderer mr = renderers[i];
            if (mr == null) continue;
            Material src = mr.sharedMaterial;
            if (src == null) continue;
            Material dst;
            if (map.TryGetValue(src.name, out dst))
            {
                mr.sharedMaterial = dst;
            }
            else if (src.name.StartsWith("M_Exhibit_", System.StringComparison.Ordinal))
            {
                Debug.LogWarning("[HallStatic] 固定展台存在未映射的运行时材质：" + src.name + "（" + mr.name + "）");
            }
        }
    }
}
