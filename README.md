# NB9 · 元宇宙技术基础期末项目

> 面向 PICO 一体机的「宁波博物馆」原型沉浸式虚拟展厅（Unity VR 客户端 + Python FastAPI 后端）。
> 《元宇宙技术基础》课程设计，4 人小组协作完成。

## 项目简介

以宁波博物馆为原型的沉浸式虚拟展厅：观众可在桌面 / PICO 中漫游、拾取查看 **38 件主展品**（20 件宁波展品 + 12 件圆明园兽首 + 6 件吉金礼器厅青铜重器）与 12 块展板；网页端可浏览 **107 件可加载模型**（主展 38 + 开放许可/特别展 69；另归档课程早期 6 件）与 **113 条离线语音导览**（38 件主展详版 + 75 件扩展/归档简版）。布展方可在后端配置 **6 个默认常设展厅**，也可在后台自由组合展品、动态生成主题展厅（静态/动态展台、摆位、配音、故事文字），改配置后前端与 Unity 自动同步，不重打 APK 即可更新内容。展品均为教学示意性复刻，不对应馆藏真品；5 件推测复原兽首均标注「推测复原，非文物实测」。

- 完整文档入口：[docs/README.md](docs/README.md)
- **项目现状与后续完善清单**：[docs/planning/项目现状与后续完善清单.md](docs/planning/项目现状与后续完善清单.md)
- **R54 全功能走查（最新）**：[docs/planning/Unity全功能走查与待优化分析_2026-12-31_R54.md](docs/planning/Unity全功能走查与待优化分析_2026-12-31_R54.md)
- **后续完善分析与路线图（R55）**：[docs/planning/项目后续完善分析与路线图_2026-12-31_R55.md](docs/planning/项目后续完善分析与路线图_2026-12-31_R55.md)
- 后续计划与迭代记录：[docs/planning/后续制作计划.md](docs/planning/后续制作计划.md)
- 待确认重大决策：[docs/planning/重大决策待确认.md](docs/planning/重大决策待确认.md)
- 定期维护规范与记录：[docs/maintenance/项目维护规范.md](docs/maintenance/项目维护规范.md) · [docs/maintenance/维护记录.md](docs/maintenance/维护记录.md)
- 3D 资产索引：[assets/models/README.md](assets/models/README.md)

## 当前状态（2026-12-31，R54 走查 / R55 文档整理后）

