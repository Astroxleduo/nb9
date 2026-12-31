using System;
using System.Collections.Generic;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展品材质运行时提亮：修正青铜钺与圆明园兽首在无反射探针的展厅里金属度过高/底色偏暗导致像剪影的问题；
    /// R66 起补充特别展中源文件缺少底色贴图（baseColorTexture）导致默认纯白的模型（英式边椅、舞者雕塑、西晋官印）。
    /// 不改共享资产文件，只调整加载到场景里的 glTF 材质实例，重复调用幂等。
    /// </summary>
    public static class ExhibitDisplayPolish
    {
        const string GltfShader = "glTF/PbrMetallicRoughness";
        static readonly HashSet<int> Polished = new HashSet<int>();
        static readonly int BaseColorId = Shader.PropertyToID("baseColorFactor");
        static readonly int BaseColorTexId = Shader.PropertyToID("baseColorTexture");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Polished.Clear();
        }

        public static void Apply(GameObject root, string exhibitId)
        {
            if (root == null || string.IsNullOrEmpty(exhibitId)) return;
            bool axe = exhibitId == "bronze_yue_rowing";
            bool zodiac = exhibitId.StartsWith("zodiac_", StringComparison.Ordinal);
            bool chair = exhibitId == "si_side_chair_1750_60";
            bool dancer = exhibitId == "si_figure_of_a_dancer";
            bool seal = exhibitId == "t15_c15_official_seal";
            if (!axe && !zodiac && !chair && !dancer && !seal) return;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                Material[] mats = renderer.sharedMaterials;
                if (mats == null) continue;
                for (int mi = 0; mi < mats.Length; mi++)
                {
                    Material mat = mats[mi];
                    if (mat == null || mat.shader == null) continue;
                    bool gltf = mat.shader.name == GltfShader;
                    if (!gltf && mat.shader.name.IndexOf("glTF", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if ((chair || dancer || seal) && !IsUntexturedWhite(mat)) continue;
                    if (!Polished.Add(mat.GetInstanceID())) continue;

                    if (axe)
                    {
                        mat.SetColor(BaseColorId, new Color(1.15f, 1.10f, 1.00f, 1f));
                        mat.SetFloat("metallicFactor", 0.35f);
                        mat.SetFloat("roughnessFactor", 0.65f);
                        mat.SetColor("emissiveFactor", new Color(0.10f, 0.07f, 0.04f, 1f));
                    }
                    else if (zodiac)
                    {
                        Color baseColor = mat.GetColor(BaseColorId);
                        mat.SetColor(BaseColorId, new Color(baseColor.r * 1.35f, baseColor.g * 1.30f, baseColor.b * 1.22f, 1f));
                        if (mat.GetFloat("metallicFactor") > 0.55f) mat.SetFloat("metallicFactor", 0.55f);
                        if (mat.GetFloat("roughnessFactor") < 0.45f) mat.SetFloat("roughnessFactor", 0.45f);
                        mat.SetColor("emissiveFactor", new Color(0.07f, 0.055f, 0.04f, 1f));
                    }
                    else if (chair)
                    {
                        // 英式边椅 1750–60：桃花心木/胡桃木质感（源 GLB 仅有 AO 与法线，无底色贴图）
                        mat.SetColor(BaseColorId, new Color(0.48f, 0.31f, 0.17f, 1f));
                        mat.SetFloat("metallicFactor", 0f);
                        mat.SetFloat("roughnessFactor", 0.58f);
                        mat.SetColor("emissiveFactor", new Color(0.045f, 0.030f, 0.016f, 1f));
                    }
                    else if (dancer)
                    {
                        // 舞者人物雕塑：做旧青铜/陶土质感，避免整件纯白
                        mat.SetColor(BaseColorId, new Color(0.52f, 0.40f, 0.30f, 1f));
                        mat.SetFloat("metallicFactor", 0.08f);
                        mat.SetFloat("roughnessFactor", 0.72f);
                        mat.SetColor("emissiveFactor", new Color(0.040f, 0.032f, 0.024f, 1f));
                    }
                    else
                    {
                        // 「晋归义胡王」印：古铜/石质印信质感
                        mat.SetColor(BaseColorId, new Color(0.46f, 0.36f, 0.20f, 1f));
                        mat.SetFloat("metallicFactor", 0.30f);
                        mat.SetFloat("roughnessFactor", 0.50f);
                        mat.SetColor("emissiveFactor", new Color(0.035f, 0.028f, 0.016f, 1f));
                    }
                }
            }
        }

        static bool IsUntexturedWhite(Material mat)
        {
            if (mat.HasProperty(BaseColorTexId) && mat.GetTexture(BaseColorTexId) != null) return false;
            if (!mat.HasProperty(BaseColorId)) return true;
            Color c = mat.GetColor(BaseColorId);
            return c.r >= 0.92f && c.g >= 0.92f && c.b >= 0.92f;
        }
    }
}