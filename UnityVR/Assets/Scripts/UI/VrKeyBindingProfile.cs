using UnityEngine;

namespace Museum.Preview
{
    /// <summary>
    /// 头显端可调键位配置（R67 起按 R62 方案落地并保存到 PlayerPrefs，立即生效，不依赖后端）。
    ///
    /// R62 默认键位（与 docs/vr-controller-layout.html、键位教程同一口径）：
    /// - 左/右握持 Grip 按住 ≥0.22s：打开左（场景导航）/右（展品工具）轮盘；松开确认，B 取消；
    /// - 左摇杆按下 L3 短按：冲刺（快走）开/关；
    /// - 右摇杆：连续平滑转向（带死区 + 柔和起步），不再 30° 分段；可在设置里切回旧版分段；
    /// - 右手 B：统一返回 / 关闭 / 取消；无界面且未启用 B 双击回正时返回上一传送点；不再绑定到 Y；
    /// - 左手 Y：短按视角回正；漫游中长按 ≥0.22s 触发 DeepSeek 语音助手（按住说话、松开发送）；
    /// - 左手 X：快捷功能面板（可改为左手 Y，此时回正自动改走右手 B 双击 / Y 让位面板）；
    /// - 右手 A：跳跃 / 确认；扳机：交互 / 确认；≡：场景导览菜单。
    ///
    /// 键位设置页 6 项：左轮盘触发、右轮盘触发、快捷功能面板、返回键、视角回正、右摇杆转向。
    /// 旧 R58 配置（无 v2 前缀）不会沿用，升级后统一回到 R62 默认值。
    /// </summary>
    public static class VrKeyBindingProfile
    {
        public const float RadialHoldSeconds = 0.22f;
        // R64/R67：XR 漫游中长按左手 Y 触发 DeepSeek 语音助手（按住说话，松开发送）；短按为视角回正。
        public const float AiVoiceHoldSeconds = RadialHoldSeconds;

        public const int ActionLeftRadial = 0;
        public const int ActionRightRadial = 1;
        public const int ActionUtilityPanel = 2;
        public const int ActionBack = 3;
        public const int ActionRecenterMode = 4;
        public const int ActionTurnMode = 5;
        public const int ActionCount = 6;

        // 左/右轮盘触发方式
        public const int LeftRadialGrip = 0;
        public const int LeftRadialStick = 1;
        public const int LeftRadialSecondary = 2;
        public const int RightRadialGrip = 0;
        public const int RightRadialStick = 1;
        public const int RightRadialSecondary = 2;
        // 快捷面板
        public const int UtilityLeftX = 0;
        public const int UtilityLeftY = 1;
        // 返回键
        public const int BackRightBOnly = 0;
        public const int BackBothLegacy = 1;
        // 视角回正
        public const int RecenterLeftYSingle = 0;
        public const int RecenterRightBDouble = 1;
        public const int RecenterBoth = 2;
        public const int RecenterOff = 3;
        // 右摇杆转向
        public const int TurnContinuous = 0;
        public const int TurnSnap30 = 1;

        public static readonly string[] ActionNames =
        {
            "左侧轮盘触发", "右侧轮盘触发", "快捷功能面板", "返回 / 关闭键", "视角回正方式", "右摇杆转向"
        };

        public static readonly string[][] OptionLabels =
        {
            new[] { "左握持 Grip 按住（默认）", "左摇杆 L3 长按（旧版）", "左手 Y 长按" },
            new[] { "右握持 Grip 按住（默认）", "右摇杆 R3 长按（旧版）", "右手 B 长按" },
            new[] { "左手 X（默认）", "左手 Y（回正自动让位）" },
            new[] { "仅右手 B（统一返回，默认）", "B 或 Y 均可（兼容旧版）" },
            new[] { "左手 Y 短按（默认）", "右手 B 双击", "Y 短按 或 B 双击", "关闭回正" },
            new[] { "连续平滑（默认）", "30° 分段（旧版）" }
        };

