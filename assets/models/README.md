# assets/models · 3D 资产索引

本目录是 NB9 沉浸式虚拟展厅的全部 3D 资产与建模资料，产出经后端 `/exhibits`、`/exhibits/{id}`、`/panels`、`/assets/{path}` 接口提供，由 `UnityVR/` 运行时 glTFast 加载展示（已联调，见 [docs/design/unity-exhibits.md](../../docs/design/unity-exhibits.md)）。

> **当前基线（2026-12-29）**：主清单 `exhibits.json` version 8 = **32 件主展品**（宁波 20 + 圆明园兽首 12）+ 12 块展板；扩展/特别展 **77 件**；合计 **109 件可加载模型**。其中 `qiangong_bed` 千工床为 2026-12 精修新增（见 §六），资产由兄弟仓 `nb9-assets-annex` / 本地 `modeling_2026` 提供；阶段 G 49 件与任务池第 15 项 8 件不入 nb9 git 历史。本文早期段落中「19 件 / 31 件 / 108 件」等为当时快照，读表时以本基线和各节最新说明为准。

## 〇、圆明园十二兽首铜像（T24 / 用户提供雕塑转换版，已入主清单）

圆明园海晏堂十二生肖兽首铜像**教学示意模型（转换版）**，位于 [`yuanmingyuan_zodiac/`](yuanmingyuan_zodiac/)：由用户提供的现成 `assets/十二生肖雕塑.blend`（105,961,381 bytes，3d66 来源，本地保留不入库）只读读取、刚体变换并导出，**不是文物扫描件，也不是馆方官方复原**。

- **事实边界**：鼠、牛、虎、兔、马、猴、猪按「已回归原件主题」展示；龙、蛇、羊、鸡、狗原件下落不明，**README/模型说明/展签保留「推测复原，非文物实测」醒目标注**。
- **导出规格**：仅导出 12 个兽首（不含源底座/地面），每个 glb 1 个节点（`ZS_<Animal>_Sculpt`）、1 个材质、3 张内嵌贴图；原几何不删面不改拓扑，绕 Z 旋转 180°（正面 +Y）、按高度统一缩放 0.44 m、底面原点居中。合计 **532,103 三角面 / 约 100.39 MB**（单件约 7.8–9.6 MB），12 个 glb + 36 张 1000×750 Cycles 预览图 + 12 份单件 README；映射与尺寸见 [`yuanmingyuan_zodiac/README.md`](yuanmingyuan_zodiac/README.md)、导出清单 `sculpture_export_manifest.json`。
- **脚本**：`yuanmingyuan_zodiac/export_from_sculpture.py`（只读导出，不保存源 `.blend`）与 `render_previews.py`（预览渲染）。
- **主清单接入**：已进入 `backend/content/exhibits.json`（version 8，共 32 件展品），id 为 `zodiac_rat`、`zodiac_ox`、…、`zodiac_pig`（展品名「圆明园兽首·鼠首」等）；同时新增 `exhibition_presets.json` 的 `zodiac` 预设（12 件）。阶段 B-1 已移入北侧**圆明园兽首专题区**：两排 `z=-24.2/-18.8`、6 列 `x=-11/-6.6/-2.2/2.2/6.6/11`、`scale=1.7`（展示高约 0.75 m）；批次改为按展区分组 5 批 7/7/6/7/5（宁波 3 批 + 兽首 2 批）。
- **旧版归档**：原 T23 十二兽首（100,960 面，`ZS_*` 对象）完整归档在 [`_archive/yuanmingyuan_zodiac_t23_legacy/`](_archive/yuanmingyuan_zodiac_t23_legacy/)，未删除；原 `build_zodiac.py` 留在归档目录。

## 一、宁波博物馆展品（20 件，已完成；下表 19 件 + §六新增千工床）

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
| 20 | `qiangong_bed/`（`modeling_2026/qiangong_bed/`） | 千工床（甬式朱金木雕拔步床） | 清同治二年 · 木、朱漆、金 | 189,403 | 见 §六 |

合计 393,190 三角面，GLB 约 114 MB。渲染图命名多数为 `<件名>_front.png` / `_3q.png` / `_detail.png`；特例：`bronze_yue_rowing` 为 `bronze_yue_full/3q/detail.png`，`silver_pagoda` 为 `silver_pagoda_full/explode/panel.png`。

每件的建模提示词见 [`模型提示词/宁波博物馆_展品建模提示词.md`](模型提示词/宁波博物馆_展品建模提示词.md)；可拆解动画提示词见 [`模型提示词/宁波博物馆_可拆解动画提示词.md`](模型提示词/宁波博物馆_可拆解动画提示词.md)；资料底稿见 [`宁波博物馆_展品资料与建模基础.md`](宁波博物馆_展品资料与建模基础.md)。

