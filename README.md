# NB9 · 元宇宙技术基础期末项目

> 面向 PICO 一体机的「宁波博物馆」原型沉浸式虚拟展厅（Unity VR 客户端 + Python FastAPI 后端，前后端分离）。
> 《元宇宙技术基础》课程设计，4 人小组协作完成。

---

> **2026-12-18 进展**：圆明园十二兽首已用用户提供的 `assets/十二生肖雕塑.blend` 只读转换替换（12 件 / 532,103 面）并入主清单，`exhibits.json` 升 **version 8 / 31 件**、批次 **5 批 7/7/5/7/5**（宁波 3 批 + 兽首专题区 2 批）、兽首移入北侧专题区；T18 之外的扩展资产（早期机械 6 件 + 开放许可 14 件，1,962,187 面）登记在 `assets/models/EXTENDED.md`、不进主展厅；T25 放大观察界面重做（沉浸态隐藏 HUD/准星、安全区入画、渐晕、信息卡与按钮组）。以上已合并 `main`（`e4bb766`）并推送；**`v0.4` tag / Release 暂缓**，等一次 Unity Play 验收（见 `docs/重大决策待确认.md` M12、`docs/release-v0.4.md`）。

## 项目简介

以宁波博物馆为原型的沉浸式虚拟展厅：观众在 PICO / 桌面客户端里漫游、查看 19 件展品与 12 块展板；布展方通过后端清单与换展接口更换展品，**不改 APK 就能更新展厅内容**（「换展品不改包」）。展品均为教学示意性复刻，不对应馆藏真品。

- 需求基线（v0.1）：[PRD_v0.1.md](docs/PRD_v0.1.md)
- 当前计划与优先级：本地 `RSI/后续制作计划.md`
- 完整文档索引：[docs/README.md](docs/README.md)

## 当前状态（2026-12-18）

**已完成 / 可用**

