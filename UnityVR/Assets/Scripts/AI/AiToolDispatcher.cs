using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using NB9.Exhibits;
using Museum.Preview;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.AI
{
    /// <summary>
    /// 白名单工具分发器：参数校验 → 目标/边界/模态/确认 → 执行 → 审计。
    /// 所有工具在 Unity 主线程同步执行；不执行任意代码/反射/文件路径/网络，
    /// 未知工具、未知字段、越界/未加载/未确认调用一律返回标准错误码并写审计。
    /// </summary>
    public class AiToolDispatcher
    {
        readonly RuntimeAiManager manager;

        public AiToolDispatcher(RuntimeAiManager manager)
        {
            this.manager = manager;
        }

        public AiToolResult Execute(string tool, Dictionary<string, object> args, bool confirmedByUser, bool userExplicit, string traceId)
        {
            var sw = Stopwatch.StartNew();
            args = args ?? new Dictionary<string, object>();
            string trace = string.IsNullOrEmpty(traceId) ? manager.NewTraceId() : traceId;
            string validationResult = "ok";
            string executionResult = "ok";
            string errorCode = string.Empty;
            string message;
            AiToolResult result;

            string validateError = AiToolRegistry.Validate(tool, args, out message);
            if (validateError != null)
            {
                result = AiToolResult.Error(validateError, message);
                validationResult = validateError;
                executionResult = "rejected";
                errorCode = validateError;
            }
            else
            {
                try
                {
                    result = ExecuteValidated(tool, args, confirmedByUser, userExplicit);
                }
                catch (Exception ex)
                {
                    result = AiToolResult.Error(AiErrorCodes.InvalidArgument, "工具执行异常：" + ex.Message);
                    manager.RecordError(AiErrorCodes.InvalidArgument, "工具 " + tool + " 执行异常：" + ex.Message);
                }
                result.ConfirmedByUser = confirmedByUser;
                errorCode = result.Ok ? string.Empty : result.Code;
                if (result.RequiresConfirmation)
                {
                    executionResult = "confirmation_required";
                    validationResult = "ok";
                }
                else if (!result.Ok)
                {
                    executionResult = "rejected";
                    validationResult = errorCode;
                }
                else
                {
                    executionResult = "ok";
                }
            }

            sw.Stop();
            result.DurationMs = sw.Elapsed.TotalMilliseconds;
            WriteAudit(tool, args, confirmedByUser, validationResult, executionResult, errorCode, result, sw.Elapsed.TotalMilliseconds, trace);
            return result;
        }

        void WriteAudit(string tool, Dictionary<string, object> args, bool confirmedByUser, string validationResult,
            string executionResult, string errorCode, AiToolResult result, double durationMs, string traceId)
        {
            try
            {
                var entry = new Dictionary<string, object>();
                entry["trace_id"] = traceId;
                entry["session_id"] = manager.SessionId;
                entry["state_sequence"] = manager.CurrentStateSequence;
                entry["tool_name"] = tool ?? string.Empty;
                entry["args_sha256"] = AiAuditLogger.Sha256Hex(AiJson.Serialize(args));
                entry["risk_level"] = AiToolRegistry.GetRiskLevel(tool);
                entry["confirmed_by_user"] = confirmedByUser;
                entry["validation_result"] = validationResult;
                entry["execution_result"] = executionResult;
                entry["error_code"] = errorCode ?? string.Empty;
                entry["duration_ms"] = Math.Round(durationMs, 2);
                entry["timestamp"] = AiAuditLogger.UtcNowIso();

                string[] auditFields = AiToolRegistry.GetAuditFields(tool);
                for (int i = 0; i < auditFields.Length; i++)
                {
                    string field = auditFields[i];
                    if (entry.ContainsKey(field)) continue;
                    object v;
                    if (result != null && result.AuditFields != null && result.AuditFields.TryGetValue(field, out v)) entry[field] = v;
                    else if (args != null && args.TryGetValue(field, out v)) entry[field] = v;
                }
                if (manager.Audit != null) manager.Audit.LogTool(entry);
            }
            catch (Exception)
            {
                // 审计失败不影响主流程
            }
        }

        AiToolResult ExecuteValidated(string tool, Dictionary<string, object> args, bool confirmed, bool userExplicit)
        {
            switch (tool)
            {
                case "move_to": return DoMoveTo(args, confirmed, userExplicit);
                case "teleport_to": return DoTeleportTo(args, confirmed);
                case "stop_move": return DoStopMove();
                case "turn": return DoTurn(args);
                case "highlight_object": return DoHighlight(args);
                case "hide_object": return DoHide(args, confirmed);
                case "show_object": return DoShow(args);
                case "set_ui":
                    return manager.HandleSetUi(AiJson.GetString(args, "panel"), AiJson.GetString(args, "action"), AiJson.GetString(args, "exhibit_id", null));
                case "open_menu":
                    return manager.HandleOpenMenu(AiJson.GetString(args, "action"));
                case "set_light":
                    return manager.HandleSetLight(AiJson.GetString(args, "preset", null), AiJson.GetNumber(args, "brightness"));
                case "set_environment":
                    return manager.HandleSetEnvironment(AiJson.GetString(args, "preset"));
                case "play_guide":
                    return manager.HandlePlayGuide(AiJson.GetString(args, "exhibit_id"), AiJson.GetString(args, "action"));
                case "switch_scene": return DoSwitchScene(args, confirmed);
                case "switch_hall": return DoSwitchHall(args);
                case "switch_hall_group": return DoSwitchHallGroup(args);
                case "trigger_animation":
                    return manager.HandleTriggerAnimation(AiJson.GetString(args, "animation_id"), AiJson.GetString(args, "exhibit_id", null));
                case "save_note":
                    return manager.HandleSaveNote(AiJson.GetString(args, "text"), AiJson.GetString(args, "anchor_type", "session"), AiJson.GetString(args, "anchor_id", null));
                case "query_task_state":
                {
                    bool? inc = AiJson.GetBool(args, "include_recent_events");
                    AiToolResult r = manager.HandleQueryTaskState(inc.HasValue ? inc.Value : true);
                    r.AuditFields["include_recent_events"] = inc.HasValue ? inc.Value : true;
                    r.AuditFields["result_schema_version"] = SceneStateSerializer.SchemaVersion;
                    return r;
                }
            }
            return AiToolResult.Error(AiErrorCodes.UnknownTool, "未知工具");
        }

        AiToolResult DoStopMove()
        {
            bool stopped = manager.StopAiMove("stop_move");
            AiToolResult r = AiToolResult.Success(stopped ? "已停止当前 AI 移动并清空速度。" : "当前没有 AI 移动，保持原地。");
            r.Data["stopped"] = stopped;
            r.AuditFields["stopped"] = stopped;
            r.AuditFields["cancelled_tool_call_id"] = manager.LastMoveTraceId;
            return r;
        }

        AiToolResult DoMoveTo(Dictionary<string, object> args, bool confirmed, bool userExplicit)
        {
            string targetId = AiJson.GetString(args, "target_id", string.Empty);
            AiTarget target = manager.ResolveTarget(targetId);
            if (target == null) return AiToolResult.Error(AiErrorCodes.UnknownTarget, "目标 id 不在白名单：" + targetId);
            if (target.Type != "hotspot" && target.Type != "exhibit" && target.Type != "zone" && target.Type != "door")
                return AiToolResult.Error(AiErrorCodes.UnknownTarget, "目标类型不允许移动：" + target.Type);
            if (!target.Reachable) return AiToolResult.Error(AiErrorCodes.TargetUnreachable, "目标不可达：" + target.Name);
            if (!manager.InSafeBounds(target.Position)) return AiToolResult.Error(AiErrorCodes.OutOfBounds, "目标点在展厅安全边界外");
            if (manager.IsModalBlockingMovement) return AiToolResult.Error(AiErrorCodes.MovementBlocked, "面板/菜单/检视或确认模态中，暂不能移动");
            Vector3 playerPos = manager.PlayerPosition;
            float dist = Vector3.Distance(playerPos, target.Position);
            if (dist > 160f) return AiToolResult.Error(AiErrorCodes.OutOfBounds, "超过单次移动上限 160 m（" + dist.ToString("0.0", CultureInfo.InvariantCulture) + " m）");
            bool crossFloor = IsCrossFloor(target, playerPos);
            if ((dist > 8f || crossFloor) && !userExplicit && !confirmed)
            {
                AiToolResult c = AiToolResult.Confirm("移动到「" + target.Name + "」（" + dist.ToString("0.0", CultureInfo.InvariantCulture) + " m" + (crossFloor ? "，跨楼层" : "") + "）？");
                c.AuditFields["target_id"] = target.Id;
                c.AuditFields["distance_m"] = Math.Round(dist, 2);
                return c;
            }
            manager.StartAiMove(target, manager.CurrentTraceId);
            AiToolResult r = AiToolResult.Success("正在沿安全路径前往「" + target.Name + "」；可随时说「停下」或「停止」。");
            r.Data["target_id"] = target.Id;
            r.Data["target_name"] = target.Name;
            r.Data["distance_m"] = Math.Round(dist, 2);
            r.Data["state"] = "moving";
            r.AuditFields["target_id"] = target.Id;
            r.AuditFields["distance_m"] = Math.Round(dist, 2);
            r.AuditFields["confirmed_by_user"] = confirmed || userExplicit;
            r.AuditFields["interrupted_by"] = "pending";
            return r;
        }

        bool IsCrossFloor(AiTarget target, Vector3 playerPos)
        {
            // 展厅一层 y≈0 以下、二层 y≈13；用玩家高度与目标热点 upperFloor 粗判跨层
            bool playerUpper = playerPos.y > 6f;
            bool targetUpper = target.UpperFloor;
            return playerUpper != targetUpper;
        }

        AiToolResult DoTeleportTo(Dictionary<string, object> args, bool confirmed)
        {
            string targetId = AiJson.GetString(args, "target_id", string.Empty);
            AiTarget target = manager.ResolveTarget(targetId);
            if (target == null) return AiToolResult.Error(AiErrorCodes.UnknownTarget, "目标 id 不存在：" + targetId);
            if (target.Type != "hotspot" && target.Type != "exhibit" && target.Type != "zone")
                return AiToolResult.Error(AiErrorCodes.InvalidArgument, "teleport_to 不允许目标类型：" + target.Type);
            if (!target.Reachable) return AiToolResult.Error(AiErrorCodes.TargetUnreachable, "目标不可达：" + target.Name);
            if (!manager.InSafeBounds(target.Position)) return AiToolResult.Error(AiErrorCodes.OutOfBounds, "目标点在安全边界外");
            FirstPersonController controller = manager.Controller;
            if (controller == null) return AiToolResult.Error(AiErrorCodes.TeleportFailed, "玩家控制器不可用");
            if (manager.IsModalBlockingMovement) return AiToolResult.Error(AiErrorCodes.TeleportBlocked, "模态界面/检视模式阻断传送");
            float dist = Vector3.Distance(controller.transform.position, target.Position);
            manager.StopAiMove("teleport_to");
            Vector3 from = controller.transform.position;
            Vector3 dest = target.Position + new Vector3(0f, 0.06f, 0f);
            controller.Teleport(dest);
            bool faceTarget = AiJson.GetBool(args, "face_target").HasValue ? AiJson.GetBool(args, "face_target").Value : true;
            if (faceTarget) controller.SetLook(target.YawDeg, 0f);
            AiToolResult r = AiToolResult.Success("已传送到「" + target.Name + "」。");
            r.Data["target_id"] = target.Id;
            r.Data["distance_m"] = Math.Round(dist, 2);
            r.AuditFields["target_id"] = target.Id;
            r.AuditFields["distance_m"] = Math.Round(dist, 2);
            r.AuditFields["confirmed_by_user"] = confirmed;
            r.AuditFields["from"] = manager.Vec3Dict(from);
            r.AuditFields["to"] = manager.Vec3Dict(dest);
            return r;
        }

        AiToolResult DoTurn(Dictionary<string, object> args)
        {
            if (manager.Inspect != null && manager.Inspect.IsInspecting)
                return AiToolResult.Error(AiErrorCodes.TurnBlocked, "放大观察中不允许转向，请先退出观察");
            if (VrSceneMenu.IsOpen) return AiToolResult.Error(AiErrorCodes.TurnBlocked, "场景菜单开启中不允许转向");
            FirstPersonController controller = manager.Controller;
            if (controller == null) return AiToolResult.Error(AiErrorCodes.InvalidArgument, "玩家控制器不可用");
            double yawDelta = AiJson.GetNumber(args, "yaw_delta_deg").Value;
            if (Math.Abs(yawDelta) > 120d) return AiToolResult.Error(AiErrorCodes.InvalidArgument, "单次转向超过 120°，请拆分为多步");
            double pitchDelta = AiJson.GetNumber(args, "pitch_delta_deg").HasValue ? AiJson.GetNumber(args, "pitch_delta_deg").Value : 0d;
            bool snap = AiJson.GetBool(args, "snap").HasValue ? AiJson.GetBool(args, "snap").Value : true;
            float newYaw = controller.CurrentYaw + (float)yawDelta;
            float newPitch = Mathf.Clamp(controller.CurrentPitch + (float)pitchDelta, -60f, 60f);
            controller.SetLook(newYaw, newPitch);
            AiToolResult r = AiToolResult.Success("已转向 " + (yawDelta >= 0 ? "右转 " : "左转 ") + Math.Abs(yawDelta).ToString("0.#", CultureInfo.InvariantCulture) + "°。");
            r.Data["yaw_deg"] = Math.Round(newYaw, 2);
            r.Data["pitch_deg"] = Math.Round(newPitch, 2);
            r.AuditFields["yaw_delta_deg"] = yawDelta;
            r.AuditFields["pitch_delta_deg"] = pitchDelta;
            r.AuditFields["snap"] = snap;
            return r;
        }

        AiToolResult DoHighlight(Dictionary<string, object> args)
        {
            string targetId = AiJson.GetString(args, "target_id", string.Empty);
            double dur = AiJson.GetNumber(args, "duration_sec").HasValue ? AiJson.GetNumber(args, "duration_sec").Value : 3d;
            AiTarget target = manager.ResolveTarget(targetId);
            if (target == null)
            {
                if (AiMainCatalog.IsKnown(targetId)) return AiToolResult.Error(AiErrorCodes.TargetNotLoaded, "目标尚未加载：" + targetId);
                return AiToolResult.Error(AiErrorCodes.UnknownTarget, "目标不存在：" + targetId);
            }
            if (target.Type == "exhibit")
            {
                if (target.Exhibit == null) return AiToolResult.Error(AiErrorCodes.TargetNotLoaded, "目标尚未加载：" + targetId);
                manager.HighlightExhibit(target.Exhibit, (float)dur);
            }
            else if (target.Type == "hotspot")
            {
                manager.Toast("高亮导览点：" + target.Name);
            }
            else
            {
                return AiToolResult.Error(AiErrorCodes.TargetNotLoaded, "该目标不支持高亮：" + target.Type);
            }
            AiToolResult r = AiToolResult.Success("已高亮「" + target.Name + "」" + dur.ToString("0.#", CultureInfo.InvariantCulture) + " 秒。");
            r.Data["target_id"] = target.Id;
            r.Data["duration_sec"] = dur;
            r.AuditFields["target_id"] = target.Id;
            r.AuditFields["duration_sec"] = dur;
            return r;
        }

        AiToolResult DoHide(Dictionary<string, object> args, bool confirmed)
        {
            string targetId = AiJson.GetString(args, "target_id", string.Empty);
            double dur = AiJson.GetNumber(args, "duration_sec").HasValue ? AiJson.GetNumber(args, "duration_sec").Value : 10d;
            AiTarget target = manager.ResolveTarget(targetId);
            if (target == null)
            {
                if (AiMainCatalog.IsKnown(targetId)) return AiToolResult.Error(AiErrorCodes.TargetNotLoaded, "目标尚未加载：" + targetId);
                return AiToolResult.Error(AiErrorCodes.UnknownTarget, "目标不存在：" + targetId);
            }
            if (target.Type != "exhibit" || target.Exhibit == null) return AiToolResult.Error(AiErrorCodes.TargetNotLoaded, "只能隐藏已加载的展品");
            ExhibitInfo info = target.Exhibit;
            string group = info.isExtended ? "extended" : "main";
            if (group == "main" && !confirmed)
            {
                AiToolResult c = AiToolResult.Confirm("临时隐藏主展品「" + (string.IsNullOrEmpty(info.displayName) ? info.exhibitId : info.displayName) + "」" + dur.ToString("0.#", CultureInfo.InvariantCulture) + " 秒？");
                c.AuditFields["target_id"] = target.Id;
                c.AuditFields["group"] = group;
                c.AuditFields["duration_sec"] = dur;
                return c;
            }
            bool hidden = manager.HideExhibit(info, (float)dur);
            if (!hidden) return AiToolResult.Error(AiErrorCodes.RestoreFailed, "隐藏展品失败");
            AiToolResult r = AiToolResult.Success("已临时隐藏「" + (string.IsNullOrEmpty(info.displayName) ? info.exhibitId : info.displayName) + "」" + dur.ToString("0.#", CultureInfo.InvariantCulture) + " 秒，到期自动恢复。");
            r.Data["target_id"] = target.Id;
            r.Data["group"] = group;
            r.Data["duration_sec"] = dur;
            r.AuditFields["target_id"] = target.Id;
            r.AuditFields["group"] = group;
            r.AuditFields["duration_sec"] = dur;
            r.AuditFields["confirmed_by_user"] = confirmed;
            return r;
        }

        AiToolResult DoShow(Dictionary<string, object> args)
        {
            string targetId = AiJson.GetString(args, "target_id", string.Empty);
            AiTarget target = manager.ResolveTarget(targetId);
            if (target == null)
            {
                if (AiMainCatalog.IsKnown(targetId)) return AiToolResult.Error(AiErrorCodes.TargetNotLoaded, "目标尚未加载：" + targetId);
                return AiToolResult.Error(AiErrorCodes.UnknownTarget, "目标不存在：" + targetId);
            }
            if (target.Type != "exhibit" || target.Exhibit == null) return AiToolResult.Error(AiErrorCodes.UnknownTarget, "目标不是已加载展品");
            bool restored = manager.ShowExhibit(target.Exhibit);
            AiToolResult r = AiToolResult.Success(restored ? "已恢复显示「" + target.Name + "」。" : "「" + target.Name + "」本来就可见。");
            r.Data["target_id"] = target.Id;
            r.Data["restored"] = restored;
            r.AuditFields["target_id"] = target.Id;
            r.AuditFields["restored"] = restored;
            return r;
        }

        AiToolResult DoSwitchScene(Dictionary<string, object> args, bool confirmed)
        {
            string sceneId = AiJson.GetString(args, "scene_id", string.Empty);
            if (sceneId != "SampleScene") return AiToolResult.Error(AiErrorCodes.SceneNotAllowed, "场景不在白名单：" + sceneId);
            string current = SceneManager.GetActiveScene().name;
            if (manager.IsAiMoving) return AiToolResult.Error(AiErrorCodes.SceneSwitchBusy, "正在移动/加载中，暂不可切换场景");
            if (!confirmed)
            {
                AiToolResult c = AiToolResult.Confirm("切换到场景「" + sceneId + "」？（F-2 仅校验并返回 Mock 结果，不真正切场景）");
                c.AuditFields["scene_id"] = sceneId;
                c.AuditFields["previous_scene"] = current;
                return c;
            }
            AiToolResult r = AiToolResult.Success("Mock 校验通过：允许场景 SampleScene（未真正切换）。");
            r.Data["result"] = "MOCK_SCENE_SWITCH_OK";
            r.Data["scene_id"] = sceneId;
            r.Data["mock"] = true;
            r.AuditFields["scene_id"] = sceneId;
            r.AuditFields["confirmed_by_user"] = true;
            r.AuditFields["previous_scene"] = current;
            return r;
        }

        /// <summary>多展厅：切换展厅 → 卸载旧厅展品、仅加载目标厅展品、传送到目标厅入口并应用主题装饰/故事线。</summary>
        AiToolResult DoSwitchHall(Dictionary<string, object> args)
        {
            string hallId = AiJson.GetString(args, "hall_id", string.Empty);
            HallManager hm = HallManager.Instance;
            if (hm == null || !hm.IsReady) return AiToolResult.Error(AiErrorCodes.HallUnavailable, "展厅系统尚未就绪，暂不能切换展厅");
            HallDto target;
            if (!hm.TryGetHall(hallId, out target)) return AiToolResult.Error(AiErrorCodes.HallNotFound, "展厅不在目录中：" + hallId);
            if (hm.IsSwitching) return AiToolResult.Error(AiErrorCodes.HallSwitchBusy, "正在切换展厅，请稍候再试");
            string prevId = hm.Current != null ? hm.Current.id : string.Empty;
            if (manager.IsAiMoving) manager.StopAiMove("switch_hall");
            HallDto switched;
            string errCode, errMsg;
            if (!hm.SwitchHall(hallId, true, out switched, out errCode, out errMsg))
                return AiToolResult.Error(string.IsNullOrEmpty(errCode) ? AiErrorCodes.HallSwitchFailed : errCode,
                    string.IsNullOrEmpty(errMsg) ? "切换展厅失败" : errMsg);
            AiToolResult r = AiToolResult.Success("已切换到「" + switched.name + "」：" +
                (string.IsNullOrEmpty(switched.intro) ? switched.theme : switched.intro));
            r.Data["hall_id"] = switched.id;
            r.Data["hall_name"] = switched.name;
            r.Data["previous_hall_id"] = prevId;
            r.AuditFields["hall_id"] = switched.id;
            r.AuditFields["previous_hall_id"] = prevId;
            return r;
        }

        /// <summary>第二展厅：切换展品组（group_id 指定，或 action=next/prev 顺序切换），同步更换该组 5 件展品与场景陈设、配色。</summary>
        AiToolResult DoSwitchHallGroup(Dictionary<string, object> args)
        {
            string hallId = AiJson.GetString(args, "hall_id", null);
            string groupId = AiJson.GetString(args, "group_id", null);
            string action = AiJson.GetString(args, "action", null);
            HallManager hm = HallManager.Instance;
            if (hm == null || !hm.IsReady) return AiToolResult.Error(AiErrorCodes.HallUnavailable, "展厅系统尚未就绪，暂不能切换分组");
            if (hm.IsSwitching) return AiToolResult.Error(AiErrorCodes.HallSwitchBusy, "正在切换，请稍候再试");
            string prevGroupId = hm.CurrentGroupId ?? string.Empty;
            if (manager.IsAiMoving) manager.StopAiMove("switch_hall_group");
            HallDto switched;
            HallGroupDto group;
            string errCode, errMsg;
            if (!hm.SwitchGroup(hallId, groupId, action, false, out switched, out group, out errCode, out errMsg))
                return AiToolResult.Error(string.IsNullOrEmpty(errCode) ? AiErrorCodes.HallSwitchFailed : errCode,
                    string.IsNullOrEmpty(errMsg) ? "切换分组失败" : errMsg);
            string reply = HallManager.GroupReply(switched, group);
            AiToolResult r = AiToolResult.Success(reply);
            r.Data["hall_id"] = switched.id;
            r.Data["hall_name"] = switched.name;
            r.Data["group_id"] = group.id;
            r.Data["group_name"] = group.name;
            r.Data["scene_style"] = group.scene_style;
            r.Data["previous_group_id"] = prevGroupId;
            r.Data["exhibit_ids"] = string.Join(",", group.exhibit_ids ?? new string[0]);
            r.AuditFields["hall_id"] = switched.id;
            r.AuditFields["group_id"] = group.id;
            r.AuditFields["previous_group_id"] = prevGroupId;
            return r;
        }
    }
}