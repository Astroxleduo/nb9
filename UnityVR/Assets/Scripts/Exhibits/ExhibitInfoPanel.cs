using System.Collections.Generic;
using NB9.Stamps;
using NB9.Companion;
using NB9.Audio;
using NB9.Settings;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// T7：展品信息面板（OnGUI，沿用 PanoramaHUD 的视觉风格：
    /// 深色半透明卡片 + 细边框 + 琥珀色强调条，字体与展签统一用打包的 NB9Sans）。
    ///
    /// - Show(ExhibitInfo)：显示 名称 / 编号 / 年代 · 类型 / 简介 / “教学示意性复刻，非馆藏真品” 标注，并暂停该展品转台；
    /// - Hide()：关闭面板并恢复转台；
    /// - 关闭方式：面板右上角“关闭”按钮、Esc 键、或再次按交互键（由 ExhibitInteractor 处理）；
    /// - 未打开面板时，在屏幕下方绘制准星对准展品的提示条（按 E / 扳机 查看 · 展品名）；
    /// - 面板顶部显示“第几件 / 共几件”与已浏览件数，给观众一条隐性的参观进度线索。
    /// - 头显端（XR 模式）改由 ExhibitWorldUI 绘制世界空间信息卡与提示，OnGUI 自动跳过；
    ///   关闭方式为 B/Y 或再次按交互键（扳机先进入放大观察、再按返回）。
    /// </summary>
    public class ExhibitInfoPanel : MonoBehaviour
    {
        public ExhibitInteractor interactor;
        public ExhibitInspectController inspect;
        public ExhibitDisassemblyController disassembly;
        public Museum.Preview.PlayerInputRouter router;
        public ExhibitWorldUI worldUI;
        public ExhibitAudioGuide audioGuide;

        public bool IsShown { get { return currentInfo != null; } }
        public ExhibitInfo CurrentInfo { get { return currentInfo; } }

        /// <summary>当前是否有信息卡打开（供 FirstPersonController 等判断按键上下文，避免 A/X 同时跳跃）。</summary>
        public static bool AnyShown { get; private set; }

        const string Eyebrow = "EXHIBIT · 展品信息";
        const string Disclaimer = "教学示意性复刻，非馆藏真品";

        static readonly Color Amber = new Color(0.92f, 0.62f, 0.22f, 0.95f);
        static readonly Color AmberBright = new Color(0.98f, 0.70f, 0.30f, 1f);

        ExhibitInfo currentInfo;
        readonly List<Turntable> pausedTurns = new List<Turntable>();
        readonly HashSet<string> visited = new HashSet<string>();

        Font font;
        Texture2D white;
        GUIStyle eyebrowStyle, titleStyle, subStyle, labelStyle, bodyStyle, noteStyle, btnStyle, inspectBtnStyle, actionDarkStyle, promptStyle;
        GUIStyle audioLabelStyle, audioStatusStyle, audioSubStyle, audioBtnStyle, audioBtnDarkStyle, audioFactStyle;
        bool stylesReady;

        void Awake()
        {
            font = ExhibitStyle.Typeface;
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            white.SetPixel(0, 0, Color.white);
            white.Apply();
            white.hideFlags = HideFlags.HideAndDontSave;
        }

        void Start()
        {
            ResolveRefs();
        }

        void ResolveRefs()
        {
            if (router == null) router = FindObjectOfType<Museum.Preview.PlayerInputRouter>();
            if (worldUI == null) worldUI = FindObjectOfType<ExhibitWorldUI>();
            if (interactor == null) interactor = FindObjectOfType<ExhibitInteractor>();
            if (inspect == null) inspect = FindObjectOfType<ExhibitInspectController>();
            if (disassembly == null) disassembly = FindObjectOfType<ExhibitDisassemblyController>();
            if (audioGuide == null) audioGuide = FindObjectOfType<ExhibitAudioGuide>();
        }

        bool IsXrMode
        {
            get { return router != null && router.mode == Museum.Preview.InputMode.XR; }
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (currentInfo == null) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Hide();
                return;
            }
            // 头显端：B/Y（返回键）关闭信息面板；扳机 / A·X 由 ExhibitInteractor 接管进入放大观察
            if (IsXrMode && router.Active != null && router.Active.BackDown)
            {
                Hide();
            }
        }

        void OnDestroy()
        {
            AnyShown = false;
            if (audioGuide != null) audioGuide.Detach("panel-destroy");
            if (white != null) Destroy(white);
        }

        // ------------------------------------------------------------------ 对外接口
        public void Show(ExhibitInfo info)
        {
            if (info == null) return;
            ResolveRefs();
            if (CompanionPanel.IsOpen && CompanionPanel.Instance != null) CompanionPanel.Instance.Close();
            if (SoundscapePanel.IsOpen && SoundscapePanel.Instance != null) SoundscapePanel.Instance.Close();
            if (SettingsPanel.IsOpen && SettingsPanel.Instance != null) SettingsPanel.Instance.Close();
            if (currentInfo != null && currentInfo != info)
            {
                ExhibitFocusTransition.UnfocusExhibit(currentInfo);
                ResumeTurntables();
            }

            currentInfo = info;
            AnyShown = true;
            if (!string.IsNullOrEmpty(info.exhibitId))
            {
                visited.Add(info.exhibitId);
                if (!info.isExtended) VisitStampCollector.NotifyExhibitViewed(info.exhibitId);
            }
            pausedTurns.Clear();
            foreach (Turntable t in info.GetComponentsInChildren<Turntable>(true))
            {
                if (t != null && t.running)
                {
                    pausedTurns.Add(t);
                    t.running = false;
                }
            }
            if (audioGuide == null) audioGuide = FindObjectOfType<ExhibitAudioGuide>();
            if (audioGuide != null) audioGuide.Attach(info);
            if (worldUI != null) worldUI.ShowInfo(info, visited.Count);
            ExhibitFocusTransition.FocusExhibit(info);
            Nb9Log.V("[Exhibit] 信息面板显示 " + info.exhibitId + "（" + info.displayName + "）");
        }

        public void Hide(bool keepAudio = false)
        {
            if (currentInfo == null) return;
            string id = currentInfo.exhibitId;
            ExhibitFocusTransition.UnfocusExhibit(currentInfo);
            ResumeTurntables();
            currentInfo = null;
            AnyShown = false;
            if (audioGuide != null)
            {
                if (keepAudio) audioGuide.KeepForInspect();
                else audioGuide.Detach("panel-hide");
            }
            if (worldUI != null) worldUI.HideInfo();
            Nb9Log.V("[Exhibit] 信息面板关闭 " + id);
        }

        void ResumeTurntables()
        {
            foreach (Turntable t in pausedTurns)
            {
                if (t != null) t.running = true;
            }
            pausedTurns.Clear();
        }

        // ------------------------------------------------------------------ 样式
        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;

            eyebrowStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            eyebrowStyle.normal.textColor = new Color(0.98f, 0.78f, 0.42f, 0.95f);

            titleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft, wordWrap = true };
            titleStyle.normal.textColor = new Color(1f, 1f, 1f, 0.98f);

            subStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            subStyle.normal.textColor = new Color(1f, 0.86f, 0.62f, 0.92f);

            labelStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            labelStyle.normal.textColor = new Color(1f, 1f, 1f, 0.72f);

            bodyStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, wordWrap = true };
            bodyStyle.normal.textColor = new Color(1f, 1f, 1f, 0.92f);

            noteStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            noteStyle.normal.textColor = new Color(1f, 0.80f, 0.52f, 0.88f);

            btnStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            btnStyle.normal.textColor = new Color(1f, 0.95f, 0.86f, 1f);
            btnStyle.hover.textColor = Color.white;

            inspectBtnStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            inspectBtnStyle.normal.textColor = new Color(0.10f, 0.08f, 0.05f, 0.92f);
            inspectBtnStyle.hover.textColor = new Color(0.10f, 0.08f, 0.05f, 1f);
            actionDarkStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            actionDarkStyle.normal.textColor = new Color(1f, 0.88f, 0.66f, 0.98f);
            actionDarkStyle.hover.textColor = Color.white;

            promptStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            promptStyle.normal.textColor = new Color(1f, 0.94f, 0.82f, 0.98f);

            audioLabelStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            audioLabelStyle.normal.textColor = new Color(1f, 0.78f, 0.42f, 0.98f);
            audioStatusStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleRight, wordWrap = false };
            audioStatusStyle.normal.textColor = new Color(1f, 0.86f, 0.62f, 0.95f);
            audioSubStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, wordWrap = true, richText = true };
            audioSubStyle.normal.textColor = new Color(1f, 1f, 1f, 0.92f);
            audioBtnStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            audioBtnStyle.normal.textColor = new Color(1f, 0.95f, 0.86f, 1f);
            audioBtnStyle.hover.textColor = Color.white;
            audioBtnDarkStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            audioBtnDarkStyle.normal.textColor = new Color(0.10f, 0.08f, 0.05f, 0.96f);
            audioFactStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            audioFactStyle.normal.textColor = new Color(1f, 0.80f, 0.52f, 0.90f);
        }

        // ------------------------------------------------------------------ 绘制
        void OnGUI()
        {
            if (!Application.isPlaying) return;
            // 引用已在 Start / Show 中解析；OnGUI 每帧会触发多次（Layout / Repaint / 输入事件），不再每次重查
            if (IsXrMode) return; // 头显内 OnGUI 不可见，改由 ExhibitWorldUI 显示
            EnsureStyles();

            float w = Screen.width;
            float h = Screen.height;
            float s = Mathf.Clamp(h / 1080f, 0.72f, 1.25f);

            if (currentInfo == null)
            {
                DrawPrompt(w, h, s);
                return;
            }

            ExhibitInfo info = currentInfo;

            // ---- 统一度量：先在“可用区域”（避开底部场景导航条）里排布，再按同一组间距累计高度，
            //      保证卡片高度、文字块与按钮位置严格一致，不随简介长短漂移。
            float cardW = Mathf.Min(w - 92f * s, 560f * s);
            float padX = 34f * s;
            float padTop = 26f * s;
            float padBottom = 28f * s;
            float cw = cardW - padX * 2f;

            eyebrowStyle.fontSize = Mathf.RoundToInt(12.5f * s);
            titleStyle.fontSize = Mathf.RoundToInt(28f * s);
            subStyle.fontSize = Mathf.RoundToInt(14f * s);
            labelStyle.fontSize = Mathf.RoundToInt(12f * s);
            bodyStyle.fontSize = Mathf.RoundToInt(15.5f * s);
            noteStyle.fontSize = Mathf.RoundToInt(12.5f * s);
            btnStyle.fontSize = Mathf.RoundToInt(12.5f * s);
            inspectBtnStyle.fontSize = Mathf.RoundToInt(15f * s);
            actionDarkStyle.fontSize = Mathf.RoundToInt(15f * s);
            audioLabelStyle.fontSize = Mathf.RoundToInt(12.5f * s);
            audioStatusStyle.fontSize = Mathf.RoundToInt(11.5f * s);
            audioSubStyle.fontSize = Mathf.RoundToInt(11.5f * s);
            audioBtnStyle.fontSize = Mathf.RoundToInt(11.5f * s);
            audioBtnDarkStyle.fontSize = Mathf.RoundToInt(11.5f * s);
            audioFactStyle.fontSize = Mathf.RoundToInt(10.5f * s);

            float topRowH = 30f * s;
            float gapTopTitle = 18f * s;
            float gapTitleMeta = 8f * s;
            float metaH = 20f * s;
            float gapMetaRule = 18f * s;
            float ruleH = 1f * s;
            float gapRuleLabel = 16f * s;
            float labelH = 18f * s;
            float gapLabelBody = 8f * s;
            float gapBodyRule = 18f * s;
            float gapRuleNote = 12f * s;
            float gapNoteBtn = 16f * s;
            float btnH = 46f * s;
            float closeW = 64f * s;

            string title = string.IsNullOrEmpty(info.displayName) ? info.exhibitId : info.displayName;
            string desc = string.IsNullOrEmpty(info.description) ? "（暂无简介）" : info.description;
            if (info.isExtended)
            {
                if (!string.IsNullOrEmpty(info.license)) desc += "\n许可：" + info.license;
                if (!string.IsNullOrEmpty(info.source)) desc += "\n来源：" + info.source;
                if (!string.IsNullOrEmpty(info.attribution)) desc += "\n署名：" + info.attribution;
            }
            string meta = string.IsNullOrEmpty(info.era) && string.IsNullOrEmpty(info.category)
                ? "年代 / 类型未标注"
                : (info.era ?? "") + (string.IsNullOrEmpty(info.era) || string.IsNullOrEmpty(info.category) ? "" : " · ") + (info.category ?? "");
            string note = info.isExtended
                ? (string.IsNullOrEmpty(info.teachingLabel)
                    ? "提示：特别展资产按许可展示（教学示意/同类器物以展签为准），请遵守许可与署名 · 按 E / 扳机 放大观察 · Esc 关闭"
                    : "提示：" + info.teachingLabel + " · 请遵守许可与署名 · 按 E / 扳机 放大观察 · Esc 关闭")
                : ("提示：" + Disclaimer + " · 按 E / 扳机 放大观察 · Esc 关闭");
            if (disassembly != null && GameSettingsController.IsFeatureEnabled("inspect") && disassembly.CanDisassemble(info.exhibitId))
            {
                string disLabel = disassembly.GetEntryButtonLabel(info.exhibitId);
                note = note.Replace(" · Esc 关闭", " · 可点「" + disLabel + "」实时查看 · Esc 关闭");
                if (disassembly.HasVariantToggleFor(info.exhibitId))
                    note = note.Replace(" · Esc 关闭", "（拆解页可切换旧版） · Esc 关闭");
            }
            string eyebrow = info.isExtended ? "SPECIAL EXHIBIT" : Eyebrow;
            if (info.displayIndex > 0 && info.displayTotal > 0)
            {
                eyebrow = (info.isExtended ? "SPECIAL " : "EXHIBIT ") + info.displayIndex.ToString("00") + " / " + info.displayTotal.ToString("00") +
                          "  ·  " + (info.isExtended ? "特别展" : "已看") + " " + (info.isExtended ? info.displayIndex : visited.Count) + " / " + info.displayTotal;
            }

            float titleH = Mathf.Max(38f * s, titleStyle.CalcHeight(new GUIContent(title), cw));
            float bodyH = Mathf.Max(58f * s, bodyStyle.CalcHeight(new GUIContent(desc), cw));
            float noteH = Mathf.Max(20f * s, noteStyle.CalcHeight(new GUIContent(note), cw));

            bool showAudio = audioGuide != null && audioGuide.HasEntry;
            float gapNoteAudio = showAudio ? 14f * s : 0f;
            float audioH = showAudio ? 196f * s : 0f;
            float cardH = padTop + topRowH + gapTopTitle + titleH + gapTitleMeta + metaH + gapMetaRule + ruleH +
                          gapRuleLabel + labelH + gapLabelBody + bodyH + gapBodyRule + ruleH + gapRuleNote +
                          noteH + gapNoteAudio + audioH + gapNoteBtn + btnH + padBottom;

            // 可用区域 = 底部导航条以上
            float dockReserve = 118f * s;
            float usableH = Mathf.Max(cardH + 12f * s, h - dockReserve);
            float cardX = w - cardW - 44f * s;
            float cardY = Mathf.Clamp((usableH - cardH) * 0.5f, 16f * s, Mathf.Max(16f * s, usableH - cardH - 14f * s));
            Rect card = new Rect(cardX, cardY, cardW, cardH);

            // 卡片：投影 + 深色半透明底 + 细边框 + 左侧琥珀强调条
            DrawRect(new Rect(card.x + 4f * s, card.y + 6f * s, card.width, card.height), new Color(0f, 0f, 0f, 0.24f));
            DrawRect(card, new Color(0.035f, 0.045f, 0.052f, 0.94f));
            DrawBorder(card, new Color(1f, 1f, 1f, 0.13f), 1f * s);
            DrawRect(new Rect(card.x, card.y, 5f * s, card.height), Amber);

            float x = card.x + padX;
            float y = card.y + padTop;

            // 顶行：左侧编号 / 进度，右侧“关闭”按钮（同一基线，右缘与正文右缘对齐）
            Rect closeRect = new Rect(x + cw - closeW, y - 3f * s, closeW, topRowH);
            GUI.Label(new Rect(x, y, cw - closeW - 12f * s, topRowH), eyebrow, eyebrowStyle);
            bool hover = closeRect.Contains(Event.current.mousePosition);
            DrawRect(closeRect, new Color(1f, 1f, 1f, hover ? 0.18f : 0.07f));
            DrawBorder(closeRect, new Color(1f, 1f, 1f, hover ? 0.34f : 0.18f), 1f * s);
            GUI.Label(closeRect, "关闭", btnStyle);
            if (GUI.Button(closeRect, GUIContent.none, GUIStyle.none))
            {
                Hide();
                return;
            }
            y += topRowH + gapTopTitle;

            // 标题 / 年代·类型
            GUI.Label(new Rect(x, y, cw, titleH), title, titleStyle);
            y += titleH + gapTitleMeta;
            GUI.Label(new Rect(x, y, cw, metaH), meta, subStyle);
            y += metaH + gapMetaRule;

            DrawRect(new Rect(x, y, cw, ruleH), new Color(1f, 1f, 1f, 0.13f));
            y += ruleH + gapRuleLabel;

            // 「简介」小标签：左侧短琥珀竖条 + 小号标签字，建立“标题 → 小节 → 正文”的层级
            DrawRect(new Rect(x, y + 3f * s, 3f * s, labelH - 6f * s), Amber);
            GUI.Label(new Rect(x + 10f * s, y, cw - 10f * s, labelH), "简介", labelStyle);
            y += labelH + gapLabelBody;

            GUI.Label(new Rect(x, y, cw, bodyH), desc, bodyStyle);
            y += bodyH + gapBodyRule;

            DrawRect(new Rect(x, y, cw, ruleH), new Color(1f, 1f, 1f, 0.10f));
            y += ruleH + gapRuleNote;

            GUI.Label(new Rect(x, y, cw, noteH), note, noteStyle);
            y += noteH;
            if (showAudio)
            {
                y += gapNoteAudio;
                DrawAudioSection(new Rect(x, y, cw, audioH), s);
                y += audioH;
            }
            y += gapNoteBtn;

            // 「放大观察」与（可拆解展品的）「结构拆解」主操作按钮，整行等宽并与内容左右缘对齐
            bool canDisassemble = disassembly != null && GameSettingsController.IsFeatureEnabled("inspect") && disassembly.CanDisassemble(currentInfo.exhibitId);
            float actionGap = 10f * s;
            float inspectW = canDisassemble ? (cw - actionGap) * 0.5f : cw;
            Rect inspectRect = new Rect(x, y, inspectW, btnH);
            bool inspectHover = inspectRect.Contains(Event.current.mousePosition);
            DrawRect(new Rect(inspectRect.x + 2f * s, inspectRect.y + 3f * s, inspectRect.width, inspectRect.height), new Color(0f, 0f, 0f, 0.28f));
            DrawRect(inspectRect, inspectHover ? AmberBright : Amber);
            GUI.Label(inspectRect, "放大观察", inspectBtnStyle);
            if (GUI.Button(inspectRect, GUIContent.none, GUIStyle.none))
            {
                if (inspect != null) inspect.Begin(currentInfo);
                else Debug.LogWarning("[Exhibit] 未找到 ExhibitInspectController，无法进入放大观察");
                return;
            }
            if (canDisassemble)
            {
                Rect disRect = new Rect(x + inspectW + actionGap, y, inspectW, btnH);
                bool disHover = disRect.Contains(Event.current.mousePosition);
                DrawRect(new Rect(disRect.x + 2f * s, disRect.y + 3f * s, disRect.width, disRect.height), new Color(0f, 0f, 0f, 0.28f));
                DrawRect(disRect, disHover ? new Color(0.24f, 0.18f, 0.11f, 0.98f) : new Color(0.15f, 0.12f, 0.08f, 0.96f));
                DrawBorder(disRect, new Color(1f, 0.76f, 0.40f, disHover ? 1f : 0.78f), 1.5f * s);
                GUI.Label(disRect, disassembly.GetEntryButtonLabel(info.exhibitId), actionDarkStyle);
                if (GUI.Button(disRect, GUIContent.none, GUIStyle.none))
                {
                    disassembly.Begin(currentInfo);
                    return;
                }
            }
        }

        void DrawAudioSection(Rect area, float s)
        {
            ExhibitAudioGuide g = audioGuide;
            if (g == null) return;
            float headerH = 20f * s;
            DrawRect(new Rect(area.x, area.y + 3f * s, 3f * s, headerH - 6f * s), Amber);
            GUI.Label(new Rect(area.x + 10f * s, area.y, area.width * 0.42f, headerH), "语音导览", audioLabelStyle);
            string status = g.StatusText;
            if (string.IsNullOrEmpty(status)) status = "点击播放";
            audioStatusStyle.normal.textColor = g.HasError
                ? new Color(1f, 0.48f, 0.42f, 0.98f)
                : new Color(1f, 0.86f, 0.62f, 0.95f);
            GUI.Label(new Rect(area.x + area.width * 0.38f, area.y, area.width * 0.62f, headerH), status, audioStatusStyle);

            float btnY = area.y + 26f * s;
            float btnH = 32f * s;
            float gap = 5f * s;
            float totalW = area.width - gap * 4f;
            float[] weights = { 1.55f, 0.95f, 1.05f, 0.78f, 0.78f };
            float weightSum = 5.11f;
            string playLabel = g.IsLoading ? "加载中" : (g.IsPlaying ? "暂停" : (g.HasError && g.CurrentClip == null ? "重试" : "播放"));
            string[] labels = { playLabel, "重播", g.IsMuted ? "取消静音" : "静音", "音量-", "音量+" };
            float bx = area.x;
            for (int i = 0; i < labels.Length; i++)
            {
                float bw = totalW * weights[i] / weightSum;
                Rect r = new Rect(bx, btnY, bw, btnH);
                bool primary = i == 0;
                bool hover = r.Contains(Event.current.mousePosition);
                if (primary)
                {
                    DrawRect(r, hover ? AmberBright : Amber);
                    GUI.Label(r, labels[i], audioBtnDarkStyle);
                }
                else
                {
                    DrawRect(r, new Color(1f, 1f, 1f, hover ? 0.16f : 0.07f));
                    DrawBorder(r, new Color(1f, 1f, 1f, hover ? 0.34f : 0.18f), 1f * s);
                    GUI.Label(r, labels[i], audioBtnStyle);
                }
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    if (i == 0) g.TogglePlay();
                    else if (i == 1) g.Replay();
                    else if (i == 2) g.ToggleMute();
                    else if (i == 3) g.AdjustVolume(-0.2f);
                    else g.AdjustVolume(0.2f);
                }
                bx += bw + gap;
            }

            float subY = btnY + btnH + 8f * s;
            float factH = 18f * s;
            float subH = Mathf.Max(42f * s, area.height - (subY - area.y) - factH - 5f * s);
            Rect box = new Rect(area.x, subY, area.width, subH);
            DrawRect(box, new Color(0.05f, 0.075f, 0.09f, 0.86f));
            DrawBorder(box, new Color(1f, 0.90f, 0.72f, 0.14f), 1f * s);
            GUI.Label(new Rect(box.x + 9f * s, box.y + 6f * s, box.width - 18f * s, box.height - 12f * s),
                g.SubtitleContextRich, audioSubStyle);
            GUI.Label(new Rect(area.x, box.yMax + 4f * s, area.width * 0.5f, factH), g.FactLine, audioFactStyle);
            GUI.Label(new Rect(area.x + area.width * 0.48f, box.yMax + 4f * s, area.width * 0.52f, factH),
                g.ControlHint, audioStatusStyle);
        }

        void DrawPrompt(float w, float h, float s)
        {
            string prompt = interactor != null ? interactor.Prompt : string.Empty;
            if (string.IsNullOrEmpty(prompt)) return;

            // 与门禁提示（PanoramaHUD）共用同一位置与样式：贴底部导航条上方居中，不遮挡展品与铭牌
            promptStyle.fontSize = Mathf.RoundToInt(17f * s);
            float bw = Mathf.Min(w - 48f * s, 520f * s);
            float bh = 40f * s;
            Rect box = new Rect((w - bw) * 0.5f, h - 156f * s, bw, bh);
            DrawRect(box, new Color(0.02f, 0.025f, 0.03f, 0.62f));
            DrawBorder(box, new Color(1f, 0.90f, 0.72f, 0.24f), 1f * s);
            DrawRect(new Rect(box.x, box.y, 4f * s, box.height), Amber);
            GUI.Label(new Rect(box.x + 6f * s, box.y, box.width - 6f * s, box.height), prompt, promptStyle);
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
    }

    /// <summary>
    /// 进入 SampleScene 时自动把 ExhibitInteractor 挂到 _VR_Player 的相机上，并创建 _ExhibitUI（ExhibitInfoPanel）。
    /// 不改场景文件（与 ExhibitManager.AutoBootstrap 同一惯例）。
    /// </summary>
    public static class ExhibitUIAutoSetup
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "SampleScene") return;

            GameObject player = GameObject.Find("_VR_Player");
            if (player == null) return;

            ExhibitInteractor interactor = player.GetComponent<ExhibitInteractor>();
            if (interactor == null)
            {
                interactor = player.AddComponent<ExhibitInteractor>();
            }

            Camera cam = player.GetComponentInChildren<Camera>(true);
            if (interactor.view == null)
            {
                interactor.view = cam != null ? cam : Camera.main;
            }

            ExhibitInfoPanel panel = Object.FindObjectOfType<ExhibitInfoPanel>();
            if (panel == null)
            {
                GameObject ui = new GameObject("_ExhibitUI");
                panel = ui.AddComponent<ExhibitInfoPanel>();
            }
            panel.interactor = interactor;
            interactor.panel = panel;

            Museum.Preview.PlayerInputRouter router = player.GetComponent<Museum.Preview.PlayerInputRouter>();
            panel.router = router;

            ExhibitInspectController inspect = player.GetComponent<ExhibitInspectController>();
            if (inspect == null)
            {
                inspect = player.AddComponent<ExhibitInspectController>();
            }
            if (inspect.interactor == null) inspect.interactor = interactor;
            if (inspect.panel == null) inspect.panel = panel;
            if (inspect.view == null) inspect.view = interactor.view;
            if (inspect.router == null) inspect.router = router;
            panel.inspect = inspect;
            interactor.inspect = inspect;

            // T12：实时拆解控制器（挂在 _VR_Player，信息面板「结构拆解」按钮入口）
            ExhibitDisassemblyController disassembly = player.GetComponent<ExhibitDisassemblyController>();
            if (disassembly == null) disassembly = player.AddComponent<ExhibitDisassemblyController>();
            if (disassembly.panel == null) disassembly.panel = panel;
            if (disassembly.interactor == null) disassembly.interactor = interactor;
            if (disassembly.view == null) disassembly.view = interactor.view;
            if (disassembly.router == null) disassembly.router = router;
            panel.disassembly = disassembly;

            // E-4：语音导览控制器（挂在 _ExhibitUI 上，与信息面板/放大观察/世界空间 UI 联动）
            ExhibitAudioGuide audioGuide = panel.GetComponent<ExhibitAudioGuide>();
            if (audioGuide == null) audioGuide = panel.gameObject.AddComponent<ExhibitAudioGuide>();
            audioGuide.panel = panel;
            audioGuide.inspect = inspect;
            audioGuide.router = router;
            panel.audioGuide = audioGuide;
            inspect.audioGuide = audioGuide;

            // 头显端世界空间界面：挂在 _ExhibitUI 上，需要时再把 Canvas 建到主相机下
            ExhibitWorldUI worldUI = panel.GetComponent<ExhibitWorldUI>();
            if (worldUI == null) worldUI = panel.gameObject.AddComponent<ExhibitWorldUI>();
            Museum.Preview.PanoramaHUD hud = player.GetComponent<Museum.Preview.PanoramaHUD>();
            Museum.Preview.DoorInteractor doorInteractor = player.GetComponent<Museum.Preview.DoorInteractor>();
            worldUI.view = interactor.view;
            worldUI.router = router;
            worldUI.panel = panel;
            worldUI.interactor = interactor;
            worldUI.inspect = inspect;
            worldUI.hud = hud;
            worldUI.doorInteractor = doorInteractor;
            panel.worldUI = worldUI;
            interactor.worldUI = worldUI;
            inspect.worldUI = worldUI;
            worldUI.audioGuide = audioGuide;
            interactor.disassembly = disassembly;
            disassembly.worldUI = worldUI;
            worldUI.disassembly = disassembly;

            // 头显端场景导览菜单（B/Y 或菜单键打开，替代桌面底部场景条与数字键 1-9）
            Museum.Preview.VrSceneMenu sceneMenu = player.GetComponent<Museum.Preview.VrSceneMenu>();
            if (sceneMenu == null) sceneMenu = player.AddComponent<Museum.Preview.VrSceneMenu>();
            sceneMenu.router = router;
            sceneMenu.controller = player.GetComponent<Museum.Preview.FirstPersonController>();
            sceneMenu.hud = hud;
            sceneMenu.panel = panel;
            sceneMenu.inspect = inspect;
            sceneMenu.disassembly = disassembly;
            sceneMenu.interactor = interactor;
            sceneMenu.doorInteractor = doorInteractor;
            sceneMenu.worldUI = worldUI;

            Nb9Log.V("[Exhibit] 自动挂载 ExhibitInteractor + ExhibitInfoPanel + ExhibitInspectController + ExhibitDisassemblyController + ExhibitWorldUI + VrSceneMenu（场景 " + scene.name + "）");
        }
    }
}