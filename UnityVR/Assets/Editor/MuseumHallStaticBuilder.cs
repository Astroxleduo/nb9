using System.Collections.Generic;
using System.IO;
using System.Text;
using NB9.Exhibits;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ⑧ 固化展厅为静态资源（两展厅重构版）：
/// 把 2 个展厅的外观（入口吊牌、展厅名牌、故事线牌、主题色地毯、立柱、主题色点光源；
/// 第二展厅按 3 个主题分组分别生成 Group_&lt;gid&gt; 子节点：分组吊牌、分组展牌、地毯、立柱、
/// 青瓷窑火 / 海晏堂宫墙 / 竹木陶格栅三套场景陈设）预先生成为场景根节点 _Halls/Hall_&lt;id&gt; 下的普通静态物体，
/// 每个节点挂 HallStaticMarker（分组节点额外记录 groupId）；材质保存为 Assets/Materials/Halls 下的 .mat 资源，
/// 文字用 Resources/Fonts/NB9Sans 持久化字体；并保存场景文件。
/// 运行时 HallManager 只按当前展厅 / 当前分组激活/隐藏对应静态节点，展厅里的文物模型仍由 ExhibitManager 动态加载。
/// 可重复执行（会先清掉旧的 _Halls 再重建）；改了 backend/content/exhibition_halls.json 后重新执行即可。
/// </summary>
public static class MuseumHallStaticBuilder
{
    public const string RootName = "_Halls";
    const string MatDir = "Assets/Materials/Halls";
    const string MatPrefix = "M_Hall_";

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
        // 材质工厂：把 HallSignage 用到的每一种材质写成 Assets/Materials/Halls/M_Hall_<key>.mat（可重复执行复用同一 .mat）
        HallSignage.MatFactory mats = delegate(string key, Color color, float smoothness, float metallic)
        {
            return GetOrCreateMat(MatPrefix + key, color, smoothness, metallic);
        };

        int nodeCount = 0;
        int textCount = 0;
        int lightCount = 0;
        int groupCount = 0;
        var report = new StringBuilder();
        report.Append("已固化 ").Append(catalog.halls.Count).Append(" 个展厅静态资源到场景「").Append(scene.name).Append("」：");

        for (int i = 0; i < catalog.halls.Count; i++)
        {
            HallDto hall = catalog.halls[i];
            if (hall == null || string.IsNullOrEmpty(hall.id)) continue;

            Transform stage = HallSignage.Build(root.transform, hall, i, catalog.halls.Count, mats);
            if (stage == null) continue;
            stage.name = "Hall_" + hall.id;
            bool isDefault = hall.id == defaultHallId;
            stage.gameObject.SetActive(isDefault);

            HallStaticMarker marker = stage.gameObject.AddComponent<HallStaticMarker>();
            marker.hallId = hall.id;
            marker.groupId = string.Empty;
            marker.hallName = hall.name;
            marker.hallIndex = i;
            EditorUtility.SetDirty(stage.gameObject);

            // 有分组的展厅（第二展厅）：按分组显式激活当前分组，其余分组节点保持隐藏
            if (hall.HasGroups())
            {
                string activeGroup = !string.IsNullOrEmpty(hall.active_group) ? hall.active_group : hall.default_group;
                if (hall.FindGroup(activeGroup) == null && hall.GroupCount() > 0) activeGroup = hall.groups[0].id;
                HallSignage.SetActiveGroup(stage, activeGroup);
                groupCount += hall.GroupCount();
            }

            int count = stage.GetComponentsInChildren<Transform>(true).Length - 1;
            int texts = stage.GetComponentsInChildren<TextMesh>(true).Length;
            int lights = stage.GetComponentsInChildren<Light>(true).Length;
            nodeCount += count;
            textCount += texts;
            lightCount += lights;
            report.Append("\n  · ").Append(hall.id).Append("「").Append(hall.name).Append("」 节点=").Append(count)
                  .Append(" 文字=").Append(texts).Append(" 灯=").Append(lights);
            if (hall.HasGroups()) report.Append(" 分组=").Append(hall.GroupCount());
            report.Append(isDefault ? "（默认显示）" : "");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        report.Append("\n合计节点=").Append(nodeCount).Append(" 文字=").Append(textCount).Append(" 灯=").Append(lightCount)
              .Append(" 分组=").Append(groupCount).Append("；材质目录=").Append(MatDir).Append("；场景已保存=").Append(saved).Append("。");
        report.Append("\n运行时由 HallManager 按当前展厅激活 Hall_<id>，第二展厅再按当前分组激活 Group_<gid>；展厅内文物模型仍动态加载。");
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
}
