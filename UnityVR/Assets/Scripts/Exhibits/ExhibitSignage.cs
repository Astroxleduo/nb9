using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展厅导视（运行时由 ExhibitManager 在展品装完后生成，不改场景文件）：
    ///   1) 入口右侧的总导览牌：展览标题、展品数量、各展线编号与主题、交互提示；
    ///   2) 每条展线第一排上方的吊牌：编号 + 主题 + 说明，入口处抬头即可分辨五条展线。
    /// 展线主题与 backend/content/exhibits.json 的摆位一一对应（x 坐标决定属于哪条展线）。
    /// 所有文字均为世界空间 TextMesh，头显里可直接阅读，不依赖屏幕 UI（OnGUI）。
    /// </summary>
    public static class ExhibitSignage
    {
        public const string SignRootName = "_ExhibitSigns";

        public struct Lane
        {
            public float x;
            public string index;
            public string title;
            public string note;
        }

        // 与 exhibits.json 的摆位一致：五条展线自西向东 x = -11, -5.5, 0, 5.5, 11
        public static readonly Lane[] Lanes =
        {
            new Lane { x = -11.0f, index = "01", title = "越窑青瓷 · 西晋至唐", note = "青瓷发源与茶器" },
            new Lane { x = -5.5f, index = "02", title = "唐五代 · 越窑与长沙窑", note = "秘色瓷与彩绘瓷" },
            new Lane { x = 0.0f, index = "03", title = "河姆渡文化 · 万工轿", note = "从史前到清末民俗" },
            new Lane { x = 5.5f, index = "04", title = "青铜器 · 南宋银器", note = "青铜铸造与银作工艺" },
            new Lane { x = 11.0f, index = "05", title = "明清竹刻", note = "圆雕与浅刻" },
        };

        // 吊牌：挂在每条展线第一排展品前上方；导览牌：立在入口右侧、斜向入口
        const float BannerZ = -48.65f;
        const float BannerCenterHeight = 2.62f;   // 相对地面
        const float BannerWidth = 2.20f;
        const float BannerHeight = 0.60f;
        static readonly Vector3 GuideBoardPos = new Vector3(3.15f, 0f, -53.35f);
        const float GuideBoardYaw = 38f;

        /// <summary>展品清单里每件展品属于哪条展线（按 x 最近匹配）；不在任何展线内返回 -1。</summary>
        public static int LaneOf(ExhibitDto dto, float tolerance = 1.4f)
        {
            if (dto == null) return -1;
            Vector3 p = dto.Position;
            int best = -1;
            float bestDx = tolerance;
            for (int i = 0; i < Lanes.Length; i++)
            {
                float dx = Mathf.Abs(p.x - Lanes[i].x);
                if (dx <= bestDx) { bestDx = dx; best = i; }
            }
            return best;
        }

        /// <summary>生成导视牌。floorY 为展厅地面高度；没有展品时不生成。</summary>
        public static void Build(Transform parent, IList<ExhibitDto> exhibits, float floorY)
        {
            if (parent == null || exhibits == null || exhibits.Count == 0) return;

            int[] counts = new int[Lanes.Length];
            foreach (ExhibitDto dto in exhibits)
            {
                int lane = LaneOf(dto);
                if (lane >= 0) counts[lane]++;
            }

            GameObject root = new GameObject(SignRootName);
            root.transform.SetParent(parent, false);

            int usedLanes = 0;
            for (int i = 0; i < Lanes.Length; i++)
            {
                if (counts[i] <= 0) continue;
                usedLanes++;
                CreateLaneBanner(root.transform, Lanes[i], counts[i], floorY);
            }
            CreateGuideBoard(root.transform, exhibits.Count, usedLanes, counts, floorY);
            Debug.Log("[Exhibit] 导视牌已生成：导览牌 1 块 + 展线吊牌 " + usedLanes + " 块");
        }

        // ------------------------------------------------------------------ 展线吊牌
        static void CreateLaneBanner(Transform parent, Lane lane, int count, float floorY)
        {
            GameObject node = new GameObject("Sign_Lane_" + lane.index);
            node.transform.SetParent(parent, false);
            node.transform.position = new Vector3(lane.x, floorY + BannerCenterHeight, BannerZ);
            node.transform.rotation = Quaternion.identity;
            Transform t = node.transform;

            ExhibitStyle.CreatePlate(t, "Plate", BannerWidth, BannerHeight, 0.05f, ExhibitStyle.SignBackMat);
            ExhibitStyle.CreatePlate(t, "Accent", 0.06f, BannerHeight, 0.02f, ExhibitStyle.SignTrimMat)
                .localPosition = new Vector3(-BannerWidth * 0.5f + 0.075f, 0f, -0.034f);

            float left = -BannerWidth * 0.5f + 0.16f;
            float right = BannerWidth * 0.5f - 0.16f;
            float textZ = -0.033f;

            TextMesh number = ExhibitStyle.CreateText("Index", lane.index, ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            Vector2 nSize = ExhibitStyle.Fit(number, 0.36f, 0.19f);
            ExhibitStyle.Attach(number, t, new Vector3(left, 0.07f, textZ));

            float titleX = left + Mathf.Max(nSize.x, 0.26f) + 0.15f;
            TextMesh title = ExhibitStyle.CreateText("Title", lane.title, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(title, right - titleX, 0.165f);
            ExhibitStyle.Attach(title, t, new Vector3(titleX, 0.075f, textZ));

            TextMesh note = ExhibitStyle.CreateText("Note", count + " 件展品 · " + lane.note, ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(note, right - titleX, 0.075f);
            ExhibitStyle.Attach(note, t, new Vector3(titleX, -0.15f, textZ));

            // 两根细吊杆，视觉上把牌面“挂”到展厅高处
            for (int i = 0; i < 2; i++)
            {
                float rx = (i == 0 ? -1f : 1f) * (BannerWidth * 0.5f - 0.24f);
                ExhibitStyle.CreateCylinder(t, "Rod", 0.014f, 1.8f, new Vector3(rx, BannerHeight * 0.5f + 0.9f, 0f), ExhibitStyle.RodMat);
            }
        }

        // ------------------------------------------------------------------ 入口总导览牌
        static void CreateGuideBoard(Transform parent, int totalExhibits, int usedLanes, int[] counts, float floorY)
        {
            const float boardW = 1.80f;
            const float boardH = 1.24f;
            const float boardCy = 1.34f;     // 相对地面
            const float textZ = -0.036f;
            float left = -boardW * 0.5f + 0.16f;
            float maxW = boardW - 0.32f;

            GameObject node = new GameObject("Sign_GuideBoard");
            node.transform.SetParent(parent, false);
            node.transform.position = new Vector3(GuideBoardPos.x, floorY, GuideBoardPos.z);
            node.transform.rotation = Quaternion.Euler(0f, GuideBoardYaw, 0f);
            Transform t = node.transform;

            // 底座 + 立柱 + 牌面
            ExhibitStyle.CreatePlate(t, "Base", 0.78f, 0.07f, 0.46f, ExhibitStyle.SignBackMat).localPosition = new Vector3(0f, 0.035f, 0.02f);
            ExhibitStyle.CreatePlate(t, "Post", 0.16f, 0.74f, 0.12f, ExhibitStyle.SignBackMat).localPosition = new Vector3(0f, 0.40f, 0.03f);
            ExhibitStyle.CreatePlate(t, "Board", boardW, boardH, 0.06f, ExhibitStyle.SignBackMat).localPosition = new Vector3(0f, boardCy, 0f);
            ExhibitStyle.CreatePlate(t, "Accent", 0.055f, boardH, 0.02f, ExhibitStyle.SignTrimMat)
                .localPosition = new Vector3(-boardW * 0.5f + 0.04f, boardCy, -0.04f);

            TextMesh eyebrow = ExhibitStyle.CreateText("Eyebrow", "EXHIBITION GUIDE · 展厅导览", ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(eyebrow, maxW, 0.062f);
            ExhibitStyle.Attach(eyebrow, t, new Vector3(left, boardCy + 0.485f, textZ));

            TextMesh title = ExhibitStyle.CreateText("Title", "宁波博物馆 · 虚拟展厅", ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(title, maxW, 0.150f);
            ExhibitStyle.Attach(title, t, new Vector3(left, boardCy + 0.335f, textZ));

            TextMesh sub = ExhibitStyle.CreateText("Sub",
                totalExhibits + " 件展品 · " + usedLanes + " 条展线 · 建议自南向北逐线参观",
                ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(sub, maxW, 0.082f);
            ExhibitStyle.Attach(sub, t, new Vector3(left, boardCy + 0.195f, textZ));

            ExhibitStyle.CreatePlate(t, "Divider", maxW, 0.008f, 0.012f, ExhibitStyle.SignTrimMat)
                .localPosition = new Vector3(0f, boardCy + 0.115f, -0.034f);

            // 展线目录：只列出当前有展品的展线
            StringBuilder list = new StringBuilder();
            for (int i = 0; i < Lanes.Length; i++)
            {
                if (counts == null || i >= counts.Length || counts[i] <= 0) continue;
                if (list.Length > 0) list.Append('\n');
                list.Append(Lanes[i].index).Append('\u3000').Append(Lanes[i].title);
            }
            TextMesh lanesText = ExhibitStyle.CreateText("Lanes", list.ToString(), ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(lanesText, maxW, 0.44f);
            ExhibitStyle.Attach(lanesText, t, new Vector3(left, boardCy - 0.14f, textZ));

            TextMesh footer = ExhibitStyle.CreateText("Footer",
                "对准展品按 E / 扳机 查看 · 数字键 1-9 传送 · Tab 鼠标导航",
                ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(footer, maxW, 0.058f);
            ExhibitStyle.Attach(footer, t, new Vector3(left, boardCy - 0.525f, textZ));
        }
    }
}
