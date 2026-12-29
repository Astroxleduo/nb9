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

        // ---- C-2：特别展 / 扩展资产补充字段（主展厅展品保持 false / 空） ----
        public bool isExtended;
        public string groupTitle;
        public string license;
        public string source;
        public string sourceUrl;
        public string attribution;
        /// <summary>可选教学边界标注（如第 15 项「教学示意·同类器物，非宁波博物馆馆藏真品」）。</summary>
        public string teachingLabel;
        /// <summary>动态展厅单展位配音覆盖（audio-scripts 导览 id）；空则使用 exhibitId 对应的默认配音。</summary>
        public string voiceoverId;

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
            isExtended = false;
            groupTitle = null;
            license = null;
            source = null;
            sourceUrl = null;
            attribution = null;
            teachingLabel = null;
            voiceoverId = null;
        }

        /// <summary>C-2：写入特别展条目（独立索引 /exhibits/extended，不参与主厅分批）。</summary>
        public void SetExtended(ExtendedItemDto dto, int version, int index = 0, int total = 0, string group = null)
        {
            exhibitId = dto != null ? dto.id : string.Empty;
            displayName = dto != null && !string.IsNullOrEmpty(dto.name) ? dto.name : exhibitId;
            description = dto != null && !string.IsNullOrEmpty(dto.notes) ? dto.notes
                : (dto != null && !string.IsNullOrEmpty(dto.suggested_use) ? dto.suggested_use : "特别展教学扩展资产，仅原样展示。");
            era = dto != null ? dto.period : null;
            category = dto != null ? dto.category : null;
            modelUrl = dto != null ? (string.IsNullOrEmpty(dto.model_url) ? dto.glb : dto.model_url) : null;
            manifestVersion = version;
            displayIndex = index;
            displayTotal = total;
            laneIndex = -1;
            laneTitle = group;
            isExtended = true;
            groupTitle = group;
            license = dto != null ? dto.license : null;
            source = dto != null ? dto.source : null;
            sourceUrl = dto != null ? dto.source_url : null;
            attribution = dto != null ? dto.attribution : null;
            teachingLabel = dto != null ? dto.teaching_label : null;
            voiceoverId = null;
        }
    }
}