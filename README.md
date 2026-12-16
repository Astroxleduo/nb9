# NB9 · 元宇宙技术基础期末项目

> 面向 PICO 一体机的「宁波博物馆」原型沉浸式虚拟展厅（Unity VR 客户端 + Python FastAPI 后端，前后端分离）。
> 《元宇宙技术基础》课程设计，4 人小组协作完成。

---

## 项目简介

以宁波博物馆为原型的沉浸式虚拟展厅：观众在 PICO / 桌面客户端里漫游、查看 19 件展品与 12 块展板；布展方通过后端清单与换展接口更换展品，**不改 APK 就能更新展厅内容**（「换展品不改包」）。展品均为教学示意性复刻，不对应馆藏真品。

- 需求基线（v0.1）：[PRD_v0.1.md](docs/PRD_v0.1.md)
- 当前计划与优先级：[后续制作计划.md](docs/后续制作计划.md)
- 完整文档索引：[docs/README.md](docs/README.md)

## 当前状态（2026-12-16）

**已完成 / 可用**

| 模块 | 现状 |
| --- | --- |
| 后端 | FastAPI：健康检查 `/ping`、认证 `/auth/*`（JWT + bcrypt + SQLite）、中文 `/login`、`/docs`；展品接口 `GET /exhibits`、`/exhibits/version`、`/exhibits/{id}`、`/panels`、`/assets/{path}`（GET/HEAD、ETag/304、Range/206）；后台换展 `GET /exhibitions/presets`、`POST /exhibitions/switch`（6 个预设）；`pytest` 52 例全绿 + `.github/workflows/backend.yml`（pytest + docker build） |
| 展品内容 | `backend/content/exhibits.json` version 5：19 件宁波博物馆展品（大厅 5 列×4 行落位，`position/rotation/scale` 实测值）+ 12 块展板（按 19 件展品重写，`exhibit_id` 关联或 `null`）；`exhibition_presets.json` 6 个预设（all / focus / bronze / celadon / silver / folk） |
| Unity 客户端 | 工程 `UnityVR/`：**Unity 2022.3.62f3c1** + PICO SDK 2.5.3（内嵌）+ XRI 2.0.0 + **glTFast 6.0.1**；`LoginScene` → `SampleScene` 漫游/门交互/全景 HUD；运行时自动挂载展品系统：清单拉取、缓存/跨版本复用、glTF 动态加载、展台+铭牌+转台、射线拾取 + 信息面板 + 放大观察（详见 [docs/unity-exhibits.md](docs/unity-exhibits.md)） |
| 3D 资产 | 19 件展品（`.glb` + 三视图 + textures + README，合计 393,190 三角面，见 [assets/models/README.md](assets/models/README.md)）；可拆解展示装配 **4/5 完成**：`silver_palace`、`silver_pagoda`、`sedan_chair`、`bamboo_deer_cup`（各含 `build_explode.py` + 4 张验证帧 + README）；早期资产：摆钟、行星齿轮减速器、E61 咖啡机、越窑青釉荷叶带托茶盏（示意性复刻） |
| 工程化 | Git LFS（2026-12-15 完成历史迁移）、提交规范 `AGENTS.md`、Issue/PR 模板、`docs/API.md`、`docs/环境配置.md`、后端 pytest + CI、Docker Compose；模型提示词与可拆解动画提示词见 `assets/models/模型提示词/` |

**进行中 / 待办（详见 [docs/后续制作计划.md](docs/后续制作计划.md)）**

