using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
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
        readonly List<float> requestTimes = new List<float>();
        int requestCount;

        /// <summary>媒体请求（ASR/TTS/VLM）携带的会话 id；RuntimeAiManager 创建后设置为当前观展会话，避免所有客户端共用 "unity" 限流桶。</summary>
        public string SessionId = "unity";

        public AiCloudProvider(AiProviderConfig providerConfig)
        {
            config = providerConfig ?? new AiProviderConfig();
        }

        public string Name { get { return "deepseek-proxy"; } }
        public bool IsMock { get { return false; } }
        public int RequestCount { get { return requestCount; } }

        /// <summary>当前滚动窗口内已发起的云端请求数。</summary>
        public int RequestsInWindow
        {
            get
            {
                PruneRequestTimes(Time.realtimeSinceStartup);
                return requestTimes.Count;
            }
        }

        /// <summary>清空客户端滚动限流计数（例如开始新会话或测试复位）。</summary>
        public void ResetRateLimit()
        {
            requestTimes.Clear();
        }

        public IEnumerator Generate(AiProviderRequest request, Action<AiProviderReply> onDone)
        {
            if (request == null)
            {
                yield return Fallback(null, onDone, "empty_request");
                yield break;
            }
            string rateError;
            if (IsRateLimited(out rateError))
            {
                yield return Fallback(request, onDone, rateError);
                yield break;
            }
            if (string.IsNullOrEmpty(config.ProxyEndpoint))
            {
                yield return Fallback(request, onDone, "AI_CONFIG: 代理地址为空");
                yield break;
            }
            RecordRequest();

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

        /// <summary>短句语音转写（经后端 /ai/asr，不落盘）。回调 (text, error)，error 为空表示成功。</summary>
        public IEnumerator Transcribe(byte[] audioBytes, string format, float durationSec, Action<string, string> onDone)
        {
            if (audioBytes == null || audioBytes.Length == 0)
            {
                if (onDone != null) onDone(null, "AI_INVALID: 音频为空");
                yield break;
            }
            string preErr = MediaPrecheck();
            if (!string.IsNullOrEmpty(preErr))
            {
                if (onDone != null) onDone(null, preErr);
                yield break;
            }
            RecordRequest();
            string payload = AiJson.Serialize(new Dictionary<string, object>
            {
                { "session_id", SessionKey },
                { "audio_base64", Convert.ToBase64String(audioBytes) },
                { "format", string.IsNullOrEmpty(format) ? "wav" : format },
                { "duration_sec", Math.Max(0.0, Math.Min(120.0, durationSec)) }
            });
            using (UnityWebRequest www = CreateJsonPost("/ai/asr", payload))
            {
                yield return www.SendWebRequest();
                if (www.result != UnityWebRequest.Result.Success)
                {
                    if (onDone != null) onDone(null, BuildError(www));
                    yield break;
                }
                Dictionary<string, object> root = ParseRoot(www);
                string text = root != null ? AiJson.GetString(root, "text", string.Empty) : string.Empty;
                if (root == null) { if (onDone != null) onDone(null, "AI_BAD_RESPONSE: 转写响应非法"); yield break; }
                if (onDone != null) onDone(text, string.Empty);
            }
        }

        /// <summary>文本转语音（经后端 /ai/tts，默认 stella/wav）。回调 (audioBytes, error)。</summary>
        public IEnumerator Synthesize(string text, string voiceId, string format, Action<byte[], string> onDone)
        {
            if (string.IsNullOrEmpty(text) || text.Trim().Length == 0)
            {
                if (onDone != null) onDone(null, "AI_INVALID: 文本为空");
                yield break;
            }
            string preErr = MediaPrecheck();
            if (!string.IsNullOrEmpty(preErr))
            {
                if (onDone != null) onDone(null, preErr);
                yield break;
            }
            RecordRequest();
            string payload = AiJson.Serialize(new Dictionary<string, object>
            {
                { "session_id", SessionKey },
                { "text", text.Trim() },
                { "voice_id", string.IsNullOrEmpty(voiceId) ? "stella" : voiceId },
                { "format", string.IsNullOrEmpty(format) ? "wav" : format }
            });
            using (UnityWebRequest www = CreateJsonPost("/ai/tts", payload))
            {
                yield return www.SendWebRequest();
                if (www.result != UnityWebRequest.Result.Success)
                {
                    if (onDone != null) onDone(null, BuildError(www));
                    yield break;
                }
                byte[] data = www.downloadHandler != null ? www.downloadHandler.data : null;
                if (data == null || data.Length == 0)
                {
                    if (onDone != null) onDone(null, "AI_BAD_RESPONSE: 语音响应为空");
                    yield break;
                }
                if (onDone != null) onDone(data, string.Empty);
            }
        }

        /// <summary>虚拟相机截图问答（经后端 /ai/vision；必须 confirmed=true，≤512×512，1–2 张，不落盘）。</summary>
        public IEnumerator DescribeImage(byte[] imageBytes, int width, int height, string question, bool confirmed, Action<string, string> onDone, string stateJson = null)
        {
            if (imageBytes == null || imageBytes.Length == 0 || width <= 0 || height <= 0 || width > 512 || height > 512)
            {
                if (onDone != null) onDone(null, "AI_VISION_NOT_ALLOWED: 截图须为 1–512 像素");
                yield break;
            }
            if (!confirmed)
            {
                if (onDone != null) onDone(null, "AI_NOT_CONFIRMED: 截图上传需用户本次确认");
                yield break;
            }
            string preErr = MediaPrecheck();
            if (!string.IsNullOrEmpty(preErr))
            {
                if (onDone != null) onDone(null, preErr);
                yield break;
            }
            RecordRequest();
            Dictionary<string, object> snapshot = null;
            if (!string.IsNullOrEmpty(stateJson))
            {
                try { snapshot = AiJson.ParseObject(stateJson); }
                catch { snapshot = null; }
            }
            var payloadFields = new Dictionary<string, object>
            {
                { "session_id", SessionKey },
                { "question", string.IsNullOrEmpty(question) ? "请描述我面前看到的展品。" : question.Trim() },
                { "confirmed", true },
                { "images", new List<object> { new Dictionary<string, object>
                    {
                        { "image_base64", Convert.ToBase64String(imageBytes) },
                        { "width", width },
                        { "height", height }
                    }
                } }
            };
            if (snapshot != null) payloadFields["state_snapshot"] = snapshot;
            string payload = AiJson.Serialize(payloadFields);
            using (UnityWebRequest www = CreateJsonPost("/ai/vision", payload))
            {
                yield return www.SendWebRequest();
                if (www.result != UnityWebRequest.Result.Success)
                {
                    if (onDone != null) onDone(null, BuildError(www));
                    yield break;
                }
                Dictionary<string, object> root = ParseRoot(www);
                if (root == null) { if (onDone != null) onDone(null, "AI_BAD_RESPONSE: 图像理解响应非法"); yield break; }
                string answer = AiJson.GetString(root, "text", string.Empty);
                if (onDone != null) onDone(answer, string.Empty);
            }
        }

        string SessionKey
        {
            get { return string.IsNullOrEmpty(SessionId) ? "unity" : SessionId.Trim(); }
        }

        void PruneRequestTimes(float now)
        {
            float window = Mathf.Max(1f, config.RateWindowSeconds);
            for (int i = requestTimes.Count - 1; i >= 0; i--)
            {
                if (now - requestTimes[i] >= window) requestTimes.RemoveAt(i);
            }
        }

        bool IsRateLimited(out string error)
        {
            error = string.Empty;
            if (config.MaxRequestsPerSession <= 0) return false;
            float now = Time.realtimeSinceStartup;
            PruneRequestTimes(now);
            if (requestTimes.Count < config.MaxRequestsPerSession) return false;
            float window = Mathf.Max(1f, config.RateWindowSeconds);
            float oldest = requestTimes.Count > 0 ? requestTimes[0] : now;
            int minutes = Mathf.Max(1, Mathf.CeilToInt((window - (now - oldest)) / 60f));
            error = "AI_RATE_LIMITED: 本小时云端请求已达上限（约 " + minutes + " 分钟后恢复），可继续文字输入";
            return true;
        }

        void RecordRequest()
        {
            requestCount++;
            PruneRequestTimes(Time.realtimeSinceStartup);
            requestTimes.Add(Time.realtimeSinceStartup);
        }

        string MediaPrecheck()
        {
            if (string.IsNullOrEmpty(config.ProxyEndpoint)) return "AI_CONFIG: 代理地址为空";
            string rateError;
            if (IsRateLimited(out rateError)) return rateError;
            return string.Empty;
        }

        UnityWebRequest CreateJsonPost(string path, string payload)
        {
            byte[] body = Encoding.UTF8.GetBytes(payload);
            var www = new UnityWebRequest(config.ProxyEndpoint.TrimEnd('/') + path, "POST");
            www.uploadHandler = new UploadHandlerRaw(body);
            www.downloadHandler = new DownloadHandlerBuffer();
            www.SetRequestHeader("Content-Type", "application/json");
            www.timeout = Math.Max(3, config.RequestTimeoutSeconds);
            return www;
        }

        Dictionary<string, object> ParseRoot(UnityWebRequest www)
        {
            string raw = www.downloadHandler != null ? www.downloadHandler.text : string.Empty;
            try { return AiJson.ParseObject(raw); }
            catch { return null; }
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