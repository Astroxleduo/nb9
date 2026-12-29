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
        public string storyline;
        public string intro;
        public string question;
        public string next_hint;
        public string[] highlights;
        public string[] exhibit_ids;
        public int exhibit_count;
        public List<HallExhibitRef> exhibits;
        public HallEntryDto entry;
        public HallBoundsDto bounds;
        public List<HallIntentDto> intents;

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
