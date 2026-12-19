# 越窑青瓷鸡头壶 · celadon_chicken_ewer

宁波博物院「东方神舟——宁波历史陈列」展品之一。越窑青瓷，东晋至南朝风格，盘口、鸡首流、双系、鼓腹。

## 一、形制与尺寸

| 项 | 数值 |
|---|---|
| 通高 | 220 mm（含盘口） |
| 最大腹径 | 160 mm（半径 80 mm） |
| 盘口径 | 101 mm |
| 颈径 | 48 mm |
| 底径 | 102 mm |
| 壁厚 | 4.2 mm |
| 竖向棱 | 六道，深 1.8%，仅在中腹 z=0.012–0.150 生效 |

结构分件：壶身（回转 + 六棱调制）、盘口（外撇托盘，独立回转体）、鸡首（颈 + 头 + 喙 + 冠 + 双眼）、曲柄、双系（贴壁拱形管）、平底圈足。

## 二、鸡首构造

这是本件的识别核心，分五部分贴塑：

- **颈**：Ø20.4 mm 曲线管，从肩壁 z=0.128 斜上外伸，锥度 0.90，模拟贴塑时颈部略收。
- **头**：椭球 29.6 × 25.6 × 28.4 mm，中心 (72.8, 0, 160.8) mm。
- **喙**：回转锥，长 18.6 mm，根部 Ø13.2 收到 Ø3.6，绕 Y 轴 90° 转到 +X 方向，与头中线齐平。
- **冠**：单片扁平锯齿肉冠，轮廓八点（三齿两谷），长 18.2、高 13.0、厚 4.2 mm，solidify 后重算法线。
- **眼**：Ø6.4 mm 球，贴在 y=±11.2 mm 侧面。

## 三、双系

两侧 θ=±90°，贴壁拱形管：θ 方向跨度 ±4.7°，拱高 12.8 mm，管径 3.8 mm，起点 z=145.5 mm。

## 四、材质

M_Celadon_Chicken，Principled BSDF：

- 底色：albedo 与 `#546E5B` 按 0.22 混合
- 粗糙度：0.08–0.26（比前几件更亮，鸡头壶釉层通常更厚更亮）
- 法线强度 0.10
- 次表面 0.28，半径 (15, 24, 19) mm
- 清漆 0.36 / 0.07，IOR 1.52

贴图加载这次直接 `check_existing=False` + `img.reload()`，避开上一件踩过的像素缓存坑。

## 五、渲染

Cycles CPU / 160 采样 / 1400² / AgX / Medium High Contrast / exposure −0.12。
四灯：Key 7.6W 右上后、Fill 1.6W 左前、Rim 3.6W 右后、Top 2.4W。

三张：`front`（85 mm 正视）、`3q`（85 mm 三分之四）、`detail`（135 mm 近景，f/26，焦点在鸡首）。

## 六、交付

| 文件 | 说明 |
|---|---|
| `celadon_chicken_ewer.blend` | 完整场景 |
| `celadon_chicken_ewer.glb` | 单网格 27880 面，7.08 MB |
| `celadon_chicken_ewer_front.png` | 正视 |
| `celadon_chicken_ewer_3q.png` | 三分之四 |
| `celadon_chicken_ewer_detail.png` | 鸡首近景 |
| `textures/` | 四张 2048² |

## 七、迭代记录与已知不足

三轮：① 首版喙被头球完全包住（起点在头内 2.4 mm、长度仅 7.8 mm）、冠是三根 20 mm 高的细针、眼埋进头里、双系拱高不足看起来像圆球；② 喙加长到 20.5 mm 并转向正前、冠改为扁平锯齿、眼移到表面、双系加大；③ 喙抬到头中线、冠修法线、双系改为贴壁拱形管（有明显穿孔）。

**必须说明的不足：**

