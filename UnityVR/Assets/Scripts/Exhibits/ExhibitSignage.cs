using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展厅展品目录牌（运行时由 ExhibitManager 在展品装完后生成，不改场景文件）：
    ///   两展厅重构后每个展厅只展 5 件（第二展厅为当前分组 5 件），旧的五条展线吊牌已取消；
    ///   现在只在当前展厅展区一侧立一块「展品目录牌」：展厅名 + 分组名 + 本组主题/数量 + 5 件展品清单 + 交互提示。
    /// 位置按当前展厅入口（hall.entry）推算：入口左前方 10.6 m、朝里 8.6 m，面向入口方向，所有文字为世界空间 TextMesh。
    /// </summary>
    public static class ExhibitSignage
    {
        public const string SignRootName = "_ExhibitSigns";

        /// <summary>旧版五条展线结构（两展厅重构后保留空数组，仅用于兼容外部读取；LaneOf 恒返回 -1）。</summary>
        public struct Lane
        {
            public float x;
            public string index;
            public string title;
            public string note;
        }

        public static readonly Lane[] Lanes = new Lane[0];

        /// <summary>两展厅布局下展品不再按展线分组，恒返回 -1。</summary>
        public static int LaneOf(ExhibitDto dto, float tolerance = 1.4f)
        {
            return -1;
        }

        /// <summary>生成展品目录牌。exhibits 为当前展厅（当前分组）已过滤的展品清单；floorY 为展厅地面高度。</summary>
        public static void Build(Transform parent, IList<ExhibitDto> exhibits, float floorY)
        {
            if (parent == null || exhibits == null || exhibits.Count == 0) return;

            HallManager hm = HallManager.Instance != null ? HallManager.Instance : Object.FindObjectOfType<HallManager>();
            HallDto hall = hm != null ? hm.Current : null;
            HallGroupDto group = hm != null ? hm.CurrentGroup : null;

            // 旧牌先清掉（同一父节点下只保留一块）
            Transform old = parent.Find(SignRootName);
            if (old != null) Object.Destroy(old.gameObject);

            GameObject root = new GameObject(SignRootName);
            root.transform.SetParent(parent, false);
            CreateDirectoryBoard(root.transform, hall, group, exhibits, floorY);
            Nb9Log.V("[Exhibit] 展品目录牌已生成：" + (hall != null ? hall.name : "?") + (group != null ? " · " + group.name : "") +
                      "（" + exhibits.Count + " 件）");
        }

        static void CreateDirectoryBoard(Transform parent, HallDto hall, HallGroupDto group, IList<ExhibitDto> exhibits, float floorY)
        {
            const float boardW = 1.98f;
            const float boardH = 1.50f;
            const float boardCy = 1.42f;
            const float padX = 0.17f;
            const float textZ = -0.036f;
            float left = -boardW * 0.5f + padX;
            float maxW = boardW - padX * 2f;
            float top = boardCy + boardH * 0.5f;
            float bottom = boardCy - boardH * 0.5f;

            Vector3 pos;
            float yaw;
            if (hall != null && hall.entry != null)
            {
                Quaternion rot = Quaternion.Euler(0f, hall.EntryYaw(), 0f);
                Vector3 entry = hall.EntryPosition();
                Vector3 forward = rot * Vector3.forward;
                Vector3 right = rot * Vector3.right;
                pos = new Vector3(entry.x - right.x * 10.6f + forward.x * 8.6f, floorY, entry.z - right.z * 10.6f + forward.z * 8.6f);
                yaw = hall.EntryYaw();
            }
            else
            {
                pos = new Vector3(-11.25f, floorY, -46.4f);
                yaw = 0f;
            }

            GameObject node = new GameObject("Sign_DirectoryBoard");
            node.transform.SetParent(parent, false);
            node.transform.position = pos;
            node.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = node.transform;

            // 底座 + 立柱 + 牌面
            ExhibitStyle.CreatePlate(t, "Base", 0.88f, 0.07f, 0.48f, ExhibitStyle.SignBackMat).localPosition = new Vector3(0f, 0.035f, 0.02f);
            ExhibitStyle.CreatePlate(t, "Post", 0.16f, 0.72f, 0.12f, ExhibitStyle.SignBackMat).localPosition = new Vector3(0f, 0.40f, 0.03f);
            ExhibitStyle.CreatePlate(t, "Board", boardW, boardH, 0.06f, ExhibitStyle.SignBackMat).localPosition = new Vector3(0f, boardCy, 0f);
            ExhibitStyle.CreatePlate(t, "Accent", 0.055f, boardH, 0.02f, ExhibitStyle.SignTrimMat)
                .localPosition = new Vector3(-boardW * 0.5f + 0.04f, boardCy, -0.04f);

            TextMesh eyebrow = ExhibitStyle.CreateText("Eyebrow", "EXHIBIT DIRECTORY · 展品目录", ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(eyebrow, maxW, 0.058f);
            ExhibitStyle.Attach(eyebrow, t, new Vector3(left, top - 0.115f, textZ));

            string titleText = hall != null ? hall.name : "宁波博物馆 · 虚拟展厅";
            if (group != null && !string.IsNullOrEmpty(group.name)) titleText = group.name;
            TextMesh title = ExhibitStyle.CreateText("Title", titleText, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(title, maxW, 0.135f);
            ExhibitStyle.Attach(title, t, new Vector3(left, top - 0.255f, textZ));

            // 副题：本组主题 + 件数 + 本厅能力
            var subSb = new StringBuilder();
            if (group != null && !string.IsNullOrEmpty(group.theme)) subSb.Append(group.theme);
            if (subSb.Length > 0) subSb.Append(" · ");
            subSb.Append(exhibits.Count).Append(" 件");
            if (hall != null && hall.supports_voice) subSb.Append(" · 语音导览");
            if (hall != null && hall.supports_disassembly) subSb.Append(" · 动画拆解");
            TextMesh sub = ExhibitStyle.CreateText("Sub", subSb.ToString(), ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(sub, maxW, 0.064f);
            ExhibitStyle.Attach(sub, t, new Vector3(left, top - 0.385f, textZ));

            ExhibitStyle.CreatePlate(t, "Divider", maxW, 0.008f, 0.012f, ExhibitStyle.SignTrimMat)
                .localPosition = new Vector3(0f, top - 0.455f, -0.034f);

            // 展品清单（5 件）
            var list = new StringBuilder();
            for (int i = 0; i < exhibits.Count; i++)
            {
                ExhibitDto dto = exhibits[i];
                string name = dto != null && !string.IsNullOrEmpty(dto.name) ? dto.name : (dto != null ? dto.id : "?");
                if (list.Length > 0) list.Append('\n');
                list.Append("0").Append(i + 1).Append('\u3000').Append(name);
            }
            TextMesh listText = ExhibitStyle.CreateText("Items", list.ToString(), ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            listText.lineSpacing = 1.22f;
            float listTop = top - 0.505f;
            float listMaxH = 0.66f;
            ExhibitStyle.Fit(listText, maxW, listMaxH);
            ExhibitStyle.Attach(listText, t, new Vector3(left, listTop - listMaxH * 0.5f, textZ));

            // 页脚提示
            string footerText = "对准展品按 E / 扳机 查看 · 数字 2 第一展厅 · 数字 8 第二展厅";
            if (hall != null && !hall.supports_disassembly && group != null) footerText = "后端切换分组，展品与场景同步更换 · 菜单键 ≡ 场景导览";
            TextMesh footer = ExhibitStyle.CreateText("Footer", footerText, ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(footer, maxW, 0.06f);
            ExhibitStyle.Attach(footer, t, new Vector3(left, bottom + 0.115f, textZ));
        }
    }
}
