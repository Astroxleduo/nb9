using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// NB9 Android 真机打包入口（PICO Neo3）：统一设定 PICO SDK 要求的构建参数
/// （IL2CPP、ARM64、OpenGLES3、minSdk 29），输出 Build/Android/NB9-VR.apk，
/// 并把结果写入 Build/Android/last-build.txt。
/// 用法：菜单 NB9/PICO/打包 Android APK；或由 MCP / 命令行调用 BuildApk()。
/// </summary>
public static class Nb9AndroidBuild
{
    public const string OutputDir = "Build/Android";
    public const string ApkPath = OutputDir + "/NB9-VR.apk";
    public const string ReportPath = OutputDir + "/last-build.txt";
    const string PxrProjectSettingPath = "Assets/Resources/PXR_ProjectSetting.asset";

    [MenuItem("NB9/PICO/打包 Android APK")]
    public static void BuildApkMenu()
    {
        string summary = BuildApk();
        EditorUtility.DisplayDialog("NB9 打包", summary, "好的");
    }

    /// <summary>配置参数并构建 APK，返回单行结果摘要（同时写入 last-build.txt）。</summary>
    public static string BuildApk()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return Finish("FAILED：请先退出 Play 模式再打包");

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            return Finish("FAILED：当前构建目标是 " + EditorUserBuildSettings.activeBuildTarget + "，请先切到 Android");

        // XR 前置检查：缺 PXR Loader 或 PXR_ProjectSetting 时头显会黑屏 / 平面启动
        if (!XRPackageMetadataStore.IsLoaderAssigned(PicoXrSetup.PicoLoaderType, BuildTargetGroup.Android))
            return Finish("FAILED：Android 未指派 PXR Loader，请先执行菜单 NB9/PICO/配置 Android XR 加载器");
        if (AssetDatabase.LoadAssetAtPath<ScriptableObject>(PxrProjectSettingPath) == null)
            return Finish("FAILED：缺少 " + PxrProjectSettingPath + "，头显启动会黑屏");

        // PXR 清单后处理用 EditorBuildSettings 里的 PXR_Settings 写 pvr.app.type / rendering_mode 等标记，
        // 未注册时后处理抛空引用，APK 会缺少 VR 标记（头显里以平面窗口启动）。这里确保注册后再构建。
        var pxrSettings = AssetDatabase.LoadAssetAtPath<Unity.XR.PXR.PXR_Settings>(PicoXrSetup.PxrSettingsAssetPath);
        if (pxrSettings == null)
            return Finish("FAILED：缺少 " + PicoXrSetup.PxrSettingsAssetPath + "，APK 会缺少 VR 清单标记");
        EditorBuildSettings.AddConfigObject(PicoXrSetup.PxrSettingsConfigKey, pxrSettings, true);

        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
            return Finish("FAILED：Build Settings 里没有启用的场景");

        // 1) PICO Neo3 必需参数（原工程为 Mono / ARMv7 / minSdk 22 / Vulkan+GLES3，不能直接上真机）
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

        // 1.1) 版本号与网络权限（真机访问后端需要 INTERNET 权限；新包 0.2(2) 高于旧包 0.1(1)）
        PlayerSettings.bundleVersion = "0.2";
        PlayerSettings.Android.bundleVersionCode = 2;
        PlayerSettings.Android.forceInternetPermission = true;

        // 1.2) 资源预算：展厅外壳贴图 Android 平台上限 1024（首次会重导入，之后自动跳过）
        int budgetChanged = Nb9AssetBudget.ApplyTextureBudget();
        Debug.Log("[NB9-BUILD] 贴图预算检查完成，本次重导入 " + budgetChanged + " 张");

        AssetDatabase.SaveAssets();

        if (!Directory.Exists(OutputDir)) Directory.CreateDirectory(OutputDir);
        try
        {
            if (File.Exists(ApkPath)) File.Delete(ApkPath);
        }
        catch (Exception e)
        {
            return Finish("FAILED：无法清理旧 APK：" + e.Message);
        }

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = ApkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        };

        DateTime start = DateTime.Now;
        BuildReport report = BuildPipeline.BuildPlayer(options);
        double seconds = (DateTime.Now - start).TotalSeconds;
        BuildSummary summary = report.summary;

        if (summary.result != BuildResult.Succeeded)
        {
            return Finish("FAILED result=" + summary.result + " errors=" + summary.totalErrors
                + " warnings=" + summary.totalWarnings + " time=" + seconds.ToString("F0") + "s");
        }

        long bytes = File.Exists(ApkPath) ? new FileInfo(ApkPath).Length : 0;
        return Finish("OK apk=" + Path.GetFullPath(ApkPath)
            + " size=" + (bytes / 1048576.0).ToString("F1") + "MB"
            + " time=" + seconds.ToString("F0") + "s"
            + " errors=" + summary.totalErrors + " warnings=" + summary.totalWarnings
            + " bundle=" + PlayerSettings.applicationIdentifier
            + " version=" + PlayerSettings.bundleVersion + "(" + PlayerSettings.Android.bundleVersionCode + ")");
    }

    static string Finish(string line)
    {
        string stamped = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + line;
        try
        {
            if (!Directory.Exists(OutputDir)) Directory.CreateDirectory(OutputDir);
            File.WriteAllText(ReportPath, stamped + Environment.NewLine);
        }
        catch (Exception)
        {
            // 报告写失败不影响构建结果返回
        }
        Debug.Log("[NB9-BUILD] " + stamped);
        return line;
    }
}
