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

`ProjectSettings/EditorBuildSettings.asset` 只启用一个场景：

1. **`Assets/Scenes/SampleScene.unity`**（index 0）：宁波博物馆室内展厅主场景（第一人称控制器、门禁交互、全景 HUD、展厅内的展品承载点等），展品系统与导视牌由脚本运行时自动挂载，**不需要手改场景文件**。

> 登录场景（`LoginScene` / `LoginScreen` / `AuthClient` / `MuseumLoginSetup`）已按要求整体移除，启动即进入展厅；登录与用户系统留到项目最后阶段再实现。

`baseUrl` 默认 `http://127.0.0.1:8000`（见 `ExhibitManager.cs`）；真机演示需改为电脑局域网 IP。

## 主要脚本结构

```text
Assets/Scripts/
├── Exhibits/                      # T6–T8：清单驱动展品系统（详见 docs/unity-exhibits.md）
│   ├── ExhibitModels.cs           # /exhibits 响应 DTO
│   ├── ExhibitCache.cs            # 清单与 glb 本地缓存、版本枚举、旧版回退、跨版本复用
│   ├── ExhibitManager.cs          # 运行时自动创建：拉清单→缓存/下载→glTFast 实例化→展台/倾斜铭牌/聚光灯/转发台/展线吊牌/导览牌
│   ├── ExhibitStyle.cs            # 展陈视觉规范：配色、字体（Resources/Fonts/NB9Sans 子集字体）、铭牌/吊牌通用绘制与文字量测
│   ├── ExhibitSignage.cs          # 五条展线定义、入口导览牌与展线吊牌生成
│   ├── Turntable.cs               # 展品自转（默认 0.8 rpm，仅靠近观察半径内转动）
│   ├── ExhibitInfo.cs             # 展签数据组件（含展品序号/总数、所属展线）
│   ├── ExhibitInteractor.cs       # 射线拾取 + 仅高亮模型 + 交互提示
│   ├── ExhibitInfoPanel.cs        # 信息面板（桌面 OnGUI；头显转发给 ExhibitWorldUI）+ 自动挂载（注入 worldUI / router 引用）
│   ├── ExhibitInspectController.cs# 取出/放大观察模式（平滑移动、遮罩、左右 + 上下旋转、缩放、复位）
│   ├── ExhibitWorldUI.cs          # 头显世界空间 UI：信息卡 / 提示条 / 观察标题与提示（仅 XR 模式懒构建）
│   └── ExhibitLighting.cs         # 灯光调节：环境光（略冷）、大厅灯亮度与暖调着色、相机随动冷白补光、观察时增强补光
├── Player/                        # FirstPersonController、DesktopInputProvider、XrInputProvider、ScriptedInputProvider、PlayerInputRouter（XR 自动检测 + 头部追踪）、VrPerformance（XR 渲染预算）
├── Interaction/                   # IInteractable、DoorInteractor、DoorController
├── AI/                            # T28/F-2 离线 Mock 运行时 AI：RuntimeAiManager / MockAiProvider / AiCommandMatcher / SceneStateSerializer / AiToolRegistry+Dispatcher / AiUiPresenter / AiAuditLogger 等 12 个脚本 + F-3 占位 AiProviderConfig/AiProviderFactory（始终回退 Mock，不接云/无密钥/不发起外部网络请求；见 docs/unity-exhibits.md §14）
└── UI/                            # PanoramaHUD、PreviewHUD、VrSceneMenu（头显场景导览菜单）
Assets/Resources/Fonts/NB9Sans.ttf # 按 content 清单与脚本内汉字裁剪的思源黑体子集（1277 字符 / ~0.39 MB，缺字回退系统字体）
Assets/Resources/Shaders/ExhibitOverlayUI.shader # 头显世界 UI 置顶着色器（NB9/OverlayUI，ZTest Always，SPI/instancing）
Assets/Resources/Shaders/ExhibitText3D.shader    # 世界空间 TextMesh 字体着色器（NB9/Text3D，透明字形 + SPI/instancing）
Assets/Shaders/NbbwgDoubleSided.shader           # 建筑双面 Standard 着色器（+ multi_compile_instancing 适配 Multiview）
Assets/XR/XRGeneralSettings.asset  # Android XR 加载器指派（PXR Loader），由 EditorBuildSettings.m_configObjects 引用
Assets/Editor/                     # 场景搭建脚本：MuseumPreplaySetup / MuseumTourSetup / NbbwgImporter / GltfSpike / PicoXrSetup 等
```

