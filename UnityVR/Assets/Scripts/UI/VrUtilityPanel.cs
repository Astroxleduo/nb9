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
    /// 观展搭子、问答闯关、数字印章、系统设置、键位设置、键位教程、自由换展、印章清单）搬到世界空间里，用左手 X 键即可打开，不需要键盘。
    ///
    /// 操作：左手 X 打开 / 关闭；左摇杆 上下选择；扳机 执行；右摇杆 ←→ 切换选项；
    /// 漫游中长按左手 Y（≥0.22s）可直接对 DeepSeek 语音助手说话，松开发送；选中「AI 语音助手」时也可按住扳机说话；
    /// 快捷面板打开期间由 VrSceneMenu.BlocksInteraction / BlocksPlayerMovement 冻结漫游、拾取与门禁。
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
            "观展搭子", "问答闯关", "数字印章", "系统设置", "键位设置", "键位教程",
            "自由换展", "印章清单", "自动巡馆"
        };
        const int KeyBindingIndex = 9;
        const int KeyTutorialIndex = 10;
        const int SwapIndex = 11;
        const int StampListIndex = 12;
        const int AutoTourIndex = 13;
        const int TutorialPageCount = 6;
        const int StampListPageSize = 7;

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
        Text footerText;
        bool built;

        int optionCursor;      // 问答题选项游标
        int settingIndex;      // 设置项游标
        int bindingCursor;     // 键位设置行游标：0..ActionCount-1 键位项，ActionCount = 恢复默认
        int tutorialPage;      // 键位教程页码：0..5
        int swapTab;           // 自由换展页签：0 整批预设 / 1 单件模型 / 2 自选多件批量
        int swapCursor;        // 自由换展当前行游标（预设行 / 目标行、恢复行、模型行）
        int stampListPage;     // 印章清单页码：0..pages-1
        bool moveHeld;
        float moveTimer;
        bool cycleArmed = true;
        bool verticalArmed = true;
        bool primaryArmed = true;
        float detailTimer;
        bool aiHolding;
        bool aiHoldSpent;
        bool aiQuickArmed = true;
        // R75：快捷面板打开瞬间缓存的注视目标。面板打开期间拾取被冻结，
        // 「数字印章」依赖该缓存才能为打开面板前注视的展品盖章（P0-2）。
        ExhibitInfo preOpenTarget;
        // R75：盖章请求的异步结果回显（成功 → Toast + 进度刷新；8 秒未成功 → 失败 Toast）
        string pendingStampId;
        string pendingStampName;
        float pendingStampAt;

        public int BindingCursor { get { return bindingCursor; } }
        public int TutorialPage { get { return tutorialPage; } }
        public int SwapTab { get { return swapTab; } }
        public int SwapCursor { get { return swapCursor; } }
        public int StampListPage { get { return stampListPage; } }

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

            // AI 助手世界面板打开期间：这里接管 A（确认待执行操作）/ B（取消或关闭），AI 面板内按住扳机说话、松开识别；
            // 漫游全局长按左手 Y 由 RuntimeAiManager.HandleXrYVoiceShortcut 监听，这里不重复处理。
            if (MuseumAutoTour.IsRunning)
            {
                if (IsOpen) Close();
                aiHolding = false;
                aiHoldSpent = false;
                return;
            }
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
                    return;
                }
                if (!mgr.HasPending)
                {
                    // R91：离线快捷提问（AI 面板内 左摇杆 ←→ 切换预设问题，A 发送；不依赖语音识别/后端 ASR）
                    if (input.RightPrimaryDown)
                    {
                        string q = mgr.Ui != null ? mgr.Ui.SelectedQuickPrompt : string.Empty;
                        if (!string.IsNullOrEmpty(q))
                        {
                            if (mgr.IsProcessing) ExhibitWorldUI.Toast("AI 正在处理上一条指令，请稍候", 1.6f);
                            else
                            {
                                mgr.SubmitText(q);
                                ExhibitWorldUI.Toast("已发送快捷提问：" + q, 1.8f);
                                XrHaptics.Right(0.22f, 0.04f);
                            }
                        }
                        return;
                    }
                    float mx = input.Move.x;
                    if (Mathf.Abs(mx) < 0.25f) aiQuickArmed = true;
                    else if (aiQuickArmed && Mathf.Abs(mx) >= 0.55f)
                    {
                        aiQuickArmed = false;
                        if (mgr.Ui != null) mgr.Ui.CycleQuickPrompt(mx > 0f ? 1 : -1);
                        XrHaptics.Left(0.15f, 0.03f);
                    }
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
            if (MuseumAutoTour.IsRunning) return false;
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
            HandleCycle(input);

            // 详情区（曲目进度 / 问答状态 / 印章进度等）每 0.3 秒刷新一次，避免每帧拼字符串产生 GC
            detailTimer -= Time.unscaledDeltaTime;
            if (detailTimer <= 0f)
            {
                detailTimer = 0.3f;
                RefreshDetail();
            }
            TickStampFeedback();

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
            // 若当前是长按左手 Y（RuntimeAiManager 接管）在录音，面板内扳机不抢录音状态。
            if (mgr.Voice != null && mgr.Voice.IsRecording && !aiHolding) return;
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

        void HandleCycle(IPlayerInput input)
        {
            float x = input.Look.x;
            if (SelectedIndex == KeyBindingIndex)
            {
                // 键位设置页：右摇杆 ↑↓ 选择键位行，←→ 切换该行方案
                HandleVertical(input.Look.y);
            }
            else if (SelectedIndex == KeyTutorialIndex)
            {
                // 键位教程页：右摇杆上下左右都可以翻页
                HandleVertical(input.Look.y);
            }
            else if (SelectedIndex == SwapIndex)
            {
                // 自由换展页：右摇杆 ↑↓ 选行，←→ 切换“整批预设 / 单件模型”页签
                HandleVertical(input.Look.y);
            }
            else
            {
                verticalArmed = true;
            }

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

        void HandleVertical(float y)
        {
            if (Mathf.Abs(y) <= 0.30f)
            {
                verticalArmed = true;
                return;
            }
            if (!verticalArmed || Mathf.Abs(y) < 0.60f) return;
            verticalArmed = false;
            int dir = y > 0f ? -1 : 1;
            if (SelectedIndex == KeyBindingIndex) MoveBindingCursor(dir);
            else if (SelectedIndex == KeyTutorialIndex) CycleTutorial(dir);
            else if (SelectedIndex == SwapIndex) MoveSwapCursor(dir);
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
            verticalArmed = true;
            primaryArmed = true;
            detailTimer = 0f;
            preOpenTarget = null;
            if (panel != null && panel.IsShown) preOpenTarget = panel.CurrentInfo;
            if (preOpenTarget == null && interactor != null) preOpenTarget = interactor.Current;
            bindingCursor = Mathf.Clamp(bindingCursor, 0, VrKeyBindingProfile.ActionCount);
            tutorialPage = Mathf.Clamp(tutorialPage, 0, TutorialPageCount - 1);
            if (SelectedIndex == SwapIndex) PrepareVrSwap();
            if (SelectedIndex == StampListIndex) EnsureStampListLoaded();
            root.gameObject.SetActive(true);
            UpdateHeaderTexts();
            ApplySelection(true);
            RefreshDetail();
            Nb9Log.V("[XR] 打开快捷功能面板 selected=" + SelectedIndex + "（" + ItemTitles[SelectedIndex] + "）");
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            // R100：问答闯关的答题状态保存在 QuizPanel.IsOpen；此前关闭快捷面板没有关闭它，
            // 会出现「面板关了但 quizPanel 仍为 true、按 B 误触发漫游返回上一处」。这里同步收尾。
            if (QuizPanel.IsOpen && QuizPanel.Instance != null) QuizPanel.Instance.Close();
            VrSceneMenu.SuppressInteractionThisFrame();
            if (root != null) root.gameObject.SetActive(false);
            Nb9Log.V("[XR] 关闭快捷功能面板");
        }

        public void MoveSelectionBy(int delta)
        {
            int n = ItemTitles.Length;
            int next = ((SelectedIndex + delta) % n + n) % n;
            if (next == SelectedIndex) return;
            SelectedIndex = next;
            OnSelectionChanged();
            ApplySelection(true);
            RefreshDetail();
            XrHaptics.Left(0.12f, 0.025f);
        }

        public void SetSelection(int index)
        {
            index = Mathf.Clamp(index, 0, ItemTitles.Length - 1);
            if (index == SelectedIndex) return;
            SelectedIndex = index;
            OnSelectionChanged();
            ApplySelection(true);
            RefreshDetail();
        }

        void OnSelectionChanged()
        {
            verticalArmed = true;
            if (SelectedIndex == KeyBindingIndex) bindingCursor = 0;
            if (SelectedIndex == KeyTutorialIndex) tutorialPage = 0;
            if (SelectedIndex == SwapIndex)
            {
                swapTab = 0;
                swapCursor = 0;
                PrepareVrSwap();
            }
            if (SelectedIndex == StampListIndex)
            {
                stampListPage = 0;
                EnsureStampListLoaded();
            }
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
                case KeyBindingIndex: CycleBinding(dir); break;
                case KeyTutorialIndex: CycleTutorial(dir); break;
                case SwapIndex: CycleSwapTab(dir); break;
                case StampListIndex: CycleStampListPage(dir); break;
                case AutoTourIndex:
                    ExhibitWorldUI.Toast(MuseumAutoTour.IsRunning ? "自动巡馆进行中 · 扳机暂停/继续" : "按扳机从入口门厅开始自动巡馆");
                    break;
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
                            if (pendingStampId == cur.exhibitId)
                            {
                                ok = true;
                                msg = "正在为「" + cur.displayName + "」盖章…";
                            }
                            else if (IsStampCollected(sp, cur.exhibitId))
                            {
                                sp.RefreshStamps();
                                ok = true;
                                msg = "「" + cur.displayName + "」已收集过 · 进度 " + (sp.Stamps != null ? sp.Stamps.collected_count + " / " + sp.Stamps.total : "");
                            }
                            else
                            {
                                sp.RequestCollect(cur.exhibitId);
                                pendingStampId = cur.exhibitId;
                                pendingStampName = cur.displayName;
                                pendingStampAt = Time.unscaledTime;
                                ok = true;
                                msg = "正在为「" + cur.displayName + "」盖章…";
                            }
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
                case KeyBindingIndex:
                    {
                        string note;
                        if (bindingCursor >= VrKeyBindingProfile.ActionCount)
                        {
                            VrKeyBindingProfile.ResetAllDefaults();
                            ok = true;
                            msg = "键位已恢复默认";
                        }
                        else
                        {
                            VrKeyBindingProfile.ResetActionDefault(bindingCursor, out note);
                            ok = true;
                            msg = "已恢复默认：" + VrKeyBindingProfile.ActionNames[bindingCursor] + " → " + VrKeyBindingProfile.GetCurrentLabel(bindingCursor);
                            if (!string.IsNullOrEmpty(note)) msg += "（" + note + "）";
                        }
                        break;
                    }
                case KeyTutorialIndex:
                    {
                        tutorialPage = (tutorialPage + 1) % TutorialPageCount;
                        ok = true;
                        msg = "键位教程 " + (tutorialPage + 1) + "/" + TutorialPageCount;
                        break;
                    }
                case SwapIndex:
                    ExecuteSwapPrimary(out ok, out msg);
                    break;
                case StampListIndex:
                    {
                        StampServicePanel sp = StampServicePanel.Instance;
                        if (sp == null) { msg = "印章服务未就绪"; break; }
                        sp.RefreshStamps();
                        ok = true;
                        msg = sp.LoadingStamps ? "正在刷新印章清单…" : "印章清单已刷新";
                        break;
                    }
                case AutoTourIndex:
                    {
                        if (MuseumAutoTour.IsRunning)
                        {
                            MuseumAutoTour.Instance.TogglePause();
                            ok = true;
                            msg = MuseumAutoTour.Instance.Paused ? "自动巡馆已暂停" : "自动巡馆继续";
                            break;
                        }
                        Close();
                        ok = MuseumAutoTour.StartTour(0);
                        msg = string.Empty; // 巡馆自身会 Toast 站点信息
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

        // ------------------------------------------------------------------ R65：自由换展 / 印章完整清单
        ExhibitSwapController VrSwap()
        {
            if (swap == null) swap = ExhibitSwapController.Instance != null ? ExhibitSwapController.Instance : ExhibitSwapController.EnsureExists();
            return swap;
        }

        void PrepareVrSwap()
        {
            ExhibitSwapController s = VrSwap();
            if (s != null) s.PrepareForVrPanel();
        }

        void EnsureStampListLoaded()
        {
            StampServicePanel sp = StampServicePanel.Instance;
            if (sp != null && sp.Stamps == null && !sp.LoadingStamps) sp.RefreshStamps();
        }

        int SwapRowCount()
        {
            ExhibitSwapController s = VrSwap();
            if (s == null) return 0;
            return swapTab == 0 ? s.VrPresetCount : (2 + s.VrCatalogCount);
        }

        void MoveSwapCursor(int delta)
        {
            int total = SwapRowCount();
            if (total <= 0) return;
            swapCursor = ((swapCursor + delta) % total + total) % total;
            RefreshDetail();
            XrHaptics.Right(0.08f, 0.02f);
        }

        void CycleSwapTab(int dir)
        {
            swapTab = ((swapTab + 1) % 3 + 3) % 3;
            swapCursor = 0;
            // 单件/自选页需要刷新当前可换展台（例如刚从入口走到展品已加载的展厅后打开面板）。
            if (swapTab != 0) PrepareVrSwap();
            ExhibitWorldUI.Toast(swapTab == 0 ? "自由换展：整批预设" : (swapTab == 1 ? "自由换展：单件模型" : "自由换展：自选多件批量"));
            XrHaptics.Right(0.08f, 0.02f);
            RefreshDetail();
        }

        void ExecuteSwapPrimary(out bool ok, out string msg)
        {
            ok = false;
            msg = string.Empty;
            ExhibitSwapController s = VrSwap();
            if (s == null) { msg = "自由换展未就绪"; return; }
            if (s.VrBusy) { msg = s.VrStatusText; return; }
            if (swapTab == 0)
            {
                int n = s.VrPresetCount;
                if (n <= 0)
                {
                    s.PrepareForVrPanel();
                    msg = s.VrStatusText;
                    return;
                }
                swapCursor = Mathf.Clamp(swapCursor, 0, n - 1);
                string id = s.GetPresetIdAt(swapCursor);
                string title = s.GetPresetTitleAt(swapCursor);
                if (string.IsNullOrEmpty(id)) { msg = "未找到换展预设"; return; }
                ok = s.ApplyPresetById(id);
                msg = ok ? "开始整批换展：" + title : s.VrStatusText;
                return;
            }
            int total = 2 + s.VrCatalogCount;
            if (swapCursor < 0 || swapCursor >= total) swapCursor = 0;
            if (swapTab == 2)
            {
                if (swapCursor == 0)
                {
                    ok = s.VrApplyBatchSelection();
                    msg = ok ? ("开始自选批量换展：" + s.VrBatchPickCount + " 件") : s.VrStatusText;
                }
                else if (swapCursor == 1)
                {
                    s.VrClearBatchPicks();
                    ok = true;
                    msg = "已清空自选批量";
                }
                else
                {
                    int idx = swapCursor - 2;
                    string name = s.GetCatalogNameAt(idx);
                    bool changed = s.VrToggleCatalogPickAt(idx);
                    ok = changed;
                    msg = changed ? ((s.VrIsCatalogPickedAt(idx) ? "已勾选：" : "已取消：") + name + "（共 " + s.VrBatchPickCount + " 件）") : s.VrStatusText;
                }
                return;
            }
            if (swapCursor == 0)
            {
                s.VrCycleTarget(1);
                ok = s.VrTargetCount > 0;
                msg = ok ? "目标展台：" + s.VrTargetLabel : "当前没有可用展台";
            }
            else if (swapCursor == 1)
            {
                ok = s.VrRestoreTarget();
                msg = ok ? "已恢复目标展台原展品" : s.VrStatusText;
            }
            else
            {
                int idx = swapCursor - 2;
                string name = s.GetCatalogNameAt(idx);
                ok = s.VrApplyCatalogAt(idx);
                msg = ok ? "开始换上：" + name : s.VrStatusText;
            }
        }

        int StampListTotalPages()
        {
            StampServicePanel sp = StampServicePanel.Instance;
            if (sp == null || sp.Stamps == null || sp.Stamps.items == null || sp.Stamps.items.Length == 0) return 1;
            return Mathf.Max(1, (sp.Stamps.items.Length + StampListPageSize - 1) / StampListPageSize);
        }

        void CycleStampListPage(int dir)
        {
            int pages = StampListTotalPages();
            if (pages <= 1)
            {
                ExhibitWorldUI.Toast("印章清单只有一页");
                return;
            }
            stampListPage = ((stampListPage + dir) % pages + pages) % pages;
            ExhibitWorldUI.Toast("印章清单 第 " + (stampListPage + 1) + "/" + pages + " 页");
            XrHaptics.Right(0.08f, 0.02f);
        }

        // ------------------------------------------------------------------ 键位设置 / 键位教程
        void MoveBindingCursor(int delta)
        {
            int n = VrKeyBindingProfile.ActionCount + 1; // ActionCount 个键位项 + 1 个「恢复默认键位」
            bindingCursor = ((bindingCursor + delta) % n + n) % n;
            RefreshDetail();
            XrHaptics.Right(0.08f, 0.02f);
        }

        void CycleBinding(int dir)
        {
            if (bindingCursor >= VrKeyBindingProfile.ActionCount)
            {
                ExhibitWorldUI.Toast("按扳机恢复全部默认键位");
                return;
            }
            string note;
            bool changed = VrKeyBindingProfile.CycleOption(bindingCursor, dir, out note);
            if (changed)
            {
                string msg = VrKeyBindingProfile.ActionNames[bindingCursor] + " → " + VrKeyBindingProfile.GetCurrentLabel(bindingCursor);
                if (!string.IsNullOrEmpty(note)) msg += "；" + note;
                ExhibitWorldUI.Toast(msg, 2.0f);
                XrHaptics.Right(0.10f, 0.02f);
            }
            else if (bindingCursor == VrKeyBindingProfile.ActionRecenterMode && VrKeyBindingProfile.UtilityUsesLeftY)
            {
                ExhibitWorldUI.Toast("左手 Y 已给快捷面板，回正只能选右手 B 双击");
            }
            else
            {
                ExhibitWorldUI.Toast("已到边界 · " + VrKeyBindingProfile.GetCurrentLabel(bindingCursor));
            }
            UpdateHeaderTexts();
            RefreshDetail();
        }

        void UpdateHeaderTexts()
        {
            string panelKey = VrKeyBindingProfile.UtilityUsesLeftY ? "左手 Y" : "左手 X";
            if (headerHint != null)
                headerHint.text = panelKey + " 开/关 · 左摇杆 选择 · 扳机 执行 · B 返回";
            if (footerText != null)
                footerText.text = "面板打开时漫游与拾取已暂停 · B 关闭 · 10/11 键位 · 12 自由换展 · 13 印章清单 · 14 自动巡馆";
        }

        void CycleTutorial(int dir)
        {
            tutorialPage = ((tutorialPage + dir) % TutorialPageCount + TutorialPageCount) % TutorialPageCount;
            RefreshDetail();
            XrHaptics.Right(0.08f, 0.02f);
        }

        /// <summary>自动化测试：设置键位设置页当前行（0..3 键位，4 恢复默认）并刷新。</summary>
        public void SetBindingCursor(int index)
        {
            bindingCursor = Mathf.Clamp(index, 0, VrKeyBindingProfile.ActionCount);
            RefreshDetail();
        }

        /// <summary>自动化测试：设置键位教程页码并刷新。</summary>
        public void SetTutorialPage(int page)
        {
            tutorialPage = ((page % TutorialPageCount) + TutorialPageCount) % TutorialPageCount;
            RefreshDetail();
        }

        /// <summary>自动化测试：执行一次左右切换（等价右摇杆 ←→）。</summary>
        public void CycleForTest(int dir)
        {
            Cycle(dir);
            RefreshDetail();
        }

        ExhibitInfo CurrentExhibit()
        {
            if (panel != null && panel.IsShown && panel.CurrentInfo != null) return panel.CurrentInfo;
            if (preOpenTarget != null) return preOpenTarget;
            return interactor != null ? interactor.Current : null;
        }

        static bool IsStampCollected(StampServicePanel sp, string exhibitId)
        {
            if (sp == null || sp.Stamps == null || sp.Stamps.items == null || string.IsNullOrEmpty(exhibitId)) return false;
            StampItemDto[] items = sp.Stamps.items;
            for (int i = 0; i < items.Length; i++)
                if (items[i] != null && items[i].exhibit_id == exhibitId) return items[i].collected;
            return false;
        }

        /// <summary>R75：盖章是异步请求，面板打开期间轮询本地印章列表，把成功/失败结果用 Toast 明确回显。</summary>
        void TickStampFeedback()
        {
            if (string.IsNullOrEmpty(pendingStampId)) return;
            StampServicePanel sp = StampServicePanel.Instance;
            if (sp == null) { pendingStampId = null; return; }
            if (IsStampCollected(sp, pendingStampId))
            {
                ExhibitWorldUI.Toast("已收集「" + pendingStampName + "」的数字印章 · 进度 "
                    + (sp.Stamps != null ? sp.Stamps.collected_count + " / " + sp.Stamps.total : ""), 2.2f);
                XrHaptics.Right(0.2f, 0.04f);
                pendingStampId = null;
                RefreshDetail();
            }
            else if (Time.unscaledTime - pendingStampAt >= 8f)
            {
                ExhibitWorldUI.Toast("盖章失败：请检查后端连接后重试", 2.0f);
                pendingStampId = null;
            }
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
            bool dense = SelectedIndex >= KeyBindingIndex;
            int fs = dense ? 20 : 23;
            if (detailText.fontSize != fs) detailText.fontSize = fs;
            detailText.lineSpacing = dense ? 1.05f : 1.12f;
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
                        sb.Append("长按【左手 Y】说话，松开自动识别并发送；AI 会自动打开世界面板显示回复。\n");
                        sb.Append("面板内：扳机按住说话 · 左摇杆←→切换快捷提问 · A 发送/确认 · L3/R3 翻页 · B 关闭。\n\n");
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
                        string target;
                        if (cur == null) target = "（请先注视一件展品）";
                        else if (pendingStampId == cur.exhibitId) target = cur.displayName + "（正在盖章…）";
                        else if (IsStampCollected(sp, cur.exhibitId)) target = cur.displayName + "（已盖章）";
                        else target = cur.displayName + "（未盖章）";
                        string msg = string.IsNullOrEmpty(sp.StampsMessage) ? string.Empty : "\n提示：" + sp.StampsMessage;
                        string action = cur == null
                            ? "扳机：刷新印章列表"
                            : (IsStampCollected(sp, cur.exhibitId) ? "扳机：同步印章状态" : "扳机：为这件展品盖章");
                        return "印章进度：" + progress + "\n" +
                               "要盖章的展品：" + target + msg + "\n\n" +
                               action + "\n完整清单：见第 13 项「印章清单」";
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
                case KeyBindingIndex:
                    return BuildKeyBindingsDetail();
                case KeyTutorialIndex:
                    return BuildTutorialDetail();
                case SwapIndex:
                    return BuildSwapDetail();
                case StampListIndex:
                    return BuildStampListDetail();
                case AutoTourIndex:
                    {
                        MuseumAutoTour tour = MuseumAutoTour.Instance;
                        int total = tour != null && tour.Total > 0 ? tour.Total : 0;
                        if (tour == null) { tour = MuseumAutoTour.EnsureInstance(); total = tour != null ? tour.Total : 0; }
                        if (tour != null && tour.Running)
                        {
                            return "自动巡馆进行中 · 第 " + (tour.CurrentIndex + 1) + "/" + tour.Total + " 站" + (tour.Paused ? "（已暂停）" : " · 约 " + Mathf.CeilToInt(tour.RemainingSeconds) + " 秒后前往下一站") + "\n" +
                                   "当前站点：" + (tour.CurrentIndex >= 0 && tour.CurrentIndex < total ? tour.CurrentIndex + 1 : 0) + " / " + total + "\n\n" +
                                   "B 退出自动巡馆 · R3 下一站 · L3 暂停/继续";
                        }
                        return "自动巡馆：自动传送依次巡游全部导览点（15 个静态点 + 6 个动态厅，共 21 站），每站停留约 8 秒。\n" +
                               "巡馆期间自动暂停漫游移动与展品交互，不会误触展品。\n\n" +
                               "扳机：从入口门厅开始自动巡馆\n巡馆中：B 退出 · R3 下一站 · L3 暂停/继续";
                    }
            }
            return string.Empty;
        }

        string BuildSwapDetail()
        {
            ExhibitSwapController s = VrSwap();
            if (s == null) return "自由换展未初始化。";
            StringBuilder sb = new StringBuilder(1024);
            string tabName = swapTab == 0 ? "整批预设" : (swapTab == 1 ? "单件模型" : "自选多件批量");
            sb.Append("自由换展 · ").Append(tabName).Append("（右摇杆 ←→ 切换页签 ").Append(swapTab + 1).Append("/3）\n");
            if (swapTab == 0)
            {
                sb.Append("当前预设：").Append(s.VrCurrentPresetTitle).Append(" · 预设 ").Append(s.VrPresetCount).Append(" 个\n");
                sb.Append("状态：").Append(s.VrStatusText).Append("\n\n");
                int total = s.VrPresetCount;
                if (total <= 0) return sb.Append("正在读取换展预设；扳机可重新加载。").ToString();
                swapCursor = Mathf.Clamp(swapCursor, 0, total - 1);
                int window = 9;
                int start = Mathf.Clamp(swapCursor - window / 2, 0, Mathf.Max(0, total - window));
                int end = Mathf.Min(total, start + window);
                for (int i = start; i < end; i++)
                {
                    sb.Append(i == swapCursor ? "▶ " : "  ");
                    sb.Append(s.IsPresetCurrentAt(i) ? "● " : "○ ");
                    sb.Append(s.GetPresetTitleAt(i));
                    string meta = s.GetPresetMetaAt(i);
                    if (!string.IsNullOrEmpty(meta)) sb.Append(" · ").Append(meta);
                    sb.Append('\n');
                }
                sb.Append("\n第 ").Append(swapCursor + 1).Append("/").Append(total).Append(" 项 · ↑↓ 选择 · 扳机整批换展 · ←→ 切页签");
                return sb.ToString();
            }
            int totalRows = 2 + s.VrCatalogCount;
            swapCursor = Mathf.Clamp(swapCursor, 0, Mathf.Max(0, totalRows - 1));
            int win = 8;
            int st = Mathf.Clamp(swapCursor - win / 2, 0, Mathf.Max(0, totalRows - win));
            int en = Mathf.Min(totalRows, st + win);
            if (swapTab == 2)
            {
                sb.Append("当前厅展台 ").Append(s.VrBatchTargetCount).Append(" 个 · 已选 ").Append(s.VrBatchPickCount).Append(" 件（按勾选顺序替换当前厅展台，最多 ").Append(ExhibitSwapController.MaxBatchPick).Append(" 件）\n");
                sb.Append("状态：").Append(s.VrStatusText).Append("\n\n");
                for (int row = st; row < en; row++)
                {
                    sb.Append(row == swapCursor ? "▶ " : "  ");
                    if (row == 0)
                    {
                        sb.Append("批量换上已选 ").Append(s.VrBatchPickCount).Append(" 件");
                    }
                    else if (row == 1)
                    {
                        sb.Append("清空已选（当前 ").Append(s.VrBatchPickCount).Append(" 件）");
                    }
                    else
                    {
                        int ci = row - 2;
                        sb.Append(s.VrIsCatalogPickedAt(ci) ? "[✓] " : "[ ] ");
                        sb.Append(Trim(s.GetCatalogNameAt(ci), 14));
                        string meta = s.GetCatalogMetaAt(ci);
                        if (!string.IsNullOrEmpty(meta)) sb.Append(" · ").Append(Trim(meta, 12));
                    }
                    sb.Append('\n');
                }
                sb.Append("\n第 ").Append(swapCursor + 1).Append("/").Append(totalRows).Append(" 项 · ↑↓ 选择 · 扳机勾选 / 顶部应用 · ←→ 切页签");
                return sb.ToString();
            }
            sb.Append("目标展台：").Append(Trim(s.VrTargetLabel, 14)).Append(" · 模型 ").Append(s.VrCatalogCount).Append(" 件\n");
            sb.Append("状态：").Append(s.VrStatusText).Append("\n\n");
            for (int row = st; row < en; row++)
            {
                sb.Append(row == swapCursor ? "▶ " : "  ");
                if (row == 0)
                {
                    sb.Append("切换目标展台（当前：").Append(Trim(s.VrTargetLabel, 12)).Append("）");
                }
                else if (row == 1)
                {
                    sb.Append("恢复目标展台原展品（").Append(s.VrTargetHasOverride ? "可恢复" : "当前为原展品").Append("）");
                }
                else
                {
                    int ci = row - 2;
                    sb.Append(s.IsCatalogCurrentAt(ci) ? "● " : "○ ");
                    sb.Append(Trim(s.GetCatalogNameAt(ci), 14));
                    string meta = s.GetCatalogMetaAt(ci);
                    if (!string.IsNullOrEmpty(meta)) sb.Append(" · ").Append(Trim(meta, 12));
                }
                sb.Append('\n');
            }
            sb.Append("\n第 ").Append(swapCursor + 1).Append("/").Append(totalRows).Append(" 项 · ↑↓ 选择 · 扳机执行 · ←→ 切页签");
            return sb.ToString();
        }

        string BuildStampListDetail()
        {
            StampServicePanel sp = StampServicePanel.Instance;
            if (sp == null) return "数字印章服务未就绪（等待后端或面板初始化）。";
            StringBuilder sb = new StringBuilder(900);
            if (sp.Stamps == null)
            {
                sb.Append("印章完整清单\n");
                sb.Append(sp.LoadingStamps ? "正在同步印章目录…" : "尚未加载印章目录");
                if (!string.IsNullOrEmpty(sp.StampsMessage)) sb.Append("\n提示：").Append(Trim(sp.StampsMessage, 40));
                sb.Append("\n\n扳机：刷新印章清单");
                return sb.ToString();
            }
            StampListResponse data = sp.Stamps;
            StampItemDto[] items = data.items ?? new StampItemDto[0];
            int pages = StampListTotalPages();
            stampListPage = Mathf.Clamp(stampListPage, 0, pages - 1);
            sb.Append("印章完整清单 · 已收集 ").Append(data.collected_count).Append("/").Append(data.total);
            if (data.completed) sb.Append(" · 已集齐");
            if (sp.LoadingStamps) sb.Append(" · 同步中…");
            sb.Append("\n第 ").Append(stampListPage + 1).Append("/").Append(pages).Append(" 页 · 共 ").Append(items.Length)
              .Append(" 枚 · ✓已收集 ○未收集\n\n");
            if (items.Length == 0)
            {
                sb.Append("暂无印章条目。");
            }
            else
            {
                int start = stampListPage * StampListPageSize;
                int end = Mathf.Min(items.Length, start + StampListPageSize);
                for (int i = start; i < end; i++)
                {
                    StampItemDto it = items[i];
                    if (it == null) continue;
                    sb.Append(it.collected ? "✓ " : "○ ");
                    sb.Append(Trim(string.IsNullOrEmpty(it.name) ? it.exhibit_id : it.name, 16));
                    string meta = !string.IsNullOrEmpty(it.category) ? it.category : it.era;
                    if (!string.IsNullOrEmpty(meta)) sb.Append(" · ").Append(Trim(meta, 10));
                    sb.Append('\n');
                }
            }
            if (!string.IsNullOrEmpty(sp.StampsMessage)) sb.Append("\n提示：").Append(Trim(sp.StampsMessage, 36));
            sb.Append("\n右摇杆 ←→ 翻页 · 扳机刷新清单 · B 关闭");
            return sb.ToString();
        }

        string BuildKeyBindingsDetail()
        {
            StringBuilder sb = new StringBuilder(720);
            sb.Append("键位设置 · R62 方案 · 自动保存并立即生效\n");
            sb.Append("右摇杆 ↑↓ 选择键位 · ←→ 切换方案 · 扳机恢复当前行默认\n\n");
            for (int i = 0; i < VrKeyBindingProfile.ActionCount; i++)
            {
                sb.Append(i == bindingCursor ? "▶ " : "   ");
                sb.Append(VrKeyBindingProfile.ActionNames[i]).Append("：").Append(VrKeyBindingProfile.GetCurrentLabel(i)).Append('\n');
            }
            sb.Append(bindingCursor == VrKeyBindingProfile.ActionCount ? "▶ " : "   ");
            sb.Append("恢复默认键位（扳机执行）\n\n");

            if (bindingCursor < VrKeyBindingProfile.ActionCount)
            {
                sb.Append("「").Append(VrKeyBindingProfile.ActionNames[bindingCursor]).Append("」可选方案：\n");
                string[] labels = VrKeyBindingProfile.OptionLabels[bindingCursor];
                for (int i = 0; i < labels.Length; i++)
                {
                    bool allowed = VrKeyBindingProfile.IsOptionAllowed(bindingCursor, i);
                    sb.Append("· ").Append(labels[i]);
                    if (!allowed) sb.Append("（与快捷面板左手 Y 冲突）");
                    sb.Append('\n');
                }
                sb.Append('\n');
            }

            sb.Append("默认：左右 Grip 轮盘 · L3 冲刺开关 · 右摇杆连续转向 · 左手 X 面板 · B 统一返回 · Y 短按回正 / 长按语音\n");
            if (VrKeyBindingProfile.UtilityUsesLeftY)
                sb.Append("注意：左手 Y 已给快捷面板，回正/返回自动只走右手 B。\n");
            if (VrKeyBindingProfile.LeftRadialUsesSecondary)
                sb.Append("注意：左轮盘占用左手 Y 时，短按 Y 开轮盘，长按不触发语音助手。\n");
            return sb.ToString();
        }

        string BuildTutorialDetail()
        {
            string leftTrig = VrKeyBindingProfile.LeftRadialShortLabel;
            string rightTrig = VrKeyBindingProfile.RightRadialShortLabel;
            string panelKey = VrKeyBindingProfile.UtilityUsesLeftY ? "左手 Y" : "左手 X";
            string backKey = VrKeyBindingProfile.BackShortKeyLabel;
            string recenterHint = VrKeyBindingProfile.RecenterHintLabel;
            string turnHint = VrKeyBindingProfile.ContinuousTurnEnabled ? "连续平滑转向（推得越深转得越快）" : "30° 分段转向（回中后再转下一格）";
            string head = "键位教程 " + (tutorialPage + 1) + " / " + TutorialPageCount;
            switch (tutorialPage)
            {
                case 0:
                    return head + " · 30 秒上手\n\n" +
                           "【左摇杆】移动 · 【右摇杆】" + (VrKeyBindingProfile.ContinuousTurnEnabled ? "连续平滑转向" : "30° 分段转向") + "\n" +
                           "【L3 短按】冲刺（快走）开关 · 【右手 A】跳跃\n" +
                           "【扳机】看展品 / 开关门 / 确认\n" +
                           "【" + panelKey + "】快捷功能面板 · 【≡】场景导览菜单\n" +
                           "【按住 " + leftTrig + "】左侧场景导航轮盘\n" +
                           "【按住 " + rightTrig + "】右侧展品工具轮盘\n" +
                           "【" + backKey + "】统一返回 / 关闭 / 取消\n" +
                           "【左手 Y 短按】视角回正 · 【长按 Y】AI 语音助手（按住说话，松开发送）\n\n" +
                           "右摇杆 ←→ 翻页 · 扳机下一页 · B 关闭";
                case 1:
                    return head + " · 漫游与导航\n\n" +
                           "移动：推左摇杆，前方跟随视线方向。\n" +
                           "冲刺：短按 L3 开/关快走模式，再按一次关闭（不再需要按住 Grip）。\n" +
                           "转向：" + turnHint + "；死区 0.15，推满约 110°/秒。\n" +
                           "视角回正：" + recenterHint + "；长按左手 Y 约 0.22 秒 = AI 语音助手。\n" +
                           "返回：" + backKey + " 统一返回/关闭；无界面时默认返回上一传送点（设为 B 双击回正时改为双击回正）。\n" +
                           "导览菜单：按 ≡，左摇杆上下选点，扳机/A 传送，L3 定位最近点；跳跃：右手 A。\n\n" +
                           "右摇杆 ←→ 翻页 · 扳机下一页";
                case 2:
                    return head + " · 左右轮盘\n\n" +
                           "左轮盘（场景导航）：按住【" + leftTrig + "】约 0.22 秒，推左摇杆指向扇区，松开或扳机确认，B 取消。\n" +
                           "右轮盘（展品工具）：按住【" + rightTrig + "】约 0.22 秒，推右摇杆指向扇区，松开或扳机确认，B 取消。\n" +
                           "没推摇杆直接松开 = 取消；推出去再回中约 0.18 秒也可取消。\n" +
                           "左轮盘：入口、河姆渡、越窑、青铜、竹刻、兽首、特别展区、返回上一处。\n" +
                           "右轮盘：信息卡、语音、放大、拆解、换下一件、恢复原展品、停止语音、视角回正。";
                case 3:
                    return head + " · 展品与观察\n\n" +
                           "看展品：准星对准后按扳机打开信息卡，短按 B 关闭。\n" +
                           "放大观察：信息卡中再按扳机或 A；右摇杆旋转，左摇杆缩放，A 复位，L3 快缩，R3 自转，B 退出。\n" +
                           "结构拆解：信息卡中按 R3；R3 播放/暂停，左右摇杆拖进度，L3 标注，≡ 切 2026/旧版，A 复位，B 退出。\n" +
                           "语音导览：右轮盘选语音；信息卡内 ≡ 播放/重播（不可拆解展品也可右摇杆按下暂停/继续）。\n\n" +
                           "右摇杆 ←→ 翻页 · 扳机下一页";
                case 4:
                    return head + " · 快捷功能面板\n\n" +
                           "打开/关闭：按【" + panelKey + "】；面板内短按 B 关闭。\n" +
                           "左摇杆上下选择 14 项功能；右摇杆 ←→ 切换选项 / 翻页；扳机执行。\n" +
                           "AI 语音：漫游中长按【左手 Y】说话，松开自动发送；第 1 项内也可按住扳机说话。A 确认，B 取消/关闭。\n" +
                           "第 7 项「问答闯关」开启后，在详情区用扳机作答，A 下一题。\n" +
                           "第 10 项「键位设置」、第 11 项「键位教程」。\n" +
                           "第 12 项「自由换展」：右摇杆 ←→ 切整批预设 / 单件模型 / 自选多件批量，↑↓ 选行，扳机执行。\n" +
                           "第 13 项「印章清单」：完整 38 枚印章，右摇杆 ←→ 翻页，扳机刷新。\n" +
                           "第 14 项「自动巡馆」：一键自动走遍 21 个展厅热点，随时按 B 停止。\n\n" +
                           "右摇杆 ←→ 翻页 · 扳机下一页";
                default:
                    return head + " · 组合与排障\n\n" +
                           "界面互斥：场景菜单、左右轮盘、快捷面板、信息卡、观察、拆解同时只开一个。\n" +
                           "轮盘打不开：先关闭当前面板/信息卡/观察/拆解，并按住 Grip 约 0.22 秒以上。\n" +
                           "左右摇杆按下仍有短功能：L3 冲刺开关，R3 返回上一处（旧版键位下才是长按开轮盘）。\n" +
                           "误改键位：进入「键位设置」→ 最后一项「恢复默认键位」→ 扳机。\n" +
                           "左手 Y 分给快捷面板后，回正/返回自动只走右手 B。\n" +
                           "当前：" + leftTrig + " / " + rightTrig + " 开轮盘；" + panelKey + " 开面板；" + backKey + " 返回；" + recenterHint + " 回正；长按 Y 语音助手。";
            }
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

            // R65：13 项功能（原 11 项 + 自由换展 + 印章清单）继续压缩行高到 38 px / 步进 40 px，仍不压到底部提示。
            rowBacks = new Image[ItemTitles.Length];
            rowLabels = new Text[ItemTitles.Length];
            for (int i = 0; i < ItemTitles.Length; i++)
            {
                float y = 86f + i * 40f;
                rowBacks[i] = AddImage(root, "RowBack" + i, 36f, y, 360f, 38f, RowBack);
                rowLabels[i] = AddText(root, "RowLabel" + i, 56f, y, 330f, 38f, 20, TextMain, TextAnchor.MiddleLeft, false);
                rowLabels[i].text = (i + 1) + "   " + ItemTitles[i];
            }

            AddImage(root, "DetailBack", 414f, 96f, 630f, 532f, new Color(1f, 1f, 1f, 0.045f));
            AddImage(root, "DetailAccent", 414f, 96f, 5f, 532f, Amber);
            detailText = AddText(root, "Detail", 438f, 112f, 588f, 500f, 23, new Color(0.95f, 0.96f, 0.94f, 0.97f), TextAnchor.UpperLeft, false);
            detailText.lineSpacing = 1.12f;

            footerText = AddText(root, "Footer", 40f, 650f, PanelW - 80f, 44f, 20, TextDim, TextAnchor.MiddleLeft, false);
            footerText.text = "面板打开时漫游与拾取已暂停 · 按 B 或再按左手 X 关闭 · 第10/11项键位 · 第12项自由换展 · 第13项印章清单";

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
