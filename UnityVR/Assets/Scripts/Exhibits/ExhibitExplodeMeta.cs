using System;

namespace NB9.Exhibits
{
    /// <summary>T12：实时拆解元数据（JsonUtility 反序列化，对应 *_explode_meta.json）。</summary>
    [Serializable]
    public class ExhibitExplodeMeta
    {
        public string exhibit;
        public string title;
        public string description;
        public string fact_note;
        public string variant;          // 可选：dedicated_2026 等专属动画变体
        public string variant_label;    // 可选：界面显示用版本名（如 2026 专属动画）
        public string control_object;
        public string notes;
        public ExplodeCoordinateData coordinate_system;
        public ExplodeAnimationData animation;
        public ExplodePartData[] parts;
        public ExplodeStageData[] stages;
        public ExplodeHighlightData[] highlights;
        public ExplodeLabelData[] labels;
        public float label_show_ef;      // 可选：标注开始显示的进度阈值（<=0 时沿用旧规则）
        public ExplodePhaseData[] phases; // 可选：按帧区间显示阶段文案
        public ExplodeFitData fit;        // 可选：爆炸包络与相机取景参考
        public ExplodeTracksData tracks;  // 可选：烘焙逐帧 TRS 轨道（新作 12s 实时拆解动画）
    }

    [Serializable]
    public class ExplodePhaseData
    {
        public float frame_from;
        public float frame_to;
        public string text;
    }

    [Serializable]
    public class ExplodeFitData
    {
        public float max_extent_factor = 1f;
        public float assembled_extent_m;
        public float[] scale_at_sample;
    }

    [Serializable]
    public class ExplodeTracksData
    {
        public int fps = 30;
        public float frame_start = 1f;
        public float frame_end = 360f;
        public int[] sample_frames;
        public ExplodeTrackPartData[] parts;
    }

    [Serializable]
    public class ExplodeTrackPartData
    {
        public string name;
        public float[] position;   // 每采样帧 3 个浮点，glTF 本地坐标 (x,y,z)
        public float[] rotation;   // 每采样帧 4 个浮点，glTF 本地四元数 (x,y,z,w)
        public float[] scale;      // 每采样帧 3 个浮点
    }

    [Serializable]
    public class ExplodeCoordinateData
    {
        public string units;
        public string up;
        public string spout;
        public string origin;
        public string front;
        public string source_blender;
    }

    [Serializable]
    public class ExplodeAnimationData
    {
        public int fps = 30;
        public float frame_start = 1f;
        public float frame_end = 360f;
        public float duration_sec = 12f;
        public ExplodeKeyframeData[] keyframes;
    }

    [Serializable]
    public class ExplodeKeyframeData
    {
        public float frame;
        public float value;
        public string interpolation;
    }

    [Serializable]
    public class ExplodePartData
    {
        public string name;
        public string type;
        public string parent;
        public float[] base_location;
        public float[] distance_vector;   // 通用格式：glTF 本地坐标 (Y-up, m)
        public float[] distance_m_vec;
        public float distance_m;          // CE 格式：标量距离（带符号）
        public float window_start;
        public float window_width = 1f;
        public string easing;             // generic: ease_out/smoothstep/linear/ease_in
        public float[] clearance_vector;  // 可选：第二段位移（银殿专属动画：屋盖外掀/银塔升起）
        public float clearance_start;
        public float clearance_width = 1f;
        public string clearance_easing;
        public float spin_y_deg;          // 可选：Unity +Y 轴总旋转角（银殿专属动画：银塔缓转）
        public float spin_start;
        public float spin_width = 1f;
        public string spin_easing;
        public string axis;               // CE 格式: "X"/"Y"/"Z"（Blender Z-up）
        public int stage;                 // CE 格式: 0/1/2；通用格式: stage 编号（可为 -1）
        public string driver;
        public float tris;
        public float fit_rmse;
    }

    [Serializable]
    public class ExplodeStageData
    {
        public int id;
        public string name;
        public string[] parts;
        public string axis;
        public float distance_m;
        public float[] ef_window;
        public string ease;
    }

    [Serializable]
    public class ExplodeHighlightData
    {
        public string name;
        public string material;
        public string emission_hex;
        public string strength_driver;
        public string visible_when;
    }

    [Serializable]
    public class ExplodeLabelData
    {
        public string name;
        public string text;
        public float[] anchor;
        public float[] target;
        public string visible_when;
    }
}