using UnityEngine;
using UnityEngine.UI;

namespace NB9.Exhibits
{
    /// <summary>
    /// 头显端世界空间界面（OnGUI 在 VR 立体渲染里不可见，这里用 World Space Canvas 补齐）：
    /// - 展品信息卡：标题 / 名称 / 年代·类别 / 简介 / 免责声明 / 「扳机 放大观察 · B 关闭」按钮提示；
    /// - 准星提示条：对准展品时显示「扳机 查看 · 展品名」；
    /// - 放大观察条：顶部标题 + 底部「右摇杆 左右 / 上下 旋转 · 左摇杆上下 缩放 · 扳机 / B 返回」。
    ///
    /// 三个 Canvas 都挂在主相机下并锁定在视线前方（跟随头部但保持固定距离，避免转头丢界面），
    /// 只在 XR 模式下激活，桌面/编辑器仍走原来的 OnGUI 面板。
    /// 文字统一用打包的 NB9Sans 字体，尺寸按 1 px ≈ 1.1 mm 放大，1.1 m 距离下正文约 2.7 cm 高，Neo3 可读。
    /// </summary>
    public class ExhibitWorldUI : MonoBehaviour
    {
        public static ExhibitWorldUI Instance { get; private set; }

        public Camera view;
        public Museum.Preview.PlayerInputRouter router;
        public ExhibitInfoPanel panel;
        public ExhibitInteractor interactor;
        public ExhibitInspectController inspect;
        public ExhibitDisassemblyController disassembly;
        public Museum.Preview.PanoramaHUD hud;
        public Museum.Preview.DoorInteractor doorInteractor;
        public ExhibitAudioGuide audioGuide;

        const float UiScale = 0.0011f; // 1 px = 1.1 mm
        const float PanelDistance = 1.15f;
        const float InfoWidth = 1040f;
        const float InfoHeight = 620f;

        static readonly Color PanelBack = new Color(0.035f, 0.045f, 0.052f, 0.985f);
        static readonly Color BarBack = new Color(0.02f, 0.025f, 0.03f, 0.62f);
        static readonly Color Amber = new Color(0.92f, 0.62f, 0.22f, 0.96f);
        static readonly Color AmberBright = new Color(0.98f, 0.70f, 0.30f, 1f);
        static readonly Color TextMain = new Color(1f, 0.99f, 0.95f, 0.98f);
        static readonly Color TextSub = new Color(1f, 0.86f, 0.62f, 0.96f);
        static readonly Color TextDim = new Color(0.90f, 0.90f, 0.86f, 0.82f);
        static readonly Color InkDark = new Color(0.10f, 0.08f, 0.05f, 0.96f);
        static readonly Color RowBackNormal = new Color(1f, 1f, 1f, 0.055f);
        static readonly Color InkSoft = new Color(0.10f, 0.08f, 0.05f, 0.78f);

        GameObject root;
        Canvas infoCanvas;
        Text infoEyebrow, infoTitle, infoMeta, infoDesc;
        Text infoNote;
        Text infoAction;
        Canvas promptCanvas;
        Text promptText;
        Canvas inspectTitleCanvas;
        Canvas inspectHintCanvas;
        Text inspectTitle, inspectHint;
        Canvas audioCanvas;
        Text infoAudioStatus, infoAudioPrev, infoAudioCur, infoAudioNext, infoAudioHint;
        Canvas inspectAudioCanvas;
        Text inspectAudioStatus, inspectAudioPrev, inspectAudioCur, inspectAudioNext, inspectAudioHint;

        // T12 头显端拆解标注：世界空间列表 + 相机平面锚点引线
        const int MaxWorldLabels = 6;
        const float LabelCanvasW = 1280f;
        const float LabelCanvasH = 820f;
        Canvas labelCanvas;
        Image[] labelBacks, labelStrips, labelLines, labelDots;
        Text[] labelTexts;

        // 场景导览菜单（头显端替代屏幕底部场景条）与操作反馈 toast
        Canvas menuCanvas;
        Image[] menuRowBacks;
        Text[] menuRowLabels;
        Text[] menuRowTags;
        Text menuHint;
        const int SceneMenuRows = 9;
        bool menuOpen;
        int menuSelected;
        Canvas toastCanvas;
        Text toastText;
        string toastMessage = string.Empty;
        float toastUntil;

        bool built;
        Transform hiddenPlaque;
        Renderer[] hiddenPlaqueRenderers;
        bool[] hiddenPlaqueOriginal;
        const float PlaqueHideDistance = 1.75f;
        bool inspecting;
        bool disassembling;
        bool hasInfo;
        string prompt = string.Empty;
        string pendingInspectName = string.Empty;
        string pendingInspectHint = string.Empty;
        string pendingDisassemblyName = string.Empty;
        ExhibitInfo pendingInfo;
        int pendingVisited;
        Material overlayMat;
        string lastDoorRawPrompt;
        string lastDoorShownPrompt = string.Empty;

        bool IsXrActive
        {
            get { return router != null && router.mode == Museum.Preview.InputMode.XR; }
        }

        void Awake()
        {
            Instance = this;
            ResolveRefs();
        }

        void Start()
        {
            ResolveRefs();
        }

        void ResolveRefs()
        {
            if (view == null) view = Camera.main;
            if (panel == null) panel = FindObjectOfType<ExhibitInfoPanel>();
            if (interactor == null) interactor = FindObjectOfType<ExhibitInteractor>();
            if (inspect == null) inspect = FindObjectOfType<ExhibitInspectController>();
            if (disassembly == null) disassembly = FindObjectOfType<ExhibitDisassemblyController>();
            if (router == null) router = FindObjectOfType<Museum.Preview.PlayerInputRouter>();
            if (hud == null) hud = FindObjectOfType<Museum.Preview.PanoramaHUD>();
            if (doorInteractor == null) doorInteractor = FindObjectOfType<Museum.Preview.DoorInteractor>();
            if (audioGuide == null && panel != null) audioGuide = panel.audioGuide;
            if (audioGuide == null) audioGuide = FindObjectOfType<ExhibitAudioGuide>();
            if (view == null && interactor != null) view = interactor.view;
            if (view == null && inspect != null) view = inspect.view;
        }

