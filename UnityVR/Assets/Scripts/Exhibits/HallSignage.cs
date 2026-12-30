using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展厅主题外观（运行时由 HallManager 生成到 _HallStage，不改场景文件）：
    ///   - 窄厅（四个南侧主题厅）把名牌与故事线牌沿左右侧墙贴墙布置，避开入口门洞与展品动线；
    ///   - 宽厅（圆明园兽首厅）把两块牌对称放在入口内两侧，中央留出完整视线与通道；
    ///   - 主题色地毯、入口立柱与主题色点光源，让每个展厅一眼可辨。
    /// 门楣导视由 _HallPartitions 常驻隔断提供，不再重复生成入口吊牌。
    /// 文字均为世界空间 TextMesh（ExhibitStyle 同款字体与 NB9/Text3D 立体安全着色器）。
    /// </summary>
    public static class HallSignage
    {
        public const string StageRootName = "_HallStage";

        /// <summary>运行时生成（材质为临时材质，用于场景里尚未固化静态展厅时的回退）。</summary>
        public static Transform Build(Transform parent, HallDto hall, int index, int count)
        {
            return Build(parent, hall, index, count, null, null, null);
        }

        /// <summary>
        /// 生成展厅外观。传入已持久化的材质（编辑器固化静态展厅时使用），为 null 时回退到 ExhibitStyle 的运行时材质。
        /// </summary>
        public static Transform Build(Transform parent, HallDto hall, int index, int count, Material accentOverride, Material carpetOverride, Material signBackOverride)
        {
            if (parent == null || hall == null) return null;
            GameObject root = new GameObject(StageRootName);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;

            Color accent = HallCatalog.ParseHex(hall.color, ExhibitStyle.TextAmberColor);
            Color ambient = HallCatalog.ParseHex(hall.ambient, Color.white);
            Material accentMat = accentOverride != null ? accentOverride : ExhibitStyle.Mat("HallAccent_" + hall.id, accent, 0.28f, 0.18f);
            Material carpetMat = carpetOverride != null ? carpetOverride : ExhibitStyle.Mat("HallCarpet_" + hall.id, Color.Lerp(accent, Color.black, 0.55f), 0.08f, 0f);
            Material signBackMat = signBackOverride != null ? signBackOverride : ExhibitStyle.SignBackMat;

            Vector3 entry = hall.EntryPosition();
            float yaw = hall.EntryYaw();
            float floorY = entry.y - 0.06f;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 forward = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;

            // 名牌与故事线牌：窄厅贴左右侧墙，避免横插在入口或穿墙；宽厅对称后置，中央保持通透。
            // 二层兽首厅宽 14m（从西侧连廊进入），也采用入口两侧对称后置，面向来路。
            bool wideHall = hall.bounds != null && (hall.bounds.max_x - hall.bounds.min_x) >= 13f;
            if (wideHall)
            {
                // 兽首厅两排展品之间的中央通廊两侧：从入口看正好在视野内，不挡门洞也不压展品。
                BuildTitleBoard(root.transform, hall, index, count, floorY,
                    entry + right * 4.4f + forward * 7.6f, yaw, accentMat, signBackMat);
                BuildStoryBoard(root.transform, hall, floorY,
                    entry - right * 4.4f + forward * 7.6f, yaw, accentMat, signBackMat);
            }
            else
            {
                float wallInset = 0.37f; // 0.11m 墙厚 + 0.26m 留缝，让牌体与底座贴墙而不穿墙
                float leftWallX = hall.bounds != null ? hall.bounds.min_x + wallInset : entry.x - 2.6f;
                float rightWallX = hall.bounds != null ? hall.bounds.max_x - wallInset : entry.x + 2.6f;
                // 青瓷厅这类 12m 宽厅两侧墙较远：展牌沿侧墙往厅内退到 8.5m 处，入口视野内完整露出不裁切；
                // 其余窄厅 4.6m 处贴墙即可，既不挡门洞也不压展品。
                float hallWidth = hall.bounds != null ? hall.bounds.max_x - hall.bounds.min_x : 0f;
                // 动态厅宽度通常为 9m，故事牌/名牌贴在侧墙时需再往厅内退一些，避免从入口视角被门框/画面边缘裁切。
                float boardDist = hall.is_dynamic
                    ? Mathf.Max(7.4f, hallWidth * 0.86f)
                    : (hallWidth > 10f ? 8.5f : 4.6f);
                float boardZ = entry.z + boardDist;
                if (hall.bounds != null) boardZ = Mathf.Min(boardZ, hall.bounds.max_z - 1.25f);
                BuildTitleBoard(root.transform, hall, index, count, floorY,
                    new Vector3(rightWallX, floorY, boardZ), 90f, accentMat, signBackMat);
                BuildStoryBoard(root.transform, hall, floorY,
                    new Vector3(leftWallX, floorY, boardZ), -90f, accentMat, signBackMat);
            }

            // 主题色地毯：从入口向厅内延伸
            Transform carpet = ExhibitStyle.CreatePlate(root.transform, "HallCarpet", 1.5f, 0.012f, 4.6f, carpetMat);
            carpet.position = new Vector3(entry.x + forward.x * 2.55f, floorY + 0.016f, entry.z + forward.z * 2.55f);
            carpet.rotation = rot;

            // 入口两侧主题色立柱（细柱 + 底座）
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 basePos = new Vector3(
                    entry.x + right.x * side * 1.55f + forward.x * 1.25f,
                    0f,
                    entry.z + right.z * side * 1.55f + forward.z * 1.25f);
                ExhibitStyle.CreateCylinder(root.transform, "HallPylonBase", 0.16f, 0.10f, new Vector3(basePos.x, floorY + 0.05f, basePos.z), signBackMat);
                ExhibitStyle.CreateCylinder(root.transform, "HallPylon", 0.05f, 2.45f, new Vector3(basePos.x, floorY + 1.28f, basePos.z), accentMat);
                ExhibitStyle.CreatePlate(root.transform, "HallPylonCap", 0.20f, 0.06f, 0.20f, signBackMat)
                    .position = new Vector3(basePos.x, floorY + 2.53f, basePos.z);
            }

            // 主题色点光源：给入口一带铺一层展厅专属色调（不投影，性能友好）
            GameObject glow = new GameObject("HallGlow");
            glow.transform.SetParent(root.transform, false);
            glow.transform.position = new Vector3(entry.x + forward.x * 1.8f, floorY + 2.95f, entry.z + forward.z * 1.8f);
            Light light = glow.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Color.Lerp(ambient, accent, 0.35f);
            light.range = 9.5f;
            light.intensity = 1.15f;
            light.shadows = LightShadows.None;

            // 窄厅侧墙电子屏：把后端 screens.json 的 4 块主题屏挂到对应展厅侧墙高处，
            // 无预渲染视频时由 ScreenDisplay 显示标题/说明静态占位（不改场景 YAML）。
            if (Application.isPlaying && !wideHall && hall.bounds != null)
            {
                string screenId = ScreenIdForHall(hall.id);
                if (!string.IsNullOrEmpty(screenId))
                {
                    NB9.Screens.ScreenManager screens = UnityEngine.Object.FindObjectOfType<NB9.Screens.ScreenManager>();
                    if (screens == null)
                    {
                        GameObject smGo = new GameObject(NB9.Screens.ScreenManager.ObjectName);
                        screens = smGo.AddComponent<NB9.Screens.ScreenManager>();
                        screens.baseUrl = Nb9Backend.BaseUrl;
                        screens.loadOnStart = true;
                    }
                    if (screens != null)
                    {
                        float wallInset = 0.37f;
                        float rightWallX = hall.bounds.max_x - wallInset;
                        float hallWidth = hall.bounds.max_x - hall.bounds.min_x;
                        float boardDist = hall.is_dynamic
                            ? Mathf.Max(6.1f, hallWidth * 0.68f)
                            : (hallWidth > 10f ? 8.5f : 4.6f);
                        float boardZ = entry.z + boardDist;
                        boardZ = Mathf.Min(boardZ, hall.bounds.max_z - 1.25f);
                        float screenZ = Mathf.Min(boardZ + 3.6f, hall.bounds.max_z - 1.9f);
                        Vector3 screenPos = new Vector3(rightWallX, floorY + 1.92f, screenZ);
                        screens.EnsureScreen(screenId, screenPos, 90f, root.transform);
                    }
                }
            }

            Nb9Log.V("[Hall] 展厅外观已生成：" + hall.name + "（点击=" + hall.id + "，主题色 #" + ColorUtility.ToHtmlStringRGB(accent) + "）");
            return root.transform;
        }

        public static string ScreenIdForHall(string hallId)
        {
            switch (hallId)
            {
                case "hall_hemudu_folk": return "screen_reddowry";
                case "hall_celadon": return "screen_celadon";
                case "hall_bronze_silver": return "screen_port";
                case "hall_bamboo": return "screen_tianyi";
                default: return string.Empty;
            }
        }

        // ------------------------------------------------------------------ 入口上方吊牌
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

        // ------------------------------------------------------------------ 展厅名牌（入口右侧）
        static void BuildTitleBoard(Transform parent, HallDto hall, int index, int count, float floorY, Vector3 pos, float yaw, Material accentMat, Material signBackMat)
        {
            const float boardW = 1.88f, boardH = 1.30f, boardCy = 1.50f, padX = 0.17f;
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
            ExhibitStyle.CreatePlate(t, "Divider", maxW, 0.008f, 0.012f, signBackMat).localPosition = new Vector3(0f, top - 0.515f, -0.034f);

            WriteTitleBoardTexts(t, hall, index, count);
        }

        static void WriteTitleBoardTexts(Transform t, HallDto hall, int index, int count)
        {
            const float boardW = 1.88f, boardH = 1.30f, boardCy = 1.50f, padX = 0.17f, textZ = -0.036f;
            float left = -boardW * 0.5f + padX;
            float maxW = boardW - padX * 2f;
            float top = boardCy + boardH * 0.5f;
            string idx = Mathf.Max(0, index + 1).ToString("00");
            string cnt = Mathf.Max(1, count).ToString("00");

            TextMesh eyebrow = EnsureText(t, "Eyebrow", ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            eyebrow.text = "HALL " + idx + " / " + cnt + " · 主题展厅";
            ExhibitStyle.Fit(eyebrow, maxW, 0.058f);
            ExhibitStyle.Attach(eyebrow, t, new Vector3(left, top - 0.125f, textZ));

            TextMesh title = EnsureText(t, "Title", ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            title.text = hall.name ?? string.Empty;
            ExhibitStyle.Fit(title, maxW, 0.165f);
            ExhibitStyle.Attach(title, t, new Vector3(left, top - 0.29f, textZ));

            TextMesh theme = EnsureText(t, "Theme", ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            theme.text = hall.theme ?? string.Empty;
            ExhibitStyle.Fit(theme, maxW, 0.080f);
            ExhibitStyle.Attach(theme, t, new Vector3(left, top - 0.435f, textZ));

            TextMesh era = EnsureText(t, "Era", ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            era.text = "年代：" + (string.IsNullOrEmpty(hall.era) ? "不限" : hall.era);
            ExhibitStyle.Fit(era, maxW, 0.080f);
            ExhibitStyle.Attach(era, t, new Vector3(left, top - 0.615f, textZ));

            string highlights = BuildHighlightsText(hall);
            Transform oldHl = t.Find("Highlights");
            if (string.IsNullOrEmpty(highlights))
            {
                if (oldHl != null) oldHl.gameObject.SetActive(false);
            }
            else
            {
                TextMesh hl = EnsureText(t, "Highlights", ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
                hl.gameObject.SetActive(true);
                hl.text = "代表文物：" + highlights;
                ExhibitStyle.Fit(hl, maxW, 0.080f);
                ExhibitStyle.Attach(hl, t, new Vector3(left, top - 0.745f, textZ));
            }

            TextMesh footer = EnsureText(t, "Footer", ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            footer.text = "共 " + hall.ExhibitCount() + " 件展品 · 走进本厅边界自动按需加载\n对准展品按 E / 扳机 查看";
            footer.lineSpacing = 1.16f;
            ExhibitStyle.Fit(footer, maxW, 0.115f);
            ExhibitStyle.Attach(footer, t, new Vector3(left, top - 1.105f, textZ));
        }

        // ------------------------------------------------------------------ 故事线牌（入口左侧）
        static void BuildStoryBoard(Transform parent, HallDto hall, float floorY, Vector3 pos, float yaw, Material accentMat, Material signBackMat)
        {
            const float boardW = 2.20f, boardH = 1.64f, boardCy = 1.56f;

            GameObject node = new GameObject("HallStoryBoard");
            node.transform.SetParent(parent, false);
            node.transform.position = new Vector3(pos.x, floorY, pos.z);
            node.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = node.transform;

            ExhibitStyle.CreatePlate(t, "Base", 0.96f, 0.075f, 0.48f, signBackMat).localPosition = new Vector3(0f, 0.037f, 0.02f);
            ExhibitStyle.CreatePlate(t, "Post", 0.18f, 0.78f, 0.12f, signBackMat).localPosition = new Vector3(0f, 0.42f, 0.03f);
            ExhibitStyle.CreatePlate(t, "Board", boardW, boardH, 0.06f, signBackMat).localPosition = new Vector3(0f, boardCy, 0f);
            ExhibitStyle.CreatePlate(t, "Accent", 0.055f, boardH, 0.02f, accentMat).localPosition = new Vector3(-boardW * 0.5f + 0.04f, boardCy, -0.04f);

            WriteStoryBoardTexts(t, hall);
        }

        static void WriteStoryBoardTexts(Transform t, HallDto hall)
        {
            const float boardW = 2.20f, boardH = 1.64f, boardCy = 1.56f, padX = 0.17f, textZ = -0.036f;
            float left = -boardW * 0.5f + padX;
            float maxW = boardW - padX * 2f;
            float top = boardCy + boardH * 0.5f;
            float bottom = boardCy - boardH * 0.5f;

            TextMesh eyebrow = EnsureText(t, "Eyebrow", ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            eyebrow.text = "STORYLINE · 展厅故事线";
            ExhibitStyle.Fit(eyebrow, maxW, 0.058f);
            ExhibitStyle.Attach(eyebrow, t, new Vector3(left, top - 0.12f, textZ));

            string story = WrapText(hall.storyline ?? string.Empty, 21);
            TextMesh body = EnsureText(t, "Story", ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            body.text = story;
            body.lineSpacing = 1.30f;
            float bodyTop = top - 0.235f;
            float bodyMaxH = 0.98f;
            Vector2 fit = ExhibitStyle.Fit(body, maxW, bodyMaxH);
            ExhibitStyle.Attach(body, t, new Vector3(left, bodyTop - Mathf.Max(fit.y, 0.2f) * 0.5f, textZ));

            string highlights = BuildHighlightsText(hall);
            string footerText = string.IsNullOrEmpty(highlights)
                ? "共 " + hall.ExhibitCount() + " 件展品 · 主题色 " + (hall.color ?? "")
                : "代表文物：" + highlights;
            TextMesh footer = EnsureText(t, "Footer", ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            footer.text = footerText;
            ExhibitStyle.Fit(footer, maxW, 0.075f);
            ExhibitStyle.Attach(footer, t, new Vector3(left, bottom + 0.135f, textZ));
        }

        /// <summary>
        /// 动态展厅文案原地刷新：只更新名牌/故事牌文字并重算自适应字号，不重建厅壳、不移动观众。
        /// 用于后台 AI 策写并保存后的实时同步（阶段 30）。
        /// </summary>
        public static bool RefreshTexts(Transform stageRoot, HallDto hall, int index, int count)
        {
            if (stageRoot == null || hall == null) return false;
            Transform title = FindDeep(stageRoot, "HallTitleBoard");
            Transform story = FindDeep(stageRoot, "HallStoryBoard");
            if (title != null) WriteTitleBoardTexts(title, hall, index, count);
            if (story != null) WriteStoryBoardTexts(story, hall);
            return title != null || story != null;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        static TextMesh EnsureText(Transform parent, string name, Color color, TextAnchor anchor, TextAlignment alignment)
        {
            Transform existing = parent.Find(name);
            TextMesh tm = existing != null ? existing.GetComponent<TextMesh>() : null;
            if (tm != null)
            {
                // 刷新时旧文字已挂在可能旋转 90° 的展牌下；先脱离并归零旋转，保证 Measure 读到正确的宽高。
                Transform tr = tm.transform;
                if (tr.parent != null) tr.SetParent(null, true);
                tr.rotation = Quaternion.identity;
                tr.localScale = Vector3.one;
                tm.color = color;
                tm.anchor = anchor;
                tm.alignment = alignment;
                tm.lineSpacing = 1.06f;
                tm.richText = false;
                return tm;
            }
            tm = ExhibitStyle.CreateText(name, string.Empty, color, anchor, alignment);
            return tm;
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