1. **鸡首是几何拼贴，不是贴塑。** 头、喙、冠、眼是四个独立体块拼在一起，接缝处只有硬边，没有泥料堆贴的过渡与按压痕。放大看能看出"球 + 锥 + 片"的组合关系。
2. **缺颈部羽毛与肉垂。** 真实鸡首壶的鸡颈常有刻划羽纹、颌下有肉垂，这里都没有做。
3. **双系只是拱形管。** 真实桥形系两端有明显粘接痕，且系孔是穿透胎体的；这里是贴在外壁上的半环。
4. **盘口与颈是硬接。** 没有内壁的过渡斜面，盘内积釉的层次也没做。
5. **釉面仍是通用贴图。** 上一轮我说过值得为这件单独做釉面（口沿刮釉露胎、按曲率积釉、流部釉厚变化），但这轮时间全花在鸡首上了，釉面一处没动。四件青瓷现在共用同一套开片。

第 1 条和第 5 条是这件最需要补的。第 1 条要重做的话，得用 metaball 或 remesh 把头颈融合成一个连续曲面；第 5 条需要单独生成一张按高度和曲率变化的贴图。

## 八、可拆解展示装配（T11 · CE，第 5/5 件）

> **重要说明：本件一体铸造、盘口无盖（无器盖）；本装配为「结构分区示意，非实际装配」，用于展示功能分区与壁厚/空腔关系，不代表真实分件工艺。** 依 `assets/models/模型提示词/宁波博物馆_可拆解动画提示词.md` CE 条目制作；原 `celadon_chicken_ewer.glb`、三张原渲染图与 `textures/` 均未改动。

### 8.1 交付物

| 文件 | 说明 |
| --- | --- |
| `build_explode.py` | 可复现构建脚本（打开原 `.blend`，另存 `*_explode.blend`、导出 `*_explode.glb` + `*_explode_meta.json`，`-- --render` 出 4 张验证帧） |
| `celadon_chicken_ewer_explode.glb` | 分件模型（`CE_*` 原 27,880 面全保留 + 断面小件 140 面 + 高亮副本 196 面 = **28,216 三角面 ≤ 3 万**；内嵌原青釉贴图材质 + 断面胎质材质 + 高亮材质；无相机/灯光/背景） |
| `celadon_chicken_ewer_explode_meta.json` | Unity 实时拆解元数据：部件名/阶段/轴/距离/原始位姿、时间轴、默认参数、高亮件、标注文本与锚点、事实/缺失说明 |
| `celadon_chicken_ewer_explode_01_assemble.png` | 验证帧：合体（1600×1200，Cycles 96 spp） |
| `celadon_chicken_ewer_explode_02_spout_out.png` | 验证帧：鸡首流沿 +X 移出 |
| `celadon_chicken_ewer_explode_03_full.png` | 验证帧：全展开 + 断面/口沿高亮 + 三处标注（停留视角略降至器口，可看空腔深度） |
| `celadon_chicken_ewer_explode_04_reset.png` | 验证帧：逆序复位中 |
| `celadon_chicken_ewer_explode.blend` | Blender 5.3 源场景（含驱动/相机/灯光/标注；**被 `.gitignore` 忽略，本地保留**） |

（未生成视频：mp4 仅作本地预览、不入库；需要时可用 `blender.exe -b celadon_chicken_ewer.blend --python build_explode.py -- --render` 或直接在 `*_explode.blend` 里渲动画。）

### 8.2 部件与面数（原 27,880 三角面全部分配，不删面不减面）

