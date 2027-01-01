# 宁波博物馆内部场景还原 · 多阶段执行方案与提示词

> **2026-12-30 更新**：配合多展厅 2.0 空间扩展，`MuseumHallPartitionBuilder.SuppressLegacyInteriorProps` 与 `MuseumInteriorController._suppressLegacyHallProps` 已隐藏旧 `V2_SecondFloor`（以及 `V2_CentralAtrium`、`AtmosphereFill` 与 `Zone_zone_*`），二层东厅改作圆明园兽首厅；旧 V2 二层街景对象仍保留在场景中，仅失活可恢复。下文 `V2_SecondFloor` 尺寸与布景为历史设计记录，当前默认 Play 不可见。

> 分支：`feature/museum-interior`（本地分支，不推送）｜ 开始：2026-12-19
> 主参考：[../后续任务参考文档/还原空旷的博物馆内部.md](../后续任务参考文档/还原空旷的博物馆内部.md)、[museum-interior.md](museum-interior.md)
> 事实边界：**教学示意性还原，非宁波博物馆官方 1:1 复原**；不搬运公开新闻/游客照片作贴图；不修改既有 `nbbwg.fbx` 原网格、既有 51 件/新增 49 件模型与 `nb9` Git LFS 历史；不改 `ExhibitManager` 运行时坐标与换展协议。

## 一、阶段总览

| 阶段 | 状态 | 交付物 | 验收 |
| --- | --- | --- | --- |
| 0 数据与校验基线 | ✅ 2026-12-19 | `backend/content/museum_interior_layout.json`（7 分区 / 13 预制体 / 47 摆放点）、`docs/validate_museum_interior.py`、`backend/tests/test_museum_interior_layout.py` | 校验 `ok=true`；pytest 新增用例通过 |
| 1 场景生成器 | ✅ 2026-12-19（`3474561`） | `UnityVR/Assets/Editor/MuseumInteriorSetup.cs`：幂等菜单 ⑦ 生成 `_VR_InteriorMood`（按 JSON 建分区根、47 个轻量占位/挂点，无碰撞/不挡门洞），菜单 ⑦b 一键移除 | Roslyn csc exit 0；菜单两次生成均 7 分区/47 占位且重建不累加；移除后根消失；测试后恢复 `SampleScene.unity` 基线 |
| 2 材质、贴图与灯光 | ✅ 2026-12-19 | `Assets/Textures/Interior/` 10 张程序化 512 平铺贴图、`Assets/Materials/Interior/` 9 个 `M_Int_*` 共享材质（`M_Int_LightStrip` 自发光）、7 条自发光灯槽 + 2 盏无阴影冷白/暖光点光源；`MuseumInteriorSetup.cs` 按 `shared_material` 赋材质并幂等重建 | 冷灰混凝土 + 瓦爿（4/64≈6.25% 暗红砖）+ 浅石 + 暖光；csc exit 0、validator `ok=true`；Unity 菜单 ⑦ 两次均 7 分区/47 占位/47 可视体/7 灯槽/2 实时灯且不累加，47 个 `Visual_*` 全用 `M_Int_*`、阴影关闭；⑦b 移除后恢复场景基线 |
| 3 分展区延迟加载与展陈落位 | ✅ 2026-12-19 | `Assets/Scripts/Museum/MuseumInteriorController.cs`（按玩家位置激活当前分区+预加载邻区、14 m/20 m 滞回、卸载释放；预算硬限制）、`Mood_PanelMounts` 12 个展板空挂点、Editor 辅助菜单 ⑦c/⑦d | csc exit 0；validator `ok=true`；Play 实测同时激活 ≤2、14 m 预加载、20 m 卸载、入口/邻区/走远卸载、既有 `ExhibitManager` 走近批次 1/11→2/11（6/31）；7 分区/47 摆放点/47 可视体保持；⑦b 后根消失并恢复场景基线 |
| 4 回归、性能与文档 | ✅ 2026-12-19（含体验修正） | Play 回归与性能采样记录、`docs/images/museum-interior-stage4-*.png`（4 张）、`docs/design/museum-interior.md` 状态更新、发布就绪评估；同日追加“避免固定物/展品 pop-in/pop-out”体验修正（分区常驻 + 展台外壳常驻 + 15/26 m 滞回 + 视野/近距保护 + 0.55 s 入场），未新增贴图/材质/灯光 | validator `ok=true`；pytest 98 passed；csc exit 0；Play 自动挂载/7 分区/47 摆放点/47 可视体/12 挂点/≤2 逻辑关注分区/≤2 实时灯/0 阴影/0 碰撞；19/19 展品信息面板块验证、9 件（覆盖五条展线）放大进入/旋转/缩放/退出；既有 `ExhibitManager` 按批加载与换展预设 `focus`→`all` 回归；体验修正 Play 实测 7/7 分区常驻、展台/铭牌外壳卸载后仍常驻、视野内批次不卸载、返回无重复外壳、入场过渡 `Introducing` 可观察、Console error 0；⑦b 后根消失并恢复场景基线 |

## 二、阶段 0 已落地内容

- **布局规范** `backend/content/museum_interior_layout.json`：
  - 7 个分区：`zone_architecture`（序厅/建筑）、`zone_hemudu`（河姆渡）、`zone_celadon`（越窑青瓷）、`zone_port`（明州港/海丝）、`zone_tianyi`（天一阁/藏书）、`zone_reddowry`（十里红妆/民俗）、`zone_rooftop`（屋顶庭院/出口）；中心/尺寸为教学示意坐标，XZ 平面互不重叠。
  - 13 个预制体登记（展台 3、展柜 2、建筑构件 2、装饰 4、电子屏 1），每个带中文描述、类别、LOD 档（Hero/Standard/Background）、三角面预算、共享材质 `M_Int_*`、碰撞类型。
  - 每个分区带密度预算：`maxVisiblePedestals`（≤8）、`heroExhibits`、`standardExhibits`、`maxRealtimeLights`（≤2）、`glassCases`（≤2）、`screens`（≤1）、`keepAisleWidth`（≥1.4 m）；共 47 个摆放点，全部通过预算校验。
  - 全局性能预算：72 fps、同屏 ≤22 万三角面、Draw Call ≤200、实时灯 ≤2、实时阴影 0、玻璃柜 ≤2、同屏视频 ≤1、同时激活分区 ≤2、预加载 14 m / 卸载 20 m。
  - 规则：AI 只能从预制体库摆放，禁止生成新模型/全馆常驻/填满空间；分展区延迟加载 + 共享材质合批 + 视锥/分区剔除。
- **校验脚本**：`python docs/validate_museum_interior.py` 输出 `ok=true / zones=7 / prefabs=13 / placements=47`；校验 schema、免责声明、预制体字段与共享材质、分区预算、摆放点边界、XZ 重叠、总量上限。
- **测试**：`backend/tests/test_museum_interior_layout.py`（2 用例：合法布局通过；超预算/分区重叠/非法材质/超实时灯被拒绝）。

## 三、阶段 1–3 已落地内容

### 阶段 1：场景生成器

- **脚本**：`UnityVR/Assets/Editor/MuseumInteriorSetup.cs`（Editor-only，提交 `3474561`）。
  - `Tools/宁波博物馆/⑦ 生成内部场景层（阶段1·幂等占位）`：读取 `backend/content/museum_interior_layout.json` 并校验 7 个预期分区 / 47 个摆放点 / `M_Int_*` 材质名 / 预算；先销毁旧 `_VR_InteriorMood` 再重建，创建 7 个 `Zone_<id>` 根和 47 个 `P_<placement.id>` 挂点及 `Visual_<prefab_id>` 占位可视体（仅内置 Primitive、删除碰撞体、默认材质、无外部模型）；可视体按现有室内地面顶面 `y=-0.7` 对齐，设置静态合批/遮挡标记且关闭阴影投射；保存场景并输出摘要日志。
  - `Tools/宁波博物馆/⑦b 移除内部场景层（回退基线）`：只删除 `_VR_InteriorMood` 根并保存场景。
  - 两个菜单均含 `EditorApplication.isPlaying` 防护，Play 中不执行写场景操作。
- **验证**：Roslyn csc 静态编译 exit 0（仅既有 DTO 未赋值等 warning）；Unity 2022.3.62f3c1 菜单实测：首次生成 `zones=7 placements=47 visuals=47`，再次生成 `after_rebuild zones=7 placements=47 roots=1`；移除菜单执行后 `_VR_InteriorMood` 不存在。Unity 保存场景时会按 2022.3.62f3c1 格式重排旧 YAML，因此验证后已用 `git checkout -- UnityVR/Assets/Scenes/SampleScene.unity` 恢复基线，阶段 1 只提交 Editor 脚本（不提交场景改动与 `.meta`）。
- **说明**：本阶段只做轻量占位；材质、贴图、灯光在阶段 2，分区延迟加载与运行时控制/落位在阶段 3。PXR SDK Setting 窗口在重新打开编辑器或域重载时可能再次弹出，关闭后 MCP 正常即可继续。

### 阶段 2：材质、贴图与灯光（2026-12-19）

- **程序化贴图**：`UnityVR/Assets/Textures/Interior/` 下 10 张 512×512 可平铺 PNG（全部由 Python/PIL + numpy 程序化生成，无任何外部新闻/游客照片；未改 `nbbwg.fbm`）：`T_Int_Concrete`（冷灰混凝土）、`T_Int_WapanWall`（深灰石墙 + 4/64≈6.25% 暗红旧砖点缀）、`T_Int_Pedestal`（暖灰浅石/织纹）、`T_Int_GlassCase`（浅冷灰玻璃感）、`T_Int_ConcreteBamboo`（竹模板混凝土竖纹）、`T_Int_Wood`（暖木纹）、`T_Int_Planter`（苔/土竹池）、`T_Int_Sign`（炭灰 + 做旧黄铜导视）、`T_Int_LightStrip`（暖光）、`T_Int_ScreenPoster`（深蓝灰 + 黄铜边框静态海报）。每张 PNG 均配显式 `.meta`（Repeat wrap、sRGB、mipmap、512 上限），并显式提交两个新建目录的 `.meta`。
- **共享材质**：`UnityVR/Assets/Materials/Interior/` 下 9 个 Built-in Standard 材质（带显式 `.meta`）：`M_Int_Pedestal`、`M_Int_GlassCase`、`M_Int_WapanWall`、`M_Int_ConcreteBamboo`、`M_Int_Wood`、`M_Int_Planter`、`M_Int_Sign`、`M_Int_LightStrip`、`M_Int_ScreenPoster`。13 个预制体按布局 `shared_material` 映射到 9 个共享材质；`M_Int_GlassCase` 为不透明轻量材质（无透明队列/后处理）；`M_Int_LightStrip` 启用 `_EMISSION` 关键字、`_EmissionColor=(1.35,0.95,0.55)`、`m_LightmapFlags=1`（Unity 导入后关键字保持启用）。
- **Editor 生成器更新**：`UnityVR/Assets/Editor/MuseumInteriorSetup.cs`（菜单 ⑦ 更名为 `生成内部场景层（阶段2·共享材质与灯光）`）在销毁旧根前先加载全部 9 个 `M_Int_*` 材质（缺失则报错不生成）；47 个 `Visual_*` 通过 `Renderer.sharedMaterial` 引用共享材质（不逐个 `new Material`）；在 `_VR_InteriorMood` 下为 7 个分区各生成 1 条 `EmissiveStrip_<zone.id>` 自发光灯槽（Cube 0.08×0.14m 截面、`M_Int_LightStrip`、无碰撞、关阴影、静态标记）；新增 2 盏 Point 实时灯 `Light_Interior_Cool`（0.86,0.92,1.0，intensity 0.9）与 `Light_Interior_Warm`（1.0,0.84,0.64，intensity 1.0），range 16、shadows=`None`；保持 7 分区 / 47 摆放点 / 47 可视占位，重复执行先删旧根不累加，不触碰既有 `_VR_*`/`Doors`/`ExhibitManager`/`ExhibitSignage`，不加碰撞体。
- **验证证据**：
  - Roslyn csc（`-noconfig @%TEMP%\nb9_csc_check\check_museum.rsp`）：exit 0（仅既有 DTO 未赋值 warning）。
  - `D:\Program\Python\Python313\python.exe docs\validate_museum_interior.py`：`ok=true, zones=7, prefabs=13, placements=47, errors=[]`。
  - Unity 2022.3.62f3c1 重启后菜单实测（Editor.log 摘要：`分区=7 摆放点=47 占位可视体=47 共享材质=9 自发光灯槽=7 实时灯=2 保存场景=True`）：探针 `rootCount=1 zones=7 placements=47 visuals=47 renderersOK=47 strips=7 stripBad=0 colliders=0 shadowCastingOn=0 distinctMats(Visual)=8 rootLights=2 badShadow=0`；47 个 `Visual_*` 的渲染器全部使用 `M_Int_*` 共享材质，7 条灯槽均用 `M_Int_LightStrip`；再次执行 ⑦ 后 `afterRepeat rootCount=1 zones=7 placements=47 visuals=47 strips=7 lights=2 badMatRenderers=0`；执行 ⑦b 后 `afterRemove rootCount=0`；随后 `git checkout -- UnityVR/Assets/Scenes/SampleScene.unity` 恢复基线，不提交场景 YAML 重排差异。
  - 截图（Scene 视图，未写入场景）：`docs/images/museum-interior-stage2-architecture.png`（等距俯视，目标 `(0,1.2,-56)`，方向 24°/205°，尺寸 12，正交）；`docs/images/museum-interior-stage2-celadon.png`（透视，目标 `(-22,-0.2,-32)`，方向 18°/200°，尺寸 7）。
