# 宁波博物馆内部场景还原 · 多阶段执行方案与提示词

> 分支：`feature/museum-interior`（本地分支，不推送）｜ 开始：2026-12-19
> 主参考：[../后续任务参考文档/还原空旷的博物馆内部.md](../后续任务参考文档/还原空旷的博物馆内部.md)、[museum-interior.md](museum-interior.md)
> 事实边界：**教学示意性还原，非宁波博物馆官方 1:1 复原**；不搬运公开新闻/游客照片作贴图；不修改既有 `nbbwg.fbx` 原网格、既有 51 件/新增 49 件模型与 `nb9` Git LFS 历史；不改 `ExhibitManager` 运行时坐标与换展协议。

## 一、阶段总览

| 阶段 | 状态 | 交付物 | 验收 |
| --- | --- | --- | --- |
| 0 数据与校验基线 | ✅ 2026-12-19 | `backend/content/museum_interior_layout.json`（7 分区 / 13 预制体 / 47 摆放点）、`docs/validate_museum_interior.py`、`backend/tests/test_museum_interior_layout.py` | 校验 `ok=true`；pytest 新增用例通过 |
| 1 场景生成器 | ⏳ 下一步 | `UnityVR/Assets/Editor/MuseumInteriorSetup.cs`：幂等菜单 ⑦ 生成 `_VR_InteriorMood`（按 JSON 建分区根、47 个轻量占位/挂点，无碰撞/不挡门洞），菜单 ⑦b 一键移除 | 菜单重复执行不累加；不修改 `nbbwg.fbx`/既有对象；Play 中入口→五条展线可走通 |
| 2 材质、贴图与灯光 | ⏳ | `Assets/Textures/Interior/` 程序化 512–1024 平铺贴图、`Assets/Materials/Interior/M_Int_*`、自发光灯槽 + ≤2 盏无阴影冷白补光 | 冷灰混凝土 + 瓦爿（暗红 5–8%）+ 浅石 + 暖光；新增实时灯 ≤2、阴影 0；Stats 记录 |
| 3 分展区延迟加载与展陈落位 | ⏳ | `Assets/Scripts/Museum/MuseumInteriorController.cs`（按玩家位置激活当前分区+预加载邻区、卸载释放；预算硬限制）、展板挂点/导视/竹景/静态海报屏对位 | 同时激活分区 ≤2；通道 ≥1.4 m；展品/展板/导视互不遮挡；既有按批加载/换展正常 |
| 4 回归、性能与文档 | ⏳ | Play 回归记录、`docs/images/museum-interior-*.png`、性能统计、`docs/design/museum-interior.md` 状态更新、发布就绪评估 | 入口→大厅→五条展线→二层路径通过；pytest 全绿；可一键移除回退 |

## 二、阶段 0 已落地内容

- **布局规范** `backend/content/museum_interior_layout.json`：
  - 7 个分区：`zone_architecture`（序厅/建筑）、`zone_hemudu`（河姆渡）、`zone_celadon`（越窑青瓷）、`zone_port`（明州港/海丝）、`zone_tianyi`（天一阁/藏书）、`zone_reddowry`（十里红妆/民俗）、`zone_rooftop`（屋顶庭院/出口）；中心/尺寸为教学示意坐标，XZ 平面互不重叠。
  - 13 个预制体登记（展台 3、展柜 2、建筑构件 2、装饰 4、电子屏 1），每个带中文描述、类别、LOD 档（Hero/Standard/Background）、三角面预算、共享材质 `M_Int_*`、碰撞类型。
  - 每个分区带密度预算：`maxVisiblePedestals`（≤8）、`heroExhibits`、`standardExhibits`、`maxRealtimeLights`（≤2）、`glassCases`（≤2）、`screens`（≤1）、`keepAisleWidth`（≥1.4 m）；共 47 个摆放点，全部通过预算校验。
  - 全局性能预算：72 fps、同屏 ≤22 万三角面、Draw Call ≤200、实时灯 ≤2、实时阴影 0、玻璃柜 ≤2、同屏视频 ≤1、同时激活分区 ≤2、预加载 14 m / 卸载 20 m。
  - 规则：AI 只能从预制体库摆放，禁止生成新模型/全馆常驻/填满空间；分展区延迟加载 + 共享材质合批 + 视锥/分区剔除。
