# silver_pagoda 「绍兴十四年」铭银塔

对应提示词：[模型提示词/宁波博物馆_展品建模提示词.md](../模型提示词/宁波博物馆_展品建模提示词.md) 第 12 条
资料底稿：[宁波博物馆_展品资料与建模基础.md](../宁波博物馆_展品资料与建模基础.md)

## 当前状态

七层塔身、须弥座、栏杆、斗拱带、壁龛、塔刹、环扣链条与 12 秒展示动画完成。尺寸按实物 28 厘米建，可直接进 Unity。

| 项目 | 数值 |
| --- | --- |
| 尺寸 | 通高 287.4 毫米（含塔刹），底径 100 毫米 |
| 朝向 | Z 轴向上，原点在塔座底面中心 |
| 网格对象 | 319 个，合计 9451 三角面（提示词上限 3 万） |
| 材质 | `Silver_Pagoda` 银基底（#CDD0D4，金属度 0.88、粗糙度 0.28）；`Silver_Panel` 刻文面；`Silver_Recess` 壁龛与字格 |
| 动画 | 360 帧 @30fps：1–150 转台，150–270 逐层上移 0.03 米拆解，270–360 复位并推近首层刻文面 |
| 交付 | `silver_pagoda.blend`、`silver_pagoda.glb`、三张预览图、九个构建脚本 |

层间标高已对齐，每层塔身顶面即上一层底面：

| 层 | 塔身底面 | 塔身顶面 |
| --- | --- | --- |
| 1 | 0.0130 | 0.0630 |
| 2 | 0.0630 | 0.1080 |
| 3 | 0.1080 | 0.1480 |
| 4 | 0.1480 | 0.1830 |
| 5 | 0.1830 | 0.2130 |
| 6 | 0.2130 | 0.2390 |
| 7 | 0.2390 | 0.2610 |

## 对象分组

- `Base`：`ST_Base_01` / `ST_Base_02` 两层六角须弥座。
- `Tier_1` ~ `Tier_7`，每层含 `Body`（卷杀六棱塔身）、`Railing`（平座）、`Baluster1~6`（望柱）、`RailTop`（扶手环）、`Post1~6`（六角角柱，位于顶点）、`Bracket`（斗拱带）、`Eave`（檐口）、`EaveRim`（檐口压边）、`Tip1~6`（檐角起翘）、`Rafter1~6`（檐下椽头）、`Niches`（六面壁龛，合并网格）；首层另有 `InsPanel1~4` 与 `InsPanel1~4_Grooves`（4 列 × 16 行共 64 个字格）。
- `Finial`：刹座、`Ring01~05` 相轮、`Bead` 宝珠、`Spike` 尖顶，挂在 `Tier_7` 下随顶层拆出。
- `Chains`：6 条 × 14 节环扣，相邻环交替 90°。
- `ST_Turntable`：转台空物体，驱动相机绕 Z 轴旋转。

## 动画参数（都可在 Blender 里直接改）

| 段落 | 帧区间 | 内容 | 可调项 |
| --- | --- | --- | --- |
| 转台 | 1–150（0–5 秒） | 相机绕 Z 轴 360° | 起止帧、旋转幅度、插值 |
| 拆解 | 150–270（5–9 秒） | 第 i 层沿 Z 上移 `(i-1)×0.030` 米 | 错开距离、上下行帧区间 |
| 复位推近 | 270–360（9–12 秒） | 各层回零，相机推近首层刻文面 | 目标机位、焦点 |

## 构建脚本（按顺序执行可复现）

1. `build_step1_pagoda.py` 塔身、檐口、起翘、塔刹、垂链、光照与相机。
2. `build_step2_look.py` 材质与曝光初调。
3. `build_step3_arch_export.py` 首层开壶门、首版转台、导出。
4. `build_step4_details.py` 望柱、刻文面板、环扣链条、氧化材质。
5. `build_step5_group_anim.py` 集合分组、层级空物体、三段动画。
6. `build_step6_final_camera.py` 拆解段相机退远、导出。
7. `build_step7_silhouette.py` 卷杀塔身、角柱归位、檐口压边与椽头、64 字格、细链条。
8. `build_step8_trim.py` 檐口与平座收窄、斗拱带、壁龛、环境渐变。
9. `build_step9_light_export.py` 定稿调光、恢复动画、保存导出、出预览图。

