using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// T15：把 12 块展板按 backend/content/exhibits.json 的 panels 数据布置到当前场景。
/// 幂等菜单：重复执行会重建本脚本创建的 _VR_Panels 根节点（不触碰其它对象）；
/// 仅创建无碰撞的 Quad 牌面 + 薄边框，不阻挡漫游与射线拾取。
/// 注意：展板牌面贴图位于 Assets/Textures/Panels/<panel-id>.png（由 tools/generate_panel_textures.py 生成）；
/// 展板朝向约定：面板本地正面为 +Z（Quad 绕 Y 旋转 180° 实现）；按 position/rotation 摆放后朝向大厅内侧。
/// </summary>
public static class PanelBoardSetup
{
    const string RootName = "_VR_Panels";
    const string TextureDir = "Assets/Textures/Panels";
    const string MaterialDir = "Assets/Materials/Panels";

    [Serializable]
    class PanelDto
    {
        public string id;
        public string title;
        public string body;
        public string exhibit_id;
        public float[] position;
        public float[] rotation;
        public float width = 1.8f;
        public float height = 1.2f;
    }

    [Serializable]
    class PanelFile
    {
        public int version;
        public PanelDto[] panels;
    }

    [MenuItem("Tools/宁波博物馆/⑧ 布置展板（12 块）", false, 38)]
    public static void BuildAll()
    {
        string dataPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "backend", "content", "exhibits.json"));
        if (!File.Exists(dataPath))
        {
            Debug.LogError("[Panels] 找不到展板清单：" + dataPath);
            return;
        }

        PanelFile file;
        try
        {
            file = JsonUtility.FromJson<PanelFile>(File.ReadAllText(dataPath));
        }
        catch (Exception ex)
        {
            Debug.LogError("[Panels] 读取展板清单失败：" + ex.Message);
            return;
        }
        if (file == null || file.panels == null || file.panels.Length == 0)
        {
            Debug.LogError("[Panels] 展板清单为空或格式不合规：" + dataPath);
            return;
        }

        EnsureFolder("Assets/Materials");
        EnsureFolder(MaterialDir);

        GameObject root = GameObject.Find(RootName);
        if (root != null)
        {
            // 幂等：只清理本脚本创建的根节点（固定名称 _VR_Panels）
            UnityEngine.Object.DestroyImmediate(root);
        }
        root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create _VR_Panels");

        Material frameMat = GetOrCreateFrameMaterial();
        Shader shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Diffuse");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        int built = 0, missingTex = 0;
        foreach (PanelDto p in file.panels)
        {
            if (p == null || string.IsNullOrEmpty(p.id)) continue;
            string texPath = TextureDir + "/" + p.id + ".png";
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                missingTex++;
                Debug.LogWarning("[Panels] 缺少贴图：" + texPath + "（请先运行 tools/generate_panel_textures.py）");
                continue;
            }
            if (shader == null)
            {
                Debug.LogError("[Panels] 找不到可用 Shader（Standard/Diffuse/Sprites/Default）");
                return;
            }
            Material mat = GetOrCreatePanelMaterial(p.id, tex, shader);

            Vector3 pos = ToVector3(p.position, new Vector3(0f, 1.6f, 0f));
            Vector3 euler = ToVector3(p.rotation, Vector3.zero);
            float w = Mathf.Max(0.3f, p.width);
            float h = Mathf.Max(0.2f, p.height);

            GameObject panel = new GameObject("Panel_" + p.id);
            panel.transform.SetParent(root.transform, false);
            panel.transform.position = pos;
            panel.transform.rotation = Quaternion.Euler(euler);

            // 牌面：Unity Quad 默认可见面法线为 -Z；旋转 180° 后本地正面为 +Z，
            // 配合清单 rotation 后朝向大厅内侧（南 0° 朝北、西 90° 朝东、东 -90° 朝西、北 180° 朝南）。
            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Quad);
            board.name = "Board";
            UnityEngine.Object.DestroyImmediate(board.GetComponent<Collider>());
            board.transform.SetParent(panel.transform, false);
            board.transform.localPosition = Vector3.zero;
            board.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            board.transform.localScale = new Vector3(w, h, 1f);
            MeshRenderer br = board.GetComponent<MeshRenderer>();
            br.sharedMaterial = mat;
            br.shadowCastingMode = ShadowCastingMode.Off;
            br.receiveShadows = false;

            // 薄边框/背板：无碰撞，放在牌面后侧（本地 -Z）
            GameObject frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "Frame";
            UnityEngine.Object.DestroyImmediate(frame.GetComponent<Collider>());
            frame.transform.SetParent(panel.transform, false);
            frame.transform.localPosition = new Vector3(0f, 0f, -0.022f);
            frame.transform.localRotation = Quaternion.identity;
            frame.transform.localScale = new Vector3(w + 0.07f, h + 0.07f, 0.03f);
            MeshRenderer fr = frame.GetComponent<MeshRenderer>();
            fr.sharedMaterial = frameMat;
            fr.shadowCastingMode = ShadowCastingMode.Off;
            fr.receiveShadows = false;
            built++;
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = root;
        Debug.Log("[Panels] 布置展板 " + built + "/" + file.panels.Length + " 块（缺失贴图 " + missingTex + " 块），根节点 " + RootName + "；请在 Game 视图确认朝向与遮挡后保存场景。");
    }

    [MenuItem("Tools/宁波博物馆/⑧b 移除展板", false, 39)]
    public static void RemoveAll()
    {
        GameObject root = GameObject.Find(RootName);
        if (root == null)
        {
            Debug.Log("[Panels] 场景中没有 " + RootName);
            return;
        }
        UnityEngine.Object.DestroyImmediate(root);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[Panels] 已移除 " + RootName + "（材质与贴图保留在 Assets 下）");
    }

    static Vector3 ToVector3(float[] a, Vector3 fallback)
    {
        if (a == null || a.Length < 3) return fallback;
        return new Vector3(a[0], a[1], a[2]);
    }

    static void EnsureFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath)) return;
        string parent = Path.GetDirectoryName(assetPath).Replace("\\", "/");
        string leaf = Path.GetFileName(assetPath);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }

    static Material GetOrCreatePanelMaterial(string id, Texture2D tex, Shader shader)
    {
        string matPath = MaterialDir + "/M_Panel_" + id + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.shader = shader;
        mat.mainTexture = tex;
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.12f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material GetOrCreateFrameMaterial()
    {
        string matPath = MaterialDir + "/M_Panel_Frame.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        Shader shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Diffuse");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (mat == null)
        {
            if (shader == null) return null;
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        if (shader != null) mat.shader = shader;
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.10f, 0.085f, 0.07f, 1f));
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.35f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.25f);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
