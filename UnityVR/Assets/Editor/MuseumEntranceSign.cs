using System.Collections.Generic;
using Museum.Preview;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ⑦ 入口竖匾与出生点：
/// 1) 把模型里原本空白的竖向广告牌（EP004，x≈-21.8, y 13~15.7）换成竖匾「宁波博物馆」；
/// 2) 把出生点（_PlayerSpawn_Plaza / _VR_Player / HUD 热点 1）移到正门前的木栈桥上，面向正门。
/// 可重复执行。
/// </summary>
public static class MuseumEntranceSign
{
    const string TexDir = "Assets/Textures";
    const string MatDir = "Assets/Materials";
    const string TexVPath = TexDir + "/EntranceSign_V.png";
    const string MatVPath = MatDir + "/M_SignPlaqueV.mat";

    // 出生点：正门前木栈桥上（栈桥面 y=0.20），面向 +Z 正门
    static readonly Vector3 SpawnPos = new Vector3(-0.65f, 0.20f, -73.5f);

    [MenuItem("Tools/宁波博物馆/⑦ 入口竖匾与出生点", false, 37)]
    public static void Apply()
    {
        var report = new System.Text.StringBuilder();
        report.AppendLine("=== 入口竖匾与出生点 ===");

        AssetDatabase.Refresh();
        var texV = AssetDatabase.LoadAssetAtPath<Texture2D>(TexVPath);
        if (texV == null)
        {
            Debug.LogError("[Sign] 找不到牌匾贴图：" + TexVPath);
            return;
        }
        if (!AssetDatabase.IsValidFolder(TexDir)) AssetDatabase.CreateFolder("Assets", "Textures");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets", "Materials");

        var matV = GetOrCreateSignMat(MatVPath, texV);

        // ---- 竖匾：替换模型里原先空白的 EP004 广告牌材质
        var ep004 = GameObject.Find("3d66-Editable_Poly-23572205-004");
        if (ep004 != null)
        {
            var mr = ep004.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterials = new[] { matV };
                EditorUtility.SetDirty(mr);
                report.AppendLine("竖匾：EP004 材质已替换为 " + matV.name + " bounds=" + mr.bounds.min.ToString("F1") + ".." + mr.bounds.max.ToString("F1"));
            }
        }
        else
        {
            report.AppendLine("警告：找不到 EP004 竖向广告牌");
        }

        // ---- 出生点：正门前木栈桥
        var plaza = GameObject.Find("_PlayerSpawn_Plaza");
        if (plaza != null)
        {
            plaza.transform.position = SpawnPos;
            plaza.transform.rotation = Quaternion.identity;
            EditorUtility.SetDirty(plaza);
            report.AppendLine("_PlayerSpawn_Plaza=" + SpawnPos.ToString("F2"));
        }
        var player = GameObject.Find("_VR_Player");
        if (player != null)
        {
            player.transform.position = new Vector3(SpawnPos.x, SpawnPos.y + 0.10f, SpawnPos.z);
            player.transform.rotation = Quaternion.identity;
            var fpc = player.GetComponent<FirstPersonController>();
            if (fpc != null && plaza != null)
            {
                fpc.respawnPoint = plaza.transform;
                EditorUtility.SetDirty(fpc);
            }
            var hud = player.GetComponent<PanoramaHUD>();
            if (hud != null && hud.hotspots != null && hud.hotspots.Length > 0)
            {
                hud.hotspots[0].title = "入口广场";
                hud.hotspots[0].position = SpawnPos;
                hud.hotspots[0].yaw = 0f;
                EditorUtility.SetDirty(hud);
            }
            EditorUtility.SetDirty(player);
            report.AppendLine("_VR_Player=" + player.transform.position.ToString("F2") + " 朝向 +Z（正门）");
        }

        Physics.SyncTransforms();
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        report.AppendLine("场景保存=" + saved);
        Debug.Log(report.ToString());
    }

    static Material GetOrCreateSignMat(string path, Texture2D tex)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var sh = Shader.Find("Nbbwg/DoubleSided");
        if (sh == null) sh = Shader.Find("Standard");
        if (mat == null)
        {
            mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.shader != sh) mat.shader = sh;
        mat.SetColor("_Color", Color.white);
        mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.2f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        if (mat.HasProperty("_BackSheen")) mat.SetFloat("_BackSheen", 0.35f);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
