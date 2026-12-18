using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine.Networking;

namespace NB9.AI
{
    /// <summary>
    /// F-3 云端 Provider：只访问后端代理 /ai/chat，不直连供应商，也不包含任何 API Key。
    /// 任何网络错误、超时、限流、预算熔断或响应解析失败都会自动回退到本地 MockAiProvider。
    /// </summary>
    public class AiCloudProvider : IAiProvider
    {
        readonly AiProviderConfig config;
        readonly MockAiProvider fallback = new MockAiProvider();
        int requestCount;

        public AiCloudProvider(AiProviderConfig providerConfig)
        {
            config = providerConfig ?? new AiProviderConfig();
        }

        public string Name { get { return "deepseek-proxy"; } }
        public bool IsMock { get { return false; } }
        public int RequestCount { get { return requestCount; } }

        public IEnumerator Generate(AiProviderRequest request, Action<AiProviderReply> onDone)
        {
            if (request == null)
            {
                yield return Fallback(null, onDone, "empty_request");
                yield break;
            }
            if (config.MaxRequestsPerSession > 0 && requestCount >= config.MaxRequestsPerSession)
            {
                yield return Fallback(request, onDone, "AI_RATE_LIMITED: 本会话云端请求已达上限");
                yield break;
            }
            if (string.IsNullOrEmpty(config.ProxyEndpoint))
            {
                yield return Fallback(request, onDone, "AI_CONFIG: 代理地址为空");
                yield break;
            }
            requestCount++;

            string url = config.ProxyEndpoint.TrimEnd('/') + "/ai/chat";
            string payload = BuildPayload(request);
            byte[] body = Encoding.UTF8.GetBytes(payload);

            using (UnityWebRequest www = new UnityWebRequest(url, "POST"))
            {
                www.uploadHandler = new UploadHandlerRaw(body);
                www.downloadHandler = new DownloadHandlerBuffer();
                www.SetRequestHeader("Content-Type", "application/json");
                www.timeout = Math.Max(3, config.RequestTimeoutSeconds);
                yield return www.SendWebRequest();

                if (www.result != UnityWebRequest.Result.Success)
                {
                    string err = BuildError(www);
                    yield return Fallback(request, onDone, err);
                    yield break;
                }

                string raw = www.downloadHandler != null ? www.downloadHandler.text : string.Empty;
                AiProviderReply reply;
                string parseError;
                if (!TryParseReply(raw, out reply, out parseError))
                {
                    yield return Fallback(request, onDone, parseError);
                    yield break;
                }
                if (onDone != null) onDone(reply);
            }
        }

        string BuildPayload(AiProviderRequest request)
        {
            Dictionary<string, object> snapshot = null;
            if (!string.IsNullOrEmpty(request.StateJson))
            {
                try { snapshot = AiJson.ParseObject(request.StateJson); }
                catch { snapshot = null; }
            }
            return AiJson.Serialize(new Dictionary<string, object>
            {
                { "session_id", string.IsNullOrEmpty(request.SessionId) ? "default" : request.SessionId },
                { "text", request.Text ?? string.Empty },
                { "state_snapshot", snapshot },
                { "tools_version", AiToolRegistry.ToolsVersion },
                { "stream", false },
                { "use_tools", true },
                { "max_tokens", 256 }
            });
        }

        bool TryParseReply(string raw, out AiProviderReply reply, out string error)
        {
            reply = null;
            error = string.Empty;
            Dictionary<string, object> root;
            try
            {
                root = AiJson.ParseObject(raw);
            }
            catch
            {
                error = "AI_BAD_RESPONSE: 代理响应不是合法 JSON";
                return false;
            }
            if (root == null || !root.ContainsKey("text"))
            {
                string code = root != null ? AiJson.GetString(root, "code", "AI_UPSTREAM_ERROR") : "AI_UPSTREAM_ERROR";
                string msg = root != null ? AiJson.GetString(root, "message", "代理返回错误") : "代理返回错误";
                error = code + ": " + msg;
                return false;
            }
            reply = new AiProviderReply
            {
                Text = AiJson.GetString(root, "text", string.Empty) ?? string.Empty,
                ProviderName = Name,
                IsMock = false,
                Error = string.Empty
            };
            object rawCalls;
            List<object> calls = root.TryGetValue("tool_calls", out rawCalls) ? rawCalls as List<object> : null;
            if (calls != null)
            {
                for (int i = 0; i < calls.Count && reply.ToolCalls.Count < 3; i++)
                {
                    Dictionary<string, object> c = calls[i] as Dictionary<string, object>;
                    if (c == null) continue;
                    string name = AiJson.GetString(c, "name", string.Empty);
                    if (string.IsNullOrEmpty(name)) continue;
                    var call = new AiToolCall { Name = name, UserExplicit = false };
                    object rawArgs;
                    Dictionary<string, object> args = c.TryGetValue("arguments", out rawArgs) ? rawArgs as Dictionary<string, object> : null;
                    if (args != null)
                    {
                        foreach (var kv in args) call.Args[kv.Key] = kv.Value;
                    }
                    reply.ToolCalls.Add(call);
                }
            }
            return true;
        }

        string BuildError(UnityWebRequest www)
        {
            long code = www.responseCode;
            string body = www.downloadHandler != null ? www.downloadHandler.text : string.Empty;
            if (!string.IsNullOrEmpty(body))
            {
                try
                {
                    Dictionary<string, object> root = AiJson.ParseObject(body);
                    string c = AiJson.GetString(root, "code", string.Empty);
                    string m = AiJson.GetString(root, "message", string.Empty);
                    if (!string.IsNullOrEmpty(c))
                        return c + ": " + AiLogSanitizer.Sanitize(m, 120);
                }
                catch { }
            }
            string err = string.IsNullOrEmpty(www.error) ? ("HTTP " + code) : www.error;
            return "AI_UPSTREAM_ERROR: " + AiLogSanitizer.Sanitize(err, 120);
        }

        IEnumerator Fallback(AiProviderRequest request, Action<AiProviderReply> onDone, string error)
        {
            AiProviderReply fb = null;
            IEnumerator routine = fallback.Generate(request, delegate(AiProviderReply r) { fb = r; });
            while (routine != null && routine.MoveNext()) yield return routine.Current;
            if (fb == null)
                fb = new AiProviderReply { Text = "（离线回退）云端暂不可用，且没有本地回复。", ProviderName = "mock-local(fallback)", IsMock = true };
            fb.ProviderName = "mock-local(fallback)";
            fb.IsMock = true;
            fb.Error = error ?? string.Empty;
            if (onDone != null) onDone(fb);
        }
    }
}