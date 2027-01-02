# NB9 · 宁波博物馆 VR 沉浸式虚拟展厅 —— 系统设计文档

> 课程：《元宇宙技术基础》期末课程设计　｜　团队：4 人小组　｜　文档日期：2027-01-02
> 代码仓库：`github.com/Astroxleduo/nb9`　｜　主要开发分支：`feat/r89-batch-swap`　｜　最新 Release：`v1.0`
> 配套文档：[README](../README.md)、[架构说明](架构说明.md)、[API](API.md)、[使用手册](使用手册.md)、[新成员上手](新成员上手.md)、[R100 验收报告](planning/PICO全功能问题修复与拆解性能优化_2027-01-02_R100.md)、[R101 报告](planning/PICO铭牌排版修复与遗留复核_2027-01-02_R101.md)、[R102 报告](planning/PICO自选批量换展修复与AI整批口令容错_2027-01-02_R102.md)

---

## 1. 项目概述

### 1.1 项目背景

本项目以**宁波博物馆**为原型，构建面向 PICO 一体机的「沉浸式虚拟展厅」：观众戴上头显（或在桌面端）即可在馆内自由漫游，近距离查看展品、收听语音导览、查看结构拆解、自由换展、与 AI 语音助手对话并完成问答闯关与印章收集；布展方可通过后端后台在不重打 APK 的前提下调整常设厅内容、组合并生成动态主题展厅。

展品均为**教学示意性复刻**，非馆藏扫描件、非官方 1:1 复原；5 件推测复原兽首标注「推测复原，非文物实测」。项目为课程设计作品，与宁波博物馆官方无关。

### 1.2 建设目标

1. **可走可看**：还原博物馆主要空间（入口门厅、一层四纵厅、共享廊道、大楼梯、二层两厅、北馆中庭/四亭），支持 VR 漫游与 21 个热点传送。
2. **内容驱动、热更新**：展品清单、换展预设、常设厅、动态厅均来自后端 JSON；改配置后前端与 Unity 自动同步，不重新打包 APK。
3. **多展厅与动态布展**：6 个常设厅 + 6 个示例动态厅（上限 8 厅、单厅 12 件）；后台支持模板成厅、单展位摆位/换配音、AI 策展草案、导入导出。
4. **VR 原生体验**：PICO 手柄键位、左右长按轮盘、世界空间 UI、远距文字可读性、6 页键位教程、离线资源包。
5. **可演示、可验收、可发布**：每轮真机走查留痕（报告 + 配图 + 游玩流程），形成 GitHub Release 资产（正式 APK + 测试桥 APK + 可选离线扩展包）。

### 1.3 成果基线（截至 2027-01-02）

| 指标 | 当前基线 |
| --- | --- |
| 主展品 | **38 件**（宁波 20 + 圆明园兽首 12 + 吉金礼器 6）+ 12 块展板（`exhibits.json` v11） |
| 扩展/特别展 | **69 件**活跃（开放许可 12 + 阶段 G 47 + 任务池第 15 项 8 + 2026 新作 2），另有课程早期 6 件归档 |
| 可加载模型总数 | **107 件**（主展 38 + 扩展 69） |
| 离线语音导览 | **113 条**（38 主展详版 + 75 扩展/归档简版），主展 38 件全覆盖 |
| 展厅 | **6 个常设厅 + 6 个动态厅**（共 12 厅）；常设厅：河姆渡·民俗 4 / 越窑青瓷 8 / 青铜银器 4 / 明清竹刻 4 / 圆明园兽首 12 / 吉金礼器 6 |
| 换展预设 | **14 套**（`all`/`focus`/`bronze`/`celadon`/`silver`/`folk`/`zodiac` 等 + 4 套特别展主题） |
| 实时结构拆解 | **11 件**（Unity 实时驱动 + 网页端复用同一 meta） |
| 快捷功能 | **14 项**，38 枚可收集印章 |
| AI 能力 | 本地离线 Mock（161 项自检）+ DeepSeek 云代理（deepseek-flash）、18 个白名单工具、预算熔断与降级 |
| 后端测试 | `pytest` **122 passed**（排除既有脏 `tests/test_screens.py`） |
| 发布版本 | `v0.2`–`v1.0` 共 13 个 tag；最新 `v1.0`（正式包 `NB9-VR-v1.0.apk` 147.9 MiB + 测试桥包 `NB9-VR-TestBridge-v1.0.apk` 86.4 MiB + 可选扩展包 `NB9-OfflineExtended-v1.0.zip` 191.2 MiB，Android `1.0.0(100)`） |
| 代码规模 | 约 957 次提交、Git LFS 管理二进制资产；`v1.0` 正式版已发布（自评约 84/100，R103 二层过曝已真机复验） |

### 1.4 功能范围

- **必做（已实现）**：馆内漫游与传送、展品加载与信息卡、语音导览、自由换展（整批/单件/自选多件）、多展厅与动态展厅、结构拆解、AI 语音助手、问答闯关、印章、新手教程、电子屏视频、电子屏实时同步、离线资源包、网页图鉴与管理后台。
- **可选/增强（已实现）**：蓝图/动态厅后台、AI 策展草案、口播稿、地图/小地图与导览同步、VR 键位自定义与键位教程、自动巡馆、钢琴岛、北馆展亭、远距文字抗缩、性能降载（拆解灯光组关闭）。
- **明确不做/暂缓**：登录与用户账号系统（仅动态厅可选写令牌）、动态厅口播稿 TTS 播放、并发版本锁/审计日志、动态厅 3D 预览、新增文物建模（按用户要求暂停）。

---

## 2. 需求分析

### 2.1 功能需求

| 编号 | 需求 | 验收要点 |
| --- | --- | --- |
| F-01 | 空间漫游 | 第一人称移动/转向/冲刺/舒适模式；PICO 摇杆移动与左右转盘；21 热点传送与自动巡馆 |
| F-02 | 展品浏览 | 38 主展加载、信息卡、放大观察、铭牌/导览牌、最近展品聚光、远距文字清晰 |
| F-03 | 语音导览 | 113 条离线 MP3 播放、字幕、进度、主展全覆盖 |
| F-04 | 自由换展 | 14 套整批预设、单件替换/恢复、自选多件批量（≤12 件）、静态/动态厅一致；AI 口令触发整批 |
| F-05 | 多展厅 | 6 常设厅（主题/故事/隔断/本章问题）+ 6 动态厅；动态厅后台可增删改、导出导入、热同步 |
| F-06 | 结构拆解 | 11 件实时拆解，播放/暂停/拖动/缩放/复位/高亮/标注，B 键退出，PICO 可用帧率 |
| F-07 | AI 助手 | 文本/语音提问、展品问答、上下文、工具调用（传送/换展/换厅）、离线 Mock 降级、现代深色 UI |
| F-08 | 互动与激励 | 8 题问答闯关、38 枚印章、成就/统计/便签、情绪氛围与音乐 |
| F-09 | 引导与帮助 | 6 页新手教程、6 页键位教程、键位设置、信息提示 |
| F-10 | 电子屏 | 7 块屏：6 块 12 秒循环视频 + 1 块实时光学镜像；入口主屏正常播放 |
| F-11 | 离线能力 | 正式包内置 core 离线包（主展 38 + 语音 113 + 印章目录）；扩展包可选安装；断网仍可演示 |
| F-12 | 网页端 | 107 件模型图鉴、11 件网页拆解、113 条语音、后台动态布展管理 |