- **说明**：阶段 2 未改动 `backend/content/museum_interior_layout.json`、后端/网页、现有 100 件模型与 LFS；未新增全馆常驻灯组。阶段 3 内容见下节。

### 阶段 3：分展区延迟加载与展陈落位（2026-12-19）

- **运行时控制器**：新增 `UnityVR/Assets/Scripts/Museum/MuseumInteriorController.cs`（默认随场景自动挂载到 `_VR_InteriorMood` 根；仅在 `SampleScene` 且根存在时由 `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` 自动 `AddComponent`，不改场景文件）。参数硬限制：`HardMaxActiveZones=2`、`HardPreloadMeters=14`、`HardUnloadMeters=20`，`updateInterval` 默认 0.2 s；按 XZ 投影到固定布局尺寸矩形计算玩家到各 `Zone_<id>` 距离，首次或移动后按 14 m 预加载取最近至多 2 个分区，已激活分区在 20 m 内滞回保留，超过 20 m 卸载；激活/卸载通过 `Zone_<id>.SetActive`，不销毁对象、不 `new Material`、不重复实例化。同步开关对应 `EmissiveStrip_<zoneId>` 和根下 `Light[]` 的 `enabled`（无激活分区时关灯），仅在激活集合变化时输出 `[InteriorMood]` 日志。公开只读属性 `ZoneCount/ActiveZoneCount/ActiveZoneIds/CurrentZoneId/PreloadedZoneId/PanelMountCount/ZoneDistances` 与 `EvaluateNow/EvaluateAt/EnsurePanelMounts` 供验收探针使用。
- **展陈落位**：`EnsurePanelMounts` 在 `_VR_InteriorMood/Mood_PanelMounts` 下幂等创建 12 个空挂点 `PanelMount_<panel-id>`（位置/朝向/尺寸对齐 `backend/content/exhibits.json` 的 panels：p01/p11/p12 南入口、p02–p05 西侧 `x=-13.5`、p06–p08 东侧 `x=13.5`、p09/p10 北侧 `z=-27.8`，均 1.8×1.2 m）；只建空 Transform，无 Renderer/Collider，不改现有展板/展品/导视对象与坐标。导视、竹景、静态海报屏沿用阶段 2 布局内 `Visual_*` 占位，未新增外部模型或碰撞，通道净宽按布局预算 ≥1.4 m 保持。
- **Editor 辅助**：新增 `UnityVR/Assets/Editor/MuseumInteriorRuntimeSetup.cs`：菜单 `Tools/宁波博物馆/⑦c 初始化内部场景运行时（阶段3·控制器与挂点）`（挂控制器、刷新 `Mood_PanelMounts`、保存场景）与 `⑦d 校验内部场景运行时配置（只读）`（输出 controller/zones/placements/visuals/strips/lights/panelMounts/预算）；未修改阶段 1/2 的 `MuseumInteriorSetup.cs`。
- **验证证据**：
  - Roslyn csc（`-noconfig @%TEMP%\nb9_csc_check\check_museum_stage3.rsp`）：exit 0；`docs/validate_museum_interior.py`：`ok=true, zones=7, prefabs=13, placements=47, errors=[]`；Unity 2022.3.62f3c1 刷新编译无 CS 错误。
  - Unity Play 探针：自动挂载 `MuseumInteriorController`，初始 `zones=7 placements=47 visuals=47 activeStrips=1 enabledLights=2 panelMountsNode=12 rootColliders=0`，`_ExhibitSigns/_Exhibits/_VR_Player/Doors/_VR_Setup` 均存在；`EvaluateAt` 序列验证 `(-0.65,-73.5)` 激活 1 区（architecture）、`(-7,-45)` 激活 2 区（port+architecture，strips=2/lights=2）、`(-22,-32)` 激活 2 区（celadon+port）、`(30,-60)` 因 14–20 m 滞回保留 1 区、`(35,-60)` 归 0 并关灯、`strips=0/lights=0`，同时激活始终 ≤2；真实 `Update` 中把 `_VR_Player` 置于 `(-7,0.3,-45)` 后控制器实际切换到 port+architecture；编辑器菜单 ⑦c/⑦d 输出 `controller=True zones=7/7 placements=47/47 visuals=47/47 strips=7/2 lights=2/2 panelMounts=12/12`；⑦b 后 `rootCount=0`，`git checkout -- UnityVR/Assets/Scenes/SampleScene.unity` 恢复基线（未提交场景 YAML 重排差异）。
  - 既有展陈回归：Play 中 `ExhibitManager` 初始 `Status=完成首批 3/31（version 8，network，批次 1/11） LoadedCount=3 TotalCount=31 LoadedBatchCount=1`；把玩家移到 `(-5.5,0.3,-36)` 后 5 s 变为 `Status=已加载 6/31（批次 2/11） LoadedCount=6 LoadedBatchCount=2 BatchSummary=已加载 6/31 · 批次 2/11 · 最近批次 4`，确认新增控制器不破坏既有按批加载；Console error 0。
  - 截图：`docs/images/museum-interior-stage3-play.png`（Game 视图，第一人称出生点朝入口“宁波博物馆”牌匾与双扇门，含 HUD，约 1083×551）。
- **说明与未复验项**：阶段 3 未改 `backend/content/museum_interior_layout.json` 预算值、后端/网页、现有 100 件模型/LFS 与 `museum_interior_layout.json` 坐标；阶段 4 继续完成自动探针验证，见下节。

### 阶段 4：回归、性能与文档（2026-12-19）

- **校验回归**：`D:\Program\Python\Python313\python.exe docs\validate_museum_interior.py` → `ok=true, zones=7, prefabs=13, placements=47, errors=[]`；`backend\.venv\Scripts\python.exe -m pytest -q` → `98 passed in 9.27s`；Roslyn csc（`-noconfig @%TEMP%\nb9_csc_check\check_museum_stage3.rsp`，含 `MuseumInteriorSetup.cs`、`MuseumInteriorController.cs`、`MuseumInteriorRuntimeSetup.cs`）exit 0；Unity 刷新无 CS 错误。
- **Unity 2022.3.62f3c1 Play 回归**（先执行菜单 ⑦ 重建 `_VR_InteriorMood`，清空 Console 后进入 Play，使用 `PlayerInputRouter.overrideInput = ScriptedInputProvider` 做自动化移动，避免桌面键鼠干扰）：
  - 结构/自动挂载：`_VR_InteriorMood` 存在，`MuseumInteriorController` 自动挂载，`ZoneCount=7, placements=47, visuals=47, Mood_PanelMounts=12, layerColliders=0`；`_VR_Player`、`Doors/Door_Double=(-0.65,0,-65.40)`、`Door_Single=(-20.05,0,-65.40)`、`_VR_EntranceSign`、`Sign_Lane_01..05`（x=-11/-5.5/0/5.5/11, z=-48.65）、`Sign_GuideBoard=(3.15,-0.65,-53.35)`、`_ExhibitUI/_ExhibitManager/_Exhibits/_ExhibitSigns` 均存在，既有坐标/层级未被改动。
  - 分区与落位：沿入口→大厅→五条展线多位置移动（大厅 `(-0.65,-60)` zones=`architecture,port`，`(0,-50.5)` 同；青瓷 `(-10,-38.5)` zones=`port,celadon`，激活数始终 ≤2）；层内激活渲染器 16–17 个，根下灯光总数 2、启用 2、阴影 0、Collider 0；`Mood_PanelMounts=12` 空挂点无 Renderer/Collider。
  - 展线批次加载：初始 `ExhibitManager` 完成首批 3/31（批次 1/11）；依次移动到 `(0,-44.5)`、`(-9,-44.5)`、`(9,-44.5)`、`(0,-38.5)`、`(-10,-38.5)`、`(10,-38.5)`、`(0,-32.5)`、`(-10,-32.5)`、`(10,-32.5)` 后，跨批次观察到主展 19 件全部加载过（每次同时加载 ≤2 批、6/31；旧批次走远后卸载，LoadedBatchCount 保持 2/11）；青瓷位置状态示例 `LoadedCount=6/31, LoadedBatchCount=2/11`。
  - 拾取/信息/放大：通过既有 `ExhibitInteractor.Select` + `ExhibitInfoPanel` 验证 19/19 件主展线展品 `IsShown=true` 且 `CurrentInfo.exhibitId` 对应；通过 `ExhibitInspectController.Begin/AddRotation/End` + 脚本输入 `Move.y` 验证 9 件（覆盖五条展线：celadon_chicken_ewer、celadon_crane_ewer、pottery_eagle_dou、sedan_chair、silver_palace、bamboo_pine_cup、celadon_begonia_cup、silver_pagoda、bamboo_brushpot）进入 `Inspecting`、偏航旋转生效（如 0→15°）、缩放 1.00→0.60、退出回到 `Idle`。
  - 实时拆解：既有 `ExhibitUIAutoSetup` 未自动挂载 `ExhibitDisassemblyController`（`docs/design/原型说明.md` 已记录 T12 入口尚未修复，属阶段 0–3 之前遗留）；Play 探针临时把控制器挂到 `_VR_Player` 后 `CanDisassemble` 对 5 件资产均返回 `true`（silver_palace/silver_pagoda/sedan_chair/bamboo_deer_cup/celadon_chicken_ewer），`Begin(sedan_chair)` 自动进入 `Active` 且自动播放 `ExplodeFactor=0.08`，`SetExplodeFactor(0.5)` 生效，`End()` 回到 `Idle`；未改动现有源码，探针结束已销毁临时组件。现有 UI 的人工拆解入口仍缺，列入未完成/发布前置项。
  - 后端换展预设：经 `ExhibitManager.SwitchPreset("focus")` 切预设后 `TotalCount=6, BatchCount=2, CurrentVersion=9, LoadedCount=3`（批次 1/2）；切回 `"all"` 后 `TotalCount=31, BatchCount=11, CurrentVersion=10, LoadedCount=6/31`；后端 `GET /exhibitions/presets` 确认 `current.preset=all, count=31, version=10` 已恢复。
  - 性能记录：Editor Game 视图 8 次采样 3.56 s 共 947 帧，约 266 fps；层内激活渲染器 16–17、2 盏无阴影实时灯、0 碰撞（本层增量）；UnityStats 观察全场景 `batches=3076, drawCalls=3079, setPassCalls=2061, triangles=2149515`（含既有建筑/展品与编辑器统计，非本层独立占用，高于布局预算指导值 200/22 万；真机 Neo3 性能未测）。
  - Console：清空后游戏脚本错误 0；仅 Unity MCP `ScreenshotUtility.cs` 在截图调用时产生 5 条 `PlayerLoop internal function has been called recursively` 工具提示，非项目脚本错误。
  - 截图（Game 视图）：`docs/images/museum-interior-stage4-entry.png`（出生点 `(-0.65,0.3,-73.5)` 朝北看入口牌匾/双扇门）、`museum-interior-stage4-hall.png`（`(-0.65,-60)` 朝北看大厅/导览牌/展线吊牌）、`museum-interior-stage4-lanes.png`（`(0,-50.5)` 朝北看五条展线方向与展品）、`museum-interior-stage4-lane-celadon.png`（`(-10,-38.5)` 朝北看青瓷展品与混凝土/瓦爿/浅石/暖光材质）。
