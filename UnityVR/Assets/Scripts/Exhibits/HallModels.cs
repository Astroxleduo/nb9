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

    /// <summary>
    /// 第二展厅的展品组（每组 5 件）：独立主题 / 故事线 / 配色 / 场景风格（scene_style）。
    /// 字段与后端 GET /halls 的 halls[].groups[] 一致。
    /// </summary>
    [Serializable]
    public class HallGroupDto
    {
        public string id;
        public string name;
        public string theme;
        public string era;
        public string scene_style;
        public string color;
        public string ambient;
        public string fog;
        public string floor_color;
        public string storyline;
        public string intro;
        public string[] highlights;
        public string[] exhibit_ids;
        public int exhibit_count;
        public List<HallExhibitRef> exhibits;
        public List<HallIntentDto> intents;

        public int ExhibitCount()
        {
            if (exhibit_ids != null && exhibit_ids.Length > 0) return exhibit_ids.Length;
            return exhibit_count;
        }

        public bool HasExhibit(string exhibitId)
        {
            if (exhibit_ids == null || string.IsNullOrEmpty(exhibitId)) return false;
            for (int i = 0; i < exhibit_ids.Length; i++)
            {
                if (exhibit_ids[i] == exhibitId) return true;
            }
            return false;
        }

        public string ExhibitName(string exhibitId)
        {
            if (exhibits == null || string.IsNullOrEmpty(exhibitId)) return null;
            for (int i = 0; i < exhibits.Count; i++)
            {
                HallExhibitRef r = exhibits[i];
                if (r != null && r.id == exhibitId && !string.IsNullOrEmpty(r.name)) return r.name;
            }
            return null;
        }
    }

    /// <summary>单个展厅：主题 / 故事线 / 装饰外观 / 入口与边界 / 展品清单 / 数字热点绑定 / 分组。</summary>
    [Serializable]
    public class HallDto
    {
        public string id;
        public string name;
        public string short_name;
        public string theme;
        public string era;
        public int era_rank;
        public string color;
        public string ambient;
        public string fog;
        public string floor_color;
        public string storyline;
        public string intro;
        public string[] highlights;
        public string[] exhibit_ids;
        public int exhibit_count;
        public List<HallExhibitRef> exhibits;
        public HallEntryDto entry;
        public HallBoundsDto bounds;
        public List<HallIntentDto> intents;
        // ---- 两展厅重构新增字段（旧版后端不下发时保持默认值，向后兼容）
        [Tooltip("绑定的原有数字热点（1-9）；0 表示未绑定")]
        public int scene_number;
        public string scene_name;
        public bool supports_disassembly;
        public bool supports_voice;
        public List<HallGroupDto> groups;
        public int group_count;
        public string default_group;
        public string active_group;

        public Vector3 EntryPosition()
        {
            return entry != null ? entry.ToPosition() : Vector3.zero;
        }

        public float EntryYaw()
        {
            return entry != null ? entry.yaw : 0f;
        }

        public string ShortName()
        {
            return string.IsNullOrEmpty(short_name) ? name : short_name;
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

        // ------------------------------------------------------------------ 分组
        public bool HasGroups()
        {
            return groups != null && groups.Count > 0;
        }

        public int GroupCount()
        {
            return groups != null ? groups.Count : 0;
        }

        public HallGroupDto GroupAt(int index)
        {
            if (groups == null || index < 0 || index >= groups.Count) return null;
            return groups[index];
        }

        public HallGroupDto FindGroup(string groupId)
        {
            if (groups == null || string.IsNullOrEmpty(groupId)) return null;
            for (int i = 0; i < groups.Count; i++)
            {
                HallGroupDto g = groups[i];
                if (g != null && g.id == groupId) return g;
            }
            return null;
        }

        public int IndexOfGroup(string groupId)
        {
            if (groups == null || string.IsNullOrEmpty(groupId)) return -1;
            for (int i = 0; i < groups.Count; i++)
            {
                if (groups[i] != null && groups[i].id == groupId) return i;
            }
            return -1;
        }

        /// <summary>默认分组：优先 default_group，其次配置里的第一组。</summary>
        public HallGroupDto DefaultGroup()
        {
            if (!HasGroups()) return null;
            HallGroupDto g = FindGroup(default_group);
            return g != null ? g : groups[0];
        }

        /// <summary>某分组之后/之前的分组（循环）；用于“下一组/上一组”。</summary>
        public HallGroupDto NeighborGroup(string currentGroupId, int delta)
        {
            if (!HasGroups()) return null;
            int n = groups.Count;
            int idx = IndexOfGroup(currentGroupId);
            if (idx < 0) idx = 0;
            int next = ((idx + delta) % n + n) % n;
            return groups[next];
        }

        public bool HasExhibit(string exhibitId)
        {
            if (exhibit_ids == null || string.IsNullOrEmpty(exhibitId)) return false;
            for (int i = 0; i < exhibit_ids.Length; i++)
            {
                if (exhibit_ids[i] == exhibitId) return true;
            }
            return false;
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
        public int hall_group_revision;
        public string[] unassigned_exhibit_ids;
    }

    /// <summary>GET/POST /halls/{hall_id}/group 响应体（第二展厅后端控制分组切换 / 客户端轻量轮询）。</summary>
    [Serializable]
    public class HallGroupStateResponse
    {
        public string hall_id;
        public string hall_name;
        public int version;
        public int revision;
        public string active_group;
        public string previous_group;
        public bool changed;
        public HallGroupDto group;
    }

    /// <summary>POST /halls/{hall_id}/group 请求体。</summary>
    [Serializable]
    public class HallGroupSwitchRequest
    {
        public string group_id;
        public string action;
    }
}
