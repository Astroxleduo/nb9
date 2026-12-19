using System;
using System.Globalization;
using NB9.AI;

namespace NB9.Motion
{
    public enum MotionKind
    {
        None = 0,
        MoveTo = 1,
        TeleportTo = 2,
        RelativeMove = 3,
        Turn = 4,
        Stop = 5
    }

    /// <summary>确定性语音/文本移动指令（纯数据，不依赖场景/网络）。</summary>
    public class MotionCommand
    {
        public MotionKind Kind = MotionKind.None;
        public string TargetId = string.Empty;
        public string TargetName = string.Empty;
        /// <summary>forward / back / left / right</summary>
        public string Direction = string.Empty;
        public float DistanceMeters;
        public float YawDeltaDegrees;
        public bool RequiresConfirmation;
        public string RawText = string.Empty;
        public string Error = string.Empty;
    }

    /// <summary>
    /// 移动指令解析与安全校验：
    /// - 去/走到/前往/带我去/传送到/瞬移到 + 展品或热点名；
    /// - 前进/后退/向左/向右 N 米（无数字默认 1.5m，单次 0.2–5m，超限拒绝）；
    /// - 左转/右转 N 度（无数字默认 30°，单次 1–90°，超限拒绝）；
    /// - 停/停下/别动/取消导航等立即停止。
    /// 仅做离线解析；运行时的边界/碰撞/模态检查与执行在 VoiceMotionController。
    /// </summary>
    public static class MotionCommandParser
    {
        public const float DefaultStepMeters = 1.5f;
        public const float MinStepMeters = 0.2f;
        public const float MaxStepMeters = 5f;
        public const float DefaultTurnDegrees = 30f;
        public const float MinTurnDegrees = 1f;
        public const float MaxTurnDegrees = 90f;

        static readonly string[] StopPhrases =
        {
            "停", "停下", "停止", "停止移动", "停止前进", "停止行走", "停止导航", "停下脚步",
            "别动", "不要动", "停一下", "取消移动", "取消导航", "停住"
        };

        static readonly string[] TeleportPrefixes = { "传送到", "传送去", "瞬移到", "传送至" };
        static readonly string[] MovePrefixes = { "带我去", "移动到", "走到", "前往", "回到", "返回", "去", "到" };

        static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text.Trim().Trim('。', '！', '!', '?', '？', '，', ',', ' ', '\n', '\r', '\t');
        }

        public static bool IsRelativeMoveText(string rawText)
        {
            string t = Clean(rawText);
            if (t.Length == 0 || t.Contains("转")) return false;
            return DetectDirection(t) != null;
        }

        static string DetectDirection(string t)
        {
            if (t.Contains("左转") || t.Contains("右转") || t.Contains("转")) return null;
            if (t.StartsWith("前进") || t.StartsWith("向前") || t.StartsWith("往前") || t.StartsWith("往前走")) return "forward";
            if (t.StartsWith("后退") || t.StartsWith("向后") || t.StartsWith("往后") || t.StartsWith("往后走")) return "back";
            if (t.Contains("向左走") || t.Contains("向左移动") || t.Contains("向左") || t.Contains("往左") || t.StartsWith("左移")) return "left";
            if (t.Contains("向右走") || t.Contains("向右移动") || t.Contains("向右") || t.Contains("往右") || t.StartsWith("右移")) return "right";
            return null;
        }

        /// <summary>
        /// 解析移动指令。成功返回 true；失败时 cmd 仍会带上 Kind 与 Error 便于上层给用户明确反馈。
        /// targetResolver：把展品/热点名解析成白名单 id；默认仅解析主展品名。
        /// </summary>
        public static bool TryParse(string rawText, out MotionCommand cmd, Func<string, string> targetResolver = null)
        {
            cmd = new MotionCommand { RawText = Clean(rawText) };
            string t = cmd.RawText;
            if (t.Length == 0)
            {
                cmd.Error = "empty_text";
                return false;
            }

            // 1) 停止（含“停止导览”时不当作移动指令，交给导览分支）
            for (int i = 0; i < StopPhrases.Length; i++)
            {
                if (t == StopPhrases[i] && !t.Contains("导览"))
                {
                    cmd.Kind = MotionKind.Stop;
                    return true;
                }
            }

            // 2) 转向（先于相对移动，避免“向左转”被当作“向左”）
            bool hasTurn = t.Contains("左转") || t.Contains("向左转") || t.Contains("右转") || t.Contains("向右转");
            if (hasTurn)
            {
                cmd.Kind = MotionKind.Turn;
                bool left = t.Contains("左转") || t.Contains("向左转");
                float deg;
                if (!TryExtractNumber(t, out deg)) deg = DefaultTurnDegrees;
                cmd.YawDeltaDegrees = left ? -deg : deg;
                if (float.IsNaN(deg) || float.IsInfinity(deg) || deg < MinTurnDegrees || deg > MaxTurnDegrees)
                {
                    cmd.Error = "turn_out_of_range";
                    return false;
                }
                return true;
            }

            // 3) 相对位移：前进/后退/向左/向右 N 米
            string dir = DetectDirection(t);
            if (!string.IsNullOrEmpty(dir))
            {
                cmd.Kind = MotionKind.RelativeMove;
                cmd.Direction = dir;
                float dist;
                if (!TryExtractNumber(t, out dist)) dist = DefaultStepMeters;
                cmd.DistanceMeters = dist;
                if (float.IsNaN(dist) || float.IsInfinity(dist) || dist < MinStepMeters || dist > MaxStepMeters)
                {
                    cmd.Error = "distance_out_of_range";
                    return false;
                }
                return true;
            }

            // 4) 目标移动/传送：前缀 + 展品/热点名
            string prefix = null;
            bool teleport = false;
            for (int i = 0; i < TeleportPrefixes.Length; i++)
            {
                if (t.StartsWith(TeleportPrefixes[i])) { prefix = TeleportPrefixes[i]; teleport = true; break; }
            }
            if (prefix == null)
            {
                for (int i = 0; i < MovePrefixes.Length; i++)
                {
                    if (t.StartsWith(MovePrefixes[i])) { prefix = MovePrefixes[i]; break; }
                }
            }
            if (prefix != null)
            {
                cmd.Kind = teleport ? MotionKind.TeleportTo : MotionKind.MoveTo;
                cmd.RequiresConfirmation = teleport;
                string name = t.Substring(prefix.Length).Trim().TrimEnd('。', '！', '!');
                if (name.EndsWith("导览")) name = name.Substring(0, name.Length - 2).Trim();
                cmd.TargetName = name;
                if (name.Length == 0)
                {
                    cmd.Error = "empty_target";
                    return false;
                }
                string id = targetResolver != null ? targetResolver(name) : AiMainCatalog.FindExhibitIdInText(name, true);
                if (string.IsNullOrEmpty(id))
                {
                    cmd.Error = "unknown_target";
                    return false;
                }
                cmd.TargetId = id;
                return true;
            }

            cmd.Error = "unrecognized";
            return false;
        }