        /// <summary>头显端短暂提示（快走开关 / 观察复位 / 传送结果等），由任意脚本静态调用。</summary>
        public static void Toast(string text, float seconds = 1.4f)
        {
            if (Instance != null) Instance.ShowToast(text, seconds);
        }

        // ------------------------------------------------------------------ 对外接口
        public void ShowInfo(ExhibitInfo info, int visitedCount)
        {
            if (info == null) return;
            pendingInfo = info;
            pendingVisited = visitedCount;
            hasInfo = true;
            if (IsXrActive) EnsureBuilt();
            if (infoTitle != null) ApplyInfoTexts(info, visitedCount);
        }

        /// <summary>动态展厅故事文字原地刷新时，若当前正显示该展品信息卡则同步更新文本。</summary>
        public void RefreshInfoText(ExhibitInfo info)
        {
            if (info == null || !hasInfo || pendingInfo != info) return;
            if (IsXrActive) EnsureBuilt();
            if (infoTitle != null) ApplyInfoTexts(info, pendingVisited);
        }

        void ApplyInfoTexts(ExhibitInfo info, int visitedCount)
        {
            string name = string.IsNullOrEmpty(info.displayName) ? info.exhibitId : info.displayName;
            string eyebrow = "EXHIBIT · 展品信息";
            if (info.displayIndex > 0 && info.displayTotal > 0)
            {
                eyebrow = "EXHIBIT " + info.displayIndex.ToString("00") + " / " + info.displayTotal.ToString("00") +
                          "  ·  已看 " + visitedCount + " / " + info.displayTotal;
            }
            infoEyebrow.text = eyebrow;
            infoTitle.text = name;
            string era = info.era ?? string.Empty;
            string cat = info.category ?? string.Empty;
            infoMeta.text = string.IsNullOrEmpty(era) && string.IsNullOrEmpty(cat)
                ? "年代 / 类型未标注"
                : era + (era.Length > 0 && cat.Length > 0 ? "  ·  " : string.Empty) + cat;
            string desc = string.IsNullOrEmpty(info.description) ? "（暂无简介）" : info.description;
            if (info.isExtended)
            {
                if (!string.IsNullOrEmpty(info.license)) desc += "\n许可：" + info.license;
                if (!string.IsNullOrEmpty(info.source)) desc += "\n来源：" + info.source;
                if (!string.IsNullOrEmpty(info.attribution)) desc += "\n署名：" + info.attribution;
            }
            infoDesc.text = desc;
            if (infoNote != null)
            {
                infoNote.text = info.isExtended
                    ? (string.IsNullOrEmpty(info.teachingLabel)
                        ? "提示：特别展资产按许可展示（教学示意/同类器物以展签为准），请遵守许可与署名"
                        : "提示：" + info.teachingLabel + " · 请遵守许可与署名")
                    : "提示：教学示意性复刻，非馆藏真品";
            }
            if (infoAction != null)
            {
                bool canDisassemble = disassembly != null && disassembly.CanDisassemble(info.exhibitId);
                string disKey = disassembly != null && disassembly.HasVariantToggleFor(info.exhibitId)
                    ? "R3  专属动画（2026）" : "R3  结构拆解";
                infoAction.text = canDisassemble
                    ? "扳机  放大观察  ·  " + disKey + "  ·  B  关闭"
                    : "扳机  放大观察  ·  B  关闭";
            }
        }

        public void HideInfo()
        {
            hasInfo = false;
        }

        public void SetPrompt(string text)
        {
            prompt = text ?? string.Empty;
            // 只有文字真的变化才写 Text，避免每帧触发 Canvas 重建
            if (promptText != null && promptText.text != prompt) promptText.text = prompt;
        }

        public void ShowInspect(string displayName)
        {
            pendingInspectName = displayName ?? string.Empty;
            pendingInspectHint = "右摇杆 旋转 · 左摇杆 缩放 · 握持 精细 · A 复位 · R3 自转 · 扳机/B 返回";
            inspecting = true;
            disassembling = false;
            if (IsXrActive) EnsureBuilt();
            string title = "放大观察  ·  " + pendingInspectName;
            if (inspectTitle != null && inspectTitle.text != title) inspectTitle.text = title;
            if (inspectHint != null && inspectHint.text != pendingInspectHint) inspectHint.text = pendingInspectHint;
        }

        /// <summary>头显端放大观察：特别展条目在底部提示条补充许可前置说明（与信息卡署名一致）。</summary>
        public void ShowInspect(ExhibitInfo info)
        {
            if (info == null) { ShowInspect(string.Empty); return; }
            ShowInspect(info.displayName);
            if (!info.isExtended) return;
            string lic = string.IsNullOrEmpty(info.license) ? "按许可展示" : info.license;
            pendingInspectHint = "特别展 · " + lic + " · 右摇杆 旋转/缩放 · A 复位 · 扳机/B 返回";
            if (inspectHint != null && inspectHint.text != pendingInspectHint) inspectHint.text = pendingInspectHint;
        }

        public void HideInspect()
        {
            inspecting = false;
        }

        /// <summary>头显端实时拆解（T12）：复用顶部标题/底部提示条，显示状态与进度。</summary>
        public void ShowDisassembly(string displayName)
        {
            pendingDisassemblyName = displayName ?? string.Empty;
            disassembling = true;
            inspecting = false;
            if (IsXrActive) EnsureBuilt();
            string title = "结构拆解  ·  " + pendingDisassemblyName;
            if (inspectTitle != null && inspectTitle.text != title) inspectTitle.text = title;
        }

