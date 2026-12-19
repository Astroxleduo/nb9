# NB9 · 元宇宙技术基础期末项目

> 面向 PICO 一体机的「宁波博物馆」原型沉浸式虚拟展厅（Unity VR 客户端 + Python FastAPI 后端）。
> 《元宇宙技术基础》课程设计，4 人小组协作完成。

## 项目简介

以宁波博物馆为原型的沉浸式虚拟展厅：观众可在桌面 / PICO 中漫游、拾取查看 31 件主展品与 12 块展板，网页端可浏览全部 108 件可加载模型（主展 31 + 开放许可 14 + 课程早期 6 + 阶段 G 49 + 任务池第 15 项 8）；布展方通过后端清单与换展接口更换展品，不改 APK 即可更新内容。展品均为教学示意性复刻，不对应馆藏真品；5 件推测复原兽首均标注「推测复原，非文物实测」。

- 完整文档入口：[docs/README.md](docs/README.md)
- 后续计划与排期：[docs/planning/后续制作计划.md](docs/planning/后续制作计划.md)
- 待确认重大决策：[docs/planning/重大决策待确认.md](docs/planning/重大决策待确认.md)
- 定期维护规范与记录：[docs/maintenance/项目维护规范.md](docs/maintenance/项目维护规范.md) · [docs/maintenance/维护记录.md](docs/maintenance/维护记录.md)
- 3D 资产索引：[assets/models/README.md](assets/models/README.md)

## 当前状态（2026-12-19）