### 2.2 非功能需求

| 类别 | 要求 / 现状 |
| --- | --- |
| 性能 | PICO Neo 3 目标 ≥ 30 FPS：正常展厅 40–70 FPS；吉金礼器厅热机约 25 FPS、拆解态 45–49 FPS（热降频为已知限制） |
| 显示与可读 | 2K 级渲染、VR 远距文字 `NB9/Text3D` 字形加粗抗缩；蓝灰材质修复后全部 21 站巡馆彩色；二层平台压曝 R103 修复已真机复验（v1.0 测试桥包，顶棚恢复暖灰纹理） |
| 可靠性 | 单场景运行时自动挂载；换展/拆解失败有提示与回退；离线回退本地缓存/内置包；拆解异常可 B 键退出 |
| 可维护性 | 文件驱动无数据库；文档一致性脚本；pytest；统一日志 `Nb9Log`；功能分模块脚本 `Assets/Scripts` |
| 兼容性 | Unity 2022.3.62f3c1、Android minSdk 29 / ARM64 / IL2CPP / OpenGLES3、PICO Neo 3（设备 `PA7N10MGG5051162W`） |
| 安全与隐私 | AI 密钥仅服务端 `.env`；动态厅写接口可选 Token；资源接口白名单后缀 + 防目录穿越；仓库 LFS 与忽略规则 |

### 2.3 约束与边界

- 教学示意复刻，不宣称文物真实性；推测复原兽首必须标注。
- 不删除模型、不为性能减面、不覆盖原资产；新版本另存。
- 后端无数据库、无登录；动态厅默认配置保持 6 厅示例，演示后需还原。
- 二进制走 Git LFS；阶段 G 49 件与任务 15 模型由兄弟仓 `nb9-assets-annex` 分发，不入主仓历史。
- 正式包与测试桥包分离：正式包 `NB9_TEST_BRIDGE` 宏关闭且内置 `core` 离线包；测试桥包含调试桥且 `none` 档不内置离线包。

---

## 3. 系统总体设计

### 3.1 系统架构

```text
                      ┌─────────────────────────────────────────────────────┐
                      │        内容与资产源（文件驱动，无数据库）              │
                      │ backend/content/*.json（exhibits v11 / presets 14 /  │
                      │ halls 6 / dynamic_halls 6 / templates 5 / screens 7）│
                      │ assets/models/<id>/<id>.glb + *_explode.glb + meta    │
                      │ docs/audio/*.mp3 + docs/audio-scripts.json           │
                      └───────────────┬─────────────────────────────────────┘
                                      │ 读取 / 写入 active_exhibition.json
         ┌────────────────────────────┼─────────────────────────────┐
         ▼                            ▼                             ▼
 ┌──────────────────┐      ┌──────────────────────┐      ┌────────────────────┐
 │ FastAPI 后端      │◄────►│ Unity VR 客户端       │      │ 网页展示 / 管理后台  │
 │ :8000             │ HTTP │ Unity 2022.3.62f3c1  │      │ exhibit-preview-v2 │
 │ 清单/换展/多厅/    │ JSON │ glTFast 6.4 / Draco  │      │ admin/dynamic-halls│
 │ 动态厅/AI 代理/    │ +glb │ PICO SDK / XRI 2.0   │      │ Three.js + 原生JS   │
 │ 语音/电子屏/资源    │      │ SampleScene 单场景    │      └─────────┬──────────┘
 └────────┬─────────┘      └──────────┬───────────┘                │
          │ 运行态 data/               │ 缓存 persistentDataPath    │ fetch JSON/glb
          ▼                           ▼                             ▼
 backend/data/            cache/exhibits | extended | offline      assets/models
 (不入库)                  StreamingAssets/Offline(内置包)
```

### 3.2 技术选型

| 层 | 技术 | 版本/说明 | 选型理由 |
| --- | --- | --- | --- |
| VR 客户端 | Unity | 2022.3.62f3c1（LTS） | 稳定 XR 工具链与 PICO 插件兼容 |
| XR | PICO SDK / Unity XR Management / XRI / Input System | XRI 2.0.0、Input System 1.4.4、XR Management 4.2.0 | 手柄输入统一映射、PICO Loader |
| 模型加载 | glTFast + 嵌入式 Draco | glTFast 6.4.0、Draco 5.2.0 | GLB 运行时按需下载与解码，Draco 压缩模型可用 |
| UI | UGUI/IMGUI + 世界空间 TextMesh/自定义 `NB9/Text3D` | 自研深蓝+暖金面板 | 桌面与 XR 共用逻辑，远距可读 |
| 后端 | Python + FastAPI + Uvicorn + Pydantic | Python 3.13、FastAPI ≥0.110 | 轻量 JSON API、自动 Swagger、类型校验 |
| 数据存储 | JSON 文件 + 本地运行态 data/ | 无数据库 | 课程演示易部署、改清单即生效 |
| AI | DeepSeek（经后端代理）+ 本地 Mock | 模型 deepseek-flash | 密钥不外泄、离线可降级 |
| 网页 | Three.js + GLTFLoader + 原生 JS | Three.js r128 | 轻量图鉴与后台单文件页 |
| 资产 | Blender 脚本化建模/渲染 | Blender 5.3 | 可复现生成 GLB、拆解 meta、三视图 |
| 部署/运维 | Docker Compose + GitHub Actions + GitHub Releases + Git LFS | Python 3.13-slim；CI pytest+docker build | 一键启动与可追溯发布 |

### 3.3 目录结构

```text
nb9/
├── UnityVR/                  # Unity 工程：Assets/Scripts（Exhibits/AI/Player/UI/Museum/Screens/Debug…）、Assets/Editor、Assets/Models、Assets/Resources、SampleScene.unity
├── backend/                  # FastAPI：app/（main/exhibits/halls/dynamic_halls/ai/notes/stats/config…）、content/、tests/、data/（运行态）、static/
├── assets/models/            # 主展/扩展/拆解 GLB、封面、extended_index.json、Blender 构建脚本
├── docs/                     # 架构/API/使用手册/设计/走查报告/发布说明/图片/音频/媒体/校验脚本/网页图鉴
├── tools/                    # 离线包构建/安装、展板贴图生成、校验等可复现脚本
├── .github/workflows/        # backend.yml：pytest + docker build
├── docker-compose.yml / backend/Dockerfile
├── README.md / AGENTS.md / CONTRIBUTING.md
└── RSI/                      # 本地自动化/截图/构建日志（被 .gitignore 忽略）
```

### 3.4 运行时数据流