| 模块 | 现状 |
| --- | --- |
| 后端 | FastAPI，`exhibits.json` **v9 / 38 件主展品 + 12 展板**，**14 套换展预设**，6 批 7/7/6/7/5/6；扩展接口 `GET /exhibits/extended`（69 件活跃：开放许可 12 + 阶段 G 47 + 任务池第 15 项 8 + 2026 新作特别展 2；另有归档区 archived 课程早期 6 件）；6 个默认厅 `GET /halls`；**动态展厅** `GET/POST /dynamic-halls`（6 个示例厅、单展位 PATCH、模板/批量/AI 草案/口播稿/导出导入/权限状态）；电子屏 `GET /screens`（7 块屏：6 块 12 秒 H.264 预渲染循环视频+海报，1 块公共同步实时镜像）；语音导览 `GET /audio/guides`（113 条：38 主展详版 + 75 扩展/归档简版）；本地便签/数字印章/复盘/统计 `/ai/notes*`、`/ai/stamps*`、`/ai/stats`；离线语音 `/assets/docs/audio/{file}`；`pytest 121 passed`（`--ignore=backend/tests/test_screens.py`，排除既有脏测试文件；本轮文档整理按要求未重新启动后端）；登录/用户系统暂缓，动态厅写接口可选 `NB9_DYNAMIC_HALLS_TOKEN` |
| 多展厅与动态布展 | 默认 6 厅（河姆渡·民俗 4 / 越窑青瓷 8 / 青铜银器 4 / 明清竹刻 4 / 圆明园兽首 12 / 吉金礼器 6）带主题故事、本章问题/下一章提示与 `_HallPartitions` 实体隔断（1351 节点 / 143 Collider；2026-12-30 起一层四厅扩为 4 条 11×51 m 纵厅 + 共享廊道 + 中轴出口，兽首厅迁至二层东厅 14×38 m，总面积约 2,916 ㎡；2027-01-01 R79 已移除二层连接桥并恢复大楼梯平台东沿原栏杆与半开放露台动线；R80 将二层西侧空展厅正式改造为第六常设厅「吉金礼器厅」）；**后台页 `http://127.0.0.1:8000/admin/dynamic-halls`** 支持勾选 1–12 件展品一键成厅、主题模板（5 套）、复制/批量补全、单展位换模型/换配音/静态或动态展台/摆位/故事、SVG 拖拽布展、实时预览、口播稿、AI 策展草案与文案重写、配置导出/导入、令牌管理；默认 6 个示例厅：`dyn_celadon_silver`（4 件）、`dyn_prehistoric`（5 件）、`dyn_ningbo_life`（4 件）、`dyn_bamboo_ink`（4 件）、`dyn_zodiac`（12 件）、`dyn_tea_celadon`（6 件），上限 8 厅；后台保存后前端每 1.5 s 自动同步，Unity 通过版本探针 2.5 s 内感知更新 |
| Unity 客户端 | Unity 2022.3.62f3c1 + PICO SDK + glTFast 6.4.0 + 嵌入式 Draco 5.2.0；`SampleScene` 单场景；6 默认厅 + 6 动态厅统一目录，动态厅独立分馆原点生成地面/墙体/梁架/灯光/名牌与故事牌，静态台缓存 + 动态展台对象池，支持单展位配音覆盖与 AI `switch_hall` 动态厅上下文；内部场景还原（V2 二层/中庭、V3 巨墙、V4 北侧大厅钢琴岛，R33/R34/R45 按要求恢复原始大框架/室外连通/不封顶）已并入；E-4 语音导览、F-2 离线 Mock、F-3 DeepSeek 云接入、F-4 互动/印章/情绪氛围、7 件实时拆解、14 套整批换展、R52 起 PICO 左右转盘与 R57/R58 摇杆长按触发/键位设置/6 页键位教程（默认长按左摇杆 L3 导航、长按右摇杆 R3 工具，R58 长按阈值 0.22s、轮盘死区 0.35/回中 0.18s 取消/B·Y 取消、B·Y 默认 0.35s 内双击回正，可在快捷功能面板第 10/11 项改 5 项键位设置与看教程）等已实现；R54 编辑器 Play 实测 11 厅/全功能全部走通、无 P0 崩溃，估分 **84–88（取中 86）**，主要待优化为动态厅/河姆渡动线穿模、北大厅/入口/二层桥/特别展/四纵厅中段视觉收口、HUD 细节与性能；**PICO Neo 3 真机与性能复测仍待设备/按用户要求跳过**；详见 [R54 报告](docs/planning/Unity全功能走查与待优化分析_2026-12-31_R54.md)、[R55 路线图](docs/planning/项目后续完善分析与路线图_2026-12-31_R55.md) 与 [docs/design/unity-exhibits.md](docs/design/unity-exhibits.md) |
| 3D 资产与音频 | 主展 38（宁波 20 + 圆明园兽首 12 + 吉金礼器 6）+ 活跃扩展/特别展 69（开放许可 12 + 阶段 G 47 + 任务池第 15 项 8 + 2026 新作特展 2）= **107 件可加载模型**（另有已归档课程早期机械/器物 6 件，不进入 Unity）；113 条离线 MP3 导览（38 主展详版 + 75 扩展/归档简版；含 `qiangong_bed` 专属语音）；阶段 G 49 件与任务 15 模型不入 nb9 git 历史，由兄弟仓 `nb9-assets-annex` 分发；R49/R50 七件主展品已用 Blender MCP 实时优化为 `*_optimized_v2.glb`（配色/浮雕/器形二次精修，保留原模型与 R49 版本） |
| 网页展示 | `docs/exhibit-preview-v2.html` + `docs/exhibit-preview-data.js`：活跃全模型图鉴 **107 件**（静态快照尚未重生成，当前内容以后端与 Unity 为准；主展 38 + 特别展 69，另有「归档 · 6」标签展示课程早期资产），支持搜索/分类/详情懒加载/11 件实时拆解（含银殿 2026 专属/经典旧版与 4 件 2026 新作实时拆解动画）、113 条语音导览播放器（字幕高亮/倍速/移动端迷你条/不可用回退），API 与静态回退均可 |
| 文档与发布 | `v0.4`–`v0.11` 已发布（最新 `v0.11`，2027-01-01：2026 新作接入与实时拆解、PICO 电子屏 A+B 修复、PICO 真机全功能走查与配图游玩流程、AI 会话限流滚动窗口修复；R47–R74 能力均纳入本版）；现行文档基线 38 主展/69 活跃扩展 + 6 归档/107 可加载模型/113 语音/11 实时拆解/6 常设厅 + 6 动态厅/14 预设/122 passed（排除本地未提交的 `test_screens.py` WIP）；R54 全功能走查与 R55 后续路线图已入库；历史快照保留在 `docs/releases/`、`docs/archive/` 与测试/维护记录中 |

## 快速开始

### 0. 克隆（含 Git LFS）

```bash
git clone git@github.com:Astroxleduo/nb9.git
cd nb9
git lfs install
git lfs pull
```

> 阶段 G 49 件模型（`assets/models/stage_g/` 的 49 个 glb + 2 张缩略图）不在 GitHub/LFS 中，需从兄弟仓 `nb9-assets-annex`（git-annex）或团队网盘补齐到 `assets/models/stage_g/<id>/<原文件名>`，不要 `git add`；流程见 [docs/design/git-annex-assets.md](docs/design/git-annex-assets.md) 与 [docs/releases/release-v0.7.md](docs/releases/release-v0.7.md) 第 5 节。

