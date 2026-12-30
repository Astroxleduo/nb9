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

`dynamic_halls.json` 是**动态展厅配置**（`GET/POST /dynamic-halls`、`GET/PUT/DELETE /dynamic-halls/{hall_id}`、`PATCH /dynamic-halls/{hall_id}/layout/{exhibit_id}` 使用，2026-12-29 P0–P2）：
在默认五个常设展厅之外，后台可自由组合展品、展台（`static` 静态常驻 / `dynamic` 动态对象池，单件可覆盖厅级默认值）、摆位（局部坐标 `layout[].position/rotation_y/scale`）、单展位配音（`voiceover_id`，空=跟随展品默认，非空=覆盖为指定音频导览）、主题配色、音乐与故事文字（厅级 `story_title/storyline/intro/question/next_hint` + 每件展品 `story_title/story`）生成不同主题展厅。当前含 2 个示例：`dyn_celadon_silver`「青瓷与银作·对话厅」（4 件、2 静态 + 2 动态展台）与 `dyn_prehistoric`「史前文明」（5 件：河姆渡文化木屐/鹰形陶豆/羽人竞渡纹铜钺/神人马车画像铜镜/青瓷堆塑罐，首件动态主展台、其余静态展台；由后台 `GET /admin/dynamic-halls` 勾选展品一键生成并可按单展位更换模型/配音/模式）；单厅展品上限 12、总厅数上限 8；禁止使用默认五厅 id，默认五厅配置不受影响。缺文件 503 `DYNAMIC_HALLS_MISSING`，非法/未知展品或配音 500 `DYNAMIC_HALLS_INVALID`；写接口校验失败 422，未见展位 404 `DYNAMIC_BOOTH_NOT_FOUND`，可设 `NB9_DYNAMIC_HALLS_TOKEN` 启用 `X-NB9-Admin-Token` 管理令牌。展厅口播稿由 `GET /dynamic-halls/{hall_id}/narration` 按当前厅配置实时整理（`?format=text` 可导出纯文本），不落盘、不修改 `docs/audio-scripts.json` 与本文件；`POST /dynamic-halls/ai-draft` 提供 AI 辅助策展草案（DeepSeek 可用时生成，否则回退本地智能策展），只读不写本文件、不改版本。`GET /dynamic-halls/export` 导出含完整 `content` 的 JSON 信封，`POST /dynamic-halls/import` 支持 `mode=merge`（同 id 覆盖、保留其它厅）或 `mode=replace`（全量替换）导入导出文件或本文件原始结构，校验失败 422 `DYNAMIC_HALL_IMPORT_INVALID` 且不改旧文件，相同内容幂等不改版本；`GET /dynamic-halls/admin-status` 返回 `{auth_required, authorized, token_present}` 供后台显示当前写权限状态（不泄露令牌）；后台顶部提供「导出 JSON / 导入 JSON / 令牌」按钮用于跨电脑同步与令牌管理。

`dynamic_hall_templates.json` 是**动态展厅主题模板**（`GET /dynamic-halls/templates` 使用，2026-12-29 P3）：`schema_version=1`，预置 5 套主题模板 `prehistoric`「史前文明」、`ningbo_life`「宁波人的一生」、`celadon_silver`「青瓷与银作·对话厅」、`bamboo_ink`「竹上文心」、`zodiac`「圆明园十二兽首」，每套含 `name/subtitle/palette/music/exhibit_ids/featured_id/story_title/theme/storyline/intro/question/next_hint`；后台点击模板可自动勾选展品并带入主题与故事（仍可自由增删修改），再一键生成或复制新厅；`POST /dynamic-halls/batch` 可按模板批量补全展厅（已存在同名/同 id 默认跳过，`overwrite=true` 可覆盖，受总厅数上限约束，单次写入版本只递增 1 次）。模板引用展品必须存在于 `exhibits.json` 主清单；文件缺失 503 `DYNAMIC_HALL_TEMPLATES_MISSING`，非法 500 `DYNAMIC_HALL_TEMPLATES_INVALID`。

