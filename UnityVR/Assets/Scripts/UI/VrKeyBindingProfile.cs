using UnityEngine;

namespace Museum.Preview
{
    /// <summary>
    /// 头显端可调键位配置（保存到 PlayerPrefs，立即生效，不依赖后端）。
    ///
    /// 可调项：
    /// - 左/右侧轮盘触发：摇杆按下 L3/R3 长按（默认）、左 Y/右 B 长按、或两者均可；
    /// - 快捷功能面板键：左手 X（默认）或左手 Y；
    /// - 视角回正 / 返回短按：B / Y（默认）、仅右手 B、仅左手 Y；
    /// - 视角回正方式：双击（默认，防误触）或单击（旧版）。
    ///
    /// 左手 Y 被快捷面板占用时，回正/返回会自动退到仅右手 B，避免同一个短按触发两个动作。
    /// 所有字段都有 PlayerPrefs 默认值，因此旧版本升级后默认仍为「摇杆按下长按开轮盘 + 双击回正」。
    /// </summary>
    public static class VrKeyBindingProfile
    {
        // R58：轮盘长按阈值从 0.28s 收紧到 0.22s，轮盘响应更跟手；真机若误触可再观察调整。
        public const float RadialHoldSeconds = 0.22f;
        // R64：XR 漫游中长按左手 Y 触发 DeepSeek 语音助手（按住说话，松开发送）。
        // 与 XrInputProvider 的短按判定阈值保持一致：超过 0.22s 松开不再产生 BackDown，避免同时触发返回/回正。
        public const float AiVoiceHoldSeconds = RadialHoldSeconds;

        public const int ActionLeftRadial = 0;
        public const int ActionRightRadial = 1;
        public const int ActionUtilityPanel = 2;
        public const int ActionBack = 3;
        public const int ActionRecenterMode = 4;
        public const int ActionCount = 5;

        public const int LeftRadialStick = 0;
        public const int LeftRadialSecondary = 1;
        public const int LeftRadialBoth = 2;
        public const int RightRadialStick = 0;
        public const int RightRadialSecondary = 1;
        public const int RightRadialBoth = 2;
        public const int UtilityLeftX = 0;
        public const int UtilityLeftY = 1;
        public const int BackBoth = 0;
        public const int BackRightBOnly = 1;
        public const int BackLeftYOnly = 2;
        public const int RecenterDoubleTap = 0;
        public const int RecenterSingleTap = 1;

        public static readonly string[] ActionNames =
        {
            "左侧轮盘触发", "右侧轮盘触发", "快捷功能面板", "视角回正 / 返回", "视角回正方式"
        };

        public static readonly string[][] OptionLabels =
        {
            new[] { "左摇杆按下 L3 长按", "左手 Y 长按", "L3 / 左手 Y 均可" },
            new[] { "右摇杆按下 R3 长按", "右手 B 长按", "R3 / 右手 B 均可" },
            new[] { "左手 X", "左手 Y" },
            new[] { "B / Y 短按", "仅右手 B", "仅左手 Y" },
            new[] { "双击（防误触）", "单击（旧版）" }
        };

        static readonly int[] Defaults = { LeftRadialStick, RightRadialStick, UtilityLeftX, BackBoth, RecenterDoubleTap };
        const string Prefix = "nb9.vr.bind.";
        const string KeyLeftRadial = Prefix + "leftRadial";
        const string KeyRightRadial = Prefix + "rightRadial";
        const string KeyUtility = Prefix + "utility";
        const string KeyBack = Prefix + "back";
        const string KeyRecenter = Prefix + "recenter";

        static bool loaded;
        static int leftRadial;
        static int rightRadial;
        static int utility;
        static int back;
        static int recenter;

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
        /// <summary>视角回正/返回实际可用的短按键文案，例如 "B / Y"、"仅右手 B"。</summary>
        public static string BackShortKeyLabel
        {
            get
            {
                bool b = BackUsesRightB;
                bool y = BackUsesLeftY;
                if (b && y) return "B / Y";
                if (b) return "右手 B";
                if (y) return "左手 Y";
                return "B";
            }
        }

        /// <summary>是否使用旧版单击回正；默认 false = 双击回正，避免漫游时误触。</summary>
        public static bool RecenterUsesSingleTap
        {
            get { return RecenterMode == RecenterSingleTap; }
        }

        public static bool LeftRadialUsesStick
        {
            get { int m = LeftRadialMode; return m == LeftRadialStick || m == LeftRadialBoth; }
        }

        public static bool LeftRadialUsesSecondary
        {
            get { int m = LeftRadialMode; return m == LeftRadialSecondary || m == LeftRadialBoth; }
        }

        public static bool RightRadialUsesStick
        {
            get { int m = RightRadialMode; return m == RightRadialStick || m == RightRadialBoth; }
        }

        public static bool RightRadialUsesSecondary
        {
            get { int m = RightRadialMode; return m == RightRadialSecondary || m == RightRadialBoth; }
        }

        public static bool UtilityUsesLeftY
        {
            get { return UtilityKeyMode == UtilityLeftY; }
        }

        /// <summary>右手 B 短按是否触发返回 / 回正。</summary>
        public static bool BackUsesRightB
        {
            get { int m = BackKeyMode; return m == BackBoth || m == BackRightBOnly; }
        }

