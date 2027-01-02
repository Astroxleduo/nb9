using System;
using System.Collections.Generic;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展品材质运行时纠偏/提亮：
    /// - R66 起修正青铜钺与圆明园兽首在无反射探针的展厅里金属度过高/底色偏暗导致像剪影的问题；
    ///   并补回特别展中源文件缺少底色贴图（baseColorTexture）导致默认纯白的模型（英式边椅、舞者雕塑、西晋官印）。
    /// - R98 起修正「很多文物发灰」：部分 GLB（莲鹤方壶、曾侯乙铜鉴缶、葡萄花鸟纹银香囊等）导出了白色默认底色，
    ///   且不少无贴图金属材质（银殿、银塔、青铜器等）在展厅没有环境反射时只剩灰/黑高光。这里给缺失的底色补上
    ///   铜/青铜锈/银/鎏金等固有色，并把无贴图材质的金属度收敛到可读范围、补一点自发光避免暗部糊成灰块。
    /// 不改共享资产文件，只调整加载到场景里的 glTF 材质实例，重复调用幂等。
    /// </summary>
    public static class ExhibitDisplayPolish
    {
        const string GltfShader = "glTF/PbrMetallicRoughness";
        static readonly HashSet<int> Polished = new HashSet<int>();
        static readonly int BaseColorId = Shader.PropertyToID("baseColorFactor");
        static readonly int BaseColorTexId = Shader.PropertyToID("baseColorTexture");
        static readonly int MetallicFactorId = Shader.PropertyToID("metallicFactor");
        static readonly int RoughnessFactorId = Shader.PropertyToID("roughnessFactor");
        static readonly int EmissiveFactorId = Shader.PropertyToID("emissiveFactor");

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
            bool pagoda = exhibitId == "silver_pagoda";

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
                    bool untextured = IsUntextured(mat);
                    if ((chair || dancer || seal) && !IsUntexturedWhite(mat)) continue;
                    if (!Polished.Add(mat.GetInstanceID())) continue;

                    if (TryFixKnownUntextured(mat, mat.name)) continue;

                    // R98：部分 GLB 的 primitive 缺少 material 索引，glTFast 会生成白灰默认材质；
                    // 银塔缺索引的部分应按银胎处理，其余模型按中性铜灰兜底，避免整块纯白/亮灰。
                    if (mat.name != null && mat.name.IndexOf("glTF-Default", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (pagoda) ApplySolid(mat, 0.72f, 0.73f, 0.75f, 0.42f, 0.38f, 0.05f);
                        else ApplySolid(mat, 0.55f, 0.52f, 0.47f, 0.28f, 0.58f, 0.04f);
                        continue;
                    }

                    if (axe)
                    {
                        mat.SetColor(BaseColorId, new Color(1.15f, 1.10f, 1.00f, 1f));
                        mat.SetFloat(MetallicFactorId, 0.35f);
                        mat.SetFloat(RoughnessFactorId, 0.65f);
                        mat.SetColor(EmissiveFactorId, new Color(0.10f, 0.07f, 0.04f, 1f));
                    }
                    else if (zodiac)
                    {
                        Color baseColor = mat.GetColor(BaseColorId);
                        mat.SetColor(BaseColorId, new Color(baseColor.r * 1.35f, baseColor.g * 1.30f, baseColor.b * 1.22f, 1f));
                        if (mat.GetFloat(MetallicFactorId) > 0.55f) mat.SetFloat(MetallicFactorId, 0.55f);
                        if (mat.GetFloat(RoughnessFactorId) < 0.45f) mat.SetFloat(RoughnessFactorId, 0.45f);
                        mat.SetColor(EmissiveFactorId, new Color(0.07f, 0.055f, 0.04f, 1f));
                    }
                    else if (chair)
                    {
                        // 英式边椅 1750–60：桃花心木/胡桃木质感（源 GLB 仅有 AO 与法线，无底色贴图）
                        mat.SetColor(BaseColorId, new Color(0.48f, 0.31f, 0.17f, 1f));
                        mat.SetFloat(MetallicFactorId, 0f);
                        mat.SetFloat(RoughnessFactorId, 0.58f);
                        mat.SetColor(EmissiveFactorId, new Color(0.045f, 0.030f, 0.016f, 1f));
                    }
                    else if (dancer)
                    {
                        // 舞者人物雕塑：做旧青铜/陶土质感，避免整件纯白
                        mat.SetColor(BaseColorId, new Color(0.52f, 0.40f, 0.30f, 1f));
                        mat.SetFloat(MetallicFactorId, 0.08f);
                        mat.SetFloat(RoughnessFactorId, 0.72f);
                        mat.SetColor(EmissiveFactorId, new Color(0.040f, 0.032f, 0.024f, 1f));
                    }
                    else if (seal)
                    {
                        // 「晋归义胡王」印：古铜/石质印信质感
                        mat.SetColor(BaseColorId, new Color(0.46f, 0.36f, 0.20f, 1f));
                        mat.SetFloat(MetallicFactorId, 0.30f);
                        mat.SetFloat(RoughnessFactorId, 0.50f);
                        mat.SetColor(EmissiveFactorId, new Color(0.035f, 0.028f, 0.016f, 1f));
                    }
                    else if (untextured)
                    {
                        // R98 通用兜底：无贴图的金属/鎏金/银材质在展厅无反射探针时只剩灰黑高光。
                        // 收敛金属度让固有色能被灯光照亮，太光滑的临时提高粗糙度，暗部补一点自发光保留层次。
                        SoftenUntexturedMetal(mat);
                    }
                }
            }
        }

        static bool IsTextured(Material mat)
        {
            return mat.HasProperty(BaseColorTexId) && mat.GetTexture(BaseColorTexId) != null;
        }

        static bool IsUntextured(Material mat)
        {
            return !IsTextured(mat);
        }

        static bool IsUntexturedWhite(Material mat)
        {
            if (IsTextured(mat)) return false;
            if (!mat.HasProperty(BaseColorId)) return true;
            Color c = mat.GetColor(BaseColorId);
            return c.r >= 0.92f && c.g >= 0.92f && c.b >= 0.92f;
        }

        /// <summary>
        /// R98：修正 GLB 导出缺失 baseColorFactor 的已知材质（默认白底会渲染成灰白/亮灰），
        /// 同时把固有色设为与同件其它材质协调的铜/青铜锈/银/鎏金色。
        /// </summary>
        static bool TryFixKnownUntextured(Material mat, string matName)
        {
            switch (matName)
            {
                case "LH_古铜主":
                    ApplySolid(mat, 0.30f, 0.21f, 0.11f, 0.45f, 0.50f, 0.032f);
                    return true;
                case "JJ_青铜锈体":
                    ApplySolid(mat, 0.18f, 0.27f, 0.20f, 0.32f, 0.60f, 0.018f);
                    return true;
                case "JJ_金眸":
                    ApplySolid(mat, 1.00f, 0.66f, 0.20f, 0.45f, 0.32f, 0f);
                    return true;
                case "XG_银胎镂空":
                case "XG_纹饰亮银":
                case "XG_口沿银":
                case "XG_链银":
                    ApplySolid(mat, 0.60f, 0.61f, 0.63f, 0.42f, 0.38f, 0.030f);
                    return true;
                case "XG_鎏金":
                    ApplySolid(mat, 0.78f, 0.55f, 0.18f, 0.42f, 0.34f, 0f);
                    return true;
            }
            return false;
        }

        static void ApplySolid(Material mat, float r, float g, float b, float metallic, float roughness, float emissiveBoost)
        {
            mat.SetColor(BaseColorId, new Color(r, g, b, 1f));
            mat.SetFloat(MetallicFactorId, metallic);
            mat.SetFloat(RoughnessFactorId, roughness);
            if (emissiveBoost > 0f && !HasEmissive(mat))
                mat.SetColor(EmissiveFactorId, new Color(r * emissiveBoost, g * emissiveBoost, b * emissiveBoost, 1f));
        }

        static bool HasEmissive(Material mat)
        {
            if (!mat.HasProperty(EmissiveFactorId)) return false;
            Color e = mat.GetColor(EmissiveFactorId);
            return e.r + e.g + e.b > 0.06f;
        }

        static void SoftenUntexturedMetal(Material mat)
        {
            if (!mat.HasProperty(MetallicFactorId)) return;
            float metallic = mat.GetFloat(MetallicFactorId);
            if (metallic <= 0.45f) return;
            mat.SetFloat(MetallicFactorId, 0.45f);
            if (mat.HasProperty(RoughnessFactorId))
            {
                float rough = mat.GetFloat(RoughnessFactorId);
                if (rough < 0.42f) mat.SetFloat(RoughnessFactorId, 0.42f);
            }
            if (!HasEmissive(mat) && mat.HasProperty(BaseColorId))
            {
                Color c = mat.GetColor(BaseColorId);
                const float k = 0.09f;
                mat.SetColor(EmissiveFactorId, new Color(c.r * k, c.g * k, c.b * k, 1f));
            }
        }
    }
}