        public void HideDisassembly()
        {
            disassembling = false;
        }

        void RefreshDisassemblyBars()
        {
            if (inspectTitle != null)
            {
                string title = "结构拆解  ·  " + pendingDisassemblyName;
                if (inspectTitle.text != title) inspectTitle.text = title;
            }
            if (inspectHint != null && disassembly != null)
            {
                int pct = Mathf.RoundToInt(Mathf.Clamp01(disassembly.ExplodeFactor) * 100f);
                string variantHint = disassembly.HasVariantToggle ? " · ≡ 切换版本" : string.Empty;
                string hint = "R3 播放/暂停 · 右摇杆 左右拖动 · 左摇杆 缩放 · L3 标注" + variantHint +
                              " · A 复位 · B 返回 · " +
                              (disassembly.IsPlaying ? "播放中" : "已暂停") + " " + pct + "%";
                if (inspectHint.text != hint) inspectHint.text = hint;
            }
        }

        // ------------------------------------------------------------ 场景导览菜单
        public bool IsMenuOpen { get { return menuOpen; } }
        /// <summary>R92：信息卡 / 放大 / 拆解 / 场景菜单任一占用视野时，远距阅读卡让位。</summary>
        public bool HasActiveOverlay { get { return hasInfo || inspecting || disassembling || menuOpen; } }

        public void ShowMenu(int selected)
        {
            menuOpen = true;
            menuSelected = Mathf.Max(0, selected);
            if (IsXrActive) EnsureBuilt();
            ApplyMenuSelection();
        }

        public void SetMenuSelection(int selected)
        {
            selected = Mathf.Max(0, selected);
            if (menuSelected == selected) return;
            menuSelected = selected;
            ApplyMenuSelection();
        }

        public void HideMenu()
        {
            menuOpen = false;
        }

        void ApplyMenuSelection()
        {
            if (menuRowBacks == null || hud == null) return;
            int total = hud.HotspotCount;
            int rows = menuRowBacks.Length;
            // R69/R88：固定 9 行滚动窗口（热点现为静态 15 + 动态厅，数量可变）；圆点标签按 2F / DYN / PAV / 1F 区分
            int start = total <= rows ? 0 : Mathf.Clamp(menuSelected - rows / 2, 0, total - rows);
            if (menuHint != null)
            {
                int shown = Mathf.Min(rows, total);
                menuHint.text = "左摇杆 上下选择  ·  扳机 / A 传送  ·  B / ≡ 返回      "
                    + (total <= 0 ? "0 / 0" : (start + 1) + "–" + (start + shown) + " / " + total);
            }
            for (int r = 0; r < rows; r++)
            {
                int idx = start + r;
                bool active = idx >= 0 && idx < total;
                if (menuRowBacks[r] != null && menuRowBacks[r].gameObject.activeSelf != active)
                    menuRowBacks[r].gameObject.SetActive(active);
                if (menuRowLabels != null && menuRowLabels[r] != null)
                {
                    if (menuRowLabels[r].gameObject.activeSelf != active)
                        menuRowLabels[r].gameObject.SetActive(active);
                    if (active)
                    {
                        bool sel = idx == menuSelected;
                        menuRowLabels[r].color = sel ? InkDark : TextMain;
                        string title = hud.HotspotTitle(idx);
                        string line = (idx + 1).ToString("00") + "   " + title;
                        if (menuRowLabels[r].text != line) menuRowLabels[r].text = line;
                    }
                }
                if (menuRowBacks[r] != null)
                    menuRowBacks[r].color = idx == menuSelected ? Amber : RowBackNormal;
                if (menuRowTags != null && menuRowTags[r] != null)
                {
                    if (menuRowTags[r].gameObject.activeSelf != active)
                        menuRowTags[r].gameObject.SetActive(active);
                    if (active)
                    {
                        string tagTitle = hud.HotspotTitle(idx);
                        menuRowTags[r].text = hud.HotspotIsUpper(idx) ? "2F"
                            : (tagTitle.StartsWith("动态厅") ? "DYN" : (tagTitle.StartsWith("北馆") ? "PAV" : "1F"));
                        menuRowTags[r].color = idx == menuSelected ? InkSoft : TextDim;
                    }
                }
            }
        }

        // ------------------------------------------------------------ 短提示 toast
        public void ShowToast(string text, float seconds = 1.4f)
        {
            if (string.IsNullOrEmpty(text)) return;
            // 先确保界面已构建，再写入文字（否则首帧 toast 会丢失文案）
            if (IsXrActive) EnsureBuilt();
            toastMessage = text;
            toastUntil = Time.unscaledTime + Mathf.Max(0.2f, seconds);
            if (toastText != null && toastText.text != toastMessage) toastText.text = toastMessage;
        }

        public bool IsBuilt { get { return built; } }
        public bool IsVisible { get { return root != null && root.activeSelf; } }
        public bool IsToastVisible { get { return toastCanvas != null && toastCanvas.gameObject.activeSelf; } }
        public bool IsMenuVisible { get { return menuCanvas != null && menuCanvas.gameObject.activeSelf; } }
        public int MenuSelected { get { return menuSelected; } }
        public string ToastMessage { get { return toastMessage; } }

        // ------------------------------------------------------------------ 每帧刷新显隐（不再每帧 ResolveRefs 查找对象）
        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            bool xr = router != null && router.mode == Museum.Preview.InputMode.XR;
            if (!xr)
            {
                RestoreHiddenPlaque();
                if (root != null && root.activeSelf) root.SetActive(false);
                return; // 桌面模式不创建、不显示世界空间界面
            }
            EnsureBuilt();
            if (root == null) return;
            if (!root.activeSelf) root.SetActive(true);