        /// <summary>左手 Y 短按是否触发返回 / 回正；若左手 Y 已分配给快捷面板，则自动让出。</summary>
        public static bool BackUsesLeftY
        {
            get { int m = BackKeyMode; return m != BackRightBOnly && !UtilityUsesLeftY; }
        }

        /// <summary>轮盘提示用短标签，例如 "L3" / "左手 Y" / "L3/Y"。</summary>
        public static string LeftRadialShortLabel
        {
            get
            {
                int m = LeftRadialMode;
                return m == LeftRadialStick ? "L3" : (m == LeftRadialSecondary ? "左手 Y" : "L3/Y");
            }
        }

        public static string RightRadialShortLabel
        {
            get
            {
                int m = RightRadialMode;
                return m == RightRadialStick ? "R3" : (m == RightRadialSecondary ? "右手 B" : "R3/B");
            }
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            leftRadial = Mathf.Clamp(PlayerPrefs.GetInt(KeyLeftRadial, LeftRadialStick), 0, 2);
            rightRadial = Mathf.Clamp(PlayerPrefs.GetInt(KeyRightRadial, RightRadialStick), 0, 2);
            utility = Mathf.Clamp(PlayerPrefs.GetInt(KeyUtility, UtilityLeftX), 0, 1);
            back = Mathf.Clamp(PlayerPrefs.GetInt(KeyBack, BackBoth), 0, 2);
            recenter = Mathf.Clamp(PlayerPrefs.GetInt(KeyRecenter, RecenterDoubleTap), 0, 1);
            // 旧配置若出现 快捷面板=Y 且 回正包含Y，读取时自动修正为仅右手 B。
            if (utility == UtilityLeftY && back != BackRightBOnly) back = BackRightBOnly;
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
            // 左手 Y 分给快捷面板时，回正/返回只能用右手 B，避免同一个短按触发两件事。
            if (action == ActionBack && UtilityUsesLeftY && option != BackRightBOnly) return false;
            return true;
        }

        /// <summary>应用一项键位；返回 false 表示与当前快捷面板键冲突而未修改。</summary>
        public static bool TrySetOption(int action, int option, out string note)
        {
            note = string.Empty;
            EnsureLoaded();
            if (!IsOptionAllowed(action, option)) return false;

            // 先把快捷面板切到左手 Y 时，自动把回正让到仅右手 B。
            if (action == ActionUtilityPanel && option == UtilityLeftY && back != BackRightBOnly)
            {
                back = BackRightBOnly;
                PlayerPrefs.SetInt(KeyBack, back);
                note = "视角回正已自动改为仅右手 B";
            }

            switch (action)
            {
                case ActionLeftRadial: leftRadial = option; PlayerPrefs.SetInt(KeyLeftRadial, leftRadial); break;
                case ActionRightRadial: rightRadial = option; PlayerPrefs.SetInt(KeyRightRadial, rightRadial); break;
                case ActionUtilityPanel: utility = option; PlayerPrefs.SetInt(KeyUtility, utility); break;
                case ActionBack: back = option; PlayerPrefs.SetInt(KeyBack, back); break;
                case ActionRecenterMode: recenter = option; PlayerPrefs.SetInt(KeyRecenter, recenter); break;
                default: return false;
            }
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>按方向循环切换某项键位，自动跳过冲突选项。</summary>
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

        /// <summary>恢复单项默认：快捷面板=左手 X、回正=B/Y、左/右轮盘=摇杆长按。</summary>
        public static void ResetActionDefault(int action, out string note)
        {
            note = string.Empty;
            EnsureLoaded();
            if (action < 0 || action >= ActionCount) return;
            if (action == ActionBack && UtilityUsesLeftY)
            {
                utility = UtilityLeftX;
                PlayerPrefs.SetInt(KeyUtility, utility);
            }
            int def = Defaults[action];
            switch (action)
            {
                case ActionLeftRadial: leftRadial = def; PlayerPrefs.SetInt(KeyLeftRadial, def); break;
                case ActionRightRadial: rightRadial = def; PlayerPrefs.SetInt(KeyRightRadial, def); break;
                case ActionUtilityPanel: utility = def; PlayerPrefs.SetInt(KeyUtility, def); break;
                case ActionBack: back = def; PlayerPrefs.SetInt(KeyBack, def); break;
                case ActionRecenterMode: recenter = def; PlayerPrefs.SetInt(KeyRecenter, def); break;
            }
            PlayerPrefs.Save();
        }

        public static void ResetAllDefaults()
        {
            EnsureLoaded();
            leftRadial = LeftRadialStick;
            rightRadial = RightRadialStick;
            utility = UtilityLeftX;
            back = BackBoth;
            recenter = RecenterDoubleTap;
            PlayerPrefs.SetInt(KeyLeftRadial, leftRadial);
            PlayerPrefs.SetInt(KeyRightRadial, rightRadial);
            PlayerPrefs.SetInt(KeyUtility, utility);
            PlayerPrefs.SetInt(KeyBack, back);
            PlayerPrefs.SetInt(KeyRecenter, recenter);
            PlayerPrefs.Save();
        }
    }
}
