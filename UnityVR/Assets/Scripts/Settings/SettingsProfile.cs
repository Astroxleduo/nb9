using System;
using System.Collections.Generic;

namespace NB9.Settings
{
    [Serializable]
    public class SettingsItem
    {
        public string id;
        public string displayName;
        public string group;
        public string summary;
        public string shortcutLabel;
        public bool defaultEnabled = true;
    }

    /// <summary>
    /// 游戏式设置页面的功能注册表与纯逻辑（离线，不依赖场景/网络）。
    /// 默认全部开启，保持既有功能默认行为不变；设置持久化由 GameSettingsController 写本机 PlayerPrefs。
    /// </summary>
    public static class SettingsProfile
    {
        public const string PrefsPrefix = "NB9.Settings.";
        public const string PrefsSuffix = ".EnabledV1";

        public static readonly string[] SettingsIds =
        {
            "ai_assistant", "ai_voice", "ai_tts",
            "guide", "inspect", "stamps", "quiz", "companion", "screens",
            "atmosphere", "architecture", "gaze_hint",
            "soundscape"
        };

        public static readonly string[] GroupOrder =
        {
            "AI 与语音", "展品体验", "界面与提示", "声音"
        };

        static SettingsItem S(string id, string name, string group, string shortcut, string summary)
        {
            return new SettingsItem
            {
                id = id,
                displayName = name,
                group = group,
                summary = summary,
                shortcutLabel = shortcut,
                defaultEnabled = true
            };
        }

        public static SettingsItem[] BuildDefault()
        {
            return new[]
            {
                S("ai_assistant", "AI 语音助手", "AI 与语音", "F2",
                    "助手面板、文本/语音对话与虚拟截图提问；关闭后面板快捷键与语音入口静默。"),
                S("ai_voice", "语音输入（麦克风）", "AI 与语音", "长按 Y / 面板内语音按钮",
                    "麦克风录音与云端语音识别；关闭后不录音、不上传语音，仍可用文字输入和听取播报。"),
                S("ai_tts", "语音播报（TTS）", "AI 与语音", "右轮盘「停止语音」/ 播报条",
                    "AI 回复与讲解的语音朗读；关闭后保持安静，仍可正常文字/语音提问（只关播报、不关麦克风）。"),
                S("guide", "展品语音导览", "展品体验", "E 信息卡内播放",
                    "32 件主展品语音导览；关闭后停止当前导览并拒绝播放新导览。"),
                S("inspect", "放大观察", "展品体验", "E / 信息卡",
                    "展品放大观察与转台操作；关闭后不进入观察模式。"),
                S("stamps", "数字印章 / 服务临展", "展品体验", "J",
                    "数字印章收集、服务与临展占位、观展复盘面板。"),
                S("quiz", "问答闯关", "展品体验", "K",
                    "离线文物问答闯关与本地最佳成绩面板。"),
                S("companion", "虚拟观展搭子", "展品体验", "G",
                    "离线观展陪伴、主动建议与换一条建议面板。"),
                S("screens", "电子屏", "展品体验", "自动",
                    "电子屏配置加载与媒体显示；关闭后隐藏运行时屏幕并停止视频（不删除场景对象）。"),
                S("atmosphere", "情绪氛围", "界面与提示", "O",
                    "安静/亲子/长者/雨天/黄昏/讲解等氛围模式面板；关闭后快捷键静默。"),
                S("architecture", "建筑特色拆解", "界面与提示", "U",
                    "瓦爿墙/光影/屋顶花园/博物馆形体分层示意面板；关闭后收起模型。"),
                S("gaze_hint", "注视提示", "界面与提示", "自动",
                    "桌面底部注视提示与本地注视问答；关闭后保持目标解析供显式命令使用，但不显示提示。"),
                S("soundscape", "空间音效与声景", "声音", "I",
                    "6 个合成声景主题；关闭后停止环境音并拒绝快捷键与语音开关。")
            };
        }

