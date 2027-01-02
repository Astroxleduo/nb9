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
///
/// R70 新增测试桥包入口 BuildTestBridgeApk()：在 Android 平台脚本宏里临时追加 NB9_TEST_BRIDGE，
/// 把 PC 调试桥（127.0.0.1:9877）编进 Build/Android/NB9-VR-TestBridge.apk，构建后恢复原宏。
/// 正式包 BuildApk() 不带该宏，调试桥完全不进正式包。
/// </summary>
public static class Nb9AndroidBuild
{
    public const string OutputDir = "Build/Android";
    public const string ApkPath = OutputDir + "/NB9-VR.apk";
    public const string ReportPath = OutputDir + "/last-build.txt";
    public const string TestBridgeApkPath = OutputDir + "/NB9-VR-TestBridge.apk";
    public const string TestBridgeReportPath = OutputDir + "/last-build-testbridge.txt";
    public const string TestBridgeDefine = "NB9_TEST_BRIDGE";
    const string PxrProjectSettingPath = "Assets/Resources/PXR_ProjectSetting.asset";

    [MenuItem("NB9/PICO/打包 Android APK")]
    public static void BuildApkMenu()
    {
        string summary = BuildApk();
        EditorUtility.DisplayDialog("NB9 打包", summary, "好的");
    }

    [MenuItem("NB9/PICO/打包 Android 测试桥 APK（R70 调试）")]
    public static void BuildTestBridgeApkMenu()
    {
        string summary = BuildTestBridgeApk();
        EditorUtility.DisplayDialog("NB9 测试桥打包", summary, "好的");
    }

    /// <summary>配置参数并构建正式 APK（不含调试桥），返回单行结果摘要。</summary>
    public static string BuildApk()
    {
        return BuildApkInternal(false);
    }

    /// <summary>构建带 R70 调试桥的测试 APK（NB9-VR-TestBridge.apk），返回单行结果摘要。</summary>
    public static string BuildTestBridgeApk()
    {
        return BuildApkInternal(true);
    }

    static string BuildApkInternal(bool withTestBridge)
    {
        string apkPath = withTestBridge ? TestBridgeApkPath : ApkPath;
        string reportPath = withTestBridge ? TestBridgeReportPath : ReportPath;

        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return Finish("FAILED：请先退出 Play 模式再打包", reportPath);

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            return Finish("FAILED：当前构建目标是 " + EditorUserBuildSettings.activeBuildTarget + "，请先切到 Android", reportPath);

        // XR 前置检查：缺 PXR Loader 或 PXR_ProjectSetting 时头显会黑屏 / 平面启动
        if (!XRPackageMetadataStore.IsLoaderAssigned(PicoXrSetup.PicoLoaderType, BuildTargetGroup.Android))
            return Finish("FAILED：Android 未指派 PXR Loader，请先执行菜单 NB9/PICO/配置 Android XR 加载器", reportPath);
        if (AssetDatabase.LoadAssetAtPath<ScriptableObject>(PxrProjectSettingPath) == null)
            return Finish("FAILED：缺少 " + PxrProjectSettingPath + "，头显启动会黑屏", reportPath);

        // PXR 清单后处理用 EditorBuildSettings 里的 PXR_Settings 写 pvr.app.type / rendering_mode 等标记，
        // 未注册时后处理抛空引用，APK 会缺少 VR 标记（头显里以平面窗口启动）。这里确保注册后再构建。
        var pxrSettings = AssetDatabase.LoadAssetAtPath<Unity.XR.PXR.PXR_Settings>(PicoXrSetup.PxrSettingsAssetPath);
        if (pxrSettings == null)
            return Finish("FAILED：缺少 " + PicoXrSetup.PxrSettingsAssetPath + "，APK 会缺少 VR 清单标记", reportPath);
        EditorBuildSettings.AddConfigObject(PicoXrSetup.PxrSettingsConfigKey, pxrSettings, true);

        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
            return Finish("FAILED：Build Settings 里没有启用的场景", reportPath);

        // 1) PICO Neo3 必需参数（原工程为 Mono / ARMv7 / minSdk 22 / Vulkan+GLES3，不能直接上真机）
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

        // 1.1) 版本号与网络权限（真机访问后端需要 INTERNET 权限；新包 0.2(2) 高于旧包 0.1(1)）
        PlayerSettings.bundleVersion = "1.0.0";
        PlayerSettings.Android.bundleVersionCode = 100;
        PlayerSettings.Android.forceInternetPermission = true;

        // 1.2) 资源预算：展厅外壳贴图 Android 平台上限 1024（首次会重导入，之后自动跳过）
        int budgetChanged = Nb9AssetBudget.ApplyTextureBudget();
        Debug.Log("[NB9-BUILD] 贴图预算检查完成，本次重导入 " + budgetChanged + " 张");

        // 1.3) R91/R93：分层离线资源包（正式包 core=主展+语音；测试桥 none=不内置）
        string offlineProfile = withTestBridge ? "none" : "core";
        string bundleErr;
        if (!PrepareOfflineBundle(offlineProfile, out bundleErr))
            return Finish("FAILED：离线资源包生成失败（profile=" + offlineProfile + "）：" + bundleErr, reportPath);

        string oldDefines = null;
        try
        {
            if (withTestBridge)
            {
                oldDefines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android) ?? string.Empty;
                if (!HasDefine(oldDefines, TestBridgeDefine))
                {
                    string next = string.IsNullOrEmpty(oldDefines) ? TestBridgeDefine : oldDefines.TrimEnd(';') + ";" + TestBridgeDefine;
                    PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, next);
                    Debug.Log("[NB9-BUILD] 测试桥宏已启用：" + next);
                    AssetDatabase.Refresh();
                }
            }

