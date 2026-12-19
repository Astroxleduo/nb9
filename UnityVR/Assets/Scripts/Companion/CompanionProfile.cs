using System;

namespace NB9.Companion
{
    [Serializable]
    public class CompanionModeProfile
    {
        public string id;
        public string displayName;
        public string summary;
        public string tone;
        public bool proactiveEnabled;
        public float proactiveCooldownSeconds;
        public bool follow;
    }

    /// <summary>搭子生成建议时使用的只读上下文（可由运行时采集，也可由 Editor 探针直接构造）。</summary>
    [Serializable]
    public class CompanionContext
    {
        public string gazeExhibitId = string.Empty;
        public string gazeExhibitName = string.Empty;
        public string[] nearbyNames = new string[0];
        public int visitedCount;
        public int stampCount;
        public int exhibitTotal;
        public int suggestionIndex;
        public bool guidePlaying;
        public bool modalBlocking;

        public CompanionContext CloneWithIndex(int index)
        {
            return new CompanionContext
            {
                gazeExhibitId = gazeExhibitId ?? string.Empty,
                gazeExhibitName = gazeExhibitName ?? string.Empty,
                nearbyNames = nearbyNames ?? new string[0],
                visitedCount = visitedCount,
                stampCount = stampCount,
                exhibitTotal = exhibitTotal,
                suggestionIndex = index,
                guidePlaying = guidePlaying,
                modalBlocking = modalBlocking
            };
        }
    }

    /// <summary>
    /// 虚拟观展搭子离线配置/文案生成/命令解析（纯模型，不依赖场景/网络/外部资源）。
    /// 文案仅基于现有展品名称/观展进度做通用陪伴与观展建议，不编造馆方专有数据。
    /// </summary>
    public static class CompanionCatalog
    {
        public static readonly string[] ModeIds = { "gentle", "guide", "concise", "quiet" };

        public static CompanionModeProfile[] BuildDefault()
        {
            return new[]
            {
                new CompanionModeProfile
                {
                    id = "gentle",
                    displayName = "温和陪伴",
                    summary = "轻声陪着慢慢逛，主动提示少而柔和，适合放松观展。",
                    tone = "温和、简短、不催促",
                    proactiveEnabled = true,
                    proactiveCooldownSeconds = 45f,
                    follow = true
                },
                new CompanionModeProfile
                {
                    id = "guide",
                    displayName = "知识讲解",
                    summary = "看到展品时优先补充观察角度和背景线索，适合想深入了解的观众。",
                    tone = "清晰、知识性、引导观察",
                    proactiveEnabled = true,
                    proactiveCooldownSeconds = 24f,
                    follow = true
                },
                new CompanionModeProfile
                {
                    id = "concise",
                    displayName = "简洁提示",
                    summary = "一句话提示当前可以看什么、问什么，减少打扰。",
                    tone = "短句、直接、可执行",
                    proactiveEnabled = true,
                    proactiveCooldownSeconds = 36f,
                    follow = true
                },
                new CompanionModeProfile
                {
                    id = "quiet",
                    displayName = "安静陪伴",
                    summary = "不主动说话，只在你提问或召唤时回应。",
                    tone = "安静、按需回应",
                    proactiveEnabled = false,
                    proactiveCooldownSeconds = 0f,
                    follow = true
                }
            };
        }

        public static string NormalizeId(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string t = raw.Trim().ToLowerInvariant().Replace(" ", string.Empty);
            if (t.Length == 0) return string.Empty;
            if (t == "gentle" || t == "kind" || t == "温和陪伴" || t == "温和模式" || t == "温和搭子" || t == "陪伴模式" || t == "温和") return "gentle";
            if (t == "guide" || t == "knowledge" || t == "知识讲解" || t == "主动讲解" || t == "讲解搭子" || t == "主动讲解搭子" || t == "知识讲解搭子" || t == "讲解型搭子") return "guide";
            if (t == "concise" || t == "brief" || t == "简洁提示" || t == "简洁模式" || t == "简洁搭子" || t == "简短提示" || t == "简洁") return "concise";
            if (t == "quiet" || t == "silent" || t == "安静陪伴" || t == "安静搭子" || t == "仅问答" || t == "问答模式" || t == "只问答") return "quiet";
            if (t.Contains("温和陪伴") || t.Contains("温和搭子")) return "gentle";
            if (t.Contains("讲解搭子") || t.Contains("主动讲解") || t.Contains("知识讲解")) return "guide";
            if (t.Contains("简洁提示") || t.Contains("简洁模式") || t.Contains("简洁搭子") || t.Contains("简短提示")) return "concise";
            if (t.Contains("安静陪伴") || t.Contains("仅问答") || t.Contains("只问答")) return "quiet";
            return string.Empty;
        }

