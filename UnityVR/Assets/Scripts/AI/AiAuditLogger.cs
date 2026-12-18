using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace NB9.AI
{
    /// <summary>
    /// 本地 JSONL 审计日志：写入 Application.persistentDataPath/ai_logs/session_&lt;id&gt;.jsonl，
    /// 不入库、不联网、不记录原始音频/截图/API Key。写失败时静默降级，不影响场景交互。
    /// </summary>
    public class AiAuditLogger
    {
        public readonly string SessionId;
        public readonly string LogFilePath;
        readonly object gate = new object();
        bool disabled;

        public AiAuditLogger(string sessionId)
        {
            SessionId = string.IsNullOrEmpty(sessionId) ? "session" : sessionId;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "ai_logs");
                Directory.CreateDirectory(dir);
                LogFilePath = Path.Combine(dir, "session_" + SessionId + ".jsonl");
                PruneOldSessions(dir);
            }
            catch (Exception)
            {
                disabled = true;
                LogFilePath = string.Empty;
            }
        }

        static void PruneOldSessions(string dir)
        {
            try
            {
                string[] files = Directory.GetFiles(dir, "session_*.jsonl");
                if (files.Length <= 20) return;
                Array.Sort(files, delegate(string a, string b) { return File.GetLastWriteTimeUtc(a).CompareTo(File.GetLastWriteTimeUtc(b)); });
                for (int i = 0; i < files.Length - 20; i++)
                {
                    try { File.Delete(files[i]); } catch (Exception) { }
                }
            }
            catch (Exception) { }
        }

        static string LocalLogDir()
        {
            return Path.Combine(Application.persistentDataPath, "ai_logs");
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 1024L) return bytes.ToString(CultureInfo.InvariantCulture) + " B";
            if (bytes < 1024L * 1024L) return (bytes / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }

        /// <summary>AI-C6 本地脱敏审计：只读统计会话文件数与占用，不联网、不上传。</summary>
        public static string BuildLocalAuditSummary()
        {
            try
            {
                string dir = LocalLogDir();
                if (!Directory.Exists(dir)) return "本地审计日志为空（仅保存在本机，最多保留 20 个会话，不上传云端）。";
                string[] files = Directory.GetFiles(dir, "session_*.jsonl");
                if (files.Length == 0) return "本地审计日志为空（仅保存在本机，最多保留 20 个会话，不上传云端）。";
                long bytes = 0;
                for (int i = 0; i < files.Length; i++)
                {
                    try { bytes += new FileInfo(files[i]).Length; } catch (Exception) { }
                }
                return "本地审计日志共 " + files.Length.ToString(CultureInfo.InvariantCulture) + " 个会话（约 " + FormatBytes(bytes) +
                       "，仅保存在本机、已脱敏、最多保留 20 个会话、不上传云端）。说“清理审计日志”可一键清除。";
            }
            catch (Exception)
            {
                return "本地审计日志暂时无法读取（不影响继续使用，仅本地保存）。";
            }
        }

        /// <summary>AI-C6 一键清除本地审计会话文件（仅 session_*.jsonl），不触碰便签或其他文件。</summary>
        public static string ClearLocalAuditLogs()
        {
            try
            {
                string dir = LocalLogDir();
                if (!Directory.Exists(dir)) return "没有可清除的本地审计日志。";
                string[] files = Directory.GetFiles(dir, "session_*.jsonl");
                int deleted = 0;
                int failed = 0;
                long freed = 0;
                for (int i = 0; i < files.Length; i++)
                {
                    try
                    {
                        long len = new FileInfo(files[i]).Length;
                        File.Delete(files[i]);
                        deleted++;
                        freed += len;
                    }
                    catch (Exception) { failed++; }
                }
                if (deleted == 0 && failed == 0) return "没有可清除的本地审计日志。";
                string reply = "已清除本地审计日志：删除 " + deleted.ToString(CultureInfo.InvariantCulture) + " 个会话文件（约 " + FormatBytes(freed) + "）。";
                if (failed > 0) reply += "另有 " + failed.ToString(CultureInfo.InvariantCulture) + " 个文件暂时无法删除，可稍后重试。";
                reply += "当前会话后续事件会重新记录。";
                return reply;
            }
            catch (Exception)
            {
                return "清除本地审计日志失败，请稍后重试（不影响继续使用）。";
            }
        }

        public static string UtcNowIso()
        {
            return DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        }

        public static string Sha256Hex(string text)
        {
            try
            {
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? string.Empty));
                    var sb = new StringBuilder(bytes.Length * 2);
                    for (int i = 0; i < bytes.Length; i++) sb.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
                    return sb.ToString();
                }
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        public void LogEvent(string eventType, Dictionary<string, object> fields = null)
        {
            if (disabled) return;
            var entry = new Dictionary<string, object>();
            entry["ts"] = UtcNowIso();
            entry["session_id"] = SessionId;
            entry["event_type"] = eventType ?? "event";
            if (fields != null)
            {
                foreach (var kv in fields)
                {
                    if (kv.Key == "ts" || kv.Key == "session_id" || kv.Key == "event_type") continue;
                    // F-3 离线增强：自由文本字段先做本地脱敏与截断，避免误把密钥/手机号/邮箱/长 token 写入日志。
                    entry[kv.Key] = kv.Value is string ? AiLogSanitizer.Sanitize((string)kv.Value, 200) : kv.Value;
                }
            }
            try
            {
                string line = AiJson.Serialize(entry) + "\n";
                lock (gate)
                {
                    if (string.IsNullOrEmpty(LogFilePath)) return;
                    File.AppendAllText(LogFilePath, line, Encoding.UTF8);
                }
            }
            catch (Exception)
            {
                // 本地日志写失败不影响主流程
            }
        }

        public void LogTool(Dictionary<string, object> entry)
        {
            if (entry == null) return;
            entry["ts"] = UtcNowIso();
            entry["session_id"] = SessionId;
            entry["event_type"] = "tool_audit";
            try
            {
                string line = AiJson.Serialize(entry) + "\n";
                lock (gate)
                {
                    if (string.IsNullOrEmpty(LogFilePath)) return;
                    File.AppendAllText(LogFilePath, line, Encoding.UTF8);
                }
            }
            catch (Exception) { }
        }
    }
}