| 任务 | 说明 |
| --- | --- |
| T11 第 5/5 件 `celadon_chicken_ewer` | 越窑青瓷鸡头壶可拆解装配（12 s/360 帧，`CE_*` 命名，结构分区示意）尚未完成；前 4 件已完成 |
| T12 Unity 播放可拆解动画 | 计划在选中展品的 `ExhibitInfoPanel` 加「结构」按钮，用 `VideoPlayer` 播放 5 段拆解 mp4（5 段视频 `*.mp4` 目前被 `.gitignore` 忽略，入库方式待定） |
| T15 剩余项 | 12 块展板文案已完成（version 5）；展板贴图与 Unity 场景摆位/展示尚未接入 |
| T16 版本发布与文档 | `main` tag + GitHub Release、架构说明、测试记录、PRD/README 同步待做 |
| T17 网页预览页 | `docs/exhibit-preview.html` 仍为早期单文件预览（摆钟/齿轮/咖啡机），待改为按需加载 `exhibits.json` + 单件 glb |
| T18 模型与拆解动画精修（第二轮） | 2026-12-16 用户新增：保持原有用途/风格，提升模型细节、结构层次与视觉完成度，重点重做 5 件拆解动画的拆分顺序、过渡与节奏，呈现内部结构与组件关系 |
| 暂不纳入当前计划 | 按用户要求，资产轻量化、真机性能预算、PICO 真机打包与测试、性能优化条目已从当前计划移除（未验证项如实保留记录） |

## 模块关系

```text
┌──────────────── UnityVR（Unity 2022.3.62f3c1 / PICO Neo3）────────────────┐
│ LoginScene ── AuthClient ──► POST /auth/*                                  │
│ SampleScene ── 漫游 / 门交互 / 全景 HUD（第一人称输入：桌面 / XR）          │
│      └─ 运行时自动挂载（不改 SampleScene.unity）                           │
│          ExhibitManager + ExhibitCache ──► GET /exhibits、/assets/{path}   │
│             ├─ glTFast 6.0.1 加载 glb → 展台 / 铭牌 / Turntable / Collider  │
│             └─ ExhibitInteractor → ExhibitInfoPanel → ExhibitInspectController │
└──────────────────────────────┬─────────────────────────────────────────────┘
                               │ HTTP/JSON，端口 8000；资源根 assets/models/
                               ▼
                   backend（FastAPI）
                    ├─ /auth/*              用户认证（JWT + bcrypt）──► SQLite backend/data/nb9.db
                    ├─ /ping                健康检查
                    ├─ /exhibits*           清单 / 版本 / 单件详情（ETag/304）
                    ├─ /panels              展板清单（12 块）
                    ├─ /exhibitions/*       换展预设与切换（revision +1 → 有效 version 递增）
                    └─ /assets/{path}       模型/图片下载（GET/HEAD、Range/206、白名单后缀、防穿越）

backend/content/{exhibits.json, exhibition_presets.json}  ← 布展单一内容来源
assets/models/（19 件展品 .glb / 渲染图 / 可拆解装配脚本）──► 后端 /assets 与 Unity 运行时下载
```

## 技术栈

| 层级 | 技术 |
| --- | --- |
| VR 客户端 | Unity **2022.3.62f3c1**（C#）、PICO Unity Integration SDK 2.5.3（内嵌包）、PICO Live Preview 1.0.5、XR Interaction Toolkit 2.0.0、XR Hands 1.1.0、Input System 1.4.4、**glTFast 6.0.1** |
| 目标设备 | PICO Neo3（Android APK；桌面编辑器可用 `DesktopInputProvider` / 键鼠调试） |
| 后端 | Python 3.13（Docker 镜像）/ 3.13 本机、FastAPI、Uvicorn、SQLAlchemy、SQLite、PyJWT、bcrypt；测试 pytest + httpx |
| 通信 | HTTP REST + JSON（`http://127.0.0.1:8000` 或局域网 `http://<电脑IP>:8000`）；WebSocket 暂未实现 |
| 3D 资产 | Blender 5.3（Blender Python 脚本化建模 / 渲染 / 可拆解装配）、glb（贴图内嵌）/ blend（不入库） |
| 工程化 | Git + GitHub、Git LFS、Docker / Docker Compose、GitHub Actions（backend pytest + docker build）、GitHub Pages |

## 项目结构

