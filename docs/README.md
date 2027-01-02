# 文档导航（先看这里）

> 2027-01-01 R89 同步：现行文档统一到**主展 38 件 / 扩展 69 件 / 可加载模型 107 件 / 6 个常设厅 + 6 个动态厅**口径；R54/R35 等历史发布说明、归档和长日志保留当时数字，不代表现状。  
> **当前基线**：主展品 **38 件** + 12 展板（`exhibits.json` v11）；扩展/特别展 **69 件**（另有课程早期 6 件归档）；可加载模型 **107 件**；语音导览 **113 条**（38 件主展详版 + 75 件扩展/归档简版）；默认展厅 **6 个**（常设展厅，含吉金礼器厅）+ 动态展厅示例 **6 个**（共 12 厅，动态厅上限 8 厅/单厅 12 件）；换展预设 **14 套**；实时拆解 **11 件**；AI 白名单工具 **18 个**；后端 `pytest` **122 passed**（排除既有脏 `backend/tests/test_screens.py`）；最新 Release **v1.0**（正式包 + 测试桥包 + 可选离线扩展包随 Release 附带）；R85/R88 已完成 PICO 真机性能与导览验收，R89 自选多件批量因设备离线待真机复测。R90 已将 AI 助手桌面 F2 面板、顶部语音/思考悬浮胶囊与 XR 世界空间面板统一为深海军蓝 + 暖金现代圆角卡片界面（能力、快捷键、公开 API 不变，Editor Play 截图验证通过；测试桥 APK 已重打，PICO 本轮离线待真机复测）。R91 修正 R73 避坑清单中 XR 侧遗留项（XR AI 长回答分页与快捷提问、自动巡馆入口/站点 1·3·7 取景与 B 退出让位、XR 拆解取景/大字标注去重、准星提示条压铭牌与铭牌避让串件），并新增 APK 离线资源包（主展 38/扩展 69/语音 113/离线印章目录，约 269MB）：只戴头显不连 PC 时主展、语音导览、扩展展品、本机印章与 AI 离线 Mock 快捷提问可用；ASR 语音识别与 6 个动态厅仍需后端。R92 针对「VR 眼镜里远处字看不清」：`NB9/Text3D` 着色器做 1 texel 极轻字形加粗 + 对比度收口，并新增 `DistantTextReader`——头显里注视 2.1–24 m 外视角 `<1.28°` 的铭牌/叙事牌/导览牌 0.26 s 后，在视野下方自动弹出深海军蓝 + 琥珀阅读卡（940 px、1.2 m 固定、等效 30 mm 字高、紧凑自适应高度），走近至可读即自动还原原牌；快捷面板/信息卡/拆解/换展/AI/巡馆打开时让位。Editor Play XR 实测 13.1 m 叙事牌、5.7 m 小铭牌弹出，6.1 m 自动还原，面板开关让位恢复正常，Console 无代码错误；测试桥 APK 已重打（355.3MB，SHA-256 `C2DBDDF0…E738A`）并安装到 PICO Neo 3（设备休眠，双目实拍待佩戴后复测）。R93 按「分层离线包」改造：正式包改 `core` 档（内置主展 38 件 + 113 条语音，61.7MB，APK 从 355MB 降至 148.0MB），69 件扩展展品改为独立可选离线扩展包 `NB9-OfflineExtended-v0.13.zip`（191.2MB，解压到 `persistentDataPath/offline_ext/`，未安装时离线特别展优雅提示、不影响主厅）；测试桥包改 `none` 档不内置离线资源（从 355MB 降至 86.4MB，仅用于连 PC 调试）。Editor Play 回归：core 断网主展 `version 11 bundle`、语音 113、印章 `source=bundle`；装扩展包后扩展 `total=69 loaded=3 models=3`；不装扩展包提示「特别展离线不可用」；none 档连后端 `version 43 network`/扩展 69/语音 113 正常。R94 完成 v0.13 在 PICO Neo 3 真机验收：正式包断网清缓存后从 APK 内置包逐字节重建 `v11` 主展清单（SHA-256 `EFA307F3…9CE307`）并解出河姆渡 4 件 LOD1 模型；设备侧扩展包索引 `cache/extended/index.json` 与 zip 内索引逐字节一致（`221D7B2D…5E53478`）并载入首批 3 件模型，tp 到特别展槽可见「罗马玻璃杯（coppa Isings 17）」；未装扩展包时仅提示「无可用扩展索引，特别展区保持空置」，主展照常加载；测试桥 none 连 PC 后端语音/印章就绪并可进入越窑青瓷厅看到展品，断网仅扩展包可用符合分层设计。另修复 `tools/install_offline_ext_pack.ps1` 无 BOM 导致 Windows PowerShell 5.1 解析中文报错，改为 UTF-8 with BOM 并复测推送 71 文件成功。R97 按用户要求移除「远距阅读」注视弹卡（删除 `DistantTextReader` 及文字登记/让位调用），保留 R92 `NB9/Text3D` 字形轻加粗抗缩，原牌字号/排版/颜色不变。

