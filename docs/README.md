# 文档索引

> 项目文档总览与状态。日常入口是仓库根 [README.md](../README.md)。
> 文档原则：**少而准**——能合并的不单开文件；过期材料进 `docs/archive/`；与当前实现冲突时以代码与 `docs/测试记录.md`、`docs/后续制作计划.md` 为准。
> 最近整理：2026-12-18（合并远端 main 后校准现状：新增 [后续制作计划.md](后续制作计划.md) 与 [重大决策待确认.md](重大决策待确认.md)，更新 T12 入口缺口、T18 进度、后端运行/缓存说明与 v0.3 tag 状态）。

## 当前状态快照（2026-12-18）

- **后端**：展品清单/版本/详情/展板/资源下载/后台换展/批次接口全部已实现，**无鉴权**（登录页、`/auth/*`、SQLite 用户库按要求移除，留待最后阶段）；`backend/content/exhibits.json` version 8（31 件展品 = 19 宁波 + 12 圆明园兽首 + 12 块展板）；独立 `exhibition_presets.json`（7 预设，含 `zodiac`）与 `exhibit_batches.json`（5 批 7/7/5/7/5，宁波 3 批 + 兽首专题区 2 批，zone 1..5）；`GET /exhibits/batches(?zone=)`、`POST /exhibitions/switch` 返回 `batch_count/batches[]`；pytest **39 例全绿**；CI（`.github/workflows/backend.yml`）已配置。
- **Unity**：Unity 2022.3.62f3c1 + PICO SDK 2.5.3 + XRI 2.0.0 + glTFast 6.0.1；`SampleScene` 单场景启动；已实现五条展线展陈/导视/拾取/信息面板/放大观察、**T19 分批按需加载**（每批 7 件、12m/20m、卸载保护、换展预设协程）、**T15 展板贴图 12 张 + `PanelBoardSetup.cs` 菜单 ⑧**（待执行）；2026-12-17/18 远端更新已并入：展厅灯光与界面排版优化、头显端全键位手柄映射 + 世界空间信息卡/观察条/暂停导览菜单（`ExhibitWorldUI`/`VrSceneMenu`）、视角回正与舒适移动、`VrPerformance` 性能预算、Android PXR Loader 配置（详见 [unity-exhibits.md](unity-exhibits.md) §6.5–6.6、§8–§10）。**注意：`ExhibitInfoPanel.cs` 按远端版本合并后已无「结构拆解（实时）」按钮/自动挂载，`ExhibitDisassemblyController.cs` 仅剩控制器脚本与 `ExhibitManager.IsExhibitProtected` 引用，T12 当前无法从 Unity UI 进入（待恢复）。** Unity 编辑器当前 PID **33236**（旧文档 PID 23584 已过期）；最近 Editor.log 显示后端未启动时回退旧 `v5` 缓存仅 6 件，后端已启动（PID 36028，v8/31 件/5 批 7/7/5/7/5）后需重进 Play 验证；合并远端后未重跑 Roslyn 静态编译/完整 Play 手测（详见 [unity-exhibits.md](unity-exhibits.md)、[测试记录.md](测试记录.md) §18）。
- **3D 资产**：19 件展品全部完成（393,190 三角面）；T11 可拆解装配 **5/5 完成**（`silver_palace`、`silver_pagoda`、`sedan_chair`、`bamboo_deer_cup`、`celadon_chicken_ewer`）；**T18 精修**：拆解精修 **5/5 完成**（另存 `*_explode_refined.glb`/meta + 4 张 refined 验证帧，原 T11 未动）+ 静态精修 **7 件完成**（`bronze_mirror_chariot`、`celadon_stack_jar`、`celadon_crane_ewer`、`changsha_ewer`、`bamboo_maitreya`、`celadon_begonia_cup`、`celadon_mise_bowl`，另存 `*_refined.glb` + 3 张 1400² 渲染），剩余 7 件 P2 待做；T24 圆明园十二兽首转换版 12 件（532,103 面，已入主清单，旧版归档）；索引见 [assets/models/README.md](../assets/models/README.md)、详表见 [t18-refinement-plan.md](t18-refinement-plan.md)。
- **网页/文档**：T22 新展示页 `docs/exhibit-preview-v2.html`（56 KB）+ `docs/exhibit-preview-data.js`（131 KB）（Chrome 无头验证通过，截图 `docs/images/t22-*.png`；当前仍读原始 glb/meta，未切 refined）；T21 内部调研/方案文档完成（场景改造待执行）；T16 `架构说明.md`、`测试记录.md` 已更新至 2026-12-18 现状，`release-v0.3.md` 已改写为「v0.3 tag 已存在（仅远端 main 范围）、GitHub Release/版本策略待确认」，新增 [后续制作计划.md](后续制作计划.md)；旧 `docs/exhibit-preview.html`（10 MB）与待清理项需用户确认删除。
- **待办**：阶段 0 恢复 T12 拆解 UI 入口 + Unity Play 回归（19 件/分批/展板/拆解/换展，PID 33236）+ T15 菜单 ⑧ 执行、T18 剩余 7 件 P2 静态精修（`celadon_pillow` 优先）、T21 场景阶段、T23 接入后端（另议）、v0.3/v0.4 发布策略确认（tag 已存在）、真机/性能按确认；**登录 / 用户系统**留到最后阶段；详见 [后续制作计划.md](后续制作计划.md) 与本地 `RSI/后续制作计划.md`。

