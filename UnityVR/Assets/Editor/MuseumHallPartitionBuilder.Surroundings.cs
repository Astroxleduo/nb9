using System.Collections.Generic;
using System.Text;
using NB9.Exhibits;
using UnityEngine;

/// <summary>
/// 第28轮：周边过渡空间室内化；第33轮将北侧大厅（中轴大厅）恢复为宁波博物馆原始大框架；
/// 第34轮按用户确认恢复室外连通：不再搭建二层室内吊顶/衬墙/木地板，也不再搭建封住西侧蓝门/露台的主题立面。
/// 仅保留共享廊道端景与特别展北端屏风（C/C2）。全部挂在 _HallPartitions 根下（前缀 Surround_），可随 BuildPartitions 重建。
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

        Material goldTrim = GetOrCreateMat("M_HallPartition_LobbyGoldTrim", new Color(0.68f, 0.50f, 0.25f, 1f), 0.38f, 0.50f);
        Material softStripMat = GetOrCreateEmissiveMat("M_HallPartition_LobbyStripWarm",
            new Color(0.88f, 0.78f, 0.60f, 1f), new Color(0.20f, 0.14f, 0.075f, 1f), 1.0f);

        // ---------- A) 中轴大厅（北侧大厅）：恢复宁波博物馆原始大框架 ----------
        // 用户确认：宁波博物馆这一块原本就是空的通高大框架，不再叠加第28轮的吊顶、
        // 梁架、灯带、三面衬墙、高台面层/立面、导览牌与点光；坡道材质还原为原始 M_TourTravertine。
        Material tourTravertine = LoadMat("Assets/Materials/M_TourTravertine.mat", "M_TourTravertine",
            new Color(0.58f, 0.55f, 0.49f, 1f), 0.12f, 0f);
        int rampRestored = 0;
        Renderer[] lobbyRenderers = Resources.FindObjectsOfTypeAll<Renderer>();
        for (int i = 0; i < lobbyRenderers.Length; i++)
        {
            Renderer rr = lobbyRenderers[i];
            if (rr == null || rr.gameObject == null || !rr.gameObject.scene.IsValid()) continue;
            if (!rr.gameObject.name.StartsWith("Ramp_Terrace_")) continue;
            if (rr.sharedMaterial == tourTravertine) continue;
            rr.sharedMaterial = tourTravertine;
            rampRestored++;
        }
        sb.Append("中轴大厅恢复原始大框架（不新增 R28 吊顶/衬墙/高台面层/导览牌）；坡道材质恢复 ").Append(rampRestored).Append(" 段");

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

        // ---------- C2) R95：移除特别展门厅上部收口墙，改为对齐楼梯中线的吉金礼器厅门廊 ----------
        // 第29轮在 z≈-7.86 补的 Header(4.55~13.55m)/Cornice/BaseGold/SlatN/S/Title 会直接横穿二层平台：
        // 顶沿在木地板面上露出 0.3m 矮墙、檐口再高 0.2m、两排格栅头露出成排小柱头，是二层这一块杂乱的根源。
        // 第79轮去桥后这里已是楼梯平台→展厅的开放通道，只保留一层 5.2m 高的 C 段屏风，
        // 不再生成跨二层的上部收口；二层入口改为正对楼梯中线（x=-28）的简洁青铜门廊：
        // 净宽 6.08m（≥平台宽 6m）、净高 3.15m、无碰撞，门柱落在平台栏杆外侧，不缩窄通行宽度。
        Material specialSlatMat = GetOrCreateMat("M_HallPartition_SpecialSlat", new Color(0.30f, 0.25f, 0.20f, 1f), 0.22f, 0.25f);
        Material specialSoffitMat = GetOrCreateMat("M_HallPartition_SpecialSoffit", new Color(0.20f, 0.16f, 0.13f, 1f), 0.18f, 0.05f);
        int legacyTourPortalsHidden = 0;
        GameObject tourRoot = GameObject.Find("_VR_Setup/_VR_Tour");
        if (tourRoot != null)
        {
            Transform legacyPortals = tourRoot.transform.Find("Portals");
            if (legacyPortals != null)
            {
                string[] legacyPortalNames = { "Portal_2F_WestRoom", "Portal_2F_StairLanding" };
                for (int i = 0; i < legacyPortalNames.Length; i++)
                {
                    Transform lp = legacyPortals.Find(legacyPortalNames[i]);
                    if (lp != null && lp.gameObject.activeSelf)
                    {
                        lp.gameObject.SetActive(false);
                        legacyTourPortalsHidden++;
                    }
                }
            }
        }
        float gateFloorY = upperFloorY > 0f ? upperFloorY : 13.26f;
        Material gatewayMat = GetOrCreateMat("M_HallPartition_StairGatewayBronze",
            new Color(0.24f, 0.18f, 0.12f, 1f), 0.30f, 0.34f);
        // 门廊线脚用非自发光哑光黄铜，避免 R80 主题 Accent 的自发光在门洞处形成一条刺眼的亮黄灯带。
        Material gatewayBrass = GetOrCreateMat("M_HallPartition_StairGatewayBrass",
            new Color(0.61f, 0.47f, 0.25f, 1f), 0.55f, 0.42f);
        var gwGo = new GameObject("StairLandingGateway");
        gwGo.transform.SetParent(rt, false);
        Transform gw = gwGo.transform;
        const float gwCx = -28f;
        const float gwZ = -5.30f;
        const float gwClearW = 6.08f;
        const float gwClearH = 3.15f;
        const float gwJambW = 0.26f;
        const float gwJambD = 0.30f;
        const float gwLintelH = 0.28f;
        float gwJambH = gwClearH + 0.03f;
        float gwJambY = gateFloorY + (gwClearH - 0.03f) * 0.5f;
        float gwJambWx = gwCx - (gwClearW * 0.5f + gwJambW * 0.5f);
        float gwJambEx = gwCx + (gwClearW * 0.5f + gwJambW * 0.5f);
        AddWallBox(gw, "Gateway_JambW", new Vector3(gwJambWx, gwJambY, gwZ),
            new Vector3(gwJambW, gwJambH, gwJambD), gatewayMat, false);
        AddWallBox(gw, "Gateway_JambE", new Vector3(gwJambEx, gwJambY, gwZ),
            new Vector3(gwJambW, gwJambH, gwJambD), gatewayMat, false);
        AddWallBox(gw, "Gateway_JambW_Foot", new Vector3(gwJambWx, gateFloorY + 0.07f, gwZ),
            new Vector3(gwJambW + 0.12f, 0.14f, gwJambD + 0.12f), gatewayMat, false);
        AddWallBox(gw, "Gateway_JambE_Foot", new Vector3(gwJambEx, gateFloorY + 0.07f, gwZ),
            new Vector3(gwJambW + 0.12f, 0.14f, gwJambD + 0.12f), gatewayMat, false);
        float gwLintelY = gateFloorY + gwClearH + gwLintelH * 0.5f;
        AddWallBox(gw, "Gateway_Lintel", new Vector3(gwCx, gwLintelY, gwZ),
            new Vector3(gwClearW + gwJambW * 2f + 0.04f, gwLintelH, gwJambD), gatewayMat, false);
        AddWallBox(gw, "Gateway_LintelCap", new Vector3(gwCx, gwLintelY + gwLintelH * 0.5f + 0.0175f, gwZ),
            new Vector3(gwClearW + gwJambW * 2f + 0.10f, 0.035f, gwJambD + 0.06f), gatewayBrass, false);
        AddWallBox(gw, "Gateway_JambW_Inlay", new Vector3(gwCx - gwClearW * 0.5f - 0.006f, gateFloorY + gwClearH * 0.5f, gwZ),
            new Vector3(0.015f, gwClearH - 0.20f, 0.06f), gatewayBrass, false);
        AddWallBox(gw, "Gateway_JambE_Inlay", new Vector3(gwCx + gwClearW * 0.5f + 0.006f, gateFloorY + gwClearH * 0.5f, gwZ),
            new Vector3(0.015f, gwClearH - 0.20f, 0.06f), gatewayBrass, false);
        Transform gwThreshold = ExhibitStyle.CreatePlate(gw, "Gateway_Threshold", gwClearW - 0.20f, 0.012f, 0.18f, gatewayBrass);
        gwThreshold.position = new Vector3(gwCx, gateFloorY + 0.008f, gwZ);
        // 门廊不再挂字牌：保留纯门套 + 黄铜线脚 + 门槛铜条，避免 TextMesh 从背面透出镜像字，
        // 吉金礼器厅的厅名牌由 R80 静态厅入口牌承担。
        sb.Append("；R95 移除特别展上部收口墙/檐口/格栅/题字，隐藏旧斜置门套 ").Append(legacyTourPortalsHidden)
            .Append(" 处，新建对齐楼梯中线的吉金礼器厅门廊（净宽 ").Append(gwClearW.ToString("F2")).Append("m、无碰撞）");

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
        sb.Append("；楼梯底面/栏板换材 ")
            .Append(soffitRemap).Append("/").Append(parapetRemap).Append("、斜面灯带 3/横肋 ").Append(soRibZ.Length);

        // ---------- D) 二层平台/连接桥/中廊 ----------
        // 用户确认：二层原本是连着室外/露台的半开放弯绕动线（可上楼顶），不搭建第28轮的吊顶、
        // 梁架、灯带、10 段带碰撞衬墙、木地板覆层、点光与 6 块导览牌；恢复原始模型二层通路与楼顶可达性。
        sb.Append("；二层保持原始半开放结构（不新增 R28 吊顶/衬墙/木地板/导览牌/点光）");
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