            // 展品提示优先；没对准展品时显示门禁提示（把桌面文案“按 E …”换算成头显的“扳机 …”）
            string effectivePrompt = interactor != null ? interactor.Prompt : (prompt ?? string.Empty);
            if (string.IsNullOrEmpty(effectivePrompt) && doorInteractor != null)
            {
                string raw = doorInteractor.Prompt ?? string.Empty;
                if (raw != lastDoorRawPrompt)
                {
                    lastDoorRawPrompt = raw;
                    lastDoorShownPrompt = raw.Length > 0 ? raw.Replace("按 E ", "扳机 ") : string.Empty;
                }
                effectivePrompt = lastDoorShownPrompt;
            }
            if (promptText != null && !string.IsNullOrEmpty(effectivePrompt) && promptText.text != effectivePrompt)
                promptText.text = effectivePrompt;

            bool showInfo = hasInfo && !inspecting && !disassembling && !menuOpen;
            bool showPrompt = !inspecting && !disassembling && !menuOpen && !hasInfo && !string.IsNullOrEmpty(effectivePrompt);
            SetCanvasActive(infoCanvas, showInfo);
            SetCanvasActive(promptCanvas, showPrompt);
            // R91：走近展台（<=1.75m）时临时隐藏该展品铭牌，避免准星提示条压住铭牌文字；离开/提示消失即恢复
            UpdatePlaqueSuppression(showPrompt);
            bool showInspectBars = inspecting || disassembling;
            SetCanvasActive(inspectTitleCanvas, showInspectBars);
            SetCanvasActive(inspectHintCanvas, showInspectBars);
            if (inspecting)
            {
                if (inspectTitle != null)
                {
                    string title = "放大观察  ·  " + pendingInspectName;
                    if (inspectTitle.text != title) inspectTitle.text = title;
                }
                if (inspectHint != null && !string.IsNullOrEmpty(pendingInspectHint) && inspectHint.text != pendingInspectHint)
                    inspectHint.text = pendingInspectHint;
            }
            if (disassembling) RefreshDisassemblyBars();
            SetCanvasActive(labelCanvas, disassembling);
            if (disassembling) RefreshDisassemblyLabels();
            bool audioVisible = audioGuide != null && audioGuide.IsAttached && audioGuide.HasEntry;
            bool showInfoAudio = audioVisible && hasInfo && !inspecting && !disassembling && !menuOpen;
            bool showInspectAudio = audioVisible && inspecting && !menuOpen;
            SetCanvasActive(audioCanvas, showInfoAudio);
            SetCanvasActive(inspectAudioCanvas, showInspectAudio);
            if (showInfoAudio) RefreshAudioTexts(infoAudioStatus, infoAudioPrev, infoAudioCur, infoAudioNext, infoAudioHint);
            if (showInspectAudio) RefreshAudioTexts(inspectAudioStatus, inspectAudioPrev, inspectAudioCur, inspectAudioNext, inspectAudioHint);
            SetCanvasActive(menuCanvas, menuOpen && !inspecting && !disassembling);
            bool showToast = Time.unscaledTime < toastUntil && !string.IsNullOrEmpty(toastMessage);
            if (showToast && toastText != null && toastText.text != toastMessage) toastText.text = toastMessage;
            SetCanvasActive(toastCanvas, showToast);
        }

