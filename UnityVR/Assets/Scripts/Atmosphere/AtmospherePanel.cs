using Museum.Preview;
using NB9.AI;
using NB9.Exhibits;
using NB9.Quiz;
using NB9.Stamps;
using NB9.Architecture;
using NB9.Companion;
using NB9.Audio;
using NB9.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.Atmosphere
{
    /// <summary>
    /// 桌面端「氛围模式」面板（OnGUI + 系统字体，不依赖 UI 包/外部资源）：
    /// - O 打开/关闭，Esc 关闭；打开时桌面释放鼠标；
    /// - 列出 7 种氛围模式与说明，点击即调用 AtmosphereController.SetMode 平滑切换；
    /// - 仅本地预设/本地持久化；XR 跳过 OnGUI，预留 Open/Close/Toggle/SelectMode 供世界空间/设置页接入。
    /// </summary>
    [DefaultExecutionOrder(-33)]
    public class AtmospherePanel : MonoBehaviour
    {
        public KeyCode toggleKey = KeyCode.O;

        public static bool IsOpen { get; private set; }
        public static AtmospherePanel Instance { get; private set; }
        public bool PanelOpen { get { return IsOpen; } }

        FirstPersonController controller;
        PlayerInputRouter router;
        ExhibitInfoPanel infoPanel;

        Font font;
        Texture2D white;
        GUIStyle titleStyle, subStyle, smallStyle, bodyStyle, rowNameStyle, rowDescStyle, btnStyle, optBtnStyle, footerStyle, badgeStyle;
        bool stylesReady;
        int cachedScaleKey = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsOpen = false;
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            if (SceneManager.GetActiveScene().name != "SampleScene") return;
            if (FindObjectOfType<AtmospherePanel>() != null) return;
            GameObject go = new GameObject("_AtmosphereUI");
            go.AddComponent<AtmospherePanel>();
        }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (IsOpen) IsOpen = false;
            if (Instance == this) Instance = null;
            DestroySafe(font);
            DestroySafe(white);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            ResolveRefs();
            if (!GameSettingsController.IsFeatureEnabled("atmosphere")) { if (IsOpen) Close(); return; }
            if (Input.GetKeyDown(toggleKey)) Toggle();
            if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
            if (IsOpen && controller != null && router != null && router.mode == InputMode.Desktop && Cursor.lockState == CursorLockMode.Locked)
                controller.SetCursorLocked(false);
        }

        void ResolveRefs()
        {
            if (controller == null) controller = FindObjectOfType<FirstPersonController>();
            if (router == null) router = FindObjectOfType<PlayerInputRouter>();
            if (infoPanel == null) infoPanel = FindObjectOfType<ExhibitInfoPanel>();
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            if (!GameSettingsController.IsFeatureEnabled("atmosphere")) return;
            ResolveRefs();
            if (infoPanel != null && infoPanel.IsShown) return;
            if (QuizPanel.IsOpen && QuizPanel.Instance != null) QuizPanel.Instance.Close();
            if (StampServicePanel.IsOpen && StampServicePanel.Instance != null) StampServicePanel.Instance.Close();
            if (ArchitecturePanel.IsOpen && ArchitecturePanel.Instance != null) ArchitecturePanel.Instance.Close();
            if (CompanionPanel.IsOpen && CompanionPanel.Instance != null) CompanionPanel.Instance.Close();
            if (SettingsPanel.IsOpen && SettingsPanel.Instance != null) SettingsPanel.Instance.Close();
            if (SoundscapePanel.IsOpen && SoundscapePanel.Instance != null) SoundscapePanel.Instance.Close();
            if (RuntimeAiManager.Instance != null && RuntimeAiManager.Instance.IsPanelOpen) RuntimeAiManager.Instance.ClosePanel();
            IsOpen = true;
        }

        public void Close()
        {
            IsOpen = false;
        }

        public bool SelectMode(string modeIdOrAlias)
        {
            AtmosphereController ctrl = AtmosphereController.EnsureExists();
            return ctrl != null && ctrl.SetMode(modeIdOrAlias, true);
        }

        public bool ResetMode()
        {
            AtmosphereController ctrl = AtmosphereController.EnsureExists();
            return ctrl != null && ctrl.ResetToDefault(true);
        }

        void EnsureStyles(float s)
        {
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "SimSun", "Arial" }, 16);
                if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            if (white == null)
            {
                white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                white.SetPixel(0, 0, Color.white);
                white.Apply();
                white.hideFlags = HideFlags.HideAndDontSave;
            }
            int key = Mathf.RoundToInt(s * 100f);
            if (stylesReady && key == cachedScaleKey) return;
            cachedScaleKey = key;

            titleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(21f * s) };
            titleStyle.normal.textColor = new Color(0.98f, 0.94f, 0.84f, 0.98f);
            subStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(13f * s), wordWrap = false };
            subStyle.normal.textColor = new Color(0.82f, 0.86f, 0.84f, 0.94f);
            smallStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(11.5f * s), wordWrap = false };
            smallStyle.normal.textColor = new Color(0.74f, 0.78f, 0.80f, 0.88f);
            footerStyle = new GUIStyle(smallStyle);
            bodyStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(13.5f * s), wordWrap = true };
            bodyStyle.normal.textColor = new Color(0.9f, 0.92f, 0.9f, 0.96f);
            rowNameStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(14.5f * s), wordWrap = false };
            rowNameStyle.normal.textColor = new Color(0.98f, 0.94f, 0.84f, 0.98f);
            rowDescStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(11.5f * s), wordWrap = false };
            rowDescStyle.normal.textColor = new Color(0.78f, 0.82f, 0.84f, 0.92f);
            badgeStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(11.5f * s) };
            badgeStyle.normal.textColor = new Color(0.08f, 0.1f, 0.1f, 1f);

            btnStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = Mathf.RoundToInt(13.5f * s),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                padding = new RectOffset(Mathf.RoundToInt(10f * s), Mathf.RoundToInt(10f * s), Mathf.RoundToInt(6f * s), Mathf.RoundToInt(6f * s))
            };
            btnStyle.normal.textColor = new Color(0.96f, 0.94f, 0.86f, 0.98f);
            btnStyle.hover.textColor = Color.white;
            optBtnStyle = new GUIStyle(GUI.skin.button);
            // 透明点击层：同时清掉 normal/hover/active/focused 与 on* 的背景和文字，
            // 避免 ON 状态灰底在 Label 之后覆盖模式名称与说明（2026-12-29 走查缺陷）。
            optBtnStyle.normal.background = null;
            optBtnStyle.hover.background = null;
            optBtnStyle.active.background = null;
            optBtnStyle.focused.background = null;
            optBtnStyle.onNormal.background = null;
            optBtnStyle.onHover.background = null;
            optBtnStyle.onActive.background = null;
            optBtnStyle.onFocused.background = null;
            optBtnStyle.normal.textColor = Color.clear;
            optBtnStyle.hover.textColor = Color.clear;
            optBtnStyle.active.textColor = Color.clear;
            optBtnStyle.focused.textColor = Color.clear;
            optBtnStyle.onNormal.textColor = Color.clear;
            optBtnStyle.onHover.textColor = Color.clear;
            optBtnStyle.onActive.textColor = Color.clear;
            optBtnStyle.onFocused.textColor = Color.clear;
            optBtnStyle.border = new RectOffset(0, 0, 0, 0);
            optBtnStyle.margin = new RectOffset(0, 0, 0, 0);
            optBtnStyle.padding = new RectOffset(0, 0, 0, 0);
            stylesReady = true;
        }

        void OnGUI()
        {
            if (!Application.isPlaying) return;
            ResolveRefs();
            if (!GameSettingsController.IsFeatureEnabled("atmosphere")) return;
            if (router != null && router.mode == InputMode.XR) return;
            if (!IsOpen) return;

            float s = Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.25f);
            EnsureStyles(s);
            if (white == null || font == null) return;

            AtmosphereController ctrl = AtmosphereController.Instance;
            if (ctrl == null) ctrl = FindObjectOfType<AtmosphereController>();
            AtmosphereProfile[] profiles = AtmosphereCatalog.BuildDefault();

            float w = Mathf.Min(Screen.width - 36f, 680f * s);
            float h = Mathf.Min(Screen.height - 36f, 650f * s);
            Rect card = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            DrawRect(card, new Color(0.05f, 0.065f, 0.08f, 0.965f));
            DrawRect(new Rect(card.x, card.y, card.width, 3f * s), new Color(0.82f, 0.68f, 0.36f, 0.95f));
            DrawRect(new Rect(card.x, card.yMax - 1f * s, card.width, 1f * s), new Color(0.82f, 0.68f, 0.36f, 0.35f));

            float pad = 22f * s;
            float x = card.x + pad;
            float cw = card.width - pad * 2f;
            float y = card.y + 16f * s;

            GUI.Label(new Rect(x, y, cw - 88f * s, 38f * s), "氛围模式", titleStyle);
            if (GUI.Button(new Rect(x + cw - 80f * s, y + 4f * s, 80f * s, 30f * s), "关闭 Esc", btnStyle)) Close();
            y += 40f * s;

            string currentName = ctrl != null ? ctrl.CurrentModeName : "默认模式";
            GUI.Label(new Rect(x, y, cw, 24f * s), "当前：" + currentName + " · 选择后立即平滑切换并记住选择", subStyle);
            y += 28f * s;
            DrawRect(new Rect(x, y, cw, 1f * s), new Color(1f, 1f, 1f, 0.12f));
            y += 10f * s;

            float rowH = 44f * s;
            float rowGap = 5f * s;
            string currentId = ctrl != null ? ctrl.CurrentMode : AtmosphereCatalog.DefaultId;
            for (int i = 0; i < profiles.Length; i++)
            {
                AtmosphereProfile p = profiles[i];
                Rect row = new Rect(x, y, cw, rowH);
                bool selected = p.id == currentId;
                bool hover = row.Contains(Event.current.mousePosition);
                DrawRect(row, selected ? new Color(0.24f, 0.33f, 0.24f, 0.92f) : new Color(1f, 1f, 1f, hover ? 0.12f : 0.055f));
                if (selected) DrawRect(new Rect(row.x, row.y, 4f * s, row.height), new Color(0.86f, 0.70f, 0.36f, 0.95f));
                GUI.Label(new Rect(row.x + 14f * s, row.y + 3f * s, row.width - 88f * s, 20f * s), p.displayName, rowNameStyle);
                GUI.Label(new Rect(row.x + 14f * s, row.y + 21f * s, row.width - 88f * s, 18f * s), p.summary, rowDescStyle);
                if (selected)
                {
                    Rect badge = new Rect(row.xMax - 68f * s, row.y + (rowH - 22f * s) * 0.5f, 54f * s, 22f * s);
                    DrawRect(badge, new Color(0.86f, 0.70f, 0.36f, 0.95f));
                    GUI.Label(badge, "当前", badgeStyle);
                }
                if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                {
                    if (ctrl == null) ctrl = AtmosphereController.EnsureExists();
                    if (ctrl != null) ctrl.SetMode(p.id, true);
                }
                y += rowH + rowGap;
            }

            y += 4f * s;
            AtmosphereProfile cur = ctrl != null ? ctrl.CurrentProfile : AtmosphereCatalog.GetDefaultProfile();
            string detail = cur != null ? cur.summary : string.Empty;
            float dh = Mathf.Max(24f * s, bodyStyle.CalcHeight(new GUIContent(detail), cw));
            GUI.Label(new Rect(x, y, cw, dh), detail, bodyStyle);
            y += dh + 8f * s;

            float bw = 132f * s;
            float bh = 36f * s;
            if (GUI.Button(new Rect(x, Mathf.Min(y, card.yMax - pad - 44f * s), bw, bh), "恢复默认", btnStyle))
            {
                if (ctrl == null) ctrl = AtmosphereController.EnsureExists();
                if (ctrl != null) ctrl.ResetToDefault(true);
            }
            GUI.Label(new Rect(x + bw + 14f * s, Mathf.Min(y, card.yMax - pad - 44f * s) + 6f * s, cw - bw - 14f * s, 22f * s), "仅本地预设，不加载外部资源 · 不关闭移动/隐私提示", smallStyle);

            GUI.Label(new Rect(x, card.yMax - pad - 18f * s, cw, 20f * s), "O 开关 · Esc 关闭 · 可由后续设置页面统一控制", footerStyle);
        }

        void DrawRect(Rect r, Color c)
        {
            if (white == null) return;
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = prev;
        }

        static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