1. **启动**：Unity 进入 `SampleScene`，各系统通过 `RuntimeInitializeOnLoadMethod` 自动挂载；`Nb9Backend` 解析后端地址。
2. **主展加载**：`ExhibitManager` 拉 `/exhibits`（ETag 缓存）→ 按距离分批（每批 3 件，驻留 ≤2 批）下载 GLB → glTFast 解析 → 归一化上台 → 铭牌/信息/聚光。
3. **离线包**：正式包内置 `StreamingAssets/Offline/core`（主展 38 + 语音 113 + 印章目录），启动时优先解包到 `persistentDataPath/cache/exhibits/v11|audio|stamps`；扩展包解压到 `persistentDataPath/offline_ext/nb9/` 后加载特别展。
4. **换展**：面板/IR 或 AI 调用 `POST /exhibitions/switch`（预设或自选 ids）→ 后端写 `active_exhibition.json`（revision+1）→ Unity `ExhibitSwapController` 轮询/下载新模型并替换展台，或整批预设重载。
5. **展厅切换**：`HallManager` 拉 `/halls` 与 `/dynamic-halls/version`（2.5 s 探针）→ 版本变化再拉 `/dynamic-halls` → `DynamicHallBuilder` 在分馆原点生成/更新动态厅。
6. **AI**：`RuntimeAiManager` 本地意图/Mock 优先，云端经后端 `/ai/chat` 代理（预算/限流/降级），工具调用回传 Unity 执行（传送、换展、换厅等）。
7. **互动**：盖章/便签/统计写入 `/ai/stamps*`、`/ai/notes*`、`/ai/stats`（后端本机 JSON 持久化，离线时使用内置印章目录/本地缓存）。

---

## 4. 模块设计

### 4.1 后端（FastAPI，`backend/app/`）

| 模块 | 职责 |
| --- | --- |
| `main.py` | 应用装配、CORS、统一 `{code,message}` 错误、`/ping`、`/docs` 重定向、静态后台页挂载 |
| `exhibits.py` | 清单加载与校验（mtime 缓存）、ETag/304、换展状态机、预设/批次/展板/电子屏/语音目录、`/assets/{path}`（Range/HEAD/目录穿越防护）、`/ai/notes*` `/ai/stamps*` `/ai/stats` `/service/info` |
| `halls.py` / `dynamic_halls.py` / `admin.py` | 6 常设厅目录与故事；动态厅 CRUD/版本递增/模板/导出导入/批量补全/AI 草案/口播稿/单展位 PATCH；可选写令牌；单文件后台页 |
| `ai.py` / `knowledge.py` | DeepSeek 代理（`/ai/chat`、`/ai/asr`、`/ai/tts`、`/ai/vision`、`/ai/knowledge`）、预算熔断、失败降级、本地知识检索、18 个白名单工具 |
| `notes.py` / `stats.py` / `service_info.py` | 便签/复盘、只读统计、5 条核实服务信息 |
| `config.py` | 环境变量覆盖路径：`NB9_CONTENT_FILE`、`NB9_PRESETS_FILE`、`NB9_BATCHES_FILE`、`NB9_SCREENS_FILE`、`NB9_ACTIVE_STATE_FILE`、`NB9_ASSET_ROOT`、`NB9_EXTENDED_INDEX_FILE`、`NB9_AUDIO_DIR`、`NB9_AUDIO_SCRIPTS_FILE`、`NB9_DYNAMIC_HALLS_FILE`、`NB9_DYNAMIC_HALLS_TOKEN` |

**设计要点**：文件驱动、无数据库；清单/预设/大厅 `version` 与换展 `revision` 双轨；写操作先校验后落盘；动态厅静态路径需声明在 `GET /dynamic-halls/{id}` 之前；内容版本变更需递增 version 并同步测试与文档。

### 4.2 Unity VR 客户端（`UnityVR/Assets/Scripts/`）

| 子系统 | 关键脚本 | 说明 |
| --- | --- | --- |
| 展品核心 | `Exhibits/ExhibitManager`、`ExhibitCache`、`ExhibitInfo`、`ExhibitInteractor`、`ExhibitInfoPanel`、`ExhibitInspectController`、`ExhibitWorldUI`、`ExhibitAudioGuide`、`ExhibitSignage` | 清单拉取、缓存、分批加载/滞回卸载、信息面板、放大观察、语音字幕、展签；`ExhibitManager.RefreshPlaque` 保留烘焙两行排版，换展改名时 `RefitPlaqueName` 按牌面重算字号与折行（R101） |
| 特别展 | `ExtendedExhibitManager`、`ExhibitDisplayPolish` | 独立拉 `/exhibits/extended`；A–D 四区；材质/法线修复：对 3d66 GLB 极小节点缩放（毫米网格）的叶节点烘焙缩放并重算法线/切线（R98–R100 根因修复） |
| 换展 | `ExhibitSwapController` | 面板/VR 三页签：14 套整批预设、单件、自选多件（≤12）；`_originIds` 记录被覆盖前 id + `HallDto.bounds` 判定当前厅归属（R102）；AI 口令识别 `IsBatchSwapText`/`IsExplicitPresetPhrase`/`LooksLikeMultiCountPhrase` |
| 多展厅/动态厅 | `HallManager`、`HallModels`、`DynamicHallBuilder`、`ExhibitPedestalBuilder`、`ExhibitPlacementOverride`、`MuseumHallPartitionBuilder` | 6 常设厅与 6 动态厅统一目录；分馆原点（`OriginBaseX=60`、`OriginBaseZ=-40`、`OriginSpacingX=14`）构建地面/墙/梁/灯/名牌；动态展台对象池（每厅 ≤12）；版本探针热同步与清理 |
| 拆解 | `ExhibitDisassemblyController`、`ExhibitExplodeMeta` | 11 件实时拆解；按 `explode_factor` 位移/缓动/高亮/标注；XR 世界空间 HUD；进入时 `BeginPerfLights` 记录并禁用全部非方向灯、新建无阴影暖色方向主光 `_DisassemblyKeyLight`，退出/失败/销毁还原（R100）；实测 49.4 FPS（进入 4 s），B 退出 75.7 FPS |
| 灯光/画质 | `ExhibitLighting`、`MuseumInteriorController`、`ExhibitMaterialTuning` | 环境光/就近 4 盏聚光/补光，`pixelLightCount≥4`；`TuneOpenAirMassing` 室外白模压曝 + R103 新增顶棚材质 `23572205-031_DS` 提示与独立缩放（`openAirRoofColorScale=0.45`，build38 编译完成待真机复验）；`TunePartitionClerestory` 高窗压暗；入口坡道收口 |
| 输入/XR | `PlayerInputRouter`、`XrInputProvider`、`VrRadialMenu`、`VrSceneMenu`、`VrKeyBindingProfile` | 桌面键鼠与 PICO 手柄映射；左右长按摇杆轮盘（各 8 扇区）；全键位自定义、回正、舒适移动、长按 Y 触发 AI 语音 |
| UI/引导 | `VrUtilityPanel`、`VrAiPanel`、`RuntimeAiManager`、`SettingsPanel`、`QuizPanel`、`StampServicePanel`、`TutorialPanel`、`KeyBindingTutorial`、`PanoramaHUD`、`MuseumAutoTour`、`MinimapHUD` | 14 项快捷面板、AI 深海军蓝+暖金现代面板（R90）、问答、印章、6 页新手教程、键位教程、21 热点、自动巡馆、小地图 |
| 电子屏 | `Screens/ScreenManager`、`ScreenDisplay` | 4 块动态屏/共 7 屏：视频循环（`screen play screen_lobby` 可播放内置视频）与实时镜像；海报回退 |
| AI/语音 | `AI/AiCloudProvider`、`AI/AiMockProvider`、`AI/AiToolExecutor`、`AI/LocalKnowledgeBase`、`ExhibitAudioGuide` | 云端经后端代理，限流/超时/断网回退 Mock；工具调用（换展/换厅/传送/问答）；离线 Mock 161 项自检 |
| 基础设施 | `Common/Nb9Backend`、`Common/Nb9Log`、`Player/VrPerformance`、`Debug/VrTestBridge`（仅测试桥宏） | 后端地址解析（环境变量 → persistentDataPath/nb9_backend_url.txt → Resources/nb9_backend.json → 默认 `http://127.0.0.1:8000`）；日志；性能预算；`VrTestBridge` TCP 测试桥（`127.0.0.1:9877`，adb forward 9878） |