### 1.1 可拆解展示装配（T11）与后续精修（T18）

- **T11（5 件，已完成 5/5）**：`silver_palace`、`silver_pagoda`、`sedan_chair`、`bamboo_deer_cup`、`celadon_chicken_ewer` 各有 `build_explode.py`（可复现构建，不删面/不减面）、4 张 `*_explode_*.png` 验证帧、README 新增「可拆解展示装配」章节；本地另有被 `.gitignore` 忽略的 `*_explode.blend`（`.mp4` 仅本地预览不入库）。第 5 件 `celadon_chicken_ewer` 为结构分区示意、非实际装配（盘口无盖，`CE_*` 分件原 27,880 面全保留 + 断面/高亮 336 面 = 28,216 面 ≤3 万，12 s/360 帧）。**五件均已导出 `<id>_explode.glb` + `<id>_explode_meta.json` 供 Unity `ExhibitDisassemblyController`（T12）实时拆解读取**；前四件由 `_tools/export_explode_unity.py` 只读导出，控制器与文档见 `docs/design/unity-exhibits.md` §7。
- **T18（拆解精修 5/5 + 静态模型精修 7 件，2026-12-16；2026-12-18 核对）**：19 件模型与 5 件拆解动画第二轮精修——基线盘点与执行清单见 [`docs/design/t18-refinement-plan.md`](../../docs/design/t18-refinement-plan.md)。5 件拆解精修全部完成并另存入库（各含 `build_explode_refined.py`、`*_explode_refined.glb` + `_meta.json`、4 张 `*_refined_*.png`，原 T11 产物均未覆盖；验收汇总见计划 §3.2f）：`silver_palace`（90 节点 / 21,572 面）、`celadon_chicken_ewer`（23 / 28,216）、`silver_pagoda`（340 / 21,152）、`sedan_chair`（102 / 23,039）、`bamboo_deer_cup`（18 / 30,620）；静态模型精修：`bronze_mirror_chariot`（T18-6，17 个 `BM_*` 对象，66,220 面不变）、`celadon_stack_jar`（T18-7，原 7 对象 15,728 面 + 4 个 `Refined_*` → 22,552 面）、`celadon_crane_ewer`（T18-8，5 个 `YW_*` 对象 18,616 面 + 3 新件 → 19,984 面 ≤2 万）、`changsha_ewer`（T18-9，6 个 `CS_*` 对象 27,204 面零增零减）、`bamboo_maitreya`（T18-10，原 8 对象 27,688 面 + 6 个 `Refined_*` 1,360 面 → 29,048 ≤3 万）、`celadon_begonia_cup`（T18-11，7 个 `YW_*` 对象 11,968 面守恒 + 补缺失内底 336 面 → 12,304 ≤1.5 万）、`celadon_mise_bowl`（T18-12，7 个 `YW_*` 对象 10,720 面零增零减；修正内底误上胎/五支烧痕重叠/内底零壁厚，深秘色釉面 + 细砂火石红露胎共 6 贴图）；各件均另存 `*_refined.glb` + 3 张 1400² 渲染，原资产均未改动。后续静态精修按计划 §3.3 第 12 项续做（剩余 7 件 P2：`celadon_pillow`、`pottery_eagle_dou`、`celadon_lotus_cup_saucer`、`bamboo_pine_cup`、`bamboo_brushpot`、`wood_clog`、`bronze_yue_rowing`）。2026-12-18 核对：原资产/原 T11 未覆盖；refined 资产尚未接入 Unity/网页展示（当前仍读原始 glb/`*_explode.*`）。
- 清单/换展数据以 `backend/content/exhibits.json`（当前 version 8，32 件主展品 = 20 件宁波五条展线 + 12 件圆明园兽首专题区，另 12 块展板）与 `backend/content/exhibition_presets.json`（all/focus/bronze/celadon/silver/folk/zodiac）为准。

## 二、早期资产（课程前期）

| 目录 | 内容 | 说明 |
| --- | --- | --- |
| `longcase_clock/` | 机械落地摆钟（`blender/` 纯 Blender 版 + `sculta/` 版） | 61 网格 / 9 集合 / 13,488 面 / 900 帧动画 |
| `planetary_gearbox/` | 行星齿轮减速器（完整装配 `gearbox_full.glb` + 剖切 `gearbox_cutaway.glb`） | 展示内部啮合 |
| `e61_espresso/`、`e61_espresso2/` | E61 意式咖啡机两版 | 资产储备，含 `BOM_零件清单.csv` |
| `yue_ware_lotus_cup_saucer/` | 越窑青釉荷叶带托茶盏（示意性复刻） | 旧版，只有 `.glb` 与 `README.md` 入库（`.blend` 不入库）；后续新规范版本为 `celadon_lotus_cup_saucer/` |

## 二·补、未纳入主清单的模型盘点（2026-12-18 阶段 A-2 更新，已整理并入索引）