| 模块 | 现状 |
| --- | --- |
| 后端 | FastAPI：健康检查 `/ping`、`/docs`；展品接口 `GET /exhibits`、`/exhibits/version`、`/exhibits/{id}`、`/panels`、`/exhibits/batches(?zone=)`、`/assets/{path}`（GET/HEAD、ETag/304、Range/206）；后台换展 `GET /exhibitions/presets`、`POST /exhibitions/switch`（7 个预设，响应含 `batch_count/batches[]`）；独立批次配置 `exhibit_batches.json`（5 批 7/7/5/7/5，宁波 3 批 + 兽首专题区 2 批，zone 1..5，不改清单 version 8）；`pytest` **39 例全绿** + `.github/workflows/backend.yml`（pytest + docker build）。**登录 / 用户系统暂缓**：`LoginScene`、`/login`、`/auth/*` 与 SQLite 用户库已从工程移除，留到项目最后阶段再做 |
| 展品内容 | `backend/content/exhibits.json` version 8：19 件宁波博物馆展品（大厅五条展线，x = -11 / -5.5 / 0 / 5.5 / 11，z = -47 / -41.5 / -36 / -30.5；第 03 展线第三排留空作横向通道，尽头是万工轿）+ 12 件圆明园十二兽首转换版（北侧专题区两排 x=-11/-6.6/-2.2/2.2/6.6/11，z=-24.2/-18.8，scale 1.7），共 31 件 + 12 块展板；`exhibition_presets.json` 7 个预设（all / focus / bronze / celadon / silver / folk / zodiac） |
| Unity 客户端 | 工程 `UnityVR/`：**Unity 2022.3.62f3c1** + PICO SDK 2.5.3（内嵌）+ XRI 2.0.0 + **glTFast 6.0.1**；`SampleScene` 单场景启动（漫游 / 门交互 / 全景 HUD）；运行时自动挂载展品系统：清单拉取、缓存/跨版本复用、glTF 动态加载、统一展陈规范（小件自动放大、圆形展台 + 台面、编号斜面铭牌、按需点亮聚光灯）、单盒碰撞体、入口导览牌 + 五条展线吊牌、射线拾取 + 信息面板 + 放大观察；2026-12-16/17 更新：展厅灯光与界面排版优化、头显端全键位手柄映射/世界空间信息卡与暂停导览菜单（`ExhibitWorldUI`/`VrSceneMenu`）/视角回正与舒适移动、`VrPerformance` 头显渲染预算、Android PXR Loader 已配置（详见 [docs/unity-exhibits.md](docs/unity-exhibits.md) §6.5–6.6）；**T19 分批按需加载**（每批 7 件、12 m 加载 / 20 m 滞回卸载、信息面板/放大/拆解中整批延迟卸载、`FetchPresetsJson/SwitchPreset` 协程）；**T12 实时拆解控制器脚本与 5 件 `*_explode.glb` + meta 仍在库**，但 **`ExhibitInfoPanel.cs` 按远端版本合并后暂无「结构拆解（实时）」按钮/自动挂载，当前 Unity UI 无法进入拆解（待恢复）**；**T15 展板贴图** 12 张 + `PanelBoardSetup.cs` 菜单 ⑧（待执行）；合并远端前相关脚本曾通过 Roslyn 静态编译，合并后未重跑；本机 Unity 编辑器 PID 33236 占用工程，T12/T15 完整 Play 验证待做；后端未启动时 Editor.log 显示回退旧 v5 缓存仅 6 件（已启动本地后端 PID 30324，提供 v8/31 件与 5 批 7/7/5/7/5，待重进 Play 验证） |
| 3D 资产 | 19 件展品（`.glb` + 三视图 + textures + README，合计 393,190 三角面，见 [assets/models/README.md](assets/models/README.md)）；可拆解展示装配 **5/5 完成**：`silver_palace`、`silver_pagoda`、`sedan_chair`、`bamboo_deer_cup`、`celadon_chicken_ewer`（各含 `build_explode.py` + 验证帧 + README，五件均导出 `*_explode.glb` + `*_explode_meta.json` 供 Unity/网页实时拆解）；**T18 精修**：拆解精修 **5/5** 已另存（各含 `build_explode_refined.py`、`*_explode_refined.glb` + `_meta.json`、4 张 `*_refined_*.png`）；静态模型精修 **7 件**已完成（`bronze_mirror_chariot` 66,220 面不变、`celadon_stack_jar` 22,552、`celadon_crane_ewer` 19,984、`changsha_ewer` 27,204、`bamboo_maitreya` 29,048、`celadon_begonia_cup` 12,304、`celadon_mise_bowl` 10,720，各有 `build_refined.py`、`*_refined.glb` 与 3 张 refined 渲染），剩余 7 件 P2 待做；原 T11/原 glb/原渲染图均未覆盖；refined 资产尚未接入 Unity/展示页；**T23 圆明园十二兽首** 12 件（7 回归原件 + 5 推测复原，100,960 面，`assets/models/yuanmingyuan_zodiac/README.md`，未接入后端清单）；开放许可文物合集 14 件；早期资产：摆钟、行星齿轮减速器、E61 咖啡机、越窑青釉荷叶带托茶盏（示意性复刻） |
| 工程化 | Git LFS（2026-12-15 完成历史迁移）、提交规范 `AGENTS.md`、Issue/PR 模板、`docs/API.md`、`docs/环境配置.md`、`docs/架构说明.md`、`docs/测试记录.md`、`docs/release-v0.3.md`（已更新现状提示：v0.3 tag 已存在但只覆盖远端 main，GitHub Release/版本策略待确认）、`docs/后续制作计划.md`、后端 pytest 39 例 + CI、Docker Compose；模型提示词与可拆解动画提示词见 `assets/models/模型提示词/` |

**进行中 / 待办（详见本地 `RSI/后续制作计划.md`）**