`exhibition_presets.json` 是**换展预设**（`GET /exhibitions/presets`、`POST /exhibitions/switch` 使用；共 14 套 = 原 10 套主展预设 + 4 套特别展主题预设；特别展预设通过 `extended_ids` 过滤活跃扩展资产且 `keep_main=true` 保持主展厅不变）：
后台切换展览的模型时不用改 `exhibits.json`，调用接口即可让 `/exhibits` 只返回激活集合（有效版本号 = `exhibits.json` 的 `version` + 换展修订号 `revision`）。
当前状态持久化在 `backend/data/active_exhibition.json`（运行时文件，不进仓库；删除即恢复默认 `all`）。

## 当前内容（2026-12-18 更新，version 8）

- `exhibits`：共 **32 件** = 20 件宁波博物馆展品（`id` 与 `assets/models/<id>/` 或 `assets/models/modeling_2026/<id>/` 目录名一致）+ 12 件圆明园十二兽首转换版（`zodiac_rat`…`zodiac_pig`，见 `assets/models/yuanmingyuan_zodiac/README.md`）；
  `model` 指向 `<id>/<id>.glb`，`cover` 指向该件的正面渲染图
  （`bronze_yue_rowing` 用 `bronze_yue_full.png`、`silver_pagoda` 用 `silver_pagoda_full.png`，其余为 `<id>_front.png`）。
- `panels`：12 块展板（T15 文案部分已按 19 件展品重写；展板贴图已生成（`UnityVR/Assets/Textures/Panels/`，脚本 `tools/generate_panel_textures.py`），Unity 场景布置脚本 `PanelBoardSetup.cs` 已就绪待菜单执行，版式 1.8 m × 1.2 m，每块正文 40–120 字）——
  `p01-intro` 展厅导览（入口西侧）、`p02-bronze` 青铜器、`p03-celadon-jar` 西晋越窑堆塑罐与鸡头壶、`p04-celadon-tea` 唐五代越窑茶器、`p05-celadon-pillow` 绞胎灵芝纹伏兽脉枕、`p06-changsha` 长沙窑执壶、`p07-silver` 南宋银器、`p08-hemudu` 河姆渡木屐与鹰形陶豆、`p09-sedan` 万工轿、`p10-bamboo` 明清竹刻、`p11-visit` 参观与交互指引、`p12-credits` 素材来源与致谢；
  展板分布在大厅落位区四周（南入口 3 块、西侧 4 块、东侧 3 块、北侧 2 块），`exhibit_id` 关联到对应展品或为 `null`（p01 / p11 / p12），无悬空引用。
- `exhibition_presets.json`：14 个预设 —— 前 10 套同上（`all/focus/bronze/celadon/silver/folk/zodiac/tea_celadon/timeline/craft`）；新增 `special_glass`（罗马玻璃 32）、`special_ceramic_bronze`（陶瓷青铜 9）、`special_world_craft`（世界工艺 15）、`special_sculpture_faith`（雕塑信仰 15），后 4 套 `keep_main=true` 仅切换特别展区。
- `extended_index.json`：活跃 71 件（open_license 14 + stage_g 49 + task15_open_license 8）；课程早期机械/器物 6 件（E61 咖啡机×2、落地摆钟、行星齿轮整机/剖切、旧版荷叶茶盏）已移入 `archived` 归档区，不进入 Unity 展线与自由换展。
- `exhibit_batches.json`（T20，v8 更新）：按展区分组的 5 个加载批次（宁波展线 7/7/6 + 兽首专题区 7/5）——
  `batch-1` zone 1（入口前区，离入口最近的 7 件：木屐、脉枕、铜钺、堆塑罐、鹰形陶豆、竹弥勒、秘色瓷碗）、
  `batch-2` zone 2（中区 7 件：铜镜、鸡头壶、盘松杯、双鹤纹壶、银殿、荷叶盏托、卧鹿杯）、
  `batch-3` zone 3（7 件：万工轿、长沙窑执壶、银塔、海棠杯、竹笔筒 + 圆明园兽首·虎、兔）；`batch-4` zone 4（7 件：兽首·牛/龙/鼠/蛇/猴/鸡/羊）；`batch-5` zone 5（3 件：兽首·狗/马/猪）；`GET /exhibits/batches` 按当前激活展品过滤（空批次省略），支持 `?zone=1..5`。

## 关于 transform（2026-12-29 多展厅双侧展陈重排）

`exhibits[].transform` 是 Unity 场景 `SampleScene` 多展厅隔断生效后的实测落位（展台由 `ExhibitManager` 自动生成）：