| 模块 | 现状 |
| --- | --- |
| 后端 | FastAPI，`backend/content/exhibits.json` **v8 / 31 件主展品 + 12 展板**，7 个换展预设，5 批 7/7/5/7/5；扩展接口 `GET /exhibits/extended`（77 件：早期 6 + 开放许可 14 + 阶段 G 49 + 任务池第 15 项 8）；电子屏只读配置 `GET /screens`（7 块占位屏）；语音导览清单 `GET /audio/guides`（108 条，31 主展详版 + 77 扩展简版）；服务/临展占位清单 `GET /service/info`；本地便签/复盘 `/ai/notes*`、本地数字印章 `/ai/stamps*`、只读统计 `GET /ai/stats`；离线语音导览 `/assets/docs/audio/{file}` 与 `/assets/audio-scripts.json`；`pytest 98 passed`；登录/用户系统暂缓 |
| Unity 客户端 | Unity 2022.3.62f3c1 + PICO SDK + glTFast 6.4.0 + 嵌入式 Draco 5.2.0；主厅每批 3 件、最多驻留 2 批（约 6 件）；特别展 77 件（早期 6 + 开放许可 14 + 阶段 G 49 + 任务池第 15 项 8；阶段 G 与任务 15 共用大厅西侧北段 64 槽（4×16）独立小批，已用 57 槽；含入口大厅 2 台 E61 咖啡机与落地摆钟场景陈设），阶段 G 与 F-3 联调仍以静态编译/Editor 探针为准，Play/PICO 待复验；展台四种造型与高低错落、展品展示尺寸分档；E-4 语音导览（`ExhibitAudioGuide.cs`，108 条：31 件主展详版 + 77 件扩展简版 + 信息面板/放大观察/世界空间字幕）；展厅自由换展（`ExhibitSwapController.cs`：入口自由换展台 + F4 面板把任意已加载展台换成 108 件任意模型 + AI 助手本地换展命令 + 恢复原展品，Roslyn 静态编译通过、Play 待复验）；F-1 运行时 AI 助手设计完成；F-2 离线 Mock 助手、F-3 离线增强与 F-3 云接入（DeepSeek `deepseek-flash` 经后端代理、失败回退 Mock）已实现，Unity Play/PICO 真机待验证；内部场景还原（`feature/museum-interior` 已并入 `main`）：`MuseumInteriorSetup.cs` 菜单 ⑦ 幂等生成 7 分区/47 摆放点、入口 `AtmosphereFill`、二层/中庭 `V2`、大厅 `V3_HallLandmark` 巨型瓦爿墙、北侧大厅 `V4_NorthHall` 钢琴岛，静态合并后根 489 Renderer / 实时灯 2 盏无阴影（场景为本地生成态，克隆后需跑菜单 ⑦；详见 [docs/design/museum-interior-restoration.md](docs/design/museum-interior-restoration.md)）；详见 [docs/design/unity-exhibits.md](docs/design/unity-exhibits.md) |
| 3D 资产与音频 | 19 件宁波展品 + 12 件圆明园兽首（主展） + 14 件开放许可 + 6 件早期资产 + 阶段 G 49 件开放许可 + 任务池第 15 项 8 件开放许可教学示意（共 108 件可加载模型）；108 条离线 MP3 导览（LFS，合计 25,142,647 B ≈ 23.98 MiB；31 条主展详版 + 77 条扩展简版）；11 个候选模型已归档入库 `assets/models/incoming_2026-12-18/`（仅存档、未接入展项/清单、许可待确认）；`assets/models/十二生肖雕塑.blend` 本地保留不入库；T18 精修 5 件拆解 + 7 件静态已另存，未覆盖原件；阶段 G 49 件（25 件 Smithsonian CC0 + 24 件 Zenodo CC BY-NC-ND，145,701,988 B / 5,991,507 三角面）独立存于本地 annex 仓并复制入 `assets/models/stage_g/`；模型 glb 与 2 张缩略图**不纳入 nb9 git 历史**（历史已剔除，仅保留 README/索引引用），从 GitHub 克隆后需按 annex 补齐本地模型文件 |
| 网页展示 | `docs/exhibit-preview-v2.html` + `docs/exhibit-preview-data.js`：全模型图鉴 108 件（特别展 77 件，77 件特别展 `.webp` 封面补全），支持搜索/分类/详情懒加载/拆解、108 条语音导览播放器（字幕高亮/倍速/移动端迷你条/不可用回退），API 与静态回退均可；主文件约 130 KB（<1 MB） |
| 文档与发布 | `v0.4`–`v0.9` 均已发布（`v0.9`：博物馆内部场景还原并入 `main`——阶段 0–4 布局/共享材质/入口氛围/二层与中庭 V2/巨型瓦爿墙 V3/北侧大厅钢琴岛 V4、8 件开放许可教学模型与 108 条语音、T12 桌面/头显拆解补全，`docs/releases/release-v0.9.md`；`v0.8`：100 条语音导览、Unity 自由换展、展台/封面优化、使用手册与 docs 重组，`docs/releases/release-v0.8.md`）；`v0.7`：F-3 AI 助手、设置页与阶段 G 49 件开放许可特别展（`docs/releases/release-v0.7.md`）；阶段 E/T27 语音导览已全量验收（测试记录 §34、§256）；阶段 F-1 运行时 AI 助手设计完成（§35），F-2 离线 Mock / F-3 离线增强（§37–§55，111 checks）与 F-3 云接入（§59 起，当前后端 98 passed + Unity 静态编译）完成，Unity Play/PICO 待验证；已建立定期项目维护规范与维护记录；历史文档精简在 `docs/archive/` |

## 快速开始

### 0. 克隆（含 Git LFS）

```bash
git clone git@github.com:Astroxleduo/nb9.git
cd nb9
git lfs install
git lfs pull
```

> 阶段 G 49 件模型（`assets/models/stage_g/` 的 49 个 glb + 2 张缩略图）不在 GitHub/LFS 中，需从兄弟仓 `nb9-assets-annex`（git-annex）或团队网盘补齐到 `assets/models/stage_g/<id>/<原文件名>`，不要 `git add`；流程见 [docs/design/git-annex-assets.md](docs/design/git-annex-assets.md) 与 [docs/releases/release-v0.7.md](docs/releases/release-v0.7.md) 第 5 节。

### 1. 后端

```bash
cd backend
python -m venv .venv
source .venv/bin/activate          # Windows: .venv\Scripts\Activate.ps1
pip install -r requirements.txt
uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
```

