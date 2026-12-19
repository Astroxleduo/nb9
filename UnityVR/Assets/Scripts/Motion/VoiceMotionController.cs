using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Museum.Preview;
using NB9.AI;
using NB9.Atmosphere;
using NB9.Exhibits;
using NB9.Quiz;
using NB9.Stamps;
using UnityEngine;

namespace NB9.Motion
{
    /// <summary>
    /// 语音移动执行器（离线、可随时打断）：
    /// - 处理“前进/后退/向左/向右 N 米”相对位移，使用 FirstPersonController.Step 平滑移动；
    /// - 按舒适节奏分段（每段 ≤1.8m 且约 0.4–0.6s，长者/亲子模式自动更短更慢）；
    /// - 执行前校验安全边界、目标点胶囊净空与路径遮挡；执行中遇到面板/检视/菜单模态、
    ///   用户任意移动/视角/交互输入、语音“停下”都会立即中断并恢复步行速度；
    /// - 不改展品/模型/场景 YAML；目标导航（move_to/teleport_to/turn）仍复用既有白名单工具与 RuntimeAiManager。
    /// </summary>
    [DefaultExecutionOrder(-24)]
    public class VoiceMotionController : MonoBehaviour
    {
        public const float SegmentMeters = 1.8f;
        public const float SegmentSeconds = 0.55f;
        public const float MinComfortSpeed = 1.8f;
        public const float MaxComfortSpeed = 3.4f;

        public static VoiceMotionController Instance { get; private set; }

        public bool IsMoving { get; private set; }
        public string ActiveDirection { get; private set; } = string.Empty;
        public string ActiveDirectionVerb { get; private set; } = string.Empty;
        public float ActiveDistance { get; private set; }
        public int CompletedSegments { get; private set; }
        public int TotalSegments { get; private set; }
        public string LastStopReason { get; private set; } = string.Empty;

        RuntimeAiManager manager;
        FirstPersonController controller;
        PlayerInputRouter router;
        Coroutine moveRoutine;
        float savedWalkSpeed = -1f;
        MotionStepState runState = new MotionStepState();

        Font hintFont;
        Texture2D hintWhite;
        GUIStyle hintStyle;
        bool hintStylesReady;
        int hintScaleKey = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static VoiceMotionController EnsureExists(RuntimeAiManager mgr = null, FirstPersonController fpc = null)
        {
            if (Instance != null)
            {
                Instance.Configure(mgr, fpc);
                return Instance;
            }
            VoiceMotionController existing = FindObjectOfType<VoiceMotionController>();
            if (existing != null)
            {
                Instance = existing;
                existing.Configure(mgr, fpc);
                return existing;
            }
            GameObject go = new GameObject("_VoiceMotionController");
            VoiceMotionController created = go.AddComponent<VoiceMotionController>();
            Instance = created;
            created.Configure(mgr, fpc);
            return created;
        }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (IsMoving) Stop("destroy");
            if (controller != null && savedWalkSpeed > 0f)
            {
                controller.walkSpeed = savedWalkSpeed;
                savedWalkSpeed = -1f;
            }
            if (Instance == this) Instance = null;
            if (hintFont != null) DestroySafe(hintFont);
            if (hintWhite != null) DestroySafe(hintWhite);
        }

        public void Configure(RuntimeAiManager mgr = null, FirstPersonController fpc = null)
        {
            if (mgr != null) manager = mgr;
            if (fpc != null) controller = fpc;
            if (manager == null) manager = RuntimeAiManager.Instance;
            if (manager == null) manager = FindObjectOfType<RuntimeAiManager>();
            if (controller == null && manager != null) controller = manager.Controller;
            if (router == null && manager != null) router = manager.Router;
            if (router == null) router = FindObjectOfType<PlayerInputRouter>();
            if (controller == null && router != null) controller = router.GetComponent<FirstPersonController>();
            if (controller == null) controller = FindObjectOfType<FirstPersonController>();
        }

        void Update()
        {
            if (!Application.isPlaying || !IsMoving) return;
            Configure();
            if (IsBlockedByModal())
            {
                Stop("modal");
                if (manager != null) manager.AddUiMessage("system", "打开面板/菜单，已停止语音移动。");
                return;
            }
            if (router != null && router.Active != null && (manager == null || !manager.IsPanelOpen))
            {
                IPlayerInput input = router.Active;
                if (input.Move.sqrMagnitude > 0.01f || input.Look.sqrMagnitude > 0.01f ||
                    input.InteractDown || input.JumpDown || input.MenuDown || input.BackDown)
                {
                    Stop("user_interrupt");
                    if (manager != null) manager.AddUiMessage("system", "检测到用户输入，已停止语音移动。");
                }
            }
        }

