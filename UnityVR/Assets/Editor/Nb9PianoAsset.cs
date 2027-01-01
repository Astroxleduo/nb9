using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

/// <summary>
/// R87：新三角钢琴资产（CC0，grab3d.com，grand-piano-light.fbx + 从同源 light.glb 提取的 1024px PBR 贴图）。
/// 统一负责贴图导入设置、Standard 材质生成与实例化，供场景替换工具与 MuseumInteriorSetup 复用。
/// </summary>
public static class Nb9PianoAsset
{
    public const string FbxPath = "Assets/Models/Piano/grand-piano-light.fbx";
    public const string MaterialFolder = "Assets/Materials/Piano";
    public const string TextureFolder = "Assets/Models/Piano/Textures";

    public static readonly string[] TexturedParts = { "bench", "body", "fallboard", "lid", "stick" };

    public static readonly Dictionary<string, string> ModelNodeToMaterial = new Dictionary<string, string>
    {
        { "grand-piano_bench", "Piano_Bench" },
        { "grand-piano_body", "Piano_Body" },
        { "grand-piano_fallboard", "Piano_Fallboard" },
        { "grand-piano_lid", "Piano_Lid" },
        { "grand-piano_stick", "Piano_Stick" },
        { "grand-piano_strings_bass", "Piano_String_Bass" },
        { "grand-piano_strings_steel", "Piano_String_Steel" },
    };

    /// <summary>统一贴图导入设置：基础色 sRGB，金属度/光滑度贴图线性且关闭 sRGB，Clamp，1024。</summary>
    public static void EnsureTexturesImported()
    {
        if (!AssetDatabase.IsValidFolder(TextureFolder)) return;
        foreach (string part in TexturedParts)
        {
            ConfigureTexture(TextureFolder + "/piano_" + part + "_basecolor.jpg", true);
            ConfigureTexture(TextureFolder + "/piano_" + part + "_metalsmooth.png", false);
        }
    }

    static void ConfigureTexture(string path, bool sRGB)
    {
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }
        TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;
        bool changed = false;
        if (imp.sRGBTexture != sRGB) { imp.sRGBTexture = sRGB; changed = true; }
        if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; changed = true; }
        if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; changed = true; }
        if (imp.anisoLevel != 4) { imp.anisoLevel = 4; changed = true; }
        if (imp.mipmapEnabled != true) { imp.mipmapEnabled = true; changed = true; }
        if (changed) imp.SaveAndReimport();
    }

    /// <summary>创建或更新 7 个钢琴 Standard 材质；可重复运行。</summary>
    public static void EnsureMaterials()
    {
        EnsureTexturesImported();
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials", "Piano");

        foreach (string part in TexturedParts)
        {
            string matName = "Piano_" + char.ToUpperInvariant(part[0]) + part.Substring(1);
            Texture2D baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/piano_" + part + "_basecolor.jpg");
            Texture2D msTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "/piano_" + part + "_metalsmooth.png");
            Material mat = LoadOrCreateStandard(matName);
            mat.SetColor("_Color", Color.white);
            mat.SetTexture("_MainTex", baseTex);
            mat.SetTexture("_MetallicGlossMap", msTex);
            mat.SetFloat("_Metallic", 1f);
            mat.SetFloat("_Glossiness", 0.5f);
            mat.SetFloat("_GlossMapScale", 1f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_GlossyReflections", 1f);
            mat.EnableKeyword("_METALLICGLOSSMAP");
            EditorUtility.SetDirty(mat);
        }

        // glTF 常量色金属弦：factor 为线性值，Standard 的 _Color 用 sRGB。
        ConfigureConstantMaterial("Piano_String_Bass", new Color(0.76815f, 0.47353f, 0.10224f), 0.55f, 0.65f);
        ConfigureConstantMaterial("Piano_String_Steel", new Color(0.57112f, 0.60383f, 0.65837f), 0.55f, 0.65f);
        AssetDatabase.SaveAssets();
    }

    static Material LoadOrCreateStandard(string matName)
    {
        string path = MaterialFolder + "/" + matName + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Standard"));
            mat.name = matName;
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            Shader std = Shader.Find("Standard");
            if (mat.shader != std) mat.shader = std;
        }
        return mat;
    }

    static void ConfigureConstantMaterial(string matName, Color linearColor, float metallic, float glossiness)
    {
        Material mat = LoadOrCreateStandard(matName);
        Color c = new Color(
            Mathf.LinearToGammaSpace(linearColor.r),
            Mathf.LinearToGammaSpace(linearColor.g),
            Mathf.LinearToGammaSpace(linearColor.b),
            1f);
        mat.SetColor("_Color", c);
        mat.SetTexture("_MainTex", null);
        mat.SetTexture("_MetallicGlossMap", null);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Glossiness", glossiness);
        mat.SetFloat("_SpecularHighlights", 1f);
        mat.SetFloat("_GlossyReflections", 1f);
        mat.DisableKeyword("_METALLICGLOSSMAP");
        EditorUtility.SetDirty(mat);
    }

    /// <summary>把 7 个自建材质按模型节点名分配给 FBX 实例的 MeshRenderer。</summary>
    public static int ApplyMaterials(GameObject pianoModel)
    {
        if (pianoModel == null) return 0;
        int applied = 0;
        foreach (MeshRenderer r in pianoModel.GetComponentsInChildren<MeshRenderer>(true))
        {
            string key = r.name;
            // Unity 会把 FBX 节点名中的部分字符清理，这里做包含匹配兜底。
            string matName = null;
            if (!ModelNodeToMaterial.TryGetValue(key, out matName))
            {
                foreach (KeyValuePair<string, string> kv in ModelNodeToMaterial)
                {
                    if (key != null && key.Contains(kv.Key)) { matName = kv.Value; break; }
                }
            }
            if (matName == null) continue;
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/" + matName + ".mat");
            if (mat == null) continue;
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            applied++;
        }
        return applied;
    }

    /// <summary>
    /// 在 parent 下生成新钢琴根节点（沿用旧程序化钢琴的根 yaw 与 1.18 缩放）。
    /// FBX 导入后模型本地轴为：X 宽、Y 为琴身长轴（琴凳/键盘在 -Y）、Z 向上；
    /// 用 LookRotation(up→+Y, forward→+Z) 把琴键转到 -Z（与原程序化钢琴一致，面向南侧 8 号热点）。
    /// 返回 null 表示资产缺失。
    /// </summary>
    public static GameObject TrySpawn(Transform parent, string name, Vector3 localPos, float yaw, float scale)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (prefab == null)
        {
            Debug.LogWarning("[Piano] 找不到新钢琴资产：" + FbxPath);
            return null;
        }
        EnsureMaterials();
        GameObject root = new GameObject(name);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        root.transform.localScale = Vector3.one * scale;

        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (model == null) model = Object.Instantiate(prefab);
        model.name = "grand-piano-light";
        model.transform.SetParent(root.transform, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
        model.transform.localScale = Vector3.one;

        int mats = ApplyMaterials(model);
        Debug.Log("[Piano] 新钢琴已放置：" + name + " pos=" + localPos.ToString("F2") + " yaw=" + yaw + " scale=" + scale + " mats=" + mats);
        return root;
    }
}
