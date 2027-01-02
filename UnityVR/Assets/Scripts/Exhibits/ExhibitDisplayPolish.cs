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
        static readonly int BaseColorId = Shader.PropertyToID("baseColorFactor");
        static readonly int BaseColorTexId = Shader.PropertyToID("baseColorTexture");
        static readonly int MetallicFactorId = Shader.PropertyToID("metallicFactor");
        static readonly int RoughnessFactorId = Shader.PropertyToID("roughnessFactor");
        static readonly int EmissiveFactorId = Shader.PropertyToID("emissiveFactor");

        // R100 根因修复：批量生成的 *_lod1.glb（含圆明园兽首、越窑青瓷、北馆多数展品、莲鹤方壶等 39 个）
        // 顶点正常但 NORMAL 全为 (0,0,0)，运行时光照点乘恒为 0：展品吃不到展厅暖色聚光/补光，
        // 只剩默认环境反射，整件变成均匀蓝灰（此前被误判为金属度/贴图问题）。
        // 加载后检测法线是否有效，全零/缺失时按三角面重算法线并刷新切线。
        public static int RepairMeshNormals(GameObject root)
        {
            if (root == null) return 0;
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            int count = 0;
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Mesh mesh = mf.sharedMesh;
                if (!mesh.isReadable) continue;
                try
                {
                    bool changed = false;
                    // R100 根因：3d66 导出的 *_lod1.glb 常带 Node-0 局部缩放 5e-5 左右，
                    // 世界缩放极小 → unity_WorldToObject 法线矩阵被放大数万倍，PICO GLES 半精度算 normal 时溢出/归零，
                    // 展品完全吃不到聚光和环境漫反射（只剩天空反射蓝灰）。
                    // 把缩放直接烘进顶点，再把世界缩放归一到 ±1，保持外观尺寸不变。
                    // 只处理叶子 MeshRenderer：若父节点自身带 MeshRenderer 且还有子网格（如 lianhe 的 Node-49），
                    // 改父节点缩放会让未被烘培的子网格（不可读网格）突然放大数千倍。
                    Renderer rend = mf.GetComponent<Renderer>();
                    if (rend != null && !(rend is SkinnedMeshRenderer) && !HasChildMesh(rend.transform) && NeedsScaleNormalize(rend.transform.lossyScale))
                    {
                        Mesh baked = UnityEngine.Object.Instantiate(mesh);
                        baked.name = mesh.name + "_UnitScale";
                        Vector3 ls = rend.transform.lossyScale;
                        Vector3[] verts = baked.vertices;
                        float ax = Mathf.Abs(ls.x), ay = Mathf.Abs(ls.y), az = Mathf.Abs(ls.z);
                        for (int vi = 0; vi < verts.Length; vi++)
                            verts[vi] = new Vector3(verts[vi].x * ax, verts[vi].y * ay, verts[vi].z * az);
                        baked.vertices = verts;
                        baked.RecalculateNormals();
                        try { baked.RecalculateTangents(); } catch { }
                        baked.RecalculateBounds();
                        mf.sharedMesh = baked;
                        Vector3 local = rend.transform.localScale;
                        rend.transform.localScale = new Vector3(
                            local.x * Mathf.Sign(ls.x) / Mathf.Max(ax, 1e-12f),
                            local.y * Mathf.Sign(ls.y) / Mathf.Max(ay, 1e-12f),
                            local.z * Mathf.Sign(ls.z) / Mathf.Max(az, 1e-12f));
                        mesh = baked;
                        changed = true;
                    }
                    else if (NeedsNormalRepair(mesh, normalsBuf))
                    {
                        // NORMAL 全零/缺失的 GLB（39 个 *_lod1.glb）：按三角面重算法线并刷新切线。
                        mesh.RecalculateNormals();
                        try { mesh.RecalculateTangents(); } catch { }
                        changed = true;
                    }
                    if (changed) count++;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ExhibitPolish] 网格修复失败 " + root.name + "：" + ex.Message);
                }
            }
            return count;
        }

        static readonly List<Vector3> normalsBuf = new List<Vector3>(512);

        static bool HasChildMesh(Transform t)
        {
            for (int i = 0; i < t.childCount; i++)
            {
                Transform c = t.GetChild(i);
                MeshFilter cmf = c.GetComponent<MeshFilter>();
                if (cmf != null && cmf.sharedMesh != null) return true;
                if (HasChildMesh(c)) return true;
            }
            return false;
        }

        static bool NeedsScaleNormalize(Vector3 ls)
        {
            float ax = Mathf.Abs(ls.x), ay = Mathf.Abs(ls.y), az = Mathf.Abs(ls.z);
            float min = Mathf.Min(ax, Mathf.Min(ay, az));
            float max = Mathf.Max(ax, Mathf.Max(ay, az));
            if (min < 1e-9f) return false;
            if (min < 0.05f || max > 20f) return true;
            return max / min > 20f;
        }

        static bool NeedsNormalRepair(Mesh mesh, List<Vector3> buf)
        {
            buf.Clear();
            mesh.GetNormals(buf);
            if (buf.Count == 0) return true;
            int step = Mathf.Max(1, buf.Count / 256);
            int sampled = 0, valid = 0;
            for (int i = 0; i < buf.Count && sampled < 256; i += step, sampled++)
            {
                if (buf[i].sqrMagnitude > 1e-6f) valid++;
            }
            return valid == 0;
        }

        public static void Apply(GameObject root, string exhibitId)
        {
            if (root == null || string.IsNullOrEmpty(exhibitId)) return;
            RepairMeshNormals(root);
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
                        // R100：圆明园兽首贴图本身偏灰褐，原先把白色 baseColorFactor 乘 1.35 再保留 0.55 金属度，
                        // PICO 无反射探针时反射默认灰蓝天空，整体被染成均匀蓝灰。改为暖铜色因子 + 低金属度，
                        // 让贴图细节和暖色重新显出来（赋值幂等，可重复调用）。
                        if (IsTextured(mat))
                        {
                            mat.SetColor(BaseColorId, new Color(1.16f, 1.03f, 0.88f, 1f));
                            mat.SetFloat(MetallicFactorId, 0.16f);
                            mat.SetFloat(RoughnessFactorId, 0.62f);
                            if (!HasEmissive(mat)) mat.SetColor(EmissiveFactorId, new Color(0.055f, 0.042f, 0.028f, 1f));
                        }
                        else
                        {
                            ApplySolid(mat, 0.66f, 0.47f, 0.25f, 0.18f, 0.62f, 0.05f);
                        }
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
                    else
                    {
                        // R100：有贴图的 GLB 也常带 VRay 默认 metallic≈1。展厅没有任何反射探针/暖色环境球，
                        // PICO 上高金属材质会把默认灰蓝天空反射成整块蓝灰，贴图细节被盖住。
                        // 统一收敛为低金属度、较高粗糙度，保留贴图本色；只加很轻的暖色自发光托底暗部。
                        SoftenTexturedMetal(mat);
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

        static void SoftenTexturedMetal(Material mat)
        {
            if (mat.HasProperty(MetallicFactorId))
            {
                float metallic = mat.GetFloat(MetallicFactorId);
                if (metallic > 0.18f) mat.SetFloat(MetallicFactorId, 0.18f);
            }
            if (mat.HasProperty(RoughnessFactorId))
            {
                float rough = mat.GetFloat(RoughnessFactorId);
                if (rough < 0.58f) mat.SetFloat(RoughnessFactorId, 0.58f);
            }
            if (!HasEmissive(mat))
                mat.SetColor(EmissiveFactorId, new Color(0.045f, 0.038f, 0.030f, 1f));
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
