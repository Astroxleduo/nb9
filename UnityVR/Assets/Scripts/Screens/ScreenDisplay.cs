using System;
using System.Collections;
using System.IO;
using System.Text;
using NB9.AI;
using NB9.Stamps;
using NB9.Exhibits;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Video;

namespace NB9.Screens
{
    /// <summary>
    /// 单块电子屏的运行时框架与按需视频播放（任务池第 5 项）。
    ///
    /// 设计：
    /// - 屏幕框架常驻：深色外框 + 黄铜细边 + 自发光/无光照暗屏面板 + 标题/说明/字幕（世界空间 TextMesh）；
    /// - 默认静态占位（无 media、无网络、视频失败都优雅降级，不报错阻塞）；live_sync 由单路 512×288 相机按需镜像当前聚焦展品；
    /// - 只有 <see cref="PlayVideo"/> 被调用（靠近 / 手动 / AI 指令）时才创建 VideoPlayer + 512×288 RenderTexture，
    ///   默认静音、不自动出声，避免与 AI TTS / 空间声景抢音频；
    /// - 6 条内置视频屏优先走后端 HTTP（Android 清单已放行明文），HTTP 失败/不可用时
    ///   自动回退 StreamingAssets/screens 本地副本（首启复制到 persistentDataPath）；都失败才降级静态占位；
    /// - <see cref="StopVideo"/> 会释放 VideoPlayer 与 RenderTexture，离开视距不占解码器（Neo 3 同时只解 1 路）。
    /// </summary>
    public class ScreenDisplay : MonoBehaviour
    {
        public string ScreenId { get; private set; }
        public string DisplayName { get; private set; }
        public string Zone { get; private set; }
        public string Role { get; private set; }
        public string Mode { get; private set; }
        public string ExhibitId { get; private set; }
        public string MediaUrl { get; private set; }
        public string PosterUrl { get; private set; }
        public bool Muted { get; private set; }
        public bool Subtitle { get; private set; }
        public bool HasMedia { get { return Mode == "video" && !string.IsNullOrEmpty(MediaUrl); } }
        public bool IsVideoPlaying { get { return _videoPlayer != null && _videoPlayer.isPlaying; } }
        public bool IsLiveSyncActive { get { return _liveCam != null; } }
        public string State { get; private set; }
        /// <summary>当前/最近一次视频播放是否走本地 StreamingAssets 副本。</summary>
        public bool UsingLocalMedia { get { return _usingLocalMedia; } }
        /// <summary>该屏是否有随包内置的 StreamingAssets/screens/&lt;id&gt;.mp4 本地视频。</summary>
        public bool HasBundledLocalMedia { get { return _hasBundledLocal; } }
        public string VideoAttemptUrl { get { return _videoAttemptUrl; } }

        public const int VideoWidth = 512;
        public const int VideoHeight = 288;
        /// <summary>HTTP 视频 Prepare 超时：后端离线/不可达时不让 PICO 的 VideoPlayer 无限等待，超时后回退本地副本。</summary>
        public const float HttpPrepareTimeoutSeconds = 5f;

        [Header("框架尺寸（米）")]
        public float screenWidth = 2.2f;
        public float screenHeight = 1.24f;

        bool _built;
        bool _videoPreparing;
        bool _videoFailed;
        bool _videoHttpTried;
        bool _videoLocalTried;
        bool _usingLocalMedia;
        bool _wantPlayback;
        bool _hasBundledLocal;
        string _videoAttemptUrl = string.Empty;
        Coroutine _localCopyRoutine;
        Coroutine _prepareWatchdog;
        bool _posterLoaded;
        bool _pendingPoster;
        string _note = string.Empty;

        Material _screenMat;
        Texture2D _placeholderTex;
        Texture2D _posterTex;
        RenderTexture _videoTex;
        VideoPlayer _videoPlayer;
        AudioSource _videoAudio;
        TextMesh _titleTm;
        TextMesh _eyebrowTm;
        TextMesh _placeholderTm;
        TextMesh _captionTm;
        string _captionDefault = string.Empty;
        RenderTexture _liveTex;
        Camera _liveCam;
        bool _livePaused;
        Transform _syncPanelRoot;
        TextMesh _syncEyebrowTm;
        TextMesh _syncNameTm;
        TextMesh _syncMetaTm;
        TextMesh _syncDescTm;
        TextMesh _syncStampTm;
        TextMesh _syncSourceTm;
        float _syncTextWidth = 0.66f;
        string _syncTargetId = string.Empty;

        public string SyncExhibitId { get { return _syncTargetId; } }
        public bool IsLivePaused { get { return _livePaused; } }

        /// <summary>在 parent（或新节点）上创建一块电子屏；默认挂在父节点原点、本地朝向正向。</summary>
        public static ScreenDisplay Create(ScreenItemDto item, string baseUrl, Transform parent = null, Vector3 worldPos = default(Vector3), float yawDegrees = 0f)
        {
            if (item == null) return null;
            GameObject go = new GameObject("Screen_" + item.id);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            ScreenDisplay d = go.AddComponent<ScreenDisplay>();
            d.Configure(item, baseUrl);
            return d;
        }

