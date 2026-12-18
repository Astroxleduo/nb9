using System.Collections.Generic;
using UnityEngine;
using NB9.Exhibits;
using Museum.Preview;

namespace NB9.AI
{
    /// <summary>Unity 侧白名单可解析目标（hotspot/exhibit/door/zone）。</summary>
    public class AiTarget
    {
        public string Id = string.Empty;
        public string Type = "zone";
        public string Name = string.Empty;
        public Vector3 Position;
        public float YawDeg;
        public bool Reachable = true;
        public bool UpperFloor;
        public ExhibitInfo Exhibit;
        public int HotspotIndex = -1;
        public DoorController Door;
    }

    /// <summary>工具执行统一结果（同时用于审计与 UI 回复）。</summary>
    public class AiToolResult
    {
        public bool Ok;
        public string Code = AiErrorCodes.Ok;
        public string Message = string.Empty;
        public Dictionary<string, object> Data = new Dictionary<string, object>();
        public Dictionary<string, object> AuditFields = new Dictionary<string, object>();
        public bool RequiresConfirmation;
        public string PendingDescription = string.Empty;
        public bool ConfirmedByUser;
        public double DurationMs;

        public static AiToolResult Success(string message)
        {
            return new AiToolResult { Ok = true, Code = AiErrorCodes.Ok, Message = message ?? string.Empty };
        }

        public static AiToolResult Error(string code, string message)
        {
            return new AiToolResult { Ok = false, Code = code ?? AiErrorCodes.InvalidArgument, Message = message ?? string.Empty };
        }

        public static AiToolResult Confirm(string description)
        {
            return new AiToolResult
            {
                Ok = false,
                Code = AiErrorCodes.ConfirmationRequired,
                Message = (description ?? "需要用户确认") + "（未确认，未执行）",
                RequiresConfirmation = true,
                PendingDescription = description ?? "需要用户确认"
            };
        }
    }
}