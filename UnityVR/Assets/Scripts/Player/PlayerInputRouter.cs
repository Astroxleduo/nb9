using UnityEngine;

namespace Museum.Preview
{
    /// <summary>
    /// 输入源路由：桌面键鼠 / XR 手柄二选一，每帧只 Poll 一次当前源。
    /// 玩家控制器和交互器都只从这里拿 IPlayerInput。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class PlayerInputRouter : MonoBehaviour
    {
        public static PlayerInputRouter Instance { get; private set; }

        [Header("输入源")]
        public InputMode mode = InputMode.Desktop;

        [Header("XR 映射")]
        [Tooltip("手柄上映射成『交互/开关门』的按键，接 Neo3 时改这里即可，门逻辑不用动。")]
        public XrInteractButton xrInteractButton = XrInteractButton.Trigger;

        [Tooltip("手柄上映射成『跳跃』的按键，默认 B/Y；不要和交互键设成同一个。")]
        public XrInteractButton xrJumpButton = XrInteractButton.SecondaryButton;

        [Tooltip("XR 下用摇杆推进角色；如果以后由 PICO rig 自己移动，把这个关掉。")]
        public bool xrStickMovesPlayer = true;

        [Tooltip("外部注入的输入源（自动化测试 / 演示）。为空时按 mode 选择键鼠或 XR。")]
        public IPlayerInput overrideInput;

        readonly DesktopInputProvider desktop = new DesktopInputProvider();
        readonly XrInputProvider xr = new XrInputProvider();

        public IPlayerInput Active
        {
            get
            {
                if (overrideInput != null) return overrideInput;
                return mode == InputMode.XR ? (IPlayerInput)xr : desktop;
            }
        }

        void Awake()
        {
            Instance = this;
            xr.Button = xrInteractButton;
            xr.JumpButton = xrJumpButton;
        }

        void Update()
        {
            xr.Button = xrInteractButton;
            xr.JumpButton = xrJumpButton;
            var input = Active;
            if (input != null) input.Poll();
        }

        public void SetMode(InputMode newMode)
        {
            mode = newMode;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
