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
    ///   - 内置 6 个展厅作为后端 /halls 不可用时的离线回退（HallManager 拉到网络目录后会覆盖 Active）；
    ///   - 明确点名展厅（"去青瓷厅""切换到兽首厅"）→ 直接解析；
    ///   - 模糊表达（"想看更古老的东西""带我去有故事的地方"）→ 结合当前所在展厅、年代排序与意图词打分，
    ///     唯一确定则切换，多解/无解则给出澄清或 2-3 个候选展厅。
    /// 纯静态无场景依赖，便于离线自检。
    /// </summary>
    public static class HallCatalog
    {
        public const string DefaultHallId = "hall_hemudu_folk";

        static List<HallDto> _active;

        static readonly Dictionary<string, string[]> HallAliases = new Dictionary<string, string[]>
        {
            { "hall_hemudu_folk", new[] { "河姆渡", "民俗", "万工轿", "千工床", "拔步床", "花轿", "红妆", "史前" } },
            { "hall_celadon", new[] { "青瓷", "越窑", "瓷器", "陶瓷", "窑火" } },
            { "hall_bronze_silver", new[] { "青铜", "银器", "银作", "铜器", "金银器" } },
            { "hall_bamboo", new[] { "竹刻", "竹雕", "竹子", "竹器" } },
            { "hall_zodiac", new[] { "兽首", "生肖", "圆明园", "十二兽首", "十二生肖" } },
            { "hall_bronze_ritual", new[] { "吉金", "礼器", "莲鹤", "方壶", "鉴缶", "铜冰鉴", "曾侯乙", "觥", "方彝", "博山炉", "翼兽", "外馆", "重器" } }
        };

        static readonly string[] SwitchSignals = { "想看", "想去看", "想去", "带我去", "带我到", "带我去看", "我要看", "想看一点", "去有", "去找", "找个", "找点", "逛逛", "看看", "想了解", "走一走", "逛", "转到", "换到" };
        static readonly string[] SemanticHints = { "古老", "故事", "民俗", "婚嫁", "花轿", "万工轿", "千工床", "青瓷", "越窑", "窑", "青铜", "铜器", "银器", "银作", "竹刻", "竹雕", "兽首", "生肖", "圆明园", "流失", "回归", "史前", "远古", "先民", "文房", "瓷器", "陶瓷", "文物", "宝贝", "镇馆", "更早", "更久", "更晚", "更近代", "更现代", "老一点", "新一点", "古代", "古时候", "旧时", "千年前", "千年", "几百年前", "历史", "来历", "老物件", "老东西", "工艺", "手艺", "匠人", "镇馆之宝", "宁波", "婚俗", "茶", "佛", "金银", "铜", "竹", "吉金", "礼器", "莲鹤", "方壶", "鉴缶", "铜冰鉴", "曾侯乙", "觥", "方彝", "博山炉", "香炉", "翼兽", "重器", "外馆" };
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

        /// <summary>明确点名展厅（"去青瓷厅""切换到越窑青瓷厅""带我去兽首展厅"）。同时点名多个展厅时返回 false 交给模糊判断。</summary>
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
                // 名字按 · / 空格切段，也允许去掉“厅”后缀的短名（如“青瓷厅”对应“越窑青瓷厅”）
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
                if (placeSuffix && HallAliases.TryGetValue(h.id ?? string.Empty, out aliases))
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
        /// 把用户对上一轮候选展厅的简短回复（“第二个”“就青瓷吧”“青铜”）解析为候选之一。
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
            // 说“动态厅…”时优先动态展厅（避免与同名默认厅如“圆明园十二兽首”抢目标）
            if (hall.is_dynamic && (t.Contains("动态") || t.Contains("临时"))) score += 20f;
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

            // 2) “有哪些展厅 / 换个展厅 / 其他展厅” → 列出候选；问“动态厅”时只列动态展厅
            bool dynamicAsk = (t.Contains("动态厅") || t.Contains("动态展厅") || t.Contains("临时展厅") || t.Contains("临时厅")) &&
                              (t.Contains("哪些") || t.Contains("有什么") || t.Contains("列表") || t.Contains("几个"));
            if (dynamicAsk)
            {
                for (int i = 0; i < halls.Count; i++)
                {
                    if (halls[i] != null && halls[i].is_dynamic) d.Candidates.Add(halls[i]);
                }
                if (d.Candidates.Count > 0) { d.Kind = "list"; d.Reason = "dynamic_list"; return d; }
            }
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
            string[] marks = { "①", "②", "③", "④", "⑤", "⑥" };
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
                    string intro = string.IsNullOrEmpty(h.intro) ? h.theme : h.intro;
                    if (!string.IsNullOrEmpty(h.question)) intro += " 本章问题：" + h.question;
                    return lead + HallTag(h) + "：" + intro;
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
                    string cur = "您正在" + HallTag(current) + "：" + (string.IsNullOrEmpty(current.storyline) ? current.theme : current.storyline) + (string.IsNullOrEmpty(current.storyline) ? "" : "");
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
                           "。您可以说“去青瓷厅”，或说“想看更古老的东西”“带我去有故事的地方”。";
                }
                case "list":
                {
                    if (d.Reason == "dynamic_list" && d.Candidates.Count > 0)
                    {
                        var dynNames = new StringBuilder();
                        for (int i = 0; i < d.Candidates.Count; i++)
                        {
                            HallDto dh = d.Candidates[i];
                            if (dh == null) continue;
                            if (dynNames.Length > 0) dynNames.Append("、");
                            dynNames.Append("「").Append(dh.name).Append("」");
                        }
                        return "当前有 " + d.Candidates.Count + " 个动态展厅：" + dynNames +
                               "。您可以说“带我去" + d.Candidates[0].name + "”，或“带我去动态厅" + d.Candidates[0].name + "”。";
                    }
                    return "本馆共 " + total + " 个展厅：" + CandidateLine(halls, 6) + "。您想去哪一个？说“去" +
                           (halls != null && halls.Count > 0 ? halls[0].name : "越窑青瓷厅") + "”或“下一个展厅”都可以。";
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

        static HallDto MakeHall(string id, string name, string theme, string era, int rank, string color, string ambient, string fog, string floor,
            string storyline, string intro, string question, string nextHint, string[] highlights, string[] exhibitIds,
            float ex, float ey, float ez, float eyaw, float minx, float maxx, float minz, float maxz, params HallIntentDto[] intents)
        {
            return new HallDto
            {
                id = id,
                name = name,
                theme = theme,
                era = era,
                era_rank = rank,
                color = color,
                ambient = ambient,
                fog = fog,
                floor_color = floor,
                storyline = storyline,
                intro = intro,
                question = question,
                next_hint = nextHint,
                highlights = highlights,
                exhibit_ids = exhibitIds,
                exhibit_count = exhibitIds != null ? exhibitIds.Length : 0,
                entry = new HallEntryDto { x = ex, y = ey, z = ez, yaw = eyaw },
                bounds = new HallBoundsDto { min_x = minx, max_x = maxx, min_z = minz, max_z = maxz },
                intents = new List<HallIntentDto>(intents ?? new HallIntentDto[0])
            };
        }

        /// <summary>后端不可用时的内置展厅目录（与 backend/content/exhibition_halls.json 内容一致）。</summary>
        public static HallCatalogResponse Builtin()
        {
            var resp = new HallCatalogResponse
            {
                schema_version = 1,
                version = 3,
                updated_at = "2027-01-01",
                default_hall = DefaultHallId,
                halls = new List<HallDto>
                {
                    MakeHall("hall_hemudu_folk", "河姆渡·民俗厅", "从史前到清末的宁波日常生活", "新石器时代 — 清末民初", 1,
                        "#C98A4B", "#FFE2BF", "#2E241A", "#5A4630",
                        "七千年前河姆渡先民的木屐、鹰形陶豆，与清末民初朱漆万工轿、清代千工床同厅相望：一件件器物串起宁波人从史前聚落到近代婚嫁的日常生活。",
                        "本厅用 4 件器物讲宁波人的一生：河姆渡木屐、鹰形陶豆、清代千工床、清末万工轿。",
                        "宁波人从哪里开始生活？",
                        "下一章：沿共享廊道与中轴主厅上二层，看十二兽首的流失与回归",
                        new[] { "qiangong_bed", "sedan_chair", "wood_clog" },
                        new[] { "wood_clog", "pottery_eagle_dou", "qiangong_bed", "sedan_chair" },
                        -5.5f, -0.64f, -57.4f, 0.0f, -11.0f, 0.0f, -59.0f, -8.0f,
                        Intent("史前 · 河姆渡", 3f, "古老", "最早", "更古老", "最古老", "史前", "远古", "原始", "新石器", "河姆渡", "先民", "几千年", "七千年", "木屐", "陶豆", "文明起源", "人类早期"),
                        Intent("民俗 · 婚嫁 · 日常生活", 3f, "民俗", "嫁妆", "嫁女", "花轿", "万工轿", "千工床", "拔步床", "婚礼", "红妆", "十里红妆", "生活", "日常", "民间", "百姓", "过日子", "传统生活", "娶亲"),
                        Intent("故事线", 2f, "有故事", "一生", "人生", "从古到今", "生活变迁")),

                    MakeHall("hall_celadon", "越窑青瓷厅", "千年窑火 · 越窑青瓷从西晋到五代", "西晋 — 五代", 4,
                        "#4FA3A0", "#D8F3EF", "#1B2B2A", "#24403E",
                        "从西晋堆塑罐、鸡头壶，到唐代荷叶盏托、海棠杯、绞胎脉枕，再到五代秘色瓷碗与长沙窑褐彩执壶：一条“青瓷如何走进茶盏与生活”的窑火故事线。",
                        "8 件青瓷与长沙窑执壶，看越窑从西晋到五代的釉色与器形演变。",
                        "一捧土怎样变成一件青瓷？",
                        "下一章：沿共享廊道与中轴主厅上二层，看十二兽首的流失与回归",
                        new[] { "celadon_mise_bowl", "celadon_chicken_ewer" },
                        new[] { "celadon_stack_jar", "celadon_chicken_ewer", "celadon_lotus_cup_saucer", "celadon_begonia_cup", "celadon_pillow", "celadon_mise_bowl", "celadon_crane_ewer", "changsha_ewer" },
                        -16.5f, -0.64f, -57.4f, 0.0f, -22.0f, -11.0f, -59.0f, -8.0f,
                        Intent("青瓷 · 越窑 · 窑火", 3f, "青瓷", "瓷器", "陶瓷", "窑", "越窑", "秘色", "秘色瓷", "茶器", "茶盏", "茶具", "盏托", "釉", "釉色", "窑火", "烧瓷", "瓷", "瓷碗", "执壶"),
                        Intent("长沙窑 · 彩绘", 3f, "长沙窑", "彩绘", "褐彩", "点彩", "鱼藻"),
                        Intent("唐五代 · 西晋", 1f, "西晋", "晋代", "唐代", "晚唐", "五代", "唐")),

                    MakeHall("hall_bronze_silver", "青铜银器厅", "青铜礼器与南宋银作", "战国 — 南宋", 3,
                        "#B08D57", "#F5E6CC", "#2A241C", "#4A3D2C",
                        "战国羽人竞渡纹铜钺、东汉神人马车画像铜镜，与南宋镂银天封塔地宫银殿、「绍兴十四年」铭银塔：从青铜礼器与纹饰，到南宋工匠的银作绝技与佛塔供养。",
                        "4 件重器：青铜礼器与画像铜镜，对上南宋银殿与银塔。",
                        "礼器与信仰怎样被铸造？",
                        "下一章：沿共享廊道与中轴主厅上二层，看十二兽首的流失与回归",
                        new[] { "bronze_yue_rowing", "silver_palace", "silver_pagoda" },
                        new[] { "bronze_yue_rowing", "bronze_mirror_chariot", "silver_palace", "silver_pagoda" },
                        5.5f, -0.64f, -57.4f, 0.0f, 0.0f, 11.0f, -59.0f, -8.0f,
                        Intent("青铜 · 铜器 · 礼器", 3f, "青铜", "铜器", "铜钺", "铜镜", "礼器", "兵器", "羽人", "竞渡", "战国", "东汉", "汉代", "纹饰", "铸造"),
                        Intent("银器 · 南宋银作 · 佛塔", 3f, "银器", "银子", "银塔", "银殿", "银", "鎏金", "南宋", "佛塔", "地宫", "天封塔", "供养", "银作", "金银"),
                        Intent("故事线", 2f, "传说", "镇馆", "工匠绝技", "海上丝路", "竞渡故事")),

                    MakeHall("hall_bamboo", "明清竹刻厅", "明清竹刻 · 圆雕与浅刻", "明 — 清", 5,
                        "#7A9A51", "#EAF2D8", "#232A1A", "#3A4228",
                        "从明代圆雕五子戏弥勒、崇祯盘松杯，到清雍正乾隆卧鹿衔芝杯与同治光绪「蕺山鸟扇」竹笔筒：看明清文人如何在一截竹根上雕出圆雕与浅刻两种天地。",
                        "4 件明清竹刻：圆雕弥勒、盘松杯、卧鹿杯与浅刻笔筒。",
                        "文人怎样在一截竹子上写心？",
                        "下一章：沿共享廊道与中轴主厅上二层，看十二兽首的流失与回归",
                        new[] { "bamboo_brushpot", "bamboo_maitreya" },
                        new[] { "bamboo_maitreya", "bamboo_pine_cup", "bamboo_deer_cup", "bamboo_brushpot" },
                        16.5f, -0.64f, -57.4f, 0.0f, 11.0f, 22.0f, -59.0f, -8.0f,
                        Intent("竹刻 · 竹雕 · 文房", 3f, "竹", "竹子", "竹刻", "竹雕", "竹根", "竹器", "笔筒", "圆雕", "浅刻", "雕刻", "文人", "书房", "文房", "竹子做的"),
                        Intent("明清", 2f, "明代", "崇祯", "雍正", "乾隆", "同治", "光绪", "明清"),
                        Intent("故事线", 1f, "匠心", "文人雅趣", "竹上天地")),

                    MakeHall("hall_zodiac", "圆明园兽首厅", "圆明园十二兽首 · 流失与回归", "清 · 乾隆（主题）", 6,
                        "#A94A3F", "#F6D7D0", "#2E1C1A", "#4E2A26",
                        "十二尊兽首铜像对应十二时辰与十二生肖：从圆明园海晏堂水力钟的昔日盛景，到近代流失海外与陆续回归的百年故事（其中 5 件为推测复原，非文物实测）。",
                        "12 件圆明园兽首（教学示意，5 件推测复原），讲十二时辰与流失回归。",
                        "国宝为什么流失，又怎样回归？",
                        "下一章：沿二层平台向西，到吉金礼器厅看商周青铜礼器与春秋战国重器",
                        new[] { "zodiac_horse", "zodiac_rat", "zodiac_tiger" },
                        new[] { "zodiac_rat", "zodiac_ox", "zodiac_tiger", "zodiac_rabbit", "zodiac_dragon", "zodiac_snake", "zodiac_horse", "zodiac_goat", "zodiac_monkey", "zodiac_rooster", "zodiac_dog", "zodiac_pig" },
                        15.0f, 13.27f, -26.0f, 180.0f, 8.0f, 22.0f, -58.0f, -20.0f,
                        Intent("十二兽首 · 生肖 · 圆明园", 3f, "兽首", "十二兽首", "生肖", "十二生肖", "圆明园", "海晏堂", "水力钟", "十二时辰", "鼠", "牛", "虎", "兔", "龙", "蛇", "马", "羊", "猴", "鸡", "狗", "猪", "兽", "国宝"),
                        Intent("流失与回归 · 近代史", 3f, "流失", "回归", "近代", "百年", "海外", "屈辱", "回归路", "劫掠", "战争"),
                        Intent("故事线", 2f, "故事", "传奇", "历史故事", "有故事", "有故事的地方")),

                    MakeHall("hall_bronze_ritual", "吉金礼器厅", "吉金重器 · 商周礼器与春秋战国青铜工艺", "商周 — 汉代", 2,
                        "#C7A04A", "#F4E4C1", "#241F16", "#4A3A22",
                        "从商周盛酒礼器青铜觥、青铜方彝，到春秋莲鹤方壶与战国曾侯乙铜鉴缶，再到汉代博山炉式香炉与青铜跪姿翼兽：六件外馆开放藏品与教学复原重器，串起吉金铸造、礼制宴饮与古人想象世界的工艺长卷。",
                        "六件青铜重器：商周青铜觥与方彝、春秋莲鹤方壶、战国曾侯乙铜鉴缶，以及博山炉与跪姿翼兽。",
                        "一块铜矿石，怎样被铸成礼器与重器？",
                        "",
                        new[] { "lianhe_fanghu", "bronze_jianfou", "si_gong_F1961.33" },
                        new[] { "si_gong_F1961.33", "si_fangyi_F1930.54", "lianhe_fanghu", "bronze_jianfou", "si_incense_burner_F1947.15", "si_kneeling_winged_monster_F1916.345" },
                        -33.5f, 13.31f, 0.2f, 0.0f, -39.8f, -25.8f, -3.2f, 21.2f,
                        Intent("吉金 · 礼器 · 青铜重器", 4f, "吉金", "礼器", "莲鹤方壶", "方壶", "铜鉴缶", "鉴缶", "铜冰鉴", "曾侯乙", "青铜觥", "方彝", "博山炉", "香炉", "翼兽", "跪姿翼兽", "青铜重器", "重器"),
                        Intent("铸造 · 纹饰 · 宴饮礼制", 2f, "范铸", "分铸", "铸造", "纹饰", "兽面纹", "云雷纹", "蟠螭纹", "龙耳", "莲瓣", "铭文", "礼制", "祭祀", "宴饮", "酒礼"),
                        Intent("外馆藏品 · 开放数据", 2f, "外馆", "史密森尼", "Smithsonian", "开放许可", "河南博物院", "湖北省博物馆"))
                }
            };
            resp.hall_count = resp.halls.Count;
            return resp;
        }
    }
}
