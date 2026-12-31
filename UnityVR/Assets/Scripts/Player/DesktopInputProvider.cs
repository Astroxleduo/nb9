using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Museum.Preview
{
    /// <summary>
    /// 桌面键鼠输入：WASD 移动、鼠标转视角、Shift 跑、E 交互。
    /// 项目 activeInputHandler = Both，旧输入系统可用；同时保留新输入系统的分支，
    /// 万一以后切到 New Input Only 也不至于失效。
    /// </summary>
    public class DesktopInputProvider : IPlayerInput
    {
        Vector2 move;
        Vector2 look;
        bool run;
        bool interactDown;
        bool interactHeld;
        bool jumpDown;

        public Vector2 Move => move;
        public Vector2 Look => look;
        public bool RunHeld => run;
        public bool InteractDown => interactDown;
        public bool InteractHeld => interactHeld;
        public bool LeftPrimaryDown => false;
        public bool RightPrimaryDown => false;
        public bool JumpDown => jumpDown;
        // 桌面没有手柄上的返回/菜单/摇杆按下键：保持 false，避免和现有键位冲突
        public bool BackDown => false;
        public bool RecenterDown => false;
        public bool MenuDown => false;
        public bool LeftStickClickDown => false;
        public bool RightStickClickDown => false;
        public bool LeftSecondaryHeld => false;
        public bool RightSecondaryHeld => false;
        public bool LeftSecondaryDown => false;
        public bool RightSecondaryDown => false;
        public bool LeftSecondaryUp => false;
        public bool RightSecondaryUp => false;
        public bool LeftRadialHeld => false;
        public bool RightRadialHeld => false;

        public void Poll()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null)
            {
                float x = (kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f);
                float y = (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f);
                move = new Vector2(x, y);
                run = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                interactDown = kb.eKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame;
                interactHeld = kb.eKey.isPressed || kb.fKey.isPressed;
                jumpDown = kb.spaceKey.wasPressedThisFrame;
                if (mouse != null)
                {
                    // 新输入系统的 delta 是像素，转到与旧 Input.GetAxis 接近的量级
                    look = mouse.delta.ReadValue() * 0.12f;
                }
                else look = Vector2.zero;
                return;
            }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            run = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            interactDown = Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.F);
            interactHeld = Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.F);
            jumpDown = Input.GetKeyDown(KeyCode.Space);
#else
            move = Vector2.zero;
            look = Vector2.zero;
            run = false;
            interactDown = false;
            interactHeld = false;
            jumpDown = false;
#endif
        }
    }
}
