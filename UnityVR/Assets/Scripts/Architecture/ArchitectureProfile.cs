using System;
using UnityEngine;

namespace NB9.Architecture
{
    [Serializable]
    public class ArchitectureLayer
    {
        public string id;
        public string displayName;
        public string note;
        public Vector3 size = Vector3.one;
        public Vector3 baseOffset;
        public Vector3 explodeOffset;
        public Color color = Color.gray;
        public float alpha = 0.72f;
    }

    [Serializable]
    public class ArchitectureProfile
    {
        public string id;
        public string displayName;
        public string summary;
        public string note;
        public ArchitectureLayer[] layers;
    }

    /// <summary>
    /// 建筑特色可视化主题目录（纯配置，不依赖场景/网络/外部资源）。
    /// 说明：全部为通用建筑知识示意，不编造馆方测绘/专有数据；运行时由 ArchitectureVisualController 生成轻量几何体。
    /// </summary>
    public static class ArchitectureCatalog
    {
        public static readonly string[] FeatureIds = { "wapan_wall", "shadow_light", "roof_garden", "museum_form" };

        const string SchematicNote = "示意模型：仅用于理解常见建筑关系，非馆方测绘数据。";

        static ArchitectureLayer Layer(string id, string name, string note, float sx, float sy, float sz,
            float bx, float by, float bz, float ex, float ey, float ez, Color color, float alpha = 0.72f)
        {
            return new ArchitectureLayer
            {
                id = id,
                displayName = name,
                note = note,
                size = new Vector3(sx, sy, sz),
                baseOffset = new Vector3(bx, by, bz),
                explodeOffset = new Vector3(ex, ey, ez),
                color = color,
                alpha = alpha
            };
        }

        static Color C(float r, float g, float b)
        {
            return new Color(r, g, b, 1f);
        }

