# backend/content · 展厅内容清单

`exhibits.json` 是展厅的唯一内容来源（展品 + 展板 + 展厅信息），后端 `app/exhibits.py` 读取并校验后
通过 `GET /exhibits`、`GET /exhibits/version`、`GET /panels`、`GET /assets/{path}` 提供。
改这个文件（`version` +1）即可换展，不需要重新打包客户端。

`exhibition_presets.json` 是**换展预设**（`GET /exhibitions/presets`、`POST /exhibitions/switch` 使用）：
后台切换展览的模型时不用改 `exhibits.json`，调用接口即可让 `/exhibits` 只返回激活集合（有效版本号 = `exhibits.json` 的 `version` + 换展修订号 `revision`）。
当前状态持久化在 `backend/data/active_exhibition.json`（运行时文件，不进仓库；删除即恢复默认 `all`）。

## 当前内容（2026-12-16 更新，version 4）

- `exhibits`：19 件宁波博物馆展品（`id` 与 `assets/models/<id>/` 目录名一致），
  `model` 指向 `<id>/<id>.glb`，`cover` 指向该件的正面渲染图
  （`bronze_yue_rowing` 用 `bronze_yue_full.png`、`silver_pagoda` 用 `silver_pagoda_full.png`，其余为 `<id>_front.png`）。
- `panels`：仍为早期 4 件展品（摆钟 / 行星齿轮 / 咖啡机）时期的 12 块展板文案，
  `p02-clock` / `p03-gearbox` / `p04-espresso` / `p05-cutaway` 的 `exhibit_id` 原本指向已不在 `exhibits` 里的旧展品，
  version 3 起已置为 `null`（正文文案待 T15 平面展板统一重做）。
- `exhibition_presets.json`：6 个预设 —— `all`（全部 19 件）、`focus`（重点 6 件）、`bronze`（2）、`celadon`（8）、`silver`（2）、`folk`（7）。

## 关于 transform（2026-12-16 实测落位，version 4）

`exhibits[].transform` 是 Unity 场景 `SampleScene` 一层大厅实测确定的值（展台由 `ExhibitManager` 自动生成，高 0.85 m）：

- 地面高度：`_VR_InteriorFloor` 顶面 `y = -0.7`，`position.y` 统一为 `-0.7`（展台落地点，模型底面对齐展台顶面 `y = 0.15`）。
- 站位：大厅南半区空旷地面，5 列 × 4 行网格 —— 列 `x ∈ {-10, -5, 0, 5, 10}`，行 `z ∈ {-48, -42, -36, -30}`，留空 `(10, -30)`。
  南侧入口 / 「一层大厅」热点（z≈-55）朝北看即可看到全部 19 件。
- 朝向：`rotation = [0, 180, 0]`（正面转向入口，铭牌 TextMesh 面向 -Z 可正读）；`sedan_chair` 用 `[0, -20, 0]` 取 3/4 视角。
- 缩放（按件放大/缩小展示，不改模型文件、不减面）：

| 行 | 展品（id：x, z, scale） |
| --- | --- |
| A（z=-48） | `bronze_yue_rowing` (-10, 4.0)、`bronze_mirror_chariot` (-5, 2.4)、`celadon_stack_jar` (0, 1.5)、`celadon_chicken_ewer` (5, 2.4)、`silver_palace` (10, 1.6) |
| B（z=-42） | `celadon_lotus_cup_saucer` (-10, 3.0)、`celadon_begonia_cup` (-5, 3.5)、`celadon_pillow` (0, 3.0)、`celadon_mise_bowl` (5, 3.0)、`celadon_crane_ewer` (10, 2.4) |
| C（z=-36） | `changsha_ewer` (-10, 2.0)、`silver_pagoda` (-5, 1.8)、`wood_clog` (0, 2.0)、`pottery_eagle_dou` (5, 2.0)、`bamboo_maitreya` (10, 3.0) |
| D（z=-30） | `bamboo_pine_cup` (-10, 3.0)、`bamboo_deer_cup` (-5, 4.0)、`sedan_chair` (0, 0.42)、`bamboo_brushpot` (5, 3.5) |

- 单位米，Unity 世界坐标；展台半径由 `ExhibitManager` 按模型占地自适应。