        /// <summary>把相对位移换算成世界方向（水平面内），供规划/测试复用。</summary>
        public static Vector3 DirectionVector(FirstPersonController controller, string direction, float yawDegrees = float.NaN)
        {
            if (controller == null) return Vector3.zero;
            Quaternion rot = float.IsNaN(yawDegrees)
                ? controller.transform.rotation
                : Quaternion.Euler(0f, yawDegrees, 0f);
            Vector3 forward = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            forward.y = 0f;
            right.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
            forward.Normalize();
            right.Normalize();
            switch (direction)
            {
                case "forward": return forward;
                case "back": return -forward;
                case "left": return -right;
                case "right": return right;
                default: return Vector3.zero;
            }
        }

        /// <summary>纯函数：按段长拆分路径点（y 保持起点高度，每段 ≤ segmentLength）。</summary>
        public static List<Vector3> BuildWaypoints(Vector3 start, Vector3 direction, float distance, float segmentLength)
        {
            var list = new List<Vector3>();
            if (distance <= 0.001f || direction.sqrMagnitude < 0.0001f) return list;
            Vector3 dir = new Vector3(direction.x, 0f, direction.z);
            if (dir.sqrMagnitude < 0.0001f) return list;
            dir.Normalize();
            float seg = Mathf.Clamp(segmentLength, 0.2f, 2f);
            int n = Mathf.CeilToInt(distance / seg);
            for (int i = 1; i <= n; i++)
            {
                float d = Mathf.Min(distance, i * seg);
                Vector3 p = start + dir * d;
                p.y = start.y;
                list.Add(p);
            }
            return list;
        }

        /// <summary>纯函数：校验范围与每个路径点（bounds/clear 可为 null，便于 Editor 探针用假坐标测试）。</summary>
        public static bool ValidatePlan(Vector3 start, Vector3 direction, float distance, float segmentLength,
            Func<Vector3, bool> boundsCheck, Func<Vector3, bool> pointClearCheck,
            out List<Vector3> waypoints, out string error)
        {
            waypoints = null;
            error = string.Empty;
            if (direction.sqrMagnitude < 0.0001f)
            {
                error = "invalid_direction";
                return false;
            }
            if (float.IsNaN(distance) || float.IsInfinity(distance) || distance < MotionCommandParser.MinStepMeters || distance > MotionCommandParser.MaxStepMeters)
            {
                error = "distance_out_of_range";
                return false;
            }
            if (boundsCheck != null && !boundsCheck(start))
            {
                error = "start_out_of_bounds";
                return false;
            }
            List<Vector3> pts = BuildWaypoints(start, direction, distance, segmentLength);
            if (pts == null || pts.Count == 0)
            {
                error = "empty_plan";
                return false;
            }
            for (int i = 0; i < pts.Count; i++)
            {
                if (boundsCheck != null && !boundsCheck(pts[i]))
                {
                    error = "target_out_of_bounds";
                    return false;
                }
                if (pointClearCheck != null && !pointClearCheck(pts[i]))
                {
                    error = "path_blocked";
                    return false;
                }
            }
            waypoints = pts;
            return true;
        }

        float ComputeComfortSpeed()
        {
            AtmosphereController atmo = AtmosphereController.Instance != null
                ? AtmosphereController.Instance
                : FindObjectOfType<AtmosphereController>();
            float modeScale = atmo != null && atmo.CurrentProfile != null
                ? Mathf.Clamp(atmo.CurrentProfile.movementSpeedScale, 0.5f, 1.2f)
                : 1f;
            return Mathf.Clamp(3.2f * modeScale, MinComfortSpeed, MaxComfortSpeed);
        }

        float ComputeSegmentLength(float comfortSpeed)
        {
            return Mathf.Clamp(comfortSpeed * SegmentSeconds, 0.9f, SegmentMeters);
        }