        static readonly int[] Defaults = { LeftRadialGrip, RightRadialGrip, UtilityLeftX, BackRightBOnly, RecenterLeftYSingle, TurnContinuous };
        const string Prefix = "nb9.vr.bind.v2.";
        const string KeyLeftRadial = Prefix + "leftRadial";
        const string KeyRightRadial = Prefix + "rightRadial";
        const string KeyUtility = Prefix + "utility";
        const string KeyBack = Prefix + "back";
        const string KeyRecenter = Prefix + "recenter";
        const string KeyTurn = Prefix + "turn";

        static bool loaded;
        static int leftRadial;
        static int rightRadial;
        static int utility;
        static int back;
        static int recenter;
        static int turn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCacheOnPlay()
        {
            loaded = false;
        }

        public static int LeftRadialMode { get { EnsureLoaded(); return leftRadial; } }
        public static int RightRadialMode { get { EnsureLoaded(); return rightRadial; } }
        public static int UtilityKeyMode { get { EnsureLoaded(); return utility; } }
        public static int BackKeyMode { get { EnsureLoaded(); return back; } }
        public static int RecenterMode { get { EnsureLoaded(); return recenter; } }
        public static int TurnMode { get { EnsureLoaded(); return turn; } }

        public static bool LeftRadialUsesGrip { get { return LeftRadialMode == LeftRadialGrip; } }
        public static bool LeftRadialUsesStick { get { return LeftRadialMode == LeftRadialStick; } }
        public static bool LeftRadialUsesSecondary { get { return LeftRadialMode == LeftRadialSecondary; } }
        public static bool RightRadialUsesGrip { get { return RightRadialMode == RightRadialGrip; } }
        public static bool RightRadialUsesStick { get { return RightRadialMode == RightRadialStick; } }
        public static bool RightRadialUsesSecondary { get { return RightRadialMode == RightRadialSecondary; } }
        public static bool UtilityUsesLeftY { get { return UtilityKeyMode == UtilityLeftY; } }

        /// <summary>右手 B 短按是否触发返回 / 关闭（R62 起始终保留 B）。</summary>
        public static bool BackUsesRightB
        {
            get { int m = BackKeyMode; return m == BackRightBOnly || m == BackBothLegacy; }
        }

        /// <summary>左手 Y 短按是否触发返回（仅兼容旧版权限开启且未分给快捷面板时）。</summary>
        public static bool BackUsesLeftY
        {
            get { return BackKeyMode == BackBothLegacy && !UtilityUsesLeftY; }
        }

        public static string BackShortKeyLabel
        {
            get
            {
                bool b = BackUsesRightB;
                bool y = BackUsesLeftY;
                if (b && y) return "B / Y";
                if (y) return "左手 Y";
                return "右手 B";
            }
        }

        /// <summary>左手 Y 短按是否回正（面板占用 Y 时自动让位）。</summary>
        public static bool RecenterUsesLeftY
        {
            get
            {
                int m = RecenterMode;
                return (m == RecenterLeftYSingle || m == RecenterBoth) && !UtilityUsesLeftY;
            }
        }

        /// <summary>右手 B 双击是否回正（无界面时）。</summary>
        public static bool RecenterUsesDoubleTapB
        {
            get { int m = RecenterMode; return m == RecenterRightBDouble || m == RecenterBoth; }
        }

        public static bool RecenterEnabled
        {
            get { int m = RecenterMode; return m != RecenterOff; }
        }

        public static bool ContinuousTurnEnabled
        {
            get { return TurnMode == TurnContinuous; }
        }

        /// <summary>兼容旧字段：是否单击回正（R62 默认左手 Y 短按单击回正）。</summary>
        public static bool RecenterUsesSingleTap
        {
            get { return RecenterUsesLeftY; }
        }

        public static string LeftRadialShortLabel
        {
            get
            {
                int m = LeftRadialMode;
                return m == LeftRadialGrip ? "左 Grip" : (m == LeftRadialStick ? "L3" : "左手 Y");
            }
        }

