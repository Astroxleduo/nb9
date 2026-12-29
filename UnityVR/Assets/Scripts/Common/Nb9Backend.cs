using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 后端地址统一配置（所有运行时脚本共用，取代各脚本里硬编码的 http://127.0.0.1:8000）。
/// 解析顺序（首次访问时缓存一次）：
///   1) 环境变量 NB9_BACKEND_URL（编辑器 / 桌面调试）
///   2) persistentDataPath/nb9_backend_url.txt 第一行（真机不重新打包也能改：adb push 覆盖）
///   3) Resources/nb9_backend.json 的 base_url（随包体默认配置）
///   4) 内置默认 http://127.0.0.1:8000（配合 adb reverse tcp:8000 tcp:8000 使用）
/// 纯本机默认时行为与之前完全一致。
/// </summary>
public static class Nb9Backend
{
    public const string DefaultBaseUrl = "http://127.0.0.1:8000";
    public const string OverrideFileName = "nb9_backend_url.txt";
    const string ResourceName = "nb9_backend";
    const string EnvName = "NB9_BACKEND_URL";

    [Serializable]
    public class BackendConfigFile
    {
        public string base_url;
    }

    static string _cached;
    static bool _resolved;

    /// <summary>当前生效的后端根地址（已去掉结尾斜杠）。</summary>
    public static string BaseUrl
    {
        get
        {
            if (!_resolved)
            {
                _cached = Resolve();
                _resolved = true;
            }
            return _cached;
        }
    }

    /// <summary>最近一次解析来源：env / override-file / resources / default。</summary>
    public static string Source { get; private set; } = "default";

    /// <summary>清空缓存（编辑器自检或运行中改地址后调用）。</summary>
    public static void ResetCache()
    {
        _resolved = false;
        _cached = null;
    }

    static string Resolve()
    {
        // 1) 环境变量
        string url = Normalize(Environment.GetEnvironmentVariable(EnvName));
        if (url != null) { Source = "env"; return url; }

        // 2) 真机外部覆盖文件（adb push 到 /sdcard/Android/data/<包名>/files/nb9_backend_url.txt）
        try
        {
            string path = Path.Combine(Application.persistentDataPath, OverrideFileName);
            if (File.Exists(path))
            {
                url = Normalize(FirstLine(File.ReadAllText(path)));
                if (url != null) { Source = "override-file"; return url; }
            }
        }
        catch (Exception)
        {
            // 读不到覆盖文件不影响启动，继续走包内默认
        }

        // 3) Resources/nb9_backend.json（支持 {"base_url":"..."} 或纯 URL 文本）
        try
        {
            TextAsset asset = Resources.Load<TextAsset>(ResourceName);
            if (asset != null && !string.IsNullOrEmpty(asset.text))
            {
                string text = asset.text;
                string candidate = null;
                try
                {
                    BackendConfigFile cfg = JsonUtility.FromJson<BackendConfigFile>(text);
                    if (cfg != null) candidate = cfg.base_url;
                }
                catch (Exception)
                {
                    candidate = null;
                }
                if (string.IsNullOrEmpty(candidate)) candidate = FirstLine(text);
                url = Normalize(candidate);
                if (url != null) { Source = "resources"; return url; }
            }
        }
        catch (Exception)
        {
            // 资源缺失/解析失败时回落默认地址
        }

        Source = "default";
        return DefaultBaseUrl;
    }

    static string FirstLine(string text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        string[] lines = text.Replace("\r", string.Empty).Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length > 0 && !line.StartsWith("#")) return line;
        }
        return null;
    }

    static string Normalize(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return null;
        string s = raw.Trim();
        if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return null;
        return s.TrimEnd('/');
    }
}
