# backend/content · 展厅内容清单

`exhibits.json` 是展厅的唯一内容来源（展品 + 展板 + 展厅信息），后端 `app/exhibits.py` 读取并校验后
通过 `GET /exhibits`、`GET /exhibits/version`、`GET /panels`、`GET /assets/{path}` 提供。
改这个文件（`version` +1）即可换展，不需要重新打包客户端。

`exhibit_batches.json` 是**按需加载批次/分区配置**（`GET /exhibits/batches` 使用，T20 新增）：
按展区分组（宁波展线 19 件 → 3 批 7/7/5；圆明园兽首专题区 12 件 → 2 批 7/5），组内按入口 `(-0.65, -55)` 到展品 `position` 的水平距离升序（当前 31 件 → 5 批 7/7/5/7/5，`batch-1`…`batch-5`，`zone` 与 `load_group` = 1..5），
与 T19 客户端初始分批一致；为独立文件，**不修改 `exhibits.json` 的字段与 `version`**（2026-12-29 起为 9；该文件仍按旧 31 件布局保留兼容，客户端按当前展厅/分组仅加载 5 件并使用本地 `batchSize=3` 分批）。
改展品位置/增删展品时需同步更新本文件（必须覆盖全部展品、不重复、每批 ≤ `batch_size`），否则接口返回 `500 BATCHES_INVALID`；缺文件返回 `503 BATCHES_MISSING`。

`exhibition_halls.json` 是**两展厅目录**（`GET /halls`、`GET /halls/{hall_id}`、`GET/POST /halls/{hall_id}/group` 使用，2026-12-29 两展厅重构，`schema_version=2 / version=2`）：
把 31 件主展品中的 20 件重构为 **第一展厅 · 镇馆之宝**（`hall_treasure`，5 件，`supports_disassembly=true, supports_voice=true`，无分组，绑定数字热点 **2** 一层大厅）与 **第二展厅 · 主题轮展**（`hall_thematic`，15 件分 3 组 × 5 件，`supports_disassembly=false, supports_voice=true`，绑定数字热点 **8** 北侧大厅）：
`group_celadon` 千峰翠色 · 越窑青瓷（`scene_style=celadon`，默认组）、`group_zodiac` 海晏堂 · 圆明园兽首（`palace`）、`group_craft` 匠人手作 · 竹木陶（`craft`）。
每厅含主题、年代与 `era_rank`、装饰配色（`color/ambient/fog/floor_color`）、故事线 `storyline`、导览短句 `intro`、代表文物 `highlights`、展品清单 `exhibit_ids`、入口 `entry`、水平边界 `bounds`、数字绑定 `scene_number/scene_name`、能力位 `supports_disassembly/supports_voice`、分组 `groups[]`（各自主题/配色/场景风格/5 件展品/意图词）与 `default_group`。其余 11 件主展品保留在 `exhibits.json` 但不属于两厅，由 `/halls` 的 `unassigned_exhibit_ids` 列出。
第二展厅的当前展出组由后端控制：`GET /halls/{hall_id}/group` 供客户端轻量轮询，`POST /halls/{hall_id}/group`（`group_id` 或 `action=next/prev`）切换并持久化到 `backend/data/hall_state.json`（运行时文件，不进仓库）。`backend/app/halls.py` 校验：`scene_number` 唯一、展品存在且两厅不重复、highlights 在厅内、entry 在 bounds 内、组展品合并顺序等于 `exhibit_ids` 且不重复、`default_group` 有效、`scene_style` 为小写标识符。
改展厅名称/主题/故事线/配色/分组/入口/边界后需同步更新本文件并在 Unity 重新执行 `Tools/宁波博物馆/⑧ 固化展厅为静态资源`（刷新 `_Halls` 静态展厅与 `Assets/Materials/Halls` 材质）；缺文件 503 `HALLS_MISSING`，非法 500 `HALLS_INVALID`，分组状态写失败 500 `HALL_STATE_WRITE_FAILED`。

