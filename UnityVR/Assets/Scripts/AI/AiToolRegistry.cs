using System;
using System.Collections.Generic;

namespace NB9.AI
{
    public static class AiErrorCodes
    {
        public const string Ok = "OK";
        public const string UnknownTool = "UNKNOWN_TOOL";
        public const string UnknownField = "UNKNOWN_FIELD";
        public const string InvalidArgument = "INVALID_ARGUMENT";
        public const string ConfirmationRequired = "CONFIRMATION_REQUIRED";
        public const string ConfirmationExpired = "CONFIRMATION_EXPIRED";
        public const string UnknownTarget = "UNKNOWN_TARGET";
        public const string TargetNotLoaded = "TARGET_NOT_LOADED";
        public const string TargetUnreachable = "TARGET_UNREACHABLE";
        public const string OutOfBounds = "OUT_OF_BOUNDS";
        public const string MovementBlocked = "MOVEMENT_BLOCKED";
        public const string MovementInterrupted = "MOVEMENT_INTERRUPTED";
        public const string TeleportBlocked = "TELEPORT_BLOCKED";
        public const string TeleportFailed = "TELEPORT_FAILED";
        public const string TurnBlocked = "TURN_BLOCKED";
        public const string ForbiddenTarget = "FORBIDDEN_TARGET";
        public const string RestoreFailed = "RESTORE_FAILED";
        public const string ExhibitNotFound = "EXHIBIT_NOT_FOUND";
        public const string ExhibitNotMain = "EXHIBIT_NOT_MAIN";
        public const string AudioNotAvailable = "AUDIO_NOT_AVAILABLE";
        public const string GuideActionBlocked = "GUIDE_ACTION_BLOCKED";
        public const string SceneNotAllowed = "SCENE_NOT_ALLOWED";
        public const string SceneSwitchBusy = "SCENE_SWITCH_BUSY";
        public const string AnimationUnavailable = "ANIMATION_UNAVAILABLE";
        public const string TargetNotActive = "TARGET_NOT_ACTIVE";
        public const string NoteLimitReached = "NOTE_LIMIT_REACHED";
        public const string SaveFailed = "SAVE_FAILED";
        public const string UiBlocked = "UI_BLOCKED";
        public const string UiActionFailed = "UI_ACTION_FAILED";
        public const string MenuBlocked = "MENU_BLOCKED";
        public const string MenuUnavailable = "MENU_UNAVAILABLE";
        public const string MenuActionFailed = "MENU_ACTION_FAILED";
        public const string HallNotFound = "HALL_NOT_FOUND";
        public const string HallUnavailable = "HALL_UNAVAILABLE";
        public const string HallSwitchBusy = "HALL_SWITCH_BUSY";
        public const string HallSwitchFailed = "HALL_SWITCH_FAILED";
        public const string HallNoGroups = "HALL_NO_GROUPS";
        public const string GroupNotFound = "GROUP_NOT_FOUND";
        public const string LightingUnavailable = "LIGHTING_UNAVAILABLE";
        public const string EnvironmentUnavailable = "ENVIRONMENT_UNAVAILABLE";
        public const string StateUnavailable = "STATE_UNAVAILABLE";
        public const string Timeout = "TIMEOUT";
    }

    /// <summary>
    /// 白名单工具定义与参数 Schema 校验（与 docs/runtime-ai-tools.json tools_version 1.0 对齐）。
    /// LLM/Mock 文本不能绕过这里；未知工具、未知字段、超范围参数一律拒绝。
    /// </summary>
    public static class AiToolRegistry
    {
        public const string ToolsVersion = "1.0";

        public static readonly string[] ToolNames =
        {
            "move_to", "teleport_to", "stop_move", "turn", "highlight_object", "hide_object",
            "show_object", "set_ui", "open_menu", "set_light", "set_environment", "play_guide",
            "switch_scene", "trigger_animation", "save_note", "query_task_state", "switch_hall", "switch_hall_group"
        };

