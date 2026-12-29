using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 静态展厅节点标记：
    ///   - 挂在场景根 _Halls/Hall_&lt;id&gt; 上：hallId = 展厅 id，groupId 为空，表示整个展厅；
    ///   - 挂在 _Halls/Hall_&lt;id&gt;/Group_&lt;gid&gt; 上：hallId = 所属展厅，groupId = 分组 id，表示第二展厅的一组主题场景。
    /// 展厅外观（吊牌、名牌、故事线牌、地毯、立柱、分场景陈设、点光源）由编辑器脚本
    /// Tools/宁波博物馆/⑧ 固化展厅为静态资源 生成并保存进场景与 Assets/Materials/Halls；
    /// 运行时 HallManager 只按 hallId / groupId 激活/隐藏对应静态节点，展厅内的文物模型仍由 ExhibitManager 动态加载。
    /// </summary>
    public class HallStaticMarker : MonoBehaviour
    {
        public string hallId;
        /// <summary>分组 id（仅第二展厅的 Group_&lt;gid&gt; 子节点有值；展厅根节点为空）。</summary>
        public string groupId;
        public string hallName;
        public int hallIndex;
    }
}
