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