        public static string RightRadialShortLabel
        {
            get
            {
                int m = RightRadialMode;
                return m == RightRadialGrip ? "右 Grip" : (m == RightRadialStick ? "R3" : "右手 B");
            }
        }

        public static string RecenterHintLabel
        {
            get
            {
                switch (RecenterMode)
                {
                    case RecenterLeftYSingle: return RecenterUsesLeftY ? "短按左手 Y" : "右手 B 双击（Y 已给快捷面板）";
                    case RecenterRightBDouble: return "双击右手 B";
                    case RecenterBoth: return RecenterUsesLeftY ? "短按左手 Y / 双击右手 B" : "双击右手 B";
                    default: return "已关闭";
                }
            }
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            leftRadial = Mathf.Clamp(PlayerPrefs.GetInt(KeyLeftRadial, LeftRadialGrip), 0, 2);
            rightRadial = Mathf.Clamp(PlayerPrefs.GetInt(KeyRightRadial, RightRadialGrip), 0, 2);
            utility = Mathf.Clamp(PlayerPrefs.GetInt(KeyUtility, UtilityLeftX), 0, 1);
            back = Mathf.Clamp(PlayerPrefs.GetInt(KeyBack, BackRightBOnly), 0, 1);
            recenter = Mathf.Clamp(PlayerPrefs.GetInt(KeyRecenter, RecenterLeftYSingle), 0, 3);
            turn = Mathf.Clamp(PlayerPrefs.GetInt(KeyTurn, TurnContinuous), 0, 1);
        }

        public static void Reload()
        {
            loaded = false;
            EnsureLoaded();
        }

        public static int GetOption(int action)
        {
            EnsureLoaded();
            switch (action)
            {
                case ActionLeftRadial: return leftRadial;
                case ActionRightRadial: return rightRadial;
                case ActionUtilityPanel: return utility;
                case ActionBack: return back;
                case ActionRecenterMode: return recenter;
                case ActionTurnMode: return turn;
            }
            return 0;
        }

        public static string GetOptionLabel(int action, int option)
        {
            if (action < 0 || action >= ActionCount) return string.Empty;
            string[] labels = OptionLabels[action];
            option = Mathf.Clamp(option, 0, labels.Length - 1);
            return labels[option];
        }

        public static string GetCurrentLabel(int action)
        {
            return GetOptionLabel(action, GetOption(action));
        }

        public static bool IsOptionAllowed(int action, int option)
        {
            EnsureLoaded();
            if (action < 0 || action >= ActionCount) return false;
            if (option < 0 || option >= OptionLabels[action].Length) return false;
            if (action == ActionRecenterMode && UtilityUsesLeftY &&
                (option == RecenterLeftYSingle || option == RecenterBoth)) return false;
            if (action == ActionBack && option == BackBothLegacy && UtilityUsesLeftY) return false;
            return true;
        }

