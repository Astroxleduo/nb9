# backend/content · 展厅内容清单

`exhibits.json` 是展厅的唯一内容来源（展品 + 展板 + 展厅信息），后端 `app/exhibits.py` 读取并校验后
通过 `GET /exhibits`、`GET /exhibits/version`、`GET /panels`、`GET /assets/{path}` 提供。
改这个文件（`version` +1）即可换展，不需要重新打包客户端。

## 当前内容（2026-12-16 更新，version 3）

- `exhibits`：19 件宁波博物馆展品（`id` 与 `assets/models/<id>/` 目录名一致），
  `model` 指向 `<id>/<id>.glb`，`cover` 指向该件的正面渲染图
  （`bronze_yue_rowing` 用 `bronze_yue_full.png`、`silver_pagoda` 用 `silver_pagoda_full.png`，其余为 `<id>_front.png`）。
- `panels`：仍为早期 4 件展品（摆钟 / 行星齿轮 / 咖啡机）时期的 12 块展板文案，
  `p02-clock` / `p03-gearbox` / `p04-espresso` / `p05-cutaway` 的 `exhibit_id` 原本指向已不在 `exhibits` 里的旧展品，
  version 3 起已置为 `null`（正文文案待 T15 平面展板统一重做）。

## 关于 transform（待确认）

`exhibits[].transform.position / rotation / scale` 目前是**初稿占位**，待成员 B 在 Unity 场景中确认后调整：

- 19 件按 `assets/models/README.md` 的编号顺序放进 5 列 × 4 行网格：
  `x ∈ {-6, -3, 0, 3, 6}`（列），`z ∈ {-8, -4, 0, 4}`（行），`y = 0`，`rotation = [0, 0, 0]`，`scale = 1.0`；
  第 20 个格位 `(6, 0, 4)` 留空。
- 单位米，Unity 世界坐标；展台高度、朝向（正面 +Y）与间距（建议 ≥ 1.5 m）以场景实测为准。