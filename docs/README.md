# 文档导航（先看这里）

> 文档曾被自动迭代记录堆得很长；2026-12-19 已按用途归档到 `design/`、`planning/`、`maintenance/`、`releases/`，顶层只保留最常用的 5 篇。  
> 当前基线：**v0.9**、主展品 31 + 特别展 77 = 108 件模型、语音导览 108 条、pytest 98。

## 一、先读这几篇（按顺序）

| 顺序 | 文档 | 适合谁 | 读完能知道什么 |
| --- | --- | --- | --- |
| 1 | [使用手册.md](使用手册.md) | 所有人（演示/使用优先） | 项目功能、后端/网页/Unity 启动、键鼠与 VR 操作、AI/语音/设置用法、常见问题、剩余任务 |
| 2 | [新成员上手.md](新成员上手.md) | 新协作者 / 开发 | 安装工具、克隆（LFS + git-annex）、目录职责、后端/Unity 跑起来、协作流程 |
| 3 | [架构说明.md](架构说明.md) | 开发 / 维护 | 系统组成、前后端与 Unity 数据流、存储/部署/限制 |
| 4 | [API.md](API.md) | 前后端联调 / 测试 | 接口契约、错误码、换展/扩展/AI/音频/印章等接口 |
| 5 | [../README.md](../README.md) | 第一次打开仓库的人 | 项目简介、快速开始、项目结构、协作规范 |

> 只想快速了解“怎么用”：看完第 1 篇即可；只想继续开发：第 2 + 3 + 4 篇。

## 二、按目录找文档

### 顶层（常读）

| 文档 | 内容 |
| --- | --- |
| [README.md](README.md) | 本导航页 |
| [使用手册.md](使用手册.md) | 完整使用说明（功能、操作、启动、运维、剩余任务） |
| [新成员上手.md](新成员上手.md) | 环境准备、克隆、启动、协作流程、验证记录 |
| [架构说明.md](架构说明.md) | 架构、模块职责、数据流、部署与边界 |
| [API.md](API.md) | 后端接口契约与变更记录 |

### `design/`：功能设计与专题说明

| 文档 | 内容 |
| --- | --- |
| [unity-exhibits.md](design/unity-exhibits.md) | Unity 展品系统、分批加载、特别展/Draco、语音导览、场景陈设与验证 |
| [museum-multihall-partitions.md](design/museum-multihall-partitions.md) | 多展厅空间隔断与叙事提升方案（隔墙/门洞/门楣、五厅问题与下一章、AI/寻路兼容） |
| [runtime-ai-assistant-design.md](design/runtime-ai-assistant-design.md) | 运行时 AI 助手 F-1 设计（架构/时序/安全/权限/验收） |
| [runtime-ai-cloud-integration.md](design/runtime-ai-cloud-integration.md) | F-3 云接入实施记录（DeepSeek 代理、知识检索、预算熔断、降级、客户端） |
| [ai-instruction-pipeline.md](design/ai-instruction-pipeline.md) | AI 指令理解与执行机制：本地规则、云端语义、工具校验、多展厅与多轮澄清、回退行为 |
| [runtime-ai-provider-comparison.md](design/runtime-ai-provider-comparison.md) | AI 供应商/语音管道选型对比与隐私确认项（历史选型参考） |
| [stage-g-model-expansion.md](design/stage-g-model-expansion.md) | 阶段 G 49 件模型扩充、7 批导入、许可与回退记录 |
| [museum-interior.md](design/museum-interior.md) | 宁波博物馆内部调研与场景还原方案（远期任务第 9 项参考） |
| [museum-interior-restoration.md](design/museum-interior-restoration.md) | 内部场景还原多阶段执行方案、阶段 0 布局规范与每阶段提示词（分支 `feature/museum-interior`） |
| [electronic-screens-content.md](design/electronic-screens-content.md) | 7 块电子屏的内容规划、时长分镜、触发方式与落地顺序 |
| [t18-refinement-plan.md](design/t18-refinement-plan.md) | T18 精修基线与逐件记录（当前暂停新增建模） |
| [audio-scripts.md](design/audio-scripts.md) | 108 条语音导览口播稿（31 主展详版 + 77 扩展简版）与时长说明 |
| [git-annex-asset-plan.md](design/git-annex-asset-plan.md) | 阶段 G 的 git-annex 资产仓操作与给协作者分发流程 |
| [git-annex-assets.md](design/git-annex-assets.md) | git-annex 托管资产全量清单（57 件：阶段 G 49 + 任务池第 15 项 8 模型）、许可与给协作者拷贝/校验手册 |
| [assets.md](design/assets.md) | 大资产策略、Git LFS 现状与网盘/附件说明 |
| [原型说明.md](design/原型说明.md) | 早期产品原型说明（历史参考） |

