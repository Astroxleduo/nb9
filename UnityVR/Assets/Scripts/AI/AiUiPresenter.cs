using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using NB9.Exhibits;

namespace NB9.AI
{
    /// <summary>
    /// 助手界面：桌面 IMGUI（F2 开关面板、F5/V 按住说话、文本输入/发送/确认/取消/停止/关闭）
    /// + 关闭面板时的悬浮播报/识别条 + XR 世界空间只读面板。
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
        bool wantBlur;
        bool textInputFocused;
        GUIStyle panelStyle;
        GUIStyle userStyle;
        GUIStyle assistantStyle;
        GUIStyle systemStyle;
        GUIStyle statusStyle;
        GUIStyle titleStyle;
        GUIStyle subtitleStyle;
        GUIStyle voiceHotStyle;

        string pendingDescription = string.Empty;
        bool hasPending;

        // 桌面 IMGUI 字体：优先系统黑体（覆盖任意 AI 中文文案），失败再回退 NB9Sans
        Font uiFont;
        bool ownsUiFont;
        Texture2D bgTex;

        // XR 世界空间
        GameObject worldRoot;
        Canvas worldCanvas;
        Text worldTitle;
        Text worldBody;
        Camera worldCamera;

        public string InputText { get { return inputText; } set { inputText = value ?? string.Empty; } }
        public bool IsOpen { get { return open; } }
        public bool IsTextInputFocused { get { return textInputFocused; } }
        public int LineCount { get { return lines.Count; } }
        public string LastLineText { get { return lines.Count > 0 ? lines[lines.Count - 1].text : string.Empty; } }

        public void Initialize(RuntimeAiManager mgr)
        {
            manager = mgr;
            EnsureUiFont();
            EnsureWorldCanvas();
        }

        public void SetInputText(string text) { inputText = text ?? string.Empty; }
        public void ReleaseInputFocus() { wantBlur = true; textInputFocused = false; }

        public void SubmitCurrentInput()
        {
            string t = (inputText ?? string.Empty).Trim();
            if (t.Length == 0) return;
            inputText = string.Empty;
            if (manager != null) manager.SubmitText(t);
        }