- **收尾与回退**：退出 Play 并关闭 `PXR SDK Setting` 弹窗；执行菜单 ⑦b 后 `rootCount=0`；`git checkout -- UnityVR/Assets/Scenes/SampleScene.unity` 恢复基线，`git diff --quiet -- UnityVR/Assets/Scenes/SampleScene.unity` 返回 0；本轮未修改任何阶段 3 脚本/资产。
- **未验证与发布评估**：未做人工完整端到端点击走查（19 件逐件鼠标点击/滚轮、拆解 UI 按钮、后端换展 UI 面板），以及二层/露台路径人工走查与 PICO Neo3 真机性能；既有 T12 实时拆解 UI 入口缺口仍在（本轮以临时挂载控制器探针验证控制器与资产可用）。阶段 0–4 的场景层交付（幂等生成/回退、共享材质灯光、分展区延迟加载、12 挂点、校验/测试/文档/截图）已就绪且可一键回退；**合并/发布前仍需修复 T12 UI 入口、完成人工端到端与二层路径走查、确认真机性能**；当前分支本地未推送。

### 阶段 4 体验修正：避免固定物与展品突然出现/消失（2026-12-19）

- **问题定位**：原 `MuseumInteriorController` 在 14/20 m 按整区 `SetActive` 切换，`ExhibitManager` 按 9 m 加载/14 m 卸载且 `maxLoadedBatches=2` 驱逐最远批次；底座/铭牌/聚光挂在 `Exhibit_<id>` holder 下会随批次瞬间销毁，导致用户近距离看到墙、展台、铭牌或展品 pop-in/pop-out。
- **低风险修正（3 个脚本，可回退）**：
  - `MuseumInteriorController.cs`：新增 `keepZonesResident`（默认 `true`）与 `ResidentZoneCount`；7 个 `Zone_*` 与 `EmissiveStrip_*` 默认常驻显示，根下 2 盏无阴影灯保持启用；逻辑关注分区仍按 14/20 m、上限 2 计算并写入日志/探针，`keepZonesResident=false` 可恢复旧的整区延迟加载行为。
  - `ExhibitManager.cs`：新增 `keepPedestalShells`（默认 `true`），把 `Pedestal` 与 `Plaque` 移入 `_Exhibits/_ExhibitShells/ExhibitShell_<id>` 常驻外壳，批次卸载只销毁 `Exhibit_<id>`（Model/Hitbox/Spot/Info）；`batchLoadRadius` 9→15 m、`batchUnloadRadius` 14→26 m、`maxLoadedBatches` 保持 2；新增相机视锥 + 4.5 m 近距保护，视野内/近处批次不被卸载，满批且最远批受保护时暂不驱逐也不加载新批；展品入场过渡默认 0.55 s / 升起 0.08 m / 起始缩放 0.90，只动 Model 根节点。新增布局与旧协议不改：坐标、批次计划、换展接口未变。
  - `ExhibitSwapController.cs`：`FindTextMesh` 先查 holder，再从 `_ExhibitShells/ExhibitShell_<id>/Plaque/...` 回退查找铭牌，保证自由换展仍能修改/恢复常驻铭牌文字。
- **Play 回归证据（Unity 2022.3.62f3c1；先执行菜单 ⑦ 重建内部层，再进入 Play；PXR SDK Setting 窗口先关闭）**：
  - 初始出生点 `(-0.65,-73.5)`：`keep=True, ZoneCount=7, ResidentZoneCount=7, zoneActive=7/7, ActiveZoneCount(逻辑)=2, PanelMountCount=12`；`ExhibitManager` `LoadedCount=3/31, BatchCount=11, LoadedBatchCount=1/11`；`_ExhibitShells` 3 个外壳均含 `Pedestal`/`Plaque`；Console error 0。
  - 传送 `(0,-42)` 朝 +z 5 s：`LoadedCount=6/31, LoadedBatchCount=2/11, shells=6, holders=6`，分区仍 `zoneActive=7/7, logic=2`。
  - 视野保护：传送 `(0,-38)` 朝 -z（面向已加载的 B0，距离约 9 m），连续 4 次采样均保持 `loaded=6/31, batches=2/11, shells=6`，B2 虽在 15 m 内但未触发驱逐/加载。
  - 转身释放：同点转朝 +z 后自动卸载 B0、加载下一批；`shells=9, shellActive=9, ped=9, plq=9, holders=6`；B0 三件 `wood_clog/celadon_pillow/bronze_yue_rowing` 均 `shell=True/act=True/ped=True/plq=True/holder=False`；已加载模型过渡状态 `Completed`。
  - 远距卸载：传送 `(-0.65,-73.5)` 朝 -z（背向大厅）后 `loaded=3/31, batches=1/11, holders=3 [B0]`，`shells=9, active=9`；B1/B3 展品外壳仍激活且 `holder=False`，仅 B0 模型重新加载。
  - 返回大厅：`(0,-42)` 朝 +z 后 `shells=9, holders=6, batches=2/11, loaded=6/31`，`duplicates=0`；捕获到加载过渡 `Introducing` 进度 `0 → 0.13 → 0.73 → 0.32`，确认 0.55 s 柔和入场实际运行。
  - 换展/铭牌兼容：反射调用 `ExhibitSwapController.FindTextMesh` 对已加载 `Exhibit_celadon_stack_jar`（holder 无 `Plaque`，外壳有 `Plaque`）返回 `foundName=青瓷堆塑罐`、`foundMeta=03 · 西晋 · 越窑青瓷`。
  - 灯光/错误：`_VR_InteriorMood` 根下实时灯 `total=2, enabled=2, shadowOn=0`；Console error 0。
- **校验与收尾**：validator `ok=true`（7/13/47）、Roslyn csc 全量脚本 exit 0（仅既有 warning）、doc 记录更新；退出 Play 后执行菜单 ⑦b，`git checkout -- UnityVR/Assets/Scenes/SampleScene.unity` 恢复场景基线并通过 `git diff --quiet`。未修改 `backend/content/museum_interior_layout.json` 预算值、后端/网页、现有 100 件模型/LFS；未新增贴图/材质/灯光。真机与人工完整逐件体验仍待后续验收。

## 四、执行规则（每阶段必须遵守）

1. **先写提示词，再动手**：每阶段执行前，先把本轮自包含提示词写入 `RSI/next-round prompt.md`（或本轮执行记录）并同步本文件“阶段提示词”节的对应项；提示词包含：分支名、必读文件、目标、允许改动路径、禁止事项、验收命令、失败回退与下一阶段。
2. **只动本阶段相关文件**：显式 `git add`，不 `git add -A/.`；不提交 `UnityVR/Library/`、`Temp/`、`.meta` 批量文件、`RSI/`、`.blend`、`.env`、`backend/data/`、`docs/后续任务参考文档/`。
3. **不改已有资产**：不改 `nbbwg.fbx`/`nbbwg.fbm`、不删改已有 100 件模型与 LFS；不覆盖 `ExhibitManager`/`ExhibitSignage` 运行时对象与坐标；不改后端换展协议。
4. **场景写入必须可回退**：Unity 层只通过幂等 Editor 菜单新增 `_VR_InteriorMood` 或独立脚本，禁止手改 `SampleScene.unity` YAML；每次改场景前记录基线 commit，出错用 `git checkout <commit> -- UnityVR/Assets/Scenes/SampleScene.unity` 恢复；若 Play 卡住用 `EditorApplication.isPlaying=false` 退出。
5. **验证后再标完成**：每阶段至少给出 validator/pytest/编译或 Play 证据；未验证项如实写“未验证”。不推送 GitHub、不推 LFS。

## 五、阶段提示词（执行前先写）

### 阶段 1 提示词（已执行完成，提交 `3474561`）

```text
【NB9 · 博物馆内部还原 · 阶段 1：场景生成器】
当前分支：feature/museum-interior（从 main 9371370 分出；阶段 0 已提交）。
先读：docs/design/museum-interior-restoration.md、docs/design/museum-interior.md、docs/后续任务参考文档/还原空旷的博物馆内部.md、backend/content/museum_interior_layout.json、docs/validate_museum_interior.py。
任务：新增 UnityVR/Assets/Editor/MuseumInteriorSetup.cs，提供幂等菜单：
- Tools/宁波博物馆/⑦ 生成内部场景层：读取 backend/content/museum_interior_layout.json，在场景根建 _VR_InteriorMood，按 7 个分区建 Zone_<id>，按 47 个 placements 建轻量占位/挂点对象（只用内置 Primitive/空物体/文字，不导入外部模型，不加碰撞体；名称固定、重复执行先清空自己创建的 _VR_InteriorMood）；不改 nbbwg.fbx、不改现有 _VR_* / Doors / ExhibitManager / ExhibitSignage 对象。
- Tools/宁波博物馆/⑦b 移除内部场景层：仅删除 _VR_InteriorMood。
- 提供只读校验日志：分区数/摆放点数/材质名/预算；场景保存前先 MarkSceneDirty 并输出摘要。
验收：Roslyn csc 静态编译新增脚本 exit 0（沿用 RSI/tools 或既有 csc 方法）；Unity 菜单执行一次后 _VR_InteriorMood 存在且 7 分区/47 占位齐全，再执行一次数量不累加；移除菜单后场景回到基线；不新增/修改后端与模型资产。
注意：不提交 UnityVR/Library、*.meta 批量、RSI；本轮只提交 MuseumInteriorSetup.cs 与必要的阶段文档/记录。
若 Unity 编辑器/PXR SDK Setting 窗口再次阻塞：不要杀编辑器；记录阻塞并用 EditorApplication.isPlaying=false 确保非 Play，下一轮切阶段 2 的纯文档/脚本静态可做部分。
完成后更新 docs/design/museum-interior-restoration.md 阶段表、RSI/任务池.md 第 9 项、写阶段 2 提示词到 RSI/next-round prompt.md 并运行 arm.py。
```