| 任务 | 说明 |
| --- | --- |
| Unity 编辑器 Play 验证（阻塞） | 本机 Unity 编辑器 PID 33236 占用 `UnityVR` 工程，batchmode 不可用；后端已启动（PID 30324，`0.0.0.0:8000`，`/exhibits` v8/31 件、`/exhibits/batches` 5 批 7/7/5/7/5），但 Editor.log 在后端未运行时显示回退旧 `v5` 缓存仅 6 件；需重新进入 Play 验证拉取 v8/31 件、T19 分批加载/卸载、T15 菜单 `Tools/宁波博物馆/⑧ 布置展板（12 块）`、T20 换展协程并保存场景；合并远端后未重跑 Roslyn/完整 Play；**本轮未改 `SampleScene.unity`、未做完整 Play/真机验证** |
| T12 实时拆解入口（P0 缺口） | 合并远端 `ExhibitInfoPanel.cs` 后，面板已无「结构拆解（实时）」字段/按钮，全仓库无 `AddComponent<ExhibitDisassemblyController>`；`ExhibitDisassemblyController.cs`/`ExhibitExplodeMeta.cs` 与 5 件原始拆解资产仍在库（另有 T18 5 件 refined），`ExhibitManager.IsExhibitProtected` 仍保留保护引用；需将本地 T12 UI/挂载逻辑合入远端面板并 Play 验证（见 `docs/后续制作计划.md` D1） |
| T15 剩余项（展板贴图/场景展示） | 12 张 1024×682 牌面贴图已入 `UnityVR/Assets/Textures/Panels/`（`tools/generate_panel_textures.py` 可复现）；`PanelBoardSetup.cs` 幂等菜单已写并静态编译通过，**待 Unity 菜单 ⑧ 执行确认朝向/遮挡后保存场景** |
| T21 博物馆内部参考与场景还原 | 第一阶段完成：`docs/museum-interior-reference.md`（10 个公开来源/版权声明/场景盘点）与 `docs/museum-interior-plan.md`（幂等 Editor 脚本方案/四阶段/验收/回退）；场景材质灯光/装饰改造待下一阶段执行 |
| T18 模型与拆解动画精修（第二轮） | 用户指定 P1：**拆解精修 5/5 已完成**（`silver_palace`、`celadon_chicken_ewer`、`silver_pagoda`、`sedan_chair`、`bamboo_deer_cup`，另存 `*_explode_refined.*`，原 T11 未动）；**静态精修 7 件已完成**（`bronze_mirror_chariot`、`celadon_stack_jar`、`celadon_crane_ewer`、`changsha_ewer`、`bamboo_maitreya`、`celadon_begonia_cup`、`celadon_mise_bowl`）；剩余 7 件 P2 待做（`celadon_pillow`、`pottery_eagle_dou`、`celadon_lotus_cup_saucer`、`bamboo_pine_cup`、`bamboo_brushpot`、`wood_clog`、`bronze_yue_rowing`），详表见 `docs/t18-refinement-plan.md`；不删模型/不减面/不覆盖原资产 |
| T16 发布准备 | `docs/架构说明.md`、`docs/测试记录.md`、`docs/release-v0.3.md`、`docs/后续制作计划.md` 已按 2026-12-18 现状更新；**`v0.3` tag 已在本地与 `origin/main` 存在（`4f06c4b`），但只覆盖远端 main 更新，不含当前分支 T12/T18/T19/T20/T22 等提交**；GitHub Release 未核实，推荐保留 v0.3 不动、合并后新打 v0.4（待用户确认） |
| 旧物清理待确认 | 旧 10 MB `docs/exhibit-preview.html`（T22 新页 `docs/exhibit-preview-v2.html` 已完成）、`docs/pagoda/`、`UnityVR/Assets/Artifacts/Pagoda/` 等需用户确认后删除（见 [docs/README.md](docs/README.md)） |
| 头显交互与性能优化（2026-12-17/18） | 已在 Unity 侧完成全键位手柄映射、暂停/导览菜单、视角回正与舒适移动、`VrPerformance` 渲染预算、Android PXR Loader 配置（见 `docs/unity-exhibits.md` §6.5–6.6）；**真机实测仍待头显验证**；资产轻量化/PICO 真机打包按原约定仍不纳入当前计划；登录/用户系统留到项目最后阶段 |

## 模块关系

