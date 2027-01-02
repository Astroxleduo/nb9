using System;
using System.Collections;
using System.Collections.Generic;
using NB9.AI;
using NB9.Exhibits;
using NB9.Settings;
using UnityEngine;
using UnityEngine.Networking;

namespace NB9.Screens
{
    /// <summary>
    /// 电子屏管理器（任务池第 5 项最小闭环）：
    ///   1) 进入 SampleScene 自动创建 _ScreenManager（不改场景 YAML）；
    ///   2) GET {baseUrl}/screens 读取只读配置 → 失败退回 PlayerPrefs 缓存 → 再失败退回内置 7 块兜底（与 backend/content/screens.json 对齐）；
    ///   3) 自动绑定场景里已摆放的锚点 ScreenAnchor_&lt;id&gt;（或 Screen_&lt;id&gt;）生成屏幕框架；没有锚点时通过 EnsureScreen(id, pos, yaw) 运行时按需生成；
    ///   4) 只有配置了 media 且 mode=video 的屏幕才会在观众靠近（<= videoActivateDistance）或手动 PlayScreen 时按需创建 VideoPlayer，
    ///      同一时间最多 max_concurrent_videos（1–2，默认 1）路解码；离开后 StopVideo 释放 RenderTexture，默认静音以免与 AI TTS 冲突。
    /// 不新增二进制资源、不改现有展品与展台。
    /// </summary>
    public class ScreenManager : MonoBehaviour
    {
        public const string ObjectName = "_ScreenManager";
        public const string CacheKey = "NB9.Screens.CachedJsonV1";

        [Header("后端配置")]
        public string baseUrl = Nb9Backend.BaseUrl;
        public string screensPath = "/screens";
        public float requestTimeoutSeconds = 4f;
        public bool loadOnStart = true;

        [Header("场景绑定 / 按需播放")]
        [Tooltip("自动查找场景中名为 ScreenAnchor_<id>（或 Screen_<id>）的节点并绑定屏幕框架")]
        public bool autoBindAnchors = true;
        [Tooltip("观众进入该距离内才按需初始化视频（米）")]
        public float videoActivateDistance = 6.5f;
        [Tooltip("距离与并发检查间隔（秒）")]
        public float demandRefreshSeconds = 0.5f;
        [Tooltip("是否在屏幕上显示底部说明/字幕（初始值还会与每条配置的 subtitle 合并）")]
        public bool subtitlesEnabled = true;

        public ScreensResponse Config { get; private set; }
        public bool IsLoaded { get; private set; }
        public bool ScreensEnabled { get { return screensEnabled; } }
        /// <summary>最近一次配置来源：network / cache / fallback。</summary>
        public string LoadSource { get; private set; }
        public int DisplayCount { get { PruneNulls(); return _ordered.Count; } }
        public IList<ScreenDisplay> Displays { get { PruneNulls(); return _ordered; } }

        readonly Dictionary<string, ScreenDisplay> _displays = new Dictionary<string, ScreenDisplay>();
        readonly List<ScreenDisplay> _ordered = new List<ScreenDisplay>();
        readonly HashSet<string> _demandActive = new HashSet<string>();
        readonly HashSet<string> _suppressedIds = new HashSet<string>();
        // 复用临时容器：EvaluateDemand 每 0.5 s 调用一次，避免播放期间反复 new List / HashSet 产生 GC
        readonly List<ScreenDisplay> _candidateScreens = new List<ScreenDisplay>(8);
        readonly List<float> _candidateDistances = new List<float>(8);
        readonly HashSet<string> _wantedScreens = new HashSet<string>();
        string _manualScreenId;
        // 公共同步屏手动模式：0=自动（大厅 5m 内且聚焦展品），1=手动保持开启，2=手动取消（离开 8m 后恢复自动）
        int _manualSyncMode;
        bool _manualSyncPaused;
        float _nextDemandCheck;
        bool screensEnabled = true;

        void Start()
        {
            if (Application.isPlaying && loadOnStart && GameSettingsController.IsFeatureEnabled("screens"))
            {
                StartCoroutine(LoadRoutine());
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "SampleScene") return;
            if (FindObjectOfType<ScreenManager>() != null) return;
            GameObject go = new GameObject(ObjectName);
            ScreenManager manager = go.AddComponent<ScreenManager>();
            manager.baseUrl = Nb9Backend.BaseUrl;
            manager.loadOnStart = true;
            Nb9Log.V("[Screen] 自动创建 " + ObjectName + "（场景 " + scene.name + "）");
        }

