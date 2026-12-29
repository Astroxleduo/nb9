using UnityEngine;
using NB9.Exhibits;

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

        class MapRoom
        {
            public string name;
            public float xMin, xMax, zMin, zMax;
            public MapRoom(string name, float xMin, float xMax, float zMin, float zMax)
            {
                this.name = name; this.xMin = xMin; this.xMax = xMax; this.zMin = zMin; this.zMax = zMax;
            }
        }

        // 示意平面（世界 XZ 范围，与展厅实测可行走区域/热点/动线一致；仅用于小地图绘制，不改动场景与碰撞）。
        static readonly MapRoom[] Floor1Rooms =
        {
            new MapRoom("入口广场", -15f, 15f, -84f, -66f),
            new MapRoom("南门大厅", -14f, 14f, -66f, -45f),
            new MapRoom("中庭与门廊", -13f, 13f, -45f, 25f),
            new MapRoom("大台阶", -31f, -25f, -38f, -8f),
            new MapRoom("北侧大厅", -30f, -10f, 25f, 55f),
            new MapRoom("北观景台", -25f, -15f, 55f, 90f),
        };

        static readonly MapRoom[] Floor2Rooms =
        {
            new MapRoom("大台阶", -31f, -25f, -32f, -8f),
            new MapRoom("二层西廊", -36f, -24f, -8f, 0f),
            new MapRoom("西厅 · 老街民俗", -36f, -24f, 0f, 24f),
            new MapRoom("二层环廊", -24f, 12f, 20f, 30f),
            new MapRoom("中央环廊", -10f, 6f, -10f, 22f),
            new MapRoom("东厅门厅", -3f, 18f, -30f, -9f),
            new MapRoom("东厅 · 宁波史迹", 6f, 21f, -60f, -21f),
        };

        const float MapWorldMinX = -40f, MapWorldMaxX = 26f;
        const float MapWorldMinZ = -88f, MapWorldMaxZ = 94f;

        Font font;
        Texture2D white;
        GUIStyle titleStyle, subStyle, smallStyle, dockItemStyle, dockIndexStyle, promptStyle, hintStyle, pillStyle, bannerStyle, bigNumStyle;
        GUIStyle mapLabelStyle, mapTitleStyle;

        bool uiVisible = true;
        int selectedIndex = 0;
        float selectedFlash;
        float elapsed;
        string areaName = "入口广场";
        float areaTimer;
        Vector3 lastPos = new Vector3(9999f, 0f, 0f);

        // 小地图状态
        bool minimapExpanded;
        int mapFloor = 1;
        float mapZoom = 1f;
        Vector2 mapPan;
        bool mapDragging;
        bool mapDragMoved;
        Vector2 mapDragStart;
        Vector2 mapPanStart;
        ExhibitInfo[] mapExhibits;
        float mapExhibitTimer;
        Rect minimapRect, minimapCanvasRect, minimapOpenButtonRect, mapPanelRect, mapCanvasRect;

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
            if (stylesReady && mapTitleStyle != null && mapLabelStyle != null && white != null && font != null && titleStyle != null) return;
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
            mapLabelStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            mapTitleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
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
            if (Input.GetKeyDown(KeyCode.M)) ToggleMinimap();
            if (minimapExpanded && Input.GetKeyDown(KeyCode.Escape)) minimapExpanded = false;
            mapExhibitTimer -= Time.deltaTime;
            if (mapExhibitTimer <= 0f)
            {
                mapExhibitTimer = 0.6f;
                mapExhibits = FindObjectsOfType<ExhibitInfo>();
            }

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

        public void ToggleMinimap()
        {
            minimapExpanded = !minimapExpanded;
            if (minimapExpanded)
            {
                mapFloor = transform.position.y > 6f ? 2 : 1;
                mapZoom = 1f;
                mapPan = Vector2.zero;
                mapDragging = false;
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
            selectedIndex = index;
            selectedFlash = 1.5f;

            // 按数字进入展厅：绑定了展厅的数字热点（2 = 第一展厅，8 = 第二展厅）
            // 交由 HallManager 切换展厅（加载该厅/该组展品 + 切换静态场景 + 传送到展厅入口）
            HallManager hm = HallManager.Instance != null ? HallManager.Instance : FindObjectOfType<HallManager>();
            if (hm != null && hm.IsReady)
            {
                HallDto bound = hm.FindBySceneNumber(index + 1);
                if (bound != null)
                {
                    HallDto switched;
                    string errCode, errMsg;
                    if (hm.SwitchHall(bound.id, true, out switched, out errCode, out errMsg)) return;
                    // 正在切换中（HALL_SWITCH_BUSY）时退回普通传送，保证按键有响应
                }
            }
            var hs = hotspots[index];
            controller.Teleport(hs.position + new Vector3(0f, 0.06f, 0f));
            controller.SetLook(hs.yaw, 0f);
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

        static System.Collections.Generic.List<HallDto> builtinHalls;

        /// <summary>数字热点（1-9）绑定的展厅（2 = 第一展厅，8 = 第二展厅）；未绑定返回 null。</summary>
        public HallDto BoundHallAt(int index)
        {
            int sceneNumber = index + 1;
            HallManager hm = HallManager.Instance != null ? HallManager.Instance : FindObjectOfType<HallManager>();
            if (hm != null && hm.IsReady)
            {
                HallDto bound = hm.FindBySceneNumber(sceneNumber);
                if (bound != null) return bound;
            }
            if (builtinHalls == null) builtinHalls = HallCatalog.Builtin().halls;
            return HallCatalog.FindBySceneNumber(builtinHalls, sceneNumber);
        }

        public string HotspotTitle(int index)
        {
            if (hotspots == null || index < 0 || index >= hotspots.Length) return string.Empty;
            HallDto bound = BoundHallAt(index);
            if (bound != null) return bound.name;
            return hotspots[index].title;
        }

        /// <summary>底部场景条用的短标题（绑定展厅时显示「第一展厅」「第二展厅」）。</summary>
        string HotspotDockTitle(int index)
        {
            HallDto bound = BoundHallAt(index);
            if (bound != null) return bound.ShortName();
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
            // 两展厅：按数字进入后直接显示所在展厅与当前分组
            HallManager hm = HallManager.Instance;
            if (hm != null && hm.IsReady && hm.Current != null && p.y < 6f)
            {
                HallDto inside = hm.FindHallAt(x, z);
                if (inside != null && hm.Current != null && inside.id == hm.Current.id)
                    return inside.name + (hm.CurrentGroup != null ? " · " + hm.CurrentGroup.name : "");
            }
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
            topRightRect = new Rect(w - 466f * s, 18f * s, 446f * s, 40f * s);
            float mmSize = Mathf.Min(236f * s, w * 0.24f);
            minimapRect = new Rect(w - mmSize - 22f * s, 68f * s, mmSize, mmSize + 30f * s);
            if (minimapExpanded)
            {
                float pw = Mathf.Min(w - 90f * s, 780f * s), ph = Mathf.Min(h - 70f * s, 850f * s);
                mapPanelRect = new Rect((w - pw) * 0.5f, (h - ph) * 0.5f, pw, ph);
            }
            else mapPanelRect = new Rect(0f, 0f, 0f, 0f);

            Vector2 mp = Event.current.mousePosition;
            bool unlocked = Cursor.lockState != CursorLockMode.Locked;
            if (unlocked && uiVisible && (dockRect.Contains(mp) || topRightRect.Contains(mp) || minimapRect.Contains(mp) || (minimapExpanded && mapPanelRect.Contains(mp))))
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
            if (!minimapExpanded) DrawMinimapCompact(w, h, s, unlocked, mp);

            // ---- 操作提示（左上标题下方，6 秒后淡出到 0）
            float hintAlpha = Mathf.Clamp01(1f - (elapsed - 8f) / 2f) * 0.78f;
            if (hintAlpha > 0.01f)
            {
                hintStyle.fontSize = Mathf.RoundToInt(13f * s);
                hintStyle.normal.textColor = new Color(1f, 1f, 1f, hintAlpha);
                GUI.Label(new Rect(26f * s, 98f * s, 980f * s, 24f * s),
                    "WASD 移动   Shift 加速   空格 跳跃   E 查看展品 / 开关门   Tab 鼠标导航   1-9 切换场景（2 第一展厅 · 8 第二展厅）", hintStyle);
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
                GUI.Label(new Rect(ir.x, ir.y + 24f * s, ir.width, ir.height - 26f * s), HotspotDockTitle(i), dockItemStyle);

                if (unlocked && GUI.Button(ir, GUIContent.none, GUIStyle.none))
                    TeleportTo(i);
            }

            // ---- 鼠标释放提示
            if (unlocked && !PointerOverUI && !minimapExpanded)
            {
                bannerStyle.fontSize = Mathf.RoundToInt(15f * s);
                bannerStyle.normal.textColor = new Color(1f, 0.9f, 0.7f, 0.95f);
                float by = dockRect.y - 40f * s;
                GUI.Label(new Rect(0f, by, w, 28f * s), "鼠标已释放 —— 点击场景继续漫游，或点击下方场景切换", bannerStyle);
            }
            if (minimapExpanded) DrawMinimapExpanded(w, h, s, unlocked, mp);
        }

        void DrawTopButtons(float w, float s)
        {
            string[] labels = { "F11 全屏", "Tab 锁定视角", "H 隐藏界面", "M 地图" };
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
                    else if (i == 2) uiVisible = false;
                    else ToggleMinimap();
                }
            }
        }

        // ------------------------------------------------------------------ 小地图（HUD 局部雷达 + M 放大全馆平面）
        Vector3 MapPlayerPos()
        {
            return controller != null ? controller.transform.position : transform.position;
        }

        float MapPlayerYaw()
        {
            return controller != null ? controller.transform.eulerAngles.y : transform.eulerAngles.y;
        }

        static Rect ClipRect(Rect r, Rect clip)
        {
            float x1 = Mathf.Max(r.xMin, clip.xMin), x2 = Mathf.Min(r.xMax, clip.xMax);
            float y1 = Mathf.Max(r.yMin, clip.yMin), y2 = Mathf.Min(r.yMax, clip.yMax);
            if (x2 <= x1 || y2 <= y1) return new Rect(0f, 0f, 0f, 0f);
            return Rect.MinMaxRect(x1, y1, x2, y2);
        }

        static Rect WorldRoomRect(MapRoom room, System.Func<Vector3, Vector2> toScreen)
        {
            Vector2 a = toScreen(new Vector3(room.xMin, 0f, room.zMax));
            Vector2 b = toScreen(new Vector3(room.xMax, 0f, room.zMin));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        void DrawMapContent(int floor, Rect canvas, System.Func<Vector3, Vector2> toScreen, float s, bool expanded, bool unlocked, Vector2 mp)
        {
            MapRoom[] rooms = floor == 2 ? Floor2Rooms : Floor1Rooms;
            for (int i = 0; i < rooms.Length; i++)
            {
                Rect rr = ClipRect(WorldRoomRect(rooms[i], toScreen), canvas);
                if (rr.width <= 0f || rr.height <= 0f) continue;
                bool stairs = rooms[i].name == "大台阶";
                Color fill = stairs ? new Color(0.35f, 0.30f, 0.22f, expanded ? 0.85f : 0.78f)
                    : (floor == 2 ? new Color(0.20f, 0.30f, 0.36f, expanded ? 0.88f : 0.72f) : new Color(0.22f, 0.28f, 0.30f, expanded ? 0.88f : 0.72f));
                DrawRect(rr, fill);
                DrawBorder(rr, new Color(1f, 0.86f, 0.62f, expanded ? 0.48f : 0.34f), 1f * s);
                if (expanded)
                {
                    mapLabelStyle.fontSize = Mathf.RoundToInt(11f * s);
                    mapLabelStyle.alignment = TextAnchor.UpperLeft;
                    mapLabelStyle.normal.textColor = new Color(1f, 0.92f, 0.78f, 0.86f);
                    GUI.Label(new Rect(rr.x + 4f * s, rr.y + 3f * s, rr.width - 4f * s, 18f * s), rooms[i].name, mapLabelStyle);
                }
            }

            // 展品点位（已加载的主展/扩展模型）
            if (mapExhibits != null)
            {
                for (int i = 0; i < mapExhibits.Length; i++)
                {
                    ExhibitInfo info = mapExhibits[i];
                    if (info == null || !info.gameObject.activeInHierarchy) continue;
                    Vector3 wp = info.transform.position;
                    if ((wp.y > 6f ? 2 : 1) != floor) continue;
                    Vector2 sp = toScreen(wp);
                    if (!canvas.Contains(sp)) continue;
                    float d = expanded ? 5f * s : 3.5f * s;
                    DrawRect(new Rect(sp.x - d, sp.y - d, d * 2f, d * 2f), new Color(1f, 0.78f, 0.36f, 0.95f));
                    if (expanded && Vector2.Distance(mp, sp) < 9f * s && !string.IsNullOrEmpty(info.displayName))
                    {
                        string name = info.displayName;
                        mapLabelStyle.alignment = TextAnchor.MiddleCenter;
                        mapLabelStyle.fontSize = Mathf.RoundToInt(12f * s);
                        Vector2 size = mapLabelStyle.CalcSize(new GUIContent(name));
                        Rect tip = new Rect(Mathf.Clamp(sp.x - size.x * 0.5f - 6f * s, canvas.x, canvas.xMax - size.x - 12f * s), sp.y - 28f * s, size.x + 12f * s, 22f * s);
                        DrawRect(tip, new Color(0.04f, 0.05f, 0.07f, 0.94f));
                        DrawBorder(tip, new Color(1f, 0.82f, 0.50f, 0.6f), 1f * s);
                        mapLabelStyle.normal.textColor = new Color(1f, 0.95f, 0.86f, 1f);
                        GUI.Label(tip, name, mapLabelStyle);
                    }
                }
            }

            // 热点标记（数字 + 标题；放大视图可点击传送）
            if (hotspots != null)
            {
                for (int i = 0; i < hotspots.Length; i++)
                {
                    Hotspot hs = hotspots[i];
                    if (hs == null || hs.upperFloor != (floor == 2)) continue;
                    Vector2 sp = toScreen(hs.position);
                    if (!canvas.Contains(sp)) continue;
                    float dot = (expanded ? 9f : 6.5f) * s;
                    bool nearPlayer = FlatDistanceWorld(MapPlayerPos(), hs.position) < 14f;
                    Color c = nearPlayer ? new Color(0.98f, 0.68f, 0.25f, 1f) : new Color(0.86f, 0.90f, 0.94f, 0.95f);
                    Rect dotRect = new Rect(sp.x - dot, sp.y - dot, dot * 2f, dot * 2f);
                    DrawRect(dotRect, c);
                    if (expanded)
                    {
                        mapLabelStyle.fontSize = Mathf.RoundToInt(11f * s);
                        mapLabelStyle.alignment = TextAnchor.MiddleCenter;
                        mapLabelStyle.normal.textColor = new Color(0.06f, 0.06f, 0.05f, 1f);
                        GUI.Label(dotRect, (i + 1).ToString(), mapLabelStyle);
                        string label = hs.title;
                        mapLabelStyle.fontSize = Mathf.RoundToInt(12f * s);
                        mapLabelStyle.normal.textColor = nearPlayer ? new Color(1f, 0.88f, 0.62f, 1f) : new Color(1f, 1f, 1f, 0.94f);
                        Vector2 lsize = mapLabelStyle.CalcSize(new GUIContent(label));
                        bool rightSide = sp.x + 12f * s + lsize.x < canvas.xMax;
                        float lx = rightSide ? sp.x + 12f * s : sp.x - 12f * s - lsize.x;
                        Rect lr = new Rect(lx, sp.y - 10f * s, lsize.x + 4f * s, 20f * s);
                        DrawRect(new Rect(lr.x - 2f * s, lr.y, lr.width, lr.height), new Color(0.02f, 0.03f, 0.04f, 0.72f));
                        mapLabelStyle.alignment = rightSide ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                        GUI.Label(lr, label, mapLabelStyle);
                    }
                    else if (nearPlayer && FlatDistanceWorld(MapPlayerPos(), hs.position) < 10f)
                    {
                        mapLabelStyle.fontSize = Mathf.RoundToInt(10f * s);
                        mapLabelStyle.alignment = TextAnchor.MiddleCenter;
                        mapLabelStyle.normal.textColor = new Color(1f, 0.9f, 0.7f, 0.85f);
                        GUI.Label(new Rect(sp.x - 45f * s, sp.y - 24f * s, 90f * s, 16f * s), hs.title, mapLabelStyle);
                    }
                }
            }

            // 玩家位置与朝向箭头（始终显示在地图中心/对应坐标）
            Vector3 ppos = MapPlayerPos();
            Vector2 pp = toScreen(ppos);
            if (canvas.Contains(pp))
            {
                Matrix4x4 old = GUI.matrix;
                GUIUtility.RotateAroundPivot(MapPlayerYaw(), pp);
                DrawRect(new Rect(pp.x - 2.2f * s, pp.y - 13f * s, 4.4f * s, 15f * s), new Color(1f, 0.92f, 0.45f, 1f));
                DrawRect(new Rect(pp.x - 5f * s, pp.y - 15f * s, 10f * s, 5f * s), new Color(1f, 0.92f, 0.45f, 1f));
                GUI.matrix = old;
                DrawRect(new Rect(pp.x - 7f * s, pp.y - 7f * s, 14f * s, 14f * s), new Color(0f, 0f, 0f, 0.35f));
                DrawRect(new Rect(pp.x - 5f * s, pp.y - 5f * s, 10f * s, 10f * s), new Color(1f, 0.92f, 0.45f, 1f));
            }
        }

        static float FlatDistanceWorld(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        void DrawMinimapCompact(float w, float h, float s, bool unlocked, Vector2 mp)
        {
            Rect box = minimapRect;
            DrawRect(box, new Color(0.025f, 0.032f, 0.04f, 0.86f));
            DrawBorder(box, new Color(1f, 0.86f, 0.62f, 0.32f), 1f * s);
            mapTitleStyle.fontSize = Mathf.RoundToInt(12f * s);
            mapTitleStyle.normal.textColor = new Color(1f, 0.88f, 0.64f, 0.96f);
            string floorLabel = transform.position.y > 6f ? "2F" : "1F";
            GUI.Label(new Rect(box.x + 8f * s, box.y + 4f * s, box.width - 12f * s, 24f * s), "导览地图 · " + floorLabel + "   [M 放大]", mapTitleStyle);

            minimapCanvasRect = new Rect(box.x + 6f * s, box.y + 30f * s, box.width - 12f * s, box.height - 36f * s);
            DrawRect(minimapCanvasRect, new Color(0.07f, 0.09f, 0.11f, 0.96f));
            Vector3 ppos = MapPlayerPos();
            float ppm = 10.5f * s;
            Vector2 center = minimapCanvasRect.center;
            System.Func<Vector3, Vector2> toScreen = delegate(Vector3 world)
            {
                return new Vector2(center.x + (world.x - ppos.x) * ppm, center.y - (world.z - ppos.z) * ppm);
            };
            DrawMapContent(ppos.y > 6f ? 2 : 1, minimapCanvasRect, toScreen, s, false, unlocked, mp);
            DrawBorder(minimapCanvasRect, new Color(1f, 1f, 1f, 0.12f), 1f * s);

            bool hover = unlocked && box.Contains(mp);
            if (hover) DrawBorder(box, new Color(1f, 0.82f, 0.50f, 0.65f), 1.5f * s);
            if (unlocked && GUI.Button(box, GUIContent.none, GUIStyle.none))
            {
                minimapExpanded = true;
                mapFloor = transform.position.y > 6f ? 2 : 1;
                mapZoom = 1f;
                mapPan = Vector2.zero;
                mapDragging = false;
            }
        }

        bool MapButton(Rect r, string text, bool active, float s, Vector2 mp)
        {
            bool hover = r.Contains(mp);
            DrawRect(r, active ? new Color(0.92f, 0.62f, 0.22f, 0.95f) : (hover ? new Color(1f, 1f, 1f, 0.24f) : new Color(1f, 1f, 1f, 0.10f)));
            pillStyle.fontSize = Mathf.RoundToInt(12f * s);
            pillStyle.normal.textColor = active ? new Color(0.08f, 0.07f, 0.05f, 1f) : new Color(1f, 1f, 1f, 0.94f);
            GUI.Label(r, text, pillStyle);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void DrawMinimapExpanded(float w, float h, float s, bool unlocked, Vector2 mp)
        {
            DrawRect(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, 0.65f));
            Rect panel = mapPanelRect;
            DrawRect(panel, new Color(0.03f, 0.04f, 0.055f, 0.98f));
            DrawBorder(panel, new Color(1f, 0.86f, 0.62f, 0.42f), 1.5f * s);

            mapTitleStyle.fontSize = Mathf.RoundToInt(20f * s);
            mapTitleStyle.normal.textColor = new Color(1f, 0.93f, 0.80f, 1f);
            GUI.Label(new Rect(panel.x + 22f * s, panel.y + 14f * s, panel.width * 0.5f, 34f * s), "宁波博物馆 · 导览地图", mapTitleStyle);

            float by = panel.y + 16f * s, bh = 30f * s;
            float closeW = 86f * s;
            Rect closeR = new Rect(panel.xMax - closeW - 20f * s, by, closeW, bh);
            if (MapButton(closeR, "关闭 [M]", false, s, mp)) { minimapExpanded = false; return; }

            // 楼层切换 + 缩放按钮
            float tabW = 58f * s;
            float tx = panel.x + 22f * s + 230f * s;
            Rect tab1 = new Rect(tx, by, tabW, bh), tab2 = new Rect(tx + tabW + 6f * s, by, tabW, bh);
            if (MapButton(tab1, "1F", mapFloor == 1, s, mp)) mapFloor = 1;
            if (MapButton(tab2, "2F", mapFloor == 2, s, mp)) mapFloor = 2;
            float zx = Mathf.Min(tab2.xMax + 24f * s, closeR.x - 190f * s);
            Rect zout = new Rect(zx, by, 32f * s, bh), zin = new Rect(zx + 36f * s, by, 32f * s, bh);
            if (MapButton(zout, "-", false, s, mp)) mapZoom = Mathf.Clamp(mapZoom - 0.25f, 1f, 3f);
            if (MapButton(zin, "+", false, s, mp)) mapZoom = Mathf.Clamp(mapZoom + 0.25f, 1f, 3f);
            pillStyle.fontSize = Mathf.RoundToInt(12f * s);
            pillStyle.normal.textColor = new Color(1f, 1f, 1f, 0.78f);
            GUI.Label(new Rect(zin.xMax + 6f * s, by, 64f * s, bh), Mathf.RoundToInt(mapZoom * 100f) + "%", pillStyle);

            mapCanvasRect = new Rect(panel.x + 18f * s, panel.y + 58f * s, panel.width - 36f * s, panel.height - 104f * s);
            DrawRect(mapCanvasRect, new Color(0.06f, 0.08f, 0.10f, 0.96f));
            DrawBorder(mapCanvasRect, new Color(1f, 1f, 1f, 0.12f), 1f * s);

            // 适配整层平面（北向上），在画布内缩放/平移
            float fit = Mathf.Min((mapCanvasRect.width - 28f * s) / (MapWorldMaxX - MapWorldMinX),
                                  (mapCanvasRect.height - 28f * s) / (MapWorldMaxZ - MapWorldMinZ));
            float scale = Mathf.Max(0.5f, fit * mapZoom);
            float cx = (MapWorldMinX + MapWorldMaxX) * 0.5f, cz = (MapWorldMinZ + MapWorldMaxZ) * 0.5f;
            if (mapDragging) mapPan = mapPanStart + (mp - mapDragStart);
            float maxPanX = Mathf.Max(0f, (MapWorldMaxX - MapWorldMinX) * scale * 0.5f - mapCanvasRect.width * 0.25f);
            float maxPanY = Mathf.Max(0f, (MapWorldMaxZ - MapWorldMinZ) * scale * 0.5f - mapCanvasRect.height * 0.25f);
            mapPan.x = Mathf.Clamp(mapPan.x, -maxPanX, maxPanX);
            mapPan.y = Mathf.Clamp(mapPan.y, -maxPanY, maxPanY);
            Vector2 canvasCenter = mapCanvasRect.center;
            System.Func<Vector3, Vector2> toScreen = delegate(Vector3 world)
            {
                return new Vector2(canvasCenter.x + mapPan.x + (world.x - cx) * scale,
                                   canvasCenter.y + mapPan.y - (world.z - cz) * scale);
            };
            DrawMapContent(mapFloor, mapCanvasRect, toScreen, s, true, unlocked, mp);

            if (unlocked)
            {
                if (mapCanvasRect.Contains(mp))
                {
                    if (Event.current.type == EventType.ScrollWheel)
                    {
                        mapZoom = Mathf.Clamp(mapZoom - Event.current.delta.y * 0.15f, 1f, 3f);
                        Event.current.Use();
                    }
                    else if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
                    {
                        mapDragging = true;
                        mapDragMoved = false;
                        mapDragStart = mp;
                        mapPanStart = mapPan;
                    }
                    else if (Event.current.type == EventType.MouseDrag && mapDragging)
                    {
                        if ((mp - mapDragStart).sqrMagnitude > 16f * s * s) mapDragMoved = true;
                    }
                    else if (Event.current.type == EventType.MouseUp && Event.current.button == 0)
                    {
                        mapDragging = false;
                    }
                }
                else if (Event.current.type == EventType.MouseUp && Event.current.button == 0)
                {
                    mapDragging = false;
                }
                // 点击热点传送（优先于拖动）
                if (Event.current.type == EventType.MouseUp && Event.current.button == 0 && !mapDragMoved && mapCanvasRect.Contains(mp) && hotspots != null)
                {
                    for (int i = 0; i < hotspots.Length; i++)
                    {
                        Hotspot hs = hotspots[i];
                        if (hs == null || hs.upperFloor != (mapFloor == 2)) continue;
                        Vector2 sp = toScreen(hs.position);
                        if (Vector2.Distance(sp, mp) <= 18f * s)
                        {
                            TeleportTo(i);
                            minimapExpanded = false;
                            Event.current.Use();
                            break;
                        }
                    }
                }
            }

            mapTitleStyle.fontSize = Mathf.RoundToInt(12f * s);
            mapTitleStyle.normal.textColor = new Color(1f, 1f, 1f, 0.65f);
            string floorName = mapFloor == 2 ? "2F · 二层（西厅 / 环廊 / 东厅）" : "1F · 一层（入口 / 大厅 / 中庭 / 北厅 / 观景台）";
            GUI.Label(new Rect(panel.x + 22f * s, panel.yMax - 38f * s, panel.width * 0.5f, 28f * s), floorName, mapTitleStyle);
            mapLabelStyle.fontSize = Mathf.RoundToInt(12f * s);
            mapLabelStyle.alignment = TextAnchor.MiddleRight;
            mapLabelStyle.normal.textColor = new Color(1f, 1f, 1f, 0.62f);
            GUI.Label(new Rect(panel.x + panel.width * 0.45f, panel.yMax - 38f * s, panel.width * 0.55f - 22f * s, 28f * s),
                "滚轮缩放 · 拖动平移 · 点击热点传送 · Tab 释放鼠标", mapLabelStyle);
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
