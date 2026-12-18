using System;

namespace NB9.AI
{
    /// <summary>
    /// F-3 Provider 工厂占位：当前没有收到用户的云供应商/预算/隐私确认，
    /// 因此无论配置内容如何都只返回本地 <see cref="MockAiProvider"/>，不构造任何网络客户端、不发起请求。
    /// 后续确认后在此处按确认方案接入经后端代理的 Provider，并保留 Mock 与本地命令词回退。
    /// </summary>
    public static class AiProviderFactory
    {
        public const string MockProviderId = "mock";

        public static AiProviderConfig DefaultConfig()
        {
            return new AiProviderConfig();
        }

        public static IAiProvider Create(AiProviderConfig config)
        {
            // 安全默认：未确认前始终回退到 F-2 离线 Mock，保持现有行为。
            return new MockAiProvider();
        }

        /// <summary>只读状态描述，供审计/界面显示；不会触发任何连接。</summary>
        public static string Status(AiProviderConfig config)
        {
            if (config == null || config.IsMockOnly)
                return "mock-only (cloud disabled)";
            if (!config.IsCloudConfigured)
                return "mock-only (cloud config incomplete)";
            return "mock-only (cloud pending user confirmation)";
        }
    }
}