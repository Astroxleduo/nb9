using System;
using System.Collections;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace NB9.Auth
{
    [Serializable]
    public class Credentials
    {
        public string username;
        public string password;
    }

    [Serializable]
    public class UserInfo
    {
        public int id;
        public string username;
        public string created_at;
    }

    [Serializable]
    public class TokenResponse
    {
        public string token;
        public string token_type;
        public int expires_in;
        public UserInfo user;
    }

    [Serializable]
    public class ErrorResponse
    {
        public string code;
        public string message;
    }

    /// <summary>
    /// NB9 登录客户端。挂在登录场景的任意物体上，在 UI 按钮事件里 StartCoroutine 调用。
    /// 令牌只保存在 PlayerPrefs，绝不保存密码。
    /// </summary>
    public class AuthClient : MonoBehaviour
    {
        [Tooltip("后端地址。本机调试用 127.0.0.1；PICO 真机联调改成电脑的局域网 IP")]
        public string baseUrl = "http://127.0.0.1:8000";

        private const string TokenKey = "nb9_token";
        private const string ExpiresAtKey = "nb9_expires_at";
        private const string UsernameKey = "nb9_username";

        public static bool HasToken =>
            !string.IsNullOrEmpty(PlayerPrefs.GetString(TokenKey, string.Empty));

        public static string CurrentUsername =>
            PlayerPrefs.GetString(UsernameKey, string.Empty);

        public static void ClearSession()
        {
            PlayerPrefs.DeleteKey(TokenKey);
            PlayerPrefs.DeleteKey(ExpiresAtKey);
            PlayerPrefs.DeleteKey(UsernameKey);
            PlayerPrefs.Save();
        }

        /// <summary>注册账号。成功后不会自动登录，通常接着调用 Login。</summary>
        public IEnumerator Register(string username, string password,
            Action<UserInfo> onSuccess, Action<string> onError)
        {
            string body = JsonUtility.ToJson(new Credentials { username = username, password = password });
            yield return Send("POST", "/auth/register", body, false, (status, text) =>
            {
                if (status == 200 || status == 201)
                {
                    onSuccess?.Invoke(JsonUtility.FromJson<UserInfo>(text));
                }
                else
                {
                    onError?.Invoke(BuildErrorMessage(status, text));
                }
            });
        }

        /// <summary>登录并保存令牌，成功后进入主场景。</summary>
        public IEnumerator Login(string username, string password,
            Action<UserInfo> onSuccess, Action<string> onError)
        {
            string body = JsonUtility.ToJson(new Credentials { username = username, password = password });
            yield return Send("POST", "/auth/login", body, false, (status, text) =>
            {
                if (status == 200)
                {
                    TokenResponse response = JsonUtility.FromJson<TokenResponse>(text);
                    SaveSession(response);
                    onSuccess?.Invoke(response.user);
                }
                else
                {
                    onError?.Invoke(BuildErrorMessage(status, text));
                }
            });
        }

        /// <summary>启动时校验本地令牌：通过进入主场景，否则回登录页。</summary>
        public IEnumerator CheckSession(Action<UserInfo> onSuccess, Action onUnauthorized, Action<string> onError)
        {
            if (!HasToken || IsSessionExpired())
            {
                ClearSession();
                onUnauthorized?.Invoke();
                yield break;
            }

            yield return Send("GET", "/auth/me", null, true, (status, text) =>
            {
                if (status == 200)
                {
                    onSuccess?.Invoke(JsonUtility.FromJson<UserInfo>(text));
                }
                else if (status == 401)
                {
                    ClearSession();
                    onUnauthorized?.Invoke();
                }
                else
                {
                    onError?.Invoke(BuildErrorMessage(status, text));
                }
            });
        }

        /// <summary>退出登录：通知后端（忽略失败）后清空本地令牌与用户信息。</summary>
        public IEnumerator Logout(Action onDone)
        {
            if (HasToken)
            {
                yield return Send("POST", "/auth/logout", null, true, (status, text) => { });
            }
            ClearSession();
            onDone?.Invoke();
        }

        /// <summary>调用需要登录的 GET 接口；401 时清会话并触发 onUnauthorized。</summary>
        public IEnumerator GetProtected(string path, Action<string> onSuccess, Action onUnauthorized, Action<string> onError)
        {
            yield return Send("GET", path, null, true, (status, text) =>
            {
                if (status == 200)
                {
                    onSuccess?.Invoke(text);
                }
                else if (status == 401)
                {
                    ClearSession();
                    onUnauthorized?.Invoke();
                }
                else
                {
                    onError?.Invoke(BuildErrorMessage(status, text));
                }
            });
        }

        private void SaveSession(TokenResponse response)
        {
            long expiresAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + response.expires_in;
            PlayerPrefs.SetString(TokenKey, response.token);
            PlayerPrefs.SetString(ExpiresAtKey, expiresAt.ToString(CultureInfo.InvariantCulture));
            PlayerPrefs.SetString(UsernameKey, response.user.username);
            PlayerPrefs.Save();
        }

        private static bool IsSessionExpired()
        {
            string raw = PlayerPrefs.GetString(ExpiresAtKey, string.Empty);
            if (!long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long expiresAt))
            {
                return true;
            }
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds() >= expiresAt;
        }

        private IEnumerator Send(string method, string path, string jsonBody, bool withAuth,
            Action<int, string> onResult)
        {
            string url = baseUrl.TrimEnd('/') + path;
            using (UnityWebRequest request = new UnityWebRequest(url, method))
            {
                if (jsonBody != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                    request.SetRequestHeader("Content-Type", "application/json");
                }
                request.downloadHandler = new DownloadHandlerBuffer();
                if (withAuth && HasToken)
                {
                    request.SetRequestHeader("Authorization", "Bearer " + PlayerPrefs.GetString(TokenKey));
                }
                request.timeout = 10;

                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.ConnectionError ||
                    request.result == UnityWebRequest.Result.DataProcessingError)
                {
                    onResult?.Invoke(0, "无法连接服务器，请检查网络");
                    yield break;
                }

                onResult?.Invoke((int)request.responseCode, request.downloadHandler.text);
            }
        }

        private static string BuildErrorMessage(int status, string body)
        {
            if (status == 0)
            {
                return string.IsNullOrEmpty(body) ? "无法连接服务器，请检查网络" : body;
            }
            if (!string.IsNullOrEmpty(body))
            {
                try
                {
                    ErrorResponse error = JsonUtility.FromJson<ErrorResponse>(body);
                    if (error != null && !string.IsNullOrEmpty(error.message))
                    {
                        return error.message;
                    }
                }
                catch (Exception)
                {
                    // 响应不是预期 JSON 时退回按状态码提示
                }
            }
            switch (status)
            {
                case 401: return "用户名或密码错误";
                case 409: return "用户名已存在";
                case 422: return "参数不合规，请检查输入";
                case 429: return "操作过于频繁，请稍后再试";
                default: return "服务器异常（" + status + "），请稍后再试";
            }
        }
    }
}
