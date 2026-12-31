using System.Text;
using NB9.AI;
using NB9.Architecture;
using NB9.Atmosphere;
using NB9.Audio;
using NB9.Companion;
using NB9.Exhibits;
using NB9.Quiz;
using NB9.Settings;
using NB9.Stamps;
using UnityEngine;
using UnityEngine.UI;

namespace Museum.Preview
{
    /// <summary>
    /// 头显端「快捷功能面板」：把桌面端只能靠键盘快捷键打开的功能（AI 语音、纯音乐、声景、氛围、建筑特色、
    /// 观展搭子、问答闯关、数字印章、系统设置）搬到世界空间里，用左手 X 键即可打开，不需要键盘。
    ///
    /// 操作：左手 X 打开 / 关闭；左摇杆 上下选择；扳机 执行（选中「AI 语音助手」时按住扳机说话、松开识别）；
    /// 右摇杆 ←→ 切换选项（曲目 / 声景 / 氛围 / 特色 / 风格 / 答案 / 设置项）；B / Y 关闭。
    /// 面板打开期间由 VrSceneMenu.BlocksInteraction / BlocksPlayerMovement 冻结漫游、拾取与门禁，相当于模态菜单。
    ///
    /// 所有功能都直接调用现有桌面组件已经公开的 API（不复制逻辑、不改桌面 UI），因此电脑端原有快捷键与面板不受影响。
    /// </summary>
    [DefaultExecutionOrder(-33)]
    public class VrUtilityPanel : MonoBehaviour
    {
        public PlayerInputRouter router;
        public FirstPersonController controller;
        public ExhibitInfoPanel panel;
        public ExhibitInteractor interactor;
        public ExhibitInspectController inspect;
        public ExhibitDisassemblyController disassembly;
        public ExhibitSwapController swap;
        public ExhibitWorldUI worldUI;

        [Tooltip("世界空间画布缩放（1080 px * 0.0010 = 1.08 m）")]
        public float uiScale = 0.0010f;
        public Vector3 localOffset = new Vector3(0f, -0.03f, 1.25f);

        public static bool IsOpen { get; private set; }
        public int SelectedIndex { get; private set; }
        public string DetailText { get { return detailText != null ? detailText.text : string.Empty; } }
        public bool IsBuilt { get { return built; } }
        public bool IsVisible { get { return root != null && root.gameObject.activeSelf; } }

        public static readonly string[] ItemTitles =
        {
            "AI 语音助手", "背景音乐", "空间声景", "情绪氛围", "建筑特色",
            "观展搭子", "问答闯关", "数字印章", "系统设置"
        };

        const float PanelW = 1080f;
        const float PanelH = 720f;

        static readonly Color PanelBack = new Color(0.030f, 0.040f, 0.050f, 0.97f);
        static readonly Color RowBack = new Color(1f, 1f, 1f, 0.055f);
        static readonly Color Amber = new Color(0.92f, 0.62f, 0.22f, 0.96f);
        static readonly Color TextMain = new Color(0.96f, 0.97f, 0.98f, 0.97f);
        static readonly Color TextDim = new Color(0.82f, 0.85f, 0.88f, 0.82f);
        static readonly Color InkDark = new Color(0.10f, 0.08f, 0.05f, 0.96f);

        // 缓存目录数组（AtmosphereCatalog.ModeIds 每次访问都会新建数组，这里只取一次）
        static readonly string[] AtmoIds = AtmosphereCatalog.ModeIds;

        Camera view;
        Material overlayMat;
        Canvas canvas;
        RectTransform root;
        Image[] rowBacks;
        Text[] rowLabels;
        Text detailText;
        Text headerHint;
        bool built;

        int optionCursor;      // 问答题选项游标
        int settingIndex;      // 设置项游标
        bool moveHeld;
        float moveTimer;
        bool cycleArmed = true;
        bool primaryArmed = true;
        float detailTimer;
        bool aiHolding;
        bool aiHoldSpent;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsOpen = false;
        }

        void Awake()
        {
            ResolveRefs();
        }

        void Start()
        {
            ResolveRefs();
        }

        void OnDisable()
        {
            if (IsOpen) Close();
        }

        void OnDestroy()
        {
            if (overlayMat != null) Destroy(overlayMat);
        }

