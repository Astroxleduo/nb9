# UnityVR — NB9 沉浸式虚拟展厅客户端

Unity **2022.3.62f3c1** 工程，目标设备 **PICO Neo 3**，桌面编辑器可用键鼠调试（默认 `DesktopInputProvider`）。当前包含默认 6 厅、动态展厅、特别展、语音导览、运行时 AI 助手、设置页、印章/闯关/搭子/氛围/建筑拆解/声景等功能。

> 2026-12-29 文档基线：后端 `pytest 124 passed`；主展 32 + 扩展 75 = 107 件可加载模型；113 条语音；**PICO 真机与性能复测待设备**；当前工作区没有 `Build/Android/NB9-VR.apk`（`Build/` 被忽略，验收前需重打或确认）。详见 [docs/design/unity-exhibits.md](../docs/design/unity-exhibits.md) 与 [docs/planning/项目现状与后续完善清单.md](../docs/planning/项目现状与后续完善清单.md)。

## 版本与依赖

| 项 | 版本 / 位置 |
| --- | --- |
| Unity Editor | **2022.3.62f3c1**（`ProjectSettings/ProjectVersion.txt`） |
| 渲染管线 | Built-in Render Pipeline |
| glTF 运行时加载 | `com.unity.cloud.gltfast` **6.4.0**（`Packages/manifest.json` + `packages-lock.json`） |
| Draco 解码 | 嵌入式 `com.unity.cloud.draco` 5.2.0（`Packages/com.unity.cloud.draco`，`DRACO_UNITY`） |
| XR 交互 | XR Interaction Toolkit 2.0.0、XR Management 4.2.0、XR Hands 1.1.0、Input System 1.4.4 |
| PICO | `com.unity.xr.picoxr` 2.5.3（内嵌 `Packages/`）、`com.unity.pico.livepreview` 1.0.5 |
| 其它 | Timeline 1.7.1、TextMeshPro 3.0.6、Visual Scripting 1.9.7 等（详见 `Packages/manifest.json`） |
| 编辑器辅助 | `com.coplaydev.unity-mcp`（Git URL v10.3.0）——仅编辑器辅助（本地桥 `http://127.0.0.1:8080/mcp`），不参与 APK 构建 |

## 场景与后端地址

`ProjectSettings/EditorBuildSettings.asset` 只启用 `Assets/Scenes/SampleScene.unity`（index 0）。登录场景与 `/auth/*` 已整体移除，启动即进入展厅；登录与用户系统留到最后阶段。

- 展品、特别展、多展厅/动态展厅、AI 助手、语音导览、设置、印章等均由脚本运行时自动挂载，**通常不需要手改场景 YAML**。
- `SampleScene` 已包含 `_Halls`（静态六厅，含 R80 新增 hall_bronze_ritual 与 3 盏补光灯）、`_HallPartitions`（隔断/门洞/门楣，含二层吉金礼器厅地面嵌线与吊灯）与内部场景生成资产；修改这些请走对应 Editor 菜单并确认保存策略（见 `docs/design/unity-exhibits.md` §18–§20）。
- **后端地址**统一由 `Assets/Scripts/Common/Nb9Backend.cs` 解析，优先级：环境变量 `NB9_BACKEND_URL` → `Application.persistentDataPath/nb9_backend_url.txt` 首行 → `Resources/nb9_backend.json` 的 `base_url` → 默认 `http://127.0.0.1:8000`。`ExhibitManager`、`ExtendedExhibitManager`、`HallManager`、`ExhibitSwapController`、`ExhibitAudioGuide`、`ScreenManager`、`StampServicePanel`、`VisitStampCollector`、`AiProviderConfig` 等均读取 `Nb9Backend.BaseUrl`（不再各自硬编码）。
- 真机切后端地址不需要重打：`adb push nb9_backend_url.txt /sdcard/Android/data/com.DefaultCompany.qmyyz/files/`，或 `adb reverse tcp:8000 tcp:8000`；电脑与头显需同一 Wi-Fi。
- 后端不可达时快速超时（清单请求 6 s、动态厅 8 s 等）并回退本地缓存/内置兜底；旧缓存可能导致只显示部分模型，演示前先启动后端并重新进入 Play。

