using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Museum.Preview
{
    /// <summary>
    /// 头显手柄轻震动反馈（PICO / 通用 XR）。
    /// 只做很短的脉冲（30~60 ms、幅度 0.15~0.35），用于「选中 / 确认 / 传送 / 切格」这类离散操作，
    /// 让用户在看不到指针的 VR 里也能确认操作已生效；桌面端没有手柄时自动跳过。
    /// 设备列表做了缓存 + 事件失效，每帧调用也不会产生额外 GC 或原生查询。
    /// </summary>
    public static class XrHaptics
    {
        static readonly List<InputDevice> leftDevices = new List<InputDevice>(2);
        static readonly List<InputDevice> rightDevices = new List<InputDevice>(2);
        static readonly List<InputDevice> queryBuffer = new List<InputDevice>(4);
        static bool hooked;
        static float lastRefresh = -10f;
        static bool dirty = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            leftDevices.Clear();
            rightDevices.Clear();
            hooked = false;
            lastRefresh = -10f;
            dirty = true;
            queryBuffer.Clear();
        }

        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            InputDevices.deviceConnected += OnDeviceChanged;
            InputDevices.deviceDisconnected += OnDeviceChanged;
        }

        static void OnDeviceChanged(InputDevice device)
        {
            dirty = true;
        }

        static void Refresh()
        {
            Hook();
            if (!dirty && Time.unscaledTime - lastRefresh < 2f) return;
            dirty = false;
            lastRefresh = Time.unscaledTime;
            leftDevices.Clear();
            rightDevices.Clear();
            queryBuffer.Clear();
            InputDevices.GetDevicesWithCharacteristics(
                InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.HeldInHand, queryBuffer);
            for (int i = 0; i < queryBuffer.Count; i++)
            {
                InputDevice d = queryBuffer[i];
                if (!d.isValid) continue;
                if ((d.characteristics & InputDeviceCharacteristics.Left) != 0) leftDevices.Add(d);
                else if ((d.characteristics & InputDeviceCharacteristics.Right) != 0) rightDevices.Add(d);
            }
            if (leftDevices.Count == 0 && rightDevices.Count == 0)
            {
                InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, leftDevices);
            }
        }

        static void PulseList(List<InputDevice> list, float amplitude, float duration)
        {
            for (int i = 0; i < list.Count; i++)
            {
                try { list[i].SendHapticImpulse(0u, Mathf.Clamp01(amplitude), Mathf.Max(0.01f, duration)); }
                catch { /* 个别运行时/模拟器不支持震动：忽略，不影响交互 */ }
            }
        }

        /// <summary>左手手柄震动。</summary>
        public static void Left(float amplitude = 0.2f, float duration = 0.04f)
        {
            Refresh();
            PulseList(leftDevices, amplitude, duration);
        }

        /// <summary>右手手柄震动。</summary>
        public static void Right(float amplitude = 0.2f, float duration = 0.04f)
        {
            Refresh();
            PulseList(rightDevices, amplitude, duration);
        }

        /// <summary>双手同时震动（确认 / 传送等主操作）。</summary>
        public static void Both(float amplitude = 0.25f, float duration = 0.05f)
        {
            Refresh();
            PulseList(leftDevices, amplitude, duration);
            if (rightDevices.Count > 0) PulseList(rightDevices, amplitude, duration);
        }
    }
}
