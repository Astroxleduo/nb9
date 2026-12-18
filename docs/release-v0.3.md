# NB9 发布说明（v0.3 tag 已存在，待确认版本策略与 GitHub Release）

> 状态（2026-12-18 核对）：**`v0.3` tag 已在本地与远端存在**（`origin/main` 指向 `4f06c4b`，tag 对象 `fff14441cdad1f9e62f0d27b64ffe3873c43220e`，peeled `4f06c4bc73a4c5bed6a01d8deff6acdee583210c`）；**尚未核实 GitHub Release 是否已创建**。本文件此前写于旧草稿，原「未打 tag / 未推送」描述已过时。
>
> **关键差异**：`v0.3` tag 树包含远端 main 的 12-17/18 更新（VR 全键位/视角回正/暂停菜单/世界空间 UI/`VrPerformance`/Android PXR Loader/glTFast 着色器修复等），但**不包含本地 `feature/docs-release` 的 T12/T18/T19/T20/T22 等提交**（已抽查 tag 树无 `ExhibitDisassemblyController.cs`、`exhibit-preview-v2.html`、`exhibits/batches` 路由、`batchSize`）。因此发布前必须先做版本决策：推荐保留已有 `v0.3` 不动，合并当前分支后新打 **v0.4**；不要未经确认强推/移动已有 tag。

## 1. `v0.3` tag（`4f06c4b`）实际范围

### Unity / 头显与打包
- 2026-12-17/18 远端 VR 更新：展厅灯光与界面排版优化；头显端全键位手柄映射、视角回正与舒适移动；世界空间信息卡/提示/观察条（`ExhibitWorldUI`）与暂停/导览菜单（`VrSceneMenu`）；`VrPerformance` 渲染预算。
- Android / PICO 配置：`PicoXrSetup.cs` 配置 Android XR Loader（`Assets/XR/XRGeneralSettings.asset`）、`Nb9AndroidBuild.cs` 菜单 `NB9/PICO/打包 Android APK`；本轮未做真机/APK 实测。
- glTFast 着色器修复及其构建合并提交。

### 后端 / 内容
- FastAPI 应用版本 `0.4.0`；无鉴权、无数据库；内容清单 version 6（19 展品 + 12 展板）。
- 本 tag 树中未发现 T20 批次接口 `exhibits/batches`（该接口在 `feature/docs-release`）。

### 文档
- 远端项目文档与状态更新；未包含本地 T16 的 `架构说明.md`/`测试记录.md`/`release-v0.3.md` 现状版与 T18 精修记录。

## 2. 本地 `feature/docs-release` 待并入内容（相对 tag v0.3）

### 展品与 T18 精修
- 19 件宁波博物馆展品（393,190 三角面）及 T11 可拆解装配 5/5。
- **T18 拆解精修 5/5**：`silver_palace`（90 节点 / 21,572 面）、`celadon_chicken_ewer`（23 / 28,216）、`silver_pagoda`（340 / 21,152）、`sedan_chair`（102 / 23,039）、`bamboo_deer_cup`（18 / 30,620）；各含 `build_explode_refined.py`、`*_explode_refined.glb` + `_meta.json`、4 张 `*_refined_*.png`，原 T11 产物未动。
- **T18 静态精修 7 件**：`bronze_mirror_chariot`（T18-6，17 个 `BM_*` 对象，66,220 面不变）、`celadon_stack_jar`（T18-7，22,552 面）、`celadon_crane_ewer`（T18-8，19,984 面）、`changsha_ewer`（T18-9，27,204 面）、`bamboo_maitreya`（T18-10，29,048 面）、`celadon_begonia_cup`（T18-11，12,304 面）、`celadon_mise_bowl`（T18-12，10,720 面）；各含 `build_refined.py`、`*_refined.glb`、3 张 1400² refined 渲染与 README 精修章节；剩余 7 件 P2 待做（`celadon_pillow` 等，见 `docs/t18-refinement-plan.md`）。
- T23 圆明园十二兽首 12 件（7 回归原件 + 5 推测复原，100,960 面，未接后端清单）；开放许可合集 14 件。

### 后端（T20 等）
- 独立 `backend/content/exhibit_batches.json`（3 批 7/7/5，zone 1..3）与 `GET /exhibits/batches(?zone=)`；`POST /exhibitions/switch` 响应追加 `batch_count/batches[]`；pytest **39 passed**（原 33 + `test_batches.py` 6；1 条 Starlette/httpx deprecation warning）。

### Unity（本地分支）
- T19 分批按需加载：`enableBatching=true`、`batchSize=7`、12 m 加载 / 20 m 滞回卸载、信息/放大/拆解保护、`FetchPresetsJson`/`SwitchPreset` 协程；预设按钮未接 UI。
- T15 展板：12 张 1024×682 贴图 + `PanelBoardSetup.cs` 菜单 ⑧/⑧b；**菜单尚未在场景执行**，`SampleScene.unity` 未改。
- T12 实时拆解：`ExhibitDisassemblyController.cs`/`ExhibitExplodeMeta.cs` 与 5 件原始 `*_explode.glb`+meta 存在；**但 `ExhibitInfoPanel.cs` 采用远端版本后已无拆解字段/按钮与自动挂载，当前 Unity UI 无法进入拆解（待阶段 0 合入恢复）**。
- 合并远端后未重新执行 Roslyn 全量静态编译，也未完成 T12/T19/T15/T20 完整 Play 回归；当前 Unity 编辑器 PID 33236。