- **校验脚本**：`python docs/validate_museum_interior.py` 输出 `ok=true / zones=7 / prefabs=13 / placements=47`；校验 schema、免责声明、预制体字段与共享材质、分区预算、摆放点边界、XZ 重叠、总量上限。
- **测试**：`backend/tests/test_museum_interior_layout.py`（2 用例：合法布局通过；超预算/分区重叠/非法材质/超实时灯被拒绝）。

## 三、执行规则（每阶段必须遵守）

1. **先写提示词，再动手**：每阶段执行前，先把本轮自包含提示词写入 `RSI/next-round prompt.md`（或本轮执行记录）并同步本文件“阶段提示词”节的对应项；提示词包含：分支名、必读文件、目标、允许改动路径、禁止事项、验收命令、失败回退与下一阶段。
2. **只动本阶段相关文件**：显式 `git add`，不 `git add -A/.`；不提交 `UnityVR/Library/`、`Temp/`、`.meta` 批量文件、`RSI/`、`.blend`、`.env`、`backend/data/`、`docs/后续任务参考文档/`。
3. **不改已有资产**：不改 `nbbwg.fbx`/`nbbwg.fbm`、不删改已有 100 件模型与 LFS；不覆盖 `ExhibitManager`/`ExhibitSignage` 运行时对象与坐标；不改后端换展协议。
4. **场景写入必须可回退**：Unity 层只通过幂等 Editor 菜单新增 `_VR_InteriorMood` 或独立脚本，禁止手改 `SampleScene.unity` YAML；每次改场景前记录基线 commit，出错用 `git checkout <commit> -- UnityVR/Assets/Scenes/SampleScene.unity` 恢复；若 Play 卡住用 `EditorApplication.isPlaying=false` 退出。
5. **验证后再标完成**：每阶段至少给出 validator/pytest/编译或 Play 证据；未验证项如实写“未验证”。不推送 GitHub、不推 LFS。

## 四、阶段提示词（执行前先写）

### 阶段 1 提示词（下轮执行，已写入 `RSI/next-round prompt.md`）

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

### 阶段 2–4 提示词模板（执行前按实际补全并写入 `RSI/next-round prompt.md`）

- **阶段 2（材质/贴图/灯光）**：列明允许新增的 `Assets/Textures/Interior/` 与 `Assets/Materials/Interior/` 文件、贴图分辨率上限 1024、`M_Int_*` 命名、实时灯 ≤2 且无阴影、不得改 `nbbwg.fbm` 原贴图；验收为生成后 Play 截图 4 角度 + Stats 对比 + 可还原。
- **阶段 3（延迟加载/落位）**：列明 `MuseumInteriorController` 预算硬限制、当前分区+邻区激活、卸载释放、展板/导视/竹景/静态海报屏位置、通道净宽 ≥1.4 m、不改 `ExhibitManager` 坐标；验收为 Play 走通入口→五条展线→二层与按批加载回归。
- **阶段 4（回归/文档/发布评估）**：列明全量 pytest、validator、Unity Play 回归、性能记录、`docs/images/museum-interior-*.png`、文档同步与是否达到 v0.8 发布条件；验收为证据齐全且可回退。

## 五、回退与排错

- 分支回退：阶段未合并前可直接 `git checkout main` 或 `git reset --hard <上一提交>`（仅本地未推分支）；合并后按提交粒度的 `git revert` 处理。
- 场景回退：菜单 ⑦b 移除 `_VR_InteriorMood`；必要时从基线提交恢复 `UnityVR/Assets/Scenes/SampleScene.unity`。
- Unity 编辑器阻塞：先看进程是否卡在 `Hold on (busy...)`；若只是 `PXR SDK Setting` 窗口，主线程响应时可用窗口关闭消息关闭（当前 PXR 插件 `ignoreSDKSetting=0` 会在域重载时再弹）；若主线程已卡死不要硬等，记录后切换纯脚本/文档阶段。
- 校验命令：
  - `D:\Program\Python\Python313\python.exe docs\validate_museum_interior.py`
  - `backend\.venv\Scripts\python.exe -m pytest -q`
  - 全量布局/语音校验：`docs\validate_extended_layout.py`、`docs\build_preview_data.py`（如未改网页数据可只跑回归确认）。