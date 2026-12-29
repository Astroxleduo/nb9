using System.Collections.Generic;
using Museum.Preview;
using NB9.Exhibits;
using NB9.Quiz;
using NB9.Stamps;
using NB9.Atmosphere;
using NB9.Architecture;
using NB9.Companion;
using NB9.Audio;
using NB9.Settings;
using UnityEngine;

namespace NB9.AI
{
    /// <summary>
    /// 注视/指代展品目标解析（P1 4.1.3）：
    /// - 从当前相机（或 XR 视线）中心前向发射射线，命中主展品碰撞体后向上查找 ExhibitInfo；
    /// - 射线未命中时按视线夹角（默认 6°）做遮挡校验兜底；
    /// - 需持续注视 holdSeconds（默认约 0.32s）才确认/切换目标，丢失目标经短暂宽限后清空；
    /// - 展品信息面板/放大观察/问答闯关/印章面板/AI 助手面板/场景菜单打开时暂停解析并保留最近目标，
    ///   便于打开 AI 面板后继续针对“刚才注视的展品”提问；
    /// - 桌面端底部显示非侵入提示；XR 端跳过 OnGUI，仅提供 CurrentExhibitId/HasTarget 等公开字段。
    /// </summary>
    [DefaultExecutionOrder(-24)]
    public class ExhibitGazeTarget : MonoBehaviour
    {
        public static ExhibitGazeTarget Instance { get; private set; }

        [Header("引用")]
        public Camera view;
        public PlayerInputRouter router;

        [Header("注视参数")]
        public float maxDistance = 12f;
        [Tooltip("同一展品需持续注视多少秒才确认为当前目标")]
        public float holdSeconds = 0.32f;
        [Tooltip("目标丢失后的宽限时间（秒）")]
        public float loseGraceSeconds = 0.12f;
        [Tooltip("射线未命中时按视线夹角兜底；0 关闭")]
        [Range(0f, 30f)] public float assistAngle = 6f;
        [Tooltip("扫描节流间隔（秒）")]
        public float scanInterval = 0.06f;
        public LayerMask mask = ~0;

        [Header("桌面提示")]
        public bool showDesktopHint = true;

        public ExhibitInfo CurrentInfo { get; private set; }
        public bool HasTarget { get { return CurrentInfo != null && !string.IsNullOrEmpty(CurrentInfo.exhibitId); } }
        public string CurrentExhibitId { get { return HasTarget ? CurrentInfo.exhibitId : string.Empty; } }
        public string CurrentExhibitName
        {
            get
            {
                if (!HasTarget) return string.Empty;
                if (!string.IsNullOrEmpty(CurrentInfo.displayName)) return CurrentInfo.displayName;
                return AiMainCatalog.GetName(CurrentInfo.exhibitId) ?? CurrentInfo.exhibitId;
            }
        }
        public float FocusDuration { get; private set; }
        public float PendingHold { get { return pendingTime; } }
        public bool IsSuspended { get { return IsPanelBlocking(); } }

        ExhibitInfo pending;
        float pendingTime;
        float noTargetTime;
        float sinceScan;

        class AssistTarget
        {
            public ExhibitInfo info;
            public Vector3 focus;
        }

        readonly List<AssistTarget> assistTargets = new List<AssistTarget>(32);
        ExhibitManager manager;
        ExhibitInfoPanel infoPanel;
        ExhibitInspectController inspectController;
        float lastTargetRefresh;
        int cachedLoaded = -1;

        Font font;
        Texture2D white;
        GUIStyle hintStyle;
        int cachedFontKey = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        void Awake()
        {
            Instance = this;
            ResolveRefs();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            DestroySafe(font);
            DestroySafe(white);
        }

        public void ResolveRefs()
        {
            if (view == null) view = Camera.main;
            if (view == null) view = FindObjectOfType<Camera>();
            if (router == null) router = PlayerInputRouter.Instance;
            if (router == null) router = FindObjectOfType<PlayerInputRouter>();
            if (infoPanel == null) infoPanel = FindObjectOfType<ExhibitInfoPanel>();
            if (inspectController == null) inspectController = FindObjectOfType<ExhibitInspectController>();
        }