## 已知不足

- 刻文只有 64 个浅格，没有可辨字形；要真实发愿文需换法线贴图。
- 链环是静态环扣，未做铰接与摆动。
- 檐口没有瓦垄，椽头是简化方块。
- 塔刹相轮与宝珠是旋转体近似，没有錾刻纹。
- 渲染用 Cycles；EEVEE 下金属反射会整体过曝。`.glb` 只含静态网格，动画在 `.blend` 里。

## 注意

`.blend` 被 `.gitignore` 的 `*.blend` 规则忽略（源文件走网盘），`.glb` 与 `.png` 走 Git LFS。

## 可拆解展示装配（T11 · ST，2026-12-16）

> 按 `assets/models/模型提示词/宁波博物馆_可拆解动画提示词.md` 的 ST 条目重建；沿用原文件已按 `ST_*` 规范命名的 323 个网格与 9 个分组集合（Base / Tier_1..7 / Finial / Chains），**不删面、不减面**（总网格面数仍 9,455 / 三角面 9,451，远低于 6 万上限），不覆盖原 `silver_pagoda.blend` / `.glb` / 三张渲染图。

### 1. 交付物

| 文件 | 说明 |
|---|---|
| `build_explode.py` | 可复现构建脚本：`blender -b silver_pagoda.blend --python build_explode.py`（加 `-- --render-stills` 可重渲 4 张验证帧） |
| `silver_pagoda_explode.blend` | 驱动器装配 + 高亮 + 标注 + 450 帧镜头动画（**`.blend` 被 .gitignore 忽略，仅本地交付**） |
| `silver_pagoda_explode.mp4` | 15 s 竖版录屏（600×800 / 30 fps / Cycles 8 spp，**`.mp4` 被 .gitignore 忽略，仅本地交付**） |
| `silver_pagoda_explode_01_assemble.png` | 验证帧：0.5 s 合体环视（1200×1600 竖构图，Cycles 96 spp） |
| `silver_pagoda_explode_02_finial_lift.png` | 验证帧：3.3 s 塔刹先升（相轮渐次散开），七层塔身尚未动 |
| `silver_pagoda_explode_03_full.png` | 验证帧：10.7 s 完全展开 + 塔刹/首层刻文面高亮 #FFB300 + 2 条标注 |
| `silver_pagoda_explode_04_reset.png` | 验证帧：12.7 s 逆序复位中（上层先回落，塔刹仍在空中） |

### 2. 部件与装配层级（不拆原对象，沿用既有 ST 命名）

| 层级 | 对象（parent → 驱动载体） | 拆解位移 |
|---|---|---|
| 塔刹 Finial | `ST_Finial_Base`、`ST_Finial_Ring01..05`、`ST_Finial_Bead`、`ST_Finial_Spike`（父级 `Finial` 空物体，`Finial` 父级 `Tier_7`） | 塔刹整体沿 +Z **额外再抬 0.08 m**（1–3 s 先升，`explode_factor` 0→0.25）；相轮五重再依次分开 **0.02 m**（Ring01 +0 / Ring02 +0.02 / Ring03 +0.04 / Ring04 +0.06 / Ring05 +0.08），宝珠与尖顶随最上层同抬 +0.08，刹座不动 |
| 第 7–2 层 | `Tier_7` … `Tier_2` 空物体（子级含每层 `ST_TierN_Body`、`ST_TierN_Railing`、`ST_TierN_Eave`、`ST_TierN_Bracket`、`EaveRim`、`Niches`、`Baluster1..6`、`Post1..6`、`RailTop`、`Rafter1..6`、`Tip1..6`，各层 31 个网格对象） | 沿 +Z 等差抬升：**Tier7 0.105 / Tier6 0.09 / Tier5 0.075 / Tier4 0.06 / Tier3 0.045 / Tier2 0.03 m**（× `layer_gap` × `dist_scale`） |
| 垂链 | 6 条 × 14 环 = 84 个对象 `ST_Chain_01..06_Ring01..14`（父级 `Tier_7`，随顶层整体上升） | 每条链沿自身径向略外张（中段最大 +0.012 m + 基础 0.003 m）并**下移 0.03 m**，避开檐口 |
| 第 1 层 + 基座（固定对照） | `Tier_1`（39 个网格：Body/Railing/Eave/Bracket/Niches/… + 首层 4 块刻文面板 `ST_Tier1_InsPanel1..4` 及 `*_Grooves` 64 字格）、`ST_Base_01` / `ST_Base_02` | 不动（`STAGE=7`, `FIXED=1`） |

