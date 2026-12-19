using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace NB9.Stamps
{
    [Serializable]
    public class ReviewExhibitDto
    {
        public string exhibit_id;
        public string name;
        public string category;
        public string era;
        public int zone;
        public int count;
        public string latest_text;
    }

    [Serializable]
    public class ReviewNoteDto
    {
        public string id;
        public string session_id;
        public string exhibit_id;
        public string anchor_type;
        public string anchor_id;
        public string tag;
        public string text;
        public string created_at;
    }

    [Serializable]
    public class ReviewStampItemDto
    {
        public string exhibit_id;
        public string name;
        public string category;
        public string collected_at;
    }

    [Serializable]
    public class ReviewStampsDto
    {
        public bool available;
        public int collected_count;
        public int total;
        public bool completed;
        public ReviewStampItemDto[] items;
    }

    [Serializable]
    public class ReviewResponse
    {
        public string api_version;
        public string session_id;
        public string generated_at;
        public int note_count;
        public string[] tags;
        public ReviewExhibitDto[] exhibits;
        public ReviewNoteDto[] latest;
        public ReviewStampsDto stamps;
        public string summary;
    }

    [Serializable]
    public class NoteCreateResponse
    {
        public string api_version;
        public bool stored;
        public ReviewNoteDto note;
        public int session_note_count;
        public int session_count;
    }

    [Serializable]
    public class NoteDeleteResponse
    {
        public string api_version;
        public bool deleted;
        public string id;
        public string session_id;
    }

    public class ReviewFetchResult
    {
        public bool ok;
        public string source; // network / cache / fallback
        public string message;
        public ReviewResponse data;
    }

    public class NoteMutationResult
    {
        public bool ok;
        public string message;
        public NoteCreateResponse created;
    }

    /// <summary>
    /// 观展复盘与本地便签客户端（对应 backend/app/notes.py）：
    /// - GET    /ai/notes/review?session_id=...  确定性会话复盘（便签摘要 + 印章收集进度）
    /// - POST   /ai/notes                        {session_id,text,exhibit_id?,anchor_type?}
    /// - DELETE /ai/notes/{note_id}
    /// 无网络时优先读上次成功缓存，再退回离线占位；只缓存轻量汇总，不含密钥与个人信息。
    /// </summary>
    public static class VisitReviewClient
    {
        public const string ReviewPath = "/ai/notes/review";
        public const string NotesPath = "/ai/notes";
        public const string ReviewCacheKey = "NB9.VisitReview.CachedReviewJsonV1";

        public static bool TryParseReview(string json, out ReviewResponse data, out string error)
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
                ReviewResponse parsed = JsonUtility.FromJson<ReviewResponse>(json);
                if (parsed == null || parsed.latest == null)
                {
                    error = "review_latest_missing";
                    return false;
                }
                parsed.summary = (parsed.summary ?? string.Empty).Trim();
                parsed.session_id = string.IsNullOrEmpty(parsed.session_id) ? "default" : parsed.session_id.Trim();
                ReviewExhibitDto[] exhibits = parsed.exhibits ?? new ReviewExhibitDto[0];
                for (int i = 0; i < exhibits.Length; i++)
                {
                    ReviewExhibitDto e = exhibits[i];
                    if (e == null)
                    {
                        error = "review_null_exhibit";
                        return false;
                    }
                    e.exhibit_id = (e.exhibit_id ?? string.Empty).Trim();
                    e.name = (e.name ?? string.Empty).Trim();
                    e.category = (e.category ?? string.Empty).Trim();
                    e.era = (e.era ?? string.Empty).Trim();
                    e.latest_text = (e.latest_text ?? string.Empty).Trim();
                    if (e.count < 0) e.count = 0;
                }
                parsed.exhibits = exhibits;
                for (int i = 0; i < parsed.latest.Length; i++)
                {
                    ReviewNoteDto n = parsed.latest[i];
                    if (n == null)
                    {
                        error = "review_null_note";
                        return false;
                    }
                    n.id = (n.id ?? string.Empty).Trim();
                    n.text = (n.text ?? string.Empty).Trim();
                    n.exhibit_id = (n.exhibit_id ?? string.Empty).Trim();
                    n.tag = string.IsNullOrEmpty(n.tag) ? "note" : n.tag.Trim();
                    n.created_at = (n.created_at ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(n.id) || string.IsNullOrEmpty(n.text))
                    {
                        error = "review_note_incomplete";
                        return false;
                    }
                }
                ReviewStampsDto stamps = parsed.stamps;
                if (stamps == null)
                {
                    stamps = new ReviewStampsDto { available = false, items = new ReviewStampItemDto[0] };
                }
                stamps.items = stamps.items ?? new ReviewStampItemDto[0];
                if (stamps.total < 0) stamps.total = 0;
                if (stamps.collected_count < 0) stamps.collected_count = 0;
                parsed.stamps = stamps;
                parsed.tags = parsed.tags ?? new string[0];
                if (parsed.note_count < 0) parsed.note_count = 0;
                if (string.IsNullOrEmpty(parsed.summary))
                    parsed.summary = parsed.note_count > 0
                        ? ("本次观展共保存 " + parsed.note_count + " 条便签。")
                        : "当前会话还没有便签，先收藏或记录感兴趣的内容吧。";
                data = parsed;
                return true;
            }
            catch (Exception ex)
            {
                error = "json_error:" + ex.GetType().Name;
                return false;
            }
        }

        public static bool TryParseNoteCreate(string json, out NoteCreateResponse data, out string error)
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
                NoteCreateResponse parsed = JsonUtility.FromJson<NoteCreateResponse>(json);
                if (parsed == null || !parsed.stored || parsed.note == null || string.IsNullOrEmpty(parsed.note.id))
                {
                    error = "note_create_invalid";
                    return false;
                }
                parsed.note.id = parsed.note.id.Trim();
                parsed.note.text = (parsed.note.text ?? string.Empty).Trim();
                data = parsed;
                return true;
            }
            catch (Exception ex)
            {
                error = "json_error:" + ex.GetType().Name;
                return false;
            }
        }

        public static bool TryParseNoteDelete(string json, out NoteDeleteResponse data, out string error)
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
                NoteDeleteResponse parsed = JsonUtility.FromJson<NoteDeleteResponse>(json);
                if (parsed == null || !parsed.deleted || string.IsNullOrEmpty(parsed.id))
                {
                    error = "note_delete_invalid";
                    return false;
                }
                data = parsed;
                return true;
            }
            catch (Exception ex)
            {
                error = "json_error:" + ex.GetType().Name;
                return false;
            }
        }

        public static ReviewResponse BuildOfflineReview(string sessionId)
        {
            return new ReviewResponse
            {
                api_version = "ai-notes-1",
                session_id = string.IsNullOrEmpty(sessionId) ? "default" : sessionId,
                generated_at = string.Empty,
                note_count = 0,
                tags = new string[0],
                exhibits = new ReviewExhibitDto[0],
                latest = new ReviewNoteDto[0],
                stamps = new ReviewStampsDto { available = false, collected_count = 0, total = 0, completed = false, items = new ReviewStampItemDto[0] },
                summary = "后端未连接：暂无观展复盘数据。连接本地后端并查看展品、记录便签后会自动汇总。"
            };
        }

        public static IEnumerator FetchReviewRoutine(string baseUrl, string sessionId, float timeoutSeconds, Action<ReviewFetchResult> onDone)
        {
            string sid = string.IsNullOrEmpty(sessionId) ? "default" : sessionId;
            string url = (baseUrl ?? string.Empty).TrimEnd('/') + ReviewPath + "?session_id=" + UnityWebRequest.EscapeURL(sid);
            string err = null;
            ReviewResponse parsed = null;
            bool networkOk = false;
            string raw = null;

            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = Mathf.Max(1, Mathf.RoundToInt(timeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    raw = req.downloadHandler.text;
                    if (TryParseReview(raw, out parsed, out err)) networkOk = true;
                    else err = "parse:" + err;
                }
                else
                {
                    err = "http:" + req.responseCode + ":" + req.result;
                }
            }

            if (networkOk)
            {
                PlayerPrefs.SetString(ReviewCacheKey, raw ?? string.Empty);
                PlayerPrefs.Save();
                if (onDone != null) onDone(new ReviewFetchResult { ok = true, source = "network", data = parsed, message = null });
                yield break;
            }

            string cached = PlayerPrefs.GetString(ReviewCacheKey, string.Empty);
            ReviewResponse cacheParsed = null;
            string cacheErr;
            if (TryParseReview(cached, out cacheParsed, out cacheErr))
            {
                if (onDone != null) onDone(new ReviewFetchResult { ok = true, source = "cache", data = cacheParsed, message = "后端不可用，显示上次复盘缓存：" + err });
                yield break;
            }

            if (onDone != null) onDone(new ReviewFetchResult { ok = false, source = "fallback", data = BuildOfflineReview(sid), message = "后端不可用，显示离线复盘占位：" + err });
        }

        public static IEnumerator CreateNoteRoutine(string baseUrl, string sessionId, string text, string exhibitId, float timeoutSeconds, Action<NoteMutationResult> onDone)
        {
            string clean = (text ?? string.Empty).Trim();
            if (clean.Length < 1 || clean.Length > 500)
            {
                if (onDone != null) onDone(new NoteMutationResult { ok = false, message = "便签文本去除首尾空白后须为 1–500 字" });
                yield break;
            }
            string sid = string.IsNullOrEmpty(sessionId) ? "default" : sessionId;
            string url = (baseUrl ?? string.Empty).TrimEnd('/') + NotesPath;
            var sb = new StringBuilder();
            sb.Append("{");
            sb.Append("\"session_id\":").Append(Quote(sid)).Append(",");
            sb.Append("\"text\":").Append(Quote(clean)).Append(",");
            if (!string.IsNullOrEmpty(exhibitId))
            {
                sb.Append("\"exhibit_id\":").Append(Quote(exhibitId)).Append(",");
                sb.Append("\"anchor_type\":\"exhibit\",");
            }
            else
            {
                sb.Append("\"anchor_type\":\"session\",");
            }
            sb.Append("\"tag\":\"note\"");
            sb.Append("}");
            byte[] payload = Encoding.UTF8.GetBytes(sb.ToString());
            using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(payload);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = Mathf.Max(1, Mathf.RoundToInt(timeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    NoteCreateResponse created = null;
                    string err;
                    if (TryParseNoteCreate(req.downloadHandler.text, out created, out err))
                    {
                        if (onDone != null) onDone(new NoteMutationResult { ok = true, created = created, message = "便签已保存" });
                        yield break;
                    }
                    if (onDone != null) onDone(new NoteMutationResult { ok = false, message = "便签保存响应异常：" + err });
                    yield break;
                }
                if (onDone != null) onDone(new NoteMutationResult { ok = false, message = "便签保存失败 HTTP " + req.responseCode });
            }
        }

        public static IEnumerator DeleteNoteRoutine(string baseUrl, string noteId, float timeoutSeconds, Action<NoteMutationResult> onDone)
        {
            if (string.IsNullOrEmpty(noteId))
            {
                if (onDone != null) onDone(new NoteMutationResult { ok = false, message = "缺少便签 id" });
                yield break;
            }
            string url = (baseUrl ?? string.Empty).TrimEnd('/') + NotesPath + "/" + UnityWebRequest.EscapeURL(noteId);
            using (UnityWebRequest req = UnityWebRequest.Delete(url))
            {
                req.downloadHandler = new DownloadHandlerBuffer();
                req.timeout = Mathf.Max(1, Mathf.RoundToInt(timeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    NoteDeleteResponse deleted = null;
                    string err;
                    if (TryParseNoteDelete(req.downloadHandler.text, out deleted, out err))
                    {
                        if (onDone != null) onDone(new NoteMutationResult { ok = true, message = "便签已删除" });
                        yield break;
                    }
                    if (onDone != null) onDone(new NoteMutationResult { ok = false, message = "便签删除响应异常：" + err });
                    yield break;
                }
                if (onDone != null) onDone(new NoteMutationResult { ok = false, message = "便签删除失败 HTTP " + req.responseCode });
            }
        }

        static string Quote(string s)
        {
            return "\"" + (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", string.Empty).Replace("\n", "\\n") + "\"";
        }
    }
}