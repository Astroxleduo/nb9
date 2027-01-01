using System;
using System.Collections.Generic;
using System.Text;
using NB9.Atmosphere;
using NB9.Motion;
using NB9.Architecture;
using NB9.Companion;
using NB9.Audio;
using NB9.Exhibits;
using NB9.Settings;

namespace NB9.AI
{
    public class AiCommandMatch
    {
        public string ToolName = string.Empty;
        public Dictionary<string, object> Args = new Dictionary<string, object>();
        public string LocalAction = string.Empty;
        public string Reply = string.Empty;
        public string Intent = string.Empty;
        public bool UserExplicit = true;
    }

    /// <summary>
    /// 本地高频命令词/文本规则（离线可用，不依赖云端）。只产生白名单工具调用或
    /// 本地 UI 操作（确认/取消/静音/查询位置）；真正的安全检查仍在 AiToolDispatcher。
    /// </summary>
    public static class AiCommandMatcher
    {
        static readonly Dictionary<string, string> HotspotAliases = new Dictionary<string, string>
        {
            { "入口广场", "hotspot_entrance" }, { "广场", "hotspot_entrance" },
            { "一层大厅", "hotspot_lobby" }, { "大厅", "hotspot_lobby" }, { "入口大厅", "hotspot_lobby" },
            { "中庭连廊", "hotspot_atrium" }, { "中庭", "hotspot_atrium" }, { "连廊", "hotspot_atrium" },
            { "大台阶", "hotspot_stairs" }, { "台阶", "hotspot_stairs" }, { "楼梯", "hotspot_stairs" },
            { "二层西廊", "hotspot_west_corridor" }, { "西廊", "hotspot_west_corridor" },
            { "二层环廊", "hotspot_ring_corridor" }, { "环廊", "hotspot_ring_corridor" },
            // 口语楼层/ASR 同音容错：二楼环听/二楼换厅/二楼环厅 → 二层环廊；仅为语音解析别名，不改变热点 id
            { "二楼环廊", "hotspot_ring_corridor" }, { "二楼环厅", "hotspot_ring_corridor" }, { "二楼环听", "hotspot_ring_corridor" }, { "二楼换厅", "hotspot_ring_corridor" },
            { "二层环厅", "hotspot_ring_corridor" }, { "二层环听", "hotspot_ring_corridor" }, { "二层换厅", "hotspot_ring_corridor" }, { "环厅", "hotspot_ring_corridor" }, { "环听", "hotspot_ring_corridor" },
            { "二楼东听", "hotspot_east_hall" }, { "二层东听", "hotspot_east_hall" }, { "二楼西廊", "hotspot_west_corridor" },
            { "二层东厅", "hotspot_east_hall" }, { "东厅", "hotspot_east_hall" }, { "二楼东厅", "hotspot_east_hall" },
            { "北侧大厅", "hotspot_north_hall" }, { "北厅", "hotspot_north_hall" },
            // R88：北馆展亭聚落 + R87 钢琴岛（静态热点 11-15），支持语音“带我去北馆A/海丝瓷路厅/红妆院/钢琴岛”等
            { "北馆中庭", "hotspot_north_court" }, { "钢琴岛", "hotspot_north_court" }, { "北馆钢琴", "hotspot_north_court" }, { "北馆", "hotspot_north_court" },
            { "北馆A", "hotspot_north_a" }, { "北馆 A", "hotspot_north_a" }, { "海丝瓷路厅", "hotspot_north_a" }, { "海丝瓷路", "hotspot_north_a" }, { "北馆环厅", "hotspot_north_a" }, { "A环厅", "hotspot_north_a" }, { "A 环厅", "hotspot_north_a" },
            { "北馆B", "hotspot_north_b" }, { "北馆 B", "hotspot_north_b" }, { "竹木百工院", "hotspot_north_b" }, { "竹木百工", "hotspot_north_b" }, { "北馆曲院", "hotspot_north_b" }, { "B曲院", "hotspot_north_b" }, { "B 曲院", "hotspot_north_b" },
            { "北馆C", "hotspot_north_c" }, { "北馆 C", "hotspot_north_c" }, { "吉金重光厅", "hotspot_north_c" }, { "吉金重光", "hotspot_north_c" }, { "北馆弧厅", "hotspot_north_c" }, { "C弧厅", "hotspot_north_c" }, { "C 弧厅", "hotspot_north_c" },
            { "北馆D", "hotspot_north_d" }, { "北馆 D", "hotspot_north_d" }, { "红妆院", "hotspot_north_d" }, { "北馆月洞门", "hotspot_north_d" }, { "D红妆院", "hotspot_north_d" }, { "D 红妆院", "hotspot_north_d" }, { "月洞门", "hotspot_north_d" },
            { "北观景台", "hotspot_viewing_deck" }, { "观景台", "hotspot_viewing_deck" },
            { "一楼", "hotspot_lobby" }, { "一层", "hotspot_lobby" }, { "楼下", "hotspot_lobby" },
            { "二楼", "hotspot_ring_corridor" }, { "二层", "hotspot_ring_corridor" }, { "楼上", "hotspot_ring_corridor" },
        };

