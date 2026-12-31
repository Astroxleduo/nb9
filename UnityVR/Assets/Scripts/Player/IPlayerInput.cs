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
    /// 玩家输入抽象。门、交互、移动、场景菜单都只依赖这个接口，
    /// 所以换输入源（键鼠 / 手柄）不需要改业务逻辑。
    ///
    /// XR 手柄（PICO Neo3 双 6DoF 手柄）的每个实体按键都有独立语义，互不冲突：
    /// - 左手 Y 短按       → RecenterDown  视角回正（R67/R62 默认；若快捷面板占用 Y 则让位）；长按 ≥0.22s 仍为 DeepSeek 语音助手（按住说话、松开发送）
    /// - 扳机 Trigger        → InteractDown  交互 / 确认（展品、门、放大观察、菜单传送）；快捷面板/AI 面板内可按住说话
    /// - A / X               → JumpDown      主操作（漫游跳跃、信息卡确认、观察复位/确认传送）
    /// - 右手 B              → BackDown      统一返回 / 关闭 / 取消（面板、观察、菜单、轮盘）；无界面且未启用 B 双击回正时返回上一传送点；Y 不再默认返回
    /// - 菜单键 ≡            → MenuDown      暂停 / 场景导览菜单 开/关
    /// - 左摇杆按下 L3       → LeftStickClickDown  短按：冲刺（快走）开/关 / 快速缩放 / 菜单定位当前；仅旧版键位下长按开左轮盘
    /// - 右摇杆按下 R3       → RightStickClickDown 短按：返回上一传送点 / 放大观察自动旋转；仅旧版键位下长按开右轮盘
    /// - 握持键 Grip（按住） → LeftRadialHeld / RightRadialHeld  默认开左/右轮盘；观察模式下可做精细控制
    /// - 左摇杆              → Move          漫游移动 / 观察缩放 / 菜单选择
    /// - 右摇杆              → Look          漫游连续平滑转向（R62 默认，可切回 30° 分段） / 观察旋转
    /// </summary>
    public interface IPlayerInput
    {
        /// <summary>每帧调用一次，供应商在这里做边沿检测并缓存结果。</summary>
        void Poll();

        /// <summary>x = 左右平移，y = 前后。</summary>
        Vector2 Move { get; }

        /// <summary>视角增量（度/单位）。XR 模式下为右摇杆（左右分段转向、观察时两轴旋转）。</summary>
        Vector2 Look { get; }

        /// <summary>按住时加速（桌面 Shift / XR 握持键）。</summary>
        bool RunHeld { get; }

        /// <summary>本帧是否"按下"交互键（边沿，不是按住）。</summary>
        bool InteractDown { get; }

        /// <summary>交互键是否保持按住。头显用于「按住扳机说话」等持续动作；桌面为 E / F 按住。</summary>
        bool InteractHeld { get; }

        /// <summary>本帧是否按下左手主按键 X（边沿）。头显快捷功能面板；桌面默认不占用。</summary>
        bool LeftPrimaryDown { get; }

        /// <summary>本帧是否按下右手主按键 A（边沿）。头显跳跃 / 确认；桌面默认不占用。</summary>
        bool RightPrimaryDown { get; }

        /// <summary>本帧是否"按下"主操作/跳跃键（边沿）。桌面是空格，XR 是 A/X。</summary>
        bool JumpDown { get; }

        /// <summary>本帧是否"按下"返回/关闭键（边沿）。XR 默认仅右手 B；桌面默认不占用。</summary>
        bool BackDown { get; }

        /// <summary>本帧左手 Y 短按是否触发视角回正（边沿，R67/R62 默认）。</summary>
        bool RecenterDown { get; }

        /// <summary>本帧是否"按下"菜单键（边沿）。XR 是手柄菜单键 ≡（暂停 / 导览菜单开关）；桌面默认不占用。</summary>
        bool MenuDown { get; }

        /// <summary>本帧是否按下左摇杆（L3 边沿）。</summary>
        bool LeftStickClickDown { get; }

        /// <summary>本帧是否按下右摇杆（R3 边沿）。</summary>
        bool RightStickClickDown { get; }

        /// <summary>左手 Y（副按键）是否按住；用于长按打开左侧转盘轮盘。</summary>
        bool LeftSecondaryHeld { get; }
        /// <summary>右手 B（副按键）是否按住；用于长按打开右侧转盘轮盘。</summary>
        bool RightSecondaryHeld { get; }
        /// <summary>左手 Y 本帧按下边沿。</summary>
        bool LeftSecondaryDown { get; }
        /// <summary>右手 B 本帧按下边沿。</summary>
        bool RightSecondaryDown { get; }
        /// <summary>左手 Y 本帧松开边沿。</summary>
        bool LeftSecondaryUp { get; }
        /// <summary>右手 B 本帧松开边沿。</summary>
        bool RightSecondaryUp { get; }

        /// <summary>左轮盘触发键是否按住（按 VrKeyBindingProfile 默认 = 左摇杆按下 L3 长按）。</summary>
        bool LeftRadialHeld { get; }
        /// <summary>右轮盘触发键是否按住（按 VrKeyBindingProfile 默认 = 右摇杆按下 R3 长按）。</summary>
        bool RightRadialHeld { get; }
    }
}
