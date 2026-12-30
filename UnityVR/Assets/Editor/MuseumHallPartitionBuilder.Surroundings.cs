using System.Collections.Generic;
using System.Text;
using NB9.Exhibits;
using UnityEngine;

/// <summary>
/// 第28轮：周边过渡空间室内化（北侧大厅 / 共享廊道端景 / 特别展北端 / 二层平台·连接桥·中廊）。
/// 只补“常驻静态”的吊顶、梁架、灯带、衬墙、木地板、导览牌与无阴影点光，不改原建筑碰撞与展品；
/// 全部挂在 _HallPartitions 根下（前缀 Surround_），可随 BuildPartitions 重建。
/// </summary>
public static partial class MuseumHallPartitionBuilder
{
    static string BuildSurroundingPolish(Transform rt, HallCatalogResponse catalog, float floorY, float upperFloorY,
        Material wallMat, Material woodMat, Material signBackMat, Material beamMat, Material stripMat,
        Material specialWallMat, Material specialAccentMat, ref int textCount)
    {
        var sb = new StringBuilder();
        int startObjects = rt.childCount;
        int startTexts = textCount;
        int lightCount = 0;
        int wallAdd = 0;

        Material lobbyPanel = GetOrCreateMat("M_HallPartition_LobbyPanel", new Color(0.30f, 0.25f, 0.20f, 1f), 0.12f, 0.03f);
        Material lobbyFloor = GetOrCreateMat("M_HallPartition_LobbyFloor", new Color(0.26f, 0.22f, 0.18f, 1f), 0.10f, 0f);
        Material rampStone = GetOrCreateMat("M_HallPartition_RampStone", new Color(0.42f, 0.38f, 0.32f, 1f), 0.16f, 0f);
        Material goldTrim = GetOrCreateMat("M_HallPartition_LobbyGoldTrim", new Color(0.68f, 0.50f, 0.25f, 1f), 0.38f, 0.50f);
        Material upperFloorMat = GetOrCreateMat("M_HallPartition_UpperFloor", new Color(0.22f, 0.18f, 0.15f, 1f), 0.10f, 0f);
        Material upperPanel = GetOrCreateMat("M_HallPartition_UpperCorridorPanel", new Color(0.32f, 0.27f, 0.21f, 1f), 0.10f, 0.02f);
        Material groutMat = GetOrCreateMat("M_HallPartition_LobbyGrout", new Color(0.13f, 0.11f, 0.09f, 1f), 0.05f, 0f);
        Material softStripMat = GetOrCreateEmissiveMat("M_HallPartition_LobbyStripWarm",
            new Color(0.88f, 0.78f, 0.60f, 1f), new Color(0.20f, 0.14f, 0.075f, 1f), 1.0f);
        Material ceilingMat = LoadMat(HallMatDir + "/M_HallPartition_Ceiling.mat", "M_HallPartition_Ceiling",
            new Color(0.16f, 0.14f, 0.12f, 1f), 0.04f, 0f);

        // ---------- A) 北侧大厅 x[-35,23.7] z[-0.82,23.85] ----------
        const float lobbyX0 = -35.0f, lobbyX1 = 23.7f, lobbyZ0 = -0.82f, lobbyZ1 = 23.85f;
        const float lobbyH = 4.0f;
        float lobbyCx = (lobbyX0 + lobbyX1) * 0.5f;
        float lobbyCz = (lobbyZ0 + lobbyZ1) * 0.5f;
        float lobbyW = lobbyX1 - lobbyX0;
        float lobbyD = lobbyZ1 - lobbyZ0;
        float lobbyWallCy = floorY + lobbyH * 0.5f;

        // 吊顶
        AddWallBox(rt, "Surround_Lobby_Ceiling", new Vector3(-5.5f, 3.42f, 11.6f),
            new Vector3(59.4f, 0.14f, 25.0f), ceilingMat, false);
        // X 向主梁 7 道
        for (int i = 0; i < 7; i++)
        {
            float bz = 0.2f + i * 3.8f;
            AddWallBox(rt, "Surround_Lobby_BeamX_" + i, new Vector3(lobbyCx, 3.23f, bz),
                new Vector3(lobbyW - 0.15f, 0.24f, 0.22f), beamMat, false);
        }
        // Z 向次梁 10 道
        for (int i = 0; i < 10; i++)
        {
            float bx = -34.0f + i * 6.0f;
            AddWallBox(rt, "Surround_Lobby_BeamZ_" + i, new Vector3(bx, 3.25f, lobbyCz),
                new Vector3(0.22f, 0.20f, lobbyD - 0.15f), beamMat, false);
        }
        // 吊挂灯带 5 条纵向 + 西侧走道 1 条横向
        float[] lobbyStripX = { -28f, -14f, 0f, 11f, 19f };
        for (int i = 0; i < lobbyStripX.Length; i++)
        {
            ExhibitStyle.CreatePlate(rt, "Surround_Lobby_Strip_" + i, 0.10f, 0.04f, 18.8f, softStripMat)
                .position = new Vector3(lobbyStripX[i], 3.07f, 11.6f);
        }
        ExhibitStyle.CreatePlate(rt, "Surround_Lobby_Strip_West", 11.2f, 0.04f, 0.09f, softStripMat)
            .position = new Vector3(-29.5f, 3.07f, 3.6f);

        // 三面衬墙（带碰撞，封住原清水/结构边缘）
        AddWallBox(rt, "Surround_Lobby_Wall_East", new Vector3(lobbyX1, lobbyWallCy, lobbyCz),
            new Vector3(0.22f, lobbyH, lobbyD), lobbyPanel, true);
        AddWallBox(rt, "Surround_Lobby_Wall_West", new Vector3(lobbyX0, lobbyWallCy, lobbyCz),
            new Vector3(0.22f, lobbyH, lobbyD), lobbyPanel, true);
        AddWallBox(rt, "Surround_Lobby_Wall_North", new Vector3((lobbyX0 + lobbyX1) * 0.5f, lobbyWallCy, lobbyZ1),
            new Vector3(lobbyW + 0.22f, lobbyH, 0.22f), lobbyPanel, true);
        wallAdd += 3;

        // 踢脚 / 木腰线 / 檐口
        float skirtY = floorY + 0.11f;
        AddWallBox(rt, "Surround_Lobby_Skirt_E", new Vector3(lobbyX1 - 0.14f, skirtY, lobbyCz),
            new Vector3(0.08f, 0.22f, lobbyD - 0.12f), woodMat, false);
        AddWallBox(rt, "Surround_Lobby_Skirt_W", new Vector3(lobbyX0 + 0.14f, skirtY, lobbyCz),
            new Vector3(0.08f, 0.22f, lobbyD - 0.12f), woodMat, false);
        AddWallBox(rt, "Surround_Lobby_Skirt_N", new Vector3(lobbyCx, skirtY, lobbyZ1 - 0.14f),
            new Vector3(lobbyW - 0.12f, 0.22f, 0.08f), woodMat, false);

        AddWallBox(rt, "Surround_Lobby_Waist_E", new Vector3(lobbyX1 - 0.14f, 1.02f, lobbyCz),
            new Vector3(0.05f, 0.09f, lobbyD - 0.25f), woodMat, false);
        AddWallBox(rt, "Surround_Lobby_Waist_W", new Vector3(lobbyX0 + 0.14f, 1.02f, lobbyCz),
            new Vector3(0.05f, 0.09f, lobbyD - 0.25f), woodMat, false);
        AddWallBox(rt, "Surround_Lobby_Waist_N", new Vector3(lobbyCx, 1.02f, lobbyZ1 - 0.14f),
            new Vector3(lobbyW - 0.25f, 0.09f, 0.05f), woodMat, false);

        AddWallBox(rt, "Surround_Lobby_Cornice_E", new Vector3(lobbyX1 - 0.17f, 3.25f, lobbyCz),
            new Vector3(0.12f, 0.12f, lobbyD - 0.08f), beamMat, false);
        AddWallBox(rt, "Surround_Lobby_Cornice_W", new Vector3(lobbyX0 + 0.17f, 3.25f, lobbyCz),
            new Vector3(0.12f, 0.12f, lobbyD - 0.08f), beamMat, false);
        AddWallBox(rt, "Surround_Lobby_Cornice_N", new Vector3(lobbyCx, 3.25f, lobbyZ1 - 0.17f),
            new Vector3(lobbyW - 0.08f, 0.12f, 0.12f), beamMat, false);

        // 壁柱（装饰，无碰撞；避让主要牌面）
        float[] lobbyPilasterX = { -33f, -29f, -25f, -21f, -17f, -13f, 7f, 11f, 15f, 19f, 22.4f };
        for (int i = 0; i < lobbyPilasterX.Length; i++)
        {
            AddWallBox(rt, "Surround_Lobby_Pilaster_N_" + i,
                new Vector3(lobbyPilasterX[i], floorY + lobbyH * 0.5f, lobbyZ1 - 0.15f),
                new Vector3(0.28f, lobbyH, 0.12f), woodMat, false);
        }
        float[] lobbyPilasterZ = { 1.2f, 4.6f, 8.0f, 11.4f, 16.8f, 20.2f, 22.9f };
        for (int i = 0; i < lobbyPilasterZ.Length; i++)
        {
            AddWallBox(rt, "Surround_Lobby_Pilaster_E_" + i,
                new Vector3(lobbyX1 - 0.15f, floorY + lobbyH * 0.5f, lobbyPilasterZ[i]),
                new Vector3(0.12f, lobbyH, 0.28f), woodMat, false);
        }
        float[] lobbyPilasterZw = { 1.2f, 4.6f, 8.0f, 16.2f, 19.6f, 22.6f };
        for (int i = 0; i < lobbyPilasterZw.Length; i++)
        {
            AddWallBox(rt, "Surround_Lobby_Pilaster_W_" + i,
                new Vector3(lobbyX0 + 0.15f, floorY + lobbyH * 0.5f, lobbyPilasterZw[i]),
                new Vector3(0.12f, lobbyH, 0.28f), woodMat, false);
        }

        // 高台面层 + 深色收边 + 坡道材质统一（北大厅高台 y≈0.21，整片铺面）
        float deckX0 = lobbyX0 + 0.16f, deckX1 = lobbyX1 - 0.16f;
        const float deckZ0 = 7.44f, deckZ1 = 17.72f, deckTopY = 0.21f;
        int deckCount = 1;
        AddWallBox(rt, "Surround_Lobby_DeckTop",
            new Vector3((deckX0 + deckX1) * 0.5f, deckTopY + 0.012f, (deckZ0 + deckZ1) * 0.5f),
            new Vector3(deckX1 - deckX0, 0.024f, deckZ1 - deckZ0), lobbyFloor, false);
        float deckW = deckX1 - deckX0;
        float deckCx = (deckX0 + deckX1) * 0.5f;
        AddWallBox(rt, "Surround_Lobby_DeckTrim_N", new Vector3(deckCx, deckTopY + 0.030f, deckZ1 - 0.09f),
            new Vector3(deckW, 0.012f, 0.18f), signBackMat, false);
        AddWallBox(rt, "Surround_Lobby_DeckTrim_S", new Vector3(deckCx, deckTopY + 0.030f, deckZ0 + 0.09f),
            new Vector3(deckW, 0.012f, 0.18f), signBackMat, false);
        AddWallBox(rt, "Surround_Lobby_DeckTrim_E", new Vector3(deckX1 - 0.09f, deckTopY + 0.030f, (deckZ0 + deckZ1) * 0.5f),
            new Vector3(0.18f, 0.012f, deckZ1 - deckZ0 - 0.16f), signBackMat, false);
        AddWallBox(rt, "Surround_Lobby_DeckTrim_W", new Vector3(deckX0 + 0.09f, deckTopY + 0.030f, (deckZ0 + deckZ1) * 0.5f),
            new Vector3(0.18f, 0.012f, deckZ1 - deckZ0 - 0.16f), signBackMat, false);
        // 高台顶面石缝分格线（浅凸细线，远看不再是一整片素色）
        float seamY = deckTopY + 0.027f;
        for (int i = 0; i < 14; i++)
        {
            float sx = -30.5f + i * 4.0f;
            if (sx <= deckX0 + 0.4f || sx >= deckX1 - 0.4f) continue;
            AddWallBox(rt, "Surround_Lobby_DeckSeamX_" + i, new Vector3(sx, seamY, (deckZ0 + deckZ1) * 0.5f),
                new Vector3(0.045f, 0.006f, deckZ1 - deckZ0 - 0.30f), groutMat, false);
        }
        for (int i = 0; i < 3; i++)
        {
            float sz = deckZ0 + 2.5f + i * 2.5f;
            AddWallBox(rt, "Surround_Lobby_DeckSeamZ_" + i, new Vector3(deckCx, seamY, sz),
                new Vector3(deckW - 0.30f, 0.006f, 0.045f), groutMat, false);
        }
        // 高台南立面饰面：整片木饰面 + 深色踢脚 + 金线 + 竖向木格栅（遮住原始灰色混凝土挡墙）
        float fasciaZ = deckZ0 - 0.06f;
        float fasciaH = deckTopY - floorY;
        float fasciaCy = (floorY + deckTopY) * 0.5f;
        AddWallBox(rt, "Surround_Lobby_DeckFascia", new Vector3(deckCx, fasciaCy, fasciaZ),
            new Vector3(deckW, fasciaH, 0.12f), lobbyPanel, false);
        AddWallBox(rt, "Surround_Lobby_DeckFasciaBase", new Vector3(deckCx, floorY + 0.09f, fasciaZ - 0.035f),
            new Vector3(deckW + 0.04f, 0.18f, 0.08f), signBackMat, false);
        AddWallBox(rt, "Surround_Lobby_DeckFasciaGold", new Vector3(deckCx, deckTopY - 0.075f, fasciaZ - 0.045f),
            new Vector3(deckW, 0.05f, 0.05f), goldTrim, false);
        for (int i = 0; i < 15; i++)
        {
            float fx = -32.0f + i * 4.0f;
            AddWallBox(rt, "Surround_Lobby_DeckFasciaRib_" + i, new Vector3(fx, fasciaCy + 0.02f, fasciaZ - 0.06f),
                new Vector3(0.18f, fasciaH - 0.18f, 0.07f), woodMat, false);
        }
        int rampCount = 0;
        Renderer[] allRenderers = Resources.FindObjectsOfTypeAll<Renderer>();
        for (int i = 0; i < allRenderers.Length; i++)
        {
            Renderer rr = allRenderers[i];
            if (rr == null || rr.gameObject == null || !rr.gameObject.scene.IsValid()) continue;
            if (!rr.gameObject.name.StartsWith("Ramp_Terrace_")) continue;
            if (rr.sharedMaterial == rampStone) continue;
            rr.sharedMaterial = rampStone;
            rampCount++;
        }

        // 北大厅 6 盏暖色无阴影点光
        AddSurroundPointLight(rt, "Surround_Lobby_Light_0", new Vector3(-27f, 2.75f, 11.5f), 1.15f, 15f, new Color(1f, 0.89f, 0.74f), ref lightCount);
        AddSurroundPointLight(rt, "Surround_Lobby_Light_1", new Vector3(-17f, 2.75f, 11.5f), 1.15f, 15f, new Color(1f, 0.89f, 0.74f), ref lightCount);
        AddSurroundPointLight(rt, "Surround_Lobby_Light_2", new Vector3(-7f, 2.75f, 11.5f), 1.15f, 15f, new Color(1f, 0.89f, 0.74f), ref lightCount);
        AddSurroundPointLight(rt, "Surround_Lobby_Light_3", new Vector3(3f, 2.75f, 11.5f), 1.15f, 15f, new Color(1f, 0.89f, 0.74f), ref lightCount);
        AddSurroundPointLight(rt, "Surround_Lobby_Light_4", new Vector3(13f, 2.75f, 11.5f), 1.15f, 15f, new Color(1f, 0.89f, 0.74f), ref lightCount);
        AddSurroundPointLight(rt, "Surround_Lobby_Light_5", new Vector3(20f, 2.75f, 11.5f), 1.15f, 15f, new Color(1f, 0.89f, 0.74f), ref lightCount);

        // 北大厅导览牌：北墙 2 块大牌 + 东墙 5 块厅牌 + 西墙 1 块指引牌
        AddNarrativePlaque(rt, "Surround_Lobby_Plaque_Main", new Vector3(-7.5f, 1.82f, 23.66f), 0f, 6.4f, 2.4f,
            "WELCOME · 宁波博物馆数字展厅", "甬上风华 · 从河姆渡到海晏堂",
            "七个展厅以时间为轴：河姆渡 · 越窑青瓷 · 青铜银器 · 明清竹刻 · 圆明园兽首。沿共享廊道依次展开，亦可由西侧大楼梯上二层。",
            goldTrim, signBackMat, 22, ref textCount);
        AddNarrativePlaque(rt, "Surround_Lobby_Plaque_Guide", new Vector3(2.2f, 1.86f, 23.66f), 0f, 5.6f, 2.2f,
            "VISITOR GUIDE · 参观动线", "一层四厅 · 廊道衔接 · 二层兽首",
            "一层：河姆渡民俗厅 → 越窑青瓷厅 → 青铜银器厅 → 明清竹刻厅。共享廊道设厅际衔接牌；西侧特别展区通往大楼梯，上行至二层兽首厅。",
            specialAccentMat, signBackMat, 20, ref textCount);

        string[] guideIds = { "hall_hemudu_folk", "hall_celadon", "hall_bronze_silver", "hall_bamboo", "hall_zodiac" };
        string[] guideEyebrow = { "HALL 01 · 一层", "HALL 02 · 一层", "HALL 03 · 一层", "HALL 04 · 一层", "HALL 05 · 二层" };
        string[] guideTitle = { "河姆渡 · 民俗厅", "越窑青瓷厅", "青铜银器厅", "明清竹刻厅", "圆明园兽首厅" };
        string[] guideBody =
        {
            "从史前到清末的宁波日常生活，看点：干栏门楼、千工床与万工轿。下一页：越窑青瓷。",
            "西晋到五代的千年窑火，看点：龙窑拱券与秘色瓷。下一页：青铜银器。",
            "战国至南宋的礼器与银作，看点：门阙方亭与南宋银殿、银塔。下一页：明清竹刻。",
            "明清竹刻的圆雕与浅刻，看点：月洞门、竹影屏与竹雕笔筒。下一页：二层兽首厅。",
            "圆明园十二兽首的流失与回归，看点：海晏堂殿门与十二时辰盘。沿大楼梯上二层前往。"
        };
        float[] guideZ = { 3.0f, 7.6f, 12.2f, 16.8f, 21.0f };
        for (int i = 0; i < guideIds.Length; i++)
        {
            HallDto gh = catalog != null ? FindSurroundHall(catalog, guideIds[i]) : null;
            Material ga = gh != null ? AccentMat(gh) : goldTrim;
            AddLabelPlaque(rt, "Surround_Lobby_HallGuide_" + i,
                new Vector3(lobbyX1 - 0.19f, 1.55f, guideZ[i]), 90f, 2.4f, 1.55f,
                guideEyebrow[i], guideTitle[i], guideBody[i], ga, signBackMat, ref textCount);
        }
        AddLabelPlaque(rt, "Surround_Lobby_WestGuide", new Vector3(lobbyX0 + 0.19f, 1.62f, 11.8f), -90f, 2.8f, 1.9f,
            "VISITOR GUIDE · 西侧", "特别展区 · 大楼梯上行",
            "沿西侧通道向南：特别展区 A–D 区；继续向南至大楼梯，可上二层圆明园兽首厅。返回一层共享廊道请沿原路。",
            specialAccentMat, signBackMat, ref textCount);
        sb.Append("北大厅吊顶/梁架/灯带/三面衬墙+导览牌(2大牌+5厅牌+1西牌)、高台顶面 ").Append(deckCount).Append(" 处、坡道换材 ").Append(rampCount).Append(" 段");

        // ---------- B) 共享廊道端景与总览牌 ----------
        AddNarrativePlaque(rt, "Surround_Corridor_Overview", new Vector3(-0.65f, 1.86f, -7.78f), 180f, 6.6f, 2.2f,
            "CORRIDOR · 共享廊道", "五厅导览 · 一廊串联",
            "北侧：河姆渡民俗厅 ｜ 越窑青瓷厅 ｜ 青铜银器厅 ｜ 明清竹刻厅；西侧：特别展区 A–D 区与大楼梯；南侧出口通往北侧大厅；二层：圆明园兽首厅。",
            goldTrim, signBackMat, 22, ref textCount);
        AddTitlePlaque(rt, "Surround_Corridor_End_West", new Vector3(-20.0f, 1.82f, -7.78f), 180f, 2.6f, 1.5f,
            "特别展区 · 大楼梯", goldTrim, signBackMat, 0.20f, 0.05f, ref textCount);
        AddTitlePlaque(rt, "Surround_Corridor_End_East", new Vector3(20.0f, 1.82f, -7.78f), 180f, 2.6f, 1.5f,
            "明清竹刻厅", specialAccentMat, signBackMat, 0.22f, 0.055f, ref textCount);

        // 修正楼梯口导视牌朝向：由南向改为面向北侧来客（原代码创建于主文件）
        GameObject totem = GameObject.Find("GrandStair_Sign_Totem");
        if (totem != null)
        {
            totem.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }

        // ---------- C) 特别展北端屏风与指路牌（z=-8.12，中间留 6.1m 通道） ----------
        AddWallBox(rt, "Surround_Special_Screen_A", new Vector3(-35.4f, floorY + 2.6f, -8.12f),
            new Vector3(8.5f, 5.2f, 0.22f), specialWallMat, true);
        AddWallBox(rt, "Surround_Special_Screen_B", new Vector3(-23.6f, floorY + 2.6f, -8.12f),
            new Vector3(2.9f, 5.2f, 0.22f), specialWallMat, true);
        wallAdd += 2;
        AddWallBox(rt, "Surround_Special_Screen_A_GoldLine", new Vector3(-35.4f, floorY + 2.35f, -8.255f),
            new Vector3(8.2f, 0.045f, 0.025f), specialAccentMat, false);
        AddWallBox(rt, "Surround_Special_Screen_B_GoldLine", new Vector3(-23.6f, floorY + 2.35f, -8.255f),
            new Vector3(2.6f, 0.045f, 0.025f), specialAccentMat, false);
        AddNarrativePlaque(rt, "Surround_Special_ScreenA_Sign", new Vector3(-35.4f, floorY + 2.25f, -8.27f), 0f, 5.4f, 2.0f,
            "WAYFINDING · 北侧出口", "北侧大厅 · 共享廊道",
            "沿前方通道向北进入北侧大厅与共享廊道；大楼梯位于通道右侧，上行至二层圆明园兽首厅。",
            specialAccentMat, signBackMat, 22, ref textCount);
        AddTitlePlaque(rt, "Surround_Special_ScreenB_Sign", new Vector3(-23.6f, floorY + 2.25f, -8.27f), 0f, 2.5f, 1.7f,
            "↑ 大楼梯", specialAccentMat, signBackMat, 0.22f, 0.055f, ref textCount);

        // ---------- C2) 第29轮：特别展门厅上部视觉收口 + 大楼梯底面木饰面 ----------
        // 屏风仅 5.2m 高，仰视时上方会露出旧中庭木屋架与蓝幕；在屏风背后补同高至 13.55m（接二层楼板/屋面下沿）的屏风背墙，
        // 门洞上方保持原有 4.55m 净空（不缩门洞），南北两面出题字与竖向木格栅。
        Material specialSlatMat = GetOrCreateMat("M_HallPartition_SpecialSlat", new Color(0.30f, 0.25f, 0.20f, 1f), 0.22f, 0.25f);
        Material specialSoffitMat = GetOrCreateMat("M_HallPartition_SpecialSoffit", new Color(0.20f, 0.16f, 0.13f, 1f), 0.18f, 0.05f);
        const float spX0 = -39.65f, spX1 = -22.15f, spCx = -30.9f, spW = 17.5f;
        const float spBottom = 4.55f, spTop = 13.55f;
        float spCy = (spBottom + spTop) * 0.5f;
        AddWallBox(rt, "Surround_Special_Portal_Header", new Vector3(spCx, spCy, -7.86f),
            new Vector3(spW, spTop - spBottom, 0.26f), specialWallMat, false);
        AddWallBox(rt, "Surround_Special_Portal_Cornice", new Vector3(spCx, spTop + 0.02f, -7.86f),
            new Vector3(spW + 0.26f, 0.20f, 0.44f), beamMat, false);
        AddWallBox(rt, "Surround_Special_Portal_CorniceGold", new Vector3(spCx, spTop - 0.10f, -7.86f),
            new Vector3(spW + 0.10f, 0.045f, 0.30f), specialAccentMat, false);
        AddWallBox(rt, "Surround_Special_Portal_BaseGoldN", new Vector3(spCx, spBottom + 0.14f, -7.64f),
            new Vector3(spW - 0.12f, 0.055f, 0.035f), specialAccentMat, false);
        AddWallBox(rt, "Surround_Special_Portal_BaseGoldS", new Vector3(spCx, spBottom + 0.14f, -8.06f),
            new Vector3(spW - 0.12f, 0.055f, 0.035f), specialAccentMat, false);
        int portalSlats = 19;
        for (int i = 0; i < portalSlats; i++)
        {
            float sx = spX0 + 0.45f + i * ((spW - 0.90f) / (portalSlats - 1));
            AddWallBox(rt, "Surround_Special_Portal_SlatN_" + i, new Vector3(sx, spCy + 0.05f, -7.695f),
                new Vector3(0.12f, spTop - spBottom - 0.48f, 0.07f), specialSlatMat, false);
            AddWallBox(rt, "Surround_Special_Portal_SlatS_" + i, new Vector3(sx, spCy + 0.05f, -8.025f),
                new Vector3(0.12f, spTop - spBottom - 0.48f, 0.07f), specialSlatMat, false);
        }
        AddSpecialPortalPlaque(rt, "Surround_Special_Portal_TitleN", new Vector3(-28.1f, 6.55f, -7.585f), 180f,
            8.8f, 1.75f, "特别展区", "SPECIAL EXHIBITION · 开放许可特展 A–D 区", specialAccentMat, signBackMat, ref textCount);
        AddSpecialPortalPlaque(rt, "Surround_Special_Portal_TitleS", new Vector3(-28.1f, 6.55f, -8.095f), 0f,
            8.8f, 1.75f, "特别展区", "SPECIAL EXHIBITION · 开放许可特展", specialAccentMat, signBackMat, ref textCount);
        // 朝北（西侧通道来向）补入口导视：北侧门洞是特别展入口与上楼通道，进入后左右分流至 A–D 区。
        AddNarrativePlaque(rt, "Surround_Special_ScreenA_EntrySign", new Vector3(-35.4f, floorY + 2.25f, -7.97f), 180f, 5.4f, 2.0f,
            "WAYFINDING · 特别展入口", "A–D 区 · 开放许可特展",
            "由此门洞进入后向左或向右绕行各展区；直上大楼梯可达二层圆明园兽首厅。展厅内请按导览牌顺序参观。",
            specialAccentMat, signBackMat, 22, ref textCount);
        AddTitlePlaque(rt, "Surround_Special_ScreenB_EntrySign", new Vector3(-23.6f, floorY + 2.25f, -7.97f), 180f, 2.5f, 1.7f,
            "入口 · 由此进入", specialAccentMat, signBackMat, 0.20f, 0.055f, ref textCount);
        // 大楼梯底面（Soffit）与两侧栏板原本为米色旧结构，从门厅仰视像一块巨大楔形物；改为深木饰面 + 嵌灯与横肋。
        int soffitRemap = 0, parapetRemap = 0;
        Renderer[] specialStairRs = Resources.FindObjectsOfTypeAll<Renderer>();
        for (int ri = 0; ri < specialStairRs.Length; ri++)
        {
            Renderer rr = specialStairRs[ri];
            if (rr == null || rr.gameObject == null || !rr.gameObject.scene.IsValid() || !rr.gameObject.activeInHierarchy) continue;
            if (rr.name == "Soffit")
            {
                Material[] mats = rr.sharedMaterials;
                for (int mi = 0; mi < mats.Length; mi++) mats[mi] = specialSoffitMat;
                rr.sharedMaterials = mats;
                soffitRemap++;
            }
            else if (rr.name == "StairParapet")
            {
                Material[] mats = rr.sharedMaterials;
                for (int mi = 0; mi < mats.Length; mi++) mats[mi] = specialWallMat;
                rr.sharedMaterials = mats;
                parapetRemap++;
            }
        }
        const float soK = 0.64056f;
        float soAngle = -Mathf.Atan(soK) * Mathf.Rad2Deg;
        for (int i = 0; i < 3; i++)
        {
            float sx = -29.7f + i * 1.7f;
            float sz = -18.5f;
            float sy = 13.09f + (sz + 9.87f) * soK - 0.075f;
            GameObject strip = AddWallBox(rt, "Surround_Special_SoffitStrip_" + i, new Vector3(sx, sy, sz),
                new Vector3(0.085f, 0.035f, 16.2f), softStripMat, false);
            strip.transform.rotation = Quaternion.Euler(soAngle, 0f, 0f);
        }
        float[] soRibZ = { -24.5f, -22.5f, -20.5f, -18.5f, -16.5f, -14.5f, -12.5f };
        for (int i = 0; i < soRibZ.Length; i++)
        {
            float sz = soRibZ[i];
            float sy = 13.09f + (sz + 9.87f) * soK - 0.065f;
            GameObject rib = AddWallBox(rt, "Surround_Special_SoffitRib_" + i, new Vector3(-28f, sy, sz),
                new Vector3(5.45f, 0.065f, 0.20f), specialSlatMat, false);
            rib.transform.rotation = Quaternion.Euler(soAngle, 0f, 0f);
        }
        sb.Append("；特别展门厅背墙(南北题字+格栅 ").Append(portalSlats * 2).Append(" 根)、入口导视 2 块、楼梯底面/栏板换材 ")
            .Append(soffitRemap).Append("/").Append(parapetRemap).Append("、斜面灯带 3/横肋 ").Append(soRibZ.Length);

        // ---------- D) 二层到达平台 + 连接桥 + 中廊 ----------
        if (upperFloorY > 10f)
        {
            float f2 = upperFloorY;
            const float upH = 3.60f;
            float ceilY = f2 + upH + 0.07f; // 16.93
            float wallCy = f2 + upH * 0.5f;

            // 三段吊顶：平台/楼井、连接桥、中廊
            AddWallBox(rt, "Surround_Upper_Ceiling_Platform", new Vector3(-28.025f, ceilY, -19.55f),
                new Vector3(6.4f, 0.14f, 25.25f), ceilingMat, false);
            AddWallBox(rt, "Surround_Upper_Ceiling_Bridge", new Vector3(-14.55f, ceilY, -8.975f),
                new Vector3(20.85f, 0.14f, 4.10f), ceilingMat, false);
            AddWallBox(rt, "Surround_Upper_Ceiling_Corridor", new Vector3(1.075f, ceilY, -19.55f),
                new Vector3(10.7f, 0.14f, 25.25f), ceilingMat, false);

            // 梁架：平台/中廊横向梁 + 桥横向梁
            for (int i = 0; i < 6; i++)
            {
                float bz = -30.2f + i * 4.2f;
                AddWallBox(rt, "Surround_Upper_Beam_Corridor_" + i, new Vector3(1.05f, ceilY - 0.20f, bz),
                    new Vector3(10.2f, 0.22f, 0.22f), beamMat, false);
            }
            for (int i = 0; i < 5; i++)
            {
                float bz = -29.8f + i * 4.8f;
                AddWallBox(rt, "Surround_Upper_Beam_Platform_" + i, new Vector3(-28.0f, ceilY - 0.20f, bz),
                    new Vector3(6.0f, 0.22f, 0.22f), beamMat, false);
            }
            for (int i = 0; i < 6; i++)
            {
                float bx = -23.2f + i * 3.5f;
                AddWallBox(rt, "Surround_Upper_Beam_Bridge_" + i, new Vector3(bx, ceilY - 0.20f, -8.9f),
                    new Vector3(0.22f, 0.22f, 3.8f), beamMat, false);
            }

            // 灯带：中廊两列 + 桥一列 + 楼井一列
            ExhibitStyle.CreatePlate(rt, "Surround_Upper_Strip_C1", 0.11f, 0.04f, 23.6f, softStripMat)
                .position = new Vector3(-1.5f, ceilY - 0.34f, -19.55f);
            ExhibitStyle.CreatePlate(rt, "Surround_Upper_Strip_C2", 0.11f, 0.04f, 23.6f, softStripMat)
                .position = new Vector3(3.8f, ceilY - 0.34f, -19.55f);
            ExhibitStyle.CreatePlate(rt, "Surround_Upper_Strip_Bridge", 20.2f, 0.04f, 0.11f, softStripMat)
                .position = new Vector3(-14.6f, ceilY - 0.34f, -8.85f);
            ExhibitStyle.CreatePlate(rt, "Surround_Upper_Strip_Platform", 0.11f, 0.04f, 24.4f, softStripMat)
                .position = new Vector3(-28.0f, ceilY - 0.34f, -19.55f);

            // 衬墙（全部带碰撞，不封楼梯与兽首厅门洞）
            AddWallBox(rt, "Surround_Upper_Wall_North", new Vector3(-12.35f, wallCy, -7.12f),
                new Vector3(37.3f, upH, 0.22f), upperPanel, true);
            AddWallBox(rt, "Surround_Upper_Wall_BridgeSouth", new Vector3(-14.625f, wallCy, -10.78f),
                new Vector3(20.85f, upH, 0.22f), upperPanel, true);
            AddWallBox(rt, "Surround_Upper_Wall_CorridorWest", new Vector3(-4.15f, wallCy, -21.365f),
                new Vector3(0.22f, upH, 21.17f), upperPanel, true);
            AddWallBox(rt, "Surround_Upper_Wall_CorridorEast", new Vector3(6.08f, wallCy, -17.835f),
                new Vector3(0.22f, upH, 21.43f), upperPanel, true);
            AddWallBox(rt, "Surround_Upper_Wall_CorridorSouth", new Vector3(0.975f, wallCy, -31.95f),
                new Vector3(10.25f, upH, 0.22f), upperPanel, true);
            AddWallBox(rt, "Surround_Upper_Wall_PlatformWest", new Vector3(-30.95f, wallCy, -9.01f),
                new Vector3(0.22f, upH, 3.78f), upperPanel, true);
            // 中廊南段西侧阶梯式衬墙：包住斜穿走廊的旧建筑白石壳体（z<-21.6 处逐步内收）
            float[] cladX = { -3.95f, -3.35f, -2.55f, -1.35f };
            float[] cladZMin = { -23.4f, -24.5f, -25.2f, -31.95f };
            float[] cladZMax = { -21.6f, -23.4f, -24.5f, -25.2f };
            for (int i = 0; i < cladX.Length; i++)
            {
                float z0 = cladZMin[i], z1 = cladZMax[i];
                float cz = (z0 + z1) * 0.5f;
                float len = z1 - z0;
                AddWallBox(rt, "Surround_Upper_Wall_CorridorWClad_" + i, new Vector3(cladX[i], wallCy, cz),
                    new Vector3(0.22f, upH, len), upperPanel, true);
                float faceX = cladX[i] + 0.11f;
                AddWallBox(rt, "Surround_Upper_CladSkirt_" + i, new Vector3(faceX + 0.04f, f2 + 0.11f, cz),
                    new Vector3(0.08f, 0.22f, len - 0.04f), woodMat, false);
                AddWallBox(rt, "Surround_Upper_CladWaist_" + i, new Vector3(faceX + 0.025f, f2 + 1.08f, cz),
                    new Vector3(0.05f, 0.14f, len - 0.04f), woodMat, false);
                AddWallBox(rt, "Surround_Upper_CladGold_" + i, new Vector3(faceX + 0.018f, f2 + 1.20f, cz),
                    new Vector3(0.035f, 0.035f, len - 0.04f), goldTrim, false);
            }
            wallAdd += 10;

            // 踢脚 / 木腰线 / 金线（内侧表面）
            float upSkirtY = f2 + 0.11f;
            float upWaistY = f2 + 1.08f;
            float upGoldY = f2 + 1.20f;
            AddWallBox(rt, "Surround_Upper_Skirt_North", new Vector3(-12.35f, upSkirtY, -7.26f),
                new Vector3(37.1f, 0.22f, 0.08f), woodMat, false);
            AddWallBox(rt, "Surround_Upper_Waist_North", new Vector3(-12.35f, upWaistY, -7.26f),
                new Vector3(36.9f, 0.14f, 0.05f), woodMat, false);
            AddWallBox(rt, "Surround_Upper_Gold_North", new Vector3(-12.35f, upGoldY, -7.25f),
                new Vector3(36.9f, 0.035f, 0.035f), goldTrim, false);
            AddWallBox(rt, "Surround_Upper_Skirt_BridgeS", new Vector3(-14.6f, upSkirtY, -10.64f),
                new Vector3(20.6f, 0.22f, 0.08f), woodMat, false);
            AddWallBox(rt, "Surround_Upper_Waist_BridgeS", new Vector3(-14.6f, upWaistY, -10.64f),
                new Vector3(20.4f, 0.14f, 0.05f), woodMat, false);
            AddWallBox(rt, "Surround_Upper_Gold_BridgeS", new Vector3(-14.6f, upGoldY, -10.63f),
                new Vector3(20.4f, 0.035f, 0.035f), goldTrim, false);
            AddWallBox(rt, "Surround_Upper_Skirt_CorridorW", new Vector3(-4.01f, upSkirtY, -21.365f),
                new Vector3(0.08f, 0.22f, 20.9f), woodMat, false);
            AddWallBox(rt, "Surround_Upper_Waist_CorridorW", new Vector3(-4.01f, upWaistY, -21.365f),
                new Vector3(0.05f, 0.14f, 20.7f), woodMat, false);
            AddWallBox(rt, "Surround_Upper_Gold_CorridorW", new Vector3(-4.00f, upGoldY, -21.365f),
                new Vector3(0.035f, 0.035f, 20.7f), goldTrim, false);
            AddWallBox(rt, "Surround_Upper_Skirt_CorridorE", new Vector3(5.94f, upSkirtY, -17.835f),
                new Vector3(0.08f, 0.22f, 21.2f), woodMat, false);
            AddWallBox(rt, "Surround_Upper_Waist_CorridorE", new Vector3(5.94f, upWaistY, -17.835f),
                new Vector3(0.05f, 0.14f, 21.0f), woodMat, false);
            AddWallBox(rt, "Surround_Upper_Gold_CorridorE", new Vector3(5.93f, upGoldY, -17.835f),
                new Vector3(0.035f, 0.035f, 21.0f), goldTrim, false);
            AddWallBox(rt, "Surround_Upper_Skirt_CorridorS", new Vector3(0.975f, upSkirtY, -31.81f),
                new Vector3(10.0f, 0.22f, 0.08f), woodMat, false);
            AddWallBox(rt, "Surround_Upper_Skirt_PlatformW", new Vector3(-30.81f, upSkirtY, -9.01f),
                new Vector3(0.08f, 0.22f, 3.55f), woodMat, false);

            // 中廊木地板补面（无碰撞，沿用原楼板碰撞）
            AddWallBox(rt, "Surround_Upper_CorridorFloorWood", new Vector3(0.965f, f2 + 0.005f, -19.54f),
                new Vector3(10.23f, 0.03f, 24.58f), upperFloorMat, false);
            AddWallBox(rt, "Surround_Upper_CorridorFloorInlayW", new Vector3(-3.45f, f2 + 0.024f, -19.54f),
                new Vector3(0.07f, 0.008f, 24.10f), goldTrim, false);
            AddWallBox(rt, "Surround_Upper_CorridorFloorInlayE", new Vector3(5.38f, f2 + 0.024f, -19.54f),
                new Vector3(0.07f, 0.008f, 24.10f), goldTrim, false);
            // 二层连接桥木地板补面 + 到达平台木地板补面（覆盖原灰地面/过曝白石地面）
            AddWallBox(rt, "Surround_Upper_BridgeFloorWood", new Vector3(-14.6f, f2 + 0.005f, -8.95f),
                new Vector3(20.8f, 0.03f, 3.45f), upperFloorMat, false);
            AddWallBox(rt, "Surround_Upper_BridgeFloorInlayN", new Vector3(-14.6f, f2 + 0.024f, -7.45f),
                new Vector3(20.4f, 0.008f, 0.07f), goldTrim, false);
            AddWallBox(rt, "Surround_Upper_BridgeFloorInlayS", new Vector3(-14.6f, f2 + 0.024f, -10.45f),
                new Vector3(20.4f, 0.008f, 0.07f), goldTrim, false);
            AddWallBox(rt, "Surround_Upper_PlatformFloorWood", new Vector3(-27.945f, f2 + 0.005f, -8.98f),
                new Vector3(5.78f, 0.03f, 3.40f), upperFloorMat, false);
            AddWallBox(rt, "Surround_Upper_PlatformFloorInlayW", new Vector3(-30.45f, f2 + 0.024f, -8.98f),
                new Vector3(0.07f, 0.008f, 3.15f), goldTrim, false);
            AddWallBox(rt, "Surround_Upper_PlatformFloorInlayE", new Vector3(-25.45f, f2 + 0.024f, -8.98f),
                new Vector3(0.07f, 0.008f, 3.15f), goldTrim, false);

            // 壁柱（装饰）
            for (int i = 0; i < 5; i++)
            {
                float pz = -29.0f + i * 4.8f;
                if (pz >= -20.0f && pz <= -11.0f)
                {
                    AddWallBox(rt, "Surround_Upper_Pilaster_W_" + i, new Vector3(-4.08f, wallCy, pz),
                        new Vector3(0.14f, upH, 0.26f), woodMat, false);
                }
                else if (pz < -20.0f)
                {
                    float px = pz >= -27.8f ? -3.17f : -1.17f;
                    AddWallBox(rt, "Surround_Upper_Pilaster_W_" + i, new Vector3(px, wallCy, pz),
                        new Vector3(0.14f, upH, 0.26f), woodMat, false);
                }
                if (pz >= -28.9f)
                {
                    AddWallBox(rt, "Surround_Upper_Pilaster_E_" + i, new Vector3(6.0f, wallCy, pz),
                        new Vector3(0.14f, upH, 0.26f), woodMat, false);
                }
            }
            for (int i = 0; i < 4; i++)
            {
                float px = -23.0f + i * 5.0f;
                AddWallBox(rt, "Surround_Upper_Pilaster_B_" + i, new Vector3(px, wallCy, -10.70f),
                    new Vector3(0.26f, upH, 0.14f), woodMat, false);
            }

            // 5 盏暖色无阴影点光
            AddSurroundPointLight(rt, "Surround_Upper_Light_0", new Vector3(-28f, 16.05f, -10.0f), 0.95f, 11f, new Color(1f, 0.90f, 0.76f), ref lightCount);
            AddSurroundPointLight(rt, "Surround_Upper_Light_1", new Vector3(-20f, 16.05f, -8.9f), 0.95f, 11f, new Color(1f, 0.90f, 0.76f), ref lightCount);
            AddSurroundPointLight(rt, "Surround_Upper_Light_2", new Vector3(-9f, 16.05f, -8.9f), 0.95f, 11f, new Color(1f, 0.90f, 0.76f), ref lightCount);
            AddSurroundPointLight(rt, "Surround_Upper_Light_3", new Vector3(1.0f, 16.05f, -16.5f), 0.95f, 11f, new Color(1f, 0.90f, 0.76f), ref lightCount);
            AddSurroundPointLight(rt, "Surround_Upper_Light_4", new Vector3(1.0f, 16.05f, -26.0f), 0.95f, 11f, new Color(1f, 0.90f, 0.76f), ref lightCount);

            // 6 块叙事 / 导览牌
            AddNarrativePlaque(rt, "Surround_Upper_Plaque_CorridorN", new Vector3(1.0f, f2 + 1.8f, -7.27f), 0f, 5.0f, 2.0f,
                "UPPER GALLERY · 二层中廊", "圆明园兽首厅 · 十二时辰",
                "中廊向北通往连接桥与大楼梯；沿中廊向南进入兽首厅，十二兽首分列两侧，南端为海晏堂殿门与十二时辰盘。",
                specialAccentMat, signBackMat, 22, ref textCount);
            AddNarrativePlaque(rt, "Surround_Upper_Plaque_CorridorS", new Vector3(1.3f, f2 + 1.8f, -31.78f), 180f, 4.4f, 2.0f,
                "CHAPTER · 流失与回归", "从大水法到海晏堂",
                "清乾隆年间，圆明园海晏堂前设十二生肖兽首水力钟。1860 年园遭劫掠，兽首流散；此后百余年，部分兽首陆续回归。重建的十二时辰盘以子丑寅卯为序，提示这段记忆仍未完待续。",
                specialAccentMat, signBackMat, 22, ref textCount);
            AddNarrativePlaque(rt, "Surround_Upper_Plaque_BridgeN", new Vector3(-14.6f, f2 + 1.8f, -7.27f), 0f, 4.4f, 1.75f,
                "连接桥 · 观景", "回望中庭 · 天穹巨舟",
                "站在连接桥北侧可俯瞰一层共享廊道与四厅屋脊；上方天穹巨舟横跨中庭，寓意宁波港城向海而生。",
                goldTrim, signBackMat, 18, ref textCount);
            AddNarrativePlaque(rt, "Surround_Upper_Plaque_BridgeS", new Vector3(-14.6f, f2 + 1.8f, -10.63f), 180f, 4.4f, 1.75f,
                "连接桥 · 导览", "西往大楼梯 · 东入二层中廊",
                "向西沿连接桥返回大楼梯与到达平台；向东进入二层中廊，可前往圆明园兽首厅。",
                goldTrim, signBackMat, 18, ref textCount);
            AddNarrativePlaque(rt, "Surround_Upper_Plaque_CorridorW", new Vector3(-3.97f, f2 + 1.8f, -16.0f), -90f, 2.8f, 1.75f,
                "EXHIBITION · 参观提示", "十二兽首 · 常设展",
                "沿中廊向南进入展厅，十二兽首分列两侧；南端海晏堂殿门与十二时辰盘构成序厅与尾声。请按导览动线参观。",
                specialAccentMat, signBackMat, 13, ref textCount);
            AddNarrativePlaque(rt, "Surround_Upper_Plaque_PlatformN", new Vector3(-24.25f, f2 + 1.8f, -7.26f), 0f, 3.0f, 1.6f,
                "ARRIVAL · 到达平台", "大楼梯 · 二层起点",
                "由此向东经连接桥进入二层中廊与兽首厅；下方即为一层共享廊道。",
                goldTrim, signBackMat, 15, ref textCount);
            sb.Append("；二层吊顶3段/衬墙10段/木地板+灯带/6牌");
        }

        int added = Mathf.Max(0, rt.childCount - startObjects);
        sb.Append("；新增子节点 ").Append(added).Append("，新增文字 ").Append(textCount - startTexts).Append(" 处，新增无阴影点光 ").Append(lightCount).Append(" 盏，新增带碰撞衬墙 ").Append(wallAdd).Append(" 段");
        return sb.ToString();
    }

