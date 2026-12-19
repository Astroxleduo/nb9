# 文档索引

> 精简原则：**少而准**，能合并的不单开；当前实现以代码、[测试记录.md](测试记录.md) 与 [后续制作计划.md](后续制作计划.md) 为准；定期维护流程见 [项目维护规范.md](项目维护规范.md)，每次维护输出记入 [维护记录.md](维护记录.md)。
> 2026-12-18 整理：删除旧版 10 MB `exhibit-preview.html`、未引用 `docs/pagoda/`、过时 `release-v0.3.md` 与 `迭代计划_3周.md`、本地 `RSI/后续制作计划.md`；博物馆调研两份合并为 [museum-interior.md](museum-interior.md)，`环境配置.md` 合并进 [新成员上手.md](新成员上手.md)。
> 2026-12-19 维护：建立维护规范与维护记录；同步 README、架构说明、新成员上手中的过时版本/数量/发布状态。
> 2026-12-19 第二次维护：统一现行文档到 v0.7 / 100 模型 / 特别展 69（阶段 G 49）/ pytest 96 基线，澄清开发依赖 `httpx2`/运行时 `httpx` 的分工、修正 Docker 挂载与配置默认值，删除废弃的 `build_extended_static.py` 薄封装并清理生成缓存。

## 现行文档

| 文档 | 内容 |
| --- | --- |
| [../README.md](../README.md) | 项目总览、当前状态、快速开始、结构 |
| [使用手册.md](使用手册.md) | 面向使用者/演示者的完整功能说明、桌面与 VR 操作、AI/语音/设置用法、运维命令与剩余任务 |
| [API.md](API.md) | 后端接口契约、错误码与版本规则 |
| [架构说明.md](架构说明.md) | 系统架构、模块/数据流、部署与限制 |
| [unity-exhibits.md](unity-exhibits.md) | Unity 展品系统、分批加载、特别展与 Draco、场景陈设、验证记录 |
| [后续制作计划.md](后续制作计划.md) | 当前阶段计划、进度记录与下一步排期 |
| [后续任务推进分析.md](后续任务推进分析.md) | 后续任务参考文档盘点、本轮已落地增量（知识检索等）与下一步推进顺序 |
| [项目维护规范.md](项目维护规范.md) | 定期维护检查清单（结构/模块/依赖/文档/文件整理）、安全边界、命名/归类/临时文件规则与每次输出格式 |
| [维护记录.md](维护记录.md) | 每次维护的检查结论、已修改文件、主要变更与仍需人工确认的问题 |
| [runtime-ai-assistant-design.md](runtime-ai-assistant-design.md) | F-1 运行时 AI 助手设计（架构/时序/安全/权限/验收；F-2 离线 Mock 已实现，F-3 已按 AI-C1–C9 确认实现云接入（DeepSeek deepseek-flash 后端代理 + Unity Provider，失败回退 Mock）） |
| [runtime-ai-tools.json](runtime-ai-tools.json) + [schemas/runtime-ai-state.schema.json](schemas/runtime-ai-state.schema.json) | F-1 状态快照 JSON Schema v1.0 与 16 个白名单工具定义（F-2 `UnityVR/Assets/Scripts/AI/` 按此实现并校验） |
| [runtime-ai-provider-comparison.md](runtime-ai-provider-comparison.md) | F-1 语音管道与云 ASR/LLM/VLM/TTS 选型对比、费用与隐私确认项（未下单；AI-C1–C9 已全部确认，DeepSeek `deepseek-flash` 已接入后端代理） |
| [runtime-ai-cloud-integration.md](runtime-ai-cloud-integration.md) | F-3 云接入实施记录（AI-C1–C9 全部确认；后端 `/ai/*` 代理、本地知识检索 `/ai/knowledge`、预算熔断、限流、脱敏日志、降级矩阵、Unity `AiCloudProvider`；含 `AiLogSanitizer`、`AiOfflineSelfCheck` 111 checks；pytest 96 passed） |
| [重大决策待确认.md](重大决策待确认.md) | 需用户确认的重大决策（M/C 编号）与默认处理 |
| [测试记录.md](测试记录.md) | pytest、Chrome 无头、Unity Play、文档/数据校验记录 |
| [工具与能力清单.md](工具与能力清单.md) | AI 代理工具手册（Unity MCP、Blender、Chrome、pytest、自动循环、是否需要下载工具） |
| [新成员上手.md](新成员上手.md) | 安装、克隆、后端/Unity 启动、协作流程 + 环境配置与验证记录 |
| [museum-interior.md](museum-interior.md) | T21 宁波博物馆内部调研与场景还原方案（合并文档） |
| [assets.md](assets.md) | 大资产策略、网盘登记、Git LFS 说明 |
| [git-annex-asset-plan.md](git-annex-asset-plan.md) | 阶段 G 大模型本地 git-annex 资产仓与离线拷给别人方案（已落地：兄弟仓 `nb9-assets-annex` 管理 49 件阶段 G 模型，模型不进入 nb9 git 历史） |
| [t18-refinement-plan.md](t18-refinement-plan.md) | T18 精修基线与逐件记录（参考；当前暂停新增建模） |
| [PRD_v0.1.md](PRD_v0.1.md) | 需求基线（含当前实现对照） |
| [团队分工.md](团队分工.md) | 4 人角色职责与协作接口 |
| [release-v0.4.md](release-v0.4.md) | v0.4 发布说明（已发布，tag v0.4） |
| [release-v0.5.md](release-v0.5.md) | v0.5 发布说明（已发布，tag v0.5；E-3 网页语音导览播放器） |
| [release-v0.6.md](release-v0.6.md) | v0.6 发布说明（已发布，tag v0.6；E-4 Unity / VR 语音导览） |
| [release-v0.7.md](release-v0.7.md) | v0.7 发布说明（已发布，tag v0.7；F-3 AI 助手、设置页与阶段 G 49 件开放许可特别展） |
| [audio-scripts.md](audio-scripts.md) + [audio-scripts.json](audio-scripts.json) | E-1 语音导览稿（31 件主展品）与结构化数据；校验脚本 `validate_audio_scripts.py` |
| [audio/voice_index.json](audio/voice_index.json) | E-2 离线音频索引（31 条 `docs/audio/<id>.mp3`，64 kbps mono，单条 ≤1 MB，LFS）；校验脚本 `validate_audio_index.py`；E-3 网页播放器已接入 `exhibit-preview-v2.html`，E-4 Unity 语音导览经后端 `/assets/docs/audio/` 按需加载（说明见 `unity-exhibits.md` §13）；E-5 全量验收通过（测试记录 §34） |
| [../assets/models/README.md](../assets/models/README.md) | 3D 资产总索引（主展 19 + 兽首 12、扩展/特别展 69 = 早期 6 + 开放许可 14 + 阶段 G 49、incoming 批次） |
| [stage-g-model-expansion.md](stage-g-model-expansion.md) | 阶段 G 49 件新增模型分批导入记录、来源许可、回退与结项总结 |
| [../assets/models/EXTENDED.md](../assets/models/EXTENDED.md) | 扩展/特别展 69 件（早期 6 + 开放许可 14 + 阶段 G 49）的索引、许可与署名 |
| [../backend/README.md](../backend/README.md) | 后端启动、测试与接口说明 |
| [../backend/content/README.md](../backend/content/README.md) | 内容清单/预设/批次说明 |
| [../UnityVR/README.md](../UnityVR/README.md) | Unity 工程结构、包与限制 |
| [../AGENTS.md](../AGENTS.md) / [../CONTRIBUTING.md](../CONTRIBUTING.md) | AI 代理与人类协作规范 |