## 状态说明

| 状态 | 含义 |
| --- | --- |
| **现行** | 与当前代码/仓库一致，持续维护；改动功能或配置时需同步更新 |
| **基线** | 需求/立项阶段的基准文档，不随实现改写；实现差异在新文档注明 |
| **参考** | 角色/方法等参考材料，任务进展以后续制作计划为准 |
| **历史快照** | 存于 `docs/archive/` 或明确标注「历史」，只加注不回改 |

## 现行文档

| 文档 | 内容 | 状态 | 最近更新 |
| --- | --- | --- | --- |
| [README.md](../README.md) | 项目总览、当前状态、快速开始、文档索引 | 现行 | 2026-12-18 |
| [API.md](API.md) | 现行接口契约（`/ping`、`/exhibits*`、`/panels`、`/assets/{path}`、`/exhibitions/*`）、错误码与版本规则；登录 / `/auth/*` 已移除（暂缓） | 现行 | 2026-12-16 |
| [后续制作计划.md](后续制作计划.md) | **仓库内后续计划**：2026-12-18 现状分析、阶段 0–4 目标/优先级/时间节点/交付物/依赖/风险、待确认决策点 D1–D9 | 现行 | 2026-12-18 |
| [重大决策待确认.md](重大决策待确认.md) | auto-loop 推进中需用户拍板的重大决策清单（M1–M9）与已确认决策 C1–C6；用户不定期查看回复，未回复时按建议默认/不阻塞继续 | 现行 | 2026-12-18 |
| 本地 RSI/后续制作计划.md（不入库） | 历史 RSI 实施进展与本地自动循环记录（当前排期以 `docs/后续制作计划.md` 为准） | 本地 | 2026-12-18 |
| [unity-exhibits.md](unity-exhibits.md) | **合并文档**：Unity 展品系统（glTFast 选型与踩坑、ExhibitManager 缓存/回退、五条展线展陈规范、导视牌与展签、射线拾取+信息面板、放大观察、Neo3 适配、T12 入口现状与 T18 资产接入状态） | 现行 | 2026-12-18 |
| [架构说明.md](架构说明.md) | 系统架构、模块/目录、数据流、部署启动、约束与已知限制（2026-12-18 现状） | 现行 | 2026-12-18 |
| [测试记录.md](测试记录.md) | 实际执行测试记录（pytest 39、T22 Chrome 无头、T15 贴图/静态编译、T12/T19 静态编译、Unity 占用阻塞与待手测清单；§18 2026-12-18 合并后核查） | 现行 | 2026-12-18 |
| [release-v0.3.md](release-v0.3.md) | v0.3 tag 已存在（仅远端 main 范围）、当前分支待并入内容、v0.4 发布建议与步骤（GitHub Release 待核查/确认） | 历史草稿 | 2026-12-18 |
| [release-v0.4.md](release-v0.4.md) | v0.4：31 件主清单、兽首专题区、5 批 7/7/5/7/5、扩展资产索引、T25 放大观察精修；发布步骤与回滚 | **草案**（代码已合并 main `e4bb766`，tag/Release 待 Play 后执行，见 M12） | 2026-12-18 |
| [museum-interior-reference.md](museum-interior-reference.md) | T21 宁波博物馆内部公开资料调研（空间/材质/灯光/导览，含来源与版权声明）与 `SampleScene` 现状盘点/风险 | 现行 | 2026-12-16 |
| [museum-interior-plan.md](museum-interior-plan.md) | T21 场景还原方案与分阶段实施计划（可复现 Editor 脚本方式、验收清单、回退方案；场景改造待执行） | 现行 | 2026-12-16 |
| [环境配置.md](环境配置.md) | Git/SSH/LFS、后端、Unity 2022.3、Docker 实际配置与验证记录 | 现行 | 2026-12-16 |
| [工具与能力清单.md](工具与能力清单.md) | **AI 代理/自动循环工具手册**：Unity MCP（8080 + `RSI/tools/unity_mcp.py`）、Blender MCP/CLI、Chrome CDP/截图、后端 pytest、Roslyn、自动循环命令；每轮开工先读；含需不需要下载工具（豆包 CLI 不需要）评估 | 现行 | 2026-12-18 |
| [新成员上手.md](新成员上手.md) | 从零开始：装软件、克隆（LFS）、启动后端、打开 Unity、协作流程、常见问题 | 现行 | 2026-12-16 |
| [原型说明.md](原型说明.md) | 原型范围、早期资产与 19 件博物馆展品的现状、客户端界面现状与限制（含 T12 入口缺口与 T18 进度） | 现行 | 2026-12-18 |
| [assets.md](assets.md) | 大资产去向策略、网盘资产登记表、Git LFS 使用与校验说明 | 现行 | 2026-12-16 |
| [index.html](index.html) | GitHub Pages 项目展示页 | 现行 | 2026-12-16 |
| [exhibit-preview-v2.html](exhibit-preview-v2.html) + [exhibit-preview-data.js](exhibit-preview-data.js) | **T22 新版模型展示页**：19 件展品 + 12 块展板（分类/搜索/详情）、单件 glb 按需加载/进度/失败回退、转台/线框/复位/全屏、5 件实时拆解（读 `*_explode_meta.json`，含高亮/标注/播放/滑块）；支持后端 `/exhibits`/`/panels`/`/exhibitions/*` 或静态快照回退；主文件 55 KB，不含模型；截图见 `docs/images/t22-*.png` | 现行 | 2026-12-16 |
| [3D 资产索引](../assets/models/README.md) | 19 件展品与早期资产清单、可拆解装配进度、T18 精修进度（5 拆解 + 7 静态）、提示词与工具 | 现行 | 2026-12-18 |
| [backend/README.md](../backend/README.md) | 后端本地/Docker 启动、环境变量、全部接口、测试与安全说明（无鉴权、无 `.env`） | 现行 | 2026-12-16 |
| [backend/content/README.md](../backend/content/README.md) | 展厅内容清单（`exhibits.json` v6、`exhibition_presets.json`）与五条展线落位说明 | 现行 | 2026-12-16 |
| [UnityVR/README.md](../UnityVR/README.md) | Unity 版本与包、场景、脚本结构、展品系统、联调与当前限制 | 现行 | 2026-12-16 |
| [AGENTS.md](../AGENTS.md) | 给 AI 代理的强制规范：提交格式、署名、Git LFS | 现行 | 2026-12-15 |
| [CONTRIBUTING.md](../CONTRIBUTING.md) | 人类协作者的协作规范 | 现行 | 2026-12-15 |