        public static ArchitectureProfile[] BuildDefault()
        {
            return new[]
            {
                new ArchitectureProfile
                {
                    id = "wapan_wall",
                    displayName = "瓦爿墙结构",
                    summary = "把旧砖、碎瓦与混凝土基层分层拆开看：骨料来源不同，叠砌后形成富肌理的墙体。",
                    note = SchematicNote,
                    layers = new[]
                    {
                        Layer("concrete_core", "混凝土基层", "承重与粘结的基层（示意）。", 3.6f, 0.6f, 0.42f, 0f, 0.3f, 0f, 0f, 0f, -1.2f, C(0.36f, 0.37f, 0.38f), 0.78f),
                        Layer("old_brick", "旧砖层", "回收旧砖错缝排列，形成暖色块面（示意）。", 3.6f, 0.55f, 0.32f, 0f, 0.88f, 0.08f, -0.6f, 0.4f, 0.8f, C(0.58f, 0.39f, 0.28f), 0.8f),
                        Layer("tile_fragments", "碎瓦片层", "碎瓦与瓦爿填缝，减少材料浪费（示意）。", 3.6f, 0.5f, 0.28f, 0f, 1.44f, 0.14f, 0.6f, 0.9f, 0.7f, C(0.4f, 0.44f, 0.47f), 0.78f),
                        Layer("edge_brick", "收边砖瓦", "边缘用整砖/瓦片收口，强调水平层次（示意）。", 3.6f, 0.4f, 0.32f, 0f, 1.96f, 0.06f, 0f, 1.5f, -0.6f, C(0.52f, 0.49f, 0.44f), 0.76f),
                    }
                },
                new ArchitectureProfile
                {
                    id = "shadow_light",
                    displayName = "光影与材料关系",
                    summary = "用墙体、木格栅、水面与竹影的相对位置，观察遮挡、反射和阴影如何共同塑造空间。",
                    note = SchematicNote,
                    layers = new[]
                    {
                        Layer("wall_slab", "实墙遮光面", "实墙阻挡直射光，形成明暗对比（示意）。", 3.2f, 1.8f, 0.25f, -0.4f, 1.0f, 0f, -1.2f, 0f, 0f, C(0.52f, 0.5f, 0.47f), 0.76f),
                        Layer("timber_screen", "木格栅", "格栅过滤光线，产生节奏性条纹阴影（示意）。", 2.6f, 1.6f, 0.12f, 0.2f, 1.2f, 0.45f, 0f, 0.5f, 1.2f, C(0.5f, 0.32f, 0.17f), 0.8f),
                        Layer("water_plane", "庭院水面", "水面反射光线，让庭院更通透（示意）。", 2.8f, 0.08f, 1.8f, 0f, 0.1f, 1.4f, 0f, -0.4f, 1.8f, C(0.22f, 0.42f, 0.52f), 0.58f),
                        Layer("bamboo_shadow", "竹影层", "竹与植物投下柔和斑驳影子（示意）。", 1.6f, 1.4f, 0.08f, 1.1f, 1.1f, 1.0f, 1.4f, 0.8f, 0.6f, C(0.27f, 0.44f, 0.3f), 0.56f),
                    }
                },
                new ArchitectureProfile
                {
                    id = "roof_garden",
                    displayName = "屋顶花园层次",
                    summary = "从结构板、种植土、植被到步道，拆看屋顶花园如何叠合承重、排水与休憩功能（示意）。",
                    note = SchematicNote,
                    layers = new[]
                    {
                        Layer("roof_slab", "屋顶结构板", "承托上方土层的结构板（示意）。", 4.2f, 0.28f, 2.8f, 0f, 0.14f, 0f, 0f, -0.9f, 0f, C(0.5f, 0.5f, 0.5f), 0.78f),
                        Layer("soil_layer", "种植土层", "为植物提供养分并需配合排水层（示意）。", 3.8f, 0.22f, 2.4f, 0f, 0.4f, 0f, 0f, 0.1f, 0.9f, C(0.42f, 0.31f, 0.22f), 0.78f),
                        Layer("planting", "草木植被层", "低矮草木柔化屋顶轮廓（示意）。", 3.6f, 0.45f, 2.2f, 0f, 0.72f, 0f, 0f, 1.3f, 0.7f, C(0.25f, 0.46f, 0.29f), 0.76f),
                        Layer("path_rail", "步道与栏杆", "步道与栏杆组织观景动线（示意）。", 3.8f, 0.16f, 0.4f, 0f, 0.56f, 1.15f, 0.8f, 0.9f, -0.8f, C(0.64f, 0.6f, 0.5f), 0.76f),
                    }
                },
                new ArchitectureProfile
                {
                    id = "museum_form",
                    displayName = "博物馆体量示意",
                    summary = "把基座、主体体量、屋顶平台与外墙肌理拆开，理解建筑由下到上的组成关系（示意）。",
                    note = SchematicNote,
                    layers = new[]
                    {
                        Layer("plinth", "基座", "抬高并稳定建筑体量（示意）。", 4.4f, 0.4f, 3.0f, 0f, 0.2f, 0f, 0f, -1.0f, 0f, C(0.46f, 0.46f, 0.45f), 0.78f),
                        Layer("main_volume", "主体体量", "主要使用空间形成稳重的整体（示意）。", 3.8f, 1.6f, 2.4f, 0f, 1.18f, 0f, 0f, 0.2f, -0.8f, C(0.57f, 0.56f, 0.53f), 0.78f),
                        Layer("roof_terrace", "屋顶平台", "屋顶可结合绿化与观景空间（示意）。", 4.0f, 0.2f, 2.6f, 0f, 2.08f, 0f, 0f, 1.4f, 0.6f, C(0.33f, 0.43f, 0.35f), 0.76f),
                        Layer("wapan_skin", "外墙肌理示意", "外墙可结合瓦爿等地域材料肌理（示意）。", 2.0f, 1.2f, 0.12f, 1.6f, 1.1f, 1.22f, 1.2f, 0.8f, 1.4f, C(0.43f, 0.45f, 0.47f), 0.76f),
                    }
                }
            };
        }