        static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text.Trim().Trim('。', '！', '!', '?', '？', '，', ',', ' ', '\n', '\r', '\t');
        }

        static int ExtractDegrees(string text, int fallback)
        {
            int i = 0;
            while (i < text.Length && !(text[i] >= '0' && text[i] <= '9')) i++;
            if (i >= text.Length) return fallback;
            int v = 0;
            while (i < text.Length && text[i] >= '0' && text[i] <= '9')
            {
                v = v * 10 + (text[i] - '0');
                i++;
                if (v > 10000) break;
            }
            return v <= 0 ? fallback : v;
        }

        static string ResolveHotspotOrExhibit(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;

            // 1) 精确匹配：展品 id/名称/别名，以及热点别名最长优先匹配（避免“北侧大厅”被“大厅”抢走）。
            string id = AiMainCatalog.FindExhibitIdInText(name, true);
            if (!string.IsNullOrEmpty(id)) return id;
            id = ResolveHotspotAlias(name, false);
            if (!string.IsNullOrEmpty(id)) return id;

            // 2) 归一化精确匹配：口语楼层（二楼→二层）、常见 ASR 同音字（听/停/庭→厅、朗/浪→廊等）、语气词。
            string norm = NormalizeTargetText(name);
            if (string.IsNullOrEmpty(norm)) return string.Empty;
            id = ResolveHotspotAlias(norm, true);
            if (!string.IsNullOrEmpty(id)) return id;
            foreach (var kv in AiMainCatalog.AliasItems)
            {
                if (kv.Key.IndexOf("_", StringComparison.Ordinal) >= 0) continue;
                if (NormalizeTargetText(kv.Key) == norm) return kv.Value;
            }

            // 3) 近似匹配：编辑距离 + 包含覆盖度，要求足够高且明显领先第二名，避免猜错目的地。
            return ResolveTargetFuzzy(norm);
        }

        static string ResolveHotspotAlias(string text, bool normalized)
        {
            string bestId = string.Empty;
            int bestLen = 0;
            foreach (var kv in HotspotAliases)
            {
                if (string.IsNullOrEmpty(kv.Key)) continue;
                string key = normalized ? NormalizeTargetText(kv.Key) : kv.Key;
                if (string.IsNullOrEmpty(key)) continue;
                bool hit = normalized ? (text == key || (key.Length >= 2 && text.Contains(key))) : text.Contains(kv.Key);
                if (hit && key.Length > bestLen)
                {
                    bestLen = key.Length;
                    bestId = kv.Value;
                }
            }
            return bestId;
        }

        static string ResolveTargetFuzzy(string norm)
        {
            string bestId = string.Empty, secondId = string.Empty;
            float best = 0f, second = 0f;

            foreach (var kv in HotspotAliases) ConsiderTargetMatch(kv.Value, norm, kv.Key, ref bestId, ref best, ref secondId, ref second);
            foreach (var kv in AiMainCatalog.MainItems)
            {
                ConsiderTargetMatch(kv.Key, norm, kv.Key, ref bestId, ref best, ref secondId, ref second);
                ConsiderTargetMatch(kv.Key, norm, kv.Value, ref bestId, ref best, ref secondId, ref second);
            }
            foreach (var kv in AiMainCatalog.ExtendedItems)
            {
                ConsiderTargetMatch(kv.Key, norm, kv.Key, ref bestId, ref best, ref secondId, ref second);
                ConsiderTargetMatch(kv.Key, norm, kv.Value, ref bestId, ref best, ref secondId, ref second);
            }
            foreach (var kv in AiMainCatalog.AliasItems)
                ConsiderTargetMatch(kv.Value, norm, kv.Key, ref bestId, ref best, ref secondId, ref second);

            int len = norm.Length;
            float threshold = len <= 2 ? 0.95f : (len == 3 ? 0.80f : 0.68f);
            float margin = len <= 2 ? 0.05f : 0.12f;
            if (best < threshold || string.IsNullOrEmpty(bestId)) return string.Empty;
            if (!string.IsNullOrEmpty(secondId) && best - second < margin) return string.Empty;
            return bestId;
        }

