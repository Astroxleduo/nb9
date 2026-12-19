using System;
using UnityEngine;

namespace NB9.Atmosphere
{
    /// <summary>情绪/氛围模式的结构化配置（纯数据，不依赖场景对象，offline 可用）。</summary>
    [Serializable]
    public class AtmosphereProfile
    {
        public string id;
        public string displayName;
        public string summary;
        public float ambientIntensityScale = 1f;
        public Color ambientTint = Color.white;
        public float fillIntensityScale = 1f;
        public Color fillTint = Color.white;
        public float fogDensity;
        public Color fogColor = new Color(0.72f, 0.76f, 0.82f, 1f);
        public float movementSpeedScale = 1f;
        public float guideVolumeScale = 1f;
        public float ttsVolumeScale = 1f;
        public float subtitleScale = 1f;
        public bool allowProactiveHints = true;
        public bool suggestQuiz;
        public bool suggestStamps;
    }

    /// <summary>
    /// 7 种确定氛围模式目录 + 中文别名解析 + 字段范围校验。
    /// 所有数值为本地可逆预设，不改变展品/模型/LFS，不引入外部资源。
    /// </summary>
    public static class AtmosphereCatalog
    {
        public const string DefaultId = "default";

        public static string[] ModeIds
        {
            get { return new[] { "default", "quiet", "family", "elder", "rain", "dusk", "guide" }; }
        }

