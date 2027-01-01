using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Museum.Preview;
using NB9.Settings;
using UnityEngine;
using UnityEngine.Networking;

namespace NB9.Exhibits
{
    [Serializable]
    public class AudioScriptItem
    {
        public string id;
        public string name;
        public string text;
        public float duration_sec;
        public bool inferred;
    }

    [Serializable]
    public class AudioScriptFile
    {
        public int version;
        public AudioScriptItem[] items;
    }

    [Serializable]
    public class AudioIndexItem
    {
        public string id;
        public string name;
        public string file;
        public float duration_sec;
        public bool inferred;
    }

    [Serializable]
    public class AudioIndexFile
    {
        public int version;
        public AudioIndexItem[] items;
    }

    /// <summary>
    /// E-4 / T27：Unity 运行时语音导览控制器（100 件：31 主展 + 69 扩展/特别展）。
    ///
    /// - 对主清单与扩展/特别展中存在于 voice_index.json / audio-scripts.json 的展品启用；
    /// - 元数据优先从后端 /assets/docs/audio/voice_index.json 与 /assets/audio-scripts.json 加载；
    /// - 音频按题需从 /assets/docs/audio/{id}.mp3 下载（AudioType.MPEG），不预加载、不复制进 StreamingAssets；
    /// - 2D AudioSource 单音轨，必须用户触发播放；缓存当前 AudioClip 直到切换/关闭/卸载时释放；
    /// - 字幕按口播稿标点分句，按 AudioSource.time / clip.length 估算当前句并高亮显示上下文；
    /// - 失败显示「音频不可用」，不影响 3D 浏览；主展 5 件推测复原标注「推测复原，非文物实测」，其余标注「教学示意 · 非文物实测」。
    ///
    /// 桌面：ExhibitInfoPanel 内按钮（或 P/R/M 键）；头显：世界空间信息卡/放大观察字幕，
    /// 信息卡内 R3 播放/暂停、菜单键 ≡ 重播；进入放大观察时继续播放，退出时停止并释放。
    /// </summary>
    public class ExhibitAudioGuide : MonoBehaviour
    {
        public ExhibitInfoPanel panel;
        public ExhibitInspectController inspect;
        [Tooltip("可选：可拆解展品在信息卡内把 R3 让给实时拆解，避免与语音播放/暂停冲突")]
        public ExhibitDisassemblyController disassembly;
        public PlayerInputRouter router;
        [Tooltip("后端地址；若 ExhibitManager 存在则优先沿用其 baseUrl（PICO 局域网联调统一改那里）")]
        public string baseUrl = Nb9Backend.BaseUrl;
        public float requestTimeoutSeconds = 8f;
        // R86：头显扬声器上导览语音偏响，默认从 0.9 降到 0.65（约 -2.8dB），仍保留 SetVolume/AdjustVolume 可调。
    [Range(0f, 1f)] public float defaultVolume = 0.65f;
        public bool autoLoadCatalog = true;
        [Tooltip("R75：语音索引加载失败后，再次打开信息卡时允许自动重试的最小间隔（秒）")]
        public float catalogRetryCooldownSeconds = 3f;
        [Tooltip("R75：单次加载语音索引的尝试次数（首次 + 退避重试），覆盖“App 先启动、后端/热点晚几秒就绪”的冷启动场景")]
        public int catalogLoadAttempts = 3;

        enum CatalogState { Idle, Loading, Ready, Failed }
        enum PlaybackState { Idle, Loading, Playing, Paused, Ended, Error }

        class AudioEntry
        {
            public string id;
            public string name;
            public string text;
            public string fileName;
            public float durationHint;
            public bool inferred;
            public string[] sentences;
        }

        readonly Dictionary<string, AudioEntry> entries = new Dictionary<string, AudioEntry>(128);
        readonly List<string> sentenceList = new List<string>(8);

        CatalogState catalogState = CatalogState.Idle;
        bool catalogFromNetwork = false;
        bool offlineAudioAvailable = false;
        PlaybackState playbackState = PlaybackState.Idle;
        Coroutine catalogRoutine;
        Coroutine loadRoutine;
        int loadGeneration;
        ExhibitInfo activeInfo;
        AudioEntry entry;
        AudioSource source;
        AudioClip currentClip;
        ExhibitManager manager;
        float volume = 0.65f;
        bool muted;
        string errorMessage = string.Empty;
        string lastLoggedId = string.Empty;
        float lastCatalogAttemptTime = -999f;
        int catalogAttemptCount;
        int sentenceIndex = -1;
        float currentTimeFallback;
        float playStartedAt;

