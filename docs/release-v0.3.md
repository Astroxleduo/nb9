# NB9 v0.3 发布说明（草稿，待确认后发布）

> 状态：**草稿 / 未发布**。本文件只做发布准备；尚未创建 `v0.3` tag，尚未推送 `main`/tag，尚未在 GitHub 创建 Release。当前分支 `feature/docs-release`（基于 `bc9ad0b`，含本轮文档提交），按仓库规范应经 PR 合并 `main` 并由用户确认后再发布。上一版本：`v0.2`（已存在）。

## 标题

`NB9 v0.3 · 虚拟展厅迭代版（实时拆解 / 分批加载 / 新版展示页 / 展板与测试文档）`

## 自 v0.2 以来的主要变更

### 展品与 3D 资产
- 19 件宁波博物馆主题展品全部完成（393,190 三角面，glb + 三视图 + README）。
- 可拆解展示装配 **T11 5/5 完成**：`silver_palace`（银殿）、`silver_pagoda`（银塔）、`sedan_chair`（万工轿）、`bamboo_deer_cup`（卧鹿杯）、`celadon_chicken_ewer`（青瓷鸡头壶，盘口无盖、结构分区示意非实际装配）；各含 `build_explode.py`、验证帧、`*_explode.glb` + `*_explode_meta.json`（CE 起新导出）。
- T23 圆明园十二兽首铜像 12 件建模（7 件已回归原件写实建模 + 5 件推测复原，README 醒目标注「推测复原，非文物实测」；100,960 三角面，36 张 1400×1000 视图）；尚未接入后端清单。
- 开放许可文物模型合集 14 件（见 `assets/models/README.md`）。

### Unity 客户端
- **T12 实时拆解控制器**：`ExhibitDisassemblyController.cs` + `ExhibitExplodeMeta.cs`，`ExhibitInfoPanel` 新增「结构拆解（实时）」按钮；读取 5 件 `*_explode.glb` + meta，实时驱动位移/缓动/高亮/标注、播放/暂停/进度/复位；新增 `assets/models/_tools/export_explode_unity.py` 导出前四件 glb+meta（五件共 90/340/102/18/23 节点）。
- **T19 分批按需加载**：`ExhibitManager` 每批 7 件、12m 加载/20m 滞回卸载、首批最近 7 件立即加载、信息面板/放大/拆解中整批延迟卸载保护、公开批次状态、`FetchPresetsJson`/`SwitchPreset` 协程；保留后端换展能力。
- **T15 剩余项**：`tools/generate_panel_textures.py` 按 `exhibits.json` panels 生成 12 张 1024×682 牌面贴图（深色底/琥珀条/`NB9Sans`/页码）；新增 `PanelBoardSetup.cs`（菜单 `Tools/宁波博物馆/⑧ 布置展板（12 块）` / `⑧b 移除展板`）按 `/panels` position/rotation/width/height 创建无碰撞 `_VR_Panels`；**菜单尚未执行，场景摆位待手动验证**。
- **验证状态**：T12/T19 全量相关脚本 Roslyn 静态编译通过（DLL OK 115,200 bytes）；T15 `PanelBoardSetup.cs` 静态编译通过（DLL OK 9,216 bytes）；本机 Unity 编辑器 PID 23584 占用工程，**Play/真机未验证**。

### 后端
- **T20 批次/分区接口**：新增独立 `backend/content/exhibit_batches.json`（按入口 (-0.65,-55) 距离排序 7/7/5 三批，zone/load_group 1..3，不改 `exhibits.json` version 6）；新增 `GET /exhibits/batches(?zone=)`（换展后按激活集合过滤、空批次省略、有效 version、未知 zone 422、配置缺失 503 / 非法 500）；`POST /exhibitions/switch` 响应追加 `batch_count`/`batches[]` 且先校验批次配置再写状态。
- 测试：pytest **39 passed**（原 33 + test_batches 6）；CI 保持 pytest + docker build。

### 网页展示与文档
- **T22 展示页重做**：新增 `docs/exhibit-preview-v2.html`（56 KB）+ `docs/exhibit-preview-data.js`（121 KB 静态回退）；19 展品分类/搜索/详情 + 12 展板 Tab；Three.js r128 单件 glb 按需加载（进度/失败重试/LFS 媒体回退）；转台/线框/复位/全屏/触摸缩放；5 件实时拆解（按 meta 驱动、HL 高亮、DOM 标注、播放/滑块/复位）；支持 API/静态清单/快照三级数据源；CE 醒目标注「结构分区示意，非实际装配」；截图 `docs/images/t22-*.png`。**旧 10 MB `docs/exhibit-preview.html` 保留，待用户确认删除**。
- **T21 场景还原调研与方案**：新增 `docs/museum-interior-reference.md`（10 个公开来源与版权声明、内部空间/材质/灯光/导览归纳、`SampleScene` 盘点）与 `docs/museum-interior-plan.md`（幂等 Editor 脚本方案、四阶段、验收/回退；场景改造待执行）。
- **T16 文档**：新增 `docs/架构说明.md`、`docs/测试记录.md`、本发布说明；同步 README、文档索引、原型说明、PRD 当前实现对照。