## 网页 / 展示

- [index.html](index.html)：项目展示页
- [exhibit-preview-v2.html](exhibit-preview-v2.html) + [exhibit-preview-data.js](exhibit-preview-data.js)：全模型图鉴（100 件，特别展 69 件），由 [build_preview_data.py](build_preview_data.py) 统一生成静态数据（旧的 `build_extended_static.py` 兼容封装已删除）
- 截图位于 `docs/images/`；T26 全模型网页截图为 `t26-home.png`、`t26-all-models.png`、`t26-open-license-detail.png`；T27 语音导览播放器为 `t27-audio-desktop.png`、`t27-audio-mobile.png`；Unity 语音导览为 `t27-unity-audio-desktop.png`、`t27-unity-audio-vr.png`；T28 运行时 AI 离线 Mock 为 `t28-ai-mock-desktop.png`（桌面 IMGUI）、`t28-ai-mock-vr.png`（XR 世界空间）；Unity 入口陈设为 `unity-lobby-cafe.png`、`unity-lobby-clock.png`；E-5 全量验收未新增截图（沿用上述 4 张，见测试记录 §34）

## 基线 / 参考

- [开题报告/方案一_沉浸式虚拟展厅.md](开题报告/方案一_沉浸式虚拟展厅.md)：课题立项报告
- [PRD_v0.1.md](PRD_v0.1.md)、[团队分工.md](团队分工.md)：立项/初始分工，不随实现改写
- [原型说明.md](原型说明.md)：早期原型说明（历史基线）
- `docs/后续任务参考文档/`：阶段 F 运行时 AI 需求原文 <后续任务参考文档/PICO Neo 3 Unity 项目内运行时 AI 助手.txt>、后续可做扩展 <后续任务参考文档/PICO Neo 3 Unity 项目内运行时 AI 助手后续可做.txt>，以及展台/展陈质感 [关于展台.md](后续任务参考文档/关于展台.md)、切换/加载过渡动画 [文物切换与加载动画.md](后续任务参考文档/文物切换与加载动画.md)；方向摘要与排期见 [后续制作计划.md](后续制作计划.md) §7.9（均先不做）

## 存档（`docs/archive/`，只留档不改写）

- [2026-12-14 推进会材料](archive/2026-12-14_项目推进会/README.md) + [演讲稿](archive/2026-12-14_项目推进会/项目推进会演讲稿.md)
- [建模技术问答（早期）](archive/2026-12-14_建模技术问答.md)
- [LFS 迁移后组员操作单](archive/2026-12-15_LFS迁移后组员操作.md)

## 维护约定

1. 改接口 → 更新 `API.md`；改 Unity → 更新 `unity-exhibits.md`；改进度 → 更新 `后续制作计划.md`、`测试记录.md`；改依赖/版本 → 同步根 `README.md` 与 `架构说明.md`。
2. 新文档先确认是否可并入现有文档；不再新增重复的计划/发布草稿。过期材料进 `docs/archive/` 或直接删除（确认无引用后）。
3. 不提交 `RSI/`、`.blend`、`.mp4`、未确认 `.meta`、`incoming_*`、密钥；不 `git add -A/.`。
4. **定期维护**按 [项目维护规范.md](项目维护规范.md) 执行：检查项目结构/核心模块/依赖/文档现状，找出过时、重复或散乱文件；只同步文档与做安全整理，不改变现有功能；每次完成后列出**已修改文件、主要变更、仍需人工确认的问题**并追加到 [维护记录.md](维护记录.md)。