            AssetDatabase.SaveAssets();

            if (!Directory.Exists(OutputDir)) Directory.CreateDirectory(OutputDir);
            try
            {
                if (File.Exists(apkPath)) File.Delete(apkPath);
            }
            catch (Exception e)
            {
                return Finish("FAILED：无法清理旧 APK：" + e.Message, reportPath);
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = apkPath,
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
                    + " warnings=" + summary.totalWarnings + " time=" + seconds.ToString("F0") + "s", reportPath);
            }

            long bytes = File.Exists(apkPath) ? new FileInfo(apkPath).Length : 0;
            return Finish("OK apk=" + Path.GetFullPath(apkPath)
                + " size=" + (bytes / 1048576.0).ToString("F1") + "MB"
                + " time=" + seconds.ToString("F0") + "s"
                + " errors=" + summary.totalErrors + " warnings=" + summary.totalWarnings
                + " bundle=" + PlayerSettings.applicationIdentifier
                + " version=" + PlayerSettings.bundleVersion + "(" + PlayerSettings.Android.bundleVersionCode + ")"
                + " offline=" + offlineProfile
                + (withTestBridge ? " testBridge=NB9_TEST_BRIDGE" : ""), reportPath);
        }
        finally
        {
            if (withTestBridge && oldDefines != null)
            {
                try
                {
                    PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, oldDefines);
                    AssetDatabase.Refresh();
                    Debug.Log("[NB9-BUILD] 测试桥宏已恢复原值");
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[NB9-BUILD] 恢复脚本宏失败：" + e.Message);
                }
            }
        }
    }

    /// <summary>R91/R93：调用 tools/prepare_offline_bundle.py 按档位生成（或清空）StreamingAssets/nb9 并刷新资源库。</summary>
    static bool PrepareOfflineBundle(string profile, out string error)
    {
        error = string.Empty;
        try
        {
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string script = Path.Combine(repo, "tools", "prepare_offline_bundle.py");
            if (!File.Exists(script))
            {
                error = "找不到 " + script;
                return false;
            }
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "python",
                Arguments = "\"" + script + "\" --profile " + profile + " --quiet",
                WorkingDirectory = repo,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using (var p = new System.Diagnostics.Process { StartInfo = psi })
            {
                p.Start();
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                if (!p.WaitForExit(240000))
                {
                    try { p.Kill(); } catch { }
                    error = "生成超时（240s）";
                    return false;
                }
                if (p.ExitCode != 0)
                {
                    error = "exit=" + p.ExitCode + " " + (stderr ?? string.Empty).Trim() + " " + (stdout ?? string.Empty).Trim();
                    if (error.Length > 400) error = error.Substring(0, 400);
                    return false;
                }
                Debug.Log("[NB9-BUILD] 离线资源包已处理（profile=" + profile + "）：" + (stdout ?? string.Empty).Trim());
            }
            AssetDatabase.Refresh();
            return true;
        }
        catch (Exception e)
        {
            error = e.Message;
            return false;
        }
    }

    static bool HasDefine(string defines, string symbol)
    {
        if (string.IsNullOrEmpty(defines)) return false;
        string[] parts = defines.Split(';');
        for (int i = 0; i < parts.Length; i++)
            if (string.Equals(parts[i].Trim(), symbol, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    static string Finish(string line, string reportPath)
    {
        string stamped = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + line;
        try
        {
            if (!Directory.Exists(OutputDir)) Directory.CreateDirectory(OutputDir);
            File.WriteAllText(reportPath, stamped + Environment.NewLine);
        }
        catch (Exception)
        {
            // 报告写失败不影响构建结果返回
        }
        Debug.Log("[NB9-BUILD] " + stamped);
        return line;
    }
}