        static readonly Dictionary<string, string[]> AllowedArgs = new Dictionary<string, string[]>
        {
            { "move_to", new[] { "target_id" } },
            { "teleport_to", new[] { "target_id", "face_target" } },
            { "stop_move", new string[0] },
            { "turn", new[] { "yaw_delta_deg", "pitch_delta_deg", "snap" } },
            { "highlight_object", new[] { "target_id", "duration_sec" } },
            { "hide_object", new[] { "target_id", "duration_sec" } },
            { "show_object", new[] { "target_id" } },
            { "set_ui", new[] { "panel", "action", "exhibit_id" } },
            { "open_menu", new[] { "action" } },
            { "set_light", new[] { "preset", "brightness" } },
            { "set_environment", new[] { "preset" } },
            { "play_guide", new[] { "exhibit_id", "action" } },
            { "switch_scene", new[] { "scene_id" } },
            { "trigger_animation", new[] { "animation_id", "exhibit_id" } },
            { "save_note", new[] { "text", "anchor_type", "anchor_id" } },
            { "query_task_state", new[] { "include_recent_events" } },
            { "switch_hall", new[] { "hall_id" } },
            { "switch_hall_group", new[] { "hall_id", "group_id", "action" } }
        };

        static readonly Dictionary<string, string> RiskLevels = new Dictionary<string, string>
        {
            { "move_to", "medium" }, { "teleport_to", "medium" }, { "stop_move", "low" }, { "turn", "low" },
            { "highlight_object", "low" }, { "hide_object", "medium" }, { "show_object", "low" }, { "set_ui", "medium" },
            { "open_menu", "low" }, { "set_light", "medium" }, { "set_environment", "low" }, { "play_guide", "low" },
            { "switch_scene", "high" }, { "trigger_animation", "low" }, { "save_note", "low" }, { "query_task_state", "low" },
            { "switch_hall", "medium" },
            { "switch_hall_group", "medium" }
        };

        static readonly Dictionary<string, string[]> AuditFields = new Dictionary<string, string[]>
        {
            { "move_to", new[] { "target_id", "distance_m", "confirmed_by_user", "interrupted_by" } },
            { "teleport_to", new[] { "target_id", "distance_m", "confirmed_by_user", "from", "to" } },
            { "stop_move", new[] { "stopped", "cancelled_tool_call_id" } },
            { "turn", new[] { "yaw_delta_deg", "pitch_delta_deg", "snap" } },
            { "highlight_object", new[] { "target_id", "duration_sec" } },
            { "hide_object", new[] { "target_id", "group", "duration_sec", "confirmed_by_user" } },
            { "show_object", new[] { "target_id", "restored" } },
            { "set_ui", new[] { "panel", "action", "exhibit_id", "previous_state" } },
            { "open_menu", new[] { "action", "was_open" } },
            { "set_light", new[] { "preset", "brightness", "previous_preset" } },
            { "set_environment", new[] { "preset", "previous_preset" } },
            { "play_guide", new[] { "exhibit_id", "action", "previous_guide_state", "result_state" } },
            { "switch_scene", new[] { "scene_id", "confirmed_by_user", "previous_scene" } },
            { "trigger_animation", new[] { "animation_id", "exhibit_id", "applied" } },
            { "save_note", new[] { "note_id", "anchor_type", "anchor_id", "text_length" } },
            { "query_task_state", new[] { "include_recent_events", "result_schema_version" } },
            { "switch_hall", new[] { "hall_id", "previous_hall_id" } },
            { "switch_hall_group", new[] { "hall_id", "group_id", "previous_group_id", "action" } }
        };

        public static bool IsKnown(string tool) { return !string.IsNullOrEmpty(tool) && AllowedArgs.ContainsKey(tool); }
        public static string GetRiskLevel(string tool)
        {
            string r;
            return !string.IsNullOrEmpty(tool) && RiskLevels.TryGetValue(tool, out r) ? r : "unknown";
        }
        public static string[] GetAuditFields(string tool)
        {
            string[] f;
            return !string.IsNullOrEmpty(tool) && AuditFields.TryGetValue(tool, out f) ? f : new string[0];
        }
        public static bool RequiresConfirmation(string tool, Dictionary<string, object> args)
        {
            if (tool == "switch_scene") return true;
            if (tool == "hide_object")
            {
                // 主展品必须确认；扩展展品允许直接执行。实际分组在 Dispatcher 里按加载信息复核。
                string target = AiJson.GetString(args, "target_id", string.Empty);
                if (AiMainCatalog.IsMain(target)) return true;
                return false;
            }
            return false;
        }