        public static string NormalizeId(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string t = raw.Trim().ToLowerInvariant().Replace(" ", string.Empty);
            if (t.Length == 0) return string.Empty;
            if (t == "ai_assistant" || t == "ai" || t == "assistant" || t == "助手" || t == "语音助手" || t == "ai助手" || t == "ai语音助手" || t == "助手面板" || t == "智能助手") return "ai_assistant";
            if (t == "ai_voice" || t == "voice" || t == "语音" || t == "语音输入" || t == "语音识别" || t == "麦克风" || t == "语音对话") return "ai_voice";
            if (t == "ai_tts" || t == "tts" || t == "语音播报" || t == "朗读" || t == "播报" || t == "语音输出") return "ai_tts";
            if (t == "guide" || t == "导览" || t == "展品导览" || t == "语音导览" || t == "展品语音导览") return "guide";
            if (t == "inspect" || t == "观察" || t == "放大观察" || t == "观察模式") return "inspect";
            if (t == "stamps" || t == "stamp" || t == "印章" || t == "数字印章" || t == "服务临展" || t == "观展复盘") return "stamps";
            if (t == "quiz" || t == "问答" || t == "问答闯关" || t == "闯关" || t == "答题") return "quiz";
            if (t == "companion" || t == "搭子" || t == "观展搭子" || t == "虚拟观展搭子") return "companion";
            if (t == "screens" || t == "screen" || t == "电子屏" || t == "屏幕" || t == "电子屏媒体") return "screens";
            if (t == "atmosphere" || t == "氛围" || t == "氛围模式" || t == "情绪氛围") return "atmosphere";
            if (t == "architecture" || t == "建筑" || t == "建筑拆解" || t == "建筑特色" || t == "建筑可视化" || t == "建筑特色拆解") return "architecture";
            if (t == "gaze_hint" || t == "gaze" || t == "注视提示" || t == "凝视提示" || t == "注视问答") return "gaze_hint";
            if (t == "soundscape" || t == "audio" || t == "空间音效" || t == "声景" || t == "环境音" || t == "空间音效与声景") return "soundscape";
            return string.Empty;
        }

