using System;
using System.Collections;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace Museum.Preview
{
    /// <summary>
    /// VR 展厅启动页（中文登录界面）。
    ///
    /// 风格与 PanoramaHUD 保持一致：OnGUI + 系统微软雅黑字体、深色半透明卡片、
    /// 琥珀色强调条、白色中文文案，不依赖任何 UI 包与字体资源。
    ///
    /// 前后端交互：
    /// 1) 点击「登录」或按 Enter → 客户端先做非空与格式校验；
    /// 2) POST {baseUrl}/auth/login，JSON 请求体 {"username": "...", "password": "..."}；
    /// 3) 200 → 解析 token / expires_in / user，保存到 PlayerPrefs，短暂提示后
    ///    SceneManager.LoadScene(museumSceneName) 进入宁波博物馆漫游场景；
    /// 4) 401/409/422/429 或网络异常 → 显示中文错误，保持在当前登录页。
    /// </summary>
    public class LoginScreen : MonoBehaviour
    {
        [Header("后端接口")]
        [Tooltip("本机调试 127.0.0.1；PICO 真机联调改为电脑局域网 IP")]
        public string baseUrl = "http://127.0.0.1:8000";
        public string loginPath = "/auth/login";
        public float requestTimeout = 10f;

        [Header("场景切换")]
        [Tooltip("登录成功后加载的漫游场景名（必须在 Build Settings 中）")]
        public string museumSceneName = "SampleScene";
        [Tooltip("验证通过后停留提示的时间（秒），然后切换场景")]
        public float successDelay = 0.7f;

        [Header("演示账号（仅课程演示，可留空）")]
        public string demoUsername = "3260443011";
        public string demoPassword = "lzc";

        // 会话只保存令牌与用户名，绝不保存密码
        public const string TokenKey = "nb9_token";
        public const string ExpiresAtKey = "nb9_expires_at";
        public const string UsernameKey = "nb9_username";

        enum Phase { Input, Submitting, Success, Transitioning }

        [Serializable]
        class LoginRequest
        {
            public string username;
            public string password;
        }

        [Serializable]
        class LoginUser
        {
            public int id;
            public string username;
        }

        [Serializable]
        class LoginResponse
        {
            public string token;
            public int expires_in;
            public LoginUser user;
        }

        [Serializable]
        class ErrorResponse
        {
            public string code;
            public string message;
        }

        const string FocusUser = "MuseumLogin_Username";
        const string FocusPass = "MuseumLogin_Password";

        Phase phase = Phase.Input;
        string usernameInput = "";
        string passwordInput = "";
        string statusMessage = "";
        int statusKind; // 0 = 无，1 = 错误，2 = 成功
        float successAt;
        bool focusRequested;

        Font font;
        Texture2D white;
        Texture2D bgTexture;
        Texture2D glowTexture;
        GUIStyle eyebrowStyle, titleStyle, subtitleStyle, labelStyle, fieldStyle,
                 buttonLabelStyle, statusStyle, hintStyle, brandTitleStyle, brandSubStyle, footerStyle;
        bool stylesReady;

        static readonly Color Amber = new Color(0.92f, 0.62f, 0.22f, 0.95f);
        static readonly Color AmberBright = new Color(0.98f, 0.70f, 0.30f, 1f);
        static readonly Color Ink = new Color(0.075f, 0.065f, 0.045f, 1f);
        static readonly Color ErrorText = new Color(1f, 0.84f, 0.80f, 1f);
        static readonly Color SuccessText = new Color(0.62f, 0.92f, 0.74f, 1f);

        public bool IsSubmitting { get { return phase != Phase.Input; } }
        public string StatusMessage { get { return statusMessage; } }

        void Awake()
        {
            font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "SimSun", "Arial" }, 18);
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            white = MakeTexture(Color.white);
            bgTexture = MakeGradient(
                new Color(0.055f, 0.115f, 0.125f, 1f),
                new Color(0.012f, 0.018f, 0.022f, 1f));
            glowTexture = MakeGlow(96, new Color(0.92f, 0.62f, 0.22f, 0.16f));

            usernameInput = demoUsername ?? "";
            passwordInput = demoPassword ?? "";

            // 启动页需要鼠标操作输入框与按钮
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>点击「登录」按钮或按 Enter 时调用；也便于自动化验证。</summary>
        public void Submit()
        {
            if (phase != Phase.Input) return;

            string u = (usernameInput ?? "").Trim();
            string p = passwordInput ?? "";

            if (string.IsNullOrEmpty(u)) { SetStatus(1, "请输入账号"); return; }
            if (!IsValidUsername(u)) { SetStatus(1, "账号需为 3-20 位字母、数字或下划线"); return; }
            if (string.IsNullOrEmpty(p)) { SetStatus(1, "请输入密码"); return; }
            if (p.Length < 3 || p.Length > 64) { SetStatus(1, "密码长度需为 3-64 位"); return; }

            usernameInput = u;
            phase = Phase.Submitting;
            SetStatus(0, "");
            StartCoroutine(LoginRoutine(u, p));
        }

        static bool IsValidUsername(string u)
        {
            if (u.Length < 3 || u.Length > 20) return false;
            for (int i = 0; i < u.Length; i++)
            {
                char c = u[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
                          (c >= '0' && c <= '9') || c == '_';
                if (!ok) return false;
            }
            return true;
        }

        IEnumerator LoginRoutine(string user, string pwd)
        {
            string url = (baseUrl ?? "").TrimEnd('/') + loginPath;
            string json = JsonUtility.ToJson(new LoginRequest { username = user, password = pwd });

            using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = Mathf.Max(1, Mathf.RoundToInt(requestTimeout));

                // Unity 默认禁止 http:// 请求（InsecureHttpOption），发送时可能直接抛异常，
                // 这里兜底恢复按钮状态，避免界面一直停在“正在验证”。
                UnityWebRequestAsyncOperation operation = null;
                try
                {
                    operation = request.SendWebRequest();
                }
                catch (Exception ex)
                {
                    SetStatus(1, "请求发送失败：" + ex.Message +
                        "（请确认 Player Settings 已允许 HTTP 下载）");
                    phase = Phase.Input;
                    yield break;
                }

                yield return operation;

                // 网络层失败：连不上后端或超时
                if (request.result == UnityWebRequest.Result.ConnectionError ||
                    request.result == UnityWebRequest.Result.DataProcessingError)
                {
                    string err = request.error ?? "";
                    bool timeout = err.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0;
                    SetStatus(1, timeout
                        ? "请求超时，请检查网络后重试"
                        : "无法连接后端服务，请确认后端已启动（" + baseUrl + "）");
                    phase = Phase.Input;
                    yield break;
                }

                int statusCode = (int)request.responseCode;
                string text = request.downloadHandler != null ? request.downloadHandler.text : "";

                if (statusCode == 200)
                {
                    LoginResponse response = null;
                    try { response = JsonUtility.FromJson<LoginResponse>(text); }
                    catch (Exception) { }

                    if (response == null || string.IsNullOrEmpty(response.token) || response.user == null)
                    {
                        SetStatus(1, "登录响应格式异常，请检查后端版本");
                        phase = Phase.Input;
                        yield break;
                    }

                    SaveSession(response);
                    phase = Phase.Success;
                    successAt = Time.unscaledTime;
                    SetStatus(2, "验证通过，正在进入宁波博物馆漫游场景…");
                    yield break;
                }

                // 业务失败（401 凭证错误 / 429 限流 / 422 参数不合规等）
                string message = ParseErrorMessage(text);
                if (string.IsNullOrEmpty(message)) message = DefaultErrorMessage(statusCode);
                SetStatus(1, message);
                phase = Phase.Input;
            }
        }

        void SaveSession(LoginResponse response)
        {
            long expiresAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + response.expires_in;
            PlayerPrefs.SetString(TokenKey, response.token);
            PlayerPrefs.SetString(ExpiresAtKey, expiresAt.ToString(CultureInfo.InvariantCulture));
            PlayerPrefs.SetString(UsernameKey, response.user.username);
            PlayerPrefs.Save();
        }

        static string ParseErrorMessage(string body)
        {
            if (string.IsNullOrEmpty(body)) return null;
            try
            {
                ErrorResponse error = JsonUtility.FromJson<ErrorResponse>(body);
                if (error != null && !string.IsNullOrEmpty(error.message)) return error.message;
            }
            catch (Exception) { }
            return null;
        }

        static string DefaultErrorMessage(int status)
        {
            switch (status)
            {
                case 401: return "账号或密码错误";
                case 409: return "账号已存在";
                case 422: return "账号或密码格式不符合要求";
                case 429: return "尝试过于频繁，请稍后再试";
                default: return "登录失败（HTTP " + status + "），请稍后再试";
            }
        }

        void SetStatus(int kind, string message)
        {
            statusKind = kind;
            statusMessage = kind == 0 ? "" : (message ?? "");
        }

        void Update()
        {
            if (!Application.isPlaying) return;

            if (phase == Phase.Input &&
                (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                Submit();
            }
            else if (phase == Phase.Success && Time.unscaledTime - successAt >= successDelay)
            {
                LoadMuseumScene();
            }
        }

        void LoadMuseumScene()
        {
            phase = Phase.Transitioning;
            if (string.IsNullOrEmpty(museumSceneName) ||
                !Application.CanStreamedLevelBeLoaded(museumSceneName))
            {
                phase = Phase.Input;
                SetStatus(1, "找不到漫游场景「" + museumSceneName + "」，请检查 Build Settings");
                return;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene(museumSceneName, LoadSceneMode.Single);
        }

        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;

            eyebrowStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            eyebrowStyle.normal.textColor = new Color(0.62f, 0.86f, 0.82f, 0.95f);

            titleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            titleStyle.normal.textColor = new Color(1f, 1f, 1f, 0.97f);

            subtitleStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, wordWrap = true };
            subtitleStyle.normal.textColor = new Color(1f, 1f, 1f, 0.62f);

            labelStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            labelStyle.normal.textColor = new Color(1f, 1f, 1f, 0.76f);

            fieldStyle = new GUIStyle(GUI.skin.textField);
            fieldStyle.font = font;
            fieldStyle.alignment = TextAnchor.MiddleLeft;
            fieldStyle.wordWrap = false;
            fieldStyle.clipping = TextClipping.Clip;
            fieldStyle.normal.background = null;
            fieldStyle.hover.background = null;
            fieldStyle.active.background = null;
            fieldStyle.focused.background = null;
            fieldStyle.border = new RectOffset(0, 0, 0, 0);
            fieldStyle.margin = new RectOffset(0, 0, 0, 0);
            fieldStyle.normal.textColor = new Color(1f, 1f, 1f, 0.96f);
            fieldStyle.hover.textColor = new Color(1f, 1f, 1f, 0.96f);
            fieldStyle.focused.textColor = Color.white;

            buttonLabelStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };

            statusStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, wordWrap = true };

            hintStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.46f);

            brandTitleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            brandTitleStyle.normal.textColor = new Color(1f, 1f, 1f, 0.92f);

            brandSubStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            brandSubStyle.normal.textColor = new Color(1f, 0.86f, 0.62f, 0.82f);

            footerStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            footerStyle.normal.textColor = new Color(1f, 1f, 1f, 0.38f);
        }

        void OnGUI()
        {
            if (!Application.isPlaying) return;
            EnsureStyles();

            float w = Screen.width;
            float h = Screen.height;
            float s = Mathf.Clamp(h / 1080f, 0.72f, 1.25f);

            GUI.skin.settings.cursorColor = new Color(1f, 0.84f, 0.58f, 1f);
            GUI.skin.settings.selectionColor = new Color(0.92f, 0.62f, 0.22f, 0.35f);

            // 背景：深青墨色渐变 + 右侧暖色光晕
            GUI.DrawTexture(new Rect(0f, 0f, w, h), bgTexture, ScaleMode.StretchToFill);
            float glowSize = Mathf.Min(w, h) * 0.95f;
            GUI.DrawTexture(new Rect(w - glowSize * 0.82f, -glowSize * 0.25f, glowSize, glowSize),
                glowTexture, ScaleMode.StretchToFill);

            DrawBrand(w, h, s);

            float cardW = Mathf.Min(w - 40f * s, 640f * s);
            float cardH = 520f * s;
            float cardX = (w - cardW) * 0.5f;
            float cardY = (h - cardH) * 0.5f;

            // 卡片：深色半透明底 + 细边框 + 顶部琥珀色条（与 HUD 统一）
            DrawRect(new Rect(cardX, cardY, cardW, cardH), new Color(0.035f, 0.045f, 0.052f, 0.88f));
            DrawBorder(new Rect(cardX, cardY, cardW, cardH), new Color(1f, 1f, 1f, 0.10f), 1f * s);
            DrawRect(new Rect(cardX, cardY, cardW, 4f * s), Amber);

            float pad = 46f * s;
            float x = cardX + pad;
            float cw = cardW - pad * 2f;
            float y = cardY + 40f * s;

            eyebrowStyle.fontSize = Mathf.RoundToInt(12f * s);
            GUI.Label(new Rect(x, y, cw, 18f * s), "NINGBO MUSEUM · VIRTUAL EXHIBITION", eyebrowStyle);
            y += 26f * s;

            titleStyle.fontSize = Mathf.RoundToInt(29f * s);
            GUI.Label(new Rect(x, y, cw, 40f * s), "欢迎进入虚拟展厅", titleStyle);
            y += 46f * s;

            subtitleStyle.fontSize = Mathf.RoundToInt(13f * s);
            GUI.Label(new Rect(x, y, cw, 26f * s), "使用展厅账号登录，验证通过后进入宁波博物馆漫游场景。", subtitleStyle);
            y += 30f * s;

            DrawRect(new Rect(x, y, cw, 1f * s), new Color(1f, 1f, 1f, 0.10f));
            y += 20f * s;

            bool interactive = phase == Phase.Input;
            bool wasEnabled = GUI.enabled;

            // ---- 账号 ----
            labelStyle.fontSize = Mathf.RoundToInt(13f * s);
            GUI.Label(new Rect(x, y, cw, 18f * s), "账号", labelStyle);
            y += 22f * s;

            Rect userRect = new Rect(x, y, cw, 48f * s);
            DrawTextFieldBg(userRect);
            fieldStyle.fontSize = Mathf.RoundToInt(16f * s);
            fieldStyle.padding = new RectOffset((int)(12f * s), (int)(12f * s), (int)(10f * s), (int)(8f * s));
            GUI.enabled = interactive;
            GUI.SetNextControlName(FocusUser);
            usernameInput = GUI.TextField(userRect, usernameInput ?? "", 20, fieldStyle);
            if (interactive && GUI.GetNameOfFocusedControl() == FocusUser)
                DrawBorder(userRect, AmberBright, 1.5f * s);
            GUI.enabled = wasEnabled;
            y += 48f * s + 14f * s;

            // ---- 密码 ----
            GUI.Label(new Rect(x, y, cw, 18f * s), "密码", labelStyle);
            y += 22f * s;

            Rect passRect = new Rect(x, y, cw, 48f * s);
            DrawTextFieldBg(passRect);
            GUI.enabled = interactive;
            GUI.SetNextControlName(FocusPass);
            passwordInput = GUI.PasswordField(passRect, passwordInput ?? "", '*', 64, fieldStyle);
            if (interactive && GUI.GetNameOfFocusedControl() == FocusPass)
                DrawBorder(passRect, AmberBright, 1.5f * s);
            GUI.enabled = wasEnabled;
            y += 48f * s + 12f * s;

            // ---- 错误 / 成功提示区（固定高度，消息出现时布局不跳动）----
            Rect statusRect = new Rect(x, y, cw, 44f * s);
            if (statusKind != 0)
            {
                Color bg = statusKind == 1
                    ? new Color(0.58f, 0.14f, 0.12f, 0.42f)
                    : new Color(0.10f, 0.38f, 0.26f, 0.42f);
                Color accent = statusKind == 1
                    ? new Color(1f, 0.48f, 0.40f, 0.95f)
                    : new Color(0.45f, 0.86f, 0.62f, 0.95f);
                DrawRect(statusRect, bg);
                DrawBorder(statusRect, new Color(accent.r, accent.g, accent.b, 0.35f), 1f * s);
                DrawRect(new Rect(statusRect.x, statusRect.y, 3f * s, statusRect.height), accent);
                statusStyle.fontSize = Mathf.RoundToInt(12.5f * s);
                statusStyle.normal.textColor = statusKind == 1 ? ErrorText : SuccessText;
                GUI.Label(new Rect(statusRect.x + 12f * s, statusRect.y + 2f * s,
                    statusRect.width - 20f * s, statusRect.height - 4f * s), statusMessage, statusStyle);
            }
            y += 44f * s + 8f * s;

            // ---- 登录按钮（提交中禁用并显示动态省略号 + 进度条）----
            Rect btnRect = new Rect(x, y, cw, 52f * s);
            bool hover = interactive && btnRect.Contains(Event.current.mousePosition);
            Color btnColor;
            if (phase == Phase.Submitting) btnColor = new Color(0.92f, 0.62f, 0.22f, 0.62f);
            else if (phase == Phase.Success || phase == Phase.Transitioning) btnColor = new Color(0.55f, 0.80f, 0.62f, 0.90f);
            else btnColor = hover ? AmberBright : Amber;
            DrawRect(btnRect, btnColor);

            if (phase == Phase.Submitting)
            {
                float segW = btnRect.width * 0.28f;
                float t = Mathf.PingPong(Time.unscaledTime * 0.9f, 1f);
                DrawRect(new Rect(btnRect.x + (btnRect.width - segW) * t,
                    btnRect.y + btnRect.height - 3f * s, segW, 3f * s),
                    new Color(0.08f, 0.07f, 0.05f, 0.55f));
            }

            GUI.enabled = interactive;
            if (GUI.Button(btnRect, GUIContent.none, GUIStyle.none)) Submit();
            GUI.enabled = wasEnabled;

            buttonLabelStyle.fontSize = Mathf.RoundToInt(16f * s);
            string btnLabel = "登 录";
            if (phase == Phase.Submitting)
            {
                int dots = 1 + (int)(Time.unscaledTime * 2.5f) % 3;
                btnLabel = "正在验证" + new string('.', dots);
                buttonLabelStyle.normal.textColor = new Color(0.10f, 0.08f, 0.05f, 0.72f);
            }
            else if (phase == Phase.Success)
            {
                btnLabel = "登录成功";
                buttonLabelStyle.normal.textColor = Ink;
            }
            else if (phase == Phase.Transitioning)
            {
                btnLabel = "正在进入展厅…";
                buttonLabelStyle.normal.textColor = Ink;
            }
            else
            {
                buttonLabelStyle.normal.textColor = Ink;
            }
            GUI.Label(btnRect, btnLabel, buttonLabelStyle);

            y += 52f * s + 16f * s;

            // ---- 底部提示 ----
            hintStyle.fontSize = Mathf.RoundToInt(12f * s);
            if (!string.IsNullOrEmpty(demoUsername))
            {
                GUI.Label(new Rect(x, y, cw, 18f * s),
                    "演示账号  " + demoUsername + "  /  " + (demoPassword ?? ""), hintStyle);
            }
            y += 20f * s;
            GUI.Label(new Rect(x, y, cw, 16f * s), "按 Enter 直接登录 · 验证失败将留在本页", hintStyle);

            // 首次进入把输入焦点放到账号框
            if (!focusRequested && Event.current.type == EventType.Repaint)
            {
                focusRequested = true;
                GUI.FocusControl(FocusUser);
            }
        }

        void DrawBrand(float w, float h, float s)
        {
            // 左上品牌区：与 PanoramaHUD 顶部一致的琥珀色竖条 + 标题 + 副标题
            float bx = 40f * s;
            float by = 32f * s;
            DrawRect(new Rect(bx, by + 2f * s, 5f * s, 42f * s), Amber);

            brandTitleStyle.fontSize = Mathf.RoundToInt(17f * s);
            GUI.Label(new Rect(bx + 16f * s, by - 2f * s, 520f * s, 26f * s),
                "宁波博物馆 · 沉浸式虚拟展厅", brandTitleStyle);

            brandSubStyle.fontSize = Mathf.RoundToInt(12f * s);
            GUI.Label(new Rect(bx + 16f * s, by + 22f * s, 520f * s, 20f * s),
                "NB9 · 登录入口", brandSubStyle);

            footerStyle.fontSize = Mathf.RoundToInt(11.5f * s);
            GUI.Label(new Rect(0f, h - 34f * s, w, 20f * s),
                "VR 展厅启动页 · 账号验证通过后进入「" + museumSceneName + "」漫游场景", footerStyle);
        }

        void DrawTextFieldBg(Rect r)
        {
            DrawRect(r, new Color(1f, 1f, 1f, 0.075f));
            DrawBorder(r, new Color(1f, 1f, 1f, 0.16f), 1f);
        }

        void DrawRect(Rect r, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, white);
            GUI.color = prev;
        }

        void DrawBorder(Rect r, Color color, float thickness)
        {
            DrawRect(new Rect(r.x, r.y, r.width, thickness), color);
            DrawRect(new Rect(r.x, r.yMax - thickness, r.width, thickness), color);
            DrawRect(new Rect(r.x, r.y, thickness, r.height), color);
            DrawRect(new Rect(r.xMax - thickness, r.y, thickness, r.height), color);
        }

        static Texture2D MakeTexture(Color c)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, c);
            tex.Apply();
            tex.hideFlags = HideFlags.HideAndDontSave;
            return tex;
        }

        static Texture2D MakeGradient(Color top, Color bottom)
        {
            const int height = 128;
            Texture2D tex = new Texture2D(1, height, TextureFormat.RGBA32, false);
            for (int i = 0; i < height; i++)
            {
                float t = i / (float)(height - 1);
                tex.SetPixel(0, i, Color.Lerp(bottom, top, t));
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            tex.hideFlags = HideFlags.HideAndDontSave;
            return tex;
        }

        static Texture2D MakeGlow(int size, Color color)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            float maxD = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), center) / maxD;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    tex.SetPixel(x, y, new Color(color.r, color.g, color.b, color.a * a));
                }
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            tex.hideFlags = HideFlags.HideAndDontSave;
            return tex;
        }

        void OnDestroy()
        {
            if (white != null) Destroy(white);
            if (bgTexture != null) Destroy(bgTexture);
            if (glowTexture != null) Destroy(glowTexture);
        }
    }
}