命名与 `ST_*` 规范一致（`ST_Finial_Ring01..05` / `ST_Finial_Bead` / `ST_Chain_01..06_*` / `ST_TierN_Body|Eave|Railing` / `ST_Base_01`）；`Tier_1` 与 `Base` 为空物体容器，保留原层级。

### 3. 控制对象 `ST_EXPLODE_CTRL`（SP 参数组 + `layer_gap`）

部件位移全部由驱动器实时计算，唯一手 K 曲线是控制对象上的 `explode_factor`（帧 1 / 30 / 270 / 330 / 420 / 450 = 0 / 0 / 1 / 1 / 0 / 0）。

| 属性 | 默认 | 说明 |
|---|---|---|
| `explode_factor` | 0 | 总拆解进度 0–1 |
| `stage_count` | 7 | 动画层级数（塔刹 + Tier7..Tier2；Tier1/Base 固定） |
| `stage_delay` | 12 | 相邻层错峰（帧等效；层起点 = 0.25 + (STAGE−1) × stage_delay × 0.0041667） |
| `speed` | 0.35 | 移动速度参考值（米/秒；节奏烘焙在 explode_factor 曲线里） |
| `dist_scale` | 1.0 | 全部拆解距离总倍率（驱动器实时生效） |
| `layer_gap` | 1.0 | **层间距倍率**（乘在 Tier2..Tier7 的抬升距离上；驱动器实时生效） |
| `hold_time` | 2.0 | 完全展开后停留（秒，对应 270–330 帧） |
| `reset_time` | 3.0 | 复位时长（秒，对应 330–420 帧，比 8 s 展开快约 60%） |
| `reset_ease` | `ease_in_out` | 复位曲线枚举（文档值） |
| `highlight_rgb` | `#FFB300` | 高亮色 |
| `highlight_strength` | 2.0 | 高亮自发光强度（驱动器直连 `M_Highlight_ST` Emission Strength） |
| `label_visible` | 1 | 标注总开关（驱动器读取） |
| `label_offset` | 0.03 | 标注与部件间距参考（米） |

驱动器公式：
- Tier2..7：`location.z = DIST × layer_gap × dist_scale × ease_out(clamp((ef − (0.25 + (STAGE−1) × stage_delay × 0.0041667)) / 0.50, 0, 1))`，`ease_out(t)=1−(1−t)²`；STAGE：Tier7=1 → Tier2=6。
- 塔刹额外：`location.z = 0.08 × dist_scale × ease_out(clamp(ef / 0.25, 0, 1))`（局部坐标，叠加在父级 Tier_7 之上）。
- 相轮/宝珠/尖顶：`location.z = 原z + 额外 × dist_scale × ease_out(clamp((ef − 0.25) / 0.50, 0, 1))`。
- 垂链各环：`location.xy = 原xy + 径向偏移 × dist_scale × ease_out(...)`，`location.z = 原z − 0.03 × dist_scale × ease_out(...)`（ef 0.10–0.60）。

### 4. 高亮与标注