| 对象 | 角色 | 三角面 | 说明 |
| --- | --- | ---: | --- |
| `CE_Body` | 固定 | 10,220 | 壶身外壁 + 肩腹 + 平底圈足（含原圈足 512 顶点组件） |
| `CE_Cavity` | 固定 | 4,400 | **连续内壁空腔**：由原壶身内壁面按法线拆分（2,200 quad 面），非新增外壳；相机略俯可见空腔深度 |
| `CE_Mouth_Rim` | 固定 | 2,556 | 外撇盘口（**盘口无盖，不拆、不得误读为器盖**） |
| `CE_Spout_Neck` | 阶段 0（+X 0.04 m） | 1,018 | 鸡首颈（含颈根 12 顶点小件） |
| `CE_Spout_Head` | 阶段 0 | 1,226 | 鸡头（含头部 12 顶点小件） |
| `CE_Comb` | 阶段 0 | 28 | 锯齿鸡冠 |
| `CE_Beak` | 阶段 0 | 436 | 喙 |
| `CE_Eye_L` / `CE_Eye_R` | 阶段 0 | 440 ×2 | 双眼（+Y 侧为 L，−Y 侧为 R；面向 +X） |
| `CE_Handle` | 阶段 1（+Z 0.06 m） | 1,700 | 曲柄（含两端 12 顶点小件）；首轮模型**未含提梁两端攀附人物贴塑**，如实保留未虚构 |
| `CE_Lug_01` / `CE_Lug_02` | 阶段 2（±Y 0.025 m） | 2,708 ×2 | 双系贴壁拱形管（+Y / −Y，含各自 2 个 12 顶点小件） |
| `CE_Section_Spout` 等 5 件 | 固定断面小件 | 28 ×5 = 140 | 浅色胎质（`M_Celadon_Section_Biscuit`）4 mm 壁厚断面示意：鸡首流根、提梁上下根、双系根，仅在对应阶段移开后显示 |
| `HL_Section_*` 5 件 + `HL_Cavity_Rim` | 高亮副本 | 28×5 + 56 = 196 | `M_Highlight_CE`：Emission #FFB300、强度由 `highlight_strength`（默认 2.0）驱动，`ef > 0.90` 显示 |

合计交付三角面 **28,216 ≤ 30,000**（标注文字 `LBL_*` 与琥珀引线 `LDR_*` 为本地渲染辅助对象，不入 glb、不计入模型面数）。新增辅助材质：`M_Celadon_Section_Biscuit`（胎质浅色 #C8B79A）、`M_Highlight_CE`、`M_Label_Dark_CE`、`M_Label_Text_CE`、`M_Leader_Amber_CE`；原青釉材质 `M_Celadon_Chicken.003` 及 4 张 2048² 贴图由全部 `CE_*` 模型件保留 UV 直接复用。

### 8.3 控制对象与参数（`CE_EXPLODE_CTRL`）

自定义属性（与 SP 相同参数组）：`explode_factor`、`stage_count`（3）、`stage_delay`、`speed`、`dist_scale`、`hold_time`、`reset_time`、`reset_ease`、`highlight_rgb`（`#FFB300`）、`highlight_strength`（2.0）、`label_visible`（1）、`label_offset`。

- 位移全用驱动器：`location_axis = DIST × dist_scale × smoothstep(clamp((ef − stage/3) / (1/3), 0, 1))`；复位时 `ef` 反向即可自动逆序，部件无需逐个手 K。
- 唯一手 K 通道 `explode_factor`：帧 1/30 = 0；帧 30→210 **LINEAR** 0→1；帧 210–270 = 1（停留）；帧 270→330 **BEZIER AUTO_CLAMPED** 1→0；帧 330–360 = 0。
- 关键帧驱动验证（`build_explode.py` 自动打印）：f30 全归位；f90 鸡首流 +X 0.04；f150 提梁 +Z 0.06；f210 双系 ±Y 0.025；f270 保持；f300（复位中）双系先归位、提梁回到一半（0.03）、鸡首流仍在外；f330 全部归位。

### 8.4 时间轴（360 帧 @ 30 fps，12 s）

