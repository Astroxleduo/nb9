# NB9 · 元宇宙技术基础期末项目

> 面向 PICO 一体机的「宁波博物馆」原型沉浸式虚拟展厅（Unity VR 客户端 + Python FastAPI 后端，前后端分离）。
> 《元宇宙技术基础》课程设计，4 人小组协作完成。

---

## 项目简介

以宁波博物馆为原型的沉浸式虚拟展厅：观众在 PICO / 桌面客户端里漫游、查看 19 件展品与 12 块展板；布展方通过后端清单与换展接口更换展品，**不改 APK 就能更新展厅内容**（「换展品不改包」）。展品均为教学示意性复刻，不对应馆藏真品。

- 需求基线（v0.1）：[PRD_v0.1.md](docs/PRD_v0.1.md)
- 当前计划与优先级：本地 `RSI/后续制作计划.md`
- 完整文档索引：[docs/README.md](docs/README.md)

## 当前状态（2026-12-16）

**已完成 / 可用**

| 模块 | 现状 |
| --- | --- |
| 后端 | FastAPI：健康检查 `/ping`、`/docs`；展品接口 `GET /exhibits`、`/exhibits/version`、`/exhibits/{id}`、`/panels`、`/assets/{path}`（GET/HEAD、ETag/304、Range/206）；后台换展 `GET /exhibitions/presets`、`POST /exhibitions/switch`（6 个预设）；`pytest` 33 例全绿 + `.github/workflows/backend.yml`（pytest + docker build）。**登录 / 用户系统暂缓**：`LoginScene`、`/login`、`/auth/*` 与 SQLite 用户库已从工程移除，留到项目最后阶段再做 |
| 展品内容 | `backend/content/exhibits.json` version 6：19 件宁波博物馆展品，在大厅按**五条展线**排布（x = -11 / -5.5 / 0 / 5.5 / 11，四条展位 z = -47 / -41.5 / -36 / -30.5；第 03 展线第三排留空作横向通道，尽头是万工轿）+ 12 块展板（`exhibit_id` 关联或 `null`）；`exhibition_presets.json` 6 个预设（all / focus / bronze / celadon / silver / folk） |
| Unity 客户端 | 工程 `UnityVR/`：**Unity 2022.3.62f3c1** + PICO SDK 2.5.3（内嵌）+ XRI 2.0.0 + **glTFast 6.0.1**；`SampleScene` 单场景启动（漫游 / 门交互 / 全景 HUD）；运行时自动挂载展品系统：清单拉取、缓存/跨版本复用、glTF 动态加载、统一展陈规范（小件自动放大到展示尺寸、圆形展台 + 台面、编号斜面铭牌、按需点亮聚光灯）、单盒碰撞体、入口导览牌 + 五条展线吊牌、射线拾取 + 信息面板 + 放大观察（左右 + 上下旋转）；展厅灯光与界面优化（略冷环境光 (0.23, 0.245, 0.265)、大厅灯 ×0.51 并暖调着色、3 盏左前上方暖白斜照聚光（最近一盏 Soft 阴影、展台/台面投影）+ 相机随动冷白补光，观察时补光 ×2.2；桌面信息卡网格化排版、提示条统一为底部胶囊、放大观察顶部/底部胶囊条、头显世界 UI 留白与位置调整、入口导览牌 1.92×1.44 m 重排）；**头显端交互与性能**：XR 自动检测 + `TrackedPoseDriver` 头部旋转追踪；手柄全键位独立映射（左摇杆移动/缩放/菜单选择，右摇杆分段转向与观察旋转，扳机交互与确认，A/X 跳跃·确认·观察复位，B/Y 关闭·返回·漫游重置视角，菜单键开关暂停/导览菜单，L3 快走锁定/快速缩放/定位当前，R3 返回上一传送点/自动旋转，握持键快走加速/精细控制）；XR 起步/停止柔和加减速（`xrAcceleration 12` / `xrDeceleration 16`，桌面保持 30）；新增暂停/场景导览菜单（`VrSceneMenu` + 世界空间 `SceneMenuCanvas` / `ToastCanvas`）；世界空间信息卡/提示/观察条（`ExhibitWorldUI` + `NB9/OverlayUI`、`NB9/Text3D` 均支持 Multiview SPI）；头显渲染预算 `VrPerformance`（阴影 14 m / 1 级联 / Medium、关闭 HDR/实时反射探针/软粒子、保留 4 像素光与 2× MSAA、PICO FFR Low），`PXR Settings.asset` 切 Multiview；拾取与门禁扫描节流、候选缓存、UI 文本增量更新；Android PXR Loader 已由 `NB9/PICO/配置 Android XR 加载器` 配置（详见 [docs/unity-exhibits.md](docs/unity-exhibits.md) §6.6） |
| 3D 资产 | 19 件展品（`.glb` + 三视图 + textures + README，合计 393,190 三角面，见 [assets/models/README.md](assets/models/README.md)）；可拆解展示装配 **4/5 完成**：`silver_palace`、`silver_pagoda`、`sedan_chair`、`bamboo_deer_cup`（各含 `build_explode.py` + 4 张验证帧 + README）；早期资产：摆钟、行星齿轮减速器、E61 咖啡机、越窑青釉荷叶带托茶盏（示意性复刻） |
| 工程化 | Git LFS（2026-12-15 完成历史迁移）、提交规范 `AGENTS.md`、Issue/PR 模板、`docs/API.md`、`docs/环境配置.md`、后端 pytest + CI、Docker Compose；模型提示词与可拆解动画提示词见 `assets/models/模型提示词/` |