## 展品系统要点

- **运行时自动挂载**：`ExhibitManager`、`ExhibitUIAutoSetup` 等使用 `[RuntimeInitializeOnLoadMethod]`，仅在 `SampleScene` 且存在 `_VR_Player` 时生效；不修改场景序列化内容。
- **五条展线排版（version 6）**：19 件展品按文化脉络排成 5 列（x = -11 / -5.5 / 0 / 5.5 / 11，各 4 或 3 件），z = -47 / -41.5 / -36 / -30.5 四排；第 03 列第三排留空作横向通道。入口左侧立导览牌，各列前上方悬挂展线吊牌（01 越窑青瓷 · 02 唐五代越窑与长沙窑 · 03 河姆渡文化/万工轿 · 04 青铜器/南宋银器 · 05 明清竹刻）。
- **数据来源**：`GET /exhibits`（当前 version 6 / 换展后有效 version 递增）→ 按 `model_url` 从 `/assets/<id>/<id>.glb` 下载或复用缓存；`position/rotation/scale` 以清单为准，`ExhibitManager` 再对小件做最小展示尺寸兜底（`minDisplayExtent`，上限 `maxDisplayBoost`），按模型占地自动算展台半径。
- **展陈呈现**：深色圆柱展台 + 浅色台面边；展品前方 36° 倾斜双色铭牌（中文名 + `序号 · 年代 · 类别`，长名称自动分两行）；每件配一盏暖白聚光灯（`intensity 2.8`、`range 9 m`、`spotAngle 50°`、色 `(1, 0.89, 0.78)`），布置在展台左前上方斜照模型，**同时只点亮离摄像机最近的 3 盏**（`maxActiveSpotlights = 3`，每 0.25 s 重算），**仅最近一盏投 Soft 阴影**（`shadowStrength 0.62`），展台与台面开启投影；另由 `ExhibitLighting` 在相机左上侧挂 1 盏弱冷白随动补光（`0.34`，色 `(0.92, 0.94, 0.97)`，70° / 12 m，无阴影），合计 4 盏实时逐像素灯（匹配 `pixelLightCount = 4`）；环境光调为略冷 `(0.23, 0.245, 0.265)`、`InteriorLights` 8 盏大厅灯 ×0.51 并着色 `(1, 0.90, 0.78)`，放大观察时补光灯 ×2.2（≈0.75）提亮近处模型暗面。
- **本地缓存**：`Application.persistentDataPath/cache/exhibits/v<version>/manifest.json` 与 `models/<id>/<id>.glb`，最多保留 1 个旧版本用于离线回退；换展（如 `focus` 预设）可直接复用其它版本缓存中的同 URL 模型。
- **交互**：桌面鼠标左键 / `E` / `F` 或 XR 扳机对准展品 → 仅展品模型高亮 + 信息面板（序号 / 已看计数）；面板「放大观察」或再次交互键进入取出模式（约 0.42 s 移到眼前观察位、背景遮罩 0.52、暂隐展台铭牌并锁定观察锚点；**左右 + 上下旋转**：桌面鼠标拖动 / `A·D` / `↑↓`，头显右摇杆；**缩放**：滚轮 / `W·S` / 头显左摇杆上下；`E` / 扳机 / `B` / `Esc` 返回），提示条统一为底部居中胶囊（与门禁提示同款）、不再遮住展台铭牌；桌面信息卡按网格排布（顶行 eyebrow + 右上关闭按钮 / 标题 / meta / 分隔线 / 简介标签与正文 / 分隔线 / 提示 / 底部整宽琥珀主按钮），观察界面为顶部胶囊标题 + 右上「返回」+ 底部胶囊提示 + 上下暗带。
- **头显端（XR）**：`PlayerInputRouter` 检测到头显（`XRSettings.isDeviceActive`）自动切 XR 模式并给主相机加 `TrackedPoseDriver`（仅旋转追踪）。手柄按键全部独立映射（`XrInputProvider` + `VrSceneMenu`）：
  - **左摇杆** 移动（方向跟随头部水平朝向，XR 起步 `xrAcceleration 12` / 松杆 `xrDeceleration 16 m/s²` 柔和加减速，桌面仍 30）/ 观察缩放 / 菜单上下选择；**右摇杆** 漫游 30° 分段转向（回中后才能再转）/ 观察左右 + 上下旋转；
  - **扳机** 交互（开信息卡 / 进观察 / 开关门 / 菜单确认传送）、观察中返回；**A/X** 漫游跳跃（信息卡打开时不跳）、信息卡确认进入观察、观察中复位、菜单确认传送；**B/Y** 关闭信息卡、观察返回、**漫游无界面时重置视角**（`FirstPersonController.RecenterView()` 使相机回正到出生点 / 最近传送落点朝向，toast「视角已回正」）、关闭菜单；
  - **菜单键 ≡** 打开 / 关闭**暂停 / 场景导览菜单**（菜单期间冻结移动、展品拾取与门禁，相当于暂停 + 传送）；**L3** 快走锁定 / 观察快速缩放档位 / 菜单定位当前；**R3** 漫游返回上一传送点 / 观察自动旋转开/关；**握持键 Grip** 按住快走加速 / 观察精细控制（0.35×）。
  - `ExhibitWorldUI` 用世界空间 Canvas + `NB9/OverlayUI` 置顶着色器显示信息卡、提示条（「扳机  查看 · 展品名」，相机前 1.05 m / 下方 0.40 m）、放大观察标题（上方 0.33 m）与操作条（下方 0.33 m）、`SceneMenuCanvas` 导览菜单与 `ToastCanvas` 短提示；`ExhibitInfoPanel / ExhibitInteractor / ExhibitInspectController` 在 XR 下跳过 OnGUI；`PanoramaHUD` 在 XR 下停用桌面 Update/OnGUI，仅提供传送 API。Android 打包前在非 Play 状态执行菜单 `NB9/PICO/配置 Android XR 加载器`（`PicoXrSetup.cs`，生成 `Assets/XR/XRGeneralSettings.asset` 并指派 PXR Loader）。