## 一、先读这几篇（按顺序）

| 顺序 | 文档 | 适合谁 | 读完能知道什么 |
| --- | --- | --- | --- |
| 1 | [项目后续完善分析与路线图（R55）](planning/项目后续完善分析与路线图_2026-12-31_R55.md) | 所有人（先看“接下来做什么”） | R54 后的待办总表、优先级、验收标准、3 个冲刺与 90+ 验收清单 |
| 2 | [项目现状与后续完善清单.md](planning/项目现状与后续完善清单.md) | 所有人（看当前事实与历史闭环） | 当前基线、已完成能力、P0/P1/P2 历史清单与各轮进展记录 |
| 3 | [Unity 全功能走查与待优化分析（R54）](planning/Unity全功能走查与待优化分析_2026-12-31_R54.md) | 演示/答辩/开发 | R54 全馆 11 厅/全功能实测证据、P1/P2 问题、布局清单与高分差距 |
| 4 | [游玩流程.md](游玩流程.md) | 演示/体验优先 | R54 版完整游玩路线与逐步操作（配实测截图） |
| 5 | [使用手册.md](使用手册.md) | 演示/使用优先 | 功能、后端/后台/网页/Unity 启动、键鼠与 VR 操作（含左右转盘）、AI/语音/后台用法、常见问题 |
| 6 | [新成员上手.md](新成员上手.md) | 新协作者 / 开发 | 安装工具、克隆（LFS + git-annex）、目录职责、后端/Unity 跑起来、协作流程 |
| 7 | [架构说明.md](架构说明.md) | 开发 / 维护 | 系统组成、前后端与 Unity 数据流、动态展厅、存储/部署/限制 |
| 8 | [API.md](API.md) | 前后端联调 / 测试 | 接口契约、错误码、换展/多厅/动态厅/AI/音频/印章等接口 |
| 9 | [../README.md](../README.md) | 第一次打开仓库的人 | 项目简介、快速开始、项目结构、协作规范 |

> 只想快速了解“怎么用”：看完第 4/5 篇即可；只想继续开发：第 6 + 7 + 8 篇；想知道接下来做什么：第 1 + 3 篇；要答辩：第 1 + 3 + 4 篇。

## 二、按目录找文档

### 顶层（常读）

| 文档 | 内容 |
| --- | --- |
| [README.md](README.md) | 本导航页（文档索引与基线） |
| [使用手册.md](使用手册.md) | 完整使用说明（功能、操作、启动、动态展厅后台、运维、剩余任务） |
| [游玩流程.md](游玩流程.md) | R54 版带图游玩路线与逐步操作 |
| [新成员上手.md](新成员上手.md) | 环境准备、克隆、启动、协作流程、验证记录 |
| [协作者上手指南.md](协作者上手指南.md) | 拿到源码/模型包后的最短路径与提交前自检 |
| [架构说明.md](架构说明.md) | 架构、模块职责、数据流、部署与边界 |
| [系统设计文档_NB9博物馆VR.md](系统设计文档_NB9博物馆VR.md) | 课程交付用系统设计文档：总体/模块/数据/关键技术/接口/环境配置/测试验收/组员协作记录/发布流程 |
| [API.md](API.md) | 后端接口契约与变更记录 |

### `design/`：功能设计与专题说明

