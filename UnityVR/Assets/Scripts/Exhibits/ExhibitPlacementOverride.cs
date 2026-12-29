using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 动态展厅单品摆位覆盖：由 HallManager 读取 /dynamic-halls 的 layout[] 转换而来，
    /// 交给 ExhibitManager 在实例化时替换默认清单坐标、朝向、缩放倍率、台型与故事文字。
    /// </summary>
    public class ExhibitPlacementOverride
    {
        public string hallId;
        public string exhibitId;
        public Vector3 worldPosition;
        public float rotationY;
        public float scaleMultiplier = 1f;
        public string pedestalMode = "static";
        public PedestalStyle pedestalStyle = PedestalStyle.RoundClassic;
        public float pedestalRadius;
        public float pedestalHeight;
        public bool featured;
        public string storyTitle;
        public string story;
        /// <summary>单个展位可选配音覆盖：audio-scripts 导览 id；空则跟随展品模型默认配音。</summary>
        public string voiceoverId;
    }
}