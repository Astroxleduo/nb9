using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using Museum.Preview;
using NB9.Settings;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// T12：展品实时拆解控制器（Unity 实时拆解 = 正式交付形态）。
    /// - 读取 assets/models/&lt;id&gt;/&lt;id&gt;_explode_meta.json 与 &lt;id&gt;_explode.glb（glTFast 6.0.1）；
    /// - 按 explode_factor 实时驱动部件局部位移（支持通用窗口拟合格式与 CE 结构分区格式）；
    /// - ef &gt; 0.90 显示 HL_* 高亮节点；ef &gt; 0.86 &amp;&amp; label_visible 显示标注与引线；
    /// - 提供播放/暂停、进度拖动、复位、参数（dist_scale / highlight_strength / label_visible）；
    /// - 不改场景文件：ExhibitUIAutoSetup 进入 SampleScene 时自动挂到 _VR_Player 上。
    /// </summary>
    public class ExhibitDisassemblyController : MonoBehaviour
    {
        [Header("引用")]
        public ExhibitInfoPanel panel;
        public ExhibitInteractor interactor;
        public Camera view;
        public PlayerInputRouter router;
        public ExhibitWorldUI worldUI;

        [Header("默认参数（可被外部覆盖）")]
        public float defaultDistScale = 1f;
        public float defaultHighlightStrength = 2f;
        public bool defaultLabelVisible = true;
        public bool autoPlayOnEnter = true;

        public bool IsActive { get { return state == State.Active; } }
        public bool IsEngaged { get { return state != State.Idle; } }
        public bool IsPlaying { get { return playing; } }
        public string StateName { get { return state.ToString(); } }
        bool IsXrMode { get { return router != null && router.mode == InputMode.XR; } }

        /// <summary>供头显世界空间界面取当前应显示的拆解标注（与桌面 OnGUI 标注同一时机：ef &gt; 0.86 且标注开启）。</summary>
        public bool TryGetVisibleLabel(int index, out string text, out Vector3 worldAnchor)
        {
            text = null; worldAnchor = default(Vector3);
            if (!labelVisible || explodeFactor <= 0.86f || explodeRoot == null) return false;
            if (index < 0 || index >= runtimeLabels.Count) return false;
            RuntimeLabel rl = runtimeLabels[index];
            if (rl == null) return false;
            text = rl.text;
            worldAnchor = explodeRoot.TransformPoint(rl.localAnchor);
            return true;
        }
        public float ExplodeFactor { get { return explodeFactor; } }
        public float DistScale { get { return distScale; } set { distScale = Mathf.Max(0.05f, value); } }
        public float HighlightStrength { get { return highlightStrength; } set { highlightStrength = Mathf.Max(0f, value); } }
        public bool LabelVisible { get { return labelVisible; } set { labelVisible = value; } }
        public ExhibitInfo CurrentInfo { get { return currentInfo; } }
        public ExhibitExplodeMeta CurrentMeta { get { return meta; } }

        enum State { Idle, Loading, Active }

        class RuntimePart
        {
            public Transform transform;
            public Vector3 baseLocalPos;
            public Vector3 delta;      // Unity local-space delta at dist_scale = 1
            public float windowStart;
            public float windowWidth;
            public int ease;          // 0 linear, 1 ease_out, 2 ease_in, 3 smoothstep
            public string name;
        }

        class RuntimeHighlight
        {
            public string name;
            public GameObject go;
            public float threshold = 0.90f;
        }

        class RuntimeLabel
        {
            public string text;
            public Vector3 localAnchor;   // local to explodeRoot
            public string visibleWhen;
        }

        static readonly string[] KnownIds = { "silver_palace", "silver_pagoda", "sedan_chair", "bamboo_deer_cup", "celadon_chicken_ewer", "qiangong_bed", "celadon_lotus_cup_saucer" };
        readonly Dictionary<string, bool> availability = new Dictionary<string, bool>();

        State state = State.Idle;
        ExhibitInfo currentInfo;
        ExhibitExplodeMeta meta;
        GameObject explodeRootGo;
        Transform explodeRoot;
        GltfImport activeGltf;
        Transform originalModel;
        bool originalModelWasActive = true;
        Camera savedView;
        Vector3 savedCamPos;
        Quaternion savedCamRot;
        bool savedCamOrtho;
        float savedCamFov;
        FirstPersonController firstPerson;
        readonly List<Turntable> pausedTurns = new List<Turntable>();

        readonly List<RuntimePart> runtimeParts = new List<RuntimePart>();
        readonly List<RuntimeHighlight> runtimeHighlights = new List<RuntimeHighlight>();
        readonly List<RuntimeLabel> runtimeLabels = new List<RuntimeLabel>();

        bool ceStyle;
        float explodeFactor;
        float distScale = 1f;
        float highlightStrength = 2f;
        bool labelVisible = true;
        bool playing;
        float playbackTime;
        float duration = 12f;
        float fps = 30f;
        float frameStart = 1f;
        float frameEnd = 360f;
        bool manualOverride;
        float manualFactor;

        // orbit camera
        Vector3 orbitTarget;
        float orbitYaw = 28f;
        float orbitPitch = 18f;
        float orbitDist = 0.8f;
        Bounds modelBounds;
        bool dragging;
        Vector3 lastMouse;

        Font font;
        Texture2D white;
        GUIStyle titleStyle, subStyle, bodyStyle, noteStyle, btnStyle, btnPrimaryStyle, smallStyle, labelStyle, centerStyle;
        bool stylesReady;

        void Awake()
        {
            if (interactor == null) interactor = GetComponent<ExhibitInteractor>();
            if (interactor == null) interactor = GetComponentInParent<ExhibitInteractor>();
            if (panel == null) panel = FindObjectOfType<ExhibitInfoPanel>();
            if (view == null && interactor != null) view = interactor.view;
            if (view == null) view = Camera.main;
            if (router == null) router = GetComponent<PlayerInputRouter>();
            if (router == null) router = GetComponentInParent<PlayerInputRouter>();
            if (worldUI == null) worldUI = FindObjectOfType<ExhibitWorldUI>();

            font = ExhibitStyle.Typeface;
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            white.SetPixel(0, 0, Color.white); white.Apply();
            white.hideFlags = HideFlags.HideAndDontSave;
            distScale = defaultDistScale; highlightStrength = defaultHighlightStrength; labelVisible = defaultLabelVisible;
        }

        void OnDestroy()
        {
            if (state != State.Idle) PanoramaHUD.Suppressed = false;
            if (white != null) Destroy(white);
        }

        // ------------------------------------------------------------ paths / availability
        static bool IsKnownId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < KnownIds.Length; i++) if (KnownIds[i] == id) return true;
            return false;
        }

        static bool TryResolvePaths(string id, out string metaPath, out string glbPath)
        {
            metaPath = null; glbPath = null;
            if (string.IsNullOrEmpty(id)) return false;
            string[] roots =
            {
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "assets", "models", id)),
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "assets", "models", id)),
                Path.Combine(Application.streamingAssetsPath, "explode", id),
                Path.Combine(Application.streamingAssetsPath, "models", id),
                Path.Combine(Application.persistentDataPath, "explode", id),
            };
            for (int i = 0; i < roots.Length; i++)
            {
                string mp = Path.Combine(roots[i], id + "_explode_meta.json");
                string gp = Path.Combine(roots[i], id + "_explode.glb");
                if (File.Exists(mp) && File.Exists(gp))
                {
                    metaPath = mp; glbPath = gp; return true;
                }
            }
            return false;
        }

        public bool CanDisassemble(string id)
        {
            bool ok;
            if (availability.TryGetValue(id ?? "", out ok)) return ok;
            string mp, gp;
            ok = IsKnownId(id) && TryResolvePaths(id, out mp, out gp);
            availability[id ?? ""] = ok;
            return ok;
        }

        // ------------------------------------------------------------ public API
        /// <summary>进入实时拆解模式（面板「结构拆解」按钮或自动化调用）。</summary>
        public void Begin(ExhibitInfo info)
        {
            if (state != State.Idle || info == null) return;
            if (!GameSettingsController.IsFeatureEnabled("inspect")) return;
            string mp, gp;
            if (!TryResolvePaths(info.exhibitId, out mp, out gp))
            {
                Debug.LogWarning("[Disassembly] 未找到 " + info.exhibitId + " 的 *_explode_meta.json / *_explode.glb");
                return;
            }
            currentInfo = info;
            if (panel == null) panel = FindObjectOfType<ExhibitInfoPanel>();
            if (panel != null && panel.IsShown) panel.Hide();
            if (view == null && interactor != null) view = interactor.view;
            if (view == null) view = Camera.main;
            if (view == null)
            {
                Debug.LogWarning("[Disassembly] 没有可用相机");
                currentInfo = null; return;
            }
            state = State.Loading;
            // 拆解模式自带左上标题卡与底部控制条：让主 HUD（顶部标题/底部热点/场景名）让位，避免叠字
            PanoramaHUD.Suppressed = true;
            // 加载期间即暂停转台/移动/拾取并隐藏面板，避免玩家走远触发批次卸载或重复进入
            PauseControls();
            StartCoroutine(LoadAndEnter(mp, gp));
        }

        IEnumerator LoadAndEnter(string metaPath, string glbPath)
        {
            string json;
            try { json = File.ReadAllText(metaPath); }
            catch (Exception ex)
            {
                Debug.LogWarning("[Disassembly] 读取 meta 失败：" + ex.Message);
                FinishEnterFailed(); yield break;
            }
            meta = JsonUtility.FromJson<ExhibitExplodeMeta>(json);
            if (meta == null || meta.parts == null || meta.parts.Length == 0)
            {
                Debug.LogWarning("[Disassembly] meta 解析失败或无 parts：" + metaPath);
                FinishEnterFailed(); yield break;
            }

            byte[] bytes;
            try { bytes = File.ReadAllBytes(glbPath); }
            catch (Exception ex)
            {
                Debug.LogWarning("[Disassembly] 读取 explode glb 失败：" + ex.Message);
                FinishEnterFailed(); yield break;
            }

            GltfImport gltf = new GltfImport();
            Task<bool> loadTask;
            try { loadTask = gltf.Load(bytes); }
            catch (Exception ex)
            {
                gltf.Dispose();
                Debug.LogWarning("[Disassembly] glTF Load 异常：" + ex.Message);
                FinishEnterFailed(); yield break;
            }
            while (!loadTask.IsCompleted) yield return null;
            if (loadTask.IsFaulted || loadTask.IsCanceled || !loadTask.Result)
            {
                gltf.Dispose();
                Debug.LogWarning("[Disassembly] glTF 解析失败：" + (loadTask.Exception != null ? loadTask.Exception.Message : "false"));
                FinishEnterFailed(); yield break;
            }

            ExhibitInfo info = currentInfo;
            if (info == null)
            {
                gltf.Dispose();
                FinishEnterFailed(); yield break;
            }
            originalModel = info.transform.Find("Model");
            if (originalModel == null) originalModel = info.transform;
            Vector3 origPos = originalModel.localPosition;
            Quaternion origRot = originalModel.localRotation;
            Vector3 origScale = originalModel.localScale;

            explodeRootGo = new GameObject("_ExplodeModel");
            explodeRoot = explodeRootGo.transform;
            explodeRoot.SetParent(info.transform, false);
            explodeRoot.localPosition = origPos;
            explodeRoot.localRotation = origRot;
            explodeRoot.localScale = origScale;

            Task<bool> instTask;
            try { instTask = gltf.InstantiateMainSceneAsync(explodeRoot); }
            catch (Exception ex)
            {
                gltf.Dispose();
                Destroy(explodeRootGo);
                explodeRootGo = null; explodeRoot = null;
                Debug.LogWarning("[Disassembly] glTF 实例化异常：" + ex.Message);
                FinishEnterFailed(); yield break;
            }
            while (!instTask.IsCompleted) yield return null;
            if (instTask.IsFaulted || instTask.IsCanceled || !instTask.Result)
            {
                gltf.Dispose();
                Destroy(explodeRootGo);
                explodeRootGo = null; explodeRoot = null;
                Debug.LogWarning("[Disassembly] glTF 实例化失败：" + (instTask.Exception != null ? instTask.Exception.Message : "false"));
                FinishEnterFailed(); yield break;
            }
            activeGltf = gltf;

            if (originalModel != info.transform)
            {
                originalModelWasActive = originalModel.gameObject.activeSelf;
                originalModel.gameObject.SetActive(false);
            }
            else
            {
                originalModelWasActive = true;
            }

            ConfigureRuntime(explodeRoot);
            // 头显端相机姿态由 XR 头显驱动，不能手动搬动 Main Camera；保持观众当前位置观察
            if (!IsXrMode) SetupOrbitCamera(explodeRoot);
            playbackTime = 0f; manualOverride = false; playing = autoPlayOnEnter;
            explodeFactor = 0f;
            ApplyExplode();
            UpdateHighlights();
            state = State.Active;
            if (worldUI == null) worldUI = FindObjectOfType<ExhibitWorldUI>();
            if (worldUI != null) worldUI.ShowDisassembly(info.displayName);
            Nb9Log.V("[Disassembly] 进入实时拆解 " + info.exhibitId + "（" + meta.title + "），parts=" + runtimeParts.Count +
                      " highlights=" + runtimeHighlights.Count + " labels=" + runtimeLabels.Count);
        }

        void FinishEnterFailed()
        {
            PanoramaHUD.Suppressed = false;
            RestoreControl();
            if (worldUI != null) worldUI.HideDisassembly();
            currentInfo = null;
            state = State.Idle;
            if (interactor != null)
            {
                interactor.enabled = true;
                interactor.Scan();
            }
        }

        /// <summary>退出实时拆解，恢复原模型、相机、转台、拾取与第一人称。</summary>
        public void End()
        {
            if (state != State.Active && state != State.Loading) return;
            StopAllCoroutines();
            if (originalModel != null)
            {
                if (originalModel != (currentInfo != null ? currentInfo.transform : null))
                    originalModel.gameObject.SetActive(originalModelWasActive);
            }
            originalModel = null;
            if (explodeRootGo != null) Destroy(explodeRootGo);
            explodeRootGo = null; explodeRoot = null;
            activeGltf = null;
            runtimeParts.Clear(); runtimeHighlights.Clear(); runtimeLabels.Clear();
            RestoreControl();
            RestoreOrbitCamera();
            if (worldUI != null) worldUI.HideDisassembly();
            PanoramaHUD.Suppressed = false;
            Nb9Log.V("[Disassembly] 退出实时拆解 " + (currentInfo != null ? currentInfo.exhibitId : "?"));
            currentInfo = null; meta = null; state = State.Idle;
            if (interactor != null)
            {
                interactor.enabled = true;
                interactor.Scan();
            }
        }

        void PauseControls()
        {
            playedTurnsCleanup();
            if (panel != null && panel.IsShown) panel.Hide();
            if (interactor != null)
            {
                firstPerson = interactor.GetComponent<FirstPersonController>();
                if (firstPerson == null) firstPerson = GetComponent<FirstPersonController>();
                if (firstPerson != null) firstPerson.enabled = false;
                interactor.enabled = false;
            }
        }

        void playedTurnsCleanup()
        {
            pausedTurns.Clear();
            if (currentInfo == null) return;
            foreach (Turntable tt in currentInfo.GetComponentsInChildren<Turntable>(true))
            {
                if (tt != null)
                {
                    tt.running = false;
                    pausedTurns.Add(tt);
                }
            }
        }

        void RestoreControl()
        {
            foreach (Turntable tt in pausedTurns) if (tt != null) tt.running = true;
            pausedTurns.Clear();
            if (firstPerson != null) { firstPerson.enabled = true; firstPerson = null; }
            else if (interactor != null)
            {
                FirstPersonController fp = interactor.GetComponent<FirstPersonController>();
                if (fp != null) fp.enabled = true;
            }
        }

        // ------------------------------------------------------------ runtime data
        void ConfigureRuntime(Transform root)
        {
            runtimeParts.Clear(); runtimeHighlights.Clear(); runtimeLabels.Clear();
            ceStyle = meta.stages != null && meta.stages.Length > 0;

            Dictionary<string, Transform> map = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
            {
                if (!map.ContainsKey(tr.name)) map[tr.name] = tr;
            }
            // also root itself
            if (!map.ContainsKey(root.name)) map[root.name] = root;

            Dictionary<int, ExplodeStageData> stageMap = new Dictionary<int, ExplodeStageData>();
            if (meta.stages != null)
            {
                for (int i = 0; i < meta.stages.Length; i++)
                {
                    if (meta.stages[i] != null) stageMap[meta.stages[i].id] = meta.stages[i];
                }
            }

            for (int i = 0; i < meta.parts.Length; i++)
            {
                ExplodePartData pd = meta.parts[i];
                if (pd == null || string.IsNullOrEmpty(pd.name)) continue;
                Transform tr;
                if (!map.TryGetValue(pd.name, out tr)) continue;

                Vector3 delta = Vector3.zero;
                float ws = 0f, ww = 1f; int ease = 3;
                if (pd.distance_vector != null && pd.distance_vector.Length >= 3)
                {
                    Vector3 gltfVec = new Vector3(pd.distance_vector[0], pd.distance_vector[1], pd.distance_vector[2]);
                    delta = GltfToUnity(gltfVec);
                    ws = pd.window_start; ww = Mathf.Max(1e-4f, pd.window_width);
                    ease = EaseId(pd.easing);
                }
                else if (ceStyle && !string.IsNullOrEmpty(pd.axis) && Mathf.Abs(pd.distance_m) > 1e-7f)
                {
                    Vector3 bAxis = pd.axis.StartsWith("X") ? Vector3.right :
                                    pd.axis.StartsWith("Y") ? Vector3.up : Vector3.forward;
                    Vector3 bVec = bAxis * pd.distance_m;
                    delta = BlenderToUnity(bVec);
                    ExplodeStageData st;
                    if (stageMap.TryGetValue(pd.stage, out st) && st.ef_window != null && st.ef_window.Length >= 2)
                    {
                        ws = st.ef_window[0]; ww = Mathf.Max(1e-4f, st.ef_window[1] - st.ef_window[0]);
                        ease = EaseId(string.IsNullOrEmpty(st.ease) ? "smoothstep" : st.ease);
                    }
                }
                if (delta.sqrMagnitude <= 1e-12f) continue;
                RuntimePart rp = new RuntimePart
                {
                    name = pd.name, transform = tr, baseLocalPos = tr.localPosition,
                    delta = delta, windowStart = ws, windowWidth = ww, ease = ease
                };
                runtimeParts.Add(rp);
            }

            if (meta.highlights != null)
            {
                for (int i = 0; i < meta.highlights.Length; i++)
                {
                    ExplodeHighlightData hd = meta.highlights[i];
                    if (hd == null || string.IsNullOrEmpty(hd.name)) continue;
                    Transform tr;
                    if (!map.TryGetValue(hd.name, out tr)) continue;
                    RuntimeHighlight rh = new RuntimeHighlight { name = hd.name, go = tr.gameObject, threshold = 0.90f };
                    runtimeHighlights.Add(rh);
                    tr.gameObject.SetActive(false);
                }
            }

            if (meta.labels != null)
            {
                for (int i = 0; i < meta.labels.Length; i++)
                {
                    ExplodeLabelData ld = meta.labels[i];
                    if (ld == null) continue;
                    Vector3 local = Vector3.zero;
                    if (ld.anchor != null && ld.anchor.Length >= 3)
                    {
                        local = GltfToUnity(new Vector3(ld.anchor[0], ld.anchor[1], ld.anchor[2]));
                    }
                    else if (ld.target != null && ld.target.Length >= 3)
                    {
                        Vector3 t = new Vector3(ld.target[0], ld.target[1], ld.target[2]);
                        local = ceStyle ? BlenderToUnity(t) : GltfToUnity(t);
                    }
                    runtimeLabels.Add(new RuntimeLabel
                    {
                        text = string.IsNullOrEmpty(ld.text) ? ld.name : ld.text,
                        localAnchor = local, visibleWhen = ld.visible_when
                    });
                }
            }

            // timeline parameters
            if (meta.animation != null)
            {
                fps = Mathf.Max(1f, meta.animation.fps);
                frameStart = meta.animation.frame_start;
                frameEnd = meta.animation.frame_end;
                duration = meta.animation.duration_sec > 0.01f ? meta.animation.duration_sec : Mathf.Max(0.1f, (frameEnd - frameStart) / fps);
            }
            else
            {
                fps = 30f; frameStart = 1f; frameEnd = 360f; duration = 12f;
            }
        }

        static Vector3 GltfToUnity(Vector3 g)
        {
            // glTFast 将 glTF 右手系 (x,y,z) 转为 Unity 左手系 (-x,y,z)
            return new Vector3(-g.x, g.y, g.z);
        }

        static Vector3 BlenderToUnity(Vector3 b)
        {
            // Blender Z-up -> glTF Y-up (x, z, -y) -> Unity (-x, z, -y)
            return new Vector3(-b.x, b.z, -b.y);
        }

        static int EaseId(string name)
        {
            if (string.IsNullOrEmpty(name)) return 3;
            switch (name.Trim().ToLowerInvariant())
            {
                case "linear": return 0;
                case "ease_out": return 1;
                case "ease_in": return 2;
                case "smoothstep": return 3;
                default: return 3;
            }
        }

        static float Ease(int id, float t)
        {
            t = Mathf.Clamp01(t);
            switch (id)
            {
                case 0: return t;
                case 1: return 1f - (1f - t) * (1f - t);
                case 2: return t * t;
                default: return t * t * (3f - 2f * t);
            }
        }

        // ------------------------------------------------------------ playback / apply
        public void Play()
        {
            manualOverride = false;
            if (playbackTime >= duration - 0.001f) playbackTime = 0f;
            playing = true;
        }

        public void Pause()
        {
            playing = false;
        }

        public void ResetPlayback()
        {
            manualOverride = false;
            playing = false;
            playbackTime = 0f;
            explodeFactor = 0f;
            ApplyExplode();
            UpdateHighlights();
        }

        /// <summary>外部直接设置 explode_factor（0..1），用于调试 / 自动化对拍。</summary>
        public void SetExplodeFactor(float ef)
        {
            manualOverride = true;
            playing = false;
            manualFactor = Mathf.Clamp01(ef);
            explodeFactor = manualFactor;
            ApplyExplode();
            UpdateHighlights();
        }

        float SampleTimeline(float sec)
        {
            float frame = frameStart + sec * fps;
            ExplodeKeyframeData[] kfs = meta != null && meta.animation != null ? meta.animation.keyframes : null;
            if (kfs != null && kfs.Length >= 2)
            {
                if (frame <= kfs[0].frame) return Mathf.Clamp01(kfs[0].value);
                for (int i = 0; i < kfs.Length - 1; i++)
                {
                    ExplodeKeyframeData a = kfs[i], b = kfs[i + 1];
                    if (frame >= a.frame && frame <= b.frame)
                    {
                        if (Mathf.Abs(b.frame - a.frame) < 0.0001f) return Mathf.Clamp01(b.value);
                        float t = (frame - a.frame) / (b.frame - a.frame);
                        bool bez = !string.IsNullOrEmpty(a.interpolation) && a.interpolation.ToUpperInvariant() == "BEZIER";
                        if (bez) t = t * t * (3f - 2f * t);
                        return Mathf.Clamp01(Mathf.Lerp(a.value, b.value, t));
                    }
                }
                return Mathf.Clamp01(kfs[kfs.Length - 1].value);
            }
            // CE meta 默认 keyframes（30 fps，360 帧 = 12 s）：
            // 1/30 合体；30..210 展开 0→1；210..270 停留 1；270..330 复位 1→0；330..360 收尾 0
            float f = frame;
            if (f <= 30f) return 0f;
            if (f <= 210f) return Mathf.Clamp01((f - 30f) / 180f);
            if (f <= 270f) return 1f;
            if (f <= 330f) { float t = (f - 270f) / 60f; t = t * t * (3f - 2f * t); return Mathf.Clamp01(1f - t); }
            return 0f;
        }

        void ApplyExplode()
        {
            float ef = explodeFactor;
            for (int i = 0; i < runtimeParts.Count; i++)
            {
                RuntimePart p = runtimeParts[i];
                if (p.transform == null) continue;
                float t = Mathf.Clamp01((ef - p.windowStart) / Mathf.Max(0.0001f, p.windowWidth));
                float e = Ease(p.ease, t);
                p.transform.localPosition = p.baseLocalPos + p.delta * (distScale * e);
            }
        }

        void UpdateHighlights()
        {
            bool show = explodeFactor > 0.90f;
            for (int i = 0; i < runtimeHighlights.Count; i++)
            {
                RuntimeHighlight h = runtimeHighlights[i];
                if (h.go != null) h.go.SetActive(show && explodeFactor > h.threshold);
            }
        }

        // ------------------------------------------------------------ camera
        void SetupOrbitCamera(Transform root)
        {
            savedView = view;
            savedCamPos = view.transform.position;
            savedCamRot = view.transform.rotation;
            savedCamOrtho = view.orthographic;
            savedCamFov = view.fieldOfView;

            Renderer[] rends = explodeRoot.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                modelBounds = b;
            }
            else modelBounds = new Bounds(root.position, Vector3.one * 0.25f);
            orbitTarget = modelBounds.center;
            float radius = Mathf.Max(0.05f, modelBounds.extents.magnitude);
            orbitDist = Mathf.Max(radius * 3.0f, 0.35f);
            orbitYaw = 28f; orbitPitch = 18f;
            ApplyOrbitCamera();
        }

        void ApplyOrbitCamera()
        {
            if (view == null) return;
            Quaternion q = Quaternion.Euler(orbitPitch, orbitYaw, 0f);
            Vector3 forward = q * Vector3.forward;
            Vector3 pos = orbitTarget - forward * orbitDist;
            view.transform.position = pos;
            view.transform.rotation = Quaternion.LookRotation(orbitTarget - pos, Vector3.up);
        }

        void RestoreOrbitCamera()
        {
            if (savedView == null) return;
            savedView.transform.position = savedCamPos;
            savedView.transform.rotation = savedCamRot;
            savedView.orthographic = savedCamOrtho;
            savedView.fieldOfView = savedCamFov;
            savedView = null;
        }

        // ------------------------------------------------------------ update
        void Update()
        {
            if (state == State.Idle) return;
            bool xrMode = router != null && router.mode == InputMode.XR && router.Active != null;
            if (xrMode && router.Active.BackDown) { End(); return; }
            if (Input.GetKeyDown(KeyCode.Escape)) { End(); return; }
            if (state != State.Active) return;
            if (xrMode)
            {
                // 头显端：R3 播放/暂停，A/X 复位播放；B/Y 返回（上方处理）。
                if (router.Active.RightStickClickDown)
                {
                    if (playing) Pause(); else Play();
                }
                if (router.Active.JumpDown) ResetPlayback();
                if (router.Active.LeftStickClickDown) labelVisible = !labelVisible;
                float scrub = router.Active.Look.x;
                if (Mathf.Abs(scrub) > 0.35f)
                {
                    float t = Mathf.Clamp01(playbackTime / Mathf.Max(0.01f, duration) + scrub * Time.deltaTime * 0.35f);
                    manualOverride = false;
                    playing = false;
                    playbackTime = t * duration;
                }
            }
            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (playing) Pause(); else Play();
            }
            if (Input.GetKeyDown(KeyCode.R)) ResetPlayback();
            if (Input.GetKeyDown(KeyCode.L)) labelVisible = !labelVisible;

            // orbit/zoom（头显端不响应鼠标/滚轮，避免与 XR 头显相机姿态冲突）
            if (!IsXrMode && view != null)
            {
                if (Input.GetMouseButtonDown(0))
                {
                    dragging = true; lastMouse = Input.mousePosition;
                }
                if (Input.GetMouseButtonUp(0)) dragging = false;
                if (dragging && Input.GetMouseButton(0))
                {
                    Vector3 dm = Input.mousePosition - lastMouse;
                    lastMouse = Input.mousePosition;
                    orbitYaw += dm.x * 0.22f;
                    orbitPitch = Mathf.Clamp(orbitPitch - dm.y * 0.18f, -80f, 80f);
                    ApplyOrbitCamera();
                }
                float wheel = Input.GetAxis("Mouse ScrollWheel");
                if (Mathf.Abs(wheel) > 0.0001f)
                {
                    orbitDist = Mathf.Clamp(orbitDist * (1f - wheel * 0.8f), 0.12f, 4.0f);
                    ApplyOrbitCamera();
                }
            }

            if (manualOverride)
            {
                explodeFactor = Mathf.Clamp01(manualFactor);
            }
            else
            {
                if (playing)
                {
                    playbackTime += Time.deltaTime;
                    if (playbackTime >= duration)
                    {
                        playbackTime = duration;
                        playing = false;
                    }
                }
                explodeFactor = SampleTimeline(playbackTime);
            }
            ApplyExplode();
            UpdateHighlights();
        }

        // ------------------------------------------------------------ OnGUI overlay
        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            titleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            titleStyle.normal.textColor = Color.white;
            subStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            subStyle.normal.textColor = new Color(1f, 0.86f, 0.62f, 0.95f);
            bodyStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, wordWrap = true };
            bodyStyle.normal.textColor = new Color(1f, 1f, 1f, 0.92f);
            noteStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            noteStyle.normal.textColor = new Color(1f, 0.80f, 0.52f, 0.92f);
            btnStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            btnStyle.normal.textColor = new Color(1f, 0.95f, 0.86f, 1f);
            btnStyle.hover.textColor = Color.white;
            btnPrimaryStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            btnPrimaryStyle.normal.textColor = new Color(0.10f, 0.08f, 0.05f, 0.95f);
            btnPrimaryStyle.hover.textColor = new Color(0.10f, 0.08f, 0.05f, 1f);
            smallStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            smallStyle.normal.textColor = new Color(1f, 1f, 1f, 0.82f);
            labelStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            labelStyle.normal.textColor = new Color(1f, 0.95f, 0.82f, 0.98f);
            centerStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            centerStyle.normal.textColor = Color.white;
        }

        void OnGUI()
        {
            if (!Application.isPlaying) return;
            if (state == State.Loading)
            {
                EnsureStyles();
                centerStyle.fontSize = Mathf.RoundToInt(18f * Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.25f));
                GUI.Label(new Rect(0, Screen.height * 0.5f - 20f, Screen.width, 40f), "正在加载实时拆解模型…", centerStyle);
                return;
            }
            if (state != State.Active) return;
            EnsureStyles();
            float w = Screen.width, h = Screen.height;
            float s = Mathf.Clamp(h / 1080f, 0.72f, 1.25f);
            float pad = 24f * s;

            // top-left title card
            string title = (string.IsNullOrEmpty(meta.title) ? (currentInfo != null ? currentInfo.displayName : "展品") : meta.title);
            titleStyle.fontSize = Mathf.RoundToInt(23f * s);
            subStyle.fontSize = Mathf.RoundToInt(13.5f * s);
            bodyStyle.fontSize = Mathf.RoundToInt(13f * s);
            string sub = "实时拆解 · " + (string.IsNullOrEmpty(meta.exhibit) ? "" : meta.exhibit) + "  |  explode_factor = " + explodeFactor.ToString("F2") +
                         "  |  切片 " + (explodeFactor > 0.90f ? "高亮" : "—") + (labelVisible ? " · 标注开" : " · 标注关");
            float cardW = Mathf.Min(w * 0.48f, 680f * s);
            string desc = meta.description ?? "";
            float descW = cardW - 32f * s;
            float descH = string.IsNullOrEmpty(desc) ? 0f : Mathf.Clamp(bodyStyle.CalcHeight(new GUIContent(desc), descW), 18f * s, 56f * s);
            float cardH = 78f * s + descH;
            DrawRect(new Rect(pad, pad, cardW, cardH), new Color(0.03f, 0.04f, 0.05f, 0.86f));
            DrawBorder(new Rect(pad, pad, cardW, cardH), new Color(1f, 1f, 1f, 0.14f), 1f);
            DrawRect(new Rect(pad, pad, 5f * s, cardH), new Color(0.90f, 0.62f, 0.22f, 0.95f));
            GUI.Label(new Rect(pad + 20f * s, pad + 10f * s, cardW - 32f * s, 34f * s), title, titleStyle);
            GUI.Label(new Rect(pad + 20f * s, pad + 46f * s, cardW - 32f * s, 24f * s), sub, subStyle);
            if (descH > 0f)
                GUI.Label(new Rect(pad + 20f * s, pad + 70f * s, descW, descH), desc, bodyStyle);

            // 事实说明独立成条，紧贴标题卡下方；标签列表从说明条下方开始，避免三块文字叠在一起
            float stackBottom = pad + cardH + 10f * s;
            if (!string.IsNullOrEmpty(meta.fact_note))
            {
                noteStyle.fontSize = Mathf.RoundToInt(12f * s);
                float nw = Mathf.Min(w * 0.46f, 600f * s);
                DrawRect(new Rect(pad, stackBottom, nw, 30f * s), new Color(0.03f, 0.04f, 0.05f, 0.88f));
                GUI.Label(new Rect(pad + 10f * s, stackBottom, nw - 16f * s, 30f * s), meta.fact_note, noteStyle);
                stackBottom += 38f * s;
            }

            // close button top-right
            Rect closeRect = new Rect(w - pad - 104f * s, pad, 104f * s, 42f * s);
            bool ch = closeRect.Contains(Event.current.mousePosition);
            DrawRect(closeRect, new Color(1f, 1f, 1f, ch ? 0.18f : 0.09f));
            DrawBorder(closeRect, new Color(1f, 1f, 1f, 0.20f), 1f);
            btnStyle.fontSize = Mathf.RoundToInt(14f * s);
            GUI.Label(closeRect, "关闭 Esc", btnStyle);
            if (GUI.Button(closeRect, GUIContent.none, GUIStyle.none)) { End(); return; }

            // labels + leader lines
            if (labelVisible && explodeFactor > 0.86f && runtimeLabels.Count > 0 && view != null && explodeRoot != null)
            {
                float ly = stackBottom + 4f * s;
                labelStyle.fontSize = Mathf.RoundToInt(14f * s);
                for (int i = 0; i < runtimeLabels.Count; i++)
                {
                    RuntimeLabel rl = runtimeLabels[i];
                    if (rl == null) continue;
                    Vector3 world = explodeRoot.TransformPoint(rl.localAnchor);
                    Vector3 sp = view.WorldToScreenPoint(world);
                    float boxW = Mathf.Min(430f * s, Mathf.Max(220f * s, rl.text.Length * 16.5f * s + 36f * s));
                    float boxH = 38f * s;
                    Rect box = new Rect(pad, ly, boxW, boxH);
                    DrawRect(box, new Color(0.03f, 0.04f, 0.05f, 0.88f));
                    DrawBorder(box, new Color(0.92f, 0.62f, 0.22f, 0.75f), 1.5f);
                    DrawRect(new Rect(box.x, box.y, 4f * s, boxH), new Color(1f, 0.70f, 0f, 1f));
                    GUI.Label(box, rl.text, labelStyle);
                    if (sp.z > 0.01f)
                    {
                        float ax = sp.x;
                        float ay = h - sp.y;
                        Vector2 from = new Vector2(box.x + box.width, box.y + box.height * 0.5f);
                        Vector2 to = new Vector2(ax, ay);
                        DrawLine(from, to, 1.6f * s, new Color(1f, 0.72f, 0.10f, 0.85f));
                        DrawRect(new Rect(ax - 4f * s, ay - 4f * s, 8f * s, 8f * s), new Color(1f, 0.70f, 0f, 0.95f));
                    }
                    ly += boxH + 10f * s;
                }
            }

            // bottom control bar
            float barW = Mathf.Min(w - pad * 2f, 940f * s);
            float barH = 104f * s;
            float barX = (w - barW) * 0.5f;
            float barY = h - barH - pad;
            DrawRect(new Rect(barX, barY, barW, barH), new Color(0.03f, 0.04f, 0.05f, 0.88f));
            DrawBorder(new Rect(barX, barY, barW, barH), new Color(1f, 1f, 1f, 0.14f), 1f);

            float bx = barX + 18f * s, by = barY + 14f * s;
            float bh = 38f * s, bw = 92f * s;
            btnPrimaryStyle.fontSize = Mathf.RoundToInt(13.5f * s);
            btnStyle.fontSize = Mathf.RoundToInt(13.5f * s);

            Rect playRect = new Rect(bx, by, bw, bh);
            DrawRect(playRect, new Color(0.92f, 0.62f, 0.22f, 0.95f));
            GUI.Label(playRect, playing ? "暂停" : "播放", btnPrimaryStyle);
            if (GUI.Button(playRect, GUIContent.none, GUIStyle.none))
            {
                if (playing) Pause(); else Play();
            }
            bx += bw + 8f * s;

            Rect resetRect = new Rect(bx, by, bw, bh);
            DrawRect(resetRect, new Color(1f, 1f, 1f, 0.12f));
            DrawBorder(resetRect, new Color(1f, 1f, 1f, 0.22f), 1f);
            GUI.Label(resetRect, "复位", btnStyle);
            if (GUI.Button(resetRect, GUIContent.none, GUIStyle.none)) ResetPlayback();
            bx += bw + 8f * s;

            Rect lblRect = new Rect(bx, by, 108f * s, bh);
            DrawRect(lblRect, new Color(1f, 1f, 1f, labelVisible ? 0.18f : 0.08f));
            DrawBorder(lblRect, new Color(1f, 1f, 1f, 0.22f), 1f);
            GUI.Label(lblRect, labelVisible ? "标注：开" : "标注：关", btnStyle);
            if (GUI.Button(lblRect, GUIContent.none, GUIStyle.none)) labelVisible = !labelVisible;
            bx += 108f * s + 14f * s;

            // slider
            float sliderW = Mathf.Max(120f * s, barX + barW - bx - 18f * s);
            Rect sliderRect = new Rect(bx, by + 2f * s, sliderW, 24f * s);
            float curT = manualOverride ? Mathf.Clamp01(manualFactor) : (duration > 0.01f ? Mathf.Clamp01(playbackTime / duration) : 0f);
            float newT = GUI.HorizontalSlider(sliderRect, curT, 0f, 1f);
            if (Mathf.Abs(newT - curT) > 0.0005f)
            {
                playing = false; manualOverride = false;
                playbackTime = newT * duration;
                explodeFactor = SampleTimeline(playbackTime);
                ApplyExplode(); UpdateHighlights();
            }
            smallStyle.fontSize = Mathf.RoundToInt(12f * s);
            string info = "拖动进度或鼠标左键旋转 / 滚轮缩放 / 空格播放暂停 / R 复位 / L 标注 / Esc 关闭" +
                          "   |   t=" + (manualOverride ? (explodeFactor * duration).ToString("F1") : playbackTime.ToString("F1")) + "s / " + duration.ToString("F1") + "s";
            GUI.Label(new Rect(bx, by + 32f * s, sliderW, 20f * s), info, smallStyle);
            GUI.Label(new Rect(bx, by + 54f * s, sliderW, 20f * s),
                      "当前阶段：explode_factor=" + explodeFactor.ToString("F3") + "  dist_scale=" + distScale.ToString("F2") +
                      "  highlight_strength=" + highlightStrength.ToString("F1"), smallStyle);

            // 底部事实说明已并入顶部说明条，避免与左上标题卡/标签列表重复叠放
        }

        void DrawLine(Vector2 a, Vector2 b, float width, Color color)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Matrix4x4 old = GUI.matrix;
            Color oldColor = GUI.color;
            GUI.color = color;
            GUIUtility.RotateAroundPivot(angle, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), white);
            GUI.matrix = old;
            GUI.color = oldColor;
        }

        void DrawRect(Rect r, Color color)
        {
            Color old = GUI.color; GUI.color = color;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        void DrawBorder(Rect r, Color color, float t)
        {
            DrawRect(new Rect(r.x, r.y, r.width, t), color);
            DrawRect(new Rect(r.x, r.yMax - t, r.width, t), color);
            DrawRect(new Rect(r.x, r.y, t, r.height), color);
            DrawRect(new Rect(r.xMax - t, r.y, t, r.height), color);
        }
    }
}