        void ResolveRefs()
        {
            if (router == null) router = GetComponent<PlayerInputRouter>();
            if (controller == null) controller = GetComponent<FirstPersonController>();
            if (panel == null) panel = FindObjectOfType<ExhibitInfoPanel>();
            if (interactor == null) interactor = GetComponent<ExhibitInteractor>();
            if (interactor == null) interactor = FindObjectOfType<ExhibitInteractor>();
            if (inspect == null) inspect = FindObjectOfType<ExhibitInspectController>();
            if (disassembly == null) disassembly = FindObjectOfType<ExhibitDisassemblyController>();
            if (swap == null) swap = FindObjectOfType<ExhibitSwapController>();
            if (worldUI == null) worldUI = FindObjectOfType<ExhibitWorldUI>();
        }

        bool IsXrMode { get { return router != null && router.mode == InputMode.XR; } }

        // ------------------------------------------------------------------ 输入
        void Update()
        {
            if (!Application.isPlaying) return;
            if (router == null) ResolveRefs();
            if (!IsXrMode)
            {
                if (IsOpen) Close();
                aiHolding = false;
                aiHoldSpent = false;
                return;
            }
            var input = router.Active;
            if (input == null)
            {
                if (IsOpen) Close();
                return;
            }

            // AI 助手世界面板打开期间：这里接管 A（确认待执行操作）/ B（取消或关闭），扳机按住说话、松开识别
            RuntimeAiManager mgr = RuntimeAiManager.Instance;
            if (mgr != null && mgr.IsPanelOpen)
            {
                if (IsOpen) Close();
                HandleAiVoiceHold(input, mgr);
                if (input.BackDown)
                {
                    if (mgr.HasPending)
                    {
                        mgr.ConfirmPending(false);
                        ExhibitWorldUI.Toast("已取消该操作");
                    }
                    else
                    {
                        mgr.ClosePanel();
                        ExhibitWorldUI.Toast("已关闭 AI 助手");
                    }
                    XrHaptics.Left(0.18f, 0.04f);
                    return;
                }
                if (mgr.HasPending && input.RightPrimaryDown)
                {
                    bool ok = mgr.ConfirmPending(true);
                    ExhibitWorldUI.Toast(ok ? "已确认执行" : "确认失败（可能已超时）");
                    XrHaptics.Both(0.3f, 0.06f);
                }
                return;
            }

            if (IsOpen)
            {
                UpdateOpen(input);
                return;
            }

            // 松开扳机后复位「按住说话」状态
            if (!input.InteractHeld) { aiHolding = false; aiHoldSpent = false; }

            if (!CanOpen())
            {
                moveHeld = false;
                moveTimer = 0f;
                cycleArmed = true;
                return;
            }
            if (input.LeftPrimaryDown)
            {
                Open();
                XrHaptics.Left(0.22f, 0.05f);
            }
        }

        bool CanOpen()
        {
            if (VrSceneMenu.IsOpen || VrRadialMenu.IsOpen) return false;
            if (panel != null && panel.IsShown) return false;
            if (inspect != null && inspect.IsInspecting) return false;
            if (disassembly != null && disassembly.IsEngaged) return false;
            if (ExhibitSwapController.IsOpen) return false;
            if (RuntimeAiManager.BlocksVrInteraction) return false;
            return true;
        }

        void UpdateOpen(IPlayerInput input)
        {
            // 再按一次左手 X 关闭面板（与面板底部提示文案一致）
            if (input.LeftPrimaryDown)
            {
                Close();
                XrHaptics.Left(0.18f, 0.04f);
                return;
            }
            if (input.BackDown)
            {
                Close();
                XrHaptics.Left(0.18f, 0.04f);
                return;
            }

            Navigate(input.Move.y);
            HandleCycle(input.Look.x);

            // 详情区（曲目进度 / 问答状态 / 印章进度等）每 0.3 秒刷新一次，避免每帧拼字符串产生 GC
            detailTimer -= Time.unscaledDeltaTime;
            if (detailTimer <= 0f)
            {
                detailTimer = 0.3f;
                RefreshDetail();
            }

            if (SelectedIndex == 0)
            {
                RuntimeAiManager mgr = RuntimeAiManager.Instance;
                if (mgr != null) HandleAiVoiceHold(input, mgr);
                return;
            }

            if (input.InteractDown && primaryArmed)
            {
                // 每次「按下」只执行一次，必须松开扳机后才能再次触发，避免按住/抖动时连点
                primaryArmed = false;
                ExecutePrimary();
            }
            else if (!input.InteractHeld && !input.InteractDown)
            {
                primaryArmed = true;
            }
        }