- 地面高度：`_VR_InteriorFloor` 顶面 `y = -0.7`，`position.y` 统一为 `-0.7`（展台落地点，模型底面对齐展台顶面 `y = 0.15`）。
- 朝向统一 `rotation = [0, 180, 0]`（正面转向入口）；四个南侧窄厅采用"左右侧列 + 中央通道"，不再沿中轴排成一列堵住入口视线。
- 名牌与故事线牌：窄厅（河姆渡/青铜/竹刻）贴左右侧墙布置在入口内 4.6m 处（`z ≈ -45.4`，分别面向厅内）；青瓷厅较宽，沿侧墙退到入口内 8.5m（`z ≈ -41.5`）使入口视野完整不裁切；兽首厅对称放在两排展品之间的通廊两侧（`x = ±4.4 / z = -19.0`，面向入口）。入口旧吊牌、旧五展线吊牌与总导览牌不再生成，入口只保留隔断门楣导视。
- 旧开放大厅主题分区（port/tianyi/reddowry/rooftop）的展台、玻璃柜、长凳、花槽在隔断模式下停用，仅保留入口建筑区（并隐藏堵住河姆渡南门的旧屏风）。

| 展厅 | 中心 x | 列 x | 排 z | 展品摆位 |
| --- | --- | --- | --- | --- |
| 河姆渡·民俗厅 | 0 | `-1.55 / +1.55` | `-43.0 / -34.0` | 前排 `wood_clog`、`pottery_eagle_dou`；后排 `qiangong_bed`、`sedan_chair` |
| 越窑青瓷厅 | -8.875 | `-10.42 / -7.33` | `-44.5 / -39.5 / -34.5 / -29.5` | 左列 `celadon_stack_jar`、`celadon_chicken_ewer`、`celadon_lotus_cup_saucer`、`celadon_begonia_cup`；右列 `celadon_pillow`、`celadon_mise_bowl`、`celadon_crane_ewer`、`changsha_ewer` |
| 青铜银器厅 | 5.5 | `3.95 / 7.05` | `-43.0 / -34.0` | 前排 `bronze_yue_rowing`、`bronze_mirror_chariot`；后排 `silver_palace`、`silver_pagoda` |
| 明清竹刻厅 | 11 | `9.45 / 12.55` | `-43.0 / -34.0` | 前排 `bamboo_maitreya`、`bamboo_pine_cup`；后排 `bamboo_deer_cup`、`bamboo_brushpot` |
| 圆明园兽首厅 | 0 | `-11 / -6.6 / -2.2 / 2.2 / 6.6 / 11` | `-21.8 / -16.4` | 6 列 × 2 排，第一排 鼠/牛/虎/兔/龙/蛇，第二排 马/羊/猴/鸡/狗/猪 |

- 括号内的 `scale` 仍沿用原清单（按件放大/缩小展示，不改模型文件、不减面；运行时客户端还会按 `minDisplayExtent = 0.62` 对过小的模型再放大，上限 `maxDisplayBoost = 1.8`）。
- 窄厅列间中心距 3.09–3.10 m（中间留出约 2 m 净通道），展品中心距侧墙 ≥ 1.09 m；兽首厅最小中心距 4.40 m，入口到第一排 4.8 m，北墙留 1.6 m 以上净距。
- 批次仍按展区成组：`batch-1..3` 宁波展线（7/7/6），`batch-4..5` 兽首专题区（7/5）；组内按入口 `(-0.65,-55)` 距离升序。Unity 客户端按当前展厅过滤后一次性加载本厅全部展品（不再厅内拆 3+1 批）。
- 修改 `exhibits.json` 摆位后，需同步重新生成 `docs/exhibit-preview-data.js` 并在 Unity 中重新执行 `Tools/宁波博物馆/⑧ 固化展厅为静态资源` / `⑨ 固化展厅隔断与门洞`。

- `screens.json`（2026-12-19，参考《电子屏.md》）：电子屏只读配置（`GET /screens`），独立于展品清单与换展；当前 7 块占位屏（大厅主屏、青瓷过程屏、明州港背景屏、瓦爿墙拆解屏、天一阁壁龛屏、十里红妆氛围屏、公共同步屏），默认静音+字幕、不自动播放、最多 1 路 `live_sync`、最多 8 块；缺文件 503 `SCREENS_MISSING`，非法 500 `SCREENS_INVALID`；`media`/`poster` 暂为 null，接入预渲染视频后填写。
