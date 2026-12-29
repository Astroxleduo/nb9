using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 打包前资源预算（可重复执行）：
/// 展厅建筑外壳的 3d66 贴图源图 3000~4000 像素，原先按 2048 导入；在 PICO 头显上
/// 这些贴图占显存与带宽最多。这里给它们加 Android 平台覆盖 maxTextureSize=1024（约降为 1/4 显存），
/// 仅影响 Android 包体，编辑器 / 桌面仍保持原 2048。
/// 菜单：NB9/资源与画质/应用 Android 贴图预算（1024）；打包入口 Nb9AndroidBuild.BuildApk() 也会自动调用。
/// </summary>
public static class Nb9AssetBudget
{
    const string ModelTextureDir = "Assets/Models/nbbwg.fbm";
    public const int AndroidMaxTextureSize = 1024;

    [MenuItem("NB9/资源与画质/应用 Android 贴图预算（1024）")]
    public static void ApplyMenu()
    {
        int changed = ApplyTextureBudget();
        EditorUtility.DisplayDialog("NB9 资源预算", "Android 贴图预算已应用，本次更新 " + changed + " 张贴图。", "好的");
    }

    /// <summary>返回本次实际修改并重新导入的贴图数量（已符合预算的会跳过）。</summary>
    public static int ApplyTextureBudget()
    {
        if (!Directory.Exists(ModelTextureDir))
        {
            Debug.LogWarning("[NB9-BUDGET] 找不到贴图目录：" + ModelTextureDir);
            return 0;
        }

        string[] files = Directory.GetFiles(ModelTextureDir);
        Array.Sort(files, StringComparer.Ordinal);
        int changed = 0;
        for (int i = 0; i < files.Length; i++)
        {
            string path = files[i].Replace('\\', '/');
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".tga" && ext != ".tif" && ext != ".tiff") continue;

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;

            TextureImporterPlatformSettings p = importer.GetPlatformTextureSettings("Android");
            if (p.overridden
                && p.maxTextureSize == AndroidMaxTextureSize
                && p.textureCompression == TextureImporterCompression.Compressed)
            {
                continue;
            }

            p.name = "Android";
            p.overridden = true;
            p.maxTextureSize = AndroidMaxTextureSize;
            p.compressionQuality = 50;
            p.textureCompression = TextureImporterCompression.Compressed;
            p.format = TextureImporterFormat.Automatic;
            importer.SetPlatformTextureSettings(p);
            importer.SaveAndReimport();
            changed++;
        }
        if (changed > 0)
        {
            AssetDatabase.SaveAssets();
            Debug.Log("[NB9-BUDGET] 已为 " + changed + " 张贴图设置 Android maxTextureSize=" + AndroidMaxTextureSize);
        }
        return changed;
    }
}