        void HandleAiVoiceHold(IPlayerInput input, RuntimeAiManager mgr)
        {
            if (input.InteractHeld)
            {
                if (!aiHolding && !aiHoldSpent)
                {
                    aiHoldSpent = true;
                    if (mgr.BeginPushToTalk())
                    {
                        aiHolding = true;
                        ExhibitWorldUI.Toast("正在聆听…松开扳机发送", 2f);
                        XrHaptics.Right(0.16f, 0.05f);
                    }
                }
                return;
            }
            if (aiHolding)
            {
                mgr.EndPushToTalk();
                aiHolding = false;
                XrHaptics.Right(0.2f, 0.04f);
            }
            aiHoldSpent = false;
        }

        void Navigate(float y)
        {
            const float pressThreshold = 0.55f;
            const float releaseThreshold = 0.30f;
            if (Mathf.Abs(y) < releaseThreshold)
            {
                moveHeld = false;
                moveTimer = 0f;
                return;
            }
            if (!moveHeld)
            {
                if (Mathf.Abs(y) >= pressThreshold)
                {
                    MoveSelectionBy(y > 0f ? -1 : 1);
                    moveHeld = true;
                    moveTimer = 0.38f;
                }
                return;
            }
            moveTimer -= Time.unscaledDeltaTime;
            if (moveTimer <= 0f)
            {
                MoveSelectionBy(y > 0f ? -1 : 1);
                moveTimer = 0.18f;
            }
        }

        void HandleCycle(float x)
        {
            if (cycleArmed && Mathf.Abs(x) >= 0.60f)
            {
                cycleArmed = false;
                Cycle(x > 0f ? 1 : -1);
            }
            else if (!cycleArmed && Mathf.Abs(x) <= 0.30f)
            {
                cycleArmed = true;
            }
        }

        // ------------------------------------------------------------------ 开关与选择
        public void Open()
        {
            if (IsOpen) return;
            ResolveRefs();
            EnsureBuilt();
            if (root == null) return;
            IsOpen = true;
            moveHeld = false;
            moveTimer = 0f;
            cycleArmed = true;
            primaryArmed = true;
            detailTimer = 0f;
            root.gameObject.SetActive(true);
            ApplySelection(true);
            RefreshDetail();
            Nb9Log.V("[XR] 打开快捷功能面板 selected=" + SelectedIndex + "（" + ItemTitles[SelectedIndex] + "）");
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (root != null) root.gameObject.SetActive(false);
            Nb9Log.V("[XR] 关闭快捷功能面板");
        }

        public void MoveSelectionBy(int delta)
        {
            int n = ItemTitles.Length;
            int next = ((SelectedIndex + delta) % n + n) % n;
            if (next == SelectedIndex) return;
            SelectedIndex = next;
            ApplySelection(true);
            RefreshDetail();
            XrHaptics.Left(0.12f, 0.025f);
        }

        public void SetSelection(int index)
        {
            index = Mathf.Clamp(index, 0, ItemTitles.Length - 1);
            if (index == SelectedIndex) return;
            SelectedIndex = index;
            ApplySelection(true);
            RefreshDetail();
        }

        void ApplySelection(bool forceDetail)
        {
            if (rowBacks == null) return;
            for (int i = 0; i < rowBacks.Length; i++)
            {
                bool sel = i == SelectedIndex;
                if (rowBacks[i] != null) rowBacks[i].color = sel ? Amber : RowBack;
                if (rowLabels[i] != null) rowLabels[i].color = sel ? InkDark : TextMain;
            }
            if (forceDetail) detailTimer = 0f;
        }

        void Cycle(int dir)
        {
            switch (SelectedIndex)
            {
                case 1: CycleMusic(dir); break;
                case 2: CycleSoundscape(dir); break;
                case 3: CycleAtmosphere(dir); break;
                case 4: CycleArchitecture(dir); break;
                case 5: CycleCompanion(dir); break;
                case 6: CycleQuiz(dir); break;
                case 8: CycleSetting(dir); break;
                default:
                    ExhibitWorldUI.Toast("当前项没有左右切换选项");
                    break;
            }
            RefreshDetail();
        }

