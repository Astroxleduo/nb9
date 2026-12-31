using System.Collections.Generic;
using NB9.AI;
using NB9.Architecture;
using NB9.Atmosphere;
using NB9.Audio;
using NB9.Companion;
using NB9.Exhibits;
using NB9.Quiz;
using NB9.Screens;
using NB9.Stamps;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.Settings
{
    /// <summary>
    /// 游戏式设置运行时控制器：
    /// - 本机 PlayerPrefs 持久化（默认全部开启，未知 id 拒绝，损坏值安全回退）；
    /// - 关闭功能后立即生效：收起面板/停止导览/取消录音/停止声景/隐藏电子屏/静默注视提示；
    /// - 缺失实例时各功能门控默认放行（true），不影响编辑态/旧场景；设置面板本身始终可用。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GameSettingsController : MonoBehaviour
    {
        public const string ObjectName = "_GameSettingsRuntime";

        public static GameSettingsController Instance { get; private set; }

        public bool Loaded { get; private set; }
        public string LastChangedFeature { get; private set; } = string.Empty;
        public bool LastChangedValue { get; private set; }

        readonly Dictionary<string, bool> values = new Dictionary<string, bool>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            if (SceneManager.GetActiveScene().name != "SampleScene") return;
            if (FindObjectOfType<GameSettingsController>() != null) return;
            GameObject go = new GameObject(ObjectName);
            go.AddComponent<GameSettingsController>();
        }

        public static GameSettingsController EnsureExists()
        {
            if (Instance != null) return Instance;
            GameSettingsController existing = FindObjectOfType<GameSettingsController>();
            if (existing != null)
            {
                Instance = existing;
                if (!existing.Loaded) existing.LoadFromPrefs();
                return existing;
            }
            GameObject go = new GameObject(ObjectName);
            GameSettingsController created = go.AddComponent<GameSettingsController>();
            if (Instance == null || !created.Loaded) created.BindAndLoad();
            return created;
        }

        /// <summary>静态门控：控制器缺失时默认放行，避免编辑态/旧场景出现误拦。</summary>
        public static bool IsFeatureEnabled(string idOrAlias)
        {
            GameSettingsController c = Instance;
            if (c == null) return true;
            return c.IsEnabled(idOrAlias);
        }

        void Awake()
        {
            BindAndLoad();
        }

        void BindAndLoad()
        {
            Instance = this;
            if (!Loaded) LoadFromPrefs();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void LoadFromPrefs()
        {
            values.Clear();
            SettingsItem[] all = SettingsProfile.BuildDefault();
            for (int i = 0; i < all.Length; i++)
            {
                SettingsItem item = all[i];
                if (item == null) continue;
                string key = SettingsProfile.PrefsKey(item.id);
                int raw = PlayerPrefs.GetInt(key, item.defaultEnabled ? 1 : 0);
                values[item.id] = SettingsProfile.DecodePrefsEnabled(raw, item.defaultEnabled);
            }
            // R68 迁移：旧版本把「语音输入与 TTS」合并为 ai_voice。首次升级到拆分版本时，
            // 若本机还没有 ai_tts 记录，则沿用旧 ai_voice 的值，避免原本想安静观展的用户升级后突然开始播报。
            string ttsKey = SettingsProfile.PrefsKey("ai_tts");
            if (!PlayerPrefs.HasKey(ttsKey))
            {
                bool legacyVoice;
                bool tts = values.TryGetValue("ai_voice", out legacyVoice) ? legacyVoice : true;
                values["ai_tts"] = tts;
                PlayerPrefs.SetInt(ttsKey, tts ? 1 : 0);
                PlayerPrefs.Save();
            }
            Loaded = true;
        }

        public bool IsEnabled(string idOrAlias)
        {
            SettingsItem item;
            if (!SettingsProfile.TryGet(idOrAlias, out item) || item == null) return true;
            bool enabled;
            if (values.TryGetValue(item.id, out enabled)) return enabled;
            string key = SettingsProfile.PrefsKey(item.id);
            enabled = SettingsProfile.DecodePrefsEnabled(PlayerPrefs.GetInt(key, item.defaultEnabled ? 1 : 0), item.defaultEnabled);
            values[item.id] = enabled;
            return enabled;
        }

        public bool SetEnabled(string idOrAlias, bool enabled)
        {
            SettingsItem item;
            if (!SettingsProfile.TryGet(idOrAlias, out item) || item == null) return false;
            values[item.id] = enabled;
            PlayerPrefs.SetInt(SettingsProfile.PrefsKey(item.id), enabled ? 1 : 0);
            PlayerPrefs.Save();
            LastChangedFeature = item.id;
            LastChangedValue = enabled;
            if (!enabled) EnforceDisabled(item.id);
            RuntimeAiManager mgr = RuntimeAiManager.Instance;
            if (mgr != null) mgr.RecordEvent("settings_change", item.id + (enabled ? "=on" : "=off"));
            return true;
        }

        public bool Toggle(string idOrAlias)
        {
            SettingsItem item;
            if (!SettingsProfile.TryGet(idOrAlias, out item) || item == null) return false;
            bool next = !IsEnabled(item.id);
            SetEnabled(item.id, next);
            return next;
        }

        public void ResetDefaults()
        {
            SettingsItem[] all = SettingsProfile.BuildDefault();
            for (int i = 0; i < all.Length; i++)
            {
                SettingsItem item = all[i];
                if (item == null) continue;
                values[item.id] = true;
                PlayerPrefs.DeleteKey(SettingsProfile.PrefsKey(item.id));
            }
            PlayerPrefs.Save();
            LastChangedFeature = "all";
            LastChangedValue = true;
            ApplyAll();
            RuntimeAiManager mgr = RuntimeAiManager.Instance;
            if (mgr != null) mgr.RecordEvent("settings_reset", "全部恢复默认开启");
        }

        public void ApplyAll()
        {
            SettingsItem[] all = SettingsProfile.BuildDefault();
            for (int i = 0; i < all.Length; i++)
            {
                SettingsItem item = all[i];
                if (item == null) continue;
                if (!IsEnabled(item.id)) EnforceDisabled(item.id);
            }
            ScreenManager screen = FindObjectOfType<ScreenManager>();
            if (screen != null) screen.SetScreensEnabled(IsEnabled("screens"));
        }

        public Dictionary<string, bool> GetAll()
        {
            Dictionary<string, bool> copy = new Dictionary<string, bool>();
            SettingsItem[] all = SettingsProfile.BuildDefault();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null) copy[all[i].id] = IsEnabled(all[i].id);
            }
            return copy;
        }

        public string GetStatus()
        {
            SettingsItem[] all = SettingsProfile.BuildDefault();
            int on = 0;
            List<string> off = new List<string>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                if (IsEnabled(all[i].id)) on++;
                else off.Add(all[i].displayName);
            }
            return "设置：" + on + "/" + all.Length + " 项开启" + (off.Count > 0 ? "，已关闭：" + string.Join("、", off.ToArray()) : "（默认全部开启）");
        }

        void EnforceDisabled(string id)
        {
            RuntimeAiManager mgr = RuntimeAiManager.Instance != null ? RuntimeAiManager.Instance : FindObjectOfType<RuntimeAiManager>();
            switch (id)
            {
                case "ai_assistant":
                    if (mgr != null && mgr.IsPanelOpen) mgr.ClosePanel();
                    break;
                case "ai_voice":
                    if (mgr != null && mgr.Voice != null)
                    {
                        mgr.Voice.CancelRecording();
                    }
                    break;
                case "ai_tts":
                    if (mgr != null && mgr.Voice != null)
                    {
                        mgr.Voice.StopSpeaking("settings_disabled");
                    }
                    break;
                case "guide":
                {
                    ExhibitAudioGuide guide = mgr != null && mgr.AudioGuide != null ? mgr.AudioGuide : FindObjectOfType<ExhibitAudioGuide>();
                    if (guide != null) guide.StopPlaybackForSettings();
                    break;
                }
                case "inspect":
                {
                    ExhibitInspectController inspect = mgr != null && mgr.Inspect != null ? mgr.Inspect : FindObjectOfType<ExhibitInspectController>();
                    if (inspect != null && inspect.IsInspecting) inspect.End();
                    ExhibitDisassemblyController disassembly = FindObjectOfType<ExhibitDisassemblyController>();
                    if (disassembly != null && disassembly.IsActive) disassembly.End();
                    break;
                }
                case "stamps":
                    if (StampServicePanel.IsOpen && StampServicePanel.Instance != null) StampServicePanel.Instance.Close();
                    break;
                case "quiz":
                    if (QuizPanel.IsOpen && QuizPanel.Instance != null) QuizPanel.Instance.Close();
                    break;
                case "atmosphere":
                    if (AtmospherePanel.IsOpen && AtmospherePanel.Instance != null) AtmospherePanel.Instance.Close();
                    break;
                case "architecture":
                    if (ArchitecturePanel.IsOpen && ArchitecturePanel.Instance != null) ArchitecturePanel.Instance.Close();
                    if (ArchitectureVisualController.Instance != null) ArchitectureVisualController.Instance.Close();
                    break;
                case "companion":
                    if (CompanionPanel.IsOpen && CompanionPanel.Instance != null) CompanionPanel.Instance.Close();
                    if (CompanionController.Instance != null) CompanionController.Instance.Close();
                    break;
                case "soundscape":
                    if (SoundscapePanel.IsOpen && SoundscapePanel.Instance != null) SoundscapePanel.Instance.Close();
                    if (SoundscapeController.Instance != null) SoundscapeController.Instance.Close();
                    break;
                case "screens":
                {
                    ScreenManager screen = FindObjectOfType<ScreenManager>();
                    if (screen != null) screen.SetScreensEnabled(false);
                    break;
                }
                case "gaze_hint":
                    // 动态门控：ExhibitGazeTarget.OnGUI 与 RuntimeAiManager 注视问答回退会读取开关。
                    break;
            }
        }
    }
}