| 文档 | 内容 |
| --- | --- |
| [unity-exhibits.md](design/unity-exhibits.md) | Unity 展品系统、分批加载、特别展/Draco、语音导览、多展厅/隔断、动态展厅、性能与构建配置 |
| [museum-multihall-partitions.md](design/museum-multihall-partitions.md) | 默认六厅空间隔断与叙事方案（R80 新增二层西侧吉金礼器厅）（R27 厅内叙事原型、R28 周边过渡空间等；含与动态展厅的关系） |
| [vr-controller-and-radial-menu.md](design/vr-controller-and-radial-menu.md) | **PICO VR 手柄键位与左右转盘设计（R52 起，R58 更新）**：默认长按左/右摇杆 L3/R3（0.22s）开轮盘、死区 0.35/回中 0.18s 取消/B·Y 取消、B·Y 默认双击回正、快捷功能面板第 10 项 5 项键位设置与第 11 项 6 页键位教程、后续 VR 交互规划 |
| [vr-test-bridge.md](design/vr-test-bridge.md) | **PICO 真机调试桥（R70→R76）**：测试包内置 127.0.0.1:9877 调试桥，PC 经 adb 接管手柄全按键/摇杆、单眼/双目抓帧、自动与手动 15 站巡馆、状态观测；R76 新增 `audio` 语音直控、`keepawake` 常亮（默认自带 `KEEP_SCREEN_ON`）、`perf` 帧率采样命令；含唤醒/打包/排障与真机截图 |
| [runtime-ai-assistant-design.md](design/runtime-ai-assistant-design.md) | 运行时 AI 助手 F-1 设计（架构/时序/安全/权限/验收） |
| [runtime-ai-cloud-integration.md](design/runtime-ai-cloud-integration.md) | F-3 云接入实施记录（DeepSeek 代理、知识检索、预算熔断、降级、客户端） |
| [ai-instruction-pipeline.md](design/ai-instruction-pipeline.md) | AI 指令理解与执行机制：本地规则、云端语义、工具校验、多展厅/动态展厅切换、多轮澄清与回退 |
| [runtime-ai-provider-comparison.md](design/runtime-ai-provider-comparison.md) | AI 供应商/语音管道选型对比与隐私确认项（历史选型参考） |
| [stage-g-model-expansion.md](design/stage-g-model-expansion.md) | 阶段 G 49 件模型扩充、7 批导入、许可与回退记录 |
| [museum-interior.md](design/museum-interior.md) | 宁波博物馆内部调研与场景还原方案（远期参考） |
| [museum-interior-restoration.md](design/museum-interior-restoration.md) | 内部场景还原多阶段执行方案、阶段 0 布局规范与每阶段提示词 |
| [electronic-screens-content.md](design/electronic-screens-content.md) | 7 块电子屏的内容规划、时长分镜、触发方式与落地顺序 |
| [t18-refinement-plan.md](design/t18-refinement-plan.md) | T18 精修基线与逐件记录（当前暂停新增建模） |
| [audio-scripts.md](design/audio-scripts.md) | 113 条语音导览口播稿（现行口径：38 主展详版 + 75 扩展/归档简版；文档正文含 2026-12 历史条目编号）与时长说明 |
| [task15-open-license-ingest.md](design/task15-open-license-ingest.md) | 任务池第 15 项 8 件开放许可教学模型接入记录 |
| [git-annex-asset-plan.md](design/git-annex-asset-plan.md) | 阶段 G 的 git-annex 资产仓操作与给协作者分发流程 |
| [git-annex-assets.md](design/git-annex-assets.md) | git-annex 托管资产全量清单（57 件：阶段 G 49 + 任务池第 15 项 8 模型）、许可与分发手册 |
| [assets.md](design/assets.md) | 大资产策略、Git LFS 现状与网盘/附件说明 |
| [原型说明.md](design/原型说明.md) | 早期产品原型说明（历史参考） |

### `planning/`：计划、决策与走查

