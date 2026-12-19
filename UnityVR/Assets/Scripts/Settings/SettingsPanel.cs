using System.Collections.Generic;
using Museum.Preview;
using NB9.AI;
using NB9.Architecture;
using NB9.Atmosphere;
using NB9.Audio;
using NB9.Companion;
using NB9.Exhibits;
using NB9.Quiz;
using NB9.Stamps;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.Settings
{
    /// <summary>
    /// 桌面端「游戏式设置页面」（OnGUI + 系统字体，不依赖 UI 包/外部资源）：
    /// - F3 开关、Esc 关闭；打开时桌面释放鼠标；
    /// - 分组列出全部可开关功能、快捷键提示与即时状态，点击开关立即生效并写本机 PlayerPrefs；
    /// - 与 Quiz/Stamp/Atmosphere/Architecture/Companion/Soundscape/AI/展品信息面板互斥；
    /// - 设置面板本身始终可用，不受任何功能开关影响；XR 跳过 OnGUI 并预留公开 API。
    /// </summary>
    [DefaultExecutionOrder(-35)]
    public class SettingsPanel : MonoBehaviour
    {
        public KeyCode toggleKey = KeyCode.F3;

        public static bool IsOpen { get; private set; }
        public static SettingsPanel Instance { get; private set; }

        FirstPersonController controller;
        PlayerInputRouter router;
        ExhibitInfoPanel infoPanel;

        Font font;
        Texture2D white;
        GUIStyle titleStyle, subStyle, smallStyle, bodyStyle, noteStyle, sectionStyle, btnStyle, toggleStyle, footerStyle;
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
            if (FindObjectOfType<SettingsPanel>() != null) return;
            GameObject go = new GameObject("_SettingsUI");
            go.AddComponent<SettingsPanel>();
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

        public static SettingsPanel EnsureExists()
        {
            if (Instance != null) return Instance;
            SettingsPanel existing = FindObjectOfType<SettingsPanel>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            GameObject go = new GameObject("_SettingsUI");
            SettingsPanel created = go.AddComponent<SettingsPanel>();
            if (Instance == null) Instance = created;
            return created;
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            ResolveRefs();
            if (infoPanel != null && infoPanel.IsShown) return;
            if (QuizPanel.IsOpen && QuizPanel.Instance != null) QuizPanel.Instance.Close();
            if (StampServicePanel.IsOpen && StampServicePanel.Instance != null) StampServicePanel.Instance.Close();
            if (AtmospherePanel.IsOpen && AtmospherePanel.Instance != null) AtmospherePanel.Instance.Close();
            if (ArchitecturePanel.IsOpen && ArchitecturePanel.Instance != null) ArchitecturePanel.Instance.Close();
            if (CompanionPanel.IsOpen && CompanionPanel.Instance != null) CompanionPanel.Instance.Close();
            if (SoundscapePanel.IsOpen && SoundscapePanel.Instance != null) SoundscapePanel.Instance.Close();
            if (RuntimeAiManager.Instance != null && RuntimeAiManager.Instance.IsPanelOpen) RuntimeAiManager.Instance.ClosePanel();
            IsOpen = true;
            GameSettingsController.EnsureExists();
        }

        public void Close()
        {
            IsOpen = false;
        }

        public bool ToggleFeature(string idOrAlias)
        {
            GameSettingsController ctrl = GameSettingsController.EnsureExists();
            return ctrl != null && ctrl.Toggle(idOrAlias);
        }

        public bool SetFeature(string idOrAlias, bool enabled)
        {
            GameSettingsController ctrl = GameSettingsController.EnsureExists();
            return ctrl != null && ctrl.SetEnabled(idOrAlias, enabled);
        }

        public void ResetAll()
        {
            GameSettingsController ctrl = GameSettingsController.EnsureExists();
            if (ctrl != null) ctrl.ResetDefaults();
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
            bodyStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(13.5f * s), wordWrap = false };
            bodyStyle.normal.textColor = new Color(0.92f, 0.94f, 0.92f, 0.97f);
            noteStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(11.5f * s), wordWrap = true };
            noteStyle.normal.textColor = new Color(0.72f, 0.76f, 0.78f, 0.9f);
            sectionStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(13f * s) };
            sectionStyle.normal.textColor = new Color(0.86f, 0.74f, 0.44f, 0.98f);

            btnStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = Mathf.RoundToInt(13f * s),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                padding = new RectOffset(8, 8, 7, 7)
            };
            btnStyle.normal.textColor = new Color(0.95f, 0.94f, 0.88f, 0.98f);
            btnStyle.hover.textColor = Color.white;

            toggleStyle = new GUIStyle(btnStyle)
            {
                fontSize = Mathf.RoundToInt(12.5f * s),
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(6, 6, 5, 5)
            };
            toggleStyle.normal.textColor = Color.white;
            stylesReady = true;
        }

        public void DrawOnGUI()
        {
            if (!Application.isPlaying || !IsOpen) return;
            GameSettingsController ctrl = GameSettingsController.Instance;
            if (ctrl == null) ctrl = FindObjectOfType<GameSettingsController>();
            if (ctrl == null) return;

            SettingsItem[] all = SettingsProfile.BuildDefault();
            string[] groups = SettingsProfile.GroupNames();
            float s = Mathf.Clamp(Screen.height / 1080f, 0.55f, 1.05f);
            EnsureStyles(s);
            if (white == null || font == null) return;

            float headerH = 92f * s;
            float groupH = 26f * s;
            float rowH = 52f * s;
            float footerH = 70f * s;
            float pad = 22f * s;
            float needH = headerH + groups.Length * groupH + all.Length * rowH + footerH + pad;
            float w = Mathf.Min(760f * s, Screen.width - 30f);
            float h = Mathf.Min(needH, Screen.height - 20f);
            Rect card = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            DrawRect(card, new Color(0.045f, 0.065f, 0.08f, 0.965f));
            DrawRect(new Rect(card.x, card.y, card.width, 3f * s), new Color(0.82f, 0.68f, 0.36f, 0.95f));
            DrawRect(new Rect(card.x, card.yMax - 1f * s, card.width, 1f * s), new Color(0.82f, 0.68f, 0.36f, 0.35f));

            float x = card.x + pad;
            float cw = card.width - pad * 2f;
            float y = card.y + 14f * s;

            GUI.Label(new Rect(x, y, cw - 96f * s, 34f * s), "设置 · 游戏控制台", titleStyle);
            if (GUI.Button(new Rect(x + cw - 86f * s, y + 3f * s, 86f * s, 30f * s), "关闭 Esc", btnStyle)) Close();
            y += 34f * s;
            GUI.Label(new Rect(x, y, cw, 22f * s), "语音助手、导览与展陈功能可随时开关 · 修改立即生效并保存到本机 PlayerPrefs", subStyle);
            y += 24f * s;
            DrawRect(new Rect(x, y, cw, 1f * s), new Color(1f, 1f, 1f, 0.12f));
            y += 10f * s;

            float contentBottom = card.yMax - footerH - 6f * s;
            for (int g = 0; g < groups.Length; g++)
            {
                string group = groups[g];
                if (y + groupH + rowH > contentBottom) break;
                GUI.Label(new Rect(x, y, cw, groupH), group, sectionStyle);
                y += groupH;
                List<SettingsItem> items = SettingsProfile.GetGroup(group);
                for (int i = 0; i < items.Count; i++)
                {
                    SettingsItem item = items[i];
                    if (item == null) continue;
                    if (y + rowH > contentBottom) break;
                    bool on = ctrl.IsEnabled(item.id);
                    Rect row = new Rect(x, y, cw, rowH - 4f * s);
                    DrawRect(row, new Color(1f, 1f, 1f, 0.045f));
                    DrawRect(new Rect(row.x, row.y, 3f * s, row.height), on ? new Color(0.6f, 0.74f, 0.46f, 0.95f) : new Color(0.55f, 0.38f, 0.38f, 0.9f));
                    GUI.Label(new Rect(row.x + 12f * s, row.y + 4f * s, row.width - 112f * s, 22f * s), item.displayName + "  ·  " + item.shortcutLabel, bodyStyle);
                    GUI.Label(new Rect(row.x + 12f * s, row.y + 24f * s, row.width - 112f * s, 18f * s), item.summary, smallStyle);
                    Rect br = new Rect(row.xMax - 92f * s, row.y + (row.height - 30f * s) * 0.5f, 82f * s, 30f * s);
                    Color oldBg = GUI.backgroundColor;
                    GUI.backgroundColor = on ? new Color(0.38f, 0.56f, 0.36f, 1f) : new Color(0.46f, 0.30f, 0.30f, 1f);
                    if (GUI.Button(br, on ? "已开启" : "已关闭", toggleStyle)) ToggleFeature(item.id);
                    GUI.backgroundColor = oldBg;
                    y += rowH;
                }
            }

            float fy = card.yMax - pad - footerH + 4f * s;
            float bw = Mathf.Min(180f * s, (cw - 12f * s) * 0.5f);
            float bh = 36f * s;
            if (GUI.Button(new Rect(x, fy, bw, bh), "全部恢复默认", btnStyle)) ResetAll();
            if (GUI.Button(new Rect(x + bw + 10f * s, fy, bw, bh), "完成并关闭", btnStyle)) Close();
            GUI.Label(new Rect(x + bw * 2f + 20f * s, fy, cw - bw * 2f - 20f * s, 34f * s), ctrl.GetStatus(), smallStyle);
            GUI.Label(new Rect(x, fy + bh + 6f * s, cw, 20f * s), "F3 开关 · Esc 关闭 · 关闭某项后对应快捷键/面板/语音入口即时停用，核心移动与场景菜单不受影响", footerStyle);
        }

        void OnGUI()
        {
            if (!Application.isPlaying) return;
            ResolveRefs();
            if (router != null && router.mode == InputMode.XR) return;
            if (!IsOpen) return;
            DrawOnGUI();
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