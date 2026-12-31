using UnityEngine;

namespace Museum.Preview
{
    /// <summary>
    /// 脚本输入源：不读硬件，直接由代码给值。
    /// 用途有两个：
    /// 1) 自动化测试 —— 验证"输入 -> 交互 -> 门状态"整条链路；
    /// 2) 演示/录制 —— 想走固定路线时不用真按键。
    /// 挂到 PlayerInputRouter.overrideInput 即可接管输入。
    /// </summary>
    public class ScriptedInputProvider : IPlayerInput
    {
        public Vector2 move;
        public Vector2 look;
        public bool run;
        public bool interactPressed;
        public bool jumpPressed;
        public bool backPressed;
        public bool recenterPressed;
        public bool menuPressed;
        public bool leftStickClickPressed;
        public bool rightStickClickPressed;
        public bool leftSecondaryHeld;
        public bool rightSecondaryHeld;
        public bool leftSecondaryDown;
        public bool rightSecondaryDown;
        public bool leftSecondaryUp;
        public bool rightSecondaryUp;
        public bool interactHeld;
        public bool leftPrimaryPressed;
        public bool rightPrimaryPressed;
        public bool leftRadialHeld;
        public bool rightRadialHeld;

        // TapBack() 的一帧脉冲：避免测试脚本跨多次调用时 backPressed 持续多帧被当成连点
        bool backPulse;
        bool backClearNext;
        bool recenterPulse;
        bool recenterClearNext;

        public Vector2 Move => move;
        public Vector2 Look => look;
        public bool RunHeld => run;
        public bool InteractDown => interactPressed;
        public bool InteractHeld => interactHeld || interactPressed;
        public bool LeftPrimaryDown => leftPrimaryPressed;
        public bool RightPrimaryDown => rightPrimaryPressed;
        public bool JumpDown => jumpPressed;
        public bool BackDown => backPressed;
        public bool RecenterDown => recenterPressed;
        public bool MenuDown => menuPressed;
        public bool LeftStickClickDown => leftStickClickPressed;
        public bool RightStickClickDown => rightStickClickPressed;
        public bool LeftSecondaryHeld => leftSecondaryHeld;
        public bool RightSecondaryHeld => rightSecondaryHeld;
        public bool LeftSecondaryDown => leftSecondaryDown;
        public bool RightSecondaryDown => rightSecondaryDown;
        public bool LeftSecondaryUp => leftSecondaryUp;
        public bool RightSecondaryUp => rightSecondaryUp;
        public bool LeftRadialHeld => leftRadialHeld;
        public bool RightRadialHeld => rightRadialHeld;

        public void Poll()
        {
            // 由外部控制，不做任何硬件采样；仅处理 TapBack() 的单帧脉冲自动释放
            if (backClearNext)
            {
                backPressed = false;
                backClearNext = false;
            }
            else if (backPulse)
            {
                // 本帧让组件读到 BackDown=true，下一帧 Poll 自动清掉
                backClearNext = true;
                backPulse = false;
            }
            if (recenterClearNext)
            {
                recenterPressed = false;
                recenterClearNext = false;
            }
            else if (recenterPulse)
            {
                recenterClearNext = true;
                recenterPulse = false;
            }
        }

        /// <summary>自动化测试：模拟一次左手 Y 短按回正（RecenterDown 单帧边沿）。</summary>
        public void TapRecenter()
        {
            recenterPressed = true;
            recenterPulse = true;
            recenterClearNext = false;
        }

        /// <summary>自动化测试：模拟一次「按下并松开」的 BackDown 单帧边沿（双击回正测试用）。</summary>
        public void TapBack()
        {
            backPressed = true;
            backPulse = true;
            backClearNext = false;
        }

        public void SetMove(float x, float y)
        {
            move = new Vector2(x, y);
        }

        public void PressInteract()
        {
            interactPressed = true;
        }

        public void ReleaseInteract()
        {
            interactPressed = false;
            interactHeld = false;
        }

        public void HoldInteract(bool held)
        {
            interactHeld = held;
        }

        public void PressLeftPrimary()
        {
            leftPrimaryPressed = true;
        }

        public void ReleaseLeftPrimary()
        {
            leftPrimaryPressed = false;
        }

        public void PressRightPrimary()
        {
            rightPrimaryPressed = true;
        }

        public void ReleaseRightPrimary()
        {
            rightPrimaryPressed = false;
        }

        public void PressJump()
        {
            jumpPressed = true;
        }

        public void ReleaseJump()
        {
            jumpPressed = false;
        }

        public void PressBack()
        {
            backPressed = true;
        }

        public void ReleaseBack()
        {
            backPressed = false;
        }

        public void PressMenu()
        {
            menuPressed = true;
        }

        public void ReleaseMenu()
        {
            menuPressed = false;
        }

        public void PressLeftStickClick()
        {
            leftStickClickPressed = true;
        }

        public void ReleaseLeftStickClick()
        {
            leftStickClickPressed = false;
        }

        public void PressRightStickClick()
        {
            rightStickClickPressed = true;
        }

        public void ReleaseRightStickClick()
        {
            rightStickClickPressed = false;
        }

        public void HoldLeftSecondary(bool held)
        {
            if (held && !leftSecondaryHeld) leftSecondaryDown = true;
            if (!held && leftSecondaryHeld) leftSecondaryUp = true;
            leftSecondaryHeld = held;
            // 兼容 R52/R56 脚本：旧接口按住 Y/B 仍可驱动轮盘；新脚本可直接用 HoldLeftRadial。
            leftRadialHeld = held;
        }

        public void HoldRightSecondary(bool held)
        {
            if (held && !rightSecondaryHeld) rightSecondaryDown = true;
            if (!held && rightSecondaryHeld) rightSecondaryUp = true;
            rightSecondaryHeld = held;
            rightRadialHeld = held;
        }

        /// <summary>直接模拟轮盘触发键按住（默认对应左摇杆按下 L3 长按）。</summary>
        public void HoldLeftRadial(bool held)
        {
            leftRadialHeld = held;
        }

        /// <summary>直接模拟轮盘触发键按住（默认对应右摇杆按下 R3 长按）。</summary>
        public void HoldRightRadial(bool held)
        {
            rightRadialHeld = held;
        }

        public void ClearSecondaryEdges()
        {
            leftSecondaryDown = false;
            rightSecondaryDown = false;
            leftSecondaryUp = false;
            rightSecondaryUp = false;
        }
    }
}
