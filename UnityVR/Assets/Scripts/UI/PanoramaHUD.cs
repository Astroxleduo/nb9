using UnityEngine;

namespace Museum.Preview
{
    /// <summary>
    /// 全景式漫游导航 HUD（参考 720 云全景页的通用布局：
    /// 顶部标题 + 当前场景名、底部场景缩略条、右上角工具按钮、居中交互提示）。
    ///
    /// 纯 OnGUI + 系统字体绘制，不依赖任何 UI 包与字体资源。
    /// 导航操作：
    /// - 底部场景条：用鼠标点击（先按 Tab 或 Esc 释放鼠标），或直接按数字键 1-9
    /// - Tab：在「锁定视角漫游」和「释放鼠标点导航」之间切换
    /// - F11：全屏；H：隐藏/显示界面；E/F：开关门（由 DoorInteractor 负责）
    ///
    /// 只负责传送与显示，不改动移动/碰撞/门逻辑。
    /// </summary>
    public class PanoramaHUD : MonoBehaviour
    {
        [System.Serializable]
        public class Hotspot
        {
            public string title;
            public Vector3 position;
            public float yaw;
            public bool upperFloor;
        }

        public DoorInteractor interactor;
        public FirstPersonController controller;
        public PlayerInputRouter router;

        [Tooltip("留空则使用内置的 9 个场景点（入口广场/大厅/中庭/大楼梯/二层各厅/北厅/观景台）")]
        public Hotspot[] hotspots;

        /// <summary>鼠标是否悬停在导航控件上（供 FirstPersonController 判断不要抢回鼠标锁定）。</summary>
        public static bool PointerOverUI { get; private set; }

        /// <summary>
        /// 沉浸态抑制：放大观察等全屏模式打开时置 true，导航顶栏/场景页签/准星与其快捷键一起让位。
        /// 只影响绘制与热键，不改传送/门/移动逻辑；由使用方在退出时复位。
        /// </summary>
        public static bool Suppressed { get; set; }

        const string Title = "宁波博物馆 · 内部全景漫游";

        static readonly Hotspot[] DefaultSpots =
        {
            new Hotspot { title = "入口广场", position = new Vector3(-0.65f, 0.20f, -72.0f), yaw = 0f },
            new Hotspot { title = "一层大厅", position = new Vector3(-0.65f, -0.55f, -55.00f), yaw = 0f },
            new Hotspot { title = "中庭连廊", position = new Vector3(-0.65f, 0.27f, 12.00f), yaw = 0f },
            new Hotspot { title = "大台阶",   position = new Vector3(-28.00f, -0.55f, -36.00f), yaw = 0f },
            new Hotspot { title = "二层西廊", position = new Vector3(-28.00f, 13.36f, -4.20f), yaw = 0f, upperFloor = true },
            new Hotspot { title = "二层环廊", position = new Vector3(2.00f, 13.36f, 24.50f), yaw = 180f, upperFloor = true },
            new Hotspot { title = "二层东厅", position = new Vector3(14.50f, 13.36f, -24.00f), yaw = 180f, upperFloor = true },
            new Hotspot { title = "北侧大厅", position = new Vector3(-20.00f, -0.55f, 30.00f), yaw = 0f },
            new Hotspot { title = "北观景台", position = new Vector3(-20.20f, 0.16f, 84.00f), yaw = 180f }
        };

        Font font;
        Texture2D white;
        GUIStyle titleStyle, subStyle, smallStyle, dockItemStyle, dockIndexStyle, promptStyle, hintStyle, pillStyle, bannerStyle, bigNumStyle;

        bool uiVisible = true;
        int selectedIndex = 0;
        float selectedFlash;
        float elapsed;
        string areaName = "入口广场";
        float areaTimer;
        Vector3 lastPos = new Vector3(9999f, 0f, 0f);

        // 返回上一处：传送前记录位置与所在区域
        Vector3 backPos;
        float backYaw;
        string backLabel = "入口广场";
        bool hasBack;

        Rect dockRect;
        Rect topLeftRect;
        Rect topRightRect;

