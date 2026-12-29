using System;
using System.Collections.Generic;
using System.Globalization;
using NB9.Exhibits;
using Museum.Preview;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.AI
{
    /// <summary>
    /// 只读状态快照序列化器：输出严格符合 docs/schemas/runtime-ai-state.schema.json (v1.0)。
    /// 不输出完整 Hierarchy、GUID、凭据、原始音频/截图或个人信息；展品≤16、目标≤24。
    /// </summary>
    public static class SceneStateSerializer
    {
        public const string SchemaVersion = "1.0";

        static string Trunc(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return null;
            s = s.Trim();
            if (s.Length == 0) return null;
            return s.Length <= max ? s : s.Substring(0, max);
        }

        static string IdOrNull(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            string t = s.Trim();
            if (t.Length == 0) return null;
            return t.Length <= 80 ? t : t.Substring(0, 80);
        }

        static float Clamp(float v, float min, float max)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) v = 0f;
            return v < min ? min : (v > max ? max : v);
        }

        static double Round3(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) v = 0f;
            return Math.Round((double)v, 3);
        }

        static float NormalizeAngle(float deg)
        {
            if (float.IsNaN(deg) || float.IsInfinity(deg)) return 0f;
            float a = Mathf.Repeat(deg + 180f, 360f) - 180f;
            return a;
        }

        static Dictionary<string, object> Vec3(Vector3 p)
        {
            return new Dictionary<string, object>
            {
                { "x", Round3(p.x) }, { "y", Round3(p.y) }, { "z", Round3(p.z) }
            };
        }

        static Dictionary<string, object> EventItem(Dictionary<string, object> src)
        {
            return new Dictionary<string, object>
            {
                { "time", Trunc(src.ContainsKey("time") ? src["time"] as string : null, 40) ?? DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) },
                { "type", Trunc(src.ContainsKey("type") ? src["type"] as string : null, 40) ?? "event" },
                { "summary", Trunc(src.ContainsKey("summary") ? src["summary"] as string : null, 120) ?? string.Empty }
            };
        }

        static Dictionary<string, object> ErrorItem(Dictionary<string, object> src)
        {
            return new Dictionary<string, object>
            {
                { "time", Trunc(src.ContainsKey("time") ? src["time"] as string : null, 40) ?? DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) },
                { "code", Trunc(src.ContainsKey("code") ? src["code"] as string : null, 40) ?? "ERROR" },
                { "message", Trunc(src.ContainsKey("message") ? src["message"] as string : null, 160) ?? string.Empty }
            };
        }

        public static string CaptureJson(RuntimeAiManager manager)
        {
            return AiJson.Serialize(Capture(manager));
        }

        public static Dictionary<string, object> Capture(RuntimeAiManager manager)
        {
            if (manager != null) manager.EnsureRefs();
            PlayerInputRouter router = manager != null ? manager.Router : null;
            FirstPersonController player = manager != null ? manager.Controller : null;
            ExhibitInfoPanel panel = manager != null ? manager.Panel : null;
            ExhibitInspectController inspect = manager != null ? manager.Inspect : null;
            ExhibitAudioGuide audio = manager != null ? manager.AudioGuide : null;
            VrSceneMenu sceneMenu = manager != null ? manager.SceneMenu : null;
            ExhibitWorldUI worldUI = manager != null ? manager.WorldUI : null;

            bool xr = router != null && router.mode == InputMode.XR;
            Vector3 playerPos = player != null ? player.transform.position : Vector3.zero;
            float yaw = player != null ? NormalizeAngle(player.CurrentYaw) : 0f;
            float pitch = player != null ? Clamp(player.CurrentPitch, -90f, 90f) : 0f;
            float speed = player != null ? Clamp(player.HorizontalVelocity.magnitude, 0f, 20f) : 0f;
            bool moving = speed > 0.15f || (manager != null && manager.IsAiMoving);
            bool inspecting = inspect != null && inspect.IsInspecting;
            bool menuOpen = VrSceneMenu.IsOpen;
            bool inputBlocked = VrSceneMenu.BlocksInteraction;

            Scene scene = SceneManager.GetActiveScene();
            ExhibitManager em = ExhibitManager.Instance;
            bool sceneReady = em != null && !em.IsRunning;

            // ---- hall（多展厅：当前所在展厅，供后端 /ai/chat 注入展厅上下文） ----
            HallManager hallMgr = HallManager.Instance;
            HallDto currentHall = hallMgr != null ? hallMgr.Current : null;
            var hall = new Dictionary<string, object>
            {
                { "id", currentHall != null ? Trunc(currentHall.id, 40) : null },
                { "name", currentHall != null ? Trunc(currentHall.name, 80) : null },
                { "index", hallMgr != null && currentHall != null ? hallMgr.CurrentIndex : -1 },
                { "hall_count", hallMgr != null ? hallMgr.HallCount : 0 },
                { "theme", currentHall != null ? Trunc(currentHall.theme, 80) : null },
                { "switching", hallMgr != null && hallMgr.IsSwitching },
                { "exhibit_total", currentHall != null ? currentHall.ExhibitCount() : 0 },
                { "scene_number", currentHall != null ? currentHall.scene_number : 0 },
                { "supports_disassembly", currentHall != null && currentHall.supports_disassembly },
                { "supports_voice", currentHall != null && currentHall.supports_voice },
                { "group_id", hallMgr != null && hallMgr.CurrentGroup != null ? Trunc(hallMgr.CurrentGroup.id, 40) : null },
                { "group_name", hallMgr != null && hallMgr.CurrentGroup != null ? Trunc(hallMgr.CurrentGroup.name, 80) : null },
                { "group_index", hallMgr != null && currentHall != null && hallMgr.CurrentGroup != null ? currentHall.IndexOfGroup(hallMgr.CurrentGroup.id) : -1 },
                { "group_count", currentHall != null ? currentHall.GroupCount() : 0 }
            };

            // ---- exhibits（仅当前已加载，≤16，按距离排序） ----
            var allInfos = new List<ExhibitInfo>();
            ExhibitInfo[] found = UnityEngine.Object.FindObjectsOfType<ExhibitInfo>();
            for (int i = 0; i < found.Length; i++)
            {
                ExhibitInfo info = found[i];
                if (info == null || info.gameObject == null) continue;
                if (info.gameObject.name.StartsWith("_AiGuideProxy")) continue;
                if (!info.gameObject.activeInHierarchy) continue;
                allInfos.Add(info);
            }
            allInfos.Sort(delegate(ExhibitInfo a, ExhibitInfo b)
            {
                float da = (a.transform.position - playerPos).sqrMagnitude;
                float db = (b.transform.position - playerPos).sqrMagnitude;
                return da.CompareTo(db);
            });

            var exhibits = new List<object>();
            int exhibitCount = Mathf.Min(16, allInfos.Count);
            for (int i = 0; i < exhibitCount; i++)
            {
                ExhibitInfo info = allInfos[i];
                Transform modelT = info.transform.Find("Model");
                bool visible = modelT != null ? modelT.gameObject.activeInHierarchy : info.gameObject.activeInHierarchy;
                Vector3 center = info.transform.position;
                Renderer[] rs = info.GetComponentsInChildren<Renderer>(true);
                if (rs != null && rs.Length > 0 && rs[0] != null) center = rs[0].bounds.center;
                bool inferred = !info.isExtended && AiMainCatalog.IsInferred(info.exhibitId);
                string fact = info.isExtended ? null : (inferred ? "推测复原，非文物实测" : "教学示意 · 非文物实测");
                exhibits.Add(new Dictionary<string, object>
                {
                    { "id", Trunc(info.exhibitId, 80) ?? "unknown" },
                    { "name", Trunc(string.IsNullOrEmpty(info.displayName) ? info.exhibitId : info.displayName, 80) ?? "unknown" },
                    { "group", info.isExtended ? "extended" : "main" },
                    { "loaded", true },
                    { "visible", visible },
                    { "interactive", true },
                    { "position", Vec3(center) },
                    { "distance_m", Round3(Clamp(Vector3.Distance(playerPos, center), 0f, 500f)) },
                    { "is_inferred", inferred },
                    { "audio_available", !info.isExtended && AiMainCatalog.IsMain(info.exhibitId) },
                    { "fact_line", fact }
                });
            }

            // ---- targets（hotspots ≤9 + doors ≤2 + 展品，合计≤24） ----
            var targets = new List<object>();
            var usedTargetIds = new HashSet<string>();
            PanoramaHUD hud = manager != null ? manager.Hud : null;
            if (hud != null && hud.hotspots != null)
            {
                for (int i = 0; i < hud.hotspots.Length && i < 9 && targets.Count < 24; i++)
                {
                    string id = RuntimeAiManager.HotspotIdFor(i);
                    if (string.IsNullOrEmpty(id) || usedTargetIds.Contains(id)) continue;
                    usedTargetIds.Add(id);
                    PanoramaHUD.Hotspot hs = hud.hotspots[i];
                    Vector3 hp = hs != null ? hs.position : Vector3.zero;
                    targets.Add(new Dictionary<string, object>
                    {
                        { "id", id },
                        { "type", "hotspot" },
                        { "name", Trunc(hud.HotspotTitle(i), 80) ?? id },
                        { "position", Vec3(hp) },
                        { "yaw_deg", Round3(Clamp(NormalizeAngle(hs != null ? hs.yaw : 0f), -360f, 360f)) },
                        { "reachable", true }
                    });
                }
            }
            DoorController[] doors = UnityEngine.Object.FindObjectsOfType<DoorController>();
            for (int i = 0; i < doors.Length && i < 2 && targets.Count < 24; i++)
            {
                if (doors[i] == null) continue;
                string id = "door_" + i;
                if (usedTargetIds.Contains(id)) continue;
                usedTargetIds.Add(id);
                targets.Add(new Dictionary<string, object>
                {
                    { "id", id },
                    { "type", "door" },
                    { "name", Trunc(doors[i].gameObject.name, 80) ?? id },
                    { "position", Vec3(doors[i].transform.position) },
                    { "yaw_deg", Round3(Clamp(NormalizeAngle(doors[i].transform.eulerAngles.y), -360f, 360f)) },
                    { "reachable", true }
                });
            }
            for (int i = 0; i < allInfos.Count && targets.Count < 24; i++)
            {
                ExhibitInfo info = allInfos[i];
                string id = Trunc(info.exhibitId, 80);
                if (string.IsNullOrEmpty(id) || usedTargetIds.Contains(id)) continue;
                usedTargetIds.Add(id);
                targets.Add(new Dictionary<string, object>
                {
                    { "id", id },
                    { "type", "exhibit" },
                    { "name", Trunc(string.IsNullOrEmpty(info.displayName) ? info.exhibitId : info.displayName, 80) ?? id },
                    { "position", Vec3(info.transform.position) },
                    { "yaw_deg", Round3(Clamp(NormalizeAngle(info.transform.eulerAngles.y), -360f, 360f)) },
                    { "reachable", true }
                });
            }

            // ---- guide ----
            string gState = "idle";
            string gId = null, gTitle = null, gCur = null, gPrev = null, gFact = null, gErr = null;
            int? gIdx = null;
            int gCount = 0;
            double gProgress = 0d, gDuration = 0d;
            if (audio != null && audio.IsAttached)
            {
                string activeId = audio.ActiveExhibitId;
                gId = IdOrNull(activeId);
                gTitle = Trunc(AiMainCatalog.GetName(activeId), 120) ?? gId;
                gCount = Mathf.Max(0, audio.SentenceCount);
                if (audio.IsLoading) gState = "loading";
                else if (audio.HasError) { gState = "error"; gErr = "AUDIO_NOT_AVAILABLE"; }
                else if (audio.IsPlaying) gState = "playing";
                else if (audio.IsPaused) gState = "paused";
                else if (!audio.HasEntry) gState = "unavailable";
                else gState = "idle";
                int idx = audio.CurrentSentenceIndex;
                if (idx >= 0 && gCount > 0)
                {
                    gIdx = idx;
                    gCur = Trunc(audio.SubtitleCurrent, 200);
                    if (idx > 0) gPrev = Trunc(audio.SubtitlePrev, 200);
                }
                gFact = Trunc(audio.FactLine, 120);
                float dur = audio.Duration;
                float cur = audio.CurrentTime;
                gDuration = Round3(Clamp(dur, 0f, 3600f));
                gProgress = Math.Round((double)Clamp(dur > 0.01f ? cur / dur : 0f, 0f, 1f), 3);
            }

            var guide = new Dictionary<string, object>
            {
                { "state", gState },
                { "exhibit_id", gId },
                { "title", gTitle },
                { "current_sentence_index", gIdx },
                { "sentence_count", gCount },
                { "current_sentence", gCur },
                { "previous_sentence", gPrev },
                { "fact_line", gFact },
                { "progress", gProgress },
                { "duration_sec", gDuration },
                { "error_code", gErr }
            };

            // ---- ui ----
            bool infoOpen = panel != null && panel.IsShown;
            string activeInfoId = infoOpen && panel.CurrentInfo != null ? IdOrNull(panel.CurrentInfo.exhibitId) : null;
            string inspectId = inspecting && inspect.CurrentInfo != null ? IdOrNull(inspect.CurrentInfo.exhibitId) : null;
            ExhibitGazeTarget gazeTarget = manager != null ? manager.Gaze : null;
            ExhibitInfo gazeInfo = gazeTarget != null && gazeTarget.HasTarget ? gazeTarget.CurrentInfo : null;
            string gazeId = gazeInfo != null ? IdOrNull(gazeInfo.exhibitId) : null;
            string activeExhibitId = activeInfoId ?? inspectId ?? gazeId;
            var ui = new Dictionary<string, object>
            {
                { "info_panel_open", infoOpen },
                { "active_exhibit_id", activeExhibitId },
                { "gaze", new Dictionary<string, object>
                    {
                        { "active", gazeId != null },
                        { "exhibit_id", gazeId },
                        { "name", gazeInfo != null ? Trunc(gazeInfo.displayName, 120) : null },
                        { "focus_seconds", Round3(gazeTarget != null ? gazeTarget.FocusDuration : 0f) }
                    }
                },
                { "inspect", new Dictionary<string, object>
                    {
                        { "active", inspecting },
                        { "exhibit_id", inspectId },
                        { "yaw_deg", Round3(inspecting && inspect != null ? Clamp(NormalizeAngle(inspect.InspectYaw), -360f, 360f) : 0f) },
                        { "pitch_deg", Round3(inspecting && inspect != null ? Clamp(inspect.InspectPitch, -90f, 90f) : 0f) },
                        { "zoom", Round3(inspecting && inspect != null ? Clamp(inspect.InspectZoom, 0.1f, 5f) : 1f) }
                    }
                },
                { "menu", new Dictionary<string, object>
                    {
                        { "open", menuOpen },
                        { "selected_index", sceneMenu != null ? Mathf.Max(0, sceneMenu.SelectedIndex) : 0 }
                    }
                },
                { "toast", worldUI != null ? Trunc(worldUI.ToastMessage, 120) : null }
            };

            // ---- task ----
            Dictionary<string, object> task = manager != null ? manager.CaptureTaskDict() : RuntimeAiManager.DefaultTaskDict();

            // ---- environment ----
            var doorsOpen = new List<object>();
            for (int i = 0; i < doors.Length && doorsOpen.Count < 12; i++)
            {
                if (doors[i] != null && doors[i].IsOpen) doorsOpen.Add(Trunc(doors[i].gameObject.name, 80) ?? "door");
            }
            var environment = new Dictionary<string, object>
            {
                { "lighting_preset", Trunc(manager != null ? manager.LightingPreset : "default", 40) ?? "default" },
                { "brightness", Round3(Clamp(manager != null ? manager.Brightness : 1f, 0f, 2f)) },
                { "doors_open", doorsOpen },
                { "active_preset", Trunc(manager != null ? manager.EnvironmentPreset : "default", 40) ?? "default" }
            };

            // ---- capabilities ----
            var available = new List<object>();
            string[] toolNames = AiToolRegistry.ToolNames;
            for (int i = 0; i < toolNames.Length; i++) available.Add(toolNames[i]);
            bool cloudReady = manager != null && manager.Provider != null && !manager.Provider.IsMock
                && manager.ProviderConfig != null && manager.ProviderConfig.IsCloudConfigured;
            bool allowAudio = cloudReady && manager.ProviderConfig.AllowAudioUpload;
            bool allowVision = cloudReady && manager.ProviderConfig.AllowVirtualCameraUpload;
            var capabilities = new Dictionary<string, object>
            {
                { "tools_version", AiToolRegistry.ToolsVersion },
                { "available_tools", available },
                { "screenshot_available", allowVision },
                { "tts_available", cloudReady },
                { "asr_available", allowAudio },
                { "mock_mode", !cloudReady }
            };

            // ---- recent events/errors ----
            var events = new List<object>();
            if (manager != null && manager.RecentEvents != null)
            {
                int start = Mathf.Max(0, manager.RecentEvents.Count - 8);
                for (int i = start; i < manager.RecentEvents.Count; i++) events.Add(EventItem(manager.RecentEvents[i]));
            }
            var errors = new List<object>();
            if (manager != null && manager.RecentErrors != null)
            {
                int start = Mathf.Max(0, manager.RecentErrors.Count - 5);
                for (int i = start; i < manager.RecentErrors.Count; i++) errors.Add(ErrorItem(manager.RecentErrors[i]));
            }

            var root = new Dictionary<string, object>
            {
                { "schema_version", SchemaVersion },
                { "generated_at", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) },
                { "session_id", Trunc(manager != null ? manager.SessionId : "local", 64) ?? "local" },
                { "sequence", manager != null ? manager.NextStateSequence() : 0 },
                { "mode", xr ? "xr" : "desktop" },
                { "scene", new Dictionary<string, object>
                    {
                        { "name", Trunc(scene.name, 80) ?? "SampleScene" },
                        { "loaded", true },
                        { "ready", sceneReady }
                    }
                },
                { "player", new Dictionary<string, object>
                    {
                        { "position", Vec3(playerPos) },
                        { "yaw_deg", Round3(Clamp(yaw, -360f, 360f)) },
                        { "pitch_deg", Round3(Clamp(pitch, -90f, 90f)) },
                        { "horizontal_speed_mps", Round3(Clamp(speed, 0f, 20f)) },
                        { "moving", moving },
                        { "inspecting", inspecting },
                        { "menu_open", menuOpen },
                        { "input_blocked", inputBlocked }
                    }
                },
                { "hall", hall },
                { "exhibits", exhibits },
                { "targets", targets },
                { "guide", guide },
                { "ui", ui },
                { "task", task },
                { "environment", environment },
                { "capabilities", capabilities },
                { "recent_events", events },
                { "recent_errors", errors }
            };
            return root;
        }
    }
}