# NB9 Unity VR 客户端（前端）

运行在 PICO 一体机上的沉浸式虚拟展厅客户端（Unity 2022.1.9f1c1）。与 Python 后端通过 HTTP/JSON 通信，端口 `8000`。

## 环境

- **Unity 2022.1.9f1c1**（见 `ProjectSettings/ProjectVersion.txt`）
- 内嵌包（随仓库提供，无需另装）：
  - `Packages/com.unity.xr.picoxr` — PICO Unity Integration SDK **2.5.3**
  - `Packages/com.unity.pico.livepreview` — PICO Live Preview **1.0.5**
- `Packages/manifest.json`：XR Interaction Toolkit 2.0.0、XR Management 4.2.0、XR Hands 1.1.0、Input System 1.4.4 等（共 45 项依赖）
- XR 配置：`Assets/XR/Loaders`（PXR Loader / PXR PT Loader）、`Assets/XR/Settings`

## 场景

| 场景 | Build 序号 | 说明 |
| --- | --- | --- |
| `Assets/Scenes/LoginScene.unity` | 0 | 中文登录启动页（`LoginScreen` OnGUI 绘制）；验证成功（`AuthClient`）后进入展厅 |
| `Assets/Scenes/SampleScene.unity` | 1 | 宁波博物馆室内漫游原型：第一人称移动、门交互、全景导航 HUD |

Build Settings 顺序已是 `LoginScene` → `SampleScene`，打包 APK 时不要打乱。

## 目录与脚本

```text
UnityVR/
├── Assets/
│   ├── Scenes/         # LoginScene、SampleScene
│   ├── Scripts/
│   │   ├── AuthClient.cs        # 后端地址 baseUrl、注册/登录/会话校验/退出
│   │   ├── Player/              # FirstPersonController、DesktopInputProvider、
│   │   │                        # XrInputProvider、ScriptedInputProvider、PlayerInputRouter
│   │   ├── Interaction/         # IInteractable、DoorInteractor、DoorController
│   │   └── UI/                  # LoginScreen、PanoramaHUD、PreviewHUD
│   ├── Editor/         # 场景搭建脚本：MuseumLoginSetup、MuseumPreplaySetup、
│   │                   # MuseumTourSetup、NbbwgImporter、NbbwgDiagnose
│   ├── Models/ Textures/ Materials/ Resources/ Shaders/
│   ├── XR/             # PICO XR Loaders / Settings
│   └── Generated/      # 自动生成的网格资产（门、导览网格）
├── Packages/           # manifest.json、packages-lock.json、内嵌 PICO 包
└── ProjectSettings/
```

> `Generated/`、`Packages/com.unity.xr.picoxr/` 等由脚本或插件生成/提供，不要手改。
> `Library/`、`Temp/`、`Obj/`、`Logs/`、`UserSettings/`、`*.csproj`、`*.sln` 已被忽略，克隆后由 Unity 自动重建。

## 后端联调

- 后端地址在 `Assets/Scripts/AuthClient.cs` 的 `baseUrl`（默认 `http://127.0.0.1:8000`）。
- PICO 真机：改为电脑局域网 IP（如 `http://192.168.x.x:8000`），设备与电脑在同一 Wi-Fi；`localhost` 在头显里指向设备自身。
- 登录相关接口与统一错误格式见 [docs/API.md](../docs/API.md)。
- 登录成功后的 token 保存在 `PlayerPrefs`，`CheckSession` 用于启动时校验；退出时调用 `Logout` 并清除本地 token。

## 当前限制

- 登录场景与展厅漫游原型已可运行；**射线拾取 + 信息面板、按 `GET /exhibits` 清单动态加载**尚未接入（见 [docs/迭代计划_3周.md](../docs/迭代计划_3周.md) W2）。
- PICO 真机打包与帧率验证尚未完成。
- 桌面环境可用 `DesktopInputProvider` 调试，不依赖头显。