### 4.3 编辑器与构建工具（`UnityVR/Assets/Editor/`）

- `Nb9AndroidBuild.BuildApk()`：正式包（`NB9-VR.apk`，关闭测试桥宏，内置 `core` 离线包）。
- `Nb9AndroidBuild.BuildTestBridgeApk()`：测试桥包（`NB9-VR-TestBridge.apk`，临时追加 `NB9_TEST_BRIDGE`，`none` 档不内置离线）。
- `PicoXrSetup`：Android XR Loader / `PXR_ProjectSetting` 配置校验；`Nb9AssetBudget`：Android 贴图预算 1024；`NbbwgImporter`、`MuseumPreplaySetup`、`MuseumTourSetup`、`PanelBoardSetup`、`McpBridgeAutoStart` 等。
- 打包关键参数：IL2CPP、ARM64、minSdk 29、OpenGLES3、`com.DefaultCompany.qmyyz`、`forceInternetPermission=true`；输出摘要写 `Build/Android/last-build*.txt`。

### 4.4 网页端

- `docs/exhibit-preview-v2.html` + `exhibit-preview-data.js`：107 件活跃模型 + 归档 6 件、搜索分类、GLB 懒加载、11 件实时拆解、113 条语音播放器；三级数据源回退（API → 本地 JSON → 内嵌快照）；Three.js CDN。
- `backend/app/static/admin_dynamic_halls.html`：单文件后台（原生 JS）：模板、AI 草案、一键成厅、单展位配置、SVG 拖拽布展、1.5 s 实时预览、口播稿、导出/导入、令牌管理。

### 4.5 资产管线

- Blender 5.3 脚本（`assets/models/<id>/build_*.py`、`_tools/`）生成 `assets/models/<id>/<id>.glb`、`*_explode.glb`、`*_explode_meta.json`、封面/三视图。
- 资产登记：`extended_index.json`、`assets/models/README.md`；LOD1（R85）、离线包脚本 `tools/build_offline_bundle.py` / `tools/install_offline_ext_pack.ps1`。
- 音频：`docs/audio-scripts.json` + `docs/audio/*.mp3`（113 条），校验脚本 `validate_audio_scripts.py` / `validate_audio_index.py`。

---

## 5. 数据设计

### 5.1 内容文件（`backend/content/`）

| 文件 | 版本/规模 | 关键字段 |
| --- | --- | --- |
| `exhibits.json` | v11，38 展品 + 12 展板 | `version`、`exhibits[]`（`id/name/description/era/category/model_url/cover/...`）、`panels[]` |
| `exhibition_presets.json` | 14 预设 | `id/title/exhibit_ids/extended_ids/keep_main` |
| `exhibit_batches.json` | 6 批（7/7/6/7/5/6） | `zone`、批次 id、展品列表 |
| `exhibition_halls.json` | 6 常设厅 | `id/name/theme/story/intro/question/next_hint/exhibit_ids/bounds/entry` |
| `dynamic_halls.json` | version 3，6 厅，上限 8 | `{version,max_halls,max_exhibits_per_hall,halls[]}`，厅含 `id/title/theme/story/exhibits[]`，展位含 `exhibit_id/pedestal_type/pedestal_style/model_scale/model_yaw/position/rotation/audio` |
| `dynamic_hall_templates.json` | 5 模板 | 主题、配色、音乐、推荐 `exhibit_ids`、故事文本 |
| `screens.json` | 7 块屏 | 6 视频循环屏 + 1 公共同步屏（`id/type/video/poster/...`） |
| `service_info.json` / `museum_interior_layout.json` / `museum_partitions.json` / `exhibit_lods.json` | — | 服务信息、室内布局、隔断、LOD 配置 |

### 5.2 运行态与客户端缓存

| 路径 | 内容 | 说明 |
| --- | --- | --- |
| `backend/data/active_exhibition.json` | 当前激活展品集合、`preset/revision` | 运行态，不入库；Docker 命名卷 `nb9-data` |
| `Application.persistentDataPath/cache/exhibits/v11/` | 主展清单与 GLB 缓存（离线包可重建） | 旧缓存可能导致只显示部分模型，演示前先启后端或清缓存 |
| `persistentDataPath/cache/extended/` | 特别展索引/模型缓存 | 需扩展包或后端在线 |
| `persistentDataPath/offline_ext/nb9/` | 解压后的离线扩展包 | 可选安装 |
| `StreamingAssets/Offline/` | 内置离线包（仅正式包 core 档） | 61.7 MB/155 文件（主展 38 + 语音 113 + 印章目录） |
| `persistentDataPath/nb9_backend_url.txt` | 真机后端地址覆盖 | 便于 `adb push` 指定局域网地址 |

### 5.3 离线资源分层（R93）

| 档位 | 主展 | 语音 | 印章目录 | 扩展展品 | 用途 |
| --- | --- | --- | --- | --- | --- |
| `core`（正式包） | 38 件模型 + 清单 | 113 条 | 内置 | 0（可选扩展包补充） | 戴头显不连 PC 可演示主展/语音/印章/AI Mock |
| `none`（测试桥包） | 不内置 | 不内置 | 不内置 | 不内置 | 连 PC 后端调试，包体 86.4 MiB |
| `extended` 可选 zip | — | — | — | 69 件 GLB + 索引（191.2 MiB） | 解压到 `persistentDataPath/offline_ext/nb9/` 后离线特别展可用 |

---

## 6. 关键技术实现

