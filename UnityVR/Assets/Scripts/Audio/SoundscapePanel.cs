using Museum.Preview;
using NB9.AI;
using NB9.Architecture;
using NB9.Atmosphere;
using NB9.Companion;
using NB9.Exhibits;
using NB9.Quiz;
using NB9.Stamps;
using NB9.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.Audio
{
    /// <summary>
    /// 桌面端「空间音效与声景」面板（OnGUI + 系统字体）：
    /// - I 开关、Esc 关闭；打开时桌面释放鼠标；
    /// - 显示 6 个合成声景主题、当前输出音量/静音/自动避让状态，支持切换、调音量、换一个、复位；
    /// - 与 Quiz/Stamp/Atmosphere/Architecture/Companion/AI/展品信息面板互斥；XR 跳过 OnGUI 并预留公开 API。
    /// </summary>
    [DefaultExecutionOrder(-34)]
    public class SoundscapePanel : MonoBehaviour
    {
        public KeyCode toggleKey = KeyCode.I;

        public static bool IsOpen { get; private set; }
        public static SoundscapePanel Instance { get; private set; }

        FirstPersonController controller;
        PlayerInputRouter router;
        ExhibitInfoPanel infoPanel;

        Font font;
        Texture2D white;
        GUIStyle titleStyle, subStyle, smallStyle, bodyStyle, noteStyle, cardStyle, cardActiveStyle, btnStyle, footerStyle, sectionStyle;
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
            if (FindObjectOfType<SoundscapePanel>() != null) return;
            GameObject go = new GameObject("_SoundscapeUI");
            go.AddComponent<SoundscapePanel>();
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
            if (!GameSettingsController.IsFeatureEnabled("soundscape")) { if (IsOpen) Close(); return; }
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
            if (!GameSettingsController.IsFeatureEnabled("soundscape")) return;
            ResolveRefs();
            if (infoPanel != null && infoPanel.IsShown) return;
            if (QuizPanel.IsOpen && QuizPanel.Instance != null) QuizPanel.Instance.Close();
            if (StampServicePanel.IsOpen && StampServicePanel.Instance != null) StampServicePanel.Instance.Close();
            if (AtmospherePanel.IsOpen && AtmospherePanel.Instance != null) AtmospherePanel.Instance.Close();
            if (ArchitecturePanel.IsOpen && ArchitecturePanel.Instance != null) ArchitecturePanel.Instance.Close();
            if (CompanionPanel.IsOpen && CompanionPanel.Instance != null) CompanionPanel.Instance.Close();
            if (SettingsPanel.IsOpen && SettingsPanel.Instance != null) SettingsPanel.Instance.Close();
            if (RuntimeAiManager.Instance != null && RuntimeAiManager.Instance.IsPanelOpen) RuntimeAiManager.Instance.ClosePanel();
            IsOpen = true;
            SoundscapeController.EnsureExists();
        }

        public void Close()
        {
            IsOpen = false;
        }

        public bool SelectSoundscape(string idOrAlias)
        {
            SoundscapeController ctrl = SoundscapeController.EnsureExists();
            return ctrl != null && ctrl.PlaySoundscape(idOrAlias);
        }

        public bool TogglePlayback()
        {
            SoundscapeController ctrl = SoundscapeController.EnsureExists();
            return ctrl != null && ctrl.Toggle();
        }

        public float AdjustVolume(float delta)
        {
            SoundscapeController ctrl = SoundscapeController.EnsureExists();
            return ctrl != null ? ctrl.AdjustVolume(delta) : 0f;
        }

        public bool ToggleMute()
        {
            SoundscapeController ctrl = SoundscapeController.EnsureExists();
            if (ctrl == null) return false;
            bool next = !ctrl.IsMuted && !ctrl.IsLectureOnly;
            ctrl.SetLectureOnly(false);
            ctrl.SetMuted(next);
            if (!next && !ctrl.IsOpen) ctrl.Open();
            return ctrl.IsMuted;
        }

        public bool NextSoundscape()
        {
            SoundscapeController ctrl = SoundscapeController.EnsureExists();
            return ctrl != null && ctrl.CycleSoundscape();
        }

        public void ResetSoundscape()
        {
            SoundscapeController ctrl = SoundscapeController.EnsureExists();
            if (ctrl != null) ctrl.Reset();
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
            sectionStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(13f * s) };
            sectionStyle.normal.textColor = new Color(0.88f, 0.9f, 0.86f, 0.96f);

            cardStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = Mathf.RoundToInt(13f * s),
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                padding = new RectOffset(10, 8, 8, 8)
            };
            cardStyle.normal.textColor = new Color(0.9f, 0.92f, 0.9f, 0.95f);
            cardStyle.hover.textColor = Color.white;
            cardActiveStyle = new GUIStyle(cardStyle);
            cardActiveStyle.fontStyle = FontStyle.Bold;
            cardActiveStyle.normal.textColor = Color.white;

            btnStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = Mathf.RoundToInt(13f * s),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                padding = new RectOffset(8, 8, 7, 7)
            };
            btnStyle.normal.textColor = new Color(0.92f, 0.94f, 0.92f, 0.96f);
            btnStyle.hover.textColor = Color.white;
            stylesReady = true;
        }

        void OnGUI()
        {
            if (!Application.isPlaying) return;
            ResolveRefs();
            if (!GameSettingsController.IsFeatureEnabled("soundscape")) return;
            if (router != null && router.mode == InputMode.XR) return;
            if (!IsOpen) return;
            SoundscapeController ctrl = SoundscapeController.Instance;
            if (ctrl == null) ctrl = FindObjectOfType<SoundscapeController>();
            if (ctrl == null) return;

            float s = Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.25f);
            EnsureStyles(s);
            if (white == null || font == null) return;
            float w = Mathf.Min(680f * s, Screen.width - 40f);
            float h = Mathf.Min(520f * s, Screen.height - 40f);
            Rect card = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            Color oldBg = GUI.color;
            GUI.color = new Color(0.045f, 0.07f, 0.08f, 0.94f);
            GUI.DrawTexture(card, white);
            GUI.color = new Color(0.72f, 0.62f, 0.4f, 0.9f);
            GUI.DrawTexture(new Rect(card.x, card.y, card.width, 2f * s), white);
            GUI.color = oldBg;

            float pad = 24f * s;
            Rect r = new Rect(card.x + pad, card.y + 14f * s, card.width - pad * 2f, 30f * s);
            GUI.Label(r, "空间音效与声景 · 合成示意", titleStyle);
            r.y += 32f * s;
            GUI.Label(r, "程序化合成，非馆方实录 · 环境音始终低于导览/语音 · 导览与说话时自动避让", subStyle);

            r.y += 30f * s;
            string state = ctrl.IsOpen && ctrl.CurrentProfile != null
                ? "当前：" + ctrl.CurrentProfile.displayName + "  ·  输出 " + Mathf.RoundToInt(ctrl.LastOutputVolume * 100f) + "%" +
                  (ctrl.IsMuted ? "  ·  已静音" : ctrl.IsLectureOnly ? "  ·  只听讲解" : ctrl.Ducking ? "  ·  自动避让中" : "")
                : "当前：环境音未开启";
            GUI.Label(r, state, sectionStyle);
            r.y += 24f * s;

            GUI.Label(r, "环境音量 " + Mathf.RoundToInt(ctrl.AmbientVolume * 100f) + "%  ·  主音量 " + Mathf.RoundToInt(ctrl.MasterVolume * 100f) + "%  ·  氛围缩放 " + Mathf.RoundToInt(ctrl.GetAtmosphereScale() * 100f) + "%", smallStyle);
            r.y += 24f * s;

            // 6 个声景卡片（2 列 x 3 行），每个按钮带简短说明
            SoundscapeProfile[] all = SoundscapeCatalog.BuildDefault();
            float gap = 10f * s;
            float cw = (r.width - gap) / 2f;
            float ch = 62f * s;
            Color oldContent = GUI.backgroundColor;
            for (int i = 0; i < all.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                Rect br = new Rect(r.x + col * (cw + gap), r.y + row * (ch + gap), cw, ch);
                bool active = ctrl.CurrentSoundscapeId == all[i].id && ctrl.IsOpen;
                GUI.backgroundColor = active ? new Color(0.62f, 0.5f, 0.28f, 1f) : new Color(0.18f, 0.26f, 0.28f, 1f);
                if (GUI.Button(br, string.Empty, active ? cardActiveStyle : cardStyle))
                {
                    SelectSoundscape(all[i].id);
                }
                GUI.backgroundColor = oldContent;
                GUI.Label(new Rect(br.x + 12f * s, br.y + 9f * s, br.width - 20f * s, 22f * s), all[i].displayName + (active ? "  ●" : ""), active ? cardActiveStyle : bodyStyle);
                GUI.Label(new Rect(br.x + 12f * s, br.y + 33f * s, br.width - 20f * s, 20f * s), all[i].summary.Length > 20 ? all[i].summary.Substring(0, 20) + "…" : all[i].summary, smallStyle);
            }
            r.y += 3f * ch + 2f * gap + 8f * s;

            // 操作按钮两行
            float bw = (r.width - 10f * s * 4f) / 5f;
            float bh = 38f * s;
            if (GUI.Button(new Rect(r.x, r.y, bw, bh), "环境音 -", btnStyle)) AdjustVolume(-0.12f);
            if (GUI.Button(new Rect(r.x + (bw + 10f * s), r.y, bw, bh), "环境音 +", btnStyle)) AdjustVolume(0.12f);
            if (GUI.Button(new Rect(r.x + (bw + 10f * s) * 2f, r.y, bw, bh), ctrl.IsMuted || ctrl.IsLectureOnly ? "取消静音" : "环境音静音", btnStyle)) ToggleMute();
            if (GUI.Button(new Rect(r.x + (bw + 10f * s) * 3f, r.y, bw, bh), ctrl.IsOpen ? "关闭环境音" : "打开环境音", btnStyle)) TogglePlayback();
            if (GUI.Button(new Rect(r.x + (bw + 10f * s) * 4f, r.y, bw, bh), "换一个声景", btnStyle)) NextSoundscape();
            r.y += bh + 10f * s;
            if (GUI.Button(new Rect(r.x, r.y, bw, bh), "复位声景", btnStyle)) ResetSoundscape();
            if (GUI.Button(new Rect(r.x + (bw + 10f * s), r.y, bw, bh), "关闭面板 (Esc)", btnStyle)) Close();
            GUI.Label(new Rect(r.x + (bw + 10f * s) * 2f, r.y, r.width - (bw + 10f * s) * 2f, bh), "按 I 打开/关闭面板；语音可说“关闭环境音/只听讲解/声音小一点”。", footerStyle);

            Rect foot = new Rect(card.x + pad, card.yMax - 30f * s, card.width - pad * 2f, 20f * s);
            GUI.Label(foot, "示意/合成音景：仅用于展区氛围，不替代馆方录音与现场导览。", noteStyle);
        }

        static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