## 基线 / 参考文档

| 文档 | 内容 | 状态 | 说明 |
| --- | --- | --- | --- |
| [PRD_v0.1.md](PRD_v0.1.md) | 需求：用户故事、MoSCoW、性能预算、展品范围、验收 | 基线 | 2026-12-16 已加「当前实现对照」：实际 19 件展品、可拆解 5 件、真机/性能项移出当前计划 |
| [团队分工.md](团队分工.md) | 四人角色职责、协作接口与初始分周任务 | 参考 | 分周任务为初始计划；实际进展见 `docs/后续制作计划.md` |
| [迭代计划_3周.md](迭代计划_3周.md) | 2026-12-14 三周迭代计划（W1 过程记录） | 历史 | W2 起由 `docs/后续制作计划.md` 接续；保留作过程记录 |
| [开题报告/方案一_沉浸式虚拟展厅.md](开题报告/方案一_沉浸式虚拟展厅.md) | 课题立项报告 | 立项 | 不随实现改动，冲突以现行文档为准 |
| [exhibit-preview.html](exhibit-preview.html) | **旧版**早期单文件 Three.js 预览（仅摆钟 / 行星齿轮 / E61 咖啡机，10 MB，不含 19 件展品）；T22 新版已完成（`exhibit-preview-v2.html`），旧页暂保留 | 旧版待用户确认删除 | 旧页未删除/未覆盖；确认后可 `git rm` 释放 10 MB |

## 存档（历史快照，`docs/archive/`）

> 过程材料用于留档与考核佐证，不再随进展修改；冲突时以现行文档为准。