## 启动与操作

1. Unity Hub → Add → 选择 `UnityVR/`；首次打开重建 `Library/`（较久）。
2. 先启动后端（`http://127.0.0.1:8000`），打开 `Assets/Scenes/SampleScene.unity` 点 Play。
3. 桌面快捷键：`WASD` 移动、`Shift` 快走、`Space` 跳跃、`E/F` 交互、`Esc` 关面板、`H` 显隐界面、`Tab` 光标、`M` 地图、`F1` 观察帮助、`F2` AI 助手、`F3` 设置（12 项）、`F4` 自由换展、`J` 印章/服务/复盘、`K` 闯关、`G` 观展搭子、`O` 情绪氛围、`U` 建筑拆解、`I` 空间音效；`P/R/M` 控制导览。完整键位见 [docs/使用手册.md](../docs/使用手册.md) §3–§4。
4. PICO 真机：菜单 `NB9/PICO/打包 Android APK`（`Nb9AndroidBuild.BuildApk`）；构建前会自动套用 Android 贴图预算（1024）。当前工作区无 APK 产物，需重打并真机验证。

## 主要脚本结构

```text
Assets/Scripts/
├── Common/        # Nb9Backend（统一后端地址）、Nb9Log（Release 下剔除普通日志）
├── Exhibits/      # 展品与展厅核心：
│                  #   ExhibitManager（清单/缓存/分批加载/换展重载/动态展台对象池）
│                  #   ExtendedExhibitManager（特别展独立区 + Draco 回退）
│                  #   HallManager（6 个常设厅 + 动态厅目录、切厅、2.5s 版本探针、清理已删动态厅）
│                  #   DynamicHallBuilder / ExhibitPedestalBuilder / ExhibitPlacementOverride / HallModels / HallCatalog / HallSignage / HallStaticMarker
│                  #   ExhibitStyle / ExhibitSignage / ExhibitInfo / ExhibitInteractor / ExhibitInfoPanel（含结构拆解入口）/ ExhibitInspectController / ExhibitDisassemblyController / ExhibitExplodeMeta
│                  #   ExhibitAudioGuide（113 条离线导览，voiceoverId 覆盖）/ ExhibitLighting / ExhibitWorldUI / ExhibitCache / ExhibitModels / Turntable
│                  #   ExhibitSwapController（F4 自由换展）/ ExhibitTransitionController / ExhibitFocusTransition / ExhibitMaterialTuning
├── AI/            # RuntimeAiManager、AiCloudProvider、MockAiProvider、AiCommandMatcher、AiToolRegistry、AiToolDispatcher、AiAuditLogger、AiVoiceController、SceneStateSerializer、ExhibitGazeAnswer 等
├── Player/        # DesktopInputProvider、XrInputProvider、ScriptedInputProvider、PlayerInputRouter、FirstPersonController、VrPerformance
├── Interaction/   # IInteractable、DoorInteractor、DoorController
├── Museum/        # 内部场景运行时/编辑器辅助（MuseumInteriorRuntimeSetup 等）
├── Architecture/  # 建筑拆解（U）
├── Atmosphere/    # 情绪氛围（O）
├── Audio/         # 空间音效/声景（I）
├── Companion/     # 虚拟观展搭子（G）
├── Quiz/          # 问答闯关（K）
├── Screens/       # 电子屏管理器（配置读取，当前场景无 ScreenAnchor_<id>）
├── Settings/      # 设置页（F3，12 项开关）
├── Stamps/        # 数字印章/服务临展/复盘面板（J）
└── UI/            # PanoramaHUD、PreviewHUD、VrSceneMenu 等
Assets/Resources/Fonts/NB9Sans.ttf              # 思源黑体子集（新增文案需重裁剪，缺字回退系统字体）
Assets/Resources/Shaders/ExhibitOverlayUI.shader # 头显世界 UI 置顶着色器（NB9/OverlayUI）
Assets/Resources/Shaders/ExhibitText3D.shader    # 世界空间 TextMesh 着色器（NB9/Text3D，立体安全）
Assets/Shaders/NbbwgDoubleSided.shader           # 建筑双面着色器（instancing/Multiview）
Assets/XR/XRGeneralSettings.asset                # Android XR 加载器（PXR Loader）
Assets/Editor/                                   # MuseumHallStaticBuilder（⑧ 固化六厅）、MuseumHallPartitionBuilder（⑨ 隔断与门楣）、MuseumInteriorSetup/…、PanelBoardSetup（T15 展板 ⑧）、Nb9AssetBudget、Nb9AndroidBuild、PicoXrSetup、McpBridgeAutoStart 等
```

