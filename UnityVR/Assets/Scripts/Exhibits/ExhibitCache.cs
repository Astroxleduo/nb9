using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展品清单与 glb 的本地缓存。
    ///
    /// 目录结构（persistentDataPath 下）：
    ///   cache/exhibits/v&lt;version&gt;/manifest.json     该版本的 /exhibits 原始响应
    ///   cache/exhibits/v&lt;version&gt;/models/&lt;相对路径&gt;  下载好的 glb / 图片（model_url 去掉 /assets/ 前缀）
    ///
    /// 按 version 分目录，换展（version + 1）时新开目录、旧版本保留最多 1 份用于离线回退。
    /// </summary>
    public static class ExhibitCache
    {
        public const string CacheFolderName = "exhibits";
        public const string ManifestFileName = "manifest.json";
        public const string ModelsFolderName = "models";

        public static string Root
        {
            get { return Path.Combine(Application.persistentDataPath, "cache", CacheFolderName); }
        }

        public static string VersionDir(int version)
        {
            return Path.Combine(Root, "v" + version);
        }

        public static string ManifestPath(int version)
        {
            return Path.Combine(VersionDir(version), ManifestFileName);
        }

        /// <summary>把 model_url（/assets/&lt;相对路径&gt;）映射到 cache 里的本地文件路径，挡住路径穿越。</summary>
        public static string ModelPath(int version, string modelUrl)
        {
            string rel = (modelUrl ?? string.Empty).Trim();
            const string assetsMarker = "/assets/";
            int idx = rel.IndexOf(assetsMarker, StringComparison.Ordinal);
            if (idx >= 0)
            {
                rel = rel.Substring(idx + assetsMarker.Length);
            }
            else
            {
                rel = rel.TrimStart('/');
            }

            rel = rel.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            string modelsRoot = Path.GetFullPath(Path.Combine(VersionDir(version), ModelsFolderName));
            string full = Path.GetFullPath(Path.Combine(modelsRoot, rel));
            if (!full.StartsWith(modelsRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("非法的 model_url：" + modelUrl);
            }
            return full;
        }

        public static bool HasModel(int version, string modelUrl)
        {
            try
            {
                string path = ModelPath(version, modelUrl);
                return File.Exists(path) && new FileInfo(path).Length > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static void SaveManifest(int version, string json)
        {
            Directory.CreateDirectory(VersionDir(version));
            File.WriteAllText(ManifestPath(version), json ?? string.Empty, new UTF8Encoding(false));
        }

        public static bool TryLoadManifest(int version, out ExhibitListResponse list)
        {
            list = null;
            try
            {
                string path = ManifestPath(version);
                if (!File.Exists(path)) return false;
                string json = File.ReadAllText(path, Encoding.UTF8);
                ExhibitListResponse parsed = JsonUtility.FromJson<ExhibitListResponse>(json);
                if (parsed == null || parsed.exhibits == null || parsed.exhibits.Count == 0) return false;
                list = parsed;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Exhibit] 读取缓存清单失败 v" + version + "：" + ex.Message);
                return false;
            }
        }

        /// <summary>按 version 从大到小找最近一份可用缓存清单。</summary>
        public static bool TryLoadLatestManifest(out ExhibitListResponse list)
        {
            list = null;
            List<int> versions = ListVersions();
            for (int i = 0; i < versions.Count; i++)
            {
                if (TryLoadManifest(versions[i], out list))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>列出 cache 下已有的版本号（降序）。</summary>
        public static List<int> ListVersions()
        {
            var result = new List<int>();
            try
            {
                if (!Directory.Exists(Root)) return result;
                foreach (string dir in Directory.GetDirectories(Root))
                {
                    string name = Path.GetFileName(dir);
                    if (name != null && name.Length > 1 && name[0] == 'v' &&
                        int.TryParse(name.Substring(1), out int v))
                    {
                        result.Add(v);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Exhibit] 枚举缓存目录失败：" + ex.Message);
            }
            result.Sort();
            result.Reverse();
            return result;
        }

        /// <summary>只保留 keepVersion 与最近 keepOthers 个旧版本，其余删除。</summary>
        public static void PruneVersions(int keepVersion, int keepOthers = 1)
        {
            List<int> versions = ListVersions();
            int keptOthers = 0;
            foreach (int v in versions)
            {
                if (v == keepVersion) continue;
                if (keptOthers < keepOthers)
                {
                    keptOthers++;
                    continue;
                }
                try
                {
                    Directory.Delete(VersionDir(v), true);
                    Debug.Log("[Exhibit] 清理过期缓存版本 v" + v);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Exhibit] 清理缓存 v" + v + " 失败：" + ex.Message);
                }
            }
        }

        /// <summary>找一个旧版本里已经缓存过的同名模型（单件下载失败时的回退）。</summary>
        public static bool TryFindOlderModel(string modelUrl, int newerThanVersion, out int foundVersion, out string foundPath)
        {
            foundVersion = 0;
            foundPath = null;
            List<int> versions = ListVersions();
            foreach (int v in versions)
            {
                if (v >= newerThanVersion) continue;
                if (HasModel(v, modelUrl))
                {
                    foundVersion = v;
                    foundPath = ModelPath(v, modelUrl);
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 在任意其他版本缓存里找同一个 model_url 的文件（换展只切换展出集合，
        /// 模型文件本身没变：复用上次已下载的 glb，避免每次换展都重新下载 19 件）。
        /// </summary>
        public static bool TryFindModelInOtherVersions(string modelUrl, int excludeVersion, out int foundVersion, out string foundPath)
        {
            foundVersion = 0;
            foundPath = null;
            List<int> versions = ListVersions();
            foreach (int v in versions)
            {
                if (v == excludeVersion) continue;
                if (HasModel(v, modelUrl))
                {
                    foundVersion = v;
                    foundPath = ModelPath(v, modelUrl);
                    return true;
                }
            }
            return false;
        }
    }
}