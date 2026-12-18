# assets/models · 3D 资产索引

本目录是 NB9 沉浸式虚拟展厅的全部 3D 资产与建模资料，产出经后端 `/exhibits`、`/exhibits/{id}`、`/panels`、`/assets/{path}` 接口提供，由 `UnityVR/` 运行时 glTFast 加载展示（已联调，见 [docs/unity-exhibits.md](../../docs/unity-exhibits.md)）。

## 〇、圆明园十二兽首铜像（T23，12 件）

圆明园海晏堂十二生肖兽首铜像**教学示意建模**（非文物扫描件、非官方复原），位于 [`yuanmingyuan_zodiac/`](yuanmingyuan_zodiac/)：

- **7 件已回归原件**：鼠（国博）、牛（保利）、虎（保利）、兔（国博）、马（圆明园管理处，**实测 40.7×27.3×39.3 cm**）、猴（保利）、猪（保利）——按公开实拍特征写实建模，其余尺寸为示意值。
- **5 件推测复原**：龙、蛇、羊、鸡、狗（原件下落不明）——艺术化推测复原，**README/模型说明/后续展签必须醒目标注「推测复原，非文物实测」**（龙首 2018 疑似拍品未获证实）。
- 统一 `ZS_<Zodiac>_*` 对象、共享 3 材质（`M_Bronze_Skin`/`M_Bronze_Interior`/`M_Bronze_Eye`）、中空 6 mm 壁厚连通空腔、不删面不减面；12 件合计 100,960 三角面，每件 `.glb` + 3 张 1400×1000 视图 + README（`.blend` 本地忽略）。
- 可复现脚本：`yuanmingyuan_zodiac/build_zodiac.py`（`--piece <name> --render` / `--piece all`）。总表、对象前缀、面数、尺寸与验收记录见 [`yuanmingyuan_zodiac/README.md`](yuanmingyuan_zodiac/README.md)；建模提示词见 [`模型提示词/圆明园十二兽首铜像_建模提示词.md`](模型提示词/圆明园十二兽首铜像_建模提示词.md)。尚未加入 `backend/content/exhibits.json`（接入另议）。

## 一、宁波博物馆展品（19 件，已完成）

2008 年开馆的宁波博物馆（宁波博物院）展品建模成果。每件目录下统一包含：

- `<件名>.glb`：交付主文件（贴图内嵌，面向 Unity / Web 预览）
- `<件名>.blend`：Blender 5.3 源文件（贴图已 pack；按 `.gitignore` 不入库，仅本机保留）
- 三张 1400² 渲染：`<件名>_front.png` / `<件名>_3q.png` / `<件名>_detail.png`
- `textures/`：albedo / rough / normal 等贴图
- `README.md`：尺寸、部件分组、材质、灯光、迭代记录与已知不足

统一约定：单位米，Z 轴向上，原点在器物底面中心，正面朝 **+Y**；渲染为 Cycles CPU / 160 spp / 1400×1400 / AgX。

| # | 目录 | 展品 | 年代 · 材质 | 三角面 | GLB (MB) |
| --- | --- | --- | --- | ---: | ---: |
| 1 | `bronze_yue_rowing/` | 羽人竞渡纹铜钺 | 战国 · 青铜 | 4,160 | 6.69 |
| 2 | `bronze_mirror_chariot/` | 神人马车画像铜镜 | 东汉 · 青铜 | 66,220 | 9.07 |
| 3 | `celadon_stack_jar/` | 青瓷堆塑罐 | 西晋 · 越窑青瓷 | 15,728 | 6.84 |
| 4 | `celadon_chicken_ewer/` | 越窑提梁人物鸡头壶 | 西晋 · 越窑青瓷 | 27,880 | 7.08 |
| 5 | `celadon_lotus_cup_saucer/` | 越窑荷叶盏托 | 唐 · 秘色瓷 | 18,240 | 6.88 |
| 6 | `celadon_begonia_cup/` | 越窑划花卉海棠杯 | 晚唐 · 越窑青瓷 | 11,968 | 6.75 |
| 7 | `celadon_pillow/` | 越窑绞胎灵芝纹伏兽脉枕 | 唐 · 越窑青瓷 | 11,732 | 6.76 |
| 8 | `celadon_mise_bowl/` | 越窑秘色瓷碗 | 五代 · 越窑青瓷 | 10,720 | 6.73 |
| 9 | `celadon_crane_ewer/` | 越窑双鹤纹壶 | 五代 · 越窑青瓷 | 18,616 | 7.11 |
| 10 | `changsha_ewer/` | 长沙窑褐彩鱼藻纹执壶 | 唐 · 长沙窑 | 27,204 | 5.94 |
| 11 | `silver_palace/` | 镂银天封塔地宫（银殿） | 南宋 · 银、鎏金 | 21,212 | 4.30 |
| 12 | `silver_pagoda/` | 「绍兴十四年」铭银塔 | 南宋 · 银 | 9,451 | 1.21 |
| 13 | `wood_clog/` | 河姆渡文化木屐（二件） | 新石器时代 · 木 | 21,242 | 9.62 |
| 14 | `pottery_eagle_dou/` | 河姆渡文化鹰形陶豆 | 新石器时代 · 陶 | 26,146 | 7.36 |
| 15 | `sedan_chair/` | 万工轿 | 清末民初 · 木、朱漆、金箔、彩绘玻璃 | 18,529 | 1.20 |
| 16 | `bamboo_maitreya/` | 圆雕五子戏弥勒 | 明 · 竹 | 27,688 | 9.91 |
| 17 | `bamboo_pine_cup/` | 竹根圆雕盘松杯 | 明·崇祯 · 竹 | 21,250 | 5.45 |
| 18 | `bamboo_deer_cup/` | 竹圆雕卧鹿衔芝杯 | 清·雍正至乾隆 · 竹、犀角、银箔 | 27,416 | 2.96 |
| 19 | `bamboo_brushpot/` | 浅刻「蕺山鸟扇」竹笔筒 | 清·同治至光绪 · 竹 | 7,788 | 2.67 |

