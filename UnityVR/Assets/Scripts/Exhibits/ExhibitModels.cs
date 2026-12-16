using System;
using System.Collections.Generic;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>清单条目（字段与 backend/app/exhibits.py 的 /exhibits 响应一致）。</summary>
    [Serializable]
    public class ExhibitDto
    {
        public string id;
        public string name;
        public string description;
        public string model_url;
        public string cover_url;
        public float[] position;
        public float[] rotation;
        public float scale = 1f;
        public string era;
        public string category;

        public Vector3 Position
        {
            get
            {
                return position != null && position.Length >= 3
                    ? new Vector3(position[0], position[1], position[2])
                    : Vector3.zero;
            }
        }

        public Vector3 RotationEuler
        {
            get
            {
                return rotation != null && rotation.Length >= 3
                    ? new Vector3(rotation[0], rotation[1], rotation[2])
                    : Vector3.zero;
            }
        }

        public float SafeScale
        {
            get { return scale > 0.0001f ? scale : 1f; }
        }
    }

    /// <summary>GET /exhibits 的响应体（同时用作本地缓存清单的序列化格式）。</summary>
    [Serializable]
    public class ExhibitListResponse
    {
        public int version;
        public List<ExhibitDto> exhibits;
    }

    /// <summary>POST /exhibitions/switch 响应（与后端 §2.5 对齐）。</summary>
    [Serializable]
    public class ExhibitPresetSwitchResponse
    {
        public int version;
        public string preset;
        public string title;
        public int revision;
        public string[] exhibit_ids;
        public int count;
    }
}