1. **运行时自动挂载、单场景架构**：`RuntimeInitializeOnLoadMethod` 注入展品/大厅/AI/教程/屏幕等系统，不改场景 YAML，避免多人协作冲突；`SampleScene` 为唯一启用场景。
2. **蓝灰文物根因修复（R98–R100）**：3d66 建筑/展品 GLB 节点自带 1.9e-4~5e-5 极小世界缩放（毫米网格），PICO GLES 上 `unity_WorldToObject` 法线矩阵放大数千倍，法线溢出/归零只剩天空反射呈蓝灰。`ExhibitDisplayPolish.RepairMeshNormals` 仅对叶子 MeshRenderer（无子网格）且 `lossyScale<0.05` 或 `>20` 或非均匀比 >20 的网格：复制网格 → 按 `|lossyScale|` 烘焙顶点 → `RecalculateNormals/Tangents` → 缩放归一 ±1；带子渲染器的父节点跳过（避免子网格被放大 5273 倍）。
3. **拆解模式性能（R100）**：爆炸模型 160 渲染器 / 106,180 顶点 × 30+ 实时灯导致 GPU 99% 降频（3.45 FPS 卡死）。进入拆解时 `BeginPerfLights` 记录并禁用全部非方向灯（`cullingMask=0`，防止 `ExtendedExhibitManager.UpdateSpotlights` 每 0.3 s 重新启用最近展品 ForcePixel 聚光），新建一盏无阴影方向主光；退出/失败/销毁恢复；实测 45–49 FPS，B 键优先退出。
4. **远距文字可读性（R92/R97）**：`NB9/Text3D` 着色器 1 texel 极轻字形加粗 + 对比度收口；按用户要求已移除注视弹卡 `DistantTextReader`。
5. **自选多件批量换展归属（R102）**：换展会把展台 `exhibitId` 覆写为新模型 id，旧逻辑用 `hall.exhibit_ids` 过滤会漏展台；修复为 `_originIds` 记录原始 id + 当前厅 `HallDto.bounds` 空间判定（1.5 m 容差），去掉跨厅兜底。
6. **铭牌排版（R101）**：名称未变保留场景烘焙两行排版；换展改名才 `RefitPlaqueName` 按牌面尺寸与阈值重算字号/两行折行/行距。
7. **二层平台过曝（R103，v1.0 测试桥包真机复验通过）**：顶棚材质 `3d66-Standardmaterial-23572205-031_DS` 的 Mesh 包围盒 94 m 超出 `TuneOpenAirMassing` 60 m 体积门槛被跳过；新增材质名命中白名单 + 独立 `openAirRoofColorScale=0.45`（真机 MPB 探针测得裁剪区 255/253/219 → 170/163/144），build38 已编译；2027-01-02 晚用 v1.0 测试桥包在 PICO Neo 3 真机复验通过：顶棚裁切区 RGB 均值 251/247/218→134/120/94，恢复暖灰纹理；拆解标注阶段 28.1–37.8 FPS、B 退出正常。
8. **AI 意图与降级**：本地关键词/意图（换展/换厅/传送/功能开关）→ 云端 `/ai/chat`（会话限流滚动窗口、预算熔断）→ 失败回退 Mock；`swap_exhibit` 支持 `action=batch` + `preset_id`；`switch_hall` 支持动态厅上下文。
9. **离线包分层与清理**：`tools/build_offline_bundle.py --profile core|none`；`core` 只含主展与语音；扩展包独立 zip；未装扩展包时优雅提示不影响主厅。

---

## 7. 接口设计（摘要）

完整契约见 [API.md](API.md)。

| 方法/路径 | 用途 |
| --- | --- |
| `GET /ping`、`/exhibits`、`/panels`、`/exhibits/batches`、`/exhibits/extended` | 健康检查、主展清单（ETag）、展板、批次、扩展索引 |
| `GET /exhibitions/presets`、`POST /exhibitions/switch` | 当前激活集合 + 14 预设；切换预设或自选 ids（revision+1） |
| `GET /halls`、`GET /halls/{id}` | 常设六厅目录/详情 |
| `GET/POST/PUT/DELETE /dynamic-halls...`、`/version`、`/templates`、`/export`、`/import`、`/batch`、`/ai-draft`、`/narration`、`PATCH /dynamic-halls/{id}/layout/{exhibit_id}` | 动态厅全链路管理；写接口受可选 `NB9_DYNAMIC_HALLS_TOKEN` + `X-NB9-Admin-Token` 保护 |
| `GET /screens`、`/audio/guides`、`/service/info` | 电子屏配置、113 条语音目录、服务信息 |
| `POST /ai/chat|asr|tts|vision`、`GET /ai/status|knowledge` | AI 能力（服务端密钥、限流/熔断/降级） |
| `GET/POST /ai/notes*`、`/ai/stamps*`、`GET /ai/stats` | 便签/复盘、印章收集、统计 |
| `GET/HEAD /assets/{path}` | 模型/封面/音频静态资源（白名单、Range、ETag） |
| `GET /admin/dynamic-halls` | 动态展厅后台页 |

统一错误：`404 PRESET_NOT_FOUND/EXHIBIT_NOT_FOUND/ASSET_NOT_FOUND`、`422 VALIDATION_ERROR`、`503 MANIFEST_MISSING/BATCHES_MISSING`、`500 MANIFEST_INVALID/...`；动态厅导入失败 `422 DYNAMIC_HALL_IMPORT_INVALID` 不破坏旧文件。

---

## 8. 环境配置说明

### 8.1 开发与运行环境

| 项 | 推荐配置 | 本项目实测环境 |
| --- | --- | --- |
| 操作系统 | Windows 10/11 或 macOS（脚本同时提供） | Windows（PowerShell 7） |
| Python（后端） | 3.11–3.13 | 3.13（`backend/.venv`） |
| Unity | **2022.3.62f3c1**（必须匹配，含 Android Build Support：SDK/NDK/OpenJDK） | `I:\soft\Unity\Editor\2022.3.62f3c1\Editor\Unity.exe` |
| PICO 设备 | PICO Neo 3（或兼容 PICO 一体机），开启开发者模式与 USB 调试 | 设备序列号 `PA7N10MGG5051162W`，包名 `com.DefaultCompany.qmyyz` |
| Android 调试工具 | platform-tools `adb` | `E:\Rea\tools\platform-tools\adb.exe` |
| 浏览器（网页/后台） | Chrome/Edge 新版 | Chrome（无头验证） |
| 辅助工具 | Git ≥2.40 + Git LFS、Docker Desktop（可选）、Blender 5.3（仅资产/建模）、ffmpeg（可选，演示视频剪辑） | — |
| 后端地址 | `http://127.0.0.1:8000`（真机用 `adb reverse tcp:8000 tcp:8000` 或局域网 IP） | 本地 uvicorn |

### 8.2 首次获取代码

```powershell
git clone git@github.com:Astroxleduo/nb9.git
cd nb9
git lfs install
git lfs pull
```

> 阶段 G 49 件与任务池第 15 项 8 件模型不在主仓 LFS，需从兄弟仓 `nb9-assets-annex` 或团队网盘补齐到 `assets/models/stage_g/<id>/<原文件名>`，不要 `git add`。详见 [git-annex-assets.md](design/git-annex-assets.md)。

### 8.3 后端环境配置

```powershell
cd backend
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install -r requirements.txt          # fastapi / uvicorn[standard] / pydantic / httpx
Copy-Item .env.example .env -ErrorAction SilentlyContinue   # 若存在；本机 .env 不入库
.\.venv\Scripts\python.exe -m uvicorn app.main:app --host 127.0.0.1 --port 8000
```

验证：`http://127.0.0.1:8000/ping`、`/docs`、`/exhibits`、`/exhibitions/presets`、`/halls`、`/dynamic-halls`；动态展厅后台 `http://127.0.0.1:8000/admin/dynamic-halls`。

测试与校验：

```powershell
cd backend
.\.venv\Scripts\python.exe -m pytest -q --ignore=tests\test_screens.py    # 基线 122 passed
cd ..
python docs\validate_docs_consistency.py        # errors=[]
python docs\validate_audio_scripts.py
python docs\validate_audio_index.py
python docs\validate_extended_layout.py
python docs\build_preview_data.py --check
```

Docker 方式：`docker compose up --build -d`（`python:3.13-slim`，非 root 运行，`nb9-data` 卷持久化换展状态，`content`/`assets`/`audio` 只读挂载）。

