using System;
using System.Collections.Generic;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展品材质运行时提亮：修正青铜钺与圆明园兽首在无反射探针的展厅里金属度过高/底色偏暗导致像剪影的问题。
    /// 不改共享资产文件，只调整加载到场景里的 glTF 材质实例，重复调用幂等。
    /// </summary>
    public static class ExhibitDisplayPolish
    {
        const string GltfShader = "glTF/PbrMetallicRoughness";
        static readonly HashSet<int> Polished = new HashSet<int>();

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
            if (!axe && !zodiac) return;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                Material mat = renderer.sharedMaterial;
                if (mat == null || mat.shader == null || mat.shader.name != GltfShader) continue;
                if (!Polished.Add(mat.GetInstanceID())) continue;

                if (axe)
                {
                    mat.SetColor("baseColorFactor", new Color(1.15f, 1.10f, 1.00f, 1f));
                    mat.SetFloat("metallicFactor", 0.35f);
                    mat.SetFloat("roughnessFactor", 0.65f);
                    mat.SetColor("emissiveFactor", new Color(0.10f, 0.07f, 0.04f, 1f));
                }
                else
                {
                    Color baseColor = mat.GetColor("baseColorFactor");
                    mat.SetColor("baseColorFactor", new Color(baseColor.r * 1.35f, baseColor.g * 1.30f, baseColor.b * 1.22f, 1f));
                    if (mat.GetFloat("metallicFactor") > 0.55f) mat.SetFloat("metallicFactor", 0.55f);
                    if (mat.GetFloat("roughnessFactor") < 0.45f) mat.SetFloat("roughnessFactor", 0.45f);
                    mat.SetColor("emissiveFactor", new Color(0.07f, 0.055f, 0.04f, 1f));
                }
            }
        }
    }
}