合计 393,190 三角面，GLB 约 114 MB。渲染图命名多数为 `<件名>_front.png` / `_3q.png` / `_detail.png`；特例：`bronze_yue_rowing` 为 `bronze_yue_full/3q/detail.png`，`silver_pagoda` 为 `silver_pagoda_full/explode/panel.png`。

每件的建模提示词见 [`模型提示词/宁波博物馆_展品建模提示词.md`](模型提示词/宁波博物馆_展品建模提示词.md)；可拆解动画提示词见 [`模型提示词/宁波博物馆_可拆解动画提示词.md`](模型提示词/宁波博物馆_可拆解动画提示词.md)；资料底稿见 [`宁波博物馆_展品资料与建模基础.md`](宁波博物馆_展品资料与建模基础.md)。

### 1.1 可拆解展示装配（T11）与后续精修（T18）

- **T11（5 件，已完成 5/5）**：`silver_palace`、`silver_pagoda`、`sedan_chair`、`bamboo_deer_cup`、`celadon_chicken_ewer` 各有 `build_explode.py`（可复现构建，不删面/不减面）、4 张 `*_explode_*.png` 验证帧、README 新增「可拆解展示装配」章节；本地另有被 `.gitignore` 忽略的 `*_explode.blend`（`.mp4` 仅本地预览不入库）。第 5 件 `celadon_chicken_ewer` 为结构分区示意、非实际装配（盘口无盖，`CE_*` 分件原 27,880 面全保留 + 断面/高亮 336 面 = 28,216 面 ≤3 万，12 s/360 帧）。**五件均已导出 `<id>_explode.glb` + `<id>_explode_meta.json` 供 Unity `ExhibitDisassemblyController`（T12）实时拆解读取**；前四件由 `_tools/export_explode_unity.py` 只读导出，控制器与文档见 `docs/unity-exhibits.md` §7。
- **T18（拆解精修 5/5 + 静态模型精修 7 件，2026-12-16；2026-12-18 核对）**：19 件模型与 5 件拆解动画第二轮精修——基线盘点与执行清单见 [`docs/t18-refinement-plan.md`](../../docs/t18-refinement-plan.md)。5 件拆解精修全部完成并另存入库（各含 `build_explode_refined.py`、`*_explode_refined.glb` + `_meta.json`、4 张 `*_refined_*.png`，原 T11 产物均未覆盖；验收汇总见计划 §3.2f）：`silver_palace`（90 节点 / 21,572 面）、`celadon_chicken_ewer`（23 / 28,216）、`silver_pagoda`（340 / 21,152）、`sedan_chair`（102 / 23,039）、`bamboo_deer_cup`（18 / 30,620）；静态模型精修：`bronze_mirror_chariot`（T18-6，17 个 `BM_*` 对象，66,220 面不变）、`celadon_stack_jar`（T18-7，原 7 对象 15,728 面 + 4 个 `Refined_*` → 22,552 面）、`celadon_crane_ewer`（T18-8，5 个 `YW_*` 对象 18,616 面 + 3 新件 → 19,984 面 ≤2 万）、`changsha_ewer`（T18-9，6 个 `CS_*` 对象 27,204 面零增零减）、`bamboo_maitreya`（T18-10，原 8 对象 27,688 面 + 6 个 `Refined_*` 1,360 面 → 29,048 ≤3 万）、`celadon_begonia_cup`（T18-11，7 个 `YW_*` 对象 11,968 面守恒 + 补缺失内底 336 面 → 12,304 ≤1.5 万）、`celadon_mise_bowl`（T18-12，7 个 `YW_*` 对象 10,720 面零增零减；修正内底误上胎/五支烧痕重叠/内底零壁厚，深秘色釉面 + 细砂火石红露胎共 6 贴图）；各件均另存 `*_refined.glb` + 3 张 1400² 渲染，原资产均未改动。后续静态精修按计划 §3.3 第 12 项续做（剩余 7 件 P2：`celadon_pillow`、`pottery_eagle_dou`、`celadon_lotus_cup_saucer`、`bamboo_pine_cup`、`bamboo_brushpot`、`wood_clog`、`bronze_yue_rowing`）。2026-12-18 核对：原资产/原 T11 未覆盖；refined 资产尚未接入 Unity/网页展示（当前仍读原始 glb/`*_explode.*`）。
- 清单/换展数据以 `backend/content/exhibits.json`（当前 version 6，五条展线，19 件展品 + 12 块展板）与 `backend/content/exhibition_presets.json`（all/focus/bronze/celadon/silver/folk）为准。