        IEnumerator LoadRoutine()
        {
            ScreensResponse parsed = null;
            string err = null;
            string text = null;
            bool networkOk = false;

            string url = (baseUrl ?? string.Empty).TrimEnd('/') + screensPath;
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = Mathf.Max(1, Mathf.RoundToInt(requestTimeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    text = req.downloadHandler.text;
                    if (ScreenConfig.TryParse(text, out parsed, out err)) networkOk = true;
                    else err = "parse:" + err;
                }
                else
                {
                    err = "http:" + req.responseCode + "/" + req.result;
                }
            }

            if (networkOk)
            {
                LoadSource = "network";
                PlayerPrefs.SetString(CacheKey, text ?? string.Empty);
                PlayerPrefs.Save();
            }
            else
            {
                string cached = PlayerPrefs.GetString(CacheKey, string.Empty);
                if (ScreenConfig.TryParse(cached, out parsed, out _))
                {
                    LoadSource = "cache";
                }
                else
                {
                    parsed = ScreenConfig.BuildFallback();
                    LoadSource = "fallback";
                }
                Debug.LogWarning("[Screen] " + screensPath + " 不可用(" + err + ")，使用" +
                                 (LoadSource == "cache" ? "本地缓存" : "内置兜底") + "（" + parsed.screens.Length + " 块）");
            }

            Config = parsed;
            IsLoaded = true;
            ApplyConfig();
        }

        /// <summary>把当前 Config 应用到场景（绑定锚点；重复调用幂等）。</summary>
        public void ApplyConfig()
        {
            if (!screensEnabled) return;
            if (Config == null) Config = ScreenConfig.BuildFallback();
            if (autoBindAnchors) BindAnchorsFromScene();
            // 启动顺序可能先用内置兜底建屏，网络配置到达后回填 poster/note 等字段
            for (int i = 0; i < Config.screens.Length; i++)
            {
                ScreenItemDto item = Config.screens[i];
                if (item == null || string.IsNullOrEmpty(item.id)) continue;
                ScreenDisplay existing = GetScreen(item.id);
                if (existing != null) existing.Configure(item, baseUrl);
            }
            Nb9Log.V("[Screen] 配置来源=" + LoadSource + " 条目=" + Config.screens.Length +
                      " 已绑定=" + DisplayCount + " 并发上限=" + Config.max_concurrent_videos);
        }

        void BindAnchorsFromScene()
        {
            if (Config == null || Config.screens == null) return;
            for (int i = 0; i < Config.screens.Length; i++)
            {
                ScreenItemDto item = Config.screens[i];
                if (item == null || string.IsNullOrEmpty(item.id)) continue;
                if (GetScreen(item.id) != null) continue;
                GameObject anchor = GameObject.Find("ScreenAnchor_" + item.id);
                if (anchor == null) anchor = GameObject.Find("Screen_" + item.id);
                if (anchor == null) continue;
                ScreenDisplay d = anchor.GetComponent<ScreenDisplay>();
                if (d == null) d = anchor.AddComponent<ScreenDisplay>();
                d.Configure(item, baseUrl);
                Register(d);
            }
        }

        /// <summary>运行时生成/获取一块电子屏框架（位置为屏幕中心；正面朝 -Z，yawDegrees 旋转）。</summary>
        public ScreenDisplay EnsureScreen(string screenId, Vector3 worldPos, float yawDegrees = 0f, Transform parent = null)
        {
            if (!screensEnabled) return null;
            if (string.IsNullOrEmpty(screenId)) return null;
            ScreenDisplay existing = GetScreen(screenId);
            if (existing != null) return existing;
            if (Config == null) Config = ScreenConfig.BuildFallback();
            ScreenItemDto item = ScreenConfig.Find(Config, screenId);
            if (item == null)
            {
                Debug.LogWarning("[Screen] 未知电子屏 id：" + screenId);
                return null;
            }
            Transform p = parent != null ? parent : transform;
            ScreenDisplay d = ScreenDisplay.Create(item, baseUrl, p, worldPos, yawDegrees);
            if (d != null) Register(d);
            return d;
        }

        void Register(ScreenDisplay d)
        {
            if (d == null || string.IsNullOrEmpty(d.ScreenId)) return;
            _displays[d.ScreenId] = d;
            if (!_ordered.Contains(d)) _ordered.Add(d);
            if (!subtitlesEnabled) d.SetSubtitleVisible(false);
        }