        /// <summary>配置并构建屏幕框架；幂等（同一组件只构建一次）。</summary>
        public ScreenDisplay Configure(ScreenItemDto item, string baseUrl)
        {
            if (item == null) return this;
            ScreenId = item.id ?? string.Empty;
            DisplayName = string.IsNullOrEmpty(item.name) ? ScreenId : item.name;
            Zone = item.zone ?? string.Empty;
            Role = string.IsNullOrEmpty(item.role) ? "process" : item.role;
            Mode = string.IsNullOrEmpty(item.mode) ? "video" : item.mode;
            ExhibitId = item.exhibit_id ?? string.Empty;
            Muted = item.muted || item.mode != "video";
            Subtitle = item.subtitle;
            MediaUrl = Mode == "video" ? ScreenConfig.ResolveAssetUrl(baseUrl, item.media) : string.Empty;
            PosterUrl = ScreenConfig.ResolveAssetUrl(baseUrl, item.poster);
            string rel = (item.media ?? string.Empty).Replace('\\', '/').TrimStart('/');
            _hasBundledLocal = Mode == "video" && rel == "assets/screens/" + ScreenId + ".mp4";
            if (!string.IsNullOrEmpty(item.note)) _note = item.note;
            if (!_built) Build(item, baseUrl);
            if (!string.IsNullOrEmpty(PosterUrl) && Application.isPlaying)
            {
                // 所属展厅处于非激活态时不能 StartCoroutine；延后到 OnEnable 再加载海报
                if (isActiveAndEnabled) StartCoroutine(LoadPosterRoutine());
                else _pendingPoster = true;
            }
            return this;
        }

        void OnEnable()
        {
            if (Application.isPlaying && _pendingPoster && !string.IsNullOrEmpty(PosterUrl))
            {
                _pendingPoster = false;
                StartCoroutine(LoadPosterRoutine());
            }
        }

        void Build(ScreenItemDto item, string baseUrl)
        {
            _built = true;
            float w = Mathf.Max(0.4f, screenWidth);
            float h = Mathf.Max(0.3f, screenHeight);

            _placeholderTex = MakePlaceholderTexture();
            _screenMat = MakeScreenMaterial(_placeholderTex);

            ExhibitStyle.CreatePlate(transform, "Frame", w + 0.10f, h + 0.10f, 0.06f, ExhibitStyle.SignBackMat);
            ExhibitStyle.CreatePlate(transform, "Accent", w + 0.04f, 0.035f, 0.02f, ExhibitStyle.PlaqueTrimMat)
                .localPosition = new Vector3(0f, -h * 0.5f - 0.052f, -0.042f);
            ExhibitStyle.CreatePlate(transform, "Surface", w, h, 0.02f, _screenMat)
                .localPosition = new Vector3(0f, 0f, -0.044f);

            // 顶部标题 + 角色眉题
            _eyebrowTm = ExhibitStyle.CreateText("Eyebrow", "NB9 · " + RoleLabel(Role), ExhibitStyle.TextAmberColor, TextAnchor.MiddleCenter, TextAlignment.Center);
            ExhibitStyle.Fit(_eyebrowTm, w + 0.1f, 0.09f, 0.032f);
            ExhibitStyle.Attach(_eyebrowTm, transform, new Vector3(0f, h * 0.5f + 0.27f, -0.036f));

            _titleTm = ExhibitStyle.CreateText("Title", DisplayName, ExhibitStyle.TextMainColor, TextAnchor.MiddleCenter, TextAlignment.Center);
            ExhibitStyle.Fit(_titleTm, w + 0.12f, 0.17f, 0.055f);
            ExhibitStyle.Attach(_titleTm, transform, new Vector3(0f, h * 0.5f + 0.14f, -0.036f));

            // 屏面占位提示
            string placeholder = BuildPlaceholderText(item);
            _placeholderTm = ExhibitStyle.CreateText("Placeholder", placeholder, ExhibitStyle.TextDimColor, TextAnchor.MiddleCenter, TextAlignment.Center);
            ExhibitStyle.Fit(_placeholderTm, w - 0.22f, h - 0.22f, 0.050f);
            ExhibitStyle.Attach(_placeholderTm, transform, new Vector3(0f, 0.01f, -0.058f));

            // 底部说明/字幕（subtitle=true 时显示；无视频时把内容要点放到屏面，底部只留接入状态）
            string captionText = Subtitle ? _note : string.Empty;
            if (!string.IsNullOrEmpty(captionText))
            {
                // 配置里的 note 带制作备注（如“12秒循环：…”），屏面字幕只展示内容要点
                int colon = captionText.IndexOfAny(new[] { '：', ':' });
                if (colon > 0 && colon <= 8) captionText = captionText.Substring(colon + 1).Trim();
            }
            if (!HasMedia && Mode != "live_sync" && Subtitle && !string.IsNullOrEmpty(_note))
                captionText = "视频待接入 · 语音导览已上线";
            _captionDefault = captionText ?? string.Empty;
            _captionTm = ExhibitStyle.CreateText("Caption", _captionDefault,
                ExhibitStyle.TextDimColor, TextAnchor.MiddleCenter, TextAlignment.Center);
            if (!string.IsNullOrEmpty(_captionTm.text)) ExhibitStyle.Fit(_captionTm, w + 0.22f, 0.24f, 0.040f);
            ExhibitStyle.Attach(_captionTm, transform, new Vector3(0f, -h * 0.5f - 0.20f, -0.036f));

            if (Mode == "live_sync") BuildSyncInfoPanel(w, h);
            State = !HasMedia ? (Mode == "live_sync" ? "live_sync_placeholder" : "placeholder") : "idle";
        }

