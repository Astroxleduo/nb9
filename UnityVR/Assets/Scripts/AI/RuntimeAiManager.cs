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
            Debug.Log("[AI] 自动创建 _RuntimeAiManager（F-3：DeepSeek 经后端代理，失败自动回退离线 Mock）");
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
        public bool IsAiMoving { get; private set; }
        public bool IsXrMode { get { return Router != null && Router.mode == InputMode.XR; } }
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
        PendingAction pending;
        Coroutine moveRoutine;
        float savedWalkSpeed = -1f;
        string currentMoveTraceId = string.Empty;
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

            if (GameSettingsController.IsFeatureEnabled("ai_assistant") && Input.GetKeyDown(toggleKey))
            {
                if (Inspect != null && Inspect.IsInspecting) Toast("放大观察中不可打开助手");
                else if (VrSceneMenu.IsOpen) Toast("请先关闭场景菜单");
                else TogglePanel();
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
            EnsureRefs();
            if (!GameSettingsController.IsFeatureEnabled("ai_assistant"))
            {
                Toast("AI 助手已在设置中关闭（F3 可重新开启）");
                return false;
            }
            if (isPanelOpen) return true;
            if (Inspect != null && Inspect.IsInspecting) { Toast("放大观察中不可打开助手"); return false; }
            if (VrSceneMenu.IsOpen) { Toast("请先关闭场景菜单"); return false; }
            if (Panel != null && Panel.IsShown) Panel.Hide(); // 单模态：关闭信息面板（按既有规则释放语音）
            if (CompanionPanel.IsOpen && CompanionPanel.Instance != null) CompanionPanel.Instance.Close();
            if (SoundscapePanel.IsOpen && SoundscapePanel.Instance != null) SoundscapePanel.Instance.Close();
            if (SettingsPanel.IsOpen && SettingsPanel.Instance != null) SettingsPanel.Instance.Close();
            if (ExhibitSwapController.IsOpen && ExhibitSwapController.Instance != null) ExhibitSwapController.Instance.Close();
            if (Controller != null && Router != null && Router.mode == InputMode.Desktop) Controller.SetCursorLocked(false);
            isPanelOpen = true;
            if (Ui != null) Ui.SetOpen(true);
            RecordEvent("ui_open", "助手面板打开");
            return true;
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

        static bool LooksLikeVisionQuestion(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return text.Contains("我面前") || text.Contains("我前面") || text.Contains("我眼前") ||
                   text.Contains("前边是什么") || text.Contains("前面是什么") || text.Contains("看到什么");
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
        public static string HotspotIdFor(int index)
        {
            switch (index)
            {
                case 0: return "hotspot_entrance";
                case 1: return "hotspot_lobby";
                case 2: return "hotspot_atrium";
                case 3: return "hotspot_stairs";
                case 4: return "hotspot_west_corridor";
                case 5: return "hotspot_ring_corridor";
                case 6: return "hotspot_east_hall";
                case 7: return "hotspot_north_hall";
                case 8: return "hotspot_viewing_deck";
                default: return "hotspot_" + index;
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
                for (int i = 0; i < Hud.hotspots.Length && i < 9; i++)
                {
                    if (HotspotIdFor(i) != id) continue;
                    PanoramaHUD.Hotspot hs = Hud.hotspots[i];
                    if (hs == null) return null;
                    return new AiTarget
                    {
                        Id = id, Type = "hotspot", Name = Hud.HotspotTitle(i),
                        Position = hs.position, YawDeg = hs.yaw, Reachable = true,
                        UpperFloor = Hud.HotspotIsUpper(i), HotspotIndex = i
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
            moveRoutine = StartCoroutine(MoveRoutine(target, currentMoveTraceId));
        }

        IEnumerator MoveRoutine(AiTarget target, string traceId)
        {
            float startedAt = Time.unscaledTime;
            float lastProgressAt = startedAt;
            Vector3 lastPos = Controller != null ? Controller.transform.position : Vector3.zero;
            bool reached = false;
            string reason = "completed";
            while (Application.isPlaying)
            {
                if (Controller == null) { reason = "controller_missing"; break; }
                if (IsModalBlockingMovement)
                {
                    reason = "modal";
                    break;
                }
                if (Time.unscaledTime - startedAt > 25f) { reason = "timeout"; break; }
                Vector3 pos = Controller.transform.position;
                Vector3 to = target.Position - pos;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist <= 0.65f) { reached = true; reason = "completed"; break; }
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
            if (Controller != null)
            {
                Controller.Teleport(Controller.transform.position);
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
                    Panel.Show(info);
                }
                else if (Panel != null) Panel.Hide();
                AiToolResult r = AiToolResult.Success(wantOpen ? "已打开信息面板。" : "已关闭信息面板。");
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
            info.displayTotal = 31;
            info.isExtended = false;
            guideProxies[id] = info;
            return info;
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
                return AiToolResult.Error(AiErrorCodes.ExhibitNotMain, "只允许 31 件主展品语音导览；该展品无语音入口：" + exhibitId);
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