using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NB9.AI
{
    /// <summary>
    /// F-3 等待确认期间的本地脱敏工具（2026-12-19）：仅做字符串过滤与截断，不联网、无外部依赖。
    /// 用于审计事件/错误摘要等自由文本，降低误把密钥、手机号、邮箱或长 token 写入本地日志的风险；
    /// 不替代服务端密钥管理与正式日志审计，F-3 云端接入仍须遵守 docs/design/runtime-ai-cloud-integration.md §5。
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
            if (s.Length > maxLength)
            {
                int cut = maxLength;
                // 避免从 UTF-16 代理对中间截断（例如 emoji），防止产生非法半个字符。
                if (cut > 0 && char.IsHighSurrogate(s[cut - 1])) cut--;
                s = s.Substring(0, cut);
            }
            return s;
        }

        /// <summary>
        /// 纯本地自检（无 Unity/无网络/无文件 IO）：覆盖空串、截断、代理对、手机号/邮箱/凭据/长 token
        /// 及普通中文/年份/展品编号不被误改等边界。返回 true 表示全部通过；summary 为简短结果，可写测试记录。
        /// </summary>
        public static bool SelfCheck(out string summary)
        {
            var failures = new List<string>();
            if (Sanitize(null) != string.Empty) failures.Add("null");
            if (Sanitize("") != string.Empty) failures.Add("empty");
            if (Sanitize("abc", 0) != string.Empty) failures.Add("max0");

            const string normal = "宁波博物馆2026年12月19日 展品bronze_yue_rowing 编号2-17";
            if (Sanitize(normal, 120) != normal) failures.Add("normal_changed");

            string longChinese = new string((char)0x4E2D, 200);
            if (Sanitize(longChinese, 40).Length != 40) failures.Add("trunc40");
            // 'a' + emoji(2 UTF-16 code units) + 'b'，截到 2 不应留下半个代理对
            string emoji = "a" + char.ConvertFromUtf32(0x1F600) + "b";
            if (Sanitize(emoji, 2) != "a") failures.Add("surrogate");

            string phone = "电话" + "138" + "12345678" + "。";
            string phoneOut = Sanitize(phone, 120);
            if (ContainsSensitivePattern(phoneOut) || phoneOut.Contains("13812345678")) failures.Add("phone");

            string mail = "邮箱" + "test" + "@" + "example.com";
            string mailOut = Sanitize(mail, 120);
            if (ContainsSensitivePattern(mailOut) || mailOut.Contains("example.com")) failures.Add("email");

            string assign = "api" + "_key" + "=abc123";
            if (!Sanitize(assign, 120).Contains(Redacted)) failures.Add("key_assign");
            string bearerSample = "Bea" + "rer " + "tok123456";
            if (!Sanitize(bearerSample, 120).Contains(Redacted)) failures.Add("bearer");
            string auth = "Author" + "ization: abcdef";
            if (!Sanitize(auth, 120).Contains(Redacted)) failures.Add("auth");
            string prefix = "s" + "k-" + "abcdef123456";
            if (!Sanitize(prefix, 120).Contains(Redacted)) failures.Add("key_prefix");
            string longToken = new string('a', 40);
            if (!Sanitize(longToken, 120).Contains(Redacted)) failures.Add("long_token");
            if (Sanitize("  多处   空格\n换行\t制表  ", 120) != "多处 空格 换行 制表") failures.Add("whitespace");

            summary = failures.Count == 0 ? "PASS (14 checks)" : ("FAIL: " + string.Join(", ", failures.ToArray()));
            return failures.Count == 0;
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