        static void ConsiderTargetMatch(string id, string norm, string candidate, ref string bestId, ref float best, ref string secondId, ref float second)
        {
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(candidate)) return;
            string nk = NormalizeTargetText(candidate);
            float score = TargetSimilarity(norm, nk);
            if (score <= 0f) return;
            if (id == bestId) { if (score > best) best = score; return; }
            if (id == secondId)
            {
                if (score > second) second = score;
                if (second > best)
                {
                    float tb = best; best = second; second = tb;
                    string ti = bestId; bestId = secondId; secondId = ti;
                }
                return;
            }
            if (score > best)
            {
                second = best; secondId = bestId;
                best = score; bestId = id;
            }
            else if (score > second)
            {
                second = score; secondId = id;
            }
        }

        static float TargetSimilarity(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return 0f;
            if (a == b) return 1f;
            int longer = Math.Max(a.Length, b.Length);
            float sim = 1f - (float)EditDistance(a, b) / longer;
            if (a.Length >= 2 && b.Length >= 2 && (b.Contains(a) || a.Contains(b)))
            {
                int shorter = Math.Min(a.Length, b.Length);
                float cover = (float)shorter / longer;
                // 子串覆盖度：长名缺字（“羽人竞渡铜钺”）或短名带前缀（“天封塔地宫”）仍可高分；过短别名不靠覆盖硬猜。
                if (shorter >= 3 || cover >= 0.6f)
                {
                    float sub = 0.78f + 0.20f * cover;
                    if (sub > sim) sim = sub;
                }
            }
            return Math.Max(0f, Math.Min(1f, sim));
        }

        static int EditDistance(string a, string b)
        {
            int n = a.Length, m = b.Length;
            if (n == 0) return m;
            if (m == 0) return n;
            int[] prev = new int[m + 1];
            int[] cur = new int[m + 1];
            for (int j = 0; j <= m; j++) prev[j] = j;
            for (int i = 1; i <= n; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= m; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    int v = prev[j - 1] + cost;
                    int del = prev[j] + 1;
                    int ins = cur[j - 1] + 1;
                    if (del < v) v = del;
                    if (ins < v) v = ins;
                    cur[j] = v;
                }
                int[] tmp = prev; prev = cur; cur = tmp;
            }
            return prev[m];
        }

        static bool IsIgnoredPunct(char c)
        {
            const string punct = "，。！？、；：,.!?;:·「」『』《》〈〉()（）[]【】{}<>\"'“”‘’—-—_~～ /\\";
            return punct.IndexOf(c) >= 0;
        }

        static char CanonicalTargetChar(char c)
        {
            switch (c)
            {
                case '听': case '停': case '庭': return '厅';
                case '朗': case '浪': case '狼': case '郎': return '廊';
                case '曾': return '层';
                case '抬': case '胎': return '台';
                case '关': case '官': case '冠': return '观';
                case '街': case '接': case '结': return '阶';
                case '梯': case '提': case '题': case '体': return '梯';
                case '瓷': case '词': case '慈': case '磁': return '瓷';
                case '窑': case '摇': case '遥': case '谣': return '窑';
                case '壶': case '湖': case '胡': case '糊': return '壶';
                case '铜': case '同': case '童': case '桐': return '铜';
                case '园': case '圆': case '员': return '园';
                case '钺': case '越': case '月': return '钺';
                default: return c;
            }
        }

        static string NormalizeTargetText(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            StringBuilder sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c) || IsIgnoredPunct(c)) continue;
                if (c >= '０' && c <= '９') c = (char)('0' + (c - '０'));
                sb.Append(CanonicalTargetChar(c));
            }
            string s = sb.ToString();
            s = s.Replace("一楼", "一层").Replace("1楼", "一层").Replace("1层", "一层").Replace("底楼", "一层").Replace("首层", "一层")
                 .Replace("二楼", "二层").Replace("2楼", "二层").Replace("2层", "二层").Replace("两楼", "二层")
                 .Replace("三楼", "三层").Replace("3楼", "三层").Replace("3层", "三层");
            s = s.Replace("一下", "").Replace("那个", "").Replace("那边", "").Replace("这边", "")
                 .Replace("那里", "").Replace("这里", "").Replace("看看", "").Replace("位置", "").Replace("的", "");
            s = s.TrimStart('去', '到', '往', '看');
            s = s.TrimEnd('吧', '呀', '啊', '呢', '吗', '了', '的', '哈', '嘛');
            return s;
        }

        /// <summary>供 MotionCommand 等纯模型复用展品/热点名解析（白名单 id）。</summary>
        public static string ResolveTargetName(string name)
        {
            return ResolveHotspotOrExhibit(name);
        }

        static AiCommandMatch Tool(string tool, Dictionary<string, object> args, string intent)
        {
            return new AiCommandMatch { ToolName = tool, Args = args ?? new Dictionary<string, object>(), Intent = intent, UserExplicit = true };
        }

        static AiCommandMatch Local(string action, string reply, string intent)
        {
            return new AiCommandMatch { LocalAction = action, Reply = reply ?? string.Empty, Intent = intent, UserExplicit = true };
        }

        /// <summary>公共同步屏本地命令：同步这件到大屏 / 暂停同步 / 继续同步 / 取消同步。</summary>
        static string MatchSyncScreenAction(string t)
        {
            if (string.IsNullOrEmpty(t)) return string.Empty;
            bool mentionsScreen = t.Contains("同步屏") || t.Contains("同步大屏") || t.Contains("公共同步") || t.Contains("大屏幕");
            if (t.Contains("取消同步") || t.Contains("停止同步") || t.Contains("关闭同步") || t == "取消大屏" || t == "关闭大屏" || t == "停止大屏")
                return "stop";
            if (t.Contains("暂停同步") || t == "暂停大屏" || (t.Contains("暂停") && mentionsScreen))
                return "pause";
            if (t.Contains("继续同步") || t.Contains("恢复同步") || t == "继续大屏" || t == "恢复大屏" || ((t.Contains("继续") || t.Contains("恢复")) && mentionsScreen))
                return "resume";
            if (t.Contains("同步这件") || t.Contains("同步这个") || t.Contains("同步当前") || t.Contains("同步这尊") ||
                t.Contains("同步到大屏") || t.Contains("同步到屏幕") || t.Contains("同步到公共") || t.Contains("同步到大厅") ||
                t.Contains("传到大屏") || t.Contains("投到大屏") || t.Contains("推送到大屏") || t.Contains("放上大屏") ||
                t.Contains("放到大屏") || t.Contains("上大屏") || t == "同步大屏" || t.Contains("大屏同步"))
                return "show";
            return string.Empty;
        }

        /// <summary>尝试匹配本地命令；返回 false 时交给 MockAiProvider 处理。</summary>
        public static bool TryMatch(string rawText, string activeGuideId, out AiCommandMatch match)
        {
            match = null;
            string t = Clean(rawText);
            if (string.IsNullOrEmpty(t)) return false;
            string lower = t.ToLowerInvariant();

            // 公共同步屏（本地结构化命令，走 ScreenManager，不新增白名单工具；需先于“暂停/继续”导览与确认词）
            string syncAction = MatchSyncScreenAction(t);
            if (!string.IsNullOrEmpty(syncAction))
            {
                match = Local("screen_sync", string.Empty, "screen_sync_" + syncAction);
                match.Args["action"] = syncAction;
                return true;
            }

            // 导览控制（包含“导览”关键词时先走导览，避免被“停止/继续”抢先）
            if (t == "有哪些导览" || t == "导览列表" || t == "导览目录" || t.Contains("可以听什么") || t.Contains("能听什么"))
            {
                match = Local("list_guides", string.Empty, "list_guides");
                return true;
            }
            if (t.Contains("停止导览") || t.Contains("关闭导览") || t.Contains("关掉导览") || t == "停止播放" || t == "停止语音")
            {
                if (!string.IsNullOrEmpty(activeGuideId))
                    match = Tool("play_guide", new Dictionary<string, object> { { "exhibit_id", activeGuideId }, { "action", "stop" } }, "guide_stop");
                else match = Local("stop_guide", "当前没有正在播放的导览。", "guide_stop");
                return true;
            }
            if (t.Contains("暂停导览") || t == "暂停播放" || t == "暂停语音")
            {
                if (!string.IsNullOrEmpty(activeGuideId))
                    match = Tool("play_guide", new Dictionary<string, object> { { "exhibit_id", activeGuideId }, { "action", "pause" } }, "guide_pause");
                else match = Local("guide_none", "当前没有正在播放的导览。", "guide_pause");
                return true;
            }
            if (t.Contains("继续导览") || t.Contains("继续播放") || t == "继续语音")
            {
                if (!string.IsNullOrEmpty(activeGuideId))
                    match = Tool("play_guide", new Dictionary<string, object> { { "exhibit_id", activeGuideId }, { "action", "resume" } }, "guide_resume");
                else match = Local("guide_none", "当前没有可继续的导览。", "guide_resume");
                return true;
            }
            if (t.Contains("重播导览") || t.Contains("重新播放"))
            {
                if (!string.IsNullOrEmpty(activeGuideId))
                    match = Tool("play_guide", new Dictionary<string, object> { { "exhibit_id", activeGuideId }, { "action", "replay" } }, "guide_replay");
                else match = Local("guide_none", "当前没有可重播的导览。", "guide_replay");
                return true;
            }
            // 空间音效与声景（本地结构化命令，走 SoundscapeController，不新增白名单工具）
            // 需放在“播放/听”导览兜底之前，确保“播放屋顶花园声景/听明州港声景”不被当成展品导览。
            string soundAction, soundId;
            float soundStep;
            if (SoundscapeCatalog.MatchCommand(t, out soundAction, out soundId, out soundStep))
            {
                AiCommandMatch sound = Local("soundscape_control", string.Empty, "soundscape_control");
                sound.Args["action"] = soundAction;
                sound.Args["soundscape_id"] = soundId ?? string.Empty;
                sound.Args["step"] = (double)soundStep;
                match = sound;
                return true;
            }

            // 展厅自由换展（本地结构化命令，走 ExhibitSwapController，不新增后端白名单工具）
            if (ExhibitSwapController.LooksLikeSwapCommand(t))
            {
                AiCommandMatch swap = Local("exhibit_swap", string.Empty, "exhibit_swap");
                swap.Args["raw_text"] = t;
                match = swap;
                return true;
            }

            // 多展厅（本地结构化命令）：
            //   1) 明确点名展厅（"去青瓷厅""切换到兽首展厅""带我去明清竹刻厅"）→ 白名单工具 switch_hall；
            //   2) 模糊表达（"想看更古老的东西""带我去有故事的地方""换个展厅"）→ hall_intent，
            //      由 HallManager 结合当前所在展厅、年代排序和意图词做语义判断/澄清候选。
            // 注意：要在通用“去/带我去”移动匹配之前，否则“带我去青瓷厅”会被当成找不到的热点目标。
            HallDto namedHall;
            if (HallCatalog.TryResolveExplicit(t, out namedHall))
            {
                match = Tool("switch_hall", new Dictionary<string, object> { { "hall_id", namedHall.id } }, "switch_hall");
                return true;
            }
            // 上一轮刚给过候选厅时，支持“第二个 / 就青瓷吧 / 青铜”这种简短追问
            HallDto choiceHall;
            if (HallManager.Instance != null && HallManager.Instance.TryResolvePendingChoice(t, out choiceHall))
            {
                match = Tool("switch_hall", new Dictionary<string, object> { { "hall_id", choiceHall.id } }, "switch_hall");
                return true;
            }
            if (HallCatalog.LooksLikeHallIntent(t))
            {
                AiCommandMatch hallIntent = Local("hall_intent", string.Empty, "hall_intent");
                hallIntent.Args["raw_text"] = t;
                match = hallIntent;
                return true;
            }

            if (t.Contains("导览") || t.StartsWith("播放") || t.StartsWith("听"))
            {
                string id = AiMainCatalog.FindExhibitIdInText(t, true);
                if (!string.IsNullOrEmpty(id))
                {
                    match = Tool("play_guide", new Dictionary<string, object> { { "exhibit_id", id }, { "action", "play" } }, "guide_play");
                    return true;
                }
                if (t.Contains("导览") || t.StartsWith("播放"))
                {
                    match = Local("unknown_guide", "没有找到对应的展品导览，请说完整展品名（例如：播放羽人竞渡纹铜钺导览）。", "guide_unknown");
                    return true;
                }
            }

            // 游戏式设置页面本地命令（设置开关/恢复默认；放在氛围“恢复默认”之前避免误判）
            string settingsAction, settingsFeature;
            bool settingsEnabled;
            if (SettingsProfile.MatchCommand(t, out settingsAction, out settingsFeature, out settingsEnabled))
            {
                AiCommandMatch settings = Local("settings_control", string.Empty, "settings_control");
                settings.Args["action"] = settingsAction;
                settings.Args["feature_id"] = settingsFeature ?? string.Empty;
                settings.Args["enabled"] = settingsEnabled;
                match = settings;
                return true;
            }
            // 情绪/氛围模式（本地结构化命令，走 AtmosphereController.SetMode，不新增后端工具）
            string atmosphereId = AtmosphereCatalog.MatchCommand(t);
            if (!string.IsNullOrEmpty(atmosphereId))
            {
                AiCommandMatch atm = Local("atmosphere_mode", string.Empty, "atmosphere_mode");
                atm.Args["mode_id"] = atmosphereId;
                match = atm;
                return true;
            }

            // 建筑特色可视化拆解（本地结构化命令，走 ArchitectureVisualController，不新增白名单工具）
            string archAction, archFeature;
            if (ArchitectureCatalog.MatchCommand(t, out archAction, out archFeature))
            {
                AiCommandMatch arch = Local("architecture_visual", string.Empty, "architecture_visual");
                arch.Args["action"] = archAction;
                arch.Args["feature_id"] = archFeature ?? string.Empty;
                match = arch;
                return true;
            }

            // 虚拟观展搭子（本地结构化命令，走 CompanionController，不新增白名单工具）
            string compAction, compMode;
            if (CompanionCatalog.MatchCommand(t, out compAction, out compMode))
            {
                AiCommandMatch comp = Local("companion_control", string.Empty, "companion_control");
                comp.Args["action"] = compAction;
                comp.Args["mode_id"] = compMode ?? string.Empty;
                match = comp;
                return true;
            }

            // 语音相对位移（前进/后退/向左/向右 N 米）：走 VoiceMotionController 分段移动；
            // 既有的“去/走到…”目标导航、“左转/右转”与“停下”仍沿用白名单工具，保持既有行为兼容。
            MotionCommand motionCmd;
            bool motionOk = MotionCommandParser.TryParse(t, out motionCmd, ResolveHotspotOrExhibit);
            if (motionCmd != null && motionCmd.Kind == MotionKind.RelativeMove)
            {
                if (motionOk)
                {
                    AiCommandMatch mv = Local("voice_move", string.Empty, "voice_move");
                    mv.Args["direction"] = motionCmd.Direction;
                    mv.Args["distance_m"] = (double)motionCmd.DistanceMeters;
                    mv.Args["raw_text"] = t;
                    match = mv;
                }
                else
                {
                    AiCommandMatch rej = Local("motion_rejected", MotionCommandParser.BuildErrorReply(motionCmd), "voice_move_rejected");
                    rej.Args["error"] = motionCmd.Error ?? "invalid_motion";
                    match = rej;
                }
                return true;
            }

            // 高频停止/确认/取消
            if (t == "停" || t == "停下" || t == "停止" || t == "停止移动" || t == "停止前进" || t == "停止行走" || t == "停止导航" || t == "停下脚步" || t == "别动" || t == "不要动" || t == "停一下" || t == "取消移动" || t == "取消导航")
            {
                match = Tool("stop_move", new Dictionary<string, object>(), "stop_move");
                return true;
            }
            if (t == "确认" || t == "确定" || t == "好的" || t == "是的" || t == "同意" || t == "可以")
            {
                match = Local("confirm", "确认执行。", "confirm");
                return true;
            }
            if (t == "取消" || t == "拒绝" || t == "不要" || t == "算了" || t == "不同意")
            {
                match = Local("cancel", "已取消。", "cancel");
                return true;
            }

            // 转向
            if (t.Contains("左转") || t.Contains("向左转"))
            {
                int deg = MathfClamp(ExtractDegrees(t, 30), 1, 120);
                match = Tool("turn", new Dictionary<string, object> { { "yaw_delta_deg", (double)(-deg) }, { "pitch_delta_deg", 0d }, { "snap", true } }, "turn_left");
                return true;
            }
            if (t.Contains("右转") || t.Contains("向右转"))
            {
                int deg = MathfClamp(ExtractDegrees(t, 30), 1, 120);
                match = Tool("turn", new Dictionary<string, object> { { "yaw_delta_deg", (double)deg }, { "pitch_delta_deg", 0d }, { "snap", true } }, "turn_right");
                return true;
            }

            // 菜单/助手面板
            if (t == "打开菜单" || t == "打开场景菜单" || t == "场景菜单" || t == "菜单")
            {
                match = Tool("open_menu", new Dictionary<string, object> { { "action", "open" } }, "menu_open");
                return true;
            }
            if (t == "关闭菜单" || t == "关掉菜单")
            {
                match = Tool("open_menu", new Dictionary<string, object> { { "action", "close" } }, "menu_close");
                return true;
            }
            if (t == "打开助手" || t == "打开AI面板" || t == "打开ai面板")
            {
                match = Tool("set_ui", new Dictionary<string, object> { { "panel", "ai_panel" }, { "action", "open" } }, "ui_ai_open");
                return true;
            }
            if (t == "关闭助手" || t == "关闭AI面板" || t == "关闭ai面板")
            {
                match = Tool("set_ui", new Dictionary<string, object> { { "panel", "ai_panel" }, { "action", "close" } }, "ui_ai_close");
                return true;
            }

            // 关闭信息面板 / 退出放大观察（复用既有白名单 set_ui，不新增工具/字段）
            if (t == "关闭信息面板" || t == "关闭展品信息面板" || t == "关闭展品信息" || t == "关闭介绍")
            {
                match = Tool("set_ui", new Dictionary<string, object> { { "panel", "info_panel" }, { "action", "close" } }, "info_panel_close");
                return true;
            }
            if (t == "退出放大观察" || t == "关闭放大观察" || t == "退出放大查看" || t == "退出观察")
            {
                match = Tool("set_ui", new Dictionary<string, object> { { "panel", "inspect" }, { "action", "close" } }, "inspect_close");
                return true;
            }

            // 进入放大观察（本地命令，复用既有白名单 set_ui；仅匹配到展品时拦截）
            if (t.StartsWith("放大观察") || t.StartsWith("进入放大观察"))
            {
                string inspectTarget = AiMainCatalog.FindExhibitIdInText(t, true);
                if (!string.IsNullOrEmpty(inspectTarget))
                {
                    match = Tool("set_ui", new Dictionary<string, object>
                    {
                        { "panel", "inspect" }, { "action", "open" }, { "exhibit_id", inspectTarget }
                    }, "inspect_open");
                    return true;
                }
            }

            // 静音
            if (t == "静音" || t == "取消静音" || t == "关声音" || t == "声音关掉" || t == "打开声音")
            {
                match = Local("mute", string.Empty, "mute");
                return true;
            }

            // 本地便签（离线；保存走白名单 save_note，查看仅列当前会话内存摘要）
            if (t.StartsWith("保存便签") || t.StartsWith("记便签") || t.StartsWith("记个便签"))
            {
                string prefix = t.StartsWith("保存便签") ? "保存便签" : (t.StartsWith("记便签") ? "记便签" : "记个便签");
                string content = t.Substring(prefix.Length).TrimStart(':', '：', '，', ',', ' ');
                if (content.Length == 0)
                {
                    match = Local("note_empty", "请说“保存便签：要记录的内容”，例如“保存便签：银塔塔刹细节很精致”。", "save_note");
                    return true;
                }
                match = Tool("save_note", new Dictionary<string, object>
                {
                    { "text", content }, { "anchor_type", "session" }, { "anchor_id", "" }
                }, "save_note");
                return true;
            }
            if (t.Contains("查看便签") || t.Contains("我的便签") || t == "便签列表" || t == "有哪些便签" || t == "显示便签")
            {
                match = Local("list_notes", string.Empty, "list_notes");
                return true;
            }

            // 本地审计日志（AI-C6：本地脱敏摘要、可一键清除，不联网不上传）
            if (t == "清理审计日志" || t == "清除审计日志" || t == "清空审计日志" || t == "删除审计日志" ||
                t == "清理审计记录" || t == "清除审计记录" || t == "清理操作记录" || t == "清除操作记录" || t == "清空操作记录")
            {
                match = Local("audit_clear", string.Empty, "audit_clear");
                return true;
            }
            if (t == "查看审计日志" || t == "审计日志" || t == "查看审计" || t == "查看操作记录" ||
                t == "我的操作记录" || t == "查看操作日志")
            {
                match = Local("audit_summary", string.Empty, "audit_summary");
                return true;
            }

            // 附近已加载展品（纯本地只读，不调用/新增工具）
            if (t == "查看附近展品" || t == "附近展品" || t == "附近有什么" || t == "附近有什么展品" ||
                t == "看看附近" || t == "附近有什么可看" || t == "附近有哪些展品")
            {
                match = Local("nearby_exhibits", string.Empty, "nearby_exhibits");
                return true;
            }

            // 展品信息面板（本地命令，复用既有白名单 set_ui，不新增工具/字段）
            if (t.StartsWith("介绍") || t.StartsWith("查看") || t.StartsWith("打开") || t.StartsWith("看看") || t.StartsWith("显示") || t.EndsWith("信息"))
            {
                string infoTarget = AiMainCatalog.FindExhibitIdInText(t, true);
                bool wantsInfo = t.StartsWith("介绍") || t.Contains("信息") || t.StartsWith("看看") || t.StartsWith("显示");
                if (!string.IsNullOrEmpty(infoTarget) && wantsInfo)
                {
                    match = Tool("set_ui", new Dictionary<string, object>
                    {
                        { "panel", "info_panel" }, { "action", "open" }, { "exhibit_id", infoTarget }
                    }, "info_panel_open");
                    return true;
                }
            }

            // 只读查询
            if (t.Contains("任务") || t == "我现在该做什么" || t == "下一步做什么")
            {
                match = Tool("query_task_state", new Dictionary<string, object> { { "include_recent_events", true } }, "query_task");
                return true;
            }
            if (t.Contains("我在哪") || t.Contains("我现在在哪") || t == "当前位置" || t == "位置" || t == "这是什么地方")
            {
                match = Local("where", string.Empty, "where");
                return true;
            }

            // 高亮/帮我找（离线；复用白名单 highlight_object，未找到时本地提示，不猜测目标）
            if (t.Contains("高亮") || t.StartsWith("帮我找") || t.EndsWith("在哪里") || t.EndsWith("在哪"))
            {
                string highlightTarget = ResolveHotspotOrExhibit(t);
                if (!string.IsNullOrEmpty(highlightTarget))
                {
                    match = Tool("highlight_object", new Dictionary<string, object> { { "target_id", highlightTarget }, { "duration_sec", 5d } }, "highlight");
                    return true;
                }
                if (t.Contains("高亮") || t.StartsWith("帮我找"))
                {
                    match = Local("highlight_unknown", "没有找到要提示的展品或位置，请说完整展品名或位置（例如：高亮羽人竞渡纹铜钺、高亮大厅）。", "highlight_unknown");
                    return true;
                }
            }

            // 隐藏/恢复（演示脚本）
            if (t.Contains("隐藏并恢复") || t == "演示隐藏展品" || t == "隐藏展品")
            {
                string id = AiMainCatalog.FindExhibitIdInText(t, true);
                if (!string.IsNullOrEmpty(id))
                    match = Tool("hide_object", new Dictionary<string, object> { { "target_id", id }, { "duration_sec", 10d } }, "hide_exhibit");
                else match = Local("hide_script", "准备隐藏一件已加载的主展品，请确认。", "hide_script");
                return true;
            }
            if (t.Contains("恢复展品") || t.Contains("显示展品") || t == "全部恢复" || t == "恢复显示")
            {
                string id = AiMainCatalog.FindExhibitIdInText(t, true);
                if (!string.IsNullOrEmpty(id))
                    match = Tool("show_object", new Dictionary<string, object> { { "target_id", id } }, "show_exhibit");
                else match = Local("show_hidden", "正在恢复被隐藏的展品。", "show_hidden");
                return true;
            }
            if (t.Contains("隐藏") || t.Contains("显示"))
            {
                string id = AiMainCatalog.FindExhibitIdInText(t, true);
                if (!string.IsNullOrEmpty(id))
                {
                    bool hide = t.Contains("隐藏");
                    match = Tool(hide ? "hide_object" : "show_object",
                        new Dictionary<string, object> { { "target_id", id }, { "duration_sec", 10d } }, hide ? "hide_exhibit" : "show_exhibit");
                    // show_object 没有 duration_sec；上面为 hide 使用
                    if (!hide) match.Args = new Dictionary<string, object> { { "target_id", id } };
                    return true;
                }
            }

            // 移动/传送：兼容“给我传送到…”“请带我去…”等口语前缀，以及“不要去/不要走”这类补充说明
            string mt = t;
            string[] politePrefixes = { "请帮我", "麻烦帮我", "麻烦你", "帮我", "给我", "可以帮我", "能不能", "可以", "请" };
            bool stripped = true;
            while (stripped)
            {
                stripped = false;
                foreach (var pp in politePrefixes)
                {
                    if (mt.StartsWith(pp) && mt.Length > pp.Length)
                    {
                        mt = mt.Substring(pp.Length).TrimStart('，', ',', ' ');
                        stripped = true;
                        break;
                    }
                }
            }
            string moveTarget = null;
            bool teleport = false;
            string[] tpPrefixes = { "传送到", "传送去", "瞬移到", "传送至" };
            foreach (var p in tpPrefixes)
            {
                if (mt.StartsWith(p)) { teleport = true; moveTarget = mt.Substring(p.Length).Trim(); break; }
            }
            if (moveTarget == null)
            {
                string[] mvPrefixes = { "带我去", "移动到", "走到", "前往", "回到", "返回", "去", "到", "上" };
                foreach (var p in mvPrefixes)
                {
                    if (mt.StartsWith(p)) { moveTarget = mt.Substring(p.Length).Trim(); break; }
                }
            }
            if (!string.IsNullOrEmpty(moveTarget))
            {
                // 目标后面常跟逗号补充说明（如“传送到二楼，不要去。”），只取目的地本身
                int cut = moveTarget.IndexOfAny(new[] { '，', ',', '；', ';' });
                if (cut > 0) moveTarget = moveTarget.Substring(0, cut).Trim();
                int notIdx = moveTarget.IndexOf("不要", StringComparison.Ordinal);
                if (notIdx > 0) moveTarget = moveTarget.Substring(0, notIdx).Trim();
                int bieIdx = moveTarget.IndexOf("别走", StringComparison.Ordinal);
                if (bieIdx > 0) moveTarget = moveTarget.Substring(0, bieIdx).Trim();
                moveTarget = moveTarget.TrimEnd('。', '！', '!');
                if (moveTarget.EndsWith("导览")) moveTarget = moveTarget.Substring(0, moveTarget.Length - 2);
                // “去二楼/去一楼”这类只说楼层的说法有歧义（该层多个地点）：不硬猜，交给云端追问；明确“传送到二楼”保留原行为
                if (!teleport && (moveTarget == "二楼" || moveTarget == "二层" || moveTarget == "楼上" || moveTarget == "一楼" || moveTarget == "一层" || moveTarget == "楼下"))
                    return false;
                string id = ResolveHotspotOrExhibit(moveTarget);
                // 解析不了时不把原始口语硬塞成 target_id（那会直接报 UNKNOWN_TARGET），交给云端/Provider 继续理解或澄清。
                if (string.IsNullOrEmpty(id)) return false;
                if (teleport)
                    match = Tool("teleport_to", new Dictionary<string, object> { { "target_id", id }, { "face_target", true } }, "teleport");
                else
                    match = Tool("move_to", new Dictionary<string, object> { { "target_id", id } }, "move_to");
                match.UserExplicit = true;
                return true;
            }

            return false;
        }

        static int MathfClamp(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}