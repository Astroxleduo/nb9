using System.Collections.Generic;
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
            new Hotspot { title = "入口门厅",     position = new Vector3(-0.65f, -0.55f, -62.00f), yaw = 0f },
            new Hotspot { title = "河姆渡·民俗厅", position = new Vector3(-5.50f, -0.64f, -56.50f), yaw = 0f },
            new Hotspot { title = "越窑青瓷厅",   position = new Vector3(-16.50f, -0.64f, -56.50f), yaw = 0f },
            new Hotspot { title = "青铜银器厅",   position = new Vector3(5.50f, -0.64f, -56.50f), yaw = 0f },
            new Hotspot { title = "明清竹刻厅",   position = new Vector3(16.50f, -0.64f, -56.50f), yaw = 0f },
            new Hotspot { title = "共享廊道·中轴出口", position = new Vector3(-0.65f, -0.64f, -4.60f), yaw = 0f },
            new Hotspot { title = "大楼梯",       position = new Vector3(-28.00f, -0.55f, -34.00f), yaw = 0f },
            new Hotspot { title = "二层平台",     position = new Vector3(-27.80f, 13.30f, -8.20f), yaw = 0f, upperFloor = true },
            new Hotspot { title = "圆明园兽首厅", position = new Vector3(15.00f, 13.30f, -26.00f), yaw = 180f, upperFloor = true },
            new Hotspot { title = "吉金礼器厅",   position = new Vector3(-33.50f, 13.30f, 0.20f), yaw = 0f, upperFloor = true }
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
            new MapRoom("入口门厅", -12f, 12f, -64f, -59f),
            new MapRoom("特别展区 A–D", -41f, -26.5f, -43f, 52f),
            new MapRoom("越窑青瓷厅", -22f, -11f, -59f, -8f),
            new MapRoom("河姆渡·民俗厅", -11f, 0f, -59f, -8f),
            new MapRoom("青铜银器厅", 0f, 11f, -59f, -8f),
            new MapRoom("明清竹刻厅", 11f, 22f, -59f, -8f),
            new MapRoom("共享廊道", -22f, 22f, -8f, -0.8f),
            new MapRoom("北馆展亭", -24f, 24f, -0.8f, 62f),
            new MapRoom("大楼梯", -31f, -25f, -38f, -8f),
        };

        static readonly MapRoom[] Floor2Rooms =
        {
            new MapRoom("大楼梯", -31f, -25f, -38f, -10.2f),
            new MapRoom("二层平台", -31f, -25f, -10.2f, -5.8f),
            new MapRoom("二层中廊", -4f, 8f, -34f, -6f),
            new MapRoom("吉金礼器厅", -40f, -25.5f, -3.5f, 21.5f),
            new MapRoom("圆明园兽首厅", 8f, 22f, -58f, -20f),
        };

        const float MapWorldMinX = -43f, MapWorldMaxX = 26f;
        const float MapWorldMinZ = -64f, MapWorldMaxZ = 64f;

        Font font;
        Texture2D white;
        GUIStyle titleStyle, subStyle, smallStyle, dockItemStyle, dockIndexStyle, promptStyle, hintStyle, pillStyle, bannerStyle, bigNumStyle;
        GUIStyle mapLabelStyle, mapTitleStyle;

        bool uiVisible = true;
        int selectedIndex = 0;
        float selectedFlash;
        float elapsed;
        string areaName = "入口广场";
        string currentHallName = string.Empty;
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

        // R69/R80：动态厅（/dynamic-halls）自动并入场景导览热点；静态 10 点为基线（R80 增二层吉金礼器厅），动态条目在其后追加
        Hotspot[] baseHotspots;
        string dynamicHotspotSignature = string.Empty;

        Rect dockRect;
        Rect topLeftRect;
        Rect topRightRect;

        void Awake()
        {
            if (hotspots == null || hotspots.Length == 0) hotspots = DefaultSpots;
            baseHotspots = hotspots;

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
            RefreshDynamicHotspots();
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
                HallManager hm = HallManager.Instance;
                HallDto inside = hm != null && hm.IsReady ? hm.FindHallAt(lastPos.x, lastPos.z, lastPos.y) : null;
                currentHallName = inside != null ? inside.name : string.Empty;
                if (selectedFlash <= 0f)
                {
                    // 走进常设/动态展厅时不再高亮底部「一层大厅」热点，避免与当前展厅名矛盾
                    if (inside != null) selectedIndex = -1;
                    else
                    {
                        int near = NearestHotspot(lastPos);
                        if (near >= 0) selectedIndex = near;
                    }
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

        /// <summary>
        /// R69：把 HallManager 已同步的动态厅追加为导览热点（标题「动态厅 · 名称」，落点=分馆原点+入口）。
        /// 目录变化时整体重建；无动态厅时恢复静态基线。返回热点数组是否发生变化。
        /// </summary>
        public bool RefreshDynamicHotspots()
        {
            HallManager hm = HallManager.Instance;
            if (hm == null || !hm.IsReady || hm.Halls == null) return false;
            var dyn = new List<HallDto>();
            var sig = new System.Text.StringBuilder();
            for (int i = 0; i < hm.Halls.Count; i++)
            {
                HallDto h = hm.Halls[i];
                if (h == null || !h.is_dynamic) continue;
                dyn.Add(h);
                sig.Append(h.id).Append('|').Append(h.name).Append('|')
                   .Append(h.dynamic_origin_x.ToString("F1")).Append(',').Append(h.dynamic_origin_z.ToString("F1")).Append('|')
                   .Append(h.EntryPosition().x.ToString("F1")).Append(',').Append(h.EntryPosition().z.ToString("F1")).Append(';');
            }
            string nextSig = sig.ToString();
            if (nextSig == dynamicHotspotSignature) return false;
            dynamicHotspotSignature = nextSig;
            Hotspot[] baseArr = baseHotspots != null && baseHotspots.Length > 0 ? baseHotspots : DefaultSpots;
            if (dyn.Count == 0)
            {
                hotspots = baseArr;
                return true;
            }
            Hotspot[] merged = new Hotspot[baseArr.Length + dyn.Count];
            for (int i = 0; i < baseArr.Length; i++) merged[i] = baseArr[i];
            for (int i = 0; i < dyn.Count; i++)
            {
                HallDto h = dyn[i];
                // R70：HallManager.ApplyDynamicWorld 已把分馆原点叠加进 entry（EntryPosition 即世界坐标），
                // 这里不能再加一次 dynamic_origin，否则热点会落到 2 倍偏移的空地上（动态厅根本没传进去）。
                Vector3 pos = h.EntryPosition();
                merged[baseArr.Length + i] = new Hotspot
                {
                    title = "动态厅 · " + (string.IsNullOrEmpty(h.name) ? h.id : h.name),
                    position = pos,
                    yaw = h.EntryYaw(),
                    upperFloor = false
                };
            }
            hotspots = merged;
            if (selectedIndex >= hotspots.Length) selectedIndex = -1;
            return true;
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
                if (x >= 8f && x <= 22f && z >= -58f && z <= -20f) return "二层 · 圆明园兽首厅";
                if (x >= -31.2f && x <= -24.8f && z >= -10.4f && z <= -5.5f) return "二层 · 平台";
                if (x >= -4f && x <= 8f && z >= -34f && z <= -6f) return "二层 · 中廊";
                if (x >= -31.2f && x <= -24.8f && z > -38f && z < -10.4f) return "大台阶 → 二层";
                if (x >= -40.0f && x <= -25.6f && z >= -3.4f && z <= 21.4f) return "二层 · 吉金礼器厅";
                if (x < -26f) return "二层 · 西侧平台";
                return "二层 · 公共走廊";
            }
            if (z < -59.05f) return "一层 · 入口门厅";
            if (x >= -22f && x <= 22f && z >= -8f && z <= -0.8f) return "一层 · 共享廊道";
            if (x >= -31.2f && x <= -24.8f && z >= -38.5f && z < -5.5f) return "一层 · 大楼梯";
            // R55：特别展 A–D 区沿西侧一直延伸到北段（z 至约 52.5m），且与北侧大厅在 x=-24.8 分界；
            // 先于“北侧大厅”判断，避免 B/C/D 区（z>-0.8）被误标成北侧大厅。
            if (x < -24.8f && z > -48f && z <= 62f) return "一层 · 西侧特别展区";
            // R83：北馆展亭聚落（A 环厅 / B 曲院 / C 弧厅 / D 红妆院）优先于泛称“北侧大厅”
            string northWing = NorthWingGalleryController.PavilionNameAt(x, z);
            if (northWing != null) return "一层 · " + northWing;
            if (z > -0.8f && z <= 62f) return "一层 · 北侧大厅";
            return "一层 · 公共区域";
        }

        void OnGUI()
        {
            if (!Application.isPlaying) return;
            int prevDepth = GUI.depth;
            // 让 HUD 画在功能面板（默认 depth 0 / 音乐面板 -100）之后，面板打开时不再被底部场景条遮挡
            GUI.depth = 50;
            DrawHud();
            GUI.depth = prevDepth;
        }

        void DrawHud()
        {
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
            // R80：静态 10 点 + 6 动态厅共 16 项，单行会挤到互相叠字；超过 12 项改为两行（每行最多 8 项）
            int dockRows = (hotspots != null && hotspots.Length > 12) ? 2 : 1;
            float dockH = (dockRows == 2 ? 146f : 86f) * s;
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

            // ---- 准星（锁定时）：暖白圆点 + 四向短线，替代原来的纯白调试方块
            if (!unlocked)
            {
                float cx = w * 0.5f, cy = h * 0.5f;
                float dot = 1.8f * s;
                Color dark = new Color(0f, 0f, 0f, 0.42f);
                Color light = new Color(1f, 0.94f, 0.82f, 0.92f);
                DrawRect(new Rect(cx - dot - 1.2f * s, cy - dot - 1.2f * s, (dot + 1.2f * s) * 2f, (dot + 1.2f * s) * 2f), dark);
                DrawRect(new Rect(cx - dot, cy - dot, dot * 2f, dot * 2f), light);
                float gap = 5.5f * s, len = 4.5f * s;
                DrawRect(new Rect(cx - len * 0.5f, cy - gap - len, len, len), dark);
                DrawRect(new Rect(cx - len * 0.5f, cy + gap, len, len), dark);
                DrawRect(new Rect(cx - gap - len, cy - len * 0.5f, len, len), dark);
                DrawRect(new Rect(cx + gap, cy - len * 0.5f, len, len), dark);
                DrawRect(new Rect(cx - len * 0.5f, cy - gap - len, len, len), light);
                DrawRect(new Rect(cx - len * 0.5f, cy + gap, len, len), light);
                DrawRect(new Rect(cx - gap - len, cy - len * 0.5f, len, len), light);
                DrawRect(new Rect(cx + gap, cy - len * 0.5f, len, len), light);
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
            string sceneLabel = string.IsNullOrEmpty(currentHallName)
                ? "当前场景  ·  " + areaName
                : "当前展厅  ·  " + currentHallName;
            GUI.Label(new Rect(40f * s, 50f * s, 700f * s, 26f * s), sceneLabel + "    [" + floorTag + "]", subStyle);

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
                    "WASD 移动   Shift 加速   空格 跳跃   E 查看展品 / 开关门   Tab 鼠标导航   1-9 切换场景", hintStyle);
            }

            // ---- 交互提示：与展品提示共用同一位置；展品提示优先，避免两条提示叠在同一矩形
            string prompt = interactor != null ? interactor.Prompt : string.Empty;
            bool hasExhibitPrompt = !string.IsNullOrEmpty(ExhibitInteractor.ActivePrompt);
            if (!string.IsNullOrEmpty(prompt) && !hasExhibitPrompt)
            {
                promptStyle.fontSize = Mathf.RoundToInt(17f * s);
                float pw = Mathf.Min(w - 48f * s, 520f * s), ph = 40f * s;
                Rect pr = new Rect((w - pw) * 0.5f, dockRect.y - ph - 12f * s, pw, ph);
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
            int rows = n > 12 ? 2 : 1;
            int cols = Mathf.CeilToInt(n / (float)rows);
            float itemW = (dockRect.width - pad * 2f) / Mathf.Max(1, cols);
            float rowH = (dockRect.height - 14f * s - (rows - 1) * 4f * s) / rows;
            for (int i = 0; i < n; i++)
            {
                int row = i / cols;
                int col = i % cols;
                Rect ir = new Rect(dockRect.x + pad + col * itemW, dockRect.y + 7f * s + row * (rowH + 4f * s), itemW - 4f * s, rowH);
                bool isSel = i == selectedIndex;
                bool hover = unlocked && ir.Contains(mp);
                Color bg = isSel
                    ? new Color(0.92f, 0.62f, 0.22f, selectedFlash > 0f ? 0.95f : 0.82f)
                    : (hover ? new Color(1f, 1f, 1f, 0.16f) : new Color(1f, 1f, 1f, 0.045f));
                DrawRect(ir, bg);

                dockIndexStyle.fontSize = Mathf.RoundToInt(11f * s);
                dockIndexStyle.normal.textColor = isSel ? new Color(0.10f, 0.08f, 0.05f, 0.9f) : new Color(1f, 1f, 1f, 0.45f);
                GUI.Label(new Rect(ir.x, ir.y + 4f * s, ir.width, 16f * s), (i + 1).ToString(), dockIndexStyle);

                string dockTitle = hotspots[i].title;
                dockItemStyle.fontSize = Mathf.RoundToInt(15f * s);
                float titleW = dockItemStyle.CalcSize(new GUIContent(dockTitle)).x;
                float titleMaxW = Mathf.Max(24f * s, ir.width - 6f * s);
                if (titleW > titleMaxW)
                    dockItemStyle.fontSize = Mathf.Max(8, Mathf.FloorToInt(dockItemStyle.fontSize * titleMaxW / titleW));
                dockItemStyle.fontStyle = isSel ? FontStyle.Bold : FontStyle.Normal;
                dockItemStyle.normal.textColor = isSel ? new Color(0.08f, 0.07f, 0.05f, 1f) : new Color(1f, 1f, 1f, 0.90f);
                GUI.Label(new Rect(ir.x, ir.y + 24f * s, ir.width, ir.height - 26f * s), dockTitle, dockItemStyle);

                if (unlocked && GUI.Button(ir, GUIContent.none, GUIStyle.none))
                    TeleportTo(i);
            }

            // ---- 鼠标释放提示（有展品/门交互提示时让位，避免底部多层叠字）
            if (unlocked && !PointerOverUI && !minimapExpanded &&
                string.IsNullOrEmpty(prompt) && !hasExhibitPrompt)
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
            var usedLabels = expanded ? new System.Collections.Generic.List<Rect>() : null;
            for (int i = 0; i < rooms.Length; i++)
            {
                Rect rr = ClipRect(WorldRoomRect(rooms[i], toScreen), canvas);
                if (rr.width <= 0f || rr.height <= 0f) continue;
                bool stairs = rooms[i].name.IndexOf("大楼梯", System.StringComparison.Ordinal) >= 0
                           || rooms[i].name.IndexOf("大台阶", System.StringComparison.Ordinal) >= 0;
                bool special = rooms[i].name.IndexOf("特别展", System.StringComparison.Ordinal) >= 0;
                Color fill = stairs ? new Color(0.35f, 0.30f, 0.22f, expanded ? 0.85f : 0.78f)
                    : special ? new Color(0.31f, 0.24f, 0.27f, expanded ? 0.84f : 0.70f)
                    : (floor == 2 ? new Color(0.20f, 0.30f, 0.36f, expanded ? 0.88f : 0.72f) : new Color(0.22f, 0.28f, 0.30f, expanded ? 0.88f : 0.72f));
                DrawRect(rr, fill);
                DrawBorder(rr, new Color(1f, 0.86f, 0.62f, expanded ? 0.48f : 0.34f), 1f * s);
                if (expanded)
                {
                    mapLabelStyle.fontSize = Mathf.RoundToInt(11f * s);
                    mapLabelStyle.alignment = TextAnchor.UpperLeft;
                    mapLabelStyle.normal.textColor = new Color(1f, 0.92f, 0.78f, 0.86f);
                    Vector2 rsz = mapLabelStyle.CalcSize(new GUIContent(rooms[i].name));
                    float rlw = Mathf.Min(rr.width - 8f * s, rsz.x + 4f * s);
                    bool thin = rr.height < 36f * s;
                    Rect rl = thin
                        ? new Rect(rr.center.x - rlw * 0.5f, rr.y - 17f * s, rlw, 17f * s)
                        : new Rect(rr.x + 4f * s, rr.y + 3f * s, rlw, 18f * s);
                    rl.x = Mathf.Clamp(rl.x, canvas.xMin + 3f * s, Mathf.Max(canvas.xMin + 3f * s, canvas.xMax - rl.width - 3f * s));
                    rl.y = Mathf.Clamp(rl.y, canvas.yMin + 3f * s, Mathf.Max(canvas.yMin + 3f * s, canvas.yMax - rl.height - 3f * s));
                    GUI.Label(rl, rooms[i].name, mapLabelStyle);
                    if (rl.width > 0f) usedLabels.Add(rl);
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
                        // 编号与底部热点栏一一对应；展开地图只显示「最近热点」文字，避免长厅入口 4 个热点标签叠成一片。
                        if (nearPlayer && FlatDistanceWorld(MapPlayerPos(), hs.position) < 24f)
                        {
                            string label = hs.title;
                            mapLabelStyle.fontSize = Mathf.RoundToInt(12f * s);
                            mapLabelStyle.normal.textColor = new Color(1f, 0.88f, 0.62f, 1f);
                            Vector2 lsize = mapLabelStyle.CalcSize(new GUIContent(label));
                            float lw = lsize.x + 8f * s, lh = 21f * s, gap = 10f * s;
                            float[] candX = { sp.x + gap, sp.x - gap - lw, sp.x - lw * 0.5f, sp.x + gap, sp.x - gap - lw, sp.x - lw * 0.5f };
                            float[] candY = { sp.y - lh * 0.5f, sp.y - lh * 0.5f, sp.y - lh - gap, sp.y + gap, sp.y - lh - gap, sp.y + gap };
                            Rect lr = new Rect(sp.x + gap, sp.y - lh * 0.5f, lw, lh);
                            for (int ci = 0; ci < candX.Length; ci++)
                            {
                                Rect cand = new Rect(candX[ci], candY[ci], lw, lh);
                                if (cand.xMin < canvas.xMin + 4f * s || cand.xMax > canvas.xMax - 4f * s
                                    || cand.yMin < canvas.yMin + 4f * s || cand.yMax > canvas.yMax - 4f * s) continue;
                                bool hit = false;
                                for (int u = 0; u < usedLabels.Count; u++)
                                {
                                    Rect o = usedLabels[u];
                                    if (cand.xMin < o.xMax + 3f * s && cand.xMax > o.xMin - 3f * s
                                        && cand.yMin < o.yMax + 3f * s && cand.yMax > o.yMin - 3f * s) { hit = true; break; }
                                }
                                if (!hit) { lr = cand; break; }
                            }
                            lr.x = Mathf.Clamp(lr.x, canvas.xMin + 4f * s, Mathf.Max(canvas.xMin + 4f * s, canvas.xMax - lr.width - 4f * s));
                            lr.y = Mathf.Clamp(lr.y, canvas.yMin + 4f * s, Mathf.Max(canvas.yMin + 4f * s, canvas.yMax - lr.height - 4f * s));
                            DrawRect(new Rect(lr.x - 2f * s, lr.y, lr.width, lr.height), new Color(0.02f, 0.03f, 0.04f, 0.86f));
                            mapLabelStyle.alignment = TextAnchor.MiddleLeft;
                            GUI.Label(lr, label, mapLabelStyle);
                            usedLabels.Add(lr);
                        }
                    }
                    else if (nearPlayer && FlatDistanceWorld(MapPlayerPos(), hs.position) < 10f)
                    {
                        mapLabelStyle.fontSize = Mathf.RoundToInt(10f * s);
                        mapLabelStyle.alignment = TextAnchor.MiddleCenter;
                        mapLabelStyle.normal.textColor = new Color(1f, 0.9f, 0.7f, 0.92f);
                        Rect clr = new Rect(sp.x - 58f * s, sp.y - 33f * s, 116f * s, 16f * s);
                        DrawRect(new Rect(clr.x + 2f * s, clr.y, clr.width - 4f * s, clr.height), new Color(0.02f, 0.03f, 0.04f, 0.62f));
                        GUI.Label(clr, hs.title, mapLabelStyle);
                    }
                }
            }

            // 玩家位置与朝向箭头（始终显示在地图对应坐标；暗底圆环 + 亮黄箭头）
            Vector3 ppos = MapPlayerPos();
            Vector2 pp = toScreen(ppos);
            if (canvas.Contains(pp))
            {
                DrawRect(new Rect(pp.x - 10f * s, pp.y - 10f * s, 20f * s, 20f * s), new Color(0f, 0f, 0f, 0.42f));
                DrawBorder(new Rect(pp.x - 10f * s, pp.y - 10f * s, 20f * s, 20f * s), new Color(1f, 0.92f, 0.45f, 0.55f), 1f * s);
                Matrix4x4 old = GUI.matrix;
                GUIUtility.RotateAroundPivot(MapPlayerYaw(), pp);
                Color arrow = new Color(1f, 0.92f, 0.45f, 1f);
                DrawRect(new Rect(pp.x - 2.6f * s, pp.y - 4f * s, 5.2f * s, 13f * s), arrow);
                DrawRect(new Rect(pp.x - 6f * s, pp.y - 9f * s, 12f * s, 5f * s), arrow);
                DrawRect(new Rect(pp.x - 3.6f * s, pp.y - 13f * s, 7.2f * s, 4.5f * s), arrow);
                GUI.matrix = old;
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
            // 紧凑小地图改为整层适配（与展开图一致），避免站在北侧大厅/特别展时只看到一块空黑底
            float mmFit = Mathf.Min((minimapCanvasRect.width - 10f * s) / (MapWorldMaxX - MapWorldMinX),
                                    (minimapCanvasRect.height - 10f * s) / (MapWorldMaxZ - MapWorldMinZ));
            float mmCx = (MapWorldMinX + MapWorldMaxX) * 0.5f, mmCz = (MapWorldMinZ + MapWorldMaxZ) * 0.5f;
            Vector2 center = minimapCanvasRect.center;
            System.Func<Vector3, Vector2> toScreen = delegate(Vector3 world)
            {
                return new Vector2(center.x + (world.x - mmCx) * mmFit, center.y - (world.z - mmCz) * mmFit);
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

            // 图例：左上角深色条，说明玩家/展品/热点/展厅
            {
                float lx = mapCanvasRect.x + 10f * s, ly = mapCanvasRect.y + 9f * s;
                Rect lg = new Rect(lx, ly, 236f * s, 23f * s);
                DrawRect(lg, new Color(0.02f, 0.03f, 0.04f, 0.82f));
                DrawBorder(lg, new Color(1f, 1f, 1f, 0.14f), 1f * s);
                mapLabelStyle.fontSize = Mathf.RoundToInt(11f * s);
                mapLabelStyle.alignment = TextAnchor.MiddleLeft;
                mapLabelStyle.normal.textColor = new Color(1f, 1f, 1f, 0.84f);
                float lgx = lx + 8f * s, lgy = ly + 7f * s;
                DrawRect(new Rect(lgx, lgy, 8f * s, 8f * s), new Color(1f, 0.92f, 0.45f, 1f));
                lgx += 12f * s; GUI.Label(new Rect(lgx, ly, 28f * s, 23f * s), "玩家", mapLabelStyle); lgx += 30f * s;
                DrawRect(new Rect(lgx, lgy, 8f * s, 8f * s), new Color(1f, 0.78f, 0.36f, 1f));
                lgx += 12f * s; GUI.Label(new Rect(lgx, ly, 28f * s, 23f * s), "展品", mapLabelStyle); lgx += 30f * s;
                DrawRect(new Rect(lgx, lgy, 8f * s, 8f * s), new Color(0.86f, 0.90f, 0.94f, 1f));
                lgx += 12f * s; GUI.Label(new Rect(lgx, ly, 28f * s, 23f * s), "热点", mapLabelStyle); lgx += 30f * s;
                DrawRect(new Rect(lgx, lgy, 8f * s, 8f * s), new Color(0.22f, 0.30f, 0.34f, 1f));
                lgx += 12f * s; GUI.Label(new Rect(lgx, ly, 28f * s, 23f * s), "展厅", mapLabelStyle);
            }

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

            mapTitleStyle.fontSize = Mathf.RoundToInt(11.5f * s);
            mapTitleStyle.normal.textColor = new Color(1f, 1f, 1f, 0.68f);
            string floorName = mapFloor == 2 ? "2F · 二层（大楼梯 / 平台 / 中廊 / 兽首厅 / 吉金礼器厅）" : "1F · 一层（四纵厅 / 特别展区 / 北大厅）";
            string dynLine = string.Empty;
            HallManager hm = HallManager.Instance;
            if (hm != null && hm.Halls != null)
            {
                var dynNames = new System.Collections.Generic.List<string>();
                for (int di = 0; di < hm.Halls.Count; di++)
                {
                    HallDto hd = hm.Halls[di];
                    if (hd != null && hd.is_dynamic && !string.IsNullOrEmpty(hd.name)) dynNames.Add(hd.name);
                }
                if (dynNames.Count > 0)
                {
                    if (dynNames.Count <= 2)
                        dynLine = "  ·  动态厅：" + string.Join(" / ", dynNames) + "（F2 导航）";
                    else
                        dynLine = "  ·  动态厅 " + dynNames.Count + " 个（F2 导航）";
                }
            }
            string footLeft = floorName + dynLine;
            GUI.Label(new Rect(panel.x + 20f * s, panel.yMax - 38f * s, panel.width * 0.64f - 20f * s, 28f * s), footLeft, mapTitleStyle);
            mapLabelStyle.fontSize = Mathf.RoundToInt(11.5f * s);
            mapLabelStyle.alignment = TextAnchor.MiddleRight;
            mapLabelStyle.normal.textColor = new Color(1f, 1f, 1f, 0.62f);
            GUI.Label(new Rect(panel.x + panel.width * 0.64f, panel.yMax - 38f * s, panel.width * 0.36f - 20f * s, 28f * s),
                "滚轮缩放 · 拖动平移 · 点击热点传送", mapLabelStyle);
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
