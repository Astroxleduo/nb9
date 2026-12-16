using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Museum.Preview
{
    /// <summary>
    /// PICO / XR 手柄输入。这里只用 UnityEngine.XR 的通用 API（CommonUsages / InputDeviceCharacteristics），
    /// 不写死 PICO 的命名空间，换 XR 插件也不用改这个文件。
    ///
    /// 按键约定（Neo3 左/右手柄各一个摇杆）：
    /// - 左摇杆（primary2DAxis）→ Move（漫游移动；放大观察中 Y 轴缩放）
    /// - 右摇杆（primary2DAxis）→ Look（放大观察中 X 左右旋转、Y 上下旋转；普通漫游时头显朝向由头部追踪提供）
    /// - 扳机（默认）→ 交互/确认；B/Y（默认 SecondaryButton）→ 返回/关闭
    /// 找不到左右手区分时退化为：第一个手柄给 Move，第二个给 Look；只有一个手柄时 Look 读 secondary2DAxis。
    ///
    /// 接 Neo3 的用法：PlayerInputRouter.mode 在头显运行时会自动切到 XR，也可手动指定。
    /// </summary>
    public class XrInputProvider : IPlayerInput
    {
        public XrInteractButton Button = XrInteractButton.Trigger;
        public XrInteractButton JumpButton = XrInteractButton.SecondaryButton;
        [Tooltip("摇杆死区，低于该值视为回中")]
        [Range(0f, 0.5f)] public float deadzone = 0.15f;

        static readonly List<InputDevice> buffer = new List<InputDevice>();

        Vector2 move;
        Vector2 look;
        bool run;
        bool interactDown;
        bool interactHeldPrev;
        bool jumpDown;
        bool jumpHeldPrev;

        public Vector2 Move => move;
        /// <summary>右摇杆增量（x 左右、y 上下），放大观察时用于旋转展品；普通漫游中头部朝向由头显提供。</summary>
        public Vector2 Look => look;
        public bool RunHeld => run;
        public bool InteractDown => interactDown;
        public bool JumpDown => jumpDown;

        static bool HasCharacteristic(InputDevice device, InputDeviceCharacteristics flag)
        {
            return device.isValid && (device.characteristics & flag) != 0;
        }

        static void CollectControllers(List<InputDevice> list)
        {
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

        public void Poll()
        {
            CollectControllers(buffer);
            int count = buffer.Count;
            if (count == 0)
            {
                move = Vector2.zero;
                look = Vector2.zero;
                run = false;
                interactDown = false;
                jumpDown = false;
                interactHeldPrev = false;
                jumpHeldPrev = false;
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

            // 左摇杆移动 / 缩放
            move = Deadzoned(Axis(left, CommonUsages.primary2DAxis));
            // 右摇杆旋转；单手柄时退化为副摇杆（没有则为 0）
            if (right.isValid && right != left)
                look = Deadzoned(Axis(right, CommonUsages.primary2DAxis));
            else
                look = Deadzoned(Axis(right, CommonUsages.secondary2DAxis));

            // 任意一只手的映射键都能触发交互 / 返回
            bool held = false;
            bool jumpHeld = false;
            for (int i = 0; i < count; i++)
            {
                if (ReadButtonHeld(buffer[i], Button)) held = true;
                if (ReadButtonHeld(buffer[i], JumpButton)) jumpHeld = true;
            }
            interactDown = held && !interactHeldPrev;
            interactHeldPrev = held;
            jumpDown = jumpHeld && !jumpHeldPrev;
            jumpHeldPrev = jumpHeld;

            run = Feature(left, CommonUsages.gripButton) && Button != XrInteractButton.GripButton;
        }
    }
}
