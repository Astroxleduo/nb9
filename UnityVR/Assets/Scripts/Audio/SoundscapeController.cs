using System.Collections.Generic;
using NB9.AI;
using NB9.Atmosphere;
using Museum.Preview;
using NB9.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.Audio
{
    /// <summary>
    /// 空间音效与声景运行时组件（离线/无外部大音频）：
    /// - 6 个通用声景主题，运行时用确定性算法生成 2 秒低采样率单声道循环 AudioClip（合成示意，非馆方实录）；
    /// - 最多 1 个 AudioSource，淡入淡出、音量上限低于 TTS、导览/TTS/语音时自动 ducking/避让；
    /// - 支持 Open/Close/PlaySoundscape/StopSoundscape/SetMasterVolume/SetAmbientVolume/SetDucking/SetMuted/
    ///   SetLectureOnly/CycleSoundscape/UpdateZone/GetStatus/Reset 等公开 API；
    /// - 与氛围模式联动但独立开关；桌面 OnGUI 由 SoundscapePanel 提供，XR 端直接调用公开 API。
    /// </summary>
    [DefaultExecutionOrder(42)]
    public class SoundscapeController : MonoBehaviour
    {
        public const string ObjectName = "_SoundscapeRuntime";
        public const int SampleRate = 16000;
        public const float ClipSeconds = 2f;
        public const int SampleCount = 32000;

        public static SoundscapeController Instance { get; private set; }

        public bool IsOpen { get; private set; }
        public string CurrentSoundscapeId { get; private set; } = string.Empty;
        public SoundscapeProfile CurrentProfile { get; private set; }
        public string CurrentZone { get; private set; } = string.Empty;
        public float MasterVolume { get { return masterVolume; } }
        public float AmbientVolume { get { return ambientVolume; } }
        public bool IsMuted { get { return userMuted; } }
        public bool IsLectureOnly { get { return lectureOnly; } }
        public bool IsForcedDucking { get { return forcedDucking; } }
        public bool Ducking { get { return forcedDucking || IsExternalAudioActive(); } }
        public float LastOutputVolume { get; private set; }
        public int GeneratedClipCount { get; private set; }
        public int ActiveSourceCount { get { return source != null ? 1 : 0; } }
        public AudioClip ActiveClip { get { return activeClip; } }
        public string ActiveClipId { get { return activeClipId; } }
        public string LastAudioError { get; private set; } = string.Empty;

        [Header("默认音量（环境音始终低于 TTS）")]
        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [Range(0f, 1f)] public float ambientVolume = 0.7f;
        public bool autoSwitchByZone = true;

        [Header("可选区域/环境覆盖（供探针/XR 配置）")]
        public bool useZoneOverride;
        public string zoneOverride = string.Empty;
        public bool useAtmosphereOverride;
        public string atmosphereModeOverride = "default";
        public bool useExternalAudioOverride;
        public bool externalGuidePlaying;
        public bool externalVoiceActive;
        public float overrideTtsVolume = -1f;

        bool userMuted;
        bool lectureOnly;
        bool forcedDucking;
        AudioSource source;
        AudioClip activeClip;
        string activeClipId = string.Empty;
        RuntimeAiManager manager;
        readonly SoundscapeCooldownState cooldown = new SoundscapeCooldownState();
        float lastZoneCheck = -999f;
        const float ZoneSwitchCooldown = 2f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            if (SceneManager.GetActiveScene().name != "SampleScene") return;
            if (FindObjectOfType<SoundscapeController>() != null) return;
            GameObject go = new GameObject(ObjectName);
            go.AddComponent<SoundscapeController>();
        }

        public static SoundscapeController EnsureExists(RuntimeAiManager mgr = null)
        {
            if (Instance != null) return Instance;
            SoundscapeController existing = FindObjectOfType<SoundscapeController>();
            if (existing != null)
            {
                if (mgr != null) existing.manager = mgr;
                Instance = existing;
                return existing;
            }
            GameObject go = new GameObject(ObjectName);
            SoundscapeController created = go.AddComponent<SoundscapeController>();
            created.manager = mgr;
            Instance = created;
            return created;
        }

        void Awake()
        {
            Instance = this;
            EnsureRefs();
        }

        void OnDestroy()
        {
            ReleaseAudio();
            if (Instance == this) Instance = null;
        }

        void EnsureRefs()
        {
            if (manager == null) manager = RuntimeAiManager.Instance != null ? RuntimeAiManager.Instance : FindObjectOfType<RuntimeAiManager>();
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            EnsureRefs();
            float target = EvaluateOutputVolume();
            if (source != null)
            {
                float fade = CurrentProfile != null ? Mathf.Max(0.1f, CurrentProfile.fadeSeconds) : 0.8f;
                float maxStep = (Time.unscaledDeltaTime / fade) * 0.45f;
                source.volume = Mathf.MoveTowards(source.volume, target, maxStep);
                if (!IsOpen && source.isPlaying && source.volume <= 0.001f) source.Stop();
            }
            if (IsOpen && CurrentProfile != null && autoSwitchByZone)
            {
                float now = Time.unscaledTime;
                if (now - lastZoneCheck >= 1f)
                {
                    lastZoneCheck = now;
                    if (useZoneOverride)
                    {
                        if (!string.IsNullOrEmpty(zoneOverride)) UpdateZone(zoneOverride);
                    }
                    else
                    {
                        PanoramaHUD hud = manager != null && manager.Hud != null ? manager.Hud : FindObjectOfType<PanoramaHUD>();
                        if (hud != null && hud.hotspots != null && hud.hotspots.Length > 0)
                        {
                            int idx = hud.NearestHotspotIndex();
                            string title = hud.HotspotTitle(idx);
                            if (!string.IsNullOrEmpty(title)) UpdateZone(title);
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ 公开控制 API
        public bool Open()
        {
            if (!GameSettingsController.IsFeatureEnabled("soundscape")) return false;
            EnsureRefs();
            if (IsOpen && CurrentProfile != null)
            {
                EvaluateOutputVolume();
                return true;
            }
            string target = CurrentSoundscapeId;
            if (string.IsNullOrEmpty(target) && !string.IsNullOrEmpty(CurrentZone)) target = SoundscapeCatalog.MatchZone(CurrentZone);
            if (string.IsNullOrEmpty(target)) target = SoundscapeCatalog.SoundscapeIds[0];
            return PlaySoundscape(target);
        }

        public void Close()
        {
            IsOpen = false;
            StopPlaybackInternal();
            ReleaseClip();
            CurrentSoundscapeId = string.Empty;
            CurrentProfile = null;
            LastOutputVolume = 0f;
        }

        public bool Toggle()
        {
            if (IsOpen) { Close(); return false; }
            return Open();
        }

        public bool PlaySoundscape(string idOrAlias)
        {
            if (!GameSettingsController.IsFeatureEnabled("soundscape")) return false;
            SoundscapeProfile p;
            if (!SoundscapeCatalog.TryParse(idOrAlias, out p) || p == null) return false;
            if (MuseumMusicController.Instance != null && MuseumMusicController.Instance.IsOpen)
                MuseumMusicController.Instance.Stop();
            EnsureRefs();
            IsOpen = true;
            userMuted = false;
            lectureOnly = false;
            CurrentSoundscapeId = p.id;
            CurrentProfile = p;
            if (activeClip == null || activeClipId != p.id)
            {
                ReleaseClip();
                activeClip = BuildClipFor(p);
                activeClipId = p.id;
                if (activeClip != null) GeneratedClipCount++;
            }
            if (Application.isPlaying)
            {
                EnsureSource();
                if (source != null)
                {
                    source.loop = true;
                    source.clip = activeClip;
                    source.volume = 0f;
                    if (activeClip != null && !source.isPlaying) source.Play();
                }
                cooldown.Mark(Time.unscaledTime);
            }
            EvaluateOutputVolume();
            return true;
        }

        public void StopSoundscape()
        {
            Close();
        }

        public bool CycleSoundscape()
        {
            int idx = -1;
            for (int i = 0; i < SoundscapeCatalog.SoundscapeIds.Length; i++)
            {
                if (SoundscapeCatalog.SoundscapeIds[i] == CurrentSoundscapeId) { idx = i; break; }
            }
            int next = (idx + 1 + SoundscapeCatalog.SoundscapeIds.Length) % SoundscapeCatalog.SoundscapeIds.Length;
            return PlaySoundscape(SoundscapeCatalog.SoundscapeIds[next]);
        }

        public void SetMasterVolume(float value)
        {
            masterVolume = Mathf.Clamp01(value);
            EvaluateOutputVolume();
        }

        public void SetAmbientVolume(float value)
        {
            ambientVolume = Mathf.Clamp(value, 0.1f, 1f);
            EvaluateOutputVolume();
        }

        /// <summary>按步长调整环境音音量，返回调整后的环境音量。</summary>
        public float AdjustVolume(float delta)
        {
            ambientVolume = Mathf.Clamp(ambientVolume + delta, 0.1f, 1f);
            EvaluateOutputVolume();
            return ambientVolume;
        }

        public void SetDucking(bool value)
        {
            forcedDucking = value;
            EvaluateOutputVolume();
        }

        public void SetMuted(bool value)
        {
            userMuted = value;
            if (!value) lectureOnly = false;
            if (value && Application.isPlaying && source != null) { /* Update 中淡出到 0 */ }
            EvaluateOutputVolume();
        }

        public void SetLectureOnly(bool value)
        {
            lectureOnly = value;
            if (value) userMuted = false;
            EvaluateOutputVolume();
        }

        public bool UpdateZone(string zoneTitleOrAlias)
        {
            if (!GameSettingsController.IsFeatureEnabled("soundscape")) return false;
            if (string.IsNullOrEmpty(zoneTitleOrAlias)) return false;
            string title = zoneTitleOrAlias.Trim();
            string id = SoundscapeCatalog.MatchZone(title);
            bool zoneChanged = CurrentZone != title;
            CurrentZone = title;
            if (string.IsNullOrEmpty(id)) return false;
            if (!IsOpen) return false;
            if (id == CurrentSoundscapeId)
            {
                EvaluateOutputVolume();
                return true;
            }
            if (Application.isPlaying && !cooldown.CanSwitch(Time.unscaledTime, ZoneSwitchCooldown)) return false;
            if (!PlaySoundscape(id)) return false;
            if (Application.isPlaying) cooldown.Mark(Time.unscaledTime);
            if (manager != null && zoneChanged) manager.RecordEvent("soundscape_zone", title + "→" + id);
            return true;
        }

        public string GetStatus()
        {
            if (!IsOpen || CurrentProfile == null) return "环境音未开启（说“打开声景”或按 I 打开面板）。";
            string flags = string.Empty;
            if (userMuted) flags += " · 已静音";
            if (lectureOnly) flags += " · 只听讲解";
            if (Ducking && !userMuted && !lectureOnly) flags += " · 自动避让中";
            return "声景：" + CurrentProfile.displayName + "（合成示意） · 输出 " + Mathf.RoundToInt(LastOutputVolume * 100f) + "%" + flags;
        }

        public void Reset()
        {
            Close();
            masterVolume = 0.8f;
            ambientVolume = 0.7f;
            userMuted = false;
            lectureOnly = false;
            forcedDucking = false;
            autoSwitchByZone = true;
            useZoneOverride = false;
            zoneOverride = string.Empty;
            useAtmosphereOverride = false;
            atmosphereModeOverride = "default";
            useExternalAudioOverride = false;
            externalGuidePlaying = false;
            externalVoiceActive = false;
            overrideTtsVolume = -1f;
            CurrentZone = string.Empty;
            cooldown.Reset();
            lastZoneCheck = -999f;
            LastOutputVolume = 0f;
        }

        // ------------------------------------------------------------------ 音量/避让
        public bool IsExternalAudioActive()
        {
            if (useExternalAudioOverride) return externalGuidePlaying || externalVoiceActive;
            EnsureRefs();
            if (manager == null) return false;
            if (manager.AudioGuide != null && (manager.AudioGuide.IsPlaying || manager.AudioGuide.IsLoading)) return true;
            if (manager.Voice != null && (manager.Voice.IsRecording || manager.Voice.IsTranscribing ||
                                          manager.Voice.IsSpeakingTts || manager.Voice.IsSynthesizing)) return true;
            return false;
        }

        public string GetAtmosphereMode()
        {
            if (useAtmosphereOverride) return string.IsNullOrEmpty(atmosphereModeOverride) ? "default" : atmosphereModeOverride;
            AtmosphereController atm = AtmosphereController.Instance != null ? AtmosphereController.Instance : FindObjectOfType<AtmosphereController>();
            return atm != null ? atm.CurrentMode : "default";
        }

        public float GetAtmosphereScale()
        {
            string mode = GetAtmosphereMode();
            if (mode == "quiet") return 0.35f;
            if (mode == "guide") return 0.55f;
            if (mode == "elder") return 0.75f;
            return 1f;
        }

        public float GetEffectiveTtsVolume()
        {
            if (overrideTtsVolume >= 0f) return overrideTtsVolume;
            EnsureRefs();
            if (manager != null && manager.Voice != null) return manager.Voice.TtsVolume;
            return 1f;
        }

        /// <summary>计算当前环境音应输出的音量（纯状态计算，编辑态/探针可调用）。</summary>
        public float EvaluateOutputVolume()
        {
            if (!IsOpen || CurrentProfile == null)
            {
                LastOutputVolume = 0f;
                return 0f;
            }
            bool duck = forcedDucking || IsExternalAudioActive();
            bool mute = userMuted || lectureOnly;
            float v = SoundscapeCatalog.ComputeOutputVolume(CurrentProfile, masterVolume, ambientVolume, duck, mute,
                GetEffectiveTtsVolume(), GetAtmosphereScale());
            LastOutputVolume = v;
            return v;
        }

        // ------------------------------------------------------------------ 合成音频
        public static float[] SynthesizeSamples(SoundscapeProfile p, int sampleRate, float seconds)
        {
            if (sampleRate < 1000) sampleRate = SampleRate;
            if (seconds <= 0f) seconds = ClipSeconds;
            int count = Mathf.RoundToInt(sampleRate * seconds);
            float[] data = new float[count];
            if (p == null || count <= 0) return data;
            float tau = Mathf.PI * 2f;
            uint state = (uint)(p.noiseSeed * 2654435761u + 17u);
            if (state == 0u) state = 1u;
            float smooth = 0f;
            float smoothK = Mathf.Clamp(p.noiseHz / 6000f, 0.02f, 0.45f);
            float edge = Mathf.Min(0.12f, seconds * 0.2f);
            float amp = Mathf.Clamp(p.amplitude, 0.05f, 0.8f);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sampleRate;
                state = state * 1664525u + 1013904223u;
                float rnd = ((state >> 8) & 0xFFFFu) / 32767.5f - 1f;
                smooth += (rnd - smooth) * smoothK;
                float tone = Mathf.Sin(tau * p.toneHz * t + p.noiseSeed * 0.13f);
                float pulseWave = Mathf.Sin(tau * p.pulseHz * t);
                float pulse = Mathf.Pow(Mathf.Clamp01(pulseWave) * 0.5f, 6f) * 2f;
                float env = 1f;
                if (edge > 0.0001f)
                {
                    env = Mathf.Clamp01(Mathf.Min(t / edge, (seconds - t) / edge));
                }
                float s = amp * (p.noiseMix * smooth + p.toneMix * tone + p.pulseMix * pulse) * env;
                if (float.IsNaN(s) || float.IsInfinity(s)) s = 0f;
                data[i] = Mathf.Clamp(s, -0.95f, 0.95f);
            }
            return data;
        }

        AudioClip BuildClipFor(SoundscapeProfile p)
        {
            if (p == null) return null;
            try
            {
                float[] data = SynthesizeSamples(p, SampleRate, ClipSeconds);
                AudioClip clip = AudioClip.Create("Soundscape_" + p.id, data.Length, 1, SampleRate, false);
                if (clip == null)
                {
                    LastAudioError = "clip_create_failed";
                    return null;
                }
                clip.SetData(data, 0);
                LastAudioError = string.Empty;
                return clip;
            }
            catch (System.Exception ex)
            {
                LastAudioError = ex.Message;
                return null;
            }
        }

        void EnsureSource()
        {
            if (source != null) return;
            try
            {
                source = gameObject.GetComponent<AudioSource>();
                if (source == null) source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0f;
                source.volume = 0f;
                source.priority = 96;
            }
            catch (System.Exception ex)
            {
                LastAudioError = ex.Message;
                source = null;
            }
        }

        void StopPlaybackInternal()
        {
            if (source != null)
            {
                try { source.Stop(); source.clip = null; } catch { }
            }
        }

        void ReleaseClip()
        {
            if (activeClip != null)
            {
                try { DestroySafe(activeClip); } catch { }
                activeClip = null;
            }
            activeClipId = string.Empty;
        }

        void ReleaseAudio()
        {
            StopPlaybackInternal();
            if (source != null)
            {
                try { DestroySafe(source); } catch { }
                source = null;
            }
            ReleaseClip();
        }

        static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}