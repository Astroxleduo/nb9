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
        public bool menuPressed;
        public bool leftStickClickPressed;
        public bool rightStickClickPressed;

        public Vector2 Move => move;
        public Vector2 Look => look;
        public bool RunHeld => run;
        public bool InteractDown => interactPressed;
        public bool JumpDown => jumpPressed;
        public bool BackDown => backPressed;
        public bool MenuDown => menuPressed;
        public bool LeftStickClickDown => leftStickClickPressed;
        public bool RightStickClickDown => rightStickClickPressed;

        public void Poll()
        {
            // 由外部控制，不做任何硬件采样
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
    }
}
