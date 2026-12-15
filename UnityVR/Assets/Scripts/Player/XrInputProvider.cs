using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Museum.Preview
{
    /// <summary>
    /// PICO / XR 手柄输入。这里只用 UnityEngine.XR 的通用 API（CommonUsages），
    /// 不写死 PICO 的命名空间，所以以后换 XR 插件也不用改这个文件。
    ///
    /// 接 Neo3 的用法：PlayerInputRouter.mode 改成 XR，
    /// 再把 xrInteractButton 设成想用的键（默认 Trigger），
    /// 门的开关逻辑完全复用，不需要另写一套。
    /// </summary>
    public class XrInputProvider : IPlayerInput
    {
        public XrInteractButton Button = XrInteractButton.Trigger;
        public XrInteractButton JumpButton = XrInteractButton.SecondaryButton;

        static readonly List<InputDevice> buffer = new List<InputDevice>();

        Vector2 move;
        bool run;
        bool interactDown;
        bool interactHeldPrev;
        bool jumpDown;
        bool jumpHeldPrev;

        public Vector2 Move => move;
        public Vector2 Look => Vector2.zero; // 头部朝向由头显/XR rig 提供
        public bool RunHeld => run;
        public bool InteractDown => interactDown;
        public bool JumpDown => jumpDown;

        static InputDevice GetController()
        {
            buffer.Clear();
            InputDevices.GetDevicesWithCharacteristics(
                InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.HeldInHand, buffer);
            if (buffer.Count == 0)
                InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, buffer);
            return buffer.Count > 0 ? buffer[0] : default(InputDevice);
        }

        static bool Feature(InputDevice device, InputFeatureUsage<bool> usage)
        {
            if (!device.isValid) return false;
            bool value;
            return device.TryGetFeatureValue(usage, out value) && value;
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

        public void Poll()
        {
            var device = GetController();
            if (!device.isValid)
            {
                move = Vector2.zero;
                run = false;
                interactDown = false;
                jumpDown = false;
                interactHeldPrev = false;
                jumpHeldPrev = false;
                return;
            }

            Vector2 axis = Vector2.zero;
            device.TryGetFeatureValue(CommonUsages.primary2DAxis, out axis);
            move = axis.magnitude < 0.15f ? Vector2.zero : axis;
            run = Feature(device, CommonUsages.gripButton) && Button != XrInteractButton.GripButton;

            bool held = ReadButtonHeld(device, Button);
            interactDown = held && !interactHeldPrev;
            interactHeldPrev = held;

            bool jumpHeld = ReadButtonHeld(device, JumpButton);
            jumpDown = jumpHeld && !jumpHeldPrev;
            jumpHeldPrev = jumpHeld;
        }
    }
}