### 阶段 2 提示词（已执行完成，本轮记录）

```text
【NB9 · 博物馆内部还原 · 阶段 2：材质、贴图与灯光（分支 feature/museum-interior）】
当前分支必须是 `feature/museum-interior`（不要切回 main、不要推送）；阶段 0/1 已提交（`3a7d850`、`3474561`）。
先读：`RSI/ImmutablePrompt.md`、`docs/design/museum-interior-restoration.md`、`docs/design/museum-interior.md`、`docs/后续任务参考文档/还原空旷的博物馆内部.md`、`backend/content/museum_interior_layout.json`、`docs/validate_museum_interior.py`。
本轮唯一目标（阶段 2）：把阶段 1 的 `_VR_InteriorMood` 默认白色占位升级为共享材质与轻量灯光，仍保持 Editor 侧幂等生成，不进入运行时分区加载（那是阶段 3）：
1) 在 `UnityVR/Assets/Textures/Interior/` 生成/保存程序化可平铺贴图（512–1024，允许 256–1024 内按需），风格：冷灰混凝土、瓦爿墙（暗红旧砖比例 5–8% 点缀）、浅石/木/竹/做旧黄铜/绒布/导视/暖光，全部为程序化纹理，禁止搬运公开新闻或游客照片作贴图，不改 `nbbwg.fbm` 原贴图。
2) 在 `UnityVR/Assets/Materials/Interior/` 建立并复用共享材质，名称必须为：`M_Int_Pedestal`、`M_Int_GlassCase`、`M_Int_WapanWall`、`M_Int_ConcreteBamboo`、`M_Int_Wood`、`M_Int_Planter`、`M_Int_Sign`、`M_Int_LightStrip`、`M_Int_ScreenPoster`（共 13 个预制体映射到 9 个材质，禁止每个占位体单独 new Material 导致合批失效）；`M_Int_LightStrip` 用自发光材质；玻璃柜材质保持轻量/可回落，不引入重型透明或后处理。
3) 更新 `UnityVR/Assets/Editor/MuseumInteriorSetup.cs`（可新增同目录 Editor 辅助脚本）：生成 `_VR_InteriorMood` 时按 `prefab_id -> shared_material` 给 `Visual_*` 赋共享材质；创建自发光灯槽体现暖光；新增实时灯总数 ≤2、全部关闭阴影（`shadows=None`），冷白/暖光对比克制，不新增全馆常驻灯组；保持 7 分区 / 47 摆放点 / 47 可视占位、重复生成不累加、不改既有 `_VR_*`/`Doors`/`ExhibitManager`/`ExhibitSignage` 对象、不加碰撞体。
4) 允许改动：上述新增 `Assets/Textures/Interior/`、`Assets/Materials/Interior/` 资产及对应 `.meta`（只显式添加本阶段新资产 `.meta`，不批量添加既有未跟踪 `.meta`）、`UnityVR/Assets/Editor/MuseumInteriorSetup.cs`、必要时新增同目录 Editor 脚本、`docs/design/museum-interior-restoration.md` 阶段记录与配图（如有）。不改 `museum_interior_layout.json` 预算值，不改后端/网页/现有 100 件模型与 LFS，不提交 `UnityVR/Library`、`Temp/`、`RSI/`、`.env`、`backend/data/`、`docs/后续任务参考文档/`。
验收：Roslyn csc 静态编译新增/修改脚本 exit 0；`python docs\validate_museum_interior.py` 输出 ok=true；在 Unity 可响应时执行菜单 ⑦ 一次后检查：7 分区/47 占位齐全、所有 `Visual_*` 的渲染器使用 `M_Int_*` 共享材质、场景中由本层新增的实时灯 ≤2 且阴影关闭、重复执行仍不累加；执行 ⑦b 移除后 `_VR_InteriorMood` 消失并把 `UnityVR/Assets/Scenes/SampleScene.unity` 恢复到基线（Unity 2022.3.62f3c1 保存会重排旧 YAML，不提交场景差异）；若可截图，保存到 `docs/images/museum-interior-stage2-*.png` 并记录角度。若 Unity 被 PXR SDK Setting/Hold on 阻塞：关闭可关闭的 PXR 弹窗，若主线程卡死不要硬等，如实记录并用静态编译 + 资源/脚本探针完成可验证部分，下一轮继续阶段 3。
完成后更新 `docs/design/museum-interior-restoration.md` 阶段表与阶段记录、`RSI/任务池.md` 第 9 项，写阶段 3 提示词到 `RSI/next-round prompt.md`（先写提示词），提交信息按 AGENTS：`feat(scene): 为内部场景添加共享材质与灯光`；再运行 `arm.py`，输出 ≤5 行摘要。
```

### 阶段 3 提示词（已执行完成，本轮记录）

```text
【NB9 · 博物馆内部还原 · 阶段 3：分展区延迟加载与展陈落位（分支 feature/museum-interior）】
当前分支：feature/museum-interior；阶段 0/1/2 已提交（3a7d850、3474561、3f881f2、3f3faa7；含 main 文档合并 a01248d）。
目标：在阶段 2 的 _VR_InteriorMood 共享材质/灯光层上新增运行时分区延迟加载与展陈落位，保持可回退，不改既有展品/换展协议。
实现：新增 Assets/Scripts/Museum/MuseumInteriorController.cs 与 Assets/Editor/MuseumInteriorRuntimeSetup.cs（菜单 ⑦c/⑦d）；按玩家位置激活当前分区+邻区（同时激活 ≤2、14 m 预加载/20 m 卸载、滞回），走远卸载释放；使用 Zone_<id>/P_<placement.id>/Visual_<prefab_id>，新增 Mood_PanelMounts 12 个空展板挂点；不改 _VR_*/Doors/ExhibitManager/ExhibitSignage 对象坐标与层级，不加碰撞，不占用 Exhibit_* 命名，不新增外部模型/LFS。
验收：Roslyn csc exit 0；docs/validate_museum_interior.py ok=true；Unity Play 自动挂载、分区切换与 8 点距离序列、实际 Update 路径、既有 ExhibitManager 批次加载回归；⑦b 后根消失并恢复 SampleScene.unity 基线；不提交场景 YAML 差异、Library/Temp/RSI/批量 .meta。
```

### 阶段 4 提示词（已执行完成，本轮记录）

- **阶段 4（回归/文档/发布评估）**：分支 `feature/museum-interior`；先读 `RSI/ImmutablePrompt.md`、`docs/design/museum-interior-restoration.md`、`docs/design/museum-interior.md`、`backend/content/museum_interior_layout.json`、`docs/validate_museum_interior.py`、`MuseumInteriorController.cs`、`MuseumInteriorSetup.cs`、`MuseumInteriorRuntimeSetup.cs`。目标：全量回归与发布就绪评估——运行 `docs/validate_museum_interior.py` 与 `backend\.venv\Scripts\python.exe -m pytest -q`；Unity 2022.3.62f3c1 执行菜单 ⑦ 后进入 Play，走查入口→双扇门→入口导览牌→五条展线（19 件展品拾取/信息/放大）→实时拆解进入退出→走近后续批次加载/走远卸载→后端换展预设后重新拉清单，确认同时激活分区 ≤2、14/20 m 预加载/卸载、既有 `ExhibitManager` 坐标与按批加载/换展不被破坏；记录性能统计（实时灯 ≤2、阴影 0、Draw Call/三角面/帧率采样，若可测）；补齐 `docs/images/museum-interior-*.png` 并记录视角；更新 `docs/design/museum-interior.md` 与 `docs/design/museum-interior-restoration.md` 阶段表/记录及 `RSI/任务池.md` 第 9 项；提交信息按 AGENTS（如 `docs(scene): 完成内部场景回归记录与阶段评估`）；执行 ⑦b 与 `git checkout -- UnityVR/Assets/Scenes/SampleScene.unity` 恢复基线，不提交场景 YAML 差异/Library/Temp/RSI/批量 .meta，不推送；若 Unity 被 PXR SDK Setting/Hold on 阻塞，关闭可关闭弹窗，不硬等，记录已验证与未验证项。验收：validator ok=true、pytest 全绿、脚本 csc exit 0、Play 回归证据与截图齐全、可一键移除回退。

## 六、回退与排错

- 分支回退：阶段未合并前可直接 `git checkout main` 或 `git reset --hard <上一提交>`（仅本地未推分支）；合并后按提交粒度的 `git revert` 处理。
- 场景回退：菜单 ⑦b 移除 `_VR_InteriorMood`；必要时从基线提交恢复 `UnityVR/Assets/Scenes/SampleScene.unity`。
- Unity 编辑器阻塞：先看进程是否卡在 `Hold on (busy...)`；若只是 `PXR SDK Setting` 窗口，主线程响应时可用窗口关闭消息关闭（当前 PXR 插件 `ignoreSDKSetting=0` 会在域重载时再弹）；若主线程已卡死不要硬等，记录后切换纯脚本/文档阶段。
- 校验命令：
  - `D:\Program\Python\Python313\python.exe docs\validate_museum_interior.py`
  - `backend\.venv\Scripts\python.exe -m pytest -q`
  - 全量布局/语音校验：`docs\validate_extended_layout.py`、`docs\build_preview_data.py`（如未改网页数据可只跑回归确认）。
## 七、后续体验修正：换展花瓶公转与内部空旷补强（2026-12-19）

### 7.1 换展模型朝向与轴心归一化

- 现象：入口自由换展台默认瓷瓶横躺并绕展台外侧公转。
- 根因：`si_beaker_vase_F1980.193` 等扫描件在 GLB 内长轴沿 Z、且顶点相对根节点偏移约 (0.02, -0.99, 0.71)；`ExhibitSwapController.SwapRoutine` 此前只按包围盒缩放并平移根节点位置，未把轴心移到包围盒中心，`Turntable` 绕根节点世界 Y 轴旋转于是绕外部轴心公转；`ExtendedExhibitManager` 同样存在轴心未归一化风险。
- 修复：在 `ExhibitSwapController.cs` 新增共享静态工具 `ExhibitModelNormalizer.NormalizeForPedestal`：
  1) 将 glTF 子节点收进 `__NormalizedContent`，消除导入节点偏移；
  2) 仅在 `size.z > size.y * 1.45 && size.z > size.x * 1.15` 时把 Z 轴长条扫描件绕 X 轴 -90° 立起（避免误转水平器物）；
  3) 等比缩放到目标尺寸后平移内容节点，使根节点轴心位于包围盒底面中心；`Turntable` 绕根节点 Y 轴旋转即为原地自转；同时兼容普展台原有的 `Model` 局部抬高（`baseLocalY`）。