**进行中 / 待办（详见本地 `RSI/后续制作计划.md`）**

| 任务 | 说明 |
| --- | --- |
| T11 第 5/5 件 `celadon_chicken_ewer` | 越窑青瓷鸡头壶可拆解装配（12 s/360 帧，`CE_*` 命名，结构分区示意）尚未完成；前 4 件已完成 |
| T12 Unity 实时拆解 | 计划在选中展品的 `ExhibitInfoPanel` 加「结构」按钮，进入 **Unity 实时拆解**（读取 `*_explode.glb` + 部件/参数元数据，实时驱动位移/高亮/标注/复位；mp4 不作交付物） |
| T15 剩余项 | 12 块展板文案已完成（version 6）；展板贴图与 Unity 场景摆位/展示尚未接入 |
| T16 版本发布与文档 | `main` tag + GitHub Release、架构说明、测试记录、PRD/README 同步待做 |
| T22 网页版模型展示页重做（原 T17） | `docs/exhibit-preview.html` 仍为早期 10 MB 单文件预览（仅摆钟/齿轮/咖啡机），待重做：19 展品+12 展板、按需加载单件 glb、实时拆解入口、移动端 |
| T18 模型与拆解动画精修（第二轮） | 2026-12-16 用户新增：保持原有用途/风格，提升模型细节、结构层次与视觉完成度，重点重做 5 件拆解动画的拆分顺序、过渡与节奏，呈现内部结构与组件关系 |
| 暂不纳入当前计划（部分已恢复） | 按用户要求，资产轻量化、PICO 真机打包与测试、真机性能预算曾移出计划；2026-12-17 用户重新要求落实手柄全键位交互与头显性能优化，已在 Unity 侧完成（见 `docs/unity-exhibits.md` §6.6），真机实测仍待头显验证 |

## 模块关系

```text
┌──────────────── UnityVR（Unity 2022.3.62f3c1 / PICO Neo3）────────────────┐
│ SampleScene ── 漫游 / 门交互 / 全景 HUD（第一人称输入：桌面 / XR）          │
│      └─ 运行时自动挂载（不改 SampleScene.unity）                           │
│          ExhibitManager + ExhibitCache ──► GET /exhibits、/assets/{path}   │
│             ├─ glTFast 6.0.1 加载 glb → 展台 / 斜面铭牌 / 聚光 / Turntable / 单盒碰撞体 │
│             ├─ ExhibitSignage → 入口导览牌 + 五条展线吊牌（世界空间文字）     │
│             └─ ExhibitInteractor → ExhibitInfoPanel → ExhibitInspectController │
└──────────────────────────────┬─────────────────────────────────────────────┘
                               │ HTTP/JSON，端口 8000；资源根 assets/models/
                               ▼
                   backend（FastAPI，无用户系统）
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
| 后端 | Python 3.13 / FastAPI、Uvicorn、Pydantic；测试 pytest + httpx2（登录与用户库已移除，不再依赖 SQLAlchemy / SQLite / PyJWT / bcrypt） |
| 通信 | HTTP REST + JSON（`http://127.0.0.1:8000` 或局域网 `http://<电脑IP>:8000`）；WebSocket 暂未实现 |
| 3D 资产 | Blender 5.3（Blender Python 脚本化建模 / 渲染 / 可拆解装配）、glb（贴图内嵌）/ blend（不入库） |
| 工程化 | Git + GitHub、Git LFS、Docker / Docker Compose、GitHub Actions（backend pytest + docker build）、GitHub Pages |

## 项目结构

