using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>挂在每件已实例化展品的根节点上，保存清单里的展签信息，供 T7 信息面板读取。</summary>
    public class ExhibitInfo : MonoBehaviour
    {
        public string exhibitId;
        public string displayName;
        public string description;
        public string era;
        public string category;
        public string modelUrl;
        public int manifestVersion;
        /// <summary>在本轮清单里的序号（从 1 开始），与铭牌 / 信息面板上的编号一致。</summary>
        public int displayIndex;
        public int displayTotal;
        /// <summary>所属展线编号（01–05，来自 ExhibitSignage；-1 表示未归入展线）。</summary>
        public int laneIndex = -1;
        /// <summary>所属展线主题名（如“越窑青瓷 · 西晋至唐”），没有则为空。</summary>
        public string laneTitle;

        public void Set(ExhibitDto dto, int version, int index = 0, int total = 0, int lane = -1, string laneName = null)
        {
            exhibitId = dto.id;
            displayName = dto.name;
            description = dto.description;
            era = dto.era;
            category = dto.category;
            modelUrl = dto.model_url;
            manifestVersion = version;
            displayIndex = index;
            displayTotal = total;
            laneIndex = lane;
            laneTitle = laneName;
        }
    }
}
