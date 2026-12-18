using System;

namespace NB9.AI
{
    /// <summary>
    /// F-3 云接入前置配置占位（2026-12-19）。
    /// 默认完全离线 Mock：云开关关闭，端点与模型字段为空；本类不保存任何密钥或账号信息。
    /// 在用户明确确认供应商、预算上限、音频/截图上传与日志留存之前，不得填写真实端点或启用云调用。
    /// </summary>
    [Serializable]
    public class AiProviderConfig
    {
        /// <summary>Provider 标识；当前仅允许 "mock"。</summary>
        public string ProviderId = "mock";
        /// <summary>云接入总开关；默认关闭，需用户确认后才能在后续版本中考虑打开。</summary>
        public bool CloudEnabled = false;
        /// <summary>后端代理根地址占位（相对路径或部署时注入；当前保持为空，不内置任何外部地址）。</summary>
        public string ProxyEndpoint = "";
        public string AsrModel = "";
        public string LlmModel = "";
        public string TtsModel = "";
        public string VlmModel = "";
        /// <summary>隐私确认位：是否允许上传语音片段到云端 ASR（默认 false）。</summary>
        public bool AllowAudioUpload = false;
        /// <summary>隐私确认位：是否允许按需上传虚拟相机截图到云端 VLM（默认 false）。</summary>
        public bool AllowVirtualCameraUpload = false;
        /// <summary>隐私确认位：是否允许上传本地日志（默认 false；本地审计仍仅保存脱敏摘要）。</summary>
        public bool AllowCloudLogUpload = false;
        /// <summary>本地审计会话保留上限（沿用 F-2 默认 20）。</summary>
        public int LogRetentionSessions = 20;
        /// <summary>每会话云端请求上限；0 表示尚未启用/未配置。</summary>
        public int MaxRequestsPerSession = 0;

        public bool IsMockOnly
        {
            get { return !CloudEnabled || string.IsNullOrEmpty(ProviderId) || ProviderId == AiProviderFactory.MockProviderId; }
        }

        public bool IsCloudConfigured
        {
            get
            {
                return CloudEnabled
                    && !string.IsNullOrEmpty(ProviderId)
                    && ProviderId != AiProviderFactory.MockProviderId
                    && !string.IsNullOrEmpty(ProxyEndpoint)
                    && !string.IsNullOrEmpty(LlmModel);
            }
        }

        public string Describe()
        {
            return "provider=" + (string.IsNullOrEmpty(ProviderId) ? "mock" : ProviderId)
                 + ", cloudEnabled=" + (CloudEnabled ? "true" : "false")
                 + ", proxyEndpoint=" + (string.IsNullOrEmpty(ProxyEndpoint) ? "(empty)" : "(set)")
                 + ", allowAudioUpload=" + (AllowAudioUpload ? "true" : "false")
                 + ", allowVirtualCameraUpload=" + (AllowVirtualCameraUpload ? "true" : "false")
                 + ", allowCloudLogUpload=" + (AllowCloudLogUpload ? "true" : "false");
        }
    }
}