- 接入：`ExhibitSwapController.SwapRoutine` 与 `ExtendedExhibitManager.LoadSlotRoutine` 均改调该工具；换展协议、命名的 `Model`/`Model_Original` 与 `Hitbox` 逻辑不变。

### 7.2 场景层陈设补强（菜单 ⑦ 幂等重建）

- 将 `MuseumInteriorSetup.cs` 的 47 个占位可视体由单个 Cube 升级为组合低模（展台基座/腰线/铭牌、玻璃柜框与内部陈设、瓦爿墙壁柱与补丁、竹模混凝土柱、条板长椅、竹盆栽、主题展墙、吊牌与灯槽、屏幕框等），并修正吊牌/灯槽/壁挂屏高度（原代码将吊牌放在地面附近）。
- 在 `_VR_InteriorMood/AtmosphereFill` 新增 485 个常驻静态装饰渲染器（无碰撞体、无新增实时灯、复用既有 9 个 `M_Int_*` 共享材质）：入口大厅悬浮梁格与 4 条线性洗墙灯、两侧壁柱与木格栅墙、两座导览台与竹盆栽、入口双门柱、西/东外墙墙裙与壁柱、6 组墙面壁龛展陈（内置陶罐/瓷瓶陈设与灯带）、东西两翼悬浮梁格与线性灯带、16 盏几何自发光吊灯、地面导览拼花与中心徽章、4 幅高处垂幅。
- 当前场景已执行菜单 ⑦ 重新生成并保存 `_VR_InteriorMood`（含 `AtmosphereFill`）；该场景 YAML 差异未提交，换分支/换机器后可再次运行菜单 ⑦ 重建，菜单 ⑦b 可一键移除。

### 7.3 回归与验证

- 静态：`python docs\validate_museum_interior.py` → `ok=true, zones=7, prefabs=13, placements=47, errors=[]`；`pytest -q` → `98 passed`；Roslyn csc → exit 0。
- Unity 菜单 ⑦ 日志：分区=7、摆放点=47、占位可视体=47、共享材质=9、自发光灯槽=7、实时灯=2（无阴影）、氛围陈设部件=485，保存场景=True。
- Play 实测：默认换展花瓶 `contentScale=2.474`、`contentRot=(270,0,0)`、包围盒 `size=(y 1.050 为最长轴)`、`boundsCenter` 恒为展台中心 `(-2.700, 0.685, -52.250)`、`minY=0.160` 与展台顶面一致，连续旋转时中心与底高不变；换展至银塔后 `center` 仍锚定展台中心、`minY=0.160`；普通展位 `Exhibit_celadon_mise_bowl` 换展后 `modelLocal.y=1.106`、`minY=0.406`（原展台顶面高度）、中心 x/z 对齐展位中心；`AtmosphereFill` 485 渲染器、0 碰撞体；Console error 0。
- 截图：`docs/images/museum-interior-fill-hall.png`、`docs/images/museum-interior-fill-vase.png`、`docs/images/museum-interior-fill-wall-niche.png`。


## 八、v2 大改造阶段 A：二层展厅启用 + 中庭/动线结构（2026-12-19）

### 8.1 生成入口与计数

- 在 `UnityVR/Assets/Editor/MuseumInteriorSetup.cs` 新增 `BuildV2SecondFloor`、`BuildV2_CentralAtrium`（以及 `V2Prop`、`AddV2Lantern`、`AddV2ShopFront`、`AddV2Rail`、`AddV2PortalFrame`、`AddV2TimelineWall`、`AddV2StiltHouseDiorama`、`AddV2BoatDiorama`、`AddV2HangingBoat`、`AddV2EchoWall` 等辅助方法），由 `BuildAll` 在 `BuildAtmosphereFill` 之后调用；生成对象挂在 `_VR_InteriorMood/V2_SecondFloor` 与 `_VR_InteriorMood/V2_CentralAtrium` 下，不属于 `Zone_*`，始终常驻。
- 菜单 ⑦ 日志（连续两次执行结果一致，幂等不累加）：分区=7、摆放点=47、占位可视体=47、共享材质=9、自发光灯槽=7、实时灯=2（≤2·无阴影）、氛围陈设部件=485、**V2二层部件=485**、**V2中庭部件=128**、保存场景=True。
- 全 `_VR_InteriorMood` 共 1538 个 Renderer、0 个 Collider、2 盏 Light（`shadows=None`）；V2 全部复用既有 9 个 `M_Int_*` 共享材质，无新增材质/贴图/脚本/碰撞，子物体全部 `BatchingStatic|OccludeeStatic|ReflectionProbeStatic`，`shadowCastingMode=Off`。
- 注：V2 二层 485 个 Renderer 超出任务卡估算的 250–350，主要来自组合式店面（每店 50 件：格栅门/招牌/瓦檐/灯笼/柜台/陶罐瓷瓶等）；静态合批与 9 共享材质不变，若后续需要压缩可在 `AddV2ShopFront` 减格栅/灯笼部件。

### 8.2 二层布局（楼板可行走面 y≈13.3；先经 collider/净空网格探针确认）

- 可达空间实测：西厅 x∈[-36,-24]、z∈[0,24]（楼板面 y=13.3，有若干既有柱）；东厅 x∈[6,21]、z∈[-60,-21] 与门厅 x∈[-3,18]、z∈[-30,-9] 连通；`GrandStair/Landing≈(-28.0,13.1,-8.0)`，楼梯开口约 x[-31,-25]、z[-32,-8]；`InteriorLights2F` 在 (-28,17.4,-6)、(-27,17.4,12)、(1.5,17.4,25)、(2,17.4,-6)、(15,17.4,-40)、(15,17.4,-58)。所有新增物避开楼梯口/既有柱/主通道，主要通道保留 ≥1.4 m。
- `V2_SecondFloor/Landing`（望楼到达平台）：门架 `LandingPortal` 位于 (-28.5,13.3,-2.2)（宽 4.4 m、高 3.6 m，含发光条与标牌）；垂幅 2 幅在 (-34.7,2.0)/( -24.9,4.0) 高处 y≈16.35；竹盆栽 2 盆在 (-31.2,-5.2)/( -25.2,-5.0)；地面导视线与节点在 y≈13.31；两条吊装线性灯带在 (-32.4/-25.0, y≈17.25, z=2.5)。
- `V2_SecondFloor/WestHall_OldStreet`（西厅「老街民俗」）：两座老街店面在 (-35.2,13.3,4.6) 与 (-35.2,13.3,17.8)（朝 +X，yaw=90°，组合瓦爿墙、木格栅门、招牌、瓦檐、灯笼、柜台、陶罐/瓷瓶、护栏）；街巷沙盘 `pedestal_sandbox` 在 (-26.8,13.3,16.0)；主题展墙 2 面在 (-24.7,13.3,7.2)/( -24.7,13.3,16.8)（朝 -X，yaw=-90°）；独立玻璃展柜在 (-25.2,13.3,12.0)；长椅在 (-30.4,13.3,12.2)；吊牌 2 块在 (-29.6,16.65,z=6.8/15.2)；木梁 3 道（z=4/11/18，y≈18.02）+ 纵梁 2 道（x=-33.2/-26.8，y≈18.16）+ 灯带 2 条（x=-33.0/-27.0，y≈17.72，长 18）+ 垂幅 1 幅（-33.8,14.2，y≈16.45）。
- `V2_SecondFloor/EastHall_NingboHistory`（东厅「东方神舟·宁波史迹」）：入口门架在 (11.2,13.3,-21.6)（宽 7.6 m、高 4.1 m）；通史年代展墙 `TimelineWall` 在 (7.05,13.3,-45.0)（朝 +X，yaw=90°，宽 27 m、高 3.2 m，5 段年代区+信息条+年份光点）；河姆渡干栏式茅屋+稻作沙盘在 (18.35,13.3,-32.0)（朝 -X，yaw=-90°，含地台/4 柱/茅屋/双坡屋面板/梯/水田/稻株/围栏）；明州港帆船沙盘在 (18.25,13.3,-45.0)（朝 -X，含船体/桅杆/帆/舱/舵/水波）；越窑青瓷长展柜 `case_long` 在 (18.5,13.3,-55.8)（yaw=90°）；独立展台 2 座在 (12.2,13.3,-28.5)（上置瓷瓶高 0.62）与 (12.0,13.3,-52.0)（上置陶罐高 0.48）；长椅在 (15.8,13.3,-37.5)；吊牌 3 块在 (11.2,16.65,z=-26.2/-38.0/-51.0)；横向木梁 5 道（z=-27/-34/-41/-48/-55，y≈18.02）+ 纵梁 2 道（x=9.0/16.6，y≈18.16）+ 灯带 2 条（x=9.6/16.0，y≈17.72，长 33/30）+ 垂幅 2 幅在 (6.4,z=-36.5/-52.5，y≈16.55)。

### 8.3 中庭/动线（`V2_CentralAtrium`）

- 折板吊顶：`FoldedCeiling` 11 块折板沿 z=-47.6 至 -18.6（步距 2.86，板 22.4×0.10×2.38，交替绕 X 倾斜 ±10°，材质 wood/concrete 交替）位于既有 `AtmosphereFill` 梁格上方 y≈5.93；纵向木脊 2 道（x=±6.4,y≈5.86）、纵向天光条 4 条（x=-7.8/-2.7/2.7/7.8,y≈5.64,长 27）、横向天光条 5 条（z=-26/-31/-36/-41/-46,y≈5.68,宽 16.8）。
- 悬吊木船 `HangingBoat`：位于入口主轴上方 (0,2.65,-52.5)、yaw=22°，含龙骨/双侧船壳/艏艉/甲板/船舱/舱窗/桅杆 2.55 m/帆 1.65×1.35/舱顶/舵/4 根吊索/发光条；位于既有吊牌（z=-48.65，高 2.62）之前，从入口进入即可见；曾尝试放在 z=-39 被吊牌完全遮挡，已前移至 z=-52.5。
- 入口「一线天」峡口双墙 `EchoWall_L/R`：中心 (±4.02,-0.7,-59.4)，每侧 3 段 4.5 m 高混凝土崖壁体（中段加高 0.35 并微转）、基座/木压顶/瓦爿补丁、内侧通高发光缝与顶部光条；中央通道约 7.6 m，两侧通道仍可绕行（无碰撞视觉体，不挡既有 pylon/花盆/导览台）。
- 地面引导：交叉引导线 2 条（z=-36.0，x±10.4 各长 16.8）、侧向导引线 2 条（x=±12.0，z=-24.0 长 16.0）、中心菱形节点内外两层（0,-36.0）+ 4 个节点光点；y≈-0.69。
- 壁洗墙线性灯带 6 条：x=±12.0 在 z=-34/-45（长 10/9），x=±10.0 在 z=-26（长 7），y≈4.68；另在 ±12.2、z=-34.0 加无碰撞视觉栏杆 2 段（长 13，高 0.92）。

### 8.4 验证与截图

