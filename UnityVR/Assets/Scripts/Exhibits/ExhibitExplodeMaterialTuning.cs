using System;
using System.Collections.Generic;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// R66：拆解模型运行时材质校准（只改本次实例化的 glTF 材质，不动磁盘 GLB）。
    /// 1) 银殿旧版：M_Palace_Gold/Silver 的 metallicFactor 缺省为 1.0，在无反射探针的展厅里金属只吃实时高光，
    ///    整体会渲染成纯黑剪影；这里把金属度降到 0.32 并轻微提亮底色、补一点自发光，恢复金银层次。
    /// 2) 竹鹿杯：M_Deer_Bamboo / M_Lingzhi 的底色贴图本身偏黄（均值约 R153/G125/B74），叠加展厅暖光与 clearcoat
    ///    后过曝发金；这里把 baseColorFactor 冷调压暗、提高粗糙度并降低 clearcoat，让竹色回到温润褐黄。
    /// </summary>
    public static class ExhibitExplodeMaterialTuning
    {
        public static bool Enabled = true;

        static readonly int BaseColorId = Shader.PropertyToID("baseColorFactor");
        static readonly int MetallicId = Shader.PropertyToID("metallicFactor");
        static readonly int RoughnessId = Shader.PropertyToID("roughnessFactor");
        static readonly int EmissiveId = Shader.PropertyToID("emissiveFactor");
        static readonly int ClearcoatId = Shader.PropertyToID("clearcoatFactor");

        public static int Apply(GameObject root, string exhibitId, bool legacyVariant)
        {
            if (!Enabled || root == null || string.IsNullOrEmpty(exhibitId)) return 0;
            bool silverLegacy = exhibitId == "silver_palace" && legacyVariant;
            bool bambooDeer = exhibitId == "bamboo_deer_cup";
            if (!silverLegacy && !bambooDeer) return 0;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            HashSet<int> seen = new HashSet<int>();
            int changed = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                if (mats == null) continue;
                for (int mi = 0; mi < mats.Length; mi++)
                {
                    Material m = mats[mi];
                    if (m == null || !seen.Add(m.GetInstanceID())) continue;
                    string n = (m.name ?? string.Empty).ToLowerInvariant();
                    if (silverLegacy && (n.Contains("palace_gold") || n.Contains("palace_silver")))
                    {
                        TuneSilverPalace(m, n.Contains("palace_gold"));
                        changed++;
                    }
                    else if (bambooDeer && (n.Contains("deer_bamboo") || n.Contains("lingzhi")))
                    {
                        TuneBambooDeer(m);
                        changed++;
                    }
                }
            }
            if (changed > 0)
            {
                Nb9Log.V("[ExplodeTuning] " + exhibitId + (legacyVariant ? "（旧版）" : string.Empty) + " 校准材质 " + changed + " 个");
            }
            return changed;
        }

        static void TuneSilverPalace(Material m, bool gold)
        {
            if (!m.HasProperty(MetallicId)) return;
            Color baseColor = m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
            if (gold)
            {
                m.SetColor(BaseColorId, new Color(baseColor.r * 1.10f, baseColor.g * 1.02f, baseColor.b * 0.86f, 1f));
                if (m.HasProperty(EmissiveId)) m.SetColor(EmissiveId, new Color(0.035f, 0.026f, 0.012f, 1f));
            }
            else
            {
                m.SetColor(BaseColorId, new Color(baseColor.r * 1.06f, baseColor.g * 1.07f, baseColor.b * 1.08f, 1f));
                if (m.HasProperty(EmissiveId)) m.SetColor(EmissiveId, new Color(0.025f, 0.026f, 0.028f, 1f));
            }
            m.SetFloat(MetallicId, 0.32f);
            if (m.HasProperty(RoughnessId) && m.GetFloat(RoughnessId) < 0.85f) m.SetFloat(RoughnessId, 0.85f);
        }

        static void TuneBambooDeer(Material m)
        {
            if (m.HasProperty(BaseColorId))
            {
                Color baseColor = m.GetColor(BaseColorId);
                m.SetColor(BaseColorId, new Color(baseColor.r * 0.72f, baseColor.g * 0.78f, baseColor.b * 0.88f, baseColor.a));
            }
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, 0f);
            if (m.HasProperty(RoughnessId)) m.SetFloat(RoughnessId, Mathf.Max(m.GetFloat(RoughnessId), 1.15f));
            if (m.HasProperty(ClearcoatId)) m.SetFloat(ClearcoatId, 0.08f);
        }
    }
}