| 文档 | 内容 |
| --- | --- |
| [PICO二层平台过曝定位与顶棚压暗_2027-01-02_R103.md](planning/PICO二层平台过曝定位与顶棚压暗_2027-01-02_R103.md) | **最新 R103 二层平台顶棚过曝修复**：`hitmat`/`dimmat` 真机逐材质定位到顶棚材质 `3d66-Standardmaterial-23572205-031_DS`（包围盒约 94 m 超出 60 m 门槛被跳过）；`MuseumInteriorController` 新增材质名提示 + `openAirRoofColorScale=0.45` 独立压暗（MPB，不改共享材质），真机探针顶棚 RGB 255/253/219→170/163/144 恢复暖灰纹理；已编入 v1.0 正式包与测试桥包，并于 2027-01-02 晚用 v1.0 测试桥包在 PICO Neo 3 真机复验通过（顶棚裁切区 RGB 均值 251/247/218→134/120/94 恢复暖灰纹理；拆解标注阶段 28.1–37.8 FPS、B 退出正常） |
| [PICO自选批量换展修复与AI整批口令容错_2027-01-02_R102.md](planning/PICO自选批量换展修复与AI整批口令容错_2027-01-02_R102.md) | **最新 R102 批量换展与 AI 口令修复**：定位 `ApplyCatalogInfo` 改写 `exhibitId` 致静态厅自选批量漏展台；新增 `_originIds`+`HallDto.bounds` 归属判定并去除跨厅兜底，河姆渡 4 展台换 1 件后仍 4、再选 2 件 2/2 成功，动态十二兽首 12 展台 2/2 无回归；AI “把展品换成重点6件”命中重点 6 件预设；吉金性能 A/B 探针定性为热降频为主；自评 82→84 |
| [PICO铭牌排版修复与遗留复核_2027-01-02_R101.md](planning/PICO铭牌排版修复与遗留复核_2027-01-02_R101.md) | **最新 R101 吉金固定展台铭牌修复**：运行时 `RefreshPlaque` 曾用两行大字号覆写单行原名致白字溢出牌面并遮挡拆解底栏；改为名称未变保留烘焙两行排版、换展才按牌面重算字号折行，build35 真机验证两行完整落牌、拆解 49.4 FPS、B 退出 75.7 FPS；复核北馆A yaw=270 朝向正确（巡馆截图时机问题）；自评 81→82 |
| [PICO全功能问题修复与拆解性能优化_2027-01-02_R100.md](planning/PICO全功能问题修复与拆解性能优化_2027-01-02_R100.md) | **最新 R100 PICO 真机修复验收**：蓝灰文物根因（3d66 GLB 极小节点缩放致法线矩阵溢出）按叶节点烘焙缩放修复；拆解模式关灯组降载（160 渲染器 × 30+ 实时灯 GPU 满载 → 仅留方向主光）后 3.45 FPS 卡死变 30–46 FPS 且 B 正常退出；入口主屏视频、AI 整批换展口令（重点 6 件）、问答退出、教程 14 项/38 枚文案真机通过；自评 65→81，遗留吉金日常帧率/二层过曝/静态批量计数 |
| [游玩流程_PICO_R100.md](游玩流程_PICO_R100.md) | R100 版 PICO 带图游玩流程：启动连接、操作速查、推荐路线、拆解正确进入/退出步骤、AI 整批换展与问答/教程 |
| [项目后续完善分析与路线图_2026-12-31_R55.md](planning/项目后续完善分析与路线图_2026-12-31_R55.md) | **最新后续路线图**：R54 后 P0-A 动线、P0-B 视觉收口、P1-C 真机/性能、P1-D HUD、P1-E 工程、P2-F 答辩交付，含 3 冲刺与 90+ 验收清单 |
| [项目现状与后续完善清单.md](planning/项目现状与后续完善清单.md) | **当前基线 + 已完成能力 + 历史 P0/P1/P2 清单 + 各轮进展**（现行权威待办入口） |
| [PICO真机P0交互修复_2027-01-01_R75.md](planning/PICO真机P0交互修复_2027-01-01_R75.md) | **最新 R75 真机 P0 修复**：右手展品工具轮盘目标缓存与确认键防穿透、快捷面板「数字印章」目标缓存与结果回显、语音导览索引冷启动退避重试与信息卡提示修正；PICO Neo 3 真机 13 项断言全通过（测试桥 APK 0.2(2)），含 7 张截图与未处理项（R73 P0-4 帧率、P1、既有 preview 校验失败、正式包未重打） |
| [PICO语音音量降低_2027-01-01_R86.md](planning/PICO语音音量降低_2027-01-01_R86.md) | **R86 语音默认音量降低**：导览 0.9→0.65、AI TTS 1.0→0.7（真机回显 0.6175/0.665）；重打并安装测试桥 APK，导览播放回归正常 |
| [AI界面视觉现代化_2027-01-01_R90.md](planning/AI界面视觉现代化_2027-01-01_R90.md) | **R90 AI 界面视觉现代化**：`AiUiPresenter.cs` 整文件重写，桌面 F2 面板（580 逻辑 px 自适应圆角卡片、聊天气泡、空状态快捷提问、待确认卡、圆角输入条）、顶部语音/思考悬浮胶囊、XR 世界空间面板统一为深海军蓝+暖金+青绿；能力/快捷键/公开 API 不变；Editor Play 空状态/导航/长文贴底/待确认/XR 截图验证通过；测试桥 APK 重打，PICO 离线待复测 |
| [R73避坑清单修正与离线可用性_2027-01-01_R91.md](planning/R73避坑清单修正与离线可用性_2027-01-01_R91.md) | **R91 R73 避坑清单修正 + APK 离线可用**：XR AI 分页/快捷提问、自动巡馆入口与站点 1/3/7 取景、XR 拆解大字标注去重、准星提示条压铭牌与铭牌隐藏错件、B 键退出让位；新增 `tools/prepare_offline_bundle.py` 与 `Nb9OfflineBundle`（38 主展+113 语音+69 扩展+38 印章离线目录≈269MB 打进 APK），只戴头显不连 PC 可看主展/扩展、听导览、本机盖章、AI 离线 Mock 问答；ASR 与动态厅仍需后端；Editor 离线/在线回归通过；测试桥 APK 已重打（355.3MB）并安装到 PICO Neo 3，因头显休眠未佩戴仅完成安装，交互真机复测待唤醒后进行。 |
| [PICO真机R93分层离线包验收与安装脚本修复_2027-01-02_R94.md](planning/PICO真机R93分层离线包验收与安装脚本修复_2027-01-02_R94.md) | **最新 R94 PICO 真机 R93 验收 + 安装脚本修复**：PICO Neo 3 上实测正式包 core 断网清缓存后重建 v11 清单（与 APK 内 `exhibits.json` SHA-256 一致）并解出 4 件 LOD1；设备侧扩展包索引与 zip 内一致并载入首批 3 件模型（特别展槽可见罗马玻璃杯）；未装扩展包仅提示空置不影响主展；测试桥 none 在线连后端语音/印章就绪、越窑青瓷厅展品可见；`install_offline_ext_pack.ps1` 改 UTF-8 with BOM 修复 PowerShell 5.1 报错并复测成功；截图 `docs/images/r94-20270102-pico-*.jpg` |
| [分层离线资源包与可选扩展包_2027-01-02_R93.md](planning/分层离线资源包与可选扩展包_2027-01-02_R93.md) | **R93 分层离线包与可选扩展包**：`prepare_offline_bundle.py` 新增 `full/core/none` 档位与 `--extended-pack`；正式包 `core` 仅内置 38 主展 + 113 语音（61.7MB，APK 148.0MB）、测试桥包 `none` 不内置（86.4MB）、69 件扩展改独立 `NB9-OfflineExtended-v0.13.zip`（191.2MB，解压到 `offline_ext/nb9/`）；`Nb9OfflineBundle` 优先读设备侧扩展包，`ExtendedExhibitManager` 无扩展包时提示「特别展离线不可用」不影响主厅；新增 `tools/install_offline_ext_pack.ps1`；Editor Play 三场景（core+扩展包离线 / core 无扩展包离线 / none 在线）回归通过；PICO 关机未真机复测 |
| [VR远处文字清晰可读_2027-01-02_R92.md](planning/VR远处文字清晰可读_2027-01-02_R92.md) | **R92 VR 远处文字清晰可读**：`NB9/Text3D` 字形 1 texel 轻加粗 + 对比度收口；新增 `DistantTextReader` 远距注视放大阅读卡（97 组文字牌、2.1–24 m、视角 <1.28°、停留 0.26 s 弹出、走近 1.25× 阈值自动还原、面板/信息卡/拆解/换展/AI/巡馆全让位、紧凑自适应高度、字高按文字 Up 轴投影修正平放铭牌）；Editor Play XR 实测 13.1 m 叙事牌、5.7 m 小铭牌弹出，6.1 m 自动还原，快捷面板开关让位恢复正常；APK 已重打（355.3MB，SHA-256 `C2DBDDF0…E738A`，0 errors）并安装 PICO，真机双目观感待佩戴复测 |
| [AI与自选批量换展_2027-01-01_R89.md](planning/AI与自选批量换展_2027-01-01_R89.md) | **R89 AI 与自选批量换展**：自由换展保留整批预设与单件，新增 F4/PICO 自选多件批量（最多 12 件、按勾选顺序替换当前厅展台）；AI 本地「换掉一批展品」走整批预设，云端 `swap_exhibit action=batch` + `preset_id`；目录 107、预设标题修正「全部展品（38 件）」；APK 重打，PICO 本轮离线待真机复测 |
| [地图与导览同步_2027-01-01_R88.md](planning/地图与导览同步_2027-01-01_R88.md) | **R88 地图/导览/语音同步**：1F/2F 小地图与展开导览图补画北馆中庭、钢琴岛与 A–D 四亭；静态热点 10→15（+6 动态厅共 21）；VR 场景导览菜单 9 行滚动 + `PAV` 标签；AI 北馆/四亭语音别名；C 亭落点避开弧心低台；PICO 真机 21 项菜单滚动与五处传送验证通过 |
| [北大厅钢琴资产替换_2027-01-01_R87.md](planning/北大厅钢琴资产替换_2027-01-01_R87.md) | **R87 北大厅钢琴资产替换**：旧程序化三角钢琴 + 琴凳换成 CC0 `grand-piano-light`（17,678 面 / 1024px PBR，自建 7 个 Standard 材质），位置 `(-10.5,-0.50,46.0)`、yaw 30°、缩放 1.18 不变；真机 3 视角核对无残留，钢琴近景 6s 均值 73.83fps、slow33=0 |
| [PICO真机R85全展品LOD1与P0-6验收_2027-01-01_R85.md](planning/PICO真机R85全展品LOD1与P0-6验收_2027-01-01_R85.md) | **最新 R85 P0-6 验收通过**：全部 38 主展 + 2 扩展 LOD1 离线减面（原始高模保留，不重打 APK）；PICO 真机 16 站均值 65.41fps、最差 48.21fps、0 站 <30；北馆四亭 72.67–76.40，D 红妆院 6.99→72.81 |
| [PICO真机低帧率排查与优化_2027-01-01_R78.md](planning/PICO真机低帧率排查与优化_2027-01-01_R78.md) | **最新 R78 P0-4 低帧排查**：编辑器 15 站帧率、Medium 档 10 站 DrawCall/SetPass 计数、可见对象拆解；定位 `_VR_Tour` 小物件 DrawCall 与高面数展品；已实施 `_VR_Tour` 运行时静态合并（静态厅 DrawCall -22%~-46%）；PICO 真机离线，待复测 |
| [PICO真机全功能走查与待优化分析_2027-01-01_R73.md](planning/PICO真机全功能走查与待优化分析_2027-01-01_R73.md) | R73 PICO Neo 3 真机全功能走查（配图游玩流程来源）：逐项结果、P0-1~P0-4 交互/帧率问题与 P1 观感项（P0-1/2/3 已在 R75 修复） |
| [Unity全功能走查与待优化分析_2026-12-31_R54.md](planning/Unity全功能走查与待优化分析_2026-12-31_R54.md) | **R54 历史全馆走查**：当时 11 厅（5 静态 + 6 动态）真实步行/全功能实测、动态厅穿模、公共区/特别展/中段问题、性能数据、估分 84–88 与高分差距（现为 6 常设 + 6 动态 = 12 厅） |
| [Unity全功能走查与待优化分析_2026-12-30_R37.md](planning/Unity全功能走查与待优化分析_2026-12-30_R37.md) | R37 全功能复测（R33–R36 后；历史对照） |
| [Unity全功能走查与待优化分析_2026-12-30.md](planning/Unity全功能走查与待优化分析_2026-12-30.md) | 2026-12-30 空间扩展后走查与同日多轮修复记录（历史对照） |
| [Unity全功能走查与待优化分析_2026-12-29.md](planning/Unity全功能走查与待优化分析_2026-12-29.md) | 2026-12-29 首次全功能走查与修复记录（历史对照） |
| [展厅群与展陈规划_2026-12-30.md](planning/展厅群与展陈规划_2026-12-30.md) | R35 历史展厅群规划（当时为 5 个常设厅/32 件主展、扩展 71 件；现行为 **6 个常设厅/38 件主展 + 69 件扩展 = 107 件可加载**，R80 新增吉金礼器厅） |
| [模型补缺与逐件建模任务卡_2026-12-31.md](planning/模型补缺与逐件建模任务卡_2026-12-31.md) | 2026-12-31 模型补缺盘点与逐件建模/优化任务卡（新增建模按用户指令暂停时参考） |
| [后续制作计划.md](planning/后续制作计划.md) | 历史阶段计划 + 持续迭代日志（§7.10 动态展厅 P0–P3 每轮记录；按需搜索） |
| [后续任务推进分析.md](planning/后续任务推进分析.md) | 2026-12-19 参考文档盘点与已落地增量（历史分析参考） |
| [重大决策待确认.md](planning/重大决策待确认.md) | M/C/AI-C 编号决策记录与仍待确认事项 |
| [PRD_v0.1.md](planning/PRD_v0.1.md) | 需求基线（历史版本参考） |
| [团队分工.md](planning/团队分工.md) | 角色职责与协作接口 |

