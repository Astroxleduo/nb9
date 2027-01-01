using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor.Android;
using UnityEngine;

/// <summary>
/// R72：Android 合并清单放行明文 HTTP（android:usesCleartextTraffic="true"）。
/// 目标 SDK 35 默认禁止明文，PICO 上 UnityWebRequest 仍可工作，但 VideoPlayer 走系统
/// AndroidVideoMedia，访问 http://127.0.0.1:8000/assets/screens/*.mp4 会被拦截并降级静态占位。
/// 本回调在 Gradle 工程生成后、打包前修改 launcher / unityLibrary 的主清单；
/// 电子屏视频同时有 StreamingAssets 本地兜底（见 ScreenDisplay.PlayBundledLocalOrHttpRoutine）。
/// </summary>
public class Nb9AndroidManifestPostprocessor : IPostGenerateGradleAndroidProject
{
    public int callbackOrder { get { return 1000; } }

    const string CleartextAttr = "android:usesCleartextTraffic=\"true\"";

    public void OnPostGenerateGradleAndroidProject(string basePath)
    {
        try
        {
            if (string.IsNullOrEmpty(basePath)) return;
            string bp = basePath.TrimEnd('/', '\\');
            List<string> candidates = new List<string>
            {
                Path.Combine(bp, "src", "main", "AndroidManifest.xml"),
                Path.Combine(bp, "unityLibrary", "src", "main", "AndroidManifest.xml"),
                Path.Combine(bp, "launcher", "src", "main", "AndroidManifest.xml"),
            };
            if (string.Equals(Path.GetFileName(bp), "unityLibrary", StringComparison.OrdinalIgnoreCase))
            {
                string root = Path.GetDirectoryName(bp);
                if (!string.IsNullOrEmpty(root))
                {
                    candidates.Add(Path.Combine(root, "launcher", "src", "main", "AndroidManifest.xml"));
                    candidates.Add(Path.Combine(root, "unityLibrary", "src", "main", "AndroidManifest.xml"));
                }
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int patched = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                string file = Path.GetFullPath(candidates[i]);
                if (!seen.Add(file) || !File.Exists(file)) continue;
                if (PatchManifest(file)) patched++;
            }
            Debug.Log("[NB9-BUILD] Android 明文 HTTP 清单后处理完成，修改 " + patched + " 个清单（basePath=" + bp + "）");
        }
        catch (Exception e)
        {
            Debug.LogWarning("[NB9-BUILD] Android 明文 HTTP 清单后处理失败：" + e.Message);
        }
    }

    static bool PatchManifest(string file)
    {
        string xml = File.ReadAllText(file, Encoding.UTF8);
        if (xml.IndexOf("usesCleartextTraffic", StringComparison.OrdinalIgnoreCase) >= 0) return false;
        int app = xml.IndexOf("<application", StringComparison.Ordinal);
        if (app < 0) return false;
        int close = xml.IndexOf('>', app);
        if (close < 0) return false;
        int k = close - 1;
        while (k > app && char.IsWhiteSpace(xml[k])) k--;
        string patched;
        if (xml[k] == '/')
        {
            // 自闭合 <application ... />：属性必须插在 '/' 之前
            patched = xml.Substring(0, k).TrimEnd() + " " + CleartextAttr + " />" + xml.Substring(close + 1);
        }
        else
        {
            patched = xml.Substring(0, close).TrimEnd() + " " + CleartextAttr + xml.Substring(close);
        }
        File.WriteAllText(file, patched, new UTF8Encoding(false));
        Debug.Log("[NB9-BUILD] 已放行明文 HTTP：" + file);
        return true;
    }
}
