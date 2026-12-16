# UnityVR — NB9 沉浸式虚拟展厅客户端

Unity **2022.3.62f3c1** 工程，目标设备 **PICO Neo3**，桌面编辑器可用键鼠调试（默认走 `DesktopInputProvider`）。

## 版本与依赖

| 项 | 版本 / 位置 |
| --- | --- |
| Unity Editor | **2022.3.62f3c1**（`ProjectSettings/ProjectVersion.txt`） |
| 渲染管线 | Built-in Render Pipeline |
| glTF 运行时加载 | `com.unity.cloud.gltfast` **6.0.1**（`Packages/manifest.json` + `packages-lock.json`） |
| XR 交互 | XR Interaction Toolkit **2.0.0**、XR Management 4.2.0、XR Hands 1.1.0、Input System 1.4.4 |
| PICO | `com.unity.xr.picoxr` **2.5.3**（内嵌 `Packages/`）、`com.unity.pico.livepreview` 1.0.5 |
| 其它 | Timeline 1.7.1、TextMeshPro 3.0.6、Visual Scripting 1.9.7 等（详见 `Packages/manifest.json`） |
| 编辑器辅助 | `com.coplaydev.unity-mcp`（Git URL v10.3.0）——仅编辑器辅助，不参与 APK 构建 |

## 场景与启动顺序

`ProjectSettings/EditorBuildSettings.asset` 配置的启动顺序：

1. **`Assets/Scenes/LoginScene.unity`**（index 0）：登录/注册启动页，`LoginScreen.cs` 调用 `AuthClient.cs`（`POST /auth/login`、`/auth/register`、`/auth/me`），令牌存 `PlayerPrefs`，成功后加载第 1 个场景并挂 `AuthGate`；
2. **`Assets/Scenes/SampleScene.unity`**（index 1）：展厅漫游主场景（第一人称控制器、门禁交互、全景/预览 HUD、展示台等），展品系统由脚本运行时自动挂载，**不需要手改场景文件**。

`baseUrl` 默认 `http://127.0.0.1:8000`（见 `AuthClient.cs`、`ExhibitManager.cs`）；真机演示需改为电脑局域网 IP。

## 主要脚本结构

```text
Assets/Scripts/
├── AuthClient.cs                  # 登录/注册/校验/退出 + JSON/错误解析 + PlayerPrefs 令牌
├── Exhibits/                      # T6–T8：清单驱动展品系统（详见 docs/unity-exhibits.md）
│   ├── ExhibitModels.cs           # /exhibits 响应 DTO
│   ├── ExhibitCache.cs            # 清单与 glb 本地缓存、版本枚举、旧版回退、跨版本复用
│   ├── ExhibitManager.cs          # 运行时自动创建：拉清单→缓存/下载→glTFast 实例化→展台/铭牌/转台/Collider
│   ├── Turntable.cs               # 展品自转（默认 1 rpm）
│   ├── ExhibitInfo.cs             # 展签数据组件
│   ├── ExhibitInteractor.cs       # 射线拾取 + 高亮 + 选中事件
│   ├── ExhibitInfoPanel.cs        # OnGUI 信息面板 + 放大观察按钮 + 自动挂载
│   └── ExhibitInspectController.cs# 取出/放大观察模式（平滑移动、遮罩、旋转缩放、复位）
├── Player/                        # FirstPersonController、DesktopInputProvider、XrInputProvider、ScriptedInputProvider、PlayerInputRouter
├── Interaction/                   # IInteractable、DoorInteractor、DoorController
└── UI/                            # LoginScreen、PanoramaHUD、PreviewHUD（OnGUI + 微软雅黑）
Assets/Editor/                     # 场景搭建脚本：MuseumLoginSetup / MuseumPreplaySetup / MuseumTourSetup / NbbwgImporter / GltfSpike 等
```

## 展品系统要点

- **运行时自动挂载**：`ExhibitManager`、`ExhibitUIAutoSetup` 等使用 `[RuntimeInitializeOnLoadMethod]`，仅在 `SampleScene` 且存在 `_VR_Player` 时生效；不修改场景序列化内容。
- **数据来源**：`GET /exhibits`（version 5 / 换展后有效 version 递增）→ 按 `model_url` 从 `/assets/<id>/<id>.glb` 下载或复用缓存；`position/rotation/scale` 以清单为准。
- **本地缓存**：`Application.persistentDataPath/cache/exhibits/v<version>/manifest.json` 与 `models/<id>/<id>.glb`，最多保留 1 个旧版本用于离线回退；换展（如 `focus` 预设）可直接复用其它版本缓存中的同 URL 模型。
- **交互**：桌面鼠标左键 / `E` / `F` 或 XR 扳机对准展品 → 高亮 + 信息面板；面板「放大观察」或再次交互键进入取出模式（约 0.42 s 移到眼前观察位、背景遮罩、拖动/摇杆旋转、滚轮/`W/S` 缩放；`E`/扳机/`B`/`Esc` 返回）。
- 详细说明、实测记录、踩坑与截图：[docs/unity-exhibits.md](../docs/unity-exhibits.md)。

## 联调方法

1. 启动后端：`cd backend && .venv\Scripts\python.exe -m uvicorn app.main:app --host 127.0.0.1 --port 8000`；
2. 用 Unity 2022.3.62f3c1 打开本目录，运行 `LoginScene`（或在已登录状态下直接运行 `SampleScene`）；
3. Console 过滤 `[Exhibit]` 可看到清单版本、下载/缓存命中/跨版本复用、实例化数量及 `成功=19 失败=0` 总结；
4. 编辑器内使用 `NB9` 菜单或 Unity MCP（`http://127.0.0.1:8080`，`Assets/Editor/McpBridgeAutoStart.cs` 自动起桥）进行自动化验证；glTF 单独验证可用 `NB9/glTF Spike/` 菜单。

## 当前限制

- 按用户要求，PICO 真机打包与测试、性能优化/资产轻量化不在当前计划内；XR 输入代码已接 `IPlayerInput.Move` / 扳机等，但头显路径未做真机验证。
- `ExhibitInfoPanel` / 放大观察的提示与遮罩为 OnGUI（桌面/编辑器可见，VR 头显内不显示；头显内目前可见世界空间铭牌与高亮）。
- 可拆解动画视频（T12）尚未在 Unity 中接入；12 块展板（`/panels`）文案已就绪，展板贴图与场景摆位（T15 剩余项）待做。
- 展厅场景的布局/光照/材质美化（T9）与后续模型精修（T18）见 [docs/后续制作计划.md](../docs/后续制作计划.md)。