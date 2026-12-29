using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NB9.Exhibits;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// ⑨ 固化展厅隔断与门洞：
/// 在场景根生成常驻静态根 _HallPartitions（不随 HallManager 切厅显隐）：
///   - 四个主题厅之间的纵向隔墙、南侧入口端墙、北侧收束墙、外围墙；
///   - 每个入口/出口门洞的立柱、门楣、门槛色带、主题色腰带；
///   - 门楣上的展厅名 + 本章问题（南门）/ 下一章导视（北门）。
/// 读取 backend/content/exhibition_halls.json 与 museum_partitions.json；
/// 仅生成静态外观与 BoxCollider，不修改展品模型，也不改 _Halls/Hall_&lt;id&gt; 的按厅显隐。
/// </summary>
public static class MuseumHallPartitionBuilder
{
    public const string RootName = "_HallPartitions";
    const string PartitionMatDir = "Assets/Materials/Halls/Partitions";
    const string HallMatDir = "Assets/Materials/Halls";

    [Serializable]
    class PartitionBounds
    {
        public float min_x;
        public float max_x;
        public float min_z;
        public float max_z;
    }

    [Serializable]
    class PartitionConfig
    {
        public int schema_version;
        public string updated_at;
        public float floor_y = -0.65f;
        public float wall_height = 3.5f;
        public float wall_thickness = 0.22f;
        public float portal_height = 2.75f;
        public float south_portal_width = 2.4f;
        public float north_portal_width = 2.6f;
        public PartitionBounds outer_bounds;
        public string[] south_halls;
        public string north_hall;
        public float north_wall_z = -26.9f;
        public string north_portal_hint = "下一章 · 圆明园兽首厅";
    }

    class PortalOpening
    {
        public float centerX;
        public float width;
        public HallDto hall;
        public bool north;
    }