        string BuildPlaceholderText(ScreenItemDto item)
        {
            string note = !string.IsNullOrEmpty(_note) ? _note : (item != null ? item.note : string.Empty);
            if (Mode == "live_sync")
                return "公共同步屏\n请注视一件文物\n或对 AI 说「同步这件到大屏」";
            if (HasMedia)
                return "按需播放 · 靠近或指令触发\n" + DisplayName;
            if (!string.IsNullOrEmpty(note))
            {
                string compact = note;
                int colon = compact.IndexOfAny(new[] { '：', ':' });
                if (colon >= 0 && colon < compact.Length - 1) compact = compact.Substring(colon + 1);
                int semi = compact.IndexOf('；');
                if (semi > 0) compact = compact.Substring(0, semi);
                compact = compact.Replace("。", string.Empty).Trim();
                if (compact.Length > 10)
                {
                    int mid = compact.Length / 2, cut = -1;
                    string separators = " →、·，与";
                    for (int d = 0; d < compact.Length && cut < 0; d++)
                    {
                        if (mid - d > 3 && mid - d < compact.Length - 3 && separators.IndexOf(compact[mid - d]) >= 0) cut = mid - d;
                        else if (mid + d > 3 && mid + d < compact.Length - 3 && separators.IndexOf(compact[mid + d]) >= 0) cut = mid + d;
                    }
                    if (cut > 0)
                        compact = compact.Substring(0, cut).TrimEnd() + "\n" + compact.Substring(cut + 1).TrimStart(' ', '→', '、', '·', '，', '与');
                }
                return "本厅导览\n" + compact;
            }
            return "静态占位\n预渲染视频待接入";
        }

        static string RoleLabel(string role)
        {
            switch (role)
            {
                case "main": return "大厅主屏";
                case "process": return "过程演示";
                case "background": return "背景大屏";
                case "niche": return "壁龛小屏";
                case "ambient": return "氛围屏";
                case "sync": return "公共同步屏";
                default: return "电子屏";
            }
        }

