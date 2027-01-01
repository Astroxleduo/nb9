using System.Collections;
using System.Globalization;
using Museum.Preview;
using NB9.AI;
using NB9.Exhibits;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.Atmosphere
{
    /// <summary>
    /// 情绪/氛围模式运行时控制器：
    /// - 7 种本地可逆预设（默认/安静/亲子/长者慢行/雨天/黄昏/讲解），不引入重粒子/后处理/外部资源；
    /// - 记录启动基线（环境光/雾/补光/步行速度/导览与 TTS 音量），切换时约 0.75s 平滑过渡；
    /// - 通过 ExhibitLighting.SetAtmosphereTint 叠加到现有暖色展厅灯光，不破坏 4 盏主像素光与既有 AI 灯光预设；
    /// - PlayerPrefs `NB9.Atmosphere.ModeV1` 持久化，默认 default；可公开供后续第 12 项设置页面接管；
    /// - 不关闭移动/紧急停止/隐私提示；不改展品/模型/场景 YAML。
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class AtmosphereController : MonoBehaviour
    {
        public const string ObjectName = "_AtmosphereController";
        public const string PrefsKey = "NB9.Atmosphere.ModeV1";

        public static AtmosphereController Instance { get; private set; }

        public float transitionSeconds = 0.75f;

        public string CurrentMode { get; private set; } = AtmosphereCatalog.DefaultId;
        public AtmosphereProfile CurrentProfile { get; private set; } = AtmosphereCatalog.GetDefaultProfile();
        public string CurrentModeName { get { return CurrentProfile != null ? CurrentProfile.displayName : "默认模式"; } }
        public bool IsTransitioning { get; private set; }
        public float SubtitleScale { get { return CurrentProfile != null ? CurrentProfile.subtitleScale : 1f; } }
        public bool AllowProactiveHints { get { return CurrentProfile == null || CurrentProfile.allowProactiveHints; } }
        public bool SuggestQuiz { get { return CurrentProfile != null && CurrentProfile.suggestQuiz; } }
        public bool SuggestStamps { get { return CurrentProfile != null && CurrentProfile.suggestStamps; } }

        class StateValues
        {
            public float ambientScale = 1f;
            public Color ambientTint = Color.white;
            public float fillScale = 1f;
            public Color fillTint = Color.white;
            public float fogDensity;
            public Color fogColor;
            public float walkSpeed = 4f;
            public float guideVolume = 0.65f;
            public float ttsVolume = 0.7f;
        }

        FirstPersonController controller;
        ExhibitAudioGuide audioGuide;
        ExhibitLighting lighting;
        AiVoiceController voice;

        bool baselineCaptured;
        Color baseAmbientColor = Color.gray;
        float baseAmbientIntensity = 1f;
        bool baseFog;
        float baseFogDensity;
        Color baseFogColor = Color.gray;
        float baseWalkSpeed = 4f;
        float baseGuideVolume = 0.65f;
        float baseTtsVolume = 0.7f;

        StateValues currentState = new StateValues();
        Coroutine transitionRoutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            if (SceneManager.GetActiveScene().name != "SampleScene") return;
            if (FindObjectOfType<AtmosphereController>() != null) return;
            GameObject go = new GameObject(ObjectName);
            go.AddComponent<AtmosphereController>();
        }

        public static AtmosphereController EnsureExists()
        {
            if (Instance != null) return Instance;
            AtmosphereController existing = FindObjectOfType<AtmosphereController>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            GameObject go = new GameObject(ObjectName);
            AtmosphereController created = go.AddComponent<AtmosphereController>();
            Instance = created;
            return created;
        }

        public static bool TryParse(string raw, out AtmosphereProfile profile)
        {
            return AtmosphereCatalog.TryParse(raw, out profile);
        }

        IEnumerator Start()
        {
            yield return null; // 等 ExhibitLighting.Start 应用展厅基础灯光后再记录基线
            EnsureInitialized();
            LoadSavedMode();
        }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (transitionRoutine != null) StopCoroutine(transitionRoutine);
            transitionRoutine = null;
            IsTransitioning = false;
            if (baselineCaptured) ApplyState(BaselineState());
            if (Instance == this) Instance = null;
        }

        public void EnsureInitialized()
        {
            if (Instance == null) Instance = this;
            ResolveRefs();
            if (!baselineCaptured) CaptureBaseline();
            if (CurrentProfile == null)
            {
                CurrentMode = AtmosphereCatalog.DefaultId;
                CurrentProfile = AtmosphereCatalog.GetDefaultProfile();
            }
        }

        void ResolveRefs()
        {
            if (controller == null) controller = FindObjectOfType<FirstPersonController>();
            if (audioGuide == null) audioGuide = FindObjectOfType<ExhibitAudioGuide>();
            if (lighting == null) lighting = ExhibitLighting.Instance != null ? ExhibitLighting.Instance : FindObjectOfType<ExhibitLighting>();
            if (voice == null) voice = FindObjectOfType<AiVoiceController>();
        }

        void CaptureBaseline()
        {
            if (baselineCaptured) return;
            baselineCaptured = true;
            baseAmbientColor = RenderSettings.ambientLight;
            baseAmbientIntensity = RenderSettings.ambientIntensity;
            baseFog = RenderSettings.fog;
            baseFogDensity = RenderSettings.fogDensity;
            baseFogColor = RenderSettings.fogColor;
            baseWalkSpeed = controller != null ? controller.walkSpeed : 4f;
            baseGuideVolume = audioGuide != null ? audioGuide.Volume : 0.65f;
            baseTtsVolume = voice != null ? voice.TtsVolume : 0.7f;
            currentState = BaselineState();
        }

        StateValues BaselineState()
        {
            return new StateValues
            {
                ambientScale = 1f,
                ambientTint = Color.white,
                fillScale = 1f,
                fillTint = Color.white,
                fogDensity = baseFogDensity,
                fogColor = baseFogColor,
                walkSpeed = baseWalkSpeed,
                guideVolume = baseGuideVolume,
                ttsVolume = baseTtsVolume
            };
        }

        StateValues TargetState(AtmosphereProfile p)
        {
            StateValues s = new StateValues();
            s.ambientScale = p.ambientIntensityScale;
            s.ambientTint = p.ambientTint;
            s.fillScale = p.fillIntensityScale;
            s.fillTint = p.fillTint;
            if (p.fogDensity > 0.0001f)
            {
                s.fogDensity = p.fogDensity;
                s.fogColor = p.fogColor;
            }
            else
            {
                s.fogDensity = baseFogDensity;
                s.fogColor = baseFogColor;
            }
            s.walkSpeed = baseWalkSpeed * p.movementSpeedScale;
            s.guideVolume = Mathf.Clamp01(baseGuideVolume * p.guideVolumeScale);
            s.ttsVolume = Mathf.Clamp01(baseTtsVolume * p.ttsVolumeScale);
            return s;
        }

        void LoadSavedMode()
        {
            string saved = PlayerPrefs.GetString(PrefsKey, AtmosphereCatalog.DefaultId);
            AtmosphereProfile p;
            if (!AtmosphereCatalog.TryParse(saved, out p)) p = AtmosphereCatalog.GetDefaultProfile();
            CurrentMode = p.id;
            CurrentProfile = p;
            ApplyState(TargetState(p));
        }

        /// <summary>切换氛围模式；返回 false 表示无法识别的模式名（不改当前状态）。</summary>
        public bool SetMode(string modeIdOrAlias, bool save = true)
        {
            EnsureInitialized();
            AtmosphereProfile p;
            if (!AtmosphereCatalog.TryParse(modeIdOrAlias, out p)) return false;
            bool canTransition = Application.isPlaying && isActiveAndEnabled && transitionSeconds > 0.01f;
            if (transitionRoutine != null)
            {
                StopCoroutine(transitionRoutine);
                transitionRoutine = null;
            }
            CurrentMode = p.id;
            CurrentProfile = p;
            if (canTransition)
            {
                transitionRoutine = StartCoroutine(TransitionRoutine(p, currentState));
            }
            else
            {
                IsTransitioning = false;
                ApplyState(TargetState(p));
            }
            if (save)
            {
                try
                {
                    PlayerPrefs.SetString(PrefsKey, p.id);
                    PlayerPrefs.Save();
                }
                catch { }
            }
            return true;
        }

        public bool ResetToDefault(bool save = true)
        {
            return SetMode(AtmosphereCatalog.DefaultId, save);
        }

        public string DescribeCurrent()
        {
            AtmosphereProfile p = CurrentProfile ?? AtmosphereCatalog.GetDefaultProfile();
            return p.summary + "（移动 ×" + p.movementSpeedScale.ToString("0.00", CultureInfo.InvariantCulture) +
                   "，字幕 ×" + p.subtitleScale.ToString("0.00", CultureInfo.InvariantCulture) +
                   "，导览音量 ×" + p.guideVolumeScale.ToString("0.00", CultureInfo.InvariantCulture) + "）";
        }

        IEnumerator TransitionRoutine(AtmosphereProfile target, StateValues from)
        {
            IsTransitioning = true;
            StateValues to = TargetState(target);
            float duration = Mathf.Max(0.05f, transitionSeconds);
            float t = 0f;
            while (t < duration && CurrentMode == target.id)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                ApplyState(Lerp(from, to, k));
                yield return null;
            }
            if (CurrentMode == target.id) ApplyState(to);
            IsTransitioning = false;
            transitionRoutine = null;
        }

        static StateValues Lerp(StateValues a, StateValues b, float k)
        {
            if (a == null) a = new StateValues();
            if (b == null) b = new StateValues();
            return new StateValues
            {
                ambientScale = Mathf.Lerp(a.ambientScale, b.ambientScale, k),
                ambientTint = Color.Lerp(a.ambientTint, b.ambientTint, k),
                fillScale = Mathf.Lerp(a.fillScale, b.fillScale, k),
                fillTint = Color.Lerp(a.fillTint, b.fillTint, k),
                fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, k),
                fogColor = Color.Lerp(a.fogColor, b.fogColor, k),
                walkSpeed = Mathf.Lerp(a.walkSpeed, b.walkSpeed, k),
                guideVolume = Mathf.Lerp(a.guideVolume, b.guideVolume, k),
                ttsVolume = Mathf.Lerp(a.ttsVolume, b.ttsVolume, k)
            };
        }

        void ApplyState(StateValues s)
        {
            if (s == null) return;
            currentState = s;
            ResolveRefs();
            if (lighting != null)
            {
                lighting.SetAtmosphereTint(s.ambientScale, s.ambientTint, s.fillScale, s.fillTint);
            }
            else
            {
                RenderSettings.ambientLight = new Color(baseAmbientColor.r * s.ambientTint.r, baseAmbientColor.g * s.ambientTint.g, baseAmbientColor.b * s.ambientTint.b, baseAmbientColor.a);
                RenderSettings.ambientIntensity = baseAmbientIntensity * s.ambientScale;
            }
            bool useFog = baseFog || s.fogDensity > 0.0001f;
            RenderSettings.fog = useFog;
            if (useFog)
            {
                RenderSettings.fogDensity = Mathf.Max(0f, s.fogDensity);
                RenderSettings.fogColor = s.fogColor;
            }
            if (controller != null) controller.walkSpeed = Mathf.Max(0.5f, s.walkSpeed);
            if (audioGuide != null) audioGuide.SetVolume(s.guideVolume);
            if (voice != null) voice.SetTtsVolume(s.ttsVolume);
        }
    }
}