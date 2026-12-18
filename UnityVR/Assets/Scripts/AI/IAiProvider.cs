using System;
using System.Collections;
using System.Collections.Generic;

namespace NB9.AI
{
    /// <summary>F-2 Provider 请求：仅本地文本与状态快照，不含密钥/音频/截图。</summary>
    public class AiProviderRequest
    {
        public string Text;
        public string StateJson;
        public string SessionId;
        public int MaxToolCalls = 3;
        public List<string> LoadedExhibitIds = new List<string>();
        public List<string> HiddenExhibitIds = new List<string>();
    }

    /// <summary>白名单工具调用（由本地命令词/Mock Provider 生成，Dispatcher 再次校验）。</summary>
    public class AiToolCall
    {
        public string Name;
        public Dictionary<string, object> Args = new Dictionary<string, object>();
        public bool UserExplicit;
        public string TraceId = string.Empty;
    }

    /// <summary>Provider 回复：文本 + 有限工具调用；F-2 Mock 不发起任何网络请求。</summary>
    public class AiProviderReply
    {
        public string Text = string.Empty;
        public string ProviderName = "mock-local";
        public bool IsMock = true;
        public List<AiToolCall> ToolCalls = new List<AiToolCall>();
        public string Error = string.Empty;
    }

    /// <summary>
    /// Provider 抽象：F-2 只有本地 Mock；F-3 云端实现必须另行经用户确认后接入，
    /// 不得在现有实现中写入 API Key/URL 或发起外部网络请求。
    /// </summary>
    public interface IAiProvider
    {
        string Name { get; }
        bool IsMock { get; }
        IEnumerator Generate(AiProviderRequest request, Action<AiProviderReply> onDone);
    }
}