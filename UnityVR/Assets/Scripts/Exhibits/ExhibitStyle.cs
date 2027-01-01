using System.Collections.Generic;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展陈视觉规范：颜色、字体、底板与世界空间文字工具。
    /// 展台、铭牌、展线吊牌、入口导览牌共用这一套，保证视觉统一；
    /// 字体优先用随工程打包的思源黑体子集（Resources/Fonts/NB9Sans），
    /// 不依赖操作系统字体，桌面与 Neo3 头显上都能正常显示中文。
    /// </summary>
    public static class ExhibitStyle
    {
        // ---- 色板（与信息面板 / 全景 HUD 的深色 + 琥珀强调保持一致）
        // 展台配色按「博物馆三层展台」规范：低饱和暖灰石材 + 深色踢脚 + 黄铜细边 + 深墨绿绒布垫，
        // 不使用纯黑（#000），避免青瓷在纯黑圆柱上发闷、也避免浅灰台面抢走文物主体。
        public static readonly Color PedestalColor = new Color(0.180f, 0.173f, 0.160f, 1f);
        public static readonly Color PedestalDarkColor = new Color(0.095f, 0.091f, 0.085f, 1f);
        public static readonly Color PedestalSlateColor = new Color(0.132f, 0.142f, 0.152f, 1f);
        public static readonly Color PedestalWarmColor = new Color(0.205f, 0.184f, 0.154f, 1f);
        public static readonly Color PedestalTrimColor = new Color(0.545f, 0.445f, 0.285f, 1f);
        public static readonly Color PlinthTopColor = new Color(0.115f, 0.148f, 0.132f, 1f);
        public static readonly Color PlinthTopSlateColor = new Color(0.085f, 0.108f, 0.122f, 1f);
        public static readonly Color PlinthTopWarmColor = new Color(0.150f, 0.120f, 0.096f, 1f);
        public static readonly Color PlaqueTrimColor = new Color(0.92f, 0.62f, 0.22f, 1f);
        public static readonly Color PlaqueBackColor = new Color(0.050f, 0.058f, 0.068f, 1f);
        public static readonly Color SignBackColor = new Color(0.042f, 0.050f, 0.060f, 1f);
        public static readonly Color TextMainColor = new Color(0.985f, 0.955f, 0.885f, 1f);
        public static readonly Color TextAmberColor = new Color(0.975f, 0.735f, 0.385f, 1f);
        public static readonly Color TextDimColor = new Color(0.790f, 0.790f, 0.760f, 1f);

        /// <summary>TextMesh 贴图分辨率档位，只影响清晰度，不决定世界尺寸（世界尺寸由 characterSize 控制）。</summary>
        public const int TextFontSize = 96;

        const string FontResourcePath = "Fonts/NB9Sans";

        static Font _font;
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        /// <summary>
        /// 展陈专用字体：优先打包的 NB9Sans，其次系统黑体，最后内置字体兜底。
        /// 取得字体后把字体材质换成支持 Single Pass Instanced（Multiview）的 NB9/Text3D，
        /// 这样铭牌 / 吊牌 / 导览牌在 Neo3 单眼单通道立体渲染下两只眼睛都能显示。
        /// </summary>
        public static Font Typeface
        {
            get
            {
                if (_font != null) return _font;
                _font = Resources.Load<Font>(FontResourcePath);
                if (_font == null)
                {
                    _font = Font.CreateDynamicFontFromOSFont(
                        new[] { "Microsoft YaHei", "Microsoft YaHei UI", "Noto Sans SC", "PingFang SC", "SimHei", "Arial" }, 32);
                }
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                ApplyStereoSafeTextShader(_font);
                return _font;
            }
        }

        static void ApplyStereoSafeTextShader(Font font)
        {
            if (font == null || font.material == null) return;
            Shader sh = Resources.Load<Shader>("Shaders/ExhibitText3D");
            if (sh == null) sh = Shader.Find("NB9/Text3D");
            if (sh != null) font.material.shader = sh;
        }

        /// <summary>按 key 缓存的 Standard 材质（同一材质可被多个物体共用，减少材质与 draw call 切换）。</summary>
        public static Material Mat(string key, Color color, float smoothness, float metallic = 0f)
        {
            Material m;
            if (Mats.TryGetValue(key, out m) && m != null) return m;
            Shader shader = Shader.Find("Standard");
            m = new Material(shader);
            m.name = "M_Exhibit_" + key;
            m.color = color;
            m.SetFloat("_Glossiness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.enableInstancing = true;
            m.hideFlags = HideFlags.HideAndDontSave;
            Mats[key] = m;
            return m;
        }

        public static Material PedestalMat { get { return Mat("Pedestal", PedestalColor, 0.16f); } }
        public static Material PedestalDarkMat { get { return Mat("PedestalDark", PedestalDarkColor, 0.08f); } }
        public static Material PedestalSlateMat { get { return Mat("PedestalSlate", PedestalSlateColor, 0.14f); } }
        public static Material PedestalWarmMat { get { return Mat("PedestalWarm", PedestalWarmColor, 0.18f); } }
        public static Material PedestalTrimMat { get { return Mat("PedestalTrim", PedestalTrimColor, 0.38f, 0.55f); } }
        public static Material PlinthTopMat { get { return Mat("PlinthTop", PlinthTopColor, 0.04f); } }
        public static Material PlinthTopSlateMat { get { return Mat("PlinthTopSlate", PlinthTopSlateColor, 0.04f); } }
        public static Material PlinthTopWarmMat { get { return Mat("PlinthTopWarm", PlinthTopWarmColor, 0.04f); } }
        public static Material PlaqueTrimMat { get { return Mat("PlaqueTrim", PlaqueTrimColor, 0.08f); } }
        public static Material PlaqueBackMat { get { return Mat("PlaqueBack", PlaqueBackColor, 0.0f); } }
        public static Material SignBackMat { get { return Mat("SignBack", SignBackColor, 0.04f); } }
        public static Material SignTrimMat { get { return Mat("SignTrim", PlaqueTrimColor, 0.08f); } }
        public static Material RodMat { get { return Mat("Rod", new Color(0.10f, 0.10f, 0.11f, 1f), 0.2f, 0.4f); } }

        /// <summary>
        /// 创建一个不带碰撞的薄板（Cube）。返回的 Transform 带缩放，不要再把文字挂到它下面，
        /// 文字应挂在未缩放的父节点上并沿 -Z 偏移半个板厚。
        /// </summary>
        public static Transform CreatePlate(Transform parent, string name, float width, float height, float thickness, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(width, height, thickness);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return go.transform;
        }

        /// <summary>创建一个不带碰撞的圆柱（腿 / 吊杆）。</summary>
        public static Transform CreateCylinder(Transform parent, string name, float radius, float height, Vector3 localPos, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return go.transform;
        }

        /// <summary>
        /// 创建世界空间文字（TextMesh）。初始 characterSize=0.05、不挂父节点，
        /// 便于在挂载前用 <see cref="Measure"/> 得到基准尺寸再调用 <see cref="Fit"/>。
        /// </summary>
        public static TextMesh CreateText(string name, string text, Color color, TextAnchor anchor, TextAlignment alignment)
        {
            GameObject go = new GameObject(name);
            TextMesh tm = go.AddComponent<TextMesh>();
            Font font = Typeface;
            if (font != null)
            {
                tm.font = font;
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = font.material;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }
            tm.fontSize = TextFontSize;
            tm.characterSize = 0.05f;
            tm.anchor = anchor;
            tm.alignment = alignment;
            tm.lineSpacing = 1.06f;
            tm.richText = false;
            tm.color = color;
            tm.text = text ?? string.Empty;
            return tm;
        }

        /// <summary>读取文字在 characterSize 下的世界尺寸（对象需尚未挂到缩放父节点下）。</summary>
        public static Vector2 Measure(TextMesh tm, float characterSize)
        {
            tm.characterSize = characterSize;
            MeshRenderer mr = tm.GetComponent<MeshRenderer>();
            if (mr == null) return Vector2.zero;
            Bounds b = mr.bounds;
            return new Vector2(Mathf.Max(b.size.x, 1e-5f), Mathf.Max(b.size.y, 1e-5f));
        }

        /// <summary>
        /// 把文字等比缩放到 maxWidth × maxHeight 以内（保持宽高比，不拉伸），
        /// 返回缩放后的实际尺寸并写回 characterSize。
        /// </summary>
        public static Vector2 Fit(TextMesh tm, float maxWidth, float maxHeight, float baseCharacterSize = 0.05f)
        {
            Vector2 size = Measure(tm, baseCharacterSize);
            float k = Mathf.Min(maxWidth / size.x, maxHeight / size.y);
            tm.characterSize = baseCharacterSize * k;
            return size * k;
        }

        /// <summary>在文字实际尺寸已知后，把它挂到父节点并放到局部位置（父节点不能有非 1 缩放）。</summary>
        public static void Attach(TextMesh tm, Transform parent, Vector3 localPosition)
        {
            tm.transform.SetParent(parent, false);
            tm.transform.localPosition = localPosition;
            tm.transform.localRotation = Quaternion.identity;
            // R92：登记到远距文字注视放大（运行时才生效，编辑态不写组件；走近可读自动还原）
            DistantTextReader.Register(tm);
        }

        /// <summary>把长标题拆成两行（按字符数均分，避免第二行以标点开头）。</summary>
        public static string SplitBalanced(string text, bool preferTwoLines)
        {
            if (!preferTwoLines || string.IsNullOrEmpty(text) || text.Length < 4) return text;
            int mid = (text.Length + 1) / 2;
            string[] forbiddenStarts = { "」", "）", "·", "，", "。", "、", "；", "：", "？", "！", "（", "《" };
            int split = mid;
            while (split < text.Length - 1 && System.Array.IndexOf(forbiddenStarts, text[split].ToString()) >= 0) split++;
            if (split <= 1 || split >= text.Length - 1) return text;
            return text.Substring(0, split) + "\n" + text.Substring(split);
        }
    }
}