        public void SetOpen(bool isOpen, bool focusInput = true)
        {
            open = isOpen;
            if (isOpen)
            {
                wantFocus = focusInput;
                wantBlur = !focusInput;
                textInputFocused = false;
                scroll.y = float.MaxValue;
                EnsureWorldCanvas();
            }
            else
            {
                wantFocus = false;
                wantBlur = false;
                textInputFocused = false;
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
            if (role == "assistant" || role == "system") Nb9Log.V("[AI][" + role + "] " + text);
        }

        void Update()
        {
            if (manager == null) manager = RuntimeAiManager.Instance;
            if (worldRoot == null) EnsureWorldCanvas();
            bool showWorld = open && manager != null && manager.IsXrMode;
            if (showWorld && worldRoot == null) EnsureWorldCanvas();
            if (worldRoot != null && worldRoot.activeSelf != showWorld) worldRoot.SetActive(showWorld);
        }

        // ------------------------------------------------------------------ 字体/样式
        void EnsureUiFont()
        {
            if (uiFont != null) return;
            try
            {
                uiFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans SC", "PingFang SC", "SimHei", "Arial" }, 18);
                if (uiFont != null) { ownsUiFont = true; return; }
            }
            catch (System.Exception) { uiFont = null; }
            try { uiFont = ExhibitStyle.Typeface; } catch (System.Exception) { uiFont = null; }
        }

        void EnsureStyles()
        {
            if (panelStyle != null) return;
            EnsureUiFont();
            Font font = uiFont;
            if (bgTex == null)
            {
                bgTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                bgTex.SetPixel(0, 0, Color.white);
                bgTex.Apply();
                bgTex.hideFlags = HideFlags.HideAndDontSave;
            }
            float uiScale = Mathf.Clamp(Screen.height / 720f, 0.9f, 1.5f);
            panelStyle = new GUIStyle(GUI.skin.box);
            panelStyle.alignment = TextAnchor.UpperLeft;
            panelStyle.padding = new RectOffset(8, 8, 8, 8);
            userStyle = new GUIStyle(GUI.skin.label);
            userStyle.wordWrap = true;
            userStyle.fontSize = Mathf.RoundToInt(14f * uiScale);
            userStyle.normal.textColor = new Color(0.68f, 0.88f, 1f);
            userStyle.fontStyle = FontStyle.Bold;
            assistantStyle = new GUIStyle(GUI.skin.label);
            assistantStyle.wordWrap = true;
            assistantStyle.fontSize = Mathf.RoundToInt(14f * uiScale);
            assistantStyle.normal.textColor = new Color(1f, 0.95f, 0.82f);
            systemStyle = new GUIStyle(GUI.skin.label);
            systemStyle.wordWrap = true;
            systemStyle.fontSize = Mathf.RoundToInt(13f * uiScale);
            systemStyle.normal.textColor = new Color(0.65f, 0.9f, 0.72f);
            statusStyle = new GUIStyle(GUI.skin.label);
            statusStyle.wordWrap = true;
            statusStyle.fontSize = Mathf.RoundToInt(12f * uiScale);
            statusStyle.normal.textColor = new Color(0.82f, 0.86f, 0.92f);
            titleStyle = new GUIStyle(GUI.skin.label);
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.fontSize = Mathf.RoundToInt(18f * uiScale);
            titleStyle.normal.textColor = new Color(1f, 0.86f, 0.6f);
            subtitleStyle = new GUIStyle(GUI.skin.label);
            subtitleStyle.fontSize = Mathf.RoundToInt(11f * uiScale);
            subtitleStyle.normal.textColor = new Color(0.65f, 0.72f, 0.8f);
            subtitleStyle.alignment = TextAnchor.MiddleRight;
            voiceHotStyle = new GUIStyle(GUI.skin.label);
            voiceHotStyle.wordWrap = true;
            voiceHotStyle.fontSize = Mathf.RoundToInt(13f * uiScale);
            voiceHotStyle.fontStyle = FontStyle.Bold;
            voiceHotStyle.normal.textColor = new Color(1f, 0.72f, 0.42f);
            if (font != null)
            {
                userStyle.font = font;
                assistantStyle.font = font;
                systemStyle.font = font;
                statusStyle.font = font;
                titleStyle.font = font;
                subtitleStyle.font = font;
                voiceHotStyle.font = font;
            }
        }

        void OnDestroy()
        {
            if (bgTex != null) Destroy(bgTex);
            if (worldRoot != null) Destroy(worldRoot);
            if (ownsUiFont && uiFont != null) Destroy(uiFont);
        }

        void OnGUI()
        {
            if (manager == null || manager.IsXrMode) return;
            if (Event.current == null) return;
            try
            {
                EnsureStyles();
                if (manager.IsPanelOpen) DrawImGui();
                // R66：拆解/放大观察等沉浸态会抑制全景 HUD，此时隐藏顶部播报悬浮条，避免压住拆解标题与展品。
                else if (!Museum.Preview.PanoramaHUD.Suppressed) DrawVoiceOverlay();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[AI] 助手面板绘制异常: " + ex.Message);
            }
        }

        static void DrawPanelBg(Rect rect, Texture2D tex, Color color)
        {
            if (tex == null) return;
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, tex, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        void DrawImGui()
        {
            float s = Mathf.Clamp(Screen.height / 720f, 0.85f, 1.8f);
            float w = 620f * s;
            float h = Mathf.Min(460f * s, Screen.height - 105f * s);
            float x = 16f * s;
            float y = Mathf.Max(8f * s, Screen.height - h - 132f * s);

            DrawPanelBg(new Rect(x, y, w, h), bgTex, new Color(0.055f, 0.07f, 0.10f, 0.95f));
            DrawPanelBg(new Rect(x, y, w, 3f * s), bgTex, new Color(0.95f, 0.72f, 0.36f, 0.95f));

            GUILayout.BeginArea(new Rect(x + 14f * s, y + 10f * s, w - 28f * s, h - 20f * s));
            GUILayout.BeginHorizontal();
            GUILayout.Label("AI 助手", titleStyle, GUILayout.Width(84f * s));
            string providerText = manager.Provider != null && !manager.Provider.IsMock ? "DeepSeek · 云端代理" : "离线 Mock · 不联网";
            GUILayout.Label(providerText, subtitleStyle, GUILayout.ExpandWidth(true));
            if (GUILayout.Button("关闭 [" + manager.toggleKey + "]", GUILayout.Width(92f * s), GUILayout.Height(24f * s)))
            {
                manager.ClosePanel();
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                return;
            }
            GUILayout.EndHorizontal();

            HallManager hm = HallManager.Instance;
            string hallName = hm != null && hm.IsReady && hm.Current != null ? hm.Current.name : string.Empty;
            string friendly = string.IsNullOrEmpty(hallName)
                ? "可直接提问展品知识，或说“带我去青瓷厅”"
                : "当前在「" + hallName + "」· 可直接提问，或说“带我去XX厅”";
            GUILayout.Label(friendly, statusStyle);

            string voiceState = string.Empty;
            bool voiceHot = false;
            if (manager.Voice != null)
            {
                if (manager.Voice.IsRecording)
                {
                    voiceHot = true;
                    voiceState = "● 录音中 " + Mathf.CeilToInt(manager.Voice.RecordingSeconds) + " / " + AiVoiceController.MaxRecordSeconds +
                        " 秒 · 松开 " + manager.pushToTalkKey + " 自动发送，Esc 取消";
                }
                else if (manager.Voice.IsTranscribing) { voiceHot = true; voiceState = "正在识别语音…"; }
                else if (manager.Voice.IsSynthesizing || manager.Voice.IsSpeakingTts) voiceState = "正在播报…（按 " + manager.pushToTalkKey + " 可打断并提问）";
            }
            if (manager.IsProcessing)
            {
                voiceHot = true;
                voiceState = string.IsNullOrEmpty(voiceState) ? "AI 正在思考…" : voiceState + " · AI 正在思考…";
            }
            if (!string.IsNullOrEmpty(voiceState)) GUILayout.Label(voiceState, voiceHot ? voiceHotStyle : statusStyle);

            if (hasPending)
            {
                GUILayout.Box("待确认：" + pendingDescription + "（30 秒内有效）", GUILayout.ExpandWidth(true));
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("确认执行", GUILayout.Height(26f * s))) manager.ConfirmPending(true);
                if (GUILayout.Button("取消", GUILayout.Height(26f * s))) manager.ConfirmPending(false);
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

            if (manager.Voice != null)
            {
                GUILayout.BeginHorizontal();
                bool rec = manager.Voice.IsRecording;
                bool transcribing = manager.Voice.IsTranscribing;
                bool prevEnabled = GUI.enabled;
                GUI.enabled = !transcribing;
                string recLabel = rec
                    ? "■ 松开/点击结束并发送"
                    : (transcribing ? "正在识别语音…" : "● 按住 " + manager.pushToTalkKey + " 说话（松开自动发送）");
                if (GUILayout.Button(recLabel, GUILayout.Height(30f * s)))
                {
                    GUI.FocusControl("");
                    textInputFocused = false;
                    manager.Voice.ToggleRecording();
                }
                GUI.enabled = prevEnabled;
                if (GUILayout.Button("我面前是什么", GUILayout.Width(124f * s), GUILayout.Height(30f * s)))
                    manager.RequestVisionQuestion("请描述我面前看到的展品。");
                if (manager.Voice.IsSpeakingTts || manager.Voice.IsSynthesizing)
                {
                    if (GUILayout.Button("停止播报", GUILayout.Width(84f * s), GUILayout.Height(30f * s)))
                        manager.Voice.StopSpeaking("stop_button");
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            GUI.SetNextControlName("AiInputField");
            string next = GUILayout.TextField(inputText, GUILayout.ExpandWidth(true), GUILayout.Height(28f * s));
            if (next != inputText) inputText = next;
            bool submit = false;
            if (Event.current != null && Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter))
            {
                submit = true;
                Event.current.Use();
            }
            if (GUILayout.Button("发送", GUILayout.Width(64f * s), GUILayout.Height(28f * s))) submit = true;
            if (GUILayout.Button("停止", GUILayout.Width(64f * s), GUILayout.Height(28f * s)))
            {
                if (manager.IsAiMoving || manager.HasPending) manager.StopAiMove("stop_button");
                else manager.SubmitText("停下");
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(2f * s);
            GUILayout.Label("快捷键：按住 " + manager.pushToTalkKey + " 说话，松开自动识别发送（输入框未聚焦时也可按住 V）· Enter 发送 · Esc 取消录音/收起", statusStyle);
            GUILayout.Label("示例：去大厅 / 停下 / 播放羽人竞渡纹铜钺导览 / 当前任务 / 隐藏并恢复展品", statusStyle);
            GUILayout.EndArea();

            textInputFocused = GUI.GetNameOfFocusedControl() == "AiInputField";
            if (wantBlur && Event.current != null && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl("");
                wantBlur = false;
                textInputFocused = false;
            }
            if (wantFocus && Event.current != null && Event.current.type == EventType.Repaint)
            {
                GUI.FocusControl("AiInputField");
                wantFocus = false;
                textInputFocused = true;
            }
            if (submit) SubmitCurrentInput();
        }

        void DrawVoiceOverlay()
        {
            AiVoiceController voice = manager.Voice;
            string state = string.Empty;
            bool speaking = false;
            if (voice != null && voice.IsTranscribing) state = "AI 正在识别语音…";
            else if (voice != null && (voice.IsSynthesizing || voice.IsSpeakingTts)) { state = "AI 正在播报…"; speaking = true; }
            else if (manager.IsProcessing) state = "AI 正在思考…";
            if (string.IsNullOrEmpty(state)) return;

            float s = Mathf.Clamp(Screen.height / 720f, 0.85f, 1.8f);
            float w = 400f * s;
            float h = 44f * s;
            float x = (Screen.width - w) * 0.5f;
            // R59：语音/思考悬浮条移到顶部导航条下方居中，避免切厅自动播报时挡住展品与铭牌
            float y = 72f * s;
            DrawPanelBg(new Rect(x, y, w, h), bgTex, new Color(0.055f, 0.07f, 0.10f, 0.92f));
            GUILayout.BeginArea(new Rect(x + 12f * s, y + 6f * s, w - 24f * s, h - 12f * s));
            GUILayout.BeginHorizontal();
            GUILayout.Label(state, voiceHotStyle, GUILayout.ExpandWidth(true), GUILayout.Height(26f * s));
            if (speaking)
            {
                if (GUILayout.Button("停止播报", GUILayout.Width(78f * s), GUILayout.Height(26f * s)))
                    voice.StopSpeaking("overlay_stop");
            }
            if (GUILayout.Button("打开 [" + manager.toggleKey + "]", GUILayout.Width(80f * s), GUILayout.Height(26f * s)))
                manager.OpenPanel(false);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        // ------------------------------------------------------------------ XR 世界空间只读面板
        void EnsureWorldCanvas()
        {
            if (worldRoot != null) return;
            try
            {
                EnsureUiFont();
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

                Font font = uiFont;
                if (font == null)
                {
                    try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (System.Exception) { font = null; }
                }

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
            bool xr = manager.IsXrMode;
            worldTitle.text = (manager.Provider != null && !manager.Provider.IsMock ? "AI 助手（DeepSeek · 云端代理）" : "离线 AI 助手（Mock）｜不联网") +
                (xr ? " · 长按 Y 说话 · A 确认 · B 关闭"
                    : (manager.pushToTalkKey != KeyCode.None ? " · 按住 " + manager.pushToTalkKey + " 说话" : string.Empty));
            string body = string.Empty;
            if (hasPending) body += "【待确认】" + pendingDescription + "\n\n";
            if (manager.HasPending && !hasPending) body += "【待确认】" + manager.PendingDescription + (xr ? "\nA 确认执行 · B 取消\n\n" : "\n\n");
            int start = Mathf.Max(0, lines.Count - 6);
            for (int i = start; i < lines.Count; i++)
            {
                string prefix = lines[i].role == "user" ? "你：" : (lines[i].role == "assistant" ? "助手：" : "系统：");
                body += prefix + lines[i].text + "\n";
            }
            if (string.IsNullOrEmpty(body)) body = xr
                ? "长按左手 Y 说话，松开自动识别并发送（面板内也可按住扳机）；A 确认待执行操作，B 取消或关闭。"
                : "按 " + manager.pushToTalkKey + " 说话，或输入文本指令；云端失败会自动回退离线 Mock。";
            worldBody.text = body;
        }
    }
}
