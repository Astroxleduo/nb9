using System;
using UnityEngine;

namespace NB9.Screens
{
    [Serializable]
    public class ScreenItemDto
    {
        public string id;
        public string name;
        public string zone;
        public string role;
        public string mode;
        public string media;
        public string poster;
        public string exhibit_id;
        public bool muted;
        public bool subtitle;
        public bool autoplay;
        public bool allow_live_sync;
        public string note;
    }

    [Serializable]
    public class ScreensResponse
    {
        public int schema_version;
        public string description;
        public int max_concurrent_videos;
        public bool default_muted;
        public bool default_subtitle;
        public ScreenItemDto[] screens;
    }

    /// <summary>
    /// 电子屏只读配置（GET /screens 的 JSON 解析 / 校验 / 内置兜底）。
    /// 契约来自 backend/app/exhibits.py 的 ScreenFile / ScreenItem，以及 backend/content/screens.json。
    /// 仅保存轻量元数据（7 条以内），不包含视频二进制，不改场景/展品清单。
    /// </summary>
    public static class ScreenConfig
    {
        public const int MaxScreens = 8;

        public static bool TryParse(string json, out ScreensResponse config, out string error)
        {
            config = null;
            error = null;
            if (string.IsNullOrEmpty(json))
            {
                error = "empty_json";
                return false;
            }
            try
            {
                ScreensResponse parsed = JsonUtility.FromJson<ScreensResponse>(json);
                if (parsed == null || parsed.screens == null || parsed.screens.Length == 0)
                {
                    error = "screens_empty";
                    return false;
                }
                if (parsed.screens.Length > MaxScreens)
                {
                    error = "screens_gt_" + MaxScreens;
                    return false;
                }
                Normalize(parsed);
                if ((error = Validate(parsed)) != null) return false;
                config = parsed;
                return true;
            }
            catch (Exception ex)
            {
                error = "json_error:" + ex.GetType().Name;
                return false;
            }
        }

        /// <summary>后端 / 缓存都不可用时的内置兜底：与 backend/content/screens.json 当前 7 块一致。</summary>
        public static ScreensResponse BuildFallback()
        {
            ScreensResponse cfg = new ScreensResponse
            {
                schema_version = 1,
                description = "内置兜底电子屏配置（与 backend/content/screens.json 对齐；media 为空时显示静态占位）",
                max_concurrent_videos = 1,
                default_muted = true,
                default_subtitle = true,
                screens = new[]
                {
                    Make("screen_lobby", "大厅主屏", "zone_lobby", "main", "video", true, true, false, false,
                        "assets/screens/screen_lobby.mp4", "assets/screens/screen_lobby.jpg",
                        "12秒循环：瓦爿墙建筑光影 → 城市脉络 → 三条参观路线"),
                    Make("screen_celadon", "越窑青瓷过程屏", "zone_celadon", "process", "video", true, true, false, false,
                        "assets/screens/screen_celadon.mp4", "assets/screens/screen_celadon.jpg",
                        "12秒循环：练泥 → 成型刻花 → 施釉装匣 → 龙窑烧成"),
                    Make("screen_port", "明州港背景大屏", "zone_port", "background", "video", true, true, false, false,
                        "assets/screens/screen_port.mp4", "assets/screens/screen_port.jpg",
                        "12秒循环：明州港潮汐、码头装卸与越窑瓷器外销航线"),
                    Make("screen_wall", "瓦爿墙拆解屏", "zone_architecture", "process", "video", true, true, false, false,
                        "assets/screens/screen_wall.mp4", "assets/screens/screen_wall.jpg",
                        "12秒循环：旧砖瓦回收 → 瓦片斜砌构造 → 光影/雨水变化（示意）"),
                    Make("screen_tianyi", "天一阁藏书壁龛屏", "zone_tianyi", "niche", "video", true, true, false, false,
                        "assets/screens/screen_tianyi.mp4", "assets/screens/screen_tianyi.jpg",
                        "12秒循环：古籍翻页、晒书防蠹与藏书楼故事（示意）"),
                    Make("screen_reddowry", "十里红妆氛围屏", "zone_reddowry", "ambient", "video", true, true, false, false,
                        "assets/screens/screen_reddowry.mp4", "assets/screens/screen_reddowry.jpg",
                        "12秒循环：花轿出门、嫁妆队列与红妆器物"),
                    Make("screen_sync", "公共同步屏", "zone_lobby", "sync", "live_sync", true, true, false, true,
                        "", "",
                        "仅此1块实时同步：镜像当前聚焦文物旋转/拆解（512–1024，单路相机）；默认暂停，按需开启"),
                }
            };
            return cfg;
        }