> 全部 77 件可加载 glb（早期 6 + 开放许可 14 + 阶段 G 49 + 任务池第 15 项 8）+ 1 项素材已整理登记到 [`EXTENDED.md`](EXTENDED.md) 与机器可读索引 [`extended_index.json`](extended_index.json)，原文件未移动/覆盖，**不并入主展厅清单**。
> **C-1（2026-12-18）**：已提供只读接口 `GET /exhibits/extended` 与展示页「特别展 · 20」分区（许可/署名/懒加载预览），静态回退数据见 `docs/exhibit-preview-data.js` 的 `NB9_EXTENDED_STATIC`。
> **C-2（2026-12-18）**：Unity 端独立特别展区 `ExtendedExhibitManager.cs`（大厅西侧、独立批次 6/7/7、导览牌/许可署名条）；已嵌入 `com.unity.cloud.draco 5.2.0` + `glTFast 6.4.0`，Play 验证特别展 20/20 模型全部加载（含 8 件 Zenodo Draco，占位 0/失败 0），并修复大单位源模型缩放；详见 `docs/design/unity-exhibits.md` §12、`docs/maintenance/测试记录.md` §27。
> **T26（2026-12-18，2026-12-19 扩充；2026-12-29 基线 109）**：展示页 `docs/exhibit-preview-v2.html` 已升级为「全模型图鉴 · 109 件可加载模型」——主展厅 32（宁波 20 + 兽首 12）+ 特别展 77（早期 6 + 开放许可 14 + 阶段 G 49 + 任务池第 15 项 8），数据由 `docs/build_preview_data.py` 生成至 `docs/exhibit-preview-data.js`；旧版归档 12 件与 `zizha_niaozun` 仅说明不加载。

| 分组 | 内容 | 面数 / 体积 | 处置 |
| --- | --- | --- | --- |
| 早期机械/器物（6 件） | `e61_espresso`（96,710 面）、`e61_espresso2`（118,537 面）、`longcase_clock`（13,332）、`planetary_gearbox` 整机 6,990 / 剖切 6,096、`yue_ware_lotus_cup_saucer` 20,584（旧版，已被取代） | 262,249 面 / 约 22.6 MB | 登记为教学扩展；旧越窑茶盏按 M10 归档不主展；是否进主清单待 M11 |
| 开放许可特别展（14 件） | Smithsonian 6 件（CC0，约 15 万面/件）+ Zenodo XRculture 8 件（CC BY-NC-ND，约 10 万面/件） | 1,699,938 面 / 约 72.3 MB | 特别展/展示页扩展，**不并入主展厅**（避免批次与首屏膨胀） |
| 阶段 G 新增开放许可（49 件） | Smithsonian CC0 25 件 + Zenodo CC BY-NC-ND 24 件，逐件见 [`stage_g/README.md`](stage_g/README.md) | 5,991,507 面 / 145,701,988 B | 特别展/展示页扩展，`extended_index.json` 的 `stage_g` 分组；glb/缩略图不入 nb9 git 历史，由本地 `nb9-assets-annex` 分发 |
| 任务池第 15 项开放许可教学示意（8 件） | Sketchfab 8 件（CC BY 4.0 / CC BY-SA 4.0 / CC0 1.0），均为同类器物/教学示意，非宁波博物馆馆藏真品，逐件见 [`task15/README.md`](task15/README.md) | 159,999 面 / 18,581,296 B | 特别展/展示页扩展，`extended_index.json` 的 `task15_open_license` 分组；glb 本地副本由 `nb9-assets-annex` 分发；C07 改编模型以 CC BY-SA 4.0 同方式共享 |
| 素材归档（无 glb） | `zizha_niaozun`：FBX 3.87 MB + 3 张贴图 | — | 仅保留素材，见其 README；当前禁止建模 |
| 旧版归档 | `_archive/yuanmingyuan_zodiac_t23_legacy/` | 100,960 面 | 已归档，可回退对照 |

## 二·三、2026-12-31 补缺新建模型（待接入，不计入当前 103/109 活跃基线）

> 用户 2026-12-31 要求按缺口补模型，且“一个对话只做一个模型”。当前仅完成第一件 **河姆渡文化骨耜**，其余缺件与逐件任务卡见 [`docs/planning/模型补缺与逐件建模任务卡_2026-12-31.md`](../../docs/planning/模型补缺与逐件建模任务卡_2026-12-31.md)。新资产放在独立目录，**尚未写入** `backend/content/exhibits.json`、`extended_index.json`、展示页或 Unity 场景，避免未整批收口前改变活跃数量与展厅批次。

