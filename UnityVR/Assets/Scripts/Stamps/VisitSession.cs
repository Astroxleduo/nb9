using System;
using UnityEngine;

namespace NB9.Stamps
{
    /// <summary>
    /// Unity 端统一观展会话 id：持久化在 PlayerPrefs（NB9.SessionIdV1），
    /// 供数字印章（/ai/stamps...）、观展便签与复盘（/ai/notes...）以及 RuntimeAiManager 共享。
    /// 格式满足后端 ^[A-Za-z0-9_.-]{1,64}$，不含个人信息。
    /// </summary>
    public static class VisitSession
    {
        public const string DefaultPrefsKey = "NB9.SessionIdV1";
        const int MaxIdLength = 64;
        static string cached;

        public static string Current { get { return GetOrCreate(DefaultPrefsKey); } }

        public static string GetOrCreate(string prefsKey)
        {
            if (string.IsNullOrEmpty(prefsKey)) prefsKey = DefaultPrefsKey;
            if (prefsKey == DefaultPrefsKey && !string.IsNullOrEmpty(cached)) return cached;
            string id = PlayerPrefs.GetString(prefsKey, string.Empty);
            if (!IsValidId(id))
            {
                id = "unity-" + Guid.NewGuid().ToString("N").Substring(0, 12);
                PlayerPrefs.SetString(prefsKey, id);
                PlayerPrefs.Save();
            }
            if (prefsKey == DefaultPrefsKey) cached = id;
            return id;
        }

        public static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > MaxIdLength) return false;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '.' || c == '-';
                if (!ok) return false;
            }
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            cached = null;
        }
    }
}