- **高亮副本**（`ST_Highlight` 集合，材质 `M_Highlight_ST` Emission #FFB300、强度 2.0；`ef > 0.90` 显示）：`HL_Finial_Base`、`HL_Finial_Ring01..05`、`HL_Finial_Bead`、`HL_Finial_Spike`（各为原件子对象、放大 1.05 跟随原件运动）、`HL_FirstTier_Panel1..4`（首层 4 块刻文面板副本，沿法线外移 0.6 mm、放大 1.04）。共 12 件。Standard 视图无色调映射，Emission 颜色取 #FFB300 线性值 × 0.5，乘 2.0 后输出正好不被截断、显示即 #FFB300 琥珀色。
- **标注**（`ST_Label` 集合，微软雅黑 `msyh.ttc`，`Copy Rotation` 锁 `ST_CAM` 始终面向相机，深蓝黑底板 `LBL_*_BG`，琥珀引线 `LDR_*`）：
  - `LBL_Finial`「塔刹：相轮五重，象征层层上升」+ `LDR_Finial`
  - `LBL_FirstTier`「首层刻文：绍兴十四年发愿文，共 64 字」+ `LDR_FirstTier`
  - `ef > 0.86 且 label_visible=1` 显示（约帧 236–342，覆盖 9–11 s 停留段）。

### 5. 时间轴（450 帧 @30 fps = 15 s）与镜头

| 帧 | 秒 | explode_factor | 内容 |
|---|---|---|---|
| 1–30 | 0–1 | 0 | 合体静止，镜头 85 mm 竖构图环绕约 30°（−15°→+15°，机位 0.95 m，目标高 0.148 m） |
| 30–90 | 1–3 | 0 → 0.25 | 塔刹先升：Finial 额外 +0.08 m，垂链开始外张/下移（0.10–0.60） |
| 90–270 | 3–9 | 0.25 → 1 | 自 Tier7 向下逐层错峰 12 帧升起（每层窗口 0.50，相邻层约 90% 重叠：Tier7 0.25–0.75 / Tier6 0.30–0.80 / … / Tier2 0.50–1.0）；相轮五重 0.25–0.75 依次散开 0.02 m；镜头同步拉远 0.95→1.70 m、抬高至 20° |
| 270–330 | 9–11 | 1 | 停留 2 s：塔刹与首层刻文面高亮 #FFB300、两条标注浮出 |
| 330–420 | 11–14 | 1 → 0 | 逆序复位（Tier2 先回 → … → Tier7 → 塔刹收尾，垂链/相轮同步收拢），3 s |
| 420–450 | 14–15 | 0 | 回到合体，高亮/标注隐藏，镜头回到 1.0 m |

### 6. 验证记录与取舍说明

- **驱动器实测**（`build_explode.py` 打印）：帧 270/330 位移 Tier7 +0.105、Tier6 +0.09、Tier2 +0.03、Finial +0.185（含 Tier7）、Ring05/Bead/Spike +0.265（再 +0.08）、垂链 +0.075（Tier7 −0.03）、Tier1/Base 0；高亮与标注在帧 1/15/60/90/150/380/420/450 隐藏、270/330 显示；复位后全部精确回 0。
- **取舍**：① 原文件面数为 9,455 多边形（9,451 三角面），远低于 6 万，未增删面；② 相轮“沿轴依次再分开 0.02 m”按 Ring01 +0 … Ring05 +0.08 处理，宝珠/尖顶随最上层同抬 0.08 避免穿插；③ 原 `.blend` 里的旧 360 帧三段动画（转台/等距抬升/推近）已清除，由新的 450 帧统一规范装配替代（原始文件未被改写，可随时重跑 `build_explode.py` 复现）；④ 高亮/标注与 SP 保持统一命名前缀（`HL_`/`LBL_`/`LDR_`）；⑤ 未烘焙 Action / glb 动画（同 SP，`silver_pagoda.glb` 保持原静态版未动）。

## 精修版可拆解展示装配（T18-3，2026-12-16）

> 对应 `docs/design/t18-refinement-plan.md` 第三批：不删面、不减面、不覆盖 T11 原产物；精修版全部另存 `*_refined*`，原 `build_explode.py` / `*_explode.blend/.glb/_meta.json` / 旧 4 张验证帧未改动。保持七层六角塔形制、垂链 6 条、塔刹相轮五重不变。

### 1. 精修内容