| 文档 | 内容 | 日期 |
| --- | --- | --- |
| [2026-12-14 推进会材料](archive/2026-12-14_项目推进会/README.md) | 汇报顺序、演示清单与 Q&A | 2026-12-14 |
| [项目推进会演讲稿](archive/2026-12-14_项目推进会/项目推进会演讲稿.md) | 推进会逐字稿与压缩方案 | 2026-12-14 |
| [建模技术问答（早期）](archive/2026-12-14_建模技术问答.md) | 摆钟/减速器时代的建模、glb 动画、LFS、提交规范问答 | 2026-12-14 |
| [LFS 迁移后组员操作单](archive/2026-12-15_LFS迁移后组员操作.md) | 2026-12-15 Git LFS 历史迁移后旧克隆的重新克隆/重置步骤 | 2026-12-15 |

## 待确认清理项（本次不删除，需用户确认）

| 项 | 大小/位置 | 现状 | 建议 |
| --- | --- | --- | --- |
| `docs/pagoda/pagoda.glb` + `docs/pagoda/viewer.html` | 约 50 MB（LFS）+ 2.5 KB | 早期「圆明园青铜鎏金佛塔」演示残留，与宁波博物馆项目无关，仓库内无任何引用；`viewer.html` 为不完整 HTML 片段 | 建议删除（`git rm` 并释放 LFS 指针；需确认是否保留作课程素材） |
| `UnityVR/Assets/Artifacts/Pagoda/`（`pagoda.fbx`、`README_Unity.md` 及 `.meta`） | 约 56 MB（LFS） | 同一外部佛塔资产的 Unity 早期导入残留，当前脚本/场景无引用 | 建议确认后删除，避免空占 LFS 额度与污染工程 |
| `docs/exhibit-preview.html` | 10 MB（普通 Git） | **旧版预览页**（仅摆钟/齿轮/咖啡机）；T22 新版 `docs/exhibit-preview-v2.html`（55 KB，静态数据回退 + 按需加载 + 5 件实时拆解）已完成并验证，旧页暂保留不改不删 | 建议经用户确认后删除旧页 |
| `assets/models/模型提示词/模型提示词_展厅展品.md`、`…_展厅展品2.md`、`…_模型提示词样例.md` | 约 33 KB | 早期提示词写作参考/样例；旧资产 README（摆钟/减速器）仍引用其中段落 | 暂保留；如确认不再需要可移入 `docs/archive/` 或删除 |

## 代码子目录文档

| 文档 | 内容 |
| --- | --- |
| [backend/README.md](../backend/README.md) | 后端启动、环境变量、Docker、展品/换展接口、测试与安全说明（登录接口已移除） |
| [backend/content/README.md](../backend/content/README.md) | 展厅内容清单与换展预设、落位 transform |
| [UnityVR/README.md](../UnityVR/README.md) | Unity 版本、场景、脚本结构、glTFast、展品系统与联调 |
| [assets/models/README.md](../assets/models/README.md) | 19 件展品 / 早期资产 / 提示词 / `_auto` 工具 |
| [assets/models/yue_ware_lotus_cup_saucer/README.md](../assets/models/yue_ware_lotus_cup_saucer/README.md) | 早期越窑茶盏交付说明（新规范版本为 `celadon_lotus_cup_saucer/`） |

## 维护约定

1. 改了接口字段 → 更新 [API.md](API.md)；改了配置/启动方式 → 更新 [环境配置.md](环境配置.md) 与根 README。
2. 展品或进度变化 → 更新 [后续制作计划.md](后续制作计划.md)、[测试记录.md](测试记录.md) 与 [t18-refinement-plan.md](t18-refinement-plan.md)（如适用），必要时同步 [PRD_v0.1.md](PRD_v0.1.md) 的现状对照与本地 `RSI/后续制作计划.md`。
3. Unity 展品系统变更 → 更新 [unity-exhibits.md](unity-exhibits.md)；后端内容变更 → 更新 `backend/content/README.md` 并在 `exhibits.json` 递增 `version`。
4. 过期材料移入 `docs/archive/<日期>_<主题>/` 或加「历史」前缀，只加注不改写当时的表述；不直接在 docs 根目录堆历史文件。
5. 删除文档/大资产前先 `git grep` 确认无引用，并在变更清单中标注需用户确认的项。
6. 术语统一：项目名 **NB9**；方向 **沉浸式虚拟展厅**；目标设备 **PICO Neo3**；后端 **FastAPI**；大文件管理 **Git LFS**；建模工具统一写 **Blender**（早期资产交付说明保留历史原样）。