`exhibition_presets.json` 是**换展预设**（`GET /exhibitions/presets`、`POST /exhibitions/switch` 使用）：
后台切换展览的模型时不用改 `exhibits.json`，调用接口即可让 `/exhibits` 只返回激活集合（有效版本号 = `exhibits.json` 的 `version` + 换展修订号 `revision`）。
当前状态持久化在 `backend/data/active_exhibition.json`（运行时文件，不进仓库；删除即恢复默认 `all`）。

## 当前内容（2026-12-29 更新，version 9，两展厅重构）

- **两展厅（见上 `exhibition_halls.json`）**：第一展厅 `hall_treasure` 5 件（鸡头壶 / 银塔 / 万工轿 / 银殿 / 卧鹿杯，支持语音播报 + 动画拆解）；第二展厅 `hall_thematic` 3 组 × 5 件（青瓷组 / 兽首组 / 匠作组，无拆解，后端切换分组时同步更换该组场景）。`exhibits.json` `version` 8 → **9**，20 件的 `transform` 重新摆位（见下表），副标题同步更新。
- `exhibits`：共 **31 件** = 19 件宁波博物馆展品（`id` 与 `assets/models/<id>/` 目录名一致）+ 12 件圆明园十二兽首转换版（`zodiac_rat`…`zodiac_pig`，见 `assets/models/yuanmingyuan_zodiac/README.md`）；其中 20 件进入两厅展出，11 件（`bronze_yue_rowing`、`bronze_mirror_chariot`、`celadon_pillow`、`changsha_ewer`、`zodiac_dragon/snake/goat/monkey/rooster/dog/pig`）保留在清单中但不在两厅展出（`GET /halls` 的 `unassigned_exhibit_ids`）。
  `model` 指向 `<id>/<id>.glb`，`cover` 指向该件的正面渲染图
  （`bronze_yue_rowing` 用 `bronze_yue_full.png`、`silver_pagoda` 用 `silver_pagoda_full.png`，其余为 `<id>_front.png`）。
- `panels`：12 块展板（T15 文案部分已按 19 件展品重写；展板贴图已生成（`UnityVR/Assets/Textures/Panels/`，脚本 `tools/generate_panel_textures.py`），Unity 场景布置脚本 `PanelBoardSetup.cs` 已就绪待菜单执行，版式 1.8 m × 1.2 m，每块正文 40–120 字）——
  `p01-intro` 展厅导览（入口西侧）、`p02-bronze` 青铜器、`p03-celadon-jar` 西晋越窑堆塑罐与鸡头壶、`p04-celadon-tea` 唐五代越窑茶器、`p05-celadon-pillow` 绞胎灵芝纹伏兽脉枕、`p06-changsha` 长沙窑执壶、`p07-silver` 南宋银器、`p08-hemudu` 河姆渡木屐与鹰形陶豆、`p09-sedan` 万工轿、`p10-bamboo` 明清竹刻、`p11-visit` 参观与交互指引、`p12-credits` 素材来源与致谢；
  展板分布在大厅落位区四周（南入口 3 块、西侧 4 块、东侧 3 块、北侧 2 块），`exhibit_id` 关联到对应展品或为 `null`（p01 / p11 / p12），无悬空引用。
- `exhibition_presets.json`：7 个预设 —— `all`（全部 31 件）、`focus`（重点 6 件）、`bronze`（2）、`celadon`（8）、`silver`（2）、`folk`（7）、`zodiac`（圆明园十二兽首 12 件）。
- `exhibit_batches.json`（T20，v8 更新）：按展区分组的 5 个加载批次（宁波展线 7/7/5 + 兽首专题区 7/5）——
  `batch-1` zone 1（入口前区，离入口最近的 7 件：木屐、脉枕、铜钺、堆塑罐、鹰形陶豆、竹弥勒、秘色瓷碗）、
  `batch-2` zone 2（中区 7 件：铜镜、鸡头壶、盘松杯、双鹤纹壶、银殿、荷叶盏托、卧鹿杯）、
  `batch-3` zone 3（7 件：万工轿、长沙窑执壶、银塔、海棠杯、竹笔筒 + 圆明园兽首·虎、兔）；`batch-4` zone 4（7 件：兽首·牛/龙/鼠/蛇/猴/鸡/羊）；`batch-5` zone 5（3 件：兽首·狗/马/猪）；`GET /exhibits/batches` 按当前激活展品过滤（空批次省略），支持 `?zone=1..5`。

