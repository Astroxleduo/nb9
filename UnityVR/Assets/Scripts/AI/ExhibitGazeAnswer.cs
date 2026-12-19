using NB9.Exhibits;
using UnityEngine;

namespace NB9.AI
{
    /// <summary>
    /// 离线「注视问答」确定性回答（不联网、不生成未确认信息）：
    /// 仅依据当前注视展品 ExhibitInfo 的清单字段（名称/年代/类别/简介）回答常见提问。
    /// </summary>
    public static class ExhibitGazeAnswer
    {
        public static bool IsExhibitQuestion(string question)
        {
            if (string.IsNullOrEmpty(question)) return false;
            string q = question.Trim();
            return q.Contains("这是什么") || q == "是什么" || q.Contains("什么展品") || q.Contains("叫什么") ||
                   q.Contains("哪个年代") || q.Contains("什么年代") || q.Contains("什么时期") || q.Contains("哪一年") ||
                   q.Contains("什么类别") || q.Contains("什么类型") || q.Contains("属于哪") || q.Contains("哪个朝代") ||
                   q.Contains("什么材质") || q.Contains("什么材料") || q.Contains("什么做的") ||
                   q.Contains("介绍一下") || q.Contains("介绍") || q.Contains("讲讲") || q.Contains("详细") || q.Contains("简介");
        }

        public static string Build(ExhibitInfo info, string question)
        {
            if (info == null) return null;
            string name = string.IsNullOrEmpty(info.displayName)
                ? (AiMainCatalog.GetName(info.exhibitId) ?? info.exhibitId)
                : info.displayName;
            if (string.IsNullOrEmpty(name)) return null;
            string era = (info.era ?? string.Empty).Trim();
            string category = (info.category ?? string.Empty).Trim();
            string desc = (info.description ?? string.Empty).Trim();
            string q = (question ?? string.Empty).Trim();

            string body;
            if (IsEraQuestion(q))
            {
                body = string.IsNullOrEmpty(era)
                    ? "展签暂未提供「" + name + "」的年代信息。"
                    : "「" + name + "」的年代是：" + era + "。";
            }
            else if (IsCategoryQuestion(q))
            {
                body = string.IsNullOrEmpty(category)
                    ? "展签暂未提供「" + name + "」的类别信息。"
                    : "「" + name + "」属于：" + category + "。";
            }
            else if (q.Contains("什么材质") || q.Contains("什么材料") || q.Contains("什么做的"))
            {
                body = "「" + name + "」的类别是" + (string.IsNullOrEmpty(category) ? "未知" : "「" + category + "」") + "。" +
                       (string.IsNullOrEmpty(desc) ? "展签暂未提供更多材质说明。" : "展签简介：" + desc);
            }
            else if (q.Contains("这是什么") || q == "是什么" || q.Contains("什么展品") || q.Contains("叫什么"))
            {
                body = "你正在注视「" + name + "」" + FormatMeta(era, category) + "。" + desc;
            }
            else
            {
                body = "「" + name + "」" + FormatMeta(era, category) + "：" + desc;
            }
            body = body.Trim();
            if (body.Length > 360) body = body.Substring(0, 359) + "…";
            return "（离线注视问答）" + body;
        }

        static bool IsEraQuestion(string q)
        {
            return q.Contains("哪个年代") || q.Contains("什么年代") || q.Contains("什么时期") ||
                   q.Contains("哪一年") || q.Contains("哪个朝代") || q.Contains("什么时候");
        }

        static bool IsCategoryQuestion(string q)
        {
            return q.Contains("什么类别") || q.Contains("什么类型") || q.Contains("属于哪") || q.Contains("哪一类") || q.Contains("分类");
        }

        static string FormatMeta(string era, string category)
        {
            if (!string.IsNullOrEmpty(era) && !string.IsNullOrEmpty(category)) return "（" + era + " · " + category + "）";
            if (!string.IsNullOrEmpty(era)) return "（" + era + "）";
            if (!string.IsNullOrEmpty(category)) return "（" + category + "）";
            return string.Empty;
        }
    }
}