## 二、早期资产（课程前期）

| 目录 | 内容 | 说明 |
| --- | --- | --- |
| `longcase_clock/` | 机械落地摆钟（`blender/` 纯 Blender 版 + `sculta/` 版） | 61 网格 / 9 集合 / 13,488 面 / 900 帧动画 |
| `planetary_gearbox/` | 行星齿轮减速器（完整装配 `gearbox_full.glb` + 剖切 `gearbox_cutaway.glb`） | 展示内部啮合 |
| `e61_espresso/`、`e61_espresso2/` | E61 意式咖啡机两版 | 资产储备，含 `BOM_零件清单.csv` |
| `yue_ware_lotus_cup_saucer/` | 越窑青釉荷叶带托茶盏（示意性复刻） | 旧版，只有 `.glb` 与 `README.md` 入库（`.blend` 不入库）；后续新规范版本为 `celadon_lotus_cup_saucer/` |

## 三、提示词与资料

| 文件 | 说明 |
| --- | --- |
| `模型提示词/宁波博物馆_展品建模提示词.md` | 19 件展品建模提示词（现行） |
| `模型提示词/宁波博物馆_可拆解动画提示词.md` | 内部结构可拆解展示动画提示词 |
| `模型提示词/越窑青釉荷叶带托茶盏.md` | 早期茶盏提示词 |
| `模型提示词/模型提示词_展厅展品.md`、`…_展厅展品2.md`、`…_样例.md` | 早期提示词写作参考（未建成模型） |
| `宁波博物馆_展品资料与建模基础.md` | 馆史、建筑、常设展、重点文物资料汇总 |
| `建模任务清单.md` | 历史规划文档（2026-12-15），已执行完毕，仅作留档 |
| `_progress.json` | 建模队列进度（本机运行时状态，已被 `.gitignore` 忽略） |

## 四、夜间建模自动化工具（`_auto/`，早期）

本地 Tk 界面 + 引擎，定时把 `prompt.md` 发进豆包客户端驱动建模队列，每 20 分钟写一次心跳日志，全部完成后 5 分钟关机。**属早期建模阶段工具**；现行自动接力为本地 `RSI/auto_loop/`（`RSI/` 被 `.gitignore` 忽略，说明见本地 `RSI/后续制作计划.md` 第十节）。

| 文件 | 作用 |
| --- | --- |
| `启动.bat` | 双击启动界面（`pythonw auto_gui.py`） |
| `auto_gui.py` | Tk 界面：参数、状态卡片、发送内容预览、日志、窗口位置记忆（`window.json`，本机状态不入库） |
| `night_runner.py` | 执行引擎：找窗口、发送、心跳、进度检测、自动提交（仅 `assets/models/<件>`）、关机 |
| `prompt.md` / `prompt_history.md` | 每轮发送的固定提示词及其修改记录 |
| `README.md` | 使用说明与退出条件 |
| `logs/` | 运行日志与夜间报告（已被忽略） |

依赖：`pip install pywinauto pyperclip`（界面内「安装依赖」可一键装）。
## 五、开放许可外部文物模型合集（独立批次，不入 19 件清单）

- 目录：`assets/models/open_license_relics/`（说明与许可见该目录 `README.md`、`manifest.json`）
- 内容：14 件外部开放许可 GLB——**Smithsonian NMAA 6 件中国文物（CC0）** + **Zenodo XRculture `MIC_Adria_1` 8 件罗马玻璃器（CC BY-NC-ND 4.0，仅非商业原样署名展示）**；合计约 69 MB
- 未纳入：British Library/Sketchfab（下载需登录授权，匿名 API 401）；cgmszj.com（授权/条款不明确）；Objaverse（体量大且逐件许可混杂）
- 用途：后续展厅/网页展示的备选素材与不同门类参考；不修改现有 `backend/content/exhibits.json` 与 Unity 场景