### T22 展示页与文档
- `docs/exhibit-preview-v2.html`（56 KB）+ `exhibit-preview-data.js`（131 KB）：19 展品/12 展板、单件 glb 懒加载、5 件实时拆解、三级数据源、移动端；Chrome 无头验证通过。**当前仍读原始 `*_explode.glb`/meta，未切 T18 refined**；旧 10 MB `docs/exhibit-preview.html` 待确认删除。
- T21 调研/方案文档（`docs/museum-interior-reference.md`、`museum-interior-plan.md`），场景改造待执行。
- T16 现状文档：`docs/架构说明.md`、`docs/测试记录.md`、`docs/后续制作计划.md`、`docs/t18-refinement-plan.md` 与 README/文档索引/原型说明更新。

## 3. 当前验证记录摘要（详见 `docs/测试记录.md`）

- 2026-12-18：`backend/.venv/Scripts/python.exe -m pytest -q` → **39 passed, 1 warning**（0.84 s）。
- 2026-12-18：后端本地运行（PID 30324，0.0.0.0:8000），`/ping` ok、`/exhibits` version 6 / 19 件、`/exhibits/batches` 3 批（7/7/5）。
- Unity 编辑器 PID 33236；Editor.log 在 2026-12-18 18:31 显示后端离线时退回 `cache/exhibits/v5` 仅 6 件（`累计加载=6/6`）。启动后端后尚未确认重进 Play 拉取 v6/19 件，也未验证 T12/T19/T15/T20。
- 历史记录：T22 Chrome 无头桌面/移动/拆解验证；T15 贴图 12 张尺寸/大小校验；合并远端前 Roslyn 静态编译（T12/T19/T15）通过。**不能据此声称当前合并后已 Play 通过。**

## 4. 运行方式

```bash
# 1) 后端（仓库根 -> backend）
cd backend && .venv\Scripts\python.exe -m uvicorn app.main:app --host 0.0.0.0 --port 8000
# 或 docker compose up --build -d

# 2) 测试（backend/ 目录）
.venv\Scripts\python.exe -m pytest -q          # 39 passed

# 3) 静态展示页（仓库根）
python -m http.server 8137
# 打开 http://127.0.0.1:8137/docs/exhibit-preview-v2.html
# 拆解直达：.../docs/exhibit-preview-v2.html?id=silver_palace&explode=1

# 4) Unity：Unity 2022.3.62f3c1 打开 UnityVR/，确保后端运行后 SampleScene 直接 Play
#    注意：当前 ExhibitInfoPanel.cs 暂无「结构拆解（实时）」入口，需先恢复 T12 UI hook
#    展板菜单：Tools/宁波博物馆/⑧ 布置展板（12 块）（先保存场景/单独提交）
```

## 5. 截图与产物索引

| 内容 | 路径 |
| --- | --- |
| 新版展示页首页（桌面 1440） | `docs/images/t22-home-desktop.png` |
| 新版展示页首页（移动 390） | `docs/images/t22-home-mobile.png` |
| 新版展示页展板 Tab | `docs/images/t22-panels-desktop.png` |
| 新版展示页拆解/高亮/标注 | `docs/images/t22-detail-explode.png` |
| 12 块展板贴图总览 | `docs/images/panels/panels-overview.png` |
| T18 精修验证帧 | 各展品目录 `*_refined_*.png`、`*_refined_{front,3q,detail}.png`（详表 `docs/t18-refinement-plan.md`） |
| 展厅/信息面板/放大观察历史截图 | `docs/images/exhibit-*.png`、`docs/images/gltf-spike-*.png` |

## 6. 已知问题与风险

- **T12 入口缺失**：合并远端 `ExhibitInfoPanel.cs` 后无「结构拆解（实时）」按钮/自动挂载；控制器脚本与资产仍在，需恢复并 Play 验证。
- **版本/tag 语义**：`v0.3` 已存在但只覆盖远端 main；是否新打 `v0.4`、是否补 GitHub Release、如何合并 `feature/docs-release` 需用户确认（见 `docs/后续制作计划.md` D2）。
- **Unity 缓存**：本机旧 v5 缓存只有 6 件；后端未启动时会误判模型变少。演示前启动后端并重进 Play；必要时清理旧缓存。
- **未验证**：合并后的 Unity Play 全流程、T15 菜单实际摆位、T21 场景改造、T22 API 模式/refined 切换联调、PICO 真机 APK 构建与性能、GitHub Pages 线上访问。
- **遗留清理**：旧 10 MB `docs/exhibit-preview.html`、`docs/pagoda/`、`UnityVR/Assets/Artifacts/Pagoda/`、`backend/data/nb9.db`、未跟踪 `.meta` 待用户确认。
- 字体 `NB9Sans` 为子集，新增文案需重新裁剪；`ExhibitDisassemblyController` 为 OnGUI，VR 头显内不可见；3d66 建筑壳贴图体积大。

## 7. 发布步骤（需用户确认后执行，本轮未执行）

> 推荐方案（新版本 v0.4）：保持 `v0.3` 指向 `4f06c4b` 不变，先将 `feature/docs-release` 通过 PR 合并到 `main` 并完成 Play 回归，再打新 tag 与 Release。

```bash
# 1) 通过 PR 合并 feature/docs-release -> main（不要直接改本地受保护 main）
# 2) 在合并后的 main 上验证
cd backend && .venv\Scripts\python.exe -m pytest -q
# 3) 新版本 tag / Release（待用户确认版本号与发布说明）
git tag -a v0.4 -m "NB9 v0.4: 实时拆解恢复 / 分批加载 / T18 精修 / 新版展示页"
git push origin v0.4
gh release create v0.4 --title "NB9 v0.4" --notes-file docs/release-v0.4.md
```

若用户确认必须沿用 `v0.3` 标题：先核实 GitHub Release 现状，再明确说明 tag 树范围或经确认重建 tag（不推荐移动已有 tag）；任何强推/改历史操作需单独确认。