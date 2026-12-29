# NB9 v0.10 发布说明

> 日期：2026-12-29　｜　代码基线：`main` `ffe82ac`（PR #24 合并后；发布文档提交打 annotated tag `v0.10`）　｜　tag `v0.10`
> 发布依据：2026-12-29 用户指示「先跳过 PICO Neo 3 真机验收，继续完成后续内容」并连续「继续完成」；按既有约定，未实测项在本文如实标注；不复用/不改动 `v0.2`–`v0.9`。

## 一、本版亮点

1. **动态展厅与可定制布展系统（P0–P3 全链路）**：
   - 配置 `backend/content/dynamic_halls.json`（`version=2`，2 个示例厅：青瓷与银作 4 件、史前文明 5 件；上限 8 厅 / 单厅 12 件），支持静态/动态展台、单展位换模型、换配音、摆位/台型/故事/主展配置。
   - 后台页 `GET /admin/dynamic-halls`（单文件无外部依赖）：勾选自由组合展品 + 自定义主题一键成厅、5 套主题模板、复制新厅、批量补全、口播稿生成、AI 策展草案与 AI 重写文案、配置导出/导入、写令牌与权限状态；保存后 Unity 通过版本探针/轮询实时同步。
   - Unity 动态厅运行时：独立分馆原点 `(60,-40)` 按 14 m 间距生成、静态展台按厅缓存、动态展台对象池复用、删除厅清理缓存、AI 上下文与前往支持；史前厅入口动线重排为左右两列 + 中轴尽头焦点（通道约 2.08–2.35 m，直行 8.59 m 无阻挡），动态厅名牌/故事牌内退避免入口裁切。
   - 多展厅基础：5 个默认常设厅（河姆渡·民俗、越窑青瓷、青铜银器、明清竹刻、圆明园兽首）+ 共享隔断 `_HallPartitions`，`HallManager` 按厅加载与切换，AI 支持点名称/语义切厅。
2. **Unity 走查缺陷修复与静态厅性能优化（PR #18–#22）**：
   - 全功能 Play 走查报告与修复：答题/氛围选项恢复可见；HUD 与拆解/注视/音乐条互斥并修正叠字；切厅后厅名与热点同步；注视高亮不再整模发白；自由换展目标正确；AI 介绍展品返回简介正文；AI 面板字号按屏幕高度缩放、底部增加安全间距。
   - 静态厅首轮性能优化：新增 `ExhibitMeshCombiner.cs` 按材质合并单材质静态网格（展品、扩展/换展实例化与隔断），河姆渡厅 renderers 1123→约 170、batches **10,212→2,788（-73%）**、setPassCalls 7,488→1,894、shadowCasters 1,570→676；编辑器 4 s 采样帧率 **约 37→141 fps**（青瓷约 128、动态史前约 198）。
   - 注视提示上移到桌面底部热点栏上方；拆解时接管 HUD 并动态计算标题卡高度。
3. **语音导览主展全覆盖（108→109 条）**：
   - 补齐 `qiangong_bed` 千工床 226 字口播稿与 48.918 秒离线 MP3（64 kbps 单声道 44.1 kHz，391,880 B，LFS）；同步 `audio-scripts.json`、`voice_index.json`、口播稿 Markdown、网页图鉴内嵌回退文本、后端测试与文档计数。
   - 当前 **109 条**语音（32 主展详版 + 77 扩展简版），`validate_audio_scripts.py` 与 `validate_audio_index.py` 均 `ok:true`；`GET /audio/guides` 返回 109 条全部可用。
4. **工程与文档治理**：
   - 新增 `docs/validate_docs_consistency.py`：由配置动态计算主展/展板/扩展/展厅/动态厅/模板/语音计数，校验语音索引与 MP3 一致性、10 份现行文档基线数字并拦截旧口径；已接入 `.github/workflows/backend.yml`（`docs/**` 变更也触发）。
   - 现行文档统一到 32 主展 + 12 展板 / 77 扩展 / 109 可加载模型 / 109 语音 / 5 默认厅 + 2 动态厅 / pytest 124 passed；新增走查报告 `docs/planning/Unity全功能走查与待优化分析_2026-12-29.md` 与项目现状/后续完善清单。

