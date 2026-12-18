# NB9 · 元宇宙技术基础期末项目

> 面向 PICO 一体机的「宁波博物馆」原型沉浸式虚拟展厅（Unity VR 客户端 + Python FastAPI 后端）。
> 《元宇宙技术基础》课程设计，4 人小组协作完成。

## 项目简介

以宁波博物馆为原型的沉浸式虚拟展厅：观众可在桌面 / PICO 中漫游、拾取查看 31 件主展品与 12 块展板，网页端可浏览全部 51 件可加载模型（主展 31 + 开放许可 14 + 课程早期 6）；布展方通过后端清单与换展接口更换展品，不改 APK 即可更新内容。展品均为教学示意性复刻，不对应馆藏真品；5 件推测复原兽首均标注「推测复原，非文物实测」。

- 完整文档入口：[docs/README.md](docs/README.md)
- 后续计划与排期：[docs/后续制作计划.md](docs/后续制作计划.md)
- 待确认重大决策：[docs/重大决策待确认.md](docs/重大决策待确认.md)
- 3D 资产索引：[assets/models/README.md](assets/models/README.md)

## 当前状态（2026-12-18）

| 模块 | 现状 |
| --- | --- |
| 后端 | FastAPI，`backend/content/exhibits.json` **v8 / 31 件主展品 + 12 展板**，7 个换展预设，5 批 7/7/5/7/5；扩展接口 `GET /exhibits/extended`（20 件）；`pytest 48 passed`；登录/用户系统暂缓 |
| Unity 客户端 | Unity 2022.3.62f3c1 + PICO SDK + glTFast 6.4.0 + 嵌入式 Draco 5.2.0；主厅每批 3 件、最多驻留 2 批（约 6 件）；特别展 20 件（17 件展品分 6 小批 + 入口大厅 2 台 E61 咖啡机与落地摆钟场景陈设），8 件 Zenodo Draco 已实机验证；详见 [docs/unity-exhibits.md](docs/unity-exhibits.md) |
| 3D 资产 | 19 件宁波展品 + 12 件圆明园兽首（主展） + 14 件开放许可 + 6 件早期资产；新加入的 11 个未接入模型整理在 `assets/models/incoming_2026-12-18/`（未接入、许可待确认）；T18 精修 5 件拆解 + 7 件静态已另存，未覆盖原件 |
| 网页展示 | `docs/exhibit-preview-v2.html` + `docs/exhibit-preview-data.js`：全模型图鉴 51 件，支持搜索/分类/详情懒加载/拆解，API 与静态回退均可；主文件 <1 MB |
| 文档与发布 | 文档精简完成（删除旧版 10 MB 预览页、未引用演示佛塔、过时计划/发布稿，合并博物馆调研与场景方案、合并环境配置到新成员上手）；`v0.4` tag/Release 等 M12 确认后发布 |

## 快速开始

### 0. 克隆（含 Git LFS）

```bash
git clone git@github.com:Astroxleduo/nb9.git
cd nb9
git lfs install
git lfs pull
```

### 1. 后端

```bash
cd backend
python -m venv .venv
source .venv/bin/activate          # Windows: .venv\Scripts\Activate.ps1
pip install -r requirements.txt
uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
```

或根目录 `docker compose up --build -d`。验证：`http://127.0.0.1:8000/ping`、`/docs`、`/exhibits`。测试：`backend\.venv\Scripts\python.exe -m pytest backend\tests -q`（48 passed）。

### 2. Unity 客户端

1. 用 Unity 2022.3.62f3c1 打开 `UnityVR/`，加载 `Assets/Scenes/SampleScene.unity` 运行；展品/特别展系统运行时自动挂载，不改场景 YAML。
2. 确保后端运行（默认 `http://127.0.0.1:8000`）；离线时回退本地缓存，旧缓存可能导致只显示部分模型。
3. 桌面调试：`E`/`F`/左键交互，`Esc` 关闭面板，`F1` 放大观察；头显端键位与世界空间 UI 见 `docs/unity-exhibits.md`。
4. 展板布置（如场景未含）：菜单 `Tools/宁波博物馆/⑧ 布置展板（12 块）`。

### 3. 网页展示

本地起后端后打开 `docs/exhibit-preview-v2.html`（或 `python -m http.server` 于仓库根访问 `/docs/exhibit-preview-v2.html`）；也可直接打开静态快照离线查看。旧版 `exhibit-preview.html` 已删除。

## 项目结构

```text
nb9/
├── UnityVR/                 # Unity 客户端（Assets/Scripts/Exhibits、Player、UI；Packages 含 Draco/glTFast）
├── backend/                 # FastAPI（app/、content/、tests/、README.md）
├── assets/models/           # 3D 资产：19 宁波 + yuanmingyuan_zodiac + open_license_relics + 早期资产 + incoming_2026-12-18
├── docs/                    # 现行文档、展示页、截图、归档（索引见 docs/README.md）
├── tools/                   # 可复现工具脚本
├── RSI/                     # 本地自动循环与工具（不入库，见 docs/工具与能力清单.md）
├── AGENTS.md / CONTRIBUTING.md
└── README.md
```

## 协作规范

- 从 `main` 新建 `feature/xxx`、`fix/xxx`、`docs/xxx` 分支；按显式路径 `git add`，禁止 `git add -A/.`；不提交 `RSI/`、`.blend`、`.mp4`、未确认 `.meta`；PNG/GLB 走 LFS。
- 提交信息 `<type>(<scope>): <subject>`，中文简明；功能分支验证后合并 `main` 并删除分支；重大更新经确认后发 Release。
- 工具与 MCP（Unity MCP / Blender / Chrome / pytest）见 [docs/工具与能力清单.md](docs/工具与能力清单.md)；新成员见 [docs/新成员上手.md](docs/新成员上手.md)；接口见 [docs/API.md](docs/API.md)。