### 1. 后端与动态展厅后台

```bash
cd backend
python -m venv .venv
source .venv/bin/activate          # Windows: .venv\Scripts\Activate.ps1
pip install -r requirements.txt
uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
```

或根目录 `docker compose up --build -d`。验证：`http://127.0.0.1:8000/ping`、`/docs`、`/exhibits`、`/dynamic-halls`；动态展厅后台：`http://127.0.0.1:8000/admin/dynamic-halls`。测试：`cd backend && .venv\Scripts\python.exe -m pytest -q --ignore=tests\test_screens.py`（Windows；当前基线 **121 passed**，排除既有脏 `test_screens.py`；本轮文档整理按要求未启动后端复跑）。

### 2. Unity 客户端

1. 用 Unity 2022.3.62f3c1 打开 `UnityVR/`，加载 `Assets/Scenes/SampleScene.unity` 运行；展品/特别展/多展厅/语音导览/动态厅系统运行时自动挂载，不改场景 YAML。
2. 确保后端运行（默认 `http://127.0.0.1:8000`；由 `Nb9Backend` 读取 `NB9_BACKEND_URL`、`persistentDataPath/nb9_backend_url.txt`、`Resources/nb9_backend.json` 或默认值）；离线时回退本地缓存，旧缓存可能导致只显示部分模型。
3. 桌面调试：`E`/`F`/左键交互，`Esc` 关闭面板，`F1` 放大观察帮助，`F2` AI 助手，`F5` 按住语音提问（`V` 别名），`F4` 自由换展（单件 / 整批 **14 套预设**，含 4 套特别展主题，可对 AI 说「换一批唐宋茶事」）；头显端键位、左右手长按转盘与世界空间 UI 见 `docs/design/unity-exhibits.md` 与 `docs/design/vr-controller-and-radial-menu.md`。

### 3. 网页展示

本地起后端后打开 `docs/exhibit-preview-v2.html`（或 `python -m http.server` 于仓库根访问 `/docs/exhibit-preview-v2.html`）；也可直接打开静态快照离线查看。旧版 `exhibit-preview.html` 已删除。主展品详情页支持语音导览播放与字幕高亮，断网/缺音频时显示「音频不可用」。

### 4. 定期维护

每完成阶段或合并前按 [docs/maintenance/项目维护规范.md](docs/maintenance/项目维护规范.md) 检查项目结构、核心模块、依赖、文档一致性与散乱/临时文件；不改现有功能。每次维护在回复与 [docs/maintenance/维护记录.md](docs/maintenance/维护记录.md) 中列出**已修改文件 / 主要变更 / 仍需人工确认的问题**。

## 项目结构

```text
nb9/
├── UnityVR/                 # Unity 客户端（Assets/Scripts/Exhibits、AI、Player、UI；Packages 含 Draco/glTFast）
├── backend/                 # FastAPI（app/、content/、tests/、README.md）
├── assets/models/           # 3D 资产：20 宁波 + 12 兽首 + 14 开放许可 + 6 早期 + stage_g 49 + task15 8
├── docs/                    # 现行文档、展示页、schema、截图、归档（索引见 docs/README.md）
├── tools/                   # 可复现工具脚本
├── RSI/                     # 本地自动循环与工具（不入库，见 docs/maintenance/工具与能力清单.md）
├── AGENTS.md / CONTRIBUTING.md
└── README.md
```

## 协作规范

- 从 `main` 新建 `feature/xxx`、`fix/xxx`、`docs/xxx` 分支；按显式路径 `git add`，禁止 `git add -A/.`；不提交 `RSI/`、`.blend`、`.mp4`、`docs/reports/`、未确认 `.meta`；既有资产及贴图/音频/PNG 走 LFS，阶段 G 49 件与任务 15 模型由兄弟仓 `nb9-assets-annex` 管理、不入 nb9 历史。
- 提交信息 `<type>(<scope>): <subject>`，中文简明；功能分支验证后合并 `main` 并删除分支；重大更新完成并验证后可新建 tag/Release（计入文档，不复用旧 tag）。
- 每次完成阶段/维护后按 [docs/maintenance/项目维护规范.md](docs/maintenance/项目维护规范.md) 同步 README 与相关文档，并记录已修改文件、主要变更与仍需人工确认的问题。
- 使用手册见 [docs/使用手册.md](docs/使用手册.md)；工具与 MCP（Unity MCP / Blender / Chrome / pytest）见 [docs/maintenance/工具与能力清单.md](docs/maintenance/工具与能力清单.md)；新成员见 [docs/新成员上手.md](docs/新成员上手.md)；接口见 [docs/API.md](docs/API.md)；后续完善优先级见 [docs/planning/项目现状与后续完善清单.md](docs/planning/项目现状与后续完善清单.md)。