```text
nb9/
├── UnityVR/                     # Unity 客户端工程
│   ├── Assets/
│   │   ├── Scenes/              # SampleScene（展厅漫游，唯一启用场景）
│   │   ├── Scripts/
│   │   │   ├── Exhibits/        # ExhibitModels / ExhibitCache / ExhibitManager / ExhibitStyle / ExhibitSignage / Turntable /
│   │   │   │                    # ExhibitInfo / ExhibitInteractor / ExhibitInfoPanel / ExhibitInspectController / ExhibitLighting / ExhibitWorldUI
│   │   │   ├── Player/          # FirstPersonController、Desktop/Xr/ScriptedInputProvider、PlayerInputRouter、VrPerformance
│   │   │   ├── Interaction/     # IInteractable、DoorInteractor、DoorController
│   │   │   └── UI/              # PanoramaHUD、PreviewHUD、VrSceneMenu（头显场景导览菜单）
│   │   ├── Editor/              # 场景搭建脚本 + GltfSpike.cs（glTF 验证）+ PicoXrSetup.cs（Android XR 加载器）
│   │   ├── Resources/Fonts/     # NB9Sans.ttf（思源黑体子集，世界空间展签 / 铭牌 / 面板共用）
│   │   ├── Resources/Shaders/   # ExhibitOverlayUI.shader（NB9/OverlayUI，头显世界 UI 置顶）、ExhibitText3D.shader（NB9/Text3D，世界文字）
│   │   ├── XR/                  # XRGeneralSettings.asset（Android 指派 PXR Loader）
│   │   ├── Models/ Textures/ Materials/ Resources/ Shaders/ XRI/ Generated/
│   │   └── Artifacts/           # 早期外部资产生成物（见 docs/README.md「待确认清理」）
│   ├── Packages/                # manifest.json / packages-lock.json + 内嵌 PICO 包
│   └── ProjectSettings/
├── backend/                     # FastAPI 后端
│   ├── app/                     # main.py / config.py / exhibits.py
│   ├── content/                 # exhibits.json（v6：19 展品 + 12 展板）、exhibition_presets.json、README.md
│   ├── tests/                   # conftest.py + test_health / test_exhibits / test_assets / test_manifest / test_exhibitions_switch（33 例）
│   ├── requirements.txt / requirements-dev.txt / pytest.ini
│   ├── Dockerfile / .dockerignore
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
| 展品清单与资源路径 | `NB9_CONTENT_FILE` / `NB9_ASSET_ROOT`（可选） | 默认 `backend/content/exhibits.json`、仓库 `assets/models/`；另有 `NB9_PRESETS_FILE`、`NB9_ACTIVE_STATE_FILE` |
| 换展状态 | `backend/data/active_exhibition.json`（运行时） | 后台切换展览的模型后写入；删除即恢复默认 `all` / revision 0；不进仓库 |
| 服务端口 | `uvicorn --port 8000`、compose `8000:8000` | 本机 `http://127.0.0.1:8000` |
| Unity 后端地址 | `UnityVR/Assets/Scripts/Exhibits/ExhibitManager.cs` 的 `baseUrl` | 默认 `http://127.0.0.1:8000`；PICO 真机改为电脑局域网 IP |
| Unity 启动场景 | `ProjectSettings/EditorBuildSettings.asset` | 仅 `SampleScene`（Build 0，唯一启用场景） |
| PICO XR 加载器 | `UnityVR/Assets/XR/XRGeneralSettings.asset`（`EditorBuildSettings.m_configObjects` 的 `com.unity.xr.management.loader_settings`） | Android 已指派 `Unity.XR.PICO.PXR_Loader`、`InitManagerOnStart=1`；切平台或重建后执行菜单 `NB9/PICO/配置 Android XR 加载器`（`Assets/Editor/PicoXrSetup.cs`） |
| Git LFS | `.gitattributes` + `git lfs install/pull` | glb / png / mp4 等二进制走 LFS，规则见 `AGENTS.md` 第 13 节；`.blend`/`*.mp4` 被 `.gitignore` 忽略 |
| Docker | `docker-compose.yml` + `backend/Dockerfile` | 无需任何密钥文件；运行时换展状态持久化到命名卷 `nb9-data` |

## 团队分工

项目由 4 人协作完成（成员姓名待补充），角色分工：

| 角色 | 主要职责 |
| --- | --- |
| Unity 场景与建模（A） | 展品建模与 glb 导出、可拆解装配动画、场景搭建、材质光照 |
| VR 交互与客户端（B） | 手柄 / 桌面交互、UI、清单驱动加载、拾取与信息面板、放大观察、APK 打包 |
| 后端与动态加载（C） | FastAPI 展品清单/资源/换展接口、缓存与版本策略、Docker 部署、测试与 CI |
| 测试、文档与汇报（D） | 集成测试、PRD 与计划、文档维护、演示录屏与课程设计报告 |