或根目录 `docker compose up --build -d`。验证：`http://127.0.0.1:8000/ping`、`/docs`、`/exhibits`。测试：`cd backend && .venv\Scripts\python.exe -m pytest -q`（Windows；2026-12-19 实测 **98 passed（0 warning）**）。

### 2. Unity 客户端

1. 用 Unity 2022.3.62f3c1 打开 `UnityVR/`，加载 `Assets/Scenes/SampleScene.unity` 运行；展品/特别展系统与语音导览运行时自动挂载，不改场景 YAML。
2. 确保后端运行（默认 `http://127.0.0.1:8000`）；离线时回退本地缓存，旧缓存可能导致只显示部分模型。
3. 桌面调试：`E`/`F`/左键交互，`Esc` 关闭面板，`F1` 放大观察；头显端键位与世界空间 UI 见 `docs/design/unity-exhibits.md`；语音导览播放与字幕说明见同文 §13。
4. 展板布置（如场景未含）：菜单 `Tools/宁波博物馆/⑧ 布置展板（12 块）`。

### 3. 网页展示

本地起后端后打开 `docs/exhibit-preview-v2.html`（或 `python -m http.server` 于仓库根访问 `/docs/exhibit-preview-v2.html`）；也可直接打开静态快照离线查看。旧版 `exhibit-preview.html` 已删除。31 件主展品详情页支持语音导览播放与字幕高亮，断网/缺音频时显示「音频不可用」。

### 4. 定期维护

每完成阶段或合并前按 [docs/maintenance/项目维护规范.md](docs/maintenance/项目维护规范.md) 检查项目结构、核心模块、依赖、文档一致性与散乱/临时文件；不改现有功能。每次维护在回复与 [docs/maintenance/维护记录.md](docs/maintenance/维护记录.md) 中列出**已修改文件 / 主要变更 / 仍需人工确认的问题**。

## 项目结构

```text
nb9/
├── UnityVR/                 # Unity 客户端（Assets/Scripts/Exhibits、Player、UI；Packages 含 Draco/glTFast）
├── backend/                 # FastAPI（app/、content/、tests/、README.md）
├── assets/models/           # 3D 资产：19 宁波 + 12 兽首 + 14 开放许可 + 6 早期 + stage_g 49（本地 annex，不入库）+ incoming_2026-12-18
├── docs/                    # 现行文档、展示页、schema、截图、归档（索引见 docs/README.md；维护规范与记录见 docs/maintenance/项目维护规范.md、docs/maintenance/维护记录.md）
├── tools/                   # 可复现工具脚本
├── RSI/                     # 本地自动循环与工具（不入库，见 docs/maintenance/工具与能力清单.md）
├── AGENTS.md / CONTRIBUTING.md
└── README.md
```

## 协作规范

- 从 `main` 新建 `feature/xxx`、`fix/xxx`、`docs/xxx` 分支；按显式路径 `git add`，禁止 `git add -A/.`；不提交 `RSI/`、`.blend`、`.mp4`、未确认 `.meta`；既有 51 件资产及贴图/音频/PNG 走 LFS，阶段 G 49 件模型由兄弟仓 `nb9-assets-annex` 管理、不入 nb9 历史。
- 提交信息 `<type>(<scope>): <subject>`，中文简明；功能分支验证后合并 `main` 并删除分支；重大更新完成并验证后可新建 tag/Release（计入文档，不复用旧 tag；F-3 已合并 `main` 并发布 `v0.7`，2026-12-19 已发布 `v0.8`（Unity Play/PICO 未验证项已在发布说明如实标注））。
- 每次完成阶段/维护后按 [docs/maintenance/项目维护规范.md](docs/maintenance/项目维护规范.md) 同步 README 与相关文档，并记录已修改文件、主要变更与仍需人工确认的问题。
- 使用手册见 [docs/使用手册.md](docs/使用手册.md)；工具与 MCP（Unity MCP / Blender / Chrome / pytest）见 [docs/maintenance/工具与能力清单.md](docs/maintenance/工具与能力清单.md)；新成员见 [docs/新成员上手.md](docs/新成员上手.md)；接口见 [docs/API.md](docs/API.md)。