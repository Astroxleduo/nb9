using UnityEngine;

namespace Museum.Preview
{
    /// <summary>PICO / XR 手柄上可以映射成"交互"的按键。</summary>
    public enum XrInteractButton
    {
        Trigger,
        PrimaryButton,
        SecondaryButton,
        GripButton,
        Primary2DAxisClick
    }

    public enum InputMode
    {
        Desktop,
        XR
    }

    /// <summary>
    /// 玩家输入抽象。门、交互、移动都只依赖这个接口，
    /// 所以换输入源（键鼠 / 手柄）不需要改业务逻辑。
    /// </summary>
    public interface IPlayerInput
    {
        /// <summary>每帧调用一次，供应商在这里做边沿检测并缓存结果。</summary>
        void Poll();

        /// <summary>x = 左右平移，y = 前后。</summary>
        Vector2 Move { get; }

        /// <summary>视角增量（度/单位）。XR 模式下为 0，头部朝向由头显负责。</summary>
        Vector2 Look { get; }

        bool RunHeld { get; }

        /// <summary>本帧是否"按下"交互键（边沿，不是按住）。</summary>
        bool InteractDown { get; }

        /// <summary>本帧是否"按下"跳跃键（边沿）。桌面是空格，XR 是可配置手柄键。</summary>
        bool JumpDown { get; }
    }
}
