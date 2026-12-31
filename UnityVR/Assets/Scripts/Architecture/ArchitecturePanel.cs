using Museum.Preview;
using NB9.AI;
using NB9.Atmosphere;
using NB9.Exhibits;
using NB9.Quiz;
using NB9.Stamps;
using NB9.Companion;
using NB9.Audio;
using NB9.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.Architecture
{
    /// <summary>
    /// 桌面端「建筑特色拆解（示意）」面板（OnGUI + 系统字体）：
    /// - U 开关、Esc 关闭；打开时桌面释放鼠标；
    /// - 4 个主题切换、分层列表/当前层高亮、展开/合拢、复位与收起模型；
    /// - 与 Quiz/Stamp/Atmosphere/AI/展品信息面板互斥；XR 跳过 OnGUI，预留公开 API。
    /// </summary>
    [DefaultExecutionOrder(-32)]
    public class ArchitecturePanel : MonoBehaviour
    {
        public KeyCode toggleKey = KeyCode.U;

        public static bool IsOpen { get; private set; }
        public static ArchitecturePanel Instance { get; private set; }

        FirstPersonController controller;
        PlayerInputRouter router;
        ExhibitInfoPanel infoPanel;

        Font font;
        Texture2D white;
        GUIStyle titleStyle, subStyle, smallStyle, bodyStyle, noteStyle, featureStyle, layerNameStyle, layerNoteStyle;
        GUIStyle btnStyle, flatBtnStyle, badgeStyle, footerStyle;
        bool stylesReady;
        int cachedScaleKey = -1;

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
            if (FindObjectOfType<ArchitecturePanel>() != null) return;
            GameObject go = new GameObject("_ArchitectureUI");
            go.AddComponent<ArchitecturePanel>();
        }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (IsOpen) IsOpen = false;
            if (Instance == this) Instance = null;
            DestroySafe(font);
            DestroySafe(white);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            ResolveRefs();
            if (!GameSettingsController.IsFeatureEnabled("architecture")) { if (IsOpen) Close(); return; }
            if (Input.GetKeyDown(toggleKey)) Toggle();
            if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
            if (IsOpen && controller != null && router != null && router.mode == InputMode.Desktop && Cursor.lockState == CursorLockMode.Locked)
                controller.SetCursorLocked(false);
        }

        void ResolveRefs()
        {
            if (controller == null) controller = FindObjectOfType<FirstPersonController>();
            if (router == null) router = FindObjectOfType<PlayerInputRouter>();
            if (infoPanel == null) infoPanel = FindObjectOfType<ExhibitInfoPanel>();
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            if (!GameSettingsController.IsFeatureEnabled("architecture")) return;
            ResolveRefs();
            if (infoPanel != null && infoPanel.IsShown) return;
            if (QuizPanel.IsOpen && QuizPanel.Instance != null) QuizPanel.Instance.Close();
            if (StampServicePanel.IsOpen && StampServicePanel.Instance != null) StampServicePanel.Instance.Close();
            if (AtmospherePanel.IsOpen && AtmospherePanel.Instance != null) AtmospherePanel.Instance.Close();
            if (CompanionPanel.IsOpen && CompanionPanel.Instance != null) CompanionPanel.Instance.Close();
            if (SettingsPanel.IsOpen && SettingsPanel.Instance != null) SettingsPanel.Instance.Close();
            if (SoundscapePanel.IsOpen && SoundscapePanel.Instance != null) SoundscapePanel.Instance.Close();
            if (RuntimeAiManager.Instance != null && RuntimeAiManager.Instance.IsPanelOpen) RuntimeAiManager.Instance.ClosePanel();
            IsOpen = true;
        }

        public void Close()
        {
            IsOpen = false;
        }

        public bool SelectFeature(string featureIdOrAlias)
        {
            ArchitectureVisualController ctrl = ArchitectureVisualController.EnsureExists();
            return ctrl != null && ctrl.Open(featureIdOrAlias);
        }

        public bool CloseModel()
        {
            ArchitectureVisualController ctrl = ArchitectureVisualController.Instance;
            if (ctrl == null) ctrl = FindObjectOfType<ArchitectureVisualController>();
            if (ctrl == null) return false;
            ctrl.Close();
            return true;
        }

        void EnsureStyles(float s)
        {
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
            int key = Mathf.RoundToInt(s * 100f);
            if (stylesReady && key == cachedScaleKey) return;
            cachedScaleKey = key;

            titleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(21f * s) };
            titleStyle.normal.textColor = new Color(0.98f, 0.94f, 0.84f, 0.98f);
            subStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(12.5f * s), wordWrap = false };
            subStyle.normal.textColor = new Color(0.8f, 0.85f, 0.84f, 0.92f);
            smallStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(11.5f * s), wordWrap = false };
            smallStyle.normal.textColor = new Color(0.74f, 0.78f, 0.80f, 0.88f);
            footerStyle = new GUIStyle(smallStyle);
            bodyStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(13f * s), wordWrap = true };
            bodyStyle.normal.textColor = new Color(0.9f, 0.92f, 0.9f, 0.96f);
            noteStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(11.5f * s), wordWrap = true };
            noteStyle.normal.textColor = new Color(0.72f, 0.76f, 0.78f, 0.9f);

            featureStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.RoundToInt(13f * s),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                padding = new RectOffset(6, 6, 6, 6)
            };
            featureStyle.normal.textColor = new Color(0.9f, 0.92f, 0.9f, 0.95f);
            featureStyle.hover.textColor = Color.white;

            layerNameStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(13.5f * s), wordWrap = false };
            layerNameStyle.normal.textColor = new Color(0.96f, 0.93f, 0.84f, 0.98f);
            layerNoteStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(11.5f * s), wordWrap = false };
            layerNoteStyle.normal.textColor = new Color(0.78f, 0.82f, 0.84f, 0.92f);

            btnStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = Mathf.RoundToInt(13f * s),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                padding = new RectOffset(8, 8, 6, 6)
            };
            btnStyle.normal.textColor = new Color(0.96f, 0.94f, 0.86f, 0.98f);
            btnStyle.hover.textColor = Color.white;

            flatBtnStyle = new GUIStyle(GUI.skin.button);
            flatBtnStyle.normal.background = null;
            flatBtnStyle.hover.background = null;
            flatBtnStyle.active.background = null;
            flatBtnStyle.focused.background = null;
            flatBtnStyle.border = new RectOffset(0, 0, 0, 0);
            flatBtnStyle.margin = new RectOffset(0, 0, 0, 0);
            flatBtnStyle.padding = new RectOffset(0, 0, 0, 0);

            badgeStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(11.5f * s) };
            badgeStyle.normal.textColor = new Color(0.08f, 0.1f, 0.1f, 1f);
            stylesReady = true;
        }

        void OnGUI()
        {
            if (!Application.isPlaying) return;
            ResolveRefs();
            if (!GameSettingsController.IsFeatureEnabled("architecture")) return;
            if (router != null && router.mode == InputMode.XR) return;
            if (!IsOpen) return;

            float s = Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.25f);
            EnsureStyles(s);
            if (white == null || font == null) return;

            ArchitectureVisualController ctrl = ArchitectureVisualController.Instance;
            if (ctrl == null) ctrl = FindObjectOfType<ArchitectureVisualController>();
            ArchitectureProfile[] profiles = ArchitectureCatalog.BuildDefault();
            string currentId = ctrl != null && ctrl.IsOpen ? ctrl.CurrentFeatureId : string.Empty;

            float w = Mathf.Min(Screen.width - 36f, 720f * s);
            float h = Mathf.Min(Screen.height - 36f, 640f * s);
            // 行数最多 6 层时也要给底部按钮留白：按当前主题层数自适应卡片高度（夹在 500–640 设计高度之间）。
            float hDesign = 640f;
            ArchitectureProfile curLayout = null;
            if (!string.IsNullOrEmpty(currentId)) ArchitectureCatalog.TryGet(currentId, out curLayout);
            if (curLayout != null && curLayout.layers != null)
            {
                int lc = curLayout.layers.Length;
                if (lc > 4) hDesign = Mathf.Min(640f, 500f + (lc - 4) * 47f);
                else if (lc > 0) hDesign = Mathf.Max(500f, 360f + lc * 55f);
            }
            h = Mathf.Min(Screen.height - 36f, hDesign * s);
            Rect card = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            DrawRect(card, new Color(0.05f, 0.065f, 0.08f, 0.965f));
            DrawRect(new Rect(card.x, card.y, card.width, 3f * s), new Color(0.82f, 0.68f, 0.36f, 0.95f));
            DrawRect(new Rect(card.x, card.yMax - 1f * s, card.width, 1f * s), new Color(0.82f, 0.68f, 0.36f, 0.35f));

            float pad = 22f * s;
            float x = card.x + pad;
            float cw = card.width - pad * 2f;
            float y = card.y + 16f * s;

            GUI.Label(new Rect(x, y, cw - 88f * s, 38f * s), "建筑特色拆解（示意）", titleStyle);
            if (GUI.Button(new Rect(x + cw - 80f * s, y + 4f * s, 80f * s, 30f * s), "关闭 Esc", btnStyle)) Close();
            y += 38f * s;
            GUI.Label(new Rect(x, y, cw, 22f * s), "通用建筑知识示意 · 非馆方测绘数据 · 点击主题查看分层结构", subStyle);
            y += 28f * s;
            DrawRect(new Rect(x, y, cw, 1f * s), new Color(1f, 1f, 1f, 0.12f));
            y += 10f * s;

            // 4 个主题按钮
            int n = profiles.Length;
            float gap = 8f * s;
            float btnW = (cw - gap * (n - 1)) / Mathf.Max(1, n);
            float btnH = 38f * s;
            for (int i = 0; i < n; i++)
            {
                ArchitectureProfile p = profiles[i];
                bool selected = p.id == currentId;
                Rect br = new Rect(x + i * (btnW + gap), y, btnW, btnH);
                Color prev = GUI.color;
                GUI.color = selected ? new Color(0.58f, 0.66f, 0.42f, 0.95f) : new Color(0.24f, 0.28f, 0.32f, 0.95f);
                GUI.DrawTexture(br, white);
                GUI.color = prev;
                if (selected) DrawRect(new Rect(br.x, br.yMax - 3f * s, br.width, 3f * s), new Color(0.86f, 0.7f, 0.36f, 0.95f));
                if (GUI.Button(br, p.displayName, flatBtnStyle))
                {
                    if (ctrl == null) ctrl = ArchitectureVisualController.EnsureExists();
                    if (ctrl != null) ctrl.Open(p.id);
                }
            }
            y += btnH + 12f * s;

            ArchitectureProfile cur = null;
            if (!string.IsNullOrEmpty(currentId)) ArchitectureCatalog.TryGet(currentId, out cur);
            if (cur == null)
            {
                DrawRect(new Rect(x, y, cw, 86f * s), new Color(1f, 1f, 1f, 0.05f));
                GUI.Label(new Rect(x + 14f * s, y + 12f * s, cw - 28f * s, 26f * s), "尚未选择建筑主题", layerNameStyle);
                GUI.Label(new Rect(x + 14f * s, y + 40f * s, cw - 28f * s, 34f * s), "点击上方主题开始拆解，或说「展示瓦爿墙结构」「看屋顶花园」「拆解博物馆」。", bodyStyle);
                y += 98f * s;
            }
            else
            {
                float sh = bodyStyle.CalcHeight(new GUIContent(cur.summary), cw - 28f * s);
                float boxH = sh + 32f * s;
                DrawRect(new Rect(x, y, cw, boxH), new Color(1f, 1f, 1f, 0.055f));
                GUI.Label(new Rect(x + 14f * s, y + 8f * s, cw - 28f * s, sh), cur.summary, bodyStyle);
                GUI.Label(new Rect(x + 14f * s, y + boxH - 22f * s, cw - 28f * s, 18f * s), cur.note, noteStyle);
                y += boxH + 10f * s;

                int layerCount = cur.layers != null ? cur.layers.Length : 0;
                float rowH = 40f * s;
                float rowGap = 5f * s;
                for (int i = 0; i < layerCount; i++)
                {
                    ArchitectureLayer l = cur.layers[i];
                    bool selected = ctrl != null && ctrl.IsOpen && ctrl.CurrentLayerIndex == i;
                    Rect row = new Rect(x, y, cw, rowH);
                    bool hover = row.Contains(Event.current.mousePosition);
                    // R66：不再用带默认皮肤底图的透明 GUI.Button 覆盖整行（它会在 Repaint 阶段盖住文字，
                    // 让分层列表只剩灰色空条）；改为先直接绘制行底与文字，再用 MouseDown 命中做点击选择。
                    DrawRect(row, selected ? new Color(0.24f, 0.33f, 0.24f, 0.92f) : new Color(1f, 1f, 1f, hover ? 0.09f : 0.045f));
                    if (selected) DrawRect(new Rect(row.x, row.y, 4f * s, row.height), new Color(0.86f, 0.7f, 0.36f, 0.95f));
                    GUI.Label(new Rect(row.x + 14f * s, row.y + 3f * s, row.width - 28f * s, 20f * s), (i + 1) + ". " + l.displayName, layerNameStyle);
                    GUI.Label(new Rect(row.x + 14f * s, row.y + 21f * s, row.width - 28f * s, 18f * s), l.note, layerNoteStyle);
                    if (selected)
                    {
                        Rect badge = new Rect(row.xMax - 66f * s, row.y + (rowH - 22f * s) * 0.5f, 52f * s, 22f * s);
                        DrawRect(badge, new Color(0.86f, 0.7f, 0.36f, 0.95f));
                        GUI.Label(badge, "当前", badgeStyle);
                    }
                    Event ev = Event.current;
                    if (ev != null && ev.type == EventType.MouseDown && ev.button == 0 && row.Contains(ev.mousePosition))
                    {
                        if (ctrl == null) ctrl = ArchitectureVisualController.EnsureExists();
                        if (ctrl != null) ctrl.SelectLayer(i);
                        ev.Use();
                    }
                    y += rowH + rowGap;
                }
                y += 4f * s;
            }

            // 底部控制区固定在卡片底部上方
            float controlH = 36f * s;
            float cy = card.yMax - pad - 28f * s - controlH;
            bool open = ctrl != null && ctrl.IsOpen;
            int cc = 5;
            float cgap = 8f * s;
            float cbtnW = (cw - cgap * (cc - 1)) / cc;
            if (GUI.Button(new Rect(x, cy, cbtnW, controlH), "上一层", btnStyle) && ctrl != null) ctrl.PrevLayer();
            if (GUI.Button(new Rect(x + (cbtnW + cgap), cy, cbtnW, controlH), "下一层", btnStyle) && ctrl != null) ctrl.NextLayer();
            string explodeText = open && ctrl.Exploded ? "合拢分层" : "展开分层";
            if (GUI.Button(new Rect(x + (cbtnW + cgap) * 2f, cy, cbtnW, controlH), explodeText, btnStyle) && ctrl != null)
                ctrl.SetExploded(!(open && ctrl.Exploded));
            if (GUI.Button(new Rect(x + (cbtnW + cgap) * 3f, cy, cbtnW, controlH), "复位", btnStyle) && ctrl != null) ctrl.Reset();
            if (GUI.Button(new Rect(x + (cbtnW + cgap) * 4f, cy, cbtnW, controlH), "收起模型", btnStyle)) CloseModel();

            string status = open ? ctrl.DescribeCurrent() : "未打开模型";
            GUI.Label(new Rect(x, card.yMax - pad - 18f * s, cw, 20f * s), status + " · U 开关 · Esc 关闭", footerStyle);
        }

        void DrawRect(Rect r, Color c)
        {
            if (white == null) return;
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = prev;
        }

        static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