        public static string NormalizeId(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string t = raw.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(t)) return string.Empty;
            if (t == "wapan_wall" || t == "wapan" || t == "瓦爿墙" || t == "瓦爿" || t == "瓦爿墙结构" || t == "瓦片墙" || t == "旧砖瓦墙") return "wapan_wall";
            if (t == "shadow_light" || t == "shadow" || t == "光影" || t == "建筑光影" || t == "光影关系" || t == "光影庭院" || t == "材料视角" || t == "切换材料视角" || t == "砖瓦木水") return "shadow_light";
            if (t == "roof_garden" || t == "roof" || t == "屋顶花园" || t == "屋顶庭院" || t == "屋顶观景") return "roof_garden";
            if (t == "museum_form" || t == "museum" || t == "博物馆" || t == "博物馆建筑" || t == "建筑体量" || t == "建筑外观" || t == "博物馆体量") return "museum_form";
            // 容忍带前缀/后缀的口语化别名（例如“展示瓦爿墙结构”“看屋顶花园”）
            if (t.Contains("瓦爿")) return "wapan_wall";
            if (t.Contains("屋顶花园") || t.Contains("屋顶庭院")) return "roof_garden";
            if (t.Contains("光影") || t.Contains("材料视角")) return "shadow_light";
            if (t.Contains("博物馆建筑") || t.Contains("建筑体量") || t.Contains("博物馆体量") || t.Contains("博物馆")) return "museum_form";
            return string.Empty;
        }

