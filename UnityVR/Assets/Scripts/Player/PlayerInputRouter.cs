using UnityEngine;
using UnityEngine.SpatialTracking;
using UnityEngine.XR;

namespace Museum.Preview
{
    /// <summary>
    /// 输入源路由：桌面键鼠 / XR 手柄二选一，每帧只 Poll 一次当前源。
    /// 玩家控制器和交互器都只从这里拿 IPlayerInput。
    ///
    /// 头显端：启动时若检测到 XR 设备已激活（PICO Neo3 真机 / XR 模拟器），自动切到 XR 模式，
    /// 并给主相机补上仅旋转的头部追踪（TrackedPoseDriver.RotationOnly），
    /// 位置仍由 FirstPersonController 的摇杆移动控制，避免和场景已有眼高叠加。
    /// 桌面编辑器里没有 XR 设备，保持 Desktop 模式，行为与之前一致。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PlayerInputRouter : MonoBehaviour
    {
        public static PlayerInputRouter Instance { get; private set; }

        [Header("输入源")]
        public InputMode mode = InputMode.Desktop;

        [Header("XR 映射")]
        [Tooltip("手柄上映射成『交互 / 确认』的按键（默认扳机），门与展品逻辑不用动。")]
        public XrInteractButton xrInteractButton = XrInteractButton.Trigger;

        [Tooltip("手柄上映射成『主操作 / 跳跃 / 确认』的按键（默认 A / X），不要和交互键设成同一个。")]
        public XrInteractButton xrPrimaryButton = XrInteractButton.PrimaryButton;

        [Tooltip("手柄上映射成『返回 / 关闭』的按键（默认 B / Y），不要和交互键设成同一个。")]
        public XrInteractButton xrBackButton = XrInteractButton.SecondaryButton;

        [Tooltip("XR 下用摇杆推进角色；如果以后由 PICO rig 自己移动，把这个关掉。双摇杆平滑加减速见 FirstPersonController.xrAcceleration / xrDeceleration。")]
        public bool xrStickMovesPlayer = true;

        [Tooltip("检测到 XR 设备时自动切到 XR 模式（真机必需；编辑器无设备不会触发）。")]
        public bool autoDetectXr = true;

        [Tooltip("外部注入的输入源（自动化测试 / 演示）。为空时按 mode 选择键鼠或 XR。")]
        public IPlayerInput overrideInput;

        readonly DesktopInputProvider desktop = new DesktopInputProvider();
        readonly XrInputProvider xr = new XrInputProvider();
        bool xrTrackingApplied;

        public IPlayerInput Active
        {
            get
            {
                if (overrideInput != null) return overrideInput;
                return mode == InputMode.XR ? (IPlayerInput)xr : desktop;
            }
        }

        public bool IsXrMode { get { return mode == InputMode.XR; } }

        void Awake()
        {
            Instance = this;
            SyncXrButtons();
            if (autoDetectXr) TryAutoDetectXr();
        }

        void Start()
        {
            // 某些 XR 运行时在场景加载后的第一帧才报告设备激活，Start 再确认一次
            if (autoDetectXr) TryAutoDetectXr();
            if (mode == InputMode.XR)
            {
                EnsureHeadTracking();
                VrPerformance.Ensure();
            }
        }

        void SyncXrButtons()
        {
            xr.Button = xrInteractButton;
            xr.JumpButton = xrPrimaryButton;
            xr.BackButton = xrBackButton;
        }

        void Update()
        {
            SyncXrButtons();
            var input = Active;
            if (input != null) input.Poll();
        }

        void TryAutoDetectXr()
        {
            if (mode == InputMode.XR) return;
            bool active = XRSettings.isDeviceActive;
            if (!active)
            {
                // 编辑器里通过 XR 模拟/真机 Link 启动时，isDeviceActive 可能稍晚才变 true，
                // 但 loadedDeviceName 已非空也说明 XR 已被加载。
                active = Application.isMobilePlatform && !string.IsNullOrEmpty(XRSettings.loadedDeviceName) && XRSettings.enabled;
            }
            if (!active) return;
            SetMode(InputMode.XR);
            Debug.Log("[XR] 检测到头显设备（" + (XRSettings.loadedDeviceName ?? "unknown") + "），输入自动切换到 XR 模式");
        }

        public void SetMode(InputMode newMode)
        {
            mode = newMode;
            if (mode == InputMode.XR)
            {
                EnsureHeadTracking();
                VrPerformance.Ensure();
            }
        }

        /// <summary>
        /// 给主相机加/补仅旋转的头部追踪。只旋转不移动：
        /// 相机层级已由 FirstPersonController 维持眼高（CameraPivot y=1.6），转动头部即可环视/瞄准展品。
        /// </summary>
        void EnsureHeadTracking()
        {
            if (xrTrackingApplied) return;
            Camera cam = GetComponentInChildren<Camera>(true);
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            TrackedPoseDriver tpd = cam.GetComponent<TrackedPoseDriver>();
            if (tpd == null) tpd = cam.gameObject.AddComponent<TrackedPoseDriver>();
            tpd.SetPoseSource(TrackedPoseDriver.DeviceType.GenericXRDevice, TrackedPoseDriver.TrackedPose.Center);
            tpd.trackingType = TrackedPoseDriver.TrackingType.RotationOnly;
            tpd.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            tpd.UseRelativeTransform = false;
            xrTrackingApplied = true;
            Debug.Log("[XR] 已启用头部旋转追踪（" + cam.name + "）");
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
