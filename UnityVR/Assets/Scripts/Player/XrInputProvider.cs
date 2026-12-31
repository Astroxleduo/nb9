using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Museum.Preview
{
    /// <summary>
    /// PICO / XR 手柄输入。这里只用 UnityEngine.XR 的通用 API（CommonUsages / InputDeviceCharacteristics），
    /// 不写死 PICO 的命名空间，换 XR 插件也不用改这个文件。
    ///
    /// PICO Neo3 双 6DoF 手柄按键约定（每个按键都有独立作用，互不冲突）：
    /// - 左摇杆（primary2DAxis）→ Move：漫游移动；放大观察中 Y 轴缩放；场景菜单/功能面板中上下选择
    /// - 右摇杆（primary2DAxis）→ Look：漫游左右 30° 分段转向（FirstPersonController）；
    ///   放大观察中 X 轴左右旋转、Y 轴上下旋转；功能面板中左右切换选项
    /// - 扳机 Trigger（任一）→ InteractHeld / InteractDown：交互 / 确认；功能面板中按住说话（AI 语音）
    /// - 右手 A（PrimaryButton）→ RightPrimaryDown / JumpDown：漫游跳跃、信息卡进入观察、观察复位、菜单确认
    /// - 左手 X（PrimaryButton）→ LeftPrimaryDown：漫游中打开/关闭「快捷功能面板」
    /// - B / Y（SecondaryButton）→ BackDown：返回 / 关闭（面板、观察、菜单）；漫游无界面时重置视角（回正）
    /// - 菜单键 ≡（menuButton）→ MenuDown：暂停 / 场景导览菜单 开/关；拆解中切换 2026/旧版
    /// - 左摇杆按下（primary2DAxisClick）→ LeftStickClickDown：快走锁定 / 观察快速缩放 / 菜单定位当前
    /// - 右摇杆按下（右手的 primary2DAxisClick）→ RightStickClickDown：返回上一处 / 观察自动旋转 / 拆解播放暂停
    /// - 握持键 Grip（任一，按住）→ RunHeld：快走加速 / 观察精细旋转与缩放
    ///
    /// 找不到左右手区分时退化为：第一个手柄给 Move，第二个给 Look；只有一个手柄时 Look 读 secondary2DAxis。
    /// 接 Neo3 的用法：PlayerInputRouter.mode 在头显运行时会自动切到 XR，也可手动指定。
    /// </summary>
    public class XrInputProvider : IPlayerInput
    {
        public XrInteractButton Button = XrInteractButton.Trigger;
        public XrInteractButton JumpButton = XrInteractButton.PrimaryButton;
        public XrInteractButton BackButton = XrInteractButton.SecondaryButton;
        [Tooltip("摇杆死区，低于该值视为回中")]
        [Range(0f, 0.5f)] public float deadzone = 0.15f;
        [Tooltip("Y/B 短按判定阈值（秒）：短按仍为返回/回正；按住达到该时长由 VrRadialMenu 打开转盘轮盘")]
        public float secondaryHoldSeconds = 0.28f;

        static readonly List<InputDevice> buffer = new List<InputDevice>();
        static bool devicesDirty = true;
        static bool deviceEventsHooked;
        static float lastDeviceQuery = -10f;
        const float DeviceRefreshInterval = 0.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            buffer.Clear();
            devicesDirty = true;
            deviceEventsHooked = false;
            lastDeviceQuery = -10f;
        }

        static void HookDeviceEvents()
        {
            if (deviceEventsHooked) return;
            deviceEventsHooked = true;
            // 手柄连接 / 断开时立即标记缓存失效；平时靠 0.5 s 兜底刷新，避免每帧向原生层查询设备列表
            InputDevices.deviceConnected += OnDeviceChanged;
            InputDevices.deviceDisconnected += OnDeviceChanged;
        }

        static void OnDeviceChanged(InputDevice device)
        {
            devicesDirty = true;
        }

        Vector2 move;
        Vector2 look;
        bool run;
        bool interactDown;
        bool interactHeld;
        bool leftPrimaryDown;
        bool rightPrimaryDown;
        bool jumpDown;
        bool backDown;
        bool menuDown;
        bool leftStickClickDown;
        bool rightStickClickDown;
        bool leftSecondaryHeld;
        bool rightSecondaryHeld;
        bool leftSecondaryDown;
        bool rightSecondaryDown;
        bool leftSecondaryUp;
        bool rightSecondaryUp;

        bool interactHeldPrev;
        bool leftPrimaryHeldPrev;
        bool rightPrimaryHeldPrev;
        bool menuHeldPrev;
        bool leftClickPrev;
        bool rightClickPrev;
        bool leftSecPrev;
        bool rightSecPrev;
        float leftSecDownTime;
        float rightSecDownTime;

        public Vector2 Move => move;
        /// <summary>右摇杆增量（x 左右、y 上下）：漫游分段转向，放大观察旋转展品。</summary>
        public Vector2 Look => look;
        public bool RunHeld => run;
        public bool InteractDown => interactDown;
        public bool InteractHeld => interactHeld;
        public bool LeftPrimaryDown => leftPrimaryDown;
        public bool RightPrimaryDown => rightPrimaryDown;
        public bool JumpDown => jumpDown;
        public bool BackDown => backDown;
        public bool MenuDown => menuDown;
        public bool LeftStickClickDown => leftStickClickDown;
        public bool RightStickClickDown => rightStickClickDown;
        public bool LeftSecondaryHeld => leftSecondaryHeld;
        public bool RightSecondaryHeld => rightSecondaryHeld;
        public bool LeftSecondaryDown => leftSecondaryDown;
        public bool RightSecondaryDown => rightSecondaryDown;
        public bool LeftSecondaryUp => leftSecondaryUp;
        public bool RightSecondaryUp => rightSecondaryUp;

        static bool HasCharacteristic(InputDevice device, InputDeviceCharacteristics flag)
        {
            return device.isValid && (device.characteristics & flag) != 0;
        }

        static void CollectControllers(List<InputDevice> list)
        {
            HookDeviceEvents();
            if (!devicesDirty && Time.unscaledTime - lastDeviceQuery < DeviceRefreshInterval) return;
            devicesDirty = false;
            lastDeviceQuery = Time.unscaledTime;
            list.Clear();
            InputDevices.GetDevicesWithCharacteristics(
                InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.HeldInHand, list);
            if (list.Count == 0)
                InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, list);
        }

        static bool Feature(InputDevice device, InputFeatureUsage<bool> usage)
        {
            if (!device.isValid) return false;
            bool value;
            return device.TryGetFeatureValue(usage, out value) && value;
        }

        static Vector2 Axis(InputDevice device, InputFeatureUsage<Vector2> usage)
        {
            if (!device.isValid) return Vector2.zero;
            Vector2 value;
            return device.TryGetFeatureValue(usage, out value) ? value : Vector2.zero;
        }

        bool ReadButtonHeld(InputDevice device, XrInteractButton which)
        {
            switch (which)
            {
                case XrInteractButton.Trigger: return Feature(device, CommonUsages.triggerButton);
                case XrInteractButton.PrimaryButton: return Feature(device, CommonUsages.primaryButton);
                case XrInteractButton.SecondaryButton: return Feature(device, CommonUsages.secondaryButton);
                case XrInteractButton.GripButton: return Feature(device, CommonUsages.gripButton);
                case XrInteractButton.Primary2DAxisClick: return Feature(device, CommonUsages.primary2DAxisClick);
            }
            return false;
        }

        Vector2 Deadzoned(Vector2 axis)
        {
            return axis.magnitude < deadzone ? Vector2.zero : axis;
        }

        void ResetAll()
        {
            move = Vector2.zero;
            look = Vector2.zero;
            run = false;
            interactDown = false;
            interactHeld = false;
            leftPrimaryDown = false;
            rightPrimaryDown = false;
            jumpDown = false;
            backDown = false;
            menuDown = false;
            leftStickClickDown = false;
            rightStickClickDown = false;
            leftSecondaryHeld = false;
            rightSecondaryHeld = false;
            leftSecondaryDown = false;
            rightSecondaryDown = false;
            leftSecondaryUp = false;
            rightSecondaryUp = false;
            interactHeldPrev = false;
            leftPrimaryHeldPrev = false;
            rightPrimaryHeldPrev = false;
            menuHeldPrev = false;
            leftClickPrev = false;
            rightClickPrev = false;
            leftSecPrev = false;
            rightSecPrev = false;
            leftSecDownTime = 0f;
            rightSecDownTime = 0f;
        }

        public void Poll()
        {
            CollectControllers(buffer);
            int count = buffer.Count;
            if (count == 0)
            {
                ResetAll();
                return;
            }

            InputDevice left = default(InputDevice);
            InputDevice right = default(InputDevice);
            for (int i = 0; i < count; i++)
            {
                InputDevice d = buffer[i];
                if (!left.isValid && HasCharacteristic(d, InputDeviceCharacteristics.Left)) left = d;
                else if (!right.isValid && HasCharacteristic(d, InputDeviceCharacteristics.Right)) right = d;
            }
            if (!left.isValid && !right.isValid)
            {
                // 手柄没上报左右手：按设备顺序分配，单手柄时左右都用它
                left = buffer[0];
                right = count > 1 ? buffer[1] : default(InputDevice);
            }
            else
            {
                if (!left.isValid) left = right;
                if (!right.isValid) right = left;
            }

            // 左摇杆移动 / 缩放 / 菜单选择
            move = Deadzoned(Axis(left, CommonUsages.primary2DAxis));
            // 右摇杆转向 / 观察旋转；单手柄时退化为副摇杆（没有则为 0）
            if (right.isValid && right != left)
                look = Deadzoned(Axis(right, CommonUsages.primary2DAxis));
            else
                look = Deadzoned(Axis(right, CommonUsages.secondary2DAxis));

            // 扳机 / 菜单键 / 握持键：任意一只手的对应键都算（按边沿触发）；扳机同时输出「按住」状态
            bool interactAnyHeld = false;
            bool menuHeld = false;
            bool gripHeld = false;
            for (int i = 0; i < count; i++)
            {
                InputDevice d = buffer[i];
                if (ReadButtonHeld(d, Button)) interactAnyHeld = true;
                if (Feature(d, CommonUsages.menuButton)) menuHeld = true;
                if (Feature(d, CommonUsages.gripButton)) gripHeld = true;
            }

            interactDown = interactAnyHeld && !interactHeldPrev;
            interactHeld = interactAnyHeld;
            interactHeldPrev = interactAnyHeld;
            menuDown = menuHeld && !menuHeldPrev;
            menuHeldPrev = menuHeld;

            // 主按键分左右手：右手 A = 跳跃 / 确认；左手 X = 快捷功能面板（漫游中单独可用）
            // 单手柄时把主按键当作右手 A，避免功能面板和跳跃抢同一个键
            bool singleController = left.isValid && right == left;
            bool leftPrimary = !singleController && left.isValid && ReadButtonHeld(left, JumpButton);
            bool rightPrimary = singleController
                ? ReadButtonHeld(left, JumpButton)
                : (right.isValid && right != left && ReadButtonHeld(right, JumpButton));
            leftPrimaryDown = leftPrimary && !leftPrimaryHeldPrev;
            rightPrimaryDown = rightPrimary && !rightPrimaryHeldPrev;
            leftPrimaryHeldPrev = leftPrimary;
            rightPrimaryHeldPrev = rightPrimary;
            jumpDown = rightPrimaryDown;

            // 左手 Y / 右手 B：单独检测以区分「短按返回/回正」与「长按转盘轮盘」。
            // 短按在松开帧产生 BackDown；长按（>= secondaryHoldSeconds）不产生 BackDown，由 VrRadialMenu 接管。
            bool leftSec = left.isValid && Feature(left, CommonUsages.secondaryButton);
            bool rightSec = right.isValid && right != left && Feature(right, CommonUsages.secondaryButton);
            leftSecondaryHeld = leftSec;
            rightSecondaryHeld = rightSec;
            leftSecondaryDown = leftSec && !leftSecPrev;
            rightSecondaryDown = rightSec && !rightSecPrev;
            leftSecondaryUp = !leftSec && leftSecPrev;
            rightSecondaryUp = !rightSec && rightSecPrev;
            if (leftSecondaryDown) leftSecDownTime = Time.unscaledTime;
            if (rightSecondaryDown) rightSecDownTime = Time.unscaledTime;
            bool shortTap = (leftSecondaryUp && Time.unscaledTime - leftSecDownTime < secondaryHoldSeconds) ||
                            (rightSecondaryUp && Time.unscaledTime - rightSecDownTime < secondaryHoldSeconds);
            backDown = shortTap;
            leftSecPrev = leftSec;
            rightSecPrev = rightSec;

            // 左右摇杆按下：L3（左手）、R3（右手）；单手柄只算 L3
            bool leftClick = left.isValid && Feature(left, CommonUsages.primary2DAxisClick);
            bool rightClick = right.isValid && right != left && Feature(right, CommonUsages.primary2DAxisClick);
            leftStickClickDown = leftClick && !leftClickPrev;
            leftClickPrev = leftClick;
            rightStickClickDown = rightClick && !rightClickPrev;
            rightClickPrev = rightClick;

            // 握持键按住加速（若握持键被重映射成其他功能则不重复占用）
            bool gripUsedElsewhere = Button == XrInteractButton.GripButton ||
                                     JumpButton == XrInteractButton.GripButton ||
                                     BackButton == XrInteractButton.GripButton;
            run = gripHeld && !gripUsedElsewhere;
        }
    }
}