> 详细分工见 [docs/团队分工.md](docs/团队分工.md)（分周任务为初始计划，实际进展以本地 `RSI/后续制作计划.md` 为准）。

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
python -m venv .venv
source .venv/bin/activate          # Windows: .venv\Scripts\Activate.ps1
pip install -r requirements.txt
uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
```

**Docker（在仓库根目录）**

```bash
docker compose up --build -d
```

启动后：`http://localhost:8000/ping`（健康检查）、`http://localhost:8000/docs`（接口文档）、`http://localhost:8000/exhibits`（展品清单）。不需要任何 `.env` 或密钥。

**测试（仓库根目录）**

```bash
backend\.venv\Scripts\python.exe -m pytest backend\tests -q   # Windows；Linux/macOS 用 backend/.venv/bin/python
# 当前基线：33 passed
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
3. 打开 `Assets/Scenes/SampleScene.unity` 直接运行（Build Settings 里只有这一个启用场景）。进入后展品系统、展签导视与交互组件会自动创建，无需修改场景文件。
4. 确保后端在运行（默认 `http://127.0.0.1:8000`）；展品从 `/exhibits` 拉取并缓存到 `Application.persistentDataPath/cache/exhibits/`。后端不可用时自动退回本地缓存；没有缓存时在入口外放 1 件内置兜底展品。
5. 桌面调试：鼠标锁定视角后 `E` / `F` / 左键与展品交互，`Esc` 关闭面板；信息面板打开后再按 `E` / 扳机进入放大观察（鼠标拖动或 `A·D` / `↑↓` 左右上下旋转，滚轮或 `W·S` 缩放，`E` / `Esc` 返回）。头显端（Neo3）：`PlayerInputRouter` 检测到头显会自动切 XR 模式并启用头部旋转追踪；左摇杆移动（方向跟随头部、XR 柔和加减速）/ 观察缩放 / 菜单选择，右摇杆分段转向 / 观察旋转，扳机交互·确认·返回，A/X 跳跃·确认·观察复位，B/Y 关闭·返回·漫游重置视角，菜单键开关暂停/导览菜单，L3 快走锁定/快速缩放/定位当前，R3 返回上一传送点/观察自动旋转，握持键快走加速/观察精细控制；信息卡、准星提示、观察条、暂停/导览菜单与短提示均为世界空间 UI，渲染预算由 `VrPerformance` 自动应用（详见 `docs/unity-exhibits.md` §6.6）。PICO 打包前先在非 Play 状态执行菜单 `NB9/PICO/配置 Android XR 加载器`（工程已生成 `Assets/XR/XRGeneralSettings.asset` 并指派 PXR Loader）。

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
| [docs/API.md](docs/API.md) | 后端现行接口契约（ping / exhibits / panels / assets / 换展）；登录与 `/auth/*` 已移除，留待项目最后阶段 | 现行 |
| 本地 RSI/后续制作计划.md（不入库） | 当前优先级、里程碑、任务依赖、风险与 RSI 进展 | 本地 |
| [docs/unity-exhibits.md](docs/unity-exhibits.md) | Unity 展品系统合并说明：glTFast 验证、ExhibitManager 缓存、拾取面板、放大观察 | 现行 |
| [docs/环境配置.md](docs/环境配置.md) | Git/SSH/LFS、后端、Unity、Docker 实际配置与验证记录 | 现行 |
| [docs/新成员上手.md](docs/新成员上手.md) | 从零开始：装软件、克隆、启动后端、打开 Unity、协作流程 | 现行 |
| [docs/原型说明.md](docs/原型说明.md) | 原型范围、19 件展品与客户端界面现状 | 现行 |
| [assets/models/README.md](assets/models/README.md) | 19 件展品与早期资产清单、可拆解装配、提示词与工具 | 现行 |
| [docs/PRD_v0.1.md](docs/PRD_v0.1.md) | 需求基线（v0.1；登录/认证部分已暂缓移除，实现现状见后续制作计划） | 基线 |
| [docs/团队分工.md](docs/团队分工.md) | 角色职责、协作接口与初始分周任务 | 参考 |
| [docs/迭代计划_3周.md](docs/迭代计划_3周.md) | 2026-12-14 三周迭代计划（W1 过程记录；W2 起由后续制作计划接续） | 历史 |
| [docs/开题报告/方案一_沉浸式虚拟展厅.md](docs/开题报告/方案一_沉浸式虚拟展厅.md) | 立项报告 | 立项 |
| [docs/exhibit-preview.html](docs/exhibit-preview.html) | 早期单文件 Three.js 预览（仅摆钟/行星齿轮/E61 咖啡机，不含 19 件展品） | 待 T22 重做 |
| [docs/assets.md](docs/assets.md) | 大资产去向策略、网盘登记表、Git LFS 说明 | 现行 |
| [docs/archive/](docs/archive/) | 历史汇报材料、早期建模技术问答、LFS 迁移操作单（存档） | 历史快照 |