        public static bool TryGet(string id, out CompanionModeProfile profile)
        {
            profile = null;
            string norm = NormalizeId(id);
            if (string.IsNullOrEmpty(norm)) return false;
            CompanionModeProfile[] all = BuildDefault();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].id == norm) { profile = all[i]; return true; }
            }
            return false;
        }

        public static bool TryParse(string raw, out CompanionModeProfile profile)
        {
            profile = null;
            string norm = NormalizeId(raw);
            return !string.IsNullOrEmpty(norm) && TryGet(norm, out profile);
        }

        public static CompanionModeProfile GetDefaultProfile()
        {
            CompanionModeProfile p;
            return TryGet(ModeIds[0], out p) ? p : null;
        }

        public static bool Validate(CompanionModeProfile profile, out string error)
        {
            error = null;
            if (profile == null) { error = "profile_null"; return false; }
            if (string.IsNullOrEmpty(profile.id)) { error = "missing_id"; return false; }
            if (string.IsNullOrEmpty(profile.displayName)) { error = "missing_name"; return false; }
            if (string.IsNullOrEmpty(profile.summary)) { error = "missing_summary"; return false; }
            if (string.IsNullOrEmpty(profile.tone)) { error = "missing_tone"; return false; }
            if (float.IsNaN(profile.proactiveCooldownSeconds) || float.IsInfinity(profile.proactiveCooldownSeconds) ||
                profile.proactiveCooldownSeconds < 0f || profile.proactiveCooldownSeconds > 180f)
            {
                error = "cooldown_out_of_range";
                return false;
            }
            if (profile.proactiveEnabled && profile.proactiveCooldownSeconds < 10f)
            {
                error = "proactive_cooldown_too_short";
                return false;
            }
            if (!profile.proactiveEnabled && profile.id == "quiet" && profile.proactiveCooldownSeconds > 0.001f)
            {
                error = "quiet_must_not_proactive";
                return false;
            }
            return true;
        }

        public static bool ValidateAll(out string error)
        {
            error = null;
            CompanionModeProfile[] all = BuildDefault();
            if (all.Length != ModeIds.Length) { error = "mode_count_mismatch"; return false; }
            for (int i = 0; i < all.Length; i++)
            {
                string e;
                if (!Validate(all[i], out e)) { error = (all[i] != null ? all[i].id : "null") + ":" + e; return false; }
                if (all[i].id != ModeIds[i]) { error = "mode_order_mismatch"; return false; }
            }
            return true;
        }

        static readonly string[][] Greetings =
        {
            new[]
            {
                "我在这儿，陪你慢慢逛，不用赶时间。",
                "又见面啦，看到喜欢的展品就停下来，我陪你一起看。",
                "慢慢走就好，有想问的随时叫我。"
            },
            new[]
            {
                "我来陪你一起看展：停在展品前可以问我「这是什么」。",
                "观展搭子准备好了，想先了解哪件展品？",
                "我们可以一件件看，先观察，再听线索。"
            },
            new[]
            {
                "我在。说「给我个建议」或「换一条建议」。",
                "搭子在线：停在某件展品前可以直接提问。",
                "需要简短提示就叫我。"
            },
            new[]
            {
                "安静陪伴中，我只在你提问时回应。",
                "我在旁边安静等着，有需要再叫我。",
                "已切到安静陪伴，不主动打扰。"
            }
        };

        static readonly string[][] GazeHints =
        {
            new[]
            {
                "你在看「{0}」，不着急，先慢慢感受它的形状和质感。",
                "「{0}」挺有意思的，先看细节，想问什么随时叫我。"
            },
            new[]
            {
                "「{0}」可以看器形、材质和年代线索；想问细节就说「这是什么」。",
                "建议停在「{0}」前：先看整体，再找纹饰、铭文或工艺线索。"
            },
            new[]
            {
                "看「{0}」：可问「这是什么」或「什么年代」。",
                "「{0}」：先看说明牌，再听导览。"
            },
            new[]
            {
                "（安静陪伴）需要时再说「给我个建议」。",
                "（安静陪伴）你正在看「{0}」，有需要再叫我。"
            }
        };

        static readonly string[][] NearbyHints =
        {
            new[]
            {
                "附近有「{0}」，想的话可以走过去看看。",
                "前面还有「{0}」，等你准备好了再去。"
            },
            new[]
            {
                "附近有「{0}」，可以对照工艺与用途来看。",
                "下一件可看「{0}」，观察它和其他展品的差别。"
            },
            new[]
            {
                "下一件：「{0}」。",
                "附近：「{0}」，可前往细看。"
            },
            new[]
            {
                "（安静陪伴）需要时再说「给我个建议」。",
                "（安静陪伴）附近有「{0}」，想看再过去。"
            }
        };

        static readonly string[][] GenericHints =
        {
            new[]
            {
                "我在这儿，慢慢看就好。",
                "不赶时间，挑一件喜欢的展品多停一会儿。",
                "累了就休息一下，需要建议时跟我说。"
            },
            new[]
            {
                "可以沿主展廊慢慢走，看到感兴趣的展品就停下，我来补充背景。",
                "建议先看展品说明，再听导览；想深入可以问「这是什么」「什么年代」。",
                "每件展品都可以从形状、材质和用途三个角度开始观察。"
            },
            new[]
            {
                "说「换一条建议」获取下一件推荐。",
                "说「打开搭子面板」查看模式。",
                "停在一件展品前，可直接问「这是什么」。"
            },
            new[]
            {
                "（安静陪伴）需要时再说「给我个建议」。",
                "安静陪伴中，我只在你提问时回答。",
                "有需要就叫我，我会一直在这儿。"
            }
        };

        static int ModeIndex(string modeId)
        {
            string norm = NormalizeId(modeId);
            for (int i = 0; i < ModeIds.Length; i++)
            {
                if (ModeIds[i] == norm) return i;
            }
            return 0;
        }

        static int IndexOf(int cursor, int length)
        {
            if (length <= 0) return 0;
            return ((cursor % length) + length) % length;
        }

        static string SafeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            string t = name.Trim();
            if (t.Length > 26) t = t.Substring(0, 26);
            return t;
        }

        public static string BuildGreeting(string modeId, CompanionContext context)
        {
            int mi = ModeIndex(modeId);
            int cursor = context != null ? context.suggestionIndex : 0;
            string[] pool = Greetings[mi];
            return pool[IndexOf(cursor, pool.Length)];
        }

        public static string BuildHint(string modeId, CompanionContext context)
        {
            int mi = ModeIndex(modeId);
            int cursor = context != null ? context.suggestionIndex : 0;
            string gazeName = context != null ? SafeName(context.gazeExhibitName) : string.Empty;
            string nearbyName = string.Empty;
            if (context != null && context.nearbyNames != null)
            {
                for (int i = 0; i < context.nearbyNames.Length; i++)
                {
                    string n = SafeName(context.nearbyNames[i]);
                    if (!string.IsNullOrEmpty(n)) { nearbyName = n; break; }
                }
            }

            if (!string.IsNullOrEmpty(gazeName))
            {
                string[] pool = GazeHints[mi];
                string s = pool[IndexOf(cursor, pool.Length)];
                return s.IndexOf("{0}", StringComparison.Ordinal) >= 0 ? s.Replace("{0}", gazeName) : s;
            }
            if (!string.IsNullOrEmpty(nearbyName))
            {
                string[] pool = NearbyHints[mi];
                string s = pool[IndexOf(cursor, pool.Length)];
                return s.IndexOf("{0}", StringComparison.Ordinal) >= 0 ? s.Replace("{0}", nearbyName) : s;
            }
            string[] generic = GenericHints[mi];
            return generic[IndexOf(cursor, generic.Length)];
        }

        public static string BuildSuggestion(string modeId, CompanionContext context)
        {
            return BuildHint(modeId, context);
        }

        /// <summary>
        /// 识别搭子语音/文本命令：open/close/reset/set_mode/suggest/next_suggestion/status。
        /// 不匹配“安静一点/安静模式/讲解模式”等既有氛围模式命令，避免劫持。
        /// </summary>
        public static bool MatchCommand(string rawText, out string action, out string modeId)
        {
            action = string.Empty;
            modeId = string.Empty;
            if (string.IsNullOrEmpty(rawText)) return false;
            string t = rawText.Trim().Trim('。', '！', '!', '?', '？', '，', ',').ToLowerInvariant().Replace(" ", string.Empty);
            if (t.Length == 0) return false;

            if (t == "收起搭子" || t == "关闭搭子" || t == "隐藏搭子" || t == "收起小精灵" || t == "关闭小精灵" ||
                t == "关闭观展搭子" || t == "收起观展搭子" || t == "隐藏观展搭子")
            {
                action = "close";
                return true;
            }
            if (t == "复位搭子" || t == "重置搭子" || t == "搭子复位" || t == "重置观展搭子")
            {
                action = "reset";
                return true;
            }
            if (t == "搭子状态" || t == "观展搭子状态" || t == "搭子你在吗")
            {
                action = "status";
                return true;
            }
            if (t == "换一条建议" || t == "换一条" || t == "再来一条" || t == "下一条建议" || t == "换个建议" ||
                t == "换一个建议" || t == "再来个建议" || t == "下一条")
            {
                action = "next_suggestion";
                return true;
            }
            if (t == "给我个建议" || t == "给个建议" || t == "给点建议" || t == "给我点建议" || t == "推荐下一站" ||
                t == "推荐一件展品" || t == "观展建议" || t == "给个观展建议" || (t.StartsWith("给我") && t.Contains("建议")))
            {
                action = "suggest";
                return true;
            }
            if (t.Contains("安静陪伴") || t.Contains("仅问答") || t.Contains("只问答") || t.Contains("只跟着我") || t.Contains("别主动说话"))
            {
                action = "set_mode"; modeId = "quiet"; return true;
            }
            if (t.Contains("简洁提示") || t.Contains("简洁模式") || t.Contains("简洁搭子") || t.Contains("简短提示"))
            {
                action = "set_mode"; modeId = "concise"; return true;
            }
            if (t.Contains("讲解搭子") || t.Contains("主动讲解") || t.Contains("知识讲解"))
            {
                action = "set_mode"; modeId = "guide"; return true;
            }
            if (t.Contains("温和陪伴") || t.Contains("温和搭子") || t.Contains("陪伴模式"))
            {
                action = "set_mode"; modeId = "gentle"; return true;
            }
            if (t == "搭子" || t == "观展搭子" || t == "小精灵" || t == "打开搭子" || t == "打开观展搭子" ||
                t == "召唤搭子" || t == "唤醒搭子" || t == "叫出搭子" || t == "打开小精灵" || t == "唤醒小精灵" ||
                t == "叫出小精灵" || t == "搭子在吗" || t == "小精灵在吗")
            {
                action = "open";
                return true;
            }
            return false;
        }
    }

    /// <summary>确定性主动提示冷却状态（可由探针直接驱动，不依赖 Time）。</summary>
    [Serializable]
    public class CompanionCooldownState
    {
        public float lastTriggerTime = -999f;

        public bool CanTrigger(float now, float cooldownSeconds)
        {
            if (cooldownSeconds <= 0f) return false;
            if (float.IsNaN(now) || float.IsInfinity(now)) return false;
            if (now < lastTriggerTime) return false;
            return (now - lastTriggerTime) >= cooldownSeconds;
        }

        public void Mark(float now)
        {
            lastTriggerTime = now;
        }

        public void Reset()
        {
            lastTriggerTime = -999f;
        }
    }
}