        public static bool TryGet(string id, out ArchitectureProfile profile)
        {
            profile = null;
            string norm = NormalizeId(id);
            if (string.IsNullOrEmpty(norm)) return false;
            ArchitectureProfile[] all = BuildDefault();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].id == norm) { profile = all[i]; return true; }
            }
            return false;
        }

        public static bool TryParse(string raw, out ArchitectureProfile profile)
        {
            profile = null;
            string norm = NormalizeId(raw);
            return !string.IsNullOrEmpty(norm) && TryGet(norm, out profile);
        }

        public static ArchitectureProfile GetDefaultProfile()
        {
            ArchitectureProfile p;
            return TryGet(FeatureIds[0], out p) ? p : null;
        }

        public static bool Validate(ArchitectureProfile profile, out string error)
        {
            error = null;
            if (profile == null) { error = "profile_null"; return false; }
            if (string.IsNullOrEmpty(profile.id)) { error = "missing_id"; return false; }
            if (string.IsNullOrEmpty(profile.displayName)) { error = "missing_name"; return false; }
            if (string.IsNullOrEmpty(profile.summary)) { error = "missing_summary"; return false; }
            if (string.IsNullOrEmpty(profile.note)) { error = "missing_note"; return false; }
            if (profile.layers == null || profile.layers.Length < 2 || profile.layers.Length > 6) { error = "layers_count_out_of_range"; return false; }
            for (int i = 0; i < profile.layers.Length; i++)
            {
                ArchitectureLayer l = profile.layers[i];
                if (l == null) { error = "layer_null"; return false; }
                if (string.IsNullOrEmpty(l.id) || string.IsNullOrEmpty(l.displayName) || string.IsNullOrEmpty(l.note))
                {
                    error = "layer_missing_text:" + i;
                    return false;
                }
                if (!Finite(l.size.x) || !Finite(l.size.y) || !Finite(l.size.z) ||
                    l.size.x < 0.05f || l.size.x > 10f || l.size.y < 0.05f || l.size.y > 6f || l.size.z < 0.05f || l.size.z > 6f)
                {
                    error = "layer_size_out_of_range:" + l.id;
                    return false;
                }
                if (!Finite(l.baseOffset.x) || !Finite(l.baseOffset.y) || !Finite(l.baseOffset.z) ||
                    !Finite(l.explodeOffset.x) || !Finite(l.explodeOffset.y) || !Finite(l.explodeOffset.z) ||
                    Mathf.Abs(l.explodeOffset.x) > 6f || Mathf.Abs(l.explodeOffset.y) > 6f || Mathf.Abs(l.explodeOffset.z) > 6f)
                {
                    error = "layer_offset_out_of_range:" + l.id;
                    return false;
                }
                if (l.alpha < 0.25f || l.alpha > 1f) { error = "layer_alpha_out_of_range:" + l.id; return false; }
                if (l.color.r < 0f || l.color.r > 1f || l.color.g < 0f || l.color.g > 1f || l.color.b < 0f || l.color.b > 1f)
                {
                    error = "layer_color_out_of_range:" + l.id;
                    return false;
                }
            }
            return true;
        }

        public static bool ValidateAll(out string error)
        {
            error = null;
            ArchitectureProfile[] all = BuildDefault();
            if (all.Length != FeatureIds.Length) { error = "feature_count_mismatch"; return false; }
            for (int i = 0; i < all.Length; i++)
            {
                string e;
                if (!Validate(all[i], out e)) { error = (all[i] != null ? all[i].id : "null") + ":" + e; return false; }
                if (all[i].id != FeatureIds[i]) { error = "feature_order_mismatch"; return false; }
            }
            return true;
        }

        static bool Finite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        /// <summary>
        /// 识别建筑可视化语音/文本命令：输出 action（open/close/reset/next_layer/prev_layer/explode/collapse）
        /// 与 featureId（open 时有效）。无法识别返回 false。
        /// </summary>
        public static bool MatchCommand(string rawText, out string action, out string featureId)
        {
            action = string.Empty;
            featureId = string.Empty;
            if (string.IsNullOrEmpty(rawText)) return false;
            string t = rawText.Trim().Trim('。', '！', '!', '?', '？', '，', ',').Replace(" ", string.Empty);
            if (t.Length == 0) return false;

            if (t == "收起建筑" || t == "关闭拆解" || t == "关闭建筑拆解" || t == "关闭建筑可视化" ||
                t == "关闭建筑" || t == "收起建筑拆解" || t == "隐藏建筑拆解")
            {
                action = "close";
                return true;
            }
            if (t == "复位建筑" || t == "复位建筑拆解" || t == "建筑复位" || t == "恢复原状" || t == "还原建筑")
            {
                action = "reset";
                return true;
            }
            if (t == "下一层" || t == "下一层级" || t == "下一层结构")
            {
                action = "next_layer";
                return true;
            }
            if (t == "上一层" || t == "上一层级" || t == "上一层结构")
            {
                action = "prev_layer";
                return true;
            }
            if (t == "展开分层" || t == "展开结构" || t == "拆开建筑" || t == "建筑展开" || t == "展开建筑")
            {
                action = "explode";
                return true;
            }
            if (t == "收起分层" || t == "合拢建筑" || t == "合拢分层" || t == "合上结构")
            {
                action = "collapse";
                return true;
            }

            // 主题打开命令：仅匹配明确点名建筑主题的句式，避免劫持“去/走到屋顶花园”等移动命令
            if (t.Contains("瓦爿"))
            {
                action = "open"; featureId = "wapan_wall"; return true;
            }
            if (t.Contains("屋顶花园") || t.Contains("屋顶庭院"))
            {
                if (t == "屋顶花园" || t == "屋顶庭院" || t.Contains("看") || t.Contains("展示") || t.Contains("拆解") || t.Contains("打开") || t.Contains("切换") || t.Contains("结构"))
                {
                    action = "open"; featureId = "roof_garden"; return true;
                }
            }
            if (t.Contains("建筑光影") || t.Contains("光影关系") || t.Contains("光影庭院") || t.Contains("材料视角") || t.Contains("砖瓦木水") ||
                (t == "光影" || t == "看光影" || t == "展示光影" || t == "切换材料视角" || t == "建筑光影关系"))
            {
                action = "open"; featureId = "shadow_light"; return true;
            }
            if (t.Contains("博物馆建筑") || t.Contains("建筑体量") || t.Contains("博物馆体量") || t == "拆解博物馆" ||
                t == "看博物馆" || t == "展示博物馆" || t == "博物馆外观")
            {
                action = "open"; featureId = "museum_form"; return true;
            }
            return false;
        }
    }
}