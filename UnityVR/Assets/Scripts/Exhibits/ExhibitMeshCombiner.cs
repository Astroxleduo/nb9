using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace NB9.Exhibits
{
    /// <summary>
    /// 运行时网格合并优化：glTF 展品常由数百个独立 MeshRenderer 组成，但往往只共用十几个材质。
    /// 将非蒙皮、单材质、单子网格的静态部件按材质合并为少量 Mesh，保留原材质实例与渲染参数，
    /// 可把展品批次/阴影投射体数量从数百降到材质数量级，且不改变外观与交互（拆解使用独立 explode 模型）。
    /// </summary>
    public static class ExhibitMeshCombiner
    {
        public static bool Enabled = true;

        /// <summary>按材质合并模型根节点下的静态 MeshRenderer；返回合并出的组数。
        /// includeInactive=true 时把未激活子节点（如按分区整体 SetActive 切换的装饰层）也一起合并，
        /// 合并网格仍挂在原根节点下，随根节点的激活状态显示/隐藏。</summary>
        public static int CombineByMaterial(GameObject root, string label = null, bool log = true, bool skipScripted = false, bool includeInactive = false)
        {
            if (!Enabled || root == null) return 0;

            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(includeInactive);
            if (renderers == null || renderers.Length < 2) return 0;

            Transform rootT = root.transform;
            Matrix4x4 worldToRoot = rootT.worldToLocalMatrix;

            var groups = new Dictionary<Material, List<CombineInstance>>();
            var sources = new Dictionary<Material, List<MeshRenderer>>();
            var order = new List<Material>();
            int skippedMulti = 0;
            int skippedUnreadable = 0;
            int skippedScripted = 0;

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer rend = renderers[i];
                if (rend == null || !rend.enabled) continue;
                if (!includeInactive && !rend.gameObject.activeInHierarchy) continue;
                if (skipScripted)
                {
                    bool scripted = false;
                    Transform anc = rend.transform;
                    while (anc != null && anc != rootT)
                    {
                        if (anc.GetComponent<MonoBehaviour>() != null) { scripted = true; break; }
                        anc = anc.parent;
                    }
                    if (scripted) { skippedScripted++; continue; }
                }
                MeshFilter mf = rend.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Mesh mesh = mf.sharedMesh;
                if (!mesh.isReadable)
                {
                    skippedUnreadable++;
                    continue;
                }
                Material[] mats = rend.sharedMaterials;
                if (mats == null || mats.Length != 1 || mats[0] == null || mesh.subMeshCount != 1)
                {
                    skippedMulti++;
                    continue;
                }

                Material mat = mats[0];
                List<CombineInstance> list;
                if (!groups.TryGetValue(mat, out list))
                {
                    list = new List<CombineInstance>();
                    groups[mat] = list;
                    sources[mat] = new List<MeshRenderer>();
                    order.Add(mat);
                }
                list.Add(new CombineInstance
                {
                    mesh = mesh,
                    subMeshIndex = 0,
                    transform = worldToRoot * rend.transform.localToWorldMatrix
                });
                sources[mat].Add(rend);
            }

            GameObject combinedRoot = null;
            int combinedGroups = 0;

            for (int gi = 0; gi < order.Count; gi++)
            {
                Material mat = order[gi];
                List<CombineInstance> list = groups[mat];
                List<MeshRenderer> src = sources[mat];
                // 只有一个渲染器时合并没有收益，保留原节点，减少无谓的网格复制。
                if (list.Count < 2) continue;

                Mesh combined = new Mesh { name = "Combined_" + mat.name };
                combined.indexFormat = IndexFormat.UInt32;
                bool ok = true;
                try
                {
                    combined.CombineMeshes(list.ToArray(), true, true);
                }
                catch (Exception ex)
                {
                    ok = false;
                    Debug.LogWarning("[Perf] 展品网格合并失败 " + (label ?? root.name) + " 材质=" + mat.name + "：" + ex.Message);
                }
                if (!ok || combined.vertexCount == 0)
                {
                    UnityEngine.Object.Destroy(combined);
                    continue;
                }

                if (combinedRoot == null)
                {
                    combinedRoot = new GameObject("CombinedMeshes");
                    combinedRoot.transform.SetParent(rootT, false);
                    combinedRoot.layer = root.layer;
                }

                GameObject go = new GameObject("M_" + Sanitize(mat.name));
                go.transform.SetParent(combinedRoot.transform, false);
                go.layer = src[0].gameObject.layer;
                go.AddComponent<MeshFilter>().sharedMesh = combined;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                MeshRenderer template = src[0];
                mr.shadowCastingMode = template.shadowCastingMode;
                mr.receiveShadows = template.receiveShadows;
                mr.lightProbeUsage = template.lightProbeUsage;
                mr.reflectionProbeUsage = template.reflectionProbeUsage;
                mr.motionVectorGenerationMode = template.motionVectorGenerationMode;
                mr.allowOcclusionWhenDynamic = template.allowOcclusionWhenDynamic;
                mr.renderingLayerMask = template.renderingLayerMask;
                mr.enabled = true;

                for (int si = 0; si < src.Count; si++)
                {
                    MeshRenderer old = src[si];
                    if (old == null) continue;
                    old.enabled = false;
                    MeshFilter oldFilter = old.GetComponent<MeshFilter>();
                    if (oldFilter != null) oldFilter.sharedMesh = null;
                    UnityEngine.Object.Destroy(old);
                }
                combinedGroups++;
            }

            if (combinedGroups == 0 && combinedRoot != null) UnityEngine.Object.Destroy(combinedRoot);
            if (log && combinedGroups > 0)
            {
                Nb9Log.V("[Perf] 展品网格合并 " + (label ?? root.name) + "：渲染器 " + renderers.Length +
                          " → " + combinedGroups + " 组（跳过多材质 " + skippedMulti + "，不可读 " + skippedUnreadable +
                          (skipScripted ? "，带脚本 " + skippedScripted : "") + "）");
            }
            return combinedGroups;
        }

        static string Sanitize(string name)
        {
            if (string.IsNullOrEmpty(name)) return "mat";
            StringBuilder sb = new StringBuilder(name.Length);
            for (int i = 0; i < name.Length && sb.Length < 36; i++)
            {
                char c = name[i];
                sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
            }
            return sb.Length > 0 ? sb.ToString() : "mat";
        }
    }
}