- 静态：Roslyn csc 编译 `MuseumInteriorSetup.cs` exit 0（仅既有 CS0649 警告，无 error CS）；`D:\Program\Python\Python313\python.exe docs\validate_museum_interior.py` → `ok=true, zones=7, prefabs=13, placements=47, errors=[]`；`backend\.venv\Scripts\python.exe -m pytest -q` → `98 passed`。
- Unity：菜单 ⑦ 执行两次，第二次后 `V2_SecondFloor=485`、`V2_CentralAtrium=128`（不累加），`_VR_InteriorMood` 共 1538 Renderer、0 Collider、2 Light、nonNoneShadow=0，场景保存=True；当前 Unity 非 Play。
- Play 实测（清空 Console 后进入 Play，等待 8 s，再传送并截图，退出 Play）：Console error 0；传送位置稳定到二层楼板/一层地面（2F y≈13.28、1F y≈-0.63）。截图已存：`docs/images/museum-interior-v2-2f-landing.png`、`docs/images/museum-interior-v2-2f-west.png`、`docs/images/museum-interior-v2-2f-east.png`、`docs/images/museum-interior-v2-atrium.png`。
- 未验证/保留项：二层/中庭人工逐点步行碰撞走查、PICO Neo3 真机性能、无碰撞护栏的实际绕行体验；`SampleScene.unity` 已随菜单 ⑦ 保存新生成层但场景 YAML 差异未提交（约 +150k/-11k 行），换分支/机器后运行菜单 ⑦ 可幂等重建，菜单 ⑦b 可移除。

## 九、常驻静态陈设按材质合并网格（性能优化，2026-12-19）

### 9.1 实现

- 在 `UnityVR/Assets/Editor/MuseumInteriorSetup.cs` 新增 `CombineStaticDecor`，由 `BuildAll` 在三组 V2 生成之后调用，仅处理 `_VR_InteriorMood/AtmosphereFill`、`V2_SecondFloor`、`V2_CentralAtrium`；不合并 `Zone_*`、`EmissiveStrip_*`、灯光、`Exhibits`/`Doors` 与既有 `_VR_*`。`RemoveAll` 与每次 `BuildAll` 开始时清理 `Assets/Generated/InteriorMeshes` 后重建，保证幂等。
- 流程：递归收集组内 `enabled` 且处于激活层级、带有效 `MeshFilter.sharedMesh` 与 `sharedMaterial` 的 Renderer，按 `sharedMaterial.name` 分桶；对每桶调用 `Mesh.CombineMeshes(instances, mergeSubMeshes:true, useMatrices:true)`（超过 6 万顶点时预设 `IndexFormat.UInt32`），矩阵为 `group.worldToLocalMatrix * renderer.transform.localToWorldMatrix`，保留法线与 UV 并 `RecalculateBounds`；合成 Mesh 保存至 `Assets/Generated/InteriorMeshes/{Group}_{MaterialKey}.asset`。
- 每组下创建 `Combined_<MaterialKey>` 子物体（`shadowCastingMode=Off`、`receiveShadows=false`、`BatchingStatic|OccludeeStatic|ReflectionProbeStatic`），随后销毁组内旧子物体，仅保留组根与合并子物体；全流程不新增材质/贴图/碰撞/脚本/实时灯。
- 关键修正：初版按任务卡写成 `mergeSubMeshes:false`，导致每个源 Renderer 各占一个 submesh、只有 submesh 0 绑定了材质，Play 截图中陈设几乎全部消失；改为 `mergeSubMeshes:true` 后每个材质桶只有 1 个 submesh，Play 画面与合并前一致。

### 9.2 合并前后数字

- 菜单 ⑦ 日志（连续执行两次完全一致，第二次不累加）：
  - 合并前：氛围陈设部件=485、V2二层部件=485、V2中庭部件=128；`_VR_InteriorMood` 根 Renderer=1538。
  - 合并后：三组 Renderer 分别为 7 / 9 / 7（全部为 `Combined_*`，`subMeshCount=1`，无拆分残留），生成 23 个合并 Mesh 资产（AtmosphereFill 7、V2_SecondFloor 9、V2_CentralAtrium 7）；根 Renderer **1538 → 463（减少 1075，约 -69.9%）**；`Assets/Generated/InteriorMeshes` 两次执行后均为 23 个 `.asset`。
  - 合并后三角面：AtmosphereFill 82,356、V2_SecondFloor 60,744、V2_CentralAtrium 5,628，合计 148,728 tris；Collider=0、Light=2、nonNoneShadow=0、保存场景=True。
- 场景 YAML 差异仍未提交（含新保存的合并层）；`SampleScene.unity` 工作区保持生成态，换分支/机器后运行菜单 ⑦ 可幂等重建，⑦b 为移除与清理入口（本轮为保留生成态未实际触发 ⑦b）。

### 9.3 静态校验与 Play 验证

- 静态：Roslyn csc 编译 `MuseumInteriorSetup.cs` exit 0；`D:\Program\Python\Python313\python.exe docs\validate_museum_interior.py` → `ok=true, zones=7, prefabs=13, placements=47, errors=[]`；`backend\.venv\Scripts\python.exe -m pytest -q` → `98 passed`。
- Play（清空 Console 后进入 Play，等待 8 s，传送截图后退出，Console error 0）：画面与合并前 v2 截图一致，无缺件/穿插/材质错乱；截图存 `docs/images/museum-interior-perf-atrium.png`（入口中庭 `(-0.65,0.3,-62.3,yaw0,pitch-7)`）、`docs/images/museum-interior-perf-2f-west.png`（西厅 `(-29.8,13.75,-0.5,yaw-15,pitch-2)`）、`docs/images/museum-interior-perf-2f-east.png`（东厅 `(11.0,13.75,-23.2,yaw175,pitch-2)`）。
- 性能采样（Editor Game 视图 1083×551，含既有建筑/展品/UI，非纯本层增量）：Play 稳定后 5.03 s 内帧计数 356→1036，约 680 帧，约 135 fps（`Time.smoothDeltaTime≈0.0072`）；`UnityStats` 读数 `batches=5271`、`drawCalls=5627`、`triangles=2,529,907`、`vertices=2,654,958`、`staticBatchedDrawCalls=425`、`staticBatches=40`。本轮未做合并前后 A/B Profiler 对比。
- 未验证项：合并前后 A/B Profiler/帧率对照、PICO Neo3 真机性能、人工逐点步行碰撞走查；菜单 ⑦b 的实际清理动作未在本轮执行。

## 十、性能优化 P0：限制常驻批次 + 展品聚光阴影恒 None（2026-12-19）

### 10.1 决策与范围

- 任务池第 16 项剩余 3 个确认问题原等待用户确认；用户在对话中明确授权「你自己根据项目自行判断」，本轮按项目收益/风险自行决定实施最小 P0 方案：
  1. `ExtendedExhibitManager.limitOneBatchInNormalTour = true`：正常漫游时特别展展品最多驻留 1 批（约 3 件，`maxLoadedBatches=2` 保留为关闭开关后的回退上限），`maxActiveSpotlights` 2→1；入口陈设仍按 8/12 m 单独加载，不占批次上限。
  2. `ExhibitManager.maxLoadedBatches` 2→1、`maxActiveSpotlights` 3→1、删除运行期把最近展品聚光灯设为 `LightShadows.Soft` 的分支，展品聚光灯恒 `LightShadows.None`。
  3. `batchSize=3`、主展 `batchLoadRadius=15`/`batchUnloadRadius=26`、`keepPedestalShells=true`、31 件展品清单/坐标/换展协议/布局/后端均不改，保留字段级一键回退。
  4. 既有 `_VR_Setup` 15 盏点光、`_VR_InteriorMood` 2 盏点光、场景根 `Directional Light`（Soft）、`_ViewerFill`、`SwapSpot` 本轮不越权改动；因此全场景阴影从 2→1（仅剩方向光），尚未达到“全场景 0 阴影/≤2 灯”。

### 10.2 代码改动

- `UnityVR/Assets/Scripts/Exhibits/ExtendedExhibitManager.cs`
  - 新增字段 `limitOneBatchInNormalTour`（默认 true）与只读属性 `EffectiveMaxLoadedBatches`（开启时 1，关闭时 `Mathf.Max(1, maxLoadedBatches)`）；索引就绪日志改为输出有效上限（实测 `最多驻留 1 批`）。
  - `maxActiveSpotlights` 默认值 2→1；`CreateSpotlight` 原已设置 `LightShadows.None` 不变。
  - `Update` 每 0.4 s 计算一次相机视锥平面：远离卸载增加 `!IsBatchProtected(b) && !IsBatchVisibleOrNear(...)` 保护；达到有效批次上限驱逐旧批时要求 `farDist >= 6f`、非查看保护且不在视锥/近距内，否则本拍不加载新批，避免眼前展品突然消失。
  - 新增 `IsBatchVisibleOrNear`（近距 <4.5 m 或任一激活 Renderer 包围盒与视锥相交）、`IsSlotProtected`（复用 `ExhibitInfoPanel`/`ExhibitInspectController`/`ExhibitDisassemblyController` 当前展品判断）、`IsBatchProtected`；`UnloadBatchRoutine` 入口二次保护并输出延迟卸载日志。
- `UnityVR/Assets/Scripts/Exhibits/ExhibitManager.cs`
  - `maxActiveSpotlights` 3→1、`maxLoadedBatches` 2→1，并同步 Tooltip 说明。
  - 删除 `_shadowSpot` 字段及 `ClearExhibits` 重置；`Update` 删除最近展品聚光设 Soft 的分支，并在每盏展品聚光灯刷新时强制 `shadows = LightShadows.None`（`CreateSpotlight` 本就初始化 None）。
  - `batchSize`/半径/展台壳/碰撞/铭牌/放大/拆解/换展逻辑零改动。

### 10.3 静态校验

- Roslyn csc 编译 `MuseumInteriorSetup.cs`/`ExhibitManager.cs`/`ExtendedExhibitManager.cs` 等：exit 0，0 error，31 warning（均为既有 CS0649/CS0414 警告）。
- `D:\Program\Python\Python313\python.exe docs\validate_museum_interior.py` → `ok=true, zones=7, prefabs=13, placements=47, errors=[]`。
- `backend\.venv\Scripts\python.exe -m pytest -q` → `98 passed`。
- 未改 `museum_interior_layout.json`、`exhibits.json`、`exhibit_batches.json`、`nbbwg.fbx`、材质/贴图/碰撞/实时灯或场景 YAML；提交仅包含两个脚本与本文件。

### 10.4 Play 字段与 A/B 探针结果（Unity 2022.3.62f3c1，Editor Game 视图 1083×551）

- 探针脚本：`RSI/tools/perf_ab_probe.py`（只读 Play，清 Console→Play 9 s→出生点字段/灯光→三机位 2 s 稳定 + 5 s 帧率窗口 + `UnityStats`→Console error→退出；不保存、不 `AssetDatabase.Refresh()`）。
- 出生点字段（`RSI/perf-ab-after.json`、`RSI/perf-ab-after2.json`，两次均 `ok=true`、退出后 `playing=False`、Console error 0）：
  - 主展：`TotalCount=31 / LoadedCount=3 / BatchCount=11 / LoadedBatchCount=1 / maxLoadedBatches=1 / maxActiveSpotlights=1 / 半径 15–26`；3 盏展品 Spot 中仅 `Exhibit_wood_clog` 点亮且 `shadows=None`，其余 2 盏 disabled+None。
  - Extended：`TotalCount=69 / LoadedCount=0 / BatchCount=23 / LoadedBatchCount=0 / limitOneBatchInNormalTour=True / EffectiveMaxLoadedBatches=1 / maxLoadedBatches=2 / maxActiveSpotlights=1 / 半径 8–11`；Console/日志确认出现“最多驻留 1 批”。
  - 全场景 Light：`total=23 / enabled=23→21`（Point 17、Spot 5、Directional 1）；`shadows != None`：2→1，仅剩 `Directional Light`（Soft）；`_VR_InteriorMood` 仍 463 Renderer / 0 Collider / 2 Light(shadows=None)。
  - `_Exhibits` 77 Renderer/109 Transform、`_ExhibitShells` 24/34、`_ExtendedExhibits` 21/26 与基线一致。