        bool IsBlockedByModal()
        {
            if (manager != null && manager.IsModalBlockingMovement) return true;
            if (manager != null && manager.IsPanelOpen) return true;
            if (VrSceneMenu.IsOpen || VrSceneMenu.BlocksInteraction) return true;
            if (QuizPanel.IsOpen || StampServicePanel.IsOpen || AtmospherePanel.IsOpen) return true;
            if (ExhibitInfoPanel.AnyShown) return true;
            return false;
        }

        bool IsOwnCollider(Collider c)
        {
            if (c == null || controller == null) return false;
            if (c.gameObject == controller.gameObject) return true;
            return c.transform != null && c.transform.IsChildOf(controller.transform);
        }

        bool IsPointClear(Vector3 point)
        {
            if (controller == null) return true;
            Vector3 a = point + Vector3.up * 0.4f;
            Vector3 b = point + Vector3.up * 1.5f;
            Collider[] hits = Physics.OverlapCapsule(a, b, 0.26f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i];
                if (c == null || c.isTrigger) continue;
                if (IsOwnCollider(c)) continue;
                return false;
            }
            return true;
        }

        bool IsCorridorClear(Vector3 from, Vector3 to)
        {
            if (controller == null) return true;
            Vector3 a = new Vector3(from.x, 0f, from.z);
            Vector3 b = new Vector3(to.x, 0f, to.z);
            Vector3 delta = b - a;
            float dist = delta.magnitude;
            if (dist < 0.05f) return true;
            Vector3 dir = delta / dist;
            // 用胸/腰两个高度的射线检查遮挡，忽略玩家自身碰撞体与触发器
            float[] heights = { 0.55f, 1.05f };
            for (int h = 0; h < heights.Length; h++)
            {
                RaycastHit[] hits = Physics.RaycastAll(a + Vector3.up * heights[h], dir, dist + 0.2f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++)
                {
                    Collider c = hits[i].collider;
                    if (c == null || c.isTrigger || IsOwnCollider(c)) continue;
                    return false;
                }
            }
            return true;
        }

        /// <summary>只校验并生成规划，不启动移动；供 Editor 探针与上层预检复用。</summary>
        public bool ValidateRelativeMove(string direction, float distance, out List<Vector3> waypoints, out string error, out float comfortSpeed)
        {
            Configure();
            waypoints = null;
            error = string.Empty;
            comfortSpeed = ComputeComfortSpeed();
            if (controller == null)
            {
                error = "玩家控制器不可用";
                return false;
            }
            if (string.IsNullOrEmpty(direction) || (direction != "forward" && direction != "back" && direction != "left" && direction != "right"))
            {
                error = "无效的移动方向";
                return false;
            }
            if (float.IsNaN(distance) || float.IsInfinity(distance) || distance < MotionCommandParser.MinStepMeters || distance > MotionCommandParser.MaxStepMeters)
            {
                error = "单次移动距离需在 0.2–5 米之间";
                return false;
            }
            if (IsBlockedByModal())
            {
                error = "面板/菜单/检视中暂不能移动";
                return false;
            }
            Vector3 worldDir = DirectionVector(controller, direction);
            if (worldDir.sqrMagnitude < 0.0001f)
            {
                error = "无效的移动方向";
                return false;
            }
            float segLen = ComputeSegmentLength(comfortSpeed);
            List<Vector3> pts;
            string planError;
            if (!ValidatePlan(controller.transform.position, worldDir, distance, segLen,
                manager != null ? (Func<Vector3, bool>)manager.InSafeBounds : DefaultSafeBounds,
                IsPointClear, out pts, out planError))
            {
                error = PlanErrorText(planError);
                return false;
            }
            // 逐段走廊检查（跳过目标点自身之外的遮挡）
            Vector3 prev = controller.transform.position;
            for (int i = 0; i < pts.Count; i++)
            {
                if (!IsCorridorClear(prev, pts[i]))
                {
                    error = "前方有障碍物，无法移动";
                    return false;
                }
                prev = pts[i];
            }
            waypoints = pts;
            return true;
        }

        static bool DefaultSafeBounds(Vector3 p)
        {
            return p.x >= -60f && p.x <= 60f && p.z >= -100f && p.z <= 100f && p.y >= -5f && p.y <= 25f;
        }

        static string PlanErrorText(string planError)
        {
            switch (planError)
            {
                case "start_out_of_bounds": return "当前位置在安全边界外，无法移动";
                case "target_out_of_bounds": return "目标点在展厅安全边界外";
                case "path_blocked": return "前方有障碍物，无法移动";
                default: return "无法规划移动路径（" + planError + "）";
            }
        }

        /// <summary>开始相对移动。message 成功时为进度提示，失败时为中文原因。</summary>
        public bool StartRelativeMove(string direction, float distance, out string message)
        {
            Configure();
            message = string.Empty;
            List<Vector3> waypoints;
            string error;
            float comfortSpeed;
            if (!ValidateRelativeMove(direction, distance, out waypoints, out error, out comfortSpeed))
            {
                message = error;
                return false;
            }
            if (!Application.isPlaying)
            {
                message = "仅在运行时执行移动";
                return false;
            }
            if (IsMoving) Stop("replaced");
            savedWalkSpeed = controller.walkSpeed;
            controller.walkSpeed = comfortSpeed;
            ActiveDirection = direction;
            ActiveDirectionVerb = MotionCommandParser.DirectionVerb(direction);
            ActiveDistance = distance;
            TotalSegments = waypoints.Count;
            CompletedSegments = 0;
            LastStopReason = string.Empty;
            runState.Begin(TotalSegments);
            IsMoving = true;
            moveRoutine = StartCoroutine(RelativeMoveRoutine(waypoints, direction, comfortSpeed));
            message = "正在" + ActiveDirectionVerb + " " + distance.ToString("0.#", CultureInfo.InvariantCulture) +
                      " 米（" + TotalSegments + " 段）；随时说「停下」可立即停止。";
            if (manager != null) manager.RecordEvent("motion_start", ActiveDirectionVerb + " " + distance.ToString("0.#", CultureInfo.InvariantCulture) + "m/" + TotalSegments + "段");
            return true;
        }

        IEnumerator RelativeMoveRoutine(List<Vector3> waypoints, string direction, float comfortSpeed)
        {
            string reason = "completed";
            for (int i = 0; i < waypoints.Count; i++)
            {
                if (!IsMoving || runState == null || !runState.IsMoving) yield break;
                if (IsBlockedByModal()) { reason = "modal"; break; }
                Vector3 segStart = controller.transform.position;
                Vector3 target = waypoints[i];
                target.y = segStart.y;
                Vector3 delta = target - segStart;
                delta.y = 0f;
                float segLen = delta.magnitude;
                if (segLen < 0.03f)
                {
                    if (runState.CompleteSegment()) CompletedSegments = runState.CompletedSegments;
                    continue;
                }
                Vector3 dir = delta / segLen;
                if (!IsCorridorClear(segStart, target)) { reason = "blocked"; break; }

                // 用摇杆相对输入驱动 FirstPersonController.Step（保留其地面/边缘保护与碰撞滑动）
                float ix = Vector3.Dot(dir, controller.transform.right);
                float iy = Vector3.Dot(dir, controller.transform.forward);
                float maxDuration = Mathf.Max(0.25f, segLen / Mathf.Max(0.8f, comfortSpeed) * 1.9f + 0.2f);
                float elapsed = 0f;
                float noProgress = 0f;
                Vector3 lastPos = controller.transform.position;
                bool xr = router != null && router.mode == InputMode.XR;
                while (elapsed < maxDuration)
                {
                    if (!IsMoving || runState == null || !runState.IsMoving) yield break;
                    if (IsBlockedByModal()) { reason = "modal"; break; }
                    Vector3 cur = controller.transform.position;
                    float remaining = Vector3.Distance(new Vector3(cur.x, 0f, cur.z), new Vector3(target.x, 0f, target.z));
                    if (remaining < 0.1f) break;
                    if (manager != null && !manager.InSafeBounds(cur)) { reason = "out_of_bounds"; break; }
                    controller.Step(new Vector2(ix, iy), Vector2.zero, Time.deltaTime, false, false, xr);
                    elapsed += Time.deltaTime;
                    Vector3 after = controller.transform.position;
                    if (Vector3.Distance(after, lastPos) < 0.002f) noProgress += Time.deltaTime;
                    else { noProgress = 0f; lastPos = after; }
                    if (noProgress > 0.55f) { reason = "blocked"; break; }
                    yield return null;
                }
                if (reason != "completed") break;
                if (runState.CompleteSegment()) CompletedSegments = runState.CompletedSegments;
                if (i < waypoints.Count - 1) yield return new WaitForSecondsRealtime(0.12f);
            }

            bool completedNormally = reason == "completed" && runState != null && runState.IsFinished;
            IsMoving = false;
            moveRoutine = null;
            CompletedSegments = runState != null ? runState.CompletedSegments : CompletedSegments;
            if (controller != null)
            {
                controller.Teleport(controller.transform.position);
                if (savedWalkSpeed > 0f)
                {
                    controller.walkSpeed = savedWalkSpeed;
                    savedWalkSpeed = -1f;
                }
            }
            if (completedNormally)
            {
                LastStopReason = "completed";
                if (manager != null)
                {
                    string msg = "已" + ActiveDirectionVerb + " " + ActiveDistance.ToString("0.#", CultureInfo.InvariantCulture) + " 米。";
                    manager.RecordEvent("move_completed", msg);
                    manager.AddUiMessage("assistant", msg);
                }
            }
            else
            {
                LastStopReason = reason;
                if (runState != null) runState.Interrupt(reason);
                if (manager != null && reason != "destroy" && reason != "replaced")
                {
                    manager.RecordEvent("interrupt", "语音移动受阻: " + reason);
                    manager.AddUiMessage("system", reason == "modal" ? "打开面板/菜单，已停止语音移动。" :
                        (reason == "out_of_bounds" ? "接近安全边界，已停止语音移动。" : "前方受阻，已停止语音移动。"));
                }
            }
        }

        /// <summary>立即停止（语音“停下”/用户输入/模态/销毁）；返回是否确实停止了移动。</summary>
        public bool Stop(string reason)
        {
            if (!IsMoving)
            {
                LastStopReason = string.IsNullOrEmpty(reason) ? LastStopReason : reason;
                return false;
            }
            if (moveRoutine != null) StopCoroutine(moveRoutine);
            moveRoutine = null;
            IsMoving = false;
            LastStopReason = string.IsNullOrEmpty(reason) ? "stopped" : reason;
            if (runState != null) runState.Interrupt(LastStopReason);
            if (controller != null)
            {
                controller.Teleport(controller.transform.position);
                if (savedWalkSpeed > 0f)
                {
                    controller.walkSpeed = savedWalkSpeed;
                    savedWalkSpeed = -1f;
                }
            }
            if (manager != null) manager.RecordEvent("interrupt", "语音移动停止: " + LastStopReason);
            return true;
        }

        public string DescribeActive()
        {
            if (!IsMoving) return string.Empty;
            return ActiveDirectionVerb + " " + ActiveDistance.ToString("0.#", CultureInfo.InvariantCulture) +
                   " 米（" + CompletedSegments + "/" + Mathf.Max(1, TotalSegments) + " 段）";
        }

        void EnsureHintStyles()
        {
            float s = Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.25f);
            int key = Mathf.RoundToInt(s * 100f);
            if (hintStylesReady && key == hintScaleKey) return;
            hintScaleKey = key;
            if (hintFont == null)
            {
                hintFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "SimSun", "Arial" }, 14);
                if (hintFont == null) hintFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            if (hintWhite == null)
            {
                hintWhite = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                hintWhite.SetPixel(0, 0, Color.white);
                hintWhite.Apply();
                hintWhite.hideFlags = HideFlags.HideAndDontSave;
            }
            hintStyle = new GUIStyle
            {
                font = hintFont,
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(13f * s),
                wordWrap = false
            };
            hintStyle.normal.textColor = new Color(0.98f, 0.94f, 0.84f, 0.98f);
            hintStylesReady = true;
        }

        void OnGUI()
        {
            if (!Application.isPlaying || !IsMoving) return;
            if (router != null && router.mode == InputMode.XR) return;
            EnsureHintStyles();
            if (hintStyle == null || hintWhite == null) return;
            float s = Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.25f);
            string text = "语音移动：" + DescribeActive() + " · 说「停下」可立即停止";
            float w = Mathf.Min(Screen.width - 32f, 460f * s);
            float h = 34f * s;
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height - h - 18f * s, w, h);
            Color prev = GUI.color;
            GUI.color = new Color(0.05f, 0.065f, 0.08f, 0.86f);
            GUI.DrawTexture(r, hintWhite);
            GUI.color = prev;
            GUI.Label(r, text, hintStyle);
        }

        static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}