        // ---------------------------------------------------------------- 公开状态（供 UI / 自动化测试读取）
        public bool IsAttached { get { return activeInfo != null; } }
        public string ActiveExhibitId { get { return activeInfo != null ? activeInfo.exhibitId : string.Empty; } }
        /// <summary>当前展位实际使用的配音 key：单展位覆盖配音优先，否则跟随展品模型默认导览。</summary>
        public string ActiveVoiceoverId { get { return activeInfo != null ? AudioKeyFor(activeInfo) : string.Empty; } }
        public bool IsExtendedAttached { get { return activeInfo != null && activeInfo.isExtended; } }

        public static string AudioKeyFor(ExhibitInfo info)
        {
            if (info == null) return string.Empty;
            if (!string.IsNullOrEmpty(info.voiceoverId))
            {
                string trimmed = info.voiceoverId.Trim();
                if (trimmed.Length > 0) return trimmed;
            }
            return info.exhibitId;
        }

        /// <summary>处于主清单/扩展索引中的条目才显示语音入口；索引加载中/失败时显示加载/错误提示。</summary>
        public bool HasEntry
        {
            get
            {
                if (activeInfo == null) return false;
                if (entry != null) return true;
                return catalogState != CatalogState.Ready;
            }
        }

        public bool IsInferred { get { return entry != null && entry.inferred; } }
        public bool IsPlaying { get { return source != null && source.clip != null && source.isPlaying; } }
        public bool IsPaused { get { return playbackState == PlaybackState.Paused; } }
        public bool IsLoading { get { return playbackState == PlaybackState.Loading || (activeInfo != null && catalogState == CatalogState.Loading); } }
        public bool HasError { get { return playbackState == PlaybackState.Error || (activeInfo != null && catalogState == CatalogState.Failed); } }
        public bool IsMuted { get { return muted; } }
        public float Volume { get { return volume; } }
        public float CurrentTime
        {
            get
            {
                if (source != null && source.clip != null) return Mathf.Clamp(source.time, 0f, source.clip.length);
                return currentTimeFallback;
            }
        }
        public float Duration
        {
            get
            {
                if (source != null && source.clip != null) return source.clip.length;
                return entry != null ? entry.durationHint : 0f;
            }
        }
        public int CatalogCount { get { return entries.Count; } }
        public int SentenceCount { get { return sentenceList != null ? sentenceList.Count : 0; } }
        public int CurrentSentenceIndex { get { return sentenceIndex; } }
        public bool CatalogReady { get { return catalogState == CatalogState.Ready; } }
        public bool CatalogFailed { get { return catalogState == CatalogState.Failed; } }
        public string ErrorMessage { get { return errorMessage; } }
        public AudioClip CurrentClip { get { return currentClip; } }
        public string FactLine
        {
            get
            {
                if (activeInfo != null && activeInfo.isExtended)
                {
                    if (!string.IsNullOrEmpty(activeInfo.teachingLabel)) return activeInfo.teachingLabel;
                    if (!string.IsNullOrEmpty(activeInfo.license)) return "特别展 · " + activeInfo.license;
                }
                return IsInferred ? "推测复原，非文物实测" : "教学示意 · 非文物实测";
            }
        }

        public string StatusText
        {
            get
            {
                if (activeInfo == null) return string.Empty;
                if (entry == null)
                {
                    if (catalogState == CatalogState.Failed) return "音频不可用";
                    return "加载语音索引…";
                }
                switch (playbackState)
                {
                    case PlaybackState.Loading: return "加载语音…";
                    case PlaybackState.Error: return "音频不可用";
                    case PlaybackState.Playing: return "播放中 " + FmtTime(CurrentTime) + " / " + FmtTime(Duration);
                    case PlaybackState.Paused: return "已暂停 " + FmtTime(CurrentTime) + " / " + FmtTime(Duration);
                    case PlaybackState.Ended: return "已播完";
                    default: return "点击播放";
                }
            }
        }

        public string SubtitlePrev
        {
            get { return SentenceAt(sentenceIndex - 1); }
        }

        public string SubtitleCurrent
        {
            get
            {
                if (sentenceIndex < 0 && sentenceList.Count > 0) return sentenceList[0];
                return SentenceAt(sentenceIndex);
            }
        }

        public string SubtitleNext
        {
            get { return SentenceAt(sentenceIndex + 1); }
        }