        void ExecutePrimary()
        {
            bool ok = false;
            string msg = string.Empty;
            switch (SelectedIndex)
            {
                case 1:
                    {
                        var c = MuseumMusicController.EnsureExists();
                        ok = c != null && c.Toggle();
                        msg = ok ? (c.IsPlaying ? "背景音乐 · 播放" : "背景音乐 · 暂停") : "背景音乐不可用";
                        break;
                    }
                case 2:
                    {
                        var c = SoundscapeController.EnsureExists();
                        ok = c != null && c.Toggle();
                        if (c != null) msg = c.IsOpen ? "声景 · 开启（" + ProfileName(c.CurrentProfile) + "）" : "声景 · 关闭";
                        break;
                    }
                case 3:
                    CycleAtmosphere(1);
                    ok = true;
                    break;
                case 4:
                    {
                        var c = ArchitectureVisualController.EnsureExists();
                        if (c == null) { msg = "建筑特色不可用"; break; }
                        if (c.IsOpen) { c.Close(); msg = "建筑特色 · 已收起"; ok = true; }
                        else
                        {
                            ok = c.Open(ArchitectureCatalog.FeatureIds[0]);
                            msg = ok ? "建筑特色 · 已展开" : "建筑特色 · 打开失败";
                        }
                        break;
                    }
                case 5:
                    {
                        CompanionController c = CompanionController.EnsureExists();
                        if (c == null) { msg = "观展搭子不可用"; break; }
                        c.Open();
                        string s = c.NextSuggestion(true);
                        ok = !string.IsNullOrEmpty(s);
                        msg = ok ? Trim(s, 26) : "暂无观展建议";
                        break;
                    }
                case 6:
                    ExecuteQuizPrimary(out ok, out msg);
                    break;
                case 7:
                    {
                        StampServicePanel sp = StampServicePanel.Instance;
                        if (sp == null) { msg = "印章服务未就绪"; break; }
                        ExhibitInfo cur = CurrentExhibit();
                        if (cur != null)
                        {
                            sp.RequestCollect(cur.exhibitId);
                            ok = true;
                            msg = "正在为「" + cur.displayName + "」盖章…";
                        }
                        else
                        {
                            sp.RefreshStamps();
                            ok = true;
                            msg = "未注视展品：已刷新印章列表";
                        }
                        break;
                    }
                case 8:
                    {
                        string id = SettingsProfile.SettingsIds[Mathf.Clamp(settingIndex, 0, SettingsProfile.SettingsIds.Length - 1)];
                        bool on = GameSettingsController.IsFeatureEnabled(id);
                        GameSettingsController c = GameSettingsController.EnsureExists();
                        ok = c != null && c.SetEnabled(id, !on);
                        msg = (SettingName(id)) + (on ? " · 已关闭" : " · 已开启");
                        break;
                    }
            }
            if (!string.IsNullOrEmpty(msg)) ExhibitWorldUI.Toast(ok ? msg : (msg.Contains("不可用") || msg.Contains("失败") ? msg : "操作未生效：" + msg), ok ? 1.8f : 1.6f);
            if (ok) XrHaptics.Right(0.24f, 0.05f);
            RefreshDetail();
        }

        // ------------------------------------------------------------------ 各功能：音乐 / 声景 / 氛围 / 建筑 / 搭子 / 问答 / 设置
        void CycleMusic(int dir)
        {
            MuseumMusicController c = MuseumMusicController.EnsureExists();
            if (c == null) return;
            bool ok = dir > 0 ? c.Next() : c.Previous();
            if (ok) ExhibitWorldUI.Toast("曲目：" + c.CurrentTrack.title);
        }

        void CycleSoundscape(int dir)
        {
            SoundscapeController c = SoundscapeController.EnsureExists();
            if (c == null) return;
            string[] ids = SoundscapeCatalog.SoundscapeIds;
            if (ids == null || ids.Length == 0) return;
            int idx = System.Array.IndexOf(ids, c.CurrentSoundscapeId);
            int next = ((idx < 0 ? 0 : idx) + (idx < 0 ? 0 : dir)) % ids.Length;
            if (next < 0) next += ids.Length;
            if (c.PlaySoundscape(ids[next]))
            {
                SoundscapeProfile p;
                ExhibitWorldUI.Toast("声景：" + (SoundscapeCatalog.TryGet(ids[next], out p) && p != null ? p.displayName : ids[next]));
            }
            else ExhibitWorldUI.Toast("声景切换失败");
        }