### `maintenance/`：维护、测试与工具

| 文档 | 内容 |
| --- | --- |
| [项目维护规范.md](maintenance/项目维护规范.md) | 维护检查清单、安全边界、命名/归类规则与输出格式（含当前基线 38/69/107/113/14/6+6 与 122 passed） |
| [维护记录.md](maintenance/维护记录.md) | 历次维护的检查结论/改动/风险记录（末尾按轮次追加，含 R50–R54 与 R55 本轮文档整理） |
| [测试记录.md](maintenance/测试记录.md) | pytest、网页、Unity Play、文档/数据校验记录（很长，按编号查；末尾含 R50–R53 与 R54 走查记录） |
| [工具与能力清单.md](maintenance/工具与能力清单.md) | Unity MCP、Blender、Chrome、pytest 等工具用法与端口/路径 |

### `releases/`：发布说明（按版本查，历史快照）

| 文档 | 内容 |
| --- | --- |
| [release-v1.0.md](releases/release-v1.0.md) | 当前最新 Release（2027-01-02）：v1.0 正式版（版本号 1.0.0(100)）——汇总 R98–R103 修复（蓝灰文物根因、拆解性能与 B 退出、入口主屏视频、AI 整批口令、铭牌排版、自选批量换展漏台、二层顶棚压暗待真机复验）；正式包 `NB9-VR-v1.0.apk`（147.9 MiB，core）、测试桥包 `NB9-VR-TestBridge-v1.0.apk`（86.4 MiB，none）、可选扩展包 `NB9-OfflineExtended-v1.0.zip`（191.2 MiB） |
| [release-v0.13.md](releases/release-v0.13.md) | 历史 Release（2027-01-02）：R93 分层离线包发布——正式包 `NB9-VR-v0.13.apk`（148.0 MiB，core：内置 38 主展 + 113 语音）、测试桥包 `NB9-VR-TestBridge-v0.13.apk`（86.4 MiB，none：不内置离线包）与可选离线扩展包 `NB9-OfflineExtended-v0.13.zip`（191.2 MiB，69 件扩展展品）；代码基线 `feat/r89-batch-swap`（含 R85–R93）；R94 已在 PICO Neo 3 真机完成离线/在线验收并修复扩展包安装脚本 PowerShell 5.1 编码问题 |
| [release-v0.12.md](releases/release-v0.12.md) | 历史 Release（2027-01-02）：R85–R92——全展品 LOD1 与 PICO 性能验收、语音音量降低、北大厅钢琴替换、地图与导览同步、AI 与自选整批换展（38 主展 / 107 模型 / 6 常设厅 + 6 动态厅 / 113 语音）、AI 界面现代化、APK 离线资源包（约 269MB）与 VR 远距文字阅读卡；Release 附正式包 `NB9-VR-v0.12.apk`（355.2MB，不含调试桥）与测试桥包 `NB9-VR-TestBridge-v0.12.apk`（355.3MB，含 `NB9_TEST_BRIDGE`） |
| [release-v0.11.md](releases/release-v0.11.md) | 历史 Release（2027-01-01）：2026 新作接入与实时拆解（4 件/107 模型/113 语音/11 拆解）、PICO 电子屏 A+B 修复、PICO 真机全功能走查（综合 71 分）与配图游玩流程、AI 会话限流滚动窗口修复；Release 已附正式包 `NB9-VR-v0.11.apk`（2027-01-01 补挂，由含 R75 P0 修复的 `main` 构建，88,640,272 B） |
| [release-v0.10.md](releases/release-v0.10.md) | 历史 Release（2026-12-29）：动态展厅与可定制布展全链路、Unity 走查修复、静态厅性能首轮优化、109 条语音全覆盖、文档一致性校验与 CI |
| [release-v0.9.md](releases/release-v0.9.md) | 历史版本（2026-12-19）：博物馆内部场景还原（V2 二层/中庭 + V3 巨墙 + V4 北侧大厅钢琴岛）、8 件开放许可模型与 T12 拆解补全 |
| [release-v0.8.md](releases/release-v0.8.md) | v0.8：100 条语音导览、Unity 自由换展、展台/封面优化与使用手册 |
| [release-v0.7.md](releases/release-v0.7.md) | v0.7：F-3 AI 助手、F-4 互动、阶段 G 49 件与 git-annex 分发 |
| [release-v0.6.md](releases/release-v0.6.md) | v0.6：Unity/VR 语音导览 |
| [release-v0.5.md](releases/release-v0.5.md) | v0.5：网页语音导览播放器 |
| [release-v0.4.md](releases/release-v0.4.md) | v0.4：早期版本记录 |

