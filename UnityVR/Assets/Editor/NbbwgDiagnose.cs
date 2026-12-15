using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class NbbwgDiagnose
{
    const string PrefKey = "NbbwgDiag_v1";
    const string OutPath = "C:/bl_tmp/unity_render.png";

    [InitializeOnLoadMethod]
    static void AutoRun()
    {
        if (EditorPrefs.GetBool(PrefKey, false)) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(PrefKey, false)) return;
            EditorPrefs.SetBool(PrefKey, true);
            Run();
        };
    }

    [MenuItem("Tools/宁波博物馆/诊断材质并渲染")]
    public static void Run()
    {
        var root = GameObject.Find("宁波博物馆");
        if (root == null)
        {
            Debug.LogError("[Diag] 场景里找不到 宁波博物馆");
            return;
        }

        var renderers = root.GetComponentsInChildren<Renderer>();
        var mats = new HashSet<Material>();
        foreach (var r in renderers)
            foreach (var m in r.sharedMaterials)
                if (m != null) mats.Add(m);

        Debug.Log("[Diag] RENDERERS=" + renderers.Length + " MATERIALS=" + mats.Count);

        int withTex = 0;
        foreach (var m in mats)
        {
            string texName = "NONE";
            if (m.HasProperty("_MainTex"))
            {
                var t = m.GetTexture("_MainTex");
                if (t != null) { texName = t.name; withTex++; }
            }
            string color = m.HasProperty("_Color") ? m.GetColor("_Color").ToString() : "-";
            Debug.Log("[Diag] MAT|" + m.name + "|shader=" + m.shader.name + "|tex=" + texName + "|color=" + color);
        }
        Debug.Log("[Diag] WITH_TEXTURE=" + withTex + " / " + mats.Count);

        // 重新取景
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        Debug.Log("[Diag] BOUNDS center=" + b.center + " size=" + b.size);

        var cam = Camera.main;
        if (cam == null) { Debug.LogError("[Diag] 没有 Main Camera"); return; }

        float span = Mathf.Max(b.size.x, b.size.z);
        cam.transform.position = b.center + new Vector3(0f, span * 0.35f, -span * 0.55f);
        cam.transform.LookAt(b.center);
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = Mathf.Max(3000f, span * 5f);
        cam.fieldOfView = 55f;

        int w = 1280, h = 720;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;

        Directory.CreateDirectory("C:/bl_tmp");
        File.WriteAllBytes(OutPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();

        Debug.Log("[Diag] RENDER_SAVED " + OutPath);
    }
}
