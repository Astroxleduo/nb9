using System.Collections.Generic;
using NB9.AI;
using NB9.Architecture;
using NB9.Atmosphere;
using NB9.Exhibits;
using NB9.Motion;
using NB9.Quiz;
using NB9.Stamps;
using Museum.Preview;
using NB9.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.Companion
{
    /// <summary>
    /// 虚拟观展搭子运行时组件（离线/无外部资源）：
    /// - 4 种语气模式（温和陪伴/知识讲解/简洁提示/安静陪伴），确定性建议与主动提示冷却；
    /// - 基于当前注视展品、附近主展品、已看进度与印章进度生成简短中文提示；
    /// - 可选复用 AiVoiceController TTS（尊重导览优先、TTS 音量为 0 或模态阻断时跳过），不抢占现有导览；
    /// - 桌面 OnGUI 由 CompanionPanel 提供，XR 端直接调用公开 API；不持久修改场景对象。
    /// </summary>
    [DefaultExecutionOrder(41)]
    public class CompanionController : MonoBehaviour
    {
        public const string ObjectName = "_CompanionRuntime";

        public static CompanionController Instance { get; private set; }

        public bool IsActive { get; private set; }
        public string CurrentModeId { get; private set; } = "gentle";
        public CompanionModeProfile CurrentProfile { get; private set; }
        public int SuggestionCursor { get; private set; }
        public string CurrentSuggestion { get; private set; } = string.Empty;
        public string LastGreeting { get; private set; } = string.Empty;
        public float LastProactiveTime { get; private set; } = -999f;

        [Header("主动提示与播报")]
        public bool pauseProactive;
        public bool speakReplies = true;
        public bool autoSpeakProactive = false;

        [Header("可选上下文覆盖（供探针/XR 配置；关闭则自动采集场景）")]
        public bool useContextOverride;
        public CompanionContext contextOverride;

        readonly CompanionCooldownState cooldown = new CompanionCooldownState();
        readonly HashSet<string> visitedIds = new HashSet<string>();
        RuntimeAiManager manager;
        float lastScanTime = -999f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            if (SceneManager.GetActiveScene().name != "SampleScene") return;
            if (FindObjectOfType<CompanionController>() != null) return;
            GameObject go = new GameObject(ObjectName);
            go.AddComponent<CompanionController>();
        }

        public static CompanionController EnsureExists(RuntimeAiManager mgr = null)
        {
            if (Instance != null) return Instance;
            CompanionController existing = FindObjectOfType<CompanionController>();
            if (existing != null)
            {
                existing.manager = mgr != null ? mgr : existing.manager;
                Instance = existing;
                existing.EnsureProfile();
                return existing;
            }
            GameObject go = new GameObject(ObjectName);
            CompanionController created = go.AddComponent<CompanionController>();
            created.manager = mgr;
            created.EnsureProfile();
            Instance = created;
            return created;
        }

        void Awake()
        {
            Instance = this;
            EnsureProfile();
            EnsureRefs();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void EnsureProfile()
        {
            CompanionModeProfile p;
            if (CompanionCatalog.TryGet(CurrentModeId, out p) && p != null) CurrentProfile = p;
            else
            {
                CurrentModeId = CompanionCatalog.ModeIds[0];
                CompanionModeProfile def;
                CurrentProfile = CompanionCatalog.TryGet(CurrentModeId, out def) ? def : null;
            }
        }

        void EnsureRefs()
        {
            if (manager == null) manager = RuntimeAiManager.Instance != null ? RuntimeAiManager.Instance : FindObjectOfType<RuntimeAiManager>();
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (!GameSettingsController.IsFeatureEnabled("companion")) { if (IsActive) Close(); return; }
            EnsureRefs();
            float now = Time.unscaledTime;
            if (now - lastScanTime >= 0.5f)
            {
                lastScanTime = now;
                ExhibitGazeTarget gaze = manager != null && manager.Gaze != null ? manager.Gaze : FindObjectOfType<ExhibitGazeTarget>();
                if (gaze != null && gaze.HasTarget && !string.IsNullOrEmpty(gaze.CurrentExhibitId))
                    visitedIds.Add(gaze.CurrentExhibitId);
            }

            if (!IsActive || pauseProactive) return;
            if (CurrentProfile == null) EnsureProfile();
            if (CurrentProfile == null || !CurrentProfile.proactiveEnabled) return;
            if (IsProactiveBlocked()) return;
            if (!cooldown.CanTrigger(now, CurrentProfile.proactiveCooldownSeconds)) return;

            string hint = GenerateHint();
            cooldown.Mark(now);
            LastProactiveTime = now;
            if (manager != null) manager.RecordEvent("companion_proactive", CurrentModeId + ":" + Shorten(hint, 60));
            if (autoSpeakProactive && speakReplies) TrySpeak(hint);
        }

        public bool Open()
        {
            if (!GameSettingsController.IsFeatureEnabled("companion")) return false;
            EnsureRefs();
            IsActive = true;
            if (string.IsNullOrEmpty(CurrentSuggestion))
            {
                SuggestionCursor = 0;
                GenerateGreeting();
            }
            if (Application.isPlaying)
            {
                float now = Time.unscaledTime;
                cooldown.Mark(now);
                LastProactiveTime = now;
            }
            return true;
        }

        public void Close()
        {
            IsActive = false;
        }

        public bool Toggle()
        {
            if (IsActive) { Close(); return false; }
            return Open();
        }

        public bool SetMode(string modeIdOrAlias, bool persistSelection = true)
        {
            CompanionModeProfile p;
            if (!CompanionCatalog.TryParse(modeIdOrAlias, out p) || p == null) return false;
            CurrentModeId = p.id;
            CurrentProfile = p;
            SuggestionCursor = 0;
            CurrentSuggestion = GenerateGreeting();
            if (Application.isPlaying)
            {
                float now = Time.unscaledTime;
                cooldown.Mark(now);
                LastProactiveTime = now;
            }
            return true;
        }

        public bool CycleMode()
        {
            int idx = 0;
            for (int i = 0; i < CompanionCatalog.ModeIds.Length; i++)
            {
                if (CompanionCatalog.ModeIds[i] == CurrentModeId) { idx = i; break; }
            }
            int next = (idx + 1) % CompanionCatalog.ModeIds.Length;
            return SetMode(CompanionCatalog.ModeIds[next]);
        }

        public string GetStatus()
        {
            if (CurrentProfile == null) EnsureProfile();
            string modeName = CurrentProfile != null ? CurrentProfile.displayName : CurrentModeId;
            if (!IsActive) return "观展搭子未打开（说“打开搭子”或按 G 打开面板）。当前模式：" + modeName;
            string text = string.IsNullOrEmpty(CurrentSuggestion) ? "等待召唤" : CurrentSuggestion;
            return "观展搭子：" + modeName + " · " + text;
        }

        public string GenerateGreeting()
        {
            if (CurrentProfile == null) EnsureProfile();
            string g = CompanionCatalog.BuildGreeting(CurrentModeId, BuildContext());
            LastGreeting = g;
            CurrentSuggestion = g;
            return g;
        }

        public string GenerateHint()
        {
            if (CurrentProfile == null) EnsureProfile();
            string s = CompanionCatalog.BuildHint(CurrentModeId, BuildContext());
            CurrentSuggestion = s;
            return s;
        }

        public string NextSuggestion(bool speak = false)
        {
            SuggestionCursor = (SuggestionCursor + 1) % 997;
            string s = GenerateHint();
            if (speak && speakReplies) TrySpeak(s);
            return s;
        }

        public void Reset()
        {
            CurrentModeId = CompanionCatalog.ModeIds[0];
            EnsureProfile();
            SuggestionCursor = 0;
            CurrentSuggestion = string.Empty;
            LastGreeting = string.Empty;
            LastProactiveTime = -999f;
            cooldown.Reset();
            visitedIds.Clear();
            lastScanTime = -999f;
            pauseProactive = false;
        }

        public CompanionContext BuildContext()
        {
            if (useContextOverride && contextOverride != null) return contextOverride.CloneWithIndex(SuggestionCursor);
            CompanionContext ctx = new CompanionContext();
            ctx.suggestionIndex = SuggestionCursor;
            EnsureRefs();

            ExhibitGazeTarget gaze = manager != null && manager.Gaze != null ? manager.Gaze : FindObjectOfType<ExhibitGazeTarget>();
            if (gaze != null && gaze.HasTarget && gaze.CurrentInfo != null)
            {
                ctx.gazeExhibitId = gaze.CurrentExhibitId ?? string.Empty;
                ctx.gazeExhibitName = gaze.CurrentExhibitName ?? string.Empty;
            }

            Vector3 origin = manager != null ? manager.PlayerPosition : Vector3.zero;
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            var names = new List<string>();
            var dists = new List<float>();
            int mainTotal = 0;
            for (int i = 0; i < all.Length; i++)
            {
                ExhibitInfo info = all[i];
                if (info == null || info.isExtended || string.IsNullOrEmpty(info.displayName)) continue;
                mainTotal++;
                if (!string.IsNullOrEmpty(ctx.gazeExhibitId) && info.exhibitId == ctx.gazeExhibitId) continue;
                float d = (info.transform.position - origin).sqrMagnitude;
                int slot = names.Count;
                for (int k = 0; k < names.Count; k++)
                {
                    if (d < dists[k] || (Mathf.Approximately(d, dists[k]) && string.CompareOrdinal(info.displayName, names[k]) < 0))
                    {
                        slot = k;
                        break;
                    }
                }
                if (slot < 3)
                {
                    names.Insert(slot, info.displayName);
                    dists.Insert(slot, d);
                    if (names.Count > 3) { names.RemoveAt(3); dists.RemoveAt(3); }
                }
            }
            ctx.nearbyNames = names.ToArray();
            ctx.exhibitTotal = mainTotal;
            ctx.visitedCount = visitedIds.Count;
            ctx.stampCount = 0;
            StampServicePanel stampPanel = StampServicePanel.Instance != null ? StampServicePanel.Instance : FindObjectOfType<StampServicePanel>();
            if (stampPanel != null && stampPanel.Stamps != null) ctx.stampCount = Mathf.Max(0, stampPanel.Stamps.collected_count);
            ctx.guidePlaying = manager != null && manager.AudioGuide != null && (manager.AudioGuide.IsPlaying || manager.AudioGuide.IsLoading);
            ctx.modalBlocking = IsProactiveBlocked();
            return ctx;
        }

        public bool IsProactiveBlocked()
        {
            if (pauseProactive) return true;
            if (ExhibitInfoPanel.AnyShown || VrSceneMenu.IsOpen) return true;
            if (QuizPanel.IsOpen || StampServicePanel.IsOpen || AtmospherePanel.IsOpen || ArchitecturePanel.IsOpen || CompanionPanel.IsOpen) return true;
            if (RuntimeAiManager.Instance != null && (RuntimeAiManager.Instance.IsPanelOpen || RuntimeAiManager.Instance.IsAiMoving)) return true;
            if (VoiceMotionController.Instance != null && VoiceMotionController.Instance.IsMoving) return true;
            return false;
        }

        /// <summary>
        /// 通过现有 AiVoiceController 播报搭子文本；仅在 Play、未静音/音量>0、导览未播放、无模态阻断时触发。
        /// 离线 Mock 下 AiVoiceController.Speak 会按既有逻辑只记录 text_only，不发起云端请求。
        /// </summary>
        public bool TrySpeak(string text)
        {
            if (string.IsNullOrEmpty(text) || !speakReplies || !Application.isPlaying) return false;
            EnsureRefs();
            if (manager == null || manager.Voice == null) return false;
            if (manager.Voice.TtsVolume <= 0.01f) return false;
            if (manager.AudioGuide != null && (manager.AudioGuide.IsPlaying || manager.AudioGuide.IsLoading)) return false;
            if (IsProactiveBlocked()) return false;
            manager.Voice.Speak(text);
            return true;
        }

        static string Shorten(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return s.Length <= max ? s : s.Substring(0, max);
        }
    }
}