        /// <summary>应用一项键位；返回 false 表示与当前快捷面板键冲突而未修改。</summary>
        public static bool TrySetOption(int action, int option, out string note)
        {
            note = string.Empty;
            EnsureLoaded();
            if (!IsOptionAllowed(action, option))
            {
                if (action == ActionRecenterMode && UtilityUsesLeftY)
                    note = "左手 Y 已给快捷面板，请先把快捷面板改回左手 X";
                else if (action == ActionBack && UtilityUsesLeftY)
                    note = "左手 Y 已给快捷面板，返回只能使用右手 B";
                return false;
            }

            // 快捷面板切到左手 Y 时，若回正依赖 Y 则自动改为右手 B 双击，避免同一短按抢动作。
            if (action == ActionUtilityPanel && option == UtilityLeftY)
            {
                if (recenter == RecenterLeftYSingle || recenter == RecenterBoth)
                {
                    recenter = RecenterRightBDouble;
                    PlayerPrefs.SetInt(KeyRecenter, recenter);
                    note = "视角回正已自动改为右手 B 双击";
                }
                if (back == BackBothLegacy)
                {
                    back = BackRightBOnly;
                    PlayerPrefs.SetInt(KeyBack, back);
                    note = string.IsNullOrEmpty(note) ? "返回键已自动改为仅右手 B" : note + "；返回键已改为仅右手 B";
                }
            }

            switch (action)
            {
                case ActionLeftRadial: leftRadial = option; PlayerPrefs.SetInt(KeyLeftRadial, leftRadial); break;
                case ActionRightRadial: rightRadial = option; PlayerPrefs.SetInt(KeyRightRadial, rightRadial); break;
                case ActionUtilityPanel: utility = option; PlayerPrefs.SetInt(KeyUtility, utility); break;
                case ActionBack: back = option; PlayerPrefs.SetInt(KeyBack, back); break;
                case ActionRecenterMode: recenter = option; PlayerPrefs.SetInt(KeyRecenter, recenter); break;
                case ActionTurnMode: turn = option; PlayerPrefs.SetInt(KeyTurn, turn); break;
                default: return false;
            }
            PlayerPrefs.Save();
            return true;
        }

        public static bool CycleOption(int action, int dir, out string note)
        {
            note = string.Empty;
            EnsureLoaded();
            if (action < 0 || action >= ActionCount) return false;
            int n = OptionLabels[action].Length;
            int cur = GetOption(action);
            for (int step = 1; step <= n; step++)
            {
                int next = ((cur + dir * step) % n + n) % n;
                if (next == cur) continue;
                if (!IsOptionAllowed(action, next)) continue;
                return TrySetOption(action, next, out note);
            }
            return false;
        }

        public static void ResetActionDefault(int action, out string note)
        {
            note = string.Empty;
            EnsureLoaded();
            if (action < 0 || action >= ActionCount) return;
            int def = Defaults[action];
            if ((action == ActionRecenterMode && def == RecenterLeftYSingle) || action == ActionUtilityPanel)
            {
                if (action == ActionRecenterMode && UtilityUsesLeftY)
                {
                    // 不回退快捷面板设置，直接把回正复位成 B 双击并提示。
                    recenter = RecenterRightBDouble;
                    PlayerPrefs.SetInt(KeyRecenter, recenter);
                    PlayerPrefs.Save();
                    note = "左手 Y 已给快捷面板，回正复位为右手 B 双击";
                    return;
                }
            }
            switch (action)
            {
                case ActionLeftRadial: leftRadial = def; PlayerPrefs.SetInt(KeyLeftRadial, def); break;
                case ActionRightRadial: rightRadial = def; PlayerPrefs.SetInt(KeyRightRadial, def); break;
                case ActionUtilityPanel: utility = def; PlayerPrefs.SetInt(KeyUtility, def); break;
                case ActionBack: back = def; PlayerPrefs.SetInt(KeyBack, def); break;
                case ActionRecenterMode: recenter = def; PlayerPrefs.SetInt(KeyRecenter, def); break;
                case ActionTurnMode: turn = def; PlayerPrefs.SetInt(KeyTurn, def); break;
            }
            PlayerPrefs.Save();
        }

        public static void ResetAllDefaults()
        {
            EnsureLoaded();
            leftRadial = LeftRadialGrip;
            rightRadial = RightRadialGrip;
            utility = UtilityLeftX;
            back = BackRightBOnly;
            recenter = RecenterLeftYSingle;
            turn = TurnContinuous;
            PlayerPrefs.SetInt(KeyLeftRadial, leftRadial);
            PlayerPrefs.SetInt(KeyRightRadial, rightRadial);
            PlayerPrefs.SetInt(KeyUtility, utility);
            PlayerPrefs.SetInt(KeyBack, back);
            PlayerPrefs.SetInt(KeyRecenter, recenter);
            PlayerPrefs.SetInt(KeyTurn, turn);
            PlayerPrefs.Save();
        }
    }
}