        public ScreenDisplay GetScreen(string screenId)
        {
            if (string.IsNullOrEmpty(screenId)) return null;
            ScreenDisplay d;
            if (_displays.TryGetValue(screenId, out d) && d != null) return d;
            if (_displays.ContainsKey(screenId)) _displays.Remove(screenId);
            return null;
        }

        // ---------------- 手动 / AI 指令接口 ----------------

        public bool PlayScreen(string screenId)
        {
            if (!screensEnabled) return false;
            ScreenDisplay d = GetScreen(screenId);
            if (d == null) return false;
            _suppressedIds.Remove(screenId);
            bool ok;
            if (screenId == "screen_sync")
            {
                _manualSyncMode = 1;
                _manualSyncPaused = false;
                ExhibitInfo info = ExhibitGazeTarget.Instance != null ? ExhibitGazeTarget.Instance.CurrentInfo : null;
                ok = d.StartLiveSync(info);
            }
            else
            {
                _manualScreenId = screenId;
                ok = d.PlayVideoManual();
            }
            if (ok) _demandActive.Add(screenId);
            return ok;
        }

        public bool PauseScreen(string screenId)
        {
            ScreenDisplay d = GetScreen(screenId);
            if (d == null) return false;
            if (screenId == "screen_sync")
            {
                if (!d.IsLiveSyncActive) return false;
                _manualSyncMode = 1;
                _manualSyncPaused = true;
                d.PauseVideo();
                return true;
            }
            d.PauseVideo();
            return true;
        }

        public bool StopScreen(string screenId)
        {
            ScreenDisplay d = GetScreen(screenId);
            if (d == null) return false;
            if (_manualScreenId == screenId) _manualScreenId = null;
            if (screenId == "screen_sync")
            {
                _manualSyncMode = 2;
                _manualSyncPaused = false;
            }
            _suppressedIds.Add(screenId);
            _demandActive.Remove(screenId);
            d.StopVideo();
            return true;
        }

        // ---------------- 公共同步屏 AI/脚本接口（“同步这件到大屏 / 暂停 / 继续 / 取消”） ----------------

        static string ExhibitName(ExhibitInfo info)
        {
            if (info == null) return "当前展品";
            return string.IsNullOrEmpty(info.displayName) ? info.exhibitId : info.displayName;
        }

        ScreenDisplay SyncScreenOrNull()
        {
            return screensEnabled ? GetScreen("screen_sync") : null;
        }

        /// <summary>把当前聚焦展品显式同步到公共同步屏（保持开启直到暂停/取消或离开后重置）。</summary>
        public bool SyncToScreen(out string reply)
        {
            ScreenDisplay d = SyncScreenOrNull();
            if (d == null)
            {
                reply = "公共同步屏尚未挂载；请先走到一层大厅入口，再注视展品说「同步这件到大屏」。";
                return false;
            }
            ExhibitInfo info = ExhibitGazeTarget.Instance != null ? ExhibitGazeTarget.Instance.CurrentInfo : null;
            if (info == null)
            {
                reply = "当前没有聚焦展品。请先用准星注视一件文物约 1 秒，再说「同步这件到大屏」。";
                return false;
            }
            _manualSyncMode = 1;
            _manualSyncPaused = false;
            _suppressedIds.Remove("screen_sync");
            bool ok = d.IsLiveSyncActive
                ? (d.SyncExhibitId == info.exhibitId ? d.StartLiveSync(info) : d.RetargetLiveSync(info))
                : d.StartLiveSync(info);
            reply = ok
                ? "已将「" + ExhibitName(info) + "」同步到大厅公共同步屏；可说「暂停同步」「继续同步」「取消同步」。"
                : "同步屏启动失败，请稍后再试。";
            return ok;
        }

        public bool PauseSyncScreen(out string reply)
        {
            ScreenDisplay d = SyncScreenOrNull();
            if (d == null || !d.IsLiveSyncActive)
            {
                reply = "当前没有正在同步的展品。请先注视一件文物，说「同步这件到大屏」。";
                return false;
            }
            _manualSyncMode = 1;
            _manualSyncPaused = true;
            d.PauseVideo();
            reply = "已暂停公共同步屏（保留当前文物信息）；说「继续同步」恢复，或「取消同步」关闭。";
            return true;
        }

