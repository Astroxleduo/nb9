using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 场景固化的固定展台/铭牌外壳（目前用于二层吉金礼器厅 6 件固定展品）。
    /// 展台与铭牌作为场景静态件常驻 _Halls/Hall_&lt;id&gt;/FixedExhibitShells/ExhibitShell_&lt;exhibitId&gt;，
    /// 运行时只加载/更换展品模型并原地刷新铭牌文字，不再重复生成或重建展台。
    /// </summary>
    public class FixedExhibitShellMarker : MonoBehaviour
    {
        public string hallId;
        public string exhibitId;
        public int pedestalStyle;
        public float pedestalRadius;
        public float pedestalHeight;
    }
}