        /// <summary>按 id 查配置项（不存在返回 null）。</summary>
        public static ScreenItemDto Find(ScreensResponse config, string screenId)
        {
            if (config == null || config.screens == null || string.IsNullOrEmpty(screenId)) return null;
            for (int i = 0; i < config.screens.Length; i++)
            {
                ScreenItemDto it = config.screens[i];
                if (it != null && it.id == screenId) return it;
            }
            return null;
        }

        /// <summary>把相对 media/poster 路径解析为绝对 URL 或本地 StreamingAssets 路径；空/占位保持空串。</summary>
        public static string ResolveAssetUrl(string baseUrl, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            string p = path.Trim();
            if (p.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                p.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                p.StartsWith("file://", StringComparison.OrdinalIgnoreCase) ||
                p.StartsWith("jar:", StringComparison.OrdinalIgnoreCase))
            {
                return p;
            }
            if (System.IO.Path.IsPathRooted(p)) return p;
            // 相对路径优先走后端静态资源；找不到时 VideoPlayer/UnityWebRequest 会走降级分支。
            string b = (baseUrl ?? string.Empty).TrimEnd('/');
            if (b.Length == 0) return p;
            return b + "/" + p.TrimStart('/');
        }

        static ScreenItemDto Make(string id, string name, string zone, string role, string mode,
            bool muted, bool subtitle, bool autoplay, bool allowLiveSync, string media, string poster, string note)
        {
            return new ScreenItemDto
            {
                id = id,
                name = name,
                zone = zone,
                role = role,
                mode = mode,
                media = media ?? string.Empty,
                poster = poster ?? string.Empty,
                exhibit_id = string.Empty,
                muted = muted,
                subtitle = subtitle,
                autoplay = autoplay,
                allow_live_sync = allowLiveSync,
                note = note ?? string.Empty,
            };
        }

        static void Normalize(ScreensResponse cfg)
        {
            if (cfg.max_concurrent_videos <= 0) cfg.max_concurrent_videos = 1;
            if (cfg.max_concurrent_videos > 2) cfg.max_concurrent_videos = 2;
            for (int i = 0; i < cfg.screens.Length; i++)
            {
                ScreenItemDto it = cfg.screens[i];
                if (it == null) continue;
                it.id = (it.id ?? string.Empty).Trim();
                it.name = (it.name ?? string.Empty).Trim();
                it.zone = (it.zone ?? string.Empty).Trim();
                it.role = string.IsNullOrEmpty(it.role) ? "process" : it.role.Trim();
                it.mode = string.IsNullOrEmpty(it.mode) ? "video" : it.mode.Trim();
                it.media = (it.media ?? string.Empty).Trim();
                it.poster = (it.poster ?? string.Empty).Trim();
                it.exhibit_id = (it.exhibit_id ?? string.Empty).Trim();
                it.note = (it.note ?? string.Empty).Trim();
            }
        }

        static string Validate(ScreensResponse cfg)
        {
            int liveSync = 0;
            for (int i = 0; i < cfg.screens.Length; i++)
            {
                ScreenItemDto it = cfg.screens[i];
                if (it == null)
                {
                    return "screen_null";
                }
                if (string.IsNullOrEmpty(it.id) || string.IsNullOrEmpty(it.name))
                {
                    return "screen_id_or_name_empty";
                }
                for (int j = 0; j < i; j++)
                {
                    if (cfg.screens[j] != null && cfg.screens[j].id == it.id) return "duplicate_screen_id:" + it.id;
                }
                if (it.mode == "live_sync")
                {
                    liveSync++;
                    if (!it.allow_live_sync) return "live_sync_not_allowed:" + it.id;
                }
            }
            if (liveSync > 1) return "too_many_live_sync";
            return null;
        }
    }
}