        public bool ResumeSyncScreen(out string reply)
        {
            ScreenDisplay d = SyncScreenOrNull();
            if (d == null)
            {
                reply = "公共同步屏尚未挂载；请先走到一层大厅入口。";
                return false;
            }
            if (d.IsLiveSyncActive && d.IsLivePaused)
            {
                _manualSyncMode = 1;
                _manualSyncPaused = false;
                bool ok = d.StartLiveSync();
                reply = ok ? "已继续同步当前文物的实时镜像。" : "继续同步失败，请再说一次「同步这件到大屏」。";
                return ok;
            }
            return SyncToScreen(out reply);
        }

        public bool CancelSyncScreen(out string reply)
        {
            ScreenDisplay d = SyncScreenOrNull();
            if (d == null)
            {
                reply = "公共同步屏尚未挂载。";
                return false;
            }
            _manualSyncMode = 2;
            _manualSyncPaused = false;
            _suppressedIds.Add("screen_sync");
            _demandActive.Remove("screen_sync");
            d.StopVideo();
            reply = "已取消同步，公共同步屏恢复为待同步引导。";
            return true;
        }

        public bool SetScreenSubtitle(string screenId, bool visible)
        {
            ScreenDisplay d = GetScreen(screenId);
            if (d == null) return false;
            d.SetSubtitleVisible(visible);
            return true;
        }

        /// <summary>设置页门控：关闭时停止视频并隐藏运行时屏幕对象（不删除场景对象/不销毁显示），重新开启后恢复显示。</summary>
        public void SetScreensEnabled(bool enabled)
        {
            screensEnabled = enabled;
            if (!enabled)
            {
                _manualScreenId = null;
                _manualSyncMode = 0;
                _manualSyncPaused = false;
                _demandActive.Clear();
                for (int i = 0; i < _ordered.Count; i++)
                {
                    ScreenDisplay d = _ordered[i];
                    if (d == null) continue;
                    try
                    {
                        d.SetDemand(false, false);
                        d.StopVideo();
                        if (d.gameObject.activeSelf) d.gameObject.SetActive(false);
                    }
                    catch { }
                }
            }
            else
            {
                for (int i = 0; i < _ordered.Count; i++)
                {
                    ScreenDisplay d = _ordered[i];
                    if (d == null) continue;
                    if (!d.gameObject.activeSelf) d.gameObject.SetActive(true);
                }
            }
        }

        public void ClearManualPlay()
        {
            _manualScreenId = null;
        }

        // ---------------- 按需解码调度 ----------------

        void Update()
        {
            if (!Application.isPlaying || !screensEnabled || !IsLoaded || _ordered.Count == 0) return;
            if (Time.unscaledTime < _nextDemandCheck) return;
            _nextDemandCheck = Time.unscaledTime + Mathf.Max(0.1f, demandRefreshSeconds);
            EvaluateDemand();
        }

