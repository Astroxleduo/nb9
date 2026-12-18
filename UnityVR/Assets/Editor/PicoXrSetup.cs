using UnityEditor;
using UnityEngine;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine.XR.Management;
using Unity.XR.PXR;

/// <summary>
/// PICO / Android XR 构建配置辅助：项目同步后如果丢失了 XR Plug-in Management 的 Android 配置，
/// 头显里会以平面窗口启动（没有立体渲染与头部追踪）。执行菜单 NB9/PICO/配置 Android XR 加载器
/// 会创建 Assets/XR/XRGeneralSettings.asset（若不存在），为 Android 目标启用 PXR Loader。
/// 真机验证前请在 Build Settings 切到 Android 后执行一次并提交生成的资产。
/// </summary>
public static class PicoXrSetup
{
    public const string PicoLoaderType = "Unity.XR.PXR.PXR_Loader";
    public const string GeneralSettingsAssetPath = "Assets/XR/XRGeneralSettings.asset";
    // PXR 清单后处理（PXR_BuildProcessor.PXR_Manifest）用这个 key 读取 PXR_Settings；
    // 未注册时 GetSettings() 返回 null，AndroidManifest 会漏写 pvr.app.type / rendering_mode 等 VR 标记。
    public const string PxrSettingsAssetPath = "Assets/XR/Settings/PXR Settings.asset";
    public const string PxrSettingsConfigKey = "Unity.XR.PXR.Settings";

    [MenuItem("NB9/PICO/配置 Android XR 加载器")]
    public static void EnsureAndroidXrConfigured()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[PICO] 请在退出 Play 模式后再配置 XR 加载器");
            return;
        }

        AssetDatabase.Refresh();

        XRGeneralSettingsPerBuildTarget perTarget = null;
        EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out perTarget);
        if (perTarget == null)
        {
            perTarget = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(GeneralSettingsAssetPath);
            if (perTarget == null)
            {
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, GeneralSettingsAssetPath);
            }
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
        }

        if (!perTarget.HasSettingsForBuildTarget(BuildTargetGroup.Android))
            perTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);
        if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))
            perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);

        XRGeneralSettings general = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
        general.InitManagerOnStart = true;
        XRManagerSettings manager = perTarget.ManagerSettingsForBuildTarget(BuildTargetGroup.Android);

        bool assigned = XRPackageMetadataStore.IsLoaderAssigned(PicoLoaderType, BuildTargetGroup.Android);
        if (!assigned)
            assigned = XRPackageMetadataStore.AssignLoader(manager, PicoLoaderType, BuildTargetGroup.Android);

        EditorUtility.SetDirty(perTarget);
        EditorUtility.SetDirty(general);
        if (manager != null) EditorUtility.SetDirty(manager);

        PXR_Settings pxrSettings = AssetDatabase.LoadAssetAtPath<PXR_Settings>(PxrSettingsAssetPath);
        if (pxrSettings != null)
            EditorBuildSettings.AddConfigObject(PxrSettingsConfigKey, pxrSettings, true);
        else
            Debug.LogWarning("[PICO] 未找到 " + PxrSettingsAssetPath + "，APK 的 AndroidManifest 将缺少 VR 标记");

        AssetDatabase.SaveAssets();

        Debug.Log("[PICO] Android XR 加载器 assigned=" + assigned + "，InitManagerOnStart=" + general.InitManagerOnStart
            + "，PXR Settings=" + (pxrSettings != null) + "，资产：" + GeneralSettingsAssetPath);
    }
}
