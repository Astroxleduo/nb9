using System;
using UnityEngine;

namespace NB9.AI
{
    /// <summary>
    /// F-3 Provider 工厂：用户已确认 DeepSeek deepseek-flash 经后端代理接入。
    /// 云配置完整时返回 <see cref="AiCloudProvider"/>；否则保持 F-2 离线 Mock，不发起任何网络请求。
    /// 所有网络失败由 AiCloudProvider 自动回退 Mock，界面/审计可看到回退原因。
    /// </summary>
    public static class AiProviderFactory
    {
        public const string MockProviderId = "mock";
        public const string DeepseekProviderId = "deepseek";

        public static AiProviderConfig DefaultConfig()
        {
            var cfg = new AiProviderConfig();
            ApplyRuntimeOverrides(cfg);
            return cfg;
        }

        /// <summary>
        /// 支持不改包体配置代理地址：环境变量优先，其次 PlayerPrefs。
        /// 例：NB9_AI_PROXY_ENDPOINT=http://192.168.1.10:8000；PlayerPrefs 键 nb9.ai.proxyEndpoint。
        /// </summary>
        public static void ApplyRuntimeOverrides(AiProviderConfig cfg)
        {
            if (cfg == null) return;
            string endpoint = Environment.GetEnvironmentVariable("NB9_AI_PROXY_ENDPOINT");
            if (!string.IsNullOrEmpty(endpoint)) cfg.ProxyEndpoint = endpoint.Trim();
            else if (PlayerPrefs.HasKey("nb9.ai.proxyEndpoint"))
                cfg.ProxyEndpoint = PlayerPrefs.GetString("nb9.ai.proxyEndpoint", cfg.ProxyEndpoint).Trim();

            cfg.CloudEnabled = ReadBoolOverride("NB9_AI_CLOUD_ENABLED", "nb9.ai.cloudEnabled", cfg.CloudEnabled);
            cfg.AllowAudioUpload = ReadBoolOverride("NB9_AI_ALLOW_AUDIO_UPLOAD", "nb9.ai.allowAudioUpload", cfg.AllowAudioUpload);
            cfg.AllowVirtualCameraUpload = ReadBoolOverride("NB9_AI_ALLOW_VIRTUAL_CAMERA_UPLOAD", "nb9.ai.allowVirtualCameraUpload", cfg.AllowVirtualCameraUpload);
            cfg.AllowCloudLogUpload = false; // 始终禁止云端日志上传
        }

        static bool ReadBoolOverride(string envName, string prefsKey, bool fallback)
        {
            string env = Environment.GetEnvironmentVariable(envName);
            if (!string.IsNullOrEmpty(env))
            {
                env = env.Trim().ToLowerInvariant();
                if (env == "1" || env == "true" || env == "yes" || env == "on") return true;
                if (env == "0" || env == "false" || env == "no" || env == "off") return false;
            }
            if (PlayerPrefs.HasKey(prefsKey)) return PlayerPrefs.GetInt(prefsKey, fallback ? 1 : 0) != 0;
            return fallback;
        }

        public static IAiProvider Create(AiProviderConfig config)
        {
            if (config == null || config.IsMockOnly) return new MockAiProvider();
            if (config.ProviderId == DeepseekProviderId && config.IsCloudConfigured)
                return new AiCloudProvider(config);
            return new MockAiProvider();
        }

        /// <summary>只读状态描述，供审计/界面显示；不会触发任何连接。</summary>
        public static string Status(AiProviderConfig config)
        {
            if (config == null || config.IsMockOnly)
                return "mock-only (cloud disabled)";
            if (config.ProviderId != DeepseekProviderId || !config.IsCloudConfigured)
                return "mock-only (cloud config incomplete)";
            return "deepseek via proxy (ready)";
        }
    }
}