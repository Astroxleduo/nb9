using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NB9.Exhibits;
using NB9.Stamps;
using NB9.Atmosphere;
using NB9.Motion;
using NB9.Architecture;
using NB9.Companion;
using NB9.Audio;
using Museum.Preview;
using NB9.Settings;
using NB9.Screens;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.AI
{
    /// <summary>
    /// F-2/F-3 T28 Runtime AI Manager：自动挂载（不改场景 YAML），管理会话/输入/确认/打断/单音轨/
    /// 状态快照/白名单工具执行/本地审计。F-3 默认经后端代理调用 DeepSeek deepseek-flash；
    /// 代理不可用时自动回退离线 Mock；客户端不保存任何 API Key。
    /// </summary>
    [DefaultExecutionOrder(-25)]
    public class RuntimeAiManager : MonoBehaviour
    {
        public static RuntimeAiManager Instance { get; private set; }

        /// <summary>供 VrSceneMenu / FirstPersonController / ExhibitInteractor 判断是否阻断现有输入。</summary>
        public static bool BlocksVrInteraction
        {
            get { return Instance != null && (Instance.isPanelOpen || Instance.IsAiMoving); }
        }

        [Header("输入（桌面 / XR 模拟；避开现有 ≡/扳机/AX/BY/摇杆/L3/R3/Grip 语义）")]
        public KeyCode toggleKey = KeyCode.F2;
        [Tooltip("按住说话：松开自动转写并发送；AI 面板关闭时也会自动打开")]
        public KeyCode pushToTalkKey = KeyCode.F5;
        [Tooltip("可选语音快捷键：仅当文本输入框未聚焦时生效，便于不离开 WASD 时按住说话")]
        public KeyCode pushToTalkAltKey = KeyCode.V;

        public static RuntimeAiManager Ensure(Transform unused = null)
        {
            return Instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != "SampleScene") return;
            if (UnityEngine.Object.FindObjectOfType<RuntimeAiManager>() != null) return;
            GameObject go = new GameObject("_RuntimeAiManager");
            go.AddComponent<RuntimeAiManager>();
            Nb9Log.V("[AI] 自动创建 _RuntimeAiManager（F-3：DeepSeek 经后端代理，失败自动回退离线 Mock）");
        }

        public PlayerInputRouter Router { get; private set; }
        public FirstPersonController Controller { get; private set; }
        public PanoramaHUD Hud { get; private set; }
        public ExhibitInfoPanel Panel { get; private set; }
        public ExhibitInspectController Inspect { get; private set; }
        public ExhibitAudioGuide AudioGuide { get; private set; }
        public VrSceneMenu SceneMenu { get; private set; }
        public ExhibitWorldUI WorldUI { get; private set; }
        public ExhibitLighting Lighting { get; private set; }
        public AiUiPresenter Ui { get; private set; }
        public AiVoiceController Voice { get; private set; }
        public AiAuditLogger Audit { get; private set; }
        public AiToolDispatcher Dispatcher { get; private set; }
        public ExhibitGazeTarget Gaze { get; private set; }
        public AtmosphereController Atmosphere { get; private set; }
        public VoiceMotionController VoiceMotion { get; private set; }
        public ArchitectureVisualController Architecture { get; private set; }
        public CompanionController Companion { get; private set; }
        public SoundscapeController Soundscape { get; private set; }
        public IAiProvider Provider { get; set; }
        public AiProviderConfig ProviderConfig { get; private set; }
        public string ProviderStatus { get; private set; }
        public AiToolDispatcher Tools { get { return Dispatcher; } }

        public string SessionId { get; private set; }
        public int CurrentStateSequence { get; private set; }
        public string CurrentTraceId { get; private set; }
        public string LastMoveTraceId { get; private set; }
        public string LightingPreset { get; private set; }
        public float Brightness { get; private set; }
        public string EnvironmentPreset { get; private set; }
        public List<Dictionary<string, object>> RecentEvents { get; private set; }
        public List<Dictionary<string, object>> RecentErrors { get; private set; }

        public bool IsPanelOpen { get { return isPanelOpen; } }
        public bool IsProcessing { get { return isProcessing; } }
        public bool IsAiMoving { get; private set; }
        public bool IsXrMode { get { return Router != null && Router.mode == InputMode.XR; } }
        /// <summary>当前端“按住说话”的按键提示：头显端为左手 Y，桌面端沿用 pushToTalkKey。</summary>
        public string PushToTalkKeyLabel { get { return IsXrMode ? "左手 Y" : pushToTalkKey.ToString(); } }
        public Vector3 PlayerPosition { get { return Controller != null ? Controller.transform.position : Vector3.zero; } }
        public bool IsModalBlockingMovement
        {
            get
            {
                return (Panel != null && Panel.IsShown) || (Inspect != null && Inspect.IsInspecting) || VrSceneMenu.IsOpen || CompanionPanel.IsOpen || SoundscapePanel.IsOpen || SettingsPanel.IsOpen || ExhibitSwapController.IsOpen;
            }
        }

        class PendingAction
        {
            public string ToolName;
            public Dictionary<string, object> Args;
            public string Description;
            public float CreatedAt;
            public bool UserExplicit;
        }

        class HiddenState
        {
            public ExhibitInfo info;
            public Transform model;
            public bool originalActive;
            public float restoreAt;
        }

        class HighlightState
        {
            public Renderer[] renderers;
            public float restoreAt;
            public string exhibitId;
        }

        bool isPanelOpen;
        bool isProcessing;
        bool xrYVoiceHeldPrev;
        bool xrYVoiceArmed;
        bool xrYVoiceRecording;
        float xrYVoiceHoldTimer;
        PendingAction pending;
        Coroutine moveRoutine;
        float savedWalkSpeed = -1f;
        string currentMoveTraceId = string.Empty;
        readonly List<NavStep> currentRoute = new List<NavStep>();

        class NavStep
        {
            public Vector3 pos;
            public bool teleport;
            public string label = string.Empty;
            public float radius = 0.70f;
        }

        // 博物馆两层标准动线节点：一层入口→大厅→中庭→北厅/观景台，经大台阶到二层到达平台→西厅/环廊/东厅。
        // 与 PanoramaHUD 的 9 个热点、二层实测可行走区域（西厅/东厅/门厅/环廊）保持一致；坐标只用于寻路，不替代碰撞。
        static readonly Vector3[] NavPositions =
        {
            new Vector3(-0.65f, 0.20f, -72.0f),   // 0 1F 入口广场
            new Vector3(-0.65f, -0.55f, -55.0f),  // 1 1F 大厅
            new Vector3(-0.65f, -0.55f, -42.0f),  // 2 1F 大厅中段
            new Vector3(-0.65f, 0.27f, 12.0f),    // 3 1F 中庭连廊
            new Vector3(-0.65f, -0.55f, 26.0f),   // 4 1F 北厅入口
            new Vector3(-20.0f, -0.55f, 30.0f),   // 5 1F 北侧大厅
            new Vector3(-20.2f, 0.16f, 84.0f),    // 6 1F 北观景台
            new Vector3(-16.0f, -0.55f, -42.0f),  // 7 1F 大台阶前厅
            new Vector3(-28.0f, -0.55f, -34.0f),  // 8 1F 大台阶脚下
            new Vector3(-28.0f, 13.30f, -8.0f),   // 9 2F 大台阶到达平台
            new Vector3(-28.0f, 13.36f, -4.2f),   // 10 2F 二层西廊
            new Vector3(-29.0f, 13.30f, 12.0f),   // 11 2F 西厅
            new Vector3(-22.0f, 13.30f, 24.5f),   // 12 2F 西厅到环廊
            new Vector3(2.0f, 13.36f, 24.5f),     // 13 2F 二层环廊
            new Vector3(2.0f, 13.30f, 2.0f),      // 14 2F 中央环廊
            new Vector3(10.0f, 13.30f, -12.0f),   // 15 2F 东厅门厅
            new Vector3(14.5f, 13.36f, -24.0f),   // 16 2F 二层东厅
            new Vector3(15.0f, 13.30f, -45.0f),   // 17 2F 东厅深处
        };

        static readonly int[][] NavEdges =
        {
            new[] { 1 },          // 0 入口
            new[] { 0, 2 },       // 1 大厅
            new[] { 1, 3, 7 },    // 2 大厅中段
            new[] { 2, 4 },       // 3 中庭
            new[] { 3, 5 },       // 4 北厅入口
            new[] { 4, 6 },       // 5 北侧大厅
            new[] { 5 },          // 6 观景台
            new[] { 2, 8 },       // 7 台阶前厅
            new[] { 7, 9 },       // 8 台阶脚下（8-9 为楼梯换层）
            new[] { 8, 10 },      // 9 二层平台
            new[] { 9, 11 },      // 10 二层西廊
            new[] { 10, 12 },     // 11 西厅
            new[] { 11, 13 },     // 12 西厅到环廊
            new[] { 12, 14 },     // 13 二层环廊
            new[] { 13, 15 },     // 14 中央环廊
            new[] { 14, 16 },     // 15 东厅门厅
            new[] { 15, 17 },     // 16 二层东厅
            new[] { 16 },         // 17 东厅深处
        };

        // 物理可行走网格 A*（1 m 格）：1F/2F 各自缓存，绕开中庭地标、展柜、家具、墙体等真实碰撞体。
        const float GridMinX = -38f, GridMaxX = 24f, GridCell = 1f;
        const float GridMinZ1 = -84f, GridMaxZ1 = 90f;
        const float GridMinZ2 = -62f, GridMaxZ2 = 32f;
        const int GridCols = 63, GridRows1 = 175, GridRows2 = 95;
        sbyte[] gridCache1, gridCache2;
        readonly Collider[] gridOverlapBuf = new Collider[24];
        readonly RaycastHit[] gridRayBuf = new RaycastHit[16];
        MockAiProvider mockProvider;
        readonly Dictionary<string, HiddenState> hidden = new Dictionary<string, HiddenState>();
        readonly Dictionary<string, ExhibitInfo> guideProxies = new Dictionary<string, ExhibitInfo>();
        HighlightState highlight;
        MaterialPropertyBlock highlightBlock;
        bool simulatedTtsActive;
        bool mockTtsMuted;
        int notesCount;
        readonly List<string> sessionNoteSummaries = new List<string>(8);
        int taskStepIndex;
        bool taskCompleted;
        bool started;

        void Awake()
        {
            Instance = this;
            SessionId = VisitSession.Current;
            Audit = new AiAuditLogger(SessionId);
            Dispatcher = new AiToolDispatcher(this);
            mockProvider = new MockAiProvider();
            ProviderConfig = AiProviderFactory.DefaultConfig();
            IAiProvider created = AiProviderFactory.Create(ProviderConfig);
            Provider = created ?? mockProvider;
            AiCloudProvider cloudProvider = Provider as AiCloudProvider;
            if (cloudProvider != null) cloudProvider.SessionId = SessionId;
            ProviderStatus = AiProviderFactory.Status(ProviderConfig);
            LightingPreset = "default";
            Brightness = 1f;
            EnvironmentPreset = "default";
            RecentEvents = new List<Dictionary<string, object>>(8);
            RecentErrors = new List<Dictionary<string, object>>(5);
            EnsureRefs();
            if (Ui == null)
            {
                Ui = gameObject.GetComponent<AiUiPresenter>();
                if (Ui == null) Ui = gameObject.AddComponent<AiUiPresenter>();
                Ui.Initialize(this);
            }
            EnsureVoice();
        }

        void EnsureVoice()
        {
            if (Voice == null)
            {
                Voice = gameObject.GetComponent<AiVoiceController>();
                if (Voice == null) Voice = gameObject.AddComponent<AiVoiceController>();
            }
            if (Voice != null) Voice.Initialize(this);
        }

        void Start()
        {
            EnsureRefs();
            started = true;
            bool isMock = Provider == null || Provider.IsMock;
            bool cloudReady = !isMock && ProviderConfig != null && ProviderConfig.IsCloudConfigured;
            if (Audit != null)
            {
                Audit.LogEvent("session_start", new Dictionary<string, object>
                {
                    { "provider", Provider != null ? Provider.Name : "none" },
                    { "provider_status", ProviderStatus ?? string.Empty },
                    { "mock_mode", isMock },
                    { "asr_available", cloudReady && ProviderConfig.AllowAudioUpload },
                    { "tts_available", cloudReady }
                });
            }
            RecordEvent("session_start", isMock ? "离线 Mock AI 会话开始" : "云端 AI 会话开始（DeepSeek 经后端代理，失败自动回退）");
        }

        void OnDestroy()
        {
            if (IsAiMoving) StopAiMove("destroy");
            if (VoiceMotion != null) VoiceMotion.Stop("destroy");
            if (Architecture != null) Architecture.Close();
            if (Companion != null) Companion.Close();
            if (Soundscape != null) Soundscape.Close();
            RestoreAllHidden("destroy");
            ClearHighlight();
            if (highlightBlock != null) highlightBlock = null;
            if (Controller != null && savedWalkSpeed > 0f) Controller.walkSpeed = savedWalkSpeed;
            foreach (var kv in guideProxies) if (kv.Value != null) Destroy(kv.Value.gameObject);
            guideProxies.Clear();
            if (Audit != null) Audit.LogEvent("session_end", new Dictionary<string, object> { { "notes_count", notesCount } });
            if (Voice != null) Voice.Shutdown();
            if (Ui != null) Ui.SetOpen(false);
            if (Instance == this) Instance = null;
        }

        public void EnsureRefs()
        {
            if (PlayerInputRouter.Instance != null) Router = PlayerInputRouter.Instance;
            if (Router == null) Router = UnityEngine.Object.FindObjectOfType<PlayerInputRouter>();
            if (Controller == null && Router != null) Controller = Router.GetComponent<FirstPersonController>();
            if (Controller == null) Controller = UnityEngine.Object.FindObjectOfType<FirstPersonController>();
            if (Hud == null && Router != null) Hud = Router.GetComponent<PanoramaHUD>();
            if (Hud == null) Hud = UnityEngine.Object.FindObjectOfType<PanoramaHUD>();
            if (Panel == null) Panel = UnityEngine.Object.FindObjectOfType<ExhibitInfoPanel>();
            if (Inspect == null) Inspect = UnityEngine.Object.FindObjectOfType<ExhibitInspectController>();
            if (AudioGuide == null) AudioGuide = UnityEngine.Object.FindObjectOfType<ExhibitAudioGuide>();
            if (SceneMenu == null) SceneMenu = UnityEngine.Object.FindObjectOfType<VrSceneMenu>();
            if (WorldUI == null) WorldUI = UnityEngine.Object.FindObjectOfType<ExhibitWorldUI>();
            if (Lighting == null) Lighting = ExhibitLighting.Instance != null ? ExhibitLighting.Instance : UnityEngine.Object.FindObjectOfType<ExhibitLighting>();
            if (Gaze == null) Gaze = GetComponent<ExhibitGazeTarget>();
            if (Gaze == null) Gaze = UnityEngine.Object.FindObjectOfType<ExhibitGazeTarget>();
            if (Gaze == null) Gaze = gameObject.AddComponent<ExhibitGazeTarget>();
            if (Atmosphere == null) Atmosphere = AtmosphereController.Instance != null ? AtmosphereController.Instance : UnityEngine.Object.FindObjectOfType<AtmosphereController>();
            if (VoiceMotion == null) VoiceMotion = VoiceMotionController.Instance != null ? VoiceMotionController.Instance : UnityEngine.Object.FindObjectOfType<VoiceMotionController>();
            if (Architecture == null) Architecture = ArchitectureVisualController.Instance != null ? ArchitectureVisualController.Instance : UnityEngine.Object.FindObjectOfType<ArchitectureVisualController>();
            if (Companion == null) Companion = CompanionController.Instance != null ? CompanionController.Instance : UnityEngine.Object.FindObjectOfType<CompanionController>();
            if (Soundscape == null) Soundscape = SoundscapeController.Instance != null ? SoundscapeController.Instance : UnityEngine.Object.FindObjectOfType<SoundscapeController>();
        }

        /// <summary>R91：XR AI 面板打开时 L3/R3 用于翻页，第一人称冲刺/返回需让位。</summary>
        public static bool BlocksVrStickClicks
        {
            get { return Instance != null && Instance.isPanelOpen && Instance.Router != null && Instance.Router.mode == InputMode.XR; }
        }

        void HandleXrPanelPaging()
        {
            if (!isPanelOpen || Router == null || Router.Active == null || Ui == null) return;
            IPlayerInput input = Router.Active;
            if (input.LeftStickClickDown) Ui.TurnXrPage(-1);
            if (input.RightStickClickDown) Ui.TurnXrPage(1);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            EnsureRefs();
            if (Voice == null) EnsureVoice();
            if (Ui == null)
            {
                Ui = gameObject.GetComponent<AiUiPresenter>();
                if (Ui == null) Ui = gameObject.AddComponent<AiUiPresenter>();
                Ui.Initialize(this);
            }

            // 待确认 30 秒超时
            if (pending != null && Time.unscaledTime - pending.CreatedAt > 30f)
            {
                string desc = pending.Description;
                string tool = pending.ToolName;
                pending = null;
                if (Ui != null) { Ui.SetPending(string.Empty, false); Ui.AddMessage("system", "确认已超时（30 秒），未执行：" + desc); }
                RecordEvent("interrupt", "确认超时: " + tool);
            }

            if (!GameSettingsController.IsFeatureEnabled("ai_assistant") && isPanelOpen) ClosePanel();

            if (GameSettingsController.IsFeatureEnabled("ai_assistant"))
            {
                if (Input.GetKeyDown(toggleKey))
                {
                    if (Inspect != null && Inspect.IsInspecting) Toast("放大观察中不可打开助手");
                    else if (VrSceneMenu.IsOpen) Toast("请先关闭场景菜单");
                    else TogglePanel();
                }
                HandleVoiceShortcuts();
                HandleXrPanelPaging();
                if (IsXrMode) HandleXrYVoiceShortcut();
                else ResetXrYVoiceState();
            }
            else
            {
                ResetXrYVoiceState();
            }

            if (isPanelOpen && Controller != null && Router != null && Router.mode == InputMode.Desktop && Cursor.lockState == CursorLockMode.Locked)
            {
                Controller.SetCursorLocked(false);
            }

            // 用户任意移动/交互输入立即取消 AI 移动（除非 AI 面板打开，键盘输入作用于文本框）
            if (IsAiMoving && !isPanelOpen && Router != null && Router.Active != null)
            {
                IPlayerInput input = Router.Active;
                if (input.Move.sqrMagnitude > 0.01f || input.Look.sqrMagnitude > 0.01f ||
                    input.InteractDown || input.JumpDown || input.MenuDown || input.BackDown)
                {
                    StopAiMove("user_interrupt");
                    if (Ui != null) Ui.AddMessage("system", "检测到用户输入，已停止 AI 移动。");
                }
            }

            TickHiddenTimers();
            TickHighlightTimer();
        }

        // ------------------------------------------------------------------ 面板/会话
        public bool TogglePanel()
        {
            if (isPanelOpen) { ClosePanel(); return false; }
            return OpenPanel();
        }

        public bool OpenPanel()
        {
            return OpenPanel(true);
        }

        /// <summary>打开助手面板；focusInput=false 时用于语音快捷入口，避免输入框吞掉按键。</summary>
        public bool OpenPanel(bool focusInput)
        {
            EnsureRefs();
            if (!GameSettingsController.IsFeatureEnabled("ai_assistant"))
            {
                Toast("AI 助手已在设置中关闭（桌面 F3 / 头显 快捷功能面板-系统设置 可重新开启）");
                return false;
            }
            if (isPanelOpen) return true;
            if (MuseumAutoTour.IsRunning) { Toast("自动巡馆中，请先按 B 退出自动巡馆"); return false; }
            if (Inspect != null && Inspect.IsInspecting) { Toast("放大观察中不可打开助手"); return false; }
            if (VrSceneMenu.IsOpen) { Toast("请先关闭场景菜单"); return false; }
            if (Panel != null && Panel.IsShown) Panel.Hide(); // 单模态：关闭信息面板（按既有规则释放语音）
            if (CompanionPanel.IsOpen && CompanionPanel.Instance != null) CompanionPanel.Instance.Close();
            if (SoundscapePanel.IsOpen && SoundscapePanel.Instance != null) SoundscapePanel.Instance.Close();
            if (SettingsPanel.IsOpen && SettingsPanel.Instance != null) SettingsPanel.Instance.Close();
            if (ExhibitSwapController.IsOpen && ExhibitSwapController.Instance != null) ExhibitSwapController.Instance.Close();
            if (Controller != null && Router != null && Router.mode == InputMode.Desktop) Controller.SetCursorLocked(false);
            isPanelOpen = true;
            if (Ui != null) Ui.SetOpen(true, focusInput);
            RecordEvent("ui_open", "助手面板打开");
            return true;
        }

        // ------------------------------------------------------------------ 语音快捷键（按住说话）
        void HandleVoiceShortcuts()
        {
            if (Voice == null) EnsureVoice();
            if (Voice == null) return;
            bool inputFocused = Ui != null && Ui.IsTextInputFocused;
            bool pttDown = Input.GetKeyDown(pushToTalkKey) ||
                (pushToTalkAltKey != KeyCode.None && !inputFocused && Input.GetKeyDown(pushToTalkAltKey));
            bool pttUp = Input.GetKeyUp(pushToTalkKey) ||
                (pushToTalkAltKey != KeyCode.None && Input.GetKeyUp(pushToTalkAltKey));

            if (Voice.IsRecording)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    Voice.CancelRecording();
                    if (Ui != null) Ui.AddMessage("system", "已取消录音。");
                    return;
                }
                bool stillHeld = Input.GetKey(pushToTalkKey) ||
                    (pushToTalkAltKey != KeyCode.None && Input.GetKey(pushToTalkAltKey));
                if (pttUp && !stillHeld) EndPushToTalk();
                return;
            }
            if (pttDown) BeginPushToTalk();
            if (isPanelOpen && Input.GetKeyDown(KeyCode.Escape)) ClosePanel();
        }

        // R64：XR 漫游全局长按左手 Y 触发 DeepSeek 语音助手（按住说话、松开自动识别发送）。
        // 短按 Y 仍由 XrInputProvider 在松开帧产生 BackDown，保留返回 / 双击回正，二者互不抢占。
        void HandleXrYVoiceShortcut()
        {
            if (!IsXrMode)
            {
                ResetXrYVoiceState();
                return;
            }
            IPlayerInput input = Router != null ? Router.Active : null;
            if (input == null)
            {
                ResetXrYVoiceState();
                return;
            }

            bool held = input.LeftSecondaryHeld;
            if (!held)
            {
                if (xrYVoiceRecording)
                {
                    EndPushToTalk();
                    XrHaptics.Left(0.20f, 0.04f);
                }
                ResetXrYVoiceState();
                return;
            }

            if (!xrYVoiceHeldPrev)
            {
                // 左轮盘选择“左手 Y 长按 / L3 与左手 Y 均可”时，Y 长按归轮盘，语音助手让位。
                xrYVoiceArmed = CanStartXrYVoice();
                xrYVoiceHoldTimer = 0f;
            }

            if (xrYVoiceArmed && !xrYVoiceRecording)
            {
                if (!CanStartXrYVoice())
                {
                    xrYVoiceArmed = false;
                }
                else
                {
                    xrYVoiceHoldTimer += Time.unscaledDeltaTime;
                    if (xrYVoiceHoldTimer >= VrKeyBindingProfile.AiVoiceHoldSeconds)
                    {
                        if (Voice != null && Voice.IsRecording)
                        {
                            // 已经由面板内按住扳机等方式在录音，长按 Y 不抢录音所有权。
                            xrYVoiceArmed = false;
                        }
                        else if (BeginPushToTalk())
                        {
                            xrYVoiceRecording = true;
                            ExhibitWorldUI.Toast("正在聆听…松开左手 Y 发送", 2f);
                            XrHaptics.Left(0.18f, 0.05f);
                        }
                        else
                        {
                            xrYVoiceArmed = false;
                        }
                    }
                }
            }
            xrYVoiceHeldPrev = true;
        }

        bool CanStartXrYVoice()
        {
            if (!IsXrMode) return false;
            if (VrKeyBindingProfile.LeftRadialUsesSecondary) return false;
            if (VrSceneMenu.IsOpen || VrRadialMenu.IsOpen || VrUtilityPanel.IsOpen) return false;
            if (ExhibitSwapController.IsOpen) return false;
            if (Inspect != null && Inspect.IsInspecting) return false;
            ExhibitDisassemblyController disassembly = FindObjectOfType<ExhibitDisassemblyController>();
            if (disassembly != null && disassembly.IsEngaged) return false;
            return true;
        }

        void ResetXrYVoiceState()
        {
            xrYVoiceHeldPrev = false;
            xrYVoiceArmed = false;
            xrYVoiceRecording = false;
            xrYVoiceHoldTimer = 0f;
        }

        public bool BeginPushToTalk()
        {
            EnsureRefs();
            if (Voice == null) EnsureVoice();
            if (!GameSettingsController.IsFeatureEnabled("ai_assistant"))
            {
                Toast("AI 助手已在设置中关闭（桌面 F3 / 头显 快捷功能面板-系统设置 可重新开启）");
                return false;
            }
            if (!GameSettingsController.IsFeatureEnabled("ai_voice"))
            {
                Toast("语音输入已在设置中关闭（可在设置中重新开启）");
                return false;
            }
            if (Inspect != null && Inspect.IsInspecting) { Toast("放大观察中不可语音提问"); return false; }
            if (VrSceneMenu.IsOpen) { Toast("请先关闭场景菜单"); return false; }
            if (Voice == null) return false;
            if (Voice.IsRecording) return true;
            if (Voice.IsTranscribing)
            {
                Toast("正在识别上一条语音，请稍候");
                return false;
            }
            if (isProcessing)
            {
                if (Ui != null) Ui.AddMessage("system", "AI 正在处理上一条指令，请稍候。");
                return false;
            }
            // 语音快捷入口：自动打开面板但不抢文本输入焦点，实现“随时按住说话”
            if (!isPanelOpen)
            {
                if (!OpenPanel(false)) return false;
            }
            if (Ui != null) Ui.ReleaseInputFocus();
            return Voice.StartRecording();
        }

        public void EndPushToTalk()
        {
            if (Voice == null || !Voice.IsRecording) return;
            if (Voice.RecordingSeconds < 0.3f)
            {
                Voice.CancelRecording();
                if (Ui != null) Ui.AddMessage("system", "说话时间太短：请按住 " + PushToTalkKeyLabel + " 说完后再松开发送。");
                return;
            }
            Voice.StopRecordingAndTranscribe();
        }

        public bool ClosePanel()
        {
            if (!isPanelOpen) return false;
            isPanelOpen = false;
            if (Voice != null) Voice.CancelRecording();
            if (Ui != null) Ui.SetOpen(false);
            RecordEvent("ui_close", "助手面板关闭");
            return true;
        }

        public void AddUiMessage(string role, string text) { if (Ui != null) Ui.AddMessage(role, text); }

        public void Toast(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (WorldUI != null) ExhibitWorldUI.Toast(text);
            if (Ui != null) Ui.AddMessage("system", text);
        }

        // ------------------------------------------------------------------ 事件/错误/审计
        public string NewTraceId()
        {
            return "t" + Guid.NewGuid().ToString("N").Substring(0, 10);
        }

        public int NextStateSequence()
        {
            CurrentStateSequence++;
            return CurrentStateSequence;
        }

        public void RecordEvent(string type, string summary)
        {
            var d = new Dictionary<string, object>
            {
                { "time", AiAuditLogger.UtcNowIso() },
                { "type", Shorten(type, 40) },
                { "summary", AiLogSanitizer.Sanitize(summary, 120) }
            };
            RecentEvents.Add(d);
            while (RecentEvents.Count > 8) RecentEvents.RemoveAt(0);
            if (Audit != null)
            {
                Audit.LogEvent(type, new Dictionary<string, object> { { "summary", AiLogSanitizer.Sanitize(summary, 120) } });
            }
        }

        public void RecordError(string code, string message)
        {
            var d = new Dictionary<string, object>
            {
                { "time", AiAuditLogger.UtcNowIso() },
                { "code", Shorten(code, 40) },
                { "message", AiLogSanitizer.Sanitize(message, 160) }
            };
            RecentErrors.Add(d);
            while (RecentErrors.Count > 5) RecentErrors.RemoveAt(0);
            if (Audit != null)
            {
                Audit.LogEvent("error", new Dictionary<string, object> { { "code", d["code"] }, { "message", d["message"] } });
            }
        }

        static string Shorten(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            s = s.Replace('\n', ' ').Replace('\r', ' ').Trim();
            return s.Length <= max ? s : s.Substring(0, max);
        }

        // ------------------------------------------------------------------ 文本入口
        public void SubmitText(string text)
        {
            EnsureRefs();
            if (text == null) return;
            text = text.Trim();
            if (text.Length == 0) return;
            if (text.Length > 500) text = text.Substring(0, 500);
            RecordEvent("trigger", Shorten(text, 100));
            if (Ui != null) Ui.AddMessage("user", text);

            if (LooksLikeVisionQuestion(text))
            {
                RequestVisionQuestion(text);
                return;
            }

            string activeGuide = AudioGuide != null && AudioGuide.IsAttached ? AudioGuide.ActiveExhibitId : string.Empty;
            AiCommandMatch match;
            if (AiCommandMatcher.TryMatch(text, activeGuide ?? string.Empty, out match))
            {
                HandleMatch(match);
                return;
            }
            if (isProcessing)
            {
                if (Ui != null) Ui.AddMessage("system", "正在处理上一条指令，请稍候。");
                return;
            }
            StartCoroutine(ProviderRoutine(text));
        }

        public static bool LooksLikeVisionQuestion(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            // 换展命令常含“我面前/我前面”（如“给我面前换一个模型”），不能误判成视觉问答；
            // 先让本地 exhibit_swap 或云端 swap_exhibit 工具处理。
            if (ExhibitSwapController.LooksLikeSwapCommand(text)) return false;
            return text.Contains("我面前") || text.Contains("我前面") || text.Contains("我眼前") ||
                   text.Contains("前边是什么") || text.Contains("前面是什么") || text.Contains("看到什么") ||
                   text.Contains("画面里") || text.Contains("画面中") || text.Contains("画面是什么") ||
                   text.Contains("图片里") || text.Contains("图片中") || text.Contains("图里是什么") ||
                   text.Contains("镜头里") || text.Contains("镜头中") || text.Contains("屏幕里") ||
                   text.Contains("这是什么展品") || text.Contains("这是什么文物") || text.Contains("这是什么东西") ||
                   text.Contains("识别画面") || text.Contains("识别一下") || text.Contains("看看这个展品") || text.Contains("看一下画面");
        }

        public bool RequestVisionQuestion(string question)
        {
            EnsureVoice();
            if (Voice == null) return false;
            return Voice.RequestVision(string.IsNullOrEmpty(question) ? "请描述我面前看到的展品。" : question);
        }

        void HandleMatch(AiCommandMatch match)
        {
            if (match == null) return;
            string action = match.LocalAction ?? string.Empty;
            if (action == "screen_sync")
            {
                EnsureRefs();
                ScreenManager screenMgr = FindObjectOfType<ScreenManager>();
                string act = match.Args != null && match.Args.ContainsKey("action") ? match.Args["action"] as string : "show";
                string reply; bool ok;
                if (screenMgr == null) { reply = "电子屏管理器尚未就绪，请稍后再试。"; ok = false; }
                else if (act == "pause") ok = screenMgr.PauseSyncScreen(out reply);
                else if (act == "resume") ok = screenMgr.ResumeSyncScreen(out reply);
                else if (act == "stop" || act == "cancel") ok = screenMgr.CancelSyncScreen(out reply);
                else { act = "show"; ok = screenMgr.SyncToScreen(out reply); }
                if (Ui != null) Ui.AddMessage(ok ? "assistant" : "system", reply);
                RecordEvent("screen_sync", ok ? act : "invalid");
                return;
            }
            if (action == "settings_control")
            {
                EnsureRefs();
                GameSettingsController settings = GameSettingsController.EnsureExists();
                string act = match.Args != null && match.Args.ContainsKey("action") ? match.Args["action"] as string : string.Empty;
                string fid = match.Args != null && match.Args.ContainsKey("feature_id") ? match.Args["feature_id"] as string : string.Empty;
                bool wantEnabled = false;
                if (match.Args != null && match.Args.ContainsKey("enabled"))
                {
                    object rawEnabled = match.Args["enabled"];
                    if (rawEnabled is bool) wantEnabled = (bool)rawEnabled;
                    else if (rawEnabled != null) bool.TryParse(rawEnabled.ToString(), out wantEnabled);
                }
                bool ok = true; string reply;
                if (act == "open")
                {
                    SettingsPanel panel = SettingsPanel.EnsureExists();
                    if (panel != null) panel.Open();
                    ok = SettingsPanel.IsOpen;
                    reply = ok ? "设置页面已打开（F3 开关，Esc 关闭）。" : "当前无法打开设置页面（请先关闭展品信息卡）。";
                }
                else if (act == "close")
                {
                    if (SettingsPanel.Instance != null) SettingsPanel.Instance.Close();
                    reply = "设置页面已关闭。";
                }
                else if (act == "reset")
                {
                    settings.ResetDefaults();
                    reply = "已恢复默认设置：全部功能开启。";
                }
                else
                {
                    act = "set_enabled";
                    SettingsItem item;
                    ok = settings != null && settings.SetEnabled(fid, wantEnabled);
                    if (ok && SettingsProfile.TryGet(fid, out item))
                        reply = "已" + (wantEnabled ? "开启" : "关闭") + "「" + item.displayName + "」，立即生效。";
                    else reply = "没有找到对应的设置项，可说“打开设置”后在 F3 面板中切换。";
                }
                if (Ui != null) Ui.AddMessage(ok ? "assistant" : "system", reply);
                RecordEvent("settings_control", ok ? (act + (string.IsNullOrEmpty(fid) ? string.Empty : ":" + fid)) : "invalid");
                return;
            }
            if (action == "atmosphere_mode")
            {
                string modeId = match.Args != null && match.Args.ContainsKey("mode_id") ? match.Args["mode_id"] as string : string.Empty;
                AtmosphereController ctrl = AtmosphereController.EnsureExists();
                bool ok = ctrl != null && ctrl.SetMode(modeId, true);
                string reply = ok
                    ? ("已切换到「" + ctrl.CurrentModeName + "」：" + ctrl.DescribeCurrent())
                    : "没有找到对应的氛围模式，可说：安静模式 / 亲子模式 / 我有点累 / 切雨天 / 黄昏模式 / 讲解模式 / 恢复默认。";
                if (Ui != null) Ui.AddMessage("assistant", reply);
                RecordEvent("atmosphere_mode", ok ? ctrl.CurrentMode : "invalid");
                return;
            }
            if (action == "architecture_visual")
            {
                EnsureRefs();
                if (!GameSettingsController.IsFeatureEnabled("architecture"))
                {
                    if (Ui != null) Ui.AddMessage("system", "建筑特色拆解已在设置中关闭（F3 可重新开启）。");
                    RecordEvent("architecture_visual", "disabled");
                    return;
                }
                if (Architecture == null) Architecture = ArchitectureVisualController.EnsureExists();
                string act = match.Args != null && match.Args.ContainsKey("action") ? match.Args["action"] as string : string.Empty;
                string fid = match.Args != null && match.Args.ContainsKey("feature_id") ? match.Args["feature_id"] as string : string.Empty;
                bool ok = true;
                string reply;
                if (act == "close")
                {
                    if (Architecture.IsOpen) { Architecture.Close(); reply = "已收起建筑拆解示意。"; }
                    else { ok = false; reply = "当前没有打开的建筑拆解。"; }
                }
                else if (act == "reset")
                {
                    ok = Architecture.Reset();
                    reply = ok ? ("已复位：" + Architecture.DescribeCurrent()) : "请先打开一个建筑主题，例如「展示瓦爿墙结构」。";
                }
                else if (act == "next_layer")
                {
                    ok = Architecture.NextLayer();
                    reply = ok ? ("已切换到下一层：" + Architecture.DescribeCurrent()) : "请先打开一个建筑主题，例如「展示瓦爿墙结构」。";
                }
                else if (act == "prev_layer")
                {
                    ok = Architecture.PrevLayer();
                    reply = ok ? ("已切换到上一层：" + Architecture.DescribeCurrent()) : "请先打开一个建筑主题，例如「展示瓦爿墙结构」。";
                }
                else if (act == "explode")
                {
                    ok = Architecture.SetExploded(true);
                    reply = ok ? ("已展开分层：" + Architecture.DescribeCurrent()) : "请先打开一个建筑主题，例如「展示瓦爿墙结构」。";
                }
                else if (act == "collapse")
                {
                    ok = Architecture.SetExploded(false);
                    reply = ok ? ("已合拢分层：" + Architecture.DescribeCurrent()) : "请先打开一个建筑主题，例如「展示瓦爿墙结构」。";
                }
                else
                {
                    act = "open";
                    if (string.IsNullOrEmpty(fid)) fid = "wapan_wall";
                    ok = Architecture.Open(fid);
                    reply = ok ? ("已打开 " + Architecture.DescribeCurrent() + "。可说「下一层」「展开分层」「复位建筑」「收起建筑」。")
                               : "没有找到对应的建筑主题，可说：瓦爿墙 / 光影 / 屋顶花园 / 博物馆建筑。";
                }
                if (Ui != null) Ui.AddMessage(ok ? "assistant" : "system", reply);
                RecordEvent("architecture_visual", ok ? (act + (string.IsNullOrEmpty(fid) ? string.Empty : ":" + fid)) : "invalid");
                return;
            }
            if (action == "companion_control")
            {
                EnsureRefs();
                if (!GameSettingsController.IsFeatureEnabled("companion"))
                {
                    if (Ui != null) Ui.AddMessage("system", "虚拟观展搭子已在设置中关闭（F3 可重新开启）。");
                    RecordEvent("companion_control", "disabled");
                    return;
                }
                if (Companion == null) Companion = CompanionController.EnsureExists(this);
                string act = match.Args != null && match.Args.ContainsKey("action") ? match.Args["action"] as string : string.Empty;
                string mode = match.Args != null && match.Args.ContainsKey("mode_id") ? match.Args["mode_id"] as string : string.Empty;
                bool ok = true; bool speak = false; string reply;
                if (act == "close")
                {
                    Companion.Close();
                    reply = "已收起观展搭子，需要时再说“打开搭子”。";
                }
                else if (act == "set_mode")
                {
                    ok = Companion.SetMode(mode, true);
                    if (ok) { Companion.Open(); reply = "已切换到「" + Companion.CurrentProfile.displayName + "」：" + Companion.CurrentProfile.summary; }
                    else reply = "没有找到对应的搭子模式，可说：温和陪伴 / 知识讲解 / 简洁提示 / 安静陪伴。";
                }
                else if (act == "reset")
                {
                    Companion.Reset();
                    Companion.Open();
                    reply = "已复位观展搭子：" + Companion.CurrentProfile.displayName + "。";
                }
                else if (act == "status")
                {
                    reply = Companion.GetStatus();
                }
                else if (act == "open")
                {
                    Companion.Open();
                    reply = "已打开观展搭子（" + Companion.CurrentProfile.displayName + "）。可说“给我个建议”“换一条建议”“切到知识讲解”“安静陪伴”。";
                }
                else
                {
                    act = string.IsNullOrEmpty(act) ? "suggest" : act;
                    Companion.Open();
                    reply = Companion.NextSuggestion(false);
                    speak = true;
                }
                if (Ui != null) Ui.AddMessage(ok ? "assistant" : "system", reply);
                RecordEvent("companion_control", ok ? (act + (string.IsNullOrEmpty(mode) ? string.Empty : ":" + mode)) : "invalid");
                if (ok && speak && Companion.speakReplies) Companion.TrySpeak(reply);
                return;
            }
            if (action == "soundscape_control")
            {
                EnsureRefs();
                if (!GameSettingsController.IsFeatureEnabled("soundscape"))
                {
                    if (Ui != null) Ui.AddMessage("system", "空间音效与声景已在设置中关闭（F3 可重新开启）。");
                    RecordEvent("soundscape_control", "disabled");
                    return;
                }
                if (Soundscape == null) Soundscape = SoundscapeController.EnsureExists(this);
                string act = match.Args != null && match.Args.ContainsKey("action") ? match.Args["action"] as string : string.Empty;
                string sid = match.Args != null && match.Args.ContainsKey("soundscape_id") ? match.Args["soundscape_id"] as string : string.Empty;
                float step = 0.12f;
                if (match.Args != null && match.Args.ContainsKey("step"))
                {
                    try { step = Convert.ToSingle(match.Args["step"], CultureInfo.InvariantCulture); } catch { step = 0.12f; }
                }
                bool ok = true; string reply;
                if (act == "close")
                {
                    if (Soundscape.IsOpen) { Soundscape.Close(); reply = "已关闭环境音。需要时可说“打开声景”或“恢复环境音”。"; }
                    else { ok = false; reply = "当前没有开启环境音。"; }
                }
                else if (act == "mute")
                {
                    Soundscape.SetLectureOnly(false);
                    Soundscape.SetMuted(true);
                    reply = "环境音已静音。说“恢复环境音”可重新开启。";
                }
                else if (act == "lecture_only")
                {
                    Soundscape.SetMuted(false);
                    Soundscape.SetLectureOnly(true);
                    reply = "已只听讲解：关闭环境音，保留导览与语音。说“恢复环境音”可重新打开。";
                }
                else if (act == "volume_up" || act == "volume_down")
                {
                    float delta = act == "volume_up" ? Mathf.Abs(step <= 0f ? 0.12f : step) : -Mathf.Abs(step <= 0f ? 0.12f : step);
                    float vol = Soundscape.AdjustVolume(delta);
                    reply = "环境音音量已调到 " + Mathf.RoundToInt(vol * 100f) + "%（导览/TTS 时自动避让）。";
                }
                else if (act == "next")
                {
                    ok = Soundscape.CycleSoundscape();
                    reply = ok ? ("已切换：" + Soundscape.GetStatus()) : "声景切换失败，请稍后再试。";
                }
                else if (act == "status")
                {
                    reply = Soundscape.GetStatus();
                }
                else if (act == "reset")
                {
                    Soundscape.Reset();
                    reply = "已复位声景设置（环境音关闭，音量恢复默认）。";
                }
                else if (act == "play")
                {
                    ok = Soundscape.PlaySoundscape(sid);
                    reply = ok ? ("已切换到「" + Soundscape.CurrentProfile.displayName + "」声景（合成示意）：" + Soundscape.GetStatus()) : "没有找到对应的声景，可说：明州港 / 越窑青瓷 / 天一阁 / 十里红妆 / 瓦爿墙 / 屋顶花园。";
                }
                else
                {
                    act = "open";
                    ok = Soundscape.Open();
                    reply = ok ? ("已打开环境音：" + Soundscape.GetStatus()) : "当前无法开启环境音。";
                }
                if (Ui != null) Ui.AddMessage(ok ? "assistant" : "system", reply);
                RecordEvent("soundscape_control", ok ? (act + (string.IsNullOrEmpty(sid) ? string.Empty : ":" + sid)) : "invalid");
                return;
            }
            if (action == "exhibit_swap")
            {
                EnsureRefs();
                ExhibitSwapController swap = ExhibitSwapController.Instance;
                if (swap == null) swap = ExhibitSwapController.EnsureExists();
                string raw = match.Args != null && match.Args.ContainsKey("raw_text") ? match.Args["raw_text"] as string : string.Empty;
                string swapReply = swap != null ? swap.HandleAiCommand(raw) : "自由换展模块不可用，请确认场景已加载 ExhibitSwapController。";
                if (Ui != null) Ui.AddMessage("assistant", swapReply);
                RecordEvent("exhibit_swap", string.IsNullOrEmpty(raw) ? "empty" : raw);
                return;
            }
            if (action == "voice_move")
            {
                EnsureRefs();
                if (VoiceMotion == null) VoiceMotion = VoiceMotionController.EnsureExists(this, Controller != null ? Controller : UnityEngine.Object.FindObjectOfType<FirstPersonController>());
                string dir = match.Args != null && match.Args.ContainsKey("direction") ? match.Args["direction"] as string : string.Empty;
                double distVal = 0d;
                if (match.Args != null && match.Args.ContainsKey("distance_m"))
                {
                    try { distVal = Convert.ToDouble(match.Args["distance_m"], CultureInfo.InvariantCulture); } catch { distVal = 0d; }
                }
                string moveMsg = string.Empty;
                bool started = VoiceMotion != null && VoiceMotion.StartRelativeMove(dir, (float)distVal, out moveMsg);
                string reply = started ? moveMsg : ("无法执行语音移动：" + (string.IsNullOrEmpty(moveMsg) ? "移动组件不可用" : moveMsg));
                if (Ui != null) Ui.AddMessage(started ? "assistant" : "system", reply);
                RecordEvent(started ? "voice_move" : "voice_move_rejected", started ? ("方向=" + dir + " 距离=" + distVal.ToString("0.#", CultureInfo.InvariantCulture) + "m") : reply);
                return;
            }
            if (action == "motion_rejected")
            {
                string reply = string.IsNullOrEmpty(match.Reply) ? "无法识别移动指令，请说“前进 2 米”或“停下”。" : match.Reply;
                if (Ui != null) Ui.AddMessage("system", reply);
                string err = match.Args != null && match.Args.ContainsKey("error") ? match.Args["error"] as string : "invalid_motion";
                RecordEvent("voice_move_rejected", err ?? "invalid_motion");
                return;
            }
            if (action == "confirm")
            {
                if (!ConfirmPending(true) && Ui != null) Ui.AddMessage("system", "当前没有待确认操作。");
                return;
            }
            if (action == "cancel")
            {
                if (pending != null) { ConfirmPending(false); return; }
                AiToolResult stop = Dispatcher.Execute("stop_move", new Dictionary<string, object>(), false, true, NewTraceId());
                if (Ui != null) Ui.AddMessage("assistant", stop.Ok ? "已停止当前移动，没有待确认操作。" : "[" + stop.Code + "] " + stop.Message);
                return;
            }
            if (action == "where")
            {
                string area = "当前区域";
                if (Hud != null && Hud.hotspots != null && Hud.hotspots.Length > 0)
                {
                    int idx = Hud.NearestHotspotIndex();
                    area = Hud.HotspotTitle(idx);
                }
                Vector3 p = PlayerPosition;
                string reply = "你当前在「" + area + "」附近（x=" + p.x.ToString("0.0", CultureInfo.InvariantCulture) +
                               "，z=" + p.z.ToString("0.0", CultureInfo.InvariantCulture) + "）。";
                if (Ui != null) Ui.AddMessage("assistant", reply);
                RecordEvent("llm_text", reply);
                return;
            }
            if (action == "mute")
            {
                string reply;
                if (AudioGuide != null && AudioGuide.IsAttached)
                {
                    AudioGuide.ToggleMute();
                    reply = AudioGuide.IsMuted ? "已经静音语音导览。" : "已取消静音语音导览。";
                }
                else
                {
                    mockTtsMuted = !mockTtsMuted;
                    reply = mockTtsMuted ? "已静音（Mock 模式无真实语音输出）。" : "已取消静音（Mock 模式无真实语音输出）。";
                }
                if (Ui != null) Ui.AddMessage("assistant", reply);
                RecordEvent("tts_state", reply);
                return;
            }
            if (action == "note_empty")
            {
                if (Ui != null) Ui.AddMessage("assistant", match.Reply);
                RecordEvent("llm_text", match.Reply);
                return;
            }
            if (action == "list_notes")
            {
                string notesReply = BuildSessionNotesReply();
                if (Ui != null) Ui.AddMessage("assistant", notesReply);
                RecordEvent("llm_text", notesReply);
                return;
            }
            if (action == "nearby_exhibits")
            {
                string nearbyReply = BuildNearbyExhibitsReply();
                if (Ui != null) Ui.AddMessage("assistant", nearbyReply);
                RecordEvent("llm_text", nearbyReply);
                return;
            }
            if (action == "audit_summary")
            {
                string auditReply = AiAuditLogger.BuildLocalAuditSummary();
                if (Ui != null) Ui.AddMessage("assistant", auditReply);
                RecordEvent("llm_text", auditReply);
                return;
            }
            if (action == "audit_clear")
            {
                string clearReply = AiAuditLogger.ClearLocalAuditLogs();
                if (Ui != null) Ui.AddMessage("assistant", clearReply);
                RecordEvent("llm_text", clearReply);
                return;
            }
            if (action == "highlight_unknown")
            {
                if (Ui != null) Ui.AddMessage("assistant", match.Reply);
                RecordEvent("llm_text", match.Reply);
                return;
            }
            if (action == "list_guides")
            {
                string guideReply = BuildGuideListReply();
                if (Ui != null) Ui.AddMessage("assistant", guideReply);
                RecordEvent("llm_text", guideReply);
                return;
            }
            if (action == "stop_guide" || action == "guide_none" || action == "unknown_guide")
            {
                if (Ui != null) Ui.AddMessage("assistant", match.Reply);
                RecordEvent("llm_text", match.Reply);
                return;
            }
            if (action == "hide_script")
            {
                ExhibitInfo target = PickLoadedMainForHide();
                if (target == null)
                {
                    if (Ui != null) Ui.AddMessage("assistant", "当前没有已加载的主展品可隐藏。");
                    return;
                }
                var args = new Dictionary<string, object> { { "target_id", target.exhibitId }, { "duration_sec", 10d } };
                ProcessToolCall(new AiToolCall { Name = "hide_object", Args = args, UserExplicit = true }, false, "local-command");
                return;
            }
            if (action == "show_hidden")
            {
                if (hidden.Count == 0)
                {
                    if (Ui != null) Ui.AddMessage("assistant", "当前没有隐藏的展品。");
                    return;
                }
                var ids = new List<string>(hidden.Keys);
                for (int i = 0; i < ids.Count && i < 3; i++)
                {
                    var args = new Dictionary<string, object> { { "target_id", ids[i] } };
                    ProcessToolCall(new AiToolCall { Name = "show_object", Args = args, UserExplicit = true }, false, "local-command");
                }
                return;
            }
            if (action == "hall_intent")
            {
                // 多展厅模糊表达：由 HallManager 结合当前所在展厅做语义判断（唯一则切换，多解/无解则澄清或推荐候选）
                string rawText = match.Args != null && match.Args.ContainsKey("raw_text") ? match.Args["raw_text"] as string : string.Empty;
                HallManager hm = HallManager.Instance;
                if (hm != null) hm.HandleHallIntent(rawText);
                else if (Ui != null) Ui.AddMessage("assistant", "展厅系统尚未就绪，请稍后再试。");
                RecordEvent("hall_intent", Shorten(rawText, 60));
                return;
            }
            if (!string.IsNullOrEmpty(match.ToolName))
            {
                var call = new AiToolCall { Name = match.ToolName, Args = match.Args, UserExplicit = match.UserExplicit };
                ProcessToolCall(call, false, "local-command");
            }
        }

        ExhibitInfo PickLoadedMainForHide()
        {
            if (Panel != null && Panel.IsShown && Panel.CurrentInfo != null && !Panel.CurrentInfo.isExtended) return Panel.CurrentInfo;
            if (Inspect != null && Inspect.IsInspecting && Inspect.CurrentInfo != null && !Inspect.CurrentInfo.isExtended) return Inspect.CurrentInfo;
            ExhibitInfo[] all = UnityEngine.Object.FindObjectsOfType<ExhibitInfo>();
            ExhibitInfo best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < all.Length; i++)
            {
                ExhibitInfo info = all[i];
                if (info == null || info.isExtended || !info.gameObject.activeInHierarchy) continue;
                if (info.gameObject.name.StartsWith("_AiGuideProxy")) continue;
                float d = (info.transform.position - PlayerPosition).sqrMagnitude;
                if (d < bestD) { bestD = d; best = info; }
            }
            return best;
        }

        IEnumerator ProviderRoutine(string text)
        {
            isProcessing = true;
            AiProviderRequest req = BuildProviderRequest(text);
            AiProviderReply reply = null;
            IAiProvider provider = Provider ?? mockProvider;
            yield return StartCoroutine(provider.Generate(req, delegate(AiProviderReply r) { reply = r; }));
            if (reply == null) reply = new AiProviderReply { Text = "（Mock）没有返回内容。", ProviderName = provider.Name, IsMock = true };
            // 注视问答离线降级：云端不可用或处于离线 Mock 时，用当前注视展品的清单字段做确定性回答
            if (reply.IsMock && Gaze != null && Gaze.HasTarget && ExhibitGazeAnswer.IsExhibitQuestion(text) &&
                GameSettingsController.IsFeatureEnabled("gaze_hint"))
            {
                string localGaze = ExhibitGazeAnswer.Build(Gaze.CurrentInfo, text);
                if (!string.IsNullOrEmpty(localGaze)) reply.Text = localGaze;
            }
            if (!string.IsNullOrEmpty(reply.Error))
            {
                if (Ui != null) Ui.AddMessage("system", "云端请求失败，已回退本地助手：" + reply.Error);
                RecordError("AI_FALLBACK", reply.Error);
            }
            if (!string.IsNullOrEmpty(reply.Text))
            {
                if (Ui != null) Ui.AddMessage("assistant", reply.Text);
                RecordEvent("llm_text", Shorten(reply.Text, 120));
            }
            // 云端回复走真实 TTS（与语音导览单音轨互斥）；离线 Mock 保持纯文本不合成音频
            if (reply.IsMock || provider.IsMock)
            {
                simulatedTtsActive = !mockTtsMuted && (AudioGuide == null || !AudioGuide.IsPlaying);
                if (Audit != null)
                {
                    Audit.LogEvent("tts_state", new Dictionary<string, object>
                    {
                        { "state", simulatedTtsActive ? "mock_text_only" : "skipped_due_to_guide_or_muted" },
                        { "audio_source", "none" }
                    });
                }
                simulatedTtsActive = false;
            }
            else
            {
                simulatedTtsActive = false;
                if (Voice != null) Voice.Speak(reply.Text);
            }
            int maxCalls = Mathf.Min(3, reply.ToolCalls != null ? reply.ToolCalls.Count : 0);
            for (int i = 0; i < maxCalls; i++)
            {
                ProcessToolCall(reply.ToolCalls[i], false, "provider:" + provider.Name);
            }
            isProcessing = false;
            yield return null;
        }

        AiProviderRequest BuildProviderRequest(string text)
        {
            var req = new AiProviderRequest
            {
                Text = text,
                SessionId = SessionId,
                StateJson = GetStateSnapshotJson(),
                MaxToolCalls = 3
            };
            ExhibitInfo[] all = UnityEngine.Object.FindObjectsOfType<ExhibitInfo>();
            for (int i = 0; i < all.Length; i++)
            {
                ExhibitInfo info = all[i];
                if (info == null || !info.gameObject.activeInHierarchy || info.gameObject.name.StartsWith("_AiGuideProxy")) continue;
                if (AiMainCatalog.IsMain(info.exhibitId)) req.LoadedExhibitIds.Add(info.exhibitId);
            }
            req.HiddenExhibitIds.AddRange(hidden.Keys);
            return req;
        }

        AiToolResult ProcessToolCall(AiToolCall call, bool confirmed, string source)
        {
            if (call == null) return null;
            EnsureRefs();
            CurrentTraceId = NewTraceId();
            if (call.Args == null) call.Args = new Dictionary<string, object>();
            RecordEvent("tool_call", call.Name + " (" + source + ")");
            AiToolResult res = Dispatcher.Execute(call.Name, call.Args, confirmed, call.UserExplicit, CurrentTraceId);
            HandleToolResult(call, res, confirmed);
            return res;
        }

        void HandleToolResult(AiToolCall call, AiToolResult res, bool confirmed)
        {
            if (res == null) return;
            if (res.RequiresConfirmation && !confirmed)
            {
                pending = new PendingAction
                {
                    ToolName = call.Name,
                    Args = new Dictionary<string, object>(call.Args),
                    Description = res.PendingDescription,
                    CreatedAt = Time.unscaledTime,
                    UserExplicit = call.UserExplicit
                };
                if (Ui != null) { Ui.SetPending(res.PendingDescription, true); Ui.AddMessage("assistant", "需要确认：" + res.PendingDescription); }
                RecordEvent("tool_validation", "等待确认: " + call.Name);
                return;
            }
            if (res.Ok)
            {
                if (Ui != null) Ui.AddMessage("assistant", string.IsNullOrEmpty(res.Message) ? ("已完成 " + call.Name) : res.Message);
                RecordEvent("tool_result", call.Name + ": ok");
                if (call.Name == "move_to") taskStepIndex = Mathf.Max(taskStepIndex, 1);
                else if (call.Name == "play_guide" && res.Data.ContainsKey("action") && (string)res.Data["action"] == "play") taskStepIndex = Mathf.Max(taskStepIndex, 2);
                else if (call.Name == "save_note") taskStepIndex = Mathf.Max(taskStepIndex, 3);
            }
            else
            {
                if (Ui != null) Ui.AddMessage("assistant", "[" + res.Code + "] " + res.Message);
                RecordError(res.Code, res.Message);
                RecordEvent("tool_result", call.Name + ": " + res.Code);
            }
        }

        public bool ConfirmPending(bool accept)
        {
            if (pending == null) return false;
            if (Time.unscaledTime - pending.CreatedAt > 30f)
            {
                pending = null;
                if (Ui != null) { Ui.SetPending(string.Empty, false); Ui.AddMessage("system", "确认已超时（30 秒），未执行。"); }
                return false;
            }
            PendingAction p = pending;
            pending = null;
            if (Ui != null) Ui.SetPending(string.Empty, false);
            if (!accept)
            {
                if (Ui != null) Ui.AddMessage("assistant", "已取消：" + p.Description);
                RecordEvent("tool_result", "用户拒绝: " + p.ToolName);
                return true;
            }
            var call = new AiToolCall { Name = p.ToolName, Args = p.Args, UserExplicit = true };
            ProcessToolCall(call, true, "user-confirmed");
            return true;
        }

        public string PendingDescription { get { return pending != null ? pending.Description : string.Empty; } }
        public bool HasPending { get { return pending != null; } }

        // ------------------------------------------------------------------ 状态快照
        public string GetStateSnapshotJson()
        {
            EnsureRefs();
            return SceneStateSerializer.CaptureJson(this);
        }

        public string WriteStateSnapshotToFile(string path)
        {
            string json = GetStateSnapshotJson();
            if (!string.IsNullOrEmpty(path))
            {
                try { File.WriteAllText(path, json, new UTF8Encoding(false)); } catch (Exception ex) { RecordError(AiErrorCodes.SaveFailed, "快照写入失败：" + ex.Message); }
            }
            return json;
        }

        public Dictionary<string, object> Vec3Dict(Vector3 p)
        {
            return new Dictionary<string, object>
            {
                { "x", Math.Round((double)p.x, 3) }, { "y", Math.Round((double)p.y, 3) }, { "z", Math.Round((double)p.z, 3) }
            };
        }

        // ------------------------------------------------------------------ 目标/边界/移动
        // R88：hotspot id 对齐当前 15 个静态热点顺序（0-9 保持不变，10-14 为北馆中庭与 A-D 四亭）；动态厅用 hotspot_<index> 兜底
        public static string HotspotIdFor(int index)
        {
            switch (index)
            {
                case 0: return "hotspot_entrance";
                case 1: return "hotspot_hemudu";
                case 2: return "hotspot_celadon";
                case 3: return "hotspot_bronze_silver";
                case 4: return "hotspot_bamboo";
                case 5: return "hotspot_shared_corridor";
                case 6: return "hotspot_grand_stairs";
                case 7: return "hotspot_upper_platform";
                case 8: return "hotspot_zodiac";
                case 9: return "hotspot_bronze_ritual";
                case 10: return "hotspot_north_court";
                case 11: return "hotspot_north_a";
                case 12: return "hotspot_north_b";
                case 13: return "hotspot_north_c";
                case 14: return "hotspot_north_d";
                default: return "hotspot_" + index;
            }
        }

        // R88：AiCommandMatcher 仍保留历史口语 id（大厅/环廊/北侧大厅等），执行时映射到当前热点索引，修正旧 id 指到错误楼层/展厅的问题
        static int LegacyHotspotIndex(string id)
        {
            switch (id)
            {
                case "hotspot_lobby": return 0;
                case "hotspot_atrium": return 5;
                case "hotspot_stairs": return 6;
                case "hotspot_west_corridor": return 7;
                case "hotspot_ring_corridor": return 7;
                case "hotspot_east_hall": return 8;
                case "hotspot_north_hall": return 10;
                case "hotspot_viewing_deck": return 7;
                default: return -1;
            }
        }

        public bool InSafeBounds(Vector3 p)
        {
            return p.x >= -60f && p.x <= 60f && p.z >= -100f && p.z <= 100f && p.y >= -5f && p.y <= 25f;
        }

        public ExhibitInfo FindLiveExhibit(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            ExhibitInfo[] all = UnityEngine.Object.FindObjectsOfType<ExhibitInfo>();
            for (int i = 0; i < all.Length; i++)
            {
                ExhibitInfo info = all[i];
                if (info == null || info.gameObject == null) continue;
                if (info.gameObject.name.StartsWith("_AiGuideProxy")) continue;
                if (!info.gameObject.activeInHierarchy) continue;
                if (info.exhibitId == id) return info;
            }
            return null;
        }

        public AiTarget ResolveTarget(string id)
        {
            AiTarget exact = ResolveTargetExact(id);
            if (exact != null) return exact;
            if (string.IsNullOrEmpty(id)) return null;
            // 云端/状态快照可能给的是展品名、热点标题或口语同音词；统一走 AiCommandMatcher 容错解析成白名单 id 再执行。
            string canonical = AiCommandMatcher.ResolveTargetName(id);
            if (string.IsNullOrEmpty(canonical) || canonical == id) return null;
            return ResolveTargetExact(canonical);
        }

        AiTarget ResolveTargetExact(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            EnsureRefs();
            if (Hud != null && Hud.hotspots != null)
            {
                int matchIndex = -1;
                for (int i = 0; i < Hud.hotspots.Length; i++)
                {
                    if (HotspotIdFor(i) == id) { matchIndex = i; break; }
                }
                if (matchIndex < 0) matchIndex = LegacyHotspotIndex(id);
                if (matchIndex >= 0 && matchIndex < Hud.hotspots.Length)
                {
                    PanoramaHUD.Hotspot hs = Hud.hotspots[matchIndex];
                    if (hs == null) return null;
                    return new AiTarget
                    {
                        Id = id, Type = "hotspot", Name = Hud.HotspotTitle(matchIndex),
                        Position = hs.position, YawDeg = hs.yaw, Reachable = true,
                        UpperFloor = Hud.HotspotIsUpper(matchIndex), HotspotIndex = matchIndex
                    };
                }
            }
            ExhibitInfo info = FindLiveExhibit(id);
            if (info != null)
            {
                Vector3 holder = info.transform.position;
                Vector3 toPlayer = PlayerPosition - holder;
                toPlayer.y = 0f;
                Vector3 dir = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : info.transform.forward;
                Vector3 stand = holder + dir * 1.1f;
                float yaw = Mathf.Atan2(holder.x - stand.x, holder.z - stand.z) * Mathf.Rad2Deg;
                return new AiTarget
                {
                    Id = id, Type = "exhibit", Name = string.IsNullOrEmpty(info.displayName) ? info.exhibitId : info.displayName,
                    Position = stand, YawDeg = yaw, Reachable = true, UpperFloor = stand.y > 6f, Exhibit = info
                };
            }
            DoorController[] doors = UnityEngine.Object.FindObjectsOfType<DoorController>();
            for (int i = 0; i < doors.Length; i++)
            {
                if (doors[i] == null) continue;
                if ("door_" + i != id) continue;
                return new AiTarget
                {
                    Id = id, Type = "door", Name = doors[i].gameObject.name,
                    Position = doors[i].transform.position, YawDeg = doors[i].transform.eulerAngles.y,
                    Reachable = true, UpperFloor = doors[i].transform.position.y > 6f, Door = doors[i]
                };
            }
            return null;
        }

        public void StartAiMove(AiTarget target, string traceId)
        {
            if (target == null || Controller == null) return;
            if (IsAiMoving) StopAiMove("replaced");
            IsAiMoving = true;
            LastMoveTraceId = traceId ?? NewTraceId();
            currentMoveTraceId = LastMoveTraceId;
            if (savedWalkSpeed < 0f) savedWalkSpeed = Controller.walkSpeed;
            Controller.walkSpeed = Mathf.Min(savedWalkSpeed > 0f ? savedWalkSpeed : 4f, 3.2f);
            currentRoute.Clear();
            BuildRoute(Controller.transform.position, target, currentRoute);
            moveRoutine = StartCoroutine(MoveRoutine(target, currentMoveTraceId));
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static bool IsStairEdge(int a, int b)
        {
            return (a == 8 && b == 9) || (a == 9 && b == 8);
        }

        static int NearestNavNode(Vector3 pos, bool upper)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < NavPositions.Length; i++)
            {
                bool nodeUpper = NavPositions[i].y > 6f;
                if (nodeUpper != upper) continue;
                float d = FlatDistance(pos, NavPositions[i]);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>
        /// 把目标解析成跨楼层标准动线：优先用物理可行走网格 A* 绕开真实碰撞体（地标/展柜/家具/墙体），
        /// 同层直达；1F/2F 之间经大台阶（走到台阶脚下 → 换层到二层平台）。网格失败时退回手工节点图。
        /// </summary>
        void BuildRoute(Vector3 start, AiTarget target, List<NavStep> route)
        {
            route.Clear();
            bool startUpper = start.y > 6f, targetUpper = target.Position.y > 6f;
            if (startUpper == targetUpper)
            {
                if (TryBuildGridRoute(start, target.Position, startUpper, route)) return;
            }
            else
            {
                Vector3 stairStart = startUpper ? NavPositions[9] : NavPositions[8];
                Vector3 stairDest = startUpper ? NavPositions[8] : NavPositions[9];
                List<NavStep> leg1 = new List<NavStep>();
                if (TryBuildGridRoute(start, stairStart, startUpper, leg1))
                {
                    route.AddRange(leg1);
                    route.Add(new NavStep { pos = stairDest, teleport = true, radius = 0.85f, label = startUpper ? "大台阶 → 一层" : "大台阶 → 二层" });
                    List<NavStep> leg2 = new List<NavStep>();
                    if (TryBuildGridRoute(stairDest, target.Position, targetUpper, leg2))
                    {
                        for (int i = 0; i < leg2.Count; i++)
                        {
                            if (i == 0 && route.Count > 0 && FlatDistance(route[route.Count - 1].pos, leg2[i].pos) < 0.6f) continue;
                            route.Add(leg2[i]);
                        }
                        return;
                    }
                }
            }
            BuildGraphFallbackRoute(start, target, route);
        }

        bool TryBuildGridRoute(Vector3 from, Vector3 to, bool upper, List<NavStep> outSteps)
        {
            outSteps.Clear();
            float minZ = upper ? GridMinZ2 : GridMinZ1;
            int rows = upper ? GridRows2 : GridRows1;
            int sx = Mathf.Clamp(Mathf.RoundToInt((from.x - GridMinX) / GridCell), 0, GridCols - 1);
            int sz = Mathf.Clamp(Mathf.RoundToInt((from.z - minZ) / GridCell), 0, rows - 1);
            int tx = Mathf.Clamp(Mathf.RoundToInt((to.x - GridMinX) / GridCell), 0, GridCols - 1);
            int tz = Mathf.Clamp(Mathf.RoundToInt((to.z - minZ) / GridCell), 0, rows - 1);
            int nSX, nSZ, nTX, nTZ;
            if (!FindNearestWalkableCell(sx, sz, upper, rows, out nSX, out nSZ)) return false;
            if (!FindNearestWalkableCell(tx, tz, upper, rows, out nTX, out nTZ)) return false;
            int startIdx = nSZ * GridCols + nSX, targetIdx = nTZ * GridCols + nTX;
            int total = rows * GridCols;
            float[] g = new float[total];
            float[] f = new float[total];
            int[] came = new int[total];
            bool[] closed = new bool[total];
            bool[] inOpen = new bool[total];
            for (int i = 0; i < total; i++) { g[i] = float.MaxValue; f[i] = float.MaxValue; came[i] = -1; }
            g[startIdx] = 0f;
            f[startIdx] = GridHeuristic(nSX, nSZ, nTX, nTZ);
            List<int> open = new List<int>(256);
            open.Add(startIdx);
            inOpen[startIdx] = true;
            bool found = startIdx == targetIdx;
            int guard = 0;
            while (open.Count > 0 && guard++ < total * 2)
            {
                int bi = 0;
                float bestF = f[open[0]];
                for (int i = 1; i < open.Count; i++)
                    if (f[open[i]] < bestF) { bestF = f[open[i]]; bi = i; }
                int cur = open[bi];
                open[bi] = open[open.Count - 1];
                open.RemoveAt(open.Count - 1);
                inOpen[cur] = false;
                if (closed[cur]) continue;
                closed[cur] = true;
                if (cur == targetIdx) { found = true; break; }
                int cx = cur % GridCols, cz = cur / GridCols;
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int nx = cx + dx, nz = cz + dz;
                        if (nx < 0 || nx >= GridCols || nz < 0 || nz >= rows) continue;
                        if (!GetGridWalkable(nx, nz, upper)) continue;
                        if (dx != 0 && dz != 0)
                        {
                            if (!GetGridWalkable(cx + dx, cz, upper) || !GetGridWalkable(cx, cz + dz, upper)) continue;
                        }
                        int ni = nz * GridCols + nx;
                        if (closed[ni]) continue;
                        float stepCost = (dx != 0 && dz != 0) ? 1.4142f : 1f;
                        float ng = g[cur] + stepCost;
                        if (ng < g[ni])
                        {
                            g[ni] = ng;
                            came[ni] = cur;
                            f[ni] = ng + GridHeuristic(nx, nz, nTX, nTZ);
                            if (!inOpen[ni]) { open.Add(ni); inOpen[ni] = true; }
                        }
                    }
                }
            }
            if (!found) return false;
            List<int> cells = new List<int>(128);
            int c = targetIdx;
            int backGuard = 0;
            while (c >= 0 && backGuard++ < total + 4)
            {
                cells.Add(c);
                if (c == startIdx) break;
                c = came[c];
            }
            if (cells[cells.Count - 1] != startIdx) return false;
            cells.Reverse();
            for (int i = 0; i < cells.Count; i++)
            {
                if (i > 0 && i < cells.Count - 1)
                {
                    int p = cells[i - 1], q = cells[i], r = cells[i + 1];
                    int dx1 = (q % GridCols) - (p % GridCols), dz1 = (q / GridCols) - (p / GridCols);
                    int dx2 = (r % GridCols) - (q % GridCols), dz2 = (r / GridCols) - (q / GridCols);
                    if (dx1 == dx2 && dz1 == dz2) continue;
                }
                int ix = cells[i] % GridCols, iz = cells[i] / GridCols;
                Vector3 wp = new Vector3(GridMinX + ix * GridCell, to.y, minZ + iz * GridCell);
                outSteps.Add(new NavStep { pos = wp, radius = 0.22f, label = "网格路径" });
            }
            Vector3 lastPos = outSteps.Count > 0 ? outSteps[outSteps.Count - 1].pos : from;
            if (FlatDistance(lastPos, to) > 0.30f)
                outSteps.Add(new NavStep { pos = to, radius = 0.70f, label = "目标点" });
            return outSteps.Count > 0;
        }

        static float GridHeuristic(int x, int z, int tx, int tz)
        {
            int dx = Mathf.Abs(x - tx), dz = Mathf.Abs(z - tz);
            return (dx + dz) + (1.4142f - 2f) * Mathf.Min(dx, dz);
        }

        bool FindNearestWalkableCell(int ix, int iz, bool upper, int rows, out int rx, out int rz)
        {
            for (int r = 0; r <= 4; r++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                        int x = ix + dx, z = iz + dz;
                        if (x < 0 || x >= GridCols || z < 0 || z >= rows) continue;
                        if (GetGridWalkable(x, z, upper)) { rx = x; rz = z; return true; }
                    }
                }
            }
            rx = ix; rz = iz;
            return false;
        }

        bool GetGridWalkable(int ix, int iz, bool upper)
        {
            if (ix < 0 || ix >= GridCols) return false;
            if (upper)
            {
                if (iz < 0 || iz >= GridRows2) return false;
                if (gridCache2 == null) gridCache2 = new sbyte[GridCols * GridRows2];
                int idx = iz * GridCols + ix;
                if (gridCache2[idx] == 0) gridCache2[idx] = ComputeGridWalkable(ix, iz, true) ? (sbyte)1 : (sbyte)-1;
                return gridCache2[idx] > 0;
            }
            if (iz < 0 || iz >= GridRows1) return false;
            if (gridCache1 == null) gridCache1 = new sbyte[GridCols * GridRows1];
            int idx1 = iz * GridCols + ix;
            if (gridCache1[idx1] == 0) gridCache1[idx1] = ComputeGridWalkable(ix, iz, false) ? (sbyte)1 : (sbyte)-1;
            return gridCache1[idx1] > 0;
        }

        bool ComputeGridWalkable(int ix, int iz, bool upper)
        {
            float x = GridMinX + ix * GridCell;
            float z = (upper ? GridMinZ2 : GridMinZ1) + iz * GridCell;
            float floorMin = upper ? 12.7f : -1.05f;
            float floorMax = upper ? 13.9f : 0.65f;
            float rayStart = upper ? 15.4f : 2.5f;
            int hitCount = Physics.RaycastNonAlloc(new Vector3(x, rayStart, z), Vector3.down, gridRayBuf, rayStart - floorMin, ~0, QueryTriggerInteraction.Ignore);
            float floorY = float.NaN;
            for (int i = 0; i < hitCount; i++)
            {
                Collider hc = gridRayBuf[i].collider;
                if (hc == null) continue;
                if (Controller != null && hc.transform.IsChildOf(Controller.transform)) continue;
                string hn = hc.name ?? string.Empty;
                if (hn.IndexOf("Stair", StringComparison.OrdinalIgnoreCase) >= 0 || hn.IndexOf("Soffit", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                float hy = gridRayBuf[i].point.y;
                if (hy < floorMin || hy > floorMax) continue;
                bool rampOrThreshold = hn.IndexOf("Threshold", StringComparison.OrdinalIgnoreCase) >= 0 || hn.IndexOf("Ramp", StringComparison.OrdinalIgnoreCase) >= 0;
                if (rampOrThreshold && hn.IndexOf("West", StringComparison.OrdinalIgnoreCase) >= 0) rampOrThreshold = false; // 西侧观景坡道为抬升台阶侧壁，不可从主厅直接迈上
                if (!rampOrThreshold)
                {
                    if (hn.IndexOf("Jamb", StringComparison.OrdinalIgnoreCase) >= 0 || hn.IndexOf("Pedestal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        hn.IndexOf("Hitbox", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    if (hc.bounds.size.y > 0.78f) continue; // 非地面薄板（台座/门框/楼梯/墙体）不作为地面
                }
                if (float.IsNaN(floorY) || hy > floorY) floorY = hy;
            }
            if (float.IsNaN(floorY)) return false;
            int overlap = Physics.OverlapCapsuleNonAlloc(
                new Vector3(x, floorY + 0.46f, z), new Vector3(x, floorY + 1.10f, z), 0.38f,
                gridOverlapBuf, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlap; i++)
            {
                Collider c = gridOverlapBuf[i];
                if (c == null) continue;
                if (Controller != null && c.transform.IsChildOf(Controller.transform)) continue;
                if (c.GetComponentInParent<DoorController>() != null) continue;
                return false;
            }
            return true;
        }

        static void BuildGraphFallbackRoute(Vector3 start, AiTarget target, List<NavStep> route)
        {
            route.Clear();
            int startNode = NearestNavNode(start, start.y > 6f);
            int targetNode = NearestNavNode(target.Position, target.Position.y > 6f);
            if (startNode < 0 || targetNode < 0)
            {
                route.Add(new NavStep { pos = target.Position });
                return;
            }
            int n = NavPositions.Length;
            float[] dist = new float[n];
            int[] prev = new int[n];
            bool[] used = new bool[n];
            for (int i = 0; i < n; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
            dist[startNode] = 0f;
            for (int iter = 0; iter < n; iter++)
            {
                int u = -1;
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                    if (!used[i] && dist[i] < best) { best = dist[i]; u = i; }
                if (u < 0) break;
                used[u] = true;
                if (u == targetNode) break;
                int[] edges = NavEdges[u];
                for (int e = 0; e < edges.Length; e++)
                {
                    int v = edges[e];
                    float w = FlatDistance(NavPositions[u], NavPositions[v]);
                    if (IsStairEdge(u, v)) w = Mathf.Max(w, 8f);
                    if (dist[u] + w < dist[v])
                    {
                        dist[v] = dist[u] + w;
                        prev[v] = u;
                    }
                }
            }
            List<int> nodes = new List<int>();
            int cur = targetNode;
            int guard = 0;
            while (cur >= 0 && guard++ < n + 2)
            {
                nodes.Add(cur);
                if (cur == startNode) break;
                cur = prev[cur];
            }
            if (nodes[nodes.Count - 1] != startNode) nodes.Clear();
            nodes.Reverse();
            for (int i = 0; i < nodes.Count; i++)
            {
                int id = nodes[i];
                Vector3 p = NavPositions[id];
                bool stair = i > 0 && IsStairEdge(nodes[i - 1], id);
                if (stair)
                {
                    route.Add(new NavStep { pos = p, teleport = true, label = id == 9 ? "大台阶 → 二层" : "大台阶 → 一层" });
                    continue;
                }
                if (route.Count == 0 || FlatDistance(route[route.Count - 1].pos, p) > 0.75f)
                    route.Add(new NavStep { pos = p });
            }
            Vector3 last = route.Count > 0 ? route[route.Count - 1].pos : start;
            if (route.Count == 0 || route[route.Count - 1].teleport || FlatDistance(last, target.Position) > 0.65f)
                route.Add(new NavStep { pos = target.Position });
        }

        IEnumerator MoveRoutine(AiTarget target, string traceId)
        {
            float startedAt = Time.unscaledTime;
            float lastProgressAt = startedAt;
            Vector3 lastPos = Controller != null ? Controller.transform.position : Vector3.zero;
            bool reached = false;
            string reason = "completed";
            float routeLength = 0f;
            for (int i = 0; i < currentRoute.Count; i++)
            {
                if (i > 0) routeLength += FlatDistance(currentRoute[i - 1].pos, currentRoute[i].pos);
                if (currentRoute[i].teleport) routeLength += 8f;
            }
            float timeoutSec = Mathf.Clamp(routeLength / 3.2f + 22f, 25f, 180f);
            int stepIndex = 0;
            while (Application.isPlaying)
            {
                if (Controller == null) { reason = "controller_missing"; break; }
                if (IsModalBlockingMovement)
                {
                    reason = "modal";
                    break;
                }
                if (Time.unscaledTime - startedAt > timeoutSec) { reason = "timeout"; break; }
                if (stepIndex >= currentRoute.Count) { reached = true; reason = "completed"; break; }
                NavStep step = currentRoute[stepIndex];
                Vector3 pos = Controller.transform.position;
                Vector3 to = step.pos - pos;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist <= Mathf.Max(0.25f, step.radius))
                {
                    if (step.teleport)
                    {
                        Vector3 dest = step.pos + new Vector3(0f, 0.06f, 0f);
                        Controller.Teleport(dest);
                        Controller.SetLook(Controller.CurrentYaw, 0f);
                        RecordEvent("move_route", "楼梯换层：" + (step.label ?? "大台阶"));
                        lastPos = dest;
                        lastProgressAt = Time.unscaledTime;
                        stepIndex++;
                        yield return null;
                        continue;
                    }
                    stepIndex++;
                    lastPos = pos;
                    lastProgressAt = Time.unscaledTime;
                    if (stepIndex >= currentRoute.Count) { reached = true; reason = "completed"; break; }
                    yield return null;
                    continue;
                }
                if (!InSafeBounds(pos)) { reason = "out_of_bounds"; break; }

                // 自动开启沿途关闭的门（复用 DoorController.Open，不瞬移/不穿墙）
                bool waitingDoor = false;
                DoorController[] doors = UnityEngine.Object.FindObjectsOfType<DoorController>();
                for (int i = 0; i < doors.Length; i++)
                {
                    DoorController door = doors[i];
                    if (door == null) continue;
                    Vector3 toDoor = door.transform.position - pos;
                    toDoor.y = 0f;
                    float dd = toDoor.magnitude;
                    if (dd > 2.8f || dd < 0.001f) continue;
                    if (Vector3.Dot(to.normalized, toDoor / dd) < 0.25f) continue;
                    if (!door.IsOpen)
                    {
                        if (!door.IsAnimating)
                        {
                            door.Open();
                            RecordEvent("tool_result", "自动开门 " + door.gameObject.name);
                        }
                        waitingDoor = true;
                    }
                }
                if (waitingDoor)
                {
                    lastPos = pos;
                    lastProgressAt = Time.unscaledTime;
                    yield return null;
                    continue;
                }

                // 被墙/栏杆等挡住时（连续 4 秒无位移）停止并报 MOVEMENT_BLOCKED
                if (Vector3.Distance(pos, lastPos) > 0.08f)
                {
                    lastPos = pos;
                    lastProgressAt = Time.unscaledTime;
                }
                else if (Time.unscaledTime - lastProgressAt > 4f)
                {
                    reason = "blocked";
                    break;
                }

                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                Controller.SetLook(yaw, 0f);
                bool xr = Router != null && Router.mode == InputMode.XR;
                Controller.Step(new Vector2(0f, 1f), Vector2.zero, Time.deltaTime, false, false, xr);
                yield return null;
            }
            bool wasMoving = IsAiMoving;
            IsAiMoving = false;
            moveRoutine = null;
            currentRoute.Clear();
            if (Controller != null)
            {
                Controller.Teleport(Controller.transform.position);
                if (reached && target != null) Controller.SetLook(target.YawDeg, 0f);
                if (savedWalkSpeed > 0f) { Controller.walkSpeed = savedWalkSpeed; savedWalkSpeed = -1f; }
            }
            currentMoveTraceId = string.Empty;
            if (reached)
            {
                RecordEvent("move_completed", "已到达「" + target.Name + "」");
                if (Ui != null) Ui.AddMessage("assistant", "已到达「" + target.Name + "」。");
            }
            else if (wasMoving)
            {
                RecordEvent("interrupt", "移动结束: " + reason);
                if (reason == "blocked" || reason == "timeout" || reason == "out_of_bounds" || reason == "controller_missing")
                    RecordError(AiErrorCodes.MovementBlocked, "移动结束：" + reason);
                if (Ui != null && reason != "replaced" && reason != "stop_move" && reason != "destroy")
                    Ui.AddMessage("system", reason == "modal" ? "打开面板/菜单，已停止移动。" : (reason == "blocked" ? "前方受阻，已停止移动。" : (reason == "timeout" ? "移动超时，已停止。" : "移动已停止（" + reason + "）。")));
            }
        }

        /// <summary>立即取消 AI 移动/待执行移动确认；不清面板/音频；返回是否取消了某些内容。</summary>
        public bool StopAiMove(string reason)
        {
            bool stopped = false;
            if (VoiceMotion == null) VoiceMotion = VoiceMotionController.Instance != null ? VoiceMotionController.Instance : UnityEngine.Object.FindObjectOfType<VoiceMotionController>();
            if (VoiceMotion != null && VoiceMotion.IsMoving)
            {
                if (VoiceMotion.Stop(reason ?? "stop_move")) stopped = true;
            }
            if (IsAiMoving)
            {
                stopped = true;
                if (moveRoutine != null) StopCoroutine(moveRoutine);
                moveRoutine = null;
                currentRoute.Clear();
                IsAiMoving = false;
                currentMoveTraceId = string.Empty;
                if (Controller != null)
                {
                    Controller.Teleport(Controller.transform.position);
                    if (savedWalkSpeed > 0f) { Controller.walkSpeed = savedWalkSpeed; savedWalkSpeed = -1f; }
                }
                LastMoveTraceId = LastMoveTraceId ?? string.Empty;
                RecordEvent("interrupt", "移动取消: " + (reason ?? "stop_move"));
                if (Ui != null && reason != "teleport_to" && reason != "destroy" && reason != "replaced")
                    Ui.AddMessage("system", "已停止移动，保留当前位置。");
            }
            if (pending != null && (pending.ToolName == "move_to" || pending.ToolName == "teleport_to"))
            {
                pending = null;
                stopped = true;
                if (Ui != null) Ui.SetPending(string.Empty, false);
                RecordEvent("interrupt", "取消待确认移动计划: " + reason);
            }
            return stopped;
        }

        // ------------------------------------------------------------------ 高亮/隐藏
        public void HighlightExhibit(ExhibitInfo info, float durationSec)
        {
            ClearHighlight();
            if (info == null) return;
            Transform model = info.transform.Find("Model");
            Renderer[] renderers = model != null ? model.GetComponentsInChildren<Renderer>(true) : info.GetComponentsInChildren<Renderer>(true);
            if (highlightBlock == null) highlightBlock = new MaterialPropertyBlock();
            Color highlightColor = new Color(1f, 0.72f, 0.28f, 1f);
            Color tint = Color.Lerp(Color.white, highlightColor, 0.06f);
            Color emissive = highlightColor * 0.45f;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                highlightBlock.Clear();
                r.GetPropertyBlock(highlightBlock);
                highlightBlock.SetColor("baseColorFactor", tint);
                highlightBlock.SetColor("emissiveFactor", emissive);
                highlightBlock.SetColor("_Color", tint);
                highlightBlock.SetColor("_EmissionColor", emissive);
                r.SetPropertyBlock(highlightBlock);
            }
            highlight = new HighlightState { renderers = renderers, restoreAt = Time.unscaledTime + Mathf.Clamp(durationSec, 1f, 10f), exhibitId = info.exhibitId };
            RecordEvent("tool_result", "高亮展品 " + info.exhibitId);
        }

        void TickHighlightTimer()
        {
            if (highlight != null && Time.unscaledTime >= highlight.restoreAt) ClearHighlight();
        }

        void ClearHighlight()
        {
            if (highlight != null && highlight.renderers != null)
            {
                for (int i = 0; i < highlight.renderers.Length; i++)
                    if (highlight.renderers[i] != null) highlight.renderers[i].SetPropertyBlock(null);
            }
            highlight = null;
        }

        public bool HideExhibit(ExhibitInfo info, float durationSec)
        {
            if (info == null || info.gameObject == null) return false;
            if (info.gameObject.name.StartsWith("_AiGuideProxy")) return false;
            string id = info.exhibitId;
            Transform model = info.transform.Find("Model");
            if (model == null) return false;
            HiddenState state;
            if (hidden.TryGetValue(id, out state))
            {
                state.restoreAt = Time.unscaledTime + Mathf.Clamp(durationSec, 1f, 30f);
            }
            else
            {
                state = new HiddenState { info = info, model = model, originalActive = model.gameObject.activeSelf, restoreAt = Time.unscaledTime + Mathf.Clamp(durationSec, 1f, 30f) };
                hidden[id] = state;
            }
            model.gameObject.SetActive(false);
            RecordEvent("tool_result", "临时隐藏展品 " + id);
            return true;
        }

        public bool ShowExhibit(ExhibitInfo info)
        {
            if (info == null || info.gameObject == null) return false;
            HiddenState state;
            if (!hidden.TryGetValue(info.exhibitId, out state)) return false;
            hidden.Remove(info.exhibitId);
            if (state.model != null) state.model.gameObject.SetActive(state.originalActive);
            RecordEvent("tool_result", "恢复展品显示 " + info.exhibitId);
            return true;
        }

        void TickHiddenTimers()
        {
            if (hidden.Count == 0) return;
            List<string> due = null;
            foreach (var kv in hidden)
            {
                if (Time.unscaledTime >= kv.Value.restoreAt)
                {
                    if (due == null) due = new List<string>();
                    due.Add(kv.Key);
                }
            }
            if (due == null) return;
            for (int i = 0; i < due.Count; i++)
            {
                HiddenState st;
                if (!hidden.TryGetValue(due[i], out st)) continue;
                hidden.Remove(due[i]);
                if (st.model != null) st.model.gameObject.SetActive(st.originalActive);
                RecordEvent("hide_restored", "超时自动恢复展品 " + due[i]);
            }
        }

        void RestoreAllHidden(string reason)
        {
            foreach (var kv in hidden)
            {
                if (kv.Value != null && kv.Value.model != null) kv.Value.model.gameObject.SetActive(kv.Value.originalActive);
            }
            if (hidden.Count > 0) RecordEvent("hide_restored", "恢复全部隐藏展品: " + reason);
            hidden.Clear();
        }

        public bool IsExhibitHidden(string id) { return !string.IsNullOrEmpty(id) && hidden.ContainsKey(id); }
        public int HiddenCount { get { return hidden.Count; } }

        // ------------------------------------------------------------------ 工具实现：UI/菜单/灯光/导览/动画/便签
        public AiToolResult HandleSetUi(string panelName, string action, string exhibitId)
        {
            EnsureRefs();
            if (string.IsNullOrEmpty(panelName) || string.IsNullOrEmpty(action))
                return AiToolResult.Error(AiErrorCodes.InvalidArgument, "panel/action 不能为空");
            string previous = DescribeUiState(panelName);
            if (panelName == "ai_panel")
            {
                bool wantOpen = action == "open" || (action == "toggle" && !isPanelOpen);
                if (action == "open" || action == "toggle" || action == "close")
                {
                    AiToolResult r;
                    if (wantOpen)
                    {
                        if (Inspect != null && Inspect.IsInspecting) return AiToolResult.Error(AiErrorCodes.UiBlocked, "放大观察中不可打开 AI 面板");
                        if (VrSceneMenu.IsOpen) return AiToolResult.Error(AiErrorCodes.UiBlocked, "场景菜单开启中不可打开 AI 面板");
                        bool ok = OpenPanel();
                        r = ok ? AiToolResult.Success("已打开 AI 助手面板。") : AiToolResult.Error(AiErrorCodes.UiActionFailed, "打开 AI 面板失败");
                    }
                    else
                    {
                        ClosePanel();
                        r = AiToolResult.Success("已关闭 AI 助手面板。");
                    }
                    r.Data["panel"] = panelName; r.Data["action"] = action; r.Data["previous_state"] = previous;
                    r.AuditFields["panel"] = panelName; r.AuditFields["action"] = action; r.AuditFields["exhibit_id"] = exhibitId ?? string.Empty; r.AuditFields["previous_state"] = previous;
                    return r;
                }
                return AiToolResult.Error(AiErrorCodes.InvalidArgument, "action 非法");
            }
            if (panelName == "scene_menu") return HandleOpenMenu(action == "close" ? "close" : "open");
            if (panelName == "open_menu") return HandleOpenMenu(action);

            if (panelName == "info_panel")
            {
                bool wantOpen = action == "open" || (action == "toggle" && (Panel == null || !Panel.IsShown));
                ExhibitInfo info = ResolveInfoForUi(exhibitId);
                if (wantOpen && info == null) return AiToolResult.Error(AiErrorCodes.ExhibitNotFound, "需要指定已加载展品 exhibit_id");
                if (wantOpen && Inspect != null && Inspect.IsInspecting) return AiToolResult.Error(AiErrorCodes.UiBlocked, "放大观察中不可打开信息面板");
                if (wantOpen && VrSceneMenu.IsOpen) return AiToolResult.Error(AiErrorCodes.UiBlocked, "场景菜单开启中不可打开信息面板");
                if (wantOpen)
                {
                    if (Panel == null) return AiToolResult.Error(AiErrorCodes.UiBlocked, "信息面板不可用");
                    ClosePanel(); // 单模态：打开信息面板前收起 AI 面板（对话历史保留）
                    Panel.Show(info);
                }
                else if (Panel != null) Panel.Hide();
                string openReply = "已打开信息面板。";
                if (info != null)
                {
                    string nm = string.IsNullOrEmpty(info.displayName) ? AiMainCatalog.GetName(info.exhibitId) : info.displayName;
                    string meta = string.Empty;
                    if (!string.IsNullOrEmpty(info.era) && !string.IsNullOrEmpty(info.category)) meta = info.era + " · " + info.category;
                    else if (!string.IsNullOrEmpty(info.era)) meta = info.era;
                    else if (!string.IsNullOrEmpty(info.category)) meta = info.category;
                    string desc = (info.description ?? string.Empty).Trim();
                    if (desc.Length > 180) desc = desc.Substring(0, 179) + "…";
                    openReply = "已打开信息面板。「" + nm + "」" + (string.IsNullOrEmpty(meta) ? "" : "（" + meta + "）") +
                                (string.IsNullOrEmpty(desc) ? "。" : "：" + desc);
                }
                AiToolResult r = AiToolResult.Success(wantOpen ? openReply : "已关闭信息面板。");
                r.Data["panel"] = panelName; r.Data["action"] = action; r.Data["previous_state"] = previous;
                r.AuditFields["panel"] = panelName; r.AuditFields["action"] = action; r.AuditFields["exhibit_id"] = exhibitId ?? string.Empty; r.AuditFields["previous_state"] = previous;
                return r;
            }
            if (panelName == "guide_panel")
            {
                bool wantOpen = action == "open" || (action == "toggle" && (Panel == null || !Panel.IsShown));
                ExhibitInfo info = ResolveInfoForUi(exhibitId);
                if (info == null && AudioGuide != null && AudioGuide.IsAttached) info = ResolveInfoForUi(AudioGuide.ActiveExhibitId);
                if (wantOpen && info == null) return AiToolResult.Error(AiErrorCodes.ExhibitNotFound, "没有可显示的导览面板/展品");
                if (wantOpen && Inspect != null && Inspect.IsInspecting) return AiToolResult.Error(AiErrorCodes.UiBlocked, "放大观察中不可打开导览面板");
                if (wantOpen)
                {
                    if (Panel == null) return AiToolResult.Error(AiErrorCodes.UiBlocked, "信息面板不可用");
                    ClosePanel(); // 单模态：打开导览面板前收起 AI 面板（对话历史保留）
                    if (!Panel.IsShown) Panel.Show(info);
                }
                else if (Panel != null) Panel.Hide();
                AiToolResult r = AiToolResult.Success(wantOpen ? "已打开导览面板。" : "已关闭导览面板。");
                r.Data["panel"] = panelName; r.Data["action"] = action; r.Data["previous_state"] = previous;
                r.AuditFields["panel"] = panelName; r.AuditFields["action"] = action; r.AuditFields["exhibit_id"] = exhibitId ?? string.Empty; r.AuditFields["previous_state"] = previous;
                return r;
            }
            if (panelName == "inspect")
            {
                if (Inspect == null) return AiToolResult.Error(AiErrorCodes.UiBlocked, "放大观察控制器不可用");
                bool wantOpen = action == "open" || (action == "toggle" && !Inspect.IsInspecting);
                if (wantOpen)
                {
                    if (VrSceneMenu.IsOpen) return AiToolResult.Error(AiErrorCodes.UiBlocked, "场景菜单开启中不可进入放大观察");
                    ExhibitInfo info = ResolveInfoForUi(exhibitId);
                    if (info == null && Panel != null && Panel.IsShown) info = Panel.CurrentInfo;
                    if (info == null && Inspect.IsInspecting) info = Inspect.CurrentInfo;
                    if (info == null || info.gameObject.name.StartsWith("_AiGuideProxy")) return AiToolResult.Error(AiErrorCodes.ExhibitNotFound, "放大观察需要已加载展品");
                    if (!Inspect.IsInspecting) Inspect.Begin(info);
                }
                else
                {
                    if (Inspect.IsInspecting) Inspect.End();
                }
                AiToolResult r = AiToolResult.Success(wantOpen ? "已进入放大观察。" : "已退出放大观察。");
                r.Data["panel"] = panelName; r.Data["action"] = action; r.Data["previous_state"] = previous;
                r.AuditFields["panel"] = panelName; r.AuditFields["action"] = action; r.AuditFields["exhibit_id"] = exhibitId ?? string.Empty; r.AuditFields["previous_state"] = previous;
                return r;
            }
            return AiToolResult.Error(AiErrorCodes.InvalidArgument, "未知面板：" + panelName);
        }

        ExhibitInfo ResolveInfoForUi(string exhibitId)
        {
            if (string.IsNullOrEmpty(exhibitId)) return null;
            ExhibitInfo live = FindLiveExhibit(exhibitId);
            if (live != null) return live;
            if (AiMainCatalog.IsMain(exhibitId)) return GetGuideProxy(exhibitId);
            return null;
        }

        string DescribeUiState(string panelName)
        {
            if (panelName == "ai_panel") return isPanelOpen ? "open" : "closed";
            if (panelName == "info_panel" || panelName == "guide_panel") return Panel != null && Panel.IsShown ? "open" : "closed";
            if (panelName == "inspect") return Inspect != null && Inspect.IsInspecting ? "active" : "idle";
            if (panelName == "scene_menu" || panelName == "open_menu") return VrSceneMenu.IsOpen ? "open" : "closed";
            return "unknown";
        }

        public AiToolResult HandleOpenMenu(string action)
        {
            EnsureRefs();
            if (action != "open" && action != "close") return AiToolResult.Error(AiErrorCodes.InvalidArgument, "action 必须为 open/close");
            if (Inspect != null && Inspect.IsInspecting) return AiToolResult.Error(AiErrorCodes.MenuBlocked, "放大观察中不可打开场景菜单");
            if (isPanelOpen) return AiToolResult.Error(AiErrorCodes.MenuBlocked, "AI 面板打开中不可打开场景菜单（单模态）");
            if (SceneMenu == null) return AiToolResult.Error(AiErrorCodes.MenuUnavailable, "VrSceneMenu 不可用");
            if (Router == null || !Router.IsXrMode) return AiToolResult.Error(AiErrorCodes.MenuUnavailable, "桌面端不显示 VR 场景菜单");
            bool wasOpen = VrSceneMenu.IsOpen;
            bool ok = true;
            string msg;
            if (action == "open")
            {
                if (!wasOpen)
                {
                    if (Hud == null || Hud.HotspotCount == 0) { return AiToolResult.Error(AiErrorCodes.MenuActionFailed, "没有可用导览点"); }
                    SceneMenu.Open();
                }
                ok = VrSceneMenu.IsOpen;
                msg = ok ? "已打开场景导览菜单。" : "打开场景菜单失败。";
            }
            else
            {
                if (wasOpen) SceneMenu.Close(true);
                ok = !VrSceneMenu.IsOpen;
                msg = ok ? "已关闭场景导览菜单。" : "关闭场景菜单失败。";
            }
            if (!ok) return AiToolResult.Error(AiErrorCodes.MenuActionFailed, msg);
            AiToolResult r = AiToolResult.Success(msg);
            r.Data["action"] = action; r.Data["was_open"] = wasOpen;
            r.AuditFields["action"] = action; r.AuditFields["was_open"] = wasOpen;
            return r;
        }

        public AiToolResult HandleSetLight(string preset, double? brightness)
        {
            EnsureRefs();
            if (Lighting == null) return AiToolResult.Error(AiErrorCodes.LightingUnavailable, "ExhibitLighting 不可用");
            string prev = LightingPreset;
            if (!string.IsNullOrEmpty(preset)) LightingPreset = preset;
            if (brightness.HasValue) Brightness = Mathf.Clamp((float)brightness.Value, 0.5f, 1.2f);
            Lighting.SetAiPreset(LightingPreset, Brightness);
            AiToolResult r = AiToolResult.Success("灯光预设：" + LightingPreset + "，亮度 " + Brightness.ToString("0.0", CultureInfo.InvariantCulture) + "。");
            r.Data["preset"] = LightingPreset; r.Data["brightness"] = Math.Round((double)Brightness, 2);
            r.AuditFields["preset"] = LightingPreset; r.AuditFields["brightness"] = Math.Round((double)Brightness, 2); r.AuditFields["previous_preset"] = prev;
            RecordEvent("tool_result", "灯光切换 " + LightingPreset);
            return r;
        }

        public AiToolResult HandleSetEnvironment(string preset)
        {
            EnsureRefs();
            if (Lighting == null) return AiToolResult.Error(AiErrorCodes.EnvironmentUnavailable, "环境控制不可用");
            string prev = EnvironmentPreset;
            string lightPreset; float bright;
            if (preset == "museum_day") { lightPreset = "bright"; bright = 1.1f; }
            else if (preset == "museum_evening") { lightPreset = "dim"; bright = 0.75f; }
            else { preset = "default"; lightPreset = "default"; bright = 1.0f; }
            EnvironmentPreset = preset;
            LightingPreset = lightPreset;
            Brightness = bright;
            Lighting.SetAiPreset(lightPreset, bright);
            AiToolResult r = AiToolResult.Success("环境预设：" + preset + "。");
            r.Data["preset"] = preset; r.Data["lighting_preset"] = lightPreset; r.Data["brightness"] = Math.Round((double)bright, 2);
            r.AuditFields["preset"] = preset; r.AuditFields["previous_preset"] = prev;
            RecordEvent("tool_result", "环境切换 " + preset);
            return r;
        }

        ExhibitInfo GetGuideProxy(string id)
        {
            ExhibitInfo existing;
            if (guideProxies.TryGetValue(id, out existing) && existing != null) return existing;
            GameObject go = new GameObject("_AiGuideProxy_" + id);
            // 保持 active（AudioGuide.Update 会对失活对象执行 Detach）；放在场景外远处，
            // 无 Renderer/Collider/Model，所有快照/查找/交互扫描均跳过 `_AiGuideProxy`。
            go.transform.position = new Vector3(0f, -200f, 0f);
            ExhibitInfo info = go.AddComponent<ExhibitInfo>();
            info.exhibitId = id;
            info.displayName = AiMainCatalog.GetName(id);
            info.description = string.Empty;
            info.era = string.Empty;
            info.category = string.Empty;
            info.manifestVersion = 8;
            info.displayIndex = 0;
            info.displayTotal = 32;
            info.isExtended = false;
            guideProxies[id] = info;
            return info;
        }

        /// <summary>云端 swap_exhibit 工具入口：next/prev/restore/set/batch（set 支持展品 id 或名称；batch 支持 preset_id 或预设主题名）。</summary>
        public AiToolResult HandleSwapExhibit(string action, string exhibitId, string presetId = null)
        {
            EnsureRefs();
            ExhibitSwapController swap = ExhibitSwapController.Instance;
            if (swap == null) swap = ExhibitSwapController.EnsureExists();
            if (swap == null) return AiToolResult.Error(AiErrorCodes.InvalidArgument, "自由换展模块不可用，请确认场景已加载 ExhibitSwapController。");
            string act = string.IsNullOrEmpty(action) ? "next" : action.Trim().ToLowerInvariant();
            if (act == "preset") act = "batch";
            bool ok;
            string message = swap.HandleAiTool(act, exhibitId, out ok, presetId);
            AiToolResult r = ok ? AiToolResult.Success(message) : AiToolResult.Error(AiErrorCodes.InvalidArgument, message);
            r.Data["action"] = act;
            if (!string.IsNullOrEmpty(exhibitId)) r.Data["exhibit_id"] = exhibitId;
            if (!string.IsNullOrEmpty(presetId)) r.Data["preset_id"] = presetId;
            r.AuditFields["action"] = act;
            if (!string.IsNullOrEmpty(exhibitId)) r.AuditFields["exhibit_id"] = exhibitId;
            if (!string.IsNullOrEmpty(presetId)) r.AuditFields["preset_id"] = presetId;
            return r;
        }

        public AiToolResult HandlePlayGuide(string exhibitId, string action)
        {
            EnsureRefs();
            if ((action == "play" || action == "replay" || action == "resume") && !GameSettingsController.IsFeatureEnabled("guide"))
                return AiToolResult.Error(AiErrorCodes.GuideActionBlocked, "语音导览已在设置中关闭（F3 可重新开启）");
            if (string.IsNullOrEmpty(exhibitId) || string.IsNullOrEmpty(action))
                return AiToolResult.Error(AiErrorCodes.InvalidArgument, "exhibit_id/action 不能为空");
            ExhibitInfo live = FindLiveExhibit(exhibitId);
            if (!AiMainCatalog.IsMain(exhibitId) || (live != null && live.isExtended) || AiMainCatalog.IsExtended(exhibitId))
                return AiToolResult.Error(AiErrorCodes.ExhibitNotMain, "只允许 32 件主展品语音导览；该展品无语音入口：" + exhibitId);
            if (AudioGuide == null)
            {
                AudioGuide = UnityEngine.Object.FindObjectOfType<ExhibitAudioGuide>();
                if (AudioGuide == null) return AiToolResult.Error(AiErrorCodes.AudioNotAvailable, "语音导览组件不可用");
            }
            ExhibitInfo info = live != null ? live : GetGuideProxy(exhibitId);
            string prevState = GuideStateName(AudioGuide);
            if (action == "play" || action == "replay")
            {
                StopSimulatedTts("guide_" + action);
                ClosePanel(); // 单模态：打开信息面板前收起 AI 面板（UI 历史仍保留）
                if (Panel != null)
                {
                    if (Panel.IsShown && Panel.CurrentInfo != info) Panel.Hide();
                    if (!Panel.IsShown) Panel.Show(info);
                    else if (AudioGuide.ActiveExhibitId != exhibitId) AudioGuide.Attach(info);
                }
                else if (AudioGuide.ActiveExhibitId != exhibitId) AudioGuide.Attach(info);
                if (AudioGuide.HasError) return AiToolResult.Error(AiErrorCodes.AudioNotAvailable, "音频索引/文件不可用");
                if (action == "replay" && AudioGuide.ActiveExhibitId == exhibitId && AudioGuide.CatalogReady && !AudioGuide.IsLoading)
                {
                    AudioGuide.Replay();
                }
                else if (!AudioGuide.IsPlaying && !AudioGuide.IsLoading)
                {
                    if (AudioGuide.CatalogReady) AudioGuide.TogglePlay();
                    else StartCoroutine(EnsureGuidePlayRoutine(info, 8f));
                }
                AiToolResult r = AiToolResult.Success("正在播放「" + AiMainCatalog.GetName(exhibitId) + "」导览。");
                r.Data["exhibit_id"] = exhibitId; r.Data["action"] = action;
                r.Data["state"] = GuideStateName(AudioGuide);
                r.Data["fact_line"] = AudioGuide.FactLine;
                r.Data["title"] = AiMainCatalog.GetName(exhibitId);
                r.AuditFields["exhibit_id"] = exhibitId; r.AuditFields["action"] = action;
                r.AuditFields["previous_guide_state"] = prevState; r.AuditFields["result_state"] = GuideStateName(AudioGuide);
                taskStepIndex = Mathf.Max(taskStepIndex, 2);
                RecordEvent("tool_result", "播放导览 " + exhibitId);
                return r;
            }
            if (action == "pause")
            {
                if (AudioGuide.ActiveExhibitId != exhibitId) return AiToolResult.Error(AiErrorCodes.GuideActionBlocked, "当前未绑定该展品导览");
                if (AudioGuide.IsPlaying) AudioGuide.TogglePlay();
                AiToolResult r = AiToolResult.Success("已暂停「" + AiMainCatalog.GetName(exhibitId) + "」导览。");
                r.Data["exhibit_id"] = exhibitId; r.Data["action"] = action; r.Data["state"] = GuideStateName(AudioGuide);
                r.Data["fact_line"] = AudioGuide.FactLine; r.Data["title"] = AiMainCatalog.GetName(exhibitId);
                r.AuditFields["exhibit_id"] = exhibitId; r.AuditFields["action"] = action;
                r.AuditFields["previous_guide_state"] = prevState; r.AuditFields["result_state"] = GuideStateName(AudioGuide);
                return r;
            }
            if (action == "resume")
            {
                if (AudioGuide.ActiveExhibitId != exhibitId) return AiToolResult.Error(AiErrorCodes.GuideActionBlocked, "当前未绑定该展品导览");
                if (AudioGuide.HasError) return AiToolResult.Error(AiErrorCodes.AudioNotAvailable, "音频不可用");
                if (AudioGuide.IsPaused || (!AudioGuide.IsPlaying && !AudioGuide.IsLoading)) AudioGuide.TogglePlay();
                AiToolResult r = AiToolResult.Success("继续播放「" + AiMainCatalog.GetName(exhibitId) + "」导览。");
                r.Data["exhibit_id"] = exhibitId; r.Data["action"] = action; r.Data["state"] = GuideStateName(AudioGuide);
                r.AuditFields["exhibit_id"] = exhibitId; r.AuditFields["action"] = action;
                r.AuditFields["previous_guide_state"] = prevState; r.AuditFields["result_state"] = GuideStateName(AudioGuide);
                return r;
            }
            if (action == "stop")
            {
                if (AudioGuide.IsAttached && AudioGuide.ActiveExhibitId == exhibitId)
                {
                    AudioGuide.Detach("ai-stop");
                    if (Panel != null && Panel.IsShown && Panel.CurrentInfo != null && Panel.CurrentInfo.exhibitId == exhibitId) Panel.Hide();
                }
                AiToolResult r = AiToolResult.Success("已停止「" + AiMainCatalog.GetName(exhibitId) + "」导览。");
                r.Data["exhibit_id"] = exhibitId; r.Data["action"] = action; r.Data["state"] = GuideStateName(AudioGuide);
                r.AuditFields["exhibit_id"] = exhibitId; r.AuditFields["action"] = action;
                r.AuditFields["previous_guide_state"] = prevState; r.AuditFields["result_state"] = GuideStateName(AudioGuide);
                RecordEvent("tool_result", "停止导览 " + exhibitId);
                return r;
            }
            return AiToolResult.Error(AiErrorCodes.InvalidArgument, "未知导览动作：" + action);
        }

        IEnumerator EnsureGuidePlayRoutine(ExhibitInfo info, float timeoutSec)
        {
            float started = Time.unscaledTime;
            while (AudioGuide != null && !AudioGuide.CatalogReady && !AudioGuide.CatalogFailed && Time.unscaledTime - started < timeoutSec)
                yield return null;
            if (AudioGuide != null && AudioGuide.IsAttached && AudioGuide.ActiveExhibitId == info.exhibitId)
            {
                if (AudioGuide.CatalogFailed || AudioGuide.HasError)
                {
                    RecordError(AiErrorCodes.AudioNotAvailable, "语音索引加载失败");
                    if (Ui != null) Ui.AddMessage("assistant", "[AUDIO_NOT_AVAILABLE] 音频不可用，可继续查看 3D 与文字资料。");
                }
                else if (!AudioGuide.IsPlaying && !AudioGuide.IsPaused && !AudioGuide.IsLoading)
                {
                    AudioGuide.TogglePlay();
                }
            }
        }

        static string GuideStateName(ExhibitAudioGuide guide)
        {
            if (guide == null || !guide.IsAttached) return "idle";
            if (guide.IsLoading) return "loading";
            if (guide.HasError) return "error";
            if (guide.IsPlaying) return "playing";
            if (guide.IsPaused) return "paused";
            if (!guide.HasEntry) return "unavailable";
            return "idle";
        }

        void StopSimulatedTts(string reason)
        {
            if (Voice != null) Voice.StopSpeaking(reason);
            if (simulatedTtsActive)
            {
                simulatedTtsActive = false;
                if (Audit != null) Audit.LogEvent("tts_state", new Dictionary<string, object> { { "state", "stopped" }, { "reason", reason } });
            }
        }

        public AiToolResult HandleTriggerAnimation(string animationId, string exhibitId)
        {
            EnsureRefs();
            if (animationId == "disassembly_reset")
                return AiToolResult.Error(AiErrorCodes.AnimationUnavailable, "T12 实时拆解 UI 入口尚未修复，拆解复位不可用");
            if (Inspect == null || !Inspect.IsInspecting)
                return AiToolResult.Error(AiErrorCodes.AnimationUnavailable, "当前没有进行中的放大观察");
            if (!string.IsNullOrEmpty(exhibitId) && (Inspect.CurrentInfo == null || Inspect.CurrentInfo.exhibitId != exhibitId))
                return AiToolResult.Error(AiErrorCodes.TargetNotActive, "目标不是当前放大观察的展品");
            bool applied = false;
            if (animationId == "inspect_reset") { Inspect.ResetView(); applied = true; }
            else if (animationId == "inspect_auto_rotate_toggle") { Inspect.ToggleInspectAutoRotate(); applied = true; }
            if (!applied) return AiToolResult.Error(AiErrorCodes.InvalidArgument, "animation_id 非法");
            AiToolResult r = AiToolResult.Success(animationId == "inspect_reset" ? "已复位观察视角。" : ("自动旋转：" + (Inspect.InspectAutoRotate ? "开" : "关")));
            r.Data["animation_id"] = animationId;
            r.Data["applied"] = true;
            r.Data["auto_rotate"] = Inspect.InspectAutoRotate;
            r.AuditFields["animation_id"] = animationId;
            r.AuditFields["exhibit_id"] = exhibitId ?? string.Empty;
            r.AuditFields["applied"] = true;
            return r;
        }

        public AiToolResult HandleSaveNote(string text, string anchorType, string anchorId)
        {
            text = text != null ? text.Trim() : string.Empty;
            if (text.Length < 1 || text.Length > 500) return AiToolResult.Error(AiErrorCodes.InvalidArgument, "便签文本去除首尾空白后须为 1–500 字");
            string anchor = string.IsNullOrEmpty(anchorType) ? "session" : anchorType;
            if (anchor != "exhibit" && anchor != "position" && anchor != "session")
                return AiToolResult.Error(AiErrorCodes.InvalidArgument, "anchor_type 非法");
            if (anchor == "exhibit")
            {
                if (string.IsNullOrEmpty(anchorId) || (FindLiveExhibit(anchorId) == null && !AiMainCatalog.IsKnown(anchorId)))
                    return AiToolResult.Error(AiErrorCodes.InvalidArgument, "anchor_id 展品不存在");
            }
            if (notesCount >= 50) return AiToolResult.Error(AiErrorCodes.NoteLimitReached, "单会话便签已达上限 50 条");
            string noteId = "note_" + (notesCount + 1).ToString(CultureInfo.InvariantCulture);
            var entry = new Dictionary<string, object>
            {
                { "ts", AiAuditLogger.UtcNowIso() },
                { "session_id", SessionId },
                { "note_id", noteId },
                { "text", text },
                { "anchor_type", anchor },
                { "anchor_id", anchorId ?? string.Empty }
            };
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "ai_notes");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "notes.jsonl"), AiJson.Serialize(entry) + "\n", new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                return AiToolResult.Error(AiErrorCodes.SaveFailed, "本地保存失败：" + ex.Message);
            }
            notesCount++;
            string anchorLabel = anchor == "session" ? string.Empty : ("（" + anchor + (string.IsNullOrEmpty(anchorId) ? string.Empty : ":" + anchorId) + "）");
            sessionNoteSummaries.Add(noteId + " " + anchorLabel + text);
            AiToolResult r = AiToolResult.Success("已保存本地便签 " + noteId + "（" + text.Length + " 字）。");
            r.Data["note_id"] = noteId;
            r.Data["anchor_type"] = anchor;
            r.Data["anchor_id"] = anchorId ?? string.Empty;
            r.Data["text_length"] = text.Length;
            r.AuditFields["note_id"] = noteId;
            r.AuditFields["anchor_type"] = anchor;
            r.AuditFields["anchor_id"] = anchorId ?? string.Empty;
            r.AuditFields["text_length"] = text.Length;
            RecordEvent("tool_result", "保存便签 " + noteId);
            return r;
        }

        string BuildGuideListReply()
        {
            if (AiMainCatalog.MainCount == 0) return "当前没有可用的离线导览。";
            StringBuilder sb = new StringBuilder();
            sb.Append("离线导览共 ").Append(AiMainCatalog.MainCount).Append(" 件主展品可听，例如：");
            int shown = 0;
            foreach (KeyValuePair<string, string> kv in AiMainCatalog.MainItems)
            {
                if (shown >= 6) break;
                if (shown > 0) sb.Append("、");
                sb.Append(kv.Value);
                shown++;
            }
            sb.Append("等。说“播放展品名导览”即可收听（如：播放羽人竞渡纹铜钺导览）。");
            return sb.ToString();
        }

        string BuildNearbyExhibitsReply()
        {
            EnsureRefs();
            Vector3 player = PlayerPosition;
            ExhibitInfo[] all = UnityEngine.Object.FindObjectsOfType<ExhibitInfo>();
            var loaded = new List<ExhibitInfo>();
            for (int i = 0; i < all.Length; i++)
            {
                ExhibitInfo info = all[i];
                if (info == null || !info.gameObject.activeInHierarchy || string.IsNullOrEmpty(info.exhibitId)) continue;
                loaded.Add(info);
            }
            if (loaded.Count == 0) return "当前展厅里没有已加载的展品。可以先说“去大厅”或按展区批次加载展品。";
            loaded.Sort(delegate(ExhibitInfo a, ExhibitInfo b)
            {
                float da = Vector3.Distance(player, a.transform.position);
                float db = Vector3.Distance(player, b.transform.position);
                return da.CompareTo(db);
            });
            int shown = Math.Min(5, loaded.Count);
            var sb = new StringBuilder();
            sb.Append("当前已加载 ").Append(loaded.Count).Append(" 件展品，最近的是：");
            for (int i = 0; i < shown; i++)
            {
                ExhibitInfo info = loaded[i];
                string name = string.IsNullOrEmpty(info.displayName) ? AiMainCatalog.GetName(info.exhibitId) : info.displayName;
                float d = Vector3.Distance(player, info.transform.position);
                if (i > 0) sb.Append("、");
                sb.Append(name).Append("（约 ").Append(d.ToString("0.0", CultureInfo.InvariantCulture)).Append(" 米");
                if (IsExhibitHidden(info.exhibitId)) sb.Append("，当前被隐藏");
                sb.Append("）");
            }
            if (loaded.Count > shown) sb.Append("……另有 ").Append(loaded.Count - shown).Append(" 件");
            sb.Append("。可说“高亮展品名”或“播放展品名导览”。");
            return sb.ToString();
        }

        string BuildSessionNotesReply()
        {
            if (sessionNoteSummaries.Count == 0) return "当前会话还没有便签。可以说“保存便签：要记录的内容”来记一条。";
            StringBuilder sb = new StringBuilder();
            sb.Append("当前会话共 ").Append(sessionNoteSummaries.Count).Append(" 条便签：");
            int shown = Math.Min(5, sessionNoteSummaries.Count);
            for (int i = 0; i < shown; i++)
            {
                if (i > 0) sb.Append("；");
                string item = sessionNoteSummaries[i];
                if (item.Length > 48) item = item.Substring(0, 47) + "…";
                sb.Append(item);
            }
            if (sessionNoteSummaries.Count > shown)
                sb.Append("……另有 ").Append(sessionNoteSummaries.Count - shown).Append(" 条（本会话最多显示前 5 条）");
            return sb.ToString();
        }

        public AiToolResult HandleQueryTaskState(bool includeRecentEvents)
        {
            Dictionary<string, object> task = CaptureTaskDict();
            string title = task["title"] as string ?? "参观展厅";
            int idx = Convert.ToInt32(task["step_index"], CultureInfo.InvariantCulture);
            int total = Convert.ToInt32(task["total_steps"], CultureInfo.InvariantCulture);
            AiToolResult r = AiToolResult.Success("当前任务：" + title + "（步骤 " + (idx + 1) + "/" + total + "）。");
            r.Data["schema_version"] = SceneStateSerializer.SchemaVersion;
            r.Data["task"] = task;
            if (includeRecentEvents)
            {
                var events = new List<object>();
                int start = Mathf.Max(0, RecentEvents.Count - 8);
                for (int i = start; i < RecentEvents.Count; i++)
                {
                    var e = RecentEvents[i];
                    events.Add(new Dictionary<string, object>
                    {
                        { "time", e.ContainsKey("time") ? e["time"] : AiAuditLogger.UtcNowIso() },
                        { "type", e.ContainsKey("type") ? e["type"] : "event" },
                        { "summary", e.ContainsKey("summary") ? e["summary"] : string.Empty }
                    });
                }
                r.Data["recent_events"] = events;
            }
            return r;
        }

        public static Dictionary<string, object> DefaultTaskDict()
        {
            var hints = new List<object> { "去大厅", "查看附近展品", "播放展品导览", "询问当前任务", "保存观察便签" };
            return new Dictionary<string, object>
            {
                { "active_step_id", "explore_hall" },
                { "title", "参观宁波虚拟展厅" },
                { "step_index", 0 },
                { "total_steps", 4 },
                { "completed", false },
                { "available_hints", hints }
            };
        }

        public Dictionary<string, object> CaptureTaskDict()
        {
            var hints = new List<object>();
            if (taskStepIndex <= 0) { hints.Add("去大厅"); hints.Add("查看附近展品"); hints.Add("播放展品导览"); }
            else if (taskStepIndex == 1) { hints.Add("播放展品导览"); hints.Add("左转 / 右转"); hints.Add("保存观察便签"); }
            else if (taskStepIndex == 2) { hints.Add("暂停 / 继续 / 停止导览"); hints.Add("保存观察便签"); hints.Add("询问当前任务"); }
            else { hints.Add("保存观察便签"); hints.Add("恢复展品"); hints.Add("询问当前任务"); }
            while (hints.Count > 5) hints.RemoveAt(hints.Count - 1);
            string stepId = taskStepIndex == 0 ? "explore_hall" : (taskStepIndex == 1 ? "move_to_target" : (taskStepIndex == 2 ? "play_guide" : "save_note"));
            string title = "参观宁波虚拟展厅";
            return new Dictionary<string, object>
            {
                { "active_step_id", stepId },
                { "title", title },
                { "step_index", Mathf.Max(0, taskStepIndex) },
                { "total_steps", 4 },
                { "completed", taskCompleted },
                { "available_hints", hints }
            };
        }
    }

    // 局部错误码辅助（避免引入不存在的常量名；错误码为字符串且写入审计/状态）
    internal static class AiErrorCodesLocalExtensions
    {
    }
}