| 目录 | 展品 | 状态 | 交付 | 说明 |
| --- | --- | --- | --- | --- |
| [`hemudu_bone_si/`](hemudu_bone_si/README.md) | 河姆渡文化骨耜 | ✅ 资产完成，待接入 | 裸骨 `hemudu_bone_si.glb`（26,578 tris / 9.29 MB）+ 装柄示意 `hemudu_bone_si_hafted.glb`（3 节点，43,656 tris / 12.42 MB）+ `hemudu_bone_si_hafted_explode.glb` + meta + 9 张 1400² 渲染 + 程序化贴图/构建脚本/来源笔记 | 参考国博/宁波博物院/浙江省博/河姆渡遗址博物馆“带藤条骨耜”；骨体不做伪拆解，仅装柄结构可选 3 件拆解；待整批补齐后替换河姆渡厅 R40 低模骨耜示意展台，是否升主展 33 件另行决定 |

## 二·二、新加入批次（2026-12-18，未接入）

用户新放入 `assets/` 根目录的 11 个模型（10 glb + 1 3mf；另有 `assets/十二生肖雕塑.blend` 为既有十二兽首源文件，本地保留不入库）已整理移动到 [`incoming_2026-12-18/`](incoming_2026-12-18/README.md)，按题材分为：

- `chinese_heritage/`（6 件）：`leifeng_pagoda.3mf`（约 148.6 万源三角面）、`tulou_lamp.glb`、`chinese_ancient_architecture.glb`、`cicada_gold_hairpin.glb`、`gazing_bronze_fawn.glb`、`yingxian_wooden_pagoda.glb`；
- `other/`（5 件）：`classical_marble_bust.glb`、`detailed_astronaut.glb`、`lemon_submarine_corgi.glb`、`walnut_desktop_organizer.glb`、`christmas_swedish_tomtebo_cottage.glb`。

**状态**：仅本地整理与统计（`index.json`/`README.md`），未接入 `exhibits.json`、后端、Unity 或展示页；来源链接与许可未随文件提供，暂按「不得公开展陈/发布」处理，待用户确认；原文件未修改、未减面。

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
## 五、开放许可外部文物模型合集（独立批次，不入 20 件宁波主展清单）

- 目录：`assets/models/open_license_relics/`（说明与许可见该目录 `README.md`、`manifest.json`）
- 内容：14 件外部开放许可 GLB——**Smithsonian NMAA 6 件中国文物（CC0）** + **Zenodo XRculture `MIC_Adria_1` 8 件罗马玻璃器（CC BY-NC-ND 4.0，仅非商业原样署名展示）**；合计约 69 MB
- 未纳入：British Library/Sketchfab（下载需登录授权，匿名 API 401）；cgmszj.com（授权/条款不明确）；Objaverse（体量大且逐件许可混杂）
- 用途：后续展厅/网页展示的备选素材与不同门类参考；不修改现有 `backend/content/exhibits.json` 与 Unity 场景

## 六、2026-12 重点展品精修建模（已接入主清单，`modeling_2026/`）

2026-12 完成的四件重点展品精修模型已统一迁入运行时目录 `assets/models/modeling_2026/<exhibit_id>/`（`<id>.glb` + `<id>_cover.png`，由 `.git/info/exclude` 忽略，不入 nb9 Git/LFS）；完整建模资料（资料汇编 docx、参考资料图、Blender 工程、爆炸拆解 MP4、审查截图、零件清单与复现脚本）移入兄弟仓 `nb9-assets-annex/modeling/2026-12/<exhibit_id>/`，由 git-annex 管理，清单见该仓 `manifest.json` 的 `modeling_2026`。

| 展品 id | 展品 | 零件 / 三角面 | 清单变化 |
| --- | --- | ---: | --- |
| `sedan_chair` | 万工轿（2026 精修级，蓝本为浙博原件） | 215 / 105,500 | 主模型切换至 `modeling_2026/sedan_chair/sedan_chair.glb` |
| `qiangong_bed` | 千工床（甬式朱金木雕拔步床，清同治二年） | 280 / 189,403 | **新增**主展品，归入河姆渡·民俗厅 `(1.55,-0.7,-36.0)` |
| `celadon_lotus_cup_saucer` | 唐·越窑青瓷荷叶形带托茶盏 | 47 / 36,336 | 主模型切换 + 展示比例改为 0.42 |
| `silver_palace` | 南宋“天封塔地宫殿”铭银殿 | 461 / 126,594 | 主模型切换 + 展示比例改为 0.16 |

主清单由 31 件更新为 **32 件**（宁波展线 20 + 圆明园兽首 12），展示页同步为 **109 件可加载模型**；`exhibition_halls.json` / `exhibition_presets.json` / `exhibit_batches.json` 与 Unity `HallCatalog` / `AiMainCatalog` 已同步。原 2026 精修前的 `sedan_chair` / `silver_palace` / `celadon_lotus_cup_saucer` 旧主模型与 T11/T18 实时拆解资产仍保留在原目录，未删除。