        public string SubtitleContextRich
        {
            get
            {
                if (playbackState == PlaybackState.Loading) return "正在加载语音…";
                if (playbackState == PlaybackState.Error || (entry == null && catalogState == CatalogState.Failed))
                    return "音频不可用，可继续查看 3D 与文字资料";
                if (entry == null) return "正在加载语音索引…";
                StringBuilder sb = new StringBuilder(256);
                string prev = SubtitlePrev;
                string cur = SubtitleCurrent;
                string next = SubtitleNext;
                if (!string.IsNullOrEmpty(prev)) sb.Append("<color=#8D93A8>").Append(EscapeRich(prev)).Append("</color>\n");
                if (!string.IsNullOrEmpty(cur)) sb.Append("<color=#FFD08A><b>").Append(EscapeRich(cur)).Append("</b></color>");
                if (!string.IsNullOrEmpty(next)) sb.Append("\n<color=#8D93A8>").Append(EscapeRich(next)).Append("</color>");
                return sb.ToString();
            }
        }

        public string ControlHint
        {
            get
            {
                bool xr = router != null && router.mode == InputMode.XR;
                if (xr)
                {
                    if (inspect != null && inspect.IsInspecting) return "语音继续播放 · B 退出观察";
                    // R75：信息卡打开时右手轮盘不可用（CanOpen 在面板显示时返回 false），提示必须写真正能按的键：
                    // ≡ = 播放/重播（桌面同理）；不可拆解展品另可用右摇杆按下来暂停/继续。
                    bool canDisassemble = disassembly != null && activeInfo != null && disassembly.CanDisassemble(activeInfo.exhibitId);
                    return canDisassemble ? "≡ 播放 / 重播" : "≡ 播放 / 重播 · 右摇杆按下 暂停或继续";
                }
                if (inspect != null && inspect.IsInspecting) return "P 播放/暂停 · R 重播 · M 静音";
                return "按钮或 P 播放/暂停 · R 重播 · M 静音";
            }
        }

        // ---------------------------------------------------------------- 生命周期
        void Awake()
        {
            ResolveRefs();
            volume = Mathf.Clamp01(defaultVolume);
        }

        void Start()
        {
            ResolveRefs();
            if (autoLoadCatalog && catalogState == CatalogState.Idle) StartCatalogLoad();
        }

        void ResolveRefs()
        {
            if (panel == null) panel = FindObjectOfType<ExhibitInfoPanel>();
            if (inspect == null) inspect = FindObjectOfType<ExhibitInspectController>();
            if (disassembly == null) disassembly = FindObjectOfType<ExhibitDisassemblyController>();
            if (router == null) router = FindObjectOfType<PlayerInputRouter>();
            if (manager == null) manager = ExhibitManager.Instance;
        }

        string BaseUrl
        {
            get
            {
                if (manager != null && !string.IsNullOrEmpty(manager.baseUrl)) return manager.baseUrl;
                return string.IsNullOrEmpty(baseUrl) ? Nb9Backend.BaseUrl : baseUrl;
            }
        }

        void OnDestroy()
        {
            if (catalogRoutine != null) StopCoroutine(catalogRoutine);
            if (loadRoutine != null) StopCoroutine(loadRoutine);
            catalogRoutine = null;
            loadRoutine = null;
            ReleaseClip();
            if (source != null) source.clip = null;
        }

        // ---------------------------------------------------------------- 挂载 / 卸载
        /// <summary>信息面板展示某件展品时调用：停止上一条，绑定新展品（不自动播放）。</summary>
        public void Attach(ExhibitInfo info)
        {
            if (info == null) return;
            ResolveRefs();
            StopPlayback(true);
            activeInfo = info;
            entry = null;
            sentenceList.Clear();
            sentenceIndex = -1;
            errorMessage = string.Empty;
            currentTimeFallback = 0f;
            playbackState = PlaybackState.Idle;
            if (catalogState == CatalogState.Idle && autoLoadCatalog) StartCatalogLoad();
            // R75（P0-3）：冷启动时后端/反向代理可能晚于 App 就绪，此前失败后整局都不会再试；
            // 每次重新打开信息卡，若索引加载失败且已过冷却时间，自动重试一次。
            else if (catalogState == CatalogState.Failed && autoLoadCatalog && catalogRoutine == null &&
                     Time.unscaledTime - lastCatalogAttemptTime >= Mathf.Max(0f, catalogRetryCooldownSeconds))
            {
                Nb9Log.V("[Exhibit] 语音索引此前加载失败，重新打开信息卡触发重试");
                StartCatalogLoad();
            }
            RefreshEntryForActive();
            if (entry == null && catalogState == CatalogState.Failed) playbackState = PlaybackState.Error;
            Nb9Log.V("[Exhibit] 语音导览绑定 " + info.exhibitId + "（" + (HasEntry ? (entry != null ? "可播放" : "索引未就绪") : "无语音入口") + "）");
        }