- 自由换展：通过 `ExhibitSwapController.HandleAiCommand("换下一件")` 实测返回“正在把「中国瓷瓶（觚形花觚，F1980.193）（入口）」换成「人物雕塑（舞者）」…”，随后 `HandleAiCommand("恢复原展品")` 返回“已恢复「人物雕塑（舞者）」的原展品。”且 `busy=False`，换展/恢复往返可用（未在本次快照中单独打印目录 100 件计数，既有目录逻辑未改；后续 Unity 恢复后可补一次只读确认）。
- 三机位 A/B（`RSI/perf-ab-baseline.json` vs `RSI/perf-ab-after.json` / `after2`）：

| 机位 | 基线 FPS | 改后 FPS（两次） | 基线 batches / drawCalls / triangles / shadowCasters | 改后 batches / drawCalls / triangles / shadowCasters |
|---|---|---|---|---|
| 中庭 | 142.84 | 128.89 / 133.71 | 5050 / 5369 / 2,484,723 / 700 | **5024 / 5343 / 2,417,692 / 672**（-26 / -26 / -67,031 / -28） |
| 二层西厅 | 498.02 | 421.64 / 431.41 | 789 / 789 / 484,482 / 260 | 789 / 789 / 484,482 / 260（持平） |
| 二层东厅 | 359.35 | 323.97 / 329.11 | 1115 / 1172 / 1,822,364 / 119 | 1115 / 1172 / 1,822,364 / 119（持平） |

- 说明：中庭 `staticBatchedDrawCalls/staticBatches` 保持 385/43，`setPassCalls` 4022→4017；`instancedBatches` 91→90，阴影投射体 700→672。Editor 窗口采样 FPS 两次均较基线低约 6–13%，与静态统计改善方向不一致，可能受窗口焦点/遮挡与编辑器噪声影响；本轮不把该 FPS 读数作为“性能提升”结论，标记为 **编辑器噪声下未复现提升**，PICO Neo3 真机需人工复测。

### 10.5 阻塞与未验证项

- **PXR 弹窗阻塞（如实记录）**：在执行换展/扩展展区/截图验证脚本时，Unity 弹出 `PXR SDK Setting` 模态窗口（hwnd 1902546），随后进程 PID 28512 出现 `Responding=False`、CPU 增量为 0（主线程阻塞）；按既有约束尝试以窗口消息关闭未生效，**未杀进程、未重启 Unity**。该脚本中断前已完成字段探针、两次三机位 A/B 采样与换展往返；中断后未能：
  - 补拍三机位新截图到 `docs/images/museum-interior-perf2-{atrium,2f-west,2f-east}.png`（本轮未产生截图，未用旧图冒充）；
  - 实测特别展区加载后 `LoadedBatchCount <= 1` / 活动 Spot ≤1 与跨批驱逐保护日志；
  - 采集最终 Console error 汇总（中断前两次 A/B 探针均为 0 条 error）。
- 其它未验证：PICO Neo3 真机帧率/发热/跨批加载体验、30 s Profiler 采样、既有 15 盏点光/方向光阴影是否另开照明优化轮次。
- 阻塞已解除（2026-12-19 补验）：`PXR SDK Setting` 窗口根因是 `PXR_SDKSettingAsset.asset` 的 `ignoreSDKSetting=0` 且当前 Build Target 为 Standalone；已改为 `1`（提交 `03aa6e7`），重启 Unity 后窗口不再弹出。补验结果见 10.6。

### 10.6 解除 PXR 阻塞后的补验与截图（2026-12-19）

- 菜单 ⑦ 重新生成并保存场景成功（同轮包含 §11 的 V3 大厅巨墙）：日志 `V3大厅主装置原始件=62→合并后=17`、`合并网格资产=40`、根渲染件 `1600→480`、`保存场景=True`；Play 内 `V3_HallLandmark` 5 模块/17 Renderer/1 BoxCollider/0 Light，根 `_VR_InteriorMood` 为 480 Renderer/1 Collider/2 Light。
- 三机位新截图（1280px，`perf_ab_probe.py` 固定机位）：
  - `docs/images/museum-interior-perf2-atrium.png`（入口中庭）
  - `docs/images/museum-interior-perf2-2f-west.png`（二层西厅）
  - `docs/images/museum-interior-perf2-2f-east.png`（二层东厅）
- `RSI/perf-ab-after3.json`（`ok=true`，Console error 0，退出 Play 后 `isPlaying=False`）：
  - 出生点主展字段：`TotalCount=31 / LoadedCount=3 / BatchCount=11 / LoadedBatchCount=1 / maxLoadedBatches=1 / maxActiveSpotlights=1 / 半径 15–26`；
  - 出生点 Extended：`TotalCount=69 / LoadedCount=0 / BatchCount=23 / LoadedBatchCount=0 / limitOneBatchInNormalTour=True / EffectiveMaxLoadedBatches=1 / maxActiveSpotlights=1 / 半径 8–11`；
  - 全场景 Light：`total=23 / enabled=21 / point=17 / spot=5 / directional=1 / shadowNonNone=1`（仅剩方向光 Soft，展品/扩展 Spot 均 None）。
- 特别展区实走（传送到 `(-31,0.3,-28.5)` 后轮询 6 次，位置稳定在 `(-31.32,-0.10,-27.82)`）：`LoadedCount=3 / ModelLoadedCount=3 / LoadedBatchCount=1 / limitOneBatchInNormalTour=True / EffectiveMaxLoadedBatches=1 / maxActiveSpotlights=1`；扩展区仅 1 盏活动聚光（`Ext_zenodo_adria_21657`，`shadows=None`，强度 2.2）；Console 日志出现 `[Extended] 索引就绪 version=1 items=69 batches=23 decor=3（展品每批 3 件、最多驻留 1 批，陈设按需单件加载）`。
- 三机位统计（含新 V3 巨墙；Editor Game 视图采样）：
  - 中庭：FPS 149.62、batches 5117、drawCalls 5447、tris 2,422,156、shadowCasters 672（相对基线 5050/5369/2,484,723/700：batches +67、drawCalls +78、tris -2.5%，相对 P0 后 5024 增加的渲染量来自新巨墙 17 Renderer/约 4.5k tris）；
  - 二层西厅：FPS 601.85、batches 789、drawCalls 789、tris 484,482、shadowCasters 260（与基线持平）；
  - 二层东厅：FPS 401.02、batches 1177、drawCalls 1246、tris 1,826,252、shadowCasters 119（与 P0 后持平）。
- 剩余未验证仍为 PICO Neo3 真机帧率/发热/跨批实走与 30 s Profiler 采样；Editor FPS 受窗口焦点影响，不作为性能结论。

## 十一、大厅巨型瓦爿墙建筑切片装置（V3，2026-12-19）

### 11.1 选型与布局

- 按 `docs/后续任务参考文档/关于搞一个在大厅里巨大的模型.md` 的“1 个主视觉、巨型瓦爿墙/建筑切片、轻量地标”建议，在入口大厅尽端/中庭入口中央轴线新增唯一巨型静态装置 `_VR_InteriorMood/V3_HallLandmark`：**瓦爿墙建筑切片**，正面朝入口（-Z），背靠中庭，与前方悬吊木船形成“木船 + 巨型瓦爿墙”的前后层次。
- 锚点 `(0, InteriorFloorY=-0.7, -49.0)`。总宽约 9.35m（木压顶）、墙身高约 5.59m（世界顶 y≈4.89m），基座深约 1.55m；前脸瓦爿面约在 z≈-49.42m，距木船船尾（z≈-50.14）约 0.7m；现有 `arch_screen`（z=-50.2）作为墙前说明屏保留，不修改 `museum_interior_layout.json`。
- 顶部低于入口梁格（y≈4.95m）与中庭折板吊顶（y≈5.93m、首块 z≈-48.79）；装置两侧至大厅侧墙（x±13.5）各保留约 8.8m 侧向绕行通道，中央轴线在装置前自然分向左右，不堵主入口与展线动线。

### 11.2 模块化结构与轻量约束

- 在 `MuseumInteriorSetup.cs` 新增 `BuildV3HallLandmark`，由 `BuildAll` 在 V2 中庭之后调用；模块（共 62 个基础方块）：
  - `BasePlinth`（4 件）：深色基座、前踏步、前后压顶线；
  - `CoreBody`（4 件）：围绕剖切窗口的混凝土/竹模墙体框架（左柱、右墙、窗台、过梁），不是一整块实心巨盒；
  - `TileCladding`（28 件）：前立面 5 道横向分缝挂板 + 后立面 3 道分缝 + 局部砖/木/混凝土修补补丁，绕开剖切窗口；
  - `CutawayExpose`（18 件）：窗口内退暗背板、混凝土剖切边框、9 道交错叠压的砖/瓦/木拉结层、2 条木拉结与 L 形细发光边线；
  - `FrameAndCap`（8 件）：两端竹模混凝土边柱、柱脚、混凝土压顶 + 木压顶、小型展牌与灯带。
- 材质只复用既有共享材质：`M_Int_ConcreteBamboo`、`M_Int_WapanWall`、`M_Int_Wood`、`M_Int_Pedestal`、`M_Int_Sign`、`M_Int_LightStrip`；不新增材质/贴图/实时灯/脚本，方块默认 `shadowCastingMode=Off`、`receiveShadows=false`、Static 标记。
- 按模块合并：新增 `CombineLandmarkModules`/`CombineGroupChildren`，在 `DeleteInteriorMeshes` 清理并重建 `Assets/Generated/InteriorMeshes` 之后，对 5 个模块分别按共享材质分桶合并（`Landmark_<Module>_<Material>.asset`），保留模块层级与命名；预计 62 个原始方块合并为 17 个 Renderer/17 个合并 Mesh（Actual 待菜单 ⑦ 执行后回填）。
- 防穿模：仅在装置根节点添加 1 个简单 `BoxCollider`（center=(0,2.68,0)，size=(8.90,5.36,1.10)，不是 MeshCollider），挡住中央墙体，两侧通道保持通行；不改既有 `_VR_*`/`Doors`/展品碰撞。

### 11.3 静态校验与 Play 验证

- Roslyn csc 编译 `MuseumInteriorSetup.cs`：exit 0，0 error（仅既有 31 条 CS0649/CS0414 warning）。
- `D:\Program\Python\Python313\python.exe docs\validate_museum_interior.py` → `ok=true, zones=7, prefabs=13, placements=47, errors=[]`；`backend\.venv\Scripts\python.exe -m pytest -q` → `98 passed`。
- 菜单 ⑦ 已实际执行并保存场景（`SampleScene.unity` 工作区生成态，未提交场景 YAML）：`V3大厅主装置原始件=62→合并后=17`、`合并网格资产=40`、根渲染件 `1600→480`、`保存场景=True`。
- Play 内核对：`_VR_InteriorMood/V3_HallLandmark` 为 5 模块 / 17 Renderer / 1 BoxCollider / 0 Light；模块分布 `BasePlinth:2 | CoreBody:1 | TileCladding:4 | CutawayExpose:5 | FrameAndCap:5`；碰撞盒 `center=(0,2.68,0)`、`size=(8.90,5.36,1.10)`（局部坐标）。
- 视觉截图见 §10.6 的 `docs/images/museum-interior-perf2-atrium.png`（入口中庭固定机位，木船后方可见巨墙、剖切窗口与展牌）；二层两张截图与基线一致，说明新装置未影响二层视野/渲染。
- 尚未验证：PICO Neo3 真机、人工绕行碰撞走查；如瓦爿材质过于均质，再仅调整模块比例/退缝，不新增贴图或灯。