        void CycleAtmosphere(int dir)
        {
            AtmosphereController c = AtmosphereController.EnsureExists();
            if (c == null) return;
            string[] ids = AtmoIds;
            if (ids == null || ids.Length == 0) return;
            int idx = System.Array.IndexOf(ids, c.CurrentMode);
            int next = idx < 0 ? 0 : ((idx + dir) % ids.Length + ids.Length) % ids.Length;
            if (c.SetMode(ids[next], true))
            {
                AtmosphereProfile p;
                ExhibitWorldUI.Toast("氛围：" + (AtmosphereCatalog.TryGet(ids[next], out p) && p != null ? p.displayName : ids[next]));
            }
            else ExhibitWorldUI.Toast("氛围切换失败");
        }

        void CycleArchitecture(int dir)
        {
            ArchitectureVisualController c = ArchitectureVisualController.EnsureExists();
            if (c == null) return;
            string[] ids = ArchitectureCatalog.FeatureIds;
            if (ids == null || ids.Length == 0) return;
            int idx = System.Array.IndexOf(ids, c.CurrentFeatureId);
            int next = idx < 0 ? (dir > 0 ? 0 : ids.Length - 1) : ((idx + dir) % ids.Length + ids.Length) % ids.Length;
            if (c.Open(ids[next]))
            {
                ArchitectureProfile p;
                ExhibitWorldUI.Toast("建筑特色：" + (ArchitectureCatalog.TryGet(ids[next], out p) && p != null ? p.displayName : ids[next]));
            }
            else ExhibitWorldUI.Toast("建筑特色打开失败");
        }

        void CycleCompanion(int dir)
        {
            CompanionController c = CompanionController.EnsureExists();
            if (c == null) return;
            c.Open();
            c.CycleMode();
            CompanionModeProfile p = c.CurrentProfile;
            ExhibitWorldUI.Toast("观展搭子：" + (p != null ? p.displayName : c.CurrentModeId));
        }

        void ExecuteQuizPrimary(out bool ok, out string msg)
        {
            ok = false;
            msg = string.Empty;
            QuizPanel qp = QuizPanel.Instance;
            if (qp == null) { msg = "问答闯关未就绪"; return; }
            QuizModel m = qp.Model;
            if (!qp.Started || m.IsFinished)
            {
                qp.Open();
                qp.StartQuiz();
                optionCursor = 0;
                ok = true;
                msg = "问答闯关 · 开始（第 1 题）";
                return;
            }
            if (m.IsAnswered)
            {
                bool moved = qp.NextQuestion();
                optionCursor = 0;
                ok = true;
                if (m.IsFinished) msg = "闯关完成：得分 " + m.Score + " / " + m.Total;
                else msg = moved ? "第 " + (m.Index + 1) + " 题" : "已是最后一题";
                return;
            }
            if (m.Answer(optionCursor))
            {
                ok = true;
                msg = m.IsCorrect ? "回答正确" : "回答错误";
            }
            else
            {
                msg = "无法作答：请用右摇杆选择选项";
            }
        }

        void CycleQuiz(int dir)
        {
            QuizPanel qp = QuizPanel.Instance;
            if (qp == null) return;
            QuizModel m = qp.Model;
            if (!qp.Started || m.IsFinished || m.IsAnswered || m.Current == null || m.Current.options == null) return;
            int n = m.Current.options.Length;
            if (n <= 0) return;
            optionCursor = ((optionCursor + dir) % n + n) % n;
        }

        void CycleSetting(int dir)
        {
            int n = SettingsProfile.SettingsIds.Length;
            if (n <= 0) return;
            settingIndex = ((settingIndex + dir) % n + n) % n;
        }

        ExhibitInfo CurrentExhibit()
        {
            if (panel != null && panel.IsShown && panel.CurrentInfo != null) return panel.CurrentInfo;
            return interactor != null ? interactor.Current : null;
        }

        static string SettingName(string id)
        {
            SettingsItem item;
            return SettingsProfile.TryGet(id, out item) && item != null ? item.displayName : id;
        }

        static string ProfileName(SoundscapeProfile p)
        {
            return p != null ? p.displayName : "未开启";
        }