| 时间 | 帧 | 动作 |
| --- | --- | --- |
| 0–1 s | 1–30 | 合体环视（相机绕至右侧约 20°，展示盘口、鸡首流、提梁、双系） |
| 1–3 s | 30–90 | 鸡首流整组（颈/头/冠/喙/双眼）沿 **+X 外移 0.04 m**（ease smoothstep），露出鸡首流根断面与空腔口 |
| 3–5 s | 90–150 | 提梁 `CE_Handle` 沿 **+Z 上抬 0.06 m**（人物若有随提梁整体移动；本模型未含人物），露出上下根断面 |
| 5–7 s | 150–210 | 双系 `CE_Lug_01/02` 沿各自法线 ±Y 外移 **0.025 m**，露出贴壁断面 |
| 7–9 s | 210–270 | 停留：相机拉远并略降至器口平视/略俯；壁厚断面、口沿 `HL_*` 高亮 #FFB300 强度 2.0；标注「壁厚约 4 毫米」「空腔：可盛酒水」「结构分区示意，非实际装配」显示（`ef > 0.90` / `ef > 0.86`） |
| 9–11 s | 270–330 | 逆序复位：双系 → 提梁 → 鸡首流（比展开更自然收束） |
| 11–12 s | 330–360 | 收尾回位，标注与高亮隐藏 |

### 8.5 与提示词的取舍 / 已知不足

- **盘口无盖**：严格遵守「一体铸造、无器盖」，没有虚构器盖或 `CE_Lid`；`CE_Mouth_Rim` 固定不拆。
- **结构分区示意，非实际装配**：所有位移仅用于展示功能分区、4 mm 壁厚断面与连续空腔，不表示文物可真实拆开；标注与元数据均按此表述。
- **现有首轮模型尚未含提梁两端人物贴塑、兽形提梁与颈部羽毛/肉垂**：本轮优先级为保证不删面/不减面与拆分/驱动准确，未用粗糙几何临时拼人物或羽毛；`CE_Handle` 为原曲柄，README 与元数据 `missing_features` 如实记录，人物贴塑可在 T18 模型精修轮与建模提示词第 0 节之后补做再重新运行本脚本。
- **位移距离按可拆解提示词 CE 条目（0.04 / 0.06 / 0.025 m）执行**；早先计划表中的 0.06 / 0.09 / 0.03 m 为初稿估值，以提示词 CE 条目为准（小件行程短，节奏更紧凑）。
- **4 mm 壁厚断面**以体量很小的浅色胎质圆环贴片示意（不是对原件切割）；高亮副本面数压缩至 196 面以使交付总面数保持 ≤3 万；原壶身表面已有内外壁与 4.2 mm 壁厚，`CE_Cavity` 为原内壁面直接拆分，不新增面。
- 原 `celadon_chicken_ewer.glb`（单网格 27,880 面）、三张原渲染图与 `textures/` 均未被覆盖；`*_explode.blend` 本地保留、不入库。


## 九、精修版结构分区装配（T18-2，2026-12-16）

> 对应 `docs/design/t18-refinement-plan.md` 第二批；不删面、不减面、不覆盖 T11 原产物；精修版全部另存 `*_refined*`。**本件仍为一体铸造、盘口无盖（无器盖）；本装配为「结构分区示意，非实际装配」，不得表述为可拆卸。**

### 9.1 本轮精修内容