```text
nb9/
├── UnityVR/                     # Unity 客户端工程
│   ├── Assets/
│   │   ├── Scenes/              # LoginScene（登录启动页）、SampleScene（展厅漫游）
│   │   ├── Scripts/
│   │   │   ├── AuthClient.cs
│   │   │   ├── Exhibits/        # ExhibitModels / ExhibitCache / ExhibitManager / Turntable /
│   │   │   │                    # ExhibitInfo / ExhibitInteractor / ExhibitInfoPanel / ExhibitInspectController
│   │   │   ├── Player/          # FirstPersonController、Desktop/Xr/ScriptedInputProvider、PlayerInputRouter
│   │   │   ├── Interaction/     # IInteractable、DoorInteractor、DoorController
│   │   │   └── UI/              # LoginScreen、PanoramaHUD、PreviewHUD
│   │   ├── Editor/              # 场景搭建脚本 + GltfSpike.cs（glTF 验证）
│   │   ├── Models/ Textures/ Materials/ Resources/ Shaders/ XR/ XRI/ Generated/
│   │   └── Artifacts/           # 早期外部资产生成物（见 docs/README.md「待确认清理」）
│   ├── Packages/                # manifest.json / packages-lock.json + 内嵌 PICO 包
│   └── ProjectSettings/
├── backend/                     # FastAPI 后端
│   ├── app/                     # main.py / auth.py / security.py / models.py / schemas.py / db.py / config.py / exhibits.py
│   │   └── static/login.html    # 中文登录页
│   ├── content/                 # exhibits.json（v5：19 展品 + 12 展板）、exhibition_presets.json、README.md
│   ├── tests/                   # conftest.py + test_auth / test_exhibits / test_assets / test_manifest / test_exhibitions_switch（52 例）
│   ├── requirements.txt / requirements-dev.txt / pytest.ini
│   ├── Dockerfile / .dockerignore / .env.example
│   └── README.md
├── assets/models/               # 3D 资产（索引见 assets/models/README.md）
│   ├── <19 个展品目录>/         # .glb / 三视图 / textures / README；4 件含 build_explode.py 与 *_explode_*.png
│   ├── longcase_clock/ planetary_gearbox/ e61_espresso/ e61_espresso2/ yue_ware_lotus_cup_saucer/  # 早期资产
│   ├── _auto/                   # 早期夜间建模工具（Tk 界面 + 发送引擎，本地工具）
│   └── 模型提示词/              # 19 件建模提示词、可拆解动画提示词、早期样例
├── docs/                        # 文档与项目网页（索引见 docs/README.md）
├── .github/                     # Issue / PR 模板 + workflows/backend.yml
├── docker-compose.yml           # 后端容器编排（端口 8000，数据卷 nb9-data）
├── .gitattributes / .gitignore
├── AGENTS.md / CONTRIBUTING.md
└── README.md
```

## 配置方式

| 配置项 | 位置 | 说明 |
| --- | --- | --- |
| 后端密钥 `JWT_SECRET` | `backend/.env`（参照 `.env.example`） | **必填**，≥ 32 字符；`.env` 已被忽略，不入库 |
| 令牌有效期 `ACCESS_TOKEN_EXPIRE_MINUTES` | `backend/.env` | 默认 `120` 分钟 |
| 数据库 `DATABASE_URL` | `backend/.env` 或环境变量 | 默认 `sqlite:///backend/data/nb9.db`；容器内固定 `sqlite:////app/data/nb9.db` |
| 展品清单与资源路径 | `NB9_CONTENT_FILE` / `NB9_ASSET_ROOT`（可选） | 默认 `backend/content/exhibits.json`、仓库 `assets/models/`；另有 `NB9_PRESETS_FILE`、`NB9_ACTIVE_STATE_FILE` |
| 换展状态 | `backend/data/active_exhibition.json`（运行时） | 后台切换展览的模型后写入；删除即恢复默认 `all` / revision 0；不进仓库 |
| 服务端口 | `uvicorn --port 8000`、compose `8000:8000` | 本机 `http://127.0.0.1:8000` |
| Unity 后端地址 | `UnityVR/Assets/Scripts/AuthClient.cs` 的 `baseUrl`、`ExhibitManager` 的 `baseUrl` | 默认 `http://127.0.0.1:8000`；PICO 真机改为电脑局域网 IP |
| Unity 启动场景 | `ProjectSettings/EditorBuildSettings.asset` | `LoginScene(0)` → `SampleScene(1)` |
| Git LFS | `.gitattributes` + `git lfs install/pull` | glb / png / mp4 等二进制走 LFS，规则见 `AGENTS.md` 第 13 节；`.blend`/`*.mp4` 被 `.gitignore` 忽略 |
| Docker | `docker-compose.yml` + `backend/Dockerfile` | 读取 `backend/.env`，数据持久化到命名卷 `nb9-data` |

