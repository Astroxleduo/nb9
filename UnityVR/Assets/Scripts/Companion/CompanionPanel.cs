using Museum.Preview;
using NB9.AI;
using NB9.Architecture;
using NB9.Atmosphere;
using NB9.Audio;
using NB9.Exhibits;
using NB9.Quiz;
using NB9.Stamps;
using NB9.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.Companion
{
    /// <summary>
    /// 桌面端「虚拟观展搭子」面板（OnGUI + 系统字体）：
    /// - G 开关、Esc 关闭；打开时桌面释放鼠标；
    /// - 显示当前模式/简介/最近一条建议，支持 4 模式切换、换一条建议、复位与关闭；
    /// - 与 Quiz/Stamp/Atmosphere/Architecture/AI/展品信息面板互斥；XR 跳过 OnGUI 并预留公开 API。
    /// </summary>
    [DefaultExecutionOrder(-33)]
    public class CompanionPanel : MonoBehaviour
    {
        public KeyCode toggleKey = KeyCode.G;

        public static bool IsOpen { get; private set; }
        public static CompanionPanel Instance { get; private set; }

        FirstPersonController controller;
        PlayerInputRouter router;
        ExhibitInfoPanel infoPanel;

        Font font;
        Texture2D white;
        GUIStyle titleStyle, subStyle, smallStyle, bodyStyle, noteStyle, modeStyle, modeActiveStyle, suggestionStyle, btnStyle, flatBtnStyle, footerStyle;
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
            if (FindObjectOfType<CompanionPanel>() != null) return;
            GameObject go = new GameObject("_CompanionUI");
            go.AddComponent<CompanionPanel>();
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
            if (!GameSettingsController.IsFeatureEnabled("companion")) { if (IsOpen) Close(); return; }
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
            if (!GameSettingsController.IsFeatureEnabled("companion")) return;
            ResolveRefs();
            if (infoPanel != null && infoPanel.IsShown) return;
            if (QuizPanel.IsOpen && QuizPanel.Instance != null) QuizPanel.Instance.Close();
            if (StampServicePanel.IsOpen && StampServicePanel.Instance != null) StampServicePanel.Instance.Close();
            if (AtmospherePanel.IsOpen && AtmospherePanel.Instance != null) AtmospherePanel.Instance.Close();
            if (ArchitecturePanel.IsOpen && ArchitecturePanel.Instance != null) ArchitecturePanel.Instance.Close();
            if (SoundscapePanel.IsOpen && SoundscapePanel.Instance != null) SoundscapePanel.Instance.Close();
            if (SettingsPanel.IsOpen && SettingsPanel.Instance != null) SettingsPanel.Instance.Close();
            if (RuntimeAiManager.Instance != null && RuntimeAiManager.Instance.IsPanelOpen) RuntimeAiManager.Instance.ClosePanel();
            IsOpen = true;
            CompanionController ctrl = CompanionController.EnsureExists();
            if (ctrl != null) ctrl.Open();
        }

        public void Close()
        {
            IsOpen = false;
        }

        public bool SelectMode(string modeIdOrAlias)
        {
            CompanionController ctrl = CompanionController.EnsureExists();
            if (ctrl == null) return false;
            ctrl.Open();
            return ctrl.SetMode(modeIdOrAlias);
        }

        public string NextSuggestion()
        {
            CompanionController ctrl = CompanionController.EnsureExists();
            if (ctrl == null) return string.Empty;
            ctrl.Open();
            return ctrl.NextSuggestion(false);
        }

        public bool ResetCompanion()
        {
            CompanionController ctrl = CompanionController.EnsureExists();
            if (ctrl == null) return false;
            ctrl.Reset();
            ctrl.Open();
            return true;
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
            subStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(12.5f * s), wordWrap = false };
            subStyle.normal.textColor = new Color(0.8f, 0.85f, 0.84f, 0.92f);
            smallStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(11.5f * s), wordWrap = false };
            smallStyle.normal.textColor = new Color(0.74f, 0.78f, 0.80f, 0.88f);
            footerStyle = new GUIStyle(smallStyle);
            bodyStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(13f * s), wordWrap = true };
            bodyStyle.normal.textColor = new Color(0.9f, 0.92f, 0.9f, 0.96f);
            noteStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(11.5f * s), wordWrap = true };
            noteStyle.normal.textColor = new Color(0.72f, 0.76f, 0.78f, 0.9f);
            suggestionStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(15f * s), wordWrap = true };
            suggestionStyle.normal.textColor = new Color(0.98f, 0.93f, 0.78f, 0.98f);

            modeStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = Mathf.RoundToInt(13f * s),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                padding = new RectOffset(6, 6, 6, 6)
            };
            modeStyle.normal.textColor = new Color(0.9f, 0.92f, 0.9f, 0.95f);
            modeStyle.hover.textColor = Color.white;
            modeActiveStyle = new GUIStyle(modeStyle);
            modeActiveStyle.fontStyle = FontStyle.Bold;
            modeActiveStyle.normal.textColor = Color.white;

            btnStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = Mathf.RoundToInt(13f * s),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                padding = new RectOffset(8, 8, 6, 6)
            };
            btnStyle.normal.textColor = new Color(0.96f, 0.94f, 0.86f, 0.98f);
            btnStyle.hover.textColor = Color.white;

            flatBtnStyle = new GUIStyle(GUI.skin.button);
            flatBtnStyle.normal.background = null;
            flatBtnStyle.hover.background = null;
            flatBtnStyle.active.background = null;
            flatBtnStyle.focused.background = null;
            flatBtnStyle.border = new RectOffset(0, 0, 0, 0);
            flatBtnStyle.margin = new RectOffset(0, 0, 0, 0);
            flatBtnStyle.padding = new RectOffset(0, 0, 0, 0);
            stylesReady = true;
        }

        void OnGUI()
        {
            if (!Application.isPlaying) return;
            ResolveRefs();
            if (!GameSettingsController.IsFeatureEnabled("companion")) return;
            if (router != null && router.mode == InputMode.XR) return;
            if (!IsOpen) return;

            float s = Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.25f);
            EnsureStyles(s);
            if (white == null || font == null) return;

            CompanionController ctrl = CompanionController.Instance;
            if (ctrl == null) ctrl = FindObjectOfType<CompanionController>();
            if (ctrl.CurrentProfile == null) ctrl.Open();
            CompanionModeProfile profile = ctrl.CurrentProfile;

            float w = Mathf.Min(Screen.width - 36f, 640f * s);
            float h = Mathf.Min(Screen.height - 36f, 500f * s);
            Rect card = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            DrawRect(card, new Color(0.05f, 0.065f, 0.08f, 0.965f));
            DrawRect(new Rect(card.x, card.y, card.width, 3f * s), new Color(0.82f, 0.68f, 0.36f, 0.95f));
            DrawRect(new Rect(card.x, card.yMax - 1f * s, card.width, 1f * s), new Color(0.82f, 0.68f, 0.36f, 0.35f));

            float pad = 22f * s;
            float x = card.x + pad;
            float cw = card.width - pad * 2f;
            float y = card.y + 16f * s;

            GUI.Label(new Rect(x, y, cw - 88f * s, 38f * s), "观展搭子", titleStyle);
            if (GUI.Button(new Rect(x + cw - 80f * s, y + 4f * s, 80f * s, 30f * s), "关闭 Esc", btnStyle)) Close();
            y += 38f * s;
            GUI.Label(new Rect(x, y, cw, 22f * s), "离线陪伴与观展建议 · 不主动打扰 · 可随时语音切换模式", subStyle);
            y += 28f * s;
            DrawRect(new Rect(x, y, cw, 1f * s), new Color(1f, 1f, 1f, 0.12f));
            y += 12f * s;

            CompanionModeProfile[] modes = CompanionCatalog.BuildDefault();
            int n = modes.Length;
            float gap = 8f * s;
            float btnW = (cw - gap * (n - 1)) / Mathf.Max(1, n);
            float btnH = 38f * s;
            for (int i = 0; i < n; i++)
            {
                CompanionModeProfile m = modes[i];
                bool selected = profile != null && m.id == profile.id;
                Rect br = new Rect(x + i * (btnW + gap), y, btnW, btnH);
                Color prev = GUI.color;
                GUI.color = selected ? new Color(0.58f, 0.66f, 0.42f, 0.95f) : new Color(0.24f, 0.28f, 0.32f, 0.95f);
                GUI.DrawTexture(br, white);
                GUI.color = prev;
                if (selected) DrawRect(new Rect(br.x, br.yMax - 3f * s, br.width, 3f * s), new Color(0.86f, 0.7f, 0.36f, 0.95f));
                if (GUI.Button(br, m.displayName, selected ? modeActiveStyle : modeStyle)) SelectMode(m.id);
            }
            y += btnH + 14f * s;

            if (profile != null)
            {
                float sh = bodyStyle.CalcHeight(new GUIContent(profile.summary), cw - 28f * s);
                float boxH = sh + 26f * s;
                DrawRect(new Rect(x, y, cw, boxH), new Color(1f, 1f, 1f, 0.05f));
                GUI.Label(new Rect(x + 14f * s, y + 8f * s, cw - 28f * s, sh), profile.summary, bodyStyle);
                y += boxH + 12f * s;
            }

            string suggestion = string.IsNullOrEmpty(ctrl.CurrentSuggestion) ? "说“给我个建议”开始。" : ctrl.CurrentSuggestion;
            float gh = suggestionStyle.CalcHeight(new GUIContent(suggestion), cw - 28f * s);
            float sboxH = gh + 36f * s;
            DrawRect(new Rect(x, y, cw, sboxH), new Color(0.86f, 0.7f, 0.36f, 0.12f));
            DrawRect(new Rect(x, y, 4f * s, sboxH), new Color(0.86f, 0.7f, 0.36f, 0.95f));
            GUI.Label(new Rect(x + 16f * s, y + 12f * s, cw - 32f * s, gh), suggestion, suggestionStyle);
            y += sboxH + 12f * s;

            GUI.Label(new Rect(x, y, cw, 22f * s), "状态：" + ctrl.GetStatus(), noteStyle);
            y += 28f * s;

            float controlH = 36f * s;
            float cy = card.yMax - pad - 28f * s - controlH;
            int cc = 4;
            float cgap = 8f * s;
            float cbtnW = (cw - cgap * (cc - 1)) / cc;
            if (GUI.Button(new Rect(x, cy, cbtnW, controlH), "换一条建议", btnStyle)) NextSuggestion();
            if (GUI.Button(new Rect(x + (cbtnW + cgap), cy, cbtnW, controlH), "复位", btnStyle)) ResetCompanion();
            if (GUI.Button(new Rect(x + (cbtnW + cgap) * 2f, cy, cbtnW, controlH), "搭子休眠", btnStyle))
            {
                CompanionController c = CompanionController.Instance;
                if (c != null) c.Close();
                Close();
            }
            if (GUI.Button(new Rect(x + (cbtnW + cgap) * 3f, cy, cbtnW, controlH), "关闭", btnStyle)) Close();

            GUI.Label(new Rect(x, card.yMax - pad - 18f * s, cw, 20f * s), "G 开关 · Esc 关闭 · 语音：打开搭子 / 换一条建议 / 切到知识讲解", footerStyle);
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
