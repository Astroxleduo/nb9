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
public static partial class MuseumHallPartitionBuilder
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
        public float wall_height = 4.4f;
        public float wall_thickness = 0.22f;
        public float portal_height = 3.1f;
        public float south_portal_width = 3.0f;
        public float north_portal_width = 3.0f;
        public PartitionBounds outer_bounds;
        public string[] south_halls;
        public string north_hall;
        public float north_wall_z = -8.0f;
        public string north_portal_hint = "下一章 · 圆明园兽首厅";
        public CorridorConfig corridor;
        public UpperHallConfig upper_hall;
    }

    [Serializable]
    class CorridorConfig
    {
        public float min_z = -8f;
        public float max_z = -0.8f;
        public float exit_x = -0.65f;
        public float exit_width = 3.4f;
        public string exit_title = "中轴大厅 · 出口";
        public string exit_note = "沿主轴上二层 · 圆明园兽首厅";
    }

    [Serializable]
    class UpperHallConfig
    {
        public string hall_id = "hall_zodiac";
        public float floor_y = 13.26f;
        public float min_x = 8f;
        public float max_x = 22f;
        public float min_z = -58f;
        public float max_z = -20f;
        public float wall_height = 6.6f;
        public string portal_side = "west";
        public float portal_z = -30f;
        public float portal_width = 2.8f;
        public float portal_height = 3.2f;
    }

    class PortalOpening
    {
        public float centerX;
        public float width;
        public HallDto hall;
        public bool north;
        public string title;
        public string note;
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
        CorridorConfig corridor = cfg.corridor ?? new CorridorConfig();
        UpperHallConfig upper = cfg.upper_hall;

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

        // 1) 南侧入口端墙：每个主题厅一个入口门洞（3.0m 宽，正对入口大厅）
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

        // 2) 四厅北端收束墙：四个门洞都通向共享廊道（z=-8..-0.8），再经中轴出口进入馆内主厅/上二层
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

        // 3) 外围墙 + 共享挑高屋顶：内隔墙 4.4m，外围墙与屋顶 9.2m，上部贯通为共享大厅
        float roofH = 9.2f;
        float roofY = floorY + roofH;
        AddWallBox(rt, "Wall_OuterWest", new Vector3(minX, floorY + roofH * 0.5f, (minZ + maxZ) * 0.5f),
            new Vector3(thickness, roofH, maxZ - minZ), wallMat, true);
        wallCount++;
        AddWallBox(rt, "Wall_OuterEast", new Vector3(maxX, floorY + roofH * 0.5f, (minZ + maxZ) * 0.5f),
            new Vector3(thickness, roofH, maxZ - minZ), wallMat, false);
        wallCount++;
        // 北侧外端墙只保留中轴出口（x=-0.65，净宽 3.4m），正对原馆主轴上二层门洞
        var exitOpenings = new List<PortalOpening>
        {
            new PortalOpening
            {
                centerX = corridor.exit_x,
                width = corridor.exit_width,
                hall = null,
                north = false,
                title = corridor.exit_title,
                note = corridor.exit_note
            }
        };
        BuildWallAlongX(rt, "Wall_OuterNorth", maxZ, minX, maxX, exitOpenings, floorY, roofH, thickness, portalH,
            wallMat, frameMat, woodMat, signBackMat, ref wallCount, ref portalCount, ref textCount);
        // 南侧入口墙在 4.4m 门楣之上继续接到共享屋顶，避免外部看穿屋顶。
        float southUpperH = roofH - height;
        AddWallBox(rt, "Wall_South_Upper", new Vector3((minX + maxX) * 0.5f, floorY + height + southUpperH * 0.5f, minZ),
            new Vector3(maxX - minX, southUpperH, thickness), wallMat, false);
        wallCount++;

        // 4) 四个主题厅之间的三道纵向隔墙（南起 z=-59，北至共享廊道 z=-8）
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

        // 5) 东西外墙内侧主题腰带（覆盖四厅及共享廊道）
        if (southHalls.Count > 0)
        {
            HallDto west = southHalls[0];
            HallDto east = southHalls[southHalls.Count - 1];
            float z0 = west.bounds.min_z, z1 = corridor.max_z - 0.4f;
            AddSideBand(rt, "Wall_OuterWest_Band", minX + thickness * 0.5f + 0.011f, z0, z1, floorY + 1.12f, AccentMat(west), false);
            AddSideBand(rt, "Wall_OuterEast_Band", maxX - thickness * 0.5f - 0.011f, z0, z1, floorY + 1.12f, AccentMat(east), true);
        }

        // 6) 共享挑高屋顶 + 木构梁架 + 高窗光带 + 吊挂灯带
        Material ceilingMat = LoadMat(HallMatDir + "/M_HallPartition_Ceiling.mat", "M_HallPartition_Ceiling",
            new Color(0.16f, 0.14f, 0.12f, 1f), 0.04f, 0f);
        // 吊挂灯带专用材质：压低发光强度，避免顶灯条在截图/实拍中一片过曝（不再复用全馆公共 M_Int_LightStrip）
        Material stripMat = GetOrCreateEmissiveMat("M_HallPartition_LightStrip",
            new Color(1f, 0.94f, 0.80f, 1f), new Color(0.55f, 0.39f, 0.21f, 1f), 1.0f);
        Material beamMat = GetOrCreateMat("M_HallPartition_Beam", new Color(0.22f, 0.15f, 0.10f, 1f), 0.16f, 0.04f);
        Material clerestoryMat = GetOrCreateEmissiveMat("M_HallPartition_Clerestory",
            new Color(0.88f, 0.80f, 0.65f, 1f), new Color(0.38f, 0.31f, 0.21f, 1f), 1.0f);
        Material skyGlowMat = GetOrCreateEmissiveMat("M_HallPartition_SkyGlow",
            new Color(1f, 0.94f, 0.80f, 1f), new Color(0.46f, 0.34f, 0.20f, 1f), 1.0f);
        Material upperGlassMat = GetOrCreateMat("M_HallPartition_UpperGlass",
            new Color(0.34f, 0.44f, 0.56f, 1f), 0.38f, 0.45f);

        float cxAll = (minX + maxX) * 0.5f;
        float czAll = (minZ + maxZ) * 0.5f;
        float spanX = maxX - minX;
        float spanZ = maxZ - minZ;

        AddWallBox(rt, "SkyRoof", new Vector3(cxAll, roofY + 0.10f, czAll),
            new Vector3(spanX + 0.5f, 0.20f, spanZ + 0.5f), ceilingMat, false);

        int beamCount = 0;
        for (float bz = minZ + 2.4f; bz < maxZ - 0.8f; bz += 5.2f)
        {
            AddWallBox(rt, "SkyBeam_Cross_" + beamCount, new Vector3(cxAll, roofY - 0.55f, bz),
                new Vector3(spanX - 0.25f, 0.34f, 0.28f), beamMat, false);
            beamCount++;
        }
        float[] longBeamFrac = { -0.42f, -0.28f, -0.13f, 0f, 0.13f, 0.28f, 0.42f };
        for (int i = 0; i < longBeamFrac.Length; i++)
        {
            AddWallBox(rt, "SkyBeam_Long_" + i, new Vector3(cxAll + longBeamFrac[i] * spanX, roofY - 1.05f, czAll),
                new Vector3(0.26f, 0.30f, spanZ - 0.5f), beamMat, false);
            beamCount++;
        }

        float[] skyStripFrac = { -0.34f, -0.17f, 0f, 0.17f, 0.34f };
        int skyStripCount = 0;
        for (int i = 0; i < skyStripFrac.Length; i++)
        {
            ExhibitStyle.CreatePlate(rt, "SkyStrip_" + i, 0.24f, 0.035f, Mathf.Max(6f, spanZ - 5f), skyGlowMat)
                .position = new Vector3(cxAll + skyStripFrac[i] * spanX, roofY - 0.14f, czAll);
            skyStripCount++;
        }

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
        for (float pz = minZ + 5f; pz <= maxZ - 4f; pz += 7f)
        {
            AddWallBox(rt, "UpperPilaster_W_" + pilasterCount, new Vector3(innerWestX + 0.085f, floorY + roofH * 0.5f, pz),
                new Vector3(0.17f, roofH, 0.38f), beamMat, false);
            AddWallBox(rt, "UpperPilaster_E_" + pilasterCount, new Vector3(innerEastX - 0.085f, floorY + roofH * 0.5f, pz),
                new Vector3(0.17f, roofH, 0.38f), beamMat, false);
            pilasterCount += 2;
            AddWallBox(rt, "Clerestory_W_" + clerestoryCount, new Vector3(innerWestX + 0.035f, floorY + 5.9f, pz + 1.8f),
                new Vector3(0.05f, 1.45f, 4.3f), clerestoryMat, false);
            AddWallBox(rt, "Clerestory_E_" + clerestoryCount, new Vector3(innerEastX - 0.035f, floorY + 5.9f, pz + 1.8f),
                new Vector3(0.05f, 1.45f, 4.3f), clerestoryMat, false);
            clerestoryCount += 2;
        }
        float[] wallPanelFrac = { -0.36f, -0.18f, 0f, 0.18f, 0.36f };
        float panelW = Mathf.Clamp(spanX * 0.14f, 3.4f, 6.2f);
        for (int i = 0; i < wallPanelFrac.Length; i++)
        {
            float px = cxAll + wallPanelFrac[i] * spanX;
            AddWallBox(rt, "Clerestory_N_" + i, new Vector3(px, floorY + 5.9f, innerNorthZ - 0.035f),
                new Vector3(panelW, 1.45f, 0.05f), clerestoryMat, false);
            AddWallBox(rt, "Clerestory_S_" + i, new Vector3(px, floorY + 5.9f, innerSouthZ + 0.035f),
                new Vector3(panelW, 1.45f, 0.05f), clerestoryMat, false);
            clerestoryCount += 2;
        }
        float[] northPilasterFrac = { -0.42f, -0.30f, -0.18f, -0.06f, 0.06f, 0.18f, 0.30f, 0.42f };
        for (int i = 0; i < northPilasterFrac.Length; i++)
        {
            AddWallBox(rt, "UpperPilaster_N_" + i, new Vector3(cxAll + northPilasterFrac[i] * spanX, floorY + roofH * 0.5f, innerNorthZ - 0.085f),
                new Vector3(0.38f, roofH, 0.17f), beamMat, false);
            pilasterCount++;
        }

        // 各厅吊挂灯带 + 地面主题色内嵌边框（兽首厅在二层，使用独立层高）
        int lightStripCount = 0;
        if (catalog.halls != null)
        {
            for (int i = 0; i < catalog.halls.Count; i++)
            {
                HallDto h = catalog.halls[i];
                if (h == null || h.bounds == null) continue;
                bool isUpper = h.entry != null && h.entry.y > 6f;
                if (isUpper && upper == null) continue;
                float x0 = h.bounds.min_x, x1 = h.bounds.max_x;
                float z0 = h.bounds.min_z, z1 = h.bounds.max_z;
                float w = x1 - x0, d = z1 - z0;
                float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
                float localFloor = isUpper ? upper.floor_y : floorY;
                float localRoofY = isUpper ? localFloor + upper.wall_height : roofY;
                float barY = isUpper ? localFloor + 4.9f : floorY + height + 0.78f;
                float barLen = Mathf.Max(3.2f, d - (isUpper ? 13.0f : 12.0f));
                float[] offsets = w >= 13f ? new float[] { -3.0f, 3.0f } : new float[] { -2.5f, 2.5f };
                for (int k = 0; k < offsets.Length; k++)
                {
                    ExhibitStyle.CreatePlate(rt, "PendantLight_" + h.id + "_" + k, 0.12f, 0.045f, barLen, stripMat)
                        .position = new Vector3(cx + offsets[k], barY, cz);
                    lightStripCount++;
                    float rodH = Mathf.Max(0.5f, localRoofY - 0.6f - barY);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        AddWallBox(rt, "PendantRod_" + h.id + "_" + k + (s < 0 ? "A" : "B"),
                            new Vector3(cx + offsets[k], barY + rodH * 0.5f, cz + s * (barLen * 0.5f - 0.35f)),
                            new Vector3(0.024f, rodH, 0.024f), beamMat, false);
                    }
                }
                float inset = 0.62f;
                float bx0 = x0 + inset, bx1 = x1 - inset, bz0 = z0 + inset, bz1 = z1 - inset;
                float inlayY = localFloor + 0.012f;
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
        // 共享廊道吊挂灯带（三段横向）
        for (int i = 0; i < 3; i++)
        {
            float px = minX + spanX * (0.2f + 0.3f * i);
            float barZ = (corridor.min_z + corridor.max_z) * 0.5f;
            float barY = floorY + height + 0.78f;
            ExhibitStyle.CreatePlate(rt, "CorridorLight_" + i, 10f, 0.045f, 0.12f, stripMat)
                .position = new Vector3(px, barY, barZ);
            lightStripCount++;
        }

        // 7) 二层圆明园兽首厅：独立地面/墙体/屋顶，西侧留门洞正对二层连廊
        int upperWalls = 0, upperLights = 0;
        if (upper != null)
        {
            HallDto upperHall = FindHall(catalog, upper.hall_id);
            if (upperHall != null && upperHall.bounds != null)
            {
                float f2 = upper.floor_y;
                float h2 = Mathf.Max(4.0f, upper.wall_height);
                float roofY2 = f2 + h2;
                float ux0 = upper.min_x, ux1 = upper.max_x, uz0 = upper.min_z, uz1 = upper.max_z;
                float uw = ux1 - ux0, ud = uz1 - uz0;
                float ucx = (ux0 + ux1) * 0.5f, ucz = (uz0 + uz1) * 0.5f;
                float pH2 = Mathf.Clamp(upper.portal_height, 2.4f, h2 - 0.5f);
                Material upperFloorMat = GetOrCreateMat("M_HallPartition_UpperFloor", new Color(0.22f, 0.18f, 0.15f, 1f), 0.10f, 0f);
                Material upperGroutMat = GetOrCreateMat("M_HallPartition_UpperGrout", new Color(0.10f, 0.085f, 0.07f, 1f), 0.06f, 0f);
                // 地面覆层（不保留碰撞，沿用原二层楼板碰撞）
                AddWallBox(rt, "UpperFloor_" + upper.hall_id, new Vector3(ucx, f2 - 0.03f, ucz),
                    new Vector3(uw, 0.06f, ud), upperFloorMat, false);
                // 仿一层石材地砖的分缝线（极薄无碰撞，避免二层地面成为一整块素色平板）
                int upperGrout = 0;
                for (float gx = ux0 + 2.4f; gx < ux1 - 1.0f; gx += 2.4f)
                {
                    AddWallBox(rt, "UpperFloorGrout_X_" + upperGrout, new Vector3(gx, f2 + 0.004f, ucz),
                        new Vector3(0.022f, 0.004f, ud - 0.2f), upperGroutMat, false);
                    upperGrout++;
                }
                for (float gz = uz0 + 2.4f; gz < uz1 - 1.0f; gz += 2.4f)
                {
                    AddWallBox(rt, "UpperFloorGrout_Z_" + upperGrout, new Vector3(ucx, f2 + 0.004f, gz),
                        new Vector3(uw - 0.2f, 0.004f, 0.022f), upperGroutMat, false);
                    upperGrout++;
                }
                // 东西南北墙
                AddWallBox(rt, "UpperWall_East", new Vector3(ux1, f2 + h2 * 0.5f, ucz),
                    new Vector3(thickness, h2, ud), wallMat, true);
                AddWallBox(rt, "UpperWall_North", new Vector3(ucx, f2 + h2 * 0.5f, uz1),
                    new Vector3(uw, h2, thickness), wallMat, true);
                AddWallBox(rt, "UpperWall_South", new Vector3(ucx, f2 + h2 * 0.5f, uz0),
                    new Vector3(uw, h2, thickness), wallMat, true);
                wallCount += 3;
                var upperPortal = new PortalOpening
                {
                    centerX = upper.portal_z,
                    width = upper.portal_width,
                    hall = upperHall,
                    north = false,
                    title = upperHall.name + " · 二层入口",
                    note = "从一层中轴大厅沿楼梯上二层 · 西侧连廊进入"
                };
                BuildWallAlongZ(rt, "UpperWall_West", ux0, uz0, uz1, upperPortal, f2, h2, thickness, pH2,
                    wallMat, frameMat, woodMat, signBackMat, ref wallCount, ref portalCount, ref textCount);
                // 踢脚 / 主题色腰带
                Material uAccent = AccentMat(upperHall);
                AddWallBox(rt, "UpperSkirt_E", new Vector3(ux1 - thickness * 0.5f - 0.03f, f2 + 0.16f, ucz),
                    new Vector3(thickness + 0.06f, 0.32f, ud - 0.1f), woodMat, false);
                AddWallBox(rt, "UpperSkirt_W", new Vector3(ux0 + thickness * 0.5f + 0.03f, f2 + 0.16f, ucz),
                    new Vector3(thickness + 0.06f, 0.32f, ud - 0.1f), woodMat, false);
                AddWallBox(rt, "UpperBand_E", new Vector3(ux1 - thickness * 0.5f - 0.012f, f2 + 1.12f, ucz),
                    new Vector3(0.018f, 0.12f, ud - 0.3f), uAccent, false);
                AddWallBox(rt, "UpperBand_N", new Vector3(ucx, f2 + 1.12f, uz1 - thickness * 0.5f - 0.012f),
                    new Vector3(uw - 0.3f, 0.12f, 0.018f), uAccent, false);
                AddWallBox(rt, "UpperBand_S", new Vector3(ucx, f2 + 1.12f, uz0 + thickness * 0.5f + 0.012f),
                    new Vector3(uw - 0.3f, 0.12f, 0.018f), uAccent, false);
                // 屋顶 + 梁架 + 天光条
                AddWallBox(rt, "UpperSkyRoof", new Vector3(ucx, roofY2 + 0.10f, ucz),
                    new Vector3(uw + 0.5f, 0.20f, ud + 0.5f), ceilingMat, false);
                for (float bz = uz0 + 3.0f; bz <= uz1 - 2.0f; bz += 5.0f)
                {
                    AddWallBox(rt, "UpperBeam_Cross_" + beamCount, new Vector3(ucx, roofY2 - 0.38f, bz),
                        new Vector3(uw - 0.3f, 0.26f, 0.22f), beamMat, false);
                    beamCount++;
                }
                for (int i = 0; i < 3; i++)
                {
                    float px = ucx + (i - 1) * 3.4f;
                    ExhibitStyle.CreatePlate(rt, "UpperSkyStrip_" + i, 0.20f, 0.035f, Mathf.Max(6f, ud - 6f), skyGlowMat)
                        .position = new Vector3(px, roofY2 - 0.10f, ucz);
                    skyStripCount++;
                }
                // 两列吊灯
                for (int k = 0; k < 2; k++)
                {
                    float lx = ucx + (k == 0 ? -2.8f : 2.8f);
                    float barY = f2 + 4.95f;
                    float barLen = ud - 14f;
                    ExhibitStyle.CreatePlate(rt, "UpperPendant_" + k, 0.12f, 0.045f, barLen, stripMat)
                        .position = new Vector3(lx, barY, ucz);
                    upperLights++;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float rodH = Mathf.Max(0.4f, roofY2 - 0.3f - barY);
                        AddWallBox(rt, "UpperPendantRod_" + k + (s < 0 ? "A" : "B"),
                            new Vector3(lx, barY + rodH * 0.5f, ucz + s * (barLen * 0.5f - 0.4f)),
                            new Vector3(0.024f, rodH, 0.024f), beamMat, false);
                    }
                }
                // 东西墙高窗光带（冷色天光 + 窗框竖梃，避免读成米色空白贴片）
                for (float pz = uz0 + 6f; pz <= uz1 - 5f; pz += 8f)
                {
                    float winY = f2 + 4.7f;
                    float eastX = ux1 - thickness * 0.5f - 0.03f;
                    float westX = ux0 + thickness * 0.5f + 0.03f;
                    AddWallBox(rt, "UpperClerestory_E_" + clerestoryCount, new Vector3(eastX, winY, pz),
                        new Vector3(0.05f, 1.35f, 4.6f), upperGlassMat, false);
                    AddWallBox(rt, "UpperClerestory_W_" + clerestoryCount, new Vector3(westX, winY, pz),
                        new Vector3(0.05f, 1.35f, 4.6f), upperGlassMat, false);
                    for (int ws = 0; ws < 2; ws++)
                    {
                        string tag = ws == 0 ? "E" : "W";
                        float fx = ws == 0 ? eastX - 0.045f : westX + 0.045f;
                        for (int hb = 0; hb < 2; hb++)
                        {
                            AddWallBox(rt, "UpperClerFrame_H_" + clerestoryCount + tag + "_" + hb,
                                new Vector3(fx, winY + (hb == 0 ? -0.70f : 0.70f), pz),
                                new Vector3(0.04f, 0.07f, 4.72f), beamMat, false);
                        }
                        // 中横挺：把纯平蓝色大窗分成上下两排，弱化“蓝块贴片”观感
                        AddWallBox(rt, "UpperClerFrame_H_" + clerestoryCount + tag + "_M",
                            new Vector3(fx, winY, pz), new Vector3(0.04f, 0.055f, 4.72f), beamMat, false);
                        for (int mi = -1; mi <= 1; mi++)
                        {
                            AddWallBox(rt, "UpperClerFrame_V_" + clerestoryCount + tag + "_" + (mi + 1),
                                new Vector3(fx, winY, pz + mi * 1.15f), new Vector3(0.04f, 1.42f, 0.07f), beamMat, false);
                        }
                    }
                    clerestoryCount += 2;
                }
                // 西侧入口正对的东墙端景：主题牌 + 主题色饰条，避免从门洞进厅第一眼是一整面空白砖墙
                float focalX = ux1 - thickness * 0.5f - 0.045f;
                GameObject entryFocal = new GameObject("UpperEntryFocal");
                entryFocal.transform.SetParent(rt, false);
                entryFocal.transform.position = new Vector3(focalX, f2 + 2.45f, upper.portal_z);
                entryFocal.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                Transform eft = entryFocal.transform;
                ExhibitStyle.CreatePlate(eft, "Backdrop", 5.6f, 1.75f, 0.06f, signBackMat);
                ExhibitStyle.CreatePlate(eft, "TrimTop", 5.6f, 0.05f, 0.025f, uAccent).localPosition = new Vector3(0f, 0.85f, -0.045f);
                ExhibitStyle.CreatePlate(eft, "TrimBottom", 5.6f, 0.05f, 0.025f, uAccent).localPosition = new Vector3(0f, -0.85f, -0.045f);
                ExhibitStyle.CreatePlate(eft, "TrimL", 0.06f, 1.75f, 0.025f, uAccent).localPosition = new Vector3(-2.8f, 0f, -0.045f);
                ExhibitStyle.CreatePlate(eft, "TrimR", 0.06f, 1.75f, 0.025f, uAccent).localPosition = new Vector3(2.8f, 0f, -0.045f);
                Color focalAccent = HallCatalog.ParseHex(upperHall.color, ExhibitStyle.TextAmberColor);
                TextMesh focalTitle = ExhibitStyle.CreateText("Title", upperHall.name, ExhibitStyle.TextMainColor, TextAnchor.MiddleCenter, TextAlignment.Center);
                ExhibitStyle.Fit(focalTitle, 4.6f, 0.40f);
                ExhibitStyle.Attach(focalTitle, eft, new Vector3(0f, 0.24f, -0.052f));
                string focalSub = string.IsNullOrEmpty(upperHall.theme) ? "十二生肖 · 流失与回归" : upperHall.theme;
                TextMesh focalNote = ExhibitStyle.CreateText("Theme", focalSub, focalAccent, TextAnchor.MiddleCenter, TextAlignment.Center);
                ExhibitStyle.Fit(focalNote, 4.7f, 0.16f);
                ExhibitStyle.Attach(focalNote, eft, new Vector3(0f, -0.34f, -0.052f));
                textCount += 2;
                // 二层连接桥：把西侧既有大楼梯顶部平台（x=-30..-26,z=-8）接到既有二层中廊（x≈-4..10），
                // 解决原二层结构大片中庭空洞导致「下楼梯容易、上二层绕全馆一圈」的问题。
                float bridgeZ = -9.0f;
                float bx0 = -26.2f, bx1 = -4.0f, bw = 2.8f;
                float bcx = (bx0 + bx1) * 0.5f, blen = bx1 - bx0;
                AddWallBox(rt, "UpperAccessBridge_Floor", new Vector3(bcx, f2 - 0.11f, bridgeZ),
                    new Vector3(blen, 0.22f, bw), upperFloorMat, true);
                AddWallBox(rt, "UpperAccessBridge_UnderBeam", new Vector3(bcx, f2 - 0.34f, bridgeZ),
                    new Vector3(blen - 0.3f, 0.24f, bw - 0.4f), beamMat, false);
                // 通透木栏杆：扶手 + 中横杆 + 踢脚板（保留碰撞防跌落）+ 立柱/细竖杆（纯视觉），替换原先的整块方盒挡板
                for (int side = -1; side <= 1; side += 2)
                {
                    string tag = side > 0 ? "N" : "S";
                    float zr = bridgeZ + side * (bw * 0.5f - 0.05f);
                    AddWallBox(rt, "UpperAccessBridge_Handrail" + tag, new Vector3(bcx, f2 + 1.04f, zr),
                        new Vector3(blen, 0.09f, 0.10f), woodMat, true);
                    AddWallBox(rt, "UpperAccessBridge_MidRail" + tag, new Vector3(bcx, f2 + 0.58f, zr),
                        new Vector3(blen, 0.05f, 0.05f), uAccent, false);
                    AddWallBox(rt, "UpperAccessBridge_Kick" + tag, new Vector3(bcx, f2 + 0.07f, zr),
                        new Vector3(blen, 0.14f, 0.06f), woodMat, true);
                    for (float px = bx0 + 0.4f; px <= bx1 - 0.35f; px += 2.2f)
                    {
                        AddWallBox(rt, "UpperAccessBridge_Post" + tag + "_" + Mathf.RoundToInt((px - bx0) * 10f),
                            new Vector3(px, f2 + 0.54f, zr), new Vector3(0.09f, 0.98f, 0.09f), woodMat, false);
                    }
                    for (float px = bx0 + 0.95f; px <= bx1 - 0.9f; px += 1.1f)
                    {
                        if (Mathf.Abs(Mathf.Repeat(px - bx0 - 0.4f, 2.2f)) < 0.25f) continue;
                        AddWallBox(rt, "UpperAccessBridge_Baluster" + tag + "_" + Mathf.RoundToInt((px - bx0) * 10f),
                            new Vector3(px, f2 + 0.54f, zr), new Vector3(0.028f, 0.86f, 0.028f), woodMat, false);
                    }
                }
                // 既有楼梯平台东沿有一整段 LandingParapet 栏杆挡路：隐藏原件，仅补回桥口北侧的短栏杆
                GameObject stairRoot = GameObject.Find("GrandStair");
                if (stairRoot != null)
                {
                    foreach (Transform st in stairRoot.GetComponentsInChildren<Transform>(true))
                    {
                        if (st != null && st.name == "LandingParapet" && st.position.x > -28f && st.gameObject.activeSelf)
                            st.gameObject.SetActive(false); // 只隐藏东沿（x=-25）栏杆，保留西沿（x=-31）
                    }
                }
                AddWallBox(rt, "UpperAccessBridge_LandingParapetN", new Vector3(-25.0f, f2 + 0.55f, -6.7f),
                    new Vector3(0.12f, 1.10f, 1.8f), woodMat, true);
                upperWalls = 5; // 四墙 + 连接桥
            }
        }

        // 7b) 视觉收口：大楼梯扶手/导向灯/导视牌、既有清水柱包柱、四纵厅北半段墙边长椅+叙事牌
        HallDto zodiacHall = FindHall(catalog, "hall_zodiac");
        Material stairAccent = zodiacHall != null ? AccentMat(zodiacHall) : woodMat;
        float stairZ0 = -32.05f, stairZ1 = -10.2f;
        float stairY0 = floorY, stairY1 = floorY + 13.91f;
        float stairRun = stairZ1 - stairZ0;
        float stairRise = stairY1 - stairY0;
        float stairLen = Mathf.Sqrt(stairRun * stairRun + stairRise * stairRise);
        int stepGlowCount = 0, cladColumnCount = 0, benchCount = 0, narrativeCount = 0;
        for (int side = 0; side < 2; side++)
        {
            bool westSide = side == 0;
            float wallInner = westSide ? -30.78f : -25.22f;
            float railX = westSide ? wallInner + 0.16f : wallInner - 0.16f;
            Vector3 p0 = new Vector3(railX, stairY0 + 0.95f, stairZ0);
            Vector3 p1 = new Vector3(railX, stairY1 + 0.95f, stairZ1);
            string tag = westSide ? "W" : "E";
            GameObject hr = AddWallBox(rt, "GrandStair_Handrail_" + tag, (p0 + p1) * 0.5f,
                new Vector3(0.085f, 0.095f, stairLen + 0.35f), woodMat, false);
            hr.transform.rotation = Quaternion.LookRotation((p1 - p0).normalized, Vector3.up);
            Vector3 pr0 = p0 + Vector3.up * 0.055f;
            Vector3 pr1 = p1 + Vector3.up * 0.055f;
            GameObject hi = AddWallBox(rt, "GrandStair_HandrailInlay_" + tag, (pr0 + pr1) * 0.5f,
                new Vector3(0.035f, 0.018f, stairLen + 0.10f), stairAccent, false);
            hi.transform.rotation = Quaternion.LookRotation((p1 - p0).normalized, Vector3.up);
            int bracketCount = Mathf.Max(4, Mathf.RoundToInt(stairLen / 2.6f));
            for (int bi = 0; bi <= bracketCount; bi++)
            {
                float t = bi / (float)bracketCount;
                float z = Mathf.Lerp(stairZ0, stairZ1, t);
                float y = Mathf.Lerp(stairY0, stairY1, t);
                float bx = westSide ? wallInner + 0.08f : wallInner - 0.08f;
                AddWallBox(rt, "GrandStair_Bracket_" + tag + "_" + bi, new Vector3(bx, y + 0.95f, z),
                    new Vector3(0.16f, 0.045f, 0.045f), beamMat, false);
                if (bi > 0 && bi < bracketCount)
                {
                    float lx = westSide ? wallInner + 0.025f : wallInner - 0.025f;
                    AddWallBox(rt, "GrandStair_StepGlow_" + tag + "_" + bi, new Vector3(lx, y + 0.42f, z),
                        new Vector3(0.035f, 0.055f, 0.52f), stripMat, false);
                    stepGlowCount++;
                }
            }
        }
        // 楼梯口落地导视牌：面向由共享廊道走来的参观者，避免固定在斜墙上被扶手遮挡
        {
            GameObject sn = new GameObject("GrandStair_Sign_Totem");
            sn.transform.SetParent(rt, false);
            sn.transform.position = new Vector3(-30.15f, floorY, -33.4f);
            sn.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            Transform st = sn.transform;
            AddWallBox(rt, "GrandStair_SignPost", new Vector3(-30.15f, floorY + 0.70f, -33.4f), new Vector3(0.10f, 1.40f, 0.10f), beamMat, true);
            AddWallBox(rt, "GrandStair_SignFoot", new Vector3(-30.15f, floorY + 0.05f, -33.4f), new Vector3(0.55f, 0.10f, 0.32f), signBackMat, false);
            ExhibitStyle.CreatePlate(st, "Back", 1.95f, 0.82f, 0.06f, signBackMat).localPosition = new Vector3(0f, 1.45f, 0f);
            ExhibitStyle.CreatePlate(st, "Trim", 0.055f, 0.82f, 0.02f, stairAccent).localPosition = new Vector3(-0.92f, 1.45f, -0.04f);
            TextMesh stTitle = ExhibitStyle.CreateText("Title", "二层 · 圆明园兽首厅", ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(stTitle, 1.62f, 0.23f);
            ExhibitStyle.Attach(stTitle, st, new Vector3(-0.80f, 1.57f, -0.045f));
            TextMesh stNote = ExhibitStyle.CreateText("Note", "沿大楼梯上行 → 连接桥 → 二层中廊", ExhibitStyle.TextDimColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(stNote, 1.64f, 0.095f);
            ExhibitStyle.Attach(stNote, st, new Vector3(-0.80f, 1.27f, -0.045f));
            textCount += 2;
        }
        // 既有清水混凝土柱包柱：四纵厅内的 3 根既有柱（河姆渡 1、青铜 2）用暖木+主题色环包覆
        Material colSleeveMat = GetOrCreateMat("M_HallPartition_ColumnSleeve", new Color(0.27f, 0.18f, 0.11f, 1f), 0.18f, 0.05f);
        var cladColumns = new List<Vector3>();
        foreach (Renderer cr in Resources.FindObjectsOfTypeAll<Renderer>())
        {
            if (cr == null || cr.name != "Shaft" || cr.transform.parent == null) continue;
            if (cr.transform.parent.name.IndexOf("column", StringComparison.OrdinalIgnoreCase) < 0) continue;
            Vector3 cp = cr.transform.position;
            for (int hi = 0; hi < southHalls.Count; hi++)
            {
                HallDto h = southHalls[hi];
                if (h == null || h.bounds == null) continue;
                if (cp.x <= h.bounds.min_x || cp.x >= h.bounds.max_x || cp.z <= h.bounds.min_z || cp.z >= h.bounds.max_z || cp.y > 6f) continue;
                bool dup = false;
                for (int k = 0; k < cladColumns.Count; k++) if ((cladColumns[k] - cp).sqrMagnitude < 0.04f) dup = true;
                if (dup) break;
                cladColumns.Add(cp);
                Material hAccent = AccentMat(h);
                ExhibitStyle.CreateCylinder(rt, "ColumnSleeve_" + h.id, 0.31f, 3.15f,
                    new Vector3(cp.x, floorY + 1.575f, cp.z), colSleeveMat);
                ExhibitStyle.CreateCylinder(rt, "ColumnPlinth_" + h.id, 0.38f, 0.30f,
                    new Vector3(cp.x, floorY + 0.15f, cp.z), signBackMat);
                ExhibitStyle.CreateCylinder(rt, "ColumnBandLower_" + h.id, 0.335f, 0.09f,
                    new Vector3(cp.x, floorY + 0.98f, cp.z), hAccent);
                ExhibitStyle.CreateCylinder(rt, "ColumnBandUpper_" + h.id, 0.335f, 0.08f,
                    new Vector3(cp.x, floorY + 2.58f, cp.z), hAccent);
                ExhibitStyle.CreateCylinder(rt, "ColumnCapital_" + h.id, 0.39f, 0.16f,
                    new Vector3(cp.x, floorY + 3.20f, cp.z), signBackMat);
                cladColumnCount++;
                break;
            }
        }
        // 四纵厅北半段（z≈-19.5，展品稀疏区）各补 1 组墙边长椅 + 对侧叙事牌，形成「展品—休憩—阅读」节奏
        for (int hi = 0; hi < southHalls.Count; hi++)
        {
            HallDto h = southHalls[hi];
            if (h == null || h.bounds == null) continue;
            bool benchWest = (hi % 2 == 0);
            float nodeZ = -19.5f;
            float benchWallX = benchWest ? h.bounds.min_x + thickness * 0.5f : h.bounds.max_x - thickness * 0.5f;
            float benchX = benchWest ? benchWallX + 0.36f : benchWallX - 0.36f;
            AddWallBox(rt, "HallBench_" + h.id + "_Base", new Vector3(benchX, floorY + 0.15f, nodeZ),
                new Vector3(0.52f, 0.30f, 2.30f), signBackMat, true);
            AddWallBox(rt, "HallBench_" + h.id + "_Seat", new Vector3(benchX + (benchWest ? 0.05f : -0.05f), floorY + 0.44f, nodeZ),
                new Vector3(0.62f, 0.09f, 2.50f), woodMat, false);
            AddWallBox(rt, "HallBench_" + h.id + "_Back", new Vector3(benchX - (benchWest ? 0.22f : -0.22f), floorY + 0.74f, nodeZ),
                new Vector3(0.07f, 0.54f, 2.50f), woodMat, false);
            AddWallBox(rt, "HallBench_" + h.id + "_Stripe", new Vector3(benchX + (benchWest ? 0.30f : -0.30f), floorY + 0.44f, nodeZ),
                new Vector3(0.025f, 0.035f, 2.50f), AccentMat(h), false);

            bool panelWest = !benchWest;
            float panelWallX = panelWest ? h.bounds.min_x + thickness * 0.5f : h.bounds.max_x - thickness * 0.5f;
            float panelX = panelWest ? panelWallX + 0.045f : panelWallX - 0.045f;
            GameObject pn = new GameObject("HallNarrative_" + h.id);
            pn.transform.SetParent(rt, false);
            pn.transform.position = new Vector3(panelX, floorY + 1.95f, nodeZ - 1.2f);
            pn.transform.rotation = Quaternion.Euler(0f, panelWest ? -90f : 90f, 0f);
            Transform pt = pn.transform;
            ExhibitStyle.CreatePlate(pt, "Back", 2.65f, 1.42f, 0.055f, signBackMat);
            ExhibitStyle.CreatePlate(pt, "Accent", 0.06f, 1.42f, 0.02f, AccentMat(h)).localPosition = new Vector3(-1.26f, 0f, -0.04f);
            TextMesh pnEyebrow = ExhibitStyle.CreateText("Eyebrow", "CHAPTER · " + (string.IsNullOrEmpty(h.era) ? "展厅叙事" : h.era), ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(pnEyebrow, 2.16f, 0.075f);
            ExhibitStyle.Attach(pnEyebrow, pt, new Vector3(-1.12f, 0.48f, -0.042f));
            TextMesh pnTitle = ExhibitStyle.CreateText("Title", h.name, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(pnTitle, 2.16f, 0.20f);
            ExhibitStyle.Attach(pnTitle, pt, new Vector3(-1.12f, 0.22f, -0.042f));
            string pnBodyText = NB9.Exhibits.HallSignage.WrapText(string.IsNullOrEmpty(h.storyline) ? h.theme : h.storyline, 21);
            TextMesh pnBody = ExhibitStyle.CreateText("Body", pnBodyText, ExhibitStyle.TextDimColor, TextAnchor.UpperLeft, TextAlignment.Left);
            pnBody.lineSpacing = 1.22f;
            ExhibitStyle.Fit(pnBody, 2.16f, 0.62f);
            ExhibitStyle.Attach(pnBody, pt, new Vector3(-1.12f, 0.03f, -0.042f));
            textCount += 3;
            benchCount++;
            narrativeCount++;
        }
        // 7c) 西侧特别展区主题立面：沿西侧外缘铺通高深色展墙、木立柱与四块主题导览板，遮住原清水/瓦片外墙白块杂乱观感
        Material specialWallMat = GetOrCreateMat("M_HallPartition_SpecialWall", new Color(0.19f, 0.165f, 0.14f, 1f), 0.15f, 0.22f);
        Material specialAccentMat = GetOrCreateMat("M_HallPartition_SpecialAccent", new Color(0.78f, 0.55f, 0.24f, 1f), 0.35f, 0.40f);
        float facadeX = -39.65f;
        float facadeZMin = -48.0f, facadeZMax = -8.0f;
        float facadeH = 11.0f;
        float facadeCy = floorY + facadeH * 0.5f;
        float facadeMidZ = (facadeZMin + facadeZMax) * 0.5f;
        float facadeLen = facadeZMax - facadeZMin;
        AddWallBox(rt, "Special_Facade_Wall", new Vector3(facadeX, facadeCy, facadeMidZ),
            new Vector3(0.08f, facadeH, facadeLen), specialWallMat, true);
        AddWallBox(rt, "Special_Facade_Cornice", new Vector3(facadeX + 0.055f, floorY + facadeH - 0.06f, facadeMidZ),
            new Vector3(0.05f, 0.12f, facadeLen), beamMat, false);
        AddWallBox(rt, "Special_Facade_Base", new Vector3(facadeX + 0.045f, floorY + 0.12f, facadeMidZ),
            new Vector3(0.06f, 0.24f, facadeLen), signBackMat, false);
        AddWallBox(rt, "Special_Facade_AccentLine", new Vector3(facadeX + 0.05f, floorY + 2.48f, facadeMidZ),
            new Vector3(0.035f, 0.035f, facadeLen - 0.30f), specialAccentMat, false);
        AddWallBox(rt, "Special_Facade_UpperBand", new Vector3(facadeX + 0.05f, floorY + 3.55f, facadeMidZ),
            new Vector3(0.06f, 0.10f, facadeLen - 0.20f), beamMat, false);
        AddWallBox(rt, "Special_Facade_UpperAccent", new Vector3(facadeX + 0.06f, floorY + 3.66f, facadeMidZ),
            new Vector3(0.03f, 0.03f, facadeLen - 0.30f), specialAccentMat, false);
        AddWallBox(rt, "Special_Facade_UpperBand2", new Vector3(facadeX + 0.05f, floorY + 6.30f, facadeMidZ),
            new Vector3(0.06f, 0.10f, facadeLen - 0.20f), beamMat, false);
        AddWallBox(rt, "Special_Facade_UpperAccent2", new Vector3(facadeX + 0.06f, floorY + 6.41f, facadeMidZ),
            new Vector3(0.03f, 0.03f, facadeLen - 0.30f), specialAccentMat, false);
        AddWallBox(rt, "Special_Facade_UpperBand3", new Vector3(facadeX + 0.05f, floorY + 8.95f, facadeMidZ),
            new Vector3(0.06f, 0.10f, facadeLen - 0.20f), beamMat, false);
        AddWallBox(rt, "Special_Facade_UpperAccent3", new Vector3(facadeX + 0.06f, floorY + 9.06f, facadeMidZ),
            new Vector3(0.03f, 0.03f, facadeLen - 0.30f), specialAccentMat, false);
        float[] specialPostZ = { -46.5f, -42.8f, -35.9f, -27.9f, -20.0f, -11.8f };
        for (int pi = 0; pi < specialPostZ.Length; pi++)
        {
            AddWallBox(rt, "Special_Facade_Post_" + pi, new Vector3(facadeX + 0.065f, facadeCy, specialPostZ[pi]),
                new Vector3(0.10f, facadeH, 0.12f), beamMat, false);
        }
        float[] specialBoardZ = { -40f, -32f, -24f, -16f };
        string[] specialEyebrow = { "SPECIAL EXHIBITION · A", "SPECIAL EXHIBITION · B", "SPECIAL EXHIBITION · C", "SPECIAL EXHIBITION · D" };
        string[] specialTitle = { "早期机械与课程器物", "开放许可 · 原馆藏", "阶段 G 新增开放许可", "教学示意候选" };
        string[] specialBody =
        {
            "咖啡机、摆钟等课程早期机械与器物，观察工业设计与日常器用的演变。",
            "CC0 / CC BY-NC-ND 等开放许可模型，按许可原样展示并保留署名。",
            "北段展区新增开放许可模型，拓展馆藏类型与地域跨度。",
            "同类器物与推测复原，仅作课程教学示意，非馆藏真品。"
        };
        string[] specialFoot = { "A 区 · 西侧入口段", "B 区 · 原馆藏", "C 区 · 北段新入藏", "D 区 · 教学示意" };
        for (int si = 0; si < specialBoardZ.Length; si++)
        {
            GameObject bn = new GameObject("Special_Facade_Board_" + si);
            bn.transform.SetParent(rt, false);
            bn.transform.position = new Vector3(facadeX + 0.125f, floorY + 1.42f, specialBoardZ[si]);
            bn.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            Transform bt = bn.transform;
            ExhibitStyle.CreatePlate(bt, "Back", 3.10f, 1.95f, 0.055f, signBackMat);
            ExhibitStyle.CreatePlate(bt, "TrimTop", 3.10f, 0.045f, 0.02f, specialAccentMat).localPosition = new Vector3(0f, 0.955f, -0.04f);
            ExhibitStyle.CreatePlate(bt, "TrimLeft", 0.045f, 1.95f, 0.02f, specialAccentMat).localPosition = new Vector3(-1.53f, 0f, -0.04f);
            TextMesh ey = ExhibitStyle.CreateText("Eyebrow", specialEyebrow[si], ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(ey, 2.62f, 0.085f);
            ExhibitStyle.Attach(ey, bt, new Vector3(-1.42f, 0.74f, -0.045f));
            TextMesh tt = ExhibitStyle.CreateText("Title", specialTitle[si], ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(tt, 2.58f, 0.26f);
            ExhibitStyle.Attach(tt, bt, new Vector3(-1.42f, 0.40f, -0.045f));
            TextMesh bd = ExhibitStyle.CreateText("Body", NB9.Exhibits.HallSignage.WrapText(specialBody[si], 20),
                ExhibitStyle.TextDimColor, TextAnchor.UpperLeft, TextAlignment.Left);
            bd.lineSpacing = 1.25f;
            ExhibitStyle.Fit(bd, 2.60f, 0.62f);
            ExhibitStyle.Attach(bd, bt, new Vector3(-1.42f, 0.06f, -0.045f));
            TextMesh ft = ExhibitStyle.CreateText("Foot", specialFoot[si], ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(ft, 2.60f, 0.07f);
            ExhibitStyle.Attach(ft, bt, new Vector3(-1.42f, -0.74f, -0.045f));
            textCount += 4;
        }

        // 7d) 四厅内部叙事空间原型 + 共享廊道厅际衔接牌（曲巷 / 龙窑拱门 / 礼制门阙方亭 / 月洞门竹影屏 / 十二时辰盘）
        string narrativeSummary = BuildInteriorNarrativeLayout(rt, catalog, southHalls, upper, floorY, height, thickness,
            minX, maxX, minZ, maxZ, northZ, corridor, wallMat, frameMat, woodMat, signBackMat, beamMat, ref textCount);

        // 8) 天穹巨舟：抬高于四厅屋脊之上并收窄船身，避免入口仰视呈现巨大扁平米色吊顶板
        Material boatHullMat = GetOrCreateMat("M_HallPartition_SkyBoatHull", new Color(0.24f, 0.14f, 0.075f, 1f), 0.26f, 0.03f);
        Material boatRibMat = GetOrCreateMat("M_HallPartition_SkyBoatRib", new Color(0.52f, 0.36f, 0.18f, 1f), 0.32f, 0.20f);
        Material boatTrimMat = GetOrCreateMat("M_HallPartition_SkyBoatTrim", new Color(0.76f, 0.54f, 0.23f, 1f), 0.42f, 0.42f);
        BuildSkyBoat(rt, new Vector3(0f, floorY + 6.55f, -38f), 28f, 2.6f, 1.15f, roofY - 0.55f,
            boatHullMat, boatRibMat, boatTrimMat, skyGlowMat, beamMat);

        bool hidLegacyLandmark = false;
        GameObject legacyLandmark = GameObject.Find("V3_HallLandmark");
        if (legacyLandmark != null && legacyLandmark.activeSelf)
        {
            legacyLandmark.SetActive(false);
            hidLegacyLandmark = true;
        }
        int hidLegacyPropGroups = SuppressLegacyInteriorProps();
        // 特别展区西侧主题立面取代旧西侧蓝门/露台入口：隐藏旧构件，避免坡道与门框穿过新展墙
        int hidLegacyWestPortal = 0;
        string[] legacyWestPortalNames =
        {
            "Frame_Blue_WestSouth", "Door_Blue_WestSouth", "Ramp_DoorBlue_WestSouth_Inside",
            "Platform_DoorBlue_WestSouth_Inside", "Threshold_DoorBlue_WestSouth",
            "Terrace_WestSouth", "Terrace_WestSouth_RailN", "Terrace_WestSouth_RailS", "Terrace_WestSouth_RailW"
        };
        for (int li = 0; li < legacyWestPortalNames.Length; li++)
        {
            GameObject legacy = GameObject.Find(legacyWestPortalNames[li]);
            if (legacy != null && legacy.activeSelf)
            {
                legacy.SetActive(false);
                hidLegacyWestPortal++;
            }
        }
        // 旧中庭白色壳体/旧建筑外壳（4 个 3d66 节点）斜穿二层连接桥与中廊西侧，仅隐藏这些组，不改其它旧建筑网格
        int hidLegacyGhostShell = 0;
        string[] legacyGhostShellNames =
        {
            "3d66-PolyMeshObject-23572205-017", "3d66-Editable_Poly-23572205-006",
            "3d66-Editable_Poly-23572205-024", "3d66-PolyMeshObject-23572205-016",
            "3d66-Editable_Poly-23572205-011"
        };
        GameObject[] ghostAll = Resources.FindObjectsOfTypeAll<GameObject>();
        for (int li = 0; li < legacyGhostShellNames.Length; li++)
        {
            string gn = legacyGhostShellNames[li];
            for (int gi = 0; gi < ghostAll.Length; gi++)
            {
                GameObject g = ghostAll[gi];
                if (g == null || !g.scene.IsValid() || g.name != gn) continue;
                if (g.activeSelf) g.SetActive(false);
                hidLegacyGhostShell++;
                break;
            }
        }

        // 7e) 第28轮：周边过渡空间室内化（北侧大厅 / 廊道端景 / 特别展北端 / 二层平台·桥·中廊）
        string surroundSummary = BuildSurroundingPolish(rt, catalog, floorY, upper != null ? upper.floor_y : 0f,
            wallMat, woodMat, signBackMat, beamMat, stripMat, specialWallMat, specialAccentMat, ref textCount);

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var report = new StringBuilder();
        report.Append("已固化扩展展厅隔断到场景「").Append(scene.name).Append("」：");
        report.Append("\n  · 根节点 ").Append(RootName).Append("（常驻静态）");
        report.Append("\n  · 一层四厅 x[").Append(minX.ToString("F1")).Append(",").Append(maxX.ToString("F1")).Append("] z[")
              .Append(minZ.ToString("F1")).Append(",").Append(northZ.ToString("F1")).Append("] 共享廊道 z[")
              .Append(corridor.min_z.ToString("F1")).Append(",").Append(corridor.max_z.ToString("F1")).Append("] 中轴出口 x=")
              .Append(corridor.exit_x.ToString("F1"));
        report.Append("\n  · 墙体 ").Append(wallCount).Append(" 段，门洞 ").Append(portalCount).Append(" 个（含中轴出口），文字 ").Append(textCount).Append(" 处");
        report.Append("\n  · 共享挑高屋顶 ").Append(roofH.ToString("F1")).Append("m（内墙 ").Append(height.ToString("F1")).Append("m 分厅），木梁 ")
              .Append(beamCount).Append(" 道，高窗 ").Append(clerestoryCount).Append(" 片，壁柱 ").Append(pilasterCount)
              .Append(" 根，天光条 ").Append(skyStripCount).Append(" 条，吊挂灯带 ").Append(lightStripCount + upperLights).Append(" 条");
        report.Append("\n  · 厅内叙事空间（第27轮）：").Append(narrativeSummary);
        report.Append("\n  · 周边过渡空间室内化（第28轮）：").Append(surroundSummary);
        report.Append("\n  · 上方天穹巨舟 1 座（长 28m，抬高收窄横跨四厅上方 z=-38）");
        report.Append("\n  · 大楼梯两侧扶手+步灯 ").Append(stepGlowCount).Append(" 处，楼梯口落向导视 1 座；既有柱包柱 ")
              .Append(cladColumnCount).Append(" 根；四纵厅北段墙边长椅 ").Append(benchCount).Append(" 组、叙事牌 ").Append(narrativeCount).Append(" 块；西侧特别展区主题立面 40m×11m（导览板 4 块，隐藏旧西侧蓝门构件 ").Append(hidLegacyWestPortal).Append(" 个）");
        if (upper != null)
        {
            report.Append("\n  · 二层兽首厅 x[").Append(upper.min_x.ToString("F1")).Append(",").Append(upper.max_x.ToString("F1")).Append("] z[")
                  .Append(upper.min_z.ToString("F1")).Append(",").Append(upper.max_z.ToString("F1")).Append("] 地面 y=")
                  .Append(upper.floor_y.ToString("F2")).Append("，墙体 ").Append(upperWalls).Append(" 段，西侧门洞 1 个");
        }
        report.Append("\n  · 旧地标 V3_HallLandmark 已隐藏=").Append(hidLegacyLandmark ? "是（可恢复）" : "否/原本已隐藏");
        report.Append("\n  · 旧主题分区/旧二层/开放大厅合并布景已隐藏组数=").Append(hidLegacyPropGroups)
              .Append("；旧中庭白色壳体隐藏=").Append(hidLegacyGhostShell);
        report.Append("\n  · 场景已保存=").Append(saved);
        return report.ToString();
    }

    // 隐藏旧开放大厅/旧主题区/旧二层布景，只 SetActive(false)，不删对象。
    static int SuppressLegacyInteriorProps()
    {
        int count = 0;
        GameObject mood = GameObject.Find("_VR_InteriorMood");
        if (mood != null)
        {
            string[] legacyGroups = { "AtmosphereFill", "V2_CentralAtrium", "V2_SecondFloor" };
            for (int i = 0; i < legacyGroups.Length; i++)
            {
                Transform g = mood.transform.Find(legacyGroups[i]);
                if (g != null && g.gameObject.activeSelf) { g.gameObject.SetActive(false); count++; }
            }
            for (int i = 0; i < mood.transform.childCount; i++)
            {
                Transform z = mood.transform.GetChild(i);
                if (z != null && z.name.StartsWith("Zone_zone_") && z.gameObject.activeSelf)
                {
                    z.gameObject.SetActive(false);
                    count++;
                }
            }
        }
        GameObject v2 = GameObject.Find("V2_SecondFloor");
        if (v2 != null && v2.activeSelf) { v2.SetActive(false); count++; }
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
            Color accent = op.hall != null ? HallCatalog.ParseHex(op.hall.color, ExhibitStyle.TextAmberColor) : ExhibitStyle.TextAmberColor;
            Material accentMat = AccentMat(op.hall);
            ExhibitStyle.CreatePlate(nt, "TrimTop", signW, 0.035f, 0.02f, accentMat).localPosition = new Vector3(0f, signH * 0.5f - 0.0175f, -0.033f);
            ExhibitStyle.CreatePlate(nt, "TrimBottom", signW, 0.035f, 0.02f, accentMat).localPosition = new Vector3(0f, -signH * 0.5f + 0.0175f, -0.033f);

            string title = op.hall == null
                ? (string.IsNullOrEmpty(op.title) ? "出口" : op.title)
                : (op.north ? (op.hall.name + " · 北门") : (op.hall.name + " · 南门"));
            TextMesh tmTitle = ExhibitStyle.CreateText("Title", title, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Fit(tmTitle, signW - 0.30f, 0.13f);
            ExhibitStyle.Attach(tmTitle, nt, new Vector3(-signW * 0.5f + 0.15f, 0.085f, -0.034f));
            textCount++;

            string line;
            if (op.hall == null)
            {
                line = string.IsNullOrEmpty(op.note) ? "沿主轴前往馆内" : op.note;
            }
            else
            {
                line = op.north
                    ? (string.IsNullOrEmpty(op.hall.next_hint) ? "下一章 · 圆明园兽首厅" : op.hall.next_hint)
                    : (string.IsNullOrEmpty(op.hall.question) ? op.hall.theme : "本章问题：" + op.hall.question);
            }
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

    static void BuildWallAlongZ(Transform parent, string prefix, float x, float zMin, float zMax,
        PortalOpening op, float floorY, float height, float thickness, float portalH,
        Material wallMat, Material frameMat, Material woodMat, Material signBackMat,
        ref int wallCount, ref int portalCount, ref int textCount)
    {
        float left = op.centerX - op.width * 0.5f;
        float right = op.centerX + op.width * 0.5f;
        if (left - zMin > 0.04f)
        {
            AddWallBox(parent, prefix + "_SegS", new Vector3(x, floorY + height * 0.5f, (zMin + left) * 0.5f),
                new Vector3(thickness, height, left - zMin), wallMat, true);
            wallCount++;
        }
        float wallTop = floorY + height;
        float openingTop = floorY + portalH;
        if (wallTop - openingTop > 0.04f)
        {
            AddWallBox(parent, prefix + "_Lintel", new Vector3(x, (openingTop + wallTop) * 0.5f, op.centerX),
                new Vector3(thickness, wallTop - openingTop, op.width), wallMat, true);
            wallCount++;
        }
        if (zMax - right > 0.04f)
        {
            AddWallBox(parent, prefix + "_SegN", new Vector3(x, floorY + height * 0.5f, (right + zMax) * 0.5f),
                new Vector3(thickness, height, zMax - right), wallMat, true);
            wallCount++;
        }
        float jambW = 0.18f * (thickness / 0.22f);
        float jambD = thickness + 0.10f;
        Material accentMat = AccentMat(op.hall);
        AddWallBox(parent, prefix + "_JambL", new Vector3(x, floorY + portalH * 0.5f, left - jambW * 0.5f),
            new Vector3(jambD, portalH, jambW), accentMat, true);
        AddWallBox(parent, prefix + "_JambR", new Vector3(x, floorY + portalH * 0.5f, right + jambW * 0.5f),
            new Vector3(jambD, portalH, jambW), accentMat, true);
        AddWallBox(parent, prefix + "_Beam", new Vector3(x, openingTop + 0.09f, op.centerX),
            new Vector3(jambD + 0.04f, 0.18f, op.width + jambW * 2f + 0.30f), frameMat, false);
        Transform threshold = ExhibitStyle.CreatePlate(parent, prefix + "_Threshold", op.width - 0.28f, 0.016f, 0.42f, accentMat);
        threshold.rotation = Quaternion.Euler(0f, 90f, 0f);
        threshold.position = new Vector3(x, floorY + 0.014f, op.centerX);

        string signPrefix = prefix + "_Sign";
        float signW = Mathf.Min(Mathf.Max(op.width, 2.35f) + 0.42f, 3.4f);
        float signH = 0.46f;
        float signY = floorY + portalH + 0.40f;
        float signX = x - thickness * 0.5f - 0.045f;
        GameObject node = new GameObject(signPrefix);
        node.transform.SetParent(parent, false);
        node.transform.position = new Vector3(signX, signY, op.centerX);
        node.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        Transform nt = node.transform;
        ExhibitStyle.CreatePlate(nt, "Plate", signW, signH, 0.05f, signBackMat);
        Color accent = op.hall != null ? HallCatalog.ParseHex(op.hall.color, ExhibitStyle.TextAmberColor) : ExhibitStyle.TextAmberColor;
        ExhibitStyle.CreatePlate(nt, "TrimTop", signW, 0.035f, 0.02f, accentMat).localPosition = new Vector3(0f, signH * 0.5f - 0.0175f, -0.033f);
        ExhibitStyle.CreatePlate(nt, "TrimBottom", signW, 0.035f, 0.02f, accentMat).localPosition = new Vector3(0f, -signH * 0.5f + 0.0175f, -0.033f);
        string title = string.IsNullOrEmpty(op.title) ? ((op.hall != null ? op.hall.name : "") + " · 入口") : op.title;
        TextMesh tmTitle = ExhibitStyle.CreateText("Title", title, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
        ExhibitStyle.Fit(tmTitle, signW - 0.30f, 0.13f);
        ExhibitStyle.Attach(tmTitle, nt, new Vector3(-signW * 0.5f + 0.15f, 0.085f, -0.034f));
        textCount++;
        string line = string.IsNullOrEmpty(op.note) ? "二层专题展厅" : op.note;
        TextMesh tmNote = ExhibitStyle.CreateText("Note", line, accent, TextAnchor.MiddleLeft, TextAlignment.Left);
        ExhibitStyle.Fit(tmNote, signW - 0.30f, 0.085f);
        ExhibitStyle.Attach(tmNote, nt, new Vector3(-signW * 0.5f + 0.15f, -0.115f, -0.034f));
        textCount++;
        portalCount++;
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