        public static string BuildErrorReply(MotionCommand cmd)
        {
            string err = cmd != null ? cmd.Error : null;
            if (err == "distance_out_of_range")
                return "单次移动距离需在 0.2–5 米之间，请说“前进 2 米”这类短距离指令。";
            if (err == "turn_out_of_range")
                return "单次转向需在 1–90 度之间，请分步转向（例如“左转 30 度”）。";
            if (err == "empty_target")
                return "请说明要去的展品或位置，例如“去大厅”或“走到羽人竞渡纹铜钺”。";
            if (err == "unknown_target")
                return "没有找到对应的展品或位置，请说完整名称（例如：去大厅、走到羽人竞渡纹铜钺）。";
            return "无法识别移动指令，可说：前进 2 米 / 后退 1 米 / 左转 30 度 / 去大厅 / 停下。";
        }

        public static string DirectionVerb(string direction)
        {
            switch (direction)
            {
                case "forward": return "前进";
                case "back": return "后退";
                case "left": return "向左移动";
                case "right": return "向右移动";
                default: return "移动";
            }
        }

        static bool TryExtractNumber(string text, out float value)
        {
            value = 0f;
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c < '0' || c > '9') continue;
                int start = i;
                while (i < text.Length && ((text[i] >= '0' && text[i] <= '9') || text[i] == '.')) i++;
                string token = text.Substring(start, i - start);
                float parsed;
                if (float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                {
                    value = parsed;
                    return true;
                }
                return false;
            }
            // 常见中文数字兜底
            for (int i = 0; i < text.Length; i++)
            {
                switch (text[i])
                {
                    case '半': value = 0.5f; return true;
                    case '一': value = 1f; return true;
                    case '两': value = 2f; return true;
                    case '二': value = 2f; return true;
                    case '三': value = 3f; return true;
                    case '四': value = 4f; return true;
                    case '五': value = 5f; return true;
                    case '六': value = 6f; return true;
                    case '七': value = 7f; return true;
                    case '八': value = 8f; return true;
                    case '九': value = 9f; return true;
                    case '十': value = 10f; return true;
                }
            }
            return false;
        }
    }

    /// <summary>分段移动的确定性状态机（纯模型，可在 Editor 探针直接测试）。</summary>
    public class MotionStepState
    {
        public int TotalSegments { get; private set; }
        public int CompletedSegments { get; private set; }
        public bool IsMoving { get; private set; }
        public bool IsFinished { get; private set; }
        public string StopReason { get; private set; } = string.Empty;

        public bool Begin(int totalSegments)
        {
            if (totalSegments <= 0) return false;
            TotalSegments = totalSegments;
            CompletedSegments = 0;
            IsMoving = true;
            IsFinished = false;
            StopReason = string.Empty;
            return true;
        }

        public bool CompleteSegment()
        {
            if (!IsMoving || TotalSegments <= 0) return false;
            CompletedSegments = Math.Min(TotalSegments, CompletedSegments + 1);
            if (CompletedSegments >= TotalSegments)
            {
                IsMoving = false;
                IsFinished = true;
            }
            return true;
        }

        public bool Interrupt(string reason)
        {
            if (!IsMoving) return false;
            IsMoving = false;
            IsFinished = false;
            StopReason = string.IsNullOrEmpty(reason) ? "stopped" : reason;
            return true;
        }

        public void Reset()
        {
            TotalSegments = 0;
            CompletedSegments = 0;
            IsMoving = false;
            IsFinished = false;
            StopReason = string.Empty;
        }
    }
}