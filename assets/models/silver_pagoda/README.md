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