- **Neo3 适配与性能优化**：立体渲染 `PXR Settings.asset` 改为 **Multiview（单通道实例化）**，`NB9/OverlayUI`、`NB9/Text3D`、`Nbbwg/DoubleSided` 均支持 SPI；进入 XR 时 `VrPerformance` 自动应用头显预算（阴影距离 14 m / 1 级联 / Medium、关闭实时反射探针 / 软粒子、关闭相机 HDR、保留 4 像素光与 2× MSAA、XR 遮挡网格、Android 真机 PICO FFR Low）；拾取节流（`ExhibitInteractor` 0.07 s、`DoorInteractor` 0.08 s、门控注册表 3 s 且只查 `DoorController`）、候选缓存、UI 只在文字变化时写 `Text`。铭牌/吊牌/导览牌全部为世界空间 `TextMesh`（`NB9/Text3D`，头显内可见可读，入口导览牌 1.92×1.44 m，底部两行操作提示），像素光总数限 4 盏（3 聚光 + 1 补光），实时阴影只由最近一盏聚光灯对展台 / 台面投射（Soft，铭牌与导视不投影），全部不带碰撞体，转发台只在 9 m 内转动。详细按键表 / 性能表 / 验证记录与真机待确认项见 [docs/unity-exhibits.md](../docs/unity-exhibits.md) §6.6。
- 详细说明、实测记录、踩坑与截图：[docs/unity-exhibits.md](../docs/unity-exhibits.md)。

## 联调方法

