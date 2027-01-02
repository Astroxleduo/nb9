using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using Museum.Preview;
using NB9.Settings;
using UnityEngine;
using UnityEngine.Networking;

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
        // R100 拆解性能（头显）：进入拆解时暂关全部非方向实时灯，改用一盏无阴影方向主光。
        // 拆解爆炸模型约 160 个独立渲染器，Forward 渲染下场景 30+ 盏灯（含多盏 ForcePixel 聚光）
        // 会让每个渲染器多走数遍光照 pass，GPU 满载掉到 2fps；只留方向光后真机实测恢复 ~60fps。
        readonly List<Light> perfDisabledLights = new List<Light>();
        readonly List<int> perfSavedMasks = new List<int>();
        GameObject perfKeyLightGo;
        bool perfLightsOn;

        void BeginPerfLights()
        {
            if (perfLightsOn) return;
            perfDisabledLights.Clear();
            perfSavedMasks.Clear();
            // 关键：仅 enabled=false 不够——ExtendedExhibitManager.UpdateSpotlights 每 0.3s 会把最近
            // 展品聚光重新 enabled=true（ForcePixel）。改为把非方向灯的 cullingMask 清零并保留原值，
            // 即使被别的脚本重新启用也照不亮任何物体、不产生额外光照 pass；退出时逐一还原。
            foreach (Light l in FindObjectsOfType<Light>(true))
            {
                if (l == null || l.type == LightType.Directional) continue;
                if (perfKeyLightGo != null && l.gameObject == perfKeyLightGo) continue;
                perfDisabledLights.Add(l);
                perfSavedMasks.Add(l.cullingMask);
                l.cullingMask = 0;
                if (l.enabled) l.enabled = false;
            }
            perfKeyLightGo = new GameObject("_DisassemblyKeyLight");
            Light key = perfKeyLightGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1f, 0.90f, 0.76f, 1f);
            key.intensity = 1.15f;
            key.shadows = LightShadows.None;
            key.renderMode = LightRenderMode.Auto;
            perfKeyLightGo.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
            perfLightsOn = true;
            Nb9Log.V("[Disassembly] 头显拆解降载：屏蔽 " + perfDisabledLights.Count + " 盏实时灯，仅保留方向主光");
        }

        void EndPerfLights()
        {
            if (!perfLightsOn) return;
            for (int i = 0; i < perfDisabledLights.Count; i++)
            {
                Light l = perfDisabledLights[i];
                if (l != null) l.cullingMask = perfSavedMasks[i];
            }
            perfDisabledLights.Clear();
            perfSavedMasks.Clear();
            if (perfKeyLightGo != null) Destroy(perfKeyLightGo);
            perfKeyLightGo = null;
            perfLightsOn = false;
        }
        public bool IsEngaged { get { return state != State.Idle; } }
        public bool IsPlaying { get { return playing; } }
        public string StateName { get { return state.ToString(); } }
        bool IsXrMode { get { ResolveRouter(); return router != null && router.mode == InputMode.XR; } }

        /// <summary>R100：拆解控制器挂在展品/信息对象上，未必是 Player 的子节点；此前只用 GetComponentInParent
        /// 取不到 PlayerInputRouter，导致 PICO 上 IsXrMode=false：不执行 XR 取景、不接受手柄 B 退出，
        /// 还手动搬动 XR 相机造成镜头钻进场景/柜体（帧率掉到 3fps）。这里用单例/场景查找兜底。</summary>
        void ResolveRouter()
        {
            if (router != null) return;
            router = PlayerInputRouter.Instance;
            if (router == null) router = GetComponentInParent<PlayerInputRouter>();
            if (router == null) router = FindObjectOfType<PlayerInputRouter>();
        }

        /// <summary>供头显世界空间界面取当前应显示的拆解标注（与桌面 OnGUI 标注同一时机：ef &gt; 0.86 且标注开启）。</summary>
        public bool TryGetVisibleLabel(int index, out string text, out Vector3 worldAnchor)
        {
            text = null; worldAnchor = default(Vector3);
            if (!labelVisible || explodeFactor <= LabelShowThreshold || explodeRoot == null) return false;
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
        public bool UsingLegacyVariant { get { return usingLegacyVariant; } }
        public bool HasVariantToggle { get { return currentInfo != null && HasVariantToggleFor(currentInfo.exhibitId); } }
        public bool IsDedicated2026 { get { return meta != null && meta.variant == "dedicated_2026"; } }
        public bool IsBakedTimeline { get { return meta != null && meta.tracks != null && meta.tracks.parts != null && meta.tracks.parts.Length > 0; } }
        float LabelShowThreshold
        {
            get
            {
                if (IsDedicated2026) return 0.68f;
                if (meta != null && meta.label_show_ef > 0f) return Mathf.Clamp01(meta.label_show_ef);
                return 0.86f;
            }
        }

        enum State { Idle, Loading, Active }

        class RuntimeTrack
        {
            public Transform transform;
            public Vector3 baseLocalPos;
            public Quaternion baseLocalRot;
            public Vector3 baseLocalScale;
            public float[] position;
            public float[] rotation;
            public float[] scale;
        }

        class RuntimePart
        {
            public Transform transform;
            public Vector3 baseLocalPos;
            public Quaternion baseLocalRot;
            public Vector3 delta;      // Unity local-space delta at dist_scale = 1
            public float windowStart;
            public float windowWidth;
            public int ease;          // 0 linear, 1 ease_out, 2 ease_in, 3 smoothstep
            public Vector3 clearanceDelta;
            public float clearanceStart;
            public float clearanceWidth;
            public int clearanceEase;
            public float spinYDeg;
            public float spinStart;
            public float spinWidth;
            public int spinEase;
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

        static readonly string[] KnownIds =
        {
            "silver_palace", "silver_pagoda", "sedan_chair", "bamboo_deer_cup", "celadon_chicken_ewer",
            "qiangong_bed", "celadon_lotus_cup_saucer",
            "lianhe_fanghu", "grape_silver_sachet", "bronze_jianfou", "hemudu_bone_si"
        };
        const string SilverDedicatedSuffix = "_2026";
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
        readonly List<Renderer> hiddenSceneRenderers = new List<Renderer>();

        readonly List<RuntimePart> runtimeParts = new List<RuntimePart>();
        readonly List<RuntimeTrack> runtimeTracks = new List<RuntimeTrack>();
        readonly List<RuntimeHighlight> runtimeHighlights = new List<RuntimeHighlight>();
        readonly List<RuntimeLabel> runtimeLabels = new List<RuntimeLabel>();

        Vector3 explodeRootBaseScale = Vector3.one;
        int[] trackSampleFrames;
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
        bool usingLegacyVariant;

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
            ResolveRouter();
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
            EndPerfLights();
            if (state != State.Idle) PanoramaHUD.Suppressed = false;
            RestoreSceneRenderers();
            if (white != null) Destroy(white);
        }

        // ------------------------------------------------------------ paths / availability
        static bool IsKnownId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < KnownIds.Length; i++) if (KnownIds[i] == id) return true;
            return false;
        }

        static string[] AssetRoots()
        {
            return new[]
            {
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "assets", "models")),
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "assets", "models")),
                Path.Combine(Application.streamingAssetsPath, "explode"),
                Path.Combine(Application.streamingAssetsPath, "models"),
                Path.Combine(Application.persistentDataPath, "explode"),
            };
        }

        static bool TryCheckFiles(string root, string metaName, string glbName, out string metaPath, out string glbPath)
        {
            metaPath = Path.Combine(root, metaName);
            glbPath = Path.Combine(root, glbName);
            return File.Exists(metaPath) && File.Exists(glbPath);
        }

        static bool HasDedicatedSilver()
        {
            string[] roots = AssetRoots();
            for (int i = 0; i < roots.Length; i++)
            {
                string mp, gp;
                if (TryCheckFiles(Path.Combine(roots[i], "silver_palace"),
                        "silver_palace_explode" + SilverDedicatedSuffix + "_meta.json",
                        "silver_palace_explode" + SilverDedicatedSuffix + ".glb", out mp, out gp))
                    return true;
            }
            return false;
        }

        static bool HasLegacySilver()
        {
            string[] roots = AssetRoots();
            for (int i = 0; i < roots.Length; i++)
            {
                string mp, gp;
                if (TryCheckFiles(Path.Combine(roots[i], "silver_palace"),
                        "silver_palace_explode_meta.json", "silver_palace_explode.glb", out mp, out gp))
                    return true;
            }
            return false;
        }

        public bool HasVariantToggleFor(string id)
        {
            return id == "silver_palace" && HasDedicatedSilver() && HasLegacySilver();
        }

        public string GetEntryButtonLabel(string id)
        {
            return id == "silver_palace" && HasDedicatedSilver() ? "专属动画（2026）" : "结构拆解（实时）";
        }

        /// <summary>解析拆解资产：silver_palace 默认优先 2026 专属动画；旧版 *_explode.* 保留且可切换。</summary>
        static bool TryResolveVariantPaths(string id, bool preferLegacy, out string metaPath, out string glbPath, out bool resolvedLegacy)
        {
            metaPath = null; glbPath = null; resolvedLegacy = false;
            if (string.IsNullOrEmpty(id)) return false;
            string[] roots = AssetRoots();
            string baseMeta = id + "_explode_meta.json";
            string baseGlb = id + "_explode.glb";
            string dedicatedMeta = id + "_explode" + SilverDedicatedSuffix + "_meta.json";
            string dedicatedGlb = id + "_explode" + SilverDedicatedSuffix + ".glb";
            bool isSilver = id == "silver_palace";
            for (int i = 0; i < roots.Length; i++)
            {
                string dir = Path.Combine(roots[i], id);
                string mp, gp;
                if (isSilver && !preferLegacy)
                {
                    if (TryCheckFiles(dir, dedicatedMeta, dedicatedGlb, out mp, out gp))
                    {
                        metaPath = mp; glbPath = gp; resolvedLegacy = false; return true;
                    }
                    if (TryCheckFiles(dir, baseMeta, baseGlb, out mp, out gp))
                    {
                        metaPath = mp; glbPath = gp; resolvedLegacy = true; return true;
                    }
                }
                else
                {
                    if (TryCheckFiles(dir, baseMeta, baseGlb, out mp, out gp))
                    {
                        metaPath = mp; glbPath = gp; resolvedLegacy = isSilver; return true;
                    }
                }
            }
            return false;
        }

        static bool TryResolvePaths(string id, out string metaPath, out string glbPath)
        {
            bool legacy;
            return TryResolveVariantPaths(id, false, out metaPath, out glbPath, out legacy);
        }

        public bool CanDisassemble(string id)
        {
            bool ok;
            if (availability.TryGetValue(id ?? "", out ok)) return ok;
            if (!IsKnownId(id)) { availability[id ?? ""] = false; return false; }
            string mp, gp;
            // 本地没有时由 BeginInternal 从后端 /assets/<id>/ 下载并缓存（PICO/Android 无本地 assets）；
            // 因此已知 id 始终可作为可拆解入口。
            ok = TryResolvePaths(id, out mp, out gp) || !string.IsNullOrEmpty(Nb9Backend.BaseUrl);
            availability[id ?? ""] = ok;
            return ok;
        }

        // ------------------------------------------------------------ public API
        /// <summary>进入实时拆解模式（面板按钮或自动化调用）。银殿默认使用 2026 专属动画。</summary>
        public void Begin(ExhibitInfo info)
        {
            BeginInternal(info, false);
        }

        /// <summary>直接打开旧版拆解动画（仅银殿等同时保留新旧两版的展品有效；其他展品回退默认）。</summary>
        public void BeginLegacy(ExhibitInfo info)
        {
            BeginInternal(info, true);
        }

        /// <summary>在 2026 专属动画与保留的旧版拆解之间切换（银殿拆解界面按钮 / V 键）。</summary>
        public void ToggleVariant()
        {
            if (state != State.Active || currentInfo == null) return;
            if (!HasVariantToggleFor(currentInfo.exhibitId)) return;
            ExhibitInfo info = currentInfo;
            bool nextLegacy = !usingLegacyVariant;
            End();
            BeginInternal(info, nextLegacy);
        }

        void BeginInternal(ExhibitInfo info, bool preferLegacy)
        {
            if (state != State.Idle || info == null) return;
            if (!GameSettingsController.IsFeatureEnabled("inspect")) return;
            string mp, gp; bool resolvedLegacy;
            if (!TryResolveVariantPaths(info.exhibitId, preferLegacy, out mp, out gp, out resolvedLegacy))
            {
                if (!IsKnownId(info.exhibitId) || string.IsNullOrEmpty(Nb9Backend.BaseUrl))
                {
                    Debug.LogWarning("[Disassembly] 未找到 " + info.exhibitId + " 的 *_explode_meta.json / *_explode.glb");
                    return;
                }
            }
            usingLegacyVariant = resolvedLegacy;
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
            if (mp != null && gp != null && File.Exists(mp) && File.Exists(gp))
            {
                StartCoroutine(LoadAndEnter(mp, gp));
            }
            else
            {
                StartCoroutine(FetchAndEnter(info, preferLegacy));
            }
        }

        /// <summary>PICO/Android 场景：本地资产不存在时从后端 /assets/&lt;id&gt;/ 下载拆解 meta/glb 并缓存到 persistentDataPath/explode/&lt;id&gt;/。</summary>
        IEnumerator FetchAndEnter(ExhibitInfo info, bool preferLegacy)
        {
            string id = info.exhibitId;
            string dir = Path.Combine(Application.persistentDataPath, "explode", id);
            try { Directory.CreateDirectory(dir); }
            catch (Exception ex)
            {
                Debug.LogWarning("[Disassembly] 创建缓存目录失败：" + ex.Message);
                FinishEnterFailed(); yield break;
            }
            string baseUrl = (Nb9Backend.BaseUrl ?? "").TrimEnd('/');
            string[] metaCandidates, glbCandidates;
            if (id == "silver_palace" && !preferLegacy)
            {
                metaCandidates = new[] { id + "_explode" + SilverDedicatedSuffix + "_meta.json", id + "_explode_meta.json" };
                glbCandidates = new[] { id + "_explode" + SilverDedicatedSuffix + ".glb", id + "_explode.glb" };
            }
            else
            {
                metaCandidates = new[] { id + "_explode_meta.json" };
                glbCandidates = new[] { id + "_explode.glb" };
            }
            bool ok = false;
            string lastErr = "";
            for (int vi = 0; vi < metaCandidates.Length; vi++)
            {
                string mp = Path.Combine(dir, metaCandidates[vi]);
                string gp = Path.Combine(dir, glbCandidates[vi]);
                string urlMeta = baseUrl + "/assets/" + id + "/" + metaCandidates[vi];
                string urlGlb = baseUrl + "/assets/" + id + "/" + glbCandidates[vi];
                bool metaOk = false, glbOk = false;
                yield return DownloadToFile(urlMeta, mp, delegate(bool success, string error) { metaOk = success; lastErr = error; });
                if (metaOk)
                    yield return DownloadToFile(urlGlb, gp, delegate(bool success, string error) { glbOk = success; lastErr = error; });
                if (metaOk && glbOk) { ok = true; break; }
            }
            if (!ok)
            {
                Debug.LogWarning("[Disassembly] 下载拆解资产失败（" + id + "）：" + lastErr);
                FinishEnterFailed(); yield break;
            }
            string resolvedMeta, resolvedGlb; bool resolvedLegacy;
            if (!TryResolveVariantPaths(id, preferLegacy, out resolvedMeta, out resolvedGlb, out resolvedLegacy))
            {
                Debug.LogWarning("[Disassembly] 下载完成但未解析到本地拆解资产：" + id);
                FinishEnterFailed(); yield break;
            }
            usingLegacyVariant = resolvedLegacy;
            yield return LoadAndEnter(resolvedMeta, resolvedGlb);
        }

        IEnumerator DownloadToFile(string url, string path, Action<bool, string> done)
        {
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = 30;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    done(false, req.responseCode + " " + req.error + " @ " + url);
                    yield break;
                }
                byte[] data = req.downloadHandler != null ? req.downloadHandler.data : null;
                if (data == null || data.Length == 0)
                {
                    done(false, "empty body @ " + url);
                    yield break;
                }
                try { File.WriteAllBytes(path, data); }
                catch (Exception ex) { done(false, ex.Message); yield break; }
                done(true, "");
            }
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
            explodeRootBaseScale = origScale;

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
            yield return ExhibitTextureBudget.ApplyRoutine(explodeRoot.gameObject, (info != null ? info.exhibitId : "explode") + "_explode");

            // 旧版银殿拆解资产（90 节点）的几何尺寸约为 2026 精修 461 件模型的 1/8.5；
            // 保留旧文件不改动，进入旧版时按当前新模型的世界包络做等比补偿，避免旧版在展台上缩成小点。
            if (usingLegacyVariant && info.exhibitId == "silver_palace")
            {
                float newExtent = WorldMaxExtent(originalModel.gameObject);
                float oldExtent = WorldMaxExtent(explodeRoot.gameObject);
                if (newExtent > 1e-4f && oldExtent > 1e-4f)
                    explodeRoot.localScale *= newExtent / oldExtent;
            }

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
            // R66：进入拆解时暂隐展台、铭牌、近景立牌等非拆解渲染器（与取出观察一致），避免前景大铭牌挡住拆解画面。
            HideSceneRenderers(info);
            ExhibitDisplayPolish.RepairMeshNormals(explodeRoot.gameObject);
            ExhibitExplodeMaterialTuning.Apply(explodeRoot.gameObject, info.exhibitId, usingLegacyVariant);
            // 头显端相机姿态由 XR 头显驱动，不能手动搬动 Main Camera；保持观众当前位置观察
            if (!IsXrMode) SetupOrbitCamera(explodeRoot);
            playbackTime = 0f; manualOverride = false; playing = autoPlayOnEnter;
            explodeFactor = 0f;
            ApplyExplode();
            // R91：头显端把拆解模型搬到头显前合适距离并等比放大到清晰取景（退出即随 _ExplodeModel 销毁）
            if (IsXrMode) SetupXrFraming(explodeRoot);
            UpdateHighlights();
            state = State.Active;
            if (IsXrMode) BeginPerfLights();
            if (worldUI == null) worldUI = FindObjectOfType<ExhibitWorldUI>();
            if (worldUI != null)
            {
                string disName = info.displayName;
                if (IsDedicated2026) disName += " · 2026 专属动画";
                else if (IsBakedTimeline) disName += " · 实时拆解动画";
                else if (usingLegacyVariant && info.exhibitId == "silver_palace") disName += " · 经典旧版";
                worldUI.ShowDisassembly(disName);
            }
            Nb9Log.V("[Disassembly] 进入实时拆解 " + info.exhibitId + "（" + meta.title + "，variant=" +
                      (string.IsNullOrEmpty(meta.variant) ? "legacy" : meta.variant) + "），parts=" + runtimeParts.Count +
                      " highlights=" + runtimeHighlights.Count + " labels=" + runtimeLabels.Count);
        }

        void FinishEnterFailed()
        {
            EndPerfLights();
            RestoreSceneRenderers();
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
            EndPerfLights();
            RestoreSceneRenderers();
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

        void HideSceneRenderers(ExhibitInfo info)
        {
            RestoreSceneRenderers();
            if (info == null || explodeRoot == null) return;
            Renderer[] all = info.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Renderer rr = all[i];
                if (rr == null || !rr.enabled) continue;
                if (rr.transform == explodeRoot || rr.transform.IsChildOf(explodeRoot)) continue;
                // 只隐藏当前真正在场景中显示的展台/铭牌/立牌；拆解 GLB 内预置的高亮节点可能处于 inactive，
                // 若把它们也记进隐藏列表，之后高亮节点 SetActive(true) 时渲染器仍是关闭的。
                if (!rr.gameObject.activeInHierarchy) continue;
                rr.enabled = false;
                hiddenSceneRenderers.Add(rr);
            }
        }

        void RestoreSceneRenderers()
        {
            for (int i = 0; i < hiddenSceneRenderers.Count; i++)
            {
                if (hiddenSceneRenderers[i] != null) hiddenSceneRenderers[i].enabled = true;
            }
            hiddenSceneRenderers.Clear();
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
            runtimeParts.Clear(); runtimeTracks.Clear(); runtimeHighlights.Clear(); runtimeLabels.Clear();
            trackSampleFrames = meta.tracks != null ? meta.tracks.sample_frames : null;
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
                Vector3 clearance = Vector3.zero;
                float cws = 0f, cww = 1f; int ce = 3;
                if (pd.clearance_vector != null && pd.clearance_vector.Length >= 3)
                {
                    Vector3 cg = new Vector3(pd.clearance_vector[0], pd.clearance_vector[1], pd.clearance_vector[2]);
                    clearance = GltfToUnity(cg);
                    cws = pd.clearance_start; cww = Mathf.Max(1e-4f, pd.clearance_width);
                    ce = EaseId(string.IsNullOrEmpty(pd.clearance_easing) ? "smoothstep" : pd.clearance_easing);
                }
                float spinY = 0f, sws = 0f, sww = 1f; int se = 0;
                if (Mathf.Abs(pd.spin_y_deg) > 1e-5f)
                {
                    spinY = pd.spin_y_deg;
                    sws = pd.spin_start; sww = Mathf.Max(1e-4f, pd.spin_width);
                    se = EaseId(string.IsNullOrEmpty(pd.spin_easing) ? "linear" : pd.spin_easing);
                }
                if (delta.sqrMagnitude <= 1e-12f && clearance.sqrMagnitude <= 1e-12f && Mathf.Abs(spinY) <= 1e-5f) continue;
                RuntimePart rp = new RuntimePart
                {
                    name = pd.name, transform = tr, baseLocalPos = tr.localPosition, baseLocalRot = tr.localRotation,
                    delta = delta, windowStart = ws, windowWidth = ww, ease = ease,
                    clearanceDelta = clearance, clearanceStart = cws, clearanceWidth = cww, clearanceEase = ce,
                    spinYDeg = spinY, spinStart = sws, spinWidth = sww, spinEase = se
                };
                runtimeParts.Add(rp);
            }

            if (IsBakedTimeline && trackSampleFrames != null && trackSampleFrames.Length > 0)
            {
                for (int i = 0; i < meta.tracks.parts.Length; i++)
                {
                    ExplodeTrackPartData td = meta.tracks.parts[i];
                    if (td == null || string.IsNullOrEmpty(td.name)) continue;
                    Transform tr;
                    if (!map.TryGetValue(td.name, out tr)) continue;
                    runtimeTracks.Add(new RuntimeTrack
                    {
                        transform = tr,
                        baseLocalPos = tr.localPosition,
                        baseLocalRot = tr.localRotation,
                        baseLocalScale = tr.localScale,
                        position = td.position,
                        rotation = td.rotation,
                        scale = td.scale,
                    });
                }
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

        static float WorldMaxExtent(GameObject go)
        {
            if (go == null) return 0f;
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return 0f;
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        }

        static Vector3 BlenderToUnity(Vector3 b)
        {
            // Blender Z-up -> glTF Y-up (x, z, -y) -> Unity (-x, z, -y)
            return new Vector3(-b.x, b.z, -b.y);
        }

        string CurrentPhaseText(float frame)
        {
            if (meta == null || meta.phases == null) return "";
            for (int i = 0; i < meta.phases.Length; i++)
            {
                ExplodePhaseData p = meta.phases[i];
                if (p == null || string.IsNullOrEmpty(p.text)) continue;
                if (frame >= p.frame_from && frame <= p.frame_to) return p.text;
            }
            return "";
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
            if (IsBakedTimeline)
            {
                return Mathf.Clamp01(sec / Mathf.Max(0.01f, duration));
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

        int SampleIndex(float frame, out float alpha)
        {
            alpha = 0f;
            int n = trackSampleFrames != null ? trackSampleFrames.Length : 0;
            if (n == 0) return 0;
            if (frame <= trackSampleFrames[0]) return 0;
            if (frame >= trackSampleFrames[n - 1]) return n - 1;
            int lo = 0, hi = n - 1;
            while (lo + 1 < hi)
            {
                int mid = (lo + hi) >> 1;
                if (trackSampleFrames[mid] <= frame) lo = mid; else hi = mid;
            }
            float a = trackSampleFrames[lo], b = trackSampleFrames[hi];
            alpha = Mathf.Clamp01((frame - a) / Mathf.Max(0.0001f, b - a));
            return lo;
        }

        void ApplyBakedTracks(float ef)
        {
            float frame = Mathf.LerpUnclamped(frameStart, frameEnd, Mathf.Clamp01(ef));
            float alpha;
            int idx = SampleIndex(frame, out alpha);
            int idx2 = Mathf.Min(idx + 1, trackSampleFrames.Length - 1);
            if (meta.fit != null && meta.fit.scale_at_sample != null && meta.fit.scale_at_sample.Length > 0 && explodeRoot != null)
            {
                int fn = meta.fit.scale_at_sample.Length;
                float fi = Mathf.Clamp01(Mathf.InverseLerp(frameStart, frameEnd, frame)) * (fn - 1);
                int f0 = Mathf.Clamp(Mathf.FloorToInt(fi), 0, fn - 1);
                int f1 = Mathf.Clamp(f0 + 1, 0, fn - 1);
                float fitScale = Mathf.Lerp(meta.fit.scale_at_sample[f0], meta.fit.scale_at_sample[f1], fi - f0);
                explodeRoot.localScale = explodeRootBaseScale * Mathf.Max(0.05f, fitScale);
            }
            for (int i = 0; i < runtimeTracks.Count; i++)
            {
                RuntimeTrack rt = runtimeTracks[i];
                if (rt.transform == null) continue;
                if (rt.position != null && rt.position.Length >= (idx2 + 1) * 3)
                {
                    Vector3 a = new Vector3(rt.position[idx * 3], rt.position[idx * 3 + 1], rt.position[idx * 3 + 2]);
                    Vector3 b = new Vector3(rt.position[idx2 * 3], rt.position[idx2 * 3 + 1], rt.position[idx2 * 3 + 2]);
                    Vector3 g = Vector3.LerpUnclamped(a, b, alpha);
                    Vector3 u = GltfToUnity(g);
                    rt.transform.localPosition = distScale == 1f
                        ? u
                        : Vector3.LerpUnclamped(rt.baseLocalPos, u, distScale);
                }
                if (rt.rotation != null && rt.rotation.Length >= (idx2 + 1) * 4)
                {
                    Quaternion qa = new Quaternion(rt.rotation[idx * 4], -rt.rotation[idx * 4 + 1], -rt.rotation[idx * 4 + 2], rt.rotation[idx * 4 + 3]);
                    Quaternion qb = new Quaternion(rt.rotation[idx2 * 4], -rt.rotation[idx2 * 4 + 1], -rt.rotation[idx2 * 4 + 2], rt.rotation[idx2 * 4 + 3]);
                    if (Quaternion.Dot(qa, qb) < 0f) qb = new Quaternion(-qb.x, -qb.y, -qb.z, -qb.w);
                    Quaternion q = Quaternion.SlerpUnclamped(qa, qb, alpha);
                    float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
                    rt.transform.localRotation = m > 1e-6f
                        ? new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m)
                        : rt.baseLocalRot;
                }
                if (rt.scale != null && rt.scale.Length >= (idx2 + 1) * 3)
                {
                    Vector3 sa = new Vector3(rt.scale[idx * 3], rt.scale[idx * 3 + 1], rt.scale[idx * 3 + 2]);
                    Vector3 sb = new Vector3(rt.scale[idx2 * 3], rt.scale[idx2 * 3 + 1], rt.scale[idx2 * 3 + 2]);
                    rt.transform.localScale = Vector3.LerpUnclamped(sa, sb, alpha);
                }
            }
        }

        void ApplyExplode()
        {
            if (IsBakedTimeline)
            {
                ApplyBakedTracks(explodeFactor);
                return;
            }
            float ef = explodeFactor;
            for (int i = 0; i < runtimeParts.Count; i++)
            {
                RuntimePart p = runtimeParts[i];
                if (p.transform == null) continue;
                Vector3 pos = p.baseLocalPos;
                if (p.delta.sqrMagnitude > 1e-12f)
                {
                    float t = Mathf.Clamp01((ef - p.windowStart) / Mathf.Max(0.0001f, p.windowWidth));
                    pos += p.delta * (distScale * Ease(p.ease, t));
                }
                if (p.clearanceDelta.sqrMagnitude > 1e-12f)
                {
                    float ct = Mathf.Clamp01((ef - p.clearanceStart) / Mathf.Max(0.0001f, p.clearanceWidth));
                    pos += p.clearanceDelta * (distScale * Ease(p.clearanceEase, ct));
                }
                p.transform.localPosition = pos;
                if (Mathf.Abs(p.spinYDeg) > 1e-5f)
                {
                    float st = Mathf.Clamp01((ef - p.spinStart) / Mathf.Max(0.0001f, p.spinWidth));
                    p.transform.localRotation = p.baseLocalRot * Quaternion.Euler(0f, p.spinYDeg * Ease(p.spinEase, st), 0f);
                }
                else
                {
                    p.transform.localRotation = p.baseLocalRot;
                }
            }
        }

        void UpdateHighlights()
        {
            if (IsBakedTimeline) return;
            bool show = explodeFactor > 0.90f;
            for (int i = 0; i < runtimeHighlights.Count; i++)
            {
                RuntimeHighlight h = runtimeHighlights[i];
                if (h.go != null) h.go.SetActive(show && explodeFactor > h.threshold);
            }
        }

        // ------------------------------------------------------------ camera
        static Bounds CalcRendererBounds(Renderer[] rends)
        {
            Bounds b = new Bounds();
            bool has = false;
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>
        /// R91：XR 拆解取景。把 explodeRoot 临时脱离展台，移动到头显正前方约 1.45~1.95 m、
        /// 略低于视线，等比放大到最大尺寸不超过约 0.95 m（动画拆解按 max_extent_factor 预留爆炸包络），
        /// 保留模型世界朝向；explodeRootBaseScale 同步乘系数，兼容 baked fitScale。
        /// </summary>
        void SetupXrFraming(Transform root)
        {
            if (root == null) return;
            if (view == null) view = Camera.main;
            if (view == null) return;
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return;
            Bounds b = CalcRendererBounds(rends);
            float maxExt = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxExt < 1e-4f) return;
            float factor = 1f;
            if (IsBakedTimeline && meta != null && meta.fit != null)
                factor = Mathf.Clamp(meta.fit.max_extent_factor, 1f, 2.5f);
            float targetExtent = Mathf.Clamp(0.95f / Mathf.Max(1f, factor), 0.48f, 0.95f);
            float k = targetExtent / maxExt;

            Transform cam = view.transform;
            Vector3 fwd = cam.forward;
            Vector3 fwdH = new Vector3(fwd.x, 0f, fwd.z);
            if (fwdH.sqrMagnitude < 0.01f) fwdH = fwd;
            fwdH.Normalize();
            float fov = view.fieldOfView > 1f ? Mathf.Max(40f, view.fieldOfView) : 60f;
            float dist = Mathf.Max(1.45f, targetExtent / (2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad)) * 1.65f);
            if (IsBakedTimeline) dist += 0.18f;
            Vector3 eye = cam.position;
            Vector3 desiredCenter = eye + fwdH * dist + Vector3.down * 0.05f;

            root.SetParent(null, true);
            explodeRootBaseScale *= k;
            root.localScale *= k;
            Bounds sb = CalcRendererBounds(root.GetComponentsInChildren<Renderer>(true));
            root.position += desiredCenter - sb.center;
            Nb9Log.V("[Disassembly] XR 取景 " + (currentInfo != null ? currentInfo.exhibitId : "?") +
                      " maxExt=" + maxExt.ToString("F3") + " k=" + k.ToString("F2") +
                      " dist=" + dist.ToString("F2") + " target=" + targetExtent.ToString("F2"));
        }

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
            if (IsBakedTimeline)
            {
                float factor = meta.fit != null ? Mathf.Clamp(meta.fit.max_extent_factor, 1f, 2.5f) : 1f;
                if (factor > 1f)
                {
                    // 新作动画爆炸后的包络大于装配态：拉远机位并略抬高注视点，避免高潮段飞出画面
                    radius *= Mathf.Lerp(1f, factor, 0.65f);
                    orbitTarget += Vector3.up * (modelBounds.extents.y * (factor - 1f) * 0.25f);
                }
                // 高展品（2 m 以上）沿用旧机位会顶到展厅天花/上层楼板，导致整件被遮挡；改用更紧凑距离并压低俯角
                orbitDist = Mathf.Max(radius * 2.15f, 0.35f);
                float maxRise = 3.12f - orbitTarget.y;
                float pitch = maxRise > 0.05f ? Mathf.Asin(Mathf.Clamp01(maxRise / orbitDist)) * Mathf.Rad2Deg : 4f;
                orbitYaw = 28f;
                orbitPitch = Mathf.Clamp(pitch, 4f, 14f);
            }
            else
            {
                orbitDist = Mathf.Max(radius * 3.0f, 0.35f);
                orbitYaw = 28f; orbitPitch = 18f;
            }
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
            ResolveRouter();
            bool xrMode = router != null && router.mode == InputMode.XR && router.Active != null;
            // R91：AI 面板打开时输入让位给 AI 面板（B 只关面板、L3/R3 翻页），避免同帧误退出拆解
            if (xrMode && NB9.AI.RuntimeAiManager.BlocksVrInteraction) return;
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
                // 桌面用 V 切换「2026 专属 / 旧版拆解」；头显无键盘，映射到菜单键 ≡（与语音导览重播不冲突：拆解中语音已暂停输入）
                if (router.Active.MenuDown && HasVariantToggle) { ToggleVariant(); return; }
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
            if (Input.GetKeyDown(KeyCode.V) && HasVariantToggle) { ToggleVariant(); return; }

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
            // R100：头显端拆解标题/进度/退出提示由 ExhibitWorldUI 在相机前世界空间绘制；
            // OnGUI 在双眼 3664×1920 / 单眼裁切下会错位叠字，也会和拆解标注挤在一起，XR 下直接关闭。
            if (IsXrMode) return;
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
            string sub;
            if (IsDedicated2026 || IsBakedTimeline)
            {
                int curFrameSub = Mathf.RoundToInt(Mathf.Lerp(frameStart, frameEnd, Mathf.Clamp01(explodeFactor)));
                sub = (string.IsNullOrEmpty(meta.variant_label) ? (IsDedicated2026 ? "2026 专属动画" : "实时拆解动画") : meta.variant_label) +
                      "  |  帧 " + curFrameSub + "/" + Mathf.RoundToInt(frameEnd) +
                      (labelVisible ? " · 标注开" : " · 标注关");
            }
            else
            {
                sub = (usingLegacyVariant && meta.exhibit == "silver_palace" ? "经典旧版（保留） · " : "实时拆解 · ") +
                      (string.IsNullOrEmpty(meta.exhibit) ? "" : meta.exhibit) + "  |  explode_factor = " + explodeFactor.ToString("F2") +
                      "  |  切片 " + (explodeFactor > 0.90f ? "高亮" : "—") + (labelVisible ? " · 标注开" : " · 标注关");
            }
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
            // R91：头显模式改由 ExhibitWorldUI 在相机前方世界空间绘制标注（字号/线宽可随视距放大），
            // 这里不再重复画一份屏幕空间小字，避免左上角再出现一套细小标注。
            float labelShowThreshold = LabelShowThreshold;
            if (!IsXrMode && labelVisible && explodeFactor > labelShowThreshold && runtimeLabels.Count > 0 && view != null && explodeRoot != null)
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
            bx += 108f * s + 8f * s;

            if (HasVariantToggle)
            {
                Rect varRect = new Rect(bx, by, 126f * s, bh);
                bool vh = varRect.Contains(Event.current.mousePosition);
                DrawRect(varRect, new Color(1f, 0.78f, 0.42f, vh ? 0.26f : 0.14f));
                DrawBorder(varRect, new Color(1f, 0.78f, 0.42f, vh ? 0.85f : 0.50f), 1.2f * s);
                GUI.Label(varRect, usingLegacyVariant ? "切回2026专属" : "切换旧版拆解", btnStyle);
                if (GUI.Button(varRect, GUIContent.none, GUIStyle.none))
                {
                    ToggleVariant();
                    return;
                }
                bx += 126f * s + 8f * s;
            }
            else
            {
                bx += 6f * s;
            }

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
            string variantHint = HasVariantToggle ? " / V 切换至" + (usingLegacyVariant ? "2026专属" : "旧版拆解") : "";
            string info = "拖动进度或鼠标左键旋转 / 滚轮缩放 / 空格播放暂停 / R 复位 / L 标注 / Esc 关闭" + variantHint +
                          "   |   t=" + (manualOverride ? (explodeFactor * duration).ToString("F1") : playbackTime.ToString("F1")) + "s / " + duration.ToString("F1") + "s";
            GUI.Label(new Rect(bx, by + 32f * s, sliderW, 20f * s), info, smallStyle);
            string stageLine;
            if (IsDedicated2026)
            {
                int curFrame = Mathf.RoundToInt(Mathf.Lerp(frameStart, frameEnd, Mathf.Clamp01(explodeFactor)));
                string phase = explodeFactor < 0.36f ? "① 屋盖/斗栱/立柱/台基错峰展开"
                             : explodeFactor < 0.67f ? "② 爆炸全景停留"
                             : explodeFactor < 0.72f ? "③ 上层屋盖二次外掀 · 银塔将现"
                             : "④ 殿内银塔升起 · 逐层展开缓转";
                stageLine = "2026 专属动画 · " + phase + "  |  帧 " + curFrame + "/" + Mathf.RoundToInt(frameEnd) +
                            "  dist_scale=" + distScale.ToString("F2");
            }
            else if (IsBakedTimeline)
            {
                int curFrame = Mathf.RoundToInt(Mathf.Lerp(frameStart, frameEnd, Mathf.Clamp01(explodeFactor)));
                string phase = CurrentPhaseText(curFrame);
                stageLine = (string.IsNullOrEmpty(meta.variant_label) ? "新作实时拆解动画" : meta.variant_label) +
                            (string.IsNullOrEmpty(phase) ? "" : " · " + phase) +
                            "  |  帧 " + curFrame + "/" + Mathf.RoundToInt(frameEnd) +
                            "  t=" + (Mathf.Clamp01(explodeFactor) * duration).ToString("F1") + "s";
            }
            else
            {
                stageLine = "当前阶段：explode_factor=" + explodeFactor.ToString("F3") + "  dist_scale=" + distScale.ToString("F2") +
                            "  highlight_strength=" + highlightStrength.ToString("F1");
            }
            GUI.Label(new Rect(bx, by + 54f * s, sliderW, 20f * s), stageLine, smallStyle);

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