```text
┌──────────────── UnityVR（Unity 2022.3.62f3c1 / PICO Neo3）────────────────┐
│ SampleScene ── 漫游 / 门交互 / 全景 HUD（第一人称输入：桌面 / XR）          │
│      └─ 运行时自动挂载（不改 SampleScene.unity）                           │
│          ExhibitManager + ExhibitCache ──► GET /exhibits、/assets/{path}   │
│             ├─ glTFast 6.0.1 加载 glb → 展台 / 斜面铭牌 / 聚光 / Turntable / 单盒碰撞体 │
│             ├─ ExhibitSignage → 入口导览牌 + 五条展线吊牌（世界空间文字）     │
│             ├─ ExhibitInfoPanel → ExhibitInspectController / ExhibitDisassemblyController（T12 实时拆解）│
│             ├─ PanelBoardSetup（Editor 菜单 ⑧，T15 展板 _VR_Panels，待执行）  │
│             └─ ExhibitInteractor → 拾取高亮 / 信息面板                        │
└──────────────────────────────┬─────────────────────────────────────────────┘
                               │ HTTP/JSON，端口 8000；资源根 assets/models/
                               ▼
                   backend（FastAPI，无用户系统）
                    ├─ /ping                健康检查
                    ├─ /exhibits*           清单 / 版本 / 单件详情（ETag/304）
                    ├─ /panels              展板清单（12 块）
                    ├─ /exhibits/batches    批次/分区（7/7/5/7/5，宁波 3 批 + 兽首 2 批，随换展激活集合过滤；T20）
                    ├─ /exhibitions/*       换展预设与切换（revision +1 → 有效 version 递增）
                    └─ /assets/{path}       模型/图片下载（GET/HEAD、Range/206、白名单后缀、防穿越）

backend/content/{exhibits.json, exhibition_presets.json, exhibit_batches.json}  ← 布展内容/预设/批次
docs/exhibit-preview-v2.html + exhibit-preview-data.js ── T22 静态展示页（API / 静态清单 / 快照）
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
│   │   │   ├── Exhibits/        # ExhibitModels / ExhibitCache / ExhibitManager / ExhibitStyle / ExhibitSignage /
│   │   │   │                    # Turntable / ExhibitInfo / ExhibitInteractor / ExhibitInfoPanel / ExhibitInspectController
│   │   │   ├── Player/          # FirstPersonController、Desktop/Xr/ScriptedInputProvider、PlayerInputRouter
│   │   │   ├── Interaction/     # IInteractable、DoorInteractor、DoorController
│   │   │   └── UI/              # PanoramaHUD、PreviewHUD、VrSceneMenu（头显场景导览菜单）
│   │   ├── Editor/              # 场景搭建脚本（NbbwgImporter/MuseumTourSetup/...）+ PanelBoardSetup.cs（T15）+ GltfSpike.cs + PicoXrSetup.cs / Nb9AndroidBuild.cs
│   │   ├── Resources/Fonts/     # NB9Sans.ttf（思源黑体子集，世界空间展签 / 铭牌 / 面板共用）
│   │   ├── Models/ Textures/ Materials/ Resources/ Shaders/ XR/ XRI/ Generated/
│   │   └── Artifacts/           # 早期外部资产生成物（见 docs/README.md「待确认清理」）
│   ├── Packages/                # manifest.json / packages-lock.json + 内嵌 PICO 包
│   └── ProjectSettings/
├── backend/                     # FastAPI 后端
│   ├── app/                     # main.py / config.py / exhibits.py
│   ├── content/                 # exhibits.json（v8：31 展品 + 12 展板）、exhibition_presets.json（7 预设）、exhibit_batches.json（5 批）、README.md
│   ├── tests/                   # conftest.py + test_health / test_exhibits / test_assets / test_manifest / test_exhibitions_switch / test_batches（39 例）
│   ├── requirements.txt / requirements-dev.txt / pytest.ini
│   ├── Dockerfile / .dockerignore
│   └── README.md
├── assets/models/               # 3D 资产（索引见 assets/models/README.md）
│   ├── <19 个展品目录>/         # .glb / 三视图 / textures / README；5 件含 build_explode.py、*_explode_*.png；十二兽首在 yuanmingyuan_zodiac/
│   ├── longcase_clock/ planetary_gearbox/ e61_espresso/ e61_espresso2/ yue_ware_lotus_cup_saucer/  # 早期资产
│   ├── _auto/                   # 早期夜间建模工具（Tk 界面 + 发送引擎，本地工具）
│   └── 模型提示词/              # 19 件建模提示词、可拆解动画提示词、早期样例
├── docs/                        # 文档与项目网页（架构/测试/API/unity-exhibits/展示页等，索引见 docs/README.md）
├── tools/                       # 可复现工具（generate_panel_textures.py 展板贴图）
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
# 当前基线（2026-12-16）：39 passed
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
4. 确保后端在运行（默认 `http://127.0.0.1:8000`，`/exhibits` 当前 v8/31 件）；展品从 `/exhibits` 拉取并缓存到 `Application.persistentDataPath/cache/exhibits/`，按批次（每批 7 件、12 m 加载 / 20 m 卸载）按需加载；后端不可用时自动退回本地缓存（本机旧 `v5` 缓存仅 6 件，会导致「只显示少量模型」的假象，先启动后端再重进 Play 拉取 v8/31 件，必要时清理旧缓存）；没有缓存时在入口外放 1 件内置兜底展品。
5. 桌面调试：鼠标锁定视角后 `E` / `F` / 左键与展品交互，`Esc` 关闭面板；信息面板打开后再按 `E` / 扳机进入放大观察（拖动旋转、滚轮缩放）；面板内「结构拆解（实时）」用于进入 5 件拆解展示（当前合并远端 `ExhibitInfoPanel.cs` 后该入口暂缺，待恢复）。展线上方吊牌与入口导览牌为世界空间文字，头显里可直接阅读。头显端（Neo3）：`PlayerInputRouter` 自动切 XR 并启用头部旋转追踪，左/右摇杆、扳机、A/X、B/Y、菜单键、L3/R3、握持键全键位映射；信息卡/提示/观察条/暂停导览菜单为世界空间 UI；渲染预算由 `VrPerformance` 自动应用（详见 `docs/unity-exhibits.md` §6.6）。
6. 展板布置（T15）：在 Unity 菜单执行 `Tools/宁波博物馆/⑧ 布置展板（12 块）`（依赖 `UnityVR/Assets/Textures/Panels/` 12 张贴图），确认朝向/无遮挡后保存场景；`⑧b 移除展板` 可撤销。因本机 Unity 编辑器占用工程，该菜单尚未执行与 Play 验证。PICO 打包前先在非 Play 状态执行菜单 `NB9/PICO/配置 Android XR 加载器`（工程已生成 `Assets/XR/XRGeneralSettings.asset` 并指派 PXR Loader）。

