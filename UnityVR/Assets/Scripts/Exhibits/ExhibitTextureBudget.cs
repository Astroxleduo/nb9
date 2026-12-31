using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace NB9.Exhibits
{
    /// <summary>
    /// 运行时贴图预算：glTF 模型常带 2K/4K 贴图（一张 2048² RGBA32 约 16MB，且 glTFast 默认不生成 mipmap），
    /// 在 Neo3 这类移动 VR 上会占满显存/带宽并拖慢加载与渲染。这里在模型实例化后，把最长边超过上限的贴图
    /// 在 GPU 上等比缩到上限以内并生成 mipmap，替换模型材质中的贴图引用，同时销毁旧贴图回收显存。
    /// 只改运行时的 Texture 实例，不动磁盘上的模型文件；尽量保持原贴图的 sRGB/线性、包裹与过滤设置。
    /// </summary>
    public static class ExhibitTextureBudget
    {
        /// <summary>是否启用运行时贴图降采样。</summary>
        public static bool Enabled = true;

        /// <summary>贴图最长边上限（像素）；0 或负数表示不限制。</summary>
        public static int maxSize = 1024;

        /// <summary>本次运行累计重建的贴图张数（调试/日志用）。</summary>
        public static int TotalRebuilt { get; private set; }

        /// <summary>本次运行累计扫描到的贴图张数（调试/日志用）。</summary>
        public static int TotalScanned { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            TotalRebuilt = 0;
            TotalScanned = 0;
        }

        /// <summary>
        /// 扫描 root 下所有渲染器材质，把超限贴图替换为降采样后的副本。
        /// 每处理一张贴图让出一帧，避免在模型加载时造成单帧卡顿。
        /// </summary>
        public static IEnumerator ApplyRoutine(GameObject root, string label = null)
        {
            if (!Enabled || root == null || maxSize <= 0) yield break;

            Renderer[] renderers;
            try { renderers = root.GetComponentsInChildren<Renderer>(true); }
            catch (Exception) { yield break; }
            if (renderers == null || renderers.Length == 0) yield break;

            var mats = new List<Material>();
            var matSeen = new HashSet<int>();
            var oversized = new List<Texture2D>();
            var texSeen = new HashSet<int>();

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer rend = renderers[i];
                if (rend == null) continue;
                Material[] shared = rend.sharedMaterials;
                if (shared == null) continue;
                for (int mi = 0; mi < shared.Length; mi++)
                {
                    Material mat = shared[mi];
                    if (mat == null) continue;
                    if (!matSeen.Add(mat.GetInstanceID())) continue;
                    mats.Add(mat);

                    string[] propNames;
                    try { propNames = mat.GetTexturePropertyNames(); }
                    catch (Exception) { continue; }
                    if (propNames == null) continue;
                    for (int pi = 0; pi < propNames.Length; pi++)
                    {
                        Texture tex = null;
                        try { tex = mat.GetTexture(propNames[pi]); }
                        catch (Exception) { continue; }
                        Texture2D t2d = tex as Texture2D;
                        if (t2d == null) continue;
                        if (!texSeen.Add(t2d.GetInstanceID())) continue;
                        TotalScanned++;
                        if (Mathf.Max(t2d.width, t2d.height) > maxSize) oversized.Add(t2d);
                    }
                }
            }

            if (mats.Count == 0 || oversized.Count == 0) yield break;

            var remap = new Dictionary<Texture2D, Texture2D>();
            int rebuilt = 0;
            for (int i = 0; i < oversized.Count; i++)
            {
                Texture2D src = oversized[i];
                Texture2D small = Downscale(src);
                if (small != null)
                {
                    remap[src] = small;
                    rebuilt++;
                }
                yield return null;
            }

            if (remap.Count > 0)
            {
                for (int i = 0; i < mats.Count; i++)
                {
                    Material mat = mats[i];
                    if (mat == null) continue;
                    string[] propNames;
                    try { propNames = mat.GetTexturePropertyNames(); }
                    catch (Exception) { continue; }
                    if (propNames == null) continue;
                    for (int pi = 0; pi < propNames.Length; pi++)
                    {
                        Texture cur = null;
                        try { cur = mat.GetTexture(propNames[pi]); }
                        catch (Exception) { continue; }
                        Texture2D cur2d = cur as Texture2D;
                        if (cur2d == null) continue;
                        Texture2D small;
                        if (remap.TryGetValue(cur2d, out small) && small != null)
                        {
                            try { mat.SetTexture(propNames[pi], small); }
                            catch (Exception) { }
                        }
                    }
                }

                foreach (KeyValuePair<Texture2D, Texture2D> kv in remap)
                {
                    if (kv.Key != null) UnityEngine.Object.Destroy(kv.Key);
                }
            }

            TotalRebuilt += rebuilt;
            Nb9Log.V("[TextureBudget] " + (label ?? root.name) + " 贴图上限 " + maxSize +
                     "：超限 " + oversized.Count + " 张，已重建 " + rebuilt + " 张" +
                     "（累计重建 " + TotalRebuilt + " / 扫描 " + TotalScanned + "）");
        }

        /// <summary>把一张贴图在 GPU 上等比缩到 maxSize 以内，并生成 mipmap；失败返回 null。</summary>
        static Texture2D Downscale(Texture2D src)
        {
            if (src == null) return null;
            int w = src.width;
            int h = src.height;
            if (w <= 0 || h <= 0) return null;
            int nw = w;
            int nh = h;
            while (nw > maxSize || nh > maxSize)
            {
                nw = Mathf.Max(1, nw >> 1);
                nh = Mathf.Max(1, nh >> 1);
            }
            if (nw >= w && nh >= h) return null;

            bool srgb = false;
            try { srgb = GraphicsFormatUtility.IsSRGBFormat(src.graphicsFormat); }
            catch (Exception) { }

            RenderTextureReadWrite rw = srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear;
            RenderTexture rt = RenderTexture.GetTemporary(nw, nh, 0, RenderTextureFormat.ARGB32, rw);
            RenderTexture prev = RenderTexture.active;
            Texture2D result = null;
            try
            {
                rt.filterMode = FilterMode.Bilinear;
                rt.wrapMode = src.wrapMode;
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                result = new Texture2D(nw, nh, TextureFormat.RGBA32, true, !srgb);
                result.ReadPixels(new Rect(0, 0, nw, nh), 0, 0, false);
                result.Apply(true, true); // 生成 mipmap，并释放 CPU 侧副本
                result.name = src.name + "_" + nw;
                result.wrapMode = src.wrapMode;
                result.filterMode = src.filterMode;
                result.anisoLevel = src.anisoLevel;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TextureBudget] 贴图 " + src.name + " 降采样失败，保留原图：" + ex.Message);
                if (result != null)
                {
                    UnityEngine.Object.Destroy(result);
                    result = null;
                }
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
            return result;
        }
    }
}
