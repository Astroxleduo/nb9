using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 模块化三层博物馆展台（运行时程序化生成，不依赖预制体/贴图，Neo3 友好）：
    /// 1) PedestalFoot：深色哑光踢脚底座（略宽，形成暗色接缝/落地感，兼作假接触阴影）；
    /// 2) PedestalBody：低饱和暖灰石材台身（比原纯黑圆柱稍亮、稍窄，形成收分轮廓）；
    /// 3) PedestalTrim：低饱黄铜细腰线（位于台身与展垫之间，勾出层次）；
    /// 4) PedestalTop：深墨绿绒布展垫（压暗顶部，避免浅灰圆面抢走青瓷/青铜主体）。
    /// 结构固定：所有展台尺寸由 radius / height 推导，铭牌、展品挂点、聚光灯仍按原半径与台面高度计算；
    /// 碰撞体合并为根节点一个 BoxCollider（与旧实现同尺寸 1.64r 见方），避免多碰撞体卡住 CharacterController。
    /// </summary>
    public static class ExhibitPedestalBuilder
    {
        public const float PadThickness = 0.035f;
        public const float TrimThickness = 0.018f;
        public const float TopSurfaceLift = 0.002f;

        /// <summary>创建三层展台并返回根节点（世界位置在 groundPos，朝向世界 Y 轴）。</summary>
        public static GameObject Build(Transform parent, Vector3 groundPos, float radius, float height, bool addColliders)
        {
            float r = Mathf.Max(0.24f, radius);
            float h = Mathf.Max(0.25f, height);
            float footH = Mathf.Clamp(h * 0.09f, 0.05f, 0.11f);
            float padH = PadThickness;
            float trimH = TrimThickness;
            float bodyH = Mathf.Max(0.05f, h - footH - padH - trimH);

            GameObject root = new GameObject("Pedestal");
            root.transform.SetParent(parent, false);
            root.transform.position = groundPos;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            // 1) 深色踢脚底座（兼作接缝/假接触阴影）
            float footY = footH * 0.5f;
            Transform foot = Layer(root.transform, "PedestalFoot", r * 1.045f, footH, footY,
                ExhibitStyle.PedestalDarkMat, true, true);

            // 2) 台身（收分圆柱，深暖灰石材）
            float bodyY = footH + bodyH * 0.5f;
            Transform body = Layer(root.transform, "PedestalBody", r * 0.955f, bodyH, bodyY,
                ExhibitStyle.PedestalMat, true, true);

            // 3) 黄铜细腰线（低饱金属，避免镜面反光）
            float trimY = footH + bodyH + trimH * 0.5f;
            Transform trim = Layer(root.transform, "PedestalTrim", r * 0.975f, trimH, trimY,
                ExhibitStyle.PedestalTrimMat, false, true);

            // 4) 深墨绿绒布展垫（略凸起于台面）
            float padY = footH + bodyH + trimH + padH * 0.5f + TopSurfaceLift;
            Transform pad = Layer(root.transform, "PedestalTop", r + 0.010f, padH, padY,
                ExhibitStyle.PlinthTopMat, true, true);

            // 轻量结构标记：便于后续变体/调试时按名称定位（不依赖外部引用）
            if (foot != null) foot.gameObject.name = "PedestalFoot";
            if (body != null) body.gameObject.name = "PedestalBody";
            if (trim != null) trim.gameObject.name = "PedestalTrim";
            if (pad != null) pad.gameObject.name = "PedestalTop";

            if (addColliders)
            {
                BoxCollider bc = root.AddComponent<BoxCollider>();
                bc.size = new Vector3(r * 1.64f, h, r * 1.64f);
                bc.center = new Vector3(0f, h * 0.5f, 0f);
            }
            return root;
        }

        static Transform Layer(Transform root, string name, float radius, float height, float localY, Material mat,
            bool castShadow, bool receiveShadow)
        {
            Transform t = ExhibitStyle.CreateCylinder(root, name, radius, Mathf.Max(0.008f, height),
                new Vector3(0f, localY, 0f), mat);
            MeshRenderer mr = t.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = castShadow
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = receiveShadow;
            }
            return t;
        }
    }
}