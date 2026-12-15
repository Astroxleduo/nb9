using System.Collections.Generic;
using Museum.Preview;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ⑦ 入口牌匾与出生点：
/// 1) 在正门（南立面双开玻璃门，x=-0.65, z=-65.4）门楣上方挂横匾「宁波博物馆」；
/// 2) 把模型里原本空白的竖向广告牌（EP004，x≈-21.8, y 13~15.7）换成竖匾「宁波博物馆」；
/// 3) 把出生点（_PlayerSpawn_Plaza / _VR_Player / HUD 热点 1）移到正门前的木栈桥上，面向正门与牌匾。
/// 可重复执行。
/// </summary>
public static class MuseumEntranceSign
{
    const string TexDir = "Assets/Textures";
    const string MatDir = "Assets/Materials";
    const string TexHPath = TexDir + "/EntranceSign_H.png";
    const string TexVPath = TexDir + "/EntranceSign_V.png";
    const string MatHPath = MatDir + "/M_SignPlaqueH.mat";
    const string MatVPath = MatDir + "/M_SignPlaqueV.mat";
    const string SignRoot = "_VR_EntranceSign";

    // 出生点：正门前木栈桥上（栈桥面 y=0.20），面向 +Z 正门，站在能完整看到门牌的位置
    static readonly Vector3 SpawnPos = new Vector3(-0.65f, 0.20f, -73.5f);
    // 横匾：门楣上方，必须凸出墙面（墙面南面实测 z=-65.435），否则会埋进墙体从外面看不见
    static readonly Vector3 PlaquePos = new Vector3(-0.65f, 4.12f, -65.493f);
    static readonly Vector2 PlaqueSize = new Vector2(4.30f, 0.97f);
    // 铜色底板中心 z（板厚 0.05，前表面 = z - 0.025）
    static readonly float PlaqueBackZ = -65.465f;

    [MenuItem("Tools/宁波博物馆/⑦ 入口牌匾与出生点", false, 37)]
    public static void Apply()
    {
        var report = new System.Text.StringBuilder();
        report.AppendLine("=== 入口牌匾与出生点 ===");

        AssetDatabase.Refresh();
        var texH = AssetDatabase.LoadAssetAtPath<Texture2D>(TexHPath);
        var texV = AssetDatabase.LoadAssetAtPath<Texture2D>(TexVPath);
        if (texH == null || texV == null)
        {
            Debug.LogError("[Sign] 找不到牌匾贴图：" + TexHPath + " / " + TexVPath);
            return;
        }
        if (!AssetDatabase.IsValidFolder(TexDir)) AssetDatabase.CreateFolder("Assets", "Textures");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets", "Materials");

        var matH = GetOrCreateSignMat(MatHPath, texH);
        var matV = GetOrCreateSignMat(MatVPath, texV);
        var matBack = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_TourPortalBronze.mat");
        if (matBack == null) matBack = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_TourTravertine.mat");

        // ---- 横匾（正门门楣上方）
        var old = GameObject.Find(SignRoot);
        if (old != null) Object.DestroyImmediate(old);
        var setup = GameObject.Find("_VR_Setup");
        var rootGo = new GameObject(SignRoot);
        if (setup != null) rootGo.transform.SetParent(setup.transform, false);

        // 铜色底板（略薄，无碰撞）
        var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
        back.name = "Sign_H_Back";
        back.transform.SetParent(rootGo.transform, false);
        back.transform.position = new Vector3(PlaquePos.x, PlaquePos.y, PlaqueBackZ);
        back.transform.rotation = Quaternion.identity;
        back.transform.localScale = new Vector3(PlaqueSize.x + 0.10f, PlaqueSize.y + 0.10f, 0.05f);
        if (matBack != null) back.GetComponent<MeshRenderer>().sharedMaterial = matBack;
        var bc = back.GetComponent<Collider>();
        if (bc != null) Object.DestroyImmediate(bc);

        // 牌面（Quad，双面 Shader，无碰撞）
        var plate = GameObject.CreatePrimitive(PrimitiveType.Quad);
        plate.name = "Sign_H_Plate";
        plate.transform.SetParent(rootGo.transform, false);
        plate.transform.position = PlaquePos;
        plate.transform.rotation = Quaternion.identity;
        plate.transform.localScale = new Vector3(PlaqueSize.x, PlaqueSize.y, 1f);
        plate.GetComponent<MeshRenderer>().sharedMaterial = matH;
        var pc = plate.GetComponent<Collider>();
        if (pc != null) Object.DestroyImmediate(pc);
        report.AppendLine("横匾：" + PlaquePos.ToString("F2") + " 尺寸 " + PlaqueSize.x + "×" + PlaqueSize.y);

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
