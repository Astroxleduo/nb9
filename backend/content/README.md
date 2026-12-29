# backend/content · 展厅内容清单

`exhibits.json` 是展厅的唯一内容来源（展品 + 展板 + 展厅信息），后端 `app/exhibits.py` 读取并校验后
通过 `GET /exhibits`、`GET /exhibits/version`、`GET /panels`、`GET /assets/{path}` 提供。
改这个文件（`version` +1）即可换展，不需要重新打包客户端。

`exhibit_batches.json` 是**按需加载批次/分区配置**（`GET /exhibits/batches` 使用，T20 新增）：
按展区分组（宁波展线 20 件 → 3 批 7/7/6；圆明园兽首专题区 12 件 → 2 批 7/5），组内按入口 `(-0.65, -55)` 到展品 `position` 的水平距离升序（当前 32 件 → 5 批 7/7/6/7/5，`batch-1`…`batch-5`，`zone` 与 `load_group` = 1..5），
与 T19 客户端初始分批一致；为独立文件，**不修改 `exhibits.json` 的字段与 `version`**（当前为 8）。
改展品位置/增删展品时需同步更新本文件（必须覆盖全部展品、不重复、每批 ≤ `batch_size`），否则接口返回 `500 BATCHES_INVALID`；缺文件返回 `503 BATCHES_MISSING`。

`exhibition_halls.json` 是**多展厅目录**（`GET /halls`、`GET /halls/{hall_id}` 使用，2026-12-22）：
把 32 件展品划分为 5 个独立主题展厅（河姆渡·民俗厅 / 越窑青瓷厅 / 青铜银器厅 / 明清竹刻厅 / 圆明园兽首厅），每厅含主题、年代与 `era_rank`（越小越早）、装饰配色（`color/ambient/fog/floor_color`）、故事线 `storyline`、导览短句 `intro`、代表文物 `highlights`、展品清单 `exhibit_ids`、入口 `entry`、水平边界 `bounds`、语义意图词 `intents[]`。Unity 客户端按当前展厅只加载该厅展品，走到边界或由 AI `switch_hall` 切换时自动定位并加载；`backend/app/halls.py` 校验展品全部归属且不重复、entry 在 bounds 内、highlights 在厅内；与 `exhibits.json` 的 `version` 无关，但增删/改摆位展品或修改展厅名称/主题/故事线/配色/入口时需同步更新本文件，并在 Unity 重新执行 `Tools/宁波博物馆/⑧ 固化展厅为静态资源`（把 `_Halls` 静态展厅与 `Assets/Materials/Halls` 材质刷新进场景）（缺文件 503 `HALLS_MISSING`，非法 500 `HALLS_INVALID`）。

`exhibition_presets.json` 是**换展预设**（`GET /exhibitions/presets`、`POST /exhibitions/switch` 使用）：
后台切换展览的模型时不用改 `exhibits.json`，调用接口即可让 `/exhibits` 只返回激活集合（有效版本号 = `exhibits.json` 的 `version` + 换展修订号 `revision`）。
当前状态持久化在 `backend/data/active_exhibition.json`（运行时文件，不进仓库；删除即恢复默认 `all`）。

## 当前内容（2026-12-18 更新，version 8）

- `exhibits`：共 **32 件** = 20 件宁波博物馆展品（`id` 与 `assets/models/<id>/` 或 `assets/models/modeling_2026/<id>/` 目录名一致）+ 12 件圆明园十二兽首转换版（`zodiac_rat`…`zodiac_pig`，见 `assets/models/yuanmingyuan_zodiac/README.md`）；
  `model` 指向 `<id>/<id>.glb`，`cover` 指向该件的正面渲染图
  （`bronze_yue_rowing` 用 `bronze_yue_full.png`、`silver_pagoda` 用 `silver_pagoda_full.png`，其余为 `<id>_front.png`）。
- `panels`：12 块展板（T15 文案部分已按 19 件展品重写；展板贴图已生成（`UnityVR/Assets/Textures/Panels/`，脚本 `tools/generate_panel_textures.py`），Unity 场景布置脚本 `PanelBoardSetup.cs` 已就绪待菜单执行，版式 1.8 m × 1.2 m，每块正文 40–120 字）——
  `p01-intro` 展厅导览（入口西侧）、`p02-bronze` 青铜器、`p03-celadon-jar` 西晋越窑堆塑罐与鸡头壶、`p04-celadon-tea` 唐五代越窑茶器、`p05-celadon-pillow` 绞胎灵芝纹伏兽脉枕、`p06-changsha` 长沙窑执壶、`p07-silver` 南宋银器、`p08-hemudu` 河姆渡木屐与鹰形陶豆、`p09-sedan` 万工轿、`p10-bamboo` 明清竹刻、`p11-visit` 参观与交互指引、`p12-credits` 素材来源与致谢；
  展板分布在大厅落位区四周（南入口 3 块、西侧 4 块、东侧 3 块、北侧 2 块），`exhibit_id` 关联到对应展品或为 `null`（p01 / p11 / p12），无悬空引用。