        void Awake()
        {
            if (hotspots == null || hotspots.Length == 0) hotspots = DefaultSpots;

            if (interactor == null) interactor = GetComponent<DoorInteractor>();
            if (controller == null) controller = GetComponent<FirstPersonController>();
            if (router == null) router = GetComponent<PlayerInputRouter>();
        }

        bool stylesReady;

        /// <summary>
        /// 字体、GUIStyle 与白色贴图只在桌面首次绘制时创建：
        /// 头显端 OnGUI 不会绘制，原来的 Awake 会在 Android 上白建一份动态系统字体与图集。
        /// </summary>
        void EnsureResources()
        {
            if (stylesReady) return;
            stylesReady = true;

            font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "SimSun", "Arial" }, 18);
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            white.SetPixel(0, 0, Color.white);
            white.Apply();
            white.hideFlags = HideFlags.HideAndDontSave;

            titleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
            subStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft };
            smallStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter };
            dockItemStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            dockIndexStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter };
            promptStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            hintStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft };
            pillStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter };
            bannerStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter };
            bigNumStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            // 沉浸态（放大观察等全屏界面）不响应导航热键，避免误传送
            if (Suppressed) return;
            // 头显端：OnGUI 在双目立体渲染里不可见，键盘/鼠标也无需轮询；
            // 场景传送改由世界空间「场景导览菜单」（VrSceneMenu）调用 TeleportTo，不再白跑界面逻辑
            if (router != null && router.mode == InputMode.XR) return;
            elapsed += Time.deltaTime;
            if (selectedFlash > 0f) selectedFlash -= Time.deltaTime;

            if (Input.GetKeyDown(KeyCode.Tab)) ToggleCursor();
            if (Input.GetKeyDown(KeyCode.H)) uiVisible = !uiVisible;
            if (Input.GetKeyDown(KeyCode.F11)) ToggleFullscreen();

            for (int i = 0; i < hotspots.Length && i < 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                    TeleportTo(i);
            }

            areaTimer -= Time.deltaTime;
            if (areaTimer <= 0f || (transform.position - lastPos).sqrMagnitude > 0.25f)
            {
                areaTimer = 0.2f;
                lastPos = transform.position;
                areaName = DetectArea(lastPos);
                if (selectedFlash <= 0f)
                {
                    int near = NearestHotspot(lastPos);
                    if (near >= 0) selectedIndex = near;
                }
            }
        }

        public void ToggleCursor()
        {
            if (controller == null) return;
            controller.SetCursorLocked(Cursor.lockState != CursorLockMode.Locked);
        }

        static void ToggleFullscreen()
        {
            Screen.fullScreen = !Screen.fullScreen;
        }

        public void TeleportTo(int index)
        {
            if (hotspots == null || index < 0 || index >= hotspots.Length) return;
            if (controller == null) controller = GetComponent<FirstPersonController>();
            if (controller == null) return;
            // 记录传送前的位置，B 键（漫游）可用于返回上一处
            backPos = controller.transform.position;
            backYaw = controller.transform.eulerAngles.y;
            backLabel = DetectArea(backPos);
            hasBack = true;
            var hs = hotspots[index];
            controller.Teleport(hs.position + new Vector3(0f, 0.06f, 0f));
            controller.SetLook(hs.yaw, 0f);
            selectedIndex = index;
            selectedFlash = 1.5f;
        }

        /// <summary>返回上一处（与上一次传送位置互换，可反复按 B 在两处之间切换）。返回目标地点名称。</summary>
        public string ReturnToPrevious()
        {
            if (hotspots == null || hotspots.Length == 0) return null;
            if (controller == null) controller = GetComponent<FirstPersonController>();
            if (controller == null) return null;
            if (!hasBack)
            {
                // 还没传送过：先回入口广场，并把当前位置记为“上一处”
                string label = hotspots[0].title;
                TeleportTo(0);
                return label;
            }
            string target = backLabel;
            Vector3 curPos = controller.transform.position;
            float curYaw = controller.transform.eulerAngles.y;
            string curLabel = DetectArea(curPos);
            controller.Teleport(backPos);
            controller.SetLook(backYaw, 0f);
            backPos = curPos;
            backYaw = curYaw;
            backLabel = curLabel;
            selectedFlash = 1.5f;
            return target;
        }

        // ------------------------------------------------------------ 场景导览菜单（头显端）读取接口
        public int HotspotCount { get { return hotspots != null ? hotspots.Length : 0; } }

        public string HotspotTitle(int index)
        {
            if (hotspots == null || index < 0 || index >= hotspots.Length) return string.Empty;
            return hotspots[index].title;
        }

        public bool HotspotIsUpper(int index)
        {
            return hotspots != null && index >= 0 && index < hotspots.Length && hotspots[index].upperFloor;
        }

        /// <summary>当前所在位置最近的导览点编号（用于菜单打开时的默认选中项）。</summary>
        public int NearestHotspotIndex()
        {
            if (hotspots == null || hotspots.Length == 0) return 0;
            if (controller == null) controller = GetComponent<FirstPersonController>();
            Vector3 p = controller != null ? controller.transform.position : transform.position;
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < hotspots.Length; i++)
            {
                float d = (hotspots[i].position - p).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }
            return best;
        }

        int NearestHotspot(Vector3 p)
        {
            int best = -1;
            float bestD = 36f; // 6 m
            for (int i = 0; i < hotspots.Length; i++)
            {
                float d = (hotspots[i].position - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        string DetectArea(Vector3 p)
        {
            float x = p.x, z = p.z, y = p.y;
            if (y > 6f)
            {
                if (x > 6.1f && z < -17.6f) return "二层 · 东方神舟展厅（东厅）";
                if (x < -26.5f && z > -3.6f && z < 20f) return "二层 · 西侧专题展厅";
                if (x >= -31.2f && x <= -24.8f && z > -32.2f && z < -5.5f) return "大台阶 → 二层";
                if (z >= 20f) return "二层 · 北侧环廊";
                if (x > -10f && z > -10f) return "二层 · 中央环廊";
                return "二层 · 西侧环廊";
            }
            if (z < -65.0f) return "入口广场";
            if (z < -0.4f) return "一层 · 南门大厅（临展区）";
            if (z < 25.0f) return "一层 · 中庭与门廊";
            if (z > 81f) return "北侧 · 亲水栈桥";
            if (z > 77f && x > -23f && x < -17f) return "一层 · 北门出口平台";
            return "一层 · 北侧大厅";
        }

        void OnGUI()
        {
            if (!Application.isPlaying) return;
            // 沉浸态：完全不绘制顶栏/页签/准星，也不再吞掉鼠标悬停标记
            if (Suppressed)
            {
                PointerOverUI = false;
                return;
            }
            // 头显端不绘制 OnGUI（双目不可见），改由 ExhibitWorldUI / VrSceneMenu 的世界空间界面承担
            if (router != null && router.mode == InputMode.XR) return;
            EnsureResources();
            if (Event.current.type == EventType.Repaint) PointerOverUI = false;

            float w = Screen.width;
            float h = Screen.height;
            float s = Mathf.Clamp(h / 1080f, 0.72f, 1.25f);

            // ---- 先算布局矩形（Layout/Repaint 一致）
            float dockW = Mathf.Min(w - 32f * s, 1120f * s);
            float dockH = 86f * s;
            dockRect = new Rect((w - dockW) * 0.5f, h - dockH - 18f * s, dockW, dockH);
            topLeftRect = new Rect(22f * s, 18f * s, 520f * s, 76f * s);
            topRightRect = new Rect(w - 356f * s, 18f * s, 336f * s, 40f * s);

            Vector2 mp = Event.current.mousePosition;
            bool unlocked = Cursor.lockState != CursorLockMode.Locked;
            if (unlocked && uiVisible && (dockRect.Contains(mp) || topRightRect.Contains(mp)))
                PointerOverUI = true;

            if (!uiVisible) return;

            // ---- 准星（锁定时）
            if (!unlocked)
            {
                float cs = 7f * s;
                DrawRect(new Rect((w - cs) * 0.5f - 1f, (h - cs) * 0.5f - 1f, cs + 2f, cs + 2f), new Color(0f, 0f, 0f, 0.35f));
                DrawRect(new Rect((w - cs) * 0.5f, (h - cs) * 0.5f, cs, cs), new Color(1f, 1f, 1f, 0.82f));
            }

            // ---- 顶部渐变条
            DrawRect(new Rect(0f, 0f, w, 88f * s), new Color(0.03f, 0.04f, 0.05f, 0.58f));
            DrawRect(new Rect(0f, 88f * s, w, 1.5f * s), new Color(1f, 1f, 1f, 0.10f));

            // 标题区：琥珀色方块标记 + 标题 + 当前区域
            DrawRect(new Rect(22f * s, 22f * s, 6f * s, 56f * s), new Color(0.92f, 0.62f, 0.22f, 0.95f));
            titleStyle.fontSize = Mathf.RoundToInt(21f * s);
            titleStyle.normal.textColor = new Color(1f, 1f, 1f, 0.97f);
            GUI.Label(new Rect(40f * s, 16f * s, 600f * s, 34f * s), Title, titleStyle);
            subStyle.fontSize = Mathf.RoundToInt(14f * s);
            subStyle.normal.textColor = new Color(1f, 0.86f, 0.62f, 0.95f);
            string floorTag = transform.position.y > 6f ? "2F" : "1F";
            GUI.Label(new Rect(40f * s, 50f * s, 700f * s, 26f * s), "当前场景  ·  " + areaName + "    [" + floorTag + "]", subStyle);

            // 右上角工具按钮
            if (unlocked) DrawTopButtons(w, s);
            else
            {
                smallStyle.fontSize = Mathf.RoundToInt(13f * s);
                smallStyle.normal.textColor = new Color(1f, 1f, 1f, 0.55f);
                GUI.Label(new Rect(w - 356f * s, 22f * s, 336f * s, 30f * s), "Tab 释放鼠标点场景", smallStyle);
            }

            // ---- 操作提示（左上标题下方，6 秒后淡出到 0）
            float hintAlpha = Mathf.Clamp01(1f - (elapsed - 8f) / 2f) * 0.78f;
            if (hintAlpha > 0.01f)
            {
                hintStyle.fontSize = Mathf.RoundToInt(13f * s);
                hintStyle.normal.textColor = new Color(1f, 1f, 1f, hintAlpha);
                GUI.Label(new Rect(26f * s, 98f * s, 980f * s, 24f * s),
                    "WASD 移动   Shift 加速   空格 跳跃   E 查看展品 / 开关门   Tab 鼠标导航   1-9 切换场景", hintStyle);
            }

            // ---- 交互提示：与展品提示（ExhibitInfoPanel.DrawPrompt）统一位置、尺寸与边框样式
            string prompt = interactor != null ? interactor.Prompt : string.Empty;
            if (!string.IsNullOrEmpty(prompt))
            {
                promptStyle.fontSize = Mathf.RoundToInt(17f * s);
                float pw = Mathf.Min(w - 48f * s, 520f * s), ph = 40f * s;
                Rect pr = new Rect((w - pw) * 0.5f, h - 156f * s, pw, ph);
                DrawRect(pr, new Color(0.02f, 0.025f, 0.03f, 0.62f));
                DrawBorder(pr, new Color(1f, 0.90f, 0.72f, 0.24f), 1f * s);
                DrawRect(new Rect(pr.x, pr.y, 4f * s, pr.height), new Color(0.92f, 0.62f, 0.22f, 0.95f));
                promptStyle.normal.textColor = new Color(1f, 0.94f, 0.82f, 0.98f);
                GUI.Label(new Rect(pr.x + 6f * s, pr.y, pr.width - 6f * s, pr.height), prompt, promptStyle);
            }

            // ---- 底部场景导航条
            DrawRect(dockRect, new Color(0.03f, 0.04f, 0.05f, 0.72f));
            DrawRect(new Rect(dockRect.x, dockRect.y, dockRect.width, 1.5f * s), new Color(1f, 1f, 1f, 0.12f));
            // 选中项顶部高亮条
            int n = hotspots.Length;
            float pad = 8f * s;
            float itemW = (dockRect.width - pad * 2f) / Mathf.Max(1, n);
            for (int i = 0; i < n; i++)
            {
                Rect ir = new Rect(dockRect.x + pad + i * itemW, dockRect.y + 7f * s, itemW - 4f * s, dockRect.height - 14f * s);
                bool isSel = i == selectedIndex;
                bool hover = unlocked && ir.Contains(mp);
                Color bg = isSel
                    ? new Color(0.92f, 0.62f, 0.22f, selectedFlash > 0f ? 0.95f : 0.82f)
                    : (hover ? new Color(1f, 1f, 1f, 0.16f) : new Color(1f, 1f, 1f, 0.045f));
                DrawRect(ir, bg);

                dockIndexStyle.fontSize = Mathf.RoundToInt(11f * s);
                dockIndexStyle.normal.textColor = isSel ? new Color(0.10f, 0.08f, 0.05f, 0.9f) : new Color(1f, 1f, 1f, 0.45f);
                GUI.Label(new Rect(ir.x, ir.y + 4f * s, ir.width, 16f * s), (i + 1).ToString(), dockIndexStyle);

                dockItemStyle.fontSize = Mathf.RoundToInt(15f * s);
                dockItemStyle.fontStyle = isSel ? FontStyle.Bold : FontStyle.Normal;
                dockItemStyle.normal.textColor = isSel ? new Color(0.08f, 0.07f, 0.05f, 1f) : new Color(1f, 1f, 1f, 0.90f);
                GUI.Label(new Rect(ir.x, ir.y + 24f * s, ir.width, ir.height - 26f * s), hotspots[i].title, dockItemStyle);

                if (unlocked && GUI.Button(ir, GUIContent.none, GUIStyle.none))
                    TeleportTo(i);
            }

            // ---- 鼠标释放提示
            if (unlocked && !PointerOverUI)
            {
                bannerStyle.fontSize = Mathf.RoundToInt(15f * s);
                bannerStyle.normal.textColor = new Color(1f, 0.9f, 0.7f, 0.95f);
                float by = dockRect.y - 40f * s;
                GUI.Label(new Rect(0f, by, w, 28f * s), "鼠标已释放 —— 点击场景继续漫游，或点击下方场景切换", bannerStyle);
            }
        }

        void DrawTopButtons(float w, float s)
        {
            string[] labels = { "F11 全屏", "Tab 锁定视角", "H 隐藏界面" };
            float bw = 104f * s, bh = 30f * s, gap = 8f * s;
            Vector2 mp = Event.current.mousePosition;
            for (int i = 0; i < labels.Length; i++)
            {
                Rect r = new Rect(w - 22f * s - (labels.Length - i) * bw - (labels.Length - 1 - i) * gap, 22f * s, bw, bh);
                bool hover = r.Contains(mp);
                DrawRect(r, hover ? new Color(1f, 1f, 1f, 0.26f) : new Color(1f, 1f, 1f, 0.10f));
                pillStyle.fontSize = Mathf.RoundToInt(13f * s);
                pillStyle.normal.textColor = new Color(1f, 1f, 1f, 0.95f);
                GUI.Label(r, labels[i], pillStyle);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    if (i == 0) ToggleFullscreen();
                    else if (i == 1) ToggleCursor();
                    else uiVisible = false;
                }
            }
        }

        void DrawRect(Rect r, Color c)
        {
            var prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = prev;
        }

        void DrawBorder(Rect r, Color c, float thickness)
        {
            DrawRect(new Rect(r.x, r.y, r.width, thickness), c);
            DrawRect(new Rect(r.x, r.yMax - thickness, r.width, thickness), c);
            DrawRect(new Rect(r.x, r.y, thickness, r.height), c);
            DrawRect(new Rect(r.xMax - thickness, r.y, thickness, r.height), c);
        }

        void OnDestroy()
        {
            if (white != null) Destroy(white);
            PointerOverUI = false;
        }
    }
}
