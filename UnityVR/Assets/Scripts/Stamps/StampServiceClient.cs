using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace NB9.Stamps
{
    [Serializable]
    public class StampItemDto
    {
        public string exhibit_id;
        public string name;
        public string category;
        public string era;
        public bool collected;
        public string collected_at;
    }

    [Serializable]
    public class StampListResponse
    {
        public string api_version;
        public bool enabled;
        public string session_id;
        public string q;
        public string era;
        public int collected_count;
        public int total;
        public bool completed;
        public StampItemDto[] items;
    }

    [Serializable]
    public class StampCollectResponse
    {
        public string api_version;
        public string session_id;
        public string exhibit_id;
        public bool first_time;
        public string collected_at;
        public int collected_count;
        public int total;
        public bool completed;
    }

    [Serializable]
    public class ServiceInfoItemDto
    {
        public string id;
        public string category;
        public string question;
        public string answer;
        public bool verified;
    }

    [Serializable]
    public class ServiceInfoResponse
    {
        public string api_version;
        public int schema_version;
        public bool verified;
        public string notice;
        public string category;
        public string q;
        public int count;
        public ServiceInfoItemDto[] items;
    }

    public class StampFetchResult
    {
        public bool ok;
        public string source; // network / cache / offline
        public string message;
        public StampListResponse data;
    }

    public class ServiceFetchResult
    {
        public bool ok;
        public string source; // network / cache / fallback
        public string message;
        public ServiceInfoResponse data;
    }

    public class StampCollectResult
    {
        public bool ok;
        public string message;
        public StampCollectResponse data;
    }

    /// <summary>
    /// 数字印章 / 服务临展信息只读接口客户端（对应 backend/app/stamps.py 与 service_info.py）：
    /// - GET  /ai/stamps?session_id=...      印章目录 + 当前会话已收集状态（最长 32 件主展品）
    /// - POST /ai/stamps/collect              收集一枚印章（演示交互；失败/离线不阻塞 UI）
    /// - GET  /service/info                   服务/临展只读占位模板（verified=false 时 UI 明确提示以官方公告为准）
    /// 解析失败/超时优先读 PlayerPrefs 上次成功缓存，再退回内置占位；只缓存轻量元数据，不含密钥/个人信息。
    /// </summary>
    [Serializable]
    internal class OfflineManifestItem
    {
        public string id;
        public string name;
        public string category;
        public string era;
    }

    [Serializable]
    internal class OfflineManifestList
    {
        public OfflineManifestItem[] exhibits;
    }

    public static class StampServiceClient
    {
        public const string OfflineCollectedKey = "NB9.Stamps.OfflineCollectedV1";

        public const string StampsPath = "/ai/stamps";
        public const string CollectPath = "/ai/stamps/collect";
        public const string ServicePath = "/service/info";
        public const string StampsCacheKey = "NB9.Stamps.CachedJsonV1";
        public const string ServiceCacheKey = "NB9.ServiceInfo.CachedJsonV1";

        public static bool TryParseStamps(string json, out StampListResponse data, out string error)
        {
            data = null;
            error = null;
            if (string.IsNullOrEmpty(json))
            {
                error = "empty_json";
                return false;
            }
            try
            {
                StampListResponse parsed = JsonUtility.FromJson<StampListResponse>(json);
                if (parsed == null || parsed.items == null)
                {
                    error = "stamps_items_missing";
                    return false;
                }
                for (int i = 0; i < parsed.items.Length; i++)
                {
                    StampItemDto it = parsed.items[i];
                    if (it == null)
                    {
                        error = "stamp_null_item";
                        return false;
                    }
                    it.exhibit_id = (it.exhibit_id ?? string.Empty).Trim();
                    it.name = (it.name ?? string.Empty).Trim();
                    it.category = (it.category ?? string.Empty).Trim();
                    it.era = (it.era ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(it.exhibit_id))
                    {
                        error = "stamp_empty_id";
                        return false;
                    }
                }
                int collected = 0;
                for (int i = 0; i < parsed.items.Length; i++) if (parsed.items[i].collected) collected++;
                if (parsed.total <= 0) parsed.total = parsed.items.Length;
                if (parsed.collected_count <= 0 && collected > 0) parsed.collected_count = collected;
                if (parsed.collected_count > parsed.total && parsed.total > 0) parsed.collected_count = Mathf.Min(collected, parsed.total);
                if (parsed.total == parsed.items.Length) parsed.collected_count = collected;
                parsed.completed = parsed.total > 0 && parsed.collected_count >= parsed.total;
                if (string.IsNullOrEmpty(parsed.session_id)) parsed.session_id = "default";
                data = parsed;
                return true;
            }
            catch (Exception ex)
            {
                error = "json_error:" + ex.GetType().Name;
                return false;
            }
        }

        public static bool TryParseServiceInfo(string json, out ServiceInfoResponse data, out string error)
        {
            data = null;
            error = null;
            if (string.IsNullOrEmpty(json))
            {
                error = "empty_json";
                return false;
            }
            try
            {
                ServiceInfoResponse parsed = JsonUtility.FromJson<ServiceInfoResponse>(json);
                if (parsed == null || parsed.items == null)
                {
                    error = "service_items_missing";
                    return false;
                }
                for (int i = 0; i < parsed.items.Length; i++)
                {
                    ServiceInfoItemDto it = parsed.items[i];
                    if (it == null)
                    {
                        error = "service_null_item";
                        return false;
                    }
                    it.id = (it.id ?? string.Empty).Trim();
                    it.category = string.IsNullOrEmpty(it.category) ? "服务" : it.category.Trim();
                    it.question = (it.question ?? string.Empty).Trim();
                    it.answer = (it.answer ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(it.id) || string.IsNullOrEmpty(it.question) || string.IsNullOrEmpty(it.answer))
                    {
                        error = "service_item_incomplete";
                        return false;
                    }
                }
                parsed.notice = (parsed.notice ?? string.Empty).Trim();
                if (parsed.count <= 0) parsed.count = parsed.items.Length;
                data = parsed;
                return true;
            }
            catch (Exception ex)
            {
                error = "json_error:" + ex.GetType().Name;
                return false;
            }
        }

        public static ServiceInfoResponse BuildFallbackServiceInfo()
        {
            return new ServiceInfoResponse
            {
                api_version = "service-info-1",
                schema_version = 1,
                verified = false,
                notice = "后端未连接：以下为本地占位模板，具体开放时间、票务与服务以宁波博物馆官方公告和现场服务台为准。",
                count = 5,
                items = new[]
                {
                    MakeService("hours", "参观", "开放时间", "请以宁波博物馆官方公告或现场服务台为准。"),
                    MakeService("tickets", "参观", "预约与门票", "请以宁波博物馆官方渠道为准。"),
                    MakeService("locker", "服务", "寄存", "场馆服务信息尚未接入，请咨询现场服务台。"),
                    MakeService("accessibility", "服务", "无障碍", "请咨询现场服务台。"),
                    MakeService("temporary", "临展", "临展信息", "临展信息尚未接入，请以馆方公告为准。"),
                }
            };
        }

        static ServiceInfoItemDto MakeService(string id, string category, string question, string answer)
        {
            return new ServiceInfoItemDto { id = id, category = category, question = question, answer = answer, verified = false };
        }

        public static IEnumerator FetchStampsRoutine(string baseUrl, string sessionId, float timeoutSeconds, Action<StampFetchResult> onDone)
        {
            string sid = string.IsNullOrEmpty(sessionId) ? "default" : sessionId;
            string url = (baseUrl ?? string.Empty).TrimEnd('/') + StampsPath + "?session_id=" + UnityWebRequest.EscapeURL(sid);
            string err = null;
            StampListResponse parsed = null;
            bool networkOk = false;
            string raw = null;

            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = Mathf.Max(1, Mathf.RoundToInt(timeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    raw = req.downloadHandler.text;
                    if (TryParseStamps(raw, out parsed, out err)) networkOk = true;
                    else err = "parse:" + err;
                }
                else
                {
                    err = "http:" + req.responseCode + ":" + req.result;
                }
            }

            if (networkOk)
            {
                PlayerPrefs.SetString(StampsCacheKey, raw ?? string.Empty);
                PlayerPrefs.Save();
                if (onDone != null) onDone(new StampFetchResult { ok = true, source = "network", data = parsed, message = null });
                yield break;
            }

            string cached = PlayerPrefs.GetString(StampsCacheKey, string.Empty);
            StampListResponse cacheParsed = null;
            string cacheErr;
            if (TryParseStamps(cached, out cacheParsed, out cacheErr))
            {
                if (onDone != null) onDone(new StampFetchResult { ok = true, source = "cache", data = cacheParsed, message = "后端不可用，显示上次缓存：" + err });
                yield break;
            }

            // R91：不连 PC 时从 APK 内置主展清单生成离线印章目录，收集进度保存在本机 PlayerPrefs
            string manifestJson = null;
            yield return Nb9OfflineBundle.ReadTextRoutine("exhibits.json", delegate(string t, string e) { manifestJson = t; });
            StampListResponse local = BuildOfflineStamps(sid, manifestJson, err);
            if (local != null && local.items != null && local.items.Length > 0)
            {
                if (onDone != null) onDone(new StampFetchResult { ok = true, source = "bundle", data = local, message = "离线模式：使用内置印章目录（收集记录保存在本机）" });
                yield break;
            }

            if (onDone != null) onDone(new StampFetchResult { ok = false, source = "offline", data = null, message = "无法加载数字印章（" + err + "）" });
        }

        public static IEnumerator FetchServiceInfoRoutine(string baseUrl, float timeoutSeconds, Action<ServiceFetchResult> onDone)
        {
            string url = (baseUrl ?? string.Empty).TrimEnd('/') + ServicePath;
            string err = null;
            ServiceInfoResponse parsed = null;
            bool networkOk = false;
            string raw = null;

            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = Mathf.Max(1, Mathf.RoundToInt(timeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    raw = req.downloadHandler.text;
                    if (TryParseServiceInfo(raw, out parsed, out err)) networkOk = true;
                    else err = "parse:" + err;
                }
                else
                {
                    err = "http:" + req.responseCode + ":" + req.result;
                }
            }

            if (networkOk)
            {
                PlayerPrefs.SetString(ServiceCacheKey, raw ?? string.Empty);
                PlayerPrefs.Save();
                if (onDone != null) onDone(new ServiceFetchResult { ok = true, source = "network", data = parsed, message = null });
                yield break;
            }

            string cached = PlayerPrefs.GetString(ServiceCacheKey, string.Empty);
            ServiceInfoResponse cacheParsed = null;
            string cacheErr;
            if (TryParseServiceInfo(cached, out cacheParsed, out cacheErr))
            {
                if (onDone != null) onDone(new ServiceFetchResult { ok = true, source = "cache", data = cacheParsed, message = "后端不可用，显示上次缓存：" + err });
                yield break;
            }

            if (onDone != null) onDone(new ServiceFetchResult { ok = false, source = "fallback", data = BuildFallbackServiceInfo(), message = "后端不可用，显示离线占位：" + err });
        }

        public static IEnumerator CollectStampRoutine(string baseUrl, string sessionId, string exhibitId, float timeoutSeconds, Action<StampCollectResult> onDone)
        {
            if (string.IsNullOrEmpty(exhibitId))
            {
                if (onDone != null) onDone(new StampCollectResult { ok = false, message = "缺少展品 id" });
                yield break;
            }
            string sid = string.IsNullOrEmpty(sessionId) ? "default" : sessionId;
            string url = (baseUrl ?? string.Empty).TrimEnd('/') + CollectPath;
            string body = "{\"session_id\":" + Quote(sid) + ",\"exhibit_id\":" + Quote(exhibitId) + "}";
            byte[] payload = Encoding.UTF8.GetBytes(body);
            bool networkFailed = false;
            string netErr = null;
            using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(payload);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = Mathf.Max(1, Mathf.RoundToInt(timeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    try
                    {
                        StampCollectResponse data = JsonUtility.FromJson<StampCollectResponse>(req.downloadHandler.text);
                        if (data != null && !string.IsNullOrEmpty(data.exhibit_id))
                        {
                            if (onDone != null) onDone(new StampCollectResult { ok = true, data = data, message = data.first_time ? "首次收集成功" : "已收集过该印章" });
                            yield break;
                        }
                    }
                    catch (Exception ex)
                    {
                        if (onDone != null) onDone(new StampCollectResult { ok = false, message = "收集响应解析失败：" + ex.GetType().Name });
                        yield break;
                    }
                }
                networkFailed = true;
                netErr = "HTTP " + req.responseCode;
            }

            // R91：离线/后端不可用时，本地记录印章收集（仅保存在本机，联网后不自动合并）
            if (networkFailed)
            {
                string manifestJson = null;
                yield return Nb9OfflineBundle.ReadTextRoutine("exhibits.json", delegate(string t, string e) { manifestJson = t; });
                StampListResponse local = BuildOfflineStamps(sid, manifestJson, netErr);
                bool existsLocally = local != null && local.items != null && local.items.Length > 0;
                bool known = true;
                if (existsLocally)
                {
                    known = false;
                    for (int i = 0; i < local.items.Length; i++)
                        if (string.Equals(local.items[i].exhibit_id, exhibitId, StringComparison.OrdinalIgnoreCase)) { known = true; break; }
                }
                if (existsLocally && !known)
                {
                    if (onDone != null) onDone(new StampCollectResult { ok = false, message = "离线印章目录中没有该展品：" + exhibitId });
                    yield break;
                }
                bool first = !IsLocallyCollected(exhibitId);
                List<string> set = ReadLocalCollected();
                if (first) { set.Add(exhibitId); WriteLocalCollected(set); }
                int total = local != null && local.total > 0 ? local.total : LocalFallbackTotal();
                int collected = Mathf.Min(set.Count, Mathf.Max(1, total));
                StampCollectResponse data = new StampCollectResponse
                {
                    api_version = "offline-1",
                    session_id = sid,
                    exhibit_id = exhibitId,
                    first_time = first,
                    collected_at = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    collected_count = collected,
                    total = total,
                    completed = total > 0 && collected >= total
                };
                if (onDone != null) onDone(new StampCollectResult
                {
                    ok = true,
                    data = data,
                    message = (first ? "首次收集成功" : "已收集过该印章") + "（离线模式，记录保存在本机）"
                });
                yield break;
            }

            if (onDone != null) onDone(new StampCollectResult { ok = false, message = "收集失败" });
        }

        static StampListResponse BuildOfflineStamps(string sid, string manifestJson, string networkErr)
        {
            if (string.IsNullOrEmpty(manifestJson)) return null;
            OfflineManifestList manifest = null;
            try { manifest = JsonUtility.FromJson<OfflineManifestList>(manifestJson); }
            catch { manifest = null; }
            if (manifest == null || manifest.exhibits == null || manifest.exhibits.Length == 0) return null;
            List<StampItemDto> items = new List<StampItemDto>(manifest.exhibits.Length);
            int collected = 0;
            for (int i = 0; i < manifest.exhibits.Length; i++)
            {
                OfflineManifestItem src = manifest.exhibits[i];
                if (src == null || string.IsNullOrEmpty(src.id)) continue;
                bool got = IsLocallyCollected(src.id);
                if (got) collected++;
                items.Add(new StampItemDto
                {
                    exhibit_id = src.id,
                    name = src.name ?? src.id,
                    category = src.category ?? string.Empty,
                    era = src.era ?? string.Empty,
                    collected = got,
                    collected_at = string.Empty
                });
            }
            if (items.Count == 0) return null;
            return new StampListResponse
            {
                api_version = "offline-1",
                enabled = true,
                session_id = string.IsNullOrEmpty(sid) ? "default" : sid,
                q = string.Empty,
                era = string.Empty,
                collected_count = collected,
                total = items.Count,
                completed = collected >= items.Count,
                items = items.ToArray()
            };
        }

        static List<string> ReadLocalCollected()
        {
            string raw = PlayerPrefs.GetString(OfflineCollectedKey, string.Empty);
            List<string> list = new List<string>();
            if (string.IsNullOrEmpty(raw)) return list;
            string[] parts = raw.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string id = (parts[i] ?? string.Empty).Trim();
                if (id.Length > 0 && !list.Contains(id)) list.Add(id);
            }
            return list;
        }

        static void WriteLocalCollected(List<string> ids)
        {
            PlayerPrefs.SetString(OfflineCollectedKey, string.Join(",", ids.ToArray()));
            PlayerPrefs.Save();
        }

        static bool IsLocallyCollected(string exhibitId)
        {
            if (string.IsNullOrEmpty(exhibitId)) return false;
            List<string> list = ReadLocalCollected();
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i], exhibitId, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static int LocalFallbackTotal()
        {
            string cached = PlayerPrefs.GetString(StampsCacheKey, string.Empty);
            StampListResponse parsed; string err;
            if (TryParseStamps(cached, out parsed, out err) && parsed != null && parsed.total > 0) return parsed.total;
            return 38;
        }

        static string Quote(string s)
        {
            return "\"" + (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", string.Empty).Replace("\n", "\\n") + "\"";
        }
    }
}