#if UNITY_EDITOR || NB9_TEST_BRIDGE
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using NB9.AI;
using NB9.Architecture;
using NB9.Atmosphere;
using NB9.Audio;
using NB9.Companion;
using NB9.Exhibits;
using NB9.Quiz;
using NB9.Screens;
using NB9.Settings;
using NB9.Stamps;
using UnityEngine;
using UnityEngine.SpatialTracking;

namespace Museum.Preview
{
    /// <summary>
    /// R70：PICO 真机调试桥（仅测试包/编辑器启用，正式包通过 NB9_TEST_BRIDGE 宏完全排除）。
    ///
    /// PC 端通过 `adb forward tcp:9877 tcp:9877` 后连接 127.0.0.1:9877 发送单行文本命令，
    /// 由主线程把命令转成 <see cref="ScriptedInputProvider"/> 输入驱动真实游戏逻辑，
    /// 支持：全部手柄语义键（短按/长按/Grip 轮盘/L3 冲刺/B 返回/Y 回正+长按语音）、
    /// 摇杆/视角、传送/热区/展厅切换、面板快捷键、自动巡馆与逐站操控、截图与双目离屏抓帧、状态查询。
    ///
    /// 设计约束：
    /// - TCP 线程只收发行文本；所有 Unity API 都在 Update（ExecutionOrder -200）主线程执行；
    /// - 默认不接管物理手柄（overrideInput 为空）；任一输入命令会自动进入模拟模式，`sim off` 还给真实手柄；
    /// - `freeze on` 会临时关闭相机 TrackedPoseDriver 的头部旋转，让 look/自动巡馆截图与视角可复现。
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class VrTestBridge : MonoBehaviour
    {
        public const int DefaultPort = 9877;
        const string PortPrefKey = "NB9.TestBridge.Port";
        const float HoldThreshold = VrKeyBindingProfile.RadialHoldSeconds;

        [Serializable]
        public class BridgeStatus
        {
            public bool ok = true;
            public bool sim;
            public string mode = "";
            public int frame;
            public float fps;
            public float px, py, pz;
            public float yaw, pitch;
            public bool grounded;
            public bool sprintLatched;
            public bool frozen;
            public string hallId = "";
            public string hallName = "";
            public bool hallSwitching;
            public int hotspotCount;
            public int nearestHotspot;
            public string prompt = "";
            public string exhibit = "";
            public string exhibitInfo = "";
            public bool infoPanel;
            public bool inspect;
            public bool disassembly;
            public bool sceneMenu;
            public int sceneSelected;
            public bool utilityPanel;
            public int utilitySelected;
            public bool radialMenu;
            public int radialSide;
            public int radialSelected;
            public bool swapPanel;
            public bool aiPanel;
            public bool aiMoving;
            public bool recording;
            public bool speaking;
            public string provider = "";
            public bool companionPanel;
            public bool quizPanel;
            public bool stampsPanel;
            public bool settingsPanel;
            public bool architecturePanel;
            public bool atmospherePanel;
            public bool musicPanel;
            public bool soundscapePanel;
            public bool tourRunning;
            public bool tourPaused;
            public int tourIndex;
            public int tourCount;
            public string tourTitle = "";
            public float tourDwell;
            public bool tourShots;
            public string bindings = "";
            public string toast = "";
            // R75 诊断：语音导览冷启动/提示一致性 + 快捷面板详情/印章进度（真机回归用）
            public string audioCatalog = "";
            public string audioStatus = "";
            public bool audioPlaying;
            public string audioHint = "";
            public string utilityDetail = "";
            public int stampCollected;
            public int stampTotal;
            public string stampMsg = "";
            // R76 测试桥完善：防息屏保活 / 音频导览直控 / 帧时间性能采样
            public bool keepAwake;
            public string audioExhibitId = "";
            public string audioVoiceId = "";
            public bool audioPaused;
            public string audioError = "";
            // R86：语音默认音量回归验证（导览 0.65 / AI TTS 0.7）
            public float audioVolume;
            public float ttsVolume;
            public bool perfRunning;
            public string perfLabel = "";
            public int perfSamples;
            public float perfAvgFps;
            public float perfMinFps;
            public float perfP95Ms;
            public float perfMaxMs;
            public float perfSlowPct;
        }

        class BridgeRequest
        {
            public string Line;
            public string Response;
            public readonly ManualResetEventSlim Done = new ManualResetEventSlim(false);
        }

        class ScheduledKey
        {
            public string Key;
            public float At;
        }

        class TourStop
        {
            public int index;
            public string title;
            public Vector3 position;
            public float yaw;
        }

        static VrTestBridge _instance;

        // --- 网络 ---
        readonly ConcurrentQueue<BridgeRequest> _requests = new ConcurrentQueue<BridgeRequest>();
        TcpListener _listener;
        volatile bool _running;
        Thread _serverThread;
        TcpClient _client;
        int _port = DefaultPort;
        string _logPath;
        readonly object _logLock = new object();
        float _lastBindAttempt = -100f;

        // --- 引用 ---
        PlayerInputRouter _router;
        FirstPersonController _controller;
        PanoramaHUD _hud;
        ScriptedInputProvider _input;
        ExhibitInteractor _interactor;
        ExhibitInfoPanel _infoPanel;
        ExhibitInspectController _inspect;
        ExhibitDisassemblyController _disassembly;
        VrSceneMenu _sceneMenu;
        VrUtilityPanel _utilityPanel;
        VrRadialMenu _radialMenu;
        TrackedPoseDriver _poseDriver;
        Camera _poseCamera;
        bool _viewFrozen;

        // --- 按键状态（与 XrInputProvider 的边沿/松开短按语义对齐） ---
        bool _yDown, _bDown, _xDown, _aDown, _triggerDown, _l3Down, _r3Down, _menuDown, _gripLDown, _gripRDown;
        float _yDownAt, _bDownAt, _l3DownAt, _r3DownAt;
        readonly List<ScheduledKey> _scheduled = new List<ScheduledKey>();
        float _moveResetAt, _lookResetAt;

        // --- 巡馆 ---
        readonly List<TourStop> _tourStops = new List<TourStop>();
        bool _tourRunning, _tourPaused, _tourShots = true, _tourFrozeView;
        int _tourIndex;
        float _tourStepTime, _tourDwell = 2.0f, _tourGraceUntil;
        bool _tourShotDone;
        int _tourShotCounter;
        float _fps = 60f;
        string _lastCommand = "";

        // --- R76：防息屏、性能采样 ---
        bool _keepAwake = true;
        bool _perfRunning;
        string _perfLabel = "";
        float _perfStartAt, _perfDuration;
        readonly List<float> _perfFrameMs = new List<float>(4096);
        int _perfSamples;
        float _perfAvgFps, _perfMinFps, _perfP95Ms, _perfMaxMs, _perfSlowPct;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            if (_instance != null) return;
            if (FindObjectOfType<VrTestBridge>() != null) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "SampleScene") return;
            GameObject go = new GameObject("_VrTestBridge");
            DontDestroyOnLoad(go);
            go.AddComponent<VrTestBridge>();
        }

        void Awake()
        {
            _instance = this;
            _input = new ScriptedInputProvider();
            _logPath = Path.Combine(Application.persistentDataPath, "bridge.log");
            _port = PlayerPrefs.GetInt(PortPrefKey, DefaultPort);
            // 调试期避免头显休眠/失去焦点时 Unity 暂停导致桥无响应
            Application.runInBackground = true;
            // R76：测试桥自带防息屏（Unity Screen.sleepTimeout=NeverSleep，等价 FLAG_KEEP_SCREEN_ON），
            // 不再依赖 adb shell svc power stayon / KEYCODE_MENU，避免息屏后 Activity paused 冻结协程与网络请求。
            ApplyKeepAwake(true);
            StartServer();
        }

        void OnDestroy()
        {
            StopTourInternal(false);
            if (_router != null && ReferenceEquals(_router.overrideInput, _input)) _router.overrideInput = null;
            SetFreezeViewInternal(false);
            try { Screen.sleepTimeout = SleepTimeout.SystemSetting; } catch (Exception) { }
            StopServer();
            if (_instance == this) _instance = null;
        }

        // ================================================================== 网络线程
        void StartServer()
        {
            try
            {
                _listener = new TcpListener(IPAddress.Loopback, _port);
                _listener.Start();
            }
            catch (Exception e)
            {
                Log("start-server-fail port=" + _port + " " + e.Message);
                _listener = null;
                return;
            }
            _running = true;
            _serverThread = new Thread(ServerLoop) { IsBackground = true, Name = "Nb9VrTestBridge" };
            _serverThread.Start();
            Log("listening 127.0.0.1:" + _port + " build=" + (IsTestBridgeBuild ? "testbridge" : "editor"));
            Debug.Log("[NB9-BRIDGE] listening on 127.0.0.1:" + _port);
            ExhibitWorldUI.Toast("调试桥已启动 :" + _port, 2.4f);
        }

        static bool IsTestBridgeBuild
        {
            get
            {
#if NB9_TEST_BRIDGE
                return true;
#else
                return false;
#endif
            }
        }

        void StopServer()
        {
            _running = false;
            try { if (_listener != null) _listener.Stop(); } catch (Exception) { }
            try { if (_client != null) _client.Close(); } catch (Exception) { }
            _listener = null;
            _client = null;
            while (_requests.TryDequeue(out BridgeRequest pending))
            {
                pending.Response = "ERR bridge stopped";
                pending.Done.Set();
            }
        }

        void ServerLoop()
        {
            while (_running)
            {
                TcpClient client = null;
                try
                {
                    client = _listener.AcceptTcpClient();
                    _client = client;
                    client.NoDelay = true;
                    using (NetworkStream stream = client.GetStream())
                    using (StreamReader reader = new StreamReader(stream, new UTF8Encoding(false)))
                    using (StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" })
                    {
                        string line;
                        while (_running && (line = reader.ReadLine()) != null)
                        {
                            line = line.Trim();
                            if (line.Length == 0) continue;
                            BridgeRequest req = new BridgeRequest { Line = line };
                            _requests.Enqueue(req);
                            if (!req.Done.Wait(20000))
                                req.Response = "ERR timeout waiting main thread";
                            writer.WriteLine(req.Response ?? "ERR empty");
                        }
                    }
                }
                catch (Exception e)
                {
                    if (_running) Log("server-loop " + e.Message);
                    try { if (client != null) client.Close(); } catch (Exception) { }
                    Thread.Sleep(60);
                }
                finally
                {
                    if (ReferenceEquals(_client, client)) _client = null;
                }
            }
        }

        // ================================================================== 主线程
        void Update()
        {
            _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(0.0005f, Time.unscaledDeltaTime), 0.06f);
            SamplePerfFrame();
            ResolveRefs();
            ProcessRequests();
            ProcessTimers();
            UpdateTour();
        }

        void LateUpdate()
        {
            if (_input == null) return;
            // 所有单帧边沿（消费者在本帧 Update 已读过后清除）
            _input.interactPressed = false;
            _input.jumpPressed = false;
            _input.leftPrimaryPressed = false;
            _input.rightPrimaryPressed = false;
            _input.menuPressed = false;
            _input.leftStickClickPressed = false;
            _input.rightStickClickPressed = false;
            _input.leftSecondaryDown = false;
            _input.rightSecondaryDown = false;
            _input.leftSecondaryUp = false;
            _input.rightSecondaryUp = false;
        }

        void ResolveRefs()
        {
            if (_router == null) _router = PlayerInputRouter.Instance != null ? PlayerInputRouter.Instance : FindObjectOfType<PlayerInputRouter>();
            if (_controller == null) _controller = FindObjectOfType<FirstPersonController>();
            if (_hud == null) _hud = FindObjectOfType<PanoramaHUD>();
            if (_interactor == null) _interactor = FindObjectOfType<ExhibitInteractor>();
            if (_infoPanel == null) _infoPanel = FindObjectOfType<ExhibitInfoPanel>();
            if (_inspect == null) _inspect = FindObjectOfType<ExhibitInspectController>();
            if (_disassembly == null) _disassembly = FindObjectOfType<ExhibitDisassemblyController>();
            if (_sceneMenu == null) _sceneMenu = FindObjectOfType<VrSceneMenu>();
            if (_utilityPanel == null) _utilityPanel = FindObjectOfType<VrUtilityPanel>();
            if (_radialMenu == null) _radialMenu = FindObjectOfType<VrRadialMenu>();
        }

        void ProcessRequests()
        {
            while (_requests.TryDequeue(out BridgeRequest req))
            {
                string response;
                try
                {
                    response = Handle(req.Line);
                }
                catch (Exception e)
                {
                    response = "ERR exception " + e.GetType().Name + ": " + e.Message;
                }
                if (string.IsNullOrEmpty(response)) response = "OK";
                response = response.Replace("\r", " ").Replace("\n", " ");
                req.Response = response;
                req.Done.Set();

                string trimmed = req.Line.Trim();
                bool quiet = trimmed == "ping" || trimmed.StartsWith("status", StringComparison.OrdinalIgnoreCase)
                             || trimmed.StartsWith("state", StringComparison.OrdinalIgnoreCase);
                if (!quiet) Log("> " + trimmed + "  =>  " + Shorten(response, 220));
                else if (trimmed.Length > 0 && !trimmed.StartsWith("ping", StringComparison.OrdinalIgnoreCase))
                    _lastCommand = trimmed;
            }
        }

        void ProcessTimers()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < _scheduled.Count; i++)
            {
                if (now >= _scheduled[i].At)
                {
                    string key = _scheduled[i].Key;
                    _scheduled.RemoveAt(i);
                    i--;
                    DoUp(key);
                }
            }
            if (_moveResetAt > 0f && now >= _moveResetAt)
            {
                _moveResetAt = 0f;
                if (_input != null) _input.move = Vector2.zero;
            }
            if (_lookResetAt > 0f && now >= _lookResetAt)
            {
                _lookResetAt = 0f;
                if (_input != null) _input.look = Vector2.zero;
            }
        }

        // ================================================================== 命令分发
        string Handle(string rawLine)
        {
            string line = rawLine.Trim();
            if (line.Length == 0) return "ERR empty";
            int space = line.IndexOf(' ');
            string cmd = (space < 0 ? line : line.Substring(0, space)).ToLowerInvariant();
            string rest = space < 0 ? string.Empty : line.Substring(space + 1).Trim();

            switch (cmd)
            {
                case "help":
                case "?":
                    return "OK " + HelpText();
                case "ping":
                    return "OK pong frame=" + Time.frameCount + " t=" + Time.unscaledTime.ToString("F2", CultureInfo.InvariantCulture);
                case "status":
                case "state":
                    return "OK " + StatusJson();
                case "sim":
                    return HandleSim(rest);
                case "down":
                case "up":
                case "tap":
                case "hold":
                    return HandleKeyCommand(cmd, rest);
                case "stick":
                    return HandleStick(rest);
                case "move":
                    return HandleMove(rest);
                case "turn":
                    return HandleTurn(rest);
                case "look":
                    return HandleLook(rest);
                case "freeze":
                    return HandleFreeze(rest);
                case "tp":
                case "teleport":
                    return HandleTeleport(rest);
                case "goto":
                    return HandleGoto(rest);
                case "hotspots":
                    return HandleHotspots();
                case "halls":
                    return HandleHalls();
                case "hall":
                    return HandleHall(rest);
                case "scene":
                    return HandleScene(rest);
                case "utility":
                    return HandleUtility(rest);
                case "radial":
                    return HandleRadial(rest);
                case "ai":
                    return HandleAi(rest);
                case "swap":
                    return HandleSwap(rest);
                case "settings":
                    return HandleSettings(rest);
                case "bindings":
                    return HandleBindings();
                case "screens":
                    return HandleScreens();
                case "screen":
                    return HandleScreen(rest);
                case "matinfo":
                    return HandleMatInfo(rest);
                case "matcmd":
                    return HandleMatCmd(rest);
                case "rendnear":
                    return HandleRendNear(rest);
                case "hitmat":
                    return HandleHitMat(rest);
                case "dimmat":
                    return HandleDimMat(rest);
                case "lightinfo":
                    return HandleLightInfo();
                case "probe":
                    return HandleProbe();
                case "probe2":
                    return HandleProbe2();
                case "probe3":
                    return HandleProbe3();
                case "probe4":
                    return HandleProbe4();
                case "probe5":
                    return HandleProbe5();
                case "probe6":
                    return HandleProbe6();
                case "hier":
                    return HandleHier(rest);
                case "explodeinfo":
                    return HandleExplodeInfo();
                case "disperf":
                    return HandleDisperf(rest);
                case "audio":
                    return HandleAudio(rest);
                case "keepawake":
                    return HandleKeepAwake(rest);
                case "perf":
                    return HandlePerf(rest);
                case "tour":
                    return HandleTour(rest);
                case "shot":
                case "screenshot":
                    return HandleShot(rest);
                case "stereo":
                    return HandleStereo(rest);
                case "toast":
                    ExhibitWorldUI.Toast(rest, 2.2f);
                    return "OK toast";
                case "clear":
                case "reset":
                    ClearSimulatedInput(true);
                    return "OK cleared sim input state";
                default:
                    return "ERR unknown command '" + cmd + "'; send 'help'";
            }
        }

        static string HelpText()
        {
            return string.Join(" | ", new[]
            {
                "VrTestBridge commands (line-based, reply one line starting OK/ERR):",
                "status | ping | help | clear | toast <text> | sim on|off|status",
                "down|up|tap|hold <key> [ms]   keys: y b x a trigger l3 r3 menu grip_l grip_r  (tap default 70ms; hold y 350 = AI voice)",
                "stick left|right <x> <y> [ms] | move <x> <y> [ms] | turn <deg> | look <yaw> [pitch] | freeze on|off",
                "tp <x> <y> <z> [yaw] | goto <hotspotIndex|titlePart> | hotspots | halls | hall <id|namePart>",
                "scene open|close|next|prev|select <i>|confirm",
                "utility open [i]|close|select <i>|next|prev",
                "radial open left|right|select <i>|confirm|close",
                "ai panel open|close|toggle | ai say <text> | ai stop | settings list | settings set <id> on|off | bindings",
                "swap prepare|status|targets|clear|ids <id,id>|apply   (R102 自选批量测试)",
                "hitmat <u> <v> | dimmat <matSubstr> <scale>|reset   (R103 视觉诊断)",
                "screens | screen play|stop|pause|resume <screenId>",
                "audio play|pause|replay|stop|status | keepawake on|off|status | perf start [sec] [label]|stop|status",
                "tour list|start [i]|stop|pause|resume|next|prev|goto <i|titlePart>|dwell <sec>|shots on|off|status",
                "shot [name] | stereo [name]"
            });
        }

        // ================================================================== 命令实现
        string HandleSwap(string rest)
        {
            ExhibitSwapController ctl = FindObjectOfType<ExhibitSwapController>();
            if (ctl == null) return "ERR ExhibitSwapController missing";
            string a = (rest ?? string.Empty).Trim();
            string[] p = a.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string sub = p.Length > 0 ? p[0].ToLowerInvariant() : "status";
            if (sub == "prepare") { ctl.PrepareForVrPanel(); return "OK swap prepare"; }
            if (sub == "status") return "OK swap status=" + (ctl.VrRawStatus ?? string.Empty).Replace("\n", " ") + " | targets=" + ctl.VrBatchTargetCount + " picks=" + ctl.VrBatchPickCount + " busy=" + (ctl.VrBusy ? 1 : 0);
            if (sub == "targets") return "OK swap targets=" + ctl.VrBatchTargetCount + " allTargets=" + ctl.VrTargetCount + " pickCount=" + ctl.VrBatchPickCount + " catalog=" + ctl.VrCatalogCount + " ready=" + (ctl.VrCatalogReady ? 1 : 0);
            if (sub == "clear") { ctl.VrClearBatchPicks(); return "OK swap cleared"; }
            if (sub == "apply")
            {
                bool ok = ctl.VrApplyBatchSelection();
                return "OK swap apply=" + (ok ? 1 : 0) + " msg=" + (ctl.VrRawStatus ?? string.Empty).Replace("\n", " ");
            }
            if (sub == "ids")
            {
                if (p.Length < 2) return "ERR usage: swap ids <id,id>";
                ctl.VrClearBatchPicks();
                string[] ids = p[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                int picked = 0;
                string missing = "";
                for (int i = 0; i < ids.Length; i++)
                {
                    int idx = ctl.VrFindCatalogIndexById(ids[i]);
                    if (idx >= 0 && ctl.VrToggleCatalogPickAt(idx)) picked++;
                    else missing += (missing.Length > 0 ? "," : "") + ids[i];
                }
                return "OK swap picked=" + picked + " missing=" + missing + " pickCount=" + ctl.VrBatchPickCount + " msg=" + (ctl.VrRawStatus ?? string.Empty).Replace("\n", " ");
            }
            return "ERR usage: swap prepare|status|targets|clear|ids <id,id>|apply";
        }

        string HandleSim(string rest)
        {
            string a = rest.ToLowerInvariant();
            if (a == "on")
            {
                EnableSim();
                return "OK sim=on";
            }
            if (a == "off")
            {
                ClearSimulatedInput(false);
                if (_router != null && ReferenceEquals(_router.overrideInput, _input)) _router.overrideInput = null;
                return "OK sim=off (physical XR controllers active)";
            }
            bool sim = _router != null && ReferenceEquals(_router.overrideInput, _input);
            return "OK sim=" + (sim ? "on" : "off");
        }

        void EnableSim()
        {
            ResolveRefs();
            if (_router != null && !ReferenceEquals(_router.overrideInput, _input))
            {
                _router.overrideInput = _input;
                Log("sim=on (overrideInput=ScriptedInputProvider)");
                ExhibitWorldUI.Toast("PC 已接管输入（模拟手柄）", 1.6f);
            }
        }

        bool IsSimActive()
        {
            return _router != null && ReferenceEquals(_router.overrideInput, _input);
        }

        string HandleKeyCommand(string cmd, string rest)
        {
            string[] a = SplitArgs(rest);
            if (a.Length == 0) return "ERR missing key name";
            string key = NormalizeKey(a[0]);
            if (!IsKnownKey(key)) return "ERR unknown key '" + a[0] + "'";
            if (cmd == "down")
            {
                EnableSim();
                return DoDown(key) ? "OK down " + key : "ERR key already down: " + key;
            }
            if (cmd == "up")
            {
                EnableSim();
                DoUp(key);
                CancelScheduled(key);
                return "OK up " + key;
            }
            float ms = 70f;
            if (a.Length > 1) float.TryParse(a[1], NumberStyles.Float, CultureInfo.InvariantCulture, out ms);
            if (ms < 10f) ms = 10f;
            if (ms > 60000f) ms = 60000f;
            EnableSim();
            if (!DoDown(key)) return "ERR key already down: " + key;
            CancelScheduled(key);
            _scheduled.Add(new ScheduledKey { Key = key, At = Time.unscaledTime + ms / 1000f });
            return "OK " + cmd + " " + key + " " + ms.ToString("F0", CultureInfo.InvariantCulture) + "ms";
        }

        void CancelScheduled(string key)
        {
            for (int i = _scheduled.Count - 1; i >= 0; i--)
                if (_scheduled[i].Key == key) _scheduled.RemoveAt(i);
        }

        static string NormalizeKey(string raw)
        {
            string k = (raw ?? string.Empty).Trim().ToLowerInvariant().Replace("-", "_").Replace(" ", "_");
            switch (k)
            {
                case "trig":
                case "interact":
                case "trigger": return "trigger";
                case "gl":
                case "gripl":
                case "leftgrip":
                case "left_grip":
                case "grip_l": return "grip_l";
                case "gr":
                case "gripr":
                case "rightgrip":
                case "right_grip":
                case "grip_r": return "grip_r";
                case "lclick":
                case "leftstick":
                case "l3": return "l3";
                case "rclick":
                case "rightstick":
                case "r3": return "r3";
                case "≡":
                case "menukey":
                case "menu": return "menu";
                case "lefty":
                case "y": return "y";
                case "rightb":
                case "b": return "b";
                case "leftx":
                case "x": return "x";
                case "righta":
                case "a": return "a";
                default: return k;
            }
        }

        static bool IsKnownKey(string k)
        {
            switch (k)
            {
                case "y":
                case "b":
                case "x":
                case "a":
                case "trigger":
                case "l3":
                case "r3":
                case "menu":
                case "grip_l":
                case "grip_r":
                    return true;
                default:
                    return false;
            }
        }

        bool DoDown(string key)
        {
            float now = Time.unscaledTime;
            switch (key)
            {
                case "y":
                    if (_yDown) return false;
                    _yDown = true;
                    _yDownAt = now;
                    _input.leftSecondaryDown = true;
                    _input.leftSecondaryHeld = true;
                    RecomputeRadialsAndRun();
                    return true;
                case "b":
                    if (_bDown) return false;
                    _bDown = true;
                    _bDownAt = now;
                    _input.rightSecondaryDown = true;
                    _input.rightSecondaryHeld = true;
                    RecomputeRadialsAndRun();
                    return true;
                case "x":
                    if (_xDown) return false;
                    _xDown = true;
                    _input.leftPrimaryPressed = true;
                    return true;
                case "a":
                    if (_aDown) return false;
                    _aDown = true;
                    _input.rightPrimaryPressed = true;
                    _input.jumpPressed = true;
                    return true;
                case "trigger":
                    if (_triggerDown) return false;
                    _triggerDown = true;
                    _input.interactPressed = true;
                    _input.interactHeld = true;
                    return true;
                case "l3":
                    if (_l3Down) return false;
                    _l3Down = true;
                    _l3DownAt = now;
                    RecomputeRadialsAndRun();
                    if (!VrKeyBindingProfile.LeftRadialUsesStick) _input.leftStickClickPressed = true;
                    return true;
                case "r3":
                    if (_r3Down) return false;
                    _r3Down = true;
                    _r3DownAt = now;
                    RecomputeRadialsAndRun();
                    if (!VrKeyBindingProfile.RightRadialUsesStick) _input.rightStickClickPressed = true;
                    return true;
                case "menu":
                    if (_menuDown) return false;
                    _menuDown = true;
                    _input.menuPressed = true;
                    return true;
                case "grip_l":
                    if (_gripLDown) return false;
                    _gripLDown = true;
                    RecomputeRadialsAndRun();
                    return true;
                case "grip_r":
                    if (_gripRDown) return false;
                    _gripRDown = true;
                    RecomputeRadialsAndRun();
                    return true;
                default:
                    return false;
            }
        }

        void DoUp(string key)
        {
            float now = Time.unscaledTime;
            switch (key)
            {
                case "y":
                    if (!_yDown) return;
                    _yDown = false;
                    {
                        float held = now - _yDownAt;
                        _input.leftSecondaryHeld = false;
                        _input.leftSecondaryUp = true;
                        RecomputeRadialsAndRun();
                        if (held < HoldThreshold)
                        {
                            if (VrKeyBindingProfile.UtilityUsesLeftY)
                            {
                                _input.leftPrimaryPressed = true;
                            }
                            else if (!VrKeyBindingProfile.LeftRadialUsesSecondary)
                            {
                                if (VrKeyBindingProfile.RecenterUsesLeftY) _input.TapRecenter();
                                if (VrKeyBindingProfile.BackUsesLeftY) _input.TapBack();
                            }
                        }
                    }
                    return;
                case "b":
                    if (!_bDown) return;
                    _bDown = false;
                    {
                        float held = now - _bDownAt;
                        _input.rightSecondaryHeld = false;
                        _input.rightSecondaryUp = true;
                        RecomputeRadialsAndRun();
                        if (held < HoldThreshold && VrKeyBindingProfile.BackUsesRightB)
                            _input.TapBack();
                    }
                    return;
                case "x":
                    _xDown = false;
                    return;
                case "a":
                    _aDown = false;
                    return;
                case "trigger":
                    _triggerDown = false;
                    _input.interactHeld = false;
                    _input.interactPressed = false;
                    return;
                case "l3":
                    if (!_l3Down) return;
                    _l3Down = false;
                    {
                        float held = now - _l3DownAt;
                        RecomputeRadialsAndRun();
                        if (VrKeyBindingProfile.LeftRadialUsesStick && held < HoldThreshold)
                            _input.leftStickClickPressed = true;
                    }
                    return;
                case "r3":
                    if (!_r3Down) return;
                    _r3Down = false;
                    {
                        float held = now - _r3DownAt;
                        RecomputeRadialsAndRun();
                        if (VrKeyBindingProfile.RightRadialUsesStick && held < HoldThreshold)
                            _input.rightStickClickPressed = true;
                    }
                    return;
                case "menu":
                    _menuDown = false;
                    return;
                case "grip_l":
                    _gripLDown = false;
                    RecomputeRadialsAndRun();
                    return;
                case "grip_r":
                    _gripRDown = false;
                    RecomputeRadialsAndRun();
                    return;
            }
        }

        void RecomputeRadialsAndRun()
        {
            if (_input == null) return;
            _input.leftRadialHeld = (VrKeyBindingProfile.LeftRadialUsesGrip && _gripLDown)
                                   || (VrKeyBindingProfile.LeftRadialUsesStick && _l3Down)
                                   || (VrKeyBindingProfile.LeftRadialUsesSecondary && _yDown);
            _input.rightRadialHeld = (VrKeyBindingProfile.RightRadialUsesGrip && _gripRDown)
                                    || (VrKeyBindingProfile.RightRadialUsesStick && _r3Down)
                                    || (VrKeyBindingProfile.RightRadialUsesSecondary && _bDown);
            _input.run = _gripLDown || _gripRDown;
        }

        void ClearSimulatedInput(bool clearSticks)
        {
            _scheduled.Clear();
            _yDown = _bDown = _xDown = _aDown = _triggerDown = _l3Down = _r3Down = _menuDown = _gripLDown = _gripRDown = false;
            _moveResetAt = _lookResetAt = 0f;
            if (_input == null) return;
            _input.move = Vector2.zero;
            _input.look = Vector2.zero;
            _input.run = false;
            _input.interactPressed = false;
            _input.interactHeld = false;
            _input.jumpPressed = false;
            _input.backPressed = false;
            _input.recenterPressed = false;
            _input.menuPressed = false;
            _input.leftStickClickPressed = false;
            _input.rightStickClickPressed = false;
            _input.leftPrimaryPressed = false;
            _input.rightPrimaryPressed = false;
            _input.leftSecondaryHeld = false;
            _input.rightSecondaryHeld = false;
            _input.leftSecondaryDown = false;
            _input.rightSecondaryDown = false;
            _input.leftSecondaryUp = false;
            _input.rightSecondaryUp = false;
            _input.leftRadialHeld = false;
            _input.rightRadialHeld = false;
        }

        string HandleStick(string rest)
        {
            string[] a = SplitArgs(rest);
            if (a.Length < 3) return "ERR usage: stick left|right <x> <y> [ms]";
            string side = a[0].ToLowerInvariant();
            float x, y;
            if (!TryFloat(a[1], out x) || !TryFloat(a[2], out y)) return "ERR bad stick values";
            float ms = 0f;
            if (a.Length > 3) float.TryParse(a[3], NumberStyles.Float, CultureInfo.InvariantCulture, out ms);
            EnableSim();
            if (side.StartsWith("l"))
            {
                _input.SetMove(x, y);
                _moveResetAt = ms > 0f ? Time.unscaledTime + ms / 1000f : 0f;
            }
            else
            {
                _input.look = new Vector2(x, y);
                _lookResetAt = ms > 0f ? Time.unscaledTime + ms / 1000f : 0f;
            }
            GraceTour(ms > 0f ? ms / 1000f : 1.5f);
            return "OK stick " + (side.StartsWith("l") ? "left" : "right") + " " + F(x) + " " + F(y)
                   + (ms > 0f ? " " + ms.ToString("F0", CultureInfo.InvariantCulture) + "ms" : "");
        }

        string HandleMove(string rest)
        {
            string[] a = SplitArgs(rest);
            if (a.Length < 2) return "ERR usage: move <x> <y> [ms]";
            float x, y;
            if (!TryFloat(a[0], out x) || !TryFloat(a[1], out y)) return "ERR bad move values";
            float ms = 0f;
            if (a.Length > 2) float.TryParse(a[2], NumberStyles.Float, CultureInfo.InvariantCulture, out ms);
            EnableSim();
            _input.SetMove(x, y);
            _moveResetAt = ms > 0f ? Time.unscaledTime + ms / 1000f : 0f;
            GraceTour(ms > 0f ? ms / 1000f : 1.5f);
            return "OK move " + F(x) + " " + F(y) + (ms > 0f ? " " + ms.ToString("F0", CultureInfo.InvariantCulture) + "ms" : "");
        }

        string HandleTurn(string rest)
        {
            string[] a = SplitArgs(rest);
            float deg;
            if (a.Length < 1 || !TryFloat(a[0], out deg)) return "ERR usage: turn <deg>";
            ResolveRefs();
            if (_controller == null) return "ERR controller missing";
            float newYaw = Mathf.Repeat(_controller.CurrentYaw + deg, 360f);
            _controller.SetLook(newYaw, _controller.CurrentPitch);
            GraceTour(1.5f);
            return "OK turn yaw=" + F(newYaw);
        }

        string HandleLook(string rest)
        {
            string[] a = SplitArgs(rest);
            if (a.Length < 1) return "ERR usage: look <yaw> [pitch]";
            float yaw, pitch = 0f;
            if (!TryFloat(a[0], out yaw)) return "ERR bad yaw";
            if (a.Length > 1) float.TryParse(a[1], NumberStyles.Float, CultureInfo.InvariantCulture, out pitch);
            ResolveRefs();
            if (_controller == null) return "ERR controller missing";
            _controller.SetLook(yaw, pitch);
            if (_viewFrozen) ForceCameraLocalRotation(pitch);
            GraceTour(1.5f);
            return "OK look yaw=" + F(_controller.CurrentYaw) + " pitch=" + F(_controller.CurrentPitch) + " frozen=" + (_viewFrozen ? "1" : "0");
        }

        void ForceCameraLocalRotation(float pitch)
        {
            if (_controller == null || _controller.cameraPivot == null) return;
            _controller.cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            Camera cam = _controller.cameraPivot.GetComponentInChildren<Camera>(true);
            if (cam != null)
            {
                cam.transform.localPosition = Vector3.zero;
                cam.transform.localRotation = Quaternion.identity;
            }
        }

        string HandleFreeze(string rest)
        {
            string a = rest.Trim().ToLowerInvariant();
            if (a == "on" || a == "1" || a == "true") { SetFreezeViewInternal(true); return "OK freeze=on"; }
            if (a == "off" || a == "0" || a == "false") { SetFreezeViewInternal(false); return "OK freeze=off"; }
            return "OK freeze=" + (_viewFrozen ? "on" : "off");
        }

        void SetFreezeViewInternal(bool on)
        {
            if (_viewFrozen == on) return;
            _viewFrozen = on;
            ResolveRefs();
            Camera cam = null;
            if (_controller != null && _controller.cameraPivot != null)
                cam = _controller.cameraPivot.GetComponentInChildren<Camera>(true);
            if (cam == null) cam = Camera.main;
            if (cam != null)
            {
                if (_poseCamera != cam)
                {
                    _poseCamera = cam;
                    _poseDriver = cam.GetComponent<TrackedPoseDriver>();
                }
                if (_poseDriver == null) _poseDriver = cam.GetComponent<TrackedPoseDriver>();
                if (_poseDriver != null) _poseDriver.enabled = !on;
                if (on)
                {
                    cam.transform.localPosition = Vector3.zero;
                    cam.transform.localRotation = Quaternion.identity;
                    if (_controller != null) ForceCameraLocalRotation(_controller.CurrentPitch);
                }
            }
            if (!on && _poseCamera != null && _poseDriver != null) _poseDriver.enabled = true;
        }

        string HandleTeleport(string rest)
        {
            string[] a = SplitArgs(rest);
            if (a.Length < 3) return "ERR usage: tp <x> <y> <z> [yaw]";
            float x, y, z, yaw = float.NaN;
            if (!TryFloat(a[0], out x) || !TryFloat(a[1], out y) || !TryFloat(a[2], out z)) return "ERR bad coords";
            if (a.Length > 3) float.TryParse(a[3], NumberStyles.Float, CultureInfo.InvariantCulture, out yaw);
            ResolveRefs();
            if (_controller == null) return "ERR controller missing";
            _controller.Teleport(new Vector3(x, y, z));
            if (!float.IsNaN(yaw)) _controller.SetLook(yaw, 0f);
            RequestHallSyncAtPlayer();
            GraceTour(2.5f);
            return "OK tp " + F(x) + " " + F(y) + " " + F(z) + " yaw=" + F(_controller.CurrentYaw);
        }

        string HandleGoto(string rest)
        {
            ResolveRefs();
            if (_hud == null) return "ERR PanoramaHUD missing";
            _hud.RefreshDynamicHotspots();
            int count = _hud.HotspotCount;
            if (count <= 0) return "ERR no hotspots";
            string arg = rest.Trim();
            if (arg.Length == 0) return "ERR usage: goto <hotspotIndex|titlePart>";
            int idx;
            if (!int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out idx))
            {
                idx = FindHotspotByTitle(arg);
                if (idx < 0) return "ERR hotspot not found: " + arg;
            }
            if (idx < 0 || idx >= count) return "ERR hotspot index out of range 0.." + (count - 1);
            string title = _hud.HotspotTitle(idx);
            _hud.TeleportTo(idx);
            RequestHallSyncAtPlayer();
            GraceTour(3.5f);
            string pos = _controller != null ? FmtV(_controller.transform.position) : "?";
            return "OK goto " + idx + " title=" + title + " pos=" + pos;
        }

        /// <summary>
        /// 传送类操作后立即请求加载落点所属展厅（R69 动态厅/静态厅都适用）。
        /// 与 HallManager.autoSwitchOnWalk 的区别：不等待步行探测周期，且不会把玩家再传送到入口。
        /// </summary>
        void RequestHallSyncAtPlayer()
        {
            HallManager hm = HallManager.Instance;
            if (hm == null || !hm.IsReady || hm.IsSwitching || _controller == null) return;
            Vector3 p = _controller.transform.position;
            HallDto inside = hm.FindHallAt(p.x, p.z, p.y);
            if (inside == null) return;
            string cur = hm.Current != null ? hm.Current.id : string.Empty;
            if (inside.id == cur) return;
            HallDto hall; string ec, em;
            if (hm.SwitchHall(inside.id, false, out hall, out ec, out em))
                Log("hall-sync position->" + inside.id);
        }

        int FindHotspotByTitle(string part)
        {
            if (_hud == null) return -1;
            string needle = (part ?? string.Empty).Trim();
            if (needle.Length == 0) return -1;
            int n = _hud.HotspotCount;
            for (int i = 0; i < n; i++)
            {
                string title = _hud.HotspotTitle(i) ?? "";
                if (title.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return i;
            }
            return -1;
        }

        string HandleHotspots()
        {
            ResolveRefs();
            if (_hud == null) return "ERR PanoramaHUD missing";
            _hud.RefreshDynamicHotspots();
            int n = _hud.HotspotCount;
            StringBuilder sb = new StringBuilder();
            sb.Append("OK count=").Append(n);
            for (int i = 0; i < n; i++)
            {
                PanoramaHUD.Hotspot h = _hud.hotspots[i];
                sb.Append(" | ").Append(i).Append(' ').Append(_hud.HotspotTitle(i))
                  .Append(" @(").Append(F(h.position.x)).Append(',').Append(F(h.position.y)).Append(',').Append(F(h.position.z))
                  .Append(") yaw=").Append(F(h.yaw));
            }
            return sb.ToString();
        }

        string HandleHalls()
        {
            HallManager hm = HallManager.Instance;
            if (hm == null) return "ERR HallManager missing";
            if (!hm.IsReady) return "OK ready=0 count=0";
            StringBuilder sb = new StringBuilder();
            sb.Append("OK ready=1 count=").Append(hm.HallCount);
            string cur = hm.Current != null ? hm.Current.id : "";
            sb.Append(" current=").Append(cur).Append(" switching=").Append(hm.IsSwitching ? "1" : "0");
            for (int i = 0; i < hm.Halls.Count; i++)
            {
                HallDto h = hm.Halls[i];
                if (h == null) continue;
                sb.Append(" | ").Append(h.id).Append('|').Append(h.name)
                  .Append('|').Append(h.is_dynamic ? "dyn" : "static")
                  .Append('|').Append(h.ExhibitCount());
            }
            return sb.ToString();
        }

        string HandleHall(string rest)
        {
            string arg = rest.Trim();
            if (arg.Length == 0) return "ERR usage: hall <id|namePart>";
            HallManager hm = HallManager.Instance;
            if (hm == null) return "ERR HallManager missing";
            if (!hm.IsReady) return "ERR HALL_UNAVAILABLE not ready";
            HallDto target = null;
            for (int i = 0; i < hm.Halls.Count; i++)
            {
                HallDto h = hm.Halls[i];
                if (h == null) continue;
                if (string.Equals(h.id, arg, StringComparison.OrdinalIgnoreCase)) { target = h; break; }
                if (target == null && !string.IsNullOrEmpty(h.name) && h.name.IndexOf(arg, StringComparison.OrdinalIgnoreCase) >= 0) target = h;
            }
            if (target == null) return "ERR HALL_NOT_FOUND " + arg;
            HallDto hall;
            string errCode, errMsg;
            bool ok = hm.SwitchHall(target.id, true, out hall, out errCode, out errMsg);
            if (!ok) return "ERR " + errCode + " " + errMsg;
            GraceTour(4f);
            return "OK hall switching id=" + target.id + " name=" + target.name;
        }

        string HandleScene(string rest)
        {
            string[] a = SplitArgs(rest);
            if (a.Length == 0) return "ERR usage: scene open|close|next|prev|select <i>|confirm";
            ResolveRefs();
            if (_sceneMenu == null) return "ERR VrSceneMenu missing";
            string sub = a[0].ToLowerInvariant();
            switch (sub)
            {
                case "open": _sceneMenu.Open(); break;
                case "close": _sceneMenu.Close(false); break;
                case "next": _sceneMenu.MoveSelectionBy(1); break;
                case "prev": _sceneMenu.MoveSelectionBy(-1); break;
                case "select":
                    {
                        int idx;
                        if (a.Length < 2 || !int.TryParse(a[1], out idx)) return "ERR usage: scene select <index>";
                        _sceneMenu.SetSelection(idx);
                        break;
                    }
                case "confirm": _sceneMenu.ConfirmSelected(); break;
                default: return "ERR unknown scene subcommand " + sub;
            }
            GraceTour(2.5f);
            return "OK scene " + sub + " open=" + (VrSceneMenu.IsOpen ? "1" : "0") + " selected=" + _sceneMenu.SelectedIndex;
        }

        string HandleUtility(string rest)
        {
            string[] a = SplitArgs(rest);
            if (a.Length == 0) return "ERR usage: utility open [i]|close|select <i>|next|prev";
            ResolveRefs();
            if (_utilityPanel == null) return "ERR VrUtilityPanel missing";
            string sub = a[0].ToLowerInvariant();
            switch (sub)
            {
                case "open":
                    _utilityPanel.Open();
                    if (a.Length > 1)
                    {
                        int idx;
                        if (int.TryParse(a[1], out idx)) _utilityPanel.SetSelection(idx);
                    }
                    break;
                case "close": _utilityPanel.Close(); break;
                case "select":
                    {
                        int idx;
                        if (a.Length < 2 || !int.TryParse(a[1], out idx)) return "ERR usage: utility select <index>";
                        _utilityPanel.SetSelection(idx);
                        break;
                    }
                case "next": _utilityPanel.MoveSelectionBy(1); break;
                case "prev": _utilityPanel.MoveSelectionBy(-1); break;
                default: return "ERR unknown utility subcommand " + sub;
            }
            return "OK utility " + sub + " open=" + (VrUtilityPanel.IsOpen ? "1" : "0") + " selected=" + _utilityPanel.SelectedIndex;
        }

        string HandleRadial(string rest)
        {
            string[] a = SplitArgs(rest);
            if (a.Length == 0) return "ERR usage: radial open left|right | select <i> | confirm | close";
            ResolveRefs();
            if (_radialMenu == null) return "ERR VrRadialMenu missing";
            string sub = a[0].ToLowerInvariant();
            switch (sub)
            {
                case "open":
                    {
                        string side = a.Length > 1 ? a[1].ToLowerInvariant() : "left";
                        if (side.StartsWith("l")) _radialMenu.OpenLeft(); else _radialMenu.OpenRight();
                        break;
                    }
                case "select":
                    {
                        int idx;
                        if (a.Length < 2 || !int.TryParse(a[1], out idx)) return "ERR usage: radial select <0..7>";
                        _radialMenu.SelectSector(idx);
                        break;
                    }
                case "confirm": _radialMenu.ConfirmSelection(); break;
                case "close": _radialMenu.Close(); break;
                default: return "ERR unknown radial subcommand " + sub;
            }
            return "OK radial " + sub + " open=" + (VrRadialMenu.IsOpen ? "1" : "0") + " side=" + VrRadialMenu.ActiveSide + " selected=" + _radialMenu.SelectedIndex;
        }

        string HandleAi(string rest)
        {
            string[] a = SplitArgs(rest);
            RuntimeAiManager mgr = RuntimeAiManager.Instance != null ? RuntimeAiManager.Instance : FindObjectOfType<RuntimeAiManager>();
            if (a.Length == 0) return "ERR usage: ai panel open|close|toggle | ai say <text> | ai stop";
            string sub = a[0].ToLowerInvariant();
            if (sub == "panel")
            {
                if (mgr == null) return "ERR RuntimeAiManager missing";
                string op = a.Length > 1 ? a[1].ToLowerInvariant() : "toggle";
                if (op == "open") mgr.OpenPanel(false);
                else if (op == "close") mgr.ClosePanel();
                else mgr.TogglePanel();
                return "OK ai panel open=" + (mgr.IsPanelOpen ? "1" : "0");
            }
            if (sub == "say")
            {
                int idx = rest.IndexOf(' ');
                string text = idx < 0 ? string.Empty : rest.Substring(idx + 1).Trim();
                if (text.Length == 0) return "ERR usage: ai say <text>";
                if (mgr == null) return "ERR RuntimeAiManager missing";
                if (!mgr.IsPanelOpen) mgr.OpenPanel(false);
                mgr.SubmitText(text);
                return "OK ai say queued text=" + Shorten(text, 80);
            }
            if (sub == "stop")
            {
                if (mgr == null) return "ERR RuntimeAiManager missing";
                if (!mgr.IsPanelOpen) mgr.OpenPanel(false);
                mgr.SubmitText("停下");
                return "OK ai stop queued";
            }
            return "ERR unknown ai subcommand";
        }

        string HandleSettings(string rest)
        {
            string[] a = SplitArgs(rest);
            if (a.Length == 0 || a[0].ToLowerInvariant() == "list")
            {
                StringBuilder sb = new StringBuilder("OK ");
                string[] ids = SettingsProfile.SettingsIds;
                for (int i = 0; i < ids.Length; i++)
                {
                    if (i > 0) sb.Append(' ');
                    sb.Append(ids[i]).Append('=').Append(GameSettingsController.IsFeatureEnabled(ids[i]) ? "on" : "off");
                }
                return sb.ToString();
            }
            if (a[0].ToLowerInvariant() == "set")
            {
                if (a.Length < 3) return "ERR usage: settings set <id> on|off";
                string val = a[2].ToLowerInvariant();
                bool enabled = val == "on" || val == "1" || val == "true";
                if (val != "on" && val != "off" && val != "1" && val != "0" && val != "true" && val != "false")
                    return "ERR value must be on/off";
                GameSettingsController ctrl = GameSettingsController.EnsureExists();
                bool ok = ctrl.SetEnabled(a[1], enabled);
                if (!ok) return "ERR unknown setting " + a[1];
                return "OK setting " + a[1] + "=" + (enabled ? "on" : "off");
            }
            return "ERR usage: settings list | settings set <id> on|off";
        }

        string HandleBindings()
        {
            string[] names = { "leftRadial", "rightRadial", "utility", "back", "recenter", "turn" };
            StringBuilder sb = new StringBuilder("OK ");
            for (int i = 0; i < VrKeyBindingProfile.ActionCount && i < names.Length; i++)
            {
                if (i > 0) sb.Append(" | ");
                sb.Append(names[i]).Append('=').Append(VrKeyBindingProfile.GetCurrentLabel(i));
            }
            return sb.ToString();
        }

        // ================================================================== 电子屏（R72）
        string HandleScreens()
        {
            ScreenManager sm = FindObjectOfType<ScreenManager>();
            if (sm == null) return "ERR no ScreenManager";
            StringBuilder sb = new StringBuilder("OK ");
            sb.Append("loaded=").Append(sm.IsLoaded ? "yes" : "no")
              .Append(" source=").Append(string.IsNullOrEmpty(sm.LoadSource) ? "-" : sm.LoadSource)
              .Append(" count=").Append(sm.DisplayCount);
            IList<ScreenDisplay> ds = sm.Displays;
            for (int i = 0; i < ds.Count; i++)
            {
                ScreenDisplay d = ds[i];
                if (d == null) continue;
                sb.Append(" | ").Append(d.DescribeDebug());
            }
            return sb.ToString();
        }

        string HandleScreen(string rest)
        {
            string[] a = SplitArgs(rest);
            if (a.Length < 2) return "ERR usage: screen play|stop|pause|resume <screenId>";
            ScreenManager sm = FindObjectOfType<ScreenManager>();
            if (sm == null) return "ERR no ScreenManager";
            string act = a[0].ToLowerInvariant();
            string id = a[1];
            ScreenDisplay d = sm.GetScreen(id);
            if (d == null) return "ERR screen not found: " + id;
            bool ok;
            switch (act)
            {
                case "play":
                case "resume":
                    ok = sm.PlayScreen(id);
                    return (ok ? "OK " : "ERR play failed ") + d.DescribeDebug();
                case "pause":
                    ok = sm.PauseScreen(id);
                    return (ok ? "OK " : "ERR pause failed ") + d.DescribeDebug();
                case "stop":
                    ok = sm.StopScreen(id);
                    return (ok ? "OK " : "ERR stop failed ") + d.DescribeDebug();
                default:
                    return "ERR usage: screen play|stop|pause|resume <screenId>";
            }
        }

        string HandleMatInfo(string rest)
        {
            string want = rest == null ? string.Empty : rest.Trim();
            ExhibitInfo target = null;
            if (_interactor != null && _interactor.Current != null &&
                (want.Length == 0 || _interactor.Current.exhibitId == want)) target = _interactor.Current;
            if (target == null || (want.Length > 0 && target.exhibitId != want))
            {
                target = null;
                ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
                float best = float.MaxValue;
                Vector3 camPos = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
                int matches = 0;
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] == null || all[i].exhibitId != want) continue;
                    matches++;
                    float d = (all[i].transform.position - camPos).sqrMagnitude - (all[i].gameObject.activeInHierarchy ? 1000000f : 0f);
                    if (d < best) { best = d; target = all[i]; }
                }
                if (want.Length > 0) Debug.Log("[MatInfo] " + want + " matches=" + matches + " pickedActive=" + (target != null && target.gameObject.activeInHierarchy));
            }
            if (target == null) return "ERR matinfo exhibit not found: " + want;
            Renderer[] rs = target.GetComponentsInChildren<Renderer>(true);
            StringBuilder sb = new StringBuilder();
            sb.Append("OK ").Append(target.exhibitId).Append(" renderers=").Append(rs.Length).Append(" active=").Append(target.gameObject.activeInHierarchy);
            int shown = 0;
            HashSet<int> seen = new HashSet<int>();
            for (int i = 0; i < rs.Length && shown < 8; i++)
            {
                Renderer r = rs[i];
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length && shown < 8; m++)
                {
                    Material mat = mats[m];
                    if (mat == null || !seen.Add(mat.GetInstanceID())) continue;
                    shown++;
                    Texture bct = mat.HasProperty("baseColorTexture") ? mat.GetTexture("baseColorTexture") : null;
                    Texture nrt = mat.HasProperty("normalTexture") ? mat.GetTexture("normalTexture") : null;
                    Texture mrt = mat.HasProperty("metallicRoughnessTexture") ? mat.GetTexture("metallicRoughnessTexture") : null;
                    Color bc = mat.HasProperty("baseColorFactor") ? mat.GetColor("baseColorFactor") : Color.black;
                    sb.Append(" | [").Append(shown).Append("] sh=").Append(mat.shader != null ? mat.shader.name : "null")
                      .Append(" mat=").Append(mat.name)
                      .Append(" bc=").Append(bc.r.ToString("F2") + "," + bc.g.ToString("F2") + "," + bc.b.ToString("F2"))
                      .Append(" met=").Append(mat.HasProperty("metallicFactor") ? mat.GetFloat("metallicFactor").ToString("F2") : "-")
                      .Append(" rou=").Append(mat.HasProperty("roughnessFactor") ? mat.GetFloat("roughnessFactor").ToString("F2") : "-")
                      .Append(" bct=").Append(bct == null ? "null" : (bct.width + "x" + bct.height + "#" + bct.GetInstanceID()))
                      .Append(" nrt=").Append(nrt == null ? "null" : (nrt.width + "x" + nrt.height + "#" + nrt.GetInstanceID()))
                      .Append(" mrt=").Append(mrt == null ? "null" : (mrt.width + "x" + mrt.height + "#" + mrt.GetInstanceID()))
                      .Append(" tf=").Append(mat.IsKeywordEnabled("_TEXTURE_TRANSFORM") ? "on" : "off")
                      .Append(" ST=").Append(mat.GetTextureScale("baseColorTexture").x.ToString("F1") + "," + mat.GetTextureScale("baseColorTexture").y.ToString("F1"))
                      .Append(" uv=").Append(mat.HasProperty("baseColorTexture_texCoord") ? mat.GetFloat("baseColorTexture_texCoord").ToString("F0") : "-");
                    if (bct != null)
                    {
                        string avg = SampleTextureAvg(bct);
                        if (avg.Length > 0) sb.Append(" avg=").Append(avg);
                    }
                    if (mat.HasProperty("_MainTex"))
                    {
                        Texture mt = mat.GetTexture("_MainTex");
                        sb.Append(" maintex=").Append(mt == null ? "null" : (mt.width + "x" + mt.height + "#" + mt.GetInstanceID()));
                        if (mt != null) { string ma = SampleTextureAvg(mt); if (ma.Length > 0) sb.Append(" mavg=").Append(ma); }
                    }
                    if (mat.HasProperty("_Color")) sb.Append(" _Color=").Append(mat.GetColor("_Color").ToString());
                    if (mat.HasProperty("_EmissionColor")) sb.Append(" emis=").Append(mat.GetColor("_EmissionColor").ToString()).Append("/kw=").Append(mat.IsKeywordEnabled("_EMISSION"));
                    sb.Append(" layer=").Append(r.gameObject.layer).Append(" lp=").Append(r.lightProbeUsage).Append(" rp=").Append(r.reflectionProbeUsage);
                    MeshRenderer mr = r as MeshRenderer;
                    MaterialPropertyBlock pb = new MaterialPropertyBlock();
                    r.GetPropertyBlock(pb);
                    sb.Append(" type=").Append(r.GetType().Name)
                      .Append(" pbEmpty=").Append(pb.isEmpty);
                    if (!pb.isEmpty)
                    {
                        sb.Append(" pbCol=").Append(pb.GetColor("_Color").ToString())
                          .Append(" pbBase=").Append(pb.GetColor("baseColorFactor").ToString())
                          .Append(" pbEmis=").Append(pb.GetColor("_EmissionColor").ToString());
                    }
                    if (mr != null) sb.Append(" cast=").Append(mr.shadowCastingMode).Append(" recv=").Append(mr.receiveShadows);
                }
            }
            return sb.ToString();
        }

        string HandleMatCmd(string rest)
        {
            string[] a = SplitArgs(rest);
            if (a.Length < 2) return "ERR usage: matcmd <exhibitId> red|notex|notf|unlit|flat";
            string id = a[0], op = a[1].ToLowerInvariant();
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            int found = 0, n = 0;
            for (int ei = 0; ei < all.Length; ei++)
            {
                ExhibitInfo target = all[ei];
                if (target == null || target.exhibitId != id) continue;
                found++;
                if (op == "upn")
                {
                    MeshFilter[] mfs = target.GetComponentsInChildren<MeshFilter>(true);
                    List<Vector3> buf = new List<Vector3>(512);
                    int done = 0;
                    for (int mi = 0; mi < mfs.Length; mi++)
                    {
                        Mesh m = mfs[mi] != null ? mfs[mi].sharedMesh : null;
                        if (m == null || !m.isReadable) continue;
                        buf.Clear(); m.GetNormals(buf);
                        for (int k = 0; k < buf.Count; k++) buf[k] = Vector3.up;
                        m.SetNormals(buf);
                        done++;
                    }
                    return "OK upn meshes=" + done;
                }
                if (op == "flipn")
                {
                    MeshFilter[] mfs = target.GetComponentsInChildren<MeshFilter>(true);
                    List<Vector3> buf = new List<Vector3>(512);
                    int flipped = 0;
                    for (int mi = 0; mi < mfs.Length; mi++)
                    {
                        Mesh m = mfs[mi] != null ? mfs[mi].sharedMesh : null;
                        if (m == null || !m.isReadable) continue;
                        buf.Clear(); m.GetNormals(buf);
                        for (int k = 0; k < buf.Count; k++) buf[k] = -buf[k];
                        m.SetNormals(buf);
                        try { m.RecalculateTangents(); } catch { }
                        flipped++;
                    }
                    return "OK flipn meshes=" + flipped;
                }
                if (op == "recalc")
                {
                    MeshFilter[] mfs = target.GetComponentsInChildren<MeshFilter>(true);
                    List<Vector3> buf = new List<Vector3>(512);
                    StringBuilder rb = new StringBuilder("OK recalc meshes=" + mfs.Length);
                    for (int mi = 0; mi < mfs.Length; mi++)
                    {
                        Mesh m = mfs[mi] != null ? mfs[mi].sharedMesh : null;
                        if (m == null) continue;
                        rb.Append(" [").Append(mi).Append(" ").Append(m.name).Append(" readable=").Append(m.isReadable).Append(" verts=").Append(m.vertexCount);
                        buf.Clear(); m.GetNormals(buf);
                        int valid = 0; for (int k = 0; k < buf.Count; k++) if (buf[k].sqrMagnitude > 1e-6f) valid++;
                        rb.Append(" normals=").Append(buf.Count).Append("/").Append(valid);
                        if (m.isReadable)
                        {
                            m.RecalculateNormals(); m.RecalculateTangents();
                            buf.Clear(); m.GetNormals(buf);
                            int valid2 = 0; for (int k = 0; k < buf.Count; k++) if (buf[k].sqrMagnitude > 1e-6f) valid2++;
                            rb.Append(" after=").Append(valid2);
                        }
                        rb.Append("]");
                    }
                    return rb.ToString();
                }
                Renderer[] rs = target.GetComponentsInChildren<Renderer>(true);
                Debug.Log("[MatCmd] " + id + " #" + found + " active=" + target.gameObject.activeInHierarchy + " pos=" + target.transform.position);
                if (op == "off") { for (int i = 0; i < rs.Length; i++) if (rs[i] != null) rs[i].enabled = false; continue; }
                if (op == "hide") { target.gameObject.SetActive(false); continue; }
                for (int i = 0; i < rs.Length; i++)
                {
                    Renderer r = rs[i]; if (r == null) continue;
                    Material[] mats = r.sharedMaterials;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material mat = mats[m]; if (mat == null) continue;
                        n++;
                        if (op == "red") { mat.SetTexture("baseColorTexture", null); mat.SetColor("baseColorFactor", Color.red); mat.SetFloat("metallicFactor", 0f); }
                        else if (op == "notex") { mat.SetTexture("baseColorTexture", null); mat.SetFloat("metallicFactor", 0f); }
                        else if (op == "notf") { mat.DisableKeyword("_TEXTURE_TRANSFORM"); mat.SetTextureScale("baseColorTexture", Vector2.one); mat.SetTextureOffset("baseColorTexture", Vector2.zero); }
                        else if (op == "flat") { mat.SetTexture("baseColorTexture", null); mat.SetColor("baseColorFactor", new Color(0.6f, 0.4f, 0.2f, 1f)); mat.SetFloat("metallicFactor", 0f); mat.SetFloat("roughnessFactor", 0.65f); }
                        else if (op == "std" || op == "std2" || op == "stdnotex" || op == "stdemit" || op == "stdflip")
                        {
                            Shader sh = Shader.Find("Standard");
                            if (sh == null) return "ERR Standard shader null";
                            Material sm = new Material(sh);
                            if (op == "stdflip")
                            {
                                sm.SetColor("_Color", new Color(0.7f, 0.5f, 0.3f, 1f));
                                sm.SetFloat("_Metallic", 0.0f);
                                sm.SetFloat("_Glossiness", 0.0f);
                                MeshFilter[] fmfs = target.GetComponentsInChildren<MeshFilter>(true);
                                List<Vector3> fbuf = new List<Vector3>(512);
                                for (int fi = 0; fi < fmfs.Length; fi++)
                                {
                                    Mesh fm = fmfs[fi] != null ? fmfs[fi].sharedMesh : null;
                                    if (fm == null || !fm.isReadable) continue;
                                    fbuf.Clear(); fm.GetNormals(fbuf);
                                    for (int k = 0; k < fbuf.Count; k++) fbuf[k] = -fbuf[k];
                                    fm.SetNormals(fbuf);
                                }
                            }
                            if (op == "stdemit")
                            {
                                sm.SetColor("_Color", Color.black);
                                sm.SetColor("_EmissionColor", new Color(1f, 0f, 0f, 1f));
                                sm.EnableKeyword("_EMISSION");
                            }
                            else
                            {
                            if (op != "stdnotex")
                            {
                                Texture bt = mat.HasProperty("baseColorTexture") ? mat.GetTexture("baseColorTexture") : null;
                                if (bt != null) sm.SetTexture("_MainTex", bt);
                            }
                            if (op == "std")
                            {
                                Texture nt = mat.HasProperty("normalTexture") ? mat.GetTexture("normalTexture") : null;
                                if (nt != null) { sm.SetTexture("_BumpMap", nt); sm.EnableKeyword("_NORMALMAP"); }
                            }
                            if (op == "stdnotex") sm.SetColor("_Color", new Color(0.7f, 0.5f, 0.3f, 1f));
                            else
                            {
                                Color c = mat.HasProperty("baseColorFactor") ? mat.GetColor("baseColorFactor") : Color.white;
                                sm.SetColor("_Color", c);
                            }
                            sm.SetFloat("_Metallic", 0.05f);
                            sm.SetFloat("_Glossiness", 0.3f);
                            }
                            mats[m] = sm;
                            r.sharedMaterials = mats;
                        }
                    }
                }
            }
            if (found == 0) return "ERR exhibit not found: " + id;
            return "OK matcmd " + id + " " + op + " objs=" + found + " mats=" + n;
        }

        string HandleHitMat(string rest)
        {
            string[] a = SplitArgs(rest);
            float u = 0.5f, v = 0.5f;
            if (a.Length >= 2)
            {
                float.TryParse(a[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out u);
                float.TryParse(a[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v);
            }
            Camera cam = Camera.main;
            if (cam == null) return "ERR no camera";
            Ray ray = cam.ViewportPointToRay(new Vector3(u, v, 0f));
            RaycastHit[] hits = Physics.RaycastAll(ray, 300f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            StringBuilder sb = new StringBuilder("OK hitmat uv=" + u.ToString("F2") + "," + v.ToString("F2") + " n=" + hits.Length);
            int shown = 0;
            for (int i = 0; i < hits.Length && shown < 5; i++)
            {
                Collider c = hits[i].collider;
                if (c == null) continue;
                Renderer r = c.GetComponentInParent<Renderer>();
                Material m = r != null ? r.sharedMaterial : null;
                Transform t = c.transform; string path = t.name;
                int depth = 0;
                while (t.parent != null && depth++ < 4) { t = t.parent; path = t.name + "/" + path; }
                shown++;
                sb.Append(" | #").Append(shown).Append(" d=").Append(hits[i].distance.ToString("F1"))
                  .Append(" col=").Append(c.name).Append(" path=").Append(path)
                  .Append(" mat=").Append(m != null ? m.name : "-")
                  .Append(" colr=").Append(m != null && m.HasProperty("_Color") ? m.GetColor("_Color").ToString() : "-")
                  .Append(" em=").Append(m != null && m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor").ToString() : "-")
                  .Append(" bs=").Append(r != null ? r.bounds.size.ToString("F1") : "-");
            }
            return sb.ToString();
        }

        string HandleDimMat(string rest)
        {
            string[] a = SplitArgs(rest);
            if (a.Length < 1) return "ERR usage: dimmat <matSubstr> <scale> | dimmat reset";
            Renderer[] rs = FindObjectsOfType<Renderer>();
            if (a[0] == "reset")
            {
                int n = 0;
                for (int i = 0; i < rs.Length; i++)
                {
                    if (rs[i] != null && rs[i].HasPropertyBlock()) { rs[i].SetPropertyBlock(null); n++; }
                }
                return "OK dimmat reset n=" + n;
            }
            string sub = a[0];
            float scale = 0.5f;
            if (a.Length >= 2) float.TryParse(a[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out scale);
            MaterialPropertyBlock pb = new MaterialPropertyBlock();
            int cnt = 0;
            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Material m = r.sharedMaterial;
                if (m == null || !m.HasProperty("_Color")) continue;
                if (m.name.IndexOf(sub, StringComparison.OrdinalIgnoreCase) < 0) continue;
                Color col = m.GetColor("_Color");
                pb.Clear();
                pb.SetColor("_Color", new Color(col.r * scale, col.g * scale, col.b * scale, col.a));
                if (m.HasProperty("_EmissionColor"))
                {
                    Color e = m.GetColor("_EmissionColor");
                    if (e.maxColorComponent > 0.01f) pb.SetColor("_EmissionColor", e * scale);
                }
                r.SetPropertyBlock(pb);
                cnt++;
            }
            return "OK dimmat sub=" + sub + " scale=" + scale.ToString("F2") + " n=" + cnt;
        }

        string HandleRendNear(string rest)
        {
            string[] a = SplitArgs(rest);
            float x = 19f, y = 13.5f, z = -22.5f, rad = 1.5f;
            if (a.Length >= 3)
            {
                float.TryParse(a[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x);
                float.TryParse(a[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out y);
                float.TryParse(a[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out z);
            }
            if (a.Length >= 4) float.TryParse(a[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out rad);
            Vector3 c = new Vector3(x, y, z);
            Renderer[] rs = FindObjectsOfType<Renderer>();
            StringBuilder sb = new StringBuilder("OK rendnear " + c + " r=" + rad);
            int n = 0;
            for (int i = 0; i < rs.Length && n < 30; i++)
            {
                Renderer r = rs[i];
                if (r == null || !r.isVisible) continue;
                string np = r.transform.name;
                if (np.IndexOf("Pedestal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    np.IndexOf("Plaque", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    np.IndexOf("Rib", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                float d = Vector3.Distance(r.bounds.center, c);
                if (d > rad + r.bounds.extents.magnitude) continue;
                n++;
                Transform t = r.transform; string path = t.name;
                ExhibitInfo ei = r.GetComponentInParent<ExhibitInfo>();
                int depth = 0;
                while (t.parent != null && depth++ < 3) { t = t.parent; path = t.name + "/" + path; }
                Material m = r.sharedMaterial;
                MeshRenderer mr = r as MeshRenderer;
                sb.Append(" | ").Append(n).Append(" path=").Append(path)
                  .Append(" en=").Append(r.enabled)
                  .Append(" ei=").Append(ei != null ? ei.exhibitId : "-")
                  .Append(" sh=").Append(m != null && m.shader != null ? m.shader.name : "null")
                  .Append(" mat=").Append(m != null ? m.name : "null")
                  .Append(" col=").Append(m != null && m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor").ToString() : "-")
                  .Append(" pblock=").Append(mr != null && mr.HasPropertyBlock())
                  .Append(" bsize=").Append(r.bounds.size.ToString("F2"));
            }
            return sb.ToString();
        }

        string HandleDisperf(string rest)
        {
            string mode = (rest ?? "").Trim().ToLowerInvariant();
            GameObject root = GameObject.Find("_ExplodeModel");
            string s = "OK disperf " + mode;
            if (mode == "shadows_off")
            {
                if (root != null) foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                QualitySettings.shadows = ShadowQuality.Disable;
                s += " done";
            }
            else if (mode == "canvas_off")
            {
                Canvas[] cs = FindObjectsOfType<Canvas>();
                foreach (Canvas c in cs) c.enabled = false;
                s += " canvases=" + cs.Length;
            }
            else if (mode == "lights_off")
            {
                int n = 0;
                foreach (Light l in FindObjectsOfType<Light>()) { if (l.type != LightType.Directional) { l.enabled = false; n++; } }
                s += " lightsOff=" + n;
            }
            else if (mode == "scale_half")
            {
                UnityEngine.XR.XRSettings.renderViewportScale = 0.5f;
                s += " vp=" + UnityEngine.XR.XRSettings.renderViewportScale;
            }
            else if (mode == "restore")
            {
                QualitySettings.shadows = ShadowQuality.HardOnly;
                UnityEngine.XR.XRSettings.renderViewportScale = 1f;
                s += " restored";
            }
            else s += " unknown";
            return s;
        }

        string HandleExplodeInfo()
        {
            GameObject root = GameObject.Find("_ExplodeModel");
            if (root == null) return "ERR no _ExplodeModel";
            Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
            int active = 0, totalVerts = 0, huge = 0;
            Bounds total = new Bounds(root.transform.position, Vector3.zero);
            string top = "";
            float maxSize = 0f;
            foreach (Renderer r in rs)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                active++;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                int vc = mf != null && mf.sharedMesh != null ? mf.sharedMesh.vertexCount : 0;
                totalVerts += vc;
                Vector3 sz = r.bounds.size;
                float m = Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z));
                total.Encapsulate(r.bounds);
                if (m > 5f) huge++;
                if (m > maxSize) { maxSize = m; top = r.name + " size=" + sz.ToString("F1") + " ws=" + r.transform.lossyScale.ToString("E1") + " vc=" + vc + " sh=" + (r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : "-"); }
            }
            return "OK explode rends=" + rs.Length + " active=" + active + " verts=" + totalVerts + " bounds=" + total.size.ToString("F1") + " huge=" + huge + " max=" + top;
        }

        string HandleHier(string id)
        {
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            foreach (ExhibitInfo ei in all)
            {
                if (ei == null || ei.exhibitId != id) continue;
                string s = "OK hier " + id;
                Renderer[] rs = ei.GetComponentsInChildren<Renderer>(true);
                s += " rends=" + rs.Length;
                int shown = 0;
                foreach (Renderer r in rs)
                {
                    if (r == null) continue;
                    if (shown >= 11) break;
                    string path = r.name;
                    Transform t = r.transform.parent; int d = 0;
                    while (t != null && t != ei.transform && d < 8) { path = t.name + "(" + t.localScale.x.ToString("E2") + ")/" + path; t = t.parent; d++; }
                    string meshInfo = "";
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) meshInfo = " vb=" + mf.sharedMesh.bounds.size.ToString("F2") + " vc=" + mf.sharedMesh.vertexCount;
                    s += "\n  " + path + " ls=" + r.transform.localScale.x.ToString("E2") + " ws=" + r.transform.lossyScale.x.ToString("E2") + " wb=" + r.bounds.size.ToString("F2") + " act=" + r.gameObject.activeInHierarchy + " en=" + r.enabled + meshInfo;
                    shown++;
                }
                Transform p = ei.transform; string chain = "";
                int k = 0;
                while (p != null && k < 5) { chain += " / " + p.name + ":" + p.localScale.ToString("F3"); p = p.parent; k++; }
                s += "\n  chainRoot" + chain;
                return s;
            }
            return "ERR hier no " + id;
        }

        string HandleProbe6()
        {
            Shader std = Shader.Find("Standard");
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            string info = "OK probe6";
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].exhibitId != "zodiac_ox") continue;
                Renderer[] rs = all[i].GetComponentsInChildren<Renderer>(true);
                foreach (Renderer r in rs)
                {
                    if (r == null) continue;
                    Vector3 ls = r.transform.lossyScale;
                    float k = Mathf.Abs(ls.x);
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    Mesh om = mf.sharedMesh;
                    Vector3[] v = om.vertices;
                    for (int j = 0; j < v.Length; j++) v[j] *= k;
                    Mesh nm = new Mesh(); nm.name = "ScaledProbe";
                    nm.vertices = v; nm.triangles = om.triangles;
                    nm.RecalculateNormals(); nm.RecalculateTangents(); nm.RecalculateBounds();
                    GameObject g = new GameObject("P_Scaled");
                    g.AddComponent<MeshFilter>().sharedMesh = nm;
                    MeshRenderer mr = g.AddComponent<MeshRenderer>();
                    Material m = new Material(std); m.SetColor("_Color", new Color(0.7f, 0.5f, 0.3f, 1f)); m.SetFloat("_Metallic", 0f); m.SetFloat("_Glossiness", 0f);
                    mr.sharedMaterial = m;
                    g.transform.position = r.bounds.center + new Vector3(0, 0, 1.3f);
                    g.transform.rotation = Quaternion.identity;
                    g.transform.localScale = Vector3.one;
                    info += " k=" + k.ToString("E2") + " made";
                    break;
                }
                break;
            }
            return info;
        }

        string HandleProbe5()
        {
            Shader std = Shader.Find("Standard");
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            string info = "OK probe5";
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].exhibitId != "zodiac_ox") continue;
                Renderer[] rs = all[i].GetComponentsInChildren<Renderer>(true);
                foreach (Renderer r in rs)
                {
                    if (r == null) continue;
                    Vector3 ls = r.transform.lossyScale;
                    Vector3 eu = r.transform.eulerAngles;
                    info += " ls=" + ls.ToString("F4") + " eu=" + eu.ToString("F1") + " det=" + (Quaternion.Euler(eu) == Quaternion.identity ? "id" : "na");
                    info += " chain:";
                    Transform t = r.transform; int depth = 0;
                    while (t != null && depth < 6) { info += " " + t.name + "(" + t.localScale.ToString("F3") + ")"; t = t.parent; depth++; }
                    Vector3 center = r.bounds.center;
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    Mesh om = mf.sharedMesh;
                    Mesh nm = new Mesh(); nm.name = "BakeProbe";
                    nm.vertices = om.vertices; nm.triangles = om.triangles; nm.RecalculateNormals(); nm.RecalculateBounds();
                    GameObject g1 = new GameObject("P_AbsScale");
                    g1.AddComponent<MeshFilter>().sharedMesh = nm;
                    MeshRenderer mr1 = g1.AddComponent<MeshRenderer>();
                    Material m1 = new Material(std); m1.SetColor("_Color", new Color(0.7f, 0.5f, 0.3f, 1f)); m1.SetFloat("_Metallic", 0f); m1.SetFloat("_Glossiness", 0f);
                    mr1.sharedMaterial = m1;
                    g1.transform.position = center + new Vector3(0, 0, 1.2f);
                    g1.transform.rotation = Quaternion.identity;
                    g1.transform.localScale = new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));

                    GameObject g2 = new GameObject("P_OrigRot");
                    g2.AddComponent<MeshFilter>().sharedMesh = nm;
                    MeshRenderer mr2 = g2.AddComponent<MeshRenderer>();
                    mr2.sharedMaterial = m1;
                    g2.transform.position = center + new Vector3(1.4f, 0, 0);
                    g2.transform.rotation = r.transform.rotation;
                    g2.transform.localScale = new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));
                    info += " made2 bounds=" + r.bounds.size.ToString("F3");
                    break;
                }
                break;
            }
            return info;
        }

        string HandleProbe4()
        {
            Shader std = Shader.Find("Standard");
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            string info = "OK probe4";
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].exhibitId != "zodiac_ox") continue;
                Renderer[] rs = all[i].GetComponentsInChildren<Renderer>(true);
                foreach (Renderer r in rs)
                {
                    if (r == null) continue;
                    Vector3 center = r.bounds.center;
                    info += " lp=" + r.lightProbeUsage + " rp=" + r.reflectionProbeUsage + " anchor=" + (r.probeAnchor != null) + " lm=" + r.lightmapIndex + " rlm=" + r.realtimeLightmapIndex;
                    string pcount = "null";
                    try { pcount = LightmapSettings.lightProbes.count + "/" + LightmapSettings.lightProbes.positions.Length; } catch { pcount = "err"; }
                    info += " probes=" + pcount + " ambMode=" + RenderSettings.ambientMode + " probeObj=" + (LightmapSettings.lightProbes != null);
                    GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    sphere.name = "ProbeSphere";
                    sphere.transform.position = center + new Vector3(0, 1.4f, 0);
                    sphere.transform.localScale = Vector3.one * 0.35f;
                    Material sm = new Material(std);
                    sm.SetColor("_Color", new Color(0.7f, 0.5f, 0.3f, 1f));
                    sm.SetFloat("_Metallic", 0f); sm.SetFloat("_Glossiness", 0f);
                    sphere.GetComponent<Renderer>().sharedMaterial = sm;

                    GameObject dup = Instantiate(r.gameObject, r.transform.parent);
                    dup.name = "ProbeLPOff";
                    dup.transform.position = center + new Vector3(-1.5f, 0, 0);
                    Material dm = new Material(std);
                    dm.SetColor("_Color", new Color(0.7f, 0.5f, 0.3f, 1f));
                    dm.SetFloat("_Metallic", 0f); dm.SetFloat("_Glossiness", 0f);
                    Renderer dr = dup.GetComponent<Renderer>();
                    dr.sharedMaterial = dm;
                    dr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    dr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                    info += " sphereMade dupMade";
                    break;
                }
                break;
            }
            return info;
        }

        string HandleProbe3()
        {
            Shader std = Shader.Find("Standard");
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            string info = "OK probe3";
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].exhibitId != "zodiac_ox") continue;
                Renderer[] rs = all[i].GetComponentsInChildren<Renderer>(true);
                foreach (Renderer r in rs)
                {
                    if (r == null) continue;
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    Mesh om = mf != null ? mf.sharedMesh : null;
                    if (om == null) continue;
                    Vector3 center = r.bounds.center;
                    Vector3[] v = om.vertices;
                    int[] t = om.triangles;

                    GameObject Make(string nm, Vector3[] normals, int[] tris, Color col, Vector3 wpos)
                    {
                        Mesh m = new Mesh(); m.name = nm;
                        m.vertices = v; m.triangles = tris; m.normals = normals; m.RecalculateTangents(); m.RecalculateBounds();
                        GameObject g = Instantiate(r.gameObject, r.transform.parent);
                        g.name = nm;
                        g.transform.position = wpos;
                        g.GetComponent<MeshFilter>().sharedMesh = m;
                        Material mat = new Material(std);
                        mat.SetColor("_Color", col); mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Glossiness", 0f);
                        g.GetComponent<Renderer>().sharedMaterial = mat;
                        return g;
                    }
                    Mesh tmp = new Mesh(); tmp.vertices = v; tmp.triangles = t; tmp.RecalculateNormals();
                    Vector3[] rec = tmp.normals;
                    Vector3[] up = new Vector3[v.Length]; for (int k = 0; k < up.Length; k++) up[k] = Vector3.up;
                    Vector3[] neg = new Vector3[v.Length]; for (int k = 0; k < neg.Length; k++) neg[k] = -rec[k];
                    int[] rev = new int[t.Length]; for (int k = 0; k < t.Length; k += 3) { rev[k] = t[k]; rev[k + 1] = t[k + 2]; rev[k + 2] = t[k + 1]; }
                    Make("P_Up", up, t, new Color(0.7f, 0.5f, 0.3f), center + new Vector3(-1.5f, 0, 0));
                    Make("P_Neg", neg, t, new Color(0.7f, 0.5f, 0.3f), center + new Vector3(1.5f, 0, 0));
                    Make("P_Wind", rec, rev, new Color(0.7f, 0.5f, 0.3f), center + new Vector3(0, 0.95f, 0));
                    info += " made3";
                    break;
                }
                break;
            }
            return info;
        }

        string HandleProbe2()
        {
            Shader std = Shader.Find("Standard");
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            string info = "OK probe2";
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].exhibitId != "zodiac_ox") continue;
                Renderer[] rs = all[i].GetComponentsInChildren<Renderer>(true);
                foreach (Renderer r in rs)
                {
                    if (r == null) continue;
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    Mesh om = mf != null ? mf.sharedMesh : null;
                    if (om == null) continue;
                    Mesh nm = new Mesh();
                    nm.name = "ProbeFreshMesh";
                    Vector3[] v = om.vertices;
                    int[] t = om.triangles;
                    nm.vertices = v;
                    nm.triangles = t;
                    nm.RecalculateNormals();
                    nm.RecalculateTangents();
                    nm.RecalculateBounds();
                    Vector3[] nn = nm.normals;
                    float avg = 0f; for (int k = 0; k < nn.Length; k++) avg += nn[k].magnitude;
                    avg = nn.Length > 0 ? avg / nn.Length : 0f;
                    GameObject dup = Instantiate(r.gameObject, r.transform.parent);
                    dup.name = "ProbeFresh";
                    dup.transform.localPosition = r.transform.localPosition + new Vector3(-0.95f, 0, 0);
                    dup.GetComponent<MeshFilter>().sharedMesh = nm;
                    Material dm = new Material(std);
                    dm.SetColor("_Color", new Color(0.7f, 0.5f, 0.3f, 1f));
                    dm.SetFloat("_Metallic", 0f); dm.SetFloat("_Glossiness", 0f);
                    dup.GetComponent<Renderer>().sharedMaterial = dm;
                    info += " readable=" + om.isReadable + " verts=" + om.vertexCount + " sub=" + om.subMeshCount + " mats=" + r.sharedMaterials.Length + " origN=" + om.normals.Length + " newN=" + nn.Length + " avg=" + avg.ToString("F2") + " freshMade";
                    break;
                }
                break;
            }
            return info;
        }

        string HandleProbe()
        {
            Shader std = Shader.Find("Standard");
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "ProbeCube";
            cube.transform.position = new Vector3(18.1f, 14.4f, -22.5f);
            cube.transform.localScale = Vector3.one * 0.35f;
            Material cm = new Material(std);
            cm.SetColor("_Color", new Color(0.2f, 0.8f, 0.2f, 1f));
            cm.SetFloat("_Metallic", 0f); cm.SetFloat("_Glossiness", 0f);
            cube.GetComponent<Renderer>().sharedMaterial = cm;

            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            string info = "OK probe cube";
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || all[i].exhibitId != "zodiac_ox") continue;
                Renderer[] rs = all[i].GetComponentsInChildren<Renderer>(true);
                foreach (Renderer r in rs)
                {
                    if (r == null) continue;
                    info += " oxRl=" + r.renderingLayerMask + " lmIdx=" + r.lightmapIndex;
                    GameObject dup = Instantiate(r.gameObject, r.transform.parent);
                    dup.name = "ProbeDup";
                    dup.transform.localPosition = r.transform.localPosition + new Vector3(0.95f, 0, 0);
                    Material dm = new Material(std);
                    dm.SetColor("_Color", new Color(0.7f, 0.5f, 0.3f, 1f));
                    dm.SetFloat("_Metallic", 0f); dm.SetFloat("_Glossiness", 0f);
                    dup.GetComponent<Renderer>().sharedMaterial = dm;
                    info += " dupMade";
                    break;
                }
                break;
            }
            return info;
        }

        string HandleLightInfo()
        {
            StringBuilder sb = new StringBuilder("OK lightinfo");
            sb.Append(" ambient=").Append(RenderSettings.ambientMode).Append(":").Append(RenderSettings.ambientLight)
              .Append(" ai=").Append(RenderSettings.ambientIntensity.ToString("F2"))
              .Append(" pixelLights=").Append(QualitySettings.pixelLightCount).Append(" path=").Append(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null ? "SRP" : "BuiltIn")
              .Append(" shadows=").Append(QualitySettings.shadows)
              .Append(" sky=").Append(RenderSettings.skybox != null ? RenderSettings.skybox.name : "null")
              .Append(" reflMode=").Append(RenderSettings.defaultReflectionMode)
              .Append(" refl=").Append(RenderSettings.customReflectionTexture != null ? RenderSettings.customReflectionTexture.name : "null")
              .Append(" reflInt=").Append(RenderSettings.reflectionIntensity.ToString("F2"))
              .Append(" fog=").Append(RenderSettings.fog ? RenderSettings.fogColor.ToString() : "off");
            Light[] lights = FindObjectsOfType<Light>();
            int n = 0;
            for (int i = 0; i < lights.Length && n < 18; i++)
            {
                Light l = lights[i];
                if (l == null || !l.enabled) continue;
                n++;
                sb.Append(" | L").Append(n).Append(" ").Append(l.type).Append(" c=").Append(l.color.ToString())
                  .Append(" i=").Append(l.intensity.ToString("F2")).Append(" r=").Append(l.range.ToString("F1"))
                  .Append(" mask=").Append(l.cullingMask).Append(" mode=").Append(l.renderMode)
                  .Append(" pos=").Append(l.transform.position.ToString("F1")).Append(" name=").Append(l.name);
            }
            return sb.ToString();
        }

        static string SampleTextureAvg(Texture tex)
        {
            if (tex == null) return string.Empty;
            RenderTexture rt = null;
            Texture2D tmp = null;
            RenderTexture prev = RenderTexture.active;
            try
            {
                rt = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                tmp = new Texture2D(8, 8, TextureFormat.RGBA32, false, false);
                tmp.ReadPixels(new Rect(0, 0, 8, 8), 0, 0, false);
                tmp.Apply(false, false);
                Color32[] px = tmp.GetPixels32();
                long rr = 0, gg = 0, bb = 0;
                for (int i = 0; i < px.Length; i++) { rr += px[i].r; gg += px[i].g; bb += px[i].b; }
                int n = Mathf.Max(1, px.Length);
                return (rr / n) + "," + (gg / n) + "," + (bb / n);
            }
            catch { return string.Empty; }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (tmp != null) Destroy(tmp);
            }
        }

        // ================================================================== 音频导览 / 保活 / 性能（R76）
        string HandleAudio(string rest)
        {
            ResolveRefs();
            ExhibitAudioGuide ag = AudioGuide();
            if (ag == null) return "ERR ExhibitAudioGuide missing";
            string sub = rest.Trim().ToLowerInvariant();
            if (sub.Length == 0 || sub == "status")
                return "OK " + AudioSummary(ag);
            switch (sub)
            {
                case "play":
                    if (!ag.IsPlaying)
                    {
                        if (ag.IsPaused) ag.TogglePlay();
                        else if (ag.IsAttached) ag.TogglePlay();
                        else return "ERR no attached exhibit (open info panel first)";
                    }
                    break;
                case "pause":
                    if (ag.IsPlaying) ag.TogglePlay();
                    break;
                case "toggle":
                    if (!ag.IsAttached) return "ERR no attached exhibit (open info panel first)";
                    ag.TogglePlay();
                    break;
                case "replay":
                    if (!ag.IsAttached) return "ERR no attached exhibit (open info panel first)";
                    ag.Replay();
                    break;
                case "stop":
                    ag.StopPlaybackForSettings();
                    break;
                default:
                    return "ERR usage: audio play|pause|toggle|replay|stop|status";
            }
            return "OK audio " + sub + " " + AudioSummary(ag);
        }

        ExhibitAudioGuide AudioGuide()
        {
            ExhibitAudioGuide ag = FindObjectOfType<ExhibitAudioGuide>();
            return ag;
        }

        static string AudioCatalogState(ExhibitAudioGuide ag)
        {
            return ag.CatalogFailed ? "failed" : (ag.CatalogReady ? "ready" : (ag.IsLoading ? "loading" : "idle"));
        }

        static string AudioSummary(ExhibitAudioGuide ag)
        {
            return "exhibit=" + (ag.ActiveExhibitId ?? "")
                   + " voice=" + (ag.ActiveVoiceoverId ?? "")
                   + " catalog=" + AudioCatalogState(ag)
                   + " state=" + (ag.StatusText ?? "").Replace(" ", "_")
                   + " playing=" + (ag.IsPlaying ? "1" : "0")
                   + " paused=" + (ag.IsPaused ? "1" : "0")
                   + " attached=" + (ag.IsAttached ? "1" : "0")
                   + " count=" + ag.CatalogCount;
        }

        void ApplyKeepAwake(bool on)
        {
            _keepAwake = on;
            Screen.sleepTimeout = on ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
        }

        string HandleKeepAwake(string rest)
        {
            string a = rest.Trim().ToLowerInvariant();
            if (a == "on" || a == "1" || a == "true") { ApplyKeepAwake(true); return "OK keepawake=on sleepTimeout=" + Screen.sleepTimeout; }
            if (a == "off" || a == "0" || a == "false") { ApplyKeepAwake(false); return "OK keepawake=off sleepTimeout=" + Screen.sleepTimeout; }
            return "OK keepawake=" + (_keepAwake ? "on" : "off") + " sleepTimeout=" + Screen.sleepTimeout;
        }

        string HandlePerf(string rest)
        {
            string[] a = SplitArgs(rest);
            string sub = a.Length > 0 ? a[0].ToLowerInvariant() : "status";
            if (sub == "start")
            {
                float sec = 10f;
                if (a.Length > 1) TryFloat(a[1], out sec);
                sec = Mathf.Clamp(sec, 1f, 120f);
                _perfLabel = a.Length > 2 ? a[2] : "perf";
                _perfDuration = sec;
                _perfFrameMs.Clear();
                _perfFrameMs.Capacity = Mathf.Max(4096, Mathf.CeilToInt(sec * 120f));
                _perfStartAt = Time.unscaledTime;
                _perfRunning = true;
                return "OK perf started label=" + _perfLabel + " seconds=" + F(sec);
            }
            if (sub == "stop")
            {
                if (!_perfRunning) return "OK perf not running " + PerfSummary();
                FinishPerf("stop");
                return "OK perf stopped " + PerfSummary();
            }
            if (sub == "status" || sub == "") return "OK perf " + PerfSummary();
            return "ERR usage: perf start [sec] [label]|stop|status";
        }

        void SamplePerfFrame()
        {
            if (!_perfRunning) return;
            _perfFrameMs.Add(Time.unscaledDeltaTime * 1000f);
            if (Time.unscaledTime - _perfStartAt >= _perfDuration) FinishPerf("duration");
        }

        void FinishPerf(string why)
        {
            if (!_perfRunning) return;
            _perfRunning = false;
            int n = _perfFrameMs.Count;
            if (n == 0)
            {
                _perfSamples = 0; _perfAvgFps = _perfMinFps = _perfP95Ms = _perfMaxMs = _perfSlowPct = 0f;
                Log("perf " + _perfLabel + " (" + why + ") no samples");
                return;
            }
            float[] arr = _perfFrameMs.ToArray();
            double sum = 0; float max = 0f; int slow = 0;
            for (int i = 0; i < n; i++)
            {
                float ms = arr[i];
                sum += ms;
                if (ms > max) max = ms;
                if (ms > 33.333f) slow++;
            }
            Array.Sort(arr);
            int idx95 = Mathf.Clamp(Mathf.CeilToInt(0.95f * n) - 1, 0, n - 1);
            float avgMs = (float)(sum / n);
            _perfSamples = n;
            _perfAvgFps = avgMs > 0.0001f ? 1000f / avgMs : 0f;
            _perfMinFps = max > 0.0001f ? 1000f / max : 0f;
            _perfP95Ms = arr[idx95];
            _perfMaxMs = max;
            _perfSlowPct = 100f * slow / n;
            Log("perf " + _perfLabel + " (" + why + ") " + PerfSummary());
        }

        string PerfSummary()
        {
            string s = "label=" + _perfLabel
                       + " running=" + (_perfRunning ? "1" : "0")
                       + " samples=" + (_perfRunning ? _perfFrameMs.Count : _perfSamples)
                       + " avgFps=" + F(_perfAvgFps)
                       + " minFps=" + F(_perfMinFps)
                       + " p95Ms=" + F(_perfP95Ms)
                       + " maxMs=" + F(_perfMaxMs)
                       + " slow33=" + F(_perfSlowPct) + "%";
            if (_perfRunning) s += " elapsed=" + F(Time.unscaledTime - _perfStartAt) + "/" + F(_perfDuration) + "s";
            return s;
        }

        // ================================================================== 巡馆
        void RebuildTourStops()
        {
            _tourStops.Clear();
            ResolveRefs();
            if (_hud == null) return;
            _hud.RefreshDynamicHotspots();
            int n = _hud.HotspotCount;
            for (int i = 0; i < n; i++)
            {
                PanoramaHUD.Hotspot h = _hud.hotspots[i];
                TourStop s = new TourStop
                {
                    index = i,
                    title = _hud.HotspotTitle(i) ?? ("热点" + i),
                    position = h.position,
                    yaw = h.yaw,
                };
                _tourStops.Add(s);
            }
        }

        string HandleTour(string rest)
        {
            string[] a = SplitArgs(rest);
            if (a.Length == 0) return "ERR usage: tour start|stop|pause|resume|next|prev|goto|list|status|dwell|shots";
            string sub = a[0].ToLowerInvariant();
            switch (sub)
            {
                case "list":
                    RebuildTourStops();
                    if (_tourStops.Count == 0) return "ERR no tour stops";
                    {
                        StringBuilder sb = new StringBuilder("OK count=" + _tourStops.Count);
                        for (int i = 0; i < _tourStops.Count; i++)
                        {
                            TourStop s = _tourStops[i];
                            sb.Append(" | ").Append(i).Append(' ').Append(s.title)
                              .Append(" @(").Append(F(s.position.x)).Append(',').Append(F(s.position.y)).Append(',').Append(F(s.position.z))
                              .Append(") yaw=").Append(F(s.yaw));
                        }
                        return sb.ToString();
                    }
                case "start":
                    {
                        int idx = 0;
                        if (a.Length > 1) int.TryParse(a[1], out idx);
                        return StartTour(idx);
                    }
                case "stop":
                    StopTourInternal(true);
                    return "OK tour stopped";
                case "pause":
                    if (_tourRunning) _tourPaused = true;
                    return "OK tour paused=" + (_tourPaused ? "1" : "0");
                case "resume":
                    if (_tourRunning) _tourPaused = false;
                    return "OK tour paused=" + (_tourPaused ? "1" : "0");
                case "next":
                    if (_tourStops.Count == 0) RebuildTourStops();
                    if (_tourStops.Count == 0) return "ERR no tour stops";
                    if (_tourRunning) { _tourPaused = false; GoTourIndex((_tourIndex + 1) % _tourStops.Count); }
                    return "OK tour next index=" + _tourIndex + " title=" + (_tourStops.Count > 0 ? _tourStops[_tourIndex].title : "");
                case "prev":
                    if (_tourStops.Count == 0) RebuildTourStops();
                    if (_tourStops.Count == 0) return "ERR no tour stops";
                    if (_tourRunning) { _tourPaused = false; GoTourIndex((_tourIndex - 1 + _tourStops.Count) % _tourStops.Count); }
                    return "OK tour prev index=" + _tourIndex + " title=" + (_tourStops.Count > 0 ? _tourStops[_tourIndex].title : "");
                case "goto":
                    {
                        if (a.Length < 2) return "ERR usage: tour goto <index|titlePart>";
                        if (_tourStops.Count == 0) RebuildTourStops();
                        if (_tourStops.Count == 0) return "ERR no tour stops";
                        int idx;
                        if (!int.TryParse(a[1], out idx))
                        {
                            idx = -1;
                            for (int i = 0; i < _tourStops.Count; i++)
                                if ((_tourStops[i].title ?? "").IndexOf(a[1], StringComparison.OrdinalIgnoreCase) >= 0) { idx = i; break; }
                            if (idx < 0) return "ERR tour stop not found: " + a[1];
                        }
                        if (idx < 0 || idx >= _tourStops.Count) return "ERR tour index out of range 0.." + (_tourStops.Count - 1);
                        if (!_tourRunning) StartTour(idx);
                        else { _tourPaused = false; GoTourIndex(idx); }
                        return "OK tour goto " + idx + " title=" + _tourStops[idx].title;
                    }
                case "dwell":
                    {
                        float v;
                        if (a.Length < 2 || !TryFloat(a[1], out v)) return "ERR usage: tour dwell <seconds>";
                        _tourDwell = Mathf.Clamp(v, 0.3f, 30f);
                        return "OK tour dwell=" + F(_tourDwell);
                    }
                case "shots":
                    if (a.Length < 2) return "OK tour shots=" + (_tourShots ? "on" : "off");
                    _tourShots = a[1].ToLowerInvariant() != "off" && a[1] != "0";
                    return "OK tour shots=" + (_tourShots ? "on" : "off");
                case "status":
                    return "OK " + StatusJson();
                default:
                    return "ERR unknown tour subcommand " + sub;
            }
        }

        string StartTour(int startIndex)
        {
            RebuildTourStops();
            if (_tourStops.Count == 0) return "ERR no tour stops (hotspots unavailable)";
            if (!_viewFrozen && _controller != null)
            {
                SetFreezeViewInternal(true);
                _tourFrozeView = true;
            }
            _tourRunning = true;
            _tourPaused = false;
            _tourGraceUntil = 0f;
            _tourShotCounter = 0;
            startIndex = Mathf.Clamp(startIndex, 0, _tourStops.Count - 1);
            GoTourIndex(startIndex);
            return "OK tour started index=" + _tourIndex + " count=" + _tourStops.Count + " title=" + _tourStops[_tourIndex].title;
        }

        void StopTourInternal(bool announce)
        {
            bool was = _tourRunning;
            _tourRunning = false;
            _tourPaused = false;
            if (_tourFrozeView)
            {
                _tourFrozeView = false;
                SetFreezeViewInternal(false);
            }
            if (was && announce)
            {
                ExhibitWorldUI.Toast("自动巡馆已停止", 1.6f);
                Log("tour stopped");
            }
        }

        void GoTourIndex(int idx)
        {
            if (_tourStops.Count == 0) return;
            idx = Mathf.Clamp(idx, 0, _tourStops.Count - 1);
            _tourIndex = idx;
            _tourStepTime = 0f;
            _tourShotDone = false;
            TourStop s = _tourStops[idx];
            if (_hud != null) _hud.TeleportTo(s.index);
            if (_controller != null) _controller.SetLook(s.yaw, 0f);
            if (_viewFrozen) ForceCameraLocalRotation(0f);
            ExhibitWorldUI.Toast("巡馆 " + (idx + 1) + "/" + _tourStops.Count + " · " + s.title, 1.6f);
            Log("tour step " + idx + "/" + _tourStops.Count + " " + s.title);
        }

        void UpdateTour()
        {
            if (!_tourRunning || _tourPaused) return;
            if (Time.unscaledTime < _tourGraceUntil) return;
            if (_tourStops.Count == 0) { StopTourInternal(false); return; }

            // 传送落点属于某个展厅（含动态厅）时先等它切换/加载完成，再开始本景点的停留计时与抓帧，
            // 避免 1~2 秒一站的自动巡馆出现「人到了新厅但展厅内容还是上一厅」。
            HallManager hm = HallManager.Instance;
            if (hm != null)
            {
                if (hm.IsSwitching) return;
                RequestHallSyncAtPlayer();
                if (hm.IsSwitching) return;
            }

            _tourStepTime += Time.unscaledDeltaTime;
            if (_tourShots && !_tourShotDone && _tourStepTime >= 0.35f)
            {
                _tourShotDone = true;
                string name = "tour_" + _tourShotCounter.ToString("00", CultureInfo.InvariantCulture) + "_hotspot" + _tourIndex.ToString("00", CultureInfo.InvariantCulture);
                _tourShotCounter++;
                string p = CaptureScreenshotFile(name);
                if (!string.IsNullOrEmpty(p)) Log("tour shot " + p);
            }
            float dwell = Mathf.Max(0.6f, _tourDwell);
            if (_tourStepTime >= dwell)
            {
                if (_tourIndex + 1 < _tourStops.Count)
                {
                    GoTourIndex(_tourIndex + 1);
                }
                else
                {
                    _tourRunning = false;
                    _tourPaused = false;
                    if (_tourFrozeView)
                    {
                        _tourFrozeView = false;
                        SetFreezeViewInternal(false);
                    }
                    ExhibitWorldUI.Toast("自动巡馆完成 · 共 " + _tourStops.Count + " 站", 2.4f);
                    Log("tour finished count=" + _tourStops.Count);
                }
            }
        }

        void GraceTour(float seconds)
        {
            if (_tourRunning) _tourGraceUntil = Mathf.Max(_tourGraceUntil, Time.unscaledTime + Mathf.Max(1.0f, seconds));
        }

        // ================================================================== 截图
        string HandleShot(string rest)
        {
            string name = rest.Trim();
            string path = CaptureScreenshotFile(name);
            if (string.IsNullOrEmpty(path)) return "ERR screenshot failed";
            return "OK shot path=" + path;
        }

        string CaptureScreenshotFile(string rawName)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "bridge_shots");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string name = SanitizeName(rawName);
                if (name.Length == 0) name = "shot_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
                string rel = "bridge_shots/" + name + ".png";
                string path = Path.Combine(Application.persistentDataPath, rel);
                // Android 上 ScreenCapture 会相对 persistentDataPath 解析文件名；传绝对路径会被拼成
                // "<persistentDataPath>/storage/emulated/0/..." 导致 Failed to store screen shot。
                if (Application.platform == RuntimePlatform.Android)
                    ScreenCapture.CaptureScreenshot(rel, 1);
                else
                    ScreenCapture.CaptureScreenshot(path, 1);
                return path;
            }
            catch (Exception e)
            {
                Log("shot failed " + e.Message);
                return null;
            }
        }

        string HandleStereo(string rest)
        {
            string name = SanitizeName(rest.Trim());
            if (name.Length == 0) name = "stereo_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
            string dir = Path.Combine(Application.persistentDataPath, "bridge_shots");
            string err;
            string[] files = CaptureStereoPair(dir, name, out err);
            if (files == null) return "ERR stereo " + err;
            return "OK stereo left=" + files[0] + " right=" + files[1];
        }

        /// <summary>离屏双目抓帧：用主相机位姿左右各偏移 3.2cm 渲染 1024x1024 PNG（仅调试桥测试用）。</summary>
        string[] CaptureStereoPair(string dir, string name, out string error)
        {
            error = null;
            Camera src = null;
            ResolveRefs();
            if (_controller != null && _controller.cameraPivot != null)
                src = _controller.cameraPivot.GetComponentInChildren<Camera>(true);
            if (src == null) src = Camera.main;
            if (src == null) { error = "no camera"; return null; }
            try
            {
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string[] paths = new string[2];
                const int size = 1024;
                const float halfIpd = 0.032f;
                for (int side = 0; side < 2; side++)
                {
                    string path = Path.Combine(dir, name + (side == 0 ? "_left" : "_right") + ".png");
                    GameObject go = new GameObject("_BridgeEyeCam");
                    go.hideFlags = HideFlags.HideAndDontSave;
                    RenderTexture rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32);
                    rt.antiAliasing = 1;
                    Texture2D tex = null;
                    try
                    {
                        Camera cam = go.AddComponent<Camera>();
                        cam.CopyFrom(src);
                        cam.enabled = false;
                        cam.stereoTargetEye = StereoTargetEyeMask.None;
                        cam.targetTexture = rt;
                        cam.aspect = 1f;
                        cam.rect = new Rect(0f, 0f, 1f, 1f);
                        go.transform.position = src.transform.position + src.transform.right * (side == 0 ? -halfIpd : halfIpd);
                        go.transform.rotation = Quaternion.LookRotation(src.transform.forward, src.transform.up);
                        cam.Render();
                        RenderTexture.active = rt;
                        tex = new Texture2D(size, size, TextureFormat.RGB24, false);
                        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                        tex.Apply();
                        File.WriteAllBytes(path, tex.EncodeToPNG());
                        paths[side] = path;
                    }
                    finally
                    {
                        RenderTexture.active = null;
                        camCleanup(go, rt, tex);
                    }
                }
                return paths;
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
                Log("stereo failed " + error);
                return null;
            }
        }

        static void camCleanup(GameObject go, RenderTexture rt, Texture2D tex)
        {
            try { if (rt != null) { rt.Release(); Destroy(rt); } } catch (Exception) { }
            try { if (tex != null) Destroy(tex); } catch (Exception) { }
            try { if (go != null) Destroy(go); } catch (Exception) { }
        }

        static string SanitizeName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            StringBuilder sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length && sb.Length < 64; i++)
            {
                char c = raw[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                sb.Append(ok ? char.ToLowerInvariant(c) : '_');
            }
            return sb.ToString().Trim('_');
        }

        // ================================================================== 状态
        string StatusJson()
        {
            ResolveRefs();
            BridgeStatus s = new BridgeStatus();
            s.frame = Time.frameCount;
            s.fps = _fps;
            s.sim = IsSimActive();
            s.mode = _router != null ? _router.mode.ToString() : "missing";
            s.frozen = _viewFrozen;
            if (_controller != null)
            {
                Vector3 p = _controller.transform.position;
                s.px = p.x; s.py = p.y; s.pz = p.z;
                s.yaw = _controller.CurrentYaw;
                s.pitch = _controller.CurrentPitch;
                CharacterController cc = _controller.GetComponent<CharacterController>();
                s.grounded = cc != null && cc.isGrounded;
                s.sprintLatched = _controller.XrSprintLatched;
            }
            HallManager hm = HallManager.Instance;
            if (hm != null)
            {
                if (hm.Current != null) { s.hallId = hm.Current.id; s.hallName = hm.Current.name; }
                s.hallSwitching = hm.IsSwitching;
            }
            if (_hud != null)
            {
                s.hotspotCount = _hud.HotspotCount;
                if (_hud.HotspotCount > 0) s.nearestHotspot = _hud.NearestHotspotIndex();
            }
            if (_interactor != null)
            {
                s.prompt = _interactor.Prompt ?? string.Empty;
                if (_interactor.Current != null)
                    s.exhibit = _interactor.Current.exhibitId + "|" + _interactor.Current.displayName;
            }
            if (_infoPanel != null)
            {
                s.infoPanel = _infoPanel.IsShown;
                if (_infoPanel.CurrentInfo != null)
                    s.exhibitInfo = _infoPanel.CurrentInfo.exhibitId + "|" + _infoPanel.CurrentInfo.displayName;
            }
            if (_inspect != null) s.inspect = _inspect.IsInspecting;
            if (_disassembly != null) s.disassembly = _disassembly.IsEngaged;
            s.sceneMenu = VrSceneMenu.IsOpen;
            if (_sceneMenu != null) s.sceneSelected = _sceneMenu.SelectedIndex;
            s.utilityPanel = VrUtilityPanel.IsOpen;
            if (_utilityPanel != null) s.utilitySelected = _utilityPanel.SelectedIndex;
            s.radialMenu = VrRadialMenu.IsOpen;
            s.radialSide = VrRadialMenu.ActiveSide;
            s.radialSelected = _radialMenu != null ? _radialMenu.SelectedIndex : -1;
            s.swapPanel = ExhibitSwapController.IsOpen;
            RuntimeAiManager mgr = RuntimeAiManager.Instance;
            if (mgr != null)
            {
                s.aiPanel = mgr.IsPanelOpen;
                s.aiMoving = mgr.IsAiMoving;
                s.provider = mgr.ProviderStatus ?? string.Empty;
                if (mgr.Voice != null)
                {
                    s.recording = mgr.Voice.IsRecording;
                    s.speaking = mgr.Voice.IsSpeakingTts;
                    s.ttsVolume = mgr.Voice.TtsVolume;
                }
            }
            s.companionPanel = CompanionPanel.IsOpen;
            s.quizPanel = QuizPanel.IsOpen;
            s.stampsPanel = StampServicePanel.IsOpen;
            s.settingsPanel = SettingsPanel.IsOpen;
            s.architecturePanel = ArchitecturePanel.IsOpen;
            s.atmospherePanel = AtmospherePanel.IsOpen;
            s.musicPanel = MuseumMusicPanel.IsOpen;
            s.soundscapePanel = SoundscapePanel.IsOpen;
            MuseumAutoTour autoTour = MuseumAutoTour.Instance;
            if (autoTour != null && autoTour.Running)
            {
                // R100：快捷面板第 14 项走 MuseumAutoTour，状态同步到测试桥字段，避免 tourRunning 一直 false。
                s.tourRunning = true;
                s.tourPaused = autoTour.Paused;
                s.tourIndex = autoTour.CurrentIndex;
                s.tourCount = autoTour.Total;
                if (_tourStops.Count > 0 && autoTour.CurrentIndex >= 0 && autoTour.CurrentIndex < _tourStops.Count)
                    s.tourTitle = _tourStops[autoTour.CurrentIndex].title;
                s.tourDwell = autoTour.RemainingSeconds;
            }
            else
            {
                s.tourRunning = _tourRunning;
                s.tourPaused = _tourPaused;
                s.tourIndex = _tourIndex;
                s.tourCount = _tourStops.Count;
                if (_tourStops.Count > 0 && _tourIndex >= 0 && _tourIndex < _tourStops.Count) s.tourTitle = _tourStops[_tourIndex].title;
                s.tourDwell = _tourDwell;
            }
            s.tourShots = _tourShots;
            s.bindings = BuildBindingsShort();
            ExhibitWorldUI wui = FindObjectOfType<ExhibitWorldUI>();
            if (wui != null) s.toast = wui.ToastMessage ?? string.Empty;
            ExhibitAudioGuide ag = FindObjectOfType<ExhibitAudioGuide>();
            if (ag != null)
            {
                s.audioCatalog = AudioCatalogState(ag);
                s.audioStatus = ag.StatusText ?? string.Empty;
                s.audioPlaying = ag.IsPlaying;
                s.audioHint = ag.ControlHint ?? string.Empty;
                s.audioExhibitId = ag.ActiveExhibitId ?? string.Empty;
                s.audioVoiceId = ag.ActiveVoiceoverId ?? string.Empty;
                s.audioPaused = ag.IsPaused;
                s.audioError = ag.ErrorMessage ?? string.Empty;
                s.audioVolume = ag.Volume;
            }
            s.keepAwake = _keepAwake;
            s.perfRunning = _perfRunning;
            s.perfLabel = _perfLabel;
            s.perfSamples = _perfRunning ? _perfFrameMs.Count : _perfSamples;
            s.perfAvgFps = _perfAvgFps;
            s.perfMinFps = _perfMinFps;
            s.perfP95Ms = _perfP95Ms;
            s.perfMaxMs = _perfMaxMs;
            s.perfSlowPct = _perfSlowPct;
            if (_utilityPanel != null) s.utilityDetail = _utilityPanel.DetailText ?? string.Empty;
            StampServicePanel sp = StampServicePanel.Instance;
            if (sp != null)
            {
                if (sp.Stamps != null) { s.stampCollected = sp.Stamps.collected_count; s.stampTotal = sp.Stamps.total; }
                s.stampMsg = sp.StampsMessage ?? string.Empty;
            }
            return JsonUtility.ToJson(s);
        }

        string BuildBindingsShort()
        {
            return "L=" + VrKeyBindingProfile.LeftRadialShortLabel
                   + ";R=" + VrKeyBindingProfile.RightRadialShortLabel
                   + ";B=" + VrKeyBindingProfile.BackShortKeyLabel
                   + ";turn=" + (VrKeyBindingProfile.ContinuousTurnEnabled ? "continuous" : "snap30");
        }

        // ================================================================== 工具
        static string[] SplitArgs(string rest)
        {
            if (string.IsNullOrEmpty(rest)) return new string[0];
            return rest.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }

        static bool TryFloat(string s, out float v)
        {
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        static string F(float v)
        {
            return v.ToString("F2", CultureInfo.InvariantCulture);
        }

        static string FmtV(Vector3 v)
        {
            return "(" + F(v.x) + "," + F(v.y) + "," + F(v.z) + ")";
        }

        static string Shorten(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return s.Length <= max ? s : s.Substring(0, max) + "…";
        }

        void Log(string message)
        {
            string line = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + message;
            Debug.Log("[NB9-BRIDGE] " + message);
            try
            {
                lock (_logLock)
                {
                    if (!string.IsNullOrEmpty(_logPath))
                        File.AppendAllText(_logPath, line + "\n", Encoding.UTF8);
                }
            }
            catch (Exception) { }
        }
    }
}
#endif