        void UpdatePlaqueSuppression(bool showPrompt)
        {
            Transform want = null;
            if (showPrompt && interactor != null && interactor.Current != null && view != null)
            {
                float d = DistanceToExhibit(interactor.Current, view.transform.position);
                if (d <= PlaqueHideDistance) want = FindPlaque(interactor.Current.transform);
            }
            if (want == hiddenPlaque) return;
            RestoreHiddenPlaque();
            if (want == null) return;
            Renderer[] rends = want.GetComponentsInChildren<Renderer>(true);
            if (rends == null || rends.Length == 0) return;
            hiddenPlaque = want;
            hiddenPlaqueRenderers = rends;
            hiddenPlaqueOriginal = new bool[rends.Length];
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null) continue;
                hiddenPlaqueOriginal[i] = r.enabled;
                if (r.enabled) r.enabled = false;
            }
        }

        void RestoreHiddenPlaque()
        {
            if (hiddenPlaqueRenderers != null && hiddenPlaqueOriginal != null)
            {
                for (int i = 0; i < hiddenPlaqueRenderers.Length; i++)
                {
                    Renderer r = hiddenPlaqueRenderers[i];
                    if (r != null && i < hiddenPlaqueOriginal.Length && hiddenPlaqueOriginal[i]) r.enabled = true;
                }
            }
            hiddenPlaque = null;
            hiddenPlaqueRenderers = null;
            hiddenPlaqueOriginal = null;
        }

        static Transform FindPlaque(Transform exhibitRoot)
        {
            if (exhibitRoot == null) return null;
            Transform direct = exhibitRoot.Find("Plaque");
            if (direct != null) return direct;
            Transform[] all = exhibitRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && string.Equals(all[i].name, "Plaque", System.StringComparison.OrdinalIgnoreCase)) return all[i];
            // R91：主展品模型与展台/铭牌外壳是并列节点（Exhibit_<id> 与 ExhibitShell_<id>）。
            // 必须按展品 id 找自己的外壳，禁止遍历整个父级（之前会误拿第一件展品的 Plaque，
            // 隐藏错铭牌，当前展品的铭牌仍露在提示条后面）。
            string rootName = exhibitRoot.name ?? string.Empty;
            string id = rootName.StartsWith("Exhibit_", System.StringComparison.Ordinal)
                ? rootName.Substring("Exhibit_".Length) : string.Empty;
            Transform p = exhibitRoot.parent;
            for (int depth = 0; depth < 3 && p != null; depth++, p = p.parent)
            {
                direct = p.Find("Plaque");
                if (direct != null) return direct;
                if (id.Length == 0) continue;
                string shellName = "ExhibitShell_" + id;
                Transform[] nodes = p.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < nodes.Length; i++)
                {
                    Transform n = nodes[i];
                    if (n == null || !string.Equals(n.name, shellName, System.StringComparison.Ordinal)) continue;
                    Transform pl = n.Find("Plaque");
                    if (pl != null) return pl;
                    for (int c = 0; c < n.childCount; c++)
                    {
                        Transform ch = n.GetChild(c);
                        if (ch != null && string.Equals(ch.name, "Plaque", System.StringComparison.OrdinalIgnoreCase)) return ch;
                    }
                }
            }
            return null;
        }

        static float DistanceToExhibit(ExhibitInfo info, Vector3 eye)
        {
            if (info == null) return float.MaxValue;
            float best = float.MaxValue;
            Collider[] cols = info.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                Collider c = cols[i];
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                Vector3 cp = c.bounds.ClosestPoint(eye);
                float d = Vector3.Distance(eye, cp);
                if (d < best) best = d;
            }
            if (best < float.MaxValue) return best;
            Renderer[] rends = info.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                string n = r.gameObject.name ?? string.Empty;
                if (n.IndexOf("Plaque", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                Vector3 cp = r.bounds.ClosestPoint(eye);
                float d = Vector3.Distance(eye, cp);
                if (d < best) best = d;
            }
            return best;
        }

        static void SetCanvasActive(Canvas canvas, bool active)
        {
            if (canvas != null && canvas.gameObject.activeSelf != active) canvas.gameObject.SetActive(active);
        }

        // ------------------------------------------------------------------ 构建
        void EnsureBuilt()
        {
            if (built) return;
            if (view == null) ResolveRefs();
            if (view == null) return;
            built = true;

            Shader overlayShader = Resources.Load<Shader>("Shaders/ExhibitOverlayUI");
            if (overlayShader == null) overlayShader = Shader.Find("NB9/OverlayUI");
            if (overlayShader != null)
            {
                overlayMat = new Material(overlayShader);
                overlayMat.hideFlags = HideFlags.HideAndDontSave;
            }

            root = new GameObject("_ExhibitWorldUI");
            root.transform.SetParent(view.transform, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            BuildInfo();
            BuildPrompt();
            BuildInspect();
            BuildAudio();
            BuildDisassemblyLabels();
            BuildMenu();
            BuildToast();

            // 初始全部收起，由 LateUpdate 按状态与模式显隐
            infoCanvas.gameObject.SetActive(false);
            promptCanvas.gameObject.SetActive(false);
            inspectTitleCanvas.gameObject.SetActive(false);
            inspectHintCanvas.gameObject.SetActive(false);
            if (audioCanvas != null) audioCanvas.gameObject.SetActive(false);
            if (inspectAudioCanvas != null) inspectAudioCanvas.gameObject.SetActive(false);
            if (labelCanvas != null) labelCanvas.gameObject.SetActive(false);
            if (menuCanvas != null) menuCanvas.gameObject.SetActive(false);
            if (toastCanvas != null) toastCanvas.gameObject.SetActive(false);
            root.SetActive(IsXrActive);
            if (hasInfo && pendingInfo != null) ApplyInfoTexts(pendingInfo, pendingVisited);
            if (inspecting && inspectTitle != null) inspectTitle.text = "放大观察  ·  " + pendingInspectName;
            Nb9Log.V("[Exhibit] 世界空间界面已创建（头显端：信息卡 / 提示条 / 放大观察条）");
        }

        Canvas CreateCanvas(string name, float width, float height, Vector3 localPos, int sortingOrder)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(root.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, height);
            rt.localPosition = localPos;
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one * UiScale;
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = view;
            canvas.sortingOrder = sortingOrder;
            return canvas;
        }

        static RectTransform AddRect(Transform parent, string name, float x, float y, float width, float height)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(width, height);
            rt.localScale = Vector3.one;
            return rt;
        }

        Image AddImage(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            RectTransform rt = AddRect(parent, name, x, y, width, height);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            if (overlayMat != null) img.material = overlayMat;
            return img;
        }

        Text AddText(Transform parent, string name, float x, float y, float width, float height,
            int fontSize, Color color, TextAnchor alignment, bool bestFit = false, int minSize = 14, int maxSize = 40)
        {
            RectTransform rt = AddRect(parent, name, x, y, width, height);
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
            text.lineSpacing = 1.12f;
            if (bestFit)
            {
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = minSize;
                text.resizeTextMaxSize = maxSize;
            }
            return text;
        }

        void BuildInfo()
        {
            // 信息卡：统一左右留白 56px，顶行 / 标题 / 标签 / 正文 / 提示 / 主操作条沿同一网格对齐
            infoCanvas = CreateCanvas("InfoCanvas", InfoWidth, InfoHeight,
                new Vector3(0f, -0.02f, PanelDistance), 20);
            Transform t = infoCanvas.transform;
            const float padX = 56f;
            float contentW = InfoWidth - padX * 2f; // 928

            AddImage(t, "Back", 0f, 0f, InfoWidth, InfoHeight, PanelBack);
            AddImage(t, "TopLine", 0f, 0f, InfoWidth, 2f, new Color(1f, 1f, 1f, 0.12f));
            AddImage(t, "AccentBar", 0f, 0f, 8f, InfoHeight, Amber);

            infoEyebrow = AddText(t, "Eyebrow", padX, 26f, 700f, 34f, 22, Amber, TextAnchor.MiddleLeft);
            Text closeHint = AddText(t, "CloseHint", padX + contentW - 240f, 26f, 240f, 34f, 21, TextDim, TextAnchor.MiddleRight);
            closeHint.text = "B  关闭";

            infoTitle = AddText(t, "Title", padX, 62f, contentW, 92f, 46, TextMain, TextAnchor.MiddleLeft, true, 26, 46);
            infoMeta = AddText(t, "Meta", padX, 162f, contentW, 36f, 25, TextSub, TextAnchor.MiddleLeft);

            AddImage(t, "Divider1", padX, 212f, contentW, 2f, new Color(1f, 1f, 1f, 0.14f));
            AddImage(t, "LabelTick", padX, 234f, 4f, 20f, Amber);
            Text label = AddText(t, "Label", padX + 14f, 230f, 240f, 30f, 20, TextDim, TextAnchor.MiddleLeft);
            label.text = "简介";

            infoDesc = AddText(t, "Desc", padX, 268f, contentW, 166f, 25, new Color(1f, 1f, 1f, 0.92f),
                TextAnchor.UpperLeft, true, 14, 25);
            infoDesc.lineSpacing = 1.14f;

            AddImage(t, "Divider2", padX, 452f, contentW, 2f, new Color(1f, 1f, 1f, 0.10f));
            infoNote = AddText(t, "Note", padX, 468f, contentW, 36f, 21, TextSub, TextAnchor.MiddleLeft);
            infoNote.text = "提示：教学示意性复刻，非馆藏真品";

            AddImage(t, "ActionBack", padX, 520f, contentW, 62f, Amber);
            infoAction = AddText(t, "Action", padX, 520f, contentW, 62f, 27, InkDark, TextAnchor.MiddleCenter);
            infoAction.text = "扳机  放大观察    ·    B  关闭";
        }

        void BuildPrompt()
        {
            // 准星下方提示条：与观察提示条同高（76px）、同留白（26px）；放在视野下方约 21°，
            // 避开视野中央的展台铭牌
            promptCanvas = CreateCanvas("PromptCanvas", 760f, 68f,
                new Vector3(0f, -0.44f, 1.08f), 30);
            Transform t = promptCanvas.transform;
            AddImage(t, "Back", 0f, 0f, 760f, 68f, new Color(0f, 0f, 0f, 0.58f));
            AddImage(t, "TopLine", 0f, 0f, 760f, 1.5f, new Color(1f, 0.90f, 0.72f, 0.22f));
            AddImage(t, "BottomLine", 0f, 66.5f, 760f, 1.5f, new Color(1f, 0.90f, 0.72f, 0.16f));
            AddImage(t, "AccentBar", 0f, 0f, 7f, 68f, Amber);
            promptText = AddText(t, "PromptText", 26f, 0f, 708f, 68f, 28, TextMain, TextAnchor.MiddleCenter);
            promptText.text = prompt;
        }

        void BuildInspect()
        {
            // 顶部标题条与底部操作提示条分两个 Canvas，分别贴在视野上下；统一 76px 条高与 26px 内边距
            inspectTitleCanvas = CreateCanvas("InspectTitleCanvas", 960f, 76f,
                new Vector3(0f, 0.33f, 1.1f), 26);
            Transform top = inspectTitleCanvas.transform;
            AddImage(top, "Back", 0f, 0f, 960f, 76f, BarBack);
            AddImage(top, "TopLine", 0f, 0f, 960f, 1.5f, new Color(1f, 0.90f, 0.72f, 0.22f));
            AddImage(top, "BottomLine", 0f, 74.5f, 960f, 1.5f, new Color(1f, 0.90f, 0.72f, 0.16f));
            AddImage(top, "AccentBar", 0f, 0f, 7f, 76f, Amber);
            inspectTitle = AddText(top, "Title", 26f, 0f, 908f, 76f, 30, TextMain, TextAnchor.MiddleCenter);
            inspectTitle.text = "放大观察";

            inspectHintCanvas = CreateCanvas("InspectHintCanvas", 1120f, 68f,
                new Vector3(0f, -0.43f, 1.18f), 26);
            Transform bottom = inspectHintCanvas.transform;
            AddImage(bottom, "Back", 0f, 0f, 1120f, 68f, BarBack);
            AddImage(bottom, "TopLine", 0f, 0f, 1120f, 1.5f, new Color(1f, 0.90f, 0.72f, 0.22f));
            AddImage(bottom, "BottomLine", 0f, 66.5f, 1120f, 1.5f, new Color(1f, 0.90f, 0.72f, 0.16f));
            AddImage(bottom, "AccentBar", 0f, 0f, 7f, 68f, Amber);
            inspectHint = AddText(bottom, "Hint", 26f, 0f, 1068f, 68f, 22, TextMain, TextAnchor.MiddleCenter);
            inspectHint.text = "右摇杆 旋转 · 左摇杆 缩放 · 握持 精细 · A 复位 · R3 自转 · 扳机/B 返回";
        }

        void BuildAudio()
        {
            // E-4：信息卡下方 + 放大观察下方的世界空间语音导览条（状态 / 上下文高亮字幕 / 边界与操作提示）
            audioCanvas = CreateCanvas("AudioCanvas", 1040f, 250f, new Vector3(0f, -0.47f, 1.12f), 22);
            Transform t = audioCanvas.transform;
            AddImage(t, "Back", 0f, 0f, 1040f, 250f, new Color(0.035f, 0.045f, 0.052f, 0.97f));
            AddImage(t, "TopLine", 0f, 0f, 1040f, 2f, new Color(1f, 1f, 1f, 0.12f));
            AddImage(t, "AccentBar", 0f, 0f, 8f, 250f, Amber);
            infoAudioStatus = AddText(t, "Status", 56f, 10f, 928f, 30f, 22, Amber, TextAnchor.MiddleLeft);
            infoAudioPrev = AddText(t, "Prev", 56f, 42f, 928f, 32f, 20, new Color(1f, 1f, 1f, 0.52f), TextAnchor.MiddleLeft);
            infoAudioCur = AddText(t, "Cur", 56f, 74f, 928f, 78f, 24, new Color(1f, 0.86f, 0.62f, 1f), TextAnchor.UpperLeft, true, 17, 24);
            infoAudioNext = AddText(t, "Next", 56f, 154f, 928f, 32f, 20, new Color(1f, 1f, 1f, 0.52f), TextAnchor.MiddleLeft);
            infoAudioHint = AddText(t, "Hint", 56f, 200f, 928f, 34f, 20, TextSub, TextAnchor.MiddleLeft);

            inspectAudioCanvas = CreateCanvas("InspectAudioCanvas", 1040f, 220f, new Vector3(0f, -0.17f, 1.05f), 27);
            Transform ti = inspectAudioCanvas.transform;
            AddImage(ti, "Back", 0f, 0f, 1040f, 220f, new Color(0.035f, 0.045f, 0.052f, 0.97f));
            AddImage(ti, "TopLine", 0f, 0f, 1040f, 2f, new Color(1f, 1f, 1f, 0.12f));
            AddImage(ti, "AccentBar", 0f, 0f, 8f, 220f, Amber);
            inspectAudioStatus = AddText(ti, "Status", 56f, 8f, 928f, 28f, 20, Amber, TextAnchor.MiddleLeft);
            inspectAudioPrev = AddText(ti, "Prev", 56f, 38f, 928f, 28f, 18, new Color(1f, 1f, 1f, 0.52f), TextAnchor.MiddleLeft);
            inspectAudioCur = AddText(ti, "Cur", 56f, 68f, 928f, 68f, 22, new Color(1f, 0.86f, 0.62f, 1f), TextAnchor.UpperLeft, true, 16, 22);
            inspectAudioNext = AddText(ti, "Next", 56f, 138f, 928f, 28f, 18, new Color(1f, 1f, 1f, 0.52f), TextAnchor.MiddleLeft);
            inspectAudioHint = AddText(ti, "Hint", 56f, 170f, 928f, 34f, 18, TextSub, TextAnchor.MiddleLeft);
        }

        static string ShortenAudioLine(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (text.Length <= maxChars) return text;
            return text.Substring(0, maxChars - 1) + "…";
        }

        void RefreshAudioTexts(Text status, Text prev, Text cur, Text next, Text hint)
        {
            if (audioGuide == null) return;
            string st = audioGuide.StatusText;
            if (status != null && status.text != st) status.text = st;
            string p = ShortenAudioLine(audioGuide.SubtitlePrev, 44);
            if (prev != null && prev.text != p) prev.text = p;
            string c = audioGuide.SubtitleCurrent;
            if (audioGuide.HasError && string.IsNullOrEmpty(c)) c = "音频不可用，可继续查看 3D 与文字资料";
            else if (audioGuide.IsLoading && string.IsNullOrEmpty(c)) c = "正在加载语音…";
            if (cur != null && cur.text != c) cur.text = c;
            string n = ShortenAudioLine(audioGuide.SubtitleNext, 44);
            if (next != null && next.text != n) next.text = n;
            string h = (audioGuide.FactLine + "  ·  " + audioGuide.ControlHint).Trim();
            if (hint != null && hint.text != h) hint.text = h;
        }

        void BuildDisassemblyLabels()
        {
            // 拆解标注层：左侧为标注卡列表，右侧用引线连到展品部件在相机平面的投影点
            labelCanvas = CreateCanvas("DisassemblyLabelCanvas", LabelCanvasW, LabelCanvasH,
                new Vector3(0f, 0f, 1.35f), 23);
            Transform t = labelCanvas.transform;
            labelBacks = new Image[MaxWorldLabels];
            labelStrips = new Image[MaxWorldLabels];
            labelLines = new Image[MaxWorldLabels];
            labelDots = new Image[MaxWorldLabels];
            labelTexts = new Text[MaxWorldLabels];
            for (int i = 0; i < MaxWorldLabels; i++)
            {
                float y = 108f + i * 68f;
                labelBacks[i] = AddImage(t, "LabelBack" + i, 20f, y, 540f, 58f, new Color(0.03f, 0.04f, 0.05f, 0.94f));
                labelStrips[i] = AddImage(t, "LabelStrip" + i, 20f, y, 7f, 58f, Amber);
                labelTexts[i] = AddText(t, "LabelText" + i, 40f, y, 512f, 58f, 26, TextMain,
                    TextAnchor.MiddleLeft, true, 16, 26);
                labelTexts[i].fontStyle = FontStyle.Bold;
                labelLines[i] = AddImage(t, "LabelLine" + i, 0f, 0f, 1f, 5f, new Color(1f, 0.76f, 0.16f, 0.98f));
                labelDots[i] = AddImage(t, "LabelDot" + i, 0f, 0f, 14f, 14f, new Color(1f, 0.76f, 0f, 1f));
                SetLabelRowActive(i, false);
            }
        }

        void SetLabelRowActive(int i, bool active)
        {
            if (labelBacks[i] != null && labelBacks[i].gameObject.activeSelf != active) labelBacks[i].gameObject.SetActive(active);
            if (labelStrips[i] != null && labelStrips[i].gameObject.activeSelf != active) labelStrips[i].gameObject.SetActive(active);
            if (labelTexts[i] != null && labelTexts[i].gameObject.activeSelf != active) labelTexts[i].gameObject.SetActive(active);
            if (labelLines[i] != null && labelLines[i].gameObject.activeSelf != active) labelLines[i].gameObject.SetActive(active);
            if (labelDots[i] != null && labelDots[i].gameObject.activeSelf != active) labelDots[i].gameObject.SetActive(active);
        }

        void RefreshDisassemblyLabels()
        {
            if (labelCanvas == null || view == null) return;
            int row = 0;
            for (int i = 0; i < MaxWorldLabels; i++)
            {
                string text;
                Vector3 world;
                if (disassembly == null || !disassembly.TryGetVisibleLabel(i, out text, out world))
                {
                    SetLabelRowActive(i, false);
                    continue;
                }
                Vector3 pCam = view.transform.InverseTransformPoint(world);
                if (pCam.z <= 0.05f)
                {
                    SetLabelRowActive(i, false);
                    continue;
                }
                SetLabelRowActive(i, true);
                float y = 108f + row * 68f;
                labelBacks[i].rectTransform.anchoredPosition = new Vector2(20f, -y);
                labelStrips[i].rectTransform.anchoredPosition = new Vector2(20f, -y);
                labelTexts[i].rectTransform.anchoredPosition = new Vector2(40f, -y);
                if (labelTexts[i].text != text) labelTexts[i].text = text;

                // 把锚点透视投影到标注 Canvas 所在平面（相机前方 1.35 m），换算为 Canvas 像素
                float k = 1.35f / pCam.z;
                float ax = LabelCanvasW * 0.5f + pCam.x * k / UiScale;
                float ay = LabelCanvasH * 0.5f - pCam.y * k / UiScale;
                ax = Mathf.Clamp(ax, 8f, LabelCanvasW - 8f);
                ay = Mathf.Clamp(ay, 8f, LabelCanvasH - 8f);
                float fromX = 566f;
                float fromY = y + 29f;
                Vector2 d = new Vector2(ax - fromX, ay - fromY);
                float len = d.magnitude;
                RectTransform lrt = labelLines[i].rectTransform;
                lrt.anchoredPosition = new Vector2(fromX, -fromY);
                lrt.sizeDelta = new Vector2(Mathf.Max(1f, len), 5f);
                lrt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg);
                labelDots[i].rectTransform.anchoredPosition = new Vector2(ax - 7f, -(ay - 7f));
                row++;
            }
        }

        void BuildMenu()
        {
            // 场景导览菜单（头显端替代桌面底部场景条）：列表 + 选中高亮，供世界空间里直接传送
            const float w = 900f;
            const float h = 736f;
            // R88：固定创建 9 行滚动窗口（之前按 HotspotCount 建行，热点超过 9 个时面板会溢出/被裁切）
            int n = SceneMenuRows;
            menuCanvas = CreateCanvas("SceneMenuCanvas", w, h, new Vector3(0f, -0.03f, 1.35f), 24);
            Transform t = menuCanvas.transform;

            AddImage(t, "Back", 0f, 0f, w, h, PanelBack);
            AddImage(t, "TopLine", 0f, 0f, w, 2f, new Color(1f, 1f, 1f, 0.12f));
            AddImage(t, "AccentBar", 0f, 0f, 8f, h, Amber);

            const float padX = 56f;
            float contentW = w - padX * 2f;
            Text eyebrow = AddText(t, "Eyebrow", padX, 28f, contentW, 28f, 20, Amber, TextAnchor.MiddleLeft);
            eyebrow.text = "PAUSED  ·  暂停 / 场景导览";
            Text title = AddText(t, "Title", padX, 58f, contentW, 52f, 38, TextMain, TextAnchor.MiddleLeft);
            title.text = "选择传送地点";
            Text hint = AddText(t, "Hint", padX, 118f, contentW, 30f, 20, TextSub, TextAnchor.MiddleLeft);
            hint.text = "左摇杆 上下选择  ·  扳机 / A 传送  ·  L3 定位当前  ·  B / ≡ 返回";
            menuHint = hint;
            AddImage(t, "Divider", padX, 160f, contentW, 2f, new Color(1f, 1f, 1f, 0.13f));

            const float rowH = 54f;
            const float rowGap = 6f;
            float rowY = 178f;
            menuRowBacks = new Image[n];
            menuRowLabels = new Text[n];
            menuRowTags = new Text[n];
            for (int i = 0; i < n; i++)
            {
                float y = rowY + i * (rowH + rowGap);
                menuRowBacks[i] = AddImage(t, "RowBack" + i, padX, y, contentW, rowH, RowBackNormal);
                menuRowLabels[i] = AddText(t, "RowLabel" + i, padX + 24f, y, contentW - 120f, rowH, 27, TextMain, TextAnchor.MiddleLeft);
                menuRowTags[i] = AddText(t, "RowTag" + i, padX + contentW - 76f, y, 56f, rowH, 20, TextDim, TextAnchor.MiddleRight);
                string floorTag = (hud != null && hud.HotspotIsUpper(i)) ? "2F" : "1F";
                menuRowTags[i].text = floorTag;
            }
            ApplyMenuSelection();
        }

        void BuildToast()
        {
            // 短提示条：放在视野下方、提示条上方之间（不遮挡展品中心与底部观察提示）
            toastCanvas = CreateCanvas("ToastCanvas", 720f, 60f, new Vector3(0f, 0.24f, 1.05f), 32);
            Transform t = toastCanvas.transform;
            AddImage(t, "Back", 0f, 0f, 720f, 60f, new Color(0.02f, 0.025f, 0.03f, 0.72f));
            AddImage(t, "TopLine", 0f, 0f, 720f, 1.5f, new Color(1f, 0.90f, 0.72f, 0.24f));
            AddImage(t, "BottomLine", 0f, 58.5f, 720f, 1.5f, new Color(1f, 0.90f, 0.72f, 0.16f));
            AddImage(t, "AccentBar", 0f, 0f, 6f, 60f, Amber);
            toastText = AddText(t, "ToastText", 20f, 0f, 680f, 60f, 26, TextMain, TextAnchor.MiddleCenter);
            toastText.text = string.Empty;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (root != null) Destroy(root);
            if (overlayMat != null) Destroy(overlayMat);
        }
    }
}