- **模型本体的取舍（如实说明）**：本轮优先完成拆解动画重做与元数据导出；原单网格 `CW_Chicken_Ewer` 的 27,880 三角面全部保留、未删面未减面，**未用粗糙几何临时补提梁两端攀附人物贴塑、兽形提梁与颈部羽毛/肉垂**（原曲柄保留；上述缺项写入元数据 `missing_features` 与本文 9.5，待后续建模精修轮补做，不谎报）。
- **节奏重排（360 帧 @30 fps = 12 s）**：0–1 s 合体环视 → 1–2.8 s 鸡首流整组沿 +X 外移 0.04 m（`CE_Spout_Neck/Head/Beak/Comb/Eye` 叠加 0–0.035 同层子错峰，仍整体协同不脱节）→ 2.8–4.8 s 提梁沿 +Z 上抬 0.06 m → 4.8–6.8 s 双系沿 ±Y 外移 0.025 m（`CE_Lug_02` 错峰 0.02）→ 6.8–9.0 s 停留 **2.2 s**（高亮与 3 条标注完整展示）→ 9.0–11.2 s 逆序复位（BEZIER 平滑）→ 11.2–12 s 收尾回位。
- **驱动公式**：`dist * dist_scale * ease_out(clamp((explode_factor − (stage × stage_delay × 0.025 + seq_delay)) / 0.28, 0, 1))`；展开段 `explode_factor` 帧 30→204 用 **LINEAR** 保窗口对齐，复位段帧 270→336 用 **BEZIER AUTO_CLAMPED**；仍只手 K `explode_factor`（帧 1/30/204/270/336/360 = 0/0/1/1/0/0），部件位移全驱动器。
- **参数**：`CE_EXPLODE_CTRL` 保留 SP 参数组：`explode_factor`、`stage_count=3`、`stage_delay=12`、`speed=0.35`、`dist_scale=1`、`hold_time=2.2`、`reset_time=2.2`、`reset_ease=ease_in_out`、`highlight_rgb=#FFB300`、`highlight_strength=2.0`、`label_visible=1`、`label_offset=0`；新增 `label_show_ef=0.84`、`highlight_show_ef=0.88`、`fact_note`、`missing_features`。
- **高亮 / 标注与相机**：高亮阈值 `ef>0.88`、标注阈值 `ef>0.84`（提前进入停留窗）；`HL_Section_*` 5 件 + `HL_Cavity_Rim`，`LBL_Wall`「壁厚约 4 毫米」、`LBL_Cavity`「空腔：可盛酒水」、`LBL_Note`「结构分区示意，非实际装配」+ `LDR_*` 引线 + 深色底板；相机 10 个关键点：0–1 s 环视 → 展开拉远 → 6.8–9.0 s 降至器口上方略俯看空腔 → 复位回位（关键帧欧拉角用 `to_euler('XYZ', prev)` 保持连续，85 mm / 1600×1200）。停留视角下三条标注不遮挡、不出画（预览核对）。

### 9.2 新增交付物

| 文件 | 说明 |
|---|---|
| `build_explode_refined.py` | 可复现构建脚本：`blender -b celadon_chicken_ewer.blend --python build_explode_refined.py -- --render`（另存 `celadon_chicken_ewer_explode_refined.blend`，本地忽略不入库） |
| `celadon_chicken_ewer_explode_refined.glb` | 分件实时拆解模型（23 节点：12 个 `CE_*` 分件 + 5 个 `CE_Section_*` 断面 + 6 个 `HL_*` 高亮；28,216 三角面 = 原模型 27,880 全保留 + 断面 140 + 高亮 196，仍 ≤3 万；无 `CE_Lid`、无相机灯光） |
| `celadon_chicken_ewer_explode_refined_meta.json` | 导出工具采样生成的元数据：23 parts（9 移动件，含 stage/axis/seq_delay/window/easing）、6 高亮、3 标注（`visible_when=ef>0.84`）、关键帧 1/30/204/270/336/360、`hold_time=2.2`、`reset_time=2.2`、CE 事实说明 `fact_note` 与 `missing_features` |
| `celadon_chicken_ewer_refined_01_assemble.png` | 验证帧 0.8 s 合体环视（1600×1200，Cycles 96 spp） |
| `celadon_chicken_ewer_refined_02_spout_out.png` | 验证帧 3.0 s 鸡首流外移到位、提梁开始上抬 |
| `celadon_chicken_ewer_refined_03_full_highlight.png` | 验证帧 8.0 s 停留：全展开 + 断面/内腔口沿高亮 + 3 条标注 |
| `celadon_chicken_ewer_refined_04_reset.png` | 验证帧 10.0 s 逆序复位中 |