        /// <summary>进入放大观察前若尚未绑定（例如直接调用 Begin），补一次 Attach。</summary>
        public void EnsureAttachedForInspect(ExhibitInfo info)
        {
            if (info == null) return;
            if (activeInfo != info) Attach(info);
        }

        /// <summary>信息面板 Hide(keepAudio=true) 时保留当前绑定与播放（进入放大观察）。</summary>
        public void KeepForInspect()
        {
        }

        /// <summary>退出放大观察时调用：停止并释放当前音轨。</summary>
        public void OnInspectExited()
        {
            Detach("inspect-exit");
        }

        /// <summary>关闭面板 / 切换展品 / 换展 / 卸载时调用：停止播放并释放 AudioClip。</summary>
        public void Detach(string reason = "detach")
        {
            if (activeInfo == null && source == null) return;
            string id = activeInfo != null ? activeInfo.exhibitId : "?";
            StopPlayback(true);
            activeInfo = null;
            entry = null;
            sentenceList.Clear();
            sentenceIndex = -1;
            playbackState = PlaybackState.Idle;
            errorMessage = string.Empty;
            currentTimeFallback = 0f;
            Nb9Log.V("[Exhibit] 语音导览停止 " + id + "（" + reason + "）");
        }

        // ---------------------------------------------------------------- 索引加载
        void StartCatalogLoad()
        {
            if (catalogRoutine != null) return;
            catalogState = CatalogState.Loading;
            errorMessage = string.Empty;
            lastCatalogAttemptTime = Time.unscaledTime;
            catalogAttemptCount = 0;
            catalogRoutine = StartCoroutine(LoadCatalogRoutine());
        }

        IEnumerator LoadCatalogRoutine()
        {
            ResolveRefs();
            string scriptsUrl = BaseUrl.TrimEnd('/') + "/assets/audio-scripts.json";
            string indexUrl = BaseUrl.TrimEnd('/') + "/assets/docs/audio/voice_index.json";
            string scriptsJson = null;
            string indexJson = null;

            // R91 离线优先：先读取 APK 内置的语音口播稿/索引（StreamingAssets/nb9/audio），
            // 离线时立即可用；有网时再尝试刷新后端数据（只尝试 1 次，短超时，不阻塞离线播报）。
            string bundleScripts = null;
            string bundleIndex = null;
            yield return Nb9OfflineBundle.ReadTextRoutine("audio/audio-scripts.json", delegate(string t, string e) { bundleScripts = t; });
            yield return Nb9OfflineBundle.ReadTextRoutine("audio/voice_index.json", delegate(string t, string e) { bundleIndex = t; });
            bool bundleParsed = false;
            if (!string.IsNullOrEmpty(bundleScripts))
            {
                bundleParsed = ApplyCatalogJson(bundleScripts, bundleIndex, "bundle");
                offlineAudioAvailable = bundleParsed;
                if (bundleParsed)
                {
                    catalogState = CatalogState.Ready;
                    catalogFromNetwork = false;
                    errorMessage = string.Empty;
                    RefreshEntryForActive();
                    Nb9Log.V("[Exhibit] 离线语音索引就绪：count=" + entries.Count + " source=bundle");
                }
            }

            // R75：最多尝试 catalogLoadAttempts 次（默认 3 次，退避 1.5s / 3s），
            // 覆盖展厅 Wi-Fi / adb reverse 晚几秒就绪的冷启动；已有离线包时只探测一次，避免离线等待。
            int maxAttempts = bundleParsed ? 1 : Mathf.Clamp(catalogLoadAttempts, 1, 5);
            float netTimeout = bundleParsed ? 2f : Mathf.Max(3f, requestTimeoutSeconds);
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                catalogAttemptCount = attempt;
                scriptsJson = null;
                indexJson = null;
                using (UnityWebRequest req = UnityWebRequest.Get(scriptsUrl))
                {
                    req.timeout = Mathf.RoundToInt(netTimeout);
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                        scriptsJson = req.downloadHandler.text;
                    else if (!bundleParsed)
                        Debug.LogWarning("[Exhibit] 读取语音口播稿失败（第 " + attempt + "/" + maxAttempts + " 次）：" + req.error + " HTTP " + req.responseCode);
                }
                using (UnityWebRequest req = UnityWebRequest.Get(indexUrl))
                {
                    req.timeout = Mathf.RoundToInt(netTimeout);
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                        indexJson = req.downloadHandler.text;
                    else if (!bundleParsed)
                        Debug.LogWarning("[Exhibit] 读取语音索引失败（第 " + attempt + "/" + maxAttempts + " 次）：" + req.error + " HTTP " + req.responseCode);
                }
                if (!string.IsNullOrEmpty(scriptsJson)) break;
                if (attempt < maxAttempts) yield return new WaitForSecondsRealtime(1.5f * attempt);
            }
            lastCatalogAttemptTime = Time.unscaledTime;

