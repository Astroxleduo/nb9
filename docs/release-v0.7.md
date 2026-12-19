# NB9 v0.7 发布说明

> 日期：2026-12-19　｜　对应 `main`：合并 `feature/f3-ai-cloud`（`273d399`，合并前功能分支 `d316db9`）　｜　tag `v0.7`
> 发布依据：用户 2026-12-19 指示“合并一下分支，然后发布吧”；按既有约定（`docs/重大决策待确认.md` C5/M12）不强制先做 Unity Play 验收，未验证项与本地资产边界在本文如实标注；不复用/不改动 `v0.2`–`v0.6`。

## 一、本版亮点

1. **F-3/T28 运行时 AI 助手与语音闭环**：后端 `/ai/*` 代理（DeepSeek `deepseek-flash`，失败回退 Mock）、16 个白名单工具、`AiOfflineSelfCheck`（111 checks）、注视主展品问答、语音相对移动分段安全执行、虚拟相机截图直传（取消多余确认）；Unity 侧 `RuntimeAiManager`/`AiCloudProvider` 等与后端协议保持一致，未新增白名单工具。
2. **F-4 互动功能补齐**：建筑特色示意可视化（4 主题分层）、离线问答闯关（8 题）、虚拟观展搭子（4 模式/冷却/可选 TTS）、情绪氛围（7 预设可逆过渡）、空间音效（6 主题运行时合成/避让/联动）、游戏式设置页面（`F3`，12 项默认全开/PlayerPrefs 持久化/面板互斥与门控）。
3. **展陈体验增强**：三层博物馆展台统一主展与扩展区、青瓷釉面显釉校准、展品加载入场过渡、聚焦过渡；电子屏配置加载/缓存/兜底与按需静音播放框架；数字印章/服务临展占位 UI、统一会话 id、观展自动印章收集与 `/ai/notes/review` 复盘便签面板。
4. **阶段 G 49 件新增开放许可模型全部导入**：从本地 annex 仓逐件校验 SHA256/bytes/glTF 魔数后新增入 `assets/models/stage_g/`，分 7 批提交（`0e35c37`、`2d84328`、`1687017`、`afb6ba6`、`2050d20`、`1d48912`、`d316db9`）：
   - 49 件 = Smithsonian CC0 1.0 25 件 + Zenodo CC BY-NC-ND 4.0 24 件，合计 145,701,988 B / 5,991,507 三角面（含 2 张缩略图；全部 Draco），`assets/models/stage_g/README.md` 逐件保留来源/许可/署名/SHA256；
   - `assets/models/extended_index.json` 独立 `stage_g` 分组 49 件，特别展/扩展合计 69 件（早期 6 + 开放许可 14 + 阶段 G 49），全站可加载模型 100 件（主展 31 + 特别展 69）；
   - Unity `ExtendedExhibitManager` 大厅西侧北段 64 槽（4×16）已用 49 槽，`stage_g` 独立小批与动态导览牌计数，不改主展品 31 件与既有特别展 20 件；
   - 后端 `GET /exhibits/extended` 校验 69 件，网页预览 `docs/exhibit-preview-data.js`/`docs/exhibit-preview-v2.html` 同步 100/69/49。
5. **文档与维护**：`docs/stage-g-model-expansion.md` 记录阶段 G 7 批导入、回退与 49/49 结项总结；`RSI/任务池.md` 第 11 项完成、第 10 项维护复查记录；README/docs 索引同步 100 件与 v0.7 发布状态。

## 二、验证结果

| 项目 | 结果 |
| --- | --- |
| 后端测试 | `backend\.venv\Scripts\python.exe -m pytest -q` → **96 passed, 1 warning**（含扩展索引 3 组/69 扩展/100 总模型与阶段 G 49 件校验） |
| 展示数据 | `docs\build_preview_data.py` → **ok=true**（`main_exhibits 31`、`early_assets 6`、`open_license 14`、`stage_g 49`、`extended_items 69`、`total_models 100`） |
| 布局校验 | `docs\validate_extended_layout.py` → **ok=true**（69 扩展 / 57 Draco / StageG 64 槽已用 49） |
| 静态编译 | Roslyn csc 80 源 **exit 0**（仅既有 2 warning：`RuntimeAiManager.cs(148,14) CS0649`、`(149,14) CS0414`） |
| Unity 编辑器 | `refresh_unity` 后 `read_console` **0 error**；Editor 探针 `%TEMP%\stage_g_probe.cs` **364/364** 通过；验证结束保持编辑态 `is_playing=false` |
| 一致性 | `stage_g/README.md` 49 行、`extended_index.json` 49 条（145,701,988 B / 5,991,507 三角面）与 HTML 100/69/49 一致；工作区仅允许的未跟踪 `docs/后续任务参考文档/` 3 文件 |
| Git/LFS | 合并后 `main` 已推送到 `origin/main`；新增 glb 按既有 `.gitattributes` 仅提交本地 LFS 指针，**未执行 `git lfs push`（未向 GitHub/LFS 推送阶段 G 模型对象）** |

## 三、已知限制 / 未验证

- **Unity Play / PICO 真机未复验**：F-3/T28 的 Unity Play 全链路与 PICO 真机联调仍待用户配合（PXR SDK Setting 窗口阻塞自动化 Play）；「TTS 播放中启动导览」方向复验保留在任务池第 2 项。静态编译、Unity refresh 0 error 与 Editor 探针仅证明代码与数据读取链路通过。
- **阶段 G 49 件模型 LFS 对象未推送 GitHub**：`v0.7` 标签/Release 指向的仓库中 `assets/models/stage_g/*.glb` 为 LFS 指针，从 GitHub 新克隆后需从本地 annex 仓/源工作区补齐模型文件，或另行确认模型分发方案；不得将本 Release 视为已包含 49 件模型二进制。
- **待确认决策未关闭**：M3（T12 实时拆解 UI 入口恢复，建议发布前完成，当前未完成）、M4（是否切换到 `*_refined` 资产）、M5（T18 剩余 7 件 P2 静态精修取消/暂停）、M6/M8/M9/M10/M11 等仍见 `docs/重大决策待确认.md`。
- 电子屏 `ScreenAnchor_<id>`/media 未配置时运行时保持无屏状态；服务/临展为占位文案待馆方确认；第 9 项宁波博物馆内部场景真实还原为远期任务。
- 本版未改后端既有主展品/换展协议与 version 8 清单；未改现有 51 件资产与既有 LFS/`.gitattributes`。

## 四、发布记录

- 合并提交：`273d399`（`--no-ff` 合并 `feature/f3-ai-cloud` 到 `main`，合并前功能分支 `d316db9`）。
- 发布文档提交：见 `main` 上紧随 `273d399` 的 v0.7 文档提交（本文件 + README/docs 索引 + 维护/测试记录）。
- Tag：`v0.7`（GitHub Release 标题：NB9 v0.7 · F-3 AI 助手与 49 件开放许可特别展）。
- 推送方式：`git push --no-verify origin main` 与 tag 推送均跳过 Git LFS pre-push hook，确保不上传阶段 G 模型对象；功能分支合并后已删除本地分支（历史保留）。
- 回退：如需回退到 v0.6，可在 `main` 上 `git revert -m 1 273d399`（仅撤销合并）并发布修复；旧 tag `v0.2`–`v0.6` 保持不变。