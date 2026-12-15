using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 把 Assets/Models/nbbwg.fbx 实例化到当前场景，并调整相机取景。
// 编译后自动执行一次，也可通过菜单 Tools/宁波博物馆/放入当前场景 手动重跑。
public static class NbbwgImporter
{
    const string PrefKey = "NbbwgImported_v1";
    const string FbxPath = "Assets/Models/nbbwg.fbx";
    const string RootName = "宁波博物馆";

    [InitializeOnLoadMethod]
    static void AutoRun()
    {
        if (EditorPrefs.GetBool(PrefKey, false)) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(PrefKey, false)) return;
            EditorPrefs.SetBool(PrefKey, true);
            Import(false);
        };
    }

    [MenuItem("Tools/宁波博物馆/放入当前场景")]
    public static void ImportFromMenu()
    {
        Import(true);
    }

    static void Import(bool verbose)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (prefab == null)
        {
            Debug.LogError("[Nbbwg] 找不到模型：" + FbxPath);
            return;
        }

        var scene = SceneManager.GetActiveScene();

        var existing = GameObject.Find(RootName);
        GameObject root;
        if (existing != null)
        {
            root = existing;
        }
        else
        {
            root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            root.name = RootName;
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
        }

        // 统计包围盒
        var renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            Debug.LogWarning("[Nbbwg] 实例已创建，但没有任何 Renderer");
            return;
        }

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

        // 相机取景：站在模型南侧，抬高看向中心
        var cam = Camera.main;
        if (cam != null)
        {
            float span = Mathf.Max(b.size.x, b.size.z);
            Vector3 pos = b.center + new Vector3(0f, b.size.y * 0.8f + span * 0.12f, -span * 0.62f);
            cam.transform.position = pos;
            cam.transform.LookAt(b.center);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = Mathf.Max(2000f, span * 4f);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string msg = string.Format(
            "[Nbbwg] 导入完成：{0} 个渲染器，尺寸 {1:F1} x {2:F1} x {3:F1} 米，场景已保存",
            renderers.Length, b.size.x, b.size.y, b.size.z);
        if (verbose) Debug.Log(msg);
        else Debug.Log(msg);
    }
}