## 已实现要点与未验证项

- **展品与换展**：`/exhibits`（38 件）+ `/exhibits/extended`（69 件）与主清单分离；主展按 6 批 7/7/6/7/5/6 分批加载，特别展独立 6 批；`F4` 自由换展可换 107 件中任意模型并恢复原展品。
- **多展厅**：6 个默认厅由 `_Halls` 静态节点呈现，`_HallPartitions` 提供隔墙/门洞/门楣与故事牌；支持步行进厅与 AI `switch_hall`（点名/模糊语义/候选追问），`M` 地图与入口导视。
- **动态展厅**：`HallManager` 每 2.5 s 先探 `GET /dynamic-halls/version`，变化才拉全量；`DynamicHallBuilder` 在独立分馆原点（`x=60+14i, y=0.05, z=-40`）生成厅体与展台，`ExhibitPlacementOverride` 应用单展位摆位/台型/配音/故事覆盖，`ExhibitManager` 对象池复用动态展台（单厅上限 12），已删动态厅由 `PruneDynamicStagesAndCaches` 清理。**Play 已验证 7 厅切换、对象池命中与 v2→v3→v2 同步**；PICO 真机未验证。
- **语音导览**：`ExhibitAudioGuide` 支持 113 条离线语音（主展 38 件全覆盖），信息卡/放大观察/世界空间字幕；导览与 AI TTS 单音轨互斥（`IsLoading` 场景待真机复验）。
- **运行时 AI**：17 个白名单工具；云端经后端 `/ai/*` 代理（DeepSeek `deepseek-flash`），失败自动回退 Mock；离线自检 `AiOfflineSelfCheck`（编辑器内）；Unity Play 已验证文本/工具/动态厅上下文，**ASR/TTS/VLM 语音链路与 PICO 真机待验证**。
- **性能准备**：`VrPerformance` 在 Android 启动前套 VR 画质预算；`Nb9AssetBudget` 把 `nbbwg.fbm` 31 张贴图 Android 覆盖到 1024；`Nb9Log.V` 剔除 Release 普通日志；`Assets/Textures/3d66Model-*` 冗余文件已清理（历史记录见 `docs/design/unity-exhibits.md` §21）。
- **未完成/待确认**：PICO Neo 3 真机与 APK 重打、性能/发热复测；T15 展板菜单 ⑧ 是否执行并保存场景；电子屏 `ScreenAnchor_<id>` 与 media；T18 refined 资产是否切换；详见 [docs/planning/项目现状与后续完善清单.md](../docs/planning/项目现状与后续完善清单.md)。

## 相关文档

- [docs/design/unity-exhibits.md](../docs/design/unity-exhibits.md)（§1–§21 展品/特别展/多厅/隔断/打包，§22 动态展厅）
- [docs/design/museum-multihall-partitions.md](../docs/design/museum-multihall-partitions.md)
- [docs/design/ai-instruction-pipeline.md](../docs/design/ai-instruction-pipeline.md)
- [docs/使用手册.md](../docs/使用手册.md)、[docs/架构说明.md](../docs/架构说明.md)