        public static AtmosphereProfile[] BuildDefault()
        {
            return new[]
            {
                new AtmosphereProfile
                {
                    id = "default", displayName = "默认模式", summary = "标准展厅灯光、音量与移动节奏。",
                    ambientIntensityScale = 1f, ambientTint = Color.white,
                    fillIntensityScale = 1f, fillTint = Color.white,
                    fogDensity = 0f, fogColor = new Color(0.72f, 0.76f, 0.82f, 1f),
                    movementSpeedScale = 1f, guideVolumeScale = 1f, ttsVolumeScale = 1f, subtitleScale = 1f,
                    allowProactiveHints = true, suggestQuiz = false, suggestStamps = false
                },
                new AtmosphereProfile
                {
                    id = "quiet", displayName = "安静模式", summary = "降低灯光与环境音量，减少主动提示，适合安静观展。",
                    ambientIntensityScale = 0.84f, ambientTint = new Color(0.94f, 0.96f, 1f, 1f),
                    fillIntensityScale = 0.82f, fillTint = new Color(0.94f, 0.96f, 1f, 1f),
                    fogDensity = 0f, fogColor = new Color(0.62f, 0.66f, 0.72f, 1f),
                    movementSpeedScale = 0.9f, guideVolumeScale = 0.58f, ttsVolumeScale = 0.58f, subtitleScale = 1.06f,
                    allowProactiveHints = false, suggestQuiz = false, suggestStamps = false
                },
                new AtmosphereProfile
                {
                    id = "family", displayName = "亲子模式", summary = "更慢的移动、更大的字幕，提示问答闯关与数字印章。",
                    ambientIntensityScale = 1.05f, ambientTint = new Color(1f, 0.95f, 0.86f, 1f),
                    fillIntensityScale = 1.06f, fillTint = new Color(1f, 0.96f, 0.88f, 1f),
                    fogDensity = 0f, fogColor = new Color(0.74f, 0.72f, 0.66f, 1f),
                    movementSpeedScale = 0.86f, guideVolumeScale = 0.95f, ttsVolumeScale = 0.95f, subtitleScale = 1.28f,
                    allowProactiveHints = true, suggestQuiz = true, suggestStamps = true
                },
                new AtmosphereProfile
                {
                    id = "elder", displayName = "长者 / 慢行模式", summary = "移动更慢、字幕更大、减少打扰，适合长者或疲劳时使用。",
                    ambientIntensityScale = 1f, ambientTint = new Color(1f, 0.97f, 0.92f, 1f),
                    fillIntensityScale = 1.1f, fillTint = new Color(1f, 0.97f, 0.92f, 1f),
                    fogDensity = 0f, fogColor = new Color(0.7f, 0.72f, 0.74f, 1f),
                    movementSpeedScale = 0.72f, guideVolumeScale = 0.88f, ttsVolumeScale = 0.92f, subtitleScale = 1.4f,
                    allowProactiveHints = false, suggestQuiz = false, suggestStamps = false
                },
                new AtmosphereProfile
                {
                    id = "rain", displayName = "雨天模式", summary = "冷调柔光与轻雾，模拟雨天庭院氛围（不加载外部音效资源）。",
                    ambientIntensityScale = 0.8f, ambientTint = new Color(0.84f, 0.9f, 1f, 1f),
                    fillIntensityScale = 0.88f, fillTint = new Color(0.86f, 0.92f, 1f, 1f),
                    fogDensity = 0.012f, fogColor = new Color(0.62f, 0.68f, 0.74f, 1f),
                    movementSpeedScale = 0.88f, guideVolumeScale = 0.82f, ttsVolumeScale = 0.94f, subtitleScale = 1.12f,
                    allowProactiveHints = false, suggestQuiz = false, suggestStamps = false
                },
                new AtmosphereProfile
                {
                    id = "dusk", displayName = "黄昏模式", summary = "暖色低照度光照与轻雾，营造黄昏观展氛围。",
                    ambientIntensityScale = 0.84f, ambientTint = new Color(1f, 0.86f, 0.68f, 1f),
                    fillIntensityScale = 0.94f, fillTint = new Color(1f, 0.88f, 0.72f, 1f),
                    fogDensity = 0.008f, fogColor = new Color(0.75f, 0.58f, 0.42f, 1f),
                    movementSpeedScale = 0.9f, guideVolumeScale = 0.88f, ttsVolumeScale = 0.94f, subtitleScale = 1.1f,
                    allowProactiveHints = false, suggestQuiz = false, suggestStamps = false
                },
                new AtmosphereProfile
                {
                    id = "guide", displayName = "讲解模式", summary = "压低环境光，突出展品与讲解内容，减少干扰。",
                    ambientIntensityScale = 0.9f, ambientTint = new Color(0.96f, 0.97f, 1f, 1f),
                    fillIntensityScale = 1.05f, fillTint = Color.white,
                    fogDensity = 0f, fogColor = new Color(0.68f, 0.72f, 0.78f, 1f),
                    movementSpeedScale = 0.92f, guideVolumeScale = 1f, ttsVolumeScale = 1f, subtitleScale = 1.12f,
                    allowProactiveHints = false, suggestQuiz = false, suggestStamps = false
                }
            };
        }

        public static AtmosphereProfile GetDefaultProfile()
        {
            return BuildDefault()[0];
        }

