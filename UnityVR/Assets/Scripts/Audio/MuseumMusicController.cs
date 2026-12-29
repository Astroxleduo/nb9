using System.Collections.Generic;
using NB9.AI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.Audio
{
    /// <summary>
    /// 博物馆纯音乐播放核心（离线本地 OGG，无网络依赖）：
    /// - 5 首中国风纯音乐，对应 5 个展厅主题（Resources/Music/*.ogg，按需加载当前曲目，切歌卸载上一首）；
    /// - 公开 API：Play / Pause / Resume / Toggle / Stop / Next / Previous / SelectTrack / SetVolume / AdjustVolume；
    /// - 播放纯音乐时自动关闭合成声景；导览语音 / TTS 播放时自动降低音量避让；
    /// - 桌面端 OnGUI 由 MuseumMusicPanel 提供（T 打开面板，左上角迷你播放条可快速播放/暂停/切歌）。
    /// </summary>
    [DefaultExecutionOrder(41)]
    public class MuseumMusicController : MonoBehaviour
    {
        public const string ObjectName = "_MuseumMusicRuntime";
        public const string ResourceFolder = "Music/";

        public class MusicTrack
        {
            public readonly string id;
            public readonly string title;
            public readonly string subtitle;
            public readonly string hallName;
            public readonly string resourcePath;

            public MusicTrack(string id, string title, string subtitle, string hallName, string resourcePath)
            {
                this.id = id;
                this.title = title;
                this.subtitle = subtitle;
                this.hallName = hallName;
                this.resourcePath = resourcePath;
            }
        }

        public static readonly MusicTrack[] Tracks =
        {
            new MusicTrack("hemudu_mist", "河姆渡·晨雾", "骨笛与古琴 · 悠远水泽", "河姆渡·民俗厅", ResourceFolder + "hemudu_mist"),
            new MusicTrack("celadon_breeze", "越窑·青韵", "古筝与竹笛 · 江南温润", "越窑青瓷厅", ResourceFolder + "celadon_breeze"),
            new MusicTrack("silver_moon", "银塔·月华", "编钟与弦乐 · 庄重空灵", "青铜银器厅", ResourceFolder + "silver_moon"),
            new MusicTrack("bamboo_wind", "竹影·听风", "竹笛与古琴 · 清幽淡远", "明清竹刻厅", ResourceFolder + "bamboo_wind"),
            new MusicTrack("zodiac_echo", "兽首·回望", "二胡与低弦 · 历史回响", "圆明园兽首厅", ResourceFolder + "zodiac_echo")
        };

        public static MuseumMusicController Instance { get; private set; }

        /// <summary>当前会话是否已开始（播放中或暂停中）。</summary>
        public bool IsOpen { get; private set; }
        public bool IsPaused { get; private set; }
        public bool IsPlaying { get { return IsOpen && !IsPaused && source != null && source.isPlaying; } }
        public int CurrentIndex { get; private set; }
        public MusicTrack CurrentTrack { get { return Tracks[Mathf.Clamp(CurrentIndex, 0, Tracks.Length - 1)]; } }
        public float Volume { get { return volume; } }
        public float LastOutputVolume { get; private set; }
        public float CurrentTime { get { return source != null && source.clip != null ? Mathf.Clamp(source.time, 0f, source.clip.length) : 0f; } }
        public float Duration { get { return source != null && source.clip != null ? source.clip.length : 0f; } }
        public string LastError { get; private set; } = string.Empty;
        public AudioClip ActiveClip { get { return activeClip; } }

        [Header("背景音乐音量（低于导览语音）")]
        [Range(0f, 1f)] public float volume = 0.52f;
        [Range(0f, 1f)] public float duckedVolumeScale = 0.35f;
        public float fadeSeconds = 0.65f;

        AudioSource source;
        AudioClip activeClip;
        RuntimeAiManager manager;
        readonly Dictionary<string, string> failedLoads = new Dictionary<string, string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            if (SceneManager.GetActiveScene().name != "SampleScene") return;
            if (FindObjectOfType<MuseumMusicController>() != null) return;
            GameObject go = new GameObject(ObjectName);
            go.AddComponent<MuseumMusicController>();
        }

        public static MuseumMusicController EnsureExists(RuntimeAiManager mgr = null)
        {
            if (Instance != null) return Instance;
            MuseumMusicController existing = FindObjectOfType<MuseumMusicController>();
            if (existing != null)
            {
                if (mgr != null) existing.manager = mgr;
                Instance = existing;
                return existing;
            }
            GameObject go = new GameObject(ObjectName);
            MuseumMusicController created = go.AddComponent<MuseumMusicController>();
            created.manager = mgr;
            Instance = created;
            return created;
        }

        void Awake()
        {
            Instance = this;
            EnsureRefs();
            if (CurrentIndex < 0 || CurrentIndex >= Tracks.Length) CurrentIndex = 0;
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
            if (source == null) return;
            if (!IsOpen)
            {
                LastOutputVolume = 0f;
                return;
            }
            float target = IsPaused ? 0f : volume * (IsDucked() ? duckedVolumeScale : 1f);
            if (!IsPaused)
            {
                float fade = Mathf.Max(0.05f, fadeSeconds);
                source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime / fade);
                LastOutputVolume = source.volume;
            }
            else
            {
                LastOutputVolume = 0f;
            }
        }

        // ------------------------------------------------------------------ 公开控制 API
        /// <summary>开始或继续当前选中的纯音乐。</summary>
        public bool Play()
        {
            return PlayTrack(CurrentIndex);
        }

        public bool Toggle()
        {
            if (IsOpen && !IsPaused) { Pause(); return true; }
            if (IsOpen && IsPaused) { Resume(); return true; }
            return Play();
        }

        public void Pause()
        {
            if (!IsOpen || IsPaused) return;
            IsPaused = true;
            if (source != null && source.isPlaying) source.Pause();
            LastOutputVolume = 0f;
        }

        public bool Resume()
        {
            if (!IsOpen) return Play();
            if (source == null) return PlayTrack(CurrentIndex);
            IsPaused = false;
            if (!source.isPlaying) source.UnPause();
            return true;
        }

        public void Stop()
        {
            IsOpen = false;
            IsPaused = false;
            LastOutputVolume = 0f;
            StopSourceAndUnload();
        }

        public bool Next()
        {
            int next = (CurrentIndex + 1) % Tracks.Length;
            return PlayTrack(next);
        }

        public bool Previous()
        {
            int prev = (CurrentIndex - 1 + Tracks.Length) % Tracks.Length;
            return PlayTrack(prev);
        }

        public bool SelectTrack(int index)
        {
            if (Tracks.Length == 0) return false;
            index = (index % Tracks.Length + Tracks.Length) % Tracks.Length;
            if (index == CurrentIndex && IsOpen && activeClip != null)
            {
                if (IsPaused) return Resume();
                return true;
            }
            return PlayTrack(index);
        }

        public bool PlayById(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < Tracks.Length; i++)
                if (Tracks[i].id == id) return PlayTrack(i);
            return false;
        }

        /// <summary>播放指定曲目：同一首已加载时只切换播放/暂停状态；切歌时释放上一首内存。</summary>
        public bool PlayTrack(int index)
        {
            if (Tracks.Length == 0) return false;
            index = Mathf.Clamp(index, 0, Tracks.Length - 1);
            bool sameTrack = index == CurrentIndex && activeClip != null && source != null && source.clip == activeClip;
            if (sameTrack)
            {
                CurrentIndex = index;
                IsOpen = true;
                if (IsPaused) Resume();
                else if (!source.isPlaying) source.Play();
                else return true;
                return true;
            }

            // 纯音乐与合成声景互斥，避免两层背景声叠加。
            if (SoundscapeController.Instance != null && SoundscapeController.Instance.IsOpen)
                SoundscapeController.Instance.Close();

            EnsureSource();
            if (source == null)
            {
                LastError = "audio_source_create_failed";
                return false;
            }

            StopSourceAndUnload();
            CurrentIndex = index;
            MusicTrack track = CurrentTrack;
            LastError = string.Empty;
            AudioClip clip = null;
            string failReason;
            if (failedLoads.TryGetValue(track.id, out failReason))
            {
                LastError = failReason;
                IsOpen = false;
                IsPaused = false;
                return false;
            }
            try
            {
                clip = Resources.Load<AudioClip>(track.resourcePath);
            }
            catch (System.Exception ex)
            {
                LastError = ex.Message;
            }
            if (clip == null)
            {
                if (string.IsNullOrEmpty(LastError)) LastError = "clip_not_found:" + track.resourcePath;
                failedLoads[track.id] = LastError;
                IsOpen = false;
                IsPaused = false;
                return false;
            }

            activeClip = clip;
            source.clip = clip;
            source.loop = true;
            source.time = 0f;
            source.volume = 0f;
            source.Play();
            IsOpen = true;
            IsPaused = false;
            LastOutputVolume = 0f;
            return true;
        }

        public void SetVolume(float value)
        {
            volume = Mathf.Clamp01(value);
        }

        public float AdjustVolume(float delta)
        {
            SetVolume(volume + delta);
            return volume;
        }

        public string GetStatus()
        {
            if (!IsOpen) return "纯音乐未播放（按 T 打开纯音乐面板）。";
            string state = IsPaused ? "已暂停" : "播放中";
            int t = Mathf.FloorToInt(CurrentTime);
            int total = Mathf.FloorToInt(Duration);
            return string.Format("纯音乐：{0}（{1} {2}:{3:00}/{4}:{5:00}） · 音量 {6}%{7}",
                CurrentTrack.title, state, t / 60, t % 60, total / 60, total % 60,
                Mathf.RoundToInt(volume * 100f), IsDucked() && !IsPaused ? " · 自动避让中" : "");
        }

        public void Reset()
        {
            Stop();
            volume = 0.52f;
            duckedVolumeScale = 0.35f;
            fadeSeconds = 0.65f;
            CurrentIndex = 0;
            LastError = string.Empty;
            failedLoads.Clear();
        }

        // ------------------------------------------------------------------ 内部工具
        bool IsDucked()
        {
            SoundscapeController sc = SoundscapeController.Instance;
            return sc != null && sc.IsExternalAudioActive();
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
                source.priority = 112;
            }
            catch (System.Exception ex)
            {
                LastError = ex.Message;
                source = null;
            }
        }

        void StopSourceAndUnload()
        {
            if (source != null)
            {
                try { source.Stop(); source.clip = null; } catch { }
            }
            if (activeClip != null)
            {
                try { Resources.UnloadAsset(activeClip); } catch { }
                activeClip = null;
            }
        }

        void ReleaseAudio()
        {
            StopSourceAndUnload();
            if (source != null)
            {
                try
                {
                    if (Application.isPlaying) Destroy(source);
                    else DestroyImmediate(source);
                }
                catch { }
                source = null;
            }
        }
    }
}