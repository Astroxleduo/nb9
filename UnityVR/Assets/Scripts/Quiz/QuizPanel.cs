using Museum.Preview;
using NB9.Exhibits;
using NB9.Stamps;
using NB9.Atmosphere;
using NB9.Architecture;
using NB9.Companion;
using NB9.Audio;
using NB9.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.Quiz
{
    /// <summary>
    /// 桌面端离线「文物问答闯关」面板（OnGUI + 系统字体，不依赖 UI 包/字体资源/后端）：
    /// - K 打开/关闭，Esc 关闭；打开时若桌面鼠标被锁定则释放，便于点击选项；
    /// - 8 道基于 32 件主展品真实清单信息的确定性单选题，作答后显示对错、解析与得分；
    /// - 最后一题答完展示闯关小结并只在本机 PlayerPrefs 记录最佳成绩，不改数字印章/后端数据；
    /// - 头显端 OnGUI 不可见，预留 Open/Close/Toggle/StartQuiz/AnswerOption/NextQuestion 与 Model 供后续世界空间 UI 接入。
    /// </summary>
    [DefaultExecutionOrder(-34)]
    public class QuizPanel : MonoBehaviour
    {
        public KeyCode toggleKey = KeyCode.K;
        public const string BestScoreKey = "NB9.Quiz.BestScoreV1";

        public static bool IsOpen { get; private set; }
        public static QuizPanel Instance { get; private set; }
        public bool PanelOpen { get { return IsOpen; } }
        public bool Started { get; private set; }

        QuizModel model;
        public QuizModel Model
        {
            get
            {
                if (model == null) model = new QuizModel(QuizBank.BuildDefault());
                return model;
            }
        }

        FirstPersonController controller;
        PlayerInputRouter router;
        ExhibitInfoPanel infoPanel;

        Font font;
        Texture2D white;
        GUIStyle titleStyle, subStyle, smallStyle, bodyStyle, questionStyle, optionTextStyle, optionLetterStyle, feedbackGoodStyle, feedbackBadStyle, explanationStyle, resultScoreStyle, bigTitleStyle, btnStyle, optBtnStyle, footerStyle;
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
            if (FindObjectOfType<QuizPanel>() != null) return;
            GameObject go = new GameObject("_QuizUI");
            go.AddComponent<QuizPanel>();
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
            if (!GameSettingsController.IsFeatureEnabled("quiz")) { if (IsOpen) Close(); return; }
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

        // ---- 公开 API（桌面快捷键与后续 XR 世界空间 UI 共用） ----
        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            if (!GameSettingsController.IsFeatureEnabled("quiz")) return;
            ResolveRefs();
            if (infoPanel != null && infoPanel.IsShown) return; // 不覆盖展品信息卡
            if (StampServicePanel.IsOpen && StampServicePanel.Instance != null) StampServicePanel.Instance.Close();
            if (AtmospherePanel.IsOpen && AtmospherePanel.Instance != null) AtmospherePanel.Instance.Close();
            if (ArchitecturePanel.IsOpen && ArchitecturePanel.Instance != null) ArchitecturePanel.Instance.Close();
            if (CompanionPanel.IsOpen && CompanionPanel.Instance != null) CompanionPanel.Instance.Close();
            if (SettingsPanel.IsOpen && SettingsPanel.Instance != null) SettingsPanel.Instance.Close();
            if (SoundscapePanel.IsOpen && SoundscapePanel.Instance != null) SoundscapePanel.Instance.Close();
            IsOpen = true;
        }

        public void Close()
        {
            IsOpen = false;
        }

        public void StartQuiz()
        {
            Model.Restart();
            Started = true;
        }

        public bool AnswerOption(int optionIndex)
        {
            return Model.Answer(optionIndex);
        }

        /// <summary>进入下一题并返回是否移动成功；最后一题答完会置 Model.IsFinished 并记录本地最佳成绩。</summary>
        public bool NextQuestion()
        {
            bool moved = Model.Next();
            if (Model.IsFinished) SaveBestScore();
            return moved;
        }

        void SaveBestScore()
        {
            if (!Application.isPlaying) return;
            try
            {
                if (Model.Score > PlayerPrefs.GetInt(BestScoreKey, -1))
                {
                    PlayerPrefs.SetInt(BestScoreKey, Model.Score);
                    PlayerPrefs.Save();
                }
            }
            catch { }
        }

        // ---- OnGUI ----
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

            titleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(21f * s), wordWrap = false };
            titleStyle.normal.textColor = new Color(0.98f, 0.94f, 0.84f, 0.98f);
            subStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(12.5f * s), wordWrap = false };
            subStyle.normal.textColor = new Color(0.78f, 0.82f, 0.84f, 0.92f);
            smallStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(11.5f * s), wordWrap = false };
            smallStyle.normal.textColor = new Color(0.74f, 0.78f, 0.80f, 0.88f);
            footerStyle = new GUIStyle(smallStyle);
            bodyStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(14f * s), wordWrap = true };
            bodyStyle.normal.textColor = new Color(0.92f, 0.93f, 0.90f, 0.96f);
            questionStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(18f * s), wordWrap = true };
            questionStyle.normal.textColor = new Color(1f, 0.95f, 0.86f, 0.98f);
            optionTextStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(14.5f * s), wordWrap = false };
            optionTextStyle.normal.textColor = new Color(0.95f, 0.95f, 0.92f, 0.98f);
            optionLetterStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(13.5f * s) };
            optionLetterStyle.normal.textColor = new Color(1f, 0.88f, 0.58f, 1f);
            feedbackGoodStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(15f * s) };
            feedbackGoodStyle.normal.textColor = new Color(0.52f, 0.93f, 0.68f, 0.98f);
            feedbackBadStyle = new GUIStyle(feedbackGoodStyle);
            feedbackBadStyle.normal.textColor = new Color(1f, 0.64f, 0.55f, 0.98f);
            explanationStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(13f * s), wordWrap = true };
            explanationStyle.normal.textColor = new Color(0.82f, 0.86f, 0.86f, 0.95f);
            bigTitleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(30f * s), wordWrap = false };
            bigTitleStyle.normal.textColor = new Color(1f, 0.92f, 0.72f, 0.98f);
            resultScoreStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(44f * s), wordWrap = false };
            resultScoreStyle.normal.textColor = new Color(1f, 0.88f, 0.55f, 1f);

            btnStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = Mathf.RoundToInt(14f * s),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                padding = new RectOffset(Mathf.RoundToInt(10f * s), Mathf.RoundToInt(10f * s), Mathf.RoundToInt(6f * s), Mathf.RoundToInt(6f * s)),
            };
            btnStyle.normal.textColor = new Color(0.96f, 0.94f, 0.86f, 0.98f);
            btnStyle.hover.textColor = Color.white;
            optBtnStyle = new GUIStyle(GUI.skin.button);
            // 透明点击层：必须同时清掉 normal/hover/active/focused 与 onNormal/onHover/onActive/onFocused 的背景和文字，
            // 否则按钮的 ON 状态仍继承皮肤灰底并在 Label 之后绘制，会把选项文字整块盖住（2026-12-29 走查缺陷）。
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
            if (!GameSettingsController.IsFeatureEnabled("quiz")) return;
            if (router != null && router.mode == InputMode.XR) return; // 头显端后续走世界空间 UI
            if (!IsOpen) return;

            float s = Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.25f);
            EnsureStyles(s);
            if (white == null || font == null) return;

            float w = Mathf.Min(Screen.width - 36f, 780f * s);
            float h = Mathf.Min(Screen.height - 36f, 640f * s);
            Rect card = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            DrawRect(card, new Color(0.05f, 0.065f, 0.08f, 0.965f));
            DrawRect(new Rect(card.x, card.y, card.width, 3f * s), new Color(0.82f, 0.68f, 0.36f, 0.95f));
            DrawRect(new Rect(card.x, card.yMax - 1f * s, card.width, 1f * s), new Color(0.82f, 0.68f, 0.36f, 0.35f));

            float pad = 22f * s;
            float x = card.x + pad;
            float cw = card.width - pad * 2f;
            float y = card.y + 16f * s;

            float headerH = 38f * s;
            GUI.Label(new Rect(x, y, cw - 88f * s, headerH), "文物问答闯关", titleStyle);
            if (GUI.Button(new Rect(x + cw - 80f * s, y + 2f * s, 80f * s, 30f * s), "关闭 Esc", btnStyle)) Close();
            y += headerH;

            string status = Started
                ? (Model.IsFinished ? "闯关完成 · 仅本地记录最佳成绩" : "第 " + (Model.Index + 1) + " / " + Model.Total + " 题 · 当前得分 " + Model.Score)
                : "离线题库 · " + Model.Total + " 道单选题 · 无需联网";
            GUI.Label(new Rect(x, y, cw, 24f * s), status, subStyle);
            y += 30f * s;
            DrawRect(new Rect(x, y, cw, 1f * s), new Color(1f, 1f, 1f, 0.12f));
            y += 12f * s;

            Rect content = new Rect(x, y, cw, card.yMax - pad - 26f * s - y);
            if (!Started) DrawWelcome(content, s, card);
            else if (Model.IsFinished) DrawResult(content, s, card);
            else DrawQuestion(content, s);

            GUI.Label(new Rect(x, card.yMax - pad - 18f * s, cw, 20f * s), "K 开关 · Esc 关闭 · 题目与解析依据主展厅 31 件展品清单", footerStyle);
        }

        void DrawWelcome(Rect area, float s, Rect card)
        {
            float cy = area.y + 26f * s;
            GUI.Label(new Rect(area.x, cy, area.width, 52f * s), "准备好了吗？", bigTitleStyle);
            cy += 68f * s;
            string intro = "共 " + Model.Total + " 道单选题，覆盖青铜器、越窑青瓷、银器、民俗器物、河姆渡文化、竹刻与圆明园兽首。\n每题作答后立即显示对错与解析；答完最后一题生成本次闯关小结。";
            float ih = Mathf.Max(70f * s, bodyStyle.CalcHeight(new GUIContent(intro), area.width - 60f * s));
            GUI.Label(new Rect(area.x + 30f * s, cy, area.width - 60f * s, ih), intro, bodyStyle);
            cy += ih + 18f * s;
            int best = PlayerPrefs.GetInt(BestScoreKey, -1);
            if (best >= 0)
            {
                GUI.Label(new Rect(area.x, cy, area.width, 26f * s), "历史最佳：" + best + " / " + Model.Total, subStyle);
                cy += 30f * s;
            }
            float bw = 180f * s;
            float bh = 46f * s;
            if (GUI.Button(new Rect(area.x + (area.width - bw) * 0.5f, cy + 10f * s, bw, bh), "开始闯关", btnStyle)) StartQuiz();
        }

        void DrawQuestion(Rect area, float s)
        {
            QuizQuestion q = Model.Current;
            if (q == null) return;
            float y = area.y;
            float progress = Model.Total > 0 ? Mathf.Clamp01((float)(Model.Index + (Model.IsAnswered ? 1 : 0)) / Model.Total) : 0f;
            Rect barBg = new Rect(area.x, y, area.width, 5f * s);
            DrawRect(barBg, new Color(1f, 1f, 1f, 0.10f));
            DrawRect(new Rect(barBg.x, barBg.y, barBg.width * progress, barBg.height), new Color(0.86f, 0.70f, 0.36f, 0.95f));
            y += 16f * s;

            float qh = Mathf.Max(30f * s, questionStyle.CalcHeight(new GUIContent(q.prompt), area.width));
            GUI.Label(new Rect(area.x, y, area.width, qh), q.prompt, questionStyle);
            y += qh + 14f * s;

            string[] options = q.options ?? new string[0];
            float rowH = 42f * s;
            float gap = 8f * s;
            for (int i = 0; i < options.Length; i++)
            {
                Rect row = new Rect(area.x, y, area.width, rowH);
                bool hover = !Model.IsAnswered && row.Contains(Event.current.mousePosition);
                Color bg;
                if (Model.IsAnswered)
                {
                    if (i == q.correctIndex) bg = new Color(0.16f, 0.42f, 0.28f, 0.72f);
                    else if (i == Model.SelectedIndex) bg = new Color(0.48f, 0.18f, 0.16f, 0.72f);
                    else bg = new Color(1f, 1f, 1f, 0.035f);
                }
                else
                {
                    bg = new Color(1f, 1f, 1f, hover ? 0.13f : 0.065f);
                }
                DrawRect(row, bg);
                Rect letterRect = new Rect(row.x + 8f * s, row.y + (rowH - 26f * s) * 0.5f, 28f * s, 26f * s);
                DrawRect(letterRect, new Color(0.82f, 0.68f, 0.36f, 0.18f));
                GUI.Label(letterRect, ((char)('A' + i)).ToString(), optionLetterStyle);
                GUI.Label(new Rect(letterRect.xMax + 12f * s, row.y + 4f * s, row.width - 60f * s, rowH - 8f * s), options[i], optionTextStyle);
                if (!Model.IsAnswered)
                {
                    if (GUI.Button(row, GUIContent.none, GUIStyle.none)) Model.Answer(i);
                }
                y += rowH + gap;
            }
            y += 2f * s;

            if (!Model.IsAnswered)
            {
                GUI.Label(new Rect(area.x, y, area.width, 24f * s), "请选择一个答案", subStyle);
                return;
            }

            bool correct = Model.IsCorrect;
            string feedback = correct
                ? "答对了！"
                : ("答错了，正确答案是 " + (char)('A' + q.correctIndex) + ". " + options[q.correctIndex]);
            Rect fbRect = new Rect(area.x, y, area.width, 28f * s);
            DrawRect(fbRect, correct ? new Color(0.12f, 0.32f, 0.22f, 0.42f) : new Color(0.38f, 0.16f, 0.14f, 0.42f));
            GUI.Label(new Rect(fbRect.x + 10f * s, fbRect.y + 2f * s, fbRect.width - 20f * s, fbRect.height - 4f * s), feedback, correct ? feedbackGoodStyle : feedbackBadStyle);
            y += 34f * s;

            float eh = Mathf.Max(24f * s, explanationStyle.CalcHeight(new GUIContent(q.explanation), area.width - 20f * s));
            GUI.Label(new Rect(area.x + 10f * s, y, area.width - 20f * s, eh), q.explanation, explanationStyle);
            y += eh + 10f * s;

            bool last = Model.Index >= Model.Total - 1;
            float bw = 132f * s;
            float bh = 38f * s;
            if (GUI.Button(new Rect(area.xMax - bw, Mathf.Min(y, area.yMax - bh), bw, bh), last ? "查看结果" : "下一题", btnStyle))
            {
                bool moved = NextQuestion();
                if (!moved && !Model.IsFinished) { /* 无下一题 */ }
            }
        }

        void DrawResult(Rect area, float s, Rect card)
        {
            float cy = area.y + 18f * s;
            GUI.Label(new Rect(area.x, cy, area.width, 46f * s), "闯关完成", bigTitleStyle);
            cy += 58f * s;
            GUI.Label(new Rect(area.x, cy, area.width, 62f * s), Model.Score + " / " + Model.Total, resultScoreStyle);
            cy += 72f * s;

            string rating;
            if (Model.Total > 0 && Model.Score >= Model.Total) rating = "满分！文物小达人";
            else if (Model.Total > 0 && Model.Score * 4 >= Model.Total * 3) rating = "很棒！已经掌握大部分展品知识";
            else if (Model.Total > 0 && Model.Score * 2 >= Model.Total) rating = "不错，再逛一圈补补知识";
            else rating = "别灰心，回展厅看看展品再来挑战";
            GUI.Label(new Rect(area.x, cy, area.width, 28f * s), rating, questionStyle);
            cy += 38f * s;

            int wrong = Mathf.Max(0, Model.Total - Model.Score);
            string summary = "本次闯关共 " + Model.Total + " 题，答对 " + Model.Score + " 题，答错 " + wrong + " 题。\n历史最佳：" + PlayerPrefs.GetInt(BestScoreKey, Mathf.Max(0, Model.Score)) + " / " + Model.Total + "。\n成绩仅保存在本机，不修改数字印章、观展复盘或后端数据。";
            float sh = Mathf.Max(70f * s, bodyStyle.CalcHeight(new GUIContent(summary), area.width - 40f * s));
            GUI.Label(new Rect(area.x + 20f * s, cy, area.width - 40f * s, sh), summary, bodyStyle);
            cy += sh + 14f * s;

            float bw = 150f * s;
            float bh = 40f * s;
            float gap = 12f * s;
            float totalW = bw * 2f + gap;
            float bx = area.x + (area.width - totalW) * 0.5f;
            if (GUI.Button(new Rect(bx, cy, bw, bh), "重新开始", btnStyle)) StartQuiz();
            if (GUI.Button(new Rect(bx + bw + gap, cy, bw, bh), "关闭", btnStyle)) Close();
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