## 十二、北侧大厅装饰与钢琴岛（V4，2026-12-19）

### 12.1 选型与布局

- 用户指出二层东厅截图后方仍有一个未装饰的大厅。按热点表与 `PanoramaHUD.DetectArea` 核对，该空间为**一层北侧大厅**：区域判定 `y≤6 且 z≥25` 返回「一层 · 北侧大厅」，8 号热点位于 `(-20, -0.55, 30)`、yaw=0（朝北）；Blender 几何勘察确认实际内部约为 x∈[-40.7, 22.9]、z∈[25, 65.4]，地面 y=-0.7，高顶约 13m+，此前无专门陈设。
- 在 `_VR_InteriorMood` 下新增 `V4_NorthHall` 静态装饰组，以**钢琴岛**为视觉中心：位于 `(-10.5, InteriorFloorY, 46.0)`，正对 8 号热点方向；主动避开 x=-20 的北向出口/观景台主通道（`Door_Blue_North`/北观景台轴线），并以地面导引灯线把主通道与东/西区域串联。
- 钢琴岛由三层圆形低台（基座 φ7.60、灯缝环 φ7.40、木台面 φ7.10，台面顶 world y≈-0.50）与 1 架程序化三角钢琴组成（**R87 已替换为 `grand-piano-light` 资产，见 §12.4**）；钢琴键盘朝向南侧 8 号热点（yaw=30°），整体缩放 1.18 后琴长约 2.7m，旁边设独立展牌 `PianoPlaque`。

### 12.2 模块与轻量约束

- 在 `MuseumInteriorSetup.cs` 新增 `BuildV4NorthHall`、`AddV4GrandPiano`、`AddV4Bench`，由 `BuildAll` 在 V3 之后调用，并在合并阶段新增 `CombineStaticDecor(root, "V4_NorthHall", out mergedNorth, ref meshAssetCount)`；目标对象组：
  - `PianoIsland`：圆形低台 + `GrandPiano` + `PianoPlaque`；钢琴由基础几何体拼出：三条琴腿/脚轮、踏板架与三踏板、键盘床/白键/10 个黑键、琴身主箱/斜肩/尾、音板与 5 根琴弦、倾斜谱架与谱页/谱线、左铰接开启 22° 的琴盖（含内衬与支撑杆）、无靠背琴凳；
  - `PianoBackdrop`：位于 `(-10.5, -0.7, 53.4)`，约 12.4m 宽 × 6.5m 高的瓦爿墙翼 + 中央发光龛海报 + 木柱/木压顶，刻意偏离 x=-20 轴线，不堵北向动线；
  - 东墙 3 跨木格栅声学墙（x≈22.5~22.7）、西墙 3 幅木框壁画展板（x≈-40.5）、5 张木长椅、东侧 2 个 `case_long` 展柜、6 组 `AddPlanterProp` 竹盆；
  - 4 道横梁 + 2 道纵梁 + 6 条 `AddCloudStrip` 线性灯带；钢琴上方 `PianoCanopy` 悬浮木格栅声学云（10×6.2m，含周边灯带与 4 根细吊杆）；
  - 4 幅 `AddBanner` 垂幅、8 盏 `AddV2Lantern` 吊灯、3 段地面导引灯线（西侧 x=-20、东入口 x=-0.65、横向连接）。
- 只复用既有共享材质（`M_Int_Pedestal`、`M_Int_WapanWall`、`M_Int_Wood`、`M_Int_Sign`、`M_Int_LightStrip`、`M_Int_ScreenPoster`、`M_Int_Planter`、`M_Int_ConcreteBamboo` 等）；不新增材质/贴图/实时灯/碰撞体；所有方块沿用 `AddBox/AddCylinder/AddSphere` 的 `shadowCastingMode=Off`、`receiveShadows=false` 与 Static 标记，最终按材质合并。
- 预览构图用 Blender 临时脚本复刻近似几何完成（非项目产物）：确认 8 号热点 yaw=0 视角下钢琴岛落在右侧视野（距视线约 30°、水平半视场约 46°），不遮挡中央北向通道。预览中修正了舞台相对钢琴过大、展牌偏出舞台的问题（舞台缩小、钢琴放大 1.18、展牌内移）。

### 12.3 静态校验与待执行步骤

- Roslyn `csc` 编译 `MuseumInteriorSetup.cs`：exit 0，0 error（仅既有 warning）。
- `docs/validate_museum_interior.py`（ok=true，7 分区/13 prefab/47 placement）、`docs/validate_extended_layout.py`（ok=true）、`docs/validate_audio_scripts.py`（ok=true，108 条）、`docs/build_preview_data.py --check`（ok=true）与 `pytest -q`（98 passed）：均通过；未修改 `museum_interior_layout.json`、`docs/audio-scripts.json`。
- 菜单 ⑦ 已通过本机 Unity MCP（`http://127.0.0.1:8080/mcp`，Unity 2022.3.62f3c1 响应正常）实际执行并保存场景（`SampleScene.unity` 工作区生成态，未提交场景 YAML）：日志 `V3大厅主装置原始件=62→合并后=17，V4北侧大厅原始件=611→合并后=9，合并后组渲染件=7/9/7/9，合并网格资产=49，根渲染件合并前=2211→合并后=489（减少 1722），保存场景=True`；`Assets/Generated/InteriorMeshes/` 新增 `V4_NorthHall_*.asset` 9 个材质桶（Pedestal/Wood/LightStrip/Sign/WapanWall/ScreenPoster/GlassCase/Planter/ConcreteBamboo）。
- Play 内核对 `_VR_InteriorMood/V4_NorthHall`：9 Renderer / 0 Collider / 0 Light；根 `_VR_InteriorMood` 489 Renderer；全场景 Light `total=23 / enabled=21 / shadowNonNone=1`（与 P0/V3 基线一致）。Console 脚本错误 0（仅 5 条 MCP `ScreenshotUtility` 工具提示，非项目脚本）。
- Play 截图（1280px，热点 8 与钢琴近景）：
  - `docs/images/museum-interior-v4-north-hall.png`（热点 8 `(-20,-0.55,30)` yaw=0：钢琴岛在视野右侧，中央北向通道畅通，西墙展板/长椅/竹盆与东侧格栅墙可见）
  - `docs/images/museum-interior-v4-piano.png`（钢琴岛近景：台座、三角钢琴、琴凳、展牌、瓦爿墙背板发光龛与声学云）
- 回退方案：执行菜单 `Tools/宁波博物馆/⑦b 移除内部场景层` 回到基线，或注释 `BuildV4NorthHall` 调用与对应 `CombineStaticDecor` 行重新跑菜单 ⑦ 回到 V3 状态，不涉及数据/后端/annex。

### 12.4 R87 钢琴资产替换（2027-01-01）

- 用户提供 `assets/models/piano/`（CC0-1.0，grab3d.com，`grand-piano-light.glb/.fbx`、`LICENSE.txt`、`manifest.json`），要求替换钢琴岛上的程序化钢琴。选用 `grand-piano-light.fbx`（17,678 三角面、5 组 1024px PBR 贴图 + 2 个常量色琴弦材质，自带琴凳/打开的琴盖 32°/支撑杆）导入 `UnityVR/Assets/Models/Piano/grand-piano-light.fbx`。
- FBX 不含内嵌贴图，从同源 light GLB 提取 `piano_*_basecolor.jpg` 与 `piano_*_metalsmooth.png`（glTF 金属度 B/粗糙度 G 转为 R=金属度/A=光滑度）；`Nb9PianoAsset.cs` 创建 `Assets/Materials/Piano/Piano_{Bench,Body,Fallboard,Lid,Stick,String_Bass,String_Steel}.mat` 7 个 Standard 材质并按节点名挂到 FBX 实例，贴图 1024px、Clamp、金属度贴图 sRGB off。
- 位置/朝向保持：`PianoIsland` 局部 `(0, 0.20, 0)`、根 `yaw=30°`、缩放 1.18，键盘/琴凳朝 -Z（南侧 8 号热点方向）；FBX 导入本地轴为 X 宽 / Y 长轴 / Z 上，实例用 `Quaternion.LookRotation(Vector3.up, Vector3.forward)` 转正。新钢琴世界包围盒 `min=(-11.62,-0.50,44.55) max=(-9.03,1.64,47.67)`（2.59×2.14×3.12m 含琴凳）。
- 场景替换：`Nb9PianoReplacement.Run` 从 `V4_NorthHall` 的 9 个按材质合并网格中剔除旧程序化钢琴+琴凳 1,388 三角形（Pedestal -692/6736、Wood -468/5332、Sign -216/252、ConcreteBamboo -12/3856），按旧钢琴本地包围盒 + 台面大三角形尺寸阈值保护圆台台面；旧 `Sign` 桶为空但节点保留。`GrandPiano` 改为 FBX prefab 实例（7 材质覆盖）；台座/展牌/背屏/声学云/长椅/导览灯线未动。`MuseumInteriorSetup.AddV4GrandPiano` 亦改为优先 `Nb9PianoAsset.TrySpawn`，旧程序化实现仅作资产缺失回退。
- PICO Neo 3 测试桥包真机核对：三视角左眼截图 `docs/images/r87-20270101-piano-{front,close,side}.jpg`，键盘/琴凳/琴盖/弦板/贴图完整、旧钢琴无残留、台面无破洞；近景 6s `perf` 443 samples 平均 73.83fps、p95 15.01ms、slow33=0.00%。详见 `docs/planning/北大厅钢琴资产替换_2027-01-01_R87.md`。

### 12.5 R88 北馆地图与导览同步（2027-01-01）

- `PanoramaHUD.cs` 的静态热点由 10 个扩为 15 个（新增 11 北馆中庭·钢琴岛、12 北馆A·海丝瓷路厅、13 北馆B·竹木百工院、14 北馆C·吉金重光厅、15 北馆D·红妆院；编号 16–21 为动态厅），1F 展开地图与紧凑小地图新增北馆中庭底图、钢琴岛圆形及 A 圆/B 矩形/C 北半圆/D 矩形四亭色块与自动避让标签；场景标签「一层 · 北侧大厅」改为「一层 · 北馆中庭」。
- `ExhibitWorldUI.cs` 的 VR 场景导览菜单固定 9 行滚动窗口并新增 `PAV` 标签与 `x–y / total` 页码提示；`RuntimeAiManager.cs` / `AiCommandMatcher.cs` 同步 15 个热点 id、历史口语 id 映射与「北馆/钢琴岛/四亭」语音别名。
- 真机验证发现原 C 亭热点 `(-10.5,-0.64,55.2)` 落在弧心低台碰撞内，已改为 `(-13.80,-0.64,54.90)`；最终测试桥 APK 2027-01-01 21:47:40 构建并安装 PICO，21 项菜单滚动与北馆五处传送均实测通过。详见 `docs/planning/地图与导览同步_2027-01-01_R88.md`。