环境变量（`backend/.env` 本机专用、不提交）：

| 变量 | 作用 | 默认/说明 |
| --- | --- | --- |
| `NB9_DEEPSEEK_API_KEY` | DeepSeek 云 AI 密钥（仅服务端） | 不配置则 AI 走本地 Mock |
| `NB9_DEEPSEEK_MODEL` | 模型名 | `deepseek-flash` |
| `NB9_DYNAMIC_HALLS_TOKEN` | 动态厅写接口令牌 | 未设则写接口开放；设置后需 `X-NB9-Admin-Token` |
| `NB9_ACTIVE_STATE_FILE` | 换展运行态文件 | `backend/data/active_exhibition.json` |
| `NB9_CONTENT_FILE` / `NB9_ASSET_ROOT` / `NB9_EXTENDED_INDEX_FILE` / `NB9_AUDIO_DIR` / `NB9_AUDIO_SCRIPTS_FILE` / `NB9_DYNAMIC_HALLS_FILE` 等 | 路径覆盖（Docker 内使用容器路径） | 默认按仓库相对路径解析 |
| `JWT_SECRET` / `ACCESS_TOKEN_EXPIRE_MINUTES` | 历史遗留配置 | 当前无登录体系，可忽略 |

### 8.4 Unity 客户端环境配置

1. 用 Unity **2022.3.62f3c1** 打开 `UnityVR/`；首次导入耗时较长（贴图预算首次会自动重导入为 Android 上限 1024）。
2. 确认包：`com.unity.cloud.gltfast 6.4.0`、本地 `com.unity.cloud.draco`（Draco 5.2.0 嵌入式）、`com.unity.xr.interaction.toolkit 2.0.0`、`com.unity.inputsystem 1.4.4`、`com.unity.xr.management 4.2.0`、PICO SDK、`com.coplaydev.unity-mcp`（可选，编辑器桥）。
3. 加载 `Assets/Scenes/SampleScene.unity`，直接 Play。桌面调试键位：`E/F/左键` 交互、`Esc` 关闭面板、`F1` 放大帮助、`F2` AI 助手、`F4` 自由换展、`F5`（或 `V`）按住语音提问；XR 键位见 [vr-controller-and-radial-menu.md](design/vr-controller-and-radial-menu.md)。
4. 后端地址解析顺序（`Nb9Backend`）：环境变量 `NB9_BACKEND_URL` → `persistentDataPath/nb9_backend_url.txt` → `Resources/nb9_backend.json` → 默认 `http://127.0.0.1:8000`。
5. 可选 AI：后端配置 DeepSeek 密钥后自动启用云问答；未配置时 Mock 可完成演示。

### 8.5 PICO 真机部署与调试

```powershell
$adb = 'E:\Rea\tools\platform-tools\adb.exe'
# 1) 连接与授权（首次需在头显内点“允许 USB 调试”）
& $adb devices -l
# 2) 让设备访问电脑后端
& $adb reverse tcp:8000 tcp:8000
# 3) 安装测试桥包（连 PC 调试用）
& $adb install -r UnityVR\Build\Android\NB9-VR-TestBridge.apk
# 4) 可选：写入局域网后端地址（不依赖 adb reverse）
# adb push nb9_backend_url.txt /sdcard/Android/data/com.DefaultCompany.qmyyz/files/nb9_backend_url.txt
# 5) 启动应用
& $adb shell am force-stop com.DefaultCompany.qmyyz
& $adb shell am start -n com.DefaultCompany.qmyyz/com.unity3d.player.UnityPlayerActivity
```

- 测试桥 TCP：`adb forward tcp:9878 tcp:9877`，本地 `127.0.0.1:9878` 发送行命令（如 `status`、`help`、`stereo <name>` 等，详见 `VrTestBridge` 命令实现）；截图命令 `stereo <name>` 输出到设备 `.../files/bridge_shots/<name>_left.png`，再 `adb pull`。
- 正式包（不连 PC）：把 `NB9-VR-v1.0.apk` 安装到头显即可；扩展离线包如需使用，把 `NB9-OfflineExtended-v1.0.zip` 解压到设备 `persistentDataPath/offline_ext/nb9/`（可用 `tools/install_offline_ext_pack.ps1`）。
- 断网演示前建议清缓存：`adb shell rm -rf /sdcard/Android/data/com.DefaultCompany.qmyyz/files/cache/exhibits`（正式包会从内置 `core` 包重建）。

**真机常见问题排查**：设备休眠/熄屏会导致 `adb devices` 为空，点亮屏幕并确认 USB 调试；若首次运行 PICO 授权弹窗需在头显内允许；如只显示部分展品先确认后端在线或清旧缓存；若无法启动检查 XR Loader 与 `PXR_ProjectSetting`。

### 8.6 打包命令（正式包 / 测试桥包 / 离线包）

```powershell
# Unity 批处理构建（需关闭 Unity 编辑器占用工程）
$unity = 'I:\soft\Unity\Editor\2022.3.62f3c1\Editor\Unity.exe'
$proj  = 'E:\GitRepositories\MetaCourseDesign\nb9\UnityVR'
# 正式包：Build/Android/NB9-VR.apk（core 离线包、无测试桥）
& $unity -batchmode -nographics -quit -projectPath $proj `
  -executeMethod Nb9AndroidBuild.BuildApk `
  -logFile E:\GitRepositories\MetaCourseDesign\nb9\RSI\tmp\build_official.log
# 测试桥包：Build/Android/NB9-VR-TestBridge.apk（none 离线包、含调试桥）
& $unity -batchmode -nographics -quit -projectPath $proj `
  -executeMethod Nb9AndroidBuild.BuildTestBridgeApk `
  -logFile E:\GitRepositories\MetaCourseDesign\nb9\RSI\tmp\build_testbridge.log
```

离线包与发布脚本见 `tools/`（`build_offline_bundle.py`、`install_offline_ext_pack.ps1`）与 [release-v1.0.md](releases/release-v1.0.md)。

### 8.7 网页端与后台

- 图鉴：仓库根 `python -m http.server 8137` → `http://127.0.0.1:8137/docs/exhibit-preview-v2.html`；支持 `?api=`、`?id=<展品>&explode=1`。
- 动态厅后台：后端启动后访问 `http://127.0.0.1:8000/admin/dynamic-halls`；配置写入 `backend/content/dynamic_halls.json` 并递增 version，Unity 2.5 s 内感知；演示后记得还原示例配置。

---

## 9. 测试与验收

### 9.1 自动化测试与脚本校验

| 项目 | 结果/命令 |
| --- | --- |
| 后端 pytest | **122 passed**（`--ignore=tests\test_screens.py`，17 个测试文件，动态厅 19 例） |
| CI | `.github/workflows/backend.yml`：push/PR 触发 pytest + `docker build` |
| 文档一致性 | `python docs\validate_docs_consistency.py` → `errors=[]` |
| 语音/扩展/布局/预览快照 | `validate_audio_scripts.py`、`validate_audio_index.py`、`validate_extended_layout.py`、`build_preview_data.py --check` |
| 离线包 | `tools/build_offline_bundle.py --profile core|none`，v0.13 真机断网重建 v11 清单（SHA-256 校验一致） |