## 协作规范

- 从 `main` 拉取最新代码后再创建功能分支：`feature/xxx`、`fix/xxx`、`docs/xxx`
- 提交信息格式 `<type>(<scope>): <subject>`，中文简明描述，例如 `feat(interaction): 实现手柄射线拾取`
- 通过 Pull Request 合并代码，至少一名成员 review 后再合并；`main` 不直接推送
- 按路径显式 `git add`，不使用 `git add -A` / `git add .`；大文件走 Git LFS，`.blend` / `*.mp4` 不入库
- 详见 [CONTRIBUTING.md](CONTRIBUTING.md) 与 [AGENTS.md](AGENTS.md)

## 项目网页与文档

项目介绍网页：[docs/index.html](docs/index.html)（可直接用浏览器打开，也可通过 GitHub Pages 发布）；模型展示页（T22）：[docs/exhibit-preview-v2.html](docs/exhibit-preview-v2.html)（读取 `backend/content` 静态清单/后端 API 或内嵌快照回退；3D 需联网加载 Three.js CDN，模型按需从本地仓库/后端或 LFS 媒体地址加载；旧版 `docs/exhibit-preview.html` 待确认删除）。

**文档索引**（完整状态与历史归档见 [docs/README.md](docs/README.md)）

| 文档 | 说明 | 状态 |
| --- | --- | --- |
| [docs/README.md](docs/README.md) | 文档总览、状态、归档与待确认清理项 | 现行 |
| [docs/API.md](docs/API.md) | 后端现行接口契约（ping / exhibits / panels / assets / 换展）；登录与 `/auth/*` 已移除，留待项目最后阶段 | 现行 |
| [docs/后续制作计划.md](docs/后续制作计划.md) | 2026-12-18 现状分析、分阶段计划（阶段 0–4）、优先级/时间节点/交付物/依赖/风险与待确认决策点 | 现行 |
| 本地 RSI/后续制作计划.md（不入库） | 历史 RSI 计划与进展（以 `docs/后续制作计划.md` 与测试记录为准） | 本地 |
| [docs/unity-exhibits.md](docs/unity-exhibits.md) | Unity 展品系统合并说明：glTFast 验证、ExhibitManager 缓存、拾取面板、放大观察 | 现行 |
| [docs/架构说明.md](docs/架构说明.md) | 系统架构、模块/目录、数据流、部署与已知限制（2026-12-18 现状，含 T12 入口缺口与缓存说明） | 现行 |
| [docs/测试记录.md](docs/测试记录.md) | 实测记录至 2026-12-18：pytest 39、T22 Chrome 验证、T15 贴图/静态编译、十二兽首接入（v7/31）、阶段 A-2 扩展资产索引、阶段 B-1 落位与批次（v8 / 5 批 7/7/5/7/5）、Unity PID 33236 与 v5 缓存 6 件问题、Play 待手测清单 | 现行 |
| [docs/release-v0.3.md](docs/release-v0.3.md) | 现状发布说明：v0.3 tag 已存在（仅远端 main 范围）、当前分支待并入内容、v0.4 发布建议与步骤 | 草稿（待确认） |
| [docs/museum-interior-reference.md](docs/museum-interior-reference.md) / [plan](docs/museum-interior-plan.md) | T21 宁波博物馆内部参考调研与场景还原方案（场景改造待执行） | 现行 |
| [docs/环境配置.md](docs/环境配置.md) | Git/SSH/LFS、后端、Unity、Docker 实际配置与验证记录 | 现行 |
| [docs/新成员上手.md](docs/新成员上手.md) | 从零开始：装软件、克隆、启动后端、打开 Unity、协作流程 | 现行 |
| [docs/原型说明.md](docs/原型说明.md) | 原型范围、19 件展品与客户端界面现状 | 现行 |
| [assets/models/README.md](assets/models/README.md) | 19 件展品与早期资产清单、可拆解装配、提示词与工具 | 现行 |
| [docs/PRD_v0.1.md](docs/PRD_v0.1.md) | 需求基线（v0.1；登录/认证部分已暂缓移除，实现现状见后续制作计划） | 基线 |
| [docs/团队分工.md](docs/团队分工.md) | 角色职责、协作接口与初始分周任务 | 参考 |
| [docs/迭代计划_3周.md](docs/迭代计划_3周.md) | 2026-12-14 三周迭代计划（W1 过程记录；W2 起由后续制作计划接续） | 历史 |
| [docs/开题报告/方案一_沉浸式虚拟展厅.md](docs/开题报告/方案一_沉浸式虚拟展厅.md) | 立项报告 | 立项 |
| [docs/exhibit-preview-v2.html](docs/exhibit-preview-v2.html) | 新版展品图鉴/3D 展示页（19 展品 + 12 展板、单件懒加载、5 件实时拆解、移动端，主文件 55 KB） | 现行（T22 完成） |
| [docs/exhibit-preview.html](docs/exhibit-preview.html) | 旧版单文件 Three.js 预览（仅摆钟/行星齿轮/E61 咖啡机，10 MB，不含 19 件展品） | 旧版，待用户确认删除 |
| [docs/assets.md](docs/assets.md) | 大资产去向策略、网盘登记表、Git LFS 说明 | 现行 |
| [docs/archive/](docs/archive/) | 历史汇报材料、早期建模技术问答、LFS 迁移操作单（存档） | 历史快照 |