### `planning/`：计划、决策与团队

| 文档 | 内容 |
| --- | --- |
| [后续制作计划.md](planning/后续制作计划.md) | 阶段计划、已落地记录与后续排期（含大量迭代日志，按需搜索） |
| [后续任务推进分析.md](planning/后续任务推进分析.md) | 参考文档盘点、已落地增量与下一步顺序 |
| [重大决策待确认.md](planning/重大决策待确认.md) | M/C/AI-C 编号决策记录与仍待确认事项 |
| [PRD_v0.1.md](planning/PRD_v0.1.md) | 需求基线（含当前实现对照，历史版本参考） |
| [团队分工.md](planning/团队分工.md) | 角色职责与协作接口 |

### `maintenance/`：维护、测试与工具

| 文档 | 内容 |
| --- | --- |
| [项目维护规范.md](maintenance/项目维护规范.md) | 维护检查清单、安全边界、命名/归类规则与输出格式 |
| [维护记录.md](maintenance/维护记录.md) | 历次维护的检查结论/改动/风险记录 |
| [测试记录.md](maintenance/测试记录.md) | pytest、网页、Unity Play、文档/数据校验记录（很长，按编号查） |
| [工具与能力清单.md](maintenance/工具与能力清单.md) | Unity MCP、Blender、Chrome、pytest 等工具用法与端口/路径 |

### `releases/`：发布说明（按版本查）

| 文档 | 内容 |
| --- | --- |
| [release-v0.9.md](releases/release-v0.9.md) | 当前最新版：博物馆内部场景还原（V2 二层/中庭 + V3 巨墙 + V4 北侧大厅钢琴岛）、8 件开放许可模型与 T12 拆解补全 |
| [release-v0.8.md](releases/release-v0.8.md) | v0.8：100 条语音导览、Unity 自由换展、展台/封面优化与使用手册 |
| [release-v0.7.md](releases/release-v0.7.md) | v0.7：F-3 AI 助手、F-4 互动、阶段 G 49 件与 git-annex 分发 |
| [release-v0.6.md](releases/release-v0.6.md) | v0.6：Unity/VR 语音导览 |
| [release-v0.5.md](releases/release-v0.5.md) | v0.5：网页语音导览播放器 |
| [release-v0.4.md](releases/release-v0.4.md) | v0.4：早期版本记录 |

### 其他目录与数据文件（一般不用通读）

| 路径 | 内容 |
| --- | --- |
| `audio/` + [audio-scripts.json](audio-scripts.json) | 31 条离线导览 mp3 与口播稿 JSON（程序使用，勿随手改） |
| `images/` | 文档/验证截图资源 |
| `schemas/` | 运行时 AI 状态快照 JSON Schema |
| [runtime-ai-tools.json](runtime-ai-tools.json) | 16 个 AI 白名单工具定义（后端与 Unity 读取，勿移动） |
| `exhibit-preview-v2.html` + `exhibit-preview-data.js` | 网页全模型图鉴（108 件）与静态回退数据 |
| `index.html` | 网页入口页 |
| `build_preview_data.py` / `validate_*.py` | 展示数据生成与布局/语音校验脚本 |
| `开题报告/` | 课程开题材料 |
| `后续任务参考文档/` | 用户提供的参考需求（含部分未跟踪文件，只读参考） |
| `archive/` | 已归档的历史文档与旧操作说明（旧链接可能失效，属正常） |

## 三、读不过来时怎么选

- **只要演示/答辩**：看 [使用手册.md](使用手册.md) + [release-v0.8.md](releases/release-v0.8.md)。
- **要接手开发**：看 [新成员上手.md](新成员上手.md) + [架构说明.md](架构说明.md) + [API.md](API.md)。
- **要继续做 AI/特别展**：看 [design/runtime-ai-cloud-integration.md](design/runtime-ai-cloud-integration.md) + [design/unity-exhibits.md](design/unity-exhibits.md) + [planning/重大决策待确认.md](planning/重大决策待确认.md)。
- **要查某次改动/验证**：直接搜索 [maintenance/维护记录.md](maintenance/维护记录.md) 或 [maintenance/测试记录.md](maintenance/测试记录.md)；不用顺序通读。
- **历史版本与旧文档**：`releases/release-v0.4`–`v0.6`、`planning/PRD_v0.1.md`、`design/原型说明.md`、`archive/`、`开题报告/` 均只作历史参考，不反映当前实现。

> 规则：文档描述以当前代码与测试为准；历史文档中的旧数字（如 v0.4/v0.6 时的 20 扩展、51 模型、pytest 54/77）保留作记录，不代表现状。
