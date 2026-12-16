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
        public Camera view;
        public Museum.Preview.PlayerInputRouter router;
        public ExhibitInfoPanel panel;
        public ExhibitInteractor interactor;
        public ExhibitInspectController inspect;

        const float UiScale = 0.0011f; // 1 px = 1.1 mm
        const float PanelDistance = 1.15f;
        const float InfoWidth = 1040f;
        const float InfoHeight = 620f;

        static readonly Color PanelBack = new Color(0.035f, 0.045f, 0.052f, 0.94f);
        static readonly Color BarBack = new Color(0.02f, 0.025f, 0.03f, 0.62f);
        static readonly Color Amber = new Color(0.92f, 0.62f, 0.22f, 0.96f);
        static readonly Color AmberBright = new Color(0.98f, 0.70f, 0.30f, 1f);
        static readonly Color TextMain = new Color(1f, 0.99f, 0.95f, 0.98f);
        static readonly Color TextSub = new Color(1f, 0.86f, 0.62f, 0.96f);
        static readonly Color TextDim = new Color(0.90f, 0.90f, 0.86f, 0.82f);
        static readonly Color InkDark = new Color(0.10f, 0.08f, 0.05f, 0.96f);

        GameObject root;
        Canvas infoCanvas;
        Text infoEyebrow, infoTitle, infoMeta, infoDesc;
        Canvas promptCanvas;
        Text promptText;
        Canvas inspectTitleCanvas;
        Canvas inspectHintCanvas;
        Text inspectTitle, inspectHint;

        bool built;
        bool inspecting;
        bool hasInfo;
        string prompt = string.Empty;
        string pendingInspectName = string.Empty;
        ExhibitInfo pendingInfo;
        int pendingVisited;
        Material overlayMat;

        bool IsXrActive
        {
            get { return router != null && router.mode == Museum.Preview.InputMode.XR; }
        }

        void Awake()
        {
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
            if (router == null) router = FindObjectOfType<Museum.Preview.PlayerInputRouter>();
            if (view == null && interactor != null) view = interactor.view;
            if (view == null && inspect != null) view = inspect.view;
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
            infoDesc.text = string.IsNullOrEmpty(info.description) ? "（暂无简介）" : info.description;
        }

        public void HideInfo()
        {
            hasInfo = false;
        }

        public void SetPrompt(string text)
        {
            prompt = text ?? string.Empty;
            if (promptText != null) promptText.text = prompt;
        }

        public void ShowInspect(string displayName)
        {
            pendingInspectName = displayName ?? string.Empty;
            inspecting = true;
            if (IsXrActive) EnsureBuilt();
            if (inspectTitle != null) inspectTitle.text = "放大观察  ·  " + pendingInspectName;
        }

        public void HideInspect()
        {
            inspecting = false;
        }

        public bool IsBuilt { get { return built; } }
        public bool IsVisible { get { return root != null && root.activeSelf; } }

        // ------------------------------------------------------------------ 每帧刷新显隐
        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            ResolveRefs();
            bool xr = router != null && router.mode == Museum.Preview.InputMode.XR;
            if (!xr)
            {
                if (root != null && root.activeSelf) root.SetActive(false);
                return; // 桌面模式不创建、不显示世界空间界面
            }
            EnsureBuilt();
            if (root == null) return;
            if (!root.activeSelf) root.SetActive(true);

            bool showInfo = hasInfo && !inspecting;
            bool showPrompt = !inspecting && !hasInfo && !string.IsNullOrEmpty(prompt);
            SetCanvasActive(infoCanvas, showInfo);
            SetCanvasActive(promptCanvas, showPrompt);
            SetCanvasActive(inspectTitleCanvas, inspecting);
            SetCanvasActive(inspectHintCanvas, inspecting);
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

            // 初始全部收起，由 LateUpdate 按状态与模式显隐
            infoCanvas.gameObject.SetActive(false);
            promptCanvas.gameObject.SetActive(false);
            inspectTitleCanvas.gameObject.SetActive(false);
            inspectHintCanvas.gameObject.SetActive(false);
            root.SetActive(IsXrActive);
            if (hasInfo && pendingInfo != null) ApplyInfoTexts(pendingInfo, pendingVisited);
            if (inspecting && inspectTitle != null) inspectTitle.text = "放大观察  ·  " + pendingInspectName;
            Debug.Log("[Exhibit] 世界空间界面已创建（头显端：信息卡 / 提示条 / 放大观察条）");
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
            infoCanvas = CreateCanvas("InfoCanvas", InfoWidth, InfoHeight,
                new Vector3(0f, -0.02f, PanelDistance), 20);
            Transform t = infoCanvas.transform;

            AddImage(t, "Back", 0f, 0f, InfoWidth, InfoHeight, PanelBack);
            AddImage(t, "AccentBar", 0f, 0f, 8f, InfoHeight, Amber);

            infoEyebrow = AddText(t, "Eyebrow", 42f, 26f, 720f, 34f, 22, Amber, TextAnchor.MiddleLeft);
            Text closeHint = AddText(t, "CloseHint", 760f, 26f, 238f, 34f, 21, TextDim, TextAnchor.MiddleRight);
            closeHint.text = "B  关闭";

            infoTitle = AddText(t, "Title", 42f, 66f, 956f, 96f, 46, TextMain, TextAnchor.MiddleLeft, true, 26, 46);
            infoMeta = AddText(t, "Meta", 42f, 166f, 956f, 36f, 25, TextSub, TextAnchor.MiddleLeft);

            AddImage(t, "Divider1", 42f, 214f, 956f, 2f, new Color(1f, 1f, 1f, 0.14f));
            Text label = AddText(t, "Label", 42f, 232f, 200f, 30f, 20, TextDim, TextAnchor.MiddleLeft);
            label.text = "简介";

            infoDesc = AddText(t, "Desc", 42f, 270f, 956f, 172f, 25, new Color(1f, 1f, 1f, 0.92f),
                TextAnchor.UpperLeft, true, 17, 25);
            infoDesc.lineSpacing = 1.18f;

            AddImage(t, "Divider2", 42f, 454f, 956f, 2f, new Color(1f, 1f, 1f, 0.10f));
            Text note = AddText(t, "Note", 42f, 470f, 956f, 34f, 21, TextSub, TextAnchor.MiddleLeft);
            note.text = "提示：教学示意性复刻，非馆藏真品";

            AddImage(t, "ActionBack", 42f, 524f, 956f, 62f, Amber);
            Text action = AddText(t, "Action", 42f, 524f, 956f, 62f, 27, InkDark, TextAnchor.MiddleCenter);
            action.text = "扳机  放大观察    ·    B  关闭";
        }

        void BuildPrompt()
        {
            promptCanvas = CreateCanvas("PromptCanvas", 820f, 86f,
                new Vector3(0f, -0.27f, 1.05f), 30);
            Transform t = promptCanvas.transform;
            AddImage(t, "Back", 0f, 0f, 820f, 86f, new Color(0f, 0f, 0f, 0.58f));
            AddImage(t, "AccentBar", 0f, 0f, 8f, 86f, Amber);
            promptText = AddText(t, "PromptText", 24f, 0f, 780f, 86f, 31, TextMain, TextAnchor.MiddleCenter);
            promptText.text = prompt;
        }

        void BuildInspect()
        {
            // 顶部标题条与底部操作提示条分两个 Canvas，分别贴在视野上下
            inspectTitleCanvas = CreateCanvas("InspectTitleCanvas", 980f, 80f,
                new Vector3(0f, 0.31f, 1.1f), 26);
            Transform top = inspectTitleCanvas.transform;
            AddImage(top, "Back", 0f, 0f, 980f, 80f, BarBack);
            AddImage(top, "AccentBar", 0f, 0f, 7f, 80f, Amber);
            inspectTitle = AddText(top, "Title", 24f, 0f, 932f, 80f, 31, TextMain, TextAnchor.MiddleCenter);
            inspectTitle.text = "放大观察";

            inspectHintCanvas = CreateCanvas("InspectHintCanvas", 1180f, 82f,
                new Vector3(0f, -0.30f, 1.15f), 26);
            Transform bottom = inspectHintCanvas.transform;
            AddImage(bottom, "Back", 0f, 0f, 1180f, 82f, BarBack);
            inspectHint = AddText(bottom, "Hint", 20f, 0f, 1140f, 82f, 25, TextMain, TextAnchor.MiddleCenter);
            inspectHint.text = "右摇杆  左右 / 上下旋转   ·   左摇杆上下  缩放   ·   扳机 / B  返回";
        }

        void OnDestroy()
        {
            if (root != null) Destroy(root);
            if (overlayMat != null) Destroy(overlayMat);
        }
    }
}