## 二、验证结果

| 项目 | 结果 |
| --- | --- |
| 后端测试 | `backend/.venv/Scripts/python.exe -m pytest backend/tests -q` → **124 passed** |
| 语音校验 | `docs/validate_audio_scripts.py` → `ok:true`（109 条：32 主展 + 77 扩展）；`docs/validate_audio_index.py` → `ok:true`（109 条，25,534,527 B，18.674–48.918 s） |
| 文档基线校验 | `docs/validate_docs_consistency.py` → `ok:true`（32/12/77/109/5/2/5/109/32） |
| 动态厅测试 | `pytest backend/tests/test_dynamic_halls.py -q` → **19 passed** |
| Unity 编译/Play | Unity 2022.3.62f3c1 重编译无项目 Error；Play 复测答题/氛围/切厅/注视/拆解/自由换展/AI 简介与面板、静态厅网格合并外观、动态厅入口布局；Console 无项目脚本错误（仅 MCP 截图工具伪影）；`ExhibitAudioGuide.CatalogCount=109` |
| 在线接口 | `GET /audio/guides?q=千工床` 返回 1 条且 `has_audio=true`；`HEAD /assets/docs/audio/qiangong_bed.mp3` 200 |
| Git/LFS | 本版相对 `v0.9` 共 85 个提交、428 个文件变更；语音/截图/模型 LFS 增量随 `main` 上传；阶段 G 49 件与任务 15 模型二进制仍由本地 `nb9-assets-annex` 托管，不入 nb9 Git/LFS |

## 三、已知限制 / 未验证

- **PICO Neo 3 真机与 APK 未验收**：按用户 2026-12-29 明确指示跳过；当前工作区无 `NB9-VR.apk`，真机帧率/发热/内存、动态厅对象池真机表现与语音真机播放待有设备时复测。
- **性能**：编辑器 Play 帧率不等同 PICO 真机；`_VR_InteriorMood` 建筑合并网格约 330 万三角形仍高，`_VR_Setup`/`宁波博物馆` 零散静态件与光源可继续收敛。
- **视觉一致性**：竹刻厅右上屋顶开口灰洞、青瓷/兽首/河姆渡局部白块过曝、青铜厅前景铜钺近黑、兽首厅偏暗、特别展灰墙像工地，未在本版处理。
- **电子屏**：`screens.json` 7 块屏仍 `media/poster=null` 且场景无 `ScreenAnchor_<id>`，`ScreenManager displays=0`；`ScreenDisplay` 已支持静态占位，后续需布锚点/配置媒体。
- **内容与交互复核**：`qiangong_bed` 语音未人工试听；数字印章目录仍有 29/32 缺口，服务/临展 5 条 `verified=false`，观展复盘未启动；其余 4 件可拆解展品（`celadon_chicken_ewer`、`silver_pagoda`、`silver_palace`、`bamboo_deer_cup`）与其余门、语音暂停状态、答题真实鼠标通关路径未逐项复测。
- **动态厅边界**：口播稿接口仅生成文字稿/TXT、不生成音频；写接口为单令牌无并发版本锁/操作审计；后台无撤销重做/3D 预览；AI 文案为教学示意草案需人工校对。

## 四、发布记录

- 代码基线：`main` `ffe82ac`（PR #24 合并后）；本发布说明提交后打 annotated tag `v0.10`。
- Tag：`v0.10`（GitHub Release 标题：NB9 v0.10 · 动态展厅全链路、走查修复与 109 条语音全覆盖）；`v0.2`–`v0.9` 保持不变。
- GitHub Release：https://github.com/Astroxleduo/nb9/releases/tag/v0.10
- 回退：如需回退，可在 `main` 上对 v0.9..v0.10 范围提交做 revert 后发布补丁；旧 tag 不受影响；Unity 场景仍可用菜单 ⑦b 回退内部场景基线。