- **节奏重排（450 帧 @30 fps = 15 s）**：0–1 s 合体环视 30°（f1–30 ef=0）→ 1–3 s 塔刹先升（ef 0–0.26：Finial 额外 +0.08 m，相轮 Ring02..05 与宝珠/尖顶随后依次散开 +0.02..+0.08 m，垂链 ef 0.10–0.60 外张下移）→ 3–8.5 s Tier_7→Tier_2 逐层错峰 12 帧升起（设计窗口：Tier7 起点 0.26、每层 +0.05333、窗口 0.35，末层 Tier2 在 ef 0.877 到位；`explode_factor` 帧 30→255 **LINEAR**，窗口精确对齐）→ 8.5–11.2 s 停留 **2.7 s**（f255–336，ef=1；高亮 `ef>0.88`、标注 `ef>0.84`）→ 11.2–14.2 s 逆序复位（f336→426，**BEZIER AUTO_CLAMPED** 平滑）→ 14.2–15 s 收尾回位（f426–450）。
- **层级阶段元数据补齐**：为 `Tier_7..Tier_2` 空物体设置 `STAGE=1..6`、`ST_DELAY=0`；`Finial` 与相轮/宝珠/尖顶及垂链环设置 `STAGE=0`；导出工具（`_tools/export_explode_unity.py`）现为网格与空物体都记录 `stage`/`axis`/`seq_delay`，精修元数据中 Tier 空物体不再为 `stage: null`。
- **高亮 / 标注**：高亮 12 件（`HL_Finial_Base/Ring01..05/Bead/Spike`、`HL_FirstTier_Panel1..4`，`M_Highlight_ST` Emission #FFB300 强度 2.0）阈值提前到 `ef>0.88`；标注 2 条（`LBL_Finial`「塔刹：相轮五重，象征层层上升」、`LBL_FirstTier`「首层刻文：绍兴十四年发愿文，共 64 字」+ `LDR_*` + 深色底板，`msyh.ttc`，Copy Rotation 锁 `ST_CAM`）阈值提前到 `ef>0.84`，在 2.7 s 停留窗内完整可读。
- **镜头**：`ST_CAM` 85 mm 竖构图 1200×1600；12 个关键点：0–1 s 环视 → 1–3 s 跟随塔刹并略推近 → 3–8.5 s 逐步拉远到 1.72 m / 抬高至 20–21° → 8.5–11.2 s 停留略俯看整塔与首层刻文 → 11.2–15 s 回位；关键帧欧拉角用 `to_euler("XYZ", prev)` 保持连续。低采样 600×800 预览核对两条标注不遮挡、不出画。
- **面数守恒**：原模型 9,451 三角面（9,455 多边形）全部保留，高亮/标注辅助面照旧；GLB 合计 21,152 三角面（含 12 件高亮副本），远低于 6 万上限；323 个 `ST_*` 网格与 9 个集合层级不变。

### 2. 新增交付物

| 文件 | 说明 |
|---|---|
| `build_explode_refined.py` | 可复现构建脚本：`blender -b silver_pagoda.blend --python build_explode_refined.py -- --render-stills`（另存 `silver_pagoda_explode_refined.blend`，本地忽略不入库） |
| `silver_pagoda_explode_refined.glb` | 供 Unity 实时拆解的精修版（340 节点 = 331 网格 + 9 父级空物体；97 移动件；21,152 面；1.26 MB；LFS） |
| `silver_pagoda_explode_refined_meta.json` | 精修元数据：340 parts（含 Tier/Finial 等空物体 stage/axis/窗口/距离）、97 移动件、12 高亮 `ef>0.88`、2 标注 `ef>0.84`、关键帧 1/30/255/336/426/450 = 0/0/1/1/0/0、默认 `stage_delay=12`、`hold_time=2.7`、`reset_time=3.0`、`layer_gap=1.0` |
| `silver_pagoda_refined_01_assemble.png` | 验证帧 0.5 s 合体环视（1200×1600，Cycles 96 spp） |
| `silver_pagoda_refined_02_finial_lift.png` | 验证帧 3.3 s 塔刹先升、相轮渐次散开、七层未动 |
| `silver_pagoda_refined_03_full_highlight.png` | 验证帧 9.8 s 停留：七层全展开 + 塔刹/首层刻文高亮 + 2 条标注 |
| `silver_pagoda_refined_04_reset.png` | 验证帧 12.3 s 逆序复位中 |