导出命令：`blender -b celadon_chicken_ewer_explode_refined.blend --python ../_tools/export_explode_unity.py -- celadon_chicken_ewer CE . _refined`（`_tools/export_explode_unity.py` 在 T18-1/T18-2 新增可选后缀、CE 事实/缺失说明与 `label_show_ef`/`highlight_show_ef` 阈值读取，以及 `CE_STAGE`/`CE_DELAY`/`CE_AXIS` 字段回退，默认调用保持向后兼容）。

### 9.3 部件与面数校验

| 类别 | 数量 | 面数 |
|---|---:|---:|
| 原 `CE_*` 分件（`CE_Body`/`CE_Cavity`/`CE_Mouth_Rim`/鸡首流 6 件/`CE_Handle`/双系 2 件） | 12 | 27,880（与原件一致，不删面不减面） |
| `CE_Section_*` 断面小件 | 5 | 140 |
| `HL_Section_*` + `HL_Cavity_Rim` 高亮 | 6 | 196 |
| **合计 GLB** | **23** | **28,216 ≤ 30,000** |

移动件 9 个：`CE_Spout_Neck/Head/Comb/Beak/Eye_L/Eye_R`（stage 0，+X 0.04 m）、`CE_Handle`（stage 1，+Z 0.06 m）、`CE_Lug_01/02`（stage 2，±Y 0.025 m）；`CE_Body`/`CE_Cavity`/`CE_Mouth_Rim` 固定不拆。无 `CE_Lid`；盘口无盖。

### 9.4 元数据窗口实测（导出工具拟合）

| 部件 | stage | axis | seq_delay | window_start | window_width | easing | 距离 (m) |
|---|---:|---|---:|---:|---:|---|---:|
| `CE_Spout_Neck` | 0 | +X | 0.00 | 0.00 | 0.30 | ease_out | 0.04 |
| `CE_Spout_Head` | 0 | +X | 0.015 | 0.00 | 0.30 | ease_out | 0.04 |
| `CE_Beak` | 0 | +X | 0.025 | 0.00 | 0.35 | ease_out | 0.04 |
| `CE_Comb` / `CE_Eye_L/R` | 0 | +X | 0.03–0.035 | 0.00 | 0.25 | smoothstep | 0.04 |
| `CE_Handle` | 1 | +Z | 0.00 | 0.30 | 0.30 | ease_out | 0.06 |
| `CE_Lug_01` | 2 | +Y | 0.00 | 0.60 | 0.30 | ease_out | 0.025 |
| `CE_Lug_02` | 2 | -Y | 0.020 | 0.60 | 0.35 | ease_out | 0.025 |

（窗口由导出工具 21 点采样拟合；误差 RMSE 0.013–0.026，Unity 端按 parts 窗口实时驱动即可复现同一展开/复位。）

### 9.5 与提示词的取舍 / 尚未补项

1. **盘口无盖**：严格遵守一体铸造、无器盖，未虚构 `CE_Lid` 或器盖层级；`CE_Mouth_Rim` 固定不拆。
2. **结构分区示意，非实际装配**：位移与断面只用于展示功能分区、约 4 mm 壁厚与连续空腔，不表示文物可真实拆开；标注/元数据/README 均未出现「可拆卸」表述。
3. **提梁人物贴塑、兽形提梁、颈部羽毛/肉垂仍未补**（详见 9.1/元数据 `missing_features`）：本轮将精力放在驱动节奏、过渡、标注可读性与 Unity 实时拆解元数据；未用粗糙几何充数。后续模型精修轮补做这些细节时，可在 `celadon_chicken_ewer.blend` 基础上另存并扩展 `CE_HandleFigure_L/R`、`CE_Neck_Feather` 后重跑本脚本。
4. 原 `celadon_chicken_ewer.glb`、三张原渲染图、`textures/`、`*_explode.blend/.glb/_meta.json` 与旧 4 张验证帧均未改动；精修版独立可回退。