> `v0.10` 已发布（2026-12-29）；R47–R54 新增的 6 动态厅、14 预设、R50 七件优化、R51 特别展背景、R52 VR 转盘、R53 网页拆解同步与 R54 走查尚未单独发版，待迭代 A/B/C 后按 [R55 路线图](planning/项目后续完善分析与路线图_2026-12-31_R55.md) 新增 `release-v0.11.md`。后续优先级以 R55 路线图与现状清单为准。

### 其他目录与数据文件（一般不用通读）

| 路径 | 内容 |
| --- | --- |
| `audio/` + [audio-scripts.json](audio-scripts.json) | 113 条离线导览 mp3 与口播稿 JSON（程序使用，勿随手改；主展 38 件全覆盖） |
| `images/` | 文档/验证截图资源（R54 走查图前缀 `unity-r54-*`） |
| `schemas/` | 运行时 AI 状态快照 JSON Schema |
| [runtime-ai-tools.json](runtime-ai-tools.json) | 18 个 AI 白名单工具定义（后端与 Unity 读取，勿移动） |
| `exhibit-preview-v2.html` + `exhibit-preview-data.js` | 网页全模型图鉴（107 件活跃 + 归档 6 件、11 件实时拆解）与静态回退数据 |
| `index.html` | 网页入口页 |
| `build_preview_data.py` / `validate_*.py` | 展示数据生成与布局/语音/文档一致性校验脚本 |
| `开题报告/` | 课程开题材料（历史） |
| `后续任务参考文档/` | 用户提供的参考需求（只读参考，不改写） |
| `archive/` | 已归档的历史文档与旧操作说明（旧链接可能失效，属正常） |
| `reports/` | 本地未跟踪报告目录，不提交仓库 |

