using System;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 动态展厅运行时搭建（P1）：
    /// 读取 /dynamic-halls 的局部坐标布局，在远离默认博物馆的独立分馆原点生成完整展厅：
    /// 地面/四面墙/天花与梁架/入口门框/主题色踢脚与地面边框/两盏无阴影点光 + HallSignage 名牌、故事牌、地毯、立柱；
    /// 展品与静态/动态展台由 ExhibitManager 按 DynamicHall 的 placement 覆盖创建。
    /// 每个动态厅有独立原点（60m 以外、按 14m 间隔排开），互不重叠，也不影响默认五厅场景。
    /// </summary>
    public static class DynamicHallBuilder
    {
        // 动态分馆位于场景大地面（y=0）之上，避免被原始室外地面材质遮盖
        public const float FloorY = 0.05f;
        public const float RoomWallHeight = 4.6f;
        public const float OriginBaseX = 60f;
        public const float OriginBaseZ = -40f;
        public const float OriginSpacingX = 14f;

        public static Vector3 OriginForIndex(int dynamicIndex)
        {
            return new Vector3(OriginBaseX + Mathf.Max(0, dynamicIndex) * OriginSpacingX, FloorY, OriginBaseZ);
        }

        public static Transform Build(Transform parent, HallDto hall, int index, int count)
        {
            if (parent == null || hall == null) return null;

            GameObject root = new GameObject("DynamicHall_" + (hall.id ?? "unknown"));
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;

            float floorY = hall.dynamic_floor_y > -100f ? hall.dynamic_floor_y : FloorY;
            float width = hall.bounds != null ? hall.bounds.max_x - hall.bounds.min_x : 9f;
            float depth = hall.bounds != null ? hall.bounds.max_z - hall.bounds.min_z : 12f;
            width = Mathf.Max(4f, width);
            depth = Mathf.Max(4f, depth);
            Vector3 center = hall.bounds != null
                ? new Vector3((hall.bounds.min_x + hall.bounds.max_x) * 0.5f, 0f, (hall.bounds.min_z + hall.bounds.max_z) * 0.5f)
                : new Vector3(hall.dynamic_origin_x, 0f, hall.dynamic_origin_z);

            Color accent = HallCatalog.ParseHex(hall.color, ExhibitStyle.TextAmberColor);
            Color ambient = HallCatalog.ParseHex(hall.ambient, Color.white);
            Color floorColor = HallCatalog.ParseHex(hall.floor_color, new Color(0.16f, 0.14f, 0.12f, 1f));
            Color fogColor = HallCatalog.ParseHex(hall.fog, new Color(0.08f, 0.08f, 0.09f, 1f));

            Material floorMat = ExhibitStyle.Mat("DynFloor_" + hall.id, Color.Lerp(floorColor, Color.black, 0.10f), 0.10f);
            Material wallMat = ExhibitStyle.Mat("DynWall_" + hall.id, Color.Lerp(accent, new Color(0.14f, 0.13f, 0.12f, 1f), 0.78f), 0.06f);
            Material wallTrimMat = ExhibitStyle.Mat("DynWallTrim_" + hall.id, Color.Lerp(accent, Color.white, 0.15f), 0.22f, 0.15f);
            Material ceilingMat = ExhibitStyle.Mat("DynCeiling_" + hall.id, Color.Lerp(fogColor, new Color(0.18f, 0.18f, 0.19f, 1f), 0.45f), 0.04f);
            Material glowMat = ExhibitStyle.Mat("DynCeilingGlow_" + hall.id, Color.Lerp(ambient, accent, 0.35f), 0.10f);
            glowMat.EnableKeyword("_EMISSION");
            glowMat.SetColor("_EmissionColor", Color.Lerp(ambient, accent, 0.55f) * 0.30f);

            // ---- 地面（保留 BoxCollider 供 CharacterController 行走） ----
            AddBox(root.transform, "Floor", new Vector3(center.x, floorY - 0.05f, center.z),
                new Vector3(width + 0.80f, 0.10f, depth + 0.80f), floorMat, true);

            // ---- 四面墙（贴 bounds 外沿，保留碰撞避免走出分馆虚空） ----
            float wallH = RoomWallHeight;
            float wallT = 0.22f;
            AddBox(root.transform, "Wall_North", new Vector3(center.x, floorY + wallH * 0.5f, hall.bounds.max_z + wallT * 0.5f),
                new Vector3(width + 0.8f, wallH, wallT), wallMat, true);
            AddBox(root.transform, "Wall_South", new Vector3(center.x, floorY + wallH * 0.5f, hall.bounds.min_z - wallT * 0.5f),
                new Vector3(width + 0.8f, wallH, wallT), wallMat, true);
            AddBox(root.transform, "Wall_West", new Vector3(hall.bounds.min_x - wallT * 0.5f, floorY + wallH * 0.5f, center.z),
                new Vector3(wallT, wallH, depth + 0.8f), wallMat, true);
            AddBox(root.transform, "Wall_East", new Vector3(hall.bounds.max_x + wallT * 0.5f, floorY + wallH * 0.5f, center.z),
                new Vector3(wallT, wallH, depth + 0.8f), wallMat, true);

            // ---- 天花、横梁与发光天窗条 ----
            float ceilY = floorY + wallH;
            AddBox(root.transform, "Ceiling", new Vector3(center.x, ceilY + 0.07f, center.z),
                new Vector3(width + 0.8f, 0.14f, depth + 0.8f), ceilingMat, true);
            int beamCount = Mathf.Max(3, Mathf.RoundToInt(depth / 2.4f));
            for (int i = 0; i <= beamCount; i++)
            {
                float t = i / (float)Mathf.Max(1, beamCount);
                float z = Mathf.Lerp(hall.bounds.min_z, hall.bounds.max_z, t);
                AddBox(root.transform, "Beam_" + i, new Vector3(center.x, ceilY - 0.16f, z),
                    new Vector3(width + 0.2f, 0.16f, 0.14f), wallTrimMat, false);
            }
            // 三条细长灯带替代整块发光天窗板：避免动态厅入口顶上一大片过曝纯白
            for (int si = -1; si <= 1; si++)
            {
                AddBox(root.transform, "SkylightStrip_" + (si + 1),
                    new Vector3(center.x + si * width * 0.25f, ceilY - 0.04f, center.z),
                    new Vector3(0.16f, 0.03f, Mathf.Max(2.4f, depth * 0.58f)), glowMat, false);
            }

            // ---- 墙脚压条与地面主题色边框 ----
            float trimY = floorY + 0.12f;
            AddBox(root.transform, "Trim_North", new Vector3(center.x, trimY, hall.bounds.max_z - 0.05f),
                new Vector3(width - 0.2f, 0.16f, 0.06f), wallTrimMat, false);
            AddBox(root.transform, "Trim_South", new Vector3(center.x, trimY, hall.bounds.min_z + 0.05f),
                new Vector3(width - 0.2f, 0.16f, 0.06f), wallTrimMat, false);
            AddBox(root.transform, "Trim_West", new Vector3(hall.bounds.min_x + 0.05f, trimY, center.z),
                new Vector3(0.06f, 0.16f, depth - 0.2f), wallTrimMat, false);
            AddBox(root.transform, "Trim_East", new Vector3(hall.bounds.max_x - 0.05f, trimY, center.z),
                new Vector3(0.06f, 0.16f, depth - 0.2f), wallTrimMat, false);

            Vector3 entry = hall.EntryPosition();
            float borderY = floorY + 0.012f;
            AddBox(root.transform, "FloorBorder_L", new Vector3(hall.bounds.min_x + 0.28f, borderY, center.z),
                new Vector3(0.06f, 0.012f, depth - 0.56f), wallTrimMat, false);
            AddBox(root.transform, "FloorBorder_R", new Vector3(hall.bounds.max_x - 0.28f, borderY, center.z),
                new Vector3(0.06f, 0.012f, depth - 0.56f), wallTrimMat, false);
            AddBox(root.transform, "FloorBorder_F", new Vector3(center.x, borderY, hall.bounds.min_z + 0.28f),
                new Vector3(width - 0.56f, 0.012f, 0.06f), wallTrimMat, false);
            AddBox(root.transform, "FloorBorder_B", new Vector3(center.x, borderY, hall.bounds.max_z - 0.28f),
                new Vector3(width - 0.56f, 0.012f, 0.06f), wallTrimMat, false);

            // R55：入口中央 2.3m 宽主题色“参观引导线”，把观众视线从入口门框引向厅内环形动线；
            // 中央展品已侧移并加碰撞，地面双线提示沿中部直行/两侧绕行，不封路、不加碰撞。
            float guideStartZ = entry.z + 0.42f;
            float guideEndZ = Mathf.Max(guideStartZ + 0.5f, center.z - 0.45f);
            float guideLen = guideEndZ - guideStartZ;
            float guideMidZ = (guideStartZ + guideEndZ) * 0.5f;
            AddBox(root.transform, "EntryGuide_L", new Vector3(center.x - 1.15f, borderY + 0.004f, guideMidZ),
                new Vector3(0.05f, 0.012f, guideLen), wallTrimMat, false);
            AddBox(root.transform, "EntryGuide_R", new Vector3(center.x + 1.15f, borderY + 0.004f, guideMidZ),
                new Vector3(0.05f, 0.012f, guideLen), wallTrimMat, false);
            AddBox(root.transform, "EntryGuide_Threshold", new Vector3(center.x, borderY + 0.004f, guideStartZ),
                new Vector3(2.35f, 0.012f, 0.06f), wallTrimMat, false);

            // ---- 入口门框（南墙内侧装饰，提示入口方向） ----
            float frameY = floorY + 1.18f;
            float frameX = entry.x;
            float frameZ = hall.bounds.min_z + 0.16f;
            AddBox(root.transform, "EntryFrame_L", new Vector3(frameX - 0.78f, frameY, frameZ),
                new Vector3(0.12f, 2.36f, 0.16f), wallTrimMat, false);
            AddBox(root.transform, "EntryFrame_R", new Vector3(frameX + 0.78f, frameY, frameZ),
                new Vector3(0.12f, 2.36f, 0.16f), wallTrimMat, false);
            AddBox(root.transform, "EntryFrame_Top", new Vector3(frameX, floorY + 2.42f, frameZ),
                new Vector3(1.68f, 0.14f, 0.16f), wallTrimMat, false);

            // ---- 两盏无阴影点光：中央暖白 + 入口主题色 ----
            AddPointLight(root.transform, "HallKeyLight", new Vector3(center.x, floorY + wallH - 0.45f, center.z),
                Color.Lerp(ambient, Color.white, 0.25f), 7.5f, 0.95f);
            AddPointLight(root.transform, "EntryGlow", new Vector3(entry.x, floorY + 2.65f, entry.z + 0.9f),
                Color.Lerp(ambient, accent, 0.45f), 5.2f, 0.72f);

            // ---- 名牌、故事线牌、主题地毯、入口立柱与主题点光（复用现有 HallSignage） ----
            try
            {
                Transform signage = HallSignage.Build(root.transform, hall, index, count);
                if (signage != null) signage.name = "DynamicHallSignage";
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[DynamicHall] 生成展厅导视失败（不影响展品）：" + ex.Message);
            }

            Nb9Log.V("[DynamicHall] 已搭建动态展厅「" + hall.name + "」(" + hall.id + ") 展品=" + hall.ExhibitCount() +
                     " bounds=" + width.ToString("F1") + "x" + depth.ToString("F1") + " origin=(" + hall.dynamic_origin_x.ToString("F1") + "," + hall.dynamic_origin_z.ToString("F1") + ")");
            return root.transform;
        }

        static GameObject AddBox(Transform parent, string name, Vector3 worldCenter, Vector3 size, Material mat, bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = worldCenter;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = size;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = mat;
            if (!keepCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.Destroy(col);
            }
            return go;
        }

        static void AddPointLight(Transform parent, string name, Vector3 worldPos, Color color, float range, float intensity)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }
    }
}