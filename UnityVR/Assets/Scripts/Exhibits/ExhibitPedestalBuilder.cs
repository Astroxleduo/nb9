using System;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>展台造型家族：经典圆台 / 方形阶梯台 / 宽矮鼓台 / 高脚细柱台 / 主展品华丽大展台。</summary>
    public enum PedestalStyle
    {
        RoundClassic = 0,
        SquareStepped = 1,
        WideDrum = 2,
        TallSlim = 3,
        FeaturedGrand = 4
    }

    /// <summary>
    /// 模块化博物馆展台（运行时程序化生成，不依赖预制体/贴图，Neo3 友好）。
    /// 四种造型共享同一套展陈语言与四层命名：
    /// 1) PedestalFoot：深色哑光踢脚底座（略宽，形成暗色接缝/落地感）；
    /// 2) PedestalBody：低饱和石材台身（暖灰 / 暖石材 / 蓝灰板岩）；
    /// 3) PedestalTrim：低饱和黄铜腰线；
    /// 4) PedestalTop：深色绒布展垫。
    /// 所有样式仍只生成 4 个层级子节点，铭牌、展品挂点、聚光灯按实际 radius / height 计算；
    /// 碰撞体保持根节点单个 BoxCollider（1.64r 见方），避免多碰撞体卡住 CharacterController。
    /// </summary>
    public static class ExhibitPedestalBuilder
    {
        public const float PadThickness = 0.035f;
        public const float TrimThickness = 0.018f;
        public const float TopSurfaceLift = 0.002f;

        static readonly string[] LargeHints =
        {
            "雕塑", "雕像", "冰箱", "头盔", "椅", "炉", "缸", "罐", "壶", "服饰", "轿", "塔", "殿",
            "堆塑", "陶豆", "牛铃", "钟", "鼓", "石", "statue", "sculpt", "chair", "helmet",
            "refrigerator", "dress", "cauldron", "bell", "pagoda", "palace", "sedan", "plow"
        };

        static readonly string[] SmallHints =
        {
            "杯", "碗", "盘", "瓶", "镜", "章", "币", "钥匙", "书", "笔筒", "木屐", "碟", "玻", "小",
            "cup", "bowl", "glass", "medal", "coin", "key", "mirror", "opener", "vase", "bottle",
            "stereoscope"
        };

        /// <summary>
        /// 每个展厅各选一件镇厅主展品：统一升级为华丽大展台（阶梯底座 + 金色围栏柱 + 主题色光环 + 加大聚光）。
        /// 前四件已有 *_explode.glb / *_explode_meta.json 可实时拆解；圆明园兽首厅马首待后续补拆解资产。
        /// </summary>
        static readonly string[] FeaturedMainExhibitIds =
        {
            "sedan_chair",            // 河姆渡·民俗厅 · 万工轿（已有拆解）
            "celadon_chicken_ewer",   // 越窑青瓷厅 · 提梁人物鸡头壶（已有拆解）
            "silver_pagoda",          // 青铜银器厅 · 绍兴十四年铭银塔（已有拆解）
            "bamboo_deer_cup",        // 明清竹刻厅 · 竹圆雕卧鹿衔芝杯（已有拆解）
            "zodiac_horse"            // 圆明园兽首厅 · 马首（待补爆炸拆解资产）
        };

        /// <summary>是否为展厅镇厅主展品（决定是否启用华丽大展台与加强聚光）。</summary>
        public static bool IsFeaturedMainExhibit(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < FeaturedMainExhibitIds.Length; i++)
                if (FeaturedMainExhibitIds[i] == id) return true;
            return false;
        }

        /// <summary>主展品主题强调色：用于展台光环与金属饰条，与各展厅主题色呼应。</summary>
        public static Color FeaturedAccentColor(string id)
        {
            switch (id ?? string.Empty)
            {
                case "sedan_chair": return new Color(0.90f, 0.56f, 0.25f, 1f);           // 河姆渡 · 朱金暖铜
                case "celadon_chicken_ewer": return new Color(0.36f, 0.72f, 0.62f, 1f);  // 青瓷 · 釉青
                case "silver_pagoda": return new Color(0.82f, 0.82f, 0.76f, 1f);         // 银器 · 月光银
                case "bamboo_deer_cup": return new Color(0.52f, 0.70f, 0.38f, 1f);       // 竹刻 · 竹青
                case "zodiac_horse": return new Color(0.88f, 0.42f, 0.24f, 1f);          // 兽首 · 朱砂金
                default: return new Color(0.84f, 0.66f, 0.34f, 1f);
            }
        }

        static Material FeaturedAccentMaterial(string id)
        {
            string key = "FeaturedAccent_" + (string.IsNullOrEmpty(id) ? "default" : id);
            return ExhibitStyle.Mat(key, FeaturedAccentColor(id), 0.62f, 0.45f);
        }

        /// <summary>兼容旧调用的默认圆台入口。</summary>
        public static GameObject Build(Transform parent, Vector3 groundPos, float radius, float height, bool addColliders)
        {
            return Build(parent, groundPos, radius, height, addColliders, PedestalStyle.RoundClassic, null);
        }

        /// <summary>按指定造型创建展台并返回根节点（世界位置在 groundPos，朝向世界 Y 轴）。</summary>
        public static GameObject Build(Transform parent, Vector3 groundPos, float radius, float height, bool addColliders,
            PedestalStyle style, string exhibitId = null)
        {
            float r = Mathf.Max(style == PedestalStyle.TallSlim ? 0.22f : 0.24f, radius);
            float h = Mathf.Max(style == PedestalStyle.WideDrum ? 0.36f : 0.25f, height);

            GameObject root = new GameObject("Pedestal");
            root.transform.SetParent(parent, false);
            root.transform.position = groundPos;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            switch (style)
            {
                case PedestalStyle.SquareStepped:
                    BuildSquareStepped(root.transform, r, h);
                    break;
                case PedestalStyle.WideDrum:
                    BuildWideDrum(root.transform, r, h);
                    break;
                case PedestalStyle.TallSlim:
                    BuildTallSlim(root.transform, r, h);
                    break;
                case PedestalStyle.FeaturedGrand:
                    BuildGrandShowcase(root.transform, r, h, exhibitId);
                    break;
                default:
                    BuildRoundClassic(root.transform, r, h);
                    break;
            }

            if (addColliders)
            {
                BoxCollider bc = root.AddComponent<BoxCollider>();
                float colliderMul = style == PedestalStyle.FeaturedGrand ? 2.45f : 1.64f;
                bc.size = new Vector3(r * colliderMul, h, r * colliderMul);
                bc.center = new Vector3(0f, h * 0.5f, 0f);
            }
            return root;
        }

        // ------------------------------------------------------------------ 展台规划
        /// <summary>
        /// 按展品元数据稳定选择展台造型：大件优先宽矮鼓台/方台，小件多配高脚柱台/圆台，其余四种轮换。
        /// 同一展品每次运行结果一致。
        /// </summary>
        public static PedestalStyle PickStyle(string id, string category, string name, int index, bool extended)
        {
            if (IsFeaturedMainExhibit(id)) return PedestalStyle.FeaturedGrand;
            if (!string.IsNullOrEmpty(id))
            {
                switch (id)
                {
                    case "sedan_chair": return PedestalStyle.WideDrum;
                    case "silver_pagoda": return PedestalStyle.SquareStepped;
                    case "silver_palace": return PedestalStyle.SquareStepped;
                    case "celadon_stack_jar": return PedestalStyle.WideDrum;
                    case "bronze_yue_rowing": return PedestalStyle.SquareStepped;
                    case "bronze_mirror_chariot": return PedestalStyle.TallSlim;
                    case "celadon_chicken_ewer": return PedestalStyle.RoundClassic;
                    case "celadon_lotus_cup_saucer": return PedestalStyle.TallSlim;
                    case "celadon_begonia_cup": return PedestalStyle.TallSlim;
                    case "celadon_pillow": return PedestalStyle.RoundClassic;
                    case "celadon_mise_bowl": return PedestalStyle.TallSlim;
                    case "celadon_crane_ewer": return PedestalStyle.RoundClassic;
                    case "changsha_ewer": return PedestalStyle.RoundClassic;
                    case "wood_clog": return PedestalStyle.WideDrum;
                    case "pottery_eagle_dou": return PedestalStyle.SquareStepped;
                    case "bamboo_maitreya": return PedestalStyle.RoundClassic;
                    case "bamboo_pine_cup": return PedestalStyle.TallSlim;
                    case "bamboo_deer_cup": return PedestalStyle.TallSlim;
                    case "bamboo_brushpot": return PedestalStyle.RoundClassic;
                }
            }

            if (!string.IsNullOrEmpty(category) && category.IndexOf("兽首", StringComparison.Ordinal) >= 0)
            {
                // 12 件兽首均匀混搭 4 种台型，避免一排完全相同。
                int k = Mathf.Abs(index) % 4;
                return (PedestalStyle)k;
            }

            string text = ((id ?? string.Empty) + " " + (category ?? string.Empty) + " " + (name ?? string.Empty)).ToLowerInvariant();
            uint hash = StableHash(text);
            if (ContainsAny(text, LargeHints))
            {
                int k = (int)(hash % 3u);
                return k == 0 ? PedestalStyle.WideDrum : (k == 1 ? PedestalStyle.SquareStepped : PedestalStyle.RoundClassic);
            }
            if (ContainsAny(text, SmallHints))
            {
                int k = (int)(hash % 4u);
                if (k == 0 || k == 2) return PedestalStyle.TallSlim;
                return k == 1 ? PedestalStyle.RoundClassic : PedestalStyle.SquareStepped;
            }
            return (PedestalStyle)(int)(hash % 4u);
        }

        /// <summary>按造型给出高度（以 Inspector 的 pedestalHeight 为基准高度，形成高低错落）。</summary>
        public static float HeightFor(PedestalStyle style, float baseHeight, int index)
        {
            float h = Mathf.Max(0.5f, baseHeight);
            switch (style)
            {
                case PedestalStyle.WideDrum:
                    return Mathf.Clamp(h * 0.68f, 0.50f, 0.72f);
                case PedestalStyle.TallSlim:
                    return Mathf.Clamp(h * 1.30f, 0.95f, 1.16f);
                case PedestalStyle.SquareStepped:
                    return Mathf.Clamp(h * 0.95f, 0.72f, 0.92f);
                case PedestalStyle.FeaturedGrand:
                    return Mathf.Clamp(h * 1.12f, 0.92f, 1.08f);
                default:
                    return Mathf.Clamp(h + ((Mathf.Abs(index) % 3) - 1) * 0.04f, 0.78f, 0.94f);
            }
        }

        /// <summary>按展品水平 footprint 与台型计算展台半径（保证台面不小于展品且大台/小台差异明显）。</summary>
        public static float RadiusFor(PedestalStyle style, float footprint, bool extended)
        {
            float half = Mathf.Max(0f, footprint) * 0.5f;
            float margin, minR, maxR;
            switch (style)
            {
                case PedestalStyle.WideDrum:
                    margin = 0.30f; minR = 0.58f; maxR = 1.02f; break;
                case PedestalStyle.SquareStepped:
                    margin = 0.18f; minR = 0.42f; maxR = 0.88f; break;
                case PedestalStyle.TallSlim:
                    margin = 0.13f; minR = 0.30f; maxR = 0.50f; break;
                case PedestalStyle.FeaturedGrand:
                    margin = 0.42f; minR = 0.74f; maxR = 1.18f; break;
                default:
                    margin = 0.16f; minR = 0.38f; maxR = 0.76f; break;
            }
            float desired = Mathf.Clamp(half + margin, minR, maxR);
            return Mathf.Max(desired, half + 0.08f);
        }

        public static float DefaultRadius(PedestalStyle style)
        {
            switch (style)
            {
                case PedestalStyle.WideDrum: return 0.74f;
                case PedestalStyle.SquareStepped: return 0.50f;
                case PedestalStyle.TallSlim: return 0.36f;
                case PedestalStyle.FeaturedGrand: return 0.84f;
                default: return 0.42f;
            }
        }

        /// <summary>主展区：在清单 scale 基础上叠加展示尺寸倍率，让大件更突出、小件更小巧。</summary>
        public static float DisplayScaleMultiplier(string id, string category, string name, int index, bool extended)
        {
            if (extended) return 1f;
            if (IsFeaturedMainExhibit(id))
            {
                switch (id)
                {
                    case "sedan_chair": return 1.22f;
                    case "celadon_chicken_ewer": return 1.12f;
                    case "silver_pagoda": return 1.30f;
                    case "bamboo_deer_cup": return 0.90f;
                    case "zodiac_horse": return 1.08f;
                }
            }
            if (!string.IsNullOrEmpty(id))
            {
                switch (id)
                {
                    case "sedan_chair": return 1.16f;
                    case "silver_pagoda": return 1.26f;
                    case "silver_palace": return 1.10f;
                    case "celadon_stack_jar": return 1.22f;
                    case "bronze_yue_rowing": return 1.10f;
                    case "bronze_mirror_chariot": return 0.86f;
                    case "celadon_chicken_ewer": return 1.06f;
                    case "celadon_lotus_cup_saucer": return 0.82f;
                    case "celadon_begonia_cup": return 0.78f;
                    case "celadon_pillow": return 0.90f;
                    case "celadon_mise_bowl": return 0.82f;
                    case "celadon_crane_ewer": return 1.00f;
                    case "changsha_ewer": return 0.94f;
                    case "pottery_eagle_dou": return 1.08f;
                    case "wood_clog": return 0.80f;
                    case "bamboo_maitreya": return 0.90f;
                    case "bamboo_pine_cup": return 0.84f;
                    case "bamboo_deer_cup": return 0.78f;
                    case "bamboo_brushpot": return 1.02f;
                }
            }
            string text = ((id ?? string.Empty) + " " + (category ?? string.Empty) + " " + (name ?? string.Empty)).ToLowerInvariant();
            if (text.IndexOf("兽首", StringComparison.Ordinal) >= 0)
                return 0.90f + (Mathf.Abs(index) % 3) * 0.06f; // 0.90 / 0.96 / 1.02
            uint hash = StableHash(text);
            return 0.88f + (int)(hash % 5u) * 0.05f; // 0.88 .. 1.08
        }

        /// <summary>特别展区：以 targetMaxExtent 为基准，按名称/类别分成大件、小件与中件三档目标尺寸。</summary>
        public static float DisplayTargetExtent(string id, string category, string name, int index, float baseExtent)
        {
            float baseVal = Mathf.Max(0.3f, baseExtent);
            string text = ((id ?? string.Empty) + " " + (category ?? string.Empty) + " " + (name ?? string.Empty)).ToLowerInvariant();
            uint hash = StableHash(text + "|" + index);
            float mult;
            if (ContainsAny(text, LargeHints))
                mult = 1.08f + (int)(hash % 3u) * 0.07f;       // 1.08 / 1.15 / 1.22
            else if (ContainsAny(text, SmallHints))
                mult = 0.68f + (int)(hash % 4u) * 0.07f;       // 0.68 / 0.75 / 0.82 / 0.89
            else
                mult = 0.84f + (int)(hash % 5u) * 0.07f;       // 0.84 .. 1.12
            return Mathf.Max(0.55f, baseVal * mult);
        }

        public static string StyleLabel(PedestalStyle style)
        {
            switch (style)
            {
                case PedestalStyle.SquareStepped: return "SquareStepped";
                case PedestalStyle.WideDrum: return "WideDrum";
                case PedestalStyle.TallSlim: return "TallSlim";
                case PedestalStyle.FeaturedGrand: return "FeaturedGrand";
                default: return "RoundClassic";
            }
        }

        static bool ContainsAny(string text, string[] keys)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < keys.Length; i++)
            {
                if (text.IndexOf(keys[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        static uint StableHash(string s)
        {
            uint h = 2166136261u;
            if (string.IsNullOrEmpty(s)) return h;
            for (int i = 0; i < s.Length; i++)
            {
                h ^= s[i];
                h *= 16777619u;
            }
            return h;
        }

        // ------------------------------------------------------------------ 四种造型
        static void BuildRoundClassic(Transform root, float r, float h)
        {
            float footH = Mathf.Clamp(h * 0.09f, 0.05f, 0.11f);
            float padH = PadThickness;
            float trimH = TrimThickness;
            float bodyH = Mathf.Max(0.05f, h - footH - padH - trimH);

            Transform foot = Layer(root, "PedestalFoot", r * 1.045f, footH, footH * 0.5f,
                ExhibitStyle.PedestalDarkMat, true, true);
            Transform body = Layer(root, "PedestalBody", r * 0.955f, bodyH, footH + bodyH * 0.5f,
                ExhibitStyle.PedestalMat, true, true);
            Transform trim = Layer(root, "PedestalTrim", r * 0.975f, trimH, footH + bodyH + trimH * 0.5f,
                ExhibitStyle.PedestalTrimMat, false, true);
            Transform pad = Layer(root, "PedestalTop", r + 0.010f, padH,
                footH + bodyH + trimH + padH * 0.5f + TopSurfaceLift,
                ExhibitStyle.PlinthTopMat, true, true);

            if (foot != null) foot.gameObject.name = "PedestalFoot";
            if (body != null) body.gameObject.name = "PedestalBody";
            if (trim != null) trim.gameObject.name = "PedestalTrim";
            if (pad != null) pad.gameObject.name = "PedestalTop";

            // 丰富细节：踢脚压边 + 4 根竖向石肋 + 展垫下托环
            Layer(root, "PedestalFootTrim", r * 1.03f, 0.018f, footH - 0.009f, ExhibitStyle.PedestalTrimMat, false, true);
            float fluteW = Mathf.Clamp(r * 0.10f, 0.032f, 0.060f);
            float fluteH = Mathf.Max(0.08f, bodyH * 0.66f);
            for (int i = 0; i < 4; i++)
            {
                float ang = (i * 90f + 45f) * Mathf.Deg2Rad;
                Transform flute = BoxLayer(root, "PedestalFlute", fluteW, fluteH, footH + bodyH * 0.5f,
                    ExhibitStyle.PedestalDarkMat, false, true);
                flute.localPosition = new Vector3(Mathf.Cos(ang) * r * 0.958f, footH + bodyH * 0.5f, Mathf.Sin(ang) * r * 0.958f);
                flute.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f);
                flute.localScale = new Vector3(fluteW, fluteH, 0.028f);
            }
            Layer(root, "PedestalCollar", r * 0.985f, 0.016f, footH + bodyH + trimH + 0.010f,
                ExhibitStyle.PedestalDarkMat, false, true);
        }

        static void BuildSquareStepped(Transform root, float r, float h)
        {
            float footH = Mathf.Clamp(h * 0.10f, 0.06f, 0.11f);
            float padH = PadThickness;
            float trimH = TrimThickness;
            float bodyH = Mathf.Max(0.05f, h - footH - padH - trimH);

            // 方形阶梯台：宽方形踢脚 + 收分石台身 + 方形黄铜腰线 + 暖色展垫。
            BoxLayer(root, "PedestalFoot", r * 2.10f, footH, footH * 0.5f,
                ExhibitStyle.PedestalDarkMat, true, true);
            BoxLayer(root, "PedestalBody", r * 1.86f, bodyH, footH + bodyH * 0.5f,
                ExhibitStyle.PedestalWarmMat, true, true);
            BoxLayer(root, "PedestalTrim", r * 1.94f, trimH, footH + bodyH + trimH * 0.5f,
                ExhibitStyle.PedestalTrimMat, false, true);
            BoxLayer(root, "PedestalTop", r * 1.96f, padH,
                footH + bodyH + trimH + padH * 0.5f + TopSurfaceLift,
                ExhibitStyle.PlinthTopWarmMat, true, true);

            // 丰富细节：四角黄铜立柱 + 台身下沿压条 + 台面描边
            float postW = Mathf.Clamp(r * 0.11f, 0.045f, 0.072f);
            float postH = Mathf.Max(0.08f, bodyH * 0.94f);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Transform post = BoxLayer(root, "PedestalCornerPost", postW, postH, 0f,
                        ExhibitStyle.PedestalTrimMat, false, true);
                    post.localPosition = new Vector3(sx * r * 1.00f, footH + bodyH * 0.5f, sz * r * 1.00f);
                }
            }
            BoxLayer(root, "PedestalPlinthBand", r * 1.90f, 0.018f, footH + 0.018f,
                ExhibitStyle.PedestalTrimMat, false, true);
            BoxLayer(root, "PedestalTopInset", r * 1.72f, 0.010f,
                footH + bodyH + trimH + padH + TopSurfaceLift + 0.004f,
                ExhibitStyle.PedestalDarkMat, false, true);
        }

        static void BuildWideDrum(Transform root, float r, float h)
        {
            float footH = Mathf.Clamp(h * 0.13f, 0.06f, 0.11f);
            float padH = PadThickness;
            float trimH = TrimThickness;
            float bodyH = Mathf.Max(0.05f, h - footH - padH - trimH);

            // 宽矮鼓台：大直径矮台身 + 外扩踢脚 + 蓝灰板岩台面，适合大件/轿/塔/罐。
            Layer(root, "PedestalFoot", r * 1.06f, footH, footH * 0.5f,
                ExhibitStyle.PedestalDarkMat, true, true);
            Layer(root, "PedestalBody", r * 0.98f, bodyH, footH + bodyH * 0.5f,
                ExhibitStyle.PedestalSlateMat, true, true);
            Layer(root, "PedestalTrim", r * 1.01f, trimH, footH + bodyH + trimH * 0.5f,
                ExhibitStyle.PedestalTrimMat, false, true);
            Layer(root, "PedestalTop", r * 0.95f, padH,
                footH + bodyH + trimH + padH * 0.5f + TopSurfaceLift,
                ExhibitStyle.PlinthTopSlateMat, true, true);

            // 丰富细节：上下黄铜压环 + 6 根竖向鼓钉肋
            Layer(root, "PedestalLowerRing", r * 1.025f, 0.020f, footH + 0.014f, ExhibitStyle.PedestalTrimMat, false, true);
            Layer(root, "PedestalUpperRing", r * 0.99f, 0.018f, footH + bodyH - 0.010f, ExhibitStyle.PedestalDarkMat, false, true);
            float ribW = Mathf.Clamp(r * 0.085f, 0.035f, 0.060f);
            float ribH = Mathf.Max(0.07f, bodyH * 0.70f);
            for (int i = 0; i < 6; i++)
            {
                float ang = (i * 60f + 30f) * Mathf.Deg2Rad;
                Transform rib = BoxLayer(root, "PedestalDrumRib", ribW, ribH, 0f,
                    ExhibitStyle.PedestalTrimMat, false, true);
                rib.localPosition = new Vector3(Mathf.Cos(ang) * r * 0.988f, footH + bodyH * 0.5f, Mathf.Sin(ang) * r * 0.988f);
                rib.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f);
                rib.localScale = new Vector3(ribW, ribH, 0.030f);
            }
        }

        static void BuildTallSlim(Transform root, float r, float h)
        {
            float footH = Mathf.Clamp(h * 0.075f, 0.05f, 0.09f);
            float padH = PadThickness;
            float trimH = TrimThickness;
            float bodyH = Mathf.Max(0.05f, h - footH - padH - trimH);

            // 高脚细柱台：细长石材柱身 + 外扩小踢脚 + 细黄铜腰线，适合杯/碗/瓶/小件。
            Layer(root, "PedestalFoot", r * 1.14f, footH, footH * 0.5f,
                ExhibitStyle.PedestalDarkMat, true, true);
            Layer(root, "PedestalBody", r * 0.78f, bodyH, footH + bodyH * 0.5f,
                ExhibitStyle.PedestalMat, true, true);
            Layer(root, "PedestalTrim", r * 0.86f, trimH, footH + bodyH + trimH * 0.5f,
                ExhibitStyle.PedestalTrimMat, false, true);
            Layer(root, "PedestalTop", r * 0.94f, padH,
                footH + bodyH + trimH + padH * 0.5f + TopSurfaceLift,
                ExhibitStyle.PlinthTopMat, true, true);

            // 丰富细节：脚座压环 + 中部束腰 + 4 根细柱肋 + 柱顶托环
            Layer(root, "PedestalBaseRing", r * 1.18f, 0.020f, footH * 0.92f, ExhibitStyle.PedestalTrimMat, false, true);
            Layer(root, "PedestalWaist", r * 0.84f, 0.022f, footH + bodyH * 0.52f, ExhibitStyle.PedestalTrimMat, false, true);
            Layer(root, "PedestalCollar", r * 0.90f, 0.016f, footH + bodyH + trimH + 0.008f,
                ExhibitStyle.PedestalDarkMat, false, true);
            float fluteW = Mathf.Clamp(r * 0.085f, 0.026f, 0.042f);
            float fluteH = Mathf.Max(0.08f, bodyH * 0.38f);
            for (int i = 0; i < 4; i++)
            {
                float ang = (i * 90f + 45f) * Mathf.Deg2Rad;
                Transform flute = BoxLayer(root, "PedestalSlimFlute", fluteW, fluteH, 0f,
                    ExhibitStyle.PedestalDarkMat, false, true);
                flute.localPosition = new Vector3(Mathf.Cos(ang) * r * 0.785f,
                    footH + bodyH * 0.78f, Mathf.Sin(ang) * r * 0.785f);
                flute.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f);
                flute.localScale = new Vector3(fluteW, fluteH, 0.024f);
            }
        }

        static void BuildGrandShowcase(Transform root, float r, float h, string exhibitId)
        {
            // 主展品华丽大展台：三层收分基座 + 石质鼓身 + 八根黄铜围栏柱 + 上下腰线 + 主题色流光环 + 深色绒垫。
            float footH = Mathf.Clamp(h * 0.085f, 0.075f, 0.105f);
            float stepH = Mathf.Clamp(h * 0.070f, 0.055f, 0.085f);
            float trimH = 0.024f;
            float padH = 0.045f;
            float bodyH = Mathf.Max(0.10f, h - footH - stepH - trimH * 2f - padH);
            Material accent = FeaturedAccentMaterial(exhibitId);
            Material trim = ExhibitStyle.PedestalTrimMat;
            Material stone = ExhibitStyle.PedestalWarmMat;

            Layer(root, "PedestalFoot", r * 1.20f, footH, footH * 0.5f,
                ExhibitStyle.PedestalDarkMat, true, true);
            float y = footH;
            // 主题色流光环：嵌在踢脚与第二层台阶之间，远处也能一眼认出主展品。
            Layer(root, "PedestalHalo", r * 1.125f, 0.014f, y + 0.007f, accent, false, false);
            Layer(root, "PedestalStep", r * 1.09f, stepH, y + stepH * 0.5f, stone, true, true);
            y += stepH;

            Layer(root, "PedestalTrimLower", r * 1.015f, trimH, y + trimH * 0.5f, trim, false, true);
            y += trimH;
            Layer(root, "PedestalBody", r * 0.94f, bodyH, y + bodyH * 0.5f,
                ExhibitStyle.PedestalSlateMat, true, true);
            // 鼓身浮雕腰线：让主展品展台在近看时也有层次
            Layer(root, "PedestalReliefBand", r * 0.952f, 0.026f, y + bodyH * 0.55f,
                trim, false, true);

            // 八根黄铜围栏柱围绕鼓身，形成类似宫殿回廊的仪式感（轻量小方块，无碰撞）。
            float ribY = y + bodyH * 0.5f;
            float ribW = Mathf.Clamp(r * 0.075f, 0.045f, 0.065f);
            float ribH = Mathf.Max(0.06f, bodyH * 0.82f);
            for (int i = 0; i < 8; i++)
            {
                float ang = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                Transform rib = BoxLayer(root, "PedestalRib", ribW, ribH, 0f, trim, false, true);
                rib.localPosition = new Vector3(Mathf.Cos(ang) * r * 0.955f, ribY, Mathf.Sin(ang) * r * 0.955f);
                rib.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);
            }

            y += bodyH;
            Layer(root, "PedestalTrimUpper", r * 1.01f, trimH, y + trimH * 0.5f, trim, false, true);
            y += trimH;
            // 顶部第二道主题色细环 + 加厚绒布展垫。
            Layer(root, "PedestalHaloTop", r * 1.045f, 0.010f, y + 0.005f, accent, false, false);
            Layer(root, "PedestalTop", r * 1.04f, padH, y + padH * 0.5f + TopSurfaceLift,
                ExhibitStyle.PlinthTopSlateMat, true, true);
        }

        static Transform Layer(Transform root, string name, float radius, float height, float localY, Material mat,
            bool castShadow, bool receiveShadow)
        {
            Transform t = ExhibitStyle.CreateCylinder(root, name, radius, Mathf.Max(0.008f, height),
                new Vector3(0f, localY, 0f), mat);
            MeshRenderer mr = t.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = castShadow
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = receiveShadow;
            }
            return t;
        }

        static Transform BoxLayer(Transform root, string name, float width, float height, float localY, Material mat,
            bool castShadow, bool receiveShadow)
        {
            Transform t = ExhibitStyle.CreatePlate(root, name, width, Mathf.Max(0.008f, height), width, mat);
            t.localPosition = new Vector3(0f, localY, 0f);
            MeshRenderer mr = t.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = castShadow
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = receiveShadow;
            }
            return t;
        }
    }
}