        void EvaluateDemand()
        {
            PruneNulls();
            if (_ordered.Count == 0) return;
            Vector3 viewer = ResolveViewerPosition();
            int maxConcurrent = Config != null ? Mathf.Clamp(Config.max_concurrent_videos, 1, 2) : 1;
            // 头显端同一时间只解码一路视频：双路 VideoPlayer 解码会明显抢占移动 GPU/CPU
            if ((Museum.Preview.PlayerInputRouter.Instance != null && Museum.Preview.PlayerInputRouter.Instance.mode == Museum.Preview.InputMode.XR) && maxConcurrent > 1)
                maxConcurrent = 1;

            // 公共同步屏：自动模式下仅在大厅附近且聚焦展品时开启单路相机，走远即释放；不占视频解码并发。
            // 手动模式（AI 指令）：1=保持开启（可暂停/继续），2=取消并抑制自动开启直到离开 8m。
            ExhibitInfo gazeInfo = ExhibitGazeTarget.Instance != null ? ExhibitGazeTarget.Instance.CurrentInfo : null;
            bool hasGaze = gazeInfo != null && !string.IsNullOrEmpty(gazeInfo.exhibitId);
            string gazeId = hasGaze ? gazeInfo.exhibitId : string.Empty;
            for (int i = 0; i < _ordered.Count; i++)
            {
                ScreenDisplay sync = _ordered[i];
                if (sync == null || sync.Mode != "live_sync") continue;
                float sd = Vector3.Distance(viewer, sync.transform.position);
                if (_manualSyncMode == 2)
                {
                    if (sd > 8.0f)
                    {
                        _manualSyncMode = 0;
                        _suppressedIds.Remove(sync.ScreenId);
                    }
                    continue;
                }
                if (_manualSyncMode == 1)
                {
                    if (!sync.IsLiveSyncActive)
                    {
                        if (hasGaze) sync.StartLiveSync(gazeInfo);
                    }
                    else if (!_manualSyncPaused && hasGaze && sync.SyncExhibitId != gazeId)
                    {
                        sync.RetargetLiveSync(gazeInfo);
                    }
                    continue;
                }
                if (sd <= 5.0f && hasGaze)
                {
                    if (!sync.IsLiveSyncActive) sync.StartLiveSync(gazeInfo);
                    else if (!sync.IsLivePaused && sync.SyncExhibitId != gazeId) sync.RetargetLiveSync(gazeInfo);
                }
                else if (sd > 8.0f && sync.IsLiveSyncActive)
                {
                    sync.StopVideo();
                }
            }

            _candidateScreens.Clear();
            _candidateDistances.Clear();
            List<ScreenDisplay> candidates = _candidateScreens;
            List<float> distances = _candidateDistances;
            for (int i = 0; i < _ordered.Count; i++)
            {
                ScreenDisplay d = _ordered[i];
                if (d == null || !d.HasMedia) continue;
                float dist = Vector3.Distance(viewer, d.transform.position);
                if (dist > videoActivateDistance + 1f) _suppressedIds.Remove(d.ScreenId);
                if (_suppressedIds.Contains(d.ScreenId)) continue;
                if (dist <= videoActivateDistance || d.ScreenId == _manualScreenId)
                {
                    candidates.Add(d);
                    distances.Add(dist);
                }
            }

            // 按距离升序（小列表 ≤8，简单地选择）
            for (int i = 0; i < candidates.Count; i++)
            {
                for (int j = i + 1; j < candidates.Count; j++)
                {
                    if (distances[j] < distances[i])
                    {
                        float td = distances[i]; distances[i] = distances[j]; distances[j] = td;
                        ScreenDisplay t = candidates[i]; candidates[i] = candidates[j]; candidates[j] = t;
                    }
                }
            }

            _wantedScreens.Clear();
            HashSet<string> wanted = _wantedScreens;
            if (!string.IsNullOrEmpty(_manualScreenId))
            {
                ScreenDisplay manual = GetScreen(_manualScreenId);
                if (manual != null && manual.HasMedia && !_suppressedIds.Contains(_manualScreenId)) wanted.Add(_manualScreenId);
            }
            for (int i = 0; i < candidates.Count && wanted.Count < maxConcurrent; i++)
            {
                if (candidates[i] != null && !string.IsNullOrEmpty(candidates[i].ScreenId)) wanted.Add(candidates[i].ScreenId);
            }

            for (int i = 0; i < _ordered.Count; i++)
            {
                ScreenDisplay d = _ordered[i];
                if (d == null || string.IsNullOrEmpty(d.ScreenId)) continue;
                bool should = wanted.Contains(d.ScreenId);
                bool was = _demandActive.Contains(d.ScreenId);
                if (should == was) continue;
                if (should)
                {
                    _demandActive.Add(d.ScreenId);
                    d.SetDemand(true, d.ScreenId == _manualScreenId);
                }
                else
                {
                    _demandActive.Remove(d.ScreenId);
                    d.SetDemand(false, false);
                }
            }
        }

        Vector3 ResolveViewerPosition()
        {
            Camera cam = Camera.main;
            if (cam != null) return cam.transform.position;
            GameObject player = GameObject.Find("_VR_Player");
            if (player != null) return player.transform.position;
            return Vector3.zero;
        }

        void PruneNulls()
        {
            for (int i = _ordered.Count - 1; i >= 0; i--)
            {
                if (_ordered[i] == null)
                {
                    _ordered.RemoveAt(i);
                }
            }
            if (_displays.Count > 0)
            {
                List<string> dead = null;
                foreach (KeyValuePair<string, ScreenDisplay> kv in _displays)
                {
                    if (kv.Value == null)
                    {
                        if (dead == null) dead = new List<string>();
                        dead.Add(kv.Key);
                    }
                }
                if (dead != null)
                {
                    for (int i = 0; i < dead.Count; i++) _displays.Remove(dead[i]);
                }
            }
        }

        void OnDestroy()
        {
            _displays.Clear();
            _ordered.Clear();
            _demandActive.Clear();
            _suppressedIds.Clear();
        }
    }
}