### 9.2 PICO 真机迭代与验收（节选）

| 轮次/日期 | 重点 | 结果 |
| --- | --- | --- |
| R83–R85（2027-01-01） | 真机性能与导览验收 | 16 站均值 65.41 FPS、最差 48.21、0 站 <30；导览/传送验收 |
| R89（2027-01-01） | 全功能走查 | 输出问题清单与优先级（P0 拆解/蓝灰/屏幕/性能等） |
| R94（2027-01-02） | v0.13 离线分层验收 | 正式包断网重建 v11 主展 + 4 件 LOD1；扩展包索引一致；测试桥 none 在线正常 |
| R99–R100（2027-01-02） | 蓝灰根因、拆解性能、屏幕视频、AI 整批、问答/教程 | 牛首/莲鹤方壶/十二兽首/北馆 A 全部彩色；拆解 47.6→45.7 FPS（前 8 s）、B 退出 77–78 FPS；主屏视频播放；AI “换一批重点6件” 命中 focus 6 件 |
| R101（2027-01-02） | 吉金铭牌两行适配 | 莲鹤方壶铭牌落在牌面内；拆解 4 s 49.4 FPS，B 退出 75.7 FPS；北馆 A yaw=270 实拍确认朝向展台群 |
| R102（2027-01-02） | 自选批量 + AI 带件数口令 | 河姆渡 4 展台换 1 件后仍 4、自选 2 件 2/2；动态十二兽首 12 展台 2/2；AI “把展品换成重点6件” 命中；吉金性能 A/B 探针（阴影 +3、半分辨率 +4.6 FPS，热降频为主） |
| R103（2027-01-02） | 二层平台过曝 | 定位顶棚材质 031_DS；真机 MPB 探针 0.45 恢复暖灰；build38 编译成功；2027-01-02 晚用 v1.0 测试桥包真机复验通过（顶棚裁切区 RGB 均值 251/247/218→134/120/94），拆解标注阶段 28.1–37.8 FPS、B 退出 34.6 FPS |

### 9.3 已知问题（截至本文件）

| 级别 | 问题 | 状态 / 说明 |
| --- | --- | --- |
| P1 | 吉金礼器厅热机待机约 25 FPS | 已定性为设备热降频 + 常驻展品/多像素灯综合负载；不做降质式盲改，列为已知限制，建议冷机演示并预留散热 |
| P2 | 二层平台顶棚过曝修复真机复验 | 已完成：2027-01-02 晚 v1.0 测试桥包真机复验通过（顶棚恢复暖灰纹理）；拆解标注阶段 28.1–37.8 FPS |
| P2 | 拆解标注阶段约 30 FPS | 进入拆解 4 s 达 49.4 FPS，标注全显示后约 30 FPS；后续可优化标注/引线集中启用 |
| P2 | 动态厅入口取景 | 实测青瓷与银作厅入口视角可接受（展台可见、顶部格栅占比正常）；R100 巡馆截图存在转向未稳定截屏时机问题 |
| P3 | 测试桥调试命令（matinfo/matcmd/rendnear/lightinfo/probe*/hier/explodeinfo/disperf/swap/hitmat/dimmat） | 仅存在于测试桥 APK，正式包不包含；是否清理待定 |
| P3 | 动态厅口播稿 TTS、并发锁/审计、3D 预览 | 后置能力，不影响 1.0 主流程 |

---

## 10. 组员协作记录

### 10.1 团队构成与分工

课程设计按 4 人小组组织；仓库 `docs/planning/团队分工.md` 规划了四条主线（成员 A 场景与建模、成员 B VR 交互与客户端、成员 C 后端与动态加载、成员 D 测试/文档/汇报；成员真实姓名在该文档中仍为占位，建议提交前补齐）。结合 Git 提交身份与仓库实际产出，协作情况如下：

| Git 身份 | 人数口径 | 提交数 | 活跃时间 | 主要参与内容 |
| --- | --- | --- | --- | --- |
| `leduo` / `leduomac` / `Astroxleduo`（同一成员） | 1 | 779 + 17 + 96 | 2026-12-01 – 2027-01-02 | 项目主线：架构、后端、Unity 客户端与 VR 交互、资产管线、PICO 真机调试、文档与发布（兼组长/集成） |
| `johnlin0127` | 1 | 60 | 2026-12-01 – 2026-12-31 | 头显端功能与键位说明书（PR #97 合并）、快捷面板 X 键关闭修复、VR 文档协作 |
| 杨志豪 | 1 | 3 | 2026-12-01 – 2026-12-15 | 早期展品资产：子乍弄鸟尊兼容模型与贴图等 |
| 黄子涛 | 1 | 2 | 2026-12-01 – 2026-12-08 | 早期展品资产：佛塔展品模型与预览页面 |

> 说明：Git 提交统计反映的是**代码仓库记录**（主线开发高度集中于 `leduo` 身份，且开发过程使用 AI 编码助手加速）；课堂分工中的场景建模、汇报、材料整理等线下协作不全部体现在提交数中，应以各成员实际承担为准。提交前请将上表真实姓名补齐。

### 10.2 Git 协作规范

- **分支**：`main` 保持可运行；功能从 `main` 切出 `feat/xxx`、`fix/xxx`、`docs/xxx`、`perf/xxx`、`chore/xxx`；完成后 PR 合并并删除。仓库现存分支含 `feat/r85-lod1-performance`、`feat/r86-voice-volume`、`feat/r87-piano-model`、`feat/r88-map-guide-sync`、`feat/r89-batch-swap`（当前主开发）、`fix/layout-surroundings-round26`、`main`、`docs/r84-pico-retest` 等。
- **提交信息**：`<type>(<scope>): <subject>`，中文、动词开头、≤50 字；scope 如 `vr`、`interaction`、`ui`、`backend`、`assets`、`docs`、`deps`、`repo`；使用 `Co-authored-by:` 注明协作者，不冒用身份。
- **暂存与提交**：按显式路径 `git add`，禁止 `git add -A/.`；`RSI/`、`docs/reports/`、`.blend`、`.mp4`、`backend/data/` 被忽略；二进制 PNG/GLB/MP3/JPG 走 Git LFS；阶段 G/任务 15 资产不入主仓。
- **PR 与评审**：PR 标题沿用类型规范；PR 描述含变更点、验证方式与风险；合并前需 `pytest`、文档一致性校验通过（CI 触发 pytest + docker build）。历史 PR 编号至 #97。
- **文档同步**：按 `docs/maintenance/项目维护规范.md` 每次阶段/维护后同步 README、索引与报告，记录“已修改文件 / 主要变更 / 仍需人工确认的问题”。
- **AI 编码助手规范**：`AGENTS.md` 定义 type/scope 枚举、提交校验正则与强制规则，AI 改动须遵循仓库约定并如实记录验证结果（不虚报真机通过）。

### 10.3 协作时间线（按 Git 与发布记录）

