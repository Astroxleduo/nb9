using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展厅主题外观（编辑器固化到 _Halls/Hall_&lt;id&gt;，场景未固化时由 HallManager 运行时生成到 _HallStage）：
    ///   - 入口上方吊牌（主题色描边 + 编号 + 展厅名 + 主题）；
    ///   - 入口右侧「展厅名牌」：编号 / 展厅名 / 主题 / 年代 / 代表文物 / 展品数；
    ///   - 入口左侧「展厅故事线」牌：把该厅故事线按行宽折行后完整展示；
    ///   - 主题色地毯、入口立柱与主题色点光源；
    ///   - 第一展厅（镇馆之宝）：展区背景三联屏风 + 两侧立柱；
    ///   - 第二展厅（主题轮展）：按分组生成 Group_&lt;gid&gt; 子节点，每组有独立的主题吊牌、分组展牌、
    ///     地毯、立柱、主题陈设（青瓷窑火 / 海晏堂宫墙 / 竹木陶格栅）与主题色点光，运行时只激活当前组。
    /// 文字均为世界空间 TextMesh（ExhibitStyle 同款字体与 NB9/Text3D 立体安全着色器）。
    /// </summary>
    public static class HallSignage
    {
        public const string StageRootName = "_HallStage";
        public const string GroupNodePrefix = "Group_";

        /// <summary>材质工厂：key 为稳定的材质键，返回持久化（编辑器固化）或运行时（ExhibitStyle.Mat）材质。</summary>
        public delegate Material MatFactory(string key, Color color, float smoothness, float metallic);

        class HallStyle
        {
            public HallDto hall;
            public float floorY;
            public Color accent;
            public Color ambient;
            public Material signBack;
            public Material accentMat;
            public Material carpetMat;
            public Material panelMat;
            public Material goldMat;
        }

        // ------------------------------------------------------------------ 公共入口
        /// <summary>运行时生成（材质为临时材质，用于场景里尚未固化静态展厅时的回退）。</summary>
        public static Transform Build(Transform parent, HallDto hall, int index, int count)
        {
            return Build(parent, hall, index, count, DefaultMatFactory());
        }

        public static MatFactory DefaultMatFactory()
        {
            MatFactory factory = delegate(string key, Color color, float smoothness, float metallic)
            {
                return ExhibitStyle.Mat("Hall_" + key, color, smoothness, metallic);
            };
            return factory;
        }

        /// <summary>
        /// 生成展厅外观。传入材质工厂（编辑器固化时写 Assets/Materials/Halls 下的 .mat；
        /// 运行时回退用 ExhibitStyle.Mat 缓存）。第二展厅会额外生成全部 Group_&lt;gid&gt; 子节点，
        /// 只激活当前分组（hall.active_group → hall.default_group → 第一组）。
        /// </summary>
        public static Transform Build(Transform parent, HallDto hall, int index, int count, MatFactory mats)
        {
            if (parent == null || hall == null) return null;
            if (mats == null) mats = DefaultMatFactory();
            GameObject root = new GameObject(StageRootName);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            Transform t = root.transform;

            Color accent = HallCatalog.ParseHex(hall.color, ExhibitStyle.TextAmberColor);
            Color ambient = HallCatalog.ParseHex(hall.ambient, Color.white);
            Color floorCol = HallCatalog.ParseHex(hall.floor_color, new Color(0.2f, 0.18f, 0.15f, 1f));
            string prefix = "hall_" + hall.id + "_";
            var style = new HallStyle
            {
                hall = hall,
                floorY = hall.EntryPosition().y - 0.06f,
                accent = accent,
                ambient = ambient,
                signBack = mats("signback", ExhibitStyle.SignBackColor, 0.04f, 0f),
                accentMat = mats(prefix + "accent", accent, 0.28f, 0.18f),
                carpetMat = mats(prefix + "carpet", Color.Lerp(accent, Color.black, 0.55f), 0.08f, 0f),
                panelMat = mats(prefix + "panel", Color.Lerp(floorCol, Color.black, 0.35f), 0.12f, 0.05f),
                goldMat = mats(prefix + "gold", Color.Lerp(accent, new Color(0.95f, 0.80f, 0.46f, 1f), 0.6f), 0.42f, 0.45f)
            };

            Vector3 entry = hall.EntryPosition();
            float yaw = hall.EntryYaw();
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 forward = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            float floorY = style.floorY;

            if (!hall.HasGroups())
            {
                BuildFascia(t, hall, index, Mathf.Max(1, count), floorY, entry + forward * 0.55f, yaw, accent, style.accentMat, style.signBack);
                BuildTitleBoard(t, hall, index, Mathf.Max(1, count), floorY, entry + right * 2.55f + forward * 1.65f, yaw - 22f, style.accentMat, style.signBack);
                BuildStoryBoard(t, hall, floorY, entry - right * 2.65f + forward * 2.55f, yaw + 22f, style.accentMat, style.signBack);
                BuildEntryCarpet(t, entry, forward, floorY, 1.6f, 5.2f, style.carpetMat);
                BuildPillarPair(t, entry, right, forward, floorY, 1.55f, 1.25f, style.accentMat, style.signBack, style.goldMat);
                BuildHallBackdrop(t, style);
                BuildGlow(t, new Vector3(entry.x + forward.x * 2.6f, floorY + 2.5f, entry.z + forward.z * 2.6f), style.ambient, style.accent, 12.5f, 1.25f);
            }
            else
            {
                // 展厅级：顶部吊牌（展厅名）+ 左侧故事线牌（含分组目录）+ 入口地毯 + 入口立柱
                BuildHallHeaderFascia(t, hall, index, Mathf.Max(1, count), floorY, entry + forward * 0.55f, yaw, style.accentMat, style.signBack);
                BuildHallStoryBoard(t, hall, floorY, entry - right * 2.75f + forward * 2.6f, yaw + 22f, style.accentMat, style.signBack);
                BuildEntryCarpet(t, entry, forward, floorY, 1.9f, 5.6f, style.carpetMat);
                BuildPillarPair(t, entry, right, forward, floorY, 1.85f, 1.25f, style.accentMat, style.signBack, style.goldMat);

                string activeGroupId = !string.IsNullOrEmpty(hall.active_group) ? hall.active_group : hall.default_group;
                if (hall.FindGroup(activeGroupId) == null && hall.GroupCount() > 0) activeGroupId = hall.groups[0].id;
                for (int gi = 0; gi < hall.GroupCount(); gi++)
                {
                    HallGroupDto g = hall.groups[gi];
                    if (g == null) continue;
                    BuildGroupNode(t, hall, g, gi, mats, floorY, activeGroupId);
                }
            }

            Nb9Log.V("[Hall] 展厅外观已生成：" + hall.name + "（" + hall.id + "，分组=" + hall.GroupCount() +
                      "，主题色 #" + ColorUtility.ToHtmlStringRGB(accent) + "）");
            return t;
        }

        /// <summary>切换某展厅根节点下的当前分组（只切换 Group_&lt;gid&gt; 的激活状态）；找到分组节点返回 true。</summary>
        public static bool SetActiveGroup(Transform hallRoot, string groupId)
        {
            if (hallRoot == null) return false;
            HallStaticMarker[] markers = hallRoot.GetComponentsInChildren<HallStaticMarker>(true);
            bool found = false;
            bool anyOn = false;
            for (int i = 0; i < markers.Length; i++)
            {
                HallStaticMarker m = markers[i];
                if (m == null || string.IsNullOrEmpty(m.groupId) || m.gameObject == hallRoot.gameObject) continue;
                found = true;
                bool on = m.groupId == groupId;
                if (on) anyOn = true;
                if (m.gameObject.activeSelf != on) m.gameObject.SetActive(on);
            }
            if (found && !anyOn)
            {
                // 请求的组不存在：回退到第一个分组，避免整厅空白
                for (int i = 0; i < markers.Length; i++)
                {
                    HallStaticMarker m = markers[i];
                    if (m == null || string.IsNullOrEmpty(m.groupId) || m.gameObject == hallRoot.gameObject) continue;
                    m.gameObject.SetActive(true);
                    break;
                }
            }
            return found;
        }

        /// <summary>当前激活的分组 id（找不到返回空串）。</summary>
        public static string ActiveGroupOf(Transform hallRoot)
        {
            if (hallRoot == null) return string.Empty;
            HallStaticMarker[] markers = hallRoot.GetComponentsInChildren<HallStaticMarker>(true);
            for (int i = 0; i < markers.Length; i++)
            {
                HallStaticMarker m = markers[i];
                if (m != null && !string.IsNullOrEmpty(m.groupId) && m.gameObject.activeSelf) return m.groupId;
            }
            return string.Empty;
        }

        // ------------------------------------------------------------------ 第一展厅：展区背景三联屏
        static void BuildHallBackdrop(Transform parent, HallStyle s)
        {
            float floorY = s.floorY;
            // 展品排布：x = -9.5, -4.75, 0, 4.75, 9.5，z ≈ -44 ~ -40.5；观众从入口 z=-55 朝 +z 观看，
            // 屏风要放在展品背后（z 更大的一侧，z = -37.2），不能挡在入口与展品之间
            const float z = -37.2f;
            float[] xs = { -7.4f, 0f, 7.4f };
            for (int i = 0; i < xs.Length; i++)
            {
                float cx = 0f + (xs[i] - 0f);
                ExhibitStyle.CreatePlate(parent, "HallScreen", 6.6f, 3.15f, 0.12f, s.panelMat).position = new Vector3(cx, floorY + 1.575f, z);
                ExhibitStyle.CreatePlate(parent, "HallScreenTrim", 6.6f, 0.075f, 0.18f, s.accentMat).position = new Vector3(cx, floorY + 3.17f, z - 0.02f);
                ExhibitStyle.CreatePlate(parent, "HallScreenBase", 6.6f, 0.14f, 0.22f, s.accentMat).position = new Vector3(cx, floorY + 0.07f, z - 0.03f);
            }
            // 屏风前四根细柱（展厅中轴两侧），把 5 件展品收拢成一条展线
            float[] px = { -12.6f, -2.4f, 2.4f, 12.6f };
            for (int i = 0; i < px.Length; i++)
            {
                ExhibitStyle.CreateCylinder(parent, "HallPylonBase", 0.17f, 0.12f, new Vector3(px[i], floorY + 0.06f, -43.4f), s.signBack);
                ExhibitStyle.CreateCylinder(parent, "HallPylon", 0.055f, 2.9f, new Vector3(px[i], floorY + 1.55f, -43.4f), s.accentMat);
                ExhibitStyle.CreatePlate(parent, "HallPylonCap", 0.24f, 0.07f, 0.24f, s.goldMat).position = new Vector3(px[i], floorY + 3.03f, -43.4f);
            }
            // 展区地毯（把 5 件展品串成一条）
            ExhibitStyle.CreatePlate(parent, "HallRug", 24.0f, 0.012f, 5.2f, s.carpetMat).position = new Vector3(0f, floorY + 0.014f, -42.4f);
        }

        // ------------------------------------------------------------------ 入口上方吊牌（第一展厅）
        static void BuildFascia(Transform parent, HallDto hall, int index, int count, float floorY, Vector3 pos, float yaw, Color accent, Material accentMat, Material signBackMat)
        {
            const float w = 3.05f, h = 0.64f;
            GameObject node = new GameObject("HallFascia");
            node.transform.SetParent(parent, false);
            node.transform.position = new Vector3(pos.x, floorY + 2.86f, pos.z);
            node.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = node.transform;

            ExhibitStyle.CreatePlate(t, "Plate", w, h, 0.05f, signBackMat);
            ExhibitStyle.CreatePlate(t, "TrimTop", w, 0.045f, 0.02f, accentMat).localPosition = new Vector3(0f, h * 0.5f - 0.0225f, -0.034f);
            ExhibitStyle.CreatePlate(t, "TrimBottom", w, 0.045f, 0.02f, accentMat).localPosition = new Vector3(0f, -h * 0.5f + 0.0225f, -0.034f);

            float left = -w * 0.5f + 0.18f;
            float right = w * 0.5f - 0.18f;
            float textZ = -0.033f;

            TextMesh num = ExhibitStyle.CreateText("Index", "HALL " + (index + 1).ToString("00"), accent, TextAnchor.MiddleLeft, TextAlignment.Left);
            Vector2 nSize = ExhibitStyle.Fit(num, 0.62f, 0.16f);
            ExhibitStyle.Attach(num, t, new Vector3(left, 0.075f, textZ));

            float titleX = left + Mathf.Max(nSize.x, 0.56f) + 0.18f;
            TextMesh title = ExhibitStyle.CreateText("Title", hall.name ?? string.Empty, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(title, right - titleX, 0.24f);
            ExhibitStyle.Attach(title, t, new Vector3(titleX, 0.085f, textZ));

            TextMesh note = ExhibitStyle.CreateText("Note", (hall.theme ?? string.Empty) + " · 第 " + (index + 1) + " / " + count + " 展厅", ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(note, right - titleX, 0.085f);
            ExhibitStyle.Attach(note, t, new Vector3(titleX, -0.16f, textZ));
        }

        // ------------------------------------------------------------------ 展厅名牌（入口右侧，第一展厅）
        static void BuildTitleBoard(Transform parent, HallDto hall, int index, int count, float floorY, Vector3 pos, float yaw, Material accentMat, Material signBackMat)
        {
            const float boardW = 1.88f, boardH = 1.30f, boardCy = 1.50f, padX = 0.17f, textZ = -0.036f;
            float left = -boardW * 0.5f + padX;
            float maxW = boardW - padX * 2f;
            float top = boardCy + boardH * 0.5f;

            GameObject node = new GameObject("HallTitleBoard");
            node.transform.SetParent(parent, false);
            node.transform.position = new Vector3(pos.x, floorY, pos.z);
            node.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = node.transform;

            ExhibitStyle.CreatePlate(t, "Base", 0.86f, 0.07f, 0.46f, signBackMat).localPosition = new Vector3(0f, 0.035f, 0.02f);
            ExhibitStyle.CreatePlate(t, "Post", 0.16f, 0.78f, 0.12f, signBackMat).localPosition = new Vector3(0f, 0.42f, 0.03f);
            ExhibitStyle.CreatePlate(t, "Board", boardW, boardH, 0.06f, signBackMat).localPosition = new Vector3(0f, boardCy, 0f);
            ExhibitStyle.CreatePlate(t, "Accent", 0.055f, boardH, 0.02f, accentMat).localPosition = new Vector3(-boardW * 0.5f + 0.04f, boardCy, -0.04f);

            TextMesh eyebrow = ExhibitStyle.CreateText("Eyebrow", "HALL 0" + (index + 1) + " / 0" + count + " · 主题展厅", ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(eyebrow, maxW, 0.058f);
            ExhibitStyle.Attach(eyebrow, t, new Vector3(left, top - 0.125f, textZ));

            TextMesh title = ExhibitStyle.CreateText("Title", hall.name ?? string.Empty, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(title, maxW, 0.165f);
            ExhibitStyle.Attach(title, t, new Vector3(left, top - 0.29f, textZ));

            TextMesh theme = ExhibitStyle.CreateText("Theme", hall.theme ?? string.Empty, ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(theme, maxW, 0.080f);
            ExhibitStyle.Attach(theme, t, new Vector3(left, top - 0.435f, textZ));

            ExhibitStyle.CreatePlate(t, "Divider", maxW, 0.008f, 0.012f, signBackMat).localPosition = new Vector3(0f, top - 0.515f, -0.034f);

            TextMesh era = ExhibitStyle.CreateText("Era", "年代：" + (string.IsNullOrEmpty(hall.era) ? "不限" : hall.era), ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(era, maxW, 0.080f);
            ExhibitStyle.Attach(era, t, new Vector3(left, top - 0.615f, textZ));

            string highlights = BuildHighlightsText(hall);
            if (!string.IsNullOrEmpty(highlights))
            {
                TextMesh hl = ExhibitStyle.CreateText("Highlights", "代表文物：" + highlights, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
                ExhibitStyle.Fit(hl, maxW, 0.080f);
                ExhibitStyle.Attach(hl, t, new Vector3(left, top - 0.745f, textZ));
            }

            string footerText = hall.supports_disassembly
                ? "共 " + hall.ExhibitCount() + " 件 · 每件可语音导览 + 动画拆解\n对准展品按 E / 扳机 查看"
                : "共 " + hall.ExhibitCount() + " 件展品 · 走进本厅边界自动按需加载\n对准展品按 E / 扳机 查看";
            TextMesh footer = ExhibitStyle.CreateText("Footer", footerText, ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            footer.lineSpacing = 1.16f;
            ExhibitStyle.Fit(footer, maxW, 0.115f);
            ExhibitStyle.Attach(footer, t, new Vector3(left, top - 1.105f, textZ));
        }

        // ------------------------------------------------------------------ 故事线牌（入口左侧，第一展厅）
        static void BuildStoryBoard(Transform parent, HallDto hall, float floorY, Vector3 pos, float yaw, Material accentMat, Material signBackMat)
        {
            const float boardW = 2.20f, boardH = 1.64f, boardCy = 1.56f, padX = 0.17f, textZ = -0.036f;
            float left = -boardW * 0.5f + padX;
            float maxW = boardW - padX * 2f;
            float top = boardCy + boardH * 0.5f;
            float bottom = boardCy - boardH * 0.5f;

            GameObject node = new GameObject("HallStoryBoard");
            node.transform.SetParent(parent, false);
            node.transform.position = new Vector3(pos.x, floorY, pos.z);
            node.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = node.transform;

            ExhibitStyle.CreatePlate(t, "Base", 0.96f, 0.075f, 0.48f, signBackMat).localPosition = new Vector3(0f, 0.037f, 0.02f);
            ExhibitStyle.CreatePlate(t, "Post", 0.18f, 0.78f, 0.12f, signBackMat).localPosition = new Vector3(0f, 0.42f, 0.03f);
            ExhibitStyle.CreatePlate(t, "Board", boardW, boardH, 0.06f, signBackMat).localPosition = new Vector3(0f, boardCy, 0f);
            ExhibitStyle.CreatePlate(t, "Accent", 0.055f, boardH, 0.02f, accentMat).localPosition = new Vector3(-boardW * 0.5f + 0.04f, boardCy, -0.04f);

            TextMesh eyebrow = ExhibitStyle.CreateText("Eyebrow", "STORYLINE · 展厅故事线", ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(eyebrow, maxW, 0.058f);
            ExhibitStyle.Attach(eyebrow, t, new Vector3(left, top - 0.12f, textZ));

            string story = WrapText(hall.storyline ?? string.Empty, 21);
            TextMesh body = ExhibitStyle.CreateText("Story", story, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            body.lineSpacing = 1.30f;
            float bodyTop = top - 0.235f;
            float bodyMaxH = 0.98f;
            Vector2 fit = ExhibitStyle.Fit(body, maxW, bodyMaxH);
            ExhibitStyle.Attach(body, t, new Vector3(left, bodyTop - Mathf.Max(fit.y, 0.2f) * 0.5f, textZ));

            string highlights = BuildHighlightsText(hall);
            string footerText = string.IsNullOrEmpty(highlights)
                ? "共 " + hall.ExhibitCount() + " 件展品 · 主题色 " + (hall.color ?? "")
                : "代表文物：" + highlights;
            TextMesh footer = ExhibitStyle.CreateText("Footer", footerText, ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(footer, maxW, 0.075f);
            ExhibitStyle.Attach(footer, t, new Vector3(left, bottom + 0.135f, textZ));
        }

        // ------------------------------------------------------------------ 第二展厅：展厅级顶部吊牌（叠在分组吊牌上方）
        static void BuildHallHeaderFascia(Transform parent, HallDto hall, int index, int count, float floorY, Vector3 pos, float yaw, Material accentMat, Material signBackMat)
        {
            const float w = 3.5f, h = 0.54f;
            GameObject node = new GameObject("HallFascia");
            node.transform.SetParent(parent, false);
            node.transform.position = new Vector3(pos.x, floorY + 3.38f, pos.z);
            node.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = node.transform;

            ExhibitStyle.CreatePlate(t, "Plate", w, h, 0.05f, signBackMat);
            ExhibitStyle.CreatePlate(t, "TrimTop", w, 0.04f, 0.02f, accentMat).localPosition = new Vector3(0f, h * 0.5f - 0.02f, -0.034f);
            ExhibitStyle.CreatePlate(t, "TrimBottom", w, 0.04f, 0.02f, accentMat).localPosition = new Vector3(0f, -h * 0.5f + 0.02f, -0.034f);

            float left = -w * 0.5f + 0.18f;
            float right = w * 0.5f - 0.18f;
            float textZ = -0.033f;

            TextMesh num = ExhibitStyle.CreateText("Index", "HALL " + (index + 1).ToString("00"), ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            Vector2 nSize = ExhibitStyle.Fit(num, 0.60f, 0.14f);
            ExhibitStyle.Attach(num, t, new Vector3(left, 0f, textZ));

            float titleX = left + Mathf.Max(nSize.x, 0.56f) + 0.16f;
            TextMesh title = ExhibitStyle.CreateText("Title", hall.name ?? string.Empty, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(title, right - titleX, 0.22f);
            ExhibitStyle.Attach(title, t, new Vector3(titleX, 0.045f, textZ));

            TextMesh note = ExhibitStyle.CreateText("Note", (hall.theme ?? string.Empty) + " · " + hall.GroupCount() + " 组轮展 · 第 " + (index + 1) + " / " + count + " 展厅", ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(note, right - titleX, 0.075f);
            ExhibitStyle.Attach(note, t, new Vector3(titleX, -0.14f, textZ));
        }

        // ------------------------------------------------------------------ 第二展厅：展厅故事线牌（入口左侧，列出 3 个分组）
        static void BuildHallStoryBoard(Transform parent, HallDto hall, float floorY, Vector3 pos, float yaw, Material accentMat, Material signBackMat)
        {
            const float boardW = 2.26f, boardH = 1.72f, boardCy = 1.60f, padX = 0.17f, textZ = -0.036f;
            float left = -boardW * 0.5f + padX;
            float maxW = boardW - padX * 2f;
            float top = boardCy + boardH * 0.5f;
            float bottom = boardCy - boardH * 0.5f;

            GameObject node = new GameObject("HallStoryBoard");
            node.transform.SetParent(parent, false);
            node.transform.position = new Vector3(pos.x, floorY, pos.z);
            node.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = node.transform;

            ExhibitStyle.CreatePlate(t, "Base", 0.96f, 0.075f, 0.48f, signBackMat).localPosition = new Vector3(0f, 0.037f, 0.02f);
            ExhibitStyle.CreatePlate(t, "Post", 0.18f, 0.80f, 0.12f, signBackMat).localPosition = new Vector3(0f, 0.43f, 0.03f);
            ExhibitStyle.CreatePlate(t, "Board", boardW, boardH, 0.06f, signBackMat).localPosition = new Vector3(0f, boardCy, 0f);
            ExhibitStyle.CreatePlate(t, "Accent", 0.055f, boardH, 0.02f, accentMat).localPosition = new Vector3(-boardW * 0.5f + 0.04f, boardCy, -0.04f);

            TextMesh eyebrow = ExhibitStyle.CreateText("Eyebrow", "THEMED HALL · 主题轮展", ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(eyebrow, maxW, 0.056f);
            ExhibitStyle.Attach(eyebrow, t, new Vector3(left, top - 0.115f, textZ));

            string story = WrapText(hall.storyline ?? string.Empty, 23);
            TextMesh body = ExhibitStyle.CreateText("Story", story, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            body.lineSpacing = 1.28f;
            float bodyTop = top - 0.215f;
            float bodyMaxH = 0.78f;
            Vector2 fit = ExhibitStyle.Fit(body, maxW, bodyMaxH);
            ExhibitStyle.Attach(body, t, new Vector3(left, bodyTop - Mathf.Max(fit.y, 0.2f) * 0.5f, textZ));

            // 分组目录：01 青瓷 / 02 兽首 / 03 匠作（各 5 件）
            StringBuilder list = new StringBuilder();
            for (int i = 0; i < hall.GroupCount(); i++)
            {
                HallGroupDto g = hall.groups[i];
                if (g == null) continue;
                if (list.Length > 0) list.Append('\n');
                list.Append("0").Append(i + 1).Append('\u3000').Append(g.name).Append("（").Append(g.ExhibitCount()).Append(" 件）");
            }
            if (list.Length > 0)
            {
                TextMesh lanes = ExhibitStyle.CreateText("Groups", list.ToString(), ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
                lanes.lineSpacing = 1.22f;
                float lanesTop = top - 0.965f;
                float lanesMaxH = 0.42f;
                ExhibitStyle.Fit(lanes, maxW, lanesMaxH);
                ExhibitStyle.Attach(lanes, t, new Vector3(left, lanesTop - lanesMaxH * 0.5f, textZ));
            }

            TextMesh footer = ExhibitStyle.CreateText("Footer", "分组由后端控制，切换时展品与场景同步更换\n数字 8 进入本厅 · 数字 2 去第一展厅", ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            footer.lineSpacing = 1.16f;
            ExhibitStyle.Fit(footer, maxW, 0.105f);
            ExhibitStyle.Attach(footer, t, new Vector3(left, bottom + 0.165f, textZ));
        }

        // ------------------------------------------------------------------ 第二展厅：分组节点（吊牌 + 展牌 + 地毯 + 陈设 + 点光）
        static void BuildGroupNode(Transform parent, HallDto hall, HallGroupDto g, int gi, MatFactory mats, float floorY, string activeGroupId)
        {
            GameObject node = new GameObject(GroupNodePrefix + g.id);
            node.transform.SetParent(parent, false);
            node.transform.localPosition = Vector3.zero;
            node.transform.localRotation = Quaternion.identity;
            Transform t = node.transform;

            Color accent = HallCatalog.ParseHex(g.color, ExhibitStyle.TextAmberColor);
            Color ambient = HallCatalog.ParseHex(g.ambient, Color.white);
            Color floorCol = HallCatalog.ParseHex(g.floor_color, new Color(0.2f, 0.18f, 0.15f, 1f));
            string prefix = g.id + "_";
            Material signBack = mats("signback", ExhibitStyle.SignBackColor, 0.04f, 0f);
            Material accentMat = mats(prefix + "accent", accent, 0.26f, 0.18f);
            Material carpetMat = mats(prefix + "carpet", Color.Lerp(floorCol, accent, 0.22f), 0.08f, 0f);
            Material screenMat = mats(prefix + "screen", Color.Lerp(accent, Color.black, 0.66f), 0.16f, 0.06f);
            Material goldMat = mats(prefix + "gold", Color.Lerp(accent, new Color(0.96f, 0.80f, 0.45f, 1f), 0.6f), 0.44f, 0.5f);
            Material woodMat = mats(prefix + "wood", Color.Lerp(new Color(0.45f, 0.32f, 0.20f, 1f), accent, 0.15f), 0.12f, 0f);

            Vector3 entry = hall.EntryPosition();
            float yaw = hall.EntryYaw();
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 forward = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;

            BuildGroupFascia(t, g, gi, hall.GroupCount(), floorY, entry + forward * 0.55f, yaw, accent, accentMat, signBack);
            BuildGroupBoard(t, g, gi, hall.GroupCount(), floorY, entry + right * 2.85f + forward * 1.95f, yaw - 22f, accent, accentMat, goldMat, signBack, screenMat);

            // 入口到展区的地毯 + 展区大地毯（展位 x = -28,-24,-20,-16,-12，z = 42）
            Vector3 mid = entry + forward * 3.4f;
            ExhibitStyle.CreatePlate(t, "GroupCarpetEntry", 2.1f, 0.012f, 6.4f, carpetMat).position = new Vector3(mid.x, floorY + 0.016f, mid.z);
            ExhibitStyle.CreatePlate(t, "GroupRug", 22.4f, 0.012f, 4.6f, carpetMat).position = new Vector3(-20f, floorY + 0.014f, 42.2f);

            // 展区两侧立柱
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side < 0 ? -30.4f : -9.6f;
                ExhibitStyle.CreatePlate(t, "GroupPylonBase", 0.52f, 0.12f, 0.52f, signBack).position = new Vector3(x, floorY + 0.06f, 44.2f);
                ExhibitStyle.CreateCylinder(t, "GroupPylon", 0.16f, 3.3f, new Vector3(x, floorY + 1.71f, 44.2f), accentMat);
                ExhibitStyle.CreatePlate(t, "GroupPylonCap", 0.46f, 0.08f, 0.46f, goldMat).position = new Vector3(x, floorY + 3.42f, 44.2f);
            }

            // 主题陈设（按 scene_style 切换整组场景风格）
            string style = string.IsNullOrEmpty(g.scene_style) ? "generic" : g.scene_style;
            if (style == "celadon") BuildCeladonScene(t, floorY, accentMat, screenMat, carpetMat);
            else if (style == "palace") BuildPalaceScene(t, floorY, accentMat, screenMat, goldMat, woodMat);
            else if (style == "craft") BuildCraftScene(t, floorY, accentMat, screenMat, woodMat);
            else BuildGenericGroupScene(t, floorY, accentMat, screenMat);

            // 主题色点光（无阴影）
            BuildGlow(t, new Vector3(-20f, floorY + 2.75f, 39.2f), ambient, accent, 17f, 1.3f);

            HallStaticMarker marker = node.AddComponent<HallStaticMarker>();
            marker.hallId = hall.id;
            marker.groupId = g.id;
            marker.hallName = g.name;
            marker.hallIndex = gi;
            bool on = string.IsNullOrEmpty(activeGroupId) ? gi == 0 : activeGroupId == g.id;
            node.SetActive(on);
        }

        // 分组吊牌（叠在展厅吊牌下方）
        static void BuildGroupFascia(Transform parent, HallGroupDto g, int gi, int giCount, float floorY, Vector3 pos, float yaw, Color accent, Material accentMat, Material signBackMat)
        {
            const float w = 3.9f, h = 0.72f;
            GameObject node = new GameObject("GroupFascia");
            node.transform.SetParent(parent, false);
            node.transform.position = new Vector3(pos.x, floorY + 2.78f, pos.z);
            node.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = node.transform;

            ExhibitStyle.CreatePlate(t, "Plate", w, h, 0.05f, signBackMat);
            ExhibitStyle.CreatePlate(t, "TrimTop", w, 0.045f, 0.02f, accentMat).localPosition = new Vector3(0f, h * 0.5f - 0.0225f, -0.034f);
            ExhibitStyle.CreatePlate(t, "TrimBottom", w, 0.045f, 0.02f, accentMat).localPosition = new Vector3(0f, -h * 0.5f + 0.0225f, -0.034f);

            float left = -w * 0.5f + 0.18f;
            float right = w * 0.5f - 0.18f;
            float textZ = -0.033f;

            TextMesh num = ExhibitStyle.CreateText("Index", "GROUP 0" + (gi + 1), accent, TextAnchor.MiddleLeft, TextAlignment.Left);
            Vector2 nSize = ExhibitStyle.Fit(num, 0.66f, 0.15f);
            ExhibitStyle.Attach(num, t, new Vector3(left, 0.085f, textZ));

            float titleX = left + Mathf.Max(nSize.x, 0.58f) + 0.16f;
            TextMesh title = ExhibitStyle.CreateText("Title", g.name ?? string.Empty, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(title, right - titleX, 0.25f);
            ExhibitStyle.Attach(title, t, new Vector3(titleX, 0.09f, textZ));

            TextMesh note = ExhibitStyle.CreateText("Note", (g.theme ?? string.Empty) + " · 第 " + (gi + 1) + " / " + giCount + " 组 · " + g.ExhibitCount() + " 件", ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(note, right - titleX, 0.088f);
            ExhibitStyle.Attach(note, t, new Vector3(titleX, -0.17f, textZ));
        }

        // 分组展牌（入口右侧）
        static void BuildGroupBoard(Transform parent, HallGroupDto g, int gi, int giCount, float floorY, Vector3 pos, float yaw, Color accent, Material accentMat, Material goldMat, Material signBackMat, Material screenMat)
        {
            const float boardW = 1.96f, boardH = 1.56f, boardCy = 1.56f, padX = 0.17f, textZ = -0.036f;
            float left = -boardW * 0.5f + padX;
            float maxW = boardW - padX * 2f;
            float top = boardCy + boardH * 0.5f;

            GameObject node = new GameObject("GroupBoard");
            node.transform.SetParent(parent, false);
            node.transform.position = new Vector3(pos.x, floorY, pos.z);
            node.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = node.transform;

            ExhibitStyle.CreatePlate(t, "Base", 0.92f, 0.075f, 0.48f, signBackMat).localPosition = new Vector3(0f, 0.037f, 0.02f);
            ExhibitStyle.CreatePlate(t, "Post", 0.17f, 0.80f, 0.12f, signBackMat).localPosition = new Vector3(0f, 0.43f, 0.03f);
            ExhibitStyle.CreatePlate(t, "Board", boardW, boardH, 0.06f, signBackMat).localPosition = new Vector3(0f, boardCy, 0f);
            ExhibitStyle.CreatePlate(t, "Accent", 0.06f, boardH, 0.02f, accentMat).localPosition = new Vector3(-boardW * 0.5f + 0.045f, boardCy, -0.04f);
            ExhibitStyle.CreatePlate(t, "BoardTrim", 0.34f, 0.06f, 0.012f, goldMat).localPosition = new Vector3(-boardW * 0.5f + 0.25f, top - 0.075f, -0.04f);

            TextMesh eyebrow = ExhibitStyle.CreateText("Eyebrow", "GROUP 0" + (gi + 1) + " / 0" + giCount + " · 主题分组", accent, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(eyebrow, maxW, 0.058f);
            ExhibitStyle.Attach(eyebrow, t, new Vector3(left, top - 0.155f, textZ));

            TextMesh title = ExhibitStyle.CreateText("Title", g.name ?? string.Empty, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(title, maxW, 0.16f);
            ExhibitStyle.Attach(title, t, new Vector3(left, top - 0.325f, textZ));

            TextMesh theme = ExhibitStyle.CreateText("Theme", g.theme ?? string.Empty, ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(theme, maxW, 0.078f);
            ExhibitStyle.Attach(theme, t, new Vector3(left, top - 0.47f, textZ));

            ExhibitStyle.CreatePlate(t, "Divider", maxW, 0.008f, 0.012f, screenMat).localPosition = new Vector3(0f, top - 0.545f, -0.034f);

            TextMesh era = ExhibitStyle.CreateText("Era", "年代：" + (string.IsNullOrEmpty(g.era) ? "不限" : g.era), ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(era, maxW, 0.072f);
            ExhibitStyle.Attach(era, t, new Vector3(left, top - 0.63f, textZ));

            string story = WrapText(g.storyline ?? string.Empty, 22);
            TextMesh body = ExhibitStyle.CreateText("Story", story, ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            body.lineSpacing = 1.22f;
            float bodyTop = top - 0.735f;
            float bodyMaxH = 0.56f;
            Vector2 fit = ExhibitStyle.Fit(body, maxW, bodyMaxH);
            ExhibitStyle.Attach(body, t, new Vector3(left, bodyTop - Mathf.Max(fit.y, 0.15f) * 0.5f, textZ));

            string footerText = "本组 " + g.ExhibitCount() + " 件 · 后端切换分组，展品与场景同步更换";
            TextMesh footer = ExhibitStyle.CreateText("Footer", footerText, ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(footer, maxW, 0.058f);
            ExhibitStyle.Attach(footer, t, new Vector3(left, top - 1.44f, textZ));
        }

        // ---- 场景风格 1：青瓷窑火（三联青绿屏风 + 窑炉 + 青瓷瓶）
        static void BuildCeladonScene(Transform parent, float floorY, Material accentMat, Material screenMat, Material carpetMat)
        {
            const float z = 46.4f;
            float[] xs = { -26.6f, -20.0f, -13.4f };
            for (int i = 0; i < xs.Length; i++)
            {
                ExhibitStyle.CreatePlate(parent, "CeladonScreen", 6.3f, 3.1f, 0.12f, screenMat).position = new Vector3(xs[i], floorY + 1.55f, z);
                ExhibitStyle.CreatePlate(parent, "CeladonScreenBand", 6.3f, 0.075f, 0.18f, accentMat).position = new Vector3(xs[i], floorY + 3.12f, z - 0.02f);
                ExhibitStyle.CreatePlate(parent, "CeladonScreenWave", 6.3f, 0.06f, 0.16f, accentMat).position = new Vector3(xs[i], floorY + 0.34f, z - 0.02f);
            }
            // 两侧「窑炉」：鼓腹圆窑 + 青釉口沿
            float[] kx = { -31.2f, -8.8f };
            for (int i = 0; i < kx.Length; i++)
            {
                ExhibitStyle.CreateCylinder(parent, "CeladonKiln", 0.58f, 1.15f, new Vector3(kx[i], floorY + 0.575f, 45.4f), screenMat);
                ExhibitStyle.CreatePlate(parent, "CeladonKilnRim", 1.32f, 0.08f, 1.32f, accentMat).position = new Vector3(kx[i], floorY + 1.18f, 45.4f);
                ExhibitStyle.CreateCylinder(parent, "CeladonVase", 0.19f, 1.0f, new Vector3(kx[i] + (i == 0 ? 0.9f : -0.9f), floorY + 0.5f, 41.4f), accentMat);
            }
        }

        // ---- 场景风格 2：海晏堂（红墙金柱 + 宫灯 + 石阶）
        static void BuildPalaceScene(Transform parent, float floorY, Material accentMat, Material screenMat, Material goldMat, Material woodMat)
        {
            const float z = 46.6f;
            float[] xs = { -27.8f, -22.6f, -17.4f, -12.2f };
            for (int i = 0; i < xs.Length; i++)
            {
                ExhibitStyle.CreatePlate(parent, "PalaceWall", 5.1f, 3.5f, 0.14f, screenMat).position = new Vector3(xs[i], floorY + 1.75f, z);
                ExhibitStyle.CreatePlate(parent, "PalaceWallCap", 5.1f, 0.11f, 0.22f, goldMat).position = new Vector3(xs[i], floorY + 3.55f, z - 0.03f);
                ExhibitStyle.CreatePlate(parent, "PalaceWallBand", 5.1f, 0.08f, 0.2f, goldMat).position = new Vector3(xs[i], floorY + 0.42f, z - 0.03f);
            }
            float[] cols = { -30.4f, -24.6f, -15.4f, -9.6f };
            for (int i = 0; i < cols.Length; i++)
            {
                ExhibitStyle.CreatePlate(parent, "PalaceColBase", 0.48f, 0.14f, 0.48f, screenMat).position = new Vector3(cols[i], floorY + 0.07f, 45.7f);
                ExhibitStyle.CreateCylinder(parent, "PalaceCol", 0.15f, 3.7f, new Vector3(cols[i], floorY + 1.85f, 45.7f), goldMat);
            }
            float[] lx = { -29.3f, -10.7f };
            for (int i = 0; i < lx.Length; i++)
            {
                ExhibitStyle.CreateCylinder(parent, "PalaceLantern", 0.25f, 0.54f, new Vector3(lx[i], floorY + 2.42f, 43.3f), goldMat);
                ExhibitStyle.CreatePlate(parent, "PalaceLanternTop", 0.6f, 0.06f, 0.6f, screenMat).position = new Vector3(lx[i], floorY + 2.73f, 43.3f);
                ExhibitStyle.CreatePlate(parent, "PalaceLanternBottom", 0.56f, 0.06f, 0.56f, screenMat).position = new Vector3(lx[i], floorY + 2.12f, 43.3f);
            }
            // 展品后方的汉白玉石阶
            ExhibitStyle.CreatePlate(parent, "PalaceStep", 21.0f, 0.1f, 0.72f, goldMat).position = new Vector3(-20f, floorY + 0.05f, 45.0f);
            ExhibitStyle.CreatePlate(parent, "PalaceStepTop", 14.0f, 0.08f, 0.5f, accentMat).position = new Vector3(-20f, floorY + 0.09f, 45.62f);
        }

        // ---- 场景风格 3：竹木陶（竹竿屏 + 木格架 + 陶罐）
        static void BuildCraftScene(Transform parent, float floorY, Material accentMat, Material screenMat, Material woodMat)
        {
            const float z = 46.3f;
            for (int i = 0; i < 11; i++)
            {
                float x = -28.8f + i * 1.76f;
                ExhibitStyle.CreateCylinder(parent, "CraftBamboo", 0.055f, 3.25f + (i % 2 == 0 ? 0.12f : 0f), new Vector3(x, floorY + 1.63f, z), accentMat);
            }
            ExhibitStyle.CreatePlate(parent, "CraftRail", 18.6f, 0.09f, 0.11f, woodMat).position = new Vector3(-20f, floorY + 3.2f, z);
            ExhibitStyle.CreatePlate(parent, "CraftRailLow", 18.6f, 0.07f, 0.11f, woodMat).position = new Vector3(-20f, floorY + 0.62f, z);
            float[] wx = { -31.6f, -8.4f };
            for (int i = 0; i < wx.Length; i++)
            {
                ExhibitStyle.CreatePlate(parent, "CraftShelf", 0.45f, 2.1f, 2.3f, woodMat).position = new Vector3(wx[i], floorY + 1.05f, 44.2f);
                ExhibitStyle.CreatePlate(parent, "CraftShelfBoardA", 0.6f, 0.06f, 2.3f, screenMat).position = new Vector3(wx[i], floorY + 0.72f, 44.2f);
                ExhibitStyle.CreatePlate(parent, "CraftShelfBoardB", 0.6f, 0.06f, 2.3f, screenMat).position = new Vector3(wx[i], floorY + 1.42f, 44.2f);
            }
            float[] px = { -30.4f, -9.6f };
            for (int i = 0; i < px.Length; i++)
            {
                ExhibitStyle.CreateCylinder(parent, "CraftPot", 0.3f, 0.68f, new Vector3(px[i], floorY + 0.34f, 42.6f), woodMat);
                ExhibitStyle.CreateCylinder(parent, "CraftPotNeck", 0.17f, 0.16f, new Vector3(px[i], floorY + 0.75f, 42.6f), screenMat);
            }
        }

        // ---- 兜底：通用三联屏
        static void BuildGenericGroupScene(Transform parent, float floorY, Material accentMat, Material screenMat)
        {
            const float z = 46.4f;
            float[] xs = { -26.8f, -20f, -13.2f };
            for (int i = 0; i < xs.Length; i++)
            {
                ExhibitStyle.CreatePlate(parent, "GroupScreen", 6.2f, 3.0f, 0.12f, screenMat).position = new Vector3(xs[i], floorY + 1.5f, z);
                ExhibitStyle.CreatePlate(parent, "GroupScreenTrim", 6.2f, 0.08f, 0.18f, accentMat).position = new Vector3(xs[i], floorY + 3.02f, z - 0.02f);
            }
        }

        // ------------------------------------------------------------------ 公共小件
        static void BuildEntryCarpet(Transform parent, Vector3 entry, Vector3 forward, float floorY, float width, float length, Material carpetMat)
        {
            Transform carpet = ExhibitStyle.CreatePlate(parent, "HallCarpet", width, 0.012f, length, carpetMat);
            carpet.position = new Vector3(entry.x + forward.x * (0.4f + length * 0.5f), floorY + 0.016f, entry.z + forward.z * (0.4f + length * 0.5f));
            carpet.rotation = Quaternion.Euler(0f, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, 0f);
        }

        static void BuildPillarPair(Transform parent, Vector3 entry, Vector3 right, Vector3 forward, float floorY, float sideOffset, float forwardOffset,
            Material accentMat, Material signBackMat, Material goldMat)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 basePos = new Vector3(
                    entry.x + right.x * side * sideOffset + forward.x * forwardOffset,
                    0f,
                    entry.z + right.z * side * sideOffset + forward.z * forwardOffset);
                ExhibitStyle.CreateCylinder(parent, "HallPylonBase", 0.16f, 0.10f, new Vector3(basePos.x, floorY + 0.05f, basePos.z), signBackMat);
                ExhibitStyle.CreateCylinder(parent, "HallPylon", 0.05f, 2.45f, new Vector3(basePos.x, floorY + 1.28f, basePos.z), accentMat);
                ExhibitStyle.CreatePlate(parent, "HallPylonCap", 0.20f, 0.06f, 0.20f, goldMat).position = new Vector3(basePos.x, floorY + 2.53f, basePos.z);
            }
        }

        static void BuildGlow(Transform parent, Vector3 pos, Color ambient, Color accent, float range, float intensity)
        {
            GameObject glow = new GameObject("HallGlow");
            glow.transform.SetParent(parent, false);
            glow.transform.position = pos;
            Light light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Color.Lerp(ambient, accent, 0.42f);
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------ 工具
        static string BuildHighlightsText(HallDto hall)
        {
            if (hall == null || hall.highlights == null || hall.highlights.Length == 0) return string.Empty;
            var sb = new StringBuilder();
            for (int i = 0; i < hall.highlights.Length; i++)
            {
                string id = hall.highlights[i];
                string name = HallCatalog.ExhibitName(hall, id);
                if (string.IsNullOrEmpty(name)) continue;
                if (sb.Length > 0) sb.Append("、");
                sb.Append(name);
            }
            return sb.ToString();
        }

        /// <summary>按显示宽度折行：中日韩字符算 1，ASCII 算 0.55；行尾不留前导标点。</summary>
        public static string WrapText(string text, int maxUnits)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (maxUnits < 4) maxUnits = 4;
            var sb = new StringBuilder();
            float line = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\n') { sb.Append('\n'); line = 0f; continue; }
                float w = c < 128 ? 0.55f : 1f;
                if (line + w > maxUnits + 0.01f)
                {
                    // 避免标点落在行首：把上一行最后一个字一起挪到下一行
                    if ("，。、；：！？）》」』”’".IndexOf(c) >= 0 && sb.Length > 0)
                    {
                        sb.Append(c);
                        sb.Append('\n');
                        line = 0f;
                        continue;
                    }
                    sb.Append('\n');
                    line = 0f;
                }
                sb.Append(c);
                line += w;
            }
            return sb.ToString();
        }
    }
}
