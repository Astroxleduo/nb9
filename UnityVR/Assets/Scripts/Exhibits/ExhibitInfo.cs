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

        public void Set(ExhibitDto dto, int version)
        {
            exhibitId = dto.id;
            displayName = dto.name;
            description = dto.description;
            era = dto.era;
            category = dto.category;
            modelUrl = dto.model_url;
            manifestVersion = version;
        }
    }
}