        public static bool TryGet(string idOrAlias, out SettingsItem item)
        {
            item = null;
            string id = NormalizeId(idOrAlias);
            if (string.IsNullOrEmpty(id)) return false;
            SettingsItem[] all = BuildDefault();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].id == id) { item = all[i]; return true; }
            }
            return false;
        }

        public static bool TryParse(string idOrAlias, out SettingsItem item)
        {
            return TryGet(idOrAlias, out item);
        }

        public static string PrefsKey(string idOrAlias)
        {
            string id = NormalizeId(idOrAlias);
            if (string.IsNullOrEmpty(id)) return string.Empty;
            return PrefsPrefix + id + PrefsSuffix;
        }

        /// <summary>把 PlayerPrefs 整数转为开关值：1=开，0=关，其他异常值回退默认值（默认开启）。</summary>
        public static bool DecodePrefsEnabled(int raw, bool defaultEnabled)
        {
            if (raw == 0) return false;
            if (raw == 1) return true;
            return defaultEnabled;
        }

        public static string[] GroupNames()
        {
            SettingsItem[] all = BuildDefault();
            List<string> groups = new List<string>(GroupOrder.Length);
            for (int i = 0; i < GroupOrder.Length; i++)
            {
                for (int j = 0; j < all.Length; j++)
                {
                    if (all[j] != null && all[j].group == GroupOrder[i])
                    {
                        groups.Add(GroupOrder[i]);
                        break;
                    }
                }
            }
            return groups.ToArray();
        }

        public static List<SettingsItem> GetGroup(string group)
        {
            List<SettingsItem> list = new List<SettingsItem>();
            SettingsItem[] all = BuildDefault();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].group == group) list.Add(all[i]);
            }
            return list;
        }

        public static bool Validate(SettingsItem item, out string error)
        {
            error = null;
            if (item == null) { error = "null_item"; return false; }
            if (string.IsNullOrEmpty(item.id)) { error = "missing_id"; return false; }
            for (int i = 0; i < item.id.Length; i++)
            {
                char c = item.id[i];
                if (!((c >= 'a' && c <= 'z') || c == '_')) { error = "invalid_id_chars"; return false; }
            }
            if (string.IsNullOrEmpty(item.displayName)) { error = "missing_name"; return false; }
            if (string.IsNullOrEmpty(item.group)) { error = "missing_group"; return false; }
            if (string.IsNullOrEmpty(item.summary)) { error = "missing_summary"; return false; }
            if (string.IsNullOrEmpty(item.shortcutLabel)) { error = "missing_shortcut"; return false; }
            if (!item.defaultEnabled) { error = "default_must_be_enabled"; return false; }
            bool knownGroup = false;
            for (int i = 0; i < GroupOrder.Length; i++) { if (GroupOrder[i] == item.group) { knownGroup = true; break; } }
            if (!knownGroup) { error = "unknown_group"; return false; }
            return true;
        }

        public static bool ValidateAll(out string error)
        {
            error = null;
            SettingsItem[] all = BuildDefault();
            if (all.Length != SettingsIds.Length) { error = "settings_count_mismatch"; return false; }
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < all.Length; i++)
            {
                string e;
                if (!Validate(all[i], out e)) { error = (all[i] != null ? all[i].id : "null") + ":" + e; return false; }
                if (all[i].id != SettingsIds[i]) { error = "settings_order_mismatch"; return false; }
                if (!seen.Add(all[i].id)) { error = "duplicate_id:" + all[i].id; return false; }
            }
            return true;
        }

        /// <summary>
        /// 设置相关语音/文本命令：open/close/reset/set_enabled。
        /// 只识别明确整句，不劫持“安静模式/只看讲解/声音小一点/打开搭子/关闭导览”等既有命令。
        /// </summary>
        public static bool MatchCommand(string rawText, out string action, out string featureId, out bool enabled)
        {
            action = string.Empty;
            featureId = string.Empty;
            enabled = false;
            if (string.IsNullOrEmpty(rawText)) return false;
            string t = rawText.Trim().Trim('。', '！', '!', '?', '？', '，', ',').ToLowerInvariant().Replace(" ", string.Empty);
            if (t.Length == 0) return false;

            if (t == "打开设置" || t == "显示设置" || t == "设置页面" || t == "打开设置页面" || t == "进入设置" || t == "设置面板" || t == "打开设置面板")
            {
                action = "open";
                return true;
            }
            if (t == "关闭设置" || t == "收起设置" || t == "关闭设置页面" || t == "退出设置" || t == "关闭设置面板")
            {
                action = "close";
                return true;
            }
            if (t == "恢复默认设置" || t == "重置设置" || t == "重置所有设置" || t == "设置恢复默认")
            {
                action = "reset";
                return true;
            }

            string id = string.Empty;
            bool on = false;
            if (t == "关闭语音助手" || t == "关闭ai助手" || t == "关闭助手") { id = "ai_assistant"; on = false; }
            else if (t == "打开语音助手" || t == "开启语音助手" || t == "打开ai助手" || t == "开启ai助手") { id = "ai_assistant"; on = true; }
            else if (t == "关闭语音播报" || t == "关闭tts" || t == "关闭播报" || t == "关闭朗读") { id = "ai_tts"; on = false; }
            else if (t == "打开语音播报" || t == "开启语音播报" || t == "打开tts" || t == "打开播报" || t == "开启朗读") { id = "ai_tts"; on = true; }
            else if (t == "关闭语音输入" || t == "关闭语音识别" || t == "关闭麦克风") { id = "ai_voice"; on = false; }
            else if (t == "打开语音输入" || t == "开启语音输入" || t == "打开语音识别" || t == "打开麦克风") { id = "ai_voice"; on = true; }
            else if (t == "关闭数字印章" || t == "关闭印章") { id = "stamps"; on = false; }
            else if (t == "打开数字印章" || t == "开启数字印章" || t == "打开印章") { id = "stamps"; on = true; }
            else if (t == "关闭问答闯关" || t == "关闭闯关") { id = "quiz"; on = false; }
            else if (t == "打开问答闯关" || t == "开启问答闯关" || t == "打开闯关") { id = "quiz"; on = true; }
            else if (t == "关闭电子屏" || t == "关闭屏幕") { id = "screens"; on = false; }
            else if (t == "打开电子屏" || t == "开启电子屏" || t == "打开屏幕") { id = "screens"; on = true; }
            else if (t == "关闭注视提示" || t == "关闭凝视提示") { id = "gaze_hint"; on = false; }
            else if (t == "打开注视提示" || t == "开启注视提示") { id = "gaze_hint"; on = true; }
            else if (t == "关闭放大观察" || t == "关闭观察模式") { id = "inspect"; on = false; }
            else if (t == "打开放大观察" || t == "开启观察模式") { id = "inspect"; on = true; }

            if (!string.IsNullOrEmpty(id))
            {
                action = "set_enabled";
                featureId = id;
                enabled = on;
                return true;
            }
            return false;
        }
    }
}