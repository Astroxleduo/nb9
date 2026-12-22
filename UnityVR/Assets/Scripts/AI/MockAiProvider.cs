using System;
using System.Collections;
using System.Collections.Generic;

namespace NB9.AI
{
    /// <summary>
    /// F-2 离线 Mock Provider：仅根据文本返回固定回复/脚本化工具调用。
    /// 硬约束：本文件不包含任何 HTTP/WebSocket/SDK/API URL/密钥字段，也不发起任何网络请求。
    /// </summary>
    public class MockAiProvider : IAiProvider
    {
        public string Name { get { return "mock-local"; } }
        public bool IsMock { get { return true; } }

        public IEnumerator Generate(AiProviderRequest request, Action<AiProviderReply> onDone)
        {
            yield return null; // 模拟一帧异步，便于 UI 状态机进入处理中
            AiProviderReply reply = new AiProviderReply();
            string text = request != null && request.Text != null ? request.Text.Trim() : string.Empty;

            if (text.Length == 0)
            {
                reply.Text = "（Mock 离线模式）没有收到文本。";
                if (onDone != null) onDone(reply);
                yield break;
            }

            if (text.Contains("隐藏并恢复展品") || text.Contains("演示隐藏展品"))
            {
                string id = string.Empty;
                if (request.LoadedExhibitIds != null)
                {
                    for (int i = 0; i < request.LoadedExhibitIds.Count; i++)
                    {
                        if (AiMainCatalog.IsMain(request.LoadedExhibitIds[i])) { id = request.LoadedExhibitIds[i]; break; }
                    }
                }
                if (string.IsNullOrEmpty(id)) id = "bronze_yue_rowing";
                reply.Text = "（Mock 脚本）将临时隐藏「" + AiMainCatalog.GetName(id) + "」10 秒用于演示对比，请确认。";
                reply.ToolCalls.Add(new AiToolCall
                {
                    Name = "hide_object",
                    Args = new Dictionary<string, object> { { "target_id", id }, { "duration_sec", 10d } },
                    UserExplicit = true
                });
                if (onDone != null) onDone(reply);
                yield break;
            }

            if (text.Contains("你能做什么") || text.Contains("能干什么") || text.Contains("帮助") || text == "help")
            {
                reply.Text = "（Mock 离线模式）我可以：去大厅/停下/左转/右转、切换展厅（去青瓷厅 / 去兽首厅 / 下一个展厅 / 带我去有故事的地方 / 想看更古老的东西）、播放指定主展品导览（有哪些导览）、暂停/继续/停止导览、打开菜单、高亮/隐藏/恢复展品、查看附近展品、介绍展品（如：介绍羽人竞渡纹铜钺）、放大观察展品（如：放大观察羽人竞渡纹铜钺）/ 退出放大观察、关闭信息面板、保存便签：内容 / 查看便签、查看审计日志 / 清理审计日志、查询当前任务。未接入云端模型，不会联网或上传数据。";
                if (onDone != null) onDone(reply);
                yield break;
            }

            if (text.Contains("你好") || text.Contains("您好"))
            {
                reply.Text = "你好，我是 NB9 虚拟展厅离线 Mock 助手（未接入云端，不发起网络请求）。可以试着说：去大厅、播放羽人竞渡纹铜钺导览、当前任务。";
                if (onDone != null) onDone(reply);
                yield break;
            }

            if (text.Contains("这是哪") || text.Contains("展厅介绍") || text.Contains("介绍一下"))
            {
                reply.Text = "当前为宁波博物馆虚拟展厅（教学示意性复刻）。主展品 31 件、展板 12 块、另有特别展 20 件；离线模式仅回答本地固定脚本。";
                if (onDone != null) onDone(reply);
                yield break;
            }

            reply.Text = "（Mock 离线模式）我听到了「" + (text.Length > 40 ? text.Substring(0, 40) + "…" : text) +
                         "」。当前未接入云端模型，可尝试：去大厅 / 去青瓷厅 / 带我去有故事的地方 / 停下 / 左转 / 播放羽人竞渡纹铜钺导览 / 当前任务 / 隐藏并恢复展品。";
            if (onDone != null) onDone(reply);
        }
    }

    /// <summary>可选 Mock 回放 Provider：按固定脚本序列回放，用于同一状态机重复验证。</summary>
    public class MockReplayProvider : IAiProvider
    {
        readonly List<AiProviderReply> script;
        int index;

        public MockReplayProvider(List<AiProviderReply> scriptedReplies)
        {
            script = scriptedReplies ?? new List<AiProviderReply>();
        }

        public string Name { get { return "mock-replay"; } }
        public bool IsMock { get { return true; } }
        public int Index { get { return index; } }

        public IEnumerator Generate(AiProviderRequest request, Action<AiProviderReply> onDone)
        {
            yield return null;
            AiProviderReply reply = null;
            if (script.Count > 0)
            {
                AiProviderReply src = script[index % script.Count];
                index++;
                reply = new AiProviderReply { Text = src.Text, ProviderName = Name, IsMock = true, Error = src.Error };
                for (int i = 0; i < src.ToolCalls.Count; i++)
                {
                    AiToolCall c = src.ToolCalls[i];
                    var copy = new AiToolCall { Name = c.Name, UserExplicit = c.UserExplicit };
                    foreach (var kv in c.Args) copy.Args[kv.Key] = kv.Value;
                    reply.ToolCalls.Add(copy);
                }
            }
            else
            {
                reply = new AiProviderReply { Text = "（Mock 回放）没有可用脚本。", ProviderName = Name, IsMock = true };
            }
            if (onDone != null) onDone(reply);
        }
    }
}