| 时间 | 里程碑 | 主要参与/事件 |
| --- | --- | --- |
| 2026-12-01 | 建仓与早期资产导入 | 早期提交（`leduomac`、杨志豪、黄子涛）：模型/贴图/预览页 |
| 2026-12-14 – 12-16 | 架构搭建与后端/Unity 骨架 | `Astroxleduo` 开始持续提交；v0.2/v0.3；清单与 LFS 迁移 |
| 2026-12-18 – 12-19 | 核心闭环与连续发布 | v0.4–v0.9；展品加载、换展、导览、网页图鉴；12-19 单日 451 次提交（集中提交/整理） |
| 2026-12-29 | 动态展厅全链路、v0.10 | 6 动态厅、后台 CRUD、109 语音、走查修复 |
| 2026-12-30 – 12-31 | 多轮走查与体验打磨 | R37–R63、R80 吉金礼器厅、键位与远距阅读等；`johnlin0127` 提交头显功能与键位说明、快捷面板修复并合并 PR |
| 2027-01-01 | v0.11/v0.12 与真机验收 | 2026 新作/电子屏/AI 限流；R83–R89；LOD1、批量换展、离线 APK、VR 远距阅读；`Astroxleduo` 合并 PR #82–#97 |
| 2027-01-02 上午 | v0.13 分层离线包 | R93/R94：正式包 core、测试桥 none、扩展 zip；真机断网验收 |
| 2027-01-02 下午–晚间 | 全功能走查至 R103 | R99–R102 真机修复（蓝灰、拆解性能、屏幕、AI、铭牌、自选批量）；R103 二层过曝定位与 build38；演示视频制作（PICO 原生录屏一镜到底实时版）；发布候选评估 |

### 10.4 协作中的经验与改进

1. **单场景 + 运行时自动挂载**显著减少多人改场景 YAML 的冲突；新增系统尽量以脚本运行时挂载。
2. **显式路径提交**与 `.gitignore`/LFS 规则避免把构建产物、缓存、临时截图带入历史；每轮报告与配图独立目录，便于追溯。
3. **先真机复验再下结论**：R100 的蓝灰与拆解问题均通过真机 A/B/材质探针定位，避免“看起来像”的误判；R103 也坚持真机验证后才计入完成项。
4. **文档与基线强校验**：`validate_docs_consistency.py` 与 `pytest` 作为合并门禁，防止 38/107/113/6+6 等口径漂移。
5. **不足与改进**：提交集中度过高、部分成员真实姓名未在分工文档补齐、发布产物（APK/离线包）与源码 tag 需在 1.0 时统一版本号（当前 `PlayerSettings.bundleVersion` 仍为 0.2(2)，应升级并重新构建）；测试桥调试命令与正式包需继续保持隔离。

---

## 11. 部署与发布流程

1. **冻结代码**：确认工作区仅包含本轮文件；`pytest`、`validate_docs_consistency.py` 等校验通过；更新 README/docs 索引与验收报告。
2. **版本号**：提升 `PlayerSettings.bundleVersion`（1.0 建议 `1.0.0`）与 `Android.bundleVersionCode`（如 100）。
3. **构建**：`Nb9AndroidBuild.BuildApk` → `NB9-VR.apk`（core 离线包、正式、无测试桥）；`Nb9AndroidBuild.BuildTestBridgeApk` → `NB9-VR-TestBridge.apk`（none 档、连 PC 调试）。
4. **扩展离线包**：`tools/build_offline_bundle.py` 生成扩展 zip（如需随版发布）。
5. **重命名与 tag**：按 `NB9-VR-vX.Y.apk`、`NB9-VR-TestBridge-vX.Y.apk`、`NB9-OfflineExtended-vX.Y.zip` 命名；`git tag vX.Y` 并推送；`gh release create vX.Y` 上传三资产与发布说明（参考 `docs/releases/release-v0.13.md`）。
6. **发布后复盘**：更新文档索引、维护记录与项目现状清单；保留旧 Release 资产不覆盖。

**当前发布状态**：最新正式发布 `v1.0`（2027-01-02，`https://github.com/Astroxleduo/nb9/releases/tag/v1.0`，三资产已上传）。`v1.0` 发布后已完成真机复验（2027-01-02 晚，v1.0 测试桥包）：R103 二层平台顶棚不再过曝，拆解标注阶段 28.1–37.8 FPS、B 退出正常。

---

## 12. 附录

### 12.1 文档索引（详见 [docs/README.md](README.md)）

- 架构与接口：[架构说明.md](架构说明.md)、[API.md](API.md)、[unity-exhibits.md](design/unity-exhibits.md)、[museum-multihall-partitions.md](design/museum-multihall-partitions.md)、[vr-controller-and-radial-menu.md](design/vr-controller-and-radial-menu.md)
- 使用与上手：[使用手册.md](使用手册.md)、[新成员上手.md](新成员上手.md)、[协作者上手指南.md](协作者上手指南.md)、[游玩流程_PICO_R100.md](游玩流程_PICO_R100.md)
- 验收与报告：`docs/planning/PICO*_R99–R102*.md`、`docs/planning/VR远处文字清晰可读_2027-01-02_R92.md`、`docs/planning/文物发灰原因与材质修复_2027-01-02_R98.md`
- 发布记录：`docs/releases/release-v0.4.md` … `release-v1.0.md`
- 维护与测试：`docs/maintenance/项目维护规范.md`、`维护记录.md`、`测试记录.md`

### 12.2 术语表

| 术语 | 含义 |
| --- | --- |
| NB9 | 本项目代号（宁波博物馆课程设计） |
| 主展 / 扩展展 | 主清单 38 件 vs 特别展/开放许可 69 件（另归档 6 件） |
| 常设厅 / 动态厅 | 后端固定配置的 6 个常设厅 vs 可后台自由组合的 6 个示例动态厅（上限 8） |
| 预设（preset） | 一组展品集合（14 套），整批换展/过滤时使用 |
| core / none / extended | 离线资源包三个层级：正式包内置、测试桥不内置、可选扩展 zip |
| 测试桥（VrTestBridge） | 仅测试桥 APK 编译的 TCP 调试通道，支持状态查询/模拟键位/截图/A-B 探针等 |
| 拆解（explode） | 由 `*_explode.glb` + `*_explode_meta.json` 驱动的实时分件动画 |
| MPB | MaterialPropertyBlock，运行时按 Renderer 覆盖材质属性而不改共享材质 |

### 12.3 交付物清单（课程提交建议）

- 源码仓库（含 LFS 资产）与 `README.md`
- 本文档《系统设计文档》
- 验收报告与游玩流程（R100/R101/R102 等）与配图
- 演示视频（旧截图剪辑版）：`docs/media/NB9_PICO_Demo_v1.0-RC.mp4`
- 演示视频（PICO 真机帧插值版，非实时录屏，2027-01-02）：`docs/media/NB9_PICO真机演示_v1.0.mp4`（采集说明见 `docs/planning/PICO真机演示视频采集_2027-01-02.md`）
- 演示视频（**PICO 真机一镜到底原生实时录屏版，2027-01-02**）：`docs/media/NB9_PICO真机一镜到底实时录屏_v1.0.mp4`，152.30 s / 1920×1080 / 30 fps CFR 封装 / H.264+AAC；封面 `docs/media/NB9_PICO真机一镜到底实时录屏_v1.0_封面.jpg`，抽帧联系表 `docs/images/demo-20270102-realtime-contact.jpg`，记录见 `docs/planning/PICO真机一镜到底实时录屏_2027-01-02.md`
- 可安装包：GitHub Release `v0.13` 三个资产（1.0 发布后替换为 v1.0）

