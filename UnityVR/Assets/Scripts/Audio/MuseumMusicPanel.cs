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
    /// 桌面端「博物馆纯音乐」面板（OnGUI + 系统字体）：
    /// - 左上角常驻迷你播放条：播放/暂停、下一首、打开列表；一键操作不打断漫游；
    /// - T 打开完整面板：5 首中国风纯音乐列表、播放/暂停、上一首/下一首、停止、音量调节与进度条；
    /// - 空格 播放/暂停，←/→ 切换曲目，Esc 关闭；与声景/设置/AI 等面板互斥；XR 跳过 OnGUI，直接调用公开 API。
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class MuseumMusicPanel : MonoBehaviour
    {
        public KeyCode toggleKey = KeyCode.T;

        public static bool IsOpen { get; private set; }
        public static MuseumMusicPanel Instance { get; private set; }

        FirstPersonController controller;
        PlayerInputRouter router;
        ExhibitInfoPanel infoPanel;
        ExhibitDisassemblyController disassembly;
        ExhibitInspectController inspect;

        Font font;
        Texture2D white;
        GUIStyle titleStyle, subStyle, smallStyle, bodyStyle, noteStyle, sectionStyle;
        GUIStyle cardStyle, cardActiveStyle, btnStyle, playBtnStyle, smallBtnStyle, miniTitleStyle, miniBtnStyle;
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
            if (FindObjectOfType<MuseumMusicPanel>() != null) return;
            GameObject go = new GameObject("_MuseumMusicUI");
            go.AddComponent<MuseumMusicPanel>();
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
            if (RuntimeAiManager.Instance != null && RuntimeAiManager.Instance.IsPanelOpen) return;

            if (Input.GetKeyDown(toggleKey)) Toggle();
            if (!IsOpen) return;
            if (IsOtherModalOpen()) { Close(); return; }
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
            if (Input.GetKeyDown(KeyCode.Space)) TogglePlayback();
            if (Input.GetKeyDown(KeyCode.LeftArrow)) PreviousTrack();
            if (Input.GetKeyDown(KeyCode.RightArrow)) NextTrack();
            if (router != null && router.mode == InputMode.Desktop && Cursor.lockState == CursorLockMode.Locked)
                controller.SetCursorLocked(false);
        }

        void ResolveRefs()
        {
            if (controller == null) controller = FindObjectOfType<FirstPersonController>();
            if (router == null) router = FindObjectOfType<PlayerInputRouter>();
            if (infoPanel == null) infoPanel = FindObjectOfType<ExhibitInfoPanel>();
            if (disassembly == null) disassembly = FindObjectOfType<ExhibitDisassemblyController>();
            if (inspect == null) inspect = FindObjectOfType<ExhibitInspectController>();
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
            if (SettingsPanel.IsOpen && SettingsPanel.Instance != null) SettingsPanel.Instance.Close();
            if (SoundscapePanel.IsOpen && SoundscapePanel.Instance != null) SoundscapePanel.Instance.Close();
            if (ExhibitSwapController.IsOpen && ExhibitSwapController.Instance != null) ExhibitSwapController.Instance.Close();
            if (RuntimeAiManager.Instance != null && RuntimeAiManager.Instance.IsPanelOpen) RuntimeAiManager.Instance.ClosePanel();
            IsOpen = true;
            MuseumMusicController.EnsureExists();
        }

        public void Close()
        {
            IsOpen = false;
        }

        bool IsOtherModalOpen()
        {
            if (SoundscapePanel.IsOpen || SettingsPanel.IsOpen || QuizPanel.IsOpen || StampServicePanel.IsOpen ||
                AtmospherePanel.IsOpen || ArchitecturePanel.IsOpen || CompanionPanel.IsOpen || ExhibitSwapController.IsOpen)
                return true;
            if (RuntimeAiManager.Instance != null && RuntimeAiManager.Instance.IsPanelOpen) return true;
            if (infoPanel != null && infoPanel.IsShown) return true;
            if (disassembly != null && disassembly.IsEngaged) return true;
            if (inspect != null && inspect.IsInspecting) return true;
            return false;
        }

        public bool TogglePlayback()
        {
            MuseumMusicController ctrl = MuseumMusicController.EnsureExists();
            return ctrl != null && ctrl.Toggle();
        }

        public bool SelectTrack(int index)
        {
            MuseumMusicController ctrl = MuseumMusicController.EnsureExists();
            return ctrl != null && ctrl.SelectTrack(index);
        }

        public bool NextTrack()
        {
            MuseumMusicController ctrl = MuseumMusicController.EnsureExists();
            return ctrl != null && ctrl.Next();
        }

        public bool PreviousTrack()
        {
            MuseumMusicController ctrl = MuseumMusicController.EnsureExists();
            return ctrl != null && ctrl.Previous();
        }

        public void StopMusic()
        {
            MuseumMusicController ctrl = MuseumMusicController.EnsureExists();
            if (ctrl != null) ctrl.Stop();
        }

        public float AdjustVolume(float delta)
        {
            MuseumMusicController ctrl = MuseumMusicController.EnsureExists();
            return ctrl != null ? ctrl.AdjustVolume(delta) : 0f;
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
            bodyStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(13f * s), wordWrap = true };
            bodyStyle.normal.textColor = new Color(0.9f, 0.92f, 0.9f, 0.96f);
            noteStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(11.5f * s), wordWrap = true };
            noteStyle.normal.textColor = new Color(0.72f, 0.76f, 0.78f, 0.9f);
            sectionStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(13f * s) };
            sectionStyle.normal.textColor = new Color(0.90f, 0.92f, 0.88f, 0.96f);

            cardStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = Mathf.RoundToInt(13f * s),
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                padding = new RectOffset(12, 10, 8, 8)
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

            smallBtnStyle = new GUIStyle(btnStyle);
            smallBtnStyle.fontSize = Mathf.RoundToInt(12f * s);
            smallBtnStyle.padding = new RectOffset(4, 4, 4, 4);

            playBtnStyle = new GUIStyle(btnStyle);
            playBtnStyle.fontStyle = FontStyle.Bold;
            playBtnStyle.normal.textColor = Color.white;

            miniTitleStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(12.5f * s), wordWrap = false };
            miniTitleStyle.normal.textColor = new Color(0.97f, 0.94f, 0.86f, 0.96f);
            miniBtnStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = Mathf.RoundToInt(11.5f * s),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                padding = new RectOffset(4, 4, 2, 2)
            };
            miniBtnStyle.normal.textColor = new Color(0.94f, 0.94f, 0.90f, 0.96f);
            miniBtnStyle.hover.textColor = Color.white;
            stylesReady = true;
        }

        void OnGUI()
        {
            if (!Application.isPlaying) return;
            ResolveRefs();
            if (router != null && router.mode == InputMode.XR) return;
            GUI.depth = -100;
            MuseumMusicController ctrl = MuseumMusicController.Instance;
            if (ctrl == null) return;

            float miniScale = Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.25f);
            if (IsOpen)
            {
                float panelScale = Mathf.Clamp(Screen.height / 660f, 0.34f, 1.2f);
                EnsureStyles(panelScale);
                if (white == null || font == null) return;
                DrawFullPanel(ctrl, panelScale);
            }
            else if (!IsOtherModalOpen())
            {
                EnsureStyles(miniScale);
                if (white == null || font == null) return;
                DrawMiniBar(ctrl, miniScale);
            }
        }

        void DrawMiniBar(MuseumMusicController ctrl, float s)
        {
            float barW = Mathf.Min(430f * s, Screen.width - 44f * s);
            Rect bar = new Rect(22f * s, 126f * s, barW, 42f * s);
            DrawRect(bar, new Color(0.03f, 0.045f, 0.05f, 0.74f));
            DrawBorder(bar, new Color(1f, 0.9f, 0.72f, 0.20f), 1f * s);
            DrawRect(new Rect(bar.x, bar.y, 4f * s, bar.height), new Color(0.92f, 0.62f, 0.22f, 0.95f));

            string state = !ctrl.IsOpen ? "未播放" : (ctrl.IsPaused ? "已暂停" : "播放中");
            string label = "♪ 纯音乐 · " + ctrl.CurrentTrack.title + " · " + state;
            float bw1 = 72f * s, bw2 = 62f * s, bw3 = 68f * s, gap = 6f * s;
            float buttonsW = bw1 + bw2 + bw3 + gap * 2f;
            float labelW = Mathf.Max(80f * s, bar.width - buttonsW - 26f * s);
            GUI.Label(new Rect(bar.x + 12f * s, bar.y, labelW, bar.height), label, miniTitleStyle);

            float bx = bar.xMax - 10f * s - buttonsW;
            float by = bar.y + 5f * s;
            float bh = bar.height - 10f * s;
            Color old = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.22f, 0.32f, 0.34f, 1f);
            if (GUI.Button(new Rect(bx, by, bw1, bh), ctrl.IsOpen && !ctrl.IsPaused ? "暂停" : "播放", miniBtnStyle)) TogglePlayback();
            if (GUI.Button(new Rect(bx + bw1 + gap, by, bw2, bh), "下一首", miniBtnStyle)) NextTrack();
            GUI.backgroundColor = new Color(0.34f, 0.28f, 0.17f, 1f);
            if (GUI.Button(new Rect(bx + bw1 + bw2 + gap * 2f, by, bw3, bh), "T 列表", miniBtnStyle)) Open();
            GUI.backgroundColor = old;
        }

        void DrawFullPanel(MuseumMusicController ctrl, float s)
        {
            float widthScale = Mathf.Clamp(Screen.width / 780f, 0.4f, 1.2f);
            float w = Mathf.Min(740f * widthScale, Screen.width - 16f);
            float h = Mathf.Min(640f * s, Screen.height - 8f);
            Rect card = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            DrawRect(card, new Color(0.045f, 0.07f, 0.08f, 0.95f));
            DrawRect(new Rect(card.x, card.y, card.width, 2f * s), new Color(0.72f, 0.62f, 0.4f, 0.9f));

            float pad = 24f * s;
            Rect r = new Rect(card.x + pad, card.y + 14f * s, card.width - pad * 2f, 30f * s);
            GUI.Label(r, "博物馆纯音乐", titleStyle);
            r.y += 32f * s;
            GUI.Label(r, "五首中国风纯音乐 · 本地离线播放 · 导览语音播放时自动降低音量", subStyle);

            // 当前曲目与进度
            r.y += 34f * s;
            Rect now = new Rect(r.x, r.y, r.width, 66f * s);
            DrawRect(now, new Color(0.08f, 0.12f, 0.13f, 0.9f));
            DrawBorder(now, new Color(1f, 0.9f, 0.72f, 0.16f), 1f * s);
            MuseumMusicController.MusicTrack track = ctrl.CurrentTrack;
            string state = !ctrl.IsOpen ? "未播放" : (ctrl.IsPaused ? "已暂停" : "播放中");
            string nowTitle = string.Format("{0:00}  {1}  ·  {2}", ctrl.CurrentIndex + 1, track.title, state);
            GUI.Label(new Rect(now.x + 12f * s, now.y + 6f * s, now.width - 24f * s, 24f * s), nowTitle, sectionStyle);
            GUI.Label(new Rect(now.x + 12f * s, now.y + 29f * s, now.width - 150f * s, 20f * s), track.subtitle + "  ·  " + track.hallName, smallStyle);
            string durationLabel = ctrl.IsOpen && ctrl.Duration > 0.01f
                ? FormatTime(ctrl.CurrentTime) + " / " + FormatTime(ctrl.Duration)
                : "--:-- / --:--";
            GUI.Label(new Rect(now.xMax - 126f * s, now.y + 29f * s, 114f * s, 20f * s), durationLabel, smallStyle);

            float barY = now.yMax - 11f * s;
            Rect trackBg = new Rect(now.x + 12f * s, barY, now.width - 24f * s, 5f * s);
            DrawRect(trackBg, new Color(1f, 1f, 1f, 0.12f));
            float dur = ctrl.Duration;
            float progress = dur > 0.01f ? Mathf.Clamp01(ctrl.CurrentTime / dur) : 0f;
            if (progress > 0f) DrawRect(new Rect(trackBg.x, trackBg.y, trackBg.width * progress, trackBg.height), new Color(0.92f, 0.68f, 0.34f, 0.95f));

            if (!string.IsNullOrEmpty(ctrl.LastError))
                GUI.Label(new Rect(now.x + 12f * s, now.yMax + 2f * s, now.width - 24f * s, 18f * s), "音频加载失败：" + ctrl.LastError, noteStyle);

            // 曲目列表
            r.y = now.yMax + 18f * s;
            float gap = 8f * s;
            float rowH = 54f * s;
            Color oldContent = GUI.backgroundColor;
            for (int i = 0; i < MuseumMusicController.Tracks.Length; i++)
            {
                MuseumMusicController.MusicTrack t = MuseumMusicController.Tracks[i];
                Rect rr = new Rect(r.x, r.y + i * (rowH + gap), r.width, rowH);
                bool active = i == ctrl.CurrentIndex && ctrl.IsOpen;
                GUI.backgroundColor = active ? new Color(0.62f, 0.5f, 0.28f, 1f) : new Color(0.18f, 0.26f, 0.28f, 1f);
                if (GUI.Button(rr, string.Empty, active ? cardActiveStyle : cardStyle))
                    SelectTrack(i);
                GUI.backgroundColor = oldContent;
                GUI.Label(new Rect(rr.x + 12f * s, rr.y + 7f * s, rr.width - 24f * s, 22f * s),
                    string.Format("{0:00}  {1}{2}", i + 1, t.title, active ? (ctrl.IsPaused ? "  ▮▮ 已暂停" : "  ▶ 播放中") : ""),
                    active ? cardActiveStyle : bodyStyle);
                GUI.Label(new Rect(rr.x + 12f * s, rr.y + 29f * s, rr.width - 150f * s, 18f * s), t.subtitle, smallStyle);
                GUI.Label(new Rect(rr.xMax - 132f * s, rr.y + 29f * s, 120f * s, 18f * s), t.hallName, smallStyle);
            }
            r.y += MuseumMusicController.Tracks.Length * (rowH + gap) + 4f * s;

            // 操作按钮行
            float bh = 38f * s;
            float bwPlay = 128f * s;
            float avail = r.width - bwPlay - 5f * gap;
            float bw = avail / 5f;
            GUI.backgroundColor = new Color(0.52f, 0.4f, 0.22f, 1f);
            if (GUI.Button(new Rect(r.x, r.y, bwPlay, bh), ctrl.IsOpen && !ctrl.IsPaused ? "❚❚ 暂停" : "▶ 播放", playBtnStyle))
                TogglePlayback();
            GUI.backgroundColor = new Color(0.18f, 0.26f, 0.28f, 1f);
            float x = r.x + bwPlay + gap;
            if (GUI.Button(new Rect(x, r.y, bw, bh), "上一首", btnStyle)) PreviousTrack(); x += bw + gap;
            if (GUI.Button(new Rect(x, r.y, bw, bh), "下一首", btnStyle)) NextTrack(); x += bw + gap;
            if (GUI.Button(new Rect(x, r.y, bw, bh), "停止", btnStyle)) StopMusic(); x += bw + gap;
            if (GUI.Button(new Rect(x, r.y, bw, bh), "音量 -", btnStyle)) AdjustVolume(-0.08f); x += bw + gap;
            if (GUI.Button(new Rect(x, r.y, bw, bh), "音量 +", btnStyle)) AdjustVolume(0.08f);
            GUI.backgroundColor = oldContent;

            r.y += bh + 10f * s;
            GUI.Label(new Rect(r.x, r.y, r.width, 20f * s),
                "音量 " + Mathf.RoundToInt(ctrl.Volume * 100f) + "%  ·  T 关闭面板 · 空格 播放/暂停 · ←/→ 切换 · Esc 关闭",
                smallStyle);
            r.y += 20f * s;
            GUI.Label(new Rect(r.x, r.y, r.width, 20f * s),
                "纯音乐与合成声景互斥：开始播放纯音乐会自动关闭合成声景；关闭面板后左上角迷你播放条仍可快速控制。",
                noteStyle);
        }

        static string FormatTime(float seconds)
        {
            if (seconds < 0f || float.IsNaN(seconds)) seconds = 0f;
            int t = Mathf.FloorToInt(seconds);
            return string.Format("{0}:{1:00}", t / 60, t % 60);
        }

        void DrawRect(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, white);
            GUI.color = old;
        }

        void DrawBorder(Rect rect, Color color, float thickness)
        {
            DrawRect(new Rect(rect.x, rect.y, rect.width, thickness), color);
            DrawRect(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            DrawRect(new Rect(rect.x, rect.y, thickness, rect.height), color);
            DrawRect(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}