## 关于 transform（2026-12-29 两展厅摆位，version 9）

`exhibits[].transform` 是 Unity 场景 `SampleScene` 实测确定的值（展台由 `ExhibitManager` 自动生成，高 0.85 m）：

- 地面高度：南侧一层大厅 `_VR_InteriorFloor` 顶面约 `y = -0.65`（清单统一写 `y = -0.7`，客户端按落点贴地）；第二展厅位于北侧大厅 x∈[-34,4]、z∈[26.8,60]，地面同为约 `y = -0.65`（清单 `y = -0.7`）。
- **第一展厅 · 镇馆之宝（hall_treasure，数字 2，入口 (-0.65, -0.64, -55) 朝北）**：5 件沿东西向微弧排开，朝向 `rotation = [0,180,0]` 面向入口，`sedan_chair` 取 `[0,-20,0]`：

| 展品 | 位置 (x, y, z) | 缩放 |
| --- | --- | --- |
| `celadon_chicken_ewer` 鸡头壶 | (-9.5, -0.7, -40.5) | 2.4 |
| `silver_pagoda` 银塔 | (-4.75, -0.7, -43) | 1.8 |
| `sedan_chair` 万工轿 | (0, -0.7, -44) | 0.42 |
| `silver_palace` 银殿 | (4.75, -0.7, -43) | 1.6 |
| `bamboo_deer_cup` 卧鹿杯 | (9.5, -0.7, -40.5) | 4.0 |

- **第二展厅 · 主题轮展（hall_thematic，数字 8，入口 (-20, -0.64, 30) 朝北）**：3 组 × 5 件共用同一展区，组切换时替换这 5 件并切换场景陈设；同一组内 5 件沿 x = -28 / -24 / -20 / -16 / -12、z = 42 一字排开，朝向 `rotation = [0,180,0]`：

| 分组（主题 / scene_style） | 5 件展品（自西向东） |
| --- | --- |
| `group_celadon` 千峰翠色 · 越窑青瓷（celadon） | `celadon_stack_jar`(1.5)、`celadon_lotus_cup_saucer`(3.0)、`celadon_begonia_cup`(3.5)、`celadon_mise_bowl`(3.0)、`celadon_crane_ewer`(2.4) |
| `group_zodiac` 海晏堂 · 圆明园兽首（palace） | `zodiac_rat`、`zodiac_ox`、`zodiac_tiger`、`zodiac_rabbit`、`zodiac_horse`（各 1.7） |
| `group_craft` 匠人手作 · 竹木陶（craft） | `wood_clog`(2.0)、`pottery_eagle_dou`(2.0)、`bamboo_maitreya`(3.0)、`bamboo_pine_cup`(3.0)、`bamboo_brushpot`(3.5) |

- 括号内为清单 `scale`；单位米，Unity 世界坐标；展台半径由 `ExhibitManager` 按模型占地自适应。旧的 5 条展线吊牌与圆明园专题区布局已取消（`ExhibitSignage` 改为每厅/每组一块目录牌）。
- **11 件未分配展品**的 `transform` 保留旧值不影响两厅；如后续增补展厅，请同步更新 `exhibition_halls.json` 并在 Unity 重新固化静态展厅。

- `screens.json`（2026-12-19，参考《电子屏.md》）：电子屏只读配置（`GET /screens`），独立于展品清单与换展；当前 7 块占位屏（大厅主屏、青瓷过程屏、明州港背景屏、瓦爿墙拆解屏、天一阁壁龛屏、十里红妆氛围屏、公共同步屏），默认静音+字幕、不自动播放、最多 1 路 `live_sync`、最多 8 块；缺文件 503 `SCREENS_MISSING`，非法 500 `SCREENS_INVALID`；`media`/`poster` 暂为 null，接入预渲染视频后填写。
