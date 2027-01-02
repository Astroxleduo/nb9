using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using GLTFast;
using Museum.Preview;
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
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展厅内「自由换展」：任意已加载展台（以及入口自由换展台）可换成 38 主展 + 69 扩展/特别展共 107 件任意模型。
    /// - F4 打开面板：选目标展台、搜索模型、点击换上 / 换下一件 / 恢复原展品；
    /// - AI 助手本地命令：把当前展品换成银塔 / 把羽人竞渡纹铜钺换成银塔 / 换下一件 / 恢复原展品；
    /// - 原模型不销毁而是隐藏，换回时无损恢复；换上新模型沿用展台、铭牌、展签、聚光与语音导览；
    /// - 下载 → glTFast 解析 → 落位成功后才替换，失败不动旧模型；入场沿用 ExhibitTransitionController 升起过渡。
    /// </summary>
    [DefaultExecutionOrder(-24)]
    public class ExhibitSwapController : MonoBehaviour
    {
        public static ExhibitSwapController Instance { get; private set; }
        public static bool IsOpen { get; private set; }
        public static bool IsBusy { get { return Instance != null && Instance._busy; } }

        [Header("后端目录（107 件：主展 38 + 扩展/特别展 69）")]
        public string baseUrl = Nb9Backend.BaseUrl;
        public string mainPath = "/exhibits";
        public string extendedPath = "/exhibits/extended";
        public float requestTimeoutSeconds = 30f;

        [Header("自由换展台")]
        public Vector3 boothGround = new Vector3(-2.7f, -0.7f, -52.25f);
        public float boothRadius = 0.72f;
        public float boothHeight = 0.86f;
        public float targetExtent = 1.05f;
        public float turntableRpm = 0.55f;
        public string initialExhibitId = "si_beaker_vase_F1980.193";

        [Header("面板")]
        public KeyCode toggleKey = KeyCode.F4;

        [Serializable]
        class CatalogItem
        {
            public string id;
            public string name;
            public string description;
            public string era;
            public string category;
            public string modelUrl;
            public string group;
            public bool isExtended;
            public string license;
            public string source;
            public string sourceUrl;
            public string attribution;
            public string teachingLabel;
        }

        [Serializable]
        class PresetEntry
        {
            public string id;
            public string title;
            public string description;
            public int count;
            public int extended_count;
            public bool extended_filter_active;
            public bool keep_main;
        }

        [Serializable]
        class PresetCurrent
        {
            public string preset;
            public string title;
            public int revision;
            public int count;
        }

        [Serializable]
        class PresetListResponse
        {
            public int version;
            public PresetCurrent current;
            public List<PresetEntry> presets;
        }

        class InfoSnapshot
        {
            public string exhibitId, displayName, description, era, category, modelUrl;
            public int manifestVersion, displayIndex, displayTotal, laneIndex;
            public string laneTitle, groupTitle, license, source, sourceUrl, attribution, teachingLabel;
            public bool isExtended;

            public InfoSnapshot(ExhibitInfo i)
            {
                exhibitId = i.exhibitId; displayName = i.displayName; description = i.description;
                era = i.era; category = i.category; modelUrl = i.modelUrl;
                manifestVersion = i.manifestVersion; displayIndex = i.displayIndex; displayTotal = i.displayTotal;
                laneIndex = i.laneIndex; laneTitle = i.laneTitle; isExtended = i.isExtended;
                groupTitle = i.groupTitle; license = i.license; source = i.source;
                sourceUrl = i.sourceUrl; attribution = i.attribution; teachingLabel = i.teachingLabel;
            }

            public void ApplyTo(ExhibitInfo i)
            {
                i.exhibitId = exhibitId; i.displayName = displayName; i.description = description;
                i.era = era; i.category = category; i.modelUrl = modelUrl;
                i.manifestVersion = manifestVersion; i.displayIndex = displayIndex; i.displayTotal = displayTotal;
                i.laneIndex = laneIndex; i.laneTitle = laneTitle; i.isExtended = isExtended;
                i.groupTitle = groupTitle; i.license = license; i.source = source;
                i.sourceUrl = sourceUrl; i.attribution = attribution; i.teachingLabel = teachingLabel;
            }
        }

        class SwapState
        {
            public ExhibitInfo target;
            public InfoSnapshot originalInfo;
            public GameObject originalModel;
            public GameObject originalHitbox;
            public GameObject originalPlaceholder;
            public GameObject swappedModel;
            public GameObject swappedHitbox;
            public bool hasOrigPlaque;
            public string origPlaqueName, origPlaqueMeta;
            public float origNameSize, origMetaSize;
            public CatalogItem current;
        }

        readonly List<CatalogItem> _catalog = new List<CatalogItem>();
        readonly List<CatalogItem> _filtered = new List<CatalogItem>();
        readonly List<PresetEntry> _presets = new List<PresetEntry>();
        readonly List<ExhibitInfo> _targets = new List<ExhibitInfo>();
        readonly Dictionary<ExhibitInfo, SwapState> _overrides = new Dictionary<ExhibitInfo, SwapState>();
        readonly List<string> _batchPickIds = new List<string>();
        // R102：记录展台被换展覆盖前的原始 exhibitId（ApplyCatalogInfo 会把 info.exhibitId 改成新模型 id），
        // 否则换过一次后展台就不再属于当前厅的 exhibit_ids，自选批量会把该展台漏掉。
        readonly Dictionary<ExhibitInfo, string> _originIds = new Dictionary<ExhibitInfo, string>();
        public const int MaxBatchPick = 12;

        bool _presetsLoading, _presetsLoaded, _presetBusy;
        string _presetError = string.Empty;
        string _currentPreset = "all";
        string _currentPresetTitle = string.Empty;

        bool _catalogLoading, _catalogLoaded;
        int _mainCatalogCount;
        string _catalogError = string.Empty;
        float _nextTargetRefresh;
        bool _busy;
        bool _batchBusy;
        string _batchProgress = string.Empty;
        ExhibitInfo _target;
        ExhibitInfo _pendingTarget;
        string _search = string.Empty;
        string _status = "请选择目标展台与要换上的模型。";
        Vector2 _scroll;

        FirstPersonController _controller;
        PlayerInputRouter _router;
        ExhibitInfoPanel _infoPanel;
        ExhibitInteractor _interactor;

        GameObject _boothRoot;
        Transform _boothHolder;
        ExhibitInfo _boothInfo;
        TextMesh _boothPlaceholderTitle;
        TextMesh _boothPlaceholderSub;

        Font _font;
        Texture2D _white;
        GUIStyle _titleStyle, _subStyle, _smallStyle, _bodyStyle, _rowNameStyle, _rowMetaStyle, _btnStyle, _flatBtnStyle, _searchStyle, _badgeStyle, _footerStyle, _presetStyle, _presetCurStyle;
        bool _stylesReady;
        int _styleScaleKey = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsOpen = false;
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            if (SceneManager.GetActiveScene().name != "SampleScene") return;
            if (FindObjectOfType<ExhibitSwapController>() != null) return;
            GameObject go = new GameObject("_ExhibitSwapController");
            go.AddComponent<ExhibitSwapController>();
        }

        public static ExhibitSwapController EnsureExists()
        {
            if (Instance != null) return Instance;
            ExhibitSwapController found = FindObjectOfType<ExhibitSwapController>();
            if (found != null) return found;
            GameObject go = new GameObject("_ExhibitSwapController");
            return go.AddComponent<ExhibitSwapController>();
        }

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            ResolveRefs();
            EnsureBooth();
            EnsureCatalogLoaded();
            EnsurePresetsLoaded();
        }

        void EnsurePresetsLoaded()
        {
            if (!_presetsLoaded && !_presetsLoading) StartCoroutine(LoadPresetsRoutine());
        }

        IEnumerator LoadPresetsRoutine()
        {
            _presetsLoading = true;
            _presetError = string.Empty;
            int timeout = Mathf.Max(5, Mathf.RoundToInt(requestTimeoutSeconds));
            using (UnityWebRequest req = UnityWebRequest.Get(Url("/exhibitions/presets")))
            {
                req.timeout = timeout;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    try
                    {
                        PresetListResponse resp = JsonUtility.FromJson<PresetListResponse>(req.downloadHandler.text);
                        _presets.Clear();
                        if (resp != null && resp.presets != null) _presets.AddRange(resp.presets);
                        if (resp != null && resp.current != null)
                        {
                            _currentPreset = string.IsNullOrEmpty(resp.current.preset) ? "all" : resp.current.preset;
                            _currentPresetTitle = string.IsNullOrEmpty(resp.current.title) ? _currentPreset : resp.current.title;
                        }
                        _presetsLoaded = _presets.Count > 0;
                        if (!_presetsLoaded) _presetError = "换展预设为空";
                    }
                    catch (Exception ex)
                    {
                        _presetError = "换展预设解析失败：" + ex.Message;
                    }
                }
                else
                {
                    _presetError = "换展预设不可用（HTTP " + req.responseCode + "）";
                }
            }
            _presetsLoading = false;
        }

        void ApplyPreset(PresetEntry preset)
        {
            if (preset == null || string.IsNullOrEmpty(preset.id) || _busy || _presetBusy || _batchBusy) return;
            StartCoroutine(ApplyPresetRoutine(preset));
        }

        /// <summary>按预设 id 整批换展（F4 面板按钮 / 自动化）。成功发起返回 true。</summary>
        public bool ApplyPresetById(string presetId)
        {
            if (string.IsNullOrEmpty(presetId) || _busy || _presetBusy || _batchBusy) return false;
            for (int i = 0; i < _presets.Count; i++)
            {
                if (_presets[i] != null && string.Equals(_presets[i].id, presetId, StringComparison.Ordinal))
                {
                    ApplyPreset(_presets[i]);
                    return true;
                }
            }
            _status = "未找到换展预设：" + presetId;
            return false;
        }

        IEnumerator ApplyPresetRoutine(PresetEntry preset)
        {
            _presetBusy = true;
            _status = "正在整批换展：" + preset.title + "…";
            // 整批换展将重建世界展台：先恢复非入口展台的单件临时换展，入口自由换展台保留。
            RestoreNonBoothOverrides();
            ExhibitManager em = FindObjectOfType<ExhibitManager>();
            if (em == null)
            {
                _status = "未找到展台管理器，整批换展失败。";
                _presetBusy = false; yield break;
            }
            bool ok = false;
            Action<bool> onSwitched = r => ok = r;
            IEnumerator switchEnum = em.SwitchPreset(preset.id, onSwitched);
            yield return switchEnum;
            if (!ok)
            {
                _status = "整批换展失败：" + preset.title + "（请确认后端在线）。";
                _presetBusy = false; yield break;
            }
            float t0 = Time.realtimeSinceStartup;
            yield return null;
            while (em.IsRunning && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            yield return new WaitForSecondsRealtime(0.35f);
            ExtendedExhibitManager extMgr = FindObjectOfType<ExtendedExhibitManager>();
            if (extMgr != null)
            {
                extMgr.ReloadForPreset();
                float te = Time.realtimeSinceStartup;
                yield return null;
                while (extMgr.IsRunning && Time.realtimeSinceStartup - te < 20f) yield return null;
            }
            RefreshTargets(true);
            _currentPreset = preset.id;
            _currentPresetTitle = preset.title;
            _status = preset.extended_filter_active
                ? "整批换展完成：" + preset.title + "（特别展 " + preset.extended_count + " 件）"
                : "整批换展完成：" + preset.title + "（当前展出 " + preset.count + " 件）";
            yield return LoadPresetsRoutine();
            _presetBusy = false;
        }

        // ------------------------------------------------------------------ R89：自选多件批量换展（保留单件）
        public int BatchPickCount { get { return _batchPickIds.Count; } }
        public bool BatchBusy { get { return _batchBusy; } }
        public string BatchProgress { get { return _batchProgress ?? string.Empty; } }

        bool IsBatchPicked(CatalogItem it)
        {
            return it != null && !string.IsNullOrEmpty(it.id) && _batchPickIds.Contains(it.id);
        }

        bool ToggleBatchPick(CatalogItem it)
        {
            if (it == null || string.IsNullOrEmpty(it.id)) return false;
            if (_busy || _presetBusy || _batchBusy) { _status = "正在处理换展，请稍候再选。"; return false; }
            if (_batchPickIds.Contains(it.id))
            {
                _batchPickIds.Remove(it.id);
                _status = "已取消「" + it.name + "」，当前已选 " + _batchPickIds.Count + " 件。";
                return true;
            }
            if (_batchPickIds.Count >= MaxBatchPick)
            {
                _status = "一次最多选择 " + MaxBatchPick + " 件，请先清空或取消部分已选。";
                return false;
            }
            if (FindById(it.id) == null) { _status = "模型目录已变化，请重新选择。"; return false; }
            _batchPickIds.Add(it.id);
            _status = "已选 " + _batchPickIds.Count + " 件：" + it.name + "。继续勾选或点「批量换上」。";
            return true;
        }

        public void ClearBatchPicks()
        {
            _batchPickIds.Clear();
            _status = "已清空自选批量，可重新勾选要换上的展品。";
        }

        public string BatchPickSummary(int maxNames)
        {
            if (_batchPickIds.Count == 0) return string.Empty;
            int n = Mathf.Min(Mathf.Max(1, maxNames), _batchPickIds.Count);
            string s = string.Empty;
            for (int i = 0; i < n; i++)
            {
                CatalogItem c = FindById(_batchPickIds[i]);
                string nm = c != null ? c.name : _batchPickIds[i];
                if (i > 0) s += "、";
                s += nm;
            }
            if (_batchPickIds.Count > n) s += " 等";
            return s;
        }

        /// <summary>把已勾选模型按勾选顺序批量换到当前厅展台（从左到右 x/z 排序）。</summary>
        public bool StartBatchApply()
        {
            ResolveRefs();
            if (_busy || _presetBusy || _batchBusy) { _status = "正在处理上一项换展，请稍候。"; return false; }
            if (_batchPickIds.Count == 0) { _status = "请先勾选至少 1 件要换上的展品。"; return false; }
            RefreshTargets(true);
            List<ExhibitInfo> candidates = CollectBatchCandidates();
            if (candidates.Count == 0) { _status = "当前厅没有可换的展台。"; return false; }
            candidates.Sort(delegate(ExhibitInfo a, ExhibitInfo b)
            {
                int x = a.transform.position.x.CompareTo(b.transform.position.x);
                if (x != 0) return x;
                int z = a.transform.position.z.CompareTo(b.transform.position.z);
                if (z != 0) return z;
                return string.CompareOrdinal(a.exhibitId ?? string.Empty, b.exhibitId ?? string.Empty);
            });
            StartCoroutine(ApplyBatchRoutine(candidates));
            return true;
        }

        /// <summary>自选批量的目标展台集合：只取当前所在展厅的在场展台（排除入口自由换展台），按 x/z 排序。
        /// R102：优先用当前厅后端下发的 bounds 做空间归属判断，并用 _originIds 还原被换过的展台原 id，
        /// 不再依赖会被换展改写的 exhibitId，也不再跨厅兜底。</summary>
        List<ExhibitInfo> CollectBatchCandidates()
        {
            HallManager hm = FindObjectOfType<HallManager>();
            HallDto cur = hm != null ? hm.Current : null;
            HallBoundsDto bounds = cur != null ? cur.bounds : null;
            HashSet<string> hallIds = null;
            if (cur != null && cur.exhibit_ids != null && cur.exhibit_ids.Length > 0)
                hallIds = new HashSet<string>(cur.exhibit_ids);
            bool hasHallScope = bounds != null || hallIds != null;
            List<ExhibitInfo> candidates = new List<ExhibitInfo>();
            for (int i = 0; i < _targets.Count; i++)
            {
                ExhibitInfo t = _targets[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if (t == _boothInfo) continue;
                if (hasHallScope && !IsInCurrentHall(t, bounds, hallIds)) continue;
                candidates.Add(t);
            }
            candidates.Sort(delegate(ExhibitInfo a, ExhibitInfo b)
            {
                int x = a.transform.position.x.CompareTo(b.transform.position.x);
                if (x != 0) return x;
                int z = a.transform.position.z.CompareTo(b.transform.position.z);
                if (z != 0) return z;
                return string.CompareOrdinal(a.exhibitId ?? string.Empty, b.exhibitId ?? string.Empty);
            });
            return candidates;
        }

        bool IsInCurrentHall(ExhibitInfo t, HallBoundsDto bounds, HashSet<string> hallIds)
        {
            if (bounds != null)
            {
                Vector3 p = t.transform.position;
                if (bounds.Contains(p.x, p.z, 1.5f)) return true;
            }
            if (hallIds != null)
            {
                string orig;
                if (_originIds.TryGetValue(t, out orig) && !string.IsNullOrEmpty(orig) && hallIds.Contains(orig)) return true;
                if (!string.IsNullOrEmpty(t.exhibitId) && hallIds.Contains(t.exhibitId)) return true;
            }
            return false;
        }

        IEnumerator ApplyBatchRoutine(List<ExhibitInfo> targets)
        {
            _batchBusy = true;
            List<CatalogItem> picked = new List<CatalogItem>();
            for (int i = 0; i < _batchPickIds.Count; i++)
            {
                CatalogItem c = FindById(_batchPickIds[i]);
                if (c != null) picked.Add(c);
            }
            int n = Mathf.Min(picked.Count, targets.Count);
            if (n <= 0)
            {
                _batchBusy = false;
                _status = "所选模型已不在目录中，批量换展取消。";
                yield break;
            }
            int done = 0;
            string err = null;
            for (int i = 0; i < n; i++)
            {
                ExhibitInfo target = targets[i];
                CatalogItem item = picked[i];
                if (target == null || item == null || !target.gameObject.activeInHierarchy) continue;
                _batchProgress = (i + 1) + "/" + n;
                _status = "正在批量换展 " + (i + 1) + "/" + n + "：" + item.name + " → " + TargetLabel(target) + "…";
                StartCoroutine(SwapRoutine(target, item, false, false));
                yield return null;
                float t0 = Time.realtimeSinceStartup;
                while (_busy && Time.realtimeSinceStartup - t0 < 35f) yield return null;
                if (_busy) { err = "第 " + (i + 1) + " 件加载超时"; break; }
                done++;
                yield return new WaitForSecondsRealtime(0.05f);
            }
            _batchBusy = false;
            _batchProgress = string.Empty;
            RefreshTargets(true);
            if (err != null)
                _status = "批量换展中断：完成 " + done + "/" + n + " 件（" + err + "）。";
            else if (picked.Count > targets.Count)
                _status = "批量换展完成：已换上 " + done + " 件（已选 " + picked.Count + " 件，当前厅只有 " + targets.Count + " 个展台，多余未应用）。";
            else
                _status = "批量换展完成：已按勾选顺序换上 " + done + " 件（" + BatchPickSummary(4) + "）。";
        }

        void RestoreNonBoothOverrides()
        {
            if (_overrides.Count == 0) return;
            List<ExhibitInfo> keys = new List<ExhibitInfo>(_overrides.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                ExhibitInfo k = keys[i];
                if (k == null) { _overrides.Remove(k); continue; }
                if (k == _boothInfo) continue;
                RestoreTarget(k);
            }
        }

        void OnDestroy()
        {
            if (IsOpen) IsOpen = false;
            if (Instance == this) Instance = null;
            DestroySafe(_font);
            DestroySafe(_white);
        }

        void ResolveRefs()
        {
            if (_controller == null) _controller = FindObjectOfType<FirstPersonController>();
            if (_router == null) _router = FindObjectOfType<PlayerInputRouter>();
            if (_infoPanel == null) _infoPanel = FindObjectOfType<ExhibitInfoPanel>();
            if (_interactor == null) _interactor = FindObjectOfType<ExhibitInteractor>();
        }

        void EnsureCatalogLoaded()
        {
            if (!_catalogLoaded && !_catalogLoading) StartCoroutine(LoadCatalogRoutine());
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            ResolveRefs();
            if (Input.GetKeyDown(toggleKey)) Toggle();
            if (!IsOpen) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
            if (_controller != null && _router != null && _router.mode == InputMode.Desktop && Cursor.lockState == CursorLockMode.Locked)
                _controller.SetCursorLocked(false);
            if (OtherPanelOpened()) { Close(); return; }
            if (Time.unscaledTime >= _nextTargetRefresh)
            {
                _nextTargetRefresh = Time.unscaledTime + 0.7f;
                RefreshTargets(false);
            }
        }

        bool OtherPanelOpened()
        {
            if (ExhibitInfoPanel.AnyShown) return true;
            if (QuizPanel.IsOpen || StampServicePanel.IsOpen || AtmospherePanel.IsOpen || CompanionPanel.IsOpen ||
                ArchitecturePanel.IsOpen || SoundscapePanel.IsOpen || SettingsPanel.IsOpen) return true;
            if (RuntimeAiManager.Instance != null && RuntimeAiManager.Instance.IsPanelOpen) return true;
            if (VrSceneMenu.IsOpen) return true;
            return false;
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            ResolveRefs();
            EnsureCatalogLoaded();
            EnsurePresetsLoaded();
            if (QuizPanel.IsOpen && QuizPanel.Instance != null) QuizPanel.Instance.Close();
            if (StampServicePanel.IsOpen && StampServicePanel.Instance != null) StampServicePanel.Instance.Close();
            if (AtmospherePanel.IsOpen && AtmospherePanel.Instance != null) AtmospherePanel.Instance.Close();
            if (CompanionPanel.IsOpen && CompanionPanel.Instance != null) CompanionPanel.Instance.Close();
            if (ArchitecturePanel.IsOpen && ArchitecturePanel.Instance != null) ArchitecturePanel.Instance.Close();
            if (SoundscapePanel.IsOpen && SoundscapePanel.Instance != null) SoundscapePanel.Instance.Close();
            if (SettingsPanel.IsOpen && SettingsPanel.Instance != null) SettingsPanel.Instance.Close();
            if (RuntimeAiManager.Instance != null && RuntimeAiManager.Instance.IsPanelOpen) RuntimeAiManager.Instance.ClosePanel();
            _pendingTarget = null;
            if (_infoPanel != null && _infoPanel.IsShown)
            {
                _pendingTarget = _infoPanel.CurrentInfo;
                _infoPanel.Hide(false);
            }
            if (_pendingTarget == null && _interactor != null && _interactor.Current != null &&
                _interactor.Current.gameObject.activeInHierarchy)
                _pendingTarget = _interactor.Current;
            // 面板每次打开都按当前注视/最近展台重新解析，不沿用上次面板留下的旧目标（2026-12-29 走查缺陷）
            if (_pendingTarget == null) _pendingTarget = ResolveDefaultTarget();
            _target = null;
            IsOpen = true;
            _nextTargetRefresh = 0f;
            RefreshTargets(true);
            if (_target == null) _status = "当前没有可用展台。";
            else if (string.IsNullOrEmpty(_status) || _status == "请选择目标展台与要换上的模型。")
                _status = "目标：" + TargetLabel(_target) + "。从下方任选模型即可换上。";
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
        }

        // ------------------------------------------------------------------ R65：PICO 世界空间自由换展面板 API
        // XR 端不打开桌面 OnGUI（IsOpen 保持 false），由 VrUtilityPanel 调用这些方法展示预设/单件列表并执行换展。
        public bool VrBusy { get { return _busy || _presetBusy || _batchBusy; } }
        public bool VrCatalogReady { get { return _catalogLoaded; } }
        public bool VrPresetsReady { get { return _presetsLoaded; } }
        public int VrPresetCount { get { return _presets.Count; } }
        public int VrCatalogCount { get { return _catalog.Count; } }
        public int VrMainCatalogCount { get { return _mainCatalogCount; } }
        public int VrBatchPickCount { get { return _batchPickIds.Count; } }
        public string VrRawStatus { get { return _status ?? string.Empty; } }
        public int VrFindCatalogIndexById(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < _catalog.Count; i++)
                if (_catalog[i] != null && string.Equals(_catalog[i].id, id, StringComparison.Ordinal)) return i;
            return -1;
        }
        public int VrBatchTargetCount { get { RefreshTargets(true); return CollectBatchCandidates().Count; } }
        public string VrCurrentPresetTitle { get { return string.IsNullOrEmpty(_currentPresetTitle) ? _currentPreset : _currentPresetTitle; } }
        public int VrTargetCount { get { return _targets.Count; } }
        public string VrTargetLabel { get { return _target != null ? TargetLabel(_target) : "未找到可用展台"; } }
        public bool VrTargetHasOverride { get { return _target != null && HasOverride(_target); } }
        public string VrStatusText
        {
            get
            {
                if (_busy || _presetBusy || _batchBusy) return "正在处理换展，请稍候…";
                if (!_catalogLoaded && _catalogLoading) return "正在读取模型目录…";
                if (!_presetsLoaded && _presetsLoading) return "正在读取换展预设…";
                if (!_catalogLoaded && !string.IsNullOrEmpty(_catalogError)) return "模型目录不可用：" + _catalogError;
                if (!_presetsLoaded && !string.IsNullOrEmpty(_presetError)) return "换展预设不可用：" + _presetError;
                return string.IsNullOrEmpty(_status) ? "请选择预设或模型。" : _status;
            }
        }

        /// <summary>XR 快捷面板进入「自由换展」时调用：加载目录/预设并刷新可换展台（不置 IsOpen，不触发桌面面板）。</summary>
        public void PrepareForVrPanel()
        {
            ResolveRefs();
            EnsureCatalogLoaded();
            EnsurePresetsLoaded();
            RefreshTargets(true);
            if (_target == null && _targets.Count > 0) _target = _targets[0];
            if (_target == null) _status = "当前没有可用展台。";
        }

        public string GetPresetIdAt(int index)
        {
            if (index < 0 || index >= _presets.Count || _presets[index] == null) return string.Empty;
            return _presets[index].id ?? string.Empty;
        }

        public string GetPresetTitleAt(int index)
        {
            if (index < 0 || index >= _presets.Count || _presets[index] == null) return string.Empty;
            PresetEntry p = _presets[index];
            return string.IsNullOrEmpty(p.title) ? p.id : p.title;
        }

        public string GetPresetMetaAt(int index)
        {
            if (index < 0 || index >= _presets.Count || _presets[index] == null) return string.Empty;
            PresetEntry p = _presets[index];
            string meta = p.extended_filter_active ? ("特别展 " + p.extended_count + " 件") : ("当前展出 " + p.count + " 件");
            if (p.keep_main) meta += " · 保留主展";
            return meta;
        }

        public bool IsPresetCurrentAt(int index)
        {
            return index >= 0 && index < _presets.Count && _presets[index] != null &&
                   string.Equals(_presets[index].id, _currentPreset, StringComparison.Ordinal);
        }

        public string GetCatalogIdAt(int index)
        {
            return index >= 0 && index < _catalog.Count && _catalog[index] != null ? (_catalog[index].id ?? string.Empty) : string.Empty;
        }

        public string GetCatalogNameAt(int index)
        {
            if (index < 0 || index >= _catalog.Count || _catalog[index] == null) return string.Empty;
            CatalogItem c = _catalog[index];
            return string.IsNullOrEmpty(c.name) ? c.id : c.name;
        }

        public string GetCatalogMetaAt(int index, bool compact = true)
        {
            if (index < 0 || index >= _catalog.Count || _catalog[index] == null) return string.Empty;
            CatalogItem c = _catalog[index];
            string meta = c.isExtended ? "特别展" : "主展厅";
            if (!string.IsNullOrEmpty(c.era)) meta += " · " + c.era;
            if (!string.IsNullOrEmpty(c.category))
            {
                if (compact && meta.Length > 18) meta = c.isExtended ? "特别展" : "主展厅";
                meta += " · " + c.category;
            }
            return meta;
        }

        public bool IsCatalogCurrentAt(int index)
        {
            return _target != null && index >= 0 && index < _catalog.Count && _catalog[index] != null &&
                   string.Equals(_target.exhibitId, _catalog[index].id, StringComparison.Ordinal);
        }

        public bool VrIsCatalogPickedAt(int index)
        {
            return index >= 0 && index < _catalog.Count && IsBatchPicked(_catalog[index]);
        }

        public bool VrToggleCatalogPickAt(int index)
        {
            if (index < 0 || index >= _catalog.Count || _catalog[index] == null) { _status = "模型目录尚未就绪。"; return false; }
            return ToggleBatchPick(_catalog[index]);
        }

        public void VrClearBatchPicks()
        {
            ClearBatchPicks();
        }

        public bool VrApplyBatchSelection()
        {
            return StartBatchApply();
        }

        public bool VrCycleTarget(int dir)
        {
            SelectTargetDelta(dir);
            return _target != null;
        }

        public bool VrRestoreTarget()
        {
            if (_target == null) { _status = "当前没有选中的展台。"; return false; }
            if (!HasOverride(_target)) { _status = "「" + TargetLabel(_target) + "」当前就是原展品。"; return false; }
            return RestoreTarget(_target);
        }

        public bool VrApplyCatalogAt(int index)
        {
            if (index < 0 || index >= _catalog.Count || _catalog[index] == null) { _status = "模型目录尚未就绪。"; return false; }
            if (_busy || _presetBusy || _batchBusy) { _status = "正在加载上一件换展模型，请稍候。"; return false; }
            if (_target == null) { _status = "请先选择目标展台。"; return false; }
            return StartSwap(_target, _catalog[index], false);
        }

        // ------------------------------------------------------------------ 目录
        string Url(string path)
        {
            if (string.IsNullOrEmpty(path)) return baseUrl;
            if (path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || path.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return path;
            return (baseUrl ?? string.Empty).TrimEnd('/') + "/" + path.TrimStart('/');
        }

        IEnumerator LoadCatalogRoutine()
        {
            _catalogLoading = true;
            _catalogError = string.Empty;
            string mainText = null, mainErr = null, extText = null, extErr = null;
            int timeout = Mathf.Max(5, Mathf.RoundToInt(requestTimeoutSeconds));

            using (UnityWebRequest req = UnityWebRequest.Get(Url(mainPath)))
            {
                req.timeout = timeout;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200) mainText = req.downloadHandler.text;
                else mainErr = "主展目录 " + req.responseCode + " " + req.error;
            }
            using (UnityWebRequest req = UnityWebRequest.Get(Url(extendedPath)))
            {
                req.timeout = timeout;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200) extText = req.downloadHandler.text;
                else extErr = "特别展目录 " + req.responseCode + " " + req.error;
            }

            List<CatalogItem> list = new List<CatalogItem>();
            _mainCatalogCount = 0;
            if (!string.IsNullOrEmpty(mainText))
            {
                try
                {
                    ExhibitListResponse resp = JsonUtility.FromJson<ExhibitListResponse>(mainText);
                    if (resp != null && resp.exhibits != null)
                    {
                        for (int i = 0; i < resp.exhibits.Count; i++)
                        {
                            ExhibitDto d = resp.exhibits[i];
                            if (d == null || string.IsNullOrEmpty(d.id)) continue;
                            list.Add(new CatalogItem
                            {
                                id = d.id, name = string.IsNullOrEmpty(d.name) ? d.id : d.name,
                                description = d.description, era = d.era, category = d.category,
                                modelUrl = d.model_url, group = "主展厅", isExtended = false
                            });
                            _mainCatalogCount++;
                        }
                    }
                }
                catch (Exception ex) { mainErr = "主展目录解析失败：" + ex.Message; }
            }
            if (!string.IsNullOrEmpty(extText))
            {
                try
                {
                    ExtendedIndexDto resp = JsonUtility.FromJson<ExtendedIndexDto>(extText);
                    if (resp != null && resp.groups != null)
                    {
                        for (int gi = 0; gi < resp.groups.Count; gi++)
                        {
                            ExtendedGroupDto g = resp.groups[gi];
                            if (g == null || g.items == null) continue;
                            for (int i = 0; i < g.items.Count; i++)
                            {
                                ExtendedItemDto d = g.items[i];
                                if (d == null || string.IsNullOrEmpty(d.id)) continue;
                                string url = !string.IsNullOrEmpty(d.model_url) ? d.model_url : d.glb;
                                string desc = !string.IsNullOrEmpty(d.notes) ? d.notes
                                    : (!string.IsNullOrEmpty(d.suggested_use) ? d.suggested_use : "特别展教学扩展资产，仅原样展示。");
                                list.Add(new CatalogItem
                                {
                                    id = d.id, name = string.IsNullOrEmpty(d.name) ? d.id : d.name,
                                    description = desc, era = d.period, category = d.category,
                                    modelUrl = url, group = string.IsNullOrEmpty(g.title) ? "特别展" : g.title,
                                    isExtended = true, license = d.license, source = d.source,
                                    sourceUrl = d.source_url, attribution = d.attribution, teachingLabel = d.teaching_label
                                });
                            }
                        }
                    }
                }
                catch (Exception ex) { extErr = "特别展目录解析失败：" + ex.Message; }
            }

            _catalog.Clear();
            _catalog.AddRange(list);
            _catalogLoaded = _catalog.Count > 0;
            _catalogError = _catalogLoaded ? string.Empty : (mainErr ?? "") + (extErr != null ? "；" + extErr : "");
            if (_catalogError == string.Empty && !_catalogLoaded) _catalogError = "模型目录为空";
            _catalogLoading = false;
            RebuildFilter();
            Nb9Log.V("[Swap] 任意模型目录加载：" + _catalog.Count + " 件（主展 " + _mainCatalogCount + " + 扩展/特别展 " + Mathf.Max(0, _catalog.Count - _mainCatalogCount) + "）" +
                      (_catalogError == string.Empty ? "" : "；" + _catalogError));

            if (_catalogLoaded && _boothInfo != null && !HasOverride(_boothInfo))
            {
                CatalogItem first = FindById(initialExhibitId);
                if (first == null) first = _catalog[0];
                if (first != null) StartCoroutine(SwapRoutine(_boothInfo, first, true, false));
            }
        }

        CatalogItem FindById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < _catalog.Count; i++)
                if (_catalog[i].id == id) return _catalog[i];
            return null;
        }

        void RebuildFilter()
        {
            _filtered.Clear();
            string q = (_search ?? string.Empty).Trim().ToLowerInvariant();
            for (int i = 0; i < _catalog.Count; i++)
            {
                CatalogItem it = _catalog[i];
                if (q.Length == 0) { _filtered.Add(it); continue; }
                string hay = ((it.id ?? "") + " " + (it.name ?? "") + " " + (it.category ?? "") + " " + (it.era ?? "") + " " + (it.group ?? "")).ToLowerInvariant();
                if (hay.Contains(q)) _filtered.Add(it);
            }
        }

        // ------------------------------------------------------------------ 自由换展台
        void EnsureBooth()
        {
            if (_boothRoot != null) return;
            _boothRoot = new GameObject("_SwapBoothRoot");
            float topY = boothGround.y + boothHeight;
            GameObject holder = new GameObject("SwapBooth");
            holder.transform.SetParent(_boothRoot.transform, false);
            holder.transform.position = new Vector3(boothGround.x, topY, boothGround.z);
            holder.transform.rotation = Quaternion.identity;
            _boothHolder = holder.transform;

            ExhibitPedestalBuilder.Build(holder.transform, boothGround, boothRadius, boothHeight, true, PedestalStyle.SquareStepped);
            CreateBoothSign(_boothRoot.transform, topY);
            CreateBoothPlaque(holder.transform, topY);
            CreateBoothPlaceholder(holder.transform, topY);
            CreateBoothSpotlight(_boothRoot.transform, topY);

            ExhibitInfo info = holder.AddComponent<ExhibitInfo>();
            info.exhibitId = "swap_booth";
            info.displayName = "自由换展台";
            info.description = "互动换展台：可从主展厅与特别展共 101 件模型中任选一件，按 F4 打开面板，或对 AI 助手说「把当前展品换成银塔」。";
            info.era = "任选";
            info.category = "互动换展";
            info.modelUrl = string.Empty;
            info.manifestVersion = 0;
            info.displayIndex = 0;
            info.displayTotal = 100;
            info.laneIndex = -1;
            info.laneTitle = "自由换展";
            info.isExtended = false;
            _boothInfo = info;
        }

        void CreateBoothSign(Transform parent, float topY)
        {
            GameObject node = new GameObject("SwapSign");
            node.transform.SetParent(parent, false);
            node.transform.position = new Vector3(boothGround.x, topY + 2.08f, boothGround.z - 0.10f);
            Transform t = node.transform;
            const float w = 1.45f, h = 0.38f;
            ExhibitStyle.CreatePlate(t, "Plate", w, h, 0.04f, ExhibitStyle.SignBackMat);
            ExhibitStyle.CreatePlate(t, "Accent", 0.05f, h, 0.02f, ExhibitStyle.SignTrimMat).localPosition = new Vector3(-w * 0.5f + 0.065f, 0f, -0.03f);
            TextMesh title = ExhibitStyle.CreateText("Title", "自由换展台 · 任意模型", ExhibitStyle.TextAmberColor, TextAnchor.MiddleCenter, TextAlignment.Center);
            ExhibitStyle.Fit(title, w - 0.24f, 0.16f);
            ExhibitStyle.Attach(title, t, new Vector3(0.02f, 0.055f, -0.03f));
            TextMesh sub = ExhibitStyle.CreateText("Sub", "按 F4 选择 · 或对 AI 说「换模型 银塔」", ExhibitStyle.TextDimColor, TextAnchor.MiddleCenter, TextAlignment.Center);
            ExhibitStyle.Fit(sub, w - 0.24f, 0.09f);
            ExhibitStyle.Attach(sub, t, new Vector3(0.02f, -0.095f, -0.03f));
        }

        void CreateBoothPlaque(Transform holder, float topY)
        {
            const float plateW = 0.82f, plateH = 0.25f;
            const float thickness = 0.024f, tiltDeg = 42f;
            float tilt = tiltDeg * Mathf.Deg2Rad;
            GameObject plaque = new GameObject("Plaque");
            plaque.transform.SetParent(holder, false);
            Transform pt = plaque.transform;
            float zFront = boothGround.z - boothRadius - 0.012f;
            Vector3 c;
            c.x = boothGround.x;
            c.y = topY + 0.035f - (plateH * 0.5f) * Mathf.Cos(tilt) - (thickness * 0.5f) * Mathf.Sin(tilt);
            c.z = zFront - (plateH * 0.5f) * Mathf.Sin(tilt) + (thickness * 0.5f) * Mathf.Cos(tilt);
            pt.position = c;
            pt.rotation = Quaternion.Euler(tiltDeg, 0f, 0f);
            ExhibitStyle.CreatePlate(pt, "Trim", plateW + 0.028f, plateH + 0.028f, 0.014f, ExhibitStyle.PlaqueTrimMat).localPosition = new Vector3(0f, 0f, 0.012f);
            ExhibitStyle.CreatePlate(pt, "Face", plateW, plateH, thickness, ExhibitStyle.PlaqueBackMat).localPosition = new Vector3(0f, 0f, 0.002f);
            float faceZ = -(thickness * 0.5f) - 0.006f;
            TextMesh name = ExhibitStyle.CreateText("PlaqueName", "自由换展台", ExhibitStyle.TextMainColor, TextAnchor.MiddleCenter, TextAlignment.Center);
            ExhibitStyle.Fit(name, plateW - 0.10f, 0.118f);
            ExhibitStyle.Attach(name, pt, new Vector3(0f, 0.043f, faceZ));
            TextMesh meta = ExhibitStyle.CreateText("PlaqueMeta", "互动换展 · 100 件可选", ExhibitStyle.TextAmberColor, TextAnchor.MiddleCenter, TextAlignment.Center);
            ExhibitStyle.Fit(meta, plateW - 0.10f, 0.062f);
            ExhibitStyle.Attach(meta, pt, new Vector3(0f, -0.060f, faceZ));
        }

        void CreateBoothPlaceholder(Transform holder, float topY)
        {
            GameObject ph = new GameObject("Placeholder");
            ph.transform.SetParent(holder, false);
            ph.transform.position = new Vector3(boothGround.x, topY + 0.56f, boothGround.z);
            ph.transform.rotation = Quaternion.identity;
            Transform t = ph.transform;
            const float bw = 0.86f, bh = 0.54f;
            ExhibitStyle.CreatePlate(t, "Board", bw, bh, 0.03f, ExhibitStyle.SignBackMat);
            ExhibitStyle.CreatePlate(t, "Accent", 0.05f, bh, 0.02f, ExhibitStyle.SignTrimMat).localPosition = new Vector3(-bw * 0.5f + 0.055f, 0f, -0.022f);
            _boothPlaceholderTitle = ExhibitStyle.CreateText("Title", "自由换展台", ExhibitStyle.TextAmberColor, TextAnchor.MiddleCenter, TextAlignment.Center);
            ExhibitStyle.Fit(_boothPlaceholderTitle, bw - 0.22f, 0.13f);
            ExhibitStyle.Attach(_boothPlaceholderTitle, t, new Vector3(0.02f, 0.13f, -0.028f));
            _boothPlaceholderSub = ExhibitStyle.CreateText("Sub", "按 F4 选择任意模型\n或对 AI 说：换模型 银塔", ExhibitStyle.TextMainColor, TextAnchor.MiddleCenter, TextAlignment.Center);
            ExhibitStyle.Fit(_boothPlaceholderSub, bw - 0.22f, 0.20f);
            ExhibitStyle.Attach(_boothPlaceholderSub, t, new Vector3(0.02f, -0.07f, -0.028f));
        }

        void CreateBoothSpotlight(Transform parent, float topY)
        {
            GameObject go = new GameObject("SwapSpot");
            go.transform.SetParent(parent, false);
            Vector3 pos = new Vector3(boothGround.x - 0.45f, topY + 2.65f, boothGround.z - 1.05f);
            Vector3 target = new Vector3(boothGround.x, topY + 0.45f, boothGround.z);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation((target - pos).normalized, Vector3.up);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 52f;
            l.range = 7f;
            l.intensity = 2.1f;
            l.color = new Color(1f, 0.89f, 0.78f, 1f);
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            l.enabled = true;
        }

        // ------------------------------------------------------------------ 模型加载与替换
        static GameObject FindChild(Transform parent, string name)
        {
            if (parent == null) return null;
            Transform t = parent.Find(name);
            return t != null ? t.gameObject : null;
        }

        static Bounds ComputeBounds(GameObject root)
        {
            Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
            if (rs == null || rs.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        bool HasOverride(ExhibitInfo info)
        {
            return info != null && _overrides.ContainsKey(info);
        }

        bool StartSwap(ExhibitInfo target, CatalogItem item, bool notifyAi)
        {
            if (target == null || item == null) return false;
            if (_busy || _presetBusy || _batchBusy)
            {
                _status = "正在加载「" + (_busyTargetLabel ?? "模型") + "」，请稍候…";
                return false;
            }
            StartCoroutine(SwapRoutine(target, item, false, notifyAi));
            return true;
        }

        string _busyTargetLabel;

        IEnumerator SwapRoutine(ExhibitInfo target, CatalogItem item, bool silent, bool notifyAi)
        {
            if (target == null || item == null) yield break;
            _busy = true;
            _busyTargetLabel = item.name;
            if (!silent) _status = "正在加载「" + item.name + "」…";
            ResolveRefs();

            bool reopenInfo = false;
            if (_infoPanel != null && _infoPanel.IsShown)
            {
                if (_infoPanel.CurrentInfo == target) reopenInfo = true;
                _infoPanel.Hide(false);
            }

            string url = Url(item.modelUrl);
            byte[] bytes = null;
            string err = null;
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = Mathf.Max(5, Mathf.RoundToInt(requestTimeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    bytes = req.downloadHandler.data;
                    if (bytes == null || bytes.Length == 0) err = "模型文件为空";
                }
                else err = "下载失败 HTTP " + req.responseCode + (string.IsNullOrEmpty(req.error) ? "" : " " + req.error);
            }

            if (target == null) { _busy = false; _busyTargetLabel = null; yield break; }
            if (bytes == null || err != null)
            {
                FailSwap("换展失败：" + (err ?? "模型文件不可用") + "，原展品保持不变。", notifyAi);
                yield break;
            }

            GltfImport gltf = new GltfImport();
            GameObject temp = null;
            Task<bool> loadTask = null;
            try { loadTask = gltf.Load(bytes); }
            catch (Exception ex) { err = "glTF 异常：" + ex.Message; }

            if (loadTask != null)
            {
                while (!loadTask.IsCompleted) yield return null;
                if (loadTask.IsFaulted || loadTask.IsCanceled || !loadTask.Result)
                    err = "glTF 解析失败" + (loadTask.Exception != null ? "：" + loadTask.Exception.Message : "");
            }
            if (err == null && target != null)
            {
                temp = new GameObject("Model_SwapTemp");
                temp.transform.SetParent(target.transform, false);
                Task<bool> instTask = null;
                try { instTask = gltf.InstantiateMainSceneAsync(temp.transform); }
                catch (Exception ex) { err = "glTF 实例化异常：" + ex.Message; }
                if (instTask != null)
                {
                    while (!instTask.IsCompleted) yield return null;
                    if (instTask.IsFaulted || instTask.IsCanceled || !instTask.Result) err = "glTF 实例化失败";
                }
            }

            if (target == null)
            {
                if (temp != null) Destroy(temp);
                try { gltf.Dispose(); } catch (Exception) { }
                _busy = false; _busyTargetLabel = null; yield break;
            }

            if (err != null || temp == null)
            {
                if (temp != null) Destroy(temp);
                try { gltf.Dispose(); } catch (Exception) { }
                FailSwap("换展失败：" + (err ?? "模型不可用") + "，原展品保持不变。", notifyAi);
                yield break;
            }

            // 合并静态子网格，避免换上的展品继续带来数百个 draw call / 阴影投射体。
            ExhibitMeshCombiner.CombineByMaterial(temp, item.id);
            ExhibitDisplayPolish.Apply(temp, item.id);
            yield return ExhibitTextureBudget.ApplyRoutine(temp, item.id);
            // 归一化：先把非原点模型收进居中的内容节点，修正 Z 轴长条扫描件的躺倒朝向，
            // 再把根节点轴心放到展台顶面中心——Turntable 只绕自身 Y 轴原地自转，不再绕外部轴心公转。
            Transform baselineModel = target.transform.Find("Model_Original");
            if (baselineModel == null) baselineModel = target.transform.Find("Model");
            float baseLocalY = baselineModel != null ? baselineModel.localPosition.y : 0f;
            Vector3 pivot = target.transform.TransformPoint(new Vector3(0f, baseLocalY, 0f));
            Bounds b = ExhibitModelNormalizer.NormalizeForPedestal(
                temp, targetExtent, pivot, 0f, 8f, target.transform.eulerAngles.y);

            SwapState st;
            if (!_overrides.TryGetValue(target, out st))
            {
                st = new SwapState();
                st.target = target;
                st.originalInfo = new InfoSnapshot(target);
                st.originalModel = FindChild(target.transform, "Model");
                st.originalHitbox = FindChild(target.transform, "Hitbox");
                st.originalPlaceholder = FindChild(target.transform, "Placeholder");
                SavePlaque(st, target.transform);
                _overrides[target] = st;
            }
            if (!_originIds.ContainsKey(target))
                _originIds[target] = st.originalInfo != null && !string.IsNullOrEmpty(st.originalInfo.exhibitId) ? st.originalInfo.exhibitId : target.exhibitId;

            if (st.swappedModel != null)
            {
                // 新模型在提交前已成功加载，销毁上一次换上的模型；原模型仍在 Model_Original 中保留
                Transform oldT = st.swappedModel.transform;
                if (oldT != null && oldT.parent == target.transform) oldT.SetParent(null, true);
                Destroy(st.swappedModel);
            }
            if (st.swappedHitbox != null) Destroy(st.swappedHitbox);

            if (st.originalModel != null)
            {
                st.originalModel.name = "Model_Original";
                st.originalModel.SetActive(false);
            }
            if (st.originalHitbox != null)
            {
                st.originalHitbox.name = "Hitbox_Original";
                st.originalHitbox.SetActive(false);
            }
            if (st.originalPlaceholder != null)
            {
                st.originalPlaceholder.name = "Placeholder_Original";
                st.originalPlaceholder.SetActive(false);
            }

            temp.name = "Model";
            temp.transform.SetParent(target.transform, true);
            st.swappedModel = temp;
            st.current = item;

            GameObject hit = new GameObject("SwapHitbox");
            hit.transform.SetParent(target.transform, false);
            hit.transform.position = b.center;
            hit.transform.rotation = Quaternion.identity;
            BoxCollider bc = hit.AddComponent<BoxCollider>();
            // 极小/扁平展品（碗、杯、小件）按真实包围盒几乎无法瞄准，给注视体积一个最小尺寸
            Vector3 hitSize = b.size;
            bc.size = new Vector3(Mathf.Max(hitSize.x, 0.55f), Mathf.Max(hitSize.y, 0.55f), Mathf.Max(hitSize.z, 0.55f))
                       + new Vector3(0.04f, 0.04f, 0.04f);
            st.swappedHitbox = hit;

            ApplyCatalogInfo(target, item);
            ApplyPlaque(st, target.transform, item);

            Turntable tt = temp.GetComponent<Turntable>();
            if (tt == null) tt = temp.AddComponent<Turntable>();
            tt.rpm = turntableRpm;
            try { ExhibitMaterialTuning.ApplyCeladonTuning(temp, item.id, item.name, item.category); } catch (Exception) { }
            ExhibitTransitionController.PlayOnModel(temp, item.id, 0.45f, 0.035f, 0.97f);

            string oldName = st.originalInfo != null && !string.IsNullOrEmpty(st.originalInfo.displayName) ? st.originalInfo.displayName : "原展品";
            string done = "已把「" + oldName + "」换成「" + item.name + "」" + (item.isExtended ? "（特别展教学示意）" : "") + "。";
            _status = done;
            _busy = false;
            _busyTargetLabel = null;
            Nb9Log.V("[Swap] " + done + " tris_target_extent=" + targetExtent.ToString("F2"));

            if (notifyAi && RuntimeAiManager.Instance != null) RuntimeAiManager.Instance.AddUiMessage("assistant", done);
            if (reopenInfo && _infoPanel != null && target != null && !IsOpen)
            {
                yield return null;
                if (_infoPanel != null && target != null) _infoPanel.Show(target);
            }
        }

        void FailSwap(string msg, bool notifyAi)
        {
            _status = msg;
            _busy = false;
            _busyTargetLabel = null;
            Debug.LogWarning("[Swap] " + msg);
            if (notifyAi && RuntimeAiManager.Instance != null) RuntimeAiManager.Instance.AddUiMessage("system", msg);
        }

        void ApplyCatalogInfo(ExhibitInfo info, CatalogItem item)
        {
            info.exhibitId = item.id;
            info.displayName = string.IsNullOrEmpty(item.name) ? item.id : item.name;
            info.description = item.description ?? string.Empty;
            info.era = item.era ?? string.Empty;
            info.category = item.category ?? string.Empty;
            info.modelUrl = item.modelUrl ?? string.Empty;
            info.isExtended = item.isExtended;
            info.groupTitle = item.isExtended ? item.group : null;
            info.license = item.isExtended ? item.license : null;
            info.source = item.isExtended ? item.source : null;
            info.sourceUrl = item.isExtended ? item.sourceUrl : null;
            info.attribution = item.isExtended ? item.attribution : null;
            info.teachingLabel = item.isExtended ? item.teachingLabel : null;
            info.laneIndex = -1;
            info.laneTitle = item.isExtended ? item.group : "自由换展";
        }

        void SavePlaque(SwapState st, Transform holder)
        {
            TextMesh ntm = FindTextMesh(holder, "Plaque/PlaqueName");
            TextMesh mtm = FindTextMesh(holder, "Plaque/PlaqueMeta");
            if (ntm == null && mtm == null) return;
            st.hasOrigPlaque = true;
            if (ntm != null) { st.origPlaqueName = ntm.text; st.origNameSize = ntm.characterSize; }
            if (mtm != null) { st.origPlaqueMeta = mtm.text; st.origMetaSize = mtm.characterSize; }
        }

        TextMesh FindTextMesh(Transform holder, string path)
        {
            if (holder == null) return null;
            Transform t = holder.Find(path);
            // 阶段体验修正：主展台/铭牌作为固定外壳挂在 _Exhibits/_ExhibitShells/ExhibitShell_<id> 下常驻，
            // 展品 holder 内不再有 Plaque；这里回退到对应外壳查找，保持自由换展/恢复铭牌文字功能不变。
            if (t == null && holder.parent != null && holder.name.StartsWith("Exhibit_", System.StringComparison.Ordinal))
            {
                string id = holder.name.Substring("Exhibit_".Length);
                Transform shell = holder.parent.Find("_ExhibitShells/ExhibitShell_" + id);
                if (shell == null) shell = ExhibitManager.FindFixedShell(id);
                if (shell != null) t = shell.Find(path);
            }
            return t != null ? t.GetComponent<TextMesh>() : null;
        }

        void ApplyPlaque(SwapState st, Transform holder, CatalogItem item)
        {
            if (!st.hasOrigPlaque) return;
            TextMesh ntm = FindTextMesh(holder, "Plaque/PlaqueName");
            TextMesh mtm = FindTextMesh(holder, "Plaque/PlaqueMeta");
            if (ntm != null)
            {
                string nm = string.IsNullOrEmpty(item.name) ? item.id : item.name;
                ntm.text = nm;
                if (st.origNameSize > 0.0001f)
                {
                    float ratio = (float)Mathf.Max(2, string.IsNullOrEmpty(st.origPlaqueName) ? 2 : st.origPlaqueName.Length) / Mathf.Max(2, nm.Length);
                    ntm.characterSize = st.origNameSize * Mathf.Clamp(ratio, 0.40f, 1f);
                }
            }
            if (mtm != null)
            {
                string meta = BuildMeta(item);
                mtm.text = meta;
                if (st.origMetaSize > 0.0001f)
                {
                    float ratio = (float)Mathf.Max(2, string.IsNullOrEmpty(st.origPlaqueMeta) ? 2 : st.origPlaqueMeta.Length) / Mathf.Max(2, meta.Length);
                    mtm.characterSize = st.origMetaSize * Mathf.Clamp(ratio, 0.45f, 1f);
                }
            }
        }

        void RestorePlaque(SwapState st, Transform holder)
        {
            if (!st.hasOrigPlaque) return;
            TextMesh ntm = FindTextMesh(holder, "Plaque/PlaqueName");
            TextMesh mtm = FindTextMesh(holder, "Plaque/PlaqueMeta");
            if (ntm != null) { ntm.text = st.origPlaqueName; ntm.characterSize = st.origNameSize; }
            if (mtm != null) { mtm.text = st.origPlaqueMeta; mtm.characterSize = st.origMetaSize; }
        }

        static string BuildMeta(CatalogItem item)
        {
            string meta = item.era ?? string.Empty;
            if (!string.IsNullOrEmpty(item.category)) meta = meta.Length > 0 ? meta + " · " + item.category : item.category;
            if (item.isExtended && meta.Length == 0) meta = "特别展教学示意";
            return meta;
        }

        bool RestoreTarget(ExhibitInfo target)
        {
            SwapState st;
            if (target == null || !_overrides.TryGetValue(target, out st)) return false;
            if (st.swappedModel != null) Destroy(st.swappedModel);
            if (st.swappedHitbox != null) Destroy(st.swappedHitbox);
            if (st.originalModel != null)
            {
                st.originalModel.name = "Model";
                st.originalModel.SetActive(true);
            }
            if (st.originalHitbox != null)
            {
                st.originalHitbox.name = "Hitbox";
                st.originalHitbox.SetActive(true);
            }
            if (st.originalPlaceholder != null)
            {
                st.originalPlaceholder.name = "Placeholder";
                st.originalPlaceholder.SetActive(true);
            }
            st.originalInfo.ApplyTo(target);
            RestorePlaque(st, target.transform);
            _overrides.Remove(target);
            _originIds.Remove(target);
            _status = "已恢复「" + target.displayName + "」的原展品。";
            return true;
        }

        // ------------------------------------------------------------------ 目标展台
        Vector3 PlayerPosition()
        {
            Camera cam = Camera.main;
            if (cam != null) return cam.transform.position;
            if (_controller != null) return _controller.transform.position;
            return Vector3.zero;
        }

        void RefreshTargets(bool force)
        {
            if (!force && !IsOpen) return;
            if (_overrides.Count > 0)
            {
                List<ExhibitInfo> dead = null;
                foreach (ExhibitInfo k in _overrides.Keys)
                {
                    if (k == null) { if (dead == null) dead = new List<ExhibitInfo>(); dead.Add(k); }
                }
                if (dead != null) for (int i = 0; i < dead.Count; i++) _overrides.Remove(dead[i]);
            }
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            List<ExhibitInfo> list = new List<ExhibitInfo>();
            for (int i = 0; i < all.Length; i++)
            {
                ExhibitInfo info = all[i];
                if (info == null || !info.gameObject.activeInHierarchy) continue;
                list.Add(info);
            }
            if (_boothInfo != null && !list.Contains(_boothInfo)) list.Add(_boothInfo);
            Vector3 p = PlayerPosition();
            list.Sort((a, b) => Vector3.SqrMagnitude(a.transform.position - p).CompareTo(Vector3.SqrMagnitude(b.transform.position - p)));
            _targets.Clear();
            _targets.AddRange(list);
            ExhibitInfo wanted = _pendingTarget;
            _pendingTarget = null;
            if (wanted != null && _targets.Contains(wanted)) _target = wanted;
            if (_target == null || !_targets.Contains(_target))
            {
                if (_boothInfo != null && _targets.Count > 1 && Vector3.Distance(PlayerPosition(), _boothInfo.transform.position) < 4f) _target = _boothInfo;
                else _target = _targets.Count > 0 ? _targets[0] : null;
            }
        }

        void SelectTargetDelta(int dir)
        {
            RefreshTargets(true);
            if (_targets.Count == 0) { _target = null; return; }
            int idx = _targets.IndexOf(_target);
            idx = idx < 0 ? 0 : ((idx + dir) % _targets.Count + _targets.Count) % _targets.Count;
            _target = _targets[idx];
            _status = "目标切换到：" + TargetLabel(_target);
        }

        /// <summary>R59：恢复原展品专用目标解析，优先当前注视/上次操作且确有换展的展台；
        /// 若馆内仅有一件展品被换过，直接恢复它，避免无目标时误恢复邻近的瓷瓶。</summary>
        ExhibitInfo ResolveRestoreTarget()
        {
            ResolveRefs();
            if (_interactor != null && _interactor.Current != null && _interactor.Current.gameObject.activeInHierarchy && HasOverride(_interactor.Current))
                return _interactor.Current;
            if (_infoPanel != null && _infoPanel.IsShown && _infoPanel.CurrentInfo != null && HasOverride(_infoPanel.CurrentInfo))
                return _infoPanel.CurrentInfo;
            if (_target != null && _target.gameObject.activeInHierarchy && HasOverride(_target))
                return _target;
            int activeOverrides = 0;
            ExhibitInfo only = null;
            foreach (KeyValuePair<ExhibitInfo, SwapState> kv in _overrides)
            {
                if (kv.Key == null || !kv.Key.gameObject.activeInHierarchy) continue;
                activeOverrides++;
                only = kv.Key;
            }
            if (activeOverrides == 1) return only;
            if (activeOverrides > 1) return null;
            // 没有任何换展时保留原“当前目标”提示
            return ResolveDefaultTarget();
        }

        ExhibitInfo ResolveDefaultTarget()
        {
            ResolveRefs();
            // 优先当前准星真正对准的展品；ExhibitGazeTarget 可能残留上一次注视结果，只作兜底
            if (_interactor != null && _interactor.Current != null && _interactor.Current.gameObject.activeInHierarchy)
                return _interactor.Current;
            if (_infoPanel != null && _infoPanel.IsShown && _infoPanel.CurrentInfo != null) return _infoPanel.CurrentInfo;
            if (NB9.AI.ExhibitGazeTarget.Instance != null)
            {
                ExhibitInfo gaze = NB9.AI.ExhibitGazeTarget.Instance.CurrentInfo;
                if (gaze != null && gaze.gameObject.activeInHierarchy) return gaze;
            }
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            Vector3 p = PlayerPosition();
            ExhibitInfo best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < all.Length; i++)
            {
                ExhibitInfo info = all[i];
                if (info == null || !info.gameObject.activeInHierarchy) continue;
                float d = Vector3.SqrMagnitude(info.transform.position - p);
                if (d < bestD) { bestD = d; best = info; }
            }
            if (best != null) return best;
            EnsureBooth();
            return _boothInfo;
        }

        string TargetLabel(ExhibitInfo info)
        {
            if (info == null) return "无";
            if (info == _boothInfo && !HasOverride(info)) return "自由换展台（入口）";
            return (string.IsNullOrEmpty(info.displayName) ? info.exhibitId : info.displayName) + (info == _boothInfo ? "（入口）" : "");
        }

        CatalogItem CycleTargetItem(ExhibitInfo target, int dir)
        {
            if (_catalog.Count == 0) return null;
            string curId = target != null ? target.exhibitId : string.Empty;
            int idx = -1;
            for (int i = 0; i < _catalog.Count; i++)
                if (_catalog[i].id == curId) { idx = i; break; }
            if (idx < 0) idx = dir >= 0 ? -1 : 0;
            idx = ((idx + dir) % _catalog.Count + _catalog.Count) % _catalog.Count;
            return _catalog[idx];
        }

        // ------------------------------------------------------------------ AI 助手命令
        /// <summary>R89：识别整批/多件换展口语（“换掉一批展品”“换一批”“批量换展”“多换几件”等）。</summary>
        public static bool IsBatchSwapText(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            if (text.Contains("换一批") || text.Contains("换掉一批") || text.Contains("换批") || text.Contains("批量") ||
                text.Contains("整批") || text.Contains("整套") || text.Contains("换一套") || text.Contains("换一组") ||
                text.Contains("换几件") || text.Contains("换几个") || text.Contains("换多件") || text.Contains("多换几") ||
                text.Contains("多换几个") || text.Contains("多换几件") || text.Contains("全换") || text.Contains("全部换") ||
                text.Contains("都换") || text.Contains("换掉全部") || text.Contains("换掉所有") || text.Contains("换掉这些") ||
                text.Contains("换掉那批") || text.Contains("重新换一批") || text.Contains("再换一批") || text.Contains("重新选一批")) return true;
            return false;
        }

        /// <summary>R100：即使没说「一批/整批」，只要明确说出带件数的预设主题（如“重点6件/重点六件/全部38件”）
        /// 也应识别为整批换展；避免只按关键词长度匹配到单件模型名。</summary>
        static bool IsExplicitPresetPhrase(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return HasAny(text, "重点6件", "重点 6 件", "重点六件", "重点展品", "重点 6件", "重点6 件",
                               "全部38件", "全部 38 件", "全部展品", "世界工艺", "越地时间线", "明州工巧",
                               "唐宋茶事", "青瓷雅集", "罗马玻璃", "雕塑信仰", "窑火青瓷");
        }

        /// <summary>R102：口语里带多件数量（如“换成6件”“换两件”“换十件”）且不是“一件/一个”时视为整批换展意图。</summary>
        static bool LooksLikeMultiCountPhrase(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            const string numerals = "一二两三四五六七八九十百";
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool digit = c >= '0' && c <= '9';
                bool cn = numerals.IndexOf(c) >= 0;
                if (!digit && !cn) continue;
                int j = i;
                while (j < text.Length && ((text[j] >= '0' && text[j] <= '9') || numerals.IndexOf(text[j]) >= 0)) j++;
                string num = text.Substring(i, j - i);
                int k = j;
                while (k < text.Length && text[k] == ' ') k++;
                if (k < text.Length && (text[k] == '件' || text[k] == '个' || text[k] == '套'))
                {
                    if (num != "一" && num != "1" && num != "01") return true;
                }
                i = j - 1;
            }
            return false;
        }

        public static bool LooksLikeSwapCommand(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            if (IsBatchSwapText(text)) return true;
            if (text.Contains("整批") || text.Contains("换展预设") || text.Contains("换预设") || text.Contains("整套") || text.Contains("恢复全部")) return true;
            if (text.Contains("换模型") || text.Contains("换一个模型") || text.Contains("换个模型") || text.Contains("换一件模型") || text.Contains("换件模型") ||
                text.Contains("换展品") || text.Contains("换一个展品") || text.Contains("换个展品") || text.Contains("换展台") || text.Contains("换一个展台") || text.Contains("换个展台") || text.Contains("换文物") ||
                text.Contains("替换模型") || text.Contains("替换展品") || text.Contains("恢复原展品") || text.Contains("换回原展品") ||
                text.Contains("换下一件") || text.Contains("换上一件") || text.Contains("下一个模型") || text.Contains("上一个模型") ||
                text.Contains("切换文物") || text.Contains("切换展品") || text.Contains("切换模型") || text.Contains("切换展台") ||
                text.Contains("换件文物") || text.Contains("换件展品") || text.Contains("换个文物") || text.Contains("换个展品") ||
                text.Contains("换一个文物") || text.Contains("换一个展品") || text.Contains("换一件文物") || text.Contains("换一件展品")) return true;
            bool hasReplaceVerb = text.Contains("把") && (text.Contains("换成") || text.Contains("换为") || text.Contains("替换成") || text.Contains("替换为") || text.Contains("切换成") || text.Contains("切换为"));
            if (!hasReplaceVerb && (text.Contains("换成") || text.Contains("换为") || text.Contains("替换成") || text.Contains("替换为") || text.Contains("切换成") || text.Contains("切换为")))
                hasReplaceVerb = true;
            if (hasReplaceVerb)
            {
                if (text.Contains("导览") || text.Contains("声音") || text.Contains("音量") || text.Contains("氛围") ||
                    text.Contains("灯光") || text.Contains("场景") || text.Contains("设置") || text.Contains("模式") ||
                    text.Contains("话题") || text.Contains("问题") || text.Contains("楼层") || text.Contains("地图") ||
                    text.Contains("视角") || text.Contains("语言") || text.Contains("音色")) return false;
                return true;
            }
            return false;
        }

        static string CleanText(string s)
        {
            return string.IsNullOrEmpty(s) ? string.Empty : s.Trim().Trim('。', '！', '!', '?', '？', '，', ',', '\n', '\r', '\t', ' ', '：', ':', '；', ';', '“', '”', '"', '\'');
        }

        static bool HasAny(string t, params string[] words)
        {
            for (int i = 0; i < words.Length; i++) if (t.Contains(words[i])) return true;
            return false;
        }

        static bool IsDefaultTargetPhrase(string oldQuery)
        {
            if (string.IsNullOrEmpty(oldQuery)) return true;
            return HasAny(oldQuery, "当前", "这个", "这件", "此件", "它", "当前展品", "当前模型", "这里", "这个展品", "这个模型", "前面", "面前", "眼前", "前面这个", "面前这个", "眼前这个");
        }

        static bool IsPureSwitchCommand(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            if (!HasAny(text, "切换", "换")) return false;
            string q = StripPrefixes(text);
            string[] fillers = { "看看", "看一下", "看", "试试", "一下", "吧", "呀", "啊", "呢" };
            for (int i = 0; i < fillers.Length; i++) q = q.Replace(fillers[i], string.Empty);
            return CleanText(q).Length == 0;
        }

        static string StripPrefixes(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            string q = CleanText(s);
            string[] prefixes = {
                "请帮我", "帮我", "请你", "我想要", "我想", "把当前展品", "把当前文物", "把当前模型", "将当前展品", "将当前文物",
                "替换成", "替换为", "切换成", "切换为", "换一件文物", "换一件展品", "换一个文物", "换一个展品", "切换文物", "切换展品", "切换模型", "切换展台",
                "前面这个", "面前这个", "眼前这个", "前面", "面前", "眼前", "这里", "这儿",
                "把", "将", "给我", "换成", "换为", "换到", "切换", "换模型", "换展品", "换展台", "换文物", "替换模型", "替换展品",
                "换一个文物", "换一个展品", "换个文物", "换个展品", "换一个", "换个", "换件文物", "换件展品", "换件", "换",
                "当前展品", "当前文物", "当前模型", "这个展品", "这个文物", "这个模型", "这件展品", "这件文物", "这件模型",
                "文物", "展品", "展台", "模型" };
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < 8)
            {
                changed = false;
                for (int i = 0; i < prefixes.Length; i++)
                {
                    if (q.StartsWith(prefixes[i], StringComparison.Ordinal))
                    {
                        q = CleanText(q.Substring(prefixes[i].Length));
                        changed = true;
                        break;
                    }
                }
            }
            return q;
        }

        static string NormalizeCatalogText(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            string q = StripPrefixes(s).ToLowerInvariant();
            string[] noise = { "请", "帮我", "我想", "我要", "把", "将", "当前", "这个", "这件", "那件", "那一个", "一个", "一件", "文物", "展品", "展台", "模型", "切换", "替换", "变成", "成为", "展示", "一下", "的", "成", "为", "到", "吧", "呀", "啊", "呢", "吗", "了" };
            for (int n = 0; n < noise.Length; n++) q = q.Replace(noise[n], string.Empty);
            System.Text.StringBuilder sb = new System.Text.StringBuilder(q.Length);
            for (int i = 0; i < q.Length; i++)
            {
                char c = q[i];
                if (char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c)) continue;
                sb.Append(c);
            }
            return sb.ToString();
        }

        static int CatalogEditDistance(string a, string b)
        {
            if (string.IsNullOrEmpty(a)) return b == null ? 0 : b.Length;
            if (string.IsNullOrEmpty(b)) return a.Length;
            int[] prev = new int[b.Length + 1], cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    int v = Mathf.Min(Mathf.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                    // 相邻字符颠倒视为一次误差（ASR/口误常见）
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) v = Mathf.Min(v, prev[j - 2] + cost);
                    cur[j] = v;
                }
                int[] tmp = prev; prev = cur; cur = tmp;
            }
            return prev[b.Length];
        }

        CatalogItem ResolveItemInText(string rawQuery, string excludeId)
        {
            if (string.IsNullOrEmpty(rawQuery) || _catalog.Count == 0) return null;
            string text = rawQuery.ToLowerInvariant();
            string q = StripPrefixes(rawQuery).ToLowerInvariant();
            CatalogItem best = null;
            int bestScore = 0;
            for (int i = 0; i < _catalog.Count; i++)
            {
                CatalogItem it = _catalog[i];
                if (!string.IsNullOrEmpty(excludeId) && it.id == excludeId) continue;
                string id = (it.id ?? string.Empty).ToLowerInvariant();
                string nm = (it.name ?? string.Empty).ToLowerInvariant();
                int score = 0;
                if (q.Length >= 1 && (q == id || q == nm)) score = 1000;
                else if (q.Length >= 2 && nm.Length > 0 && nm.Contains(q)) score = 600 + q.Length;
                else if (q.Length >= 2 && nm.Length > 0 && q.Contains(nm)) score = 500 + nm.Length;
                else if (q.Length >= 2 && id.Length > 0 && id.Contains(q)) score = 400 + q.Length;
                else if (q.Length >= 2 && id.Length > 0 && q.Contains(id)) score = 300 + id.Length;
                else if (text.Length >= 2 && nm.Length > 0 && text.Contains(nm)) score = 200 + nm.Length;
                if (score > bestScore) { bestScore = score; best = it; }
            }
            if (best != null) return best;

            // 模糊兜底：去停用词 + 别名/白名单 id + 编辑距离（容忍 ASR 漏字/错字/颠倒）
            string qn = NormalizeCatalogText(rawQuery);
            if (string.IsNullOrEmpty(qn)) return null;
            try
            {
                string resolvedId = NB9.AI.AiCommandMatcher.ResolveTargetName(qn);
                if (!string.IsNullOrEmpty(resolvedId))
                {
                    CatalogItem byId = FindById(resolvedId);
                    if (byId != null && (string.IsNullOrEmpty(excludeId) || byId.id != excludeId)) return byId;
                }
            }
            catch { }
            CatalogItem fuzzyBest = null;
            float fuzzyBestScore = 0f;
            for (int i = 0; i < _catalog.Count; i++)
            {
                CatalogItem it = _catalog[i];
                if (!string.IsNullOrEmpty(excludeId) && it.id == excludeId) continue;
                string idn = NormalizeCatalogText(it.id);
                string nmn = NormalizeCatalogText(it.name);
                bool hit = false;
                float score = 0f;
                if (nmn.Length >= 2 && (nmn.Contains(qn) || qn.Contains(nmn)))
                {
                    hit = true; score = 700f + Mathf.Min(qn.Length, nmn.Length) * 5f - Mathf.Abs(nmn.Length - qn.Length);
                }
                else if (idn.Length >= 4 && qn.Length >= 3 && qn.Contains(idn))
                {
                    hit = true; score = 500f + idn.Length;
                }
                if (nmn.Length >= 2 && qn.Length >= 2)
                {
                    int dist = CatalogEditDistance(qn, nmn);
                    int maxLen = Mathf.Max(qn.Length, nmn.Length);
                    float sim = 1f - (float)dist / Mathf.Max(1, maxLen);
                    if (maxLen >= 3 && sim >= 0.65f && score < sim * 900f)
                    {
                        hit = true; score = sim * 900f;
                    }
                }
                if (hit && score > fuzzyBestScore) { fuzzyBestScore = score; fuzzyBest = it; }
            }
            return fuzzyBest;
        }

        ExhibitInfo FindLoadedTargetByText(string raw, string newItemId)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string text = raw.ToLowerInvariant();
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            ExhibitInfo best = null;
            int bestLen = 0;
            for (int i = 0; i < all.Length; i++)
            {
                ExhibitInfo info = all[i];
                if (info == null || !info.gameObject.activeInHierarchy) continue;
                if (!string.IsNullOrEmpty(newItemId) && info.exhibitId == newItemId) continue;
                string nm = (info.displayName ?? string.Empty).ToLowerInvariant();
                string id = (info.exhibitId ?? string.Empty).ToLowerInvariant();
                if (nm.Length >= 2 && (text.Contains(nm) || nm.Contains(StripPrefixes(raw).ToLowerInvariant())))
                {
                    if (nm.Length > bestLen) { bestLen = nm.Length; best = info; }
                }
                else if (id.Length >= 3 && text.Contains(id))
                {
                    if (id.Length > bestLen) { bestLen = id.Length; best = info; }
                }
            }
            if (best == null)
            {
                CatalogItem oi = ResolveItemInText(raw, null);
                if (oi != null)
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        ExhibitInfo info = all[i];
                        if (info == null || !info.gameObject.activeInHierarchy) continue;
                        if (info.exhibitId == oi.id && (string.IsNullOrEmpty(newItemId) || info.exhibitId != newItemId)) { best = info; break; }
                    }
                }
            }
            return best;
        }

        /// <summary>供云端白名单工具 swap_exhibit 调用：action=next/prev/restore/set；set 的 exhibitId 支持展品 id 或名称。</summary>
        public string HandleAiTool(string action, string exhibitId, out bool ok, string presetId = null)
        {
            ok = false;
            ResolveRefs();
            EnsureCatalogLoaded();
            string act = string.IsNullOrEmpty(action) ? "next" : action.Trim().ToLowerInvariant();
            if (act == "preset") act = "batch";
            if (act != "next" && act != "prev" && act != "restore" && act != "set" && act != "batch")
                return "不支持的换展动作：" + act + "（可用 next/prev/restore/set/batch）。";
            if (act == "batch")
            {
                EnsurePresetsLoaded();
                if (_busy || _presetBusy || _batchBusy) return "正在处理换展，请稍候再试。";
                if (_presets.Count == 0) return _presetsLoading ? "换展预设还在加载，请稍后再试。" : "换展预设不可用，请确认后端已启动。";
                string hint = CleanText(presetId ?? string.Empty);
                if (string.IsNullOrEmpty(hint)) hint = CleanText(exhibitId ?? string.Empty);
                PresetEntry preset = FindPresetForAi(hint);
                if (preset == null && !string.IsNullOrEmpty(hint))
                    return "没有找到整批换展预设：" + hint + "。当前有 " + _presets.Count + " 套预设，可说“换一批”切到下一套，或说预设主题名。";
                if (preset == null)
                {
                    int cur = 0;
                    for (int i = 0; i < _presets.Count; i++)
                        if (_presets[i] != null && _presets[i].id == _currentPreset) { cur = i; break; }
                    preset = _presets[(cur + 1) % _presets.Count];
                }
                if (preset == null) return "没有可用的换展预设。";
                ApplyPreset(preset);
                ok = true;
                string meta = preset.extended_filter_active
                    ? "特别展 " + preset.extended_count + " 件"
                    : "当前展出 " + preset.count + " 件";
                return "正在整批换展：" + preset.title + "（" + meta + "），加载完成后自动完成。";
            }
            if (!_catalogLoaded) return "模型目录还在加载，请稍后再试" + (string.IsNullOrEmpty(_catalogError) ? "。" : "（" + _catalogError + "）。");
            if (_busy || _batchBusy) return "正在加载上一件换展模型，请稍候再换。";
            if (_presetBusy) return "正在整批换展，请稍候。";

            if (act == "restore")
            {
                ExhibitInfo tg = ResolveRestoreTarget();
                if (tg == null) return "当前有多件展品被换过，请先用准星注视要恢复的展台，或打开自由换展面板选择目标。";
                if (!HasOverride(tg)) { ok = true; return "当前目标「" + TargetLabel(tg) + "」本来就是原展品，无需恢复。"; }
                string oldName = tg.displayName;
                ok = RestoreTarget(tg);
                return ok ? "已恢复「" + oldName + "」的原展品。" : "恢复失败，请稍后再试。";
            }

            if (act == "next" || act == "prev")
            {
                ExhibitInfo tg = ResolveDefaultTarget();
                if (tg == null) return "当前没有可换的展台。";
                CatalogItem item = CycleTargetItem(tg, act == "next" ? 1 : -1);
                if (item == null) return "模型目录为空。";
                string oldName = TargetLabel(tg);
                ok = StartSwap(tg, item, true);
                return ok ? "正在把「" + oldName + "」换成「" + item.name + "」，加载完成后自动完成。" : "正在加载上一件换展模型，请稍候。";
            }

            string query = CleanText(exhibitId ?? string.Empty);
            if (string.IsNullOrEmpty(query)) return "action=set 时必须提供要换上的展品 id 或名称。";
            CatalogItem newItem = ResolveItemInText(query, null);
            if (newItem == null) return "没有找到要换上的模型：" + query + "。当前可选 " + _catalog.Count + " 件。";
            ExhibitInfo target = ResolveDefaultTarget();
            if (target == null) return "当前没有可换的展台。";
            string fromName = TargetLabel(target);
            ok = StartSwap(target, newItem, true);
            return ok ? "正在把「" + fromName + "」换成「" + newItem.name + "」，加载完成后自动完成。" : "正在加载上一件换展模型，请稍候再换。";
        }

        /// <summary>从整批换展口令中解析预设 id（返回 null/空表示按顺序切下一套）。</summary>
        string ResolvePresetFromText(string t)
        {
            if (string.IsNullOrEmpty(t)) return null;
            for (int i = 0; i < _presets.Count; i++)
            {
                PresetEntry pe = _presets[i];
                if (pe == null || string.IsNullOrEmpty(pe.title)) continue;
                string baseTitle = pe.title;
                int p = baseTitle.IndexOf('（');
                if (p > 0) baseTitle = baseTitle.Substring(0, p);
                if (baseTitle.Length >= 2 && t.Contains(baseTitle)) return pe.id;
                if (!string.IsNullOrEmpty(pe.id) && t.ToLowerInvariant().Contains(pe.id)) return pe.id;
            }
            if (HasAny(t, "唐宋茶事", "茶事", "青瓷雅集")) return "tea_celadon";
            if (HasAny(t, "越地时间线", "时间线")) return "timeline";
            if (HasAny(t, "明州工巧", "工巧")) return "craft";
            if (HasAny(t, "罗马玻璃", "玻璃艺术", "罗马玻璃杯")) return "special_glass";
            if (HasAny(t, "陶瓷青铜", "中国陶瓷", "青铜礼器")) return "special_ceramic_bronze";
            if (HasAny(t, "世界工艺", "近代生活")) return "special_world_craft";
            if (HasAny(t, "雕塑信仰", "雕塑·信仰", "教学示意")) return "special_sculpture_faith";
            if (HasAny(t, "青铜器", "青铜")) return "bronze";
            if (HasAny(t, "窑火青瓷", "青瓷")) return "celadon";
            if (HasAny(t, "银器", "银塔", "银殿")) return "silver";
            if (HasAny(t, "民俗竹木", "民俗", "竹木")) return "folk";
            if (HasAny(t, "重点展品", "重点 6 件", "重点6件", "重点六件", "重点")) return "focus";
            if (HasAny(t, "十二兽首", "兽首")) return "zodiac";
            if (HasAny(t, "全部展品", "全部")) return "all";
            return null;
        }

        PresetEntry FindPresetForAi(string idOrText)
        {
            string q = CleanText(idOrText ?? string.Empty);
            if (string.IsNullOrEmpty(q) || _presets.Count == 0) return null;
            string ql = q.ToLowerInvariant();
            for (int i = 0; i < _presets.Count; i++)
            {
                PresetEntry pe = _presets[i];
                if (pe == null) continue;
                if (!string.IsNullOrEmpty(pe.id) && string.Equals(pe.id, q, StringComparison.OrdinalIgnoreCase)) return pe;
                string bt = string.IsNullOrEmpty(pe.title) ? string.Empty : pe.title;
                int p = bt.IndexOf('（');
                if (p > 0) bt = bt.Substring(0, p);
                if (!string.IsNullOrEmpty(bt) && (string.Equals(bt, q, StringComparison.OrdinalIgnoreCase) || ql.Contains(bt.ToLowerInvariant()))) return pe;
            }
            string pid = ResolvePresetFromText(q);
            if (!string.IsNullOrEmpty(pid))
                for (int i = 0; i < _presets.Count; i++)
                    if (_presets[i] != null && _presets[i].id == pid) return _presets[i];
            return null;
        }

        /// <summary>供 RuntimeAiManager 本地 intent 调用；返回即时回复，异步完成时再追加一条结果消息。</summary>
        public string HandleAiCommand(string rawText)
        {
            ResolveRefs();
            EnsureCatalogLoaded();
            string t = CleanText(rawText);
            if (string.IsNullOrEmpty(t)) return "请说：把当前展品换成银塔，或换下一件。";
            if (!_catalogLoaded) return "模型目录还在加载，请稍后再试" + (string.IsNullOrEmpty(_catalogError) ? "。" : "（" + _catalogError + "）。");
            if (_busy || _batchBusy) return "正在处理上一项换展，请稍候再试。";
            if (_presetBusy) return "正在整批换展，请稍候。";

            // 整批换展：换一批 / 整套主题预设（按当前后端预设一次替换全部展台）
            EnsurePresetsLoaded();
            bool batchIntent = IsBatchSwapText(t) || LooksLikeMultiCountPhrase(t) || HasAny(t, "恢复全部", "整批", "批量换展", "换一套", "换一组", "换展预设", "换预设", "整套换");
            string presetId = ResolvePresetFromText(t);
            bool exactPresetTitle = false;
            for (int i = 0; i < _presets.Count; i++)
            {
                PresetEntry pe = _presets[i];
                if (pe == null || string.IsNullOrEmpty(pe.title)) continue;
                string bt = pe.title;
                int bp = bt.IndexOf('（');
                if (bp > 0) bt = bt.Substring(0, bp);
                if (bt.Length >= 2 && t.Contains(bt)) { exactPresetTitle = true; break; }
            }
            if (batchIntent || exactPresetTitle || IsExplicitPresetPhrase(t) || (!string.IsNullOrEmpty(presetId) && HasAny(t, "主题", "预设", "一套", "一批", "整批")))
            {
                if (_presetBusy) return "正在整批换展，请稍候。";
                if (_presets.Count == 0) return _presetsLoading ? "换展预设还在加载，请稍后再试。" : "换展预设不可用，请确认后端已启动。";
                PresetEntry preset = null;
                if (!string.IsNullOrEmpty(presetId))
                {
                    for (int i = 0; i < _presets.Count; i++)
                        if (_presets[i] != null && _presets[i].id == presetId) { preset = _presets[i]; break; }
                }
                if (preset == null && HasAny(t, "恢复全部", "全部展品"))
                    for (int i = 0; i < _presets.Count; i++)
                        if (_presets[i] != null && _presets[i].id == "all") { preset = _presets[i]; break; }
                if (preset == null)
                {
                    // 未指定主题时，按预设顺序切到下一套
                    int cur = 0;
                    for (int i = 0; i < _presets.Count; i++)
                        if (_presets[i] != null && _presets[i].id == _currentPreset) { cur = i; break; }
                    preset = _presets[(cur + 1) % _presets.Count];
                }
                if (preset == null) return "没有可用的换展预设。";
                ApplyPreset(preset);
                string meta = preset.extended_filter_active
                    ? "特别展 " + preset.extended_count + " 件"
                    : "当前展出 " + preset.count + " 件";
                return "正在整批换展：" + preset.title + "（" + meta + "），加载完成后自动完成。";
            }

            if (HasAny(t, "恢复原展品", "换回原展品", "恢复展台", "还原展品", "复原展台", "取消换展"))
            {
                ExhibitInfo tg = ResolveRestoreTarget();
                if (tg == null) return "当前有多件展品被换过，请先用准星注视要恢复的展台，或打开自由换展面板选择目标。";
                if (!HasOverride(tg)) return "当前目标「" + TargetLabel(tg) + "」本来就是原展品，无需恢复。";
                string oldName = tg.displayName;
                bool ok = RestoreTarget(tg);
                return ok ? "已恢复「" + oldName + "」的原展品。" : "恢复失败，请稍后再试。";
            }

            if (HasAny(t, "换下一件", "下一个模型", "下一件展品", "换下一个", "下一件模型"))
            {
                ExhibitInfo tg = ResolveDefaultTarget();
                if (tg == null) return "当前没有可换的展台。";
                CatalogItem item = CycleTargetItem(tg, 1);
                if (item == null) return "模型目录为空。";
                string oldName = TargetLabel(tg);
                if (!StartSwap(tg, item, true)) return "正在加载上一件换展模型，请稍候。";
                return "正在把「" + oldName + "」换成「" + item.name + "」，加载完成后自动完成。";
            }
            if (HasAny(t, "换上一件", "上一个模型", "上一件展品", "换回上一件", "上一件模型"))
            {
                ExhibitInfo tg = ResolveDefaultTarget();
                if (tg == null) return "当前没有可换的展台。";
                CatalogItem item = CycleTargetItem(tg, -1);
                if (item == null) return "模型目录为空。";
                string oldName = TargetLabel(tg);
                if (!StartSwap(tg, item, true)) return "正在加载上一件换展模型，请稍候。";
                return "正在把「" + oldName + "」换成「" + item.name + "」，加载完成后自动完成。";
            }

            string oldQuery = null, newQuery = null;
            string[] seps = { "换成", "换为", "替换成", "替换为", "切换成", "切换为" };
            int idx = -1, sepLen = 0;
            for (int i = 0; i < seps.Length; i++)
            {
                int p = t.LastIndexOf(seps[i], StringComparison.Ordinal);
                if (p >= 0 && p + seps[i].Length > idx + sepLen)
                {
                    idx = p; sepLen = seps[i].Length;
                }
            }
            if (idx >= 0)
            {
                oldQuery = t.Substring(0, idx);
                newQuery = t.Substring(idx + sepLen);
            }
            else newQuery = t;

            CatalogItem newItem = ResolveItemInText(newQuery, null);
            if (newItem == null && oldQuery != null) newItem = ResolveItemInText(t, null);
            if (newItem == null && IsPureSwitchCommand(t))
            {
                ExhibitInfo tg = ResolveDefaultTarget();
                if (tg == null) return "当前没有可换的展台。";
                CatalogItem item = CycleTargetItem(tg, 1);
                if (item == null) return "模型目录为空。";
                string oldName = TargetLabel(tg);
                if (!StartSwap(tg, item, true)) return "正在加载上一件换展模型，请稍候。";
                return "正在把「" + oldName + "」换成「" + item.name + "」，加载完成后自动完成。";
            }
            if (newItem == null)
            {
                return "没有找到要换上的模型，请说完整展品名，例如「把当前展品换成绍兴十四年铭银塔」或「换模型 羽人竞渡纹铜钺」。当前可选 " + _catalog.Count + " 件。";
            }

            ExhibitInfo target = null;
            if (!string.IsNullOrEmpty(oldQuery) && !IsDefaultTargetPhrase(oldQuery))
            {
                target = FindLoadedTargetByText(oldQuery, newItem.id);
                if (target == null)
                    return "当前展厅里没有加载「" + StripPrefixes(oldQuery) + "」，请走近或打开该展品后再换。";
            }
            else target = ResolveDefaultTarget();
            if (target == null) return "当前没有可换的展台。";

            string fromName = TargetLabel(target);
            if (!StartSwap(target, newItem, true)) return "正在加载上一件换展模型，请稍候再换。";
            return "正在把「" + fromName + "」换成「" + newItem.name + "」，加载完成后自动完成。";
        }

        // ------------------------------------------------------------------ 面板 UI
        void EnsureStyles(float s)
        {
            if (_font == null)
            {
                _font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "SimSun", "Arial" }, 16);
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            if (_white == null)
            {
                _white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _white.SetPixel(0, 0, Color.white);
                _white.Apply();
                _white.hideFlags = HideFlags.HideAndDontSave;
            }
            int key = Mathf.RoundToInt(s * 100f);
            if (_stylesReady && key == _styleScaleKey) return;
            _styleScaleKey = key;

            _titleStyle = new GUIStyle { font = _font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(21f * s) };
            _titleStyle.normal.textColor = new Color(0.98f, 0.94f, 0.84f, 0.98f);
            _subStyle = new GUIStyle { font = _font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(12.5f * s), wordWrap = false };
            _subStyle.normal.textColor = new Color(0.8f, 0.85f, 0.84f, 0.92f);
            _smallStyle = new GUIStyle { font = _font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(11.5f * s), wordWrap = false };
            _smallStyle.normal.textColor = new Color(0.74f, 0.78f, 0.80f, 0.88f);
            _footerStyle = new GUIStyle(_smallStyle);
            _bodyStyle = new GUIStyle { font = _font, alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(12.5f * s), wordWrap = true };
            _bodyStyle.normal.textColor = new Color(0.9f, 0.92f, 0.9f, 0.96f);
            _rowNameStyle = new GUIStyle { font = _font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(13f * s), wordWrap = false };
            _rowNameStyle.normal.textColor = new Color(0.96f, 0.93f, 0.84f, 0.98f);
            _rowMetaStyle = new GUIStyle { font = _font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(11f * s), wordWrap = false };
            _rowMetaStyle.normal.textColor = new Color(0.74f, 0.79f, 0.82f, 0.92f);

            _btnStyle = new GUIStyle(GUI.skin.button)
            {
                font = _font, fontSize = Mathf.RoundToInt(13f * s), alignment = TextAnchor.MiddleCenter, wordWrap = false,
                padding = new RectOffset(8, 8, 6, 6)
            };
            _btnStyle.normal.textColor = new Color(0.96f, 0.94f, 0.86f, 0.98f);
            _btnStyle.hover.textColor = Color.white;

            _flatBtnStyle = new GUIStyle(GUI.skin.button);
            _flatBtnStyle.normal.background = null; _flatBtnStyle.hover.background = null; _flatBtnStyle.active.background = null; _flatBtnStyle.focused.background = null;
            _flatBtnStyle.border = new RectOffset(0, 0, 0, 0); _flatBtnStyle.margin = new RectOffset(0, 0, 0, 0); _flatBtnStyle.padding = new RectOffset(0, 0, 0, 0);

            _searchStyle = new GUIStyle(GUI.skin.textField)
            {
                font = _font, fontSize = Mathf.RoundToInt(13f * s), alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 10, 6, 6)
            };
            _searchStyle.normal.textColor = new Color(0.94f, 0.96f, 0.92f, 1f);

            _badgeStyle = new GUIStyle { font = _font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(10.5f * s) };
            _badgeStyle.normal.textColor = new Color(0.08f, 0.1f, 0.1f, 1f);
            _presetStyle = new GUIStyle { font = _font, alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(10.5f * s), wordWrap = false };
            _presetStyle.normal.textColor = new Color(0.94f, 0.92f, 0.84f, 0.98f);
            _presetCurStyle = new GUIStyle(_presetStyle) { fontStyle = FontStyle.Bold };
            _presetCurStyle.normal.textColor = new Color(0.08f, 0.1f, 0.1f, 1f);
            _stylesReady = true;
        }

        void OnGUI()
        {
            if (!Application.isPlaying || !IsOpen) return;
            ResolveRefs();
            if (_router != null && _router.mode == InputMode.XR) return;
            float s = Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.25f);
            EnsureStyles(s);
            if (_white == null || _font == null) return;

            float w = Mathf.Min(Screen.width - 36f, 780f * s);
            float h = Mathf.Min(Screen.height - 36f, 720f * s);
            Rect card = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            DrawRect(card, new Color(0.05f, 0.065f, 0.08f, 0.97f));
            DrawRect(new Rect(card.x, card.y, card.width, 3f * s), new Color(0.82f, 0.68f, 0.36f, 0.95f));
            DrawRect(new Rect(card.x, card.yMax - 1f * s, card.width, 1f * s), new Color(0.82f, 0.68f, 0.36f, 0.35f));

            float pad = 20f * s;
            float x = card.x + pad;
            float cw = card.width - pad * 2f;
            float y = card.y + 14f * s;
            GUI.Label(new Rect(x, y, cw - 88f * s, 36f * s), "自由换展 · 单件 / 整批", _titleStyle);
            if (GUI.Button(new Rect(x + cw - 80f * s, y + 3f * s, 80f * s, 30f * s), "关闭 Esc", _btnStyle)) { Close(); return; }
            y += 36f * s;
            GUI.Label(new Rect(x, y, cw, 21f * s), "已在场展台 + 入口自由换展台 · 可选 " + _catalog.Count + " 件（主展 " + _mainCatalogCount + " + 特别展 " + Mathf.Max(0, _catalog.Count - _mainCatalogCount) + "）", _subStyle);
            y += 27f * s;
            DrawRect(new Rect(x, y, cw, 1f * s), new Color(1f, 1f, 1f, 0.12f));
            y += 10f * s;

            // 整批换展预设（一次切换后端当前展出集合，重建全部展台）
            string presetHead = "整批换展预设（一次替换当前全部展台）";
            if (!string.IsNullOrEmpty(_currentPresetTitle))
                presetHead += "  ·  当前：" + _currentPresetTitle;
            GUI.Label(new Rect(x, y, cw, 20f * s), presetHead, _smallStyle);
            y += 22f * s;
            if (_presets.Count > 0)
            {
                int cols = 5;
                float pgap = 6f * s;
                float pbw = (cw - pgap * (cols - 1)) / cols;
                float pbH = 26f * s;
                int rows = Mathf.CeilToInt(_presets.Count / (float)cols);
                for (int i = 0; i < _presets.Count; i++)
                {
                    PresetEntry pe = _presets[i];
                    if (pe == null || string.IsNullOrEmpty(pe.id)) continue;
                    int col = i % cols, row = i / cols;
                    Rect pr = new Rect(x + col * (pbw + pgap), y + row * (pbH + pgap), pbw, pbH);
                    bool cur = string.Equals(pe.id, _currentPreset, StringComparison.Ordinal);
                    bool hover = pr.Contains(Event.current.mousePosition) && !VrBusy;
                    DrawRect(pr, cur ? new Color(0.86f, 0.70f, 0.36f, 0.95f) : new Color(1f, 1f, 1f, hover ? 0.16f : 0.07f));
                    GUI.Label(pr, (cur ? "● " : "") + pe.title, cur ? _presetCurStyle : _presetStyle);
                    if (GUI.Button(pr, GUIContent.none, GUIStyle.none) && !VrBusy) ApplyPreset(pe);
                }
                y += rows * (pbH + pgap) + 4f * s;
            }
            else
            {
                GUI.Label(new Rect(x, y, cw, 24f * s),
                    _presetsLoading ? "正在读取换展预设…" : ("换展预设不可用：" + (_presetError ?? "请确认后端已启动")), _rowMetaStyle);
                y += 28f * s;
            }
            DrawRect(new Rect(x, y, cw, 1f * s), new Color(1f, 1f, 1f, 0.10f));
            y += 8f * s;

            // 目标展台
            bool hasTarget = _target != null;
            GUI.Label(new Rect(x, y, 58f * s, 34f * s), "目标展台", _smallStyle);
            if (GUI.Button(new Rect(x + 62f * s, y, 34f * s, 34f * s), "‹", _btnStyle)) SelectTargetDelta(-1);
            DrawRect(new Rect(x + 100f * s, y, cw - 204f * s, 34f * s), new Color(1f, 1f, 1f, 0.07f));
            GUI.Label(new Rect(x + 112f * s, y, cw - 228f * s, 34f * s), hasTarget ? TargetLabel(_target) : "未找到可用展台", _rowNameStyle);
            if (GUI.Button(new Rect(x + cw - 100f * s, y, 34f * s, 34f * s), "›", _btnStyle)) SelectTargetDelta(1);
            if (GUI.Button(new Rect(x + cw - 62f * s, y, 62f * s, 34f * s), "恢复", _btnStyle))
            {
                if (_target == null) _status = "当前没有选中的展台。";
                else if (!HasOverride(_target)) _status = "「" + TargetLabel(_target) + "」当前就是原展品。";
                else RestoreTarget(_target);
            }
            y += 40f * s;

            // 搜索
            GUI.Label(new Rect(x, y, 58f * s, 32f * s), "搜索模型", _smallStyle);
            string nextSearch = GUI.TextField(new Rect(x + 62f * s, y, cw - 134f * s, 32f * s), _search ?? string.Empty, 32, _searchStyle);
            if (nextSearch != _search) { _search = nextSearch; RebuildFilter(); _scroll = Vector2.zero; }
            if (GUI.Button(new Rect(x + cw - 66f * s, y, 66f * s, 32f * s), "清空", _btnStyle)) { _search = string.Empty; RebuildFilter(); _scroll = Vector2.zero; }
            y += 40f * s;

            // 状态
            DrawRect(new Rect(x, y, cw, 32f * s), new Color(1f, 1f, 1f, 0.055f));
            string statusLine = VrBusy ? ("正在处理换展，请稍候…" + (_batchBusy && !string.IsNullOrEmpty(_batchProgress) ? " " + _batchProgress : string.Empty)) : _status;
            GUI.Label(new Rect(x + 10f * s, y, cw - 20f * s, 32f * s), statusLine, _bodyStyle);
            y += 38f * s;

            // 自选多件批量换展（按勾选顺序替换当前厅展台；右侧「换上」仍为单件）
            DrawRect(new Rect(x, y, cw, 34f * s), new Color(0.86f, 0.70f, 0.36f, 0.08f));
            string batchInfo = _batchPickIds.Count > 0
                ? ("自选批量：已选 " + _batchPickIds.Count + " 件 — " + BatchPickSummary(2) + "（按顺序换当前厅展台）")
                : ("自选批量：勾选下方模型（最多 " + MaxBatchPick + " 件），可一次换上多件；右侧「换上」仍是单件");
            GUI.Label(new Rect(x + 10f * s, y, cw - 228f * s, 34f * s), batchInfo, _smallStyle);
            if (GUI.Button(new Rect(x + cw - 210f * s, y + 3f * s, 74f * s, 28f * s), "清空已选", _btnStyle))
                ClearBatchPicks();
            if (GUI.Button(new Rect(x + cw - 130f * s, y + 3f * s, 126f * s, 28f * s), "批量换上 (" + _batchPickIds.Count + ")", _btnStyle))
            {
                if (!VrBusy) StartBatchApply();
            }
            y += 40f * s;

            // 列表
            float footerH = 64f * s;
            float listH = Mathf.Max(120f * s, card.yMax - pad - footerH - y - 8f * s);
            Rect listRect = new Rect(x, y, cw, listH);
            DrawRect(listRect, new Color(1f, 1f, 1f, 0.03f));
            if (!_catalogLoaded)
            {
                GUI.Label(new Rect(x + 16f * s, y + 18f * s, cw - 32f * s, 40f * s),
                    _catalogLoading ? "正在从后端读取模型目录…" : ("模型目录不可用：" + (_catalogError ?? "请确认后端已启动")), _bodyStyle);
            }
            else if (_filtered.Count == 0)
            {
                GUI.Label(new Rect(x + 16f * s, y + 18f * s, cw - 32f * s, 40f * s), "没有匹配「" + _search + "」的模型，请换个关键词或点清空。", _bodyStyle);
            }
            else
            {
                float rowH = 48f * s;
                float contentH = _filtered.Count * rowH + 4f * s;
                Rect view = new Rect(x + 4f * s, y + 4f * s, cw - 8f * s, listH - 8f * s);
                _scroll = GUI.BeginScrollView(view, _scroll, new Rect(0f, 0f, view.width - 18f * s, contentH), false, true);
                for (int i = 0; i < _filtered.Count; i++)
                {
                    CatalogItem it = _filtered[i];
                    Rect row = new Rect(0f, i * rowH, view.width - 20f * s, rowH - 4f * s);
                    bool hover = row.Contains(Event.current.mousePosition);
                    DrawRect(row, new Color(1f, 1f, 1f, hover ? 0.10f : 0.045f));
                    bool cur = hasTarget && _target.exhibitId == it.id;
                    bool picked = IsBatchPicked(it);
                    if (cur) DrawRect(new Rect(row.x, row.y, 4f * s, row.height), new Color(0.86f, 0.70f, 0.36f, 0.95f));
                    else if (picked) DrawRect(new Rect(row.x, row.y, 4f * s, row.height), new Color(0.45f, 0.82f, 0.72f, 0.95f));
                    Rect cb = new Rect(row.x + 10f * s, row.y + (row.height - 28f * s) * 0.5f, 28f * s, 28f * s);
                    if (GUI.Button(cb, picked ? "✓" : "□", _btnStyle) && !VrBusy) ToggleBatchPick(it);
                    GUI.Label(new Rect(row.x + 44f * s, row.y + 3f * s, row.width - 144f * s, 22f * s), it.name, _rowNameStyle);
                    string meta = (it.isExtended ? "特别展" : "主展厅");
                    if (!string.IsNullOrEmpty(it.era)) meta += " · " + it.era;
                    if (!string.IsNullOrEmpty(it.category)) meta += " · " + it.category;
                    if (it.isExtended && !string.IsNullOrEmpty(it.license)) meta += " · " + it.license;
                    GUI.Label(new Rect(row.x + 44f * s, row.y + 24f * s, row.width - 144f * s, 18f * s), meta, _rowMetaStyle);
                    Rect b = new Rect(row.xMax - 94f * s, row.y + (row.height - 30f * s) * 0.5f, 86f * s, 30f * s);
                    if (cur)
                    {
                        DrawRect(b, new Color(0.86f, 0.70f, 0.36f, 0.95f));
                        GUI.Label(b, "当前", _badgeStyle);
                    }
                    else if (GUI.Button(b, VrBusy ? "加载中" : "换上", _btnStyle))
                    {
                        if (_target == null) _status = "请先选择目标展台。";
                        else if (!VrBusy) StartSwap(_target, it, false);
                    }
                }
                GUI.EndScrollView();
            }

            // 底部操作
            float footerY = card.yMax - pad - 16f * s;
            float fy = footerY - 6f * s - 34f * s;
            float gap = 8f * s;
            int nBtn = 4;
            float bw = (cw - gap * (nBtn - 1)) / nBtn;
            if (GUI.Button(new Rect(x, fy, bw, 34f * s), "换上一件", _btnStyle))
            {
                if (_target != null && !VrBusy) { CatalogItem it = CycleTargetItem(_target, -1); if (it != null) StartSwap(_target, it, false); }
            }
            if (GUI.Button(new Rect(x + (bw + gap), fy, bw, 34f * s), "换下一件", _btnStyle))
            {
                if (_target != null && !VrBusy) { CatalogItem it = CycleTargetItem(_target, 1); if (it != null) StartSwap(_target, it, false); }
            }
            if (GUI.Button(new Rect(x + (bw + gap) * 2f, fy, bw, 34f * s), "恢复原展品", _btnStyle))
            {
                if (_target != null && !VrBusy && HasOverride(_target)) RestoreTarget(_target);
            }
            if (GUI.Button(new Rect(x + (bw + gap) * 3f, fy, bw, 34f * s), "关闭面板", _btnStyle)) Close();

            GUI.Label(new Rect(x, footerY, cw, 16f * s), "F4 开关 · Esc 关闭 · 上方预设可整批换 · 勾选模型可自选批量 · AI：换掉一批展品 / 换一批唐宋茶事 / 换成银塔", _footerStyle);
        }

        void DrawRect(Rect r, Color c)
        {
            if (_white == null) return;
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = prev;
        }

        static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }

    /// <summary>
    /// 运行时 GLB 展品的摆台归一化工具（自由换展台 / 扩展展品共用）：
    /// 1) 将 glTF 场景节点统一收进 __NormalizedContent，消除导入节点自带的偏移与旋转；
    /// 2) 对“长轴明显落在 Z 轴”的扫描件（如横躺的瓷瓶）绕 X 轴 -90° 立起，避免误转本来水平放置的器物；
    /// 3) 缩放并移动内容节点，使根节点轴心位于包围盒底面中心；之后根节点绕 Y 轴旋转即为原地自转。
    /// </summary>
    public static class ExhibitModelNormalizer
    {
        public const string ContentName = "__NormalizedContent";

        public static Bounds NormalizeForPedestal(GameObject root, float targetExtent, Vector3 worldPivot,
            float minScale, float maxScale, float yawDegrees = 0f)
        {
            if (root == null) return new Bounds(worldPivot, Vector3.zero);
            Transform rootT = root.transform;

            Transform content = rootT.Find(ContentName);
            if (content == null)
            {
                GameObject contentGo = new GameObject(ContentName);
                content = contentGo.transform;
                content.SetParent(rootT, false);
                content.localPosition = Vector3.zero;
                content.localRotation = Quaternion.identity;
                content.localScale = Vector3.one;

                List<Transform> children = new List<Transform>();
                for (int i = 0; i < rootT.childCount; i++)
                {
                    Transform child = rootT.GetChild(i);
                    if (child != content) children.Add(child);
                }
                foreach (Transform child in children) child.SetParent(content, true);
            }

            rootT.rotation = Quaternion.identity;
            rootT.localScale = Vector3.one;
            rootT.position = worldPivot;
            content.localPosition = Vector3.zero;
            content.localRotation = Quaternion.identity;
            content.localScale = Vector3.one;

            Bounds raw = ComputeBounds(content.gameObject);
            if (raw.size.z > raw.size.y * 1.45f && raw.size.z > raw.size.x * 1.15f)
                content.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            Bounds oriented = ComputeBounds(content.gameObject);
            float maxExtent = Mathf.Max(oriented.size.x, Mathf.Max(oriented.size.y, oriented.size.z));
            float scale = maxExtent > 0.0001f ? Mathf.Max(0.001f, targetExtent) / maxExtent : 1f;
            if (minScale > 0f) scale = Mathf.Max(scale, minScale);
            if (maxScale > 0f) scale = Mathf.Min(scale, maxScale);
            content.localScale = Vector3.one * scale;

            Bounds scaled = ComputeBounds(content.gameObject);
            Vector3 shift = new Vector3(
                scaled.center.x - worldPivot.x,
                scaled.min.y - worldPivot.y,
                scaled.center.z - worldPivot.z);
            content.position -= shift;

            if (Mathf.Abs(yawDegrees) > 0.01f)
                rootT.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

            return ComputeBounds(root);
        }

        public static Bounds ComputeBounds(GameObject go)
        {
            if (go == null) return new Bounds(Vector3.zero, Vector3.zero);
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            foreach (Renderer r in renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }
    }
}