        bool IsPanelBlocking()
        {
            if (infoPanel != null && infoPanel.IsShown) return true;
            if (inspectController != null && inspectController.IsInspecting) return true;
            if (QuizPanel.IsOpen) return true;
            if (StampServicePanel.IsOpen) return true;
            if (AtmospherePanel.IsOpen) return true;
            if (ArchitecturePanel.IsOpen) return true;
            if (SoundscapePanel.IsOpen) return true;
            if (SettingsPanel.IsOpen) return true;
            if (CompanionPanel.IsOpen) return true;
            if (VrSceneMenu.IsOpen || VrSceneMenu.BlocksInteraction) return true;
            if (RuntimeAiManager.Instance != null && RuntimeAiManager.Instance.IsPanelOpen) return true;
            return false;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            ResolveRefs();
            if (IsPanelBlocking()) return; // 暂停解析并保留最近注视目标
            if (view == null) { UpdateCandidate(null, Time.unscaledDeltaTime); return; }

            sinceScan += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (scanInterval > 0f && sinceScan < scanInterval) return;
            float step = sinceScan;
            sinceScan = 0f;
            ExhibitInfo candidate = ScanCandidate();
            UpdateCandidate(candidate, step);
        }

        /// <summary>确定性去抖/保持状态机（不依赖 Time，可供探针直接驱动）。</summary>
        public bool UpdateCandidate(ExhibitInfo candidate, float deltaTime)
        {
            if (deltaTime < 0f) deltaTime = 0f;
            if (!IsMainExhibit(candidate)) candidate = null;

            if (candidate == CurrentInfo)
            {
                pending = null;
                pendingTime = 0f;
                noTargetTime = 0f;
                if (candidate != null) FocusDuration += deltaTime;
                else FocusDuration = 0f;
                return false;
            }

            if (candidate == null)
            {
                pending = null;
                pendingTime = 0f;
                noTargetTime += deltaTime;
                if (CurrentInfo != null && noTargetTime >= loseGraceSeconds)
                {
                    CurrentInfo = null;
                    FocusDuration = 0f;
                    noTargetTime = 0f;
                    return true;
                }
                if (CurrentInfo == null) FocusDuration = 0f;
                return false;
            }

            noTargetTime = 0f;
            if (candidate != pending)
            {
                pending = candidate;
                pendingTime = 0f;
            }
            pendingTime += deltaTime;
            if (pendingTime >= holdSeconds)
            {
                CurrentInfo = pending;
                pending = null;
                pendingTime = 0f;
                FocusDuration = 0f;
                return true;
            }
            return false;
        }

        /// <summary>按当前相机射线立即扫描一次并返回候选展品（不改变去抖状态）。</summary>
        public ExhibitInfo ScanCandidate()
        {
            ResolveRefs();
            if (view == null) return null;
            Vector3 origin = view.transform.position;
            Vector3 forward = view.transform.forward;

            RaycastHit hit;
            if (Physics.Raycast(new Ray(origin, forward), out hit, maxDistance, mask, QueryTriggerInteraction.Ignore))
            {
                ExhibitInfo info = hit.collider != null ? hit.collider.GetComponentInParent<ExhibitInfo>() : null;
                if (IsMainExhibit(info)) return info;
            }
            if (assistAngle > 0f) return FindByAssist(origin, forward);
            return null;
        }

        /// <summary>立即扫描并刷新当前目标（不受扫描节流限制）。</summary>
        public ExhibitInfo RefreshTarget()
        {
            ResolveRefs();
            if (IsPanelBlocking()) return CurrentInfo;
            ExhibitInfo candidate = ScanCandidate();
            UpdateCandidate(candidate, holdSeconds);
            return CurrentInfo;
        }

        public bool SelectExhibitById(string exhibitId)
        {
            if (!IsValidExhibitId(exhibitId)) return false;
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            for (int i = 0; i < all.Length; i++)
            {
                ExhibitInfo info = all[i];
                if (!IsMainExhibit(info)) continue;
                if (info.exhibitId == exhibitId)
                {
                    CurrentInfo = info;
                    pending = null;
                    pendingTime = 0f;
                    noTargetTime = 0f;
                    FocusDuration = 0f;
                    return true;
                }
            }
            return false;
        }

        public void ResetTarget()
        {
            CurrentInfo = null;
            pending = null;
            pendingTime = 0f;
            noTargetTime = 0f;
            FocusDuration = 0f;
            sinceScan = 0f;
        }