- `exhibition_presets.json`：7 个预设 —— `all`（全部 32 件）、`focus`（重点 6 件）、`bronze`（2）、`celadon`（8）、`silver`（2）、`folk`（8）、`zodiac`（圆明园十二兽首 12 件）。
- `exhibit_batches.json`（T20，v8 更新）：按展区分组的 5 个加载批次（宁波展线 7/7/6 + 兽首专题区 7/5）——
  `batch-1` zone 1（入口前区，离入口最近的 7 件：木屐、脉枕、铜钺、堆塑罐、鹰形陶豆、竹弥勒、秘色瓷碗）、
  `batch-2` zone 2（中区 7 件：铜镜、鸡头壶、盘松杯、双鹤纹壶、银殿、荷叶盏托、卧鹿杯）、
  `batch-3` zone 3（7 件：万工轿、长沙窑执壶、银塔、海棠杯、竹笔筒 + 圆明园兽首·虎、兔）；`batch-4` zone 4（7 件：兽首·牛/龙/鼠/蛇/猴/鸡/羊）；`batch-5` zone 5（3 件：兽首·狗/马/猪）；`GET /exhibits/batches` 按当前激活展品过滤（空批次省略），支持 `?zone=1..5`。

## 关于 transform（2026-12-16 实测落位，version 6 起为五条展线）

`exhibits[].transform` 是 Unity 场景 `SampleScene` 一层大厅实测确定的值（展台由 `ExhibitManager` 自动生成，高 0.85 m）：

- 地面高度：`_VR_InteriorFloor` 顶面 `y = -0.7`，`position.y` 统一为 `-0.7`（展台落地点，模型底面对齐展台顶面 `y = 0.15`）。
- 站位：大厅南半区空旷地面，**5 条展线 × 4 排** —— 列 `x ∈ {-11, -5.5, 0, 5.5, 11}`，排 `z ∈ {-47, -41.5, -36, -30.5}`，留空 `(0, -36)` 作 03 与 04 展线之间的横向通道。
  南侧入口 / 「一层大厅」热点（z≈-55）朝北看即可看到五条展线；入口左侧立导览牌，每列前排上方挂展线吊牌（展线名与说明由客户端 `ExhibitSignage.Lanes` 按 x 列映射）。
- 朝向：`rotation = [0, 180, 0]`（正面转向入口）；`sedan_chair` 用 `[0, -20, 0]` 取 3/4 视角。
- 缩放（按件放大/缩小展示，不改模型文件、不减面；运行时客户端还会按 `minDisplayExtent = 0.62` 对过小的模型再放大，上限 `maxDisplayBoost = 1.8`）：

| 展线 | 主题 | 第 1 排（z=-47） | 第 2 排（z=-41.5） | 第 3 排（z=-36） | 第 4 排（z=-30.5） |
| --- | --- | --- | --- | --- | --- |
| 01（x=-11） | 越窑青瓷 · 西晋至唐 | `celadon_stack_jar` (1.5) | `celadon_chicken_ewer` (2.4) | `celadon_lotus_cup_saucer` (3.0) | `celadon_begonia_cup` (3.5) |
| 02（x=-5.5） | 唐五代 · 越窑与长沙窑 | `celadon_pillow` (3.0) | `celadon_mise_bowl` (3.0) | `celadon_crane_ewer` (2.4) | `changsha_ewer` (2.0) |
| 03（x=0） | 河姆渡文化 · 万工轿 | `wood_clog` (2.0) | `pottery_eagle_dou` (2.0) | `qiangong_bed` (0.42，位于 x=1.55 侧摆保留中轴通道) | `sedan_chair` (0.42) |
| 04（x=5.5） | 青铜器 · 南宋银器 | `bronze_yue_rowing` (4.0) | `bronze_mirror_chariot` (2.4) | `silver_palace` (1.6) | `silver_pagoda` (1.8) |
| 05（x=11） | 明清竹刻 | `bamboo_maitreya` (3.0) | `bamboo_pine_cup` (3.0) | `bamboo_deer_cup` (4.0) | `bamboo_brushpot` (3.5) |

- 括号内为清单 `scale`；单位米，Unity 世界坐标；展台半径由 `ExhibitManager` 按模型占地自适应。
- 改列位 / 新增展品时请保持 `x` 落在五条展线的列坐标附近（容差约 1.4 m），否则该展品不会被归入任何展线吊牌。


## 圆明园十二兽首专题区落位（2026-12-18，version 8）

- 独立专题区位于宁波展线北侧（`z = -24.2` / `-18.8` 两排，排距 5.4 m），6 列 `x = -11 / -6.6 / -2.2 / 2.2 / 6.6 / 11`（相邻 4.4 m，通行净宽 ≥3.6 m），地面 `y = -0.7`，`rotation = [0,180,0]` 面向入口，`scale = 1.7`（展示高度约 0.75 m）。
- 序号顺序为十二生肖（子鼠→亥猪）：第一排 鼠/牛/虎/兔/龙/蛇，第二排 马/羊/猴/鸡/狗/猪。
- 与 20 件宁波展品、12 块展板实测最小水平间距：展品间 **4.40 m**（兽首相邻），展品—展板 **2.50 m**（堆塑罐↔p02），无重叠。
- 批次按展区成组：`batch-1..3` 宁波展线（7/7/6），`batch-4..5` 兽首专题区（7/5）；组内按入口 `(-0.65,-55)` 距离升序，同一展区不再跨批混装。
- **Play 实机验证未做**（Unity 编辑器由用户占用，本轮不接管桌面）：模型朝向/是否悬空/是否穿墙需现场确认一次。

- `screens.json`（2026-12-19，参考《电子屏.md》）：电子屏只读配置（`GET /screens`），独立于展品清单与换展；当前 7 块占位屏（大厅主屏、青瓷过程屏、明州港背景屏、瓦爿墙拆解屏、天一阁壁龛屏、十里红妆氛围屏、公共同步屏），默认静音+字幕、不自动播放、最多 1 路 `live_sync`、最多 8 块；缺文件 503 `SCREENS_MISSING`，非法 500 `SCREENS_INVALID`；`media`/`poster` 暂为 null，接入预渲染视频后填写。