## 团队分工

项目由 4 人协作完成（成员姓名待补充），角色分工：

| 角色 | 主要职责 |
| --- | --- |
| Unity 场景与建模（A） | 展品建模与 glb 导出、可拆解装配动画、场景搭建、材质光照 |
| VR 交互与客户端（B） | 手柄 / 桌面交互、UI、清单驱动加载、拾取与信息面板、放大观察、APK 打包 |
| 后端与动态加载（C） | FastAPI 展品清单/资源/换展接口、缓存与版本策略、Docker 部署、测试与 CI |
| 测试、文档与汇报（D） | 集成测试、PRD 与计划、文档维护、演示录屏与课程设计报告 |

> 详细分工见 [docs/团队分工.md](docs/团队分工.md)（分周任务为初始计划，实际进展以 [docs/后续制作计划.md](docs/后续制作计划.md) 为准）。

## 快速开始

### 0. 克隆（含 Git LFS）

```bash
git clone git@github.com:Astroxleduo/nb9.git
cd nb9
git lfs install        # 每台机器一次
git lfs pull           # 拉取贴图/模型等 LFS 文件；未安装 git-lfs 只会看到指针文本
```

> 2026-12-15 前克隆过的旧目录与迁移后历史无共同祖先，请删除旧目录后重新克隆（历史操作单见 [docs/archive/2026-12-15_LFS迁移后组员操作.md](docs/archive/2026-12-15_LFS迁移后组员操作.md)）。

### 1. 后端（二选一）

**本地 Python**

```bash
cd backend
cp .env.example .env               # 首次：把 JWT_SECRET 改成 >= 32 位随机字符串
python -m venv .venv
source .venv/bin/activate          # Windows: .venv\Scripts\Activate.ps1
pip install -r requirements.txt
uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
```

**Docker（在仓库根目录）**

```bash
cp backend/.env.example backend/.env   # 首次：修改 JWT_SECRET
docker compose up --build -d
```

启动后：`http://localhost:8000/ping`（健康检查）、`http://localhost:8000/docs`（接口文档）、`http://localhost:8000/login`（中文登录页）、`http://localhost:8000/exhibits`（展品清单）。

**测试（仓库根目录）**

```bash
backend\.venv\Scripts\python.exe -m pytest backend\tests -q   # Windows；Linux/macOS 用 backend/.venv/bin/python
# 当前基线：52 passed
```

**换展示例**

```bash
curl http://127.0.0.1:8000/exhibitions/presets
curl -X POST http://127.0.0.1:8000/exhibitions/switch -H "Content-Type: application/json" -d '{"preset":"focus"}'
curl -X POST http://127.0.0.1:8000/exhibitions/switch -H "Content-Type: application/json" -d '{"preset":"all"}'
```

### 2. Unity 客户端