        /// <summary>校验工具名、未知字段、必填/类型/范围/枚举；返回 null 表示通过，否则返回错误码。</summary>
        public static string Validate(string tool, Dictionary<string, object> args, out string message)
        {
            message = string.Empty;
            if (args == null) args = new Dictionary<string, object>();
            if (!IsKnown(tool))
            {
                message = "未知工具：" + (tool ?? "(null)");
                return AiErrorCodes.UnknownTool;
            }
            string[] allowed = AllowedArgs[tool];
            foreach (var kv in args)
            {
                bool ok = false;
                for (int i = 0; i < allowed.Length; i++) if (allowed[i] == kv.Key) { ok = true; break; }
                if (!ok)
                {
                    message = "工具 " + tool + " 不允许字段：" + kv.Key;
                    return AiErrorCodes.UnknownField;
                }
            }
            switch (tool)
            {
                case "move_to":
                    return RequireString(args, "target_id", 1, 80, out message);
                case "teleport_to":
                {
                    string e = RequireString(args, "target_id", 1, 80, out message);
                    if (e != null) return e;
                    if (args.ContainsKey("face_target") && !(args["face_target"] is bool)) { message = "face_target 必须是布尔值"; return AiErrorCodes.InvalidArgument; }
                    return null;
                }
                case "stop_move":
                    return null;
                case "turn":
                {
                    double? yaw = AiJson.GetNumber(args, "yaw_delta_deg");
                    if (yaw == null) { message = "缺少 yaw_delta_deg 或类型错误"; return AiErrorCodes.InvalidArgument; }
                    if (yaw.Value < -180d || yaw.Value > 180d) { message = "yaw_delta_deg 超出 [-180,180]"; return AiErrorCodes.InvalidArgument; }
                    if (args.ContainsKey("pitch_delta_deg"))
                    {
                        double? p = AiJson.GetNumber(args, "pitch_delta_deg");
                        if (p == null || p.Value < -30d || p.Value > 30d) { message = "pitch_delta_deg 超出 [-30,30]"; return AiErrorCodes.InvalidArgument; }
                    }
                    if (args.ContainsKey("snap") && !(args["snap"] is bool)) { message = "snap 必须是布尔值"; return AiErrorCodes.InvalidArgument; }
                    return null;
                }
                case "highlight_object":
                {
                    string e = RequireString(args, "target_id", 1, 80, out message);
                    if (e != null) return e;
                    if (args.ContainsKey("duration_sec"))
                    {
                        double? d = AiJson.GetNumber(args, "duration_sec");
                        if (d == null || d.Value < 1d || d.Value > 10d) { message = "duration_sec 超出 [1,10]"; return AiErrorCodes.InvalidArgument; }
                    }
                    return null;
                }
                case "hide_object":
                {
                    string e = RequireString(args, "target_id", 1, 80, out message);
                    if (e != null) return e;
                    if (args.ContainsKey("duration_sec"))
                    {
                        double? d = AiJson.GetNumber(args, "duration_sec");
                        if (d == null || d.Value < 1d || d.Value > 30d) { message = "duration_sec 超出 [1,30]"; return AiErrorCodes.InvalidArgument; }
                    }
                    return null;
                }
                case "show_object":
                    return RequireString(args, "target_id", 1, 80, out message);
                case "set_ui":
                {
                    string panel = AiJson.GetString(args, "panel", null);
                    string action = AiJson.GetString(args, "action", null);
                    if (panel != "info_panel" && panel != "inspect" && panel != "guide_panel" && panel != "ai_panel" && panel != "scene_menu")
                    { message = "panel 不在白名单枚举"; return AiErrorCodes.InvalidArgument; }
                    if (action != "open" && action != "close" && action != "toggle")
                    { message = "action 不在枚举 [open,close,toggle]"; return AiErrorCodes.InvalidArgument; }
                    if (args.ContainsKey("exhibit_id")) return RequireString(args, "exhibit_id", 0, 80, out message);
                    return null;
                }
                case "open_menu":
                {
                    string action = AiJson.GetString(args, "action", null);
                    if (action != "open" && action != "close") { message = "action 必须为 open/close"; return AiErrorCodes.InvalidArgument; }
                    return null;
                }
                case "set_light":
                {
                    bool hasPreset = args.ContainsKey("preset");
                    bool hasBrightness = args.ContainsKey("brightness");
                    if (!hasPreset && !hasBrightness) { message = "preset 与 brightness 至少提供一个"; return AiErrorCodes.InvalidArgument; }
                    if (hasPreset)
                    {
                        string p = AiJson.GetString(args, "preset", null);
                        if (p != "default" && p != "bright" && p != "dim" && p != "warm_inspect") { message = "preset 不在白名单"; return AiErrorCodes.InvalidArgument; }
                    }
                    if (hasBrightness)
                    {
                        double? b = AiJson.GetNumber(args, "brightness");
                        if (b == null || b.Value < 0.5d || b.Value > 1.2d) { message = "brightness 超出 [0.5,1.2]"; return AiErrorCodes.InvalidArgument; }
                    }
                    return null;
                }
                case "set_environment":
                {
                    string p = AiJson.GetString(args, "preset", null);
                    if (p != "default" && p != "museum_day" && p != "museum_evening") { message = "preset 不在白名单"; return AiErrorCodes.InvalidArgument; }
                    return null;
                }
                case "play_guide":
                {
                    string e = RequireString(args, "exhibit_id", 1, 80, out message);
                    if (e != null) return e;
                    string action = AiJson.GetString(args, "action", null);
                    if (action != "play" && action != "pause" && action != "resume" && action != "stop" && action != "replay")
                    { message = "action 不在枚举"; return AiErrorCodes.InvalidArgument; }
                    return null;
                }
                case "switch_scene":
                {
                    string e = RequireString(args, "scene_id", 1, 80, out message);
                    if (e != null) return e;
                    string sid = AiJson.GetString(args, "scene_id", null);
                    if (sid != "SampleScene") { message = "场景不在白名单: " + sid; return AiErrorCodes.SceneNotAllowed; }
                    return null;
                }
                case "trigger_animation":
                {
                    string anim = AiJson.GetString(args, "animation_id", null);
                    if (anim != "inspect_reset" && anim != "inspect_auto_rotate_toggle" && anim != "disassembly_reset")
                    { message = "animation_id 不在枚举"; return AiErrorCodes.InvalidArgument; }
                    if (args.ContainsKey("exhibit_id")) return RequireString(args, "exhibit_id", 0, 80, out message);
                    return null;
                }
                case "save_note":
                {
                    string text = AiJson.GetString(args, "text", null);
                    if (string.IsNullOrEmpty(text)) { message = "text 不能为空"; return AiErrorCodes.InvalidArgument; }
                    if (text.Trim().Length < 1 || text.Trim().Length > 500) { message = "text 去除首尾空白后须为 1–500 字"; return AiErrorCodes.InvalidArgument; }
                    if (args.ContainsKey("anchor_type"))
                    {
                        string at = AiJson.GetString(args, "anchor_type", null);
                        if (at != "exhibit" && at != "position" && at != "session") { message = "anchor_type 非法"; return AiErrorCodes.InvalidArgument; }
                    }
                    if (args.ContainsKey("anchor_id")) return RequireString(args, "anchor_id", 0, 80, out message);
                    return null;
                }
                case "query_task_state":
                    if (args.ContainsKey("include_recent_events") && !(args["include_recent_events"] is bool)) { message = "include_recent_events 必须是布尔值"; return AiErrorCodes.InvalidArgument; }
                    return null;
                case "switch_hall":
                    return RequireString(args, "hall_id", 1, 40, out message);
                case "switch_hall_group":
                {
                    if (args.ContainsKey("hall_id"))
                    {
                        string e = RequireString(args, "hall_id", 1, 40, out message);
                        if (e != null) return e;
                    }
                    bool hasGroup = args.ContainsKey("group_id");
                    bool hasAction = args.ContainsKey("action");
                    if (hasGroup == hasAction)
                    {
                        message = "group_id 与 action 必须且只能提供一个";
                        return AiErrorCodes.InvalidArgument;
                    }
                    if (hasGroup) return RequireString(args, "group_id", 1, 60, out message);
                    string action = AiJson.GetString(args, "action", null);
                    if (action != "next" && action != "prev")
                    {
                        message = "action 必须是 next 或 prev";
                        return AiErrorCodes.InvalidArgument;
                    }
                    return null;
                }
            }
            return null;
        }

        static string RequireString(Dictionary<string, object> args, string key, int minLen, int maxLen, out string message)
        {
            message = string.Empty;
            object v;
            if (!args.TryGetValue(key, out v) || !(v is string))
            {
                message = "缺少字符串字段 " + key;
                return AiErrorCodes.InvalidArgument;
            }
            string s = (string)v;
            if (s.Length < minLen || s.Length > maxLen)
            {
                message = key + " 长度超出 [" + minLen + "," + maxLen + "]";
                return AiErrorCodes.InvalidArgument;
            }
            return null;
        }
    }
}