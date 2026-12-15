using System.IO;
using Museum.Preview;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// ⑦ 搭建 VR 展厅登录启动页（中文登录界面 → 验证成功后进入宁波博物馆漫游场景）。
///
/// 生成 Assets/Scenes/LoginScene.unity：
/// - Login Camera：纯色背景相机 + AudioListener（画面上的一切由 LoginScreen 的 OnGUI 绘制）
/// - _Login_Root：挂 LoginScreen，配置后端地址、登录接口、漫游场景名与演示账号
/// 同时写入 Build Settings：LoginScene(0) → SampleScene(1)。
/// 可重复执行：每次都会重建 LoginScene 并刷新 Build Settings。
/// </summary>
public static class MuseumLoginSetup
{
    public const string LoginScenePath = "Assets/Scenes/LoginScene.unity";
    public const string MuseumScenePath = "Assets/Scenes/SampleScene.unity";
    public const string BackendUrl = "http://127.0.0.1:8000";

    [MenuItem("Tools/宁波博物馆/⑦ 搭建登录启动页（登录后进入展厅）", false, 37)]
    public static void BuildLoginScene()
    {
        if (!File.Exists(MuseumScenePath))
        {
            Debug.LogError("[Login] 找不到漫游场景：" + MuseumScenePath);
            return;
        }
        if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
        {
            AssetDatabase.CreateFolder("Assets", "Scenes");
        }

        // 先保存当前打开的场景，避免切换时丢失修改（不弹交互框）
        EditorSceneManager.SaveOpenScenes();

        // 后端为本地 http 接口（开发/局域网联调），Unity 默认禁止 http 下载，这里显式放行；
        // 正式上线改用 HTTPS 后应把该项改回 NotAllowed。
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 背景相机：没有场景模型，画面由 LoginScreen 的 OnGUI 绘制
        GameObject camGo = new GameObject("Login Camera");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.03f, 0.035f, 1f);
        cam.cullingMask = 0;
        cam.orthographic = true;
        camGo.AddComponent<AudioListener>();

        // 登录界面根节点
        GameObject root = new GameObject("_Login_Root");
        LoginScreen screen = root.AddComponent<LoginScreen>();
        screen.baseUrl = BackendUrl;
        screen.loginPath = "/auth/login";
        screen.requestTimeout = 10f;
        screen.museumSceneName = "SampleScene";
        screen.successDelay = 0.7f;
        screen.demoUsername = "3260443011";
        screen.demoPassword = "lzc";

        bool saved = EditorSceneManager.SaveScene(scene, LoginScenePath);
        AssetDatabase.SaveAssets();

        // 登录页作为首个场景（索引 0），漫游场景作为第二场景（索引 1）
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(LoginScenePath, true),
            new EditorBuildSettingsScene(MuseumScenePath, true)
        };

        Debug.Log("[Login] 登录启动页搭建完成：" + LoginScenePath +
                  "，Build Settings = LoginScene(0) → SampleScene(1)，保存=" + saved);
    }

    [MenuItem("Tools/宁波博物馆/打开登录启动页", false, 38)]
    public static void OpenLoginScene()
    {
        if (!File.Exists(LoginScenePath))
        {
            BuildLoginScene();
            return;
        }
        EditorSceneManager.OpenScene(LoginScenePath, OpenSceneMode.Single);
    }
}
