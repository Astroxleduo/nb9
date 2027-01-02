using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 单件展品的斜面铭牌（展签）：深色牌面 + 琥珀衬边 + 两行文字（名称 / 编号 · 年代 · 类型）。
    /// 运行时由 ExhibitManager 调用；编辑器固化吉金礼器厅固定展台时复用同一实现，保证两者外观完全一致。
    /// </summary>
    public static class ExhibitPlaqueBuilder
    {
        public static GameObject Build(Transform parent, Vector3 groundPos, float radius, float height,
            string displayName, string meta, float plaqueWidth, float plaqueTilt)
        {
            float plateW = Mathf.Min(Mathf.Max(plaqueWidth, 0.56f), radius * 2f);
            const float padX = 0.055f;
            const float padY = 0.042f;
            const float gap = 0.030f;
            float maxTextW = plateW - padX * 2f;

            // 先在未挂父节点时建文字并量尺寸（此时世界尺寸即本地尺寸）
            // TextMesh 量出来的高度含上下行距（约为字身高的 1.2 倍），下面都按“量得高度”设阈值
            TextMesh nameTm = ExhibitStyle.CreateText("PlaqueName", displayName, ExhibitStyle.TextMainColor,
                TextAnchor.MiddleCenter, TextAlignment.Center);
            const float baseCs = 0.05f;
            const float maxSingleNameH = 0.130f;   // 单行名量得高度上限（字身约 10–11 cm）
            const float minSingleNameH = 0.090f;   // 单行被宽度压到低于此值就折成两行
            const float maxTwoLineNameH = 0.260f;  // 两行名量得高度上限（每行字身约 10 cm）
            Vector2 single = ExhibitStyle.Measure(nameTm, baseCs);
            float singleK = Mathf.Min(maxTextW / single.x, maxSingleNameH / single.y);
            float singleH = single.y * singleK;

            Vector2 nameSize;
            if (singleH < minSingleNameH && displayName.Length >= 4)
            {
                nameTm.text = ExhibitStyle.SplitBalanced(displayName, true);
                nameSize = ExhibitStyle.Fit(nameTm, maxTextW, maxTwoLineNameH, baseCs);
            }
            else
            {
                nameTm.characterSize = baseCs * singleK;
                nameSize = single * singleK;
            }

            TextMesh metaTm = ExhibitStyle.CreateText("PlaqueMeta", meta, ExhibitStyle.TextAmberColor,
                TextAnchor.MiddleCenter, TextAlignment.Center);
            Vector2 metaSize = ExhibitStyle.Fit(metaTm, maxTextW, 0.066f, baseCs);

            float plateH = padY * 2f + nameSize.y + gap + metaSize.y;
            const float thickness = 0.024f;

            // 铭牌节点：绕 X 轴后仰 plaqueTilt 度，上沿搭在展台前缘、牌面向南下方倾斜（像讲台斜面）
            GameObject plaque = new GameObject("Plaque");
            plaque.transform.SetParent(parent, false);
            Transform pt = plaque.transform;

            float tiltDeg = Mathf.Clamp(plaqueTilt, 0f, 70f);
            float tilt = tiltDeg * Mathf.Deg2Rad;
            float topY = groundPos.y + height;
            float zFront = groundPos.z - radius - 0.012f;
            Vector3 c;
            c.x = groundPos.x;
            // 牌面整块挂在展台前方：上沿贴在展台前缘（不埋进展台体内，避免下半截被台身挡住）
            c.y = topY + 0.035f - (plateH * 0.5f) * Mathf.Cos(tilt) - (thickness * 0.5f) * Mathf.Sin(tilt);
            c.z = zFront - (plateH * 0.5f) * Mathf.Sin(tilt) + (thickness * 0.5f) * Mathf.Cos(tilt);
            pt.position = c;
            pt.rotation = Quaternion.Euler(tiltDeg, 0f, 0f); // 法线朝南并微微朝上，观众从入口一侧走来正好正读

            // 琥珀色衬边（略大一圈、稍靠后）+ 深色牌面
            ExhibitStyle.CreatePlate(pt, "Trim", plateW + 0.028f, plateH + 0.028f, 0.014f, ExhibitStyle.PlaqueTrimMat)
                .localPosition = new Vector3(0f, 0f, 0.012f);
            ExhibitStyle.CreatePlate(pt, "Face", plateW, plateH, thickness, ExhibitStyle.PlaqueBackMat)
                .localPosition = new Vector3(0f, 0f, 0.002f);

            // 文字贴在牌面前方（本地 -Z 是面向观众的一侧）
            float faceZ = -(thickness * 0.5f) - 0.006f;
            float nameY = padY + metaSize.y + gap + nameSize.y * 0.5f - plateH * 0.5f;
            ExhibitStyle.Attach(nameTm, pt, new Vector3(0f, nameY, faceZ));
            float metaY = padY + metaSize.y * 0.5f - plateH * 0.5f;
            ExhibitStyle.Attach(metaTm, pt, new Vector3(0f, metaY, faceZ));
            return plaque;
        }
    }
}
