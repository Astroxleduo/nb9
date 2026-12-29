using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>语义判断结果：去哪个展厅 / 已在其中 / 需要澄清推荐 / 列出展厅。</summary>
    public class HallDecision
    {
        /// <summary>switch / current / clarify / list / none</summary>
        public string Kind = "none";
        public HallDto Target;
        public List<HallDto> Candidates = new List<HallDto>();
        /// <summary>语义原因：era_older / era_newer / already_oldest / already_latest / already_in_target / ambiguous / no_match / semantic / list / neighbor</summary>
        public string Reason = string.Empty;
    }

    /// <summary>
    /// 展厅目录与离线语义判断（与后端 backend/content/exhibition_halls.json 对齐）：
    ///   - 内置 2 个展厅（第一展厅 · 镇馆之宝；第二展厅 · 主题轮展，含 3 个展品组）作为后端 /halls 不可用时的离线回退；
    ///   - 明确点名展厅（"去第一展厅""去第二展厅"）→ 直接解析；
    ///   - 第二展厅分组：明确点名分组（"换到兽首组""看青瓷那组"）或"下一组/上一组" → 解析为 HallGroupDto；
    ///   - 模糊表达（"带我去有故事的地方"）→ 结合当前所在展厅、年代排序与意图词打分，
    ///     唯一确定则切换，多解/无解则给出澄清或候选展厅。
    /// 纯静态无场景依赖，便于离线自检。
    /// </summary>
    public static class HallCatalog
    {
        public const string DefaultHallId = "hall_treasure";
        public const string HallTreasureId = "hall_treasure";
        public const string HallThematicId = "hall_thematic";
        public const string GroupCeladonId = "group_celadon";
        public const string GroupZodiacId = "group_zodiac";
        public const string GroupCraftId = "group_craft";

        static List<HallDto> _active;

        static readonly Dictionary<string, string[]> HallAliases = new Dictionary<string, string[]>
        {
            { HallTreasureId, new[] { "镇馆之宝", "镇馆", "第一展厅", "一厅", "第一厅", "宝藏厅", "镇馆之宝厅" } },
            { HallThematicId, new[] { "第二展厅", "二厅", "第二厅", "主题轮展", "主题展厅", "轮展厅", "主题厅" } }
        };

        // 分组别名：按分组 id 查口语说法（名称分段由 TryResolveGroup 自动匹配，这里补充简称）
        static readonly Dictionary<string, string[]> GroupAliases = new Dictionary<string, string[]>
        {
            { GroupCeladonId, new[] { "青瓷组", "青瓷", "越窑", "越窑青瓷", "千峰翠色", "秘色", "青瓷那组" } },
            { GroupZodiacId, new[] { "兽首组", "兽首", "十二兽首", "圆明园", "海晏堂", "生肖", "兽首那组" } },
            { GroupCraftId, new[] { "匠作组", "匠人组", "匠人手作", "竹木陶", "竹刻组", "竹刻", "竹木陶那组" } }
        };

        static readonly string[] SwitchSignals = { "想看", "想去看", "想去", "带我去", "带我到", "带我去看", "我要看", "想看一点", "去有", "去找", "找个", "找点", "逛逛", "看看", "想了解", "走一走", "逛", "转到", "换到", "进入", "走进" };
        static readonly string[] SemanticHints = { "镇馆之宝", "镇馆", "宝藏", "重器", "拆解", "动画拆解", "语音", "结构", "青瓷", "越窑", "窑", "兽首", "十二兽首", "生肖", "圆明园", "海晏堂", "流失", "回归", "竹刻", "竹雕", "竹木陶", "匠人", "手作", "河姆渡", "木屐", "文物", "宝贝", "工艺", "手艺", "历史", "故事", "古代", "古时候", "古老", "更古老", "更早", "更晚", "老物件", "老东西", "第一展厅", "第二展厅", "主题轮展", "分组", "换组", "下一组", "上一组", "换一组" };
        static readonly string[] ListWords = { "有哪些展厅", "哪些展厅", "还有什么展厅", "有什么展厅", "换个展厅", "换一个展厅", "换一个厅", "换厅", "别的展厅", "其他展厅", "其他厅", "别的厅", "还有别的展厅", "展厅列表", "看看其他展厅", "逛逛其他展厅", "还有哪些厅", "有什么厅" };
        // 没有点名词汇、但明显在征求“看点什么 / 换一处逛逛”的模糊愿望；交给 Decide 给出简短澄清或候选展厅
        static readonly string[] BrowsingWords = { "随便逛逛", "随便看看", "看点别的", "换点别的", "换点新鲜", "换种口味", "不知道看什么", "不知道去哪", "哪里好看", "有什么好看", "有什么可看", "值得看", "推荐个地方", "推荐一个地方", "推荐去哪", "给点建议", "你推荐" };
        static readonly string[] OlderWords = { "更古老", "更早", "更久远", "更远古", "年代更早", "时间更早", "古老一点", "老一点", "更老", "再古老", "更原始", "原始一点" };
        static readonly string[] NewerWords = { "更晚", "更近代", "更现代", "更新一点", "晚一点", "再晚", "近代一点", "稍微晚", "新一点" };
        static readonly string[] SuperlativeWords = { "最古老", "最早", "远古", "史前", "最久远", "最原始" };

        // ------------------------------------------------------------------ 目录读写
        public static List<HallDto> ActiveHalls()
        {
            if (_active != null && _active.Count > 0) return _active;
            _active = Builtin().halls;
            return _active;
        }

        public static void SetActive(List<HallDto> halls)
        {
            if (halls != null && halls.Count > 0) _active = halls;
        }

        public static void ResetToBuiltin()
        {
            _active = null;
        }

        public static HallDto Find(List<HallDto> halls, string id)
        {
            if (halls == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < halls.Count; i++)
            {
                HallDto h = halls[i];
                if (h != null && h.id == id) return h;
            }
            return null;
        }

        /// <summary>按绑定的数字热点（1-9）查找展厅；没有绑定返回 null。</summary>
        public static HallDto FindBySceneNumber(List<HallDto> halls, int sceneNumber)
        {
            if (halls == null || sceneNumber <= 0) return null;
            for (int i = 0; i < halls.Count; i++)
            {
                HallDto h = halls[i];
                if (h != null && h.scene_number == sceneNumber) return h;
            }
            return null;
        }

        public static string ExhibitName(HallDto hall, string exhibitId)
        {
            if (hall == null || hall.exhibits == null || string.IsNullOrEmpty(exhibitId)) return null;
            for (int i = 0; i < hall.exhibits.Count; i++)
            {
                HallExhibitRef r = hall.exhibits[i];
                if (r != null && r.id == exhibitId && !string.IsNullOrEmpty(r.name)) return r.name;
            }
            return null;
        }

        public static Color ParseHex(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            string s = hex.Trim();
            if (s.StartsWith("#")) s = s.Substring(1);
            if (s.Length != 6) return fallback;
            int r, g, b;
            if (!int.TryParse(s.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out r)) return fallback;
            if (!int.TryParse(s.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out g)) return fallback;
            if (!int.TryParse(s.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out b)) return fallback;
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }

        // ------------------------------------------------------------------ 明确点名展厅
        static string StripSuffix(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            string[] suffix = { "展厅", "展馆", "展区", "厅", "馆" };
            for (int i = 0; i < suffix.Length; i++)
            {
                if (s.EndsWith(suffix[i]) && s.Length > suffix[i].Length) return s.Substring(0, s.Length - suffix[i].Length);
            }
            return s;
        }

        /// <summary>明确点名展厅（"去第一展厅""去第二展厅""带我去镇馆之宝"）。同时点名多个展厅时返回 false 交给模糊判断。</summary>
        public static bool TryResolveExplicit(string text, out HallDto hall)
        {
            hall = null;
            if (string.IsNullOrEmpty(text)) return false;
            string t = text.Trim();
            bool placeSuffix = t.Contains("厅") || t.Contains("展区") || t.Contains("展厅") || t.Contains("展馆") || t.Contains("馆");
            List<HallDto> halls = ActiveHalls();
            HallDto best = null;
            int bestLen = 0;
            var matchedIds = new HashSet<string>();
            for (int i = 0; i < halls.Count; i++)
            {
                HallDto h = halls[i];
                if (h == null) continue;
                int localBest = 0;
                if (!string.IsNullOrEmpty(h.name) && t.Contains(h.name)) localBest = h.name.Length;
                if (!string.IsNullOrEmpty(h.short_name) && h.short_name.Length >= 3 && t.Contains(h.short_name)) localBest = Mathf.Max(localBest, h.short_name.Length);
                // 名字按 · / 空格切段，也允许去掉“厅”后缀的短名
                if (!string.IsNullOrEmpty(h.name))
                {
                    string[] parts = h.name.Split(new[] { '·', '・', ' ', '-', '—' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int p = 0; p < parts.Length; p++)
                    {
                        string seg = StripSuffix(parts[p].Trim());
                        if (seg.Length >= 2 && t.Contains(seg) && placeSuffix)
                            localBest = Mathf.Max(localBest, seg.Length);
                    }
                }
                string[] aliases;
                if (HallAliases.TryGetValue(h.id ?? string.Empty, out aliases))
                {
                    for (int a = 0; a < aliases.Length; a++)
                    {
                        if (!string.IsNullOrEmpty(aliases[a]) && aliases[a].Length >= 2 && t.Contains(aliases[a]))
                            localBest = Mathf.Max(localBest, aliases[a].Length);
                    }
                }
                if (localBest > 0)
                {
                    matchedIds.Add(h.id ?? string.Empty);
                    if (localBest > bestLen)
                    {
                        bestLen = localBest;
                        best = h;
                    }
                }
            }
            if (best == null || matchedIds.Count > 1) return false;
            hall = best;
            return true;
        }

        // ------------------------------------------------------------------ 第二展厅分组解析
        // 分组切换动词：只含“组/分组”词或“下一组”时无需动词；只含分组别名（青瓷/兽首/匠人…）时必须同时出现这些动词，
        // 避免把“这个兽首是什么年代”这类普通问答误判成换组。
        static readonly string[] GroupSwitchSignals = { "去", "到", "换", "切", "看", "进入", "走进", "逛", "带我", "来", "转到", "调到", "显示" };

        /// <summary>是否像在说“某一组 / 换组 / 下一组”的表达（需带切换动词或明确的组词，避免误伤普通问答）。</summary>
        public static bool LooksLikeGroupIntent(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string t = text.Trim();
            if (t.Contains("下一组") || t.Contains("上一组") || t.Contains("前一组") || t.Contains("换一组") || t.Contains("换组") ||
                t.Contains("换个组") || t.Contains("切换分组") || t.Contains("下一批") || t.Contains("换一批") || t.Contains("下一个组")) return true;
            if (ParseGroupOrdinal(t) >= 1) return true;
            if (!ContainsAny(t, GroupSwitchSignals)) return false;
            if (t.Contains("一组") || t.Contains("这批") || t.Contains("这一批")) return true;
            foreach (KeyValuePair<string, string[]> kv in GroupAliases)
            {
                string[] aliases = kv.Value;
                for (int a = 0; a < aliases.Length; a++)
                {
                    if (!string.IsNullOrEmpty(aliases[a]) && aliases[a].Length >= 2 && t.Contains(aliases[a])) return true;
                }
            }
            List<HallDto> halls = ActiveHalls();
            for (int i = 0; i < halls.Count; i++)
            {
                HallDto h = halls[i];
                if (h == null || !h.HasGroups()) continue;
                for (int g = 0; g < h.groups.Count; g++)
                {
                    HallGroupDto grp = h.groups[g];
                    if (grp != null && IsGroupMentioned(t, grp)) return true;
                }
            }
            return false;
        }

        /// <summary>文本是否点到某分组（全名或 · 分段名）。</summary>
        static bool IsGroupMentioned(string t, HallGroupDto g)
        {
            if (g == null || string.IsNullOrEmpty(t)) return false;
            if (!string.IsNullOrEmpty(g.name) && g.name.Length >= 2 && t.Contains(g.name)) return true;
            if (!string.IsNullOrEmpty(g.name))
            {
                string[] parts = g.name.Split(new[] { '·', '・', ' ', '-', '—' }, StringSplitOptions.RemoveEmptyEntries);
                for (int p = 0; p < parts.Length; p++)
                {
                    string seg = StripSuffix(parts[p].Trim());
                    if (seg.Length >= 2 && t.Contains(seg)) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 把“换到兽首组 / 看青瓷那组 / 下一组 / 第二组”解析成一次分组切换意图：
        /// 返回 true 时 hall 为目标展厅，group 为目标分组（按顺序切换 action=next/prev 时 group 为 null），action 为 next/prev 或 null。
        /// </summary>
        public static bool TryResolveGroupIntent(string text, List<HallDto> halls, HallDto current, out HallDto hall, out HallGroupDto group, out string action)
        {
            hall = null; group = null; action = null;
            if (!LooksLikeGroupIntent(text)) return false;
            string t = text.Trim();

            bool prev = t.Contains("上一组") || t.Contains("前一组") || t.Contains("上一批");
            bool next = !prev && (t.Contains("下一组") || t.Contains("下一个组") || t.Contains("下一批") || t.Contains("换个组") ||
                                  t.Contains("换一组") || t.Contains("换一批") || t.Contains("换组") || t.Contains("切换分组"));
            if (next || prev)
            {
                HallDto target = (current != null && current.HasGroups()) ? current : FirstGroupHall(halls);
                if (target == null) return false;
                hall = target;
                action = prev ? "prev" : "next";
                return true;
            }

            // 先在当前展厅内解析，再遍历其他分组厅（去青瓷组 → 跨厅带组进入）
            if (current != null && current.HasGroups() && TryResolveGroup(t, current, out group))
            {
                hall = current;
                return true;
            }
            if (halls != null)
            {
                for (int i = 0; i < halls.Count; i++)
                {
                    HallDto h = halls[i];
                    if (h == null || !h.HasGroups() || (current != null && h.id == current.id)) continue;
                    if (TryResolveGroup(t, h, out group))
                    {
                        hall = h;
                        return true;
                    }
                }
            }
            group = null;
            hall = null;
            return false;
        }

        static HallDto FirstGroupHall(List<HallDto> halls)
        {
            if (halls == null) return null;
            for (int i = 0; i < halls.Count; i++)
            {
                if (halls[i] != null && halls[i].HasGroups()) return halls[i];
            }
            return null;
        }

        /// <summary>把口语解析为某展厅分组：点名（"兽首组""海晏堂""千峰翠色"）或顺序（"第一组/第二组"）；多解/无解返回 false。</summary>
        public static bool TryResolveGroup(string text, HallDto hall, out HallGroupDto group)
        {
            group = null;
            if (hall == null || !hall.HasGroups() || string.IsNullOrEmpty(text)) return false;
            string t = text.Trim();

            // 顺序："第一组 / 第二组 / 第三组 / 第2组"
            int ordinal = ParseGroupOrdinal(t);
            if (ordinal >= 1 && ordinal <= hall.groups.Count)
            {
                group = hall.groups[ordinal - 1];
                return group != null;
            }

            HallGroupDto best = null;
            int bestLen = 0;
            int matched = 0;
            for (int i = 0; i < hall.groups.Count; i++)
            {
                HallGroupDto g = hall.groups[i];
                if (g == null) continue;
                int localBest = 0;
                if (!string.IsNullOrEmpty(g.name) && t.Contains(g.name)) localBest = g.name.Length;
                if (!string.IsNullOrEmpty(g.name))
                {
                    string[] parts = g.name.Split(new[] { '·', '・', ' ', '-', '—' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int p = 0; p < parts.Length; p++)
                    {
                        string seg = StripSuffix(parts[p].Trim());
                        if (seg.Length >= 2 && t.Contains(seg)) localBest = Mathf.Max(localBest, seg.Length);
                    }
                }
                string[] aliases;
                if (GroupAliases.TryGetValue(g.id ?? string.Empty, out aliases))
                {
                    for (int a = 0; a < aliases.Length; a++)
                    {
                        string alias = aliases[a];
                        if (!string.IsNullOrEmpty(alias) && alias.Length >= 2 && t.Contains(alias))
                            localBest = Mathf.Max(localBest, alias.Length);
                    }
                }
                if (localBest > 0)
                {
                    matched++;
                    if (localBest > bestLen) { bestLen = localBest; best = g; }
                }
            }
            if (best != null && matched == 1)
            {
                group = best;
                return true;
            }
            return false;
        }

        static int ParseGroupOrdinal(string t)
        {
            if (string.IsNullOrEmpty(t)) return -1;
            int idx = t.IndexOf("第");
            if (idx < 0 || idx + 2 >= t.Length + 1) return -1;
            string rest = t.Substring(idx + 1);
            if (rest.Length < 2) return -1;
            int n = ChineseDigit(rest[0]);
            if (n < 1) return -1;
            // “第X组 / 第X个 / 第X批 / 第X套”
            if (rest.Length >= 2 && (rest[1] == '组' || rest[1] == '个' || rest[1] == '批' || rest[1] == '套' || (rest[1] == '个' && rest.Length >= 3))) return n;
            return -1;
        }

        /// <summary>分组的语义匹配分（离线 hall_intent 时用于判断是否其实想换组）。</summary>
        public static float ScoreGroup(HallGroupDto group, string text)
        {
            if (group == null || string.IsNullOrEmpty(text)) return 0f;
            string t = text.Trim();
            float score = 0f;
            if (!string.IsNullOrEmpty(group.name) && t.Contains(group.name)) score += 6f;
            if (group.intents != null)
            {
                for (int i = 0; i < group.intents.Count; i++)
                {
                    HallIntentDto intent = group.intents[i];
                    if (intent == null || intent.words == null) continue;
                    for (int w = 0; w < intent.words.Length; w++)
                    {
                        string word = intent.words[w];
                        if (string.IsNullOrEmpty(word) || word.Length < 2) continue;
                        if (t.Contains(word)) score += intent.weight > 0f ? intent.weight : 1f;
                    }
                }
            }
            string[] aliases;
            if (GroupAliases.TryGetValue(group.id ?? string.Empty, out aliases))
            {
                for (int a = 0; a < aliases.Length; a++)
                {
                    if (!string.IsNullOrEmpty(aliases[a]) && aliases[a].Length >= 2 && t.Contains(aliases[a])) score += 1f;
                }
            }
            return score;
        }

        // ------------------------------------------------------------------ 模糊表达识别
        static bool ContainsAny(string text, string[] words)
        {
            if (string.IsNullOrEmpty(text) || words == null) return false;
            for (int i = 0; i < words.Length; i++)
            {
                if (!string.IsNullOrEmpty(words[i]) && text.Contains(words[i])) return true;
            }
            return false;
        }

        /// <summary>是否像“想去某个展厅”的模糊表达（不依赖关键词硬匹配，只是决定是否交给展厅语义判断）。</summary>
        public static bool LooksLikeHallIntent(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string t = text.Trim();
            if (t.Contains("展厅") || t.Contains("展馆")) return true;
            if (t.Contains("下一个厅") || t.Contains("上一个厅") || t.Contains("换个厅") || t.Contains("换一个厅") ||
                t.Contains("其他厅") || t.Contains("别的厅") || t.Contains("还有别的厅") || t.Contains("还有哪些厅")) return true;
            if (ContainsAny(t, BrowsingWords)) return true;
            bool signal = ContainsAny(t, SwitchSignals);
            bool hint = ContainsAny(t, SemanticHints);
            if (signal && hint) return true;
            if (t.Contains("地方") && hint) return true;
            return false;
        }

        // ------------------------------------------------------------------ 多轮澄清后的候选选择
        static int ChineseDigit(char c)
        {
            if (c >= '1' && c <= '9') return c - '0';
            switch (c)
            {
                case '一': return 1;
                case '二': case '两': return 2;
                case '三': return 3;
                case '四': return 4;
                case '五': return 5;
                case '六': return 6;
                case '七': return 7;
                case '八': return 8;
                case '九': return 9;
                default: return -1;
            }
        }

        static string NormalizeChoice(string text)
        {
            string t = (text ?? string.Empty).Trim();
            char[] trimEnd = { ' ', '　', '吧', '呀', '呢', '啊', '哦', '。', '！', '!', '？', '?', '，', ',', '.', '~', '～' };
            t = t.TrimEnd(trimEnd).Trim();
            return t;
        }

        static string StripChoicePrefix(string t)
        {
            string[] prefixes = { "那就去", "那就选", "带我过去", "带我去", "切换到", "切换到", "换到", "就去", "就选", "就要", "我选", "我要", "选", "要", "去", "看", "就", "那" };
            bool changed = true;
            while (changed && t.Length > 0)
            {
                changed = false;
                for (int i = 0; i < prefixes.Length; i++)
                {
                    if (t.StartsWith(prefixes[i]) && t.Length > prefixes[i].Length)
                    {
                        t = t.Substring(prefixes[i].Length).Trim();
                        changed = true;
                        break;
                    }
                }
            }
            return t;
        }

        static int ParseOrdinalChoice(string t)
        {
            if (string.IsNullOrEmpty(t)) return -1;
            string s = StripChoicePrefix(t);
            if (string.IsNullOrEmpty(s)) return -1;
            // “第二个 / 第二 / 第2个厅”：以“第”开头，后面只能跟量词或展厅后缀
            if (s.StartsWith("第") && s.Length >= 2)
            {
                int n = ChineseDigit(s[1]);
                string rest = s.Length > 2 ? s.Substring(2) : string.Empty;
                bool okRest = rest.Length == 0 || rest == "个" || rest == "号" || rest == "间" || rest == "厅" || rest == "座" ||
                              rest == "个厅" || rest == "展厅" || rest == "个展厅";
                if (n >= 1 && okRest) return n;
            }
            // “2 / 二 / 2号 / 二间”：只认短回复
            if (s.Length == 1)
            {
                int n = ChineseDigit(s[0]);
                if (n >= 1) return n;
            }
            if (s.Length == 2)
            {
                int n = ChineseDigit(s[0]);
                if (n >= 1 && (s[1] == '号' || s[1] == '个' || s[1] == '间' || s[1] == '厅' || s[1] == '座'))
                    return n;
            }
            return -1;
        }

        static bool LooksLikeQuestion(string s)
        {
            return s.Contains("什么") || s.Contains("怎么") || s.Contains("为什么") || s.Contains("为何") ||
                   s.Contains("哪") || s.Contains("多少") || s.Contains("吗") || s.Contains("介绍") || s.Contains("讲讲");
        }

        /// <summary>
        /// 把用户对上一轮候选展厅的简短回复（“第二个”“就第一展厅吧”“兽首”）解析为候选之一。
        /// 仅在候选集合内解析，避免把普通问答误当成换厅。
        /// </summary>
        public static bool TryResolveCandidateChoice(string text, List<HallDto> candidates, out HallDto hall)
        {
            hall = null;
            if (candidates == null || candidates.Count == 0) return false;
            string t = NormalizeChoice(text);
            if (t.Length == 0) return false;

            int ordinal = ParseOrdinalChoice(t);
            if (ordinal >= 1 && ordinal <= candidates.Count)
            {
                hall = candidates[ordinal - 1];
                return hall != null;
            }

            string probe = StripChoicePrefix(t);
            if (probe.Length < 2 || LooksLikeQuestion(probe)) return false;
            HallDto found = null;
            int foundCount = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                HallDto h = candidates[i];
                if (h == null) continue;
                int bestLen = 0;
                if (!string.IsNullOrEmpty(h.name))
                {
                    string strippedName = StripSuffix(h.name);
                    if (probe == h.name || probe == strippedName) bestLen = Mathf.Max(bestLen, strippedName.Length);
                    string[] parts = h.name.Split(new[] { '·', '・', ' ', '-', '—' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int p = 0; p < parts.Length; p++)
                    {
                        string seg = StripSuffix(parts[p].Trim());
                        if (seg.Length >= 2 && (probe == seg || (probe.Length <= seg.Length + 2 && probe.Contains(seg))))
                            bestLen = Mathf.Max(bestLen, seg.Length);
                    }
                }
                string[] aliases;
                if (HallAliases.TryGetValue(h.id ?? string.Empty, out aliases))
                {
                    for (int a = 0; a < aliases.Length; a++)
                    {
                        string alias = aliases[a];
                        if (!string.IsNullOrEmpty(alias) && alias.Length >= 2 &&
                            (probe == alias || (probe.Length <= alias.Length + 2 && probe.Contains(alias))))
                            bestLen = Mathf.Max(bestLen, alias.Length);
                    }
                }
                if (bestLen > 0)
                {
                    found = h;
                    foundCount++;
                }
            }
            if (foundCount == 1 && found != null)
            {
                hall = found;
                return true;
            }
            return false;
        }

        public static void DetectEraDirection(string text, out bool older, out bool newer, out bool superlative)
        {
            older = ContainsAny(text, OlderWords);
            newer = ContainsAny(text, NewerWords);
            superlative = ContainsAny(text, SuperlativeWords);
        }

        // ------------------------------------------------------------------ 语义打分
        public static float ScoreHall(HallDto hall, string text)
        {
            if (hall == null || string.IsNullOrEmpty(text)) return 0f;
            string t = text.Trim();
            float score = 0f;
            if (!string.IsNullOrEmpty(hall.name) && t.Contains(hall.name)) score += 6f;
            if (!string.IsNullOrEmpty(hall.short_name) && hall.short_name.Length >= 3 && t.Contains(hall.short_name)) score += 6f;
            if (hall.intents != null)
            {
                for (int i = 0; i < hall.intents.Count; i++)
                {
                    HallIntentDto intent = hall.intents[i];
                    if (intent == null || intent.words == null) continue;
                    for (int w = 0; w < intent.words.Length; w++)
                    {
                        string word = intent.words[w];
                        // 单字词（如“马/牛”）容易误伤口语（“马上”），只认两字及以上的词
                        if (string.IsNullOrEmpty(word) || word.Length < 2) continue;
                        if (t.Contains(word)) score += intent.weight > 0f ? intent.weight : 1f;
                    }
                }
            }
            string[] aliases;
            if (HallAliases.TryGetValue(hall.id ?? string.Empty, out aliases))
            {
                for (int a = 0; a < aliases.Length; a++)
                {
                    if (!string.IsNullOrEmpty(aliases[a]) && aliases[a].Length >= 2 && t.Contains(aliases[a])) score += 1f;
                }
            }
            // 分组意图词也计入所属展厅（“兽首”指向第二展厅）
            if (hall.groups != null)
            {
                for (int g = 0; g < hall.groups.Count; g++)
                {
                    float gs = ScoreGroup(hall.groups[g], t);
                    if (gs > 0f) score += Mathf.Min(gs, 3f);
                }
            }
            return score;
        }

        // ------------------------------------------------------------------ 决策
        /// <summary>结合当前所在展厅做语义决策：唯一确定→切换；多解/无解/已在目标厅→澄清或推荐候选。</summary>
        public static HallDecision Decide(string text, List<HallDto> halls, HallDto current, int currentIndex)
        {
            var d = new HallDecision();
            if (halls == null || halls.Count == 0) { d.Kind = "none"; return d; }
            string t = (text ?? string.Empty).Trim();
            if (t.Length == 0) { d.Kind = "clarify"; d.Reason = "no_match"; d.Candidates.AddRange(halls); return d; }

            // 1) 下一个 / 上一个
            if (t.Contains("下一个") || t.Contains("下一间") || t.Contains("下一厅"))
            {
                int idx = currentIndex >= 0 ? (currentIndex + 1) % halls.Count : 0;
                d.Kind = "switch"; d.Target = halls[idx]; d.Reason = "neighbor";
                if (current != null && current.id == d.Target.id) { d.Kind = "clarify"; d.Reason = "ambiguous"; d.Candidates.AddRange(halls); }
                return d;
            }
            if (t.Contains("上一个") || t.Contains("上一间") || t.Contains("上一厅"))
            {
                int idx = currentIndex >= 0 ? (currentIndex - 1 + halls.Count) % halls.Count : 0;
                d.Kind = "switch"; d.Target = halls[idx]; d.Reason = "neighbor";
                if (current != null && current.id == d.Target.id) { d.Kind = "clarify"; d.Reason = "ambiguous"; d.Candidates.AddRange(halls); }
                return d;
            }

            // 2) “有哪些展厅 / 换个展厅 / 其他展厅” → 列出候选
            bool directList = ContainsAny(t, ListWords);
            bool listAsk = directList && !ContainsAny(t, OlderWords) && !ContainsAny(t, NewerWords) && !ContainsAny(t, SuperlativeWords) && !t.Contains("下一个") && !t.Contains("上一个");
            if (listAsk)
            {
                d.Kind = "list"; d.Reason = "list";
                for (int i = 0; i < halls.Count; i++) d.Candidates.Add(halls[i]);
                return d;
            }

            // 3) 年代方向（“更古老的东西 / 最古老的 / 稍晚一点”）——必须结合当前所在展厅
            bool older, newer, superlative;
            DetectEraDirection(t, out older, out newer, out superlative);
            if (older || newer || superlative)
            {
                HallDto oldest = null, latest = null;
                for (int i = 0; i < halls.Count; i++)
                {
                    HallDto h = halls[i];
                    if (oldest == null || h.era_rank < oldest.era_rank) oldest = h;
                    if (latest == null || h.era_rank > latest.era_rank) latest = h;
                }
                if (older && !newer)
                {
                    if (current == null)
                    {
                        d.Kind = "switch"; d.Target = oldest; d.Reason = "era_older"; return d;
                    }
                    if (superlative)
                    {
                        if (oldest.id == current.id)
                        {
                            d.Kind = "current"; d.Reason = "already_oldest"; d.Candidates.AddRange(LaterThan(halls, current, 2)); return d;
                        }
                        d.Kind = "switch"; d.Target = oldest; d.Reason = "era_older"; return d;
                    }
                    // “更古老”＝比当前展厅更早的、离当前最近的一个；当前已是最古老则推荐稍晚的
                    var olderList = OlderThan(halls, current);
                    if (olderList.Count == 0)
                    {
                        d.Kind = "current"; d.Reason = "already_oldest"; d.Candidates.AddRange(LaterThan(halls, current, 2)); return d;
                    }
                    d.Kind = "switch"; d.Target = olderList[0]; d.Reason = "era_older"; return d;
                }
                if (newer && !older)
                {
                    if (current == null)
                    {
                        d.Kind = "switch"; d.Target = latest; d.Reason = "era_newer"; return d;
                    }
                    var laterList = LaterThan(halls, current, 99);
                    if (laterList.Count == 0)
                    {
                        d.Kind = "current"; d.Reason = "already_latest"; d.Candidates.AddRange(OlderThan(halls, current)); return d;
                    }
                    d.Kind = "switch"; d.Target = laterList[0]; d.Reason = "era_newer"; return d;
                }
                if (superlative && !older && !newer)
                {
                    if (current != null && current.id == oldest.id)
                    {
                        d.Kind = "current"; d.Reason = "already_oldest"; d.Candidates.AddRange(LaterThan(halls, current, 2)); return d;
                    }
                    d.Kind = "switch"; d.Target = oldest; d.Reason = "era_older"; return d;
                }
            }

            // 4) 意图词打分（语义，不是只认关键词：多解时澄清、结合当前展厅）
            var scored = new List<KeyValuePair<HallDto, float>>();
            for (int i = 0; i < halls.Count; i++)
            {
                float s = ScoreHall(halls[i], t);
                if (s > 0f) scored.Add(new KeyValuePair<HallDto, float>(halls[i], s));
            }
            scored.Sort((a, b) =>
            {
                int c = b.Value.CompareTo(a.Value);
                if (c != 0) return c;
                return string.CompareOrdinal(a.Key.id ?? string.Empty, b.Key.id ?? string.Empty);
            });

            if (scored.Count == 0 || scored[0].Value < 2f)
            {
                d.Kind = "clarify"; d.Reason = "no_match";
                for (int i = 0; i < halls.Count && i < 3; i++) d.Candidates.Add(halls[i]);
                return d;
            }

            HallDto best = scored[0].Key;
            float bestScore = scored[0].Value;

            if (current != null && best.id == current.id)
            {
                d.Kind = "current"; d.Reason = "already_in_target";
                // 推荐其他有把握的候选，其次按顺序补足
                for (int i = 1; i < scored.Count && d.Candidates.Count < 2; i++) d.Candidates.Add(scored[i].Key);
                for (int i = 0; i < halls.Count && d.Candidates.Count < 2; i++)
                {
                    if (halls[i].id != current.id && !d.Candidates.Contains(halls[i])) d.Candidates.Add(halls[i]);
                }
                return d;
            }

            float second = scored.Count > 1 ? scored[1].Value : 0f;
            if (second > 0f && bestScore - second < 1.5f)
            {
                d.Kind = "clarify"; d.Reason = "ambiguous";
                for (int i = 0; i < scored.Count && i < 3; i++) d.Candidates.Add(scored[i].Key);
                return d;
            }

            d.Kind = "switch"; d.Target = best; d.Reason = "semantic";
            return d;
        }

        static List<HallDto> OlderThan(List<HallDto> halls, HallDto current)
        {
            var list = new List<HallDto>();
            for (int i = 0; i < halls.Count; i++)
            {
                if (halls[i].era_rank < current.era_rank) list.Add(halls[i]);
            }
            // 离当前年代最近的排前面（“更古老”= 往前一步；最古老由 superlative 处理）
            list.Sort((a, b) => b.era_rank.CompareTo(a.era_rank));
            return list;
        }

        static List<HallDto> LaterThan(List<HallDto> halls, HallDto current, int max)
        {
            var list = new List<HallDto>();
            for (int i = 0; i < halls.Count; i++)
            {
                if (halls[i].era_rank > current.era_rank) list.Add(halls[i]);
            }
            list.Sort((a, b) => a.era_rank.CompareTo(b.era_rank));
            if (list.Count > max) list.RemoveRange(max, list.Count - max);
            return list;
        }

        // ------------------------------------------------------------------ 回复文案
        static string HallTag(HallDto h)
        {
            return "「" + h.name + "」";
        }

        static string CandidateLine(List<HallDto> halls, int max)
        {
            var sb = new StringBuilder();
            int n = Mathf.Min(max, halls.Count);
            string[] marks = { "①", "②", "③", "④", "⑤" };
            for (int i = 0; i < n; i++)
            {
                HallDto h = halls[i];
                if (h == null) continue;
                if (sb.Length > 0) sb.Append("；");
                sb.Append(marks[Mathf.Min(i, marks.Length - 1)]).Append(HallTag(h));
                if (!string.IsNullOrEmpty(h.theme)) sb.Append(h.theme);
            }
            return sb.ToString();
        }

        public static string BuildReply(HallDecision d, HallDto current, List<HallDto> halls)
        {
            if (d == null) return "本馆暂未配置展厅。";
            int total = halls != null ? halls.Count : 0;
            string firstHall = halls != null && halls.Count > 0 ? halls[0].name : "第一展厅";
            string secondHall = halls != null && halls.Count > 1 ? halls[1].name : "第二展厅";
            switch (d.Kind)
            {
                case "switch":
                {
                    HallDto h = d.Target;
                    if (h == null) return "没有找到对应的展厅。";
                    string lead = "好的，带您去";
                    if (d.Reason == "era_older") lead = "好的，为您切换到年代更早的";
                    else if (d.Reason == "era_newer") lead = "好的，为您切换到年代更晚一些的";
                    else if (d.Reason == "neighbor") lead = "好的，去隔壁的";
                    string extra = "";
                    if (h.HasGroups())
                    {
                        HallGroupDto g = h.DefaultGroup();
                        if (g != null) extra = "（当前展出「" + g.name + "」组，说“下一组”可切换场景）";
                    }
                    return lead + HallTag(h) + "：" + (string.IsNullOrEmpty(h.intro) ? h.theme : h.intro) + extra;
                }
                case "current":
                {
                    if (d.Reason == "already_oldest")
                    {
                        string reply = "您正在" + HallTag(current) + "，这已是本馆年代最早的展厅（" + (current.era ?? "年代最早") + "）。";
                        if (d.Candidates.Count > 0) reply += "想看稍晚一些的，可以去" + CandidateLine(d.Candidates, 2) + "。";
                        else reply += "可以看看本馆其他展厅：" + CandidateLine(halls, 3) + "。";
                        return reply;
                    }
                    if (d.Reason == "already_latest")
                    {
                        string reply = "您正在" + HallTag(current) + "，这已是本馆年代最晚的展厅（" + (current.era ?? "年代最晚") + "）。";
                        if (d.Candidates.Count > 0) reply += "想看更古老一些的，可以去" + CandidateLine(d.Candidates, 2) + "。";
                        return reply;
                    }
                    string cur = "您正在" + HallTag(current) + "：" + (string.IsNullOrEmpty(current.storyline) ? current.theme : current.storyline);
                    if (current.HasGroups())
                    {
                        var names = new List<string>();
                        for (int i = 0; i < current.groups.Count; i++) names.Add("「" + current.groups[i].name + "」");
                        cur += " 本厅有 " + current.groups.Count + " 组轮展：" + string.Join("、", names.ToArray()) + "，说“下一组”或“换到兽首组”可同步更换展品与场景。";
                    }
                    if (d.Candidates.Count > 0) cur += " 如果想换一个展厅，可以看看" + CandidateLine(d.Candidates, 2) + "。";
                    return cur;
                }
                case "clarify":
                {
                    if (d.Reason == "ambiguous" && d.Candidates.Count > 1)
                    {
                        return "您想看的是哪一类呢？本馆有这些展厅可选：" + CandidateLine(d.Candidates, 3) + "。说“去" + d.Candidates[0].name + "”我就带您过去。";
                    }
                    return "我还不确定您想看哪一类展厅。本馆共 " + total + " 个展厅：" + CandidateLine(halls, 3) +
                           "。您可以说“去" + firstHall + "”，或说“去" + secondHall + "”“下一组”“换到兽首组”。";
                }
                case "list":
                {
                    string reply = "本馆共 " + total + " 个展厅：" + CandidateLine(halls, 5) + "。您想去哪一个？说“去" + firstHall + "”或“去" + secondHall + "”都可以。";
                    for (int i = 0; i < halls.Count; i++)
                    {
                        HallDto h = halls[i];
                        if (h == null || !h.HasGroups()) continue;
                        var names = new List<string>();
                        for (int g = 0; g < h.groups.Count; g++) names.Add("「" + h.groups[g].name + "」");
                        reply += h.ShortName() + "有 " + h.groups.Count + " 组主题轮展：" + string.Join("、", names.ToArray()) + "，可随时说“下一组”切换。";
                    }
                    return reply;
                }
                default:
                    return "本馆暂未配置展厅。";
            }
        }

        // ------------------------------------------------------------------ 内置回退目录（与 exhibition_halls.json 同步）
        static HallIntentDto Intent(string label, float weight, params string[] words)
        {
            return new HallIntentDto { label = label, weight = weight, words = words };
        }

        static HallDto MakeHall(string id, string name, string shortName, string theme, string era, int rank, string color, string ambient, string fog, string floor,
            string storyline, string intro, string[] highlights, string[] exhibitIds,
            float ex, float ey, float ez, float eyaw, float minx, float maxx, float minz, float maxz,
            int sceneNumber, string sceneName, bool supportsDisassembly, bool supportsVoice,
            HallGroupDto[] groups, string defaultGroup, params HallIntentDto[] intents)
        {
            return new HallDto
            {
                id = id,
                name = name,
                short_name = shortName,
                theme = theme,
                era = era,
                era_rank = rank,
                color = color,
                ambient = ambient,
                fog = fog,
                floor_color = floor,
                storyline = storyline,
                intro = intro,
                highlights = highlights,
                exhibit_ids = exhibitIds,
                exhibit_count = exhibitIds != null ? exhibitIds.Length : 0,
                entry = new HallEntryDto { x = ex, y = ey, z = ez, yaw = eyaw },
                bounds = new HallBoundsDto { min_x = minx, max_x = maxx, min_z = minz, max_z = maxz },
                intents = new List<HallIntentDto>(intents ?? new HallIntentDto[0]),
                scene_number = sceneNumber,
                scene_name = sceneName,
                supports_disassembly = supportsDisassembly,
                supports_voice = supportsVoice,
                groups = groups != null ? new List<HallGroupDto>(groups) : new List<HallGroupDto>(),
                group_count = groups != null ? groups.Length : 0,
                default_group = defaultGroup,
                active_group = defaultGroup
            };
        }

        static HallGroupDto MakeGroup(string id, string name, string theme, string era, string sceneStyle, string color, string ambient, string fog, string floor,
            string storyline, string intro, string[] highlights, string[] exhibitIds, params HallIntentDto[] intents)
        {
            return new HallGroupDto
            {
                id = id,
                name = name,
                theme = theme,
                era = era,
                scene_style = sceneStyle,
                color = color,
                ambient = ambient,
                fog = fog,
                floor_color = floor,
                storyline = storyline,
                intro = intro,
                highlights = highlights,
                exhibit_ids = exhibitIds,
                exhibit_count = exhibitIds != null ? exhibitIds.Length : 0,
                intents = new List<HallIntentDto>(intents ?? new HallIntentDto[0])
            };
        }

        /// <summary>后端不可用时的内置展厅目录（与 backend/content/exhibition_halls.json 内容一致）。</summary>
        public static HallCatalogResponse Builtin()
        {
            HallGroupDto[] groups =
            {
                MakeGroup(GroupCeladonId, "千峰翠色 · 越窑青瓷", "越窑青瓷 · 从西晋堆塑到五代秘色", "西晋 — 五代", "celadon",
                    "#3FA39A", "#D6F5EE", "#14302E", "#1E3D3A",
                    "西晋堆塑罐、唐代荷叶盏托与海棠杯、五代双鹤纹壶与秘色瓷碗：一抹青釉从西晋走到五代，看越窑如何把千峰翠色烧进茶盏与生活。",
                    "青瓷组：5 件越窑青瓷，看釉色与器形从西晋到五代的演变。",
                    new[] { "celadon_mise_bowl", "celadon_crane_ewer" },
                    new[] { "celadon_stack_jar", "celadon_lotus_cup_saucer", "celadon_begonia_cup", "celadon_mise_bowl", "celadon_crane_ewer" },
                    Intent("青瓷 · 越窑 · 釉色", 3f, "青瓷", "越窑", "秘色", "秘色瓷", "釉", "釉色", "青釉", "瓷", "瓷器", "陶瓷", "窑", "窑火", "茶盏", "盏托", "执壶", "千峰翠色", "青瓷组"),
                    Intent("西晋 · 唐 · 五代", 1f, "西晋", "晋代", "唐代", "晚唐", "五代", "堆塑罐", "海棠杯", "双鹤")),

                MakeGroup(GroupZodiacId, "海晏堂 · 圆明园兽首", "圆明园兽首 · 十二时辰与流失回归", "清 · 乾隆（主题）", "palace",
                    "#C2453A", "#FFD9CB", "#31181A", "#4A2320",
                    "鼠、牛、虎、兔、马五尊兽首对应子、丑、寅、卯、午五个时辰，原是圆明园海晏堂水力钟的报时兽首。从海晏堂盛景，到近代流失海外与陆续回归，讲一段百年国宝回家路（教学示意，其中部分为推测复原，非文物实测）。",
                    "兽首组：5 尊圆明园兽首（教学示意），讲十二时辰与流失回归。",
                    new[] { "zodiac_horse", "zodiac_rat" },
                    new[] { "zodiac_rat", "zodiac_ox", "zodiac_tiger", "zodiac_rabbit", "zodiac_horse" },
                    Intent("十二兽首 · 生肖 · 圆明园", 3f, "兽首", "十二兽首", "生肖", "十二生肖", "圆明园", "海晏堂", "水力钟", "十二时辰", "鼠首", "牛首", "虎首", "兔首", "马首", "兽首组"),
                    Intent("流失与回归", 2f, "流失", "回归", "海外", "百年", "国宝", "劫掠", "近代")),

                MakeGroup(GroupCraftId, "匠人手作 · 竹木陶", "竹木陶 · 从河姆渡到明清的匠人手艺", "新石器时代 — 清", "craft",
                    "#7FA25A", "#F0E8CE", "#232418", "#3A3524",
                    "七千年前河姆渡先民的木屐与鹰形陶豆，到明代圆雕五子戏弥勒、崇祯盘松杯、同治光绪「蕺山鸟扇」竹笔筒：木、陶、竹三种材质，看宁波匠人手上的功夫。",
                    "匠作组：河姆渡木屐、鹰形陶豆与三件明清竹刻，看竹木陶三种手上功夫。",
                    new[] { "bamboo_maitreya", "wood_clog" },
                    new[] { "wood_clog", "pottery_eagle_dou", "bamboo_maitreya", "bamboo_pine_cup", "bamboo_brushpot" },
                    Intent("竹刻 · 竹木陶 · 匠人", 3f, "竹刻", "竹雕", "竹根", "竹器", "竹笔筒", "竹", "笔筒", "圆雕", "浅刻", "木屐", "陶豆", "河姆渡", "匠人", "手作", "手艺", "文房", "弥勒", "盘松", "匠作组"),
                    Intent("明清", 1f, "明代", "崇祯", "雍正", "乾隆", "同治", "光绪", "明清", "史前", "先民"))
            };

            var resp = new HallCatalogResponse
            {
                schema_version = 2,
                version = 2,
                updated_at = "2026-12-29",
                default_hall = DefaultHallId,
                halls = new List<HallDto>
                {
                    MakeHall(HallTreasureId, "第一展厅 · 镇馆之宝", "第一展厅", "镇馆之宝 · 语音导览与动画拆解", "西晋 — 清末民初", 1,
                        "#D9A14A", "#FFE9C8", "#2A2118", "#4A3B28",
                        "五件镇馆之宝同厅相望：西晋越窑鸡头壶、南宋银殿与银塔、清末万工轿、清代卧鹿衔芝杯。每件都配有语音导览，并可一键进入动画拆解，把器物的结构、部件与工艺层层展开。",
                        "第一展厅陈列 5 件镇馆之宝，件件可听语音导览、可看动画拆解。",
                        new[] { "silver_palace", "sedan_chair", "silver_pagoda" },
                        new[] { "celadon_chicken_ewer", "silver_pagoda", "sedan_chair", "silver_palace", "bamboo_deer_cup" },
                        8.0f, -0.64f, -49.0f, -27.0f, -15.0f, 15.0f, -56.0f, -25.0f,
                        2, "一层大厅", true, true, null, "",
                        Intent("镇馆之宝", 3f, "镇馆", "镇馆之宝", "第一展厅", "一厅", "第一厅", "宝贝", "重器", "国宝", "5件", "5 件", "五件"),
                        Intent("语音导览 · 动画拆解", 3f, "语音", "导览", "讲解", "拆解", "动画拆解", "结构", "部件", "分解", "拆开", "工艺", "解密"),
                        Intent("银殿 · 银塔 · 万工轿 · 鸡头壶", 2f, "银殿", "银塔", "万工轿", "鸡头壶", "卧鹿", "银器", "花轿", "南宋银作")),

                    MakeHall(HallThematicId, "第二展厅 · 主题轮展", "第二展厅", "主题轮展 · 三组馆藏随选随换", "新石器时代 — 清", 2,
                        "#B58A4E", "#F3E6CF", "#241C16", "#41352A",
                        "第二展厅按主题分为三组馆藏：千峰翠色的越窑青瓷、海晏堂的圆明园兽首、竹木陶的匠人手作。三组展品与三套场景风格一一对应，由后端控制当前展出的组；切换分组时，展品与整厅场景（色调、陈设、灯光与展板）同步更换。",
                        "第二展厅设三组主题展品、每组 5 件：青瓷、兽首、匠人手作，由后端控制分组切换并同步更换场景。",
                        new[] { "celadon_mise_bowl", "zodiac_horse", "bamboo_maitreya" },
                        new[]
                        {
                            "celadon_stack_jar", "celadon_lotus_cup_saucer", "celadon_begonia_cup", "celadon_mise_bowl", "celadon_crane_ewer",
                            "zodiac_rat", "zodiac_ox", "zodiac_tiger", "zodiac_rabbit", "zodiac_horse",
                            "wood_clog", "pottery_eagle_dou", "bamboo_maitreya", "bamboo_pine_cup", "bamboo_brushpot"
                        },
                        -20.0f, -0.64f, 30.0f, 0.0f, -34.0f, 4.0f, 26.8f, 60.0f,
                        8, "北侧大厅", false, true, groups, GroupCeladonId,
                        Intent("第二展厅 · 主题轮展", 3f, "第二展厅", "二厅", "第二厅", "主题轮展", "主题展厅", "轮展", "分组", "换组", "下一组", "上一组", "换一组"),
                        Intent("三组主题", 2f, "青瓷组", "兽首组", "匠作组", "匠人组", "竹木陶", "千峰翠色", "海晏堂", "兽首", "青瓷", "竹刻"))
                }
            };
            resp.hall_count = resp.halls.Count;
            return resp;
        }
    }
}
