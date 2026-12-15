# NB9 · 元宇宙技术基础期末项目

> 基于 Unity + PICO VR 眼镜的沉浸式 VR 应用，采用前后端分离架构，后端使用 Python。
> 本项目为《元宇宙技术基础》课程期末大作业，由 4 人小组协作完成。

---

## 目录

- [项目简介](#项目简介)
- [技术栈](#技术栈)
- [项目结构](#项目结构)
- [团队分工](#团队分工)
- [快速开始](#快速开始)
- [PICO SDK 初始化](#pico-sdk-初始化)
- [协作规范](#协作规范)
- [项目网页](#项目网页)

---

## 项目简介

本项目是一个运行在 **PICO VR 一体机**上的 Unity VR 应用。前端负责沉浸式场景与交互，后端基于 Python 提供数据与接口服务，二者通过 HTTP/WebSocket 通信，实现前后端分离。

目标：将课堂所学元宇宙技术（VR 交互、三维场景、实时数据、 networked experience）落地为一个可演示的完整作品。

当前方向：以宁波博物馆为原型的沉浸式虚拟展厅，核心是"展厅模板 + 轻量 CMS + 资源动态加载"，实现"换展品不改包"；展品为示意性内容，不对应馆藏真品。需求范围与验收标准见 [PRD v0.1](docs/PRD_v0.1.md)，任务排期见 [三周迭代计划](docs/迭代计划_3周.md)。

## 技术栈

| 层级 | 技术 |
| --- | --- |
| VR 前端 | Unity（C#）、PICO SDK / Unity XR、XRI Toolkit |
| 目标设备 | PICO VR 一体机（Neo 系列 / 4 系列） |
| 后端 | Python 3.10+（FastAPI） |
| 通信 | HTTP REST / WebSocket |
| 协作 | Git + GitHub（分支开发 + Pull Request） |

## 项目结构

```text
nb9/
├── UnityVR/             # Unity 客户端工程（前端）
│   ├── Assets/          # 场景、脚本、材质、Prefab
│   ├── Packages/        # Unity 包依赖（含 PICO SDK）
│   └── ProjectSettings/ # 项目设置
├── backend/             # Python 后端服务
│   ├── app/             # 应用代码（入口、路由、数据模型）
│   └── requirements.txt # Python 依赖
├── assets/              # 3D 资产与建模提示词
│   └── models/          # 摆钟 / 减速器 / 咖啡机 / 模型提示词
├── docs/                # 文档与项目网页
│   ├── index.html       # 项目介绍网页
│   ├── PRD_v0.1.md      # 需求文档
│   ├── 迭代计划_3周.md  # 三周迭代计划
│   └── 开题报告/        # 开题报告
├── .github/             # Issue / PR 模板
├── AGENTS.md            # AI 提交与分支规范（机器可读）
├── CONTRIBUTING.md      # 协作规范
└── README.md
```

## 团队分工

项目由 4 人协作完成，建议分工如下（可在开发中调整）：

| 角色 | 主要职责 |
| --- | --- |
| Unity 场景与建模 | 建筑模型体检、展品建模与 glb 导出、场景搭建、材质光照 |
| VR 交互与客户端 | 手柄交互、UI、瞬移/抓取、清单驱动的场景生成与 APK 打包 |
| 后端与动态加载 | Python 清单接口、资源下载、版本缓存、Docker 部署与联调 |
| 测试、文档与汇报 | 集成测试、性能记录、PRD 与迭代计划、演示录屏与课程设计报告 |

> 详细到人周任务、协作接口与汇报分工见 [四人分工与三周任务](docs/团队分工.md)。成员姓名待补充。

## 快速开始

### 后端（Python）

```bash
cd backend
python -m venv .venv
source .venv/bin/activate          # Windows: .venv\Scripts\activate
pip install -r requirements.txt
uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
```

接口文档启动后访问：`http://localhost:8000/docs`

或使用 Docker（在仓库根目录，需先配好 `backend/.env`）：

```bash
cp backend/.env.example backend/.env   # 首次：把 JWT_SECRET 改成 >=32 位随机字符串
docker compose up --build -d
```

### 前端（Unity）

1. 使用 Unity Hub 打开 `UnityVR/` 目录（建议使用与 PICO SDK 兼容的 LTS 版本）。
2. 确认 PICO SDK 已安装（见下方初始化说明）。
3. 在 Editor 中打开场景并点击 Play 测试，或通过 Build Settings 打包为 Android APK 安装到 PICO 设备。

## PICO SDK 初始化

本项目不再附带本地安装脚本，请在 Unity 中手动完成 PICO SDK 配置：

1. 从 [PICO 开发者平台](https://developer.pico-interactive.com/) 下载与 Unity 版本匹配的 PICO Unity Integration SDK；
2. 在 Unity 中通过 `Window > Package Manager > Add package from disk` 导入 SDK 的 `package.json`；
3. 按 SDK 文档完成 XR 插件与 Player Settings 配置。

> 早期版本根目录曾提供 `新建PICO项目-只装SDK.bat`（依赖本机 `D:\PICO_Kit\`），因其仅适用于个人环境，已从仓库移除。

## 协作规范

- 从 `main` 拉取最新代码后再创建功能分支：`feature/xxx`、`fix/xxx`、`docs/xxx`
- 提交信息使用中文简明描述，例如 `feat: 添加手柄射线交互`
- 通过 Pull Request 合并代码，至少一名成员 review 后再合并
- 冲突以沟通为准，禁止强制推送覆盖他人提交
- 详见 [CONTRIBUTING.md](CONTRIBUTING.md)

## 项目网页

项目介绍网页位于 [`docs/index.html`](docs/index.html)，可直接用浏览器打开，也可通过 GitHub Pages 发布。

## 文档

| 文档 | 说明 |
| --- | --- |
| [接口文档](docs/API.md) | 已实现接口（认证 / 健康检查）与待实现接口（展品清单、资源下载）契约 |
| [方案一 · 沉浸式虚拟展厅](docs/开题报告/方案一_沉浸式虚拟展厅.md) | 开题报告：Unity + PICO Neo3，展厅模板 + 轻量 CMS + 资源动态加载 |
| [PRD 简明版](docs/PRD_简明版.md) | 一页看懂项目：目标、功能、展品、技术路线、三周计划与验收 |
| [PRD v0.1](docs/PRD_v0.1.md) | 详细需求文档：用户故事、MoSCoW 功能分级、PICO 性能预算、展品范围、待确认事项 |
| [三周迭代计划](docs/迭代计划_3周.md) | 现状盘点、W1–W3 任务与验收、做不完时的取舍顺序 |
| [课上汇报材料](docs/汇报/README.md) | 汇报顺序、演示清单与兜底、老师追问 Q&A |
| [建模技术问答](docs/汇报/建模技术问答.md) | 做模型过程中的问题与结论（工具链、动画、导出、大文件、提交规范） |
| [四人分工与三周任务](docs/团队分工.md) | 角色职责、W1–W3 到人任务、协作接口、汇报分工与进度落后的支援方式 |
| [环境配置](docs/环境配置.md) | Git / SSH / PR 已应用流程、后端启动、Unity 规划、Docker 真实状态与落地目标 |
| [初步原型说明](docs/原型说明.md) | 3D 资产规格与演示帧段、核心展品方案、VR 界面现状与下迭代最小界面 |
| [项目推进会演讲稿](docs/汇报/项目推进会演讲稿.md) | 8 分钟逐句稿、四人交接、5 分钟压缩版与忘词提示 |
| [网页版展品预览](docs/exhibit-preview.html) | 单文件 Three.js 预览：内嵌 5 个 glb，支持切换、旋转、缩放、线框与零件点击查看 |
