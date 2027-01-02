using UnityEngine;

namespace Museum.Preview
{
    /// <summary>
    /// 第一人称移动 + 跳跃。参数沿用本项目已实测的数值：
    /// CharacterController 半径 0.3 / 高 1.8 / stepOffset 0.35 / slopeLimit 45，
    /// 眼高 1.6，步行 4.0 m/s（Shift 7.0 m/s），空格跳跃。
    ///
    /// Step(...) 是纯推进函数，Update 只负责喂输入和 deltaTime，
    /// 因此可以在 Play 模式下用脚本逐个 Step 做自动化验证。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("引用")]
        public Transform cameraPivot;

        [Header("视角")]
        public float eyeHeight = 1.6f;
        public float mouseSensitivity = 3.0f;
        [Range(10f, 89f)] public float pitchLimit = 85f;

        [Header("移动")]
        [Tooltip("步行速度（m/s）。馆内尺度约 143×89 m，2.0 走过去太慢，默认 4.0。")]
        public float walkSpeed = 4.0f;

        [Tooltip("按住 Shift 的速度（m/s）。")]
        public float runSpeed = 7.0f;

        public float gravity = -12f;

        [Tooltip("加速度（m/s^2），给一个有限值可以避免起步/急停的突兀感，对晕动更友好。")]
        public float acceleration = 30f;

        [Header("跳跃")]
        public bool canJump = true;

        [Tooltip("跳跃最高点（米）。超过 0.86 才能自己跳上馆内平台的台阶，默认 0.9。")]
        public float jumpHeight = 0.9f;

        [Tooltip("离开地面后仍允许起跳的宽限时间（秒），避免刚下台阶按空格没反应。")]
        [Range(0f, 0.3f)] public float coyoteTime = 0.12f;

        [Tooltip("落地前提前按空格的缓冲时间（秒），落地瞬间自动起跳。")]
        [Range(0f, 0.3f)] public float jumpBufferTime = 0.12f;

        [Header("掉落保护")]
        [Tooltip("低于这个高度判定为落水/掉出场馆。送回『最近一次站稳的位置』，而不是直接回出生点。")]
        public float fallRecoverY = -1.5f;

        [Tooltip("记录最近站稳位置的间隔（秒）。0.25 秒足够，掉到水里最多回退一步。")]
        public float safeSampleInterval = 0.25f;

        [Tooltip("首次出生点；为空则回到进入 Play 时的位置。")]
        public Transform respawnPoint;

        [Header("边缘保护")]
        [Tooltip("前方地面比脚下低超过这个高度就挡住（0 = 关闭）。1.2 m 能走台阶/坡道，但不会一脚踩空掉进水池。")]
        public float ledgeGuardDrop = 1.2f;

        [Header("头显舒适操作")]
        [Tooltip("头显端右摇杆连续转向最大角速度（度/秒，R62 默认）")]
        public float xrTurnMaxDegPerSec = 110f;

        [Tooltip("连续转向起步角速度（度/秒），轻推微调")]
        public float xrTurnMinDegPerSec = 18f;

        [Tooltip("连续转向水平死区（低于该值不转）")]
        [Range(0.05f, 0.4f)] public float xrTurnDeadzone = 0.15f;

        [Tooltip("连续转向角速度平滑系数（越大越跟手）")]
        public float xrTurnSmooth = 12f;

        [Tooltip("右摇杆左右分段转向角度（度）。短促一拨转一格，回中后才能再次触发，减轻晕动。")]
        public float xrSnapTurnAngle = 30f;

        [Tooltip("右摇杆横向超过该值触发一次转向")]
        [Range(0.3f, 0.95f)] public float xrSnapThreshold = 0.65f;

        [Tooltip("右摇杆横向回落到该值以下才重新允许转向")]
        [Range(0.1f, 0.6f)] public float xrSnapRelease = 0.30f;

        [Tooltip("头显端摇杆起步 / 换向加速度（m/s²）。比桌面 30 更柔和，避免起步突兀，减轻晕动。")]
        public float xrAcceleration = 12f;

        [Tooltip("头显端松开摇杆 / 减速时的减速度（m/s²）。略高于起步加速度，停得干脆又不突兀。")]
        public float xrDeceleration = 16f;

