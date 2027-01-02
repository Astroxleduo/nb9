using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using NB9.Exhibits;

namespace NB9.AI
{
    /// <summary>
    /// 助手界面（R90 现代视觉版）：
    /// - 桌面 IMGUI：圆角深色卡片面板、状态胶囊、聊天气泡、空状态快捷提问、待确认卡片、底部输入条与工具行；
    /// - 关闭面板时的悬浮语音状态胶囊；
    /// - XR 世界空间面板：圆角卡片 + 消息气泡 + 自动显示最新可容纳消息。
    /// 保留原有输入/焦点/快捷键与全部公开成员，外部调用方式不变。
    /// </summary>
    public class AiUiPresenter : MonoBehaviour
    {
        class ChatLine
        {
            public string role;
            public string text;
        }

        struct ChatLayoutItem
        {
            public string role;
            public string text;
            public float textW;
            public float textH;
            public float bubbleW;
            public float bubbleH;
            public float rowH;
        }

        struct WorldRowSpec
        {
            public string role;
            public string text;
            public float width;
            public float height;
        }

        RuntimeAiManager manager;
        readonly List<ChatLine> lines = new List<ChatLine>(64);
        readonly List<ChatLayoutItem> layoutItems = new List<ChatLayoutItem>(104);
        readonly List<WorldRowSpec> worldRowSpecs = new List<WorldRowSpec>(8);
        string inputText = string.Empty;
        Vector2 scroll;
        bool scrollToBottom;
        float lastMaxScroll;
        float lastContentHeight;
        bool open;
        bool wantFocus;
        bool wantBlur;
        bool textInputFocused;

        string pendingDescription = string.Empty;
        bool hasPending;

        // 桌面 IMGUI 字体：优先系统黑体（覆盖任意 AI 中文文案），失败再回退 NB9Sans
        Font uiFont;
        bool ownsUiFont;

        // 资源缓存（圆角九宫格纹理、精灵与样式，OnDestroy 统一清理）
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        readonly Dictionary<string, GUIStyle> boxStyles = new Dictionary<string, GUIStyle>();
        readonly Dictionary<string, GUIStyle> textStyles = new Dictionary<string, GUIStyle>();
        readonly Dictionary<string, GUIStyle> buttonStyles = new Dictionary<string, GUIStyle>();
        Texture2D circleWhiteTex;
        Texture2D clearTex;
        float stylesScale = -1f;

        // 统一的深色 + 暖金视觉语言
        static readonly Color ColPanel = new Color32(10, 14, 24, 252);
        static readonly Color ColPanelBorder = new Color32(45, 58, 84, 240);
        static readonly Color ColSurface = new Color32(15, 23, 39, 244);
        static readonly Color ColSurfaceHover = new Color32(23, 34, 54, 245);
        static readonly Color ColSurfaceBorder = new Color32(47, 62, 88, 230);
        static readonly Color ColInput = new Color32(12, 19, 33, 245);
        static readonly Color ColInputFocus = new Color32(15, 25, 43, 250);
        static readonly Color ColGold = new Color32(232, 186, 110, 255);
        static readonly Color ColGoldHover = new Color32(246, 205, 136, 255);
        static readonly Color ColGoldBorder = new Color32(252, 224, 166, 255);
        static readonly Color ColGoldSoft = new Color32(240, 202, 140, 255);
        static readonly Color ColInk = new Color32(24, 17, 7, 255);
        static readonly Color ColText = new Color32(242, 244, 248, 255);
        static readonly Color ColTextMuted = new Color32(154, 168, 190, 255);
        static readonly Color ColTextDim = new Color32(113, 128, 151, 255);
        static readonly Color ColTeal = new Color32(116, 214, 178, 255);
        static readonly Color ColTealSoft = new Color32(146, 224, 196, 255);
        static readonly Color ColUserFill = new Color32(27, 70, 87, 250);
        static readonly Color ColUserBorder = new Color32(62, 129, 150, 245);
        static readonly Color ColUserAvatar = new Color32(35, 91, 110, 255);
        static readonly Color ColAssistantFill = new Color32(21, 31, 49, 248);
        static readonly Color ColAssistantBorder = new Color32(45, 62, 90, 240);
        static readonly Color ColSystemFill = new Color32(17, 25, 41, 220);
        static readonly Color ColSystemBorder = new Color32(36, 49, 73, 210);
        static readonly Color ColHeroFill = new Color32(17, 27, 46, 246);
        static readonly Color ColHeroBorder = new Color32(42, 60, 92, 230);
        static readonly Color ColPendingFill = new Color32(41, 31, 17, 246);
        static readonly Color ColPendingBorder = new Color32(139, 105, 53, 245);
        static readonly Color ColDangerFill = new Color32(55, 25, 25, 240);
        static readonly Color ColDangerHover = new Color32(78, 33, 33, 245);
        static readonly Color ColDangerBorder = new Color32(132, 62, 58, 240);
        static readonly Color ColDangerText = new Color32(255, 181, 173, 255);
        static readonly Color ColTealFill = new Color32(20, 62, 57, 240);
        static readonly Color ColTealHover = new Color32(27, 82, 75, 245);
        static readonly Color ColTealBorder = new Color32(57, 131, 119, 240);

        // XR 世界空间
        GameObject worldRoot;
        Canvas worldCanvas;
        Text worldTitle;
        Text worldProvider;
        Text worldHall;
        Text worldEmpty;
        Text worldFooter;
        Text worldPendingText;
        GameObject worldPendingRoot;
        RectTransform worldChatRoot;
        readonly List<GameObject> worldRows = new List<GameObject>(8);
        readonly List<Image> worldRowBgs = new List<Image>(8);
        readonly List<Text> worldRowTexts = new List<Text>(8);
        Camera worldCamera;
        float worldLiveTimer;
        string worldFooterState = string.Empty;
        readonly List<List<WorldRowSpec>> worldPages = new List<List<WorldRowSpec>>(4);
        int worldPage;
        int worldPageCount = 1;
        bool worldFollowLatest = true;
        int worldQuickIndex;
        static readonly string[] XrQuickPrompts = new string[]
        {
            "你能做什么",
            "介绍当前展厅",
            "带我去越窑青瓷厅",
            "带我去圆明园兽首厅",
            "播放语音导览",
            "附近有什么展品"
        };

        public int XrPage { get { return worldPage + 1; } }
        public int XrPageCount { get { return worldPageCount; } }
        public string SelectedQuickPrompt
        {
            get
            {
                if (XrQuickPrompts.Length == 0) return string.Empty;
                return XrQuickPrompts[Mathf.Abs(worldQuickIndex) % XrQuickPrompts.Length];
            }
        }

        /// <summary>XR 世界面板翻页：delta=-1 上一页（更早），+1 下一页（更新）。无多页时返回 false。</summary>
        public bool TurnXrPage(int delta)
        {
            if (worldPageCount <= 1 || delta == 0) return false;
            int next = Mathf.Clamp(worldPage + delta, 0, worldPageCount - 1);
            if (next == worldPage) return false;
            worldPage = next;
            worldFollowLatest = false;
            RefreshWorld();
            return true;
        }

        public void CycleQuickPrompt(int dir)
        {
            if (XrQuickPrompts.Length == 0) return;
            worldQuickIndex = (worldQuickIndex + (dir >= 0 ? 1 : -1) + XrQuickPrompts.Length) % XrQuickPrompts.Length;
            UpdateWorldFooter(true);
        }

        public void SelectQuickPrompt(int index)
        {
            if (XrQuickPrompts.Length == 0) return;
            worldQuickIndex = ((index % XrQuickPrompts.Length) + XrQuickPrompts.Length) % XrQuickPrompts.Length;
            UpdateWorldFooter(true);
        }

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
            if (isOpen && !open) worldFollowLatest = true;
            open = isOpen;
            if (isOpen)
            {
                wantFocus = focusInput;
                wantBlur = !focusInput;
                textInputFocused = false;
                scrollToBottom = true;
                lastContentHeight = 0f;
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
            worldFollowLatest = true;
            scrollToBottom = true;
            RefreshWorld();
        }

        public void AddMessage(string role, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            lines.Add(new ChatLine { role = role ?? "system", text = text });
            while (lines.Count > 100) lines.RemoveAt(0);
            worldFollowLatest = true;
            scrollToBottom = true;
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
            if (showWorld) UpdateWorldLive();
        }

        // ------------------------------------------------------------------ 字体/纹理/样式基础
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

        static string ColorKey(Color c)
        {
            return ((int)(c.r * 255f)).ToString("X2") + ((int)(c.g * 255f)).ToString("X2") +
                   ((int)(c.b * 255f)).ToString("X2") + ((int)(c.a * 255f)).ToString("X2");
        }

