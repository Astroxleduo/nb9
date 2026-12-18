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