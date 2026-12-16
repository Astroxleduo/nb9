# NB9 · 元宇宙技术基础期末项目

> 面向 PICO 一体机的沉浸式虚拟展厅（Unity VR 客户端 + Python FastAPI 后端，前后端分离）。
> 《元宇宙技术基础》课程设计，4 人小组协作完成。

---

## 目录

- [项目简介](#项目简介)
- [当前状态](#当前状态)
- [模块关系](#模块关系)
- [技术栈](#技术栈)
- [项目结构](#项目结构)
- [配置方式](#配置方式)
- [团队分工](#团队分工)
- [快速开始](#快速开始)
- [Unity 与 PICO SDK](#unity-与-pico-sdk)
- [协作规范](#协作规范)
- [项目网页与文档](#项目网页与文档)

---

## 项目简介

以宁波博物馆为原型的沉浸式虚拟展厅：观众在 PICO 里漫游、查看展品介绍；布展方通过后端清单更换展品，**不改 APK 就能更新展厅内容**（"换展品不改包"）。展品为示意性内容，不对应馆藏真品。

- 需求范围与验收标准：[PRD v0.1](docs/PRD_v0.1.md)
- 任务排期：[三周迭代计划](docs/迭代计划_3周.md)
- 完整文档索引：[docs/README.md](docs/README.md)

## 当前状态

**已落地**

| 模块 | 现状 |
| --- | --- |
| Unity 客户端 | `UnityVR/` 完整工程：`LoginScene`（中文登录启动页）+ `SampleScene`（宁波博物馆室内漫游原型，含第一人称移动、门交互、全景导航 HUD） |
| 后端 | FastAPI：`/ping`、`/auth/register` `/login` `/me` `/logout`（JWT + bcrypt + SQLite）、中文 `/login` 页、Swagger `/docs` |
| 部署 | `backend/Dockerfile` + 根目录 `docker-compose.yml`（8000 端口、`nb9-data` 卷、`/ping` 健康检查） |
| 3D 资产 | 宁波博物馆 19 件展品（`.glb` + 三视图 + README，共 393,190 面，见 [assets/models/README.md](assets/models/README.md)）；早期资产：摆钟、行星齿轮减速器、E61 咖啡机（两版）、越窑青釉荷叶带托茶盏（示意性复刻） |
| 工程化 | Git LFS、提交规范 `AGENTS.md`、Issue/PR 模板、接口契约 `docs/API.md`、夜间建模自动化工具 `assets/models/_auto/` |

**待实现（核心链路）**

| 能力 | 说明 |
| --- | --- |
| `GET /exhibits` | 展品清单接口（含 `version` 与资源地址）——见 `docs/API.md` |
| `GET /assets/{filename}` | 模型 / 图片资源下载 |
| 按清单动态加载 | Unity 按清单拉取、缓存、生成展品（"换展品不改包"） |
| 射线拾取 + 信息面板 | 选中展品显示名称 / 类型 / 简介 |
| PICO 真机验证 | 打包 APK、72 fps 帧率与加载耗时记录 |

## 模块关系

```text
┌───────────── UnityVR（PICO Neo3 客户端）─────────────┐
│ LoginScene ── AuthClient ──► POST /auth/*             │
│ SampleScene ─ 漫游/门交互/全景 HUD（交互原型）          │
└───────────────────────────┬───────────────────────────┘
                            │ HTTP/JSON，端口 8000
                            ▼
                backend（FastAPI）
                 ├─ /auth/*        用户认证（JWT + bcrypt）──► SQLite data/nb9.db
                 ├─ /ping          健康检查
                 ├─ /exhibits      展品清单（待实现）
                 └─ /assets/{file} 资源下载（待实现）

assets/models（Blender 源文件 / glb / 提示词）──► Unity 资产与清单资源
```

## 技术栈

| 层级 | 技术 |
| --- | --- |
| VR 客户端 | Unity 2022.1.9f1c1（C#）、PICO Unity Integration SDK 2.5.3（内嵌包）、XR Interaction Toolkit 2.0.0、PICO Live Preview 1.0.5 |
| 目标设备 | PICO Neo3（Android APK，72 Hz 目标） |
| 后端 | Python 3.13（Docker 镜像）/ 3.10+ 本机、FastAPI、Uvicorn、SQLAlchemy、SQLite、PyJWT、bcrypt |
| 通信 | HTTP REST + JSON（`http://<host>:8000`）；WebSocket 为后续预留，暂未实现 |
| 3D 资产 | Blender 5.3（Blender Python 脚本化建模）、glb / blend |
| 协作 | Git + GitHub、Git LFS、Docker / Docker Compose、GitHub Pages |

## 项目结构

```text
nb9/
├── UnityVR/                  # Unity 客户端工程
│   ├── Assets/
│   │   ├── Scenes/           # LoginScene（登录启动页）、SampleScene（展厅漫游原型）
│   │   ├── Scripts/          # AuthClient.cs；Player/、Interaction/、UI/
│   │   ├── Editor/           # 场景搭建脚本（MuseumLoginSetup 等）
│   │   ├── Models/ Textures/ Materials/ Resources/ Shaders/ XR/
│   │   └── Generated/        # 生成的网格资产
│   ├── Packages/             # manifest.json + 内嵌 PICO SDK（com.unity.xr.picoxr 等）
│   └── ProjectSettings/
├── backend/                  # FastAPI 后端
│   ├── app/                  # main.py / auth.py / security.py / models.py / schemas.py / db.py / config.py
│   │   └── static/login.html # 中文登录页
│   ├── Dockerfile
│   ├── .dockerignore
│   ├── requirements.txt
│   ├── .env.example
│   └── README.md
├── assets/models/            # 3D 资产（索引见 assets/models/README.md）
│   ├── bronze_yue_rowing/ …  #   19 件宁波博物馆展品（每件：glb / 三视图 / textures / README）
│   ├── e61_espresso/ longcase_clock/ planetary_gearbox/ …  # 早期资产
│   ├── _auto/                # 夜间建模自动化工具（Tk 界面 + 发送引擎 + prompt.md + 日志）
│   └── 模型提示词/           # 19 件建模提示词、可拆解动画提示词
├── docs/                     # 文档与项目网页（索引见 docs/README.md）
├── docker-compose.yml        # 后端容器编排（端口 8000，数据卷 nb9-data）
├── .gitattributes            # Git LFS 规则
├── .gitignore
├── .github/                  # Issue / PR 模板
├── AGENTS.md                 # AI 可读规范（提交、署名、Git LFS）
├── CONTRIBUTING.md           # 协作规范
└── README.md
```

## 配置方式

| 配置项 | 位置 | 说明 |
| --- | --- | --- |
| 后端密钥 `JWT_SECRET` | `backend/.env`（参照 `.env.example`） | **必填**，≥ 32 字符；`.env` 已被忽略，不入库 |
| 令牌有效期 `ACCESS_TOKEN_EXPIRE_MINUTES` | `backend/.env` | 默认 `120` 分钟 |
| 数据库 `DATABASE_URL` | `backend/.env` 或环境变量 | 默认 `sqlite:///backend/data/nb9.db`；容器内固定为 `sqlite:////app/data/nb9.db` |
| 服务端口 | `uvicorn --port 8000`、compose `8000:8000` | 本机 `http://127.0.0.1:8000` |
| Unity 后端地址 | `UnityVR/Assets/Scripts/AuthClient.cs` 的 `baseUrl` | 默认 `http://127.0.0.1:8000`；PICO 真机改为电脑局域网 IP |
| Unity 启动场景 | `ProjectSettings/EditorBuildSettings.asset` | `LoginScene(0)` → `SampleScene(1)` |
| Git LFS | `.gitattributes` + `git lfs install/pull` | jpg/png/glb/fbx/wav/dll 等二进制走 LFS，规则见 `AGENTS.md` 第 13 节 |
| Docker | `docker-compose.yml` + `backend/Dockerfile` | 读取 `backend/.env`，数据持久化到命名卷 `nb9-data` |

## 团队分工

项目由 4 人协作完成，角色分工如下（姓名待补充）：

| 角色 | 主要职责 |
| --- | --- |
| Unity 场景与建模（A） | 建筑模型体检、展品建模与 glb 导出、场景搭建、材质光照 |
| VR 交互与客户端（B） | 手柄交互、UI、瞬移/抓取、清单驱动的场景生成与 APK 打包 |
| 后端与动态加载（C） | Python 清单接口、资源下载、版本缓存、Docker 部署与联调 |
| 测试、文档与汇报（D） | 集成测试、性能记录、PRD 与迭代计划、演示录屏与课程设计报告 |

> 详细到人周任务、协作接口与汇报分工见 [四人分工与三周任务](docs/团队分工.md)。

## 快速开始

### 0. 克隆（含 Git LFS）

```bash
git clone git@github.com:Astroxleduo/nb9.git
cd nb9
git lfs install        # 每台机器一次
git lfs pull           # 拉取贴图等 LFS 文件；未安装 git-lfs 只会看到指针文本
```

### 1. 后端（二选一）

**本地 Python**

```bash
cd backend
cp .env.example .env               # 首次：把 JWT_SECRET 改成 >= 32 位随机字符串
python -m venv .venv
source .venv/bin/activate          # Windows: .venv\Scripts\activate
pip install -r requirements.txt
uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
```

**Docker（在仓库根目录）**

```bash
cp backend/.env.example backend/.env   # 首次：修改 JWT_SECRET
docker compose up --build -d
```

启动后：`http://localhost:8000/ping`（健康检查）、`http://localhost:8000/docs`（接口文档）、`http://localhost:8000/login`（中文登录页）。

### 2. Unity 客户端

1. 用 **Unity 2022.1.9f1c1** 打开 `UnityVR/` 目录；首次打开会重建 `Library/`（不随仓库提交）。
2. `Packages/` 已内嵌 PICO SDK 与 Live Preview，XR 设置见 `Assets/XR/`，无需另行导入 SDK。
3. 打开 `Assets/Scenes/LoginScene.unity` 运行；登录成功后进入 `SampleScene`。
4. 打包 Android APK 时确认 Build Settings 场景顺序为 `LoginScene` → `SampleScene`。

## Unity 与 PICO SDK

- 工程版本：**Unity 2022.1.9f1c1**（`ProjectSettings/ProjectVersion.txt`）。
- 内嵌包：`Packages/com.unity.xr.picoxr`（**2.5.3**）、`Packages/com.unity.pico.livepreview`（**1.0.5**）。
- XR 配置：`Assets/XR/Loaders`（PXR Loader / PXR PT Loader）与 `Assets/XR/Settings`。
- 登录页把后端地址、登录接口与演示账号写在 `_Login_Root` 的 `LoginScreen` 组件上；离线调试时可在 `AuthClient.baseUrl` 调整。
- 早期版本根目录曾提供 `新建PICO项目-只装SDK.bat`（依赖本机 `D:\PICO_Kit\`），已从仓库移除。

## 协作规范

- 从 `main` 拉取最新代码后再创建功能分支：`feature/xxx`、`fix/xxx`、`docs/xxx`
- 提交信息格式 `<type>(<scope>): <subject>`，中文简明描述，例如 `feat(interaction): 实现手柄射线拾取`
- 通过 Pull Request 合并代码，至少一名成员 review 后再合并
- 大文件走 Git LFS，禁止直接提交大二进制
- 详见 [CONTRIBUTING.md](CONTRIBUTING.md) 与 [AGENTS.md](AGENTS.md)

## 项目网页与文档

项目介绍网页位于 [`docs/index.html`](docs/index.html)，可直接用浏览器打开，也可通过 GitHub Pages 发布。

**文档索引**（详细说明与状态见 [docs/README.md](docs/README.md)）

| 文档 | 说明 | 状态 |
| --- | --- | --- |
| [接口文档](docs/API.md) | 已实现接口与待实现接口（`/exhibits`、`/assets`）契约 | 现行 |
| [PRD v0.1](docs/PRD_v0.1.md) | 需求、MoSCoW、性能预算、展品范围 | 现行（v0.1） |
| [三周迭代计划](docs/迭代计划_3周.md) | 现状盘点、W1–W3 任务与验收 | 现行 |
| [四人分工与三周任务](docs/团队分工.md) | 角色职责、协作接口、到人任务 | 现行 |
| [环境配置](docs/环境配置.md) | Git/SSH/LFS、后端、Unity、Docker 实际配置 | 现行 |
| [新成员上手](docs/新成员上手.md) | 从零开始：装软件、克隆、启动后端、打开 Unity、协作流程 | 现行 |
| [LFS 迁移后组员操作](docs/LFS迁移后组员操作.md) | 旧克隆必读：交给 AI 执行的同步与验证步骤 | 现行 |
| [初步原型说明](docs/原型说明.md) | 3D 资产规格、核心展品、当前原型状态 | 现行 |
| [建模技术问答](docs/建模技术问答.md) | 建模流程、动画、导出、大文件、提交规范 | 现行 |
| [方案一 · 沉浸式虚拟展厅](docs/开题报告/方案一_沉浸式虚拟展厅.md) | 开题报告 | 立项文档 |
| [2026-12-14 汇报材料](docs/archive/2026-12-14_项目推进会/README.md) / [演讲稿](docs/archive/2026-12-14_项目推进会/项目推进会演讲稿.md) | 历史推进会材料（存档） | 历史快照 |
| [网页版展品预览](docs/exhibit-preview.html) | 单文件 Three.js 预览（内嵌早期资产：摆钟 / 行星齿轮 / E61 咖啡机） | 早期预览 |
| [3D 资产索引](assets/models/README.md) | 19 件展品与早期资产清单、交付约定、夜间自动化工具 | 现行 |
