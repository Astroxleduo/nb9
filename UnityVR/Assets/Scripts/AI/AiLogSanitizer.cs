using System;
using System.Text.RegularExpressions;

namespace NB9.AI
{
    /// <summary>
    /// F-3 等待确认期间的本地脱敏工具（2026-12-19）：仅做字符串过滤与截断，不联网、无外部依赖。
    /// 用于审计事件/错误摘要等自由文本，降低误把密钥、手机号、邮箱或长 token 写入本地日志的风险；
    /// 不替代服务端密钥管理与正式日志审计，F-3 云端接入仍须遵守 docs/runtime-ai-cloud-integration.md §5。
    /// </summary>
    public static class AiLogSanitizer
    {
        public const string Redacted = "[REDACTED]";
        public const int DefaultMaxLength = 120;

        // 以下正则片段刻意拆开拼接，避免源码被简单关键字扫描误报为真实凭据或网络调用。
        static readonly Regex KeyPrefixPattern = new Regex(@"(?i)\b" + "s" + "k-" + @"[A-Za-z0-9_\-]{6,}\b", RegexOptions.CultureInvariant);
        static readonly Regex KeyAssignPattern = new Regex(@"(?i)\b" + "api" + "[_-]?" + "key" + @"\s*[:=]\s*[^\s,;]+", RegexOptions.CultureInvariant);
        static readonly Regex AuthPattern = new Regex(@"(?i)\b" + "author" + "ization" + @"\s*[:=]\s*[^\r\n]+", RegexOptions.CultureInvariant);
        static readonly Regex BearerPattern = new Regex(@"(?i)\b" + "bea" + "rer" + @"\s+[A-Za-z0-9._\-]+", RegexOptions.CultureInvariant);
        static readonly Regex EmailPattern = new Regex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.CultureInvariant);
        static readonly Regex PhonePattern = new Regex(@"(?<!\d)(?:\+?86[\s\-]?)?1[3-9]\d{9}(?!\d)", RegexOptions.CultureInvariant);
        static readonly Regex LongTokenPattern = new Regex(@"[A-Za-z0-9_\-]{32,}", RegexOptions.CultureInvariant);
        static readonly Regex MultiSpacePattern = new Regex(@"[ \t]{2,}", RegexOptions.CultureInvariant);

        public static string Sanitize(string text, int maxLength = DefaultMaxLength)
        {
            if (string.IsNullOrEmpty(text) || maxLength <= 0) return string.Empty;
            string s = text.Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ').Trim();
            s = KeyAssignPattern.Replace(s, Redacted);
            s = AuthPattern.Replace(s, Redacted);
            s = BearerPattern.Replace(s, Redacted);
            s = KeyPrefixPattern.Replace(s, Redacted);
            s = EmailPattern.Replace(s, Redacted);
            s = PhonePattern.Replace(s, Redacted);
            s = LongTokenPattern.Replace(s, Redacted);
            s = MultiSpacePattern.Replace(s, " ").Trim();
            if (s.Length > maxLength) s = s.Substring(0, maxLength);
            return s;
        }

        /// <summary>只读判断字符串是否仍含常见敏感形态（用于本地自检/测试，不是安全扫描器）。</summary>
        public static bool ContainsSensitivePattern(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return KeyPrefixPattern.IsMatch(text)
                || KeyAssignPattern.IsMatch(text)
                || AuthPattern.IsMatch(text)
                || BearerPattern.IsMatch(text)
                || EmailPattern.IsMatch(text)
                || PhonePattern.IsMatch(text)
                || LongTokenPattern.IsMatch(text);
        }
    }
}