## 验证记录摘要

详见 [docs/测试记录.md](测试记录.md)：
- 后端 pytest 39 passed（2026-12-16）。
- T22 展示页 Chrome 无头验证：桌面 1440 首页/展板/拆解、移动 390 布局无溢出、CE 事实标注；Node JS 语法检查通过。
- T15 12 张贴图 1024×682、非空、LFS 校验通过；`PanelBoardSetup.cs` Roslyn 静态编译 0 error。
- T12/T19 脚本 Roslyn 静态编译 0 error。
- **未验证**：Unity Play 全流程、PICO Neo3 真机打包/性能、T15 菜单实际摆位、T22 在线后端换展联调、GitHub Pages 线上访问。

## 运行方式

```bash
# 1) 后端（仓库根）
cd backend && .venv\Scripts\python.exe -m uvicorn app.main:app --host 0.0.0.0 --port 8000
# 或 docker compose up --build -d

# 2) 测试（backend/ 目录）
.venv\Scripts\python.exe -m pytest -q          # 39 passed

# 3) 静态展示页（仓库根）
python -m http.server 8137
# 打开 http://127.0.0.1:8137/docs/exhibit-preview-v2.html
# 拆解直达：.../docs/exhibit-preview-v2.html?id=silver_palace&explode=1

# 4) Unity：Unity 2022.3.62f3c1 打开 UnityVR/，SampleScene 直接 Play
#    展板菜单：Tools/宁波博物馆/⑧ 布置展板（12 块）（先保存场景/单独提交）
```

## 截图与产物索引

| 内容 | 路径 |
| --- | --- |
| 新版展示页首页（桌面 1440） | `docs/images/t22-home-desktop.png` |
| 新版展示页首页（移动 390） | `docs/images/t22-home-mobile.png` |
| 新版展示页展板 Tab | `docs/images/t22-panels-desktop.png` |
| 新版展示页拆解/高亮/标注 | `docs/images/t22-detail-explode.png` |
| 12 块展板贴图总览 | `docs/images/panels/panels-overview.png` |
| 展厅五条展线/信息面板/放大观察/预设等历史截图 | `docs/images/exhibit-*.png`、`docs/images/gltf-spike-*.png` |

## 已知问题与未验证风险

- Unity 编辑器 PID 23584 占用工程，T12 实时拆解、T19 分批加载、T15 展板菜单、T20 换展预设协程均**未 Play 验证**；需在已打开编辑器刷新脚本后按 [测试记录](测试记录.md) §5 手测并保存场景。
- 旧 10 MB `docs/exhibit-preview.html` 仍保留（待用户确认删除）；`docs/pagoda/` 与 `UnityVR/Assets/Artifacts/Pagoda/` 待确认清理（见 [docs/README.md](README.md)）。
- 3d66 建筑壳贴图体积大（多张 20 MB 级 JPG），Neo3 内存/帧率未测；`ExhibitDisassemblyController`/信息面板为 OnGUI，VR 头显内不可见；`NB9Sans` 为子集字体，新增文案需重裁。
- T21 场景材质/灯光改造尚未执行；T18 模型与拆解动画精修待做；T23 十二兽首未接入后端清单。
- 展示页 3D 依赖联网加载 Three.js CDN；静态模式不支持换展预设（需后端 `?api=`/本地 8000）。

## 发布步骤（待用户确认后在 `main` 执行，本轮未执行）

```bash
git switch main
git merge --no-ff feature/docs-release   # 或通过 Pull Request 合并
git tag -a v0.3 -m "NB9 v0.3: 实时拆解 / 分批加载 / 新版展示页 / 展板与测试文档"
git push origin main --follow-tags
gh release create v0.3 --title "NB9 v0.3" --notes-file docs/release-v0.3.md
```

> 合并前请先在 Unity 完成 Play 手测（若通过可补充测试记录并去掉「待验证」）；按 `AGENTS.md` 不直接强推/强改 `main` 历史。