            if (!string.IsNullOrEmpty(scriptsJson))
            {
                if (ApplyCatalogJson(scriptsJson, indexJson, "network"))
                {
                    catalogFromNetwork = true;
                    catalogState = CatalogState.Ready;
                    errorMessage = string.Empty;
                    Nb9Log.V("[Exhibit] 语音索引就绪：count=" + entries.Count + " source=" + BaseUrl);
                }
                else if (!bundleParsed)
                {
                    entries.Clear();
                    catalogState = CatalogState.Failed;
                    errorMessage = "语音口播稿不可用";
                }
            }
            else if (!bundleParsed)
            {
                entries.Clear();
                catalogState = CatalogState.Failed;
                errorMessage = "语音口播稿不可用";
            }

            if (catalogState != CatalogState.Ready && entries.Count == 0)
            {
                catalogState = CatalogState.Failed;
                errorMessage = "语音索引为空";
                catalogRoutine = null;
                RefreshEntryForActive();
                if (activeInfo != null) playbackState = PlaybackState.Error;
                yield break;
            }
            catalogState = CatalogState.Ready;
            catalogRoutine = null;
            RefreshEntryForActive();
        }

        bool ApplyCatalogJson(string scriptsJson, string indexJson, string source)
        {
            AudioScriptFile scripts = null;
            try { scripts = JsonUtility.FromJson<AudioScriptFile>(scriptsJson); }
            catch (Exception ex) { Debug.LogWarning("[Exhibit] 语音口播稿解析失败（" + source + "）：" + ex.Message); }
            if (scripts == null || scripts.items == null || scripts.items.Length == 0) return false;

            Dictionary<string, AudioIndexItem> indexMap = null;
            if (!string.IsNullOrEmpty(indexJson))
            {
                try
                {
                    AudioIndexFile index = JsonUtility.FromJson<AudioIndexFile>(indexJson);
                    if (index != null && index.items != null)
                    {
                        indexMap = new Dictionary<string, AudioIndexItem>(index.items.Length);
                        for (int i = 0; i < index.items.Length; i++)
                        {
                            AudioIndexItem it = index.items[i];
                            if (it != null && !string.IsNullOrEmpty(it.id)) indexMap[it.id] = it;
                        }
                    }
                }
                catch (Exception ex) { Debug.LogWarning("[Exhibit] 语音索引解析失败（" + source + "）：" + ex.Message); }
            }

            entries.Clear();
            for (int i = 0; i < scripts.items.Length; i++)
            {
                AudioScriptItem si = scripts.items[i];
                if (si == null || string.IsNullOrEmpty(si.id) || string.IsNullOrEmpty(si.text)) continue;
                AudioIndexItem ii = null;
                if (indexMap != null) indexMap.TryGetValue(si.id, out ii);
                AudioEntry e = new AudioEntry
                {
                    id = si.id,
                    name = !string.IsNullOrEmpty(si.name) ? si.name : (ii != null ? ii.name : si.id),
                    text = si.text,
                    fileName = ii != null && !string.IsNullOrEmpty(ii.file) ? ii.file : si.id + ".mp3",
                    durationHint = ii != null && ii.duration_sec > 0f ? ii.duration_sec : si.duration_sec,
                    inferred = si.inferred || (ii != null && ii.inferred),
                    sentences = SplitSentences(si.text)
                };
                entries[si.id] = e;
            }
            return entries.Count > 0;
        }

        void RefreshEntryForActive()
        {
            if (activeInfo == null) { entry = null; return; }
            if (catalogState == CatalogState.Ready)
            {
                AudioEntry found;
                if (entries.TryGetValue(AudioKeyFor(activeInfo), out found))
                {
                    entry = found;
                    sentenceList.Clear();
                    if (found.sentences != null) sentenceList.AddRange(found.sentences);
                    sentenceIndex = sentenceList.Count > 0 ? 0 : -1;
                    playbackState = PlaybackState.Idle;
                    errorMessage = string.Empty;
                }
                else
                {
                    entry = null;
                    sentenceList.Clear();
                    sentenceIndex = -1;
                }
            }
            else if (catalogState == CatalogState.Failed)
            {
                entry = null;
                sentenceList.Clear();
                sentenceIndex = -1;
                playbackState = PlaybackState.Error;
            }
        }

