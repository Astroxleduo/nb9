using System;
using System.Collections.Generic;
using System.Text;
using NB9.Exhibits;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 第27轮：四厅内部叙事空间原型 + 厅际衔接。
/// 河姆渡·民俗厅「干栏木构·曲巷」；越窑青瓷厅「龙窑窑室·错位拱券」；
/// 青铜银器厅「礼制门阙·四柱方亭」；明清竹刻厅「月洞门·竹影屏」；
/// 二层兽首厅「十二时辰盘·海晏堂殿门」；共享廊道三块厅际衔接牌。
/// 全部挂在 _HallPartitions 根下，常驻静态；只在非 Play 模式下随 BuildPartitions 重建。
/// </summary>
public static partial class MuseumHallPartitionBuilder
{
    static string BuildInteriorNarrativeLayout(Transform rt, HallCatalogResponse catalog, List<HallDto> southHalls, UpperHallConfig upper,
        float floorY, float height, float thickness, float minX, float maxX, float minZ, float maxZ, float northZ, CorridorConfig corridor,
        Material wallMat, Material frameMat, Material woodMat, Material signBackMat, Material beamMat, ref int textCount)
    {
        var sb = new StringBuilder();
        int startTexts = textCount;

        Material timberMat = GetOrCreateMat("M_HallPartition_HemuduTimber", new Color(0.22f, 0.13f, 0.075f, 1f), 0.16f, 0f);
        Material slatMat = GetOrCreateMat("M_HallPartition_HemuduSlat", new Color(0.36f, 0.24f, 0.13f, 1f), 0.20f, 0f);
        Material kilnBrick = GetOrCreateMat("M_HallPartition_KilnBrick", new Color(0.24f, 0.12f, 0.085f, 1f), 0.12f, 0f);
        Material kilnStone = GetOrCreateMat("M_HallPartition_KilnStone", new Color(0.38f, 0.32f, 0.25f, 1f), 0.18f, 0f);
        Material kilnGlow = GetOrCreateEmissiveMat("M_HallPartition_KilnGlow", new Color(1f, 0.62f, 0.30f, 1f), new Color(0.80f, 0.26f, 0.06f, 1f), 0.72f);
        Material bronzeFrame = GetOrCreateMat("M_HallPartition_BronzeFrame", new Color(0.16f, 0.12f, 0.08f, 1f), 0.38f, 0.45f);
        Material bronzeTrim = GetOrCreateMat("M_HallPartition_BronzeTrim", new Color(0.58f, 0.42f, 0.18f, 1f), 0.45f, 0.60f);
        Material bronzeGlow = GetOrCreateEmissiveMat("M_HallPartition_BronzeGlow", new Color(1f, 0.82f, 0.52f, 1f), new Color(0.62f, 0.36f, 0.12f, 1f), 1.0f);
        Material cinnabarMat = GetOrCreateMat("M_HallPartition_Cinnabar", new Color(0.34f, 0.08f, 0.05f, 1f), 0.22f, 0.05f);
        Material goldMat = GetOrCreateMat("M_HallPartition_PalaceGold", new Color(0.58f, 0.44f, 0.18f, 1f), 0.50f, 0.55f);
        Material plasterMat = GetOrCreateMat("M_HallPartition_MoonPlaster", new Color(0.52f, 0.50f, 0.44f, 1f), 0.24f, 0f);
        Material moonRingMat = GetOrCreateMat("M_HallPartition_MoonRing", new Color(0.17f, 0.17f, 0.18f, 1f), 0.28f, 0.05f);
        Material bambooMat = GetOrCreateMat("M_HallPartition_BambooGreen", new Color(0.18f, 0.27f, 0.12f, 1f), 0.34f, 0f);
        Material bambooNodeMat = GetOrCreateMat("M_HallPartition_BambooNode", new Color(0.40f, 0.42f, 0.22f, 1f), 0.36f, 0f);
        Material dialStone = GetOrCreateMat("M_HallPartition_DialStone", new Color(0.16f, 0.15f, 0.13f, 1f), 0.24f, 0.08f);
        Material dialGold = GetOrCreateMat("M_HallPartition_DialGold", new Color(0.56f, 0.44f, 0.20f, 1f), 0.48f, 0.52f);

        HallDto celadon = FindHall(catalog, "hall_celadon");
        HallDto hemudu = FindHall(catalog, "hall_hemudu_folk");
        HallDto bronze = FindHall(catalog, "hall_bronze_silver");
        HallDto bamboo = FindHall(catalog, "hall_bamboo");
        HallDto zodiac = FindHall(catalog, "hall_zodiac");

        if (hemudu != null && hemudu.bounds != null)
        {
            float x0 = hemudu.bounds.min_x + thickness * 0.5f;
            float x1 = hemudu.bounds.max_x - thickness * 0.5f;
            float zS = hemudu.bounds.min_z + thickness * 0.5f;
            float zN = northZ - thickness * 0.5f;
            float cx = (x0 + x1) * 0.5f;
            Material accent = AccentMat(hemudu);
            int made = BuildHemuduCurvedLane(rt, "Narr_Hemudu", x0, x1, zS, zN, cx, floorY, timberMat, slatMat, accent, signBackMat, ref textCount, out string labels);
            sb.Append("河姆渡·曲巷=").Append(made).Append("件[").Append(labels).Append("] ");
        }
        if (celadon != null && celadon.bounds != null)
        {
            float x0 = celadon.bounds.min_x + thickness * 0.5f;
            float x1 = celadon.bounds.max_x - thickness * 0.5f;
            Material accent = AccentMat(celadon);
            int made = BuildCeladonKilnArches(rt, "Narr_Celadon", x0, x1, floorY, kilnBrick, kilnStone, kilnGlow, accent, signBackMat, ref textCount);
            sb.Append("青瓷·龙窑拱券=").Append(made).Append("件 ");
        }
        if (bronze != null && bronze.bounds != null)
        {
            float x0 = bronze.bounds.min_x + thickness * 0.5f;
            float x1 = bronze.bounds.max_x - thickness * 0.5f;
            Material accent = AccentMat(bronze);
            int made = BuildBronzeRitualPavilion(rt, "Narr_Bronze", x0, x1, floorY, bronzeFrame, bronzeTrim, bronzeGlow, accent, signBackMat, ref textCount);
            sb.Append("青铜银器·门阙方亭=").Append(made).Append("件 ");
        }
        if (bamboo != null && bamboo.bounds != null)
        {
            float x0 = bamboo.bounds.min_x + thickness * 0.5f;
            float x1 = bamboo.bounds.max_x - thickness * 0.5f;
            Material accent = AccentMat(bamboo);
            int made = BuildBambooMoonGateScreens(rt, "Narr_Bamboo", x0, x1, floorY, plasterMat, moonRingMat, bambooMat, bambooNodeMat, woodMat, accent, signBackMat, ref textCount);
            sb.Append("竹刻·月洞竹影=").Append(made).Append("件 ");
        }
        if (upper != null && zodiac != null)
        {
            Material accent = AccentMat(zodiac);
            int made = BuildZodiacDialAndPalaceGate(rt, "Narr_Zodiac", upper, floorY, cinnabarMat, goldMat, dialStone, dialGold, bronzeGlow, accent, signBackMat, ref textCount);
            sb.Append("兽首·时辰盘殿门=").Append(made).Append("件 ");
        }
        if (corridor != null)
        {
            int boards = BuildCorridorLinkBoards(rt, "Narr_Link", northZ, thickness, floorY, bronzeTrim, signBackMat, ref textCount);
            sb.Append("廊道衔接牌=").Append(boards).Append("块 ");
        }
        sb.Append("新增文字=").Append(textCount - startTexts).Append("处");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ 河姆渡·民俗厅「干栏木构·曲巷」
    static int BuildHemuduCurvedLane(Transform rt, string p, float x0, float x1, float zS, float zN, float cx, float floorY,
        Material timber, Material slat, Material accent, Material back, ref int textCount, out string labels)
    {
        int made = 0;
        labels = "干栏门楼 / 曲巷屏A / 曲巷屏B";
        // 入口木门楼：立柱在柱列两侧避开既有清水柱(-4.5,-52.5)
        float zGate = -55.8f;
        float postL = cx - 2.05f, postR = cx + 2.05f;
        for (int i = 0; i < 2; i++)
        {
            float px = i == 0 ? postL : postR;
            AddWallBox(rt, p + "_Gate_Post" + i, new Vector3(px, floorY + 1.78f, zGate), new Vector3(0.30f, 3.56f, 0.30f), timber, true);
            AddWallBox(rt, p + "_Gate_Plinth" + i, new Vector3(px, floorY + 0.11f, zGate), new Vector3(0.46f, 0.22f, 0.46f), back, true);
            made += 2;
        }
        AddWallBox(rt, p + "_Gate_BeamMain", new Vector3(cx, floorY + 3.36f, zGate), new Vector3(5.15f, 0.24f, 0.36f), timber, false);
        AddWallBox(rt, p + "_Gate_BeamUpper", new Vector3(cx, floorY + 3.66f, zGate), new Vector3(5.55f, 0.17f, 0.48f), timber, false);
        AddWallBox(rt, p + "_Gate_BeamAccent", new Vector3(cx, floorY + 3.455f, zGate - 0.185f), new Vector3(4.55f, 0.035f, 0.02f), accent, false);
        AddWallBox(rt, p + "_Gate_Eave", new Vector3(cx, floorY + 3.79f, zGate), new Vector3(6.0f, 0.075f, 0.74f), timber, false);
        AddWallBox(rt, p + "_Gate_Ridge", new Vector3(cx, floorY + 3.91f, zGate), new Vector3(5.0f, 0.11f, 0.16f), accent, false);
        made += 5;
        AddTitlePlaque(rt, p + "_Gate_Plaque", new Vector3(cx, floorY + 3.02f, zGate - 0.215f), 0f, 1.86f, 0.46f, "干栏人家", accent, back, 0.255f, 0.36f, ref textCount);
        made++;

        // 曲巷屏 A（z=-37.8，贴西墙向东伸出 3.8m，留出 7.2m 中央通道；不再横挡中轴）
        made += BuildHemuduScreen(rt, p + "_ScreenA", "Narr_ScreenA", x0, x0 + 3.8f, -37.8f, floorY, 3.02f, timber, slat, accent, back,
            "CHAPTER · 干栏与稻作", "架木为巢 · 干栏木构", "河姆渡先民临水架木、以稻为食；穿行木构曲巷，一步一景，走近七千年前的聚落日常。", 15, ref textCount);
        // 曲巷屏 B（z=-24.3，贴东墙向西伸出 3.8m，留出 7.2m 中央通道；与屏 A 错位形成侧向曲巷）
        made += BuildHemuduScreen(rt, p + "_ScreenB", "Narr_ScreenB", x1 - 3.8f, x1, -24.3f, floorY, 3.02f, timber, slat, accent, back,
            "CHAPTER · 生活长卷", "曲巷深处 · 日常之器", "木屐与陶豆记录起居行止，千工床与万工轿承载婚嫁礼仪；一方水土的生活史，在转折中徐徐展开。", 15, ref textCount);
        return made;
    }

    static int BuildHemuduScreen(Transform rt, string name, string plaquePrefix, float xA, float xB, float z, float floorY, float hScreen,
        Material timber, Material slat, Material accent, Material back, string eyebrow, string title, string body, int wrapChars, ref int textCount)
    {
        int made = 0;
        float len = Mathf.Abs(xB - xA);
        float cx = (xA + xB) * 0.5f;
        float yMid = floorY + 0.16f + hScreen * 0.5f;
        // 实体背板（碰撞）+ 底部地栿 + 顶部压梁
        AddWallBox(rt, name + "_Back", new Vector3(cx, yMid, z), new Vector3(len, hScreen, 0.08f), timber, true);
        AddWallBox(rt, name + "_Base", new Vector3(cx, floorY + 0.15f, z), new Vector3(len + 0.16f, 0.30f, 0.20f), timber, false);
        AddWallBox(rt, name + "_Top", new Vector3(cx, floorY + 0.16f + hScreen + 0.09f, z), new Vector3(len + 0.22f, 0.18f, 0.26f), timber, false);
        AddWallBox(rt, name + "_Accent", new Vector3(cx, floorY + 0.16f + hScreen + 0.19f, z), new Vector3(len + 0.10f, 0.035f, 0.20f), accent, false);
        made += 4;
        // 端柱
        for (int e = 0; e < 2; e++)
        {
            float px = e == 0 ? Mathf.Min(xA, xB) : Mathf.Max(xA, xB);
            AddWallBox(rt, name + "_Post" + e, new Vector3(px, floorY + 1.72f, z), new Vector3(0.17f, 3.44f, 0.24f), timber, false);
            AddWallBox(rt, name + "_PostCap" + e, new Vector3(px, floorY + 3.49f, z), new Vector3(0.24f, 0.10f, 0.30f), accent, false);
            made += 2;
        }
        // 双面竖向木格栅（间距约 0.52m）
        int bars = Mathf.Max(2, Mathf.RoundToInt(len / 0.52f));
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < bars; i++)
            {
                float fx = Mathf.Lerp(Mathf.Min(xA, xB) + 0.22f, Mathf.Max(xA, xB) - 0.22f, bars == 1 ? 0.5f : i / (float)(bars - 1));
                AddWallBox(rt, name + "_Slat" + (side < 0 ? "S" : "N") + i,
                    new Vector3(fx, floorY + 0.16f + hScreen * 0.5f + 0.06f, z + side * 0.062f),
                    new Vector3(0.055f, hScreen - 0.26f, 0.045f), slat, false);
                made++;
            }
        }
        // 横向腰枋
        AddWallBox(rt, name + "_RailS", new Vector3(cx, floorY + 2.42f, z - 0.064f), new Vector3(len - 0.12f, 0.075f, 0.055f), accent, false);
        AddWallBox(rt, name + "_RailN", new Vector3(cx, floorY + 2.42f, z + 0.064f), new Vector3(len - 0.12f, 0.075f, 0.055f), accent, false);
        made += 2;
        AddNarrativePlaque(rt, plaquePrefix, new Vector3(cx, floorY + 1.55f, z - 0.125f), 0f, 2.05f, 0.92f, eyebrow, title, body, accent, back, wrapChars, ref textCount);
        made++;
        return made;
    }

    // ------------------------------------------------------------------ 越窑青瓷厅「龙窑窑室·错位拱券」
    static int BuildCeladonKilnArches(Transform rt, string p, float x0, float x1, float floorY,
        Material brick, Material stone, Material glow, Material accent, Material back, ref int textCount)
    {
        int made = 0;
        float height = 4.0f;
        float thickness = 0.34f;
        float a = 1.60f;
        float spring = 1.90f;
        float ringThick = 0.26f;
        float rOut = a + ringThick;
        float[] zs = { -53.6f, -45.6f, -36.8f, -28.0f };
        float[] shifts = { 0f, 0.8f, -0.9f, 0.5f };
        string[] eyebrows = { "LONGQUAN KILN · 壹", "LONGQUAN KILN · 贰", "LONGQUAN KILN · 叁", "LONGQUAN KILN · 肆" };
        string[] titles = { "入窑", "窑火", "出窑", "秘色" };
        string[] bodies = { "练泥成坯，装匣入窑。", "松柴烈焰，窑温渐升。", "火候既足，静待冷却。", "千峰翠色，青瓷大成。" };
        float cxHall = (x0 + x1) * 0.5f;

        for (int k = 0; k < zs.Length; k++)
        {
            float z = zs[k];
            float cx = cxHall + shifts[k];
            string n = p + "_Arch" + k;
            // 两侧砖墩（碰撞）
            float leftW = (cx - a) - x0;
            float rightW = x1 - (cx + a);
            if (leftW > 0.05f)
            {
                AddWallBox(rt, n + "_PierL", new Vector3(x0 + leftW * 0.5f, floorY + height * 0.5f, z), new Vector3(leftW, height, thickness), brick, true);
                AddWallBox(rt, n + "_PlinthL", new Vector3(x0 + leftW * 0.5f, floorY + 0.16f, z), new Vector3(leftW, 0.32f, thickness + 0.10f), stone, false);
                AddWallBox(rt, n + "_BandL", new Vector3(x0 + leftW * 0.5f, floorY + 1.10f, z - thickness * 0.5f - 0.012f), new Vector3(leftW - 0.24f, 0.075f, 0.02f), accent, false);
                AddWallBox(rt, n + "_VentFrameL", new Vector3(x0 + leftW * 0.5f, floorY + 0.72f, z - thickness * 0.5f - 0.012f), new Vector3(1.10f, 0.34f, 0.02f), back, false);
                AddWallBox(rt, n + "_VentGlowL", new Vector3(x0 + leftW * 0.5f, floorY + 0.72f, z - thickness * 0.5f - 0.026f), new Vector3(0.90f, 0.16f, 0.015f), glow, false);
                made += 5;
            }
            if (rightW > 0.05f)
            {
                AddWallBox(rt, n + "_PierR", new Vector3(x1 - rightW * 0.5f, floorY + height * 0.5f, z), new Vector3(rightW, height, thickness), brick, true);
                AddWallBox(rt, n + "_PlinthR", new Vector3(x1 - rightW * 0.5f, floorY + 0.16f, z), new Vector3(rightW, 0.32f, thickness + 0.10f), stone, false);
                AddWallBox(rt, n + "_BandR", new Vector3(x1 - rightW * 0.5f, floorY + 1.10f, z - thickness * 0.5f - 0.012f), new Vector3(rightW - 0.24f, 0.075f, 0.02f), accent, false);
                AddWallBox(rt, n + "_VentFrameR", new Vector3(x1 - rightW * 0.5f, floorY + 0.72f, z - thickness * 0.5f - 0.012f), new Vector3(1.10f, 0.34f, 0.02f), back, false);
                AddWallBox(rt, n + "_VentGlowR", new Vector3(x1 - rightW * 0.5f, floorY + 0.72f, z - thickness * 0.5f - 0.026f), new Vector3(0.90f, 0.16f, 0.015f), glow, false);
                made += 5;
            }
            // 拱肩填充：沿 x 分成 16 条竖片，从拱曲线（半径 a）铺到墙顶，无碰撞
            const int strips = 16;
            float sw = (2f * a) / strips;
            for (int i = 0; i < strips; i++)
            {
                float xs = -a + i * sw;
                float xe = xs + sw;
                float xEdge = Mathf.Abs(xs) > Mathf.Abs(xe) ? xs : xe;
                float yLow = spring + Mathf.Sqrt(Mathf.Max(0f, a * a - xEdge * xEdge));
                float hh = height - yLow;
                if (hh <= 0.03f) continue;
                AddWallBox(rt, n + "_Fill" + i, new Vector3(cx + (xs + xe) * 0.5f, floorY + yLow + hh * 0.5f, z), new Vector3(sw + 0.015f, hh, thickness - 0.015f), brick, false);
                made++;
            }
            // 拱券楔形砖（15 块，中心为拱心石），沿弧形旋转排列
            int vo = 15;
            float rMid = a + ringThick * 0.5f;
            float arcLen = rMid * Mathf.PI / vo + 0.035f;
            for (int i = 0; i < vo; i++)
            {
                float th = (i + 0.5f) * Mathf.PI / vo;
                float px = cx + rMid * Mathf.Cos(th);
                float py = floorY + spring + rMid * Mathf.Sin(th);
                bool keystone = Mathf.Abs(th - Mathf.PI * 0.5f) < 0.11f;
                GameObject v = AddWallBox(rt, n + "_Voussoir" + i, new Vector3(px, py, z),
                    new Vector3(arcLen, ringThick + 0.03f, thickness + 0.10f), keystone ? accent : stone, false);
                v.transform.rotation = Quaternion.Euler(0f, 0f, th * Mathf.Rad2Deg + 90f);
                made++;
            }
            // 门槛主题色带（不碰撞）
            ExhibitStyle.CreatePlate(rt, n + "_Threshold", 2.9f, 0.014f, 0.42f, accent).position = new Vector3(cx, floorY + 0.016f, z);
            made++;
            // 南面砖墩叙事牌：贴在左砖墩朝向入口的一侧
            float plW = Mathf.Min(1.55f, leftW - 0.35f);
            if (plW > 0.9f)
            {
                float plX = x0 + leftW * 0.5f;
                AddLabelPlaque(rt, n + "_Plaque", new Vector3(plX, floorY + 1.72f, z - thickness * 0.5f - 0.035f), 0f, plW, 0.86f,
                    eyebrows[k], titles[k], bodies[k], accent, back, ref textCount);
                made++;
            }
        }
        return made;
    }

    // ------------------------------------------------------------------ 青铜银器厅「礼制门阙·四柱方亭」
    static int BuildBronzeRitualPavilion(Transform rt, string p, float x0, float x1, float floorY,
        Material frame, Material trim, Material glow, Material accent, Material back, ref int textCount)
    {
        int made = 0;
        // 两道牌坊门：入口「第一进·青铜礼器」 / 出口「第二进·南宋银作」
        made += BuildBronzeGate(rt, p + "_Gate1", 1.25f, 9.75f, -54.0f, floorY, "第一进 · 青铜礼器", frame, trim, glow, accent, back, ref textCount);
        made += BuildBronzeGate(rt, p + "_Gate2", 1.25f, 9.75f, -24.7f, floorY, "第二进 · 南宋银作", frame, trim, glow, accent, back, ref textCount);

        // 中央四柱方亭（井字梁 + 悬匾 + 吊灯 + 地面十字嵌线）
        float cx = 5.5f, cz = -38.0f, hs = 1.7f;
        for (int i = 0; i < 4; i++)
        {
            float px = cx + ((i & 1) == 0 ? -hs : hs);
            float pz = cz + ((i & 2) == 0 ? -hs : hs);
            AddWallBox(rt, p + "_Pav_Post" + i, new Vector3(px, floorY + 1.76f, pz), new Vector3(0.28f, 3.52f, 0.28f), frame, true);
            AddWallBox(rt, p + "_Pav_Base" + i, new Vector3(px, floorY + 0.11f, pz), new Vector3(0.44f, 0.22f, 0.44f), back, false);
            AddWallBox(rt, p + "_Pav_Cap" + i, new Vector3(px, floorY + 3.56f, pz), new Vector3(0.44f, 0.14f, 0.44f), trim, false);
            AddWallBox(rt, p + "_Pav_BandLo" + i, new Vector3(px, floorY + 1.10f, pz + 0.146f), new Vector3(0.30f, 0.06f, 0.015f), trim, false);
            AddWallBox(rt, p + "_Pav_BandHi" + i, new Vector3(px, floorY + 2.40f, pz + 0.146f), new Vector3(0.30f, 0.06f, 0.015f), trim, false);
            made += 5;
        }
        // 周边枋梁
        for (int s = -1; s <= 1; s += 2)
        {
            AddWallBox(rt, p + "_Pav_BeamX" + (s < 0 ? "S" : "N"), new Vector3(cx, floorY + 3.36f, cz + s * hs), new Vector3(hs * 2f + 0.46f, 0.24f, 0.24f), frame, false);
            AddWallBox(rt, p + "_Pav_BeamZ" + (s < 0 ? "W" : "E"), new Vector3(cx + s * hs, floorY + 3.36f, cz), new Vector3(0.24f, 0.24f, hs * 2f + 0.46f), frame, false);
            made += 2;
        }
        // 井字内梁（两纵两横）
        for (int s = -1; s <= 1; s += 2)
        {
            AddWallBox(rt, p + "_Pav_GridX" + (s < 0 ? "A" : "B"), new Vector3(cx, floorY + 3.49f, cz + s * 0.56f), new Vector3(hs * 2f + 0.18f, 0.15f, 0.13f), trim, false);
            AddWallBox(rt, p + "_Pav_GridZ" + (s < 0 ? "A" : "B"), new Vector3(cx + s * 0.56f, floorY + 3.49f, cz), new Vector3(0.13f, 0.15f, hs * 2f + 0.18f), trim, false);
            made += 2;
        }
        // 亭心吊灯
        AddWallBox(rt, p + "_Pav_LampRod", new Vector3(cx, floorY + 3.32f, cz), new Vector3(0.03f, 0.28f, 0.03f), frame, false);
        ExhibitStyle.CreateCylinder(rt, p + "_Pav_Lamp", 0.14f, 0.34f, new Vector3(cx, floorY + 2.99f, cz), glow);
        ExhibitStyle.CreateCylinder(rt, p + "_Pav_LampCap", 0.17f, 0.045f, new Vector3(cx, floorY + 3.185f, cz), trim);
        ExhibitStyle.CreateCylinder(rt, p + "_Pav_LampFoot", 0.09f, 0.05f, new Vector3(cx, floorY + 2.80f, cz), trim);
        made += 4;
        // 南侧悬匾「礼器·银作」
        AddTitlePlaque(rt, p + "_Pav_PlaqueS", new Vector3(cx, floorY + 2.94f, cz - hs - 0.15f), 0f, 2.15f, 0.50f, "礼器 · 银作", trim, back, 0.25f, 0.38f, ref textCount);
        // 北侧背匾（同文，供返回时观看）
        AddTitlePlaque(rt, p + "_Pav_PlaqueN", new Vector3(cx, floorY + 2.94f, cz + hs + 0.15f), 180f, 2.15f, 0.50f, "礼器 · 银作", trim, back, 0.25f, 0.38f, ref textCount);
        made += 2;
        // 地面十字嵌线 + 方框（无碰撞）
        float iy = floorY + 0.012f;
        AddWallBox(rt, p + "_Pav_InlayX", new Vector3(cx, iy, cz), new Vector3(hs * 2f + 0.3f, 0.010f, 0.055f), trim, false);
        AddWallBox(rt, p + "_Pav_InlayZ", new Vector3(cx, iy, cz), new Vector3(0.055f, 0.010f, hs * 2f + 0.3f), trim, false);
        for (int s = -1; s <= 1; s += 2)
        {
            AddWallBox(rt, p + "_Pav_FrameX" + (s < 0 ? "S" : "N"), new Vector3(cx, iy, cz + s * hs), new Vector3(hs * 2f + 0.30f, 0.010f, 0.045f), accent, false);
            AddWallBox(rt, p + "_Pav_FrameZ" + (s < 0 ? "W" : "E"), new Vector3(cx + s * hs, iy, cz), new Vector3(0.045f, 0.010f, hs * 2f + 0.30f), accent, false);
            made += 2;
        }
        made += 2;
        return made;
    }

    static int BuildBronzeGate(Transform rt, string name, float postL, float postR, float z, float floorY, string title,
        Material frame, Material trim, Material glow, Material accent, Material back, ref int textCount)
    {
        int made = 0;
        float cx = (postL + postR) * 0.5f;
        float span = postR - postL;
        for (int i = 0; i < 2; i++)
        {
            float px = i == 0 ? postL : postR;
            AddWallBox(rt, name + "_Post" + i, new Vector3(px, floorY + 1.83f, z), new Vector3(0.34f, 3.66f, 0.34f), frame, true);
            AddWallBox(rt, name + "_Base" + i, new Vector3(px, floorY + 0.11f, z), new Vector3(0.52f, 0.22f, 0.52f), back, true);
            AddWallBox(rt, name + "_Cap" + i, new Vector3(px, floorY + 3.74f, z), new Vector3(0.46f, 0.14f, 0.46f), trim, false);
            AddWallBox(rt, name + "_Bracket" + i, new Vector3(px + (i == 0 ? 0.36f : -0.36f), floorY + 3.17f, z), new Vector3(0.46f, 0.16f, 0.26f), trim, false);
            made += 4;
        }
        AddWallBox(rt, name + "_BeamMain", new Vector3(cx, floorY + 3.44f, z), new Vector3(span + 1.04f, 0.26f, 0.34f), frame, false);
        AddWallBox(rt, name + "_BeamUpper", new Vector3(cx, floorY + 3.80f, z), new Vector3(span + 1.34f, 0.18f, 0.46f), frame, false);
        AddWallBox(rt, name + "_BeamTrim", new Vector3(cx, floorY + 3.44f, z - 0.178f), new Vector3(span + 0.55f, 0.04f, 0.02f), trim, false);
        AddWallBox(rt, name + "_Eave", new Vector3(cx, floorY + 3.94f, z), new Vector3(span + 1.6f, 0.085f, 0.62f), frame, false);
        AddWallBox(rt, name + "_EaveTrim", new Vector3(cx, floorY + 3.99f, z), new Vector3(span + 1.1f, 0.035f, 0.24f), trim, false);
        made += 5;
        AddTitlePlaque(rt, name + "_Plaque", new Vector3(cx, floorY + 3.04f, z - 0.22f), 0f, 3.0f, 0.56f, title, trim, back, 0.25f, 0.42f, ref textCount);
        made++;
        // 左右宫灯
        for (int s = -1; s <= 1; s += 2)
        {
            float lx = cx + s * (span * 0.5f - 1.25f);
            AddWallBox(rt, name + "_LanternRod" + (s < 0 ? "L" : "R"), new Vector3(lx, floorY + 3.08f, z), new Vector3(0.028f, 0.46f, 0.028f), frame, false);
            ExhibitStyle.CreateCylinder(rt, name + "_Lantern" + (s < 0 ? "L" : "R"), 0.125f, 0.30f, new Vector3(lx, floorY + 2.72f, z), glow);
            ExhibitStyle.CreateCylinder(rt, name + "_LanternCap" + (s < 0 ? "L" : "R"), 0.155f, 0.045f, new Vector3(lx, floorY + 2.895f, z), trim);
            made += 3;
        }
        return made;
    }

    // ------------------------------------------------------------------ 明清竹刻厅「月洞门·竹影屏」
    static int BuildBambooMoonGateScreens(Transform rt, string p, float x0, float x1, float floorY,
        Material plaster, Material moonRing, Material bamboo, Material node, Material wood, Material accent, Material back, ref int textCount)
    {
        int made = 0;
        float cx = (x0 + x1) * 0.5f;
        made += BuildMoonGateWall(rt, p + "_Gate0", x0, x1, cx, -52.4f, floorY, plaster, moonRing, accent, back, "月洞门 · 竹影入境", ref textCount);
        made += BuildMoonGateWall(rt, p + "_Gate1", x0, x1, cx, -24.3f, floorY, plaster, moonRing, accent, back, "月洞门 · 竹风送客", ref textCount);

        // 西侧竹影屏（z=-40.0，自西墙伸至 x=15.2）与东侧竹影屏（z=-34.2，自 x=17.8 伸至东墙）
        made += BuildBambooScreen(rt, p + "_ScreenW", "Narr_BambooScreenW", x0, 15.2f, -40.0f, floorY, bamboo, node, wood, accent, back,
            "竹影屏 · 一", "疏影横斜", "以竹为屏、隔而不断；光影穿过竹节，引你在转折中放慢脚步，转入另一重庭院。", ref textCount);
        made += BuildBambooScreen(rt, p + "_ScreenE", "Narr_BambooScreenE", 17.8f, x1, -34.2f, floorY, bamboo, node, wood, accent, back,
            "竹影屏 · 二", "竹刻春秋", "刀锋在竹筠上行走，山水、人物与书法次第显现；一屏之隔，是匠人与自然的长谈。", ref textCount);
        return made;
    }

    static int BuildMoonGateWall(Transform rt, string name, float x0, float x1, float cx, float z, float floorY,
        Material plaster, Material ring, Material accent, Material back, string plaqueTitle, ref int textCount)
    {
        int made = 0;
        float wallH = 3.6f;
        float wallT = 0.26f;
        float centerH = 1.35f;
        float holeR = 1.28f;
        float ringR = 1.55f;
        // 1) 粉墙填充：水平条带，圆形范围留空（无碰撞）
        int rows = 18;
        float stripH = wallH / rows;
        for (int r = 0; r < rows; r++)
        {
            float cy = (r + 0.5f) * stripH;
            float dy = cy - centerH;
            float gap = Mathf.Abs(dy) < ringR ? Mathf.Sqrt(ringR * ringR - dy * dy) : 0f;
            float lw = (cx - gap) - x0;
            if (lw > 0.05f)
            {
                AddWallBox(rt, name + "_FillL" + r, new Vector3(x0 + lw * 0.5f, floorY + cy, z), new Vector3(lw, stripH + 0.008f, wallT), plaster, false);
                made++;
            }
            float rw = x1 - (cx + gap);
            if (rw > 0.05f)
            {
                AddWallBox(rt, name + "_FillR" + r, new Vector3(x1 - rw * 0.5f, floorY + cy, z), new Vector3(rw, stripH + 0.008f, wallT), plaster, false);
                made++;
            }
        }
        // 2) 圆形月洞门环：24 段旋转盒体（带碰撞）
        int segs = 24;
        float rMid = (holeR + ringR) * 0.5f;
        float arcLen = rMid * 2f * Mathf.PI / segs + 0.02f;
        float radial = (ringR - holeR) + 0.035f;
        for (int i = 0; i < segs; i++)
        {
            float th = i * 2f * Mathf.PI / segs;
            float px = cx + rMid * Mathf.Cos(th);
            float py = floorY + centerH + rMid * Mathf.Sin(th);
            GameObject s = AddWallBox(rt, name + "_Ring" + i, new Vector3(px, py, z),
                new Vector3(arcLen, radial, wallT + 0.10f), ring, true);
            s.transform.rotation = Quaternion.Euler(0f, 0f, th * Mathf.Rad2Deg + 90f);
            made++;
        }
        // 3) 碰撞体（外侧两段整墙 + 门洞上方），中间月洞由圆环碰撞收口
        float sideL = (cx - ringR) - x0;
        if (sideL > 0.05f) { AddColliderOnly(rt, name + "_ColL", new Vector3(x0 + sideL * 0.5f, floorY + wallH * 0.5f, z), new Vector3(sideL, wallH, wallT + 0.06f)); made++; }
        float sideR = x1 - (cx + ringR);
        if (sideR > 0.05f) { AddColliderOnly(rt, name + "_ColR", new Vector3(x1 - sideR * 0.5f, floorY + wallH * 0.5f, z), new Vector3(sideR, wallH, wallT + 0.06f)); made++; }
        float topY = centerH + ringR;
        if (wallH - topY > 0.05f) { AddColliderOnly(rt, name + "_ColTop", new Vector3(cx, floorY + (topY + wallH) * 0.5f, z), new Vector3(ringR * 2f, wallH - topY, wallT + 0.06f)); made++; }
        // 4) 墙裙、压顶瓦与题字
        for (int s = -1; s <= 1; s += 2)
        {
            float segX0 = s < 0 ? x0 : cx + ringR;
            float segX1 = s < 0 ? cx - ringR : x1;
            if (segX1 - segX0 > 0.15f)
            {
                AddWallBox(rt, name + "_Skirt" + (s < 0 ? "L" : "R"), new Vector3((segX0 + segX1) * 0.5f, floorY + 0.11f, z), new Vector3(segX1 - segX0, 0.22f, wallT + 0.06f), ring, false);
                made++;
            }
        }
        AddWallBox(rt, name + "_Coping", new Vector3((x0 + x1) * 0.5f, floorY + wallH + 0.06f, z), new Vector3(x1 - x0, 0.12f, wallT + 0.24f), ring, false);
        AddWallBox(rt, name + "_Ridge", new Vector3((x0 + x1) * 0.5f, floorY + wallH + 0.17f, z), new Vector3(x1 - x0 - 0.3f, 0.10f, 0.20f), accent, false);
        made += 2;
        AddTitlePlaque(rt, name + "_Plaque", new Vector3(cx, floorY + 3.24f, z - wallT * 0.5f - 0.035f), 0f, 2.35f, 0.40f, plaqueTitle, accent, back, 0.22f, 0.30f, ref textCount);
        made++;
        return made;
    }

    static int BuildBambooScreen(Transform rt, string name, string plaquePrefix, float xA, float xB, float z, float floorY,
        Material bamboo, Material node, Material wood, Material accent, Material back, string eyebrow, string title, string body, ref int textCount)
    {
        int made = 0;
        float len = Mathf.Abs(xB - xA);
        float cx = (xA + xB) * 0.5f;
        float xMin = Mathf.Min(xA, xB), xMax = Mathf.Max(xA, xB);
        // 端柱、上下横档、矮裙板
        for (int e = 0; e < 2; e++)
        {
            float px = e == 0 ? xMin : xMax;
            AddWallBox(rt, name + "_Post" + e, new Vector3(px, floorY + 1.60f, z), new Vector3(0.14f, 3.20f, 0.20f), wood, false);
            AddWallBox(rt, name + "_PostCap" + e, new Vector3(px, floorY + 3.24f, z), new Vector3(0.20f, 0.09f, 0.26f), accent, false);
            made += 2;
        }
        AddWallBox(rt, name + "_RailTop", new Vector3(cx, floorY + 3.04f, z), new Vector3(len, 0.12f, 0.18f), wood, false);
        AddWallBox(rt, name + "_RailMid", new Vector3(cx, floorY + 1.78f, z), new Vector3(len - 0.12f, 0.07f, 0.10f), node, false);
        AddWallBox(rt, name + "_Dado", new Vector3(cx, floorY + 0.38f, z), new Vector3(len, 0.56f, 0.08f), wood, false);
        AddWallBox(rt, name + "_Base", new Vector3(cx, floorY + 0.09f, z), new Vector3(len + 0.10f, 0.18f, 0.18f), wood, false);
        made += 4;
        // 不可见碰撞薄墙
        AddColliderOnly(rt, name + "_Col", new Vector3(cx, floorY + 1.60f, z), new Vector3(len + 0.10f, 3.20f, 0.20f));
        made++;
        // 双排交错竹竿
        int poles = Mathf.Max(3, Mathf.RoundToInt(len / 0.24f));
        for (int i = 0; i < poles; i++)
        {
            float fx = Mathf.Lerp(xMin + 0.14f, xMax - 0.14f, i / (float)(poles - 1));
            bool front = (i % 2 == 0);
            float h = 2.44f + ((i * 37) % 5) * 0.018f;
            float yBase = floorY + 0.64f;
            AddWallBox(rt, name + "_Pole" + i, new Vector3(fx, yBase + h * 0.5f, z + (front ? -0.038f : 0.038f)),
                new Vector3(0.05f, h, 0.05f), (i % 4 == 0) ? node : bamboo, false);
            if (i % 4 == 0)
            {
                // 竹节环
                AddWallBox(rt, name + "_Joint" + i + "a", new Vector3(fx, yBase + 0.78f, z + (front ? -0.038f : 0.038f)), new Vector3(0.075f, 0.03f, 0.075f), node, false);
                AddWallBox(rt, name + "_Joint" + i + "b", new Vector3(fx, yBase + 1.62f, z + (front ? -0.038f : 0.038f)), new Vector3(0.075f, 0.03f, 0.075f), node, false);
                made += 2;
            }
            made++;
        }
        AddNarrativePlaque(rt, plaquePrefix, new Vector3(cx, floorY + 1.56f, z - 0.135f), 0f, 2.0f, 0.90f, eyebrow, title, body, accent, back, 14, ref textCount);
        made++;
        return made;
    }

    // ------------------------------------------------------------------ 二层圆明园兽首厅「十二时辰盘·海晏堂殿门」
    static int BuildZodiacDialAndPalaceGate(Transform rt, string p, UpperHallConfig upper, float floorY,
        Material cinnabar, Material gold, Material dialStone, Material dialGold, Material glow, Material accent, Material back, ref int textCount)
    {
        int made = 0;
        float f2 = upper.floor_y;
        // 1) 海晏堂殿门（南端 z=-54.2，朝北面向展厅）
        float gz = -54.2f;
        float gx0 = 12.2f, gx1 = 18.6f;
        float gcx = (gx0 + gx1) * 0.5f;
        for (int i = 0; i < 2; i++)
        {
            float px = i == 0 ? gx0 : gx1;
            AddWallBox(rt, p + "_Gate_Col" + i, new Vector3(px, f2 + 2.10f, gz), new Vector3(0.34f, 4.20f, 0.34f), cinnabar, true);
            AddWallBox(rt, p + "_Gate_Base" + i, new Vector3(px, f2 + 0.13f, gz), new Vector3(0.54f, 0.26f, 0.54f), dialStone, false);
            AddWallBox(rt, p + "_Gate_Cap" + i, new Vector3(px, f2 + 4.27f, gz), new Vector3(0.50f, 0.18f, 0.50f), gold, false);
            AddWallBox(rt, p + "_Gate_ColBand" + i, new Vector3(px, f2 + 1.05f, gz + 0.176f), new Vector3(0.38f, 0.08f, 0.02f), gold, false);
            made += 4;
        }
        AddWallBox(rt, p + "_Gate_BeamLow", new Vector3(gcx, f2 + 3.53f, gz), new Vector3(7.6f, 0.22f, 0.30f), cinnabar, false);
        AddWallBox(rt, p + "_Gate_BeamHigh", new Vector3(gcx, f2 + 3.90f, gz), new Vector3(8.0f, 0.20f, 0.40f), cinnabar, false);
        AddWallBox(rt, p + "_Gate_BeamTrim", new Vector3(gcx, f2 + 3.53f, gz + 0.158f), new Vector3(7.2f, 0.045f, 0.02f), gold, false);
        AddWallBox(rt, p + "_Gate_Eave", new Vector3(gcx, f2 + 4.06f, gz), new Vector3(8.5f, 0.10f, 0.62f), dialStone, false);
        AddWallBox(rt, p + "_Gate_EaveTrim", new Vector3(gcx, f2 + 4.12f, gz), new Vector3(8.0f, 0.035f, 0.22f), gold, false);
        made += 5;
        // 北面悬匾（父节点 yaw=180，从北侧 +Z 阅读）
        AddTitlePlaque(rt, p + "_Gate_Plaque", new Vector3(gcx, f2 + 3.09f, gz + 0.23f), 180f, 3.1f, 0.58f, "海晏堂 · 十二时辰", gold, back, 0.235f, 0.44f, ref textCount);
        made++;
        // 宫灯两盏
        for (int s = -1; s <= 1; s += 2)
        {
            float lx = gcx + s * 2.2f;
            AddWallBox(rt, p + "_Gate_LampRod" + (s < 0 ? "L" : "R"), new Vector3(lx, f2 + 3.20f, gz), new Vector3(0.028f, 0.44f, 0.028f), gold, false);
            ExhibitStyle.CreateCylinder(rt, p + "_Gate_Lamp" + (s < 0 ? "L" : "R"), 0.13f, 0.34f, new Vector3(lx, f2 + 2.83f, gz), glow);
            ExhibitStyle.CreateCylinder(rt, p + "_Gate_LampCap" + (s < 0 ? "L" : "R"), 0.16f, 0.045f, new Vector3(lx, f2 + 3.02f, gz), gold);
            made += 3;
        }

        // 2) 十二时辰盘（中心 15.4, -39.2，位于两列兽首之间）
        float dx = 15.4f, dz = -39.2f;
        ExhibitStyle.CreateCylinder(rt, p + "_Dial_Disc", 2.25f, 0.022f, new Vector3(dx, f2 + 0.013f, dz), dialStone);
        ExhibitStyle.CreateCylinder(rt, p + "_Dial_InnerDisc", 1.22f, 0.010f, new Vector3(dx, f2 + 0.027f, dz), dialGold);
        made += 2;
        // 外圈 12 主刻度 + 24 细刻度（贴地无碰撞）
        for (int i = 0; i < 24; i++)
        {
            float deg = i * 15f;
            float rad = deg * Mathf.Deg2Rad;
            bool major = (i % 2 == 0);
            float rr = major ? 2.06f : 2.10f;
            float px = dx + rr * Mathf.Sin(rad);
            float pz = dz + rr * Mathf.Cos(rad);
            GameObject tick = AddWallBox(rt, p + "_Dial_Tick" + i, new Vector3(px, f2 + 0.032f, pz),
                new Vector3(major ? 0.085f : 0.045f, 0.008f, major ? 0.34f : 0.20f), major ? gold : dialGold, false);
            tick.transform.rotation = Quaternion.Euler(0f, deg, 0f);
            made++;
        }
        // 12 地支字贴于盘面（平放朝上，自南向北阅读）
        string[] branches = { "子", "丑", "寅", "卯", "辰", "巳", "午", "未", "申", "酉", "戌", "亥" };
        for (int i = 0; i < 12; i++)
        {
            float deg = i * 30f;
            float rad = deg * Mathf.Deg2Rad;
            float px = dx + 1.62f * Mathf.Sin(rad);
            float pz = dz + 1.62f * Mathf.Cos(rad);
            GameObject ch = new GameObject(p + "_Dial_Char" + i);
            ch.transform.SetParent(rt, false);
            ch.transform.position = new Vector3(px, f2 + 0.03f, pz);
            ch.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            TextMesh tm = ExhibitStyle.CreateText("Text", branches[i], new Color(0.96f, 0.84f, 0.55f, 1f), TextAnchor.MiddleCenter, TextAlignment.Center);
            ExhibitStyle.Fit(tm, 0.28f, 0.28f);
            ExhibitStyle.Attach(tm, ch.transform, Vector3.zero);
            textCount++;
            made++;
        }
        // 中心晷针（小基座带碰撞 + 倾斜铜针）
        AddWallBox(rt, p + "_Dial_GnomonBase", new Vector3(dx, f2 + 0.13f, dz), new Vector3(0.42f, 0.26f, 0.42f), dialStone, true);
        GameObject gnomon = new GameObject(p + "_Dial_Gnomon");
        gnomon.transform.SetParent(rt, false);
        gnomon.transform.position = new Vector3(dx, f2 + 0.26f, dz);
        gnomon.transform.rotation = Quaternion.Euler(-24f, 0f, 0f);
        ExhibitStyle.CreateCylinder(gnomon.transform, "Rod", 0.065f, 1.32f, new Vector3(0f, 0.64f, 0f), dialGold);
        ExhibitStyle.CreateCylinder(gnomon.transform, "BaseCap", 0.11f, 0.07f, new Vector3(0f, 0.035f, 0f), gold);
        made += 3;
        return made;
    }

    // ------------------------------------------------------------------ 共享廊道厅际衔接牌（北墙朝向廊道一面）
    static int BuildCorridorLinkBoards(Transform rt, string p, float northZ, float thickness, float floorY, Material accent, Material back, ref int textCount)
    {
        float zFace = northZ + thickness * 0.5f + 0.035f;
        float[] xs = { -11f, 0f, 11f };
        string[] eyebrows = { "厅际衔接 · 壹", "厅际衔接 · 贰", "厅际衔接 · 叁" };
        string[] titles = { "从窑火到聚落", "从日常到礼制", "从金银到竹木" };
        string[] bodies =
        {
            "秘色青瓷顺水远行；溯江而上，河姆渡的先民已在姚江畔架木为巢、饭稻羹鱼。",
            "木屐陶豆是日常的温暖；青铜与银器把日常升为礼制，铸成钟鼎与器用。",
            "金银的华光渐收，竹木的清雅登场：明清匠人以刀代笔，在竹上刻下文人风骨。"
        };
        int made = 0;
        for (int i = 0; i < xs.Length; i++)
        {
            AddNarrativePlaque(rt, p + "_" + i, new Vector3(xs[i], floorY + 2.06f, zFace), 180f, 3.15f, 1.30f,
                eyebrows[i], titles[i], bodies[i], accent, back, 19, ref textCount);
            made++;
        }
        return made;
    }

    // ------------------------------------------------------------------ 通用牌匾 / 叙事牌 / 碰撞盒
    static void AddTitlePlaque(Transform rt, string name, Vector3 pos, float yaw, float w, float h, string title,
        Material accent, Material back, float fontH, float plateDepth, ref int textCount)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(rt, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        Transform t = go.transform;
        ExhibitStyle.CreatePlate(t, "Back", w, h, plateDepth, back);
        ExhibitStyle.CreatePlate(t, "TrimTop", w, 0.035f, 0.02f, accent).localPosition = new Vector3(0f, h * 0.5f - 0.035f, -plateDepth * 0.5f - 0.01f);
        ExhibitStyle.CreatePlate(t, "TrimBottom", w, 0.035f, 0.02f, accent).localPosition = new Vector3(0f, -h * 0.5f + 0.035f, -plateDepth * 0.5f - 0.01f);
        ExhibitStyle.CreatePlate(t, "TrimL", 0.035f, h - 0.07f, 0.02f, accent).localPosition = new Vector3(-w * 0.5f + 0.035f, 0f, -plateDepth * 0.5f - 0.01f);
        ExhibitStyle.CreatePlate(t, "TrimR", 0.035f, h - 0.07f, 0.02f, accent).localPosition = new Vector3(w * 0.5f - 0.035f, 0f, -plateDepth * 0.5f - 0.01f);
        TextMesh tm = ExhibitStyle.CreateText("Title", title, ExhibitStyle.TextMainColor, TextAnchor.MiddleCenter, TextAlignment.Center);
        ExhibitStyle.Fit(tm, w - 0.24f, fontH);
        ExhibitStyle.Attach(tm, t, new Vector3(0f, 0f, -plateDepth * 0.5f - 0.022f));
        textCount++;
    }

    static void AddLabelPlaque(Transform rt, string name, Vector3 pos, float yaw, float w, float h,
        string eyebrow, string title, string body, Material accent, Material back, ref int textCount)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(rt, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        Transform t = go.transform;
        ExhibitStyle.CreatePlate(t, "Back", w, h, 0.055f, back);
        ExhibitStyle.CreatePlate(t, "TrimL", 0.055f, h - 0.05f, 0.02f, accent).localPosition = new Vector3(-w * 0.5f + 0.05f, 0f, -0.04f);
        float tx = -w * 0.5f + 0.16f;
        float tw = w - 0.28f;
        TextMesh ey = ExhibitStyle.CreateText("Eyebrow", eyebrow, ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
        ExhibitStyle.Fit(ey, tw, 0.075f);
        ExhibitStyle.Attach(ey, t, new Vector3(tx, h * 0.30f, -0.045f));
        TextMesh tt = ExhibitStyle.CreateText("Title", title, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
        ExhibitStyle.Fit(tt, tw, 0.23f);
        ExhibitStyle.Attach(tt, t, new Vector3(tx, h * 0.07f, -0.045f));
        TextMesh bd = ExhibitStyle.CreateText("Body", NB9.Exhibits.HallSignage.WrapText(body, 11), ExhibitStyle.TextDimColor, TextAnchor.UpperLeft, TextAlignment.Left);
        bd.lineSpacing = 1.18f;
        ExhibitStyle.Fit(bd, tw, h * 0.34f);
        ExhibitStyle.Attach(bd, t, new Vector3(tx, -h * 0.11f, -0.045f));
        textCount += 3;
    }

    static void AddNarrativePlaque(Transform rt, string name, Vector3 pos, float yaw, float w, float h,
        string eyebrow, string title, string body, Material accent, Material back, int wrapChars, ref int textCount)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(rt, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        Transform t = go.transform;
        ExhibitStyle.CreatePlate(t, "Back", w, h, 0.055f, back);
        ExhibitStyle.CreatePlate(t, "TrimL", 0.055f, h - 0.06f, 0.02f, accent).localPosition = new Vector3(-w * 0.5f + 0.055f, 0f, -0.04f);
        ExhibitStyle.CreatePlate(t, "TrimTop", w - 0.08f, 0.028f, 0.02f, accent).localPosition = new Vector3(0f, h * 0.5f - 0.04f, -0.04f);
        float tx = -w * 0.5f + 0.17f;
        float tw = w - 0.30f;
        TextMesh ey = ExhibitStyle.CreateText("Eyebrow", eyebrow, ExhibitStyle.TextAmberColor, TextAnchor.MiddleLeft, TextAlignment.Left);
        ExhibitStyle.Fit(ey, tw, 0.075f);
        ExhibitStyle.Attach(ey, t, new Vector3(tx, h * 0.31f, -0.046f));
        TextMesh tt = ExhibitStyle.CreateText("Title", title, ExhibitStyle.TextMainColor, TextAnchor.MiddleLeft, TextAlignment.Left);
        ExhibitStyle.Fit(tt, tw, 0.21f);
        ExhibitStyle.Attach(tt, t, new Vector3(tx, h * 0.13f, -0.046f));
        TextMesh bd = ExhibitStyle.CreateText("Body", NB9.Exhibits.HallSignage.WrapText(body, Mathf.Max(8, wrapChars)), ExhibitStyle.TextDimColor, TextAnchor.UpperLeft, TextAlignment.Left);
        bd.lineSpacing = 1.18f;
        ExhibitStyle.Fit(bd, tw, h * 0.42f);
        ExhibitStyle.Attach(bd, t, new Vector3(tx, -h * 0.08f, -0.046f));
        textCount += 3;
    }

    static GameObject AddColliderOnly(Transform parent, string name, Vector3 center, Vector3 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.localScale = size;
        go.AddComponent<BoxCollider>();
        return go;
    }
}