1. 用 **Unity 2022.3.62f3c1** 打开 `UnityVR/` 目录；首次打开会重建 `Library/`（不随仓库提交）。
2. `Packages/` 已内嵌 PICO SDK 与 Live Preview，`manifest.json` 已包含 glTFast 6.0.1、XRI 2.0.0、Input System 1.4.4 等依赖，无需另行安装。
3. 打开 `Assets/Scenes/LoginScene.unity` 运行；登录成功后进入 `SampleScene`。进入 `SampleScene` 后展品系统会自动创建，无需修改场景文件。
4. 确保后端在运行（默认 `http://127.0.0.1:8000`）；展品从 `/exhibits` 拉取并缓存到 `Application.persistentDataPath/cache/exhibits/`。
5. 桌面调试：鼠标锁定视角后左键 / `E` / `F` 交互，`Esc` 关闭面板；`A/D` 旋转、`W/S` 滚轮缩放（放大观察模式）。打包 APK 时确认 Build Settings 顺序为 `LoginScene` → `SampleScene`。

## 协作规范

- 从 `main` 拉取最新代码后再创建功能分支：`feature/xxx`、`fix/xxx`、`docs/xxx`
- 提交信息格式 `<type>(<scope>): <subject>`，中文简明描述，例如 `feat(interaction): 实现手柄射线拾取`
- 通过 Pull Request 合并代码，至少一名成员 review 后再合并；`main` 不直接推送
- 按路径显式 `git add`，不使用 `git add -A` / `git add .`；大文件走 Git LFS，`.blend` / `*.mp4` 不入库
- 详见 [CONTRIBUTING.md](CONTRIBUTING.md) 与 [AGENTS.md](AGENTS.md)

## 项目网页与文档

项目介绍网页：[docs/index.html](docs/index.html)（可直接用浏览器打开，也可通过 GitHub Pages 发布）。

**文档索引**（完整状态与历史归档见 [docs/README.md](docs/README.md)）

| 文档 | 说明 | 状态 |
| --- | --- | --- |
| [docs/README.md](docs/README.md) | 文档总览、状态、归档与待确认清理项 | 现行 |
| [docs/API.md](docs/API.md) | 后端全部已实现接口契约（auth / ping / exhibits / panels / assets / 换展）与错误码 | 现行 |
| [docs/后续制作计划.md](docs/后续制作计划.md) | 当前优先级、里程碑、任务依赖、风险与 RSI 进展 | 现行 |
| [docs/unity-exhibits.md](docs/unity-exhibits.md) | Unity 展品系统合并说明：glTFast 验证、ExhibitManager 缓存、拾取面板、放大观察 | 现行 |
| [docs/环境配置.md](docs/环境配置.md) | Git/SSH/LFS、后端、Unity、Docker 实际配置与验证记录 | 现行 |
| [docs/新成员上手.md](docs/新成员上手.md) | 从零开始：装软件、克隆、启动后端、打开 Unity、协作流程 | 现行 |
| [docs/原型说明.md](docs/原型说明.md) | 原型范围、19 件展品与客户端界面现状 | 现行 |
| [assets/models/README.md](assets/models/README.md) | 19 件展品与早期资产清单、可拆解装配、提示词与工具 | 现行 |
| [docs/PRD_v0.1.md](docs/PRD_v0.1.md) | 需求基线（v0.1；实现现状与扩展见后续制作计划） | 基线 |
| [docs/团队分工.md](docs/团队分工.md) | 角色职责、协作接口与初始分周任务 | 参考 |
| [docs/迭代计划_3周.md](docs/迭代计划_3周.md) | 2026-12-14 三周迭代计划（W1 过程记录；W2 起由后续制作计划接续） | 历史 |
| [docs/开题报告/方案一_沉浸式虚拟展厅.md](docs/开题报告/方案一_沉浸式虚拟展厅.md) | 立项报告 | 立项 |
| [docs/exhibit-preview.html](docs/exhibit-preview.html) | 早期单文件 Three.js 预览（仅摆钟/行星齿轮/E61 咖啡机，不含 19 件展品） | 待 T17 更新 |
| [docs/assets.md](docs/assets.md) | 大资产去向策略、网盘登记表、Git LFS 说明 | 现行 |
| [docs/archive/](docs/archive/) | 历史汇报材料、早期建模技术问答、LFS 迁移操作单（存档） | 历史快照 |