    static HallDto FindSurroundHall(HallCatalogResponse catalog, string id)
    {
        if (catalog == null || catalog.halls == null) return null;
        for (int i = 0; i < catalog.halls.Count; i++)
        {
            HallDto h = catalog.halls[i];
            if (h != null && h.id == id) return h;
        }
        return null;
    }

    static Renderer FindDirectRenderer(Transform t)
    {
        Renderer r = t.GetComponent<Renderer>();
        if (r != null) return r;
        for (int i = 0; i < t.childCount; i++)
        {
            Transform c = t.GetChild(i);
            if (c == null || c.name.IndexOf("Rail", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
            r = c.GetComponent<Renderer>();
            if (r != null) return r;
        }
        return null;
    }

    static void AddSpecialPortalPlaque(Transform rt, string name, Vector3 pos, float yaw, float w, float h,
        string title, string subtitle, Material accent, Material back, ref int textCount)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(rt, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        Transform t = go.transform;
        const float depth = 0.06f;
        ExhibitStyle.CreatePlate(t, "Back", w, h, depth, back);
        ExhibitStyle.CreatePlate(t, "TrimTop", w, 0.045f, 0.02f, accent).localPosition = new Vector3(0f, h * 0.5f - 0.045f, -depth * 0.5f - 0.01f);
        ExhibitStyle.CreatePlate(t, "TrimBottom", w, 0.045f, 0.02f, accent).localPosition = new Vector3(0f, -h * 0.5f + 0.045f, -depth * 0.5f - 0.01f);
        ExhibitStyle.CreatePlate(t, "TrimL", 0.045f, h - 0.09f, 0.02f, accent).localPosition = new Vector3(-w * 0.5f + 0.045f, 0f, -depth * 0.5f - 0.01f);
        ExhibitStyle.CreatePlate(t, "TrimR", 0.045f, h - 0.09f, 0.02f, accent).localPosition = new Vector3(w * 0.5f - 0.045f, 0f, -depth * 0.5f - 0.01f);
        TextMesh tm = ExhibitStyle.CreateText("Title", title, ExhibitStyle.TextMainColor, TextAnchor.MiddleCenter, TextAlignment.Center);
        ExhibitStyle.Fit(tm, w - 0.40f, 0.78f);
        ExhibitStyle.Attach(tm, t, new Vector3(0f, 0.24f, -depth * 0.5f - 0.022f));
        TextMesh sm = ExhibitStyle.CreateText("Subtitle", subtitle, ExhibitStyle.TextAmberColor, TextAnchor.MiddleCenter, TextAlignment.Center);
        ExhibitStyle.Fit(sm, w - 0.55f, 0.125f);
        ExhibitStyle.Attach(sm, t, new Vector3(0f, -0.47f, -depth * 0.5f - 0.022f));
        textCount += 2;
    }

    static void AddSurroundPointLight(Transform rt, string name, Vector3 pos, float intensity, float range, Color color, ref int lightCount)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(rt, false);
        go.transform.position = pos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        l.renderMode = LightRenderMode.Auto;
        lightCount++;
    }
}