        // ---------------------------------------------------------------- 播放控制
        public void TogglePlay()
        {
            if (!GameSettingsController.IsFeatureEnabled("guide")) return;
            if (activeInfo == null) return;
            if (entry == null)
            {
                if (catalogState == CatalogState.Failed && catalogRoutine == null) StartCatalogLoad();
                else if (catalogState == CatalogState.Idle && catalogRoutine == null) StartCatalogLoad();
                return;
            }
            EnsureSource();
            if (playbackState == PlaybackState.Loading) return;

            if (playbackState == PlaybackState.Playing && source != null && source.isPlaying)
            {
                currentTimeFallback = source.time;
                source.Pause();
                playbackState = PlaybackState.Paused;
                UpdateSentence();
                Nb9Log.V("[Exhibit] 语音导览暂停 " + entry.id);
                return;
            }
            if (playbackState == PlaybackState.Paused && source != null && source.clip != null)
            {
                source.UnPause();
                playbackState = PlaybackState.Playing;
                playStartedAt = Time.unscaledTime;
                Nb9Log.V("[Exhibit] 语音导览继续 " + entry.id);
                return;
            }
            if (source != null && source.clip != null)
            {
                source.Stop();
                source.time = 0f;
                currentTimeFallback = 0f;
                source.Play();
                playbackState = PlaybackState.Playing;
                playStartedAt = Time.unscaledTime;
                UpdateSentence();
                return;
            }
            if (currentClip == null)
            {
                errorMessage = string.Empty;
                loadGeneration++;
                playbackState = PlaybackState.Loading;
                loadRoutine = StartCoroutine(LoadClipRoutine(entry, loadGeneration));
            }
        }

        public void Replay()
        {
            if (!GameSettingsController.IsFeatureEnabled("guide")) return;
            if (activeInfo == null) return;
            // R75（P0-3）：索引尚未就绪（失败/未加载）时按 ≡ 也能触发重试，而不是静默无响应
            if (entry == null)
            {
                if (catalogRoutine == null && catalogState != CatalogState.Ready) StartCatalogLoad();
                return;
            }
            if (playbackState == PlaybackState.Loading) return;
            if (source == null || source.clip == null || currentClip == null)
            {
                if (playbackState == PlaybackState.Error)
                {
                    errorMessage = string.Empty;
                    loadGeneration++;
                    playbackState = PlaybackState.Loading;
                    loadRoutine = StartCoroutine(LoadClipRoutine(entry, loadGeneration));
                }
                else TogglePlay();
                return;
            }
            EnsureSource();
            source.Stop();
            source.time = 0f;
            currentTimeFallback = 0f;
            sentenceIndex = sentenceList.Count > 0 ? 0 : -1;
            source.Play();
            playbackState = PlaybackState.Playing;
            playStartedAt = Time.unscaledTime;
            Nb9Log.V("[Exhibit] 语音导览重播 " + entry.id);
        }

        /// <summary>设置页关闭导览功能时安全停止当前播放/加载（不销毁导览配置，重新开启后可继续使用）。</summary>
        public void StopPlaybackForSettings()
        {
            if (loadRoutine != null)
            {
                try { StopCoroutine(loadRoutine); } catch { }
                loadRoutine = null;
            }
            loadGeneration++;
            if (source != null)
            {
                try { source.Stop(); source.clip = null; } catch { }
            }
            playbackState = PlaybackState.Idle;
            currentTimeFallback = 0f;
            sentenceIndex = -1;
        }

        public void ToggleMute()
        {
            muted = !muted;
            if (source != null) source.mute = muted;
            Nb9Log.V("[Exhibit] 语音导览" + (muted ? "静音" : "取消静音"));
        }

        public void AdjustVolume(float delta)
        {
            volume = Mathf.Clamp01(volume + delta);
            if (volume > 0f) muted = false;
            if (source != null)
            {
                source.volume = volume;
                source.mute = muted;
            }
        }

        /// <summary>直接设置导览音量（保持用户当前静音状态，供氛围模式可逆调整）。</summary>
        public void SetVolume(float value)
        {
            volume = Mathf.Clamp01(value);
            if (source != null) source.volume = volume;
        }