        Texture2D GetRoundedTexture(string key, int size, float radius, float borderWidth, Color fill, Color border)
        {
            string cacheKey = key + "|" + size + "|" + Mathf.RoundToInt(radius * 100f) + "|" +
                              Mathf.RoundToInt(borderWidth * 100f) + "|" + ColorKey(fill) + "|" + ColorKey(border);
            Texture2D cached;
            if (textures.TryGetValue(cacheKey, out cached) && cached != null) return cached;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - half;
                    float py = y + 0.5f - half;
                    float qx = Mathf.Abs(px) - (half - radius);
                    float qy = Mathf.Abs(py) - (half - radius);
                    float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                    float dist = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float outer = Mathf.Clamp01(0.5f - dist);
                    float inner = borderWidth > 0f ? Mathf.Clamp01(0.5f - (dist + borderWidth)) : outer;
                    float ringA = (outer - inner) * border.a;
                    float fillA = inner * fill.a;
                    float outA = ringA + fillA;
                    Color32 c;
                    if (outA <= 0.0001f)
                    {
                        c = new Color32((byte)0, (byte)0, (byte)0, (byte)0);
                    }
                    else
                    {
                        float r = (border.r * ringA + fill.r * fillA) / outA;
                        float g = (border.g * ringA + fill.g * fillA) / outA;
                        float b = (border.b * ringA + fill.b * fillA) / outA;
                        c = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(outA * 255f), 0, 255));
                    }
                    pixels[y * size + x] = c;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            textures[cacheKey] = tex;
            return tex;
        }

        Sprite GetSlicedSprite(string key, int size, float radius, float borderWidth, Color fill, Color border)
        {
            Sprite cached;
            if (sprites.TryGetValue(key, out cached) && cached != null) return cached;
            Texture2D tex = GetRoundedTexture("spr:" + key, size, radius, borderWidth, fill, border);
            float b = Mathf.Ceil(radius + borderWidth + 1f);
            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            sprites[key] = sprite;
            return sprite;
        }

        Texture2D GetClearTexture()
        {
            if (clearTex != null) return clearTex;
            clearTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            clearTex.SetPixel(0, 0, new Color(0f, 0f, 0f, 0f));
            clearTex.Apply();
            clearTex.hideFlags = HideFlags.HideAndDontSave;
            return clearTex;
        }

        Texture2D GetCircleWhite()
        {            if (circleWhiteTex != null) return circleWhiteTex;
            const int n = 32;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            Color32[] pixels = new Color32[n * n];
            float c = n * 0.5f - 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    float a = Mathf.Clamp01(15f - d);
                    pixels[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            circleWhiteTex = tex;
            return tex;
        }

        GUIStyle BoxStyle(string key, int size, float radius, int borderPx, float borderWidth, Color fill, Color border)
        {
            GUIStyle st;
            if (boxStyles.TryGetValue(key, out st)) return st;
            // 圆角半径与边框按界面缩放等比生成，避免 2K/4K 下圆角显得过方。
            float scale = Mathf.Max(0.75f, stylesScale > 0f ? stylesScale : 1f);
            float scaledRadius = radius * scale;
            float scaledBorder = borderWidth > 0f ? Mathf.Max(1f, borderWidth * scale) : 0f;
            int slice = Mathf.Max(2, Mathf.RoundToInt((radius + Mathf.Max(borderWidth, 0.8f)) * scale));
            int texSize = Mathf.Max(32, Mathf.NextPowerOfTwo(Mathf.CeilToInt((scaledRadius + scaledBorder + 2f) * 2f)));
            Texture2D tex = GetRoundedTexture("box:" + key, texSize, scaledRadius, scaledBorder, fill, border);
            st = new GUIStyle();
            st.normal.background = tex;
            st.border = new RectOffset(slice, slice, slice, slice);
            st.margin = new RectOffset(0, 0, 0, 0);
            st.padding = new RectOffset(0, 0, 0, 0);
            st.stretchWidth = false;
            st.stretchHeight = false;
            boxStyles[key] = st;
            return st;
        }

        GUIStyle TextStyle(float baseSize, Color color, FontStyle style = FontStyle.Normal,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false)
        {
            float px = Mathf.Round(baseSize * stylesScale);
            string key = px + "|" + ColorKey(color) + "|" + (int)style + "|" + (int)anchor + "|" + (wrap ? "1" : "0");
            GUIStyle st;
            if (textStyles.TryGetValue(key, out st)) return st;
            st = new GUIStyle(GUI.skin.label);
            st.font = uiFont;
            st.fontSize = Mathf.Max(9, Mathf.RoundToInt(px));
            st.fontStyle = style;
            st.alignment = anchor;
            st.wordWrap = wrap;
            st.richText = false;
            st.clipping = TextClipping.Clip;
            st.normal.textColor = color;
            st.hover.textColor = color;
            st.active.textColor = color;
            st.focused.textColor = color;
            st.padding = new RectOffset(0, 0, 0, 0);
            st.margin = new RectOffset(0, 0, 0, 0);
            st.border = new RectOffset(0, 0, 0, 0);
            textStyles[key] = st;
            return st;
        }

        GUIStyle BtnStyle(string key, Color fill, Color hoverFill, Color activeFill, Color border,
            Color textColor, float baseFontSize, FontStyle fontStyle, float radius = 9f, int borderPx = 12)
        {
            if (buttonStyles.TryGetValue(key, out GUIStyle existing)) return existing;
            float scale = Mathf.Max(0.75f, stylesScale > 0f ? stylesScale : 1f);
            float scaledRadius = radius * scale;
            float scaledBorder = Mathf.Max(1f, 1.2f * scale);
            int slice = Mathf.Max(2, Mathf.RoundToInt((radius + 1.4f) * scale));
            int texSize = Mathf.Max(32, Mathf.NextPowerOfTwo(Mathf.CeilToInt((scaledRadius + scaledBorder + 2f) * 2f)));
            Texture2D n = GetRoundedTexture("btn:" + key + ":n", texSize, scaledRadius, scaledBorder, fill, border);
            Texture2D h = GetRoundedTexture("btn:" + key + ":h", texSize, scaledRadius, scaledBorder, hoverFill, border);
            Texture2D a = GetRoundedTexture("btn:" + key + ":a", texSize, scaledRadius, scaledBorder, activeFill, border);
            GUIStyle st = new GUIStyle();
            st.font = uiFont;
            st.fontSize = Mathf.Max(10, Mathf.RoundToInt(baseFontSize * stylesScale));
            st.fontStyle = fontStyle;
            st.alignment = TextAnchor.MiddleCenter;
            st.wordWrap = false;
            st.clipping = TextClipping.Clip;
            st.border = new RectOffset(slice, slice, slice, slice);
            st.padding = new RectOffset(8, 8, 0, 0);
            st.margin = new RectOffset(0, 0, 0, 0);
            st.normal.background = n;
            st.hover.background = h;
            st.active.background = a;
            st.focused.background = n;
            st.focused.textColor = textColor;
            st.normal.textColor = textColor;
            st.hover.textColor = textColor;
            st.active.textColor = textColor;
            st.onNormal.background = a;
            st.onHover.background = a;
            st.onActive.background = a;
            st.onNormal.textColor = textColor;
            st.onHover.textColor = textColor;
            st.onActive.textColor = textColor;
            buttonStyles[key] = st;
            return st;
        }

        void EnsureStyles()
        {
            EnsureUiFont();
            float s = Mathf.Clamp(Screen.height / 720f, 0.85f, 1.8f);
            if (Mathf.Abs(s - stylesScale) < 0.01f) return;
            stylesScale = s;
            textStyles.Clear();
            buttonStyles.Clear();
            boxStyles.Clear();
            if (uiFont == null) uiFont = EnsureFallbackFont();
        }

        Font EnsureFallbackFont()
        {
            try { return ExhibitStyle.Typeface; } catch (System.Exception) { return null; }
        }

        void OnDestroy()
        {
            foreach (KeyValuePair<string, Sprite> kv in sprites) if (kv.Value != null) Destroy(kv.Value);
            sprites.Clear();
            foreach (KeyValuePair<string, Texture2D> kv in textures) if (kv.Value != null) Destroy(kv.Value);
            textures.Clear();
            if (circleWhiteTex != null) Destroy(circleWhiteTex);
            if (clearTex != null) Destroy(clearTex);
            if (worldRoot != null) Destroy(worldRoot);
            if (ownsUiFont && uiFont != null) Destroy(uiFont);
        }

        void DrawRound(Rect rect, GUIStyle style)
        {
            GUI.Box(rect, GUIContent.none, style);
        }

        void DrawCircle(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, GetCircleWhite(), ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        void DrawLine(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        GUIStyle PanelBox() { return BoxStyle("panel", 64, 22f, 28, 1.5f, ColPanel, ColPanelBorder); }
        GUIStyle ShadowBox() { return BoxStyle("shadow", 64, 24f, 30, 0f, new Color(0f, 0f, 0f, 0.32f), new Color(0f, 0f, 0f, 0f)); }
        GUIStyle GoldBarBox(float radius = 4f, int size = 16) { return BoxStyle("goldbar" + radius, size, radius, 5, 0f, ColGold, ColGold); }
        GUIStyle BrandBox() { return BoxStyle("brand", 32, 10f, 12, 1.2f, ColGold, ColGoldBorder); }
        GUIStyle UserAvatarBox() { return BoxStyle("userAvatar", 32, 9f, 12, 1.2f, ColUserAvatar, ColUserBorder); }
        GUIStyle AssistantAvatarBox() { return BoxStyle("assistantAvatar", 32, 9f, 12, 1.2f, ColSurfaceHover, ColSurfaceBorder); }
        GUIStyle BubbleUserBox() { return BoxStyle("bubbleUser", 40, 12f, 16, 1.2f, ColUserFill, ColUserBorder); }
        GUIStyle BubbleAssistantBox() { return BoxStyle("bubbleAssistant", 40, 12f, 16, 1.2f, ColAssistantFill, ColAssistantBorder); }
        GUIStyle BubbleSystemBox() { return BoxStyle("bubbleSystem", 32, 10f, 14, 1f, ColSystemFill, ColSystemBorder); }
        GUIStyle HeroBox() { return BoxStyle("hero", 48, 16f, 20, 1.2f, ColHeroFill, ColHeroBorder); }
        GUIStyle InputBox(bool focused)
        {
            return focused
                ? BoxStyle("inputFocus", 32, 11f, 14, 1.4f, ColInputFocus, ColGold)
                : BoxStyle("input", 32, 11f, 14, 1.2f, ColInput, ColSurfaceBorder);
        }
        GUIStyle PendingBox() { return BoxStyle("pending", 40, 13f, 16, 1.2f, ColPendingFill, ColPendingBorder); }
        GUIStyle PillBox(bool online)
        {
            return online
                ? BoxStyle("pillOnline", 32, 12f, 14, 1f, new Color32(15, 42, 32, 240), new Color32(44, 105, 78, 240))
                : BoxStyle("pillOffline", 32, 12f, 14, 1f, new Color32(43, 35, 20, 240), new Color32(110, 88, 48, 240));
        }
        GUIStyle StatusPillBox()
        {
            return BoxStyle("statusPill", 32, 10f, 13, 1f, new Color32(20, 31, 51, 235), new Color32(45, 61, 88, 220));
        }
        GUIStyle OverlayBox()
        {
            return BoxStyle("overlay", 48, 22f, 24, 1.2f, new Color32(11, 17, 30, 251), new Color32(52, 67, 96, 240));
        }
        GUIStyle InputFieldStyle()
        {
            const string key = "inputField";
            if (textStyles.TryGetValue(key, out GUIStyle st)) return st;
            st = new GUIStyle(GUI.skin.textField);
            Texture2D clear = GetClearTexture();
            st.font = uiFont;
            st.fontSize = Mathf.RoundToInt(15f * stylesScale);
            st.alignment = TextAnchor.MiddleLeft;
            st.clipping = TextClipping.Clip;
            st.wordWrap = false;
            st.richText = false;
            st.border = new RectOffset(0, 0, 0, 0);
            st.padding = new RectOffset(Mathf.RoundToInt(14f * stylesScale), Mathf.RoundToInt(12f * stylesScale), 0, 0);
            st.margin = new RectOffset(0, 0, 0, 0);
            st.normal.background = clear;
            st.hover.background = clear;
            st.focused.background = clear;
            st.active.background = clear;
            st.onNormal.background = clear;
            st.onHover.background = clear;
            st.onFocused.background = clear;
            st.onActive.background = clear;
            st.normal.textColor = ColText;
            st.hover.textColor = ColText;
            st.focused.textColor = ColText;
            st.active.textColor = ColText;
            textStyles[key] = st;
            return st;
        }

        // ------------------------------------------------------------------ 桌面 IMGUI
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

        void DrawImGui()
        {
            float s = stylesScale;
            float w = 580f * s;
            float bottomReserve = 132f * s;
            float topReserve = 16f * s;
            float maxH = Screen.height - bottomReserve - topReserve;
            float h = Mathf.Min(620f * s, maxH);
            h = Mathf.Max(h, Mathf.Min(360f * s, Screen.height - 32f * s));
            float x = 16f * s;
            float y = Mathf.Max(topReserve, Screen.height - bottomReserve - h);

            // 面板阴影与主体
            DrawRound(new Rect(x - 4f * s, y + 7f * s, w + 8f * s, h + 2f * s), ShadowBox());
            DrawRound(new Rect(x, y, w, h), PanelBox());
            // 左上暖金细强调线
            DrawRound(new Rect(x + 26f * s, y, 76f * s, 2.5f * s), GoldBarBox(1.2f, 12));

            float padX = 22f * s;
            float cw = w - padX * 2f;
            float headerY = y + 15f * s;

            bool online = manager.Provider != null && !manager.Provider.IsMock;
            string providerText = online ? "DeepSeek 云端" : "离线 · 本地";

            // 品牌徽标 + 标题
            Rect badgeRect = new Rect(x + padX, headerY, 38f * s, 38f * s);
            DrawRound(badgeRect, BrandBox());
            GUI.Label(badgeRect, "AI", TextStyle(14f, ColInk, FontStyle.Bold, TextAnchor.MiddleCenter));
            GUI.Label(new Rect(x + padX + 48f * s, headerY - 2f * s, 260f * s, 24f * s),
                "AI 助手", TextStyle(19f, ColText, FontStyle.Bold, TextAnchor.MiddleLeft));
            GUI.Label(new Rect(x + padX + 48f * s, headerY + 21f * s, 260f * s, 16f * s),
                "NB9 智慧导览", TextStyle(10.5f, ColTextDim, FontStyle.Normal, TextAnchor.MiddleLeft));

            // 右上：关闭 + Provider 状态胶囊
            GUIStyle closeStyle = BtnStyle("close", ColSurface, ColSurfaceHover, ColInput, ColSurfaceBorder,
                ColTextMuted, 11f, FontStyle.Normal, 9f);
            float closeW = 76f * s;
            Rect closeRect = new Rect(x + w - padX - closeW, headerY + 5f * s, closeW, 29f * s);
            if (GUI.Button(closeRect, "收起 " + manager.toggleKey, closeStyle))
            {
                manager.ClosePanel();
                return;
            }
            GUIStyle pillStyle = TextStyle(10.5f, online ? ColTealSoft : ColGoldSoft, FontStyle.Normal, TextAnchor.MiddleLeft);
            float pillW = Mathf.Max(92f * s, pillStyle.CalcSize(new GUIContent(providerText)).x + 30f * s);
            Rect pillRect = new Rect(closeRect.x - 10f * s - pillW, headerY + 6f * s, pillW, 27f * s);
            DrawRound(pillRect, PillBox(online));
            DrawCircle(new Rect(pillRect.x + 10f * s, pillRect.y + pillRect.height * 0.5f - 3.5f * s, 7f * s, 7f * s),
                online ? ColTeal : ColGold);
            GUI.Label(new Rect(pillRect.x + 22f * s, pillRect.y, pillRect.width - 26f * s, pillRect.height), providerText, pillStyle);

            DrawLine(new Rect(x + padX, y + 68f * s, cw, Mathf.Max(1f, s)), new Color(1f, 1f, 1f, 0.075f));

            // 当前展厅行
            HallManager hm = HallManager.Instance;
            string hallName = hm != null && hm.IsReady && hm.Current != null ? hm.Current.name : string.Empty;
            string hallLine = string.IsNullOrEmpty(hallName)
                ? "可直接提问展品知识，或说“带我去青瓷厅”"
                : "当前展厅 · " + hallName;
            float hallY = y + 78f * s;
            DrawCircle(new Rect(x + padX + 2f * s, hallY + 9f * s, 6f * s, 6f * s),
                string.IsNullOrEmpty(hallName) ? ColTextDim : ColGold);
            GUI.Label(new Rect(x + padX + 14f * s, hallY, cw - 14f * s, 24f * s), hallLine,
                TextStyle(12.5f, ColTextMuted, FontStyle.Normal, TextAnchor.MiddleLeft));

            float cursorY = y + 108f * s;

            // 动态状态胶囊（录音 / 识别 / 播报 / 思考）
            string voiceState = string.Empty;
            Color voiceColor = ColGoldSoft;
            bool voicePulse = false;
            if (manager.Voice != null)
            {
                if (manager.Voice.IsRecording)
                {
                    voicePulse = true;
                    voiceColor = new Color32(255, 119, 110, 255);
                    voiceState = "● 录音中 " + Mathf.CeilToInt(manager.Voice.RecordingSeconds) + " / " + AiVoiceController.MaxRecordSeconds +
                        " 秒 · 松开 " + manager.pushToTalkKey + " 自动发送，Esc 取消";
                }
                else if (manager.Voice.IsTranscribing)
                {
                    voicePulse = true;
                    voiceColor = ColGold;
                    voiceState = "正在识别语音…";
                }
                else if (manager.Voice.IsSynthesizing || manager.Voice.IsSpeakingTts)
                {
                    voiceColor = ColTeal;
                    voiceState = "正在播报…（按 " + manager.pushToTalkKey + " 可打断并提问）";
                }
            }
            if (manager.IsProcessing)
            {
                voiceState = string.IsNullOrEmpty(voiceState) ? "AI 正在思考…" : voiceState + " · AI 正在思考…";
                if (!voicePulse) { voiceColor = ColGold; voicePulse = true; }
            }
            if (!string.IsNullOrEmpty(voiceState))
            {
                Rect statRect = new Rect(x + padX, cursorY, cw, 30f * s);
                DrawRound(statRect, StatusPillBox());
                float pulse = voicePulse ? (0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 5f)) : 1f;
                Color dotColor = voiceColor;
                dotColor.a *= pulse;
                DrawCircle(new Rect(statRect.x + 12f * s, statRect.y + statRect.height * 0.5f - 4f * s, 8f * s, 8f * s), dotColor);
                GUI.Label(new Rect(statRect.x + 26f * s, statRect.y, statRect.width - 36f * s, statRect.height),
                    voiceState, TextStyle(12f, ColTextMuted, FontStyle.Normal, TextAnchor.MiddleLeft));
                cursorY += 38f * s;
            }

            int pendingAction = 0;
            if (hasPending)
            {
                GUIStyle pDescStyle = TextStyle(13f, ColText, FontStyle.Normal, TextAnchor.UpperLeft, true);
                float cardW = cw;
                float textW = cardW - 36f * s;
                float descH = Mathf.Max(18f * s, pDescStyle.CalcHeight(new GUIContent(pendingDescription), textW));
                float cardH = 12f * s + 18f * s + 4f * s + descH + 9f * s + 30f * s + 11f * s;
                Rect card = new Rect(x + padX, cursorY, cardW, cardH);
                DrawRound(card, PendingBox());
                DrawRound(new Rect(card.x, card.y + 12f * s, 3f * s, card.height - 24f * s), GoldBarBox(1.5f, 12));
                DrawCircle(new Rect(card.x + 17f * s, card.y + 14f * s, 7f * s, 7f * s), ColGold);
                GUI.Label(new Rect(card.x + 30f * s, card.y + 9f * s, 200f * s, 20f * s), "待确认操作",
                    TextStyle(12.5f, ColGoldSoft, FontStyle.Bold, TextAnchor.MiddleLeft));
                GUI.Label(new Rect(card.x + 16f * s, card.y + 9f * s, card.width - 32f * s, 20f * s), "30 秒内有效",
                    TextStyle(10.5f, ColTextDim, FontStyle.Normal, TextAnchor.MiddleRight));
                GUI.Label(new Rect(card.x + 18f * s, card.y + 34f * s, textW, descH), pendingDescription, pDescStyle);
                float btnY = card.y + cardH - 11f * s - 30f * s;
                GUIStyle confirmStyle = BtnStyle("primary", ColGold, ColGoldHover, ColGoldHover, ColGoldBorder,
                    ColInk, 12f, FontStyle.Bold, 9f);
                GUIStyle cancelStyle = BtnStyle("ghost", ColSurface, ColSurfaceHover, ColInput, ColSurfaceBorder,
                    ColTextMuted, 12f, FontStyle.Normal, 9f);
                Rect cancelRect = new Rect(card.xMax - 16f * s - 66f * s, btnY, 66f * s, 30f * s);
                Rect confirmRect = new Rect(cancelRect.x - 8f * s - 92f * s, btnY, 92f * s, 30f * s);
                if (GUI.Button(confirmRect, "确认执行", confirmStyle)) pendingAction = 1;
                if (GUI.Button(cancelRect, "取消", cancelStyle)) pendingAction = -1;
                cursorY += cardH + 10f * s;
            }

            // 聊天区与底部输入区
            float footerH = 134f * s;
            float chatBottom = y + h - footerH;
            float chatTop = Mathf.Max(cursorY, y + 106f * s);
            Rect chatRect = new Rect(x + 16f * s, chatTop, w - 32f * s, Mathf.Max(70f * s, chatBottom - chatTop));

            if (lines.Count == 0 && !manager.IsProcessing) DrawWelcome(chatRect, s);
            else DrawChat(chatRect, s);

            // 分隔线
            float hintH = 16f * s;
            float hintY = y + h - 12f * s - hintH;
            float inputH = 42f * s;
            float inputY = hintY - 8f * s - inputH;
            float toolsH = 30f * s;
            float toolsY = inputY - 8f * s - toolsH;
            DrawLine(new Rect(x + padX, toolsY - 10f * s, cw, Mathf.Max(1f, s)), new Color(1f, 1f, 1f, 0.065f));

            float footerLeft = x + padX;
            float footerW = cw;

            // 工具行：语音 / 我面前是什么 / 停止播报
            if (manager.Voice != null)
            {
                bool rec = manager.Voice.IsRecording;
                bool transcribing = manager.Voice.IsTranscribing;
                bool prevEnabled = GUI.enabled;
                GUI.enabled = !transcribing;
                string recLabel = rec
                    ? "■ 结束并发送"
                    : (transcribing ? "正在识别语音…" : "● 按住 " + manager.pushToTalkKey + " 说话");
                GUIStyle voiceBtnStyle = rec
                    ? BtnStyle("micRec", new Color32(75, 30, 31, 240), new Color32(96, 38, 39, 245), ColDangerHover,
                        new Color32(176, 78, 73, 240), new Color32(255, 196, 189, 255), 12f, FontStyle.Bold, 9f)
                    : BtnStyle("micIdle", ColTealFill, ColTealHover, ColTealFill, ColTealBorder,
                        ColTealSoft, 12f, FontStyle.Normal, 9f);
                Rect voiceRect = new Rect(footerLeft, toolsY, Mathf.Min(190f * s, footerW * 0.42f), toolsH);
                if (GUI.Button(voiceRect, recLabel, voiceBtnStyle))
                {
                    GUI.FocusControl("");
                    textInputFocused = false;
                    manager.Voice.ToggleRecording();
                }
                GUI.enabled = prevEnabled;

                GUIStyle toolGhost = BtnStyle("ghost", ColSurface, ColSurfaceHover, ColInput, ColSurfaceBorder,
                    ColTextMuted, 12f, FontStyle.Normal, 9f);
                float nextX = voiceRect.xMax + 8f * s;
                Rect visionRect = new Rect(nextX, toolsY, 108f * s, toolsH);
                if (nextX + visionRect.width <= footerLeft + footerW &&
                    GUI.Button(visionRect, "我面前是什么", toolGhost))
                {
                    GUI.FocusControl("");
                    textInputFocused = false;
                    manager.RequestVisionQuestion("请描述我面前看到的展品。");
                }
                nextX += visionRect.width + 8f * s;
                if ((manager.Voice.IsSpeakingTts || manager.Voice.IsSynthesizing) &&
                    nextX + 82f * s <= footerLeft + footerW)
                {
                    GUIStyle stopSpeakStyle = BtnStyle("danger", ColDangerFill, ColDangerHover, ColDangerHover,
                        ColDangerBorder, ColDangerText, 12f, FontStyle.Normal, 9f);
                    if (GUI.Button(new Rect(nextX, toolsY, 82f * s, toolsH), "停止播报", stopSpeakStyle))
                        manager.Voice.StopSpeaking("stop_button");
                }
            }

            // 输入行：圆角输入框 + 发送 + 停止
            float gap = 8f * s;
            float sendW = 58f * s;
            float stopW = 48f * s;
            float fieldW = Mathf.Max(80f * s, footerW - sendW - stopW - gap * 2f);
            Rect fieldRect = new Rect(footerLeft, inputY, fieldW, inputH);
            bool fieldFocused = GUI.GetNameOfFocusedControl() == "AiInputField";
            DrawRound(fieldRect, InputBox(fieldFocused));
            GUI.SetNextControlName("AiInputField");
            string next = GUI.TextField(fieldRect, inputText, 220, InputFieldStyle());
            if (next != inputText) inputText = next;
            string placeholder = "输入问题，或按住 " + manager.pushToTalkKey + " 说话…";
            if (string.IsNullOrEmpty(inputText))
                GUI.Label(new Rect(fieldRect.x + 14f * s, fieldRect.y, fieldRect.width - 26f * s, fieldRect.height),
                    placeholder, TextStyle(13f, ColTextDim, FontStyle.Normal, TextAnchor.MiddleLeft));

            bool submit = false;
            if (Event.current != null && Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter))
            {
                submit = true;
                Event.current.Use();
            }

            Rect sendRect = new Rect(fieldRect.xMax + gap, inputY, sendW, inputH);
            GUIStyle sendStyle = BtnStyle("primary", ColGold, ColGoldHover, ColGoldHover, ColGoldBorder,
                ColInk, 12.5f, FontStyle.Bold, 10f);
            bool prevSendEnabled = GUI.enabled;
            GUI.enabled = prevSendEnabled && inputText.Trim().Length > 0;
            if (GUI.Button(sendRect, "发送", sendStyle)) submit = true;
            GUI.enabled = prevSendEnabled;

            Rect stopRect = new Rect(sendRect.xMax + gap, inputY, stopW, inputH);
            GUIStyle stopStyle = BtnStyle("ghost", ColSurface, ColSurfaceHover, ColInput, ColSurfaceBorder,
                ColTextMuted, 12f, FontStyle.Normal, 10f);
            if (GUI.Button(stopRect, "停止", stopStyle))
            {
                if (manager.IsAiMoving || manager.HasPending) manager.StopAiMove("stop_button");
                else manager.SubmitText("停下");
            }

            // 底部快捷键提示
            GUI.Label(new Rect(x + padX, hintY, cw * 0.76f, hintH),
                "Enter 发送 · 按住 " + manager.pushToTalkKey + " 说话 · Esc 收起",
                TextStyle(10.5f, ColTextDim, FontStyle.Normal, TextAnchor.MiddleLeft));
            GUI.Label(new Rect(x + w - padX - cw * 0.24f, hintY, cw * 0.24f, hintH),
                "AI 内容仅供参考", TextStyle(10.5f, ColTextDim, FontStyle.Normal, TextAnchor.MiddleRight));

            // 焦点处理与提交（保持原有 IMGUI 焦点语义）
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
            if (pendingAction > 0) manager.ConfirmPending(true);
            else if (pendingAction < 0) manager.ConfirmPending(false);
            if (submit) SubmitCurrentInput();
        }

        void DrawWelcome(Rect chatRect, float s)
        {
            float cardW = chatRect.width;
            float cardH = Mathf.Min(chatRect.height, 210f * s);
            float cardX = chatRect.x;
            float cardY = chatRect.y + Mathf.Max(0f, (chatRect.height - cardH) * 0.42f);
            Rect card = new Rect(cardX, cardY, cardW, cardH);
            DrawRound(card, HeroBox());

            // 右上角暖金柔光装饰（限制在卡片内侧）
            DrawCircle(new Rect(card.xMax - 122f * s, card.y + 12f * s, 96f * s, 96f * s), new Color(0.91f, 0.73f, 0.43f, 0.055f));
            DrawCircle(new Rect(card.xMax - 162f * s, card.y + 54f * s, 48f * s, 48f * s), new Color(0.45f, 0.78f, 0.72f, 0.05f));

            float px = card.x + 20f * s;
            Rect eye = new Rect(px, card.y + 16f * s, 70f * s, 22f * s);
            DrawRound(eye, BoxStyle("eyebrow", 32, 11f, 13, 1f, new Color32(43, 35, 20, 235), new Color32(112, 89, 50, 235)));
            GUI.Label(eye, "AI 导览", TextStyle(10.5f, ColGoldSoft, FontStyle.Bold, TextAnchor.MiddleCenter));
            float titleY = card.y + 44f * s;
            if (cardH >= 112f * s)
            {
                GUI.Label(new Rect(px, titleY, card.width - 40f * s, 28f * s), "今天想逛哪里？",
                    TextStyle(18f, ColText, FontStyle.Bold, TextAnchor.MiddleLeft));
                GUI.Label(new Rect(px, titleY + 28f * s, card.width - 40f * s, 18f * s),
                    "展品故事、路线导航、换展指令，都可以直接问我",
                    TextStyle(12f, ColTextMuted, FontStyle.Normal, TextAnchor.MiddleLeft));
            }

            string[] labels = { "带我去越窑青瓷厅", "介绍一下万工轿", "有哪些动态厅", "我面前是什么" };
            bool[] vision = { false, false, false, true };
            float chipsY = card.y + 98f * s;
            float chipH = 38f * s;
            float gap = 8f * s;
            float chipW = (card.width - 40f * s - gap) * 0.5f;
            if (chipsY + chipH * 2f + gap <= card.y + card.height + 1f)
            {
                GUIStyle chipStyle = BtnStyle("chip", ColSurface, ColSurfaceHover, ColInput, ColSurfaceBorder,
                    ColText, 12f, FontStyle.Normal, 9f);
                for (int i = 0; i < 4; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    Rect r = new Rect(px + col * (chipW + gap), chipsY + row * (chipH + gap), chipW, chipH);
                    if (GUI.Button(r, labels[i], chipStyle))
                    {
                        GUI.FocusControl("");
                        textInputFocused = false;
                        if (vision[i])
                        {
                            if (manager != null) manager.RequestVisionQuestion("请描述我面前看到的展品。");
                        }
                        else
                        {
                            inputText = labels[i];
                            SubmitCurrentInput();
                        }
                    }
                }
            }
        }

        void DrawChat(Rect chatRect, float s)
        {
            float contentW = chatRect.width - 5f * s;
            GUIStyle userMsg = TextStyle(13.5f, ColText, FontStyle.Normal, TextAnchor.UpperLeft, true);
            GUIStyle assistantMsg = TextStyle(13.5f, new Color32(236, 241, 249, 255), FontStyle.Normal, TextAnchor.UpperLeft, true);
            GUIStyle systemMsg = TextStyle(11.5f, ColTextMuted, FontStyle.Normal, TextAnchor.UpperLeft, true);
            float bubblePadX = 13f * s;
            float bubblePadY = 9f * s;
            float avatarSize = 26f * s;
            float avatarGap = 10f * s;
            float rowGap = 10f * s;
            float sysPadX = 12f * s;
            float sysPadY = 6f * s;
            float topPad = 6f * s;

            layoutItems.Clear();
            float totalH = topPad;
            for (int i = 0; i < lines.Count; i++)
            {
                ChatLine line = lines[i];
                string role = line.role == "user" ? "user" : (line.role == "assistant" ? "assistant" : "system");
                GUIStyle style = role == "user" ? userMsg : (role == "assistant" ? assistantMsg : systemMsg);
                GUIContent content = new GUIContent(line.text ?? string.Empty);
                ChatLayoutItem item = new ChatLayoutItem { role = role, text = line.text ?? string.Empty };
                if (role == "system")
                {
                    float maxTextW = Mathf.Max(48f * s, contentW * 0.88f - sysPadX * 2f);
                    float natural = style.CalcSize(content).x;
                    item.textW = Mathf.Min(maxTextW, Mathf.Max(28f * s, natural + 2f * s));
                    item.textH = style.CalcHeight(content, item.textW);
                    item.bubbleW = item.textW + sysPadX * 2f;
                    item.bubbleH = item.textH + sysPadY * 2f + 2f * s;
                    item.rowH = item.bubbleH;
                }
                else
                {
                    float maxTextW = Mathf.Max(64f * s, contentW * 0.82f - avatarSize - avatarGap - bubblePadX * 2f);
                    float natural = style.CalcSize(content).x;
                    item.textW = Mathf.Min(maxTextW, Mathf.Max(24f * s, natural + 2f * s));
                    item.textH = style.CalcHeight(content, item.textW);
                    item.bubbleW = item.textW + bubblePadX * 2f;
                    item.bubbleH = item.textH + bubblePadY * 2f + 2f * s;
                    item.rowH = Mathf.Max(avatarSize, item.bubbleH);
                }
                layoutItems.Add(item);
                totalH += item.rowH + rowGap;
            }

            if (manager.IsProcessing)
            {
                ChatLayoutItem typing = new ChatLayoutItem();
                typing.role = "typing";
                typing.text = string.Empty;
                typing.bubbleW = 128f * s;
                typing.bubbleH = 38f * s;
                typing.textW = 70f * s;
                typing.textH = 18f * s;
                typing.rowH = Mathf.Max(avatarSize, typing.bubbleH);
                layoutItems.Add(typing);
                totalH += typing.rowH + rowGap;
            }
            totalH += 4f * s;

            Rect viewRect = new Rect(chatRect.x, chatRect.y, contentW, chatRect.height);
            float maxScroll = Mathf.Max(0f, totalH - viewRect.height);
            if (scrollToBottom) scroll.y = maxScroll;
            else if (lastMaxScroll > 0f && scroll.y >= lastMaxScroll - 3f) scroll.y = maxScroll;
            if (lastContentHeight <= 0f) scroll.y = maxScroll;
            scroll.y = Mathf.Clamp(scroll.y, 0f, maxScroll);
            lastMaxScroll = maxScroll;
            lastContentHeight = totalH;
            scrollToBottom = false;

            scroll = GUI.BeginScrollView(viewRect, scroll, new Rect(0f, 0f, contentW, totalH), false, false,
                GUIStyle.none, GUIStyle.none);
            float relY = topPad;
            for (int i = 0; i < layoutItems.Count; i++)
            {
                ChatLayoutItem it = layoutItems[i];
                if (it.role == "system")
                {
                    Rect b = new Rect((contentW - it.bubbleW) * 0.5f, relY, it.bubbleW, it.bubbleH);
                    DrawRound(b, BubbleSystemBox());
                    GUI.Label(new Rect(b.x + sysPadX, b.y + sysPadY, it.textW, it.textH + 2f * s), it.text, systemMsg);
                }
                else if (it.role == "user")
                {
                    Rect avatar = new Rect(contentW - avatarSize, relY, avatarSize, avatarSize);
                    Rect b = new Rect(contentW - avatarSize - avatarGap - it.bubbleW, relY, it.bubbleW, it.bubbleH);
                    DrawRound(b, BubbleUserBox());
                    GUI.Label(new Rect(b.x + bubblePadX, b.y + bubblePadY, it.textW, it.textH + 2f * s), it.text, userMsg);
                    DrawRound(avatar, UserAvatarBox());
                    GUI.Label(avatar, "你", TextStyle(10.5f, new Color32(225, 247, 255, 255), FontStyle.Bold, TextAnchor.MiddleCenter));
                }
                else if (it.role == "typing")
                {
                    Rect avatar = new Rect(0f, relY, avatarSize, avatarSize);
                    Rect b = new Rect(avatarSize + avatarGap, relY, it.bubbleW, it.bubbleH);
                    DrawRound(b, BubbleAssistantBox());
                    GUI.Label(new Rect(b.x + bubblePadX, b.y, 74f * s, b.height), "正在思考",
                        TextStyle(12.5f, ColTextMuted, FontStyle.Normal, TextAnchor.MiddleLeft));
                    float t = Time.unscaledTime * 4.2f;
                    for (int d = 0; d < 3; d++)
                    {
                        float alpha = 0.28f + 0.72f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t - d * 0.85f)), 2f);
                        Color dot = ColGold;
                        dot.a = alpha;
                        DrawCircle(new Rect(b.x + 86f * s + d * 10f * s, b.y + b.height * 0.5f - 2.5f * s, 5f * s, 5f * s), dot);
                    }
                    DrawRound(avatar, AssistantAvatarBox());
                    GUI.Label(avatar, "✦", TextStyle(11f, ColGoldSoft, FontStyle.Bold, TextAnchor.MiddleCenter));
                }
                else
                {
                    Rect avatar = new Rect(0f, relY, avatarSize, avatarSize);
                    Rect b = new Rect(avatarSize + avatarGap, relY, it.bubbleW, it.bubbleH);
                    DrawRound(b, BubbleAssistantBox());
                    GUI.Label(new Rect(b.x + bubblePadX, b.y + bubblePadY, it.textW, it.textH + 2f * s), it.text, assistantMsg);
                    DrawRound(avatar, AssistantAvatarBox());
                    GUI.Label(avatar, "✦", TextStyle(11f, ColGoldSoft, FontStyle.Bold, TextAnchor.MiddleCenter));
                }
                relY += it.rowH + rowGap;
            }
            GUI.EndScrollView();

            // 细滚动条指示
            if (totalH > viewRect.height + 1f)
            {
                float trackX = chatRect.x + contentW + 2f * s;
                float trackW = 3f * s;
                DrawRound(new Rect(trackX, viewRect.y + 2f * s, trackW, viewRect.height - 4f * s),
                    BoxStyle("scrollTrack", 16, 1.5f, 4, 0f, new Color(1f, 1f, 1f, 0.10f), new Color(1f, 1f, 1f, 0f)));
                float thumbH = Mathf.Max(32f * s, viewRect.height * (viewRect.height / totalH));
                float thumbY = viewRect.y + 2f * s + (viewRect.height - 4f * s - thumbH) * (maxScroll > 0f ? scroll.y / maxScroll : 0f);
                DrawRound(new Rect(trackX, thumbY, trackW, thumbH),
                    BoxStyle("scrollThumb", 16, 1.5f, 4, 0f, new Color(0.91f, 0.73f, 0.43f, 0.70f), new Color(0f, 0f, 0f, 0f)));
            }
        }

        void DrawVoiceOverlay()
        {
            AiVoiceController voice = manager.Voice;
            string state = string.Empty;
            bool speaking = false;
            Color dotColor = ColGold;
            string mode = "idle";
            if (voice != null && voice.IsRecording)
            {
                state = "AI 正在录音 " + Mathf.CeilToInt(voice.RecordingSeconds) + " / " + AiVoiceController.MaxRecordSeconds + " 秒";
                dotColor = new Color32(255, 119, 110, 255);
                mode = "rec";
            }
            else if (voice != null && voice.IsTranscribing)
            {
                state = "AI 正在识别语音…";
                dotColor = ColGold;
                mode = "transcribe";
            }
            else if (voice != null && (voice.IsSynthesizing || voice.IsSpeakingTts))
            {
                state = "AI 正在播报…";
                speaking = true;
                dotColor = ColTeal;
                mode = "speak";
            }
            else if (manager.IsProcessing)
            {
                state = "AI 正在思考…";
                dotColor = ColGold;
                mode = "think";
            }
            if (string.IsNullOrEmpty(state)) return;

            float s = stylesScale;
            float h = 48f * s;
            float w = Mathf.Min(460f * s, Screen.width - 32f * s);
            float x = (Screen.width - w) * 0.5f;
            // R59：语音/思考悬浮条移到顶部导航条下方居中，避免切厅自动播报时挡住展品与铭牌
            float y = 72f * s;
            DrawRound(new Rect(x - 2f * s, y + 4f * s, w + 4f * s, h), ShadowBox());
            DrawRound(new Rect(x, y, w, h), OverlayBox());
            float pulse = (mode == "rec" || mode == "think" || mode == "transcribe")
                ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f) : 1f;
            Color dot = dotColor;
            dot.a = 0.45f + 0.55f * pulse;
            DrawCircle(new Rect(x + 18f * s, y + h * 0.5f - 4f * s, 8f * s, 8f * s), dot);
            if (mode == "rec")
            {
                // 简单动态电平条
                for (int i = 0; i < 3; i++)
                {
                    float amp = 4f + 5f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6.5f + i * 1.1f));
                    DrawRound(new Rect(x + 32f * s + i * 4f * s, y + h * 0.5f - amp * 0.5f * s, 2.5f * s, amp * s), GoldBarBox(1.2f, 10));
                }
            }

            float btnH = 32f * s;
            float btnY = y + (h - btnH) * 0.5f;
            float rightEdge = x + w - 10f * s;
            GUIStyle openStyle = BtnStyle("primary", ColGold, ColGoldHover, ColGoldHover, ColGoldBorder,
                ColInk, 11.5f, FontStyle.Bold, 9f);
            float openW = 94f * s;
            Rect openRect = new Rect(rightEdge - openW, btnY, openW, btnH);
            float textRight = openRect.x - 10f * s;
            if (speaking && voice != null)
            {
                GUIStyle stopStyle = BtnStyle("danger", ColDangerFill, ColDangerHover, ColDangerHover,
                    ColDangerBorder, ColDangerText, 11.5f, FontStyle.Normal, 9f);
                float stopW = 78f * s;
                Rect stopRect = new Rect(openRect.x - 8f * s - stopW, btnY, stopW, btnH);
                if (GUI.Button(stopRect, "停止播报", stopStyle)) voice.StopSpeaking("overlay_stop");
                textRight = stopRect.x - 10f * s;
            }
            float textX = x + 34f * s;
            GUI.Label(new Rect(textX, y, Mathf.Max(60f * s, textRight - textX), h), state,
                TextStyle(13.5f, ColText, FontStyle.Bold, TextAnchor.MiddleLeft));
            if (GUI.Button(openRect, "打开 " + manager.toggleKey, openStyle))
                manager.OpenPanel(false);
        }

        // ------------------------------------------------------------------ XR 世界空间面板
        RectTransform MakeWorldRect(string name, Transform parent, float x, float y, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        Image CreateWorldImage(string name, Transform parent, float x, float y, float w, float h,
            string key, int size, float radius, float bw, Color fill, Color border, int borderPx)
        {
            RectTransform rt = MakeWorldRect(name, parent, x, y, w, h);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = GetSlicedSprite(key, size, radius, bw, fill, border);
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = false;
            return img;
        }

        Text CreateWorldText(string name, Transform parent, float x, float y, float w, float h,
            int size, Color color, TextAnchor anchor, FontStyle fontStyle = FontStyle.Normal, bool rich = true)
        {
            RectTransform rt = MakeWorldRect(name, parent, x, y, w, h);
            Text t = rt.gameObject.AddComponent<Text>();
            Font font = uiFont;
            if (font == null) font = EnsureFallbackFont();
            if (font == null)
            {
                try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (System.Exception) { font = null; }
            }
            t.font = font;
            t.fontSize = size;
            t.fontStyle = fontStyle;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.supportRichText = rich;
            t.raycastTarget = false;
            t.lineSpacing = 1.05f;
            return t;
        }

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
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(860f, 600f);
                rt.localScale = new Vector3(0.00115f, 0.00115f, 0.00115f);

                // 阴影 + 主卡片
                CreateWorldImage("Shadow", worldRoot.transform, -7f, 8f, 874f, 604f,
                    "wShadow", 64, 24f, 0f, new Color(0f, 0f, 0f, 0.34f), new Color(0f, 0f, 0f, 0f), 30);
                CreateWorldImage("Panel", worldRoot.transform, 0f, 0f, 860f, 600f,
                    "wPanel", 64, 22f, 1.5f, ColPanel, ColPanelBorder, 28);
                CreateWorldImage("TopAccent", worldRoot.transform, 28f, 0f, 92f, 4f,
                    "wGoldBar", 16, 2f, 0f, ColGold, ColGold, 5);

                // 品牌徽标
                CreateWorldImage("Badge", worldRoot.transform, 28f, 22f, 48f, 48f,
                    "wBadge", 32, 12f, 1.2f, ColGold, ColGoldBorder, 14);
                Text badgeText = CreateWorldText("BadgeText", worldRoot.transform, 28f, 22f, 48f, 48f,
                    19, ColInk, TextAnchor.MiddleCenter, FontStyle.Bold, false);
                badgeText.text = "AI";

                worldTitle = CreateWorldText("Title", worldRoot.transform, 90f, 18f, 420f, 44f,
                    32, ColText, TextAnchor.MiddleLeft, FontStyle.Bold, false);
                worldTitle.text = "AI 导览助手";
                worldProvider = CreateWorldText("Provider", worldRoot.transform, 540f, 24f, 292f, 38f,
                    20, ColGoldSoft, TextAnchor.MiddleRight, FontStyle.Normal, false);
                worldHall = CreateWorldText("Hall", worldRoot.transform, 90f, 60f, 740f, 28f,
                    21, ColTextMuted, TextAnchor.MiddleLeft, FontStyle.Normal, false);

                CreateWorldImage("Divider", worldRoot.transform, 28f, 96f, 804f, 1.5f,
                    "wDivider", 16, 1f, 0f, new Color(1f, 1f, 1f, 0.08f), new Color(1f, 1f, 1f, 0f), 4);

                // 待确认卡片（默认隐藏）
                worldPendingRoot = new GameObject("Pending", typeof(RectTransform));
                worldPendingRoot.transform.SetParent(worldRoot.transform, false);
                RectTransform prt = worldPendingRoot.GetComponent<RectTransform>();
                prt.anchorMin = new Vector2(0f, 1f);
                prt.anchorMax = new Vector2(0f, 1f);
                prt.pivot = new Vector2(0f, 1f);
                prt.anchoredPosition = new Vector2(28f, -106f);
                prt.sizeDelta = new Vector2(804f, 84f);
                Image pBg = worldPendingRoot.AddComponent<Image>();
                pBg.sprite = GetSlicedSprite("wPending", 40, 13f, 1.2f, ColPendingFill, ColPendingBorder);
                pBg.type = Image.Type.Sliced;
                pBg.raycastTarget = false;
                CreateWorldImage("Bar", worldPendingRoot.transform, 0f, 12f, 4f, 60f,
                    "wGoldBar", 16, 2f, 0f, ColGold, ColGold, 5);
                worldPendingText = CreateWorldText("Text", worldPendingRoot.transform, 18f, 8f, 768f, 68f,
                    21, ColText, TextAnchor.MiddleLeft, FontStyle.Normal, true);
                worldPendingRoot.SetActive(false);

                // 聊天区（RefreshWorld 动态定位）
                worldChatRoot = MakeWorldRect("Chat", worldRoot.transform, 28f, 108f, 804f, 408f);

                worldEmpty = CreateWorldText("Empty", worldRoot.transform, 70f, 204f, 720f, 150f,
                    24, ColTextMuted, TextAnchor.MiddleCenter, FontStyle.Normal, false);
                worldEmpty.text = "有什么可以帮你？\n长按左手 Y 说话，或说“带我去越窑青瓷厅”";

                CreateWorldImage("FooterLine", worldRoot.transform, 28f, 540f, 804f, 1.5f,
                    "wDivider", 16, 1f, 0f, new Color(1f, 1f, 1f, 0.07f), new Color(1f, 1f, 1f, 0f), 4);
                worldFooter = CreateWorldText("Footer", worldRoot.transform, 22f, 552f, 804f, 32f,
                    20, ColTextDim, TextAnchor.MiddleLeft, FontStyle.Normal, false);
                worldFooter.text = "长按左手 Y 说话 · 松开自动发送 · A 确认 · B 关闭";

                worldRowSpecs.Clear();
                worldRoot.SetActive(open);
                TryAttachToCamera();
                RefreshWorld();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[AI] XR 世界空间面板创建失败（忽略，IMGUI 仍可用）: " + ex.Message);
            }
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
            worldRoot.transform.localPosition = new Vector3(0f, -0.15f, 1.25f);
            worldRoot.transform.localRotation = Quaternion.identity;
            worldRoot.transform.localScale = new Vector3(0.00115f, 0.00115f, 0.00115f);
        }

        static string SanitizeRich(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text.Replace("<", "‹").Replace(">", "›");
        }

        static TextGenerationSettings WorldGen(Text proto, float width, bool singleLine)
        {
            TextGenerationSettings g = proto.GetGenerationSettings(new Vector2(width, 0f));
            g.horizontalOverflow = singleLine ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
            g.verticalOverflow = VerticalWrapMode.Overflow;
            g.generateOutOfBounds = false;
            g.richText = proto.supportRichText;
            g.lineSpacing = proto.lineSpacing;
            g.fontStyle = proto.fontStyle;
            return g;
        }

        float MeasureWorldWidth(Text proto, string text)
        {
            try
            {
                TextGenerator gen = proto.cachedTextGeneratorForLayout;
                return gen.GetPreferredWidth(text, WorldGen(proto, 0f, true)) / Mathf.Max(0.0001f, proto.pixelsPerUnit);
            }
            catch (System.Exception) { return text.Length * proto.fontSize * 0.9f; }
        }

        float MeasureWorldHeight(Text proto, string text, float width)
        {
            try
            {
                TextGenerator gen = proto.cachedTextGeneratorForLayout;
                return gen.GetPreferredHeight(text, WorldGen(proto, width, false)) / Mathf.Max(0.0001f, proto.pixelsPerUnit);
            }
            catch (System.Exception) { return proto.fontSize * 1.3f; }
        }

        string FitWorldText(Text proto, string prefix, string plain, float textWidth, float maxTextHeight)
        {
            string full = prefix + plain;
            if (MeasureWorldHeight(proto, full, textWidth) <= maxTextHeight) return full;
            int lo = 0;
            int hi = plain.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                string trial = prefix + plain.Substring(0, mid).TrimEnd() + "…";
                if (MeasureWorldHeight(proto, trial, textWidth) <= maxTextHeight) lo = mid;
                else hi = mid - 1;
            }
            return prefix + plain.Substring(0, Mathf.Max(0, lo)).TrimEnd() + "…";
        }

        void EnsureWorldRows(int count)
        {
            while (worldRows.Count < count)
            {
                RectTransform rowRt = MakeWorldRect("Row" + worldRows.Count, worldChatRoot, 0f, 0f, 200f, 60f);
                Image bg = rowRt.gameObject.AddComponent<Image>();
                bg.sprite = GetSlicedSprite("bubbleAssistant", 40, 12f, 1.2f, ColAssistantFill, ColAssistantBorder);
                bg.type = Image.Type.Sliced;
                bg.raycastTarget = false;
                RectTransform textRt = MakeWorldRect("Text", rowRt, 0f, 0f, 200f, 60f);
                textRt.anchorMin = Vector2.zero;
                textRt.anchorMax = Vector2.one;
                textRt.pivot = new Vector2(0.5f, 0.5f);
                textRt.offsetMin = new Vector2(20f, 12f);
                textRt.offsetMax = new Vector2(-20f, -12f);
                Text t = textRt.gameObject.AddComponent<Text>();
                Font font = uiFont != null ? uiFont : EnsureFallbackFont();
                if (font == null)
                {
                    try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (System.Exception) { font = null; }
                }
                t.font = font;
                t.fontSize = 24;
                t.color = ColText;
                t.alignment = TextAnchor.UpperLeft;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Truncate;
                t.supportRichText = true;
                t.raycastTarget = false;
                t.lineSpacing = 1.05f;
                worldRows.Add(rowRt.gameObject);
                worldRowBgs.Add(bg);
                worldRowTexts.Add(t);
            }
            for (int i = 0; i < worldRows.Count; i++)
                worldRows[i].SetActive(i < count);
        }

        void RefreshWorld()
        {
            if (worldTitle == null || worldRoot == null || manager == null) return;
            bool online = manager.Provider != null && !manager.Provider.IsMock;
            worldTitle.text = "AI 导览助手";
            worldProvider.text = online ? "DeepSeek 云端" : "离线 · 本地";
            worldProvider.color = online ? ColTealSoft : ColGoldSoft;

            HallManager hm = HallManager.Instance;
            string hallName = hm != null && hm.IsReady && hm.Current != null ? hm.Current.name : string.Empty;
            worldHall.text = string.IsNullOrEmpty(hallName)
                ? "可直接提问展品知识、路线导航或换展指令"
                : "当前展厅 · " + hallName;

            bool pendingShown = hasPending && !string.IsNullOrEmpty(pendingDescription);
            if (worldPendingRoot != null) worldPendingRoot.SetActive(pendingShown);
            if (pendingShown && worldPendingText != null)
            {
                worldPendingText.text = "<b><color=#F0CA8C>待确认操作</color></b>   " + SanitizeRich(pendingDescription);
            }

            float chatTop = pendingShown ? 202f : 108f;
            float chatHeight = pendingShown ? 330f : 424f;
            if (worldChatRoot != null)
            {
                worldChatRoot.anchoredPosition = new Vector2(28f, -chatTop);
                worldChatRoot.sizeDelta = new Vector2(804f, chatHeight);
            }
            if (worldEmpty != null)
            {
                worldEmpty.rectTransform.anchoredPosition = new Vector2(70f, -(chatTop + chatHeight * 0.5f - 75f));
                worldEmpty.gameObject.SetActive(lines.Count == 0 && !manager.IsProcessing);
                worldEmpty.text = manager.IsProcessing
                    ? "AI 正在思考…"
                    : "有什么可以帮你？\n长按左手 Y 说话；离线也可左摇杆选快捷提问 + A 发送";
            }

            worldRowSpecs.Clear();
            worldPages.Clear();
            if (lines.Count > 0 && worldChatRoot != null)
            {
                Text proto = worldRowTexts.Count > 0 ? worldRowTexts[0] : null;
                if (proto == null)
                {
                    EnsureWorldRows(1);
                    proto = worldRowTexts[0];
                }
                BuildWorldPages(proto, chatHeight);
            }
            if (worldPages.Count == 0) worldPages.Add(new List<WorldRowSpec>());
            worldPageCount = worldPages.Count;
            if (worldFollowLatest)
            {
                worldPage = worldPageCount - 1;
                worldFollowLatest = false;
            }
            worldPage = Mathf.Clamp(worldPage, 0, worldPageCount - 1);
            worldRowSpecs.AddRange(worldPages[worldPage]);

            EnsureWorldRows(worldRowSpecs.Count);
            float yPos = 0f;
            for (int i = 0; i < worldRowSpecs.Count; i++)
            {
                WorldRowSpec spec = worldRowSpecs[i];
                float bw = Mathf.Min(spec.width, 804f);
                float bx = spec.role == "user" ? 804f - bw : (spec.role == "system" ? (804f - bw) * 0.5f : 0f);
                RectTransform rowRt = worldRows[i].GetComponent<RectTransform>();
                rowRt.anchoredPosition = new Vector2(bx, -yPos);
                rowRt.sizeDelta = new Vector2(bw, spec.height);
                Image bg = worldRowBgs[i];
                if (spec.role == "user")
                    bg.sprite = GetSlicedSprite("bubbleUser", 40, 12f, 1.2f, ColUserFill, ColUserBorder);
                else if (spec.role == "system")
                    bg.sprite = GetSlicedSprite("bubbleSystem", 32, 10f, 1f, ColSystemFill, ColSystemBorder);
                else
                    bg.sprite = GetSlicedSprite("bubbleAssistant", 40, 12f, 1.2f, ColAssistantFill, ColAssistantBorder);
                Text txt = worldRowTexts[i];
                txt.fontSize = spec.role == "system" ? 20 : 24;
                txt.color = spec.role == "system" ? ColTextMuted : ColText;
                txt.alignment = spec.role == "system" ? TextAnchor.MiddleCenter : TextAnchor.UpperLeft;
                txt.text = spec.text;
                RectTransform txtRt = txt.rectTransform;
                txtRt.offsetMin = new Vector2(spec.role == "system" ? 12f : 20f, spec.role == "system" ? 8f : 12f);
                txtRt.offsetMax = new Vector2(spec.role == "system" ? -12f : -20f, spec.role == "system" ? -8f : -12f);
                yPos += spec.height + 10f;
            }

            UpdateWorldFooter(true);
        }

        /// <summary>把完整对话按聊天区高度拆成多页（超长回答按字符边界分段，不丢字不截断）。</summary>
        void BuildWorldPages(Text proto, float chatHeight)
        {
            const float padL = 20f;
            const float padR = 20f;
            const float padTop = 12f;
            const float padBottom = 12f;
            const float rowGap = 10f;
            const float chatW = 804f;
            float maxH = Mathf.Max(120f, chatHeight - 4f);
            List<WorldRowSpec> current = new List<WorldRowSpec>();
            float used = 0f;

            for (int i = 0; i < lines.Count; i++)
            {
                ChatLine line = lines[i];
                if (line == null || string.IsNullOrEmpty(line.text)) continue;
                string role = line.role == "user" ? "user" : (line.role == "assistant" ? "assistant" : "system");
                string plain = SanitizeRich(line.text);
                if (string.IsNullOrEmpty(plain)) continue;
                string prefix = role == "user"
                    ? "<b><color=#8FD8E6>你</color></b>  "
                    : (role == "assistant" ? "<b><color=#F0CA8C>AI</color></b>  " : string.Empty);
                int fontSize = role == "system" ? 20 : 24;
                proto.fontSize = fontSize;
                proto.color = role == "system" ? ColTextMuted : ColText;
                proto.alignment = role == "system" ? TextAnchor.MiddleCenter : TextAnchor.UpperLeft;
                float maxBubbleW = role == "system" ? chatW * 0.90f : chatW * 0.88f;
                float maxTextW = maxBubbleW - padL - padR;
                float maxTextH = Mathf.Max(fontSize * 1.35f + 2f, maxH - padTop - padBottom - 2f);
                string remaining = plain;
                bool firstSeg = true;
                int guard = 0;
                while (remaining.Length > 0 && guard++ < 200)
                {
                    string prefixNow = firstSeg ? prefix : (role == "assistant" ? "<b><color=#F0CA8C>AI（续）</color></b>  " : (role == "user" ? prefix : prefix));
                    string display = prefixNow + remaining;
                    float natural = MeasureWorldWidth(proto, display);
                    float textW;
                    if (natural + 2f <= maxTextW)
                    {
                        textW = Mathf.Clamp(natural + 2f, 90f, maxTextW);
                        remaining = string.Empty;
                    }
                    else
                    {
                        textW = maxTextW;
                        float fullH = MeasureWorldHeight(proto, display, textW);
                        if (fullH > maxTextH)
                        {
                            int lo = 1, hi = remaining.Length, best = 1;
                            while (lo <= hi)
                            {
                                int mid = (lo + hi) >> 1;
                                float h = MeasureWorldHeight(proto, prefixNow + remaining.Substring(0, mid), textW);
                                if (h <= maxTextH) { best = mid; lo = mid + 1; }
                                else hi = mid - 1;
                            }
                            int take = Mathf.Clamp(best, 1, remaining.Length);
                            if (take < remaining.Length && char.IsHighSurrogate(remaining[take - 1])) take = Mathf.Max(1, take - 1);
                            display = prefixNow + remaining.Substring(0, take);
                            remaining = remaining.Substring(take);
                        }
                        else
                        {
                            remaining = string.Empty;
                        }
                    }
                    float textH = MeasureWorldHeight(proto, display, textW);
                    float bubbleH = Mathf.Max(role == "system" ? 36f : 44f, textH + padTop + padBottom);
                    if (bubbleH > maxH) bubbleH = maxH;
                    float bubbleW = Mathf.Clamp(textW + padL + padR, 120f, chatW);
                    if (current.Count > 0 && used + bubbleH + rowGap > maxH)
                    {
                        worldPages.Add(current);
                        current = new List<WorldRowSpec>();
                        used = 0f;
                    }
                    current.Add(new WorldRowSpec { role = role, text = display, width = bubbleW, height = bubbleH });
                    used += bubbleH + rowGap;
                    if (remaining.Length == 0) break;
                    firstSeg = false;
                }
            }
            if (current.Count > 0) worldPages.Add(current);
        }

        void UpdateWorldFooter(bool force)
        {
            if (worldFooter == null || manager == null) return;
            string state = string.Empty;
            if (manager.Voice != null)
            {
                if (manager.Voice.IsRecording)
                    state = "● 录音中 " + Mathf.CeilToInt(manager.Voice.RecordingSeconds) + " / " + AiVoiceController.MaxRecordSeconds + " 秒 · 松开左手 Y 发送";
                else if (manager.Voice.IsTranscribing) state = "正在识别语音…";
                else if (manager.Voice.IsSynthesizing || manager.Voice.IsSpeakingTts) state = "AI 正在播报…";
            }
            if (manager.IsProcessing) state = string.IsNullOrEmpty(state) ? "AI 正在思考…" : state + " · AI 正在思考…";
            string pageInfo = worldPageCount > 1 ? ("第" + (worldPage + 1) + "/" + worldPageCount + "页 · L3/R3 翻页 · ") : string.Empty;
            string footer;
            if (!string.IsNullOrEmpty(state))
                footer = pageInfo + state + " · B 关闭";
            else if (hasPending)
                footer = (worldPageCount > 1 ? ("第" + (worldPage + 1) + "/" + worldPageCount + "页 L3/R3翻页 · ") : string.Empty) + "A 确认执行 · B 取消";
            else
            {
                string q = SelectedQuickPrompt;
                if (q.Length > 9) q = q.Substring(0, 8) + "…";
                if (worldPageCount > 1)
                    footer = pageInfo + "左摇杆切换 · A发送「" + q + "」· B关闭";
                else
                    footer = "左摇杆←→：「" + q + "」· A发送 · 长按Y语音 · B关闭";
            }
            if (force || footer != worldFooterState)
            {
                worldFooterState = footer;
                worldFooter.text = footer;
            }
        }

        void UpdateWorldLive()
        {
            worldLiveTimer -= Time.unscaledDeltaTime;
            if (worldLiveTimer > 0f) return;
            worldLiveTimer = 0.15f;
            if (manager == null || worldRoot == null) return;
            bool online = manager.Provider != null && !manager.Provider.IsMock;
            if (worldProvider != null)
            {
                string pt = online ? "DeepSeek 云端" : "离线 · 本地";
                if (worldProvider.text != pt) worldProvider.text = pt;
                worldProvider.color = online ? ColTealSoft : ColGoldSoft;
            }
            HallManager hm = HallManager.Instance;
            if (worldHall != null)
            {
                string hallName = hm != null && hm.IsReady && hm.Current != null ? hm.Current.name : string.Empty;
                string ht = string.IsNullOrEmpty(hallName)
                    ? "可直接提问展品知识、路线导航或换展指令"
                    : "当前展厅 · " + hallName;
                if (worldHall.text != ht) worldHall.text = ht;
            }
            UpdateWorldFooter(false);
        }
    }
}