        void EnsureAssistTargets()
        {
            if (manager == null) manager = ExhibitManager.Instance;
            if (manager != null)
            {
                if (assistTargets.Count > 0 && manager.LoadedCount == cachedLoaded) return;
            }
            else if (assistTargets.Count > 0 && Time.unscaledTime - lastTargetRefresh < 1f)
            {
                return;
            }
            lastTargetRefresh = Time.unscaledTime;
            cachedLoaded = manager != null ? manager.LoadedCount : -1;
            assistTargets.Clear();
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            for (int i = 0; i < all.Length; i++)
            {
                ExhibitInfo info = all[i];
                if (!IsMainExhibit(info) || !info.gameObject.activeInHierarchy) continue;
                Vector3 focus = info.transform.position + Vector3.up * 0.4f;
                Renderer r = info.GetComponentInChildren<Renderer>(true);
                if (r != null) focus = r.bounds.center;
                assistTargets.Add(new AssistTarget { info = info, focus = focus });
            }
        }

        ExhibitInfo FindByAssist(Vector3 origin, Vector3 forward)
        {
            EnsureAssistTargets();
            if (assistTargets.Count == 0) return null;
            float maxDistSqr = maxDistance * maxDistance;
            float bestDot = Mathf.Cos(assistAngle * Mathf.Deg2Rad);
            ExhibitInfo best = null;
            for (int i = 0; i < assistTargets.Count; i++)
            {
                AssistTarget t = assistTargets[i];
                if (t == null || t.info == null) continue;
                Vector3 to = t.focus - origin;
                float sqr = to.sqrMagnitude;
                if (sqr > maxDistSqr || sqr < 0.0025f) continue;
                float dot = (to.x * forward.x + to.y * forward.y + to.z * forward.z) / Mathf.Sqrt(sqr);
                if (dot < bestDot) continue;
                RaycastHit blockHit;
                if (Physics.Linecast(origin, t.focus, out blockHit, mask, QueryTriggerInteraction.Ignore))
                {
                    ExhibitInfo blocking = blockHit.collider != null ? blockHit.collider.GetComponentInParent<ExhibitInfo>() : null;
                    if (blocking != null && blocking != t.info) continue;
                }
                bestDot = dot;
                best = t.info;
            }
            return best;
        }

        public static bool IsValidExhibitId(string exhibitId)
        {
            if (string.IsNullOrEmpty(exhibitId) || exhibitId.Length > 64) return false;
            for (int i = 0; i < exhibitId.Length; i++)
            {
                char c = exhibitId[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '.';
                if (!ok) return false;
            }
            return true;
        }

        public static bool IsMainExhibit(ExhibitInfo info)
        {
            if (info == null || info.isExtended || string.IsNullOrEmpty(info.exhibitId)) return false;
            if (info.gameObject == null || info.gameObject.name.StartsWith("_AiGuideProxy")) return false;
            return AiMainCatalog.IsMain(info.exhibitId);
        }

        // ---- 桌面底部非侵入提示（XR 跳过） ----
        void OnGUI()
        {
            if (!Application.isPlaying || !showDesktopHint) return;
            if (!GameSettingsController.IsFeatureEnabled("gaze_hint")) return;
            ResolveRefs();
            if (router != null && router.mode == InputMode.XR) return;
            if (!HasTarget || IsPanelBlocking()) return;
            // 已由 ExhibitInfoPanel 绘制「按 E / 扳机 查看 · 展品名」时不再重复显示第二条注视提示，避免底部叠字。
            if (!string.IsNullOrEmpty(ExhibitInteractor.ActivePrompt)) return;

            float s = Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.25f);
            int key = Mathf.RoundToInt(s * 100f);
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
            if (font == null || white == null) return;
            if (hintStyle == null || key != cachedFontKey)
            {
                cachedFontKey = key;
                hintStyle = new GUIStyle
                {
                    font = font,
                    fontSize = Mathf.RoundToInt(14f * s),
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = false
                };
                hintStyle.normal.textColor = new Color(0.98f, 0.95f, 0.86f, 0.96f);
            }

            string text = "正在注视：" + CurrentExhibitName + " · 可问“这是什么？”";
            float w = Mathf.Min(Screen.width - 40f, 520f * s);
            float h = 34f * s;
            // HUD 底部热点栏顶部约在 Screen.height - 104*s，注视提示抬到其上方，避免压住热点栏文字。
            Rect rect = new Rect((Screen.width - w) * 0.5f, Screen.height - 146f * s, w, h);
            Color prev = GUI.color;
            GUI.color = new Color(0.05f, 0.065f, 0.08f, 0.78f);
            GUI.DrawTexture(rect, white);
            GUI.color = new Color(0.82f, 0.68f, 0.36f, 0.55f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f * s), white);
            GUI.color = prev;
            GUI.Label(rect, text, hintStyle);
        }

        static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}