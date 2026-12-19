using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NB9.AI
{
    /// <summary>
    /// 助手界面：桌面 IMGUI（F2 开关，文本输入/发送/确认/取消/停止/关闭）+ XR 世界空间只读面板
    /// （仿 ExhibitWorldUI 风格，挂相机下，不依赖 EventSystem/GraphicRaycaster）。
    /// 面板打开时 RuntimeAiManager 与 VrSceneMenu.BlocksInteraction 互斥，不抢现有输入。
    /// </summary>
    public class AiUiPresenter : MonoBehaviour
    {
        class ChatLine
        {
            public string role;
            public string text;
        }

        RuntimeAiManager manager;
        readonly List<ChatLine> lines = new List<ChatLine>(64);
        string inputText = string.Empty;
        Vector2 scroll;
        bool open;
        bool wantFocus;
        GUIStyle panelStyle;
        GUIStyle userStyle;
        GUIStyle assistantStyle;
        GUIStyle systemStyle;
        GUIStyle statusStyle;
        GUIStyle titleStyle;

        string pendingDescription = string.Empty;
        bool hasPending;

        // XR 世界空间
        GameObject worldRoot;
        Canvas worldCanvas;
        Text worldTitle;
        Text worldBody;
        Camera worldCamera;

        public string InputText { get { return inputText; } set { inputText = value ?? string.Empty; } }
        public bool IsOpen { get { return open; } }
        public int LineCount { get { return lines.Count; } }
        public string LastLineText { get { return lines.Count > 0 ? lines[lines.Count - 1].text : string.Empty; } }

        public void Initialize(RuntimeAiManager mgr)
        {
            manager = mgr;
            EnsureWorldCanvas();
        }

        public void SetInputText(string text) { inputText = text ?? string.Empty; }

        public void SubmitCurrentInput()
        {
            string t = (inputText ?? string.Empty).Trim();
            if (t.Length == 0) return;
            inputText = string.Empty;
            if (manager != null) manager.SubmitText(t);
        }

        public void SetOpen(bool isOpen)
        {
            open = isOpen;
            if (isOpen)
            {
                wantFocus = true;
                scroll.y = float.MaxValue;
                EnsureWorldCanvas();
            }
            bool showWorld = isOpen && manager != null && manager.IsXrMode;
            if (worldRoot != null) worldRoot.SetActive(showWorld);
            RefreshWorld();
        }

        public void SetPending(string description, bool active)
        {
            pendingDescription = description ?? string.Empty;
            hasPending = active;
            RefreshWorld();
        }

        public void AddMessage(string role, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            lines.Add(new ChatLine { role = role ?? "system", text = text });
            while (lines.Count > 100) lines.RemoveAt(0);
            scroll.y = float.MaxValue;
            RefreshWorld();
            if (role == "assistant" || role == "system") Debug.Log("[AI][" + role + "] " + text);
        }

        void Update()
        {
            if (manager == null) manager = RuntimeAiManager.Instance;
            if (worldRoot == null) EnsureWorldCanvas();
            bool showWorld = open && manager != null && manager.IsXrMode;
            if (showWorld && worldRoot == null) EnsureWorldCanvas();
            if (worldRoot != null && worldRoot.activeSelf != showWorld) worldRoot.SetActive(showWorld);
        }

        // ------------------------------------------------------------------ 桌面 IMGUI
        void EnsureStyles()
        {
            if (panelStyle != null) return;
            Font font = null;
            try { font = NB9.Exhibits.ExhibitStyle.Typeface; } catch (System.Exception) { font = null; }
            if (bgTex == null)
            {
                bgTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                bgTex.SetPixel(0, 0, Color.white);
                bgTex.Apply();
                bgTex.hideFlags = HideFlags.HideAndDontSave;
            }
            panelStyle = new GUIStyle(GUI.skin.box);
            panelStyle.alignment = TextAnchor.UpperLeft;
            panelStyle.padding = new RectOffset(8, 8, 8, 8);
            userStyle = new GUIStyle(GUI.skin.label);
            userStyle.wordWrap = true;
            userStyle.normal.textColor = new Color(0.68f, 0.88f, 1f);
            userStyle.fontStyle = FontStyle.Bold;
            assistantStyle = new GUIStyle(GUI.skin.label);
            assistantStyle.wordWrap = true;
            assistantStyle.normal.textColor = new Color(1f, 0.95f, 0.82f);
            systemStyle = new GUIStyle(GUI.skin.label);
            systemStyle.wordWrap = true;
            systemStyle.normal.textColor = new Color(0.65f, 0.9f, 0.72f);
            statusStyle = new GUIStyle(GUI.skin.label);
            statusStyle.wordWrap = true;
            statusStyle.fontSize = 12;
            statusStyle.normal.textColor = new Color(0.82f, 0.86f, 0.92f);
            titleStyle = new GUIStyle(GUI.skin.label);
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.fontSize = 15;
            titleStyle.normal.textColor = new Color(1f, 0.86f, 0.6f);
            if (font != null)
            {
                userStyle.font = font;
                assistantStyle.font = font;
                systemStyle.font = font;
                statusStyle.font = font;
                titleStyle.font = font;
            }
        }

        Texture2D bgTex;

        void OnDestroy()
        {
            if (bgTex != null) Destroy(bgTex);
            if (worldRoot != null) Destroy(worldRoot);
        }

        void OnGUI()
        {
            if (manager == null || !manager.IsPanelOpen || manager.IsXrMode) return;
            if (Event.current == null) return;
            try
            {
                EnsureStyles();
                DrawImGui();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[AI] 助手面板绘制异常: " + ex.Message);
            }
        }

        void DrawImGui()
        {
            float s = Mathf.Clamp(Screen.height / 720f, 0.85f, 1.8f);
            float w = 560f * s;
            float h = Mathf.Min(380f * s, Screen.height - 150f * s);
            float x = 16f * s;
            float y = Mathf.Max(8f * s, Screen.height - h - 86f * s);

            if (bgTex != null)
            {
                Color oldColor = GUI.color;
                GUI.color = new Color(0.055f, 0.07f, 0.10f, 0.96f);
                GUI.DrawTexture(new Rect(x, y, w, h), bgTex, ScaleMode.StretchToFill, true);
                GUI.color = oldColor;
            }

            GUILayout.BeginArea(new Rect(x + 12f * s, y + 10f * s, w - 24f * s, h - 20f * s));
            GUILayout.BeginHorizontal();
            GUILayout.Label(manager.Provider != null && !manager.Provider.IsMock ? "AI 助手（DeepSeek · 后端代理）" : "离线 AI 助手（Mock · 不联网）", titleStyle, GUILayout.ExpandWidth(true));
            if (GUILayout.Button("关闭 [" + manager.toggleKey + "]", GUILayout.Width(96f * s), GUILayout.Height(24f * s)))
            {
                manager.ClosePanel();
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                return;
            }
            GUILayout.EndHorizontal();

            string providerName = manager.Provider != null ? manager.Provider.Name : "none";
            string providerStatus = string.IsNullOrEmpty(manager.ProviderStatus) ? "mock-only" : manager.ProviderStatus;
            bool cloudReady = manager.Provider != null && !manager.Provider.IsMock && manager.ProviderConfig != null && manager.ProviderConfig.IsCloudConfigured;
            string asrState = cloudReady && manager.ProviderConfig.AllowAudioUpload ? "on" : "off";
            string ttsState = cloudReady ? "on" : "off";
            string voiceState = "idle";
            if (manager.Voice != null)
            {
                if (manager.Voice.IsRecording) voiceState = "录音中";
                else if (manager.Voice.IsTranscribing) voiceState = "转写中";
                else if (manager.Voice.IsSynthesizing) voiceState = "TTS合成中";
                else if (manager.Voice.IsSpeakingTts) voiceState = "TTS播放中";
            }
            GUILayout.Label("Provider=" + providerName + " [" + providerStatus + "]  ASR=" + asrState + "  TTS=" + ttsState + "  语音=" + voiceState +
                            "  工具=" + AiToolRegistry.ToolsVersion + "  模式=" + (manager.IsXrMode ? "XR" : "Desktop") + "  会话=" + manager.SessionId, statusStyle);

            if (hasPending || (manager.Voice != null && manager.Voice.HasPendingVision))
            {
                bool visionPending = manager.Voice != null && manager.Voice.HasPendingVision;
                string desc = visionPending ? ("上传当前镜头截图并识别：" + manager.Voice.PendingVisionQuestion) : pendingDescription;
                GUILayout.Box("待确认：" + desc + "（30 秒内有效）", GUILayout.ExpandWidth(true));
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("确认执行", GUILayout.Height(26f * s)))
                {
                    if (visionPending) manager.Voice.ConfirmVision(true);
                    else manager.ConfirmPending(true);
                }
                if (GUILayout.Button("取消", GUILayout.Height(26f * s)))
                {
                    if (visionPending) manager.Voice.ConfirmVision(false);
                    else manager.ConfirmPending(false);
                }
                GUILayout.EndHorizontal();
            }

            scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            for (int i = 0; i < lines.Count; i++)
            {
                string prefix = lines[i].role == "user" ? "你：" : (lines[i].role == "assistant" ? "助手：" : "系统：");
                GUIStyle style = lines[i].role == "user" ? userStyle : (lines[i].role == "assistant" ? assistantStyle : systemStyle);
                GUILayout.Label(prefix + lines[i].text, style, GUILayout.ExpandWidth(true));
            }
            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            if (manager.Voice != null)
            {
                bool rec = manager.Voice.IsRecording;
                if (GUILayout.Button(rec ? "停止录音并转写" : "语音提问（最长12秒）", GUILayout.Height(26f * s)))
                    manager.Voice.ToggleRecording();
                if (GUILayout.Button("我面前是什么", GUILayout.Width(120f * s), GUILayout.Height(26f * s)))
                    manager.RequestVisionQuestion("请描述我面前看到的展品。");
                if (manager.Voice.IsSpeakingTts || manager.Voice.IsSynthesizing)
                {
                    if (GUILayout.Button("停止播报", GUILayout.Width(84f * s), GUILayout.Height(26f * s)))
                        manager.Voice.StopSpeaking("stop_button");
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUI.SetNextControlName("AiInputField");
            string next = GUILayout.TextField(inputText, GUILayout.ExpandWidth(true), GUILayout.Height(26f * s));
            if (next != inputText) inputText = next;
            bool submit = false;
            if (Event.current != null && Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter))
            {
                submit = true;
                Event.current.Use();
            }
            if (GUILayout.Button("发送", GUILayout.Width(64f * s), GUILayout.Height(26f * s))) submit = true;
            if (GUILayout.Button("停止", GUILayout.Width(64f * s), GUILayout.Height(26f * s)))
            {
                if (manager.IsAiMoving || manager.HasPending) manager.StopAiMove("stop_button");
                else manager.SubmitText("停下");
            }
            GUILayout.EndHorizontal();

            GUILayout.Label("示例：去大厅 / 停下 / 播放羽人竞渡纹铜钺导览 / 我面前是什么 / 当前任务 / 隐藏并恢复展品", statusStyle);
            GUILayout.EndArea();

            if (wantFocus && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl("AiInputField");
                wantFocus = false;
            }
            if (submit) SubmitCurrentInput();
        }

        // ------------------------------------------------------------------ XR 世界空间只读面板
        void EnsureWorldCanvas()
        {
            if (worldRoot != null) return;
            try
            {
                worldRoot = new GameObject("_AiWorldCanvas");
                worldRoot.transform.SetParent(transform, false);
                worldCanvas = worldRoot.AddComponent<Canvas>();
                worldCanvas.renderMode = RenderMode.WorldSpace;
                worldCanvas.sortingOrder = 50;
                RectTransform rt = worldRoot.GetComponent<RectTransform>();
                if (rt == null) rt = worldRoot.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(760f, 460f);
                rt.localScale = new Vector3(0.0012f, 0.0012f, 0.0012f);

                GameObject bg = new GameObject("Bg");
                bg.transform.SetParent(worldRoot.transform, false);
                Image img = bg.AddComponent<Image>();
                img.color = new Color(0.06f, 0.08f, 0.12f, 0.9f);
                RectTransform bgRt = bg.GetComponent<RectTransform>();
                bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one; bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;

                Font font = null;
                try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (System.Exception) { font = null; }

                worldTitle = CreateText("Title", worldRoot.transform, font, 36, new Color(1f, 0.87f, 0.62f), TextAnchor.UpperLeft);
                RectTransform tr = worldTitle.rectTransform;
                tr.anchorMin = new Vector2(0f, 1f); tr.anchorMax = new Vector2(1f, 1f); tr.pivot = new Vector2(0f, 1f);
                tr.anchoredPosition = new Vector2(24f, -18f); tr.sizeDelta = new Vector2(-48f, 44f);

                worldBody = CreateText("Body", worldRoot.transform, font, 26, new Color(0.94f, 0.96f, 1f), TextAnchor.UpperLeft);
                RectTransform br = worldBody.rectTransform;
                br.anchorMin = new Vector2(0f, 0f); br.anchorMax = new Vector2(1f, 1f); br.pivot = new Vector2(0f, 1f);
                br.offsetMin = new Vector2(24f, 24f); br.offsetMax = new Vector2(-24f, -72f);

                worldRoot.SetActive(open);
                TryAttachToCamera();
                RefreshWorld();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[AI] XR 世界空间面板创建失败（忽略，IMGUI 仍可用）: " + ex.Message);
            }
        }

        static Text CreateText(string name, Transform parent, Font font, int size, Color color, TextAnchor anchor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Text t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.supportRichText = false;
            t.raycastTarget = false;
            return t;
        }

        void TryAttachToCamera()
        {
            if (worldRoot == null) return;
            Camera cam = Camera.main;
            if (cam == null && manager != null) cam = manager.GetComponentInChildren<Camera>();
            if (cam == null) return;
            if (worldCamera == cam && worldRoot.transform.parent == cam.transform) return;
            worldCamera = cam;
            worldRoot.transform.SetParent(cam.transform, false);
            worldRoot.transform.localPosition = new Vector3(0f, -0.16f, 1.25f);
            worldRoot.transform.localRotation = Quaternion.identity;
            worldRoot.transform.localScale = new Vector3(0.0012f, 0.0012f, 0.0012f);
        }

        void RefreshWorld()
        {
            if (worldTitle == null || worldBody == null || manager == null) return;
            worldTitle.text = manager.Provider != null && !manager.Provider.IsMock ? "AI 助手（DeepSeek · 后端代理）" : "离线 AI 助手（Mock）｜不联网";
            string body = string.Empty;
            if (hasPending) body += "【待确认】" + (manager.Voice != null && manager.Voice.HasPendingVision
                ? ("上传截图并识别：" + manager.Voice.PendingVisionQuestion)
                : pendingDescription) + "\n\n";
            if (manager.HasPending && !hasPending) body += "【待确认】" + manager.PendingDescription + "\n\n";
            int start = Mathf.Max(0, lines.Count - 6);
            for (int i = start; i < lines.Count; i++)
            {
                string prefix = lines[i].role == "user" ? "你：" : (lines[i].role == "assistant" ? "助手：" : "系统：");
                body += prefix + lines[i].text + "\n";
            }
            if (string.IsNullOrEmpty(body)) body = manager.Provider != null && !manager.Provider.IsMock ? "输入文本指令；云端失败会自动回退离线 Mock。" : "输入文本指令或说出命令词；离线 Mock 不接云端 ASR/TTS。";
            worldBody.text = body;
        }
    }
}