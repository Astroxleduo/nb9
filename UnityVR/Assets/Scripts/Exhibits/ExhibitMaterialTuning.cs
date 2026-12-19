using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展品材质微调：仅对越窑青瓷 / 青瓷类展品的釉面材质做温和的“显釉”校准，
    /// 不改 glTF 源文件、不改材质贴图与底色，也不影响非青瓷展品。
    ///
    /// 工程内 celadon_* 与 early_yue_lotus_cup 的釉面 glb 使用 glTFast Built-in 着色器
    /// `glTF/PbrMetallicRoughness`：metallicRoughnessTexture 的 G 通道（粗糙度）实测均值约 0.19，
    /// roughnessFactor=1.0 时有效光滑度 = 1 - 0.19 ≈ 0.81，略偏塑料高光；
    /// 将 roughnessFactor 校准到 1.45 后，光滑度约 0.72（落在建议的 0.55–0.75 釉面区间），
    /// 同时保留原有 metRough 贴图细节、法线贴图、AO 贴图与底色贴图。
    /// （该属性在 glTF 规范里通常为 0–1，但 glTFast 着色器直接做 texG * roughnessFactor 乘法，
    ///  运行时 Material.SetFloat 不会按 Inspector Range 截断，实测可保留 1.45。）
    /// </summary>
    public static class ExhibitMaterialTuning
    {
        /// <summary>总开关；ExhibitManager / ExtendedExhibitManager 也各自提供 Inspector 开关。</summary>
        public static bool Enabled = true;

        /// <summary>青瓷釉面带粗糙度贴图时的校准系数：0.19 * 1.45 ≈ 0.28 粗糙度 → 光滑度约 0.72。</summary>
        public const float CeladonRoughnessFactorWithMap = 1.45f;
        /// <summary>没有粗糙度贴图时的目标光滑度（中等偏高，避免塑料高光）。</summary>
        public const float CeladonTargetSmoothness = 0.64f;
        /// <summary>青瓷釉面按非金属（陶瓷）处理，金属度上限。</summary>
        public const float CeladonMaxMetallic = 0.08f;

        static readonly int RoughnessFactorId = Shader.PropertyToID("roughnessFactor");
        static readonly int MetallicFactorId = Shader.PropertyToID("metallicFactor");
        static readonly int MetallicRoughnessTexId = Shader.PropertyToID("metallicRoughnessTexture");
        static readonly int GlossinessFactorId = Shader.PropertyToID("glossinessFactor");
        static readonly int SpecGlossTexId = Shader.PropertyToID("specularGlossinessTexture");
        static readonly int StandardGlossinessId = Shader.PropertyToID("_Glossiness");
        static readonly int StandardMetallicId = Shader.PropertyToID("_Metallic");
        static readonly int UrpSmoothnessId = Shader.PropertyToID("_Smoothness");

        static readonly string[] NonGlazeMarkers =
        {
            "biscuit", "clay", "marble", "matte", "section", "stand", "backdrop",
            "highlight", "label", "plaque", "wood", "stone"
        };

        /// <summary>按展品 id / 名称 / 分类判断是否属于越窑青瓷（含旧版越窑茶盏）。</summary>
        public static bool IsCeladon(string id, string name, string category)
        {
            string cat = category ?? string.Empty;
            if (cat.IndexOf("青瓷", System.StringComparison.Ordinal) >= 0 ||
                cat.IndexOf("越窑", System.StringComparison.Ordinal) >= 0) return true;

            string lowerId = (id ?? string.Empty).Trim().ToLowerInvariant();
            if (lowerId.StartsWith("celadon_") || lowerId.IndexOf("celadon") >= 0 ||
                lowerId.StartsWith("yue_") || lowerId == "early_yue_lotus_cup") return true;

            string nm = name ?? string.Empty;
            return nm.IndexOf("青瓷", System.StringComparison.Ordinal) >= 0 ||
                   nm.IndexOf("越窑", System.StringComparison.Ordinal) >= 0 ||
                   nm.IndexOf("青釉", System.StringComparison.Ordinal) >= 0;
        }

        /// <summary>
        /// 对单件展品模型实例（Model 节点）下的青瓷釉面材质做显釉校准。
        /// 只修改 glTFast 为本次实例新建的运行时材质，不触碰共享工程材质；返回被调整的材质数。
        /// </summary>
        public static int ApplyCeladonTuning(GameObject modelRoot, string id, string name, string category, bool log = true)
        {
            if (!Enabled || modelRoot == null || !IsCeladon(id, name, category)) return 0;

            Renderer[] renderers = modelRoot.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return 0;

            HashSet<int> seen = new HashSet<int>();
            int scanned = 0;
            int changed = 0;
            StringBuilder detail = log ? new StringBuilder() : null;

            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer rend = renderers[r];
                if (rend == null) continue;
                Material[] mats = rend.sharedMaterials;
                if (mats == null) continue;
                for (int mi = 0; mi < mats.Length; mi++)
                {
                    Material m = mats[mi];
                    if (m == null) continue;
                    if (!seen.Add(m.GetInstanceID())) continue;
                    scanned++;
                    if (!IsGlazeMaterial(m)) continue;

                    string change;
                    if (TuneGlazeMaterial(m, out change))
                    {
                        changed++;
                        if (detail != null)
                        {
                            if (detail.Length > 0) detail.Append("; ");
                            detail.Append(m.name).Append("[").Append(change).Append("]");
                        }
                    }
                }
            }

            if (log && changed > 0)
            {
                Debug.Log("[MaterialTuning] 青瓷显釉 " + id + " 材质 " + changed + "/" + scanned + "：" + detail);
            }
            return changed;
        }

        static bool IsGlazeMaterial(Material m)
        {
            string n = (m.name ?? string.Empty).ToLowerInvariant();
            for (int i = 0; i < NonGlazeMarkers.Length; i++)
            {
                if (n.Contains(NonGlazeMarkers[i])) return false;
            }
            if (n.Contains("glaze") || n.Contains("celadon") || n.Contains("mise")) return true;

            // 没起名/默认名的材质：只在确实带 PBR 贴图时按釉面处理，避免误调胎土/底座。
            if (string.IsNullOrEmpty(n) || n == "material" || n == "default" || n == "default material")
            {
                return m.HasProperty(MetallicRoughnessTexId) && m.GetTexture(MetallicRoughnessTexId) != null;
            }
            return false;
        }

        static bool TuneGlazeMaterial(Material m, out string change)
        {
            change = null;
            Shader sh = m.shader;
            string shaderName = sh != null ? sh.name : string.Empty;
            if (shaderName.IndexOf("Unlit", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;

            bool changed = false;
            StringBuilder sb = new StringBuilder();

            // ---- glTFast Built-in PBR MetallicRoughness ----
            if (m.HasProperty(RoughnessFactorId))
            {
                float rough = m.GetFloat(RoughnessFactorId);
                bool hasMap = m.HasProperty(MetallicRoughnessTexId) && m.GetTexture(MetallicRoughnessTexId) != null;
                float target = rough;
                if (hasMap)
                {
                    // 本工程釉面贴图 G≈0.19、rF=1：校准到 1.45 让有效光滑度回到 ~0.72。已手工调低过的材质不覆盖。
                    if (rough >= 0.90f) target = CeladonRoughnessFactorWithMap;
                }
                else
                {
                    float gloss = 1f - rough;
                    if (gloss < 0.55f) target = 1f - CeladonTargetSmoothness;
                    else if (gloss > 0.75f) target = 1f - 0.72f;
                }
                if (Mathf.Abs(target - rough) > 0.001f)
                {
                    m.SetFloat(RoughnessFactorId, target);
                    sb.Append("roughnessFactor:").Append(rough.ToString("F2")).Append("→").Append(target.ToString("F2"));
                    changed = true;
                }
            }

            if (m.HasProperty(MetallicFactorId))
            {
                float metal = m.GetFloat(MetallicFactorId);
                if (metal > CeladonMaxMetallic)
                {
                    m.SetFloat(MetallicFactorId, CeladonMaxMetallic);
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append("metallicFactor:").Append(metal.ToString("F2")).Append("→").Append(CeladonMaxMetallic.ToString("F2"));
                    changed = true;
                }
            }

            // ---- glTF PbrSpecularGlossiness（少见兜底） ----
            if (m.HasProperty(GlossinessFactorId))
            {
                float gloss = m.GetFloat(GlossinessFactorId);
                bool hasMap = m.HasProperty(SpecGlossTexId) && m.GetTexture(SpecGlossTexId) != null;
                float target = gloss;
                if (!hasMap && gloss < 0.55f) target = CeladonTargetSmoothness;
                else if (!hasMap && gloss > 0.75f) target = 0.72f;
                if (Mathf.Abs(target - gloss) > 0.001f)
                {
                    m.SetFloat(GlossinessFactorId, target);
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append("glossinessFactor:").Append(gloss.ToString("F2")).Append("→").Append(target.ToString("F2"));
                    changed = true;
                }
            }

            // ---- Unity Standard / URP 材质兜底（若展品由非 glTFast 管线实例化） ----
            if (m.HasProperty(StandardGlossinessId) && m.HasProperty(StandardMetallicId))
            {
                float gloss = m.GetFloat(StandardGlossinessId);
                float target = gloss < 0.55f ? CeladonTargetSmoothness : (gloss > 0.75f ? 0.72f : gloss);
                if (Mathf.Abs(target - gloss) > 0.001f)
                {
                    m.SetFloat(StandardGlossinessId, target);
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append("_Glossiness:").Append(gloss.ToString("F2")).Append("→").Append(target.ToString("F2"));
                    changed = true;
                }
                float metal = m.GetFloat(StandardMetallicId);
                if (metal > CeladonMaxMetallic)
                {
                    m.SetFloat(StandardMetallicId, CeladonMaxMetallic);
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append("_Metallic:").Append(metal.ToString("F2")).Append("→").Append(CeladonMaxMetallic.ToString("F2"));
                    changed = true;
                }
            }
            else if (m.HasProperty(UrpSmoothnessId))
            {
                float smooth = m.GetFloat(UrpSmoothnessId);
                float target = smooth < 0.55f ? CeladonTargetSmoothness : (smooth > 0.75f ? 0.72f : smooth);
                if (Mathf.Abs(target - smooth) > 0.001f)
                {
                    m.SetFloat(UrpSmoothnessId, target);
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append("_Smoothness:").Append(smooth.ToString("F2")).Append("→").Append(target.ToString("F2"));
                    changed = true;
                }
            }

            if (changed) change = sb.ToString();
            return changed;
        }
    }
}