        [Header("鼠标")]
        public bool lockCursorInDesktop = true;
        public KeyCode releaseCursorKey = KeyCode.Escape;

        CharacterController controller;
        PlayerInputRouter router;
        Vector3 horizontalVelocity;
        float verticalVelocity;
        float yaw;
        float pitch;
        float homeYaw;
        float coyoteTimer;
        float jumpBuffer;
        Vector3 startPosition;
        Camera cachedCamera;
        bool xrSprintLatched;
        bool xrSnapArmed = true;
        float xrTurnVelocity;

        Vector3 lastSafePosition;
        float safeSampleTimer;
        bool hasLastSafe;

        public bool CursorLocked => Cursor.lockState == CursorLockMode.Locked;
        public float CurrentYaw => yaw;
        public float CurrentPitch => pitch;
        /// <summary>重置视角 / 回正的目标朝向：出生点朝向或最近一次 SetLook（传送落点）设定的朝向。</summary>
        public float HomeYaw => homeYaw;
        public Vector3 HorizontalVelocity => horizontalVelocity;
        public bool XrSprintLatched => xrSprintLatched;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            router = GetComponent<PlayerInputRouter>();

            yaw = transform.eulerAngles.y;
            homeYaw = yaw;
            startPosition = transform.position;
            lastSafePosition = startPosition;
            hasLastSafe = true;
            if (cameraPivot != null)
            {
                cameraPivot.localPosition = new Vector3(0f, eyeHeight, 0f);
                cameraPivot.localRotation = Quaternion.identity;

                // 防止场景或外部脚本把相机子节点（PlayerCamera）移离眼位：
                // 第一人称的视点高度只由 cameraPivot + eyeHeight 决定，相机子节点保持零偏移。
                Camera childCamera = cameraPivot.GetComponentInChildren<Camera>(true);
                if (childCamera != null && childCamera.transform != cameraPivot)
                {
                    childCamera.transform.localPosition = Vector3.zero;
                    childCamera.transform.localRotation = Quaternion.identity;
                }
            }
        }

        void Start()
        {
            if (!Application.isPlaying) return;
            if (router != null && router.mode == InputMode.XR) return; // 头显端不需要锁鼠标
            if (lockCursorInDesktop) SetCursorLocked(true);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            // 场景导览菜单打开（及确认传送的同一帧）或 AI 自动寻路时冻结移动；AI 对话面板打开不阻断玩家 WASD 行走
            if (VrSceneMenu.BlocksPlayerMovement) { xrTurnVelocity = 0f; return; }

            HandleCursor();

            var input = router != null ? router.Active : null;
            if (input == null) return;

            Vector2 look = input.Look;
            Vector2 move = input.Move;
            bool run = input.RunHeld;
            bool jump = input.JumpDown;
            bool xrComfort = false;

            if (router != null && router.mode == InputMode.XR)
            {
                // 头显端：
                // - 左摇杆按下 L3 切换「快走/冲刺锁定」（R62 默认；Grip 已让位给左右轮盘，不再兼作快走）
                if (input.LeftStickClickDown && !NB9.AI.RuntimeAiManager.BlocksVrStickClicks)
                {
                    xrSprintLatched = !xrSprintLatched;
                    NB9.Exhibits.ExhibitWorldUI.Toast(xrSprintLatched ? "快走模式：开" : "快走模式：关");
                }
                run = xrSprintLatched;

                // - R62：右摇杆横向 = 连续平滑转向（带死区、柔和起步、按偏移量给角速度）；键位设置可切回 30° 分段
                float sx = look.x;
                if (VrKeyBindingProfile.ContinuousTurnEnabled)
                {
                    float abs = Mathf.Abs(sx);
                    float target = 0f;
                    if (abs > xrTurnDeadzone)
                    {
                        float n = Mathf.Clamp01((abs - xrTurnDeadzone) / Mathf.Max(0.01f, 0.95f - xrTurnDeadzone));
                        n = n * n * (3f - 2f * n);
                        target = Mathf.Sign(sx) * Mathf.Lerp(xrTurnMinDegPerSec, xrTurnMaxDegPerSec, n);
                    }
                    float k = 1f - Mathf.Exp(-Mathf.Max(0.01f, xrTurnSmooth) * Time.deltaTime);
                    xrTurnVelocity = Mathf.Lerp(xrTurnVelocity, target, k);
                    if (Mathf.Abs(xrTurnVelocity) > 0.05f) yaw += xrTurnVelocity * Time.deltaTime;
                }
                else
                {
                    xrTurnVelocity = 0f;
                    if (xrSnapArmed && Mathf.Abs(sx) >= xrSnapThreshold)
                    {
                        yaw += Mathf.Sign(sx) * xrSnapTurnAngle;
                        xrSnapArmed = false;
                        XrHaptics.Right(0.22f, 0.04f);
                    }
                    else if (!xrSnapArmed && Mathf.Abs(sx) <= xrSnapRelease)
                    {
                        xrSnapArmed = true;
                    }
                }

                // - 信息卡打开时 A/X 是「确认 / 放大观察」，不触发跳跃，避免按键功能冲突
                if (jump && NB9.Exhibits.ExhibitInfoPanel.AnyShown) jump = false;

                // - 移动方向跟随头部朝向（6DoF 转头后「前」就是看的方向，而不是身体固定朝向）
                //   并启用较柔和的加减速（xrAcceleration / xrDeceleration），降低起步与急停的晕动感
                move = HeadRelativeMove(move);
                look = Vector2.zero;
                xrComfort = true;
            }
            else if (lockCursorInDesktop && Cursor.lockState != CursorLockMode.Locked)
            {
                // 桌面模式下鼠标被释放（点导航/HUD）时不要跟着鼠标转视角，否则点场景条时画面乱甩
                look = Vector2.zero;
            }

            Step(move, look, Time.deltaTime, run, jump, xrComfort);
        }

        /// <summary>把相对身体朝向的摇杆输入换算成相对头部（相机水平朝向）的输入。</summary>
        Vector2 HeadRelativeMove(Vector2 moveInput)
        {
            if (moveInput.sqrMagnitude < 0.0001f || cameraPivot == null) return moveInput;
            if (cachedCamera == null) cachedCamera = cameraPivot.GetComponentInChildren<Camera>(true);
            if (cachedCamera == null) return moveInput;

            Vector3 gaze = cachedCamera.transform.forward;
            gaze.y = 0f;
            if (gaze.sqrMagnitude < 0.0001f) return moveInput;
            gaze.Normalize();

            Vector3 gazeRight = Vector3.Cross(Vector3.up, gaze);
            Vector3 worldWish = gazeRight * moveInput.x + gaze * moveInput.y;
            return new Vector2(
                Vector3.Dot(worldWish, transform.right),
                Vector3.Dot(worldWish, transform.forward));
        }

        void HandleCursor()
        {
            if (!lockCursorInDesktop) return;
            if (router != null && router.mode == InputMode.XR) return;

            if (Input.GetKeyDown(releaseCursorKey)) SetCursorLocked(false);
            // 鼠标停在导航条/工具按钮上时，点击交给 UI，不抢回视角锁定
            else if (!CursorLocked && Input.GetMouseButtonDown(0) && !PanoramaHUD.PointerOverUI) SetCursorLocked(true);
        }

        public void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        /// <summary>
        /// 直接设定朝向。外部（传送、出生点、自动化测试）改完 transform.rotation 后
        /// 必须调用它，否则下一帧 Step 会用内部 yaw 把旋转覆盖回去。
        /// </summary>
        public void SetLook(float yawDegrees, float pitchDegrees)
        {
            yaw = yawDegrees;
            homeYaw = yawDegrees; // 传送 / 出生设定朝向同时成为「重置视角」的回正目标
            pitch = Mathf.Clamp(pitchDegrees, -pitchLimit, pitchLimit);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        /// <summary>
        /// 重置视角（B/Y 在漫游无界面时触发）：
        /// 头显端读取头部追踪相对追踪原点的偏航角，反算身体 yaw，使相机世界朝向回到 homeYaw
        /// （出生点朝向或最近一次传送落点的推荐朝向），可纠正转头 / 分段转向后的朝向偏差；
        /// 桌面端仅把俯仰归零。
        /// </summary>
        public void RecenterView()
        {
            if (router == null) router = GetComponent<PlayerInputRouter>();
            bool xr = router != null && router.mode == InputMode.XR;
            if (!xr)
            {
                // 桌面端只把俯仰归零；不要走 SetLook（它会把 homeYaw 一起改掉，丢失回正目标）
                pitch = 0f;
                if (cameraPivot != null)
                    cameraPivot.localRotation = Quaternion.identity;
                return;
            }
            if (cachedCamera == null && cameraPivot != null)
                cachedCamera = cameraPivot.GetComponentInChildren<Camera>(true);
            float headYaw = 0f;
            if (cachedCamera != null)
                headYaw = Mathf.DeltaAngle(0f, cachedCamera.transform.localEulerAngles.y);

            // 相机世界偏航 ≈ 身体 yaw + 头部追踪偏航；令其等于 homeYaw 即 yaw = homeYaw - headYaw
            yaw = Mathf.Repeat(homeYaw - headYaw, 360f);
            pitch = 0f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.identity;
            Physics.SyncTransforms();
        }

        /// <summary>传送（会临时关闭 CharacterController，避免内部位置缓存把角色拉回原处）。</summary>
        public void Teleport(Vector3 position)
        {
            var cc = GetComponent<CharacterController>();
            if (cc != null)
            {
                bool wasEnabled = cc.enabled;
                cc.enabled = false;
                transform.position = position;
                cc.enabled = wasEnabled;
            }
            else
            {
                transform.position = position;
            }
            horizontalVelocity = Vector3.zero;
            verticalVelocity = 0f;
            coyoteTimer = 0f;
            jumpBuffer = 0f;
            Physics.SyncTransforms();
        }

        /// <summary>回到出生点（首次出生点标记优先）。</summary>
        public void Respawn()
        {
            Vector3 p = respawnPoint != null ? respawnPoint.position : startPosition;
            Teleport(new Vector3(p.x, p.y + 0.1f, p.z));
            lastSafePosition = p;
            hasLastSafe = true;
        }

        /// <summary>
        /// 掉水/掉出场景时的恢复：回到最近一次站稳的位置。
        /// 这样在桥边、馆外斜坡边缘失足只是退回一步，不会被突然扔回出生点。
        /// </summary>
        public void RecoverFromFall()
        {
            Vector3 basePoint = hasLastSafe ? lastSafePosition : (respawnPoint != null ? respawnPoint.position : startPosition);

            // 采样点可能停在岸沿/桥沿上（脚还踩着地面，身体已经悬空）。
            // 先沿来的方向后退几档找真正有地面的点，再往两侧找，最后才退回出生点。
            Vector3 back = horizontalVelocity.sqrMagnitude > 0.01f
                ? -horizontalVelocity.normalized
                : -transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, back);
            Vector3[] offsets =
            {
                back * 1.2f,
                back * 2.0f,
                Vector3.zero,
                side * 0.8f,
                -side * 0.8f,
                back * 2.8f,
                side * 1.6f,
                -side * 1.6f
            };

            Vector3 p = respawnPoint != null ? respawnPoint.position : startPosition;
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 candidate = basePoint + offsets[i];
                Vector3 ground;
                if (TryFindGround(candidate, out ground) && HasRoom(ground))
                {
                    p = ground;
                    break;
                }
            }

            Teleport(p + Vector3.up * 0.05f);
            lastSafePosition = p;
            hasLastSafe = true;
        }

        /// <summary>该点脚下 2 m 内是否真有地面（排除 -2 m 的兜底地板），返回地面高度。</summary>
        bool TryFindGround(Vector3 point, out Vector3 ground)
        {
            RaycastHit hit;
            if (Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out hit, 2.0f, ~0, QueryTriggerInteraction.Ignore)
                && hit.point.y > fallRecoverY + 0.3f)
            {
                ground = hit.point;
                return true;
            }
            ground = point;
            return false;
        }

        /// <summary>落脚点不能卡在墙/栏杆里。</summary>
        bool HasRoom(Vector3 point)
        {
            return !Physics.CheckCapsule(point + Vector3.up * 0.4f, point + Vector3.up * 1.5f, 0.24f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// 推进一帧。可在 Play 模式下从外部逐步调用做验证。
        /// xrComfort = true 时使用头显端更柔和的起步 / 停止加速度（桌面调用保持原参数，5 参数旧调用不变）。
        /// </summary>
        public void Step(Vector2 moveInput, Vector2 lookInput, float dt, bool run, bool jumpPressed = false, bool xrComfort = false)
        {
            if (dt <= 0f) return;
            if (controller == null) controller = GetComponent<CharacterController>();

            // --- 视角 ---
            if (lookInput.sqrMagnitude > 0f)
            {
                yaw += lookInput.x * mouseSensitivity;
                pitch -= lookInput.y * mouseSensitivity;
                pitch = Mathf.Clamp(pitch, -pitchLimit, pitchLimit);
            }

            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            // --- 跳跃请求（先缓存，落地瞬间也能兑现） ---
            if (jumpPressed && canJump) jumpBuffer = jumpBufferTime;

            // --- 水平位移 ---
            Vector3 wish = transform.right * moveInput.x + transform.forward * moveInput.y;
            if (wish.sqrMagnitude > 1f) wish.Normalize();

            float targetSpeed = run ? runSpeed : walkSpeed;
            Vector3 targetVelocity = wish * targetSpeed;

            float accelRate;
            float decelRate;
            if (controller.isGrounded)
            {
                accelRate = xrComfort ? xrAcceleration : acceleration;
                decelRate = xrComfort ? xrDeceleration : acceleration;
            }
            else
            {
                accelRate = decelRate = acceleration * 0.35f; // 空中保持原有操作性
            }
            float rate = targetVelocity.sqrMagnitude < horizontalVelocity.sqrMagnitude ? decelRate : accelRate;
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, rate * dt);

            // --- 边缘保护：在地面上不会主动走进 >1.2 m 的落差（水池/馆外虚空） ---
            if (ledgeGuardDrop > 0f && controller.isGrounded && horizontalVelocity.sqrMagnitude > 0.0025f)
            {
                Vector3 dir = horizontalVelocity.normalized;
                Vector3 feet = transform.position;
                RaycastHit probe;
                bool groundAhead =
                    Physics.Raycast(feet + Vector3.up * 0.35f + dir * 0.45f, Vector3.down, out probe,
                        ledgeGuardDrop + 0.35f, ~0, QueryTriggerInteraction.Ignore)
                    && probe.point.y > feet.y - ledgeGuardDrop;

                if (!groundAhead) horizontalVelocity = Vector3.zero;
            }

            // --- 重力 / 跳跃 ---
            if (controller.isGrounded)
            {
                if (verticalVelocity < 0f) verticalVelocity = -2f; // 轻微下压，保证 isGrounded 稳定
                coyoteTimer = coyoteTime;
            }
            else
            {
                coyoteTimer -= dt;
            }

            if (jumpBuffer > 0f && coyoteTimer > 0f)
            {
                verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(gravity) * Mathf.Max(0f, jumpHeight));
                jumpBuffer = 0f;
                coyoteTimer = 0f;
            }

            if (jumpBuffer > 0f) jumpBuffer -= dt;

            verticalVelocity += gravity * dt;

            Vector3 displacement = (horizontalVelocity + Vector3.up * verticalVelocity) * dt;
            controller.Move(displacement);

            // --- 记录最近站稳的位置（用于落水/掉落恢复） ---
            if (controller.isGrounded && transform.position.y > fallRecoverY + 0.1f)
            {
                safeSampleTimer -= dt;
                if (safeSampleTimer <= 0f)
                {
                    lastSafePosition = transform.position;
                    hasLastSafe = true;
                    safeSampleTimer = Mathf.Max(0.05f, safeSampleInterval);
                }
            }
            else
            {
                // 一旦离地就把采样清零，落地立刻记录，避免把空中位置当成安全点
                safeSampleTimer = 0f;
            }

            // --- 掉落保护：落水 / 掉出场馆时回最近落脚点 ---
            if (transform.position.y < fallRecoverY) RecoverFromFall();
        }
    }
}