    [MenuItem("Tools/宁波博物馆/⑨ 固化展厅隔断与门洞", false, 39)]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[HallPartition] 请先退出 Play 模式，再执行固化展厅隔断与门洞。");
            return;
        }
        string report = BuildPartitions();
        Debug.Log("[HallPartition] " + report);
    }

    public static string BuildPartitions()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            string msg = "处于 Play 模式，未执行隔断固化（请先退出 Play）。";
            Debug.LogWarning("[HallPartition] " + msg);
            return msg;
        }

        HallCatalogResponse catalog = LoadCatalog();
        PartitionConfig cfg = LoadConfig();
        if (catalog == null || catalog.halls == null || catalog.halls.Count == 0)
        {
            return "展厅目录为空，未生成隔断。";
        }
        if (cfg == null || cfg.outer_bounds == null)
        {
            return "缺少 museum_partitions.json，未生成隔断。";
        }

        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid()) return "当前没有有效场景，未生成隔断。";

        EnsureFolder("Assets/Materials", "Halls");
        EnsureFolder(HallMatDir, "Partitions");

        GameObject oldRoot = FindRoot(scene, RootName);
        if (oldRoot != null) UnityEngine.Object.DestroyImmediate(oldRoot);

        GameObject root = new GameObject(RootName);
        EditorUtility.SetDirty(root);
        Transform rt = root.transform;

        Material wallMat = LoadMat("Assets/Materials/Interior/M_Int_WapanWall.mat", "M_HallPartition_Wall", new Color(0.46f, 0.43f, 0.38f, 1f), 0.06f, 0f);
        Material frameMat = LoadMat("Assets/Materials/Interior/M_Int_ConcreteBamboo.mat", "M_HallPartition_Frame", new Color(0.42f, 0.43f, 0.42f, 1f), 0.08f, 0f);
        Material woodMat = LoadMat("Assets/Materials/Interior/M_Int_Wood.mat", "M_HallPartition_Wood", new Color(0.28f, 0.19f, 0.12f, 1f), 0.12f, 0f);
        Material signBackMat = LoadMat(HallMatDir + "/M_Hall_SignBack.mat", "M_HallPartition_SignBack", ExhibitStyle.SignBackColor, 0.04f, 0f);

        float floorY = cfg.floor_y;
        float height = Mathf.Max(2.9f, cfg.wall_height);
        float thickness = Mathf.Max(0.14f, cfg.wall_thickness);
        float portalH = Mathf.Clamp(cfg.portal_height, 2.2f, height - 0.35f);
        float minX = cfg.outer_bounds.min_x;
        float maxX = cfg.outer_bounds.max_x;
        float minZ = cfg.outer_bounds.min_z;
        float maxZ = cfg.outer_bounds.max_z;
        float northZ = cfg.north_wall_z;

        var southHalls = new List<HallDto>();
        if (cfg.south_halls != null)
        {
            for (int i = 0; i < cfg.south_halls.Length; i++)
            {
                HallDto h = FindHall(catalog, cfg.south_halls[i]);
                if (h != null) southHalls.Add(h);
            }
        }
        if (southHalls.Count == 0)
        {
            for (int i = 0; i < catalog.halls.Count; i++)
            {
                HallDto h = catalog.halls[i];
                if (h != null && h.bounds != null && h.bounds.max_z <= northZ + 0.05f) southHalls.Add(h);
            }
            southHalls.Sort((a, b) => a.bounds.min_x.CompareTo(b.bounds.min_x));
        }
        if (southHalls.Count == 0) return "未找到南侧主题厅，未生成隔断。";

        int wallCount = 0, portalCount = 0, textCount = 0;

        // 1) 南侧入口端墙：每个主题厅一个入口门洞
        var southOpenings = new List<PortalOpening>();
        for (int i = 0; i < southHalls.Count; i++)
        {
            HallDto h = southHalls[i];
            if (h == null || h.entry == null) continue;
            southOpenings.Add(new PortalOpening
            {
                centerX = h.entry.x,
                width = cfg.south_portal_width,
                hall = h,
                north = false
            });
        }
        BuildWallAlongX(rt, "Wall_South", minZ, minX, maxX, southOpenings, floorY, height, thickness, portalH,
            wallMat, frameMat, woodMat, signBackMat, ref wallCount, ref portalCount, ref textCount);

        // 2) 北侧收束墙：每个主题厅通向圆明园兽首厅的门洞
        var northOpenings = new List<PortalOpening>();
        for (int i = 0; i < southHalls.Count; i++)
        {
            HallDto h = southHalls[i];
            if (h == null || h.entry == null) continue;
            northOpenings.Add(new PortalOpening
            {
                centerX = h.entry.x,
                width = cfg.north_portal_width,
                hall = h,
                north = true
            });
        }
        BuildWallAlongX(rt, "Wall_North", northZ, minX, maxX, northOpenings, floorY, height, thickness, portalH,
            wallMat, frameMat, woodMat, signBackMat, ref wallCount, ref portalCount, ref textCount);

        // 3) 外围墙 + 共享挑高屋顶：内隔墙保持 3.5m 分厅，外围墙与屋顶升到 9.2m，
        //    上部贯通为共享大厅，隔而不断，形成“一个个展厅 + 博物馆广大”的空间层次。
        float roofH = 9.2f;
        float roofY = floorY + roofH;
        AddWallBox(rt, "Wall_OuterNorth", new Vector3((minX + maxX) * 0.5f, floorY + roofH * 0.5f, maxZ),
            new Vector3(maxX - minX, roofH, thickness), wallMat, true);
        wallCount++;
        AddWallBox(rt, "Wall_OuterWest", new Vector3(minX, floorY + roofH * 0.5f, (minZ + maxZ) * 0.5f),
            new Vector3(thickness, roofH, maxZ - minZ), wallMat, true);
        wallCount++;
        AddWallBox(rt, "Wall_OuterEast", new Vector3(maxX, floorY + roofH * 0.5f, (minZ + maxZ) * 0.5f),
            new Vector3(thickness, roofH, maxZ - minZ), wallMat, false);
        wallCount++;
        // 南侧入口墙在 3.5m 门楣之上继续接到共享屋顶，避免外部看穿屋顶。
        float southUpperH = roofH - height;
        AddWallBox(rt, "Wall_South_Upper", new Vector3((minX + maxX) * 0.5f, floorY + height + southUpperH * 0.5f, minZ),
            new Vector3(maxX - minX, southUpperH, thickness), wallMat, false);
        wallCount++;

        // 4) 四个主题厅之间的三道纵向隔墙
        for (int i = 0; i < southHalls.Count - 1; i++)
        {
            HallDto left = southHalls[i];
            HallDto right = southHalls[i + 1];
            float boundary = left.bounds != null ? left.bounds.max_x : right.bounds.min_x;
            float z0 = Mathf.Min(left.bounds.min_z, right.bounds.min_z);
            float z1 = Mathf.Max(left.bounds.max_z, right.bounds.max_z);
            string name = "Wall_Between_" + left.id + "_" + right.id;
            AddWallBox(rt, name, new Vector3(boundary, floorY + height * 0.5f, (z0 + z1) * 0.5f),
                new Vector3(thickness, height, z1 - z0), wallMat, true);
            wallCount++;
            AddSkirting(rt, name + "_Skirt", boundary, z0, z1, floorY, thickness, woodMat);
            AddSideBand(rt, name + "_Band_L", boundary - thickness * 0.5f - 0.011f, z0, z1, floorY + 1.12f, AccentMat(left), true);
            AddSideBand(rt, name + "_Band_R", boundary + thickness * 0.5f + 0.011f, z0, z1, floorY + 1.12f, AccentMat(right), false);
        }

        // 5) 东西外墙内侧主题腰带
        if (southHalls.Count > 0)
        {
            HallDto west = southHalls[0];
            HallDto east = southHalls[southHalls.Count - 1];
            float z0 = west.bounds.min_z, z1 = west.bounds.max_z;
            AddSideBand(rt, "Wall_OuterWest_Band", minX + thickness * 0.5f + 0.011f, z0, z1, floorY + 1.12f, AccentMat(west), false);
            AddSideBand(rt, "Wall_OuterEast_Band", maxX - thickness * 0.5f - 0.011f, z0, z1, floorY + 1.12f, AccentMat(east), true);
        }

        // 5b) 共享挑高大厅：拆除各厅独立低吊顶，改为一整片 9.2m 高屋顶 + 木构梁架 + 高窗光带 + 吊挂灯带。
        //    3.5m 内隔墙仍然把五个展厅分开；上部共享空间与横跨四厅的“天穹巨舟”让博物馆显得宏伟。
        Material ceilingMat = LoadMat(HallMatDir + "/M_HallPartition_Ceiling.mat", "M_HallPartition_Ceiling",
            new Color(0.16f, 0.14f, 0.12f, 1f), 0.04f, 0f);
        Material stripMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Interior/M_Int_LightStrip.mat");
        if (stripMat == null)
        {
            stripMat = GetOrCreateMat("M_HallPartition_LightStrip", new Color(1f, 0.95f, 0.82f, 1f), 0.25f, 0f);
            stripMat.EnableKeyword("_EMISSION");
            stripMat.SetColor("_EmissionColor", new Color(1.35f, 0.95f, 0.55f, 1f));
            EditorUtility.SetDirty(stripMat);
        }
        Material beamMat = GetOrCreateMat("M_HallPartition_Beam", new Color(0.22f, 0.15f, 0.10f, 1f), 0.16f, 0.04f);
        Material clerestoryMat = GetOrCreateEmissiveMat("M_HallPartition_Clerestory",
            new Color(0.90f, 0.82f, 0.66f, 1f), new Color(0.62f, 0.50f, 0.34f, 1f), 1.0f);
        Material skyGlowMat = GetOrCreateEmissiveMat("M_HallPartition_SkyGlow",
            new Color(1f, 0.94f, 0.80f, 1f), new Color(1.15f, 0.86f, 0.52f, 1f), 1.0f);

        float cxAll = (minX + maxX) * 0.5f;
        float czAll = (minZ + maxZ) * 0.5f;
        float spanX = maxX - minX;
        float spanZ = maxZ - minZ;

        // 共享屋顶
        AddWallBox(rt, "SkyRoof", new Vector3(cxAll, roofY + 0.10f, czAll),
            new Vector3(spanX + 0.5f, 0.20f, spanZ + 0.5f), ceilingMat, false);

        // 木构梁架：横向主梁（沿 X）+ 纵向次梁（沿 Z）
        int beamCount = 0;
        for (float bz = minZ + 2.4f; bz < maxZ - 0.8f; bz += 5.2f)
        {
            AddWallBox(rt, "SkyBeam_Cross_" + beamCount, new Vector3(cxAll, roofY - 0.55f, bz),
                new Vector3(spanX - 0.25f, 0.34f, 0.28f), beamMat, false);
            beamCount++;
        }
        float[] longBeamX = { -12f, -8.25f, -3.6f, 0f, 3.6f, 8.25f, 12f };
        for (int i = 0; i < longBeamX.Length; i++)
        {
            AddWallBox(rt, "SkyBeam_Long_" + i, new Vector3(longBeamX[i], roofY - 1.05f, czAll),
                new Vector3(0.26f, 0.30f, spanZ - 0.5f), beamMat, false);
            beamCount++;
        }

        // 屋顶天光长条：沿南北向贯通，强调完整大屋顶
        float[] skyStripX = { -10f, -5f, 0f, 5f, 10f };
        int skyStripCount = 0;
        for (int i = 0; i < skyStripX.Length; i++)
        {
            ExhibitStyle.CreatePlate(rt, "SkyStrip_" + i, 0.24f, 0.035f, Mathf.Max(6f, spanZ - 5f), skyGlowMat)
                .position = new Vector3(skyStripX[i], roofY - 0.14f, czAll);
            skyStripCount++;
        }

        // 外围墙上部：壁柱 + 高窗光带 + 腰线，强化“大馆”尺度而不增加碰撞
        float innerWestX = minX + thickness * 0.5f;
        float innerEastX = maxX - thickness * 0.5f;
        float innerNorthZ = maxZ - thickness * 0.5f;
        float innerSouthZ = minZ + thickness * 0.5f;
        float upperBandY = floorY + height + 0.28f;
        AddWallBox(rt, "UpperBand_West", new Vector3(innerWestX + 0.055f, upperBandY, czAll),
            new Vector3(0.10f, 0.16f, spanZ - 0.3f), beamMat, false);
        AddWallBox(rt, "UpperBand_East", new Vector3(innerEastX - 0.055f, upperBandY, czAll),
            new Vector3(0.10f, 0.16f, spanZ - 0.3f), beamMat, false);
        AddWallBox(rt, "UpperBand_North", new Vector3(cxAll, upperBandY, innerNorthZ - 0.055f),
            new Vector3(spanX - 0.3f, 0.16f, 0.10f), beamMat, false);
        AddWallBox(rt, "UpperBand_South", new Vector3(cxAll, upperBandY, innerSouthZ + 0.055f),
            new Vector3(spanX - 0.3f, 0.16f, 0.10f), beamMat, false);

        int pilasterCount = 0, clerestoryCount = 0;
        // 东西墙：壁柱
        for (float pz = -48f; pz <= -18f; pz += 6f)
        {
            AddWallBox(rt, "UpperPilaster_W_" + pilasterCount, new Vector3(innerWestX + 0.085f, floorY + roofH * 0.5f, pz),
                new Vector3(0.17f, roofH, 0.38f), beamMat, false);
            AddWallBox(rt, "UpperPilaster_E_" + pilasterCount, new Vector3(innerEastX - 0.085f, floorY + roofH * 0.5f, pz),
                new Vector3(0.17f, roofH, 0.38f), beamMat, false);
            pilasterCount += 2;
        }
        // 东西墙：高窗光带
        for (float pz = -45f; pz <= -19f; pz += 6f)
        {
            AddWallBox(rt, "Clerestory_W_" + clerestoryCount, new Vector3(innerWestX + 0.035f, floorY + 5.75f, pz),
                new Vector3(0.05f, 1.45f, 4.3f), clerestoryMat, false);
            AddWallBox(rt, "Clerestory_E_" + clerestoryCount, new Vector3(innerEastX - 0.035f, floorY + 5.75f, pz),
                new Vector3(0.05f, 1.45f, 4.3f), clerestoryMat, false);
            clerestoryCount += 2;
        }
        // 南北墙：壁柱 + 高窗光带
        float[] wallPanelX = { -12f, -6f, 0f, 6f, 12f };
        for (int i = 0; i < wallPanelX.Length; i++)
        {
            AddWallBox(rt, "Clerestory_N_" + i, new Vector3(wallPanelX[i], floorY + 5.75f, innerNorthZ - 0.035f),
                new Vector3(4.4f, 1.45f, 0.05f), clerestoryMat, false);
            AddWallBox(rt, "Clerestory_S_" + i, new Vector3(wallPanelX[i], floorY + 5.75f, innerSouthZ + 0.035f),
                new Vector3(4.4f, 1.45f, 0.05f), clerestoryMat, false);
            clerestoryCount += 2;
        }
        float[] northPilasterX = { -13.5f, -9f, -4.5f, 4.5f, 9f, 13.5f };
        for (int i = 0; i < northPilasterX.Length; i++)
        {
            AddWallBox(rt, "UpperPilaster_N_" + i, new Vector3(northPilasterX[i], floorY + roofH * 0.5f, innerNorthZ - 0.085f),
                new Vector3(0.38f, roofH, 0.17f), beamMat, false);
            pilasterCount++;
        }

        // 各厅高位吊挂灯带（无低吊顶遮挡，灯带在 3.6m 左右悬吊，仍按厅组织光池）
        int ceilingCount = 1, lightStripCount = 0;
        if (catalog.halls != null)
        {
            for (int i = 0; i < catalog.halls.Count; i++)
            {
                HallDto h = catalog.halls[i];
                if (h == null || h.bounds == null) continue;
                float x0 = h.bounds.min_x, x1 = h.bounds.max_x;
                float z0 = h.bounds.min_z, z1 = h.bounds.max_z;
                float w = x1 - x0, d = z1 - z0;
                float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
                bool northHall = d < 15f;
                float barY = floorY + height + 0.78f;
                float barLen = Mathf.Max(3.2f, d - (northHall ? 3.8f : 7.0f));
                float[] offsets;
                if (northHall) offsets = w > 20f ? new float[] { -8f, -3.2f, 3.2f, 8f } : new float[] { -2.4f, 2.4f };
                else if (w > 10f) offsets = new float[] { -2.7f, 2.7f };
                else offsets = new float[] { -0.62f, 0.62f };
                for (int k = 0; k < offsets.Length; k++)
                {
                    ExhibitStyle.CreatePlate(rt, "PendantLight_" + h.id + "_" + k, 0.12f, 0.045f, barLen, stripMat)
                        .position = new Vector3(cx + offsets[k], barY, cz);
                    lightStripCount++;
                    // 两端细吊杆接到屋顶梁架
                    float rodH = Mathf.Max(0.5f, roofY - 0.7f - barY);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        AddWallBox(rt, "PendantRod_" + h.id + "_" + k + (s < 0 ? "A" : "B"),
                            new Vector3(cx + offsets[k], barY + rodH * 0.5f, cz + s * (barLen * 0.5f - 0.35f)),
                            new Vector3(0.024f, rodH, 0.024f), beamMat, false);
                    }
                }
                // 展厅地面主题色内嵌边框：界定每个厅的领域，又不阻挡通行
                float inset = 0.62f;
                float bx0 = x0 + inset, bx1 = x1 - inset, bz0 = z0 + inset, bz1 = z1 - inset;
                float inlayY = floorY + 0.012f;
                Material inlayMat = AccentMat(h);
                AddWallBox(rt, "FloorInlay_" + h.id + "_S", new Vector3(cx, inlayY, bz0),
                    new Vector3(Mathf.Max(0.2f, bx1 - bx0), 0.010f, 0.035f), inlayMat, false);
                AddWallBox(rt, "FloorInlay_" + h.id + "_N", new Vector3(cx, inlayY, bz1),
                    new Vector3(Mathf.Max(0.2f, bx1 - bx0), 0.010f, 0.035f), inlayMat, false);
                AddWallBox(rt, "FloorInlay_" + h.id + "_W", new Vector3(bx0, inlayY, cz),
                    new Vector3(0.035f, 0.010f, Mathf.Max(0.2f, bz1 - bz0)), inlayMat, false);
                AddWallBox(rt, "FloorInlay_" + h.id + "_E", new Vector3(bx1, inlayY, cz),
                    new Vector3(0.035f, 0.010f, Mathf.Max(0.2f, bz1 - bz0)), inlayMat, false);
            }
        }

        // 5c) 上方巨型悬空装置：海上丝路“天穹巨舟”，横跨河姆渡/青瓷/青铜银器/竹刻四个主题厅上方。
        //    位于 z=-38、y≈4.8m（低于屋顶梁架、高于 3.5m 内隔墙），不占用展厅净空，也不随单厅显隐。
        Material boatHullMat = GetOrCreateMat("M_HallPartition_SkyBoatHull", new Color(0.31f, 0.18f, 0.10f, 1f), 0.22f, 0.04f);
        Material boatRibMat = GetOrCreateMat("M_HallPartition_SkyBoatRib", new Color(0.63f, 0.47f, 0.25f, 1f), 0.30f, 0.22f);
        Material boatTrimMat = GetOrCreateMat("M_HallPartition_SkyBoatTrim", new Color(0.86f, 0.65f, 0.30f, 1f), 0.42f, 0.42f);
        BuildSkyBoat(rt, new Vector3(0f, floorY + 5.45f, -38f), 25f, 3.3f, 1.55f, roofY - 0.55f,
            boatHullMat, boatRibMat, boatTrimMat, skyGlowMat, beamMat);

        // 旧场景中央地标 V3_HallLandmark 宽 9m，横跨河姆渡厅入口并伸入两侧展厅；
        // 与常驻隔断冲突且堵住河姆渡南门，仅在场景编辑态把它隐藏（不删除对象，可恢复）。
        bool hidLegacyLandmark = false;
        GameObject legacyLandmark = GameObject.Find("V3_HallLandmark");
        if (legacyLandmark != null && legacyLandmark.activeSelf)
        {
            legacyLandmark.SetActive(false);
            hidLegacyLandmark = true;
        }
        // 旧开放大厅的四个主题分区布景（展台/玻璃柜/长凳/花槽/隔断屏）嵌入新展厅，会与新展位冲突，统一隐藏。
        int hidLegacyPropGroups = SuppressLegacyInteriorProps();

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var report = new StringBuilder();
        report.Append("已固化展厅隔断到场景「").Append(scene.name).Append("」：");
        report.Append("\n  · 根节点 ").Append(RootName).Append("（常驻静态，不随展厅切换显隐）");
        report.Append("\n  · 墙体 ").Append(wallCount).Append(" 段，门洞 ").Append(portalCount).Append(" 个，文字 ").Append(textCount).Append(" 处");
        report.Append("\n  · 共享挑高屋顶 ").Append(roofH.ToString("F1")).Append("m（内墙 ").Append(height.ToString("F1")).Append("m 分厅），木梁 ")
              .Append(beamCount).Append(" 道，高窗 ").Append(clerestoryCount).Append(" 片，壁柱 ").Append(pilasterCount)
              .Append(" 根，天光条 ").Append(skyStripCount).Append(" 条，吊挂灯带 ").Append(lightStripCount).Append(" 条");
        report.Append("\n  · 上方装置：天穹巨舟 1 座（长 25m，横跨四个南侧主题厅上方 z=-38，不随单厅显隐、不占展厅净空）");
        report.Append("\n  · 南侧入口墙 z=").Append(minZ.ToString("F1")).Append("，北侧收束墙 z=").Append(northZ.ToString("F1"));
        report.Append("\n  · 门洞尺寸：南 ").Append(cfg.south_portal_width.ToString("F1")).Append("m / 北 ").Append(cfg.north_portal_width.ToString("F1"))
              .Append("m，净高 ").Append(portalH.ToString("F1")).Append("m；墙高 ").Append(height.ToString("F1")).Append("m");
        report.Append("\n  · 旧地标 V3_HallLandmark 已隐藏=").Append(hidLegacyLandmark ? "是（可恢复）" : "否/原本已隐藏");
        report.Append("\n  · 旧主题分区/开放大厅合并布景已隐藏组数=").Append(hidLegacyPropGroups).Append("（含 AtmosphereFill、V2_CentralAtrium 与四个旧主题区）");
        report.Append("\n  · 场景已保存=").Append(saved).Append("；隔断不放进 _Halls/Hall_<id>。");
        return report.ToString();
    }

    // 隐藏旧开放大厅的主题布景，避免旧展台/柜体/花槽叠在新隔断展厅内（只 SetActive(false)，不删对象）。
    static int SuppressLegacyInteriorProps()
    {
        int count = 0;
        GameObject mood = GameObject.Find("_VR_InteriorMood");
        if (mood != null)
        {
            // 旧开放大厅按材质合并的整层布景（含旧展台/屏风/货架/长凳/花槽）会横穿新展厅，改用新吊顶与展陈。
            string[] legacyGroups = { "AtmosphereFill", "V2_CentralAtrium" };
            for (int i = 0; i < legacyGroups.Length; i++)
            {
                Transform g = mood.transform.Find(legacyGroups[i]);
                if (g != null && g.gameObject.activeSelf)
                {
                    g.gameObject.SetActive(false);
                    count++;
                }
            }
            string[] legacyZones = { "Zone_zone_port", "Zone_zone_tianyi", "Zone_zone_reddowry", "Zone_zone_rooftop" };
            for (int i = 0; i < legacyZones.Length; i++)
            {
                Transform z = mood.transform.Find(legacyZones[i]);
                if (z != null && z.gameObject.activeSelf)
                {
                    z.gameObject.SetActive(false);
                    count++;
                }
            }
            Transform arch = mood.transform.Find("Zone_zone_architecture");
            if (arch != null)
            {
                Transform screen = arch.Find("P_arch_screen");
                if (screen != null && screen.gameObject.activeSelf)
                {
                    screen.gameObject.SetActive(false);
                    count++;
                }
            }
        }
        return count;
    }

    // ------------------------------------------------------------------ 墙体与门洞
    static void BuildWallAlongX(Transform parent, string prefix, float z, float xMin, float xMax,
        List<PortalOpening> openings, float floorY, float height, float thickness, float portalH,
        Material wallMat, Material frameMat, Material woodMat, Material signBackMat,
        ref int wallCount, ref int portalCount, ref int textCount)
    {
        openings.Sort((a, b) => a.centerX.CompareTo(b.centerX));
        float cursor = xMin;
        int seg = 0;
        for (int i = 0; i < openings.Count; i++)
        {
            PortalOpening op = openings[i];
            float left = op.centerX - op.width * 0.5f;
            float right = op.centerX + op.width * 0.5f;
            if (left - cursor > 0.04f)
            {
                float w = left - cursor;
                AddWallBox(parent, prefix + "_Seg" + (seg++), new Vector3((cursor + left) * 0.5f, floorY + height * 0.5f, z),
                    new Vector3(w, height, thickness), wallMat, true);
                wallCount++;
            }
            float wallTop = floorY + height;
            float openingTop = floorY + portalH;
            if (wallTop - openingTop > 0.04f)
            {
                AddWallBox(parent, prefix + "_Lintel" + i, new Vector3(op.centerX, (openingTop + wallTop) * 0.5f, z),
                    new Vector3(op.width, wallTop - openingTop, thickness), wallMat, true);
                wallCount++;
            }
            float jambW = 0.18f * (thickness / 0.22f);
            float jambD = thickness + 0.10f;
            // 门框立柱放在洞口外侧，不缩窄净宽；保留碰撞让玩家/AI 从门洞中间通过
            AddWallBox(parent, prefix + "_JambL" + i, new Vector3(left - jambW * 0.5f, floorY + portalH * 0.5f, z),
                new Vector3(jambW, portalH, jambD), AccentMat(op.hall), true);
            AddWallBox(parent, prefix + "_JambR" + i, new Vector3(right + jambW * 0.5f, floorY + portalH * 0.5f, z),
                new Vector3(jambW, portalH, jambD), AccentMat(op.hall), true);
            AddWallBox(parent, prefix + "_Beam" + i, new Vector3(op.centerX, openingTop + 0.09f, z),
                new Vector3(op.width + jambW * 2f + 0.30f, 0.18f, jambD + 0.04f), frameMat, false);

            // 门槛主题色带（无碰撞薄板）
            Transform threshold = ExhibitStyle.CreatePlate(parent, prefix + "_Threshold" + i, op.width - 0.28f, 0.016f, 0.42f, AccentMat(op.hall));
            threshold.position = new Vector3(op.centerX, floorY + 0.014f, z);

            // 门楣导视牌（朝南：面向序厅 / 本厅来路）
            string signPrefix = prefix + "_Sign" + i;
            float signW = Mathf.Min(Mathf.Max(op.width, 2.35f) + 0.42f, 3.4f);
            float signH = 0.46f;
            float signY = floorY + portalH + 0.40f;
            float signZ = z - thickness * 0.5f - 0.045f;
            GameObject node = new GameObject(signPrefix);
            node.transform.SetParent(parent, false);
            node.transform.position = new Vector3(op.centerX, signY, signZ);
            node.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            Transform nt = node.transform;

            ExhibitStyle.CreatePlate(nt, "Plate", signW, signH, 0.05f, signBackMat);
            Color accent = HallCatalog.ParseHex(op.hall.color, ExhibitStyle.TextAmberColor);
            Material accentMat = AccentMat(op.hall);
            ExhibitStyle.CreatePlate(nt, "TrimTop", signW, 0.035f, 0.02f, accentMat).localPosition = new Vector3(0f, signH * 0.5f - 0.0175f, -0.033f);
            ExhibitStyle.CreatePlate(nt, "TrimBottom", signW, 0.035f, 0.02f, accentMat).localPosition = new Vector3(0f, -signH * 0.5f + 0.0175f, -0.033f);

            string title = op.north ? (op.hall.name + " · 北门") : (op.hall.name + " · 南门");
            TextMesh tmTitle = ExhibitStyle.CreateText("Title", title, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(tmTitle, signW - 0.30f, 0.13f);
            ExhibitStyle.Attach(tmTitle, nt, new Vector3(-signW * 0.5f + 0.15f, 0.085f, -0.034f));
            textCount++;

            string line = op.north
                ? (string.IsNullOrEmpty(op.hall.next_hint) ? "下一章 · 圆明园兽首厅" : op.hall.next_hint)
                : (string.IsNullOrEmpty(op.hall.question) ? op.hall.theme : "本章问题：" + op.hall.question);
            TextMesh tmNote = ExhibitStyle.CreateText("Note", line, accent, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(tmNote, signW - 0.30f, 0.085f);
            ExhibitStyle.Attach(tmNote, nt, new Vector3(-signW * 0.5f + 0.15f, -0.115f, -0.034f));
            textCount++;

            portalCount++;
            cursor = Mathf.Max(cursor, right);
        }
        if (xMax - cursor > 0.04f)
        {
            float w = xMax - cursor;
            AddWallBox(parent, prefix + "_Seg" + (seg++), new Vector3((cursor + xMax) * 0.5f, floorY + height * 0.5f, z),
                new Vector3(w, height, thickness), wallMat, true);
            wallCount++;
        }
    }

    static void AddSkirting(Transform parent, string name, float x, float z0, float z1, float floorY, float thickness, Material mat)
    {
        AddWallBox(parent, name, new Vector3(x, floorY + 0.16f, (z0 + z1) * 0.5f),
            new Vector3(thickness + 0.08f, 0.32f, z1 - z0), mat, false);
    }

    static void AddSideBand(Transform parent, string name, float x, float z0, float z1, float y, Material mat, bool leftSide)
    {
        // 用薄板贴在墙面一侧；不保留碰撞，避免影响行走
        Transform t = ExhibitStyle.CreatePlate(parent, name, z1 - z0 - 0.30f, 0.12f, 0.018f, mat);
        t.rotation = Quaternion.Euler(0f, 90f, 0f);
        t.position = new Vector3(x, y, (z0 + z1) * 0.5f);
    }

    static GameObject AddWallBox(Transform parent, string name, Vector3 center, Vector3 size, Material mat, bool keepCollider)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.localScale = size;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
        if (!keepCollider)
        {
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
        }
        return go;
    }

    // ------------------------------------------------------------------ 天穹巨舟（共享高厅上方装置）
    static void BuildSkyBoat(Transform parent, Vector3 keelWorld, float length, float width, float hullH, float roofBeamY,
        Material hullMat, Material ribMat, Material trimMat, Material glowMat, Material beamMat)
    {
        GameObject rootGo = new GameObject("SkyBoat");
        rootGo.transform.SetParent(parent, false);
        rootGo.transform.position = keelWorld;
        Transform root = rootGo.transform;
        float halfL = length * 0.5f;
        float halfW = width * 0.5f;
        int stations = 25;
        int rings = 6;

        // 船体外壳网格（单网格，外表面朝下/朝外；带平甲板封顶避免从上方看穿）
        var verts = new List<Vector3>(stations * rings * 2 + stations * 2);
        var uvs = new List<Vector2>(verts.Capacity);
        var tris = new List<int>(stations * rings * 12 + stations * 12);
        for (int i = 0; i < stations; i++)
        {
            float u = -1f + 2f * i / (stations - 1);
            float x = u * halfL;
            float hw = BoatHalfWidth(u, halfW);
            float rise = BoatRise(u, hullH);
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                for (int k = 0; k < rings; k++)
                {
                    float theta = (k / (float)(rings - 1)) * (Mathf.PI * 0.5f);
                    float z = side * hw * Mathf.Sin(theta);
                    float y = rise + hullH * (1f - Mathf.Cos(theta));
                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(i / (float)(stations - 1), k / (float)(rings - 1)));
                }
            }
        }
        for (int i = 0; i < stations - 1; i++)
        {
            for (int s = 0; s < 2; s++)
            {
                for (int k = 0; k < rings - 1; k++)
                {
                    int a = (i * 2 + s) * rings + k;
                    int b = ((i + 1) * 2 + s) * rings + k;
                    int c = ((i + 1) * 2 + s) * rings + k + 1;
                    int d = (i * 2 + s) * rings + k + 1;
                    if (s == 1)
                    {
                        tris.Add(a); tris.Add(b); tris.Add(c);
                        tris.Add(a); tris.Add(c); tris.Add(d);
                    }
                    else
                    {
                        tris.Add(a); tris.Add(c); tris.Add(b);
                        tris.Add(a); tris.Add(d); tris.Add(c);
                    }
                }
            }
        }
        // 甲板（封顶）
        int deckStart = verts.Count;
        for (int i = 0; i < stations; i++)
        {
            float u = -1f + 2f * i / (stations - 1);
            float hw = BoatHalfWidth(u, halfW);
            float topY = BoatRise(u, hullH) + hullH;
            verts.Add(new Vector3(u * halfL, topY, -hw));
            uvs.Add(new Vector2(i / (float)(stations - 1), 0f));
            verts.Add(new Vector3(u * halfL, topY, hw));
            uvs.Add(new Vector2(i / (float)(stations - 1), 1f));
        }
        for (int i = 0; i < stations - 1; i++)
        {
            int p0 = deckStart + i * 2;
            int s0 = p0 + 1;
            int p1 = deckStart + (i + 1) * 2;
            int s1 = p1 + 1;
            tris.Add(p0); tris.Add(s0); tris.Add(s1);
            tris.Add(p0); tris.Add(s1); tris.Add(p1);
        }
        Mesh mesh = new Mesh();
        mesh.name = "SkyBoatHull";
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EnsureFolder("Assets", "Generated");
        EnsureFolder("Assets/Generated", "InteriorMeshes");
        string meshPath = "Assets/Generated/InteriorMeshes/SkyBoatHull.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null) AssetDatabase.DeleteAsset(meshPath);
        AssetDatabase.CreateAsset(mesh, meshPath);
        GameObject hullGo = new GameObject("SkyBoat_Hull");
        hullGo.transform.SetParent(root, false);
        hullGo.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer hullMr = hullGo.AddComponent<MeshRenderer>();
        hullMr.sharedMaterial = hullMat;
        hullMr.shadowCastingMode = ShadowCastingMode.Off;
        hullMr.receiveShadows = false;

        // 船肋：9 道沿船身横截面排列，从下方仰视能看到明显的骨架节奏
        for (int r = 0; r < 9; r++)
        {
            float u = -1f + 2f * r / 8f;
            var pts = new List<Vector3>();
            for (int k = rings - 1; k >= 0; k--)
            {
                float theta = (k / (float)(rings - 1)) * (Mathf.PI * 0.5f);
                pts.Add(BoatPoint(u, halfL, halfW, hullH, theta, -1));
            }
            for (int k = 1; k < rings; k++)
            {
                float theta = (k / (float)(rings - 1)) * (Mathf.PI * 0.5f);
                pts.Add(BoatPoint(u, halfL, halfW, hullH, theta, 1));
            }
            for (int j = 0; j < pts.Count - 1; j++)
                AddBeamLocal(root, "SkyBoat_Rib", pts[j], pts[j + 1], 0.062f, ribMat);
        }

        // 舷边金线 + 龙骨
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < stations - 1; i += 3)
            {
                float u0 = -1f + 2f * i / (stations - 1);
                float u1 = -1f + 2f * Mathf.Min(stations - 1, i + 3) / (stations - 1);
                Vector3 a = BoatPoint(u0, halfL, halfW, hullH, Mathf.PI * 0.5f, side);
                Vector3 b = BoatPoint(u1, halfL, halfW, hullH, Mathf.PI * 0.5f, side);
                AddBeamLocal(root, "SkyBoat_Rail", a, b, 0.105f, trimMat);
            }
        }
        for (int i = 0; i < stations - 1; i += 3)
        {
            float u0 = -1f + 2f * i / (stations - 1);
            float u1 = -1f + 2f * Mathf.Min(stations - 1, i + 3) / (stations - 1);
            Vector3 a = BoatPoint(u0, halfL, halfW, hullH, 0f, 1);
            Vector3 b = BoatPoint(u1, halfL, halfW, hullH, 0f, 1);
            AddBeamLocal(root, "SkyBoat_Keel", a, b, 0.11f, hullMat);
        }

        // 首尾高翘饰件（金木质感，像龙舟首尾）
        for (int side = -1; side <= 1; side += 2)
        {
            float xEnd = side * halfL;
            float rise = BoatRise(side * 0.96f, hullH);
            Vector3 basePt = new Vector3(xEnd * 0.95f, rise + 0.10f, 0f);
            Vector3 tipPt = new Vector3(xEnd * 1.06f, rise + 1.05f, 0f);
            AddBeamLocal(root, "SkyBoat_ProwMain", basePt, tipPt, 0.13f, trimMat);
            Vector3 midPt = new Vector3(xEnd * 0.99f, rise + 0.48f, 0f);
            Vector3 finPt = new Vector3(xEnd * 1.13f, rise + 0.78f, 0f);
            AddBeamLocal(root, "SkyBoat_ProwFin", midPt, finPt, 0.085f, trimMat);
        }

        // 悬吊索：5 组双索从舷边接到屋顶横梁
        float roofLocalY = roofBeamY - keelWorld.y;
        float[] cableX = { -9.4f, -4.7f, 0f, 4.7f, 9.4f };
        for (int c = 0; c < cableX.Length; c++)
        {
            float u = cableX[c] / halfL;
            float hw = BoatHalfWidth(u, halfW);
            float rise = BoatRise(u, hullH);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 a = new Vector3(cableX[c], rise + hullH, side * hw);
                Vector3 b = new Vector3(cableX[c], roofLocalY, side * hw * 0.95f);
                AddBeamLocal(root, "SkyBoat_Cable", a, b, 0.028f, beamMat);
            }
        }

        // 船腹下 3 盏暖光吊灯（自发光，不增加实时点光源）
        float[] lanternX = { -7f, 0f, 7f };
        for (int i = 0; i < lanternX.Length; i++)
        {
            float u = lanternX[i] / halfL;
            float ky = BoatRise(u, hullH);
            AddBeamLocal(root, "SkyBoat_LanternRod",
                new Vector3(lanternX[i], ky, 0f), new Vector3(lanternX[i], ky - 0.72f, 0f), 0.025f, beamMat);
            GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "SkyBoat_Lantern_" + i;
            orb.transform.SetParent(root, false);
            orb.transform.localPosition = new Vector3(lanternX[i], ky - 0.88f, 0f);
            orb.transform.localScale = Vector3.one * 0.34f;
            Collider col = orb.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            MeshRenderer omr = orb.GetComponent<MeshRenderer>();
            if (omr != null)
            {
                omr.sharedMaterial = glowMat;
                omr.shadowCastingMode = ShadowCastingMode.Off;
                omr.receiveShadows = false;
            }
        }
    }

    static float BoatHalfWidth(float u, float halfW)
    {
        float t = Mathf.Max(0f, 1f - u * u);
        return Mathf.Max(0.10f, halfW * Mathf.Pow(t, 0.62f));
    }

    static float BoatRise(float u, float hullH)
    {
        return Mathf.Pow(Mathf.Abs(u), 3f) * 0.62f;
    }

    static Vector3 BoatPoint(float u, float halfL, float halfW, float hullH, float theta, int side)
    {
        float hw = BoatHalfWidth(u, halfW);
        float rise = BoatRise(u, hullH);
        return new Vector3(u * halfL, rise + hullH * (1f - Mathf.Cos(theta)), side * hw * Mathf.Sin(theta));
    }

    static Transform AddBeamLocal(Transform parent, string name, Vector3 a, Vector3 b, float thickness, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);
        Transform t = go.transform;
        t.SetParent(parent, false);
        Vector3 d = b - a;
        float len = Mathf.Max(0.01f, d.magnitude);
        t.localPosition = (a + b) * 0.5f;
        t.localRotation = d.sqrMagnitude > 1e-8f ? Quaternion.FromToRotation(Vector3.right, d / len) : Quaternion.identity;
        t.localScale = new Vector3(len, thickness, thickness);
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
        return t;
    }

    static Material GetOrCreateEmissiveMat(string name, Color color, Color emission, float intensity)
    {
        EnsureFolder("Assets/Materials", "Halls");
        EnsureFolder(HallMatDir, "Partitions");
        string path = PartitionMatDir + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Standard");
        if (mat == null)
        {
            mat = new Material(shader);
            mat.name = name;
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.shader != shader) mat.shader = shader;
        mat.color = color;
        mat.SetFloat("_Glossiness", 0.18f);
        mat.SetFloat("_Metallic", 0f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", emission * intensity);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ------------------------------------------------------------------ 资源读取
    static HallDto FindHall(HallCatalogResponse catalog, string id)
    {
        if (catalog == null || catalog.halls == null || string.IsNullOrEmpty(id)) return null;
        for (int i = 0; i < catalog.halls.Count; i++)
        {
            if (catalog.halls[i] != null && catalog.halls[i].id == id) return catalog.halls[i];
        }
        return null;
    }

    static HallCatalogResponse LoadCatalog()
    {
        try
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../backend/content/exhibition_halls.json"));
            if (File.Exists(path))
            {
                HallCatalogResponse resp = JsonUtility.FromJson<HallCatalogResponse>(File.ReadAllText(path, Encoding.UTF8));
                if (resp != null && resp.halls != null && resp.halls.Count > 0) return resp;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[HallPartition] 读取 exhibition_halls.json 失败，使用内置目录：" + ex.Message);
        }
        return HallCatalog.Builtin();
    }

    static PartitionConfig LoadConfig()
    {
        try
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../backend/content/museum_partitions.json"));
            if (!File.Exists(path))
            {
                Debug.LogWarning("[HallPartition] 缺少 museum_partitions.json：" + path);
                return null;
            }
            return JsonUtility.FromJson<PartitionConfig>(File.ReadAllText(path, Encoding.UTF8));
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[HallPartition] 读取 museum_partitions.json 失败：" + ex.Message);
            return null;
        }
    }

    static Material AccentMat(HallDto hall)
    {
        if (hall == null) return LoadMat(HallMatDir + "/M_Hall_SignBack.mat", "M_HallPartition_Accent", ExhibitStyle.TextAmberColor, 0.28f, 0.18f);
        Color c = HallCatalog.ParseHex(hall.color, ExhibitStyle.TextAmberColor);
        return LoadMat(HallMatDir + "/M_Hall_" + hall.id + "_Accent.mat", "M_Hall_" + hall.id + "_Accent", c, 0.28f, 0.18f);
    }

    static Material LoadMat(string assetPath, string fallbackName, Color color, float smoothness, float metallic)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat != null) return mat;
        return GetOrCreateMat(fallbackName, color, smoothness, metallic);
    }

    static Material GetOrCreateMat(string name, Color color, float smoothness, float metallic)
    {
        EnsureFolder("Assets/Materials", "Halls");
        EnsureFolder(HallMatDir, "Partitions");
        string path = PartitionMatDir + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Standard");
        if (mat == null)
        {
            mat = new Material(shader);
            mat.name = name;
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.shader != shader) mat.shader = shader;
        mat.color = color;
        mat.SetFloat("_Glossiness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void EnsureFolder(string parent, string leaf)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + leaf)) AssetDatabase.CreateFolder(parent, leaf);
    }

    static GameObject FindRoot(UnityEngine.SceneManagement.Scene scene, string name)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].name == name) return roots[i];
        }
        return null;
    }
}