        static Texture2D MakePlaceholderTexture()
        {
            Texture2D tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            tex.name = "ScreenPlaceholder";
            tex.wrapMode = TextureWrapMode.Clamp;
            Color baseCol = new Color(0.050f, 0.062f, 0.082f, 1f);
            Color lineCol = new Color(0.090f, 0.112f, 0.145f, 1f);
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    float v = Mathf.Abs(x - 32) + Mathf.Abs(y - 32);
                    tex.SetPixel(x, y, v > 38 && v < 42 ? lineCol : baseCol);
                }
            }
            tex.Apply(false, false);
            return tex;
        }

        static Material MakeScreenMaterial(Texture2D tex)
        {
            Shader sh = Shader.Find("Unlit/Texture");
            if (sh == null) sh = Shader.Find("Unlit/Transparent");
            if (sh == null) sh = Shader.Find("Standard");
            Material m = sh != null ? new Material(sh) : new Material(Shader.Find("Sprites/Default"));
            m.name = "ScreenSurface_Runtime";
            if (m.HasProperty("_Color")) m.SetColor("_Color", new Color(0.16f, 0.18f, 0.21f, 1f));
            if (m.HasProperty("_MainTex"))
            {
                m.SetTexture("_MainTex", tex);
                // 屏面使用 Cube 的 -Z 面，默认 UV 旋转 180°；翻转 ST 让海报/视频/相机画面方向正确
                m.SetTextureScale("_MainTex", new Vector2(-1f, -1f));
                m.SetTextureOffset("_MainTex", new Vector2(1f, 1f));
            }
            if (sh != null && sh.name == "Standard")
            {
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.15f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                if (m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.black);
                }
            }
            return m;
        }

        IEnumerator LoadPosterRoutine()
        {
            using (UnityWebRequest req = UnityWebRequestTexture.GetTexture(PosterUrl, true))
            {
                req.timeout = 6;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    Texture2D tex = DownloadHandlerTexture.GetContent(req);
                    if (tex != null)
                    {
                        _posterTex = tex;
                        _posterLoaded = true;
                        if (_videoPlayer == null && !_videoPreparing)
                        {
                            if (_screenMat != null) _screenMat.SetTexture("_MainTex", _posterTex);
                            if (_placeholderTm != null) _placeholderTm.gameObject.SetActive(false);
                            State = "poster";
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ 按需视频

        /// <summary>
        /// 按需初始化并播放视频（默认静音；只有调用时才创建 VideoPlayer 与 RenderTexture）。
        /// 无 media / live_sync / 已失败时返回 false 并保持静态占位，不抛异常。
        /// </summary>
        public bool PlayVideo()
        {
            if (Mode == "live_sync") return StartLiveSync();
            if (!HasMedia)
            {
                if (!_videoFailed)
                {
                    State = Mode == "live_sync" ? "live_sync_placeholder" : "placeholder";
                    if (_placeholderTm != null) _placeholderTm.text = BuildPlaceholderText(new ScreenItemDto { mode = Mode, media = MediaUrl, name = DisplayName });
                }
                return false;
            }
            if (_videoFailed) return false;
            _wantPlayback = true;
            if (_videoPlayer != null)
            {
                if (_videoPreparing) return true;
                if (!_videoPlayer.isPlaying) _videoPlayer.Play();
                State = "video_playing";
                return true;
            }

            // 在线优先（A：明文 HTTP 已放行，后端换视频热生效）；HTTP 失败由 OnVideoError 回退本地副本（B）。
            return StartHttpVideo();
        }

        /// <summary>R100：手动播放/测试桥调用；若此前自动播放失败已锁死 _videoFailed，这里清除失败标记重试一次。</summary>
        public bool PlayVideoManual()
        {
            if (Mode == "live_sync") return StartLiveSync();
            if (_videoFailed)
            {
                _videoFailed = false;
                _videoHttpTried = false;
                _videoLocalTried = false;
                _usingLocalMedia = false;
                _videoAttemptUrl = string.Empty;
                ReleaseVideoInternal();
                RestoreIdleVisual();
            }
            return PlayVideo();
        }

        /// <summary>把 StreamingAssets/screens/&lt;id&gt;.mp4 复制到 persistentDataPath 一次，然后本地播放；失败回退 HTTP。</summary>
        IEnumerator PlayBundledLocalOrHttpRoutine()
        {
            _videoLocalTried = true;
            _videoPreparing = true;
            State = "video_preparing";
            if (_placeholderTm != null) _placeholderTm.text = "正在准备本地视频…";

            string dir = Path.Combine(Application.persistentDataPath, "screens");
            string localPath = Path.Combine(dir, ScreenId + ".mp4");
            bool ok = false;
            bool needCopy = true;
            try
            {
                FileInfo fi = new FileInfo(localPath);
                ok = fi.Exists && fi.Length > 1024;
                needCopy = !ok;
                if (needCopy) Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Screen] " + ScreenId + " 本地视频目录准备异常，回退 HTTP：" + ex.Message);
                needCopy = false;
                ok = false;
            }
            if (needCopy)
            {
                string src = Application.streamingAssetsPath.TrimEnd('/') + "/screens/" + ScreenId + ".mp4";
                if (src.IndexOf("://", StringComparison.Ordinal) < 0) src = new Uri(src).AbsoluteUri;
                using (UnityWebRequest req = UnityWebRequest.Get(src))
                {
                    req.timeout = 30;
                    yield return req.SendWebRequest();
                    try
                    {
                        if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200 &&
                            req.downloadHandler.data != null && req.downloadHandler.data.Length > 1024)
                        {
                            File.WriteAllBytes(localPath, req.downloadHandler.data);
                            ok = new FileInfo(localPath).Length > 1024;
                        }
                        else
                        {
                            Debug.LogWarning("[Screen] " + ScreenId + " 本地视频复制失败(" + req.responseCode + "/" + req.result + ")，回退 HTTP：" + src);
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[Screen] " + ScreenId + " 本地视频写入异常，回退 HTTP：" + ex.Message);
                        ok = false;
                    }
                }
            }
            _localCopyRoutine = null;
            _videoPreparing = false;
            if (_videoFailed || !_wantPlayback)
            {
                if (!_videoFailed) RestoreIdleVisual();
                yield break;
            }
            if (ok && TryStartVideoPlayer(new System.Uri(localPath).AbsoluteUri, true)) yield break;
            if (!_videoHttpTried && StartHttpVideo()) yield break;
            HandleVideoFailure();
        }

        /// <summary>创建 512×288 RenderTexture + VideoPlayer 并开始 Prepare；返回是否成功发起。</summary>
        bool TryStartVideoPlayer(string url, bool local)
        {
            try
            {
                ReleaseVideoInternal();
                _videoTex = new RenderTexture(VideoWidth, VideoHeight, 0, RenderTextureFormat.Default);
                _videoTex.name = "ScreenRT_" + ScreenId;
                _videoTex.Create();

                GameObject vgo = new GameObject("VideoPlayer");
                vgo.transform.SetParent(transform, false);
                _videoPlayer = vgo.AddComponent<VideoPlayer>();
                _videoPlayer.playOnAwake = false;
                _videoPlayer.source = VideoSource.Url;
                _videoPlayer.url = url;
                _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
                _videoPlayer.targetTexture = _videoTex;
                _videoPlayer.isLooping = true;
                _videoPlayer.waitForFirstFrame = true;
                _videoPlayer.skipOnDrop = true;

                if (Muted)
                {
                    _videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
                }
                else
                {
                    _videoAudio = vgo.AddComponent<AudioSource>();
                    _videoAudio.playOnAwake = false;
                    _videoAudio.spatialBlend = 0f;
                    _videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
                    _videoPlayer.controlledAudioTrackCount = 1;
                    _videoPlayer.EnableAudioTrack(0, true);
                    _videoPlayer.SetTargetAudioSource(0, _videoAudio);
                }

                _videoPlayer.prepareCompleted += OnVideoPrepared;
                _videoPlayer.errorReceived += OnVideoError;
                _videoAttemptUrl = url;
                _usingLocalMedia = local;
                _videoPreparing = true;
                State = "video_preparing";
                if (_placeholderTm != null) _placeholderTm.text = local ? "正在准备本地视频…" : "正在准备视频…";
                _videoPlayer.Prepare();
                StopPrepareWatchdog();
                _prepareWatchdog = StartCoroutine(PrepareTimeoutRoutine(url, local ? 12f : HttpPrepareTimeoutSeconds));
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Screen] " + ScreenId + " VideoPlayer 初始化失败：" + ex.Message);
                ReleaseVideoInternal();
                return false;
            }
        }

        /// <summary>走后端 HTTP 播放（也作为本地视频不可用时的回退路径）。</summary>
        bool StartHttpVideo()
        {
            _videoHttpTried = true;
            if (string.IsNullOrEmpty(MediaUrl))
            {
                HandleVideoFailure();
                return false;
            }
            if (TryStartVideoPlayer(MediaUrl, false)) return true;
            HandleVideoFailure();
            return false;
        }

        IEnumerator PrepareTimeoutRoutine(string url, float timeout)
        {
            yield return new WaitForSecondsRealtime(timeout);
            _prepareWatchdog = null;
            if (!_videoPreparing || _videoPlayer == null || _videoAttemptUrl != url) yield break;
            HandleVideoAttemptError("准备超时(" + timeout.ToString("F0") + "s)");
        }

        void StopPrepareWatchdog()
        {
            if (_prepareWatchdog != null)
            {
                StopCoroutine(_prepareWatchdog);
                _prepareWatchdog = null;
            }
        }

        void OnVideoPrepared(VideoPlayer vp)
        {
            if (vp == null || vp != _videoPlayer) return;
            _videoPreparing = false;
            StopPrepareWatchdog();
            if (!vp.isPrepared)
            {
                HandleVideoAttemptError("未准备好");
                return;
            }
            if (_screenMat != null && _videoTex != null) _screenMat.SetTexture("_MainTex", _videoTex);
            if (_placeholderTm != null) _placeholderTm.gameObject.SetActive(false);
            vp.Play();
            State = "video_playing";
            Debug.Log("[Screen] 开始播放 " + ScreenId + " muted=" + Muted + " source=" + (_usingLocalMedia ? "local" : "http") + " url=" + _videoAttemptUrl);
        }

        void OnVideoError(VideoPlayer vp, string message)
        {
            if (vp != null && vp != _videoPlayer) return;
            HandleVideoAttemptError(message);
        }

        /// <summary>本地失败→尝试 HTTP；HTTP 失败→尝试本地（若内置且未试）；都失败才降级静态占位。</summary>
        void HandleVideoAttemptError(string message)
        {
            bool wasLocal = _usingLocalMedia;
            StopPrepareWatchdog();
            ReleaseVideoInternal();
            if (_videoFailed) return;
            if (wasLocal && !_videoHttpTried)
            {
                Debug.LogWarning("[Screen] " + ScreenId + " 本地视频失败，回退 HTTP：" + message);
                if (StartHttpVideo()) return;
                return;
            }
            if (!wasLocal && _hasBundledLocal && !_videoLocalTried)
            {
                Debug.LogWarning("[Screen] " + ScreenId + " HTTP 视频失败，改试本地副本：" + message);
                _wantPlayback = true;
                if (_localCopyRoutine == null) _localCopyRoutine = StartCoroutine(PlayBundledLocalOrHttpRoutine());
                return;
            }
            Debug.LogWarning("[Screen] " + ScreenId + " 视频加载失败，已降级为静态占位：" + message);
            HandleVideoFailure();
        }

        void HandleVideoFailure()
        {
            _wantPlayback = false;
            if (_localCopyRoutine != null)
            {
                StopCoroutine(_localCopyRoutine);
                _localCopyRoutine = null;
            }
            ReleaseVideoInternal();
            _videoFailed = true;
            State = "error_placeholder";
            if (_placeholderTm != null)
            {
                _placeholderTm.text = "视频加载失败\n已降级为静态占位";
                _placeholderTm.gameObject.SetActive(true);
            }
            if (_screenMat != null) _screenMat.SetTexture("_MainTex", _placeholderTex);
        }

        public void PauseVideo()
        {
            if (Mode == "live_sync")
            {
                if (_liveCam != null)
                {
                    _livePaused = true;
                    _liveCam.enabled = false;
                    State = "live_sync_paused";
                    if (_captionTm != null) _captionTm.text = "实时镜像已暂停 · 说「继续同步」恢复当前文物";
                }
                return;
            }
            if (_videoPlayer == null) return;
            _videoPlayer.Pause();
            State = "video_paused";
        }

        /// <summary>停止并释放 VideoPlayer/RenderTexture，恢复占位或海报。</summary>
        public void StopVideo()
        {
            if (Mode == "live_sync")
            {
                StopLiveSync();
                return;
            }
            _wantPlayback = false;
            if (_localCopyRoutine != null)
            {
                StopCoroutine(_localCopyRoutine);
                _localCopyRoutine = null;
                _videoPreparing = false;
            }
            if (_videoPlayer == null && _videoTex == null)
            {
                _videoPreparing = false;
                return;
            }
            ReleaseVideoInternal();
            if (!_videoFailed)
            {
                RestoreIdleVisual();
            }
        }

        /// <summary>清除失败标记并重新尝试按需播放。</summary>
        public bool RetryVideo()
        {
            if (!HasMedia) return false;
            StopVideo();
            _videoFailed = false;
            _videoHttpTried = false;
            _videoLocalTried = false;
            _usingLocalMedia = false;
            _videoAttemptUrl = string.Empty;
            RestoreIdleVisual();
            return PlayVideo();
        }

        void ReleaseVideoInternal()
        {
            _videoPreparing = false;
            StopPrepareWatchdog();
            if (_videoPlayer != null)
            {
                _videoPlayer.prepareCompleted -= OnVideoPrepared;
                _videoPlayer.errorReceived -= OnVideoError;
                try { _videoPlayer.Stop(); } catch { }
                _videoPlayer.targetTexture = null;
                GameObject vgo = _videoPlayer.gameObject;
                _videoPlayer = null;
                if (vgo != null) DestroySafe(vgo);
            }
            _videoAudio = null;
            if (_videoTex != null)
            {
                RenderTexture rt = _videoTex;
                _videoTex = null;
                rt.Release();
                DestroySafe(rt);
            }
            if (_screenMat != null) _screenMat.SetTexture("_MainTex", _placeholderTex);
            if (_placeholderTm != null) _placeholderTm.gameObject.SetActive(true);
        }

        void RestoreIdleVisual()
        {
            if (_screenMat != null) _screenMat.SetTexture("_MainTex", (_posterLoaded && _posterTex != null) ? _posterTex : _placeholderTex);
            if (_placeholderTm != null)
            {
                _placeholderTm.gameObject.SetActive(!(_posterLoaded && _posterTex != null));
                _placeholderTm.text = BuildPlaceholderText(new ScreenItemDto { mode = Mode, media = MediaUrl, name = DisplayName });
            }
            State = !HasMedia ? (Mode == "live_sync" ? "live_sync_placeholder" : "placeholder") : (_posterLoaded ? "poster" : "idle");
        }

        /// <summary>按“是否值得解码”统一开关视频（靠近/手动指令 true；离开/超并发 false）。</summary>
        public void SetDemand(bool active, bool manual = false)
        {
            if (active)
            {
                if (HasMedia || Mode == "live_sync") PlayVideo();
            }
            else if (!manual)
            {
                StopVideo();
                if (!_videoFailed) RestoreIdleVisual();
            }
        }

        public void SetSubtitleVisible(bool visible)
        {
            Subtitle = visible;
            if (_captionTm != null) _captionTm.gameObject.SetActive(visible);
        }

        public string DescribeState()
        {
            return ScreenId + " [" + State + "] media=" + (HasMedia ? "yes" : "no") + " video=" + (IsVideoPlaying ? "playing" : "off");
        }

        /// <summary>调试桥与真机验收用的单行状态（含本地/HTTP 来源与失败标记）。</summary>
        public string DescribeDebug()
        {
            return ScreenId + " state=" + State
                + " playing=" + (IsVideoPlaying ? "yes" : "no")
                + " source=" + (_usingLocalMedia ? "local" : (_videoHttpTried ? "http" : "-"))
                + " bundled=" + (_hasBundledLocal ? "yes" : "no")
                + (_videoFailed ? " failed=yes" : "")
                + " url=" + (string.IsNullOrEmpty(_videoAttemptUrl) ? "-" : _videoAttemptUrl);
        }

        // ------------------------------------------------------------------ 公共同步屏（单路实时镜像）

        /// <summary>
        /// 启动/恢复公共同步屏：用 1 路 512×288 相机实时渲染当前聚焦展品（无聚焦时取最近展品），
        /// 仅 screen_sync 使用；非 live_sync 模式直接返回 false。
        /// </summary>
        public bool StartLiveSync()
        {
            ExhibitInfo info = ExhibitGazeTarget.Instance != null ? ExhibitGazeTarget.Instance.CurrentInfo : null;
            return StartLiveSync(info);
        }

        /// <summary>用指定展品启动实时镜像（AI 指令“同步这件到大屏”或自动调度重定向时使用）。</summary>
        public bool StartLiveSync(ExhibitInfo info)
        {
            if (Mode != "live_sync") return false;
            if (_liveCam != null)
            {
                _livePaused = false;
                _liveCam.enabled = true;
                State = "live_sync_active";
                if (_captionTm != null) _captionTm.text = "实时镜像 · 单路相机 512×288 · 离开大厅或暂停即停止";
                return true;
            }
            if (info == null) return false;
            Vector3 center; float radius;
            if (!TryGetExhibitView(info, out center, out radius)) return false;

            Vector3 from = Camera.main != null ? Camera.main.transform.position : transform.position + transform.forward * 2f;
            Vector3 dir = from - center; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
            dir.Normalize();
            float dist = Mathf.Clamp(radius * 2.4f + 0.6f, 0.9f, 3.2f);
            Vector3 camPos = center + dir * dist + Vector3.up * (radius * 0.35f + 0.15f);

            _liveTex = new RenderTexture(512, 288, 16, RenderTextureFormat.Default);
            _liveTex.name = "ScreenSyncRT_" + ScreenId;
            _liveTex.Create();
            GameObject cgo = new GameObject("LiveSyncCamera");
            cgo.hideFlags = HideFlags.DontSave;
            cgo.transform.position = camPos;
            cgo.transform.LookAt(center, Vector3.up);
            _liveCam = cgo.AddComponent<Camera>();
            _liveCam.depth = -20;
            _liveCam.fieldOfView = 42f;
            _liveCam.nearClipPlane = 0.05f;
            _liveCam.farClipPlane = 28f;
            _liveCam.clearFlags = CameraClearFlags.SolidColor;
            _liveCam.backgroundColor = new Color(0.035f, 0.045f, 0.06f, 1f);
            _liveCam.allowHDR = false;
            _liveCam.allowMSAA = false;
            _liveCam.targetTexture = _liveTex;

            if (_screenMat != null) _screenMat.SetTexture("_MainTex", _liveTex);
            if (_placeholderTm != null) _placeholderTm.gameObject.SetActive(false);
            if (_captionTm != null) _captionTm.text = "实时镜像 · 单路相机 512×288 · 离开大厅或暂停即停止";
            UpdateLiveSyncInfo(info);
            _livePaused = false;
            State = "live_sync_active";
            Nb9Log.V("[Screen] 同步屏开启实时镜像 target=" + info.exhibitId + " dist=" + dist.ToString("F2"));
            return true;
        }

        public void StopLiveSync()
        {
            if (_liveCam != null)
            {
                _liveCam.targetTexture = null;
                GameObject go = _liveCam.gameObject;
                _liveCam = null;
                DestroySafe(go);
            }
            if (_liveTex != null)
            {
                RenderTexture rt = _liveTex;
                _liveTex = null;
                rt.Release();
                DestroySafe(rt);
            }
            _livePaused = false;
            _syncTargetId = string.Empty;
            if (_syncPanelRoot != null) _syncPanelRoot.gameObject.SetActive(false);
            if (_screenMat != null && _placeholderTex != null) _screenMat.SetTexture("_MainTex", _placeholderTex);
            if (_placeholderTm != null)
            {
                _placeholderTm.gameObject.SetActive(true);
                _placeholderTm.text = BuildPlaceholderText(new ScreenItemDto { mode = Mode, media = MediaUrl, name = DisplayName });
            }
            if (_captionTm != null) _captionTm.text = _captionDefault;
            State = "live_sync_placeholder";
        }

        /// <summary>更新公共同步屏右侧文物信息栏（名称/年代/类别/看点/来源/印章进度）。</summary>
        public void UpdateLiveSyncInfo(ExhibitInfo info)
        {
            if (info == null) return;
            _syncTargetId = info.exhibitId ?? string.Empty;
            if (_syncPanelRoot == null) return;
            _syncPanelRoot.gameObject.SetActive(true);
            string displayName = string.IsNullOrEmpty(info.displayName) ? _syncTargetId : info.displayName;
            if (_syncNameTm != null)
            {
                _syncNameTm.text = displayName;
                ExhibitStyle.Fit(_syncNameTm, _syncTextWidth, 0.20f, 0.054f);
            }
            if (_syncMetaTm != null)
            {
                string era = string.IsNullOrEmpty(info.era) ? "年代待考" : info.era;
                string cat = string.IsNullOrEmpty(info.category) ? "馆藏文物" : info.category;
                _syncMetaTm.text = era + " · " + cat;
                ExhibitStyle.Fit(_syncMetaTm, _syncTextWidth, 0.13f, 0.036f);
            }
            if (_syncDescTm != null)
            {
                string desc = WrapText(info.description, 9, 4);
                if (string.IsNullOrEmpty(desc)) desc = "注视展品听 AI 讲解，语音导览可在信息卡中播放。";
                _syncDescTm.text = desc;
                ExhibitStyle.Fit(_syncDescTm, _syncTextWidth, 0.42f, 0.037f);
            }
            if (_syncStampTm != null) _syncStampTm.text = BuildStampLine(_syncTargetId);
            if (_syncSourceTm != null) _syncSourceTm.text = "来源：" + ShortSource(info);
        }

        /// <summary>实时镜像中切换聚焦展品：释放旧相机后以新展品重建（仍为单路 512×288）。</summary>
        public bool RetargetLiveSync(ExhibitInfo info)
        {
            if (Mode != "live_sync" || info == null) return false;
            if (_liveCam == null) return StartLiveSync(info);
            if (_livePaused)
            {
                UpdateLiveSyncInfo(info);
                return true;
            }
            StopLiveSync();
            return StartLiveSync(info);
        }

        void BuildSyncInfoPanel(float w, float h)
        {
            float panelW = w * 0.36f;
            float panelH = h - 0.10f;
            _syncTextWidth = panelW - 0.10f;
            float panelX = w * 0.5f - panelW * 0.5f;
            _syncPanelRoot = new GameObject("SyncInfoPanel").transform;
            _syncPanelRoot.SetParent(transform, false);
            Transform plate = ExhibitStyle.CreatePlate(_syncPanelRoot, "InfoBack", panelW, panelH, 0.012f, ExhibitStyle.PlaqueBackMat);
            plate.localPosition = new Vector3(panelX, 0f, -0.050f);
            Transform trim = ExhibitStyle.CreatePlate(_syncPanelRoot, "InfoAccent", 0.016f, panelH - 0.08f, 0.006f, ExhibitStyle.PlaqueTrimMat);
            trim.localPosition = new Vector3(panelX - panelW * 0.5f + 0.020f, 0f, -0.056f);

            float textX = panelX - panelW * 0.5f + 0.052f;
            float top = panelH * 0.5f;
            _syncEyebrowTm = MakePanelText("InfoEyebrow", "正在同步 · 文物信息", ExhibitStyle.TextAmberColor, top - 0.055f, textX);
            ExhibitStyle.Fit(_syncEyebrowTm, _syncTextWidth, 0.070f, 0.029f);
            _syncNameTm = MakePanelText("InfoName", string.Empty, ExhibitStyle.TextMainColor, top - 0.175f, textX);
            _syncMetaTm = MakePanelText("InfoMeta", string.Empty, ExhibitStyle.TextAmberColor, top - 0.335f, textX);
            _syncDescTm = MakePanelText("InfoDesc", string.Empty, ExhibitStyle.TextMainColor, top - 0.600f, textX);
            _syncStampTm = MakePanelText("InfoStamp", string.Empty, ExhibitStyle.TextAmberColor, -top + 0.175f, textX);
            ExhibitStyle.Fit(_syncStampTm, _syncTextWidth, 0.075f, 0.030f);
            _syncSourceTm = MakePanelText("InfoSource", string.Empty, ExhibitStyle.TextDimColor, -top + 0.068f, textX);
            ExhibitStyle.Fit(_syncSourceTm, _syncTextWidth, 0.065f, 0.025f);
            _syncPanelRoot.gameObject.SetActive(false);
        }

        TextMesh MakePanelText(string name, string text, Color color, float localY, float localX)
        {
            TextMesh tm = ExhibitStyle.CreateText(name, text, color, TextAnchor.MiddleLeft, TextAlignment.Left);
            ExhibitStyle.Attach(tm, _syncPanelRoot, new Vector3(localX, localY, -0.062f));
            return tm;
        }

        static string WrapText(string raw, int lineLen, int maxLines)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string src = raw.Replace("\r", " ").Replace("\n", " ").Trim();
            StringBuilder sb = new StringBuilder();
            int line = 0, row = 0;
            for (int i = 0; i < src.Length; i++)
            {
                char ch = src[i];
                if (ch == ' ' && row == 0) continue;
                int w = ch > 127 ? 1 : (ch == ' ' ? 1 : 1);
                if (row + w > lineLen)
                {
                    row = 0;
                    line++;
                    if (line >= maxLines)
                    {
                        while (sb.Length > 0 && (sb[sb.Length - 1] == ' ')) sb.Length--;
                        if (sb.Length > 0) sb[sb.Length - 1] = '…';
                        return sb.ToString();
                    }
                    sb.Append('\n');
                    if (ch == ' ') continue;
                }
                sb.Append(ch);
                row += w;
            }
            return sb.ToString();
        }

        static string BuildStampLine(string exhibitId)
        {
            try
            {
                string cached = PlayerPrefs.GetString(StampServiceClient.StampsCacheKey, string.Empty);
                if (!string.IsNullOrEmpty(cached))
                {
                    StampListResponse data = JsonUtility.FromJson<StampListResponse>(cached);
                    if (data != null && data.total > 0)
                    {
                        bool collected = false;
                        if (data.items != null)
                        {
                            for (int i = 0; i < data.items.Length; i++)
                            {
                                StampItemDto it = data.items[i];
                                if (it != null && it.exhibit_id == exhibitId && it.collected) { collected = true; break; }
                            }
                        }
                        return "印章 " + data.collected_count + " / " + data.total + (collected ? " · 本件已收集" : " · 本件待收集");
                    }
                }
            }
            catch { }
            return "看展品信息卡可听语音，按 J 查看集章进度";
        }

        static string ShortSource(ExhibitInfo info)
        {
            string s = info != null ? info.source : string.Empty;
            if (string.IsNullOrEmpty(s)) s = info != null ? info.attribution : string.Empty;
            if (string.IsNullOrEmpty(s)) s = "宁波博物院数字展品";
            s = s.Replace("\r", " ").Replace("\n", " ").Trim();
            if (s.Length > 16) s = s.Substring(0, 15) + "…";
            return s;
        }

        static bool TryGetExhibitView(ExhibitInfo info, out Vector3 center, out float radius)
        {
            center = info != null ? info.transform.position : Vector3.zero;
            radius = 0.5f;
            if (info == null) return false;
            Renderer[] rs = info.GetComponentsInChildren<Renderer>(false);
            if (rs == null || rs.Length == 0) return true;
            Bounds b = rs[0].bounds;
            bool has = false;
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null || !rs[i].enabled) continue;
                if (!has) { b = rs[i].bounds; has = true; }
                else b.Encapsulate(rs[i].bounds);
            }
            if (!has) return true;
            center = b.center;
            radius = Mathf.Clamp(b.extents.magnitude, 0.2f, 2.2f);
            return true;
        }

        void OnDestroy()
        {
            StopLiveSync();
            ReleaseVideoInternal();
            if (_posterTex != null) DestroySafe(_posterTex);
            if (_placeholderTex != null) DestroySafe(_placeholderTex);
            if (_screenMat != null) DestroySafe(_screenMat);
            _posterTex = null;
            _placeholderTex = null;
            _screenMat = null;
        }

        static void DestroySafe(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}