        IEnumerator LoadClipRoutine(AudioEntry targetEntry, int token)
        {
            playbackState = PlaybackState.Loading;
            errorMessage = string.Empty;
            string fileName = string.IsNullOrEmpty(targetEntry.fileName) ? targetEntry.id + ".mp3" : targetEntry.fileName;
            AudioClip clip = null;
            string failure = null;

            // 离线包可用时：离线目录直接读本地 MP3（不等待后端超时）；联网目录先网络、失败再回退本地。
            bool hasOfflineAudio = offlineAudioAvailable ||
                System.IO.File.Exists(System.IO.Path.Combine(Application.persistentDataPath, "offline_audio", System.IO.Path.GetFileName(fileName))) ||
                Nb9OfflineBundle.LocalFileExists("audio/" + fileName);
            bool tryNetworkFirst = catalogFromNetwork || !hasOfflineAudio;
            if (tryNetworkFirst)
            {
                string url = BaseUrl.TrimEnd('/') + "/assets/docs/audio/" + UnityWebRequest.EscapeURL(fileName);
                using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.MPEG))
                {
                    req.timeout = Mathf.Max(5, Mathf.RoundToInt(requestTimeoutSeconds));
                    yield return req.SendWebRequest();
                    if (token != loadGeneration || activeInfo == null || AudioKeyFor(activeInfo) != targetEntry.id)
                    {
                        loadRoutine = null;
                        yield break;
                    }
                    if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                    {
                        try { clip = DownloadHandlerAudioClip.GetContent(req); }
                        catch (Exception ex) { failure = ex.Message; }
                        if (clip == null && string.IsNullOrEmpty(failure)) failure = "音频解码失败";
                    }
                    else
                    {
                        failure = "HTTP " + req.responseCode + " " + req.error;
                    }
                }
            }

            if (clip == null)
            {
                // 回退到离线包：先释放到 persistentDataPath，再按本地文件解码（兼容 Android APK 内 StreamingAssets）
                string localPath = null;
                string localErr = null;
                yield return Nb9OfflineBundle.EnsureLocalAudioRoutine(fileName, delegate(string p, string e) { localPath = p; localErr = e; });
                if (token != loadGeneration || activeInfo == null || AudioKeyFor(activeInfo) != targetEntry.id)
                {
                    loadRoutine = null;
                    yield break;
                }
                if (!string.IsNullOrEmpty(localPath))
                {
                    string fileUrl = Nb9OfflineBundle.ToUrl(localPath);
                    using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(fileUrl, AudioType.MPEG))
                    {
                        req.timeout = 15;
                        yield return req.SendWebRequest();
                        if (token != loadGeneration || activeInfo == null || AudioKeyFor(activeInfo) != targetEntry.id)
                        {
                            loadRoutine = null;
                            yield break;
                        }
                        if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                        {
                            try { clip = DownloadHandlerAudioClip.GetContent(req); }
                            catch (Exception ex) { failure = ex.Message; }
                            if (clip == null && string.IsNullOrEmpty(failure)) failure = "音频解码失败";
                        }
                        else
                        {
                            failure = "offline HTTP " + req.responseCode + " " + req.error;
                        }
                    }
                }
                else
                {
                    if (string.IsNullOrEmpty(failure)) failure = localErr ?? "音频不可用";
                }
            }

            if (clip != null)
            {
                float t0 = Time.unscaledTime;
                while (clip.loadState != AudioDataLoadState.Loaded && clip.loadState != AudioDataLoadState.Failed && Time.unscaledTime - t0 < 5f)
                    yield return null;
                if (clip.loadState == AudioDataLoadState.Failed || clip.loadState == AudioDataLoadState.Unloaded)
                {
                    Destroy(clip);
                    clip = null;
                    failure = "音频解码失败";
                }
            }
            if (token != loadGeneration || activeInfo == null || AudioKeyFor(activeInfo) != targetEntry.id)
            {
                if (clip != null) Destroy(clip);
                loadRoutine = null;
                yield break;
            }
            loadRoutine = null;
            if (clip == null)
            {
                playbackState = PlaybackState.Error;
                errorMessage = failure ?? "音频不可用";
                Debug.LogWarning("[Exhibit] 语音导览加载失败 " + targetEntry.id + "：" + errorMessage);
                yield break;
            }
            currentClip = clip;
            EnsureSource();
            source.clip = clip;
            source.volume = volume;
            source.mute = muted;
            source.loop = false;
            source.time = 0f;
            currentTimeFallback = 0f;
            sentenceIndex = sentenceList.Count > 0 ? 0 : -1;
            source.Play();
            playbackState = PlaybackState.Playing;
            playStartedAt = Time.unscaledTime;
            Nb9Log.V("[Exhibit] 语音导览开始 " + targetEntry.id + "（" + clip.length.ToString("F1") + "s, " + clip.frequency + "Hz）");
        }

        void EnsureSource()
        {
            if (source != null) return;
            source = GetComponent<AudioSource>();
            if (source == null) source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = volume;
            source.mute = muted;
        }

        void StopPlayback(bool releaseClip)
        {
            if (loadRoutine != null)
            {
                StopCoroutine(loadRoutine);
                loadRoutine = null;
            }
            loadGeneration++;
            if (source != null)
            {
                source.Stop();
                source.clip = null;
            }
            if (releaseClip) ReleaseClip();
            currentTimeFallback = 0f;
            sentenceIndex = sentenceList.Count > 0 ? 0 : -1;
        }

        void ReleaseClip()
        {
            if (currentClip != null)
            {
                if (source != null && source.clip == currentClip) source.clip = null;
                Destroy(currentClip);
                currentClip = null;
            }
        }

        // ---------------------------------------------------------------- 每帧：输入与字幕
        void Update()
        {
            if (!Application.isPlaying || activeInfo == null) return;
            if (activeInfo.gameObject == null || !activeInfo.gameObject.activeInHierarchy)
            {
                Detach("unloaded");
                return;
            }
            ResolveRefs();
            if (VrSceneMenu.BlocksInteraction) return;
            HandleInput();
            UpdatePlaybackState();
        }

        void HandleInput()
        {
            bool xr = router != null && router.mode == InputMode.XR;
            if (!xr)
            {
                bool uiOpen = (panel != null && panel.IsShown) || (inspect != null && inspect.IsInspecting);
                if (!uiOpen) return;
                if (Input.GetKeyDown(KeyCode.P)) TogglePlay();
                if (Input.GetKeyDown(KeyCode.R)) Replay();
                if (Input.GetKeyDown(KeyCode.M)) ToggleMute();
                return;
            }
            if (disassembly != null && disassembly.IsEngaged) return; // 实时拆解期间 ≡ 归「切换版本」，语音不抢键
            if (panel != null && panel.IsShown && panel.CurrentInfo == activeInfo && router != null && router.Active != null)
            {
                IPlayerInput input = router.Active;
                bool r3TakenByDisassembly = disassembly != null && disassembly.CanDisassemble(activeInfo.exhibitId);
                if (input.RightStickClickDown && !r3TakenByDisassembly) TogglePlay();
                if (input.MenuDown) Replay();
            }
        }

        void UpdatePlaybackState()
        {
            if (source != null && source.clip != null)
            {
                if (playbackState == PlaybackState.Playing && !source.isPlaying && Time.unscaledTime - playStartedAt > 0.2f)
                {
                    currentTimeFallback = source.clip.length;
                    playbackState = PlaybackState.Ended;
                    if (sentenceList.Count > 0) sentenceIndex = sentenceList.Count - 1;
                    Nb9Log.V("[Exhibit] 语音导览播完 " + (entry != null ? entry.id : "?"));
                    return;
                }
                if (playbackState == PlaybackState.Playing || playbackState == PlaybackState.Paused || playbackState == PlaybackState.Ended)
                {
                    if (playbackState != PlaybackState.Ended) currentTimeFallback = source.time;
                    UpdateSentence();
                }
            }
        }

        void UpdateSentence()
        {
            if (sentenceList.Count == 0) { sentenceIndex = -1; return; }
            float dur = Duration;
            float t = CurrentTime;
            int idx = 0;
            if (dur > 0f)
            {
                float total = 0f;
                for (int i = 0; i < sentenceList.Count; i++) total += Mathf.Max(1, sentenceList[i].Length);
                float p = Mathf.Clamp(t / dur, 0f, 0.9999f);
                float acc = 0f;
                for (int i = 0; i < sentenceList.Count; i++)
                {
                    acc += Mathf.Max(1, sentenceList[i].Length) / total;
                    idx = i;
                    if (p < acc) break;
                }
            }
            sentenceIndex = idx;
        }

        string SentenceAt(int index)
        {
            if (index < 0 || index >= sentenceList.Count) return string.Empty;
            return sentenceList[index];
        }

        static string FmtTime(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f) seconds = 0f;
            int total = Mathf.FloorToInt(seconds);
            int m = total / 60;
            int s = total % 60;
            return m.ToString("00") + ":" + s.ToString("00");
        }

        static string EscapeRich(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text.Replace("<", "‹").Replace(">", "›");
        }

        static string[] SplitSentences(string text)
        {
            List<string> list = new List<string>(8);
            if (string.IsNullOrEmpty(text)) return list.ToArray();
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '。' || c == '！' || c == '？' || c == '；' || c == '!' || c == '?' || c == ';')
                {
                    int end = i;
                    while (end + 1 < text.Length && (text[end + 1] == '”' || text[end + 1] == '’' || text[end + 1] == '」'))
                        end++;
                    string s = text.Substring(start, end - start + 1).Trim();
                    if (s.Length > 0) list.Add(s);
                    start = end + 1;
                    i = end;
                }
            }
            if (start < text.Length)
            {
                string s = text.Substring(start).Trim();
                if (s.Length > 0) list.Add(s);
            }
            return list.ToArray();
        }
    }
}