导出命令：`blender -b silver_pagoda_explode_refined.blend --python ../_tools/export_explode_unity.py -- silver_pagoda ST . _refined`。

### 3. 阶段 / 位移与元数据窗口

| 对象 | stage | 设计窗口（ef） | 位移 | 导出拟合窗口（start/width） | 拟合距离 (m) |
|---|---:|---|---|---|---:|
| `Finial`（含相轮/宝珠/尖顶/刹座） | 0 | 0.00–0.26（塔刹整体） | 额外 +Z 0.08（相轮/宝珠/尖顶再 +0.02..0.08） | 0.00 / 0.25 | 0.08 |
| `Tier_7` | 1 | 0.260–0.610 | +Z 0.105 | 0.25 / 0.40 | 0.105 |
| `Tier_6` | 2 | 0.313–0.663 | +Z 0.090 | 0.30 / 0.40 | 0.090 |
| `Tier_5` | 3 | 0.367–0.717 | +Z 0.075 | 0.35 / 0.40 | 0.075 |
| `Tier_4` | 4 | 0.420–0.770 | +Z 0.060 | 0.40 / 0.40 | 0.060 |
| `Tier_3` | 5 | 0.473–0.823 | +Z 0.045 | 0.45 / 0.40 | 0.045 |
| `Tier_2` | 6 | 0.527–0.877 | +Z 0.030 | 0.50 / 0.40 | 0.030 |
| `ST_Finial_Ring02..05` / `Bead` / `Spike` | 0 | 0.26–0.68（相轮散开） | 环再 +0.02..0.08 / 宝珠尖顶 +0.08 | 0.25 / 0.45 | 0.02–0.08 |
| `ST_Chain_01..06_Ring01..14` | 0 | 0.10–0.60（垂链） | 径向外张 0.003–0.015 + 下移 0.03（总位移 0.030–0.034） | 0.10 / 0.50 | 0.030–0.034 |
| `Tier_1` / `Base` | 固定 | — | 0 | — | 0 |

> 拟合窗口由导出工具 21 点采样得到（粒度 0.05 ef），与设计窗口存在 ±0.03 误差；Unity 端按 `parts[*].window_start/window_width/easing` 实时驱动。

### 4. 验证记录

- 构建脚本关键帧输出：f1/15/30 ef=0 全部 0 且高亮/标注隐藏；f60 ef=0.133 Finial +0.061 m、相轮/宝珠随动 +0.061、垂链 −0.0039 m、Tier 未动；f90 ef=0.267 Finial +0.084 m、Tier7 起步 +0.004、垂链 −0.0127；f120 ef=0.4 Tier7 +0.0672、Tier6 +0.0391、Finial +0.1472、Ring05 +0.1916；f150 ef=0.533 Tier7 +0.10、Tier6 +0.0776、Tier2 起步，Finial +0.18；f200 ef=0.756 Tier7 到位 0.105、Tier6 到位 0.09、Tier2 +0.0264；f228 ef=0.88 全部 Tier 到位（0.105/0.09/…/0.03）、Finial 0.185、Ring05/Bead/Spike 0.265、垂链总 +0.075、标注已显示、高亮待 >0.88；f255/295/336 ef=1 全部到位且高亮+标注显示；f380 ef=0.517 复位中（Tier7 0.0975、Tier6 0.0742、Tier2 0、Finial 0.1775、垂链 0.0684），高亮/标注已隐藏；f426/450 全部归零。
- 垂链 6 条 ×14 环均由各自环心径向单位向量驱动外张并统一 −0.03 m 下移，父级 Tier_7 同抬，按构造不交叉缠绕；复位时反向同步回位（f426/450 全部 0）。
- GLB 导出自检：魔数 `glTF`；340 节点（331 网格 + 9 空物体）、97 移动件、340 parts、12 高亮、2 标注；总面 21,152（原 9,451 面全保留）；`label_show_ef=0.84` / `highlight_show_ef=0.88` 已写入元数据；精修 PNG 4 张均 1200×1600 非空（1.59–1.63 MB，LFS）。
