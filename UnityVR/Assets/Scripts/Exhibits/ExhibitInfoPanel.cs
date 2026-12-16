using System.Collections.Generic;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// T7：展品信息面板（OnGUI，沿用 PanoramaHUD 的视觉风格：
    /// 深色半透明卡片 + 细边框 + 琥珀色强调条，字体与展签统一用打包的 NB9Sans）。
    ///
    /// - Show(ExhibitInfo)：显示 名称 / 编号 / 年代 · 类型 / 简介 / “教学示意性复刻，非馆藏真品” 标注，并暂停该展品转台；
    /// - Hide()：关闭面板并恢复转台；
    /// - 关闭方式：面板右上角“关闭”按钮、Esc 键、或再次按交互键（由 ExhibitInteractor 处理）；
    /// - 未打开面板时，在屏幕下方绘制准星对准展品的提示条（按 E / 扳机 查看 · 展品名）；
    /// - 面板顶部显示“第几件 / 共几件”与已浏览件数，给观众一条隐性的参观进度线索。
    /// </summary>
    public class ExhibitInfoPanel : MonoBehaviour
    {
        public ExhibitInteractor interactor;
        public ExhibitInspectController inspect;
        public ExhibitDisassemblyController disassembly;

        public bool IsShown { get { return currentInfo != null; } }
        public ExhibitInfo CurrentInfo { get { return currentInfo; } }

        const string Eyebrow = "EXHIBIT · 展品信息";
        const string Disclaimer = "教学示意性复刻，非馆藏真品";

        static readonly Color Amber = new Color(0.92f, 0.62f, 0.22f, 0.95f);
        static readonly Color AmberBright = new Color(0.98f, 0.70f, 0.30f, 1f);

        ExhibitInfo currentInfo;
        readonly List<Turntable> pausedTurns = new List<Turntable>();
        readonly HashSet<string> visited = new HashSet<string>();

        Font font;
        Texture2D white;
        GUIStyle eyebrowStyle, titleStyle, subStyle, labelStyle, bodyStyle, noteStyle, btnStyle, inspectBtnStyle, promptStyle;
        bool stylesReady;

        void Awake()
        {
            font = ExhibitStyle.Typeface;
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            white.SetPixel(0, 0, Color.white);
            white.Apply();
            white.hideFlags = HideFlags.HideAndDontSave;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (currentInfo == null) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Hide();
            }
        }

        void OnDestroy()
        {
            if (white != null) Destroy(white);
        }

        // ------------------------------------------------------------------ 对外接口
        public void Show(ExhibitInfo info)
        {
            if (info == null) return;
            if (currentInfo != null && currentInfo != info) ResumeTurntables();

            currentInfo = info;
            if (!string.IsNullOrEmpty(info.exhibitId)) visited.Add(info.exhibitId);
            pausedTurns.Clear();
            foreach (Turntable t in info.GetComponentsInChildren<Turntable>(true))
            {
                if (t != null && t.running)
                {
                    pausedTurns.Add(t);
                    t.running = false;
                }
            }
            Debug.Log("[Exhibit] 信息面板显示 " + info.exhibitId + "（" + info.displayName + "）");
        }

        public void Hide()
        {
            if (currentInfo == null) return;
            string id = currentInfo.exhibitId;
            ResumeTurntables();
            currentInfo = null;
            Debug.Log("[Exhibit] 信息面板关闭 " + id);
        }

        void ResumeTurntables()
        {
            foreach (Turntable t in pausedTurns)
            {
                if (t != null) t.running = true;
            }
            pausedTurns.Clear();
        }

        // ------------------------------------------------------------------ 样式
        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;

            eyebrowStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            eyebrowStyle.normal.textColor = new Color(0.98f, 0.78f, 0.42f, 0.95f);

            titleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft, wordWrap = true };
            titleStyle.normal.textColor = new Color(1f, 1f, 1f, 0.98f);

            subStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            subStyle.normal.textColor = new Color(1f, 0.86f, 0.62f, 0.92f);

            labelStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            labelStyle.normal.textColor = new Color(1f, 1f, 1f, 0.72f);

            bodyStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, wordWrap = true };
            bodyStyle.normal.textColor = new Color(1f, 1f, 1f, 0.92f);

            noteStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            noteStyle.normal.textColor = new Color(1f, 0.80f, 0.52f, 0.88f);

            btnStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            btnStyle.normal.textColor = new Color(1f, 0.95f, 0.86f, 1f);
            btnStyle.hover.textColor = Color.white;

            inspectBtnStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            inspectBtnStyle.normal.textColor = new Color(0.10f, 0.08f, 0.05f, 0.92f);
            inspectBtnStyle.hover.textColor = new Color(0.10f, 0.08f, 0.05f, 1f);

            promptStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            promptStyle.normal.textColor = new Color(1f, 0.94f, 0.82f, 0.98f);
        }

        // ------------------------------------------------------------------ 绘制
        void OnGUI()
        {
            if (!Application.isPlaying) return;
            EnsureStyles();

            float w = Screen.width;
            float h = Screen.height;
            float s = Mathf.Clamp(h / 1080f, 0.72f, 1.25f);

            if (currentInfo == null)
            {
                DrawPrompt(w, h, s);
                return;
            }

            ExhibitInfo info = currentInfo;

            float cardW = Mathf.Min(w - 48f * s, 560f * s);
            float pad = 34f * s;
            float cw = cardW - pad * 2f;

            bodyStyle.fontSize = Mathf.RoundToInt(15.5f * s);
            string desc = string.IsNullOrEmpty(info.description) ? "（暂无简介）" : info.description;
            float descH = Mathf.Max(74f * s, bodyStyle.CalcHeight(new GUIContent(desc), cw));
            titleStyle.fontSize = Mathf.RoundToInt(27f * s);
            float titleH = Mathf.Max(40f * s, titleStyle.CalcHeight(new GUIContent(info.displayName ?? info.exhibitId), cw));

            bool canDisassemble = disassembly != null && disassembly.CanDisassemble(info.exhibitId);
            float cardH = 30f * s + 18f * s + 14f * s + titleH + 14f * s + 22f * s + 26f * s + 20f * s +
                          descH + 20f * s + 24f * s + 26f * s + 30f * s + 52f * s + (canDisassemble ? 52f * s : 0f);
            float cardX = w - cardW - 44f * s;
            float cardY = Mathf.Max(24f * s, (h - cardH) * 0.5f - 20f * s);

            // 卡片底 + 边框 + 左侧琥珀条
            DrawRect(new Rect(cardX, cardY, cardW, cardH), new Color(0.035f, 0.045f, 0.052f, 0.92f));
            DrawBorder(new Rect(cardX, cardY, cardW, cardH), new Color(1f, 1f, 1f, 0.12f), 1f * s);
            DrawRect(new Rect(cardX, cardY, 5f * s, cardH), Amber);

            float x = cardX + pad;
            float y = cardY + 26f * s;

            eyebrowStyle.fontSize = Mathf.RoundToInt(12f * s);
            string eyebrow = Eyebrow;
            if (info.displayIndex > 0 && info.displayTotal > 0)
            {
                eyebrow = "EXHIBIT " + info.displayIndex.ToString("00") + " / " + info.displayTotal.ToString("00") +
                          "  ·  已看 " + visited.Count + " / " + info.displayTotal;
            }
            GUI.Label(new Rect(x, y, cw, 18f * s), eyebrow, eyebrowStyle);

            // 右上角关闭按钮
            Rect closeRect = new Rect(cardX + cardW - 90f * s, cardY + 20f * s, 66f * s, 30f * s);
            bool hover = closeRect.Contains(Event.current.mousePosition);
            DrawRect(closeRect, new Color(1f, 1f, 1f, hover ? 0.16f : 0.08f));
            DrawBorder(closeRect, new Color(1f, 1f, 1f, 0.18f), 1f * s);
            btnStyle.fontSize = Mathf.RoundToInt(12.5f * s);
            GUI.Label(closeRect, "关闭", btnStyle);
            if (GUI.Button(closeRect, GUIContent.none, GUIStyle.none))
            {
                Hide();
                return;
            }
            y += 22f * s;

            GUI.Label(new Rect(x, y, cw - 80f * s, titleH), info.displayName ?? info.exhibitId, titleStyle);
            y += titleH + 10f * s;

            string meta = string.IsNullOrEmpty(info.era) && string.IsNullOrEmpty(info.category)
                ? "年代 / 类型未标注"
                : (info.era ?? "") + (string.IsNullOrEmpty(info.era) || string.IsNullOrEmpty(info.category) ? "" : " · ") + (info.category ?? "");
            subStyle.fontSize = Mathf.RoundToInt(14f * s);
            GUI.Label(new Rect(x, y, cw, 20f * s), meta, subStyle);
            y += 24f * s;

            DrawRect(new Rect(x, y, cw, 1f * s), new Color(1f, 1f, 1f, 0.12f));
            y += 22f * s;

            labelStyle.fontSize = Mathf.RoundToInt(12.5f * s);
            GUI.Label(new Rect(x, y, cw, 18f * s), "简介", labelStyle);
            y += 24f * s;

            GUI.Label(new Rect(x, y, cw, descH), desc, bodyStyle);
            y += descH + 18f * s;

            DrawRect(new Rect(x, y, cw, 1f * s), new Color(1f, 1f, 1f, 0.10f));
            y += 12f * s;

            noteStyle.fontSize = Mathf.RoundToInt(12f * s);
            GUI.Label(new Rect(x, y, cw, 22f * s), "提示：" + Disclaimer + " · 按 E / 扳机 放大观察 · Esc 关闭", noteStyle);
            y += 30f * s;

            // 「放大观察」按钮（T8 取出模式入口）
            Rect inspectRect = new Rect(x, y, cw, 42f * s);
            bool inspectHover = inspectRect.Contains(Event.current.mousePosition);
            DrawRect(inspectRect, inspectHover ? AmberBright : Amber);
            inspectBtnStyle.fontSize = Mathf.RoundToInt(14f * s);
            GUI.Label(inspectRect, "放大观察", inspectBtnStyle);
            if (GUI.Button(inspectRect, GUIContent.none, GUIStyle.none))
            {
                if (inspect != null) inspect.Begin(currentInfo);
                else Debug.LogWarning("[Exhibit] 未找到 ExhibitInspectController，无法进入放大观察");
                return;
            }
            if (canDisassemble)
            {
                y += 52f * s;
                Rect disRect = new Rect(x, y, cw, 42f * s);
                bool disHover = disRect.Contains(Event.current.mousePosition);
                DrawRect(disRect, disHover ? new Color(0.98f, 0.70f, 0.30f, 1f) : new Color(0.92f, 0.62f, 0.22f, 0.92f));
                inspectBtnStyle.fontSize = Mathf.RoundToInt(14f * s);
                GUI.Label(disRect, "结构拆解（实时）", inspectBtnStyle);
                if (GUI.Button(disRect, GUIContent.none, GUIStyle.none))
                {
                    if (disassembly != null) disassembly.Begin(currentInfo);
                    return;
                }
            }
        }

        void DrawPrompt(float w, float h, float s)
        {
            string prompt = interactor != null ? interactor.Prompt : string.Empty;
            if (string.IsNullOrEmpty(prompt)) return;

            promptStyle.fontSize = Mathf.RoundToInt(17f * s);
            float bw = Mathf.Min(w - 40f * s, 520f * s);
            float bh = 40f * s;
            // 放在准星下方偏低处，避免挡住展台正面的铭牌
            Rect box = new Rect((w - bw) * 0.5f, h * 0.5f + 96f * s, bw, bh);
            DrawRect(box, new Color(0f, 0f, 0f, 0.48f));
            DrawBorder(box, new Color(1f, 0.90f, 0.72f, 0.28f), 1f * s);
            DrawRect(new Rect(box.x, box.y, 4f * s, box.height), Amber);
            GUI.Label(box, prompt, promptStyle);
        }

        void DrawRect(Rect r, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, white);
            GUI.color = prev;
        }

        void DrawBorder(Rect r, Color color, float thickness)
        {
            DrawRect(new Rect(r.x, r.y, r.width, thickness), color);
            DrawRect(new Rect(r.x, r.yMax - thickness, r.width, thickness), color);
            DrawRect(new Rect(r.x, r.y, thickness, r.height), color);
            DrawRect(new Rect(r.xMax - thickness, r.y, thickness, r.height), color);
        }
    }

    /// <summary>
    /// 进入 SampleScene 时自动把 ExhibitInteractor 挂到 _VR_Player 的相机上，并创建 _ExhibitUI（ExhibitInfoPanel）。
    /// 不改场景文件（与 ExhibitManager.AutoBootstrap 同一惯例）。
    /// </summary>
    public static class ExhibitUIAutoSetup
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "SampleScene") return;

            GameObject player = GameObject.Find("_VR_Player");
            if (player == null) return;

            ExhibitInteractor interactor = player.GetComponent<ExhibitInteractor>();
            if (interactor == null)
            {
                interactor = player.AddComponent<ExhibitInteractor>();
            }

            Camera cam = player.GetComponentInChildren<Camera>(true);
            if (interactor.view == null)
            {
                interactor.view = cam != null ? cam : Camera.main;
            }

            ExhibitInfoPanel panel = Object.FindObjectOfType<ExhibitInfoPanel>();
            if (panel == null)
            {
                GameObject ui = new GameObject("_ExhibitUI");
                panel = ui.AddComponent<ExhibitInfoPanel>();
            }
            panel.interactor = interactor;
            interactor.panel = panel;

            ExhibitInspectController inspect = player.GetComponent<ExhibitInspectController>();
            if (inspect == null)
            {
                inspect = player.AddComponent<ExhibitInspectController>();
            }
            if (inspect.interactor == null) inspect.interactor = interactor;
            if (inspect.panel == null) inspect.panel = panel;
            if (inspect.view == null) inspect.view = interactor.view;
            if (inspect.router == null) inspect.router = player.GetComponent<Museum.Preview.PlayerInputRouter>();
            panel.inspect = inspect;
            interactor.inspect = inspect;

            ExhibitDisassemblyController disassembly = player.GetComponent<ExhibitDisassemblyController>();
            if (disassembly == null)
            {
                disassembly = player.AddComponent<ExhibitDisassemblyController>();
            }
            if (disassembly.interactor == null) disassembly.interactor = interactor;
            if (disassembly.panel == null) disassembly.panel = panel;
            if (disassembly.view == null) disassembly.view = interactor.view;
            if (disassembly.router == null) disassembly.router = player.GetComponent<Museum.Preview.PlayerInputRouter>();
            panel.disassembly = disassembly;
            Debug.Log("[Exhibit] 自动挂载 ExhibitInteractor + ExhibitInfoPanel + ExhibitInspectController + ExhibitDisassemblyController（场景 " + scene.name + "）");
        }
    }
}