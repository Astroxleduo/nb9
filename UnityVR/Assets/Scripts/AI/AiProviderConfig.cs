using System;
using UnityEngine;

namespace NB9.AI
{
    /// <summary>
    /// F-3 云接入配置（2026-12-19 用户已确认 DeepSeek deepseek-flash，经后端代理访问）。
    /// 本类不保存任何 API Key：密钥只存在于后端环境变量/backend/.env，由后端代理注入。
    /// 默认关闭虚拟相机截图上传许可的自动使用，实际截图请求仍需逐次用户确认。
    /// </summary>
    [Serializable]
    public class AiProviderConfig
    {
        /// <summary>Provider 标识；"mock" 为离线，云接入使用 "deepseek"。</summary>
        public string ProviderId = "deepseek";
        /// <summary>云接入总开关；关闭时工厂直接返回离线 Mock。</summary>
        public bool CloudEnabled = true;
        /// <summary>后端代理根地址（默认本机；PICO 真机可用环境变量或 PlayerPrefs 覆盖为局域网地址）。</summary>
        public string ProxyEndpoint = Nb9Backend.BaseUrl;
        public string AsrModel = "deepseek-asr";
        public string LlmModel = "deepseek-flash";
        public string TtsModel = "deepseek-tts";
        public string VlmModel = "deepseek-flash";
        /// <summary>隐私确认位：用户已确认允许上传语音片段到云端 ASR。</summary>
        public bool AllowAudioUpload = true;
        /// <summary>隐私确认位：允许用户触发“我面前是什么”时直接上传虚拟相机截图（≤512×512，不落盘；已取消二次确认弹窗）。</summary>
        public bool AllowVirtualCameraUpload = true;
        /// <summary>隐私确认位：日志不上传（本地脱敏审计）。</summary>
        public bool AllowCloudLogUpload = false;
        /// <summary>本地审计会话保留上限（沿用 F-2 默认 20）。</summary>
        public int LogRetentionSessions = 20;
        /// <summary>滚动时间窗内云端请求上限（&lt;=0 表示不在客户端拦截，由后端限流/预算兜底）。一次语音问答通常消耗 ASR+Chat+TTS 3 次。</summary>
        public int MaxRequestsPerSession = 240;
        /// <summary>客户端限流滚动窗口秒数；与后端 1 小时窗口对齐，过期自动恢复，不再整局永久锁死。</summary>
        public float RateWindowSeconds = 3600f;
        /// <summary>单次代理请求超时秒数。</summary>
        public int RequestTimeoutSeconds = 15;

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