        static string Trim(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            s = s.Replace("\n", " ").Trim();
            return s.Length > max ? s.Substring(0, max) + "…" : s;
        }

        // ------------------------------------------------------------------ 详情文本（低频刷新，避免每帧分配）
        void RefreshDetail()
        {
            if (detailText == null) return;
            string text = BuildDetail(SelectedIndex);
            if (detailText.text != text) detailText.text = text;
        }

        string BuildDetail(int index)
        {
            switch (index)
            {
                case 0:
                    {
                        RuntimeAiManager mgr = RuntimeAiManager.Instance;
                        if (mgr == null) return "AI 助手未初始化。";
                        string voice = mgr.Voice == null ? "不可用" : (mgr.Voice.IsRecording ? "正在录音…" : (mgr.Voice.IsTranscribing ? "正在识别…" : (mgr.IsProcessing ? "正在思考…" : "待命")));
                        StringBuilder sb = new StringBuilder(256);
                        sb.Append("按住【扳机】说话，松开自动识别并发送；AI 会自动打开世界面板显示回复。\n");
                        sb.Append("面板打开后：A 确认待执行操作 · B 取消或关闭。\n\n");
                        sb.Append("状态：").Append(voice);
                        if (mgr.HasPending) sb.Append("\n待确认：").Append(mgr.PendingDescription);
                        return sb.ToString();
                    }
                case 1:
                    {
                        MuseumMusicController c = MuseumMusicController.EnsureExists();
                        if (c == null) return "背景音乐不可用。";
                        MuseumMusicController.MusicTrack tr = c.CurrentTrack;
                        string state = c.IsPlaying ? "播放中" : (c.IsPaused ? "已暂停" : "未播放");
                        return "曲目 " + (c.CurrentIndex + 1) + "/" + MuseumMusicController.Tracks.Length + "：" + tr.title + "\n" +
                               tr.subtitle + " · " + tr.hallName + "\n" +
                               "状态：" + state + " · 音量 " + Mathf.RoundToInt(c.Volume * 100f) + "%\n\n" +
                               "扳机：播放 / 暂停\n右摇杆 ←→：上一首 / 下一首";
                    }
                case 2:
                    {
                        SoundscapeController c = SoundscapeController.EnsureExists();
                        if (c == null) return "声景不可用。";
                        SoundscapeProfile p = c.CurrentProfile;
                        string flags = string.Empty;
                        if (c.IsMuted) flags += " · 已静音";
                        if (c.IsLectureOnly) flags += " · 只听讲解";
                        if (c.Ducking && !c.IsMuted) flags += " · 自动避让中";
                        return "当前声景：" + (p != null ? p.displayName : "未开启") + "\n" +
                               (p != null ? p.summary + "\n" : "") +
                               "状态：" + (c.IsOpen ? "开启" : "关闭") + flags + " · 输出 " + Mathf.RoundToInt(c.LastOutputVolume * 100f) + "%\n\n" +
                               "扳机：开 / 关\n右摇杆 ←→：上一套 / 下一套";
                    }
                case 3:
                    {
                        AtmosphereController c = AtmosphereController.EnsureExists();
                        if (c == null) return "氛围控制器不可用。";
                        return "当前模式：" + c.CurrentModeName + "\n" + c.DescribeCurrent() + "\n\n" +
                               "扳机 / 右摇杆 →：下一个模式\n右摇杆 ←：上一个模式（共 " + AtmoIds.Length + " 种）";
                    }
                case 4:
                    {
                        ArchitectureVisualController c = ArchitectureVisualController.EnsureExists();
                        if (c == null) return "建筑特色不可用。";
                        ArchitectureProfile p = c.CurrentProfile;
                        string head = c.IsOpen
                            ? "展示中：" + (p != null ? p.displayName : c.CurrentFeatureId)
                            : "当前未展示";
                        string body = p != null ? p.summary : "包含瓦爿墙、光影、屋顶花园、博物馆形体 4 个建筑特色分层模型。";
                        return head + "\n" + body + "\n\n扳机：展开 / 收起\n右摇杆 ←→：切换特色（共 " + ArchitectureCatalog.FeatureIds.Length + " 个）";
                    }
                case 5:
                    {
                        CompanionController c = CompanionController.EnsureExists();
                        if (c == null) return "观展搭子不可用。";
                        CompanionModeProfile p = c.CurrentProfile;
                        string sug = string.IsNullOrEmpty(c.CurrentSuggestion) ? "（按扳机获取一条观展建议）" : c.CurrentSuggestion;
                        return "风格：" + (p != null ? p.displayName : c.CurrentModeId) + " · " + (c.IsActive ? "已打开" : "未打开") + "\n" +
                               "建议：" + sug + "\n\n扳机：换一条建议（并语音播报）\n右摇杆 ←→：切换搭子风格";
                    }
                case 6:
                    {
                        QuizPanel qp = QuizPanel.Instance;
                        if (qp == null) return "问答闯关未就绪。";
                        QuizModel m = qp.Model;
                        if (!qp.Started) return "离线文物问答闯关：共 " + m.Total + " 题，答完自动记录最佳成绩。\n\n扳机：开始闯关";
                        if (m.IsFinished)
                            return "闯关完成！\n得分：" + m.Score + " / " + m.Total + "\n最佳成绩：" + PlayerPrefs.GetInt(QuizPanel.BestScoreKey, 0) + "\n\n扳机：再来一轮";
                        QuizQuestion q = m.Current;
                        if (q == null) return "题库为空。";
                        StringBuilder sb = new StringBuilder(384);
                        sb.Append("第 ").Append(m.Index + 1).Append("/").Append(m.Total).Append(" 题：").Append(q.prompt).Append('\n');
                        int n = q.options != null ? q.options.Length : 0;
                        for (int i = 0; i < n; i++)
                        {
                            bool chosen = m.IsAnswered && i == q.correctIndex;
                            bool cursor = !m.IsAnswered && i == optionCursor;
                            sb.Append(chosen ? "✓ " : (cursor ? "▶ " : "   "));
                            sb.Append((char)('A' + i)).Append(". ").Append(q.options[i]).Append('\n');
                        }
                        if (m.IsAnswered)
                        {
                            sb.Append('\n').Append(m.IsCorrect ? "回答正确！" : "回答错误，正确答案 " + (char)('A' + q.correctIndex)).Append('\n');
                            sb.Append(q.explanation).Append("\n\n扳机：下一题");
                        }
                        else
                        {
                            sb.Append("\n右摇杆 ←→：选择选项（当前 ").Append((char)('A' + optionCursor)).Append("）\n扳机：提交答案");
                        }
                        return sb.ToString();
                    }
                case 7:
                    {
                        StampServicePanel sp = StampServicePanel.Instance;
                        if (sp == null) return "数字印章服务未就绪（等待后端或面板初始化）。";
                        string progress = sp.Stamps != null
                            ? sp.Stamps.collected_count + " / " + sp.Stamps.total + (sp.Stamps.completed ? " · 已集齐" : string.Empty) + (sp.LoadingStamps ? "（同步中…）" : string.Empty)
                            : (sp.LoadingStamps ? "同步中…" : "尚未加载");
                        ExhibitInfo cur = CurrentExhibit();
                        string msg = string.IsNullOrEmpty(sp.StampsMessage) ? string.Empty : "\n提示：" + sp.StampsMessage;
                        return "印章进度：" + progress + "\n" +
                               "要盖章的展品：" + (cur != null ? cur.displayName : "（请先注视一件展品）") + msg + "\n\n" +
                               "扳机：为当前展品盖章（未注视展品时刷新列表）";
                    }
                case 8:
                    {
                        int n = SettingsProfile.SettingsIds.Length;
                        int idx = Mathf.Clamp(settingIndex, 0, n - 1);
                        string id = SettingsProfile.SettingsIds[idx];
                        SettingsItem item;
                        SettingsProfile.TryGet(id, out item);
                        bool on = GameSettingsController.IsFeatureEnabled(id);
                        return "设置项 " + (idx + 1) + " / " + n + "：" + (item != null ? item.displayName : id) + "\n" +
                               "当前状态：" + (on ? "开启" : "关闭") + "\n" +
                               (item != null ? item.summary : string.Empty) + "\n\n" +
                               "扳机：开 / 关\n右摇杆 ←→：选择其他设置项";
                    }
            }
            return string.Empty;
        }