## 三、读不过来时怎么选

- **只要演示/答辩**：看 [游玩流程.md](游玩流程.md) + [Unity 全功能走查 R54](planning/Unity全功能走查与待优化分析_2026-12-31_R54.md) + [R55 路线图](planning/项目后续完善分析与路线图_2026-12-31_R55.md) + [使用手册.md](使用手册.md)。
- **要接手开发**：看 [新成员上手.md](新成员上手.md) + [协作者上手指南.md](协作者上手指南.md) + [架构说明.md](架构说明.md) + [API.md](API.md)。
- **要继续做动态展厅/多展厅**：看 [后续制作计划.md](planning/后续制作计划.md) §7.10 + [API.md](API.md) §2.10 + [design/unity-exhibits.md](design/unity-exhibits.md) §20–§22 + [design/museum-multihall-partitions.md](design/museum-multihall-partitions.md)。
- **要做 VR 交互/转盘**：看 [design/vr-controller-and-radial-menu.md](design/vr-controller-and-radial-menu.md) + [使用手册 §4](使用手册.md) + R54 的 `unity-r54-vr-radial-*.png` 截图。
- **要继续做 AI/特别展**：看 [design/runtime-ai-cloud-integration.md](design/runtime-ai-cloud-integration.md) + [design/ai-instruction-pipeline.md](design/ai-instruction-pipeline.md) + [planning/展厅群与展陈规划_2026-12-30.md](planning/展厅群与展陈规划_2026-12-30.md) + [planning/重大决策待确认.md](planning/重大决策待确认.md)。
- **要查某次改动/验证**：直接搜索 [maintenance/维护记录.md](maintenance/维护记录.md) 或 [maintenance/测试记录.md](maintenance/测试记录.md)，不用顺序通读。
- **历史版本与旧文档**：`releases/release-v0.4`–`v0.10`、`planning/PRD_v0.1.md`、`planning/后续任务推进分析.md`、`planning/Unity全功能走查与待优化分析_2026-12-30*.md`、`planning/Unity全功能走查与待优化分析_2026-12-29.md`、`design/原型说明.md`、`archive/`、`开题报告/` 均只作历史参考，不反映当前实现。

> 规则：文档描述以当前代码、配置与测试为准；历史文档中的旧数字（如 31 件主展、108 件模型、77 件扩展、2 个动态厅、pytest 54/98/124 等）保留作记录，不代表现状。发现数字漂移时以 `backend/content/*.json` 与实际校验输出为准并回写现行文档。