1. 启动后端：`cd backend && .venv\Scripts\python.exe -m uvicorn app.main:app --host 127.0.0.1 --port 8000`；
2. 用 Unity 2022.3.62f3c1 打开本目录，直接运行 `SampleScene`（启动即进厅，无需登录）；
3. Console 过滤 `[Exhibit]` 可看到清单版本、下载/缓存命中/跨版本复用、实例化数量及 `成功=19 失败=0` 总结，以及 `导视牌已生成：导览牌 1 块 + 展线吊牌 5 块`；
4. 编辑器内使用 `NB9` 菜单或 Unity MCP（`http://127.0.0.1:8080`，`Assets/Editor/McpBridgeAutoStart.cs` 自动起桥）进行自动化验证；glTF 单独验证可用 `NB9/glTF Spike/` 菜单。
5. XR 模拟验证（无需头显）：脚本把 `PlayerInputRouter.overrideInput` 设为 `ScriptedInputProvider` 并置 `mode = InputMode.XR`，即可走头显分支（世界空间 UI、分段转向、菜单、双摇杆旋转缩放、握持精细、L3/R3、A 复位、B 返回等全部按键）；逐帧手工调用组件 `Update` 做单帧脉冲可避免脚本输入常亮；`ScriptedInputProvider` 含 `PressBack / PressMenu / PressLeftStickClick / PressRightStickClick`。真实头显上 `autoDetectXr` 会自动切换，无需手动改。
6. PICO 打包：菜单 `NB9/PICO/打包 Android APK`（`Assets/Editor/Nb9AndroidBuild.cs`）会统一设置 IL2CPP / ARM64 / OpenGLES3 / minSdk 29、注册 `Unity.XR.PXR.Settings`，输出 `Build/Android/NB9-VR.apk`（结果写入 `Build/Android/last-build.txt`）。Unity 的 Android 构建工具不支持含中文的工程路径，打包前需把工程放到纯英文路径（如 `D:\UnityProject\nb9`）；命令行等价写法 `Unity.exe -batchmode -quit -projectPath <英文路径> -executeMethod Nb9AndroidBuild.BuildApk`。真机联网查看全部展品前，把 `ExhibitManager.baseUrl` 改成电脑局域网 IP。

## 当前限制

- PICO 真机打包与测试、真机帧率 / 发热尚未验证；全键位映射、分段转向、暂停 / 导览菜单、视角回正、舒适加减速、L3/R3、观察辅助与 `VrPerformance` 渲染预算均已在编辑器内用 `ScriptedInputProvider` 模拟验证；真机待确认：`menuButton` 是否被系统占用（现为暂停 / 导览菜单唯一入口，若被占用需改绑）、L3/R3 是否上报 `primary2DAxisClick`、A/X 与 B/Y 键值、`RecenterView` 读取的相机本地追踪偏航与 PICO 头部追踪是否一致、Multiview 下 glTFast / 建筑 / 自定义 UI 与文字着色器的双眼正确性、FFR 档位与 72/90 Hz 刷新率、`occlusionMesh` 是否生效、控制器 `rayOrigin` 实际指向。
- 头显端世界空间 UI 为标题 / 提示条 / 导览菜单 / toast，不支持手部射线点击按钮（操作靠扳机 / A / B / 摇杆 / L3 / R3 / 握持）；桌面端仍为 OnGUI 面板与提示。头部追踪只做旋转，眼高固定 1.6 m，未接入 6DoF 位移与手部模型。
- 可拆解动画（T12）正式形态为 **Unity 实时拆解**，尚未接入；12 块展板（`/panels`）文案已就绪，展板贴图与场景摆位（T15 剩余项）待做。
- 展厅场景的布局/光照/材质美化（T9）与后续模型精修（T18）见本地 `RSI/后续制作计划.md`。
- 清单 `subtitle` 等标注为「五条展线」的排版约定写在 `ExhibitSignage.Lanes`，若大幅调整展品列位需同步修改该映射；新增中文文案后需重跑字体子集脚本，否则缺字会回退系统字体。
