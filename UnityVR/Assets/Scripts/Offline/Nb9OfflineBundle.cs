using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace NB9
{
    /// <summary>
    /// R91 离线资源包读取器：读取打包进 StreamingAssets/nb9/ 的清单、语音、主展品模型与特别展模型。
    /// 编辑器/桌面可直接走 File；Android（StreamingAssets 位于 APK 内 jar:file://）统一走 UnityWebRequest。
    /// 资源包由 tools/prepare_offline_bundle.py 在出包前生成（不入 git）。
    /// </summary>
    public static class Nb9OfflineBundle
    {
        public static string RootDir
        {
            get { return Path.Combine(Application.streamingAssetsPath, "nb9"); }
        }

        /// <summary>R93：可选离线扩展包的设备侧目录（解压到 persistentDataPath/offline_ext/ 后提供 nb9/extended/...）。</summary>
        public static string ExternalRootDir
        {
            get { return Path.Combine(Application.persistentDataPath, "offline_ext", "nb9"); }
        }

        /// <summary>设备侧是否已安装可选的离线扩展包索引。</summary>
        public static bool HasExternalExtendedPack
        {
            get
            {
                try { return File.Exists(Path.Combine(ExternalRootDir, "extended", "exhibits_extended.json")); }
                catch { return false; }
            }
        }

        static bool TryFindExternalFile(string relativePath, out string fullPath)
        {
            fullPath = null;
            try
            {
                string rel = relativePath.Replace('\\', '/').TrimStart('/');
                string ext = Path.Combine(ExternalRootDir, rel);
                if (File.Exists(ext))
                {
                    fullPath = ext;
                    return true;
                }
            }
            catch { }
            return false;
        }

        static bool IsAndroidRuntime
        {
            get { return Application.platform == RuntimePlatform.Android; }
        }

        public static string ToUrl(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            if (path.StartsWith("jar:", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("http:", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("https:", StringComparison.OrdinalIgnoreCase))
                return path;
            return "file:///" + path.Replace('\\', '/');
        }

        public static bool LocalFileExists(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return false;
            try
            {
                string ext;
                if (TryFindExternalFile(relativePath, out ext)) return true;
                return File.Exists(Path.Combine(RootDir, relativePath));
            }
            catch { return false; }
        }

        /// <summary>读取离线包中的文本；失败回调 text=null, error=原因。R93 起优先读设备侧可选扩展包。</summary>
        public static IEnumerator ReadTextRoutine(string relativePath, Action<string, string> done)
        {
            if (string.IsNullOrEmpty(relativePath))
            {
                if (done != null) done(null, "empty_path");
                yield break;
            }
            string extPath;
            if (TryFindExternalFile(relativePath, out extPath))
            {
                string text = null;
                string err = null;
                try { text = File.ReadAllText(extPath, System.Text.Encoding.UTF8); }
                catch (Exception ex) { err = ex.Message; }
                if (done != null) done(text, err);
                yield break;
            }
            if (!IsAndroidRuntime)
            {
                string local = Path.Combine(RootDir, relativePath);
                if (File.Exists(local))
                {
                    string text = null;
                    string err = null;
                    try { text = File.ReadAllText(local, System.Text.Encoding.UTF8); }
                    catch (Exception ex) { err = ex.Message; }
                    if (done != null) done(text, err);
                    yield break;
                }
                if (done != null) done(null, "not_found");
                yield break;
            }
            string url = ToUrl(Path.Combine(RootDir, relativePath));
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = 8;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.downloadHandler != null)
                {
                    string text = req.downloadHandler.text;
                    if (!string.IsNullOrEmpty(text))
                    {
                        if (done != null) done(text, null);
                        yield break;
                    }
                    if (done != null) done(null, "empty");
                    yield break;
                }
                if (done != null) done(null, req.error + " HTTP " + req.responseCode);
            }
        }

        /// <summary>读取离线包中的二进制；失败回调 bytes=null, error=原因。R93 起优先读设备侧可选扩展包。</summary>
        public static IEnumerator ReadBytesRoutine(string relativePath, Action<byte[], string> done)
        {
            if (string.IsNullOrEmpty(relativePath))
            {
                if (done != null) done(null, "empty_path");
                yield break;
            }
            string extPath;
            if (TryFindExternalFile(relativePath, out extPath))
            {
                byte[] extData = null;
                string extErr = null;
                try { extData = File.ReadAllBytes(extPath); }
                catch (Exception ex) { extErr = ex.Message; }
                if (done != null) done(extErr == null && extData != null && extData.Length > 0 ? extData : null, extErr);
                yield break;
            }
            if (!IsAndroidRuntime)
            {
                string local = Path.Combine(RootDir, relativePath);
                if (!File.Exists(local))
                {
                    if (done != null) done(null, "not_found");
                    yield break;
                }
                byte[] data = null;
                string err = null;
                try { data = File.ReadAllBytes(local); }
                catch (Exception ex) { err = ex.Message; }
                if (done != null) done(err == null && data != null && data.Length > 0 ? data : null, err);
                yield break;
            }
            string url = ToUrl(Path.Combine(RootDir, relativePath));
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = 25;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.downloadHandler != null)
                {
                    byte[] data = req.downloadHandler.data;
                    if (data != null && data.Length > 0)
                    {
                        if (done != null) done(data, null);
                        yield break;
                    }
                    if (done != null) done(null, "empty");
                    yield break;
                }
                if (done != null) done(null, req.error + " HTTP " + req.responseCode);
            }
        }

        /// <summary>
        /// 把离线包中的语音 MP3 释放到 persistentDataPath/offline_audio/ 后返回本地绝对路径，
        /// 避免 Android 上直接对 APK 内 jar 路径解码音频的兼容性问题；释放一次后长期复用。
        /// </summary>
        public static IEnumerator EnsureLocalAudioRoutine(string fileName, Action<string, string> done)
        {
            string safeName = Path.GetFileName(fileName ?? string.Empty);
            if (string.IsNullOrEmpty(safeName))
            {
                if (done != null) done(null, "empty_file_name");
                yield break;
            }
            string dir = Path.Combine(Application.persistentDataPath, "offline_audio");
            string cachePath = Path.Combine(dir, safeName);
            try
            {
                if (File.Exists(cachePath) && new FileInfo(cachePath).Length > 1024)
                {
                    if (done != null) done(cachePath, null);
                    yield break;
                }
            }
            catch { }
            byte[] data = null;
            string err = null;
            yield return ReadBytesRoutine("audio/" + safeName, (d, e) => { data = d; err = e; });
            if (data == null || data.Length == 0)
            {
                if (done != null) done(null, err ?? "audio_not_bundled");
                yield break;
            }
            try
            {
                Directory.CreateDirectory(dir);
                string tmp = cachePath + ".part";
                File.WriteAllBytes(tmp, data);
                if (File.Exists(cachePath)) File.Delete(cachePath);
                File.Move(tmp, cachePath);
                if (done != null) done(cachePath, null);
            }
            catch (Exception ex)
            {
                if (done != null) done(null, "write_offline_audio:" + ex.Message);
            }
        }
    }
}