        // ------------------------------------------------------------------ 世界空间 UI
        void EnsureBuilt()
        {
            if (built) return;
            if (view == null)
            {
                if (worldUI != null) view = worldUI.view;
                if (view == null) view = Camera.main;
                if (view == null && controller != null) view = controller.GetComponentInChildren<Camera>(true);
            }
            if (view == null) return;
            built = true;

            Shader shader = Resources.Load<Shader>("Shaders/ExhibitOverlayUI");
            if (shader == null) shader = Shader.Find("NB9/OverlayUI");
            if (shader != null)
            {
                overlayMat = new Material(shader);
                overlayMat.hideFlags = HideFlags.HideAndDontSave;
            }

            GameObject go = new GameObject("_VrUtilityPanelUI", typeof(RectTransform));
            go.transform.SetParent(view.transform, false);
            root = go.GetComponent<RectTransform>();
            root.anchorMin = new Vector2(0.5f, 0.5f);
            root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(PanelW, PanelH);
            root.localPosition = localOffset;
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one * uiScale;
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = view;
            canvas.sortingOrder = 84;

            AddImage(root, "Back", 0f, 0f, PanelW, PanelH, PanelBack);
            AddImage(root, "TopLine", 0f, 0f, PanelW, 2f, new Color(1f, 1f, 1f, 0.12f));
            AddImage(root, "AccentBar", 0f, 0f, 8f, PanelH, Amber);

            Text title = AddText(root, "Title", 40f, 20f, 520f, 44f, 32, TextMain, TextAnchor.MiddleLeft, true, 10f);
            title.fontStyle = FontStyle.Bold;
            title.text = "快捷功能面板";
            headerHint = AddText(root, "HeaderHint", 560f, 24f, 480f, 36f, 20, TextDim, TextAnchor.MiddleRight, true, 20f);
            headerHint.text = "左手 X 打开 / 关闭 · 左摇杆 选择 · 扳机 执行 · 右摇杆 ←→ 切换 · B 返回";

            AddImage(root, "Divider", 36f, 74f, PanelW - 72f, 2f, new Color(1f, 1f, 1f, 0.12f));

            rowBacks = new Image[ItemTitles.Length];
            rowLabels = new Text[ItemTitles.Length];
            for (int i = 0; i < ItemTitles.Length; i++)
            {
                float y = 96f + i * 57f;
                rowBacks[i] = AddImage(root, "RowBack" + i, 36f, y, 360f, 50f, RowBack);
                rowLabels[i] = AddText(root, "RowLabel" + i, 58f, y, 320f, 50f, 24, TextMain, TextAnchor.MiddleLeft, false);
                rowLabels[i].text = (i + 1) + "   " + ItemTitles[i];
            }

            AddImage(root, "DetailBack", 414f, 96f, 630f, 532f, new Color(1f, 1f, 1f, 0.045f));
            AddImage(root, "DetailAccent", 414f, 96f, 5f, 532f, Amber);
            detailText = AddText(root, "Detail", 438f, 112f, 588f, 500f, 23, new Color(0.95f, 0.96f, 0.94f, 0.97f), TextAnchor.UpperLeft, false);
            detailText.lineSpacing = 1.12f;

            Text footer = AddText(root, "Footer", 40f, 650f, PanelW - 80f, 44f, 20, TextDim, TextAnchor.MiddleLeft, false);
            footer.text = "面板打开时漫游与拾取已暂停 · 按 B / Y 或再按左手 X 关闭";

            go.SetActive(false);
            Nb9Log.V("[XR] 快捷功能面板世界空间 UI 已创建");
        }

        RectTransform AddTopLeft(Transform parent, string name, float x, float y, float width, float height)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(width, height);
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one;
            return rt;
        }

        Image AddImage(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            RectTransform rt = AddTopLeft(parent, name, x, y, width, height);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            if (overlayMat != null) img.material = overlayMat;
            return img;
        }

        Text AddText(Transform parent, string name, float x, float y, float width, float height,
            int fontSize, Color color, TextAnchor alignment, bool bestFit, float minSize = 14f)
        {
            RectTransform rt = AddTopLeft(parent, name, x, y, width, height);
            Text text = rt.gameObject.AddComponent<Text>();
            text.font = ExhibitStyle.Typeface;
            if (overlayMat != null) text.material = overlayMat;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.lineSpacing = 1.08f;
            if (bestFit)
            {
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = Mathf.RoundToInt(minSize);
                text.resizeTextMaxSize = fontSize;
            }
            return text;
        }
    }
}