        public static bool TryGet(string raw, out AtmosphereProfile profile)
        {
            profile = null;
            string norm = NormalizeId(raw);
            if (string.IsNullOrEmpty(norm)) return false;
            AtmosphereProfile[] all = BuildDefault();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].id == norm)
                {
                    profile = all[i];
                    return true;
                }
            }
            return false;
        }

        /// <summary>把模式 id 或中文别名归一化为内部 id；无法识别返回 null。</summary>
        public static string NormalizeId(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string t = raw.Trim().ToLowerInvariant().Replace(" ", string.Empty);
            if (t.Length == 0) return null;

            if (t == "default" || t == "默认" || t == "默认模式" || t == "标准" || t == "标准模式" || t == "恢复正常" || t == "恢复默认" || t == "退出氛围模式") return "default";
            if (t == "quiet" || t == "安静" || t == "安静模式" || t == "静一点" || t == "安静一点") return "quiet";
            if (t == "family" || t == "亲子" || t == "亲子模式" || t == "小朋友模式") return "family";
            if (t == "elder" || t == "长者" || t == "长者模式" || t == "疲劳" || t == "疲劳模式" || t == "我有点累" || t == "有点累" || t == "累了" || t == "慢一点" || t == "慢点") return "elder";
            if (t == "rain" || t == "雨天" || t == "雨天模式" || t == "下雨" || t == "切雨天" || t == "下雨模式") return "rain";
            if (t == "dusk" || t == "黄昏" || t == "黄昏模式" || t == "傍晚" || t == "夕阳模式") return "dusk";
            if (t == "guide" || t == "讲解" || t == "讲解模式" || t == "讲解员模式" || t == "导览模式") return "guide";
            return null;
        }

        public static bool TryParse(string raw, out AtmosphereProfile profile)
        {
            profile = null;
            string id = NormalizeId(raw);
            return !string.IsNullOrEmpty(id) && TryGet(id, out profile);
        }

        /// <summary>命令词识别（支持带“切换/打开/切到…”的整句）；无法识别返回 null。</summary>
        public static string MatchCommand(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string t = raw.Trim().ToLowerInvariant().Replace(" ", string.Empty);
            if (t.Length == 0) return null;
            string exact = NormalizeId(t);
            if (!string.IsNullOrEmpty(exact)) return exact;
            if (t.Contains("恢复默认") || t.Contains("默认模式") || t.Contains("恢复正常")) return "default";
            if (t.Contains("安静模式") || t.Contains("安静一点")) return "quiet";
            if (t.Contains("亲子模式") || t.Contains("小朋友模式")) return "family";
            if (t.Contains("我有点累") || t.Contains("疲劳模式") || t.Contains("长者模式") || t.Contains("慢一点")) return "elder";
            if (t.Contains("雨天模式") || t.Contains("切雨天") || t.Contains("下雨模式")) return "rain";
            if (t.Contains("黄昏模式") || t.Contains("傍晚")) return "dusk";
            if (t.Contains("讲解模式") || t.Contains("讲解员模式")) return "guide";
            return null;
        }

        public static bool Validate(AtmosphereProfile profile, out string error)
        {
            error = null;
            if (profile == null) { error = "null_profile"; return false; }
            if (string.IsNullOrEmpty(profile.id) || string.IsNullOrEmpty(profile.displayName) || string.IsNullOrEmpty(profile.summary))
            {
                error = "missing_text";
                return false;
            }
            if (!InRange(profile.ambientIntensityScale, 0.4f, 1.3f)) { error = "ambientIntensityScale_out_of_range"; return false; }
            if (!InRange(profile.fillIntensityScale, 0.4f, 1.4f)) { error = "fillIntensityScale_out_of_range"; return false; }
            if (!InRange(profile.fogDensity, 0f, 0.05f)) { error = "fogDensity_out_of_range"; return false; }
            if (!InRange(profile.movementSpeedScale, 0.5f, 1.2f)) { error = "movementSpeedScale_out_of_range"; return false; }
            if (!InRange(profile.guideVolumeScale, 0f, 1f)) { error = "guideVolumeScale_out_of_range"; return false; }
            if (!InRange(profile.ttsVolumeScale, 0f, 1f)) { error = "ttsVolumeScale_out_of_range"; return false; }
            if (!InRange(profile.subtitleScale, 0.9f, 1.6f)) { error = "subtitleScale_out_of_range"; return false; }
            return true;
        }

        public static bool ValidateAll(out string error)
        {
            error = null;
            AtmosphereProfile[] all = BuildDefault();
            if (all.Length != ModeIds.Length) { error = "mode_count_mismatch"; return false; }
            for (int i = 0; i < all.Length; i++)
            {
                string e;
                if (!Validate(all[i], out e)) { error = all[i] != null ? all[i].id + ":" + e : e; return false; }
                if (all[i].id != ModeIds[i]) { error = "mode_order_mismatch"; return false; }
            }
            return true;
        }

        static bool InRange(float v, float min, float max)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v) && v >= min && v <= max;
        }
    }
}