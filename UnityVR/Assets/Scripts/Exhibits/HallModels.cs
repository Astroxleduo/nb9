using System;
using System.Collections.Generic;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>展厅入口（玩家落点与朝向）。字段与后端 GET /halls 的 entry 一致。</summary>
    [Serializable]
    public class HallEntryDto
    {
        public float x;
        public float y;
        public float z;
        public float yaw;

        public Vector3 ToPosition()
        {
            return new Vector3(x, y, z);
        }
    }

    /// <summary>展厅水平边界（判定观众是否走到该展厅）。</summary>
    [Serializable]
    public class HallBoundsDto
    {
        public float min_x;
        public float max_x;
        public float min_z;
        public float max_z;

        public bool Contains(float x, float z, float margin = 0f)
        {
            return x >= min_x - margin && x <= max_x + margin && z >= min_z - margin && z <= max_z + margin;
        }

        public Vector3 Center()
        {
            return new Vector3((min_x + max_x) * 0.5f, 0f, (min_z + max_z) * 0.5f);
        }
    }

    /// <summary>展厅语义意图词（用于离线语义判断与后端上下文一致的口语匹配）。</summary>
    [Serializable]
    public class HallIntentDto
    {
        public string label;
        public string[] words;
        public float weight = 1f;
    }

    /// <summary>展厅展品引用（id + 展示名，后端 /halls 的 exhibits 字段）。</summary>
    [Serializable]
    public class HallExhibitRef
    {
        public string id;
        public string name;
    }

    /// <summary>动态展厅布局坐标（该厅局部坐标，米）。</summary>
    [Serializable]
    public class DynamicLayoutPositionDto
    {
        public float x;
        public float z;
    }

    /// <summary>动态展厅单个摆位（对应后端 GET /dynamic-halls 的 layout[]）。</summary>
    [Serializable]
    public class DynamicHallLayoutItemDto
    {
        public string exhibit_id;
        public string exhibit_name;
        public DynamicLayoutPositionDto position;
        public float rotation_y;
        public float scale = 1f;
        public string pedestal_mode;
        public string pedestal_style;
        public float pedestal_radius;
        public float pedestal_height;
        public bool featured;
        public string story_title;
        public string story;
        public string voiceover_id;
        public string voiceover_name;
    }

    /// <summary>GET /dynamic-halls/version 轻量版本探针响应体（不含 halls，轮询用）。</summary>
    [Serializable]
    public class DynamicHallsVersionResponse
    {
        public int version;
        public int hall_count;
        public string updated_at;
        public int max_halls;
    }

    /// <summary>GET /dynamic-halls 响应体（字段与 backend/app/dynamic_halls.py 对齐）。</summary>
    [Serializable]
    public class DynamicHallsResponse
    {
        public int schema_version;
        public int version;
        public string updated_at;
        public int max_halls;
        public int max_exhibits_per_hall;
        public int hall_count;
        public List<HallDto> halls;
    }

    /// <summary>单个展厅：主题 / 故事线 / 装饰外观 / 入口与边界 / 展品清单 / 语义意图词。</summary>
    [Serializable]
    public class HallDto
    {
        public string id;
        public string name;
        public string theme;
        public string era;
        public int era_rank;
        public string color;
        public string ambient;
        public string fog;
        public string floor_color;
        public string story_title;
        public string storyline;
        public string intro;
        public string question;
        public string next_hint;
        public string music;
        public string default_pedestal_mode;
        public string[] tags;
        public string[] highlights;
        public string[] exhibit_ids;
        public int exhibit_count;
        public List<HallExhibitRef> exhibits;
        public HallEntryDto entry;
        public HallBoundsDto bounds;
        public List<HallIntentDto> intents;

        // ---- 动态展厅字段（静态五厅保持 false / null，不影响原有逻辑） ----
        public bool is_dynamic;
        public List<DynamicHallLayoutItemDto> layout;
        /// <summary>动态展厅在世界空间中的分馆原点（由 HallManager 拉取后换算，静态厅为 0）。</summary>
        public float dynamic_origin_x;
        public float dynamic_origin_z;
        public float dynamic_floor_y;

        public Vector3 EntryPosition()
        {
            return entry != null ? entry.ToPosition() : Vector3.zero;
        }

        public float EntryYaw()
        {
            return entry != null ? entry.yaw : 0f;
        }

        public int ExhibitCount()
        {
            if (exhibit_ids != null && exhibit_ids.Length > 0) return exhibit_ids.Length;
            return exhibit_count;
        }

        public bool Contains(float x, float z)
        {
            return bounds != null && bounds.Contains(x, z);
        }
    }

    /// <summary>GET /halls 响应体。</summary>
    [Serializable]
    public class HallCatalogResponse
    {
        public int schema_version;
        public int version;
        public string updated_at;
        public int hall_count;
        public string default_hall;
        public List<HallDto> halls;
    }
}
