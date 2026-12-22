using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 静态展厅节点标记：挂在场景根 _Halls/Hall_&lt;id&gt; 上。
    /// 展厅外观（吊牌、名牌、故事线牌、地毯、立柱、点光源）由编辑器脚本
    /// Tools/宁波博物馆/⑧ 固化展厅为静态资源 生成并保存进场景与 Assets/Materials/Halls；
    /// 运行时 HallManager 只按 hallId 激活/隐藏对应静态节点，展厅内的文物模型仍由 ExhibitManager 动态加载。
    /// </summary>
    public class HallStaticMarker : MonoBehaviour
    {
        public string hallId;
        public string hallName;
        public int hallIndex;
    }
}
