# T18 模型与拆解动画精修 · 基线盘点与执行清单

> 日期：2026-12-16 · 分支：`feature/docs-release`
> 约束：保持原有用途、风格与馆藏事实边界不变；**不删模型、不减面、不覆盖原 `.glb` / 渲染图 / `.blend`**；精修版一律另存并经 Git LFS 入库；拆解动画正式交付形态为 **Unity 实时拆解**（`*_explode_refined.glb` + `*_explode_refined_meta.json`），mp4 仅本地预览。

## 1. 基线盘点：19 件宁波博物馆展品

数据来自 `backend/content/exhibits.json`（version 6）、各目录磁盘文件与 README 自述；面数为原模型三角面。

| # | 目录 | 展品 | 三角面 | GLB (MB) | 现成构建脚本 | 已知不足 / 精修方向 | 优先级 |
| --- | --- | --- | ---: | ---: | --- | --- | --- |
| 1 | `silver_palace` | 银殿 | 21,212 | 4.30 | `build_explode.py`、`build_explode_refined.py` | 简化歇山/方盒斗栱/圆管瓦垄；无内部陈设；拆解原四层同步起步、节奏重叠偏多 → **本轮已完成精修试点** | **P1（已完成试点）** |
| 2 | `celadon_chicken_ewer` | 越窑提梁人物鸡头壶 | 27,880 | 7.08 | `build_explode.py`、`build_explode_refined.py` | 缺兽形提梁人物贴塑与颈部羽纹（本轮如实保留未补，不用粗糙几何充数）；拆解精修 **T18-2 已完成**：23 节点/9 移动件、3 阶段子错峰、2.2 s 停留、4 张 refined 验证帧；须保持「结构分区示意，非实际装配」 | **P1（本轮已完成 refined）** |
| 3 | `silver_pagoda` | 「绍兴十四年」铭银塔 | 9,451 | 1.21 | `build_explode.py`、`build_explode_refined.py` + `build_step1..9` | 塔刹/七层/垂链层级 **T18-3 已完成 refined**：340 节点/97 移动件、Tier 空物体 stage 1..6 显式补齐、2.7 s 停留、4 张 refined 验证帧；刻文浅格/链环静态等模型细节仍待后续 | **P1（本轮已完成 refined）** |
| 4 | `sedan_chair` | 万工轿 | 18,529 | 1.20 | `build_explode.py`、`build_explode_refined.py` | 四级拆解 **T18-4 已完成 refined**：中央牌楼/魁星延后 0.05 ef、玻璃 +0.025、角饰 +0.035，花板 `board_stagger=3` 顺时针错峰，2 s 停留/1.5 s 复位，4 张 refined 验证帧；人物仍为贴图未改 | **P1（本轮已完成 refined）** |
| 5 | `bamboo_deer_cup` | 竹圆雕卧鹿衔芝杯 | 27,416 | 2.96 | `build_explode.py`、`build_explode_refined.py` | **T18-5 已完成 refined**：18 节点 / 3 移动件 / 30,620 面，1.2–8.2 s 展开、f246–306 停留 2 s、f306–345 复位 1.3 s；`BD_DELAY` 接入驱动器、银箔背面以口沿高亮轮廓近似；模型细节未改（如实记录） | **P1（本轮已完成 refined）** |
| 6 | `bronze_mirror_chariot` | 神人马车画像铜镜 | 66,220 | 9.07 | `build_refined.py` | 单合并网格 **T18-6 已完成结构可编辑性试点**：拆 17 个 `BM_*` 对象（镜体/镜钮/四场景/四乳钉+环/短线/锯齿/绳纹），66,220 面全保留，另存 refined glb + 3 张 1400² 渲染；浮雕造型/贴图未改（仍为剪纸式平顶浮雕） | **P1（本轮已完成试点）** |
| 7 | `celadon_stack_jar` | 青瓷堆塑罐 | 15,728 | 6.84 | `build_refined.py` | **T18-7 已完成精修**：原 7 对象 15,728 面全保留，新增 4 个 `Refined_*` 子对象（60 道瓦垄+瓦当、飞檐/鸱吻卷尾、10 圈人物泥条、5 处露胎片，+6,824 面→总 22,552）；釉面 refined albedo 积釉压深并 pack，另存 refined glb（11 节点/8.01 MB）+ 3 张 1400² 渲染；原资产未改 | **P1（本轮已完成）** |
| 8 | `celadon_crane_ewer` | 越窑双鹤纹壶 | 18,616 | 7.11 | `build_refined.py` | **T18-8 已完成精修**：原单网格拆为 5 个可编辑对象（Body 13,600 / Lid 1,908 / Spout 1,172 / Handle 1,172 / Foot 764 三角面，合计 18,616）；新增几何浅浮雕双鹤流云 `YW_Crane_Pair`（1,064）、盖沿 `YW_LidLip`（160）、流根 `YW_RootBead`（144）→ 总 19,984 ≤2 万；refined albedo 瓜棱凹槽积釉压深并 pack；另存 refined glb（8 节点/7.65 MB）+ 3 张 1400² 渲染；原资产未改 | **P1（本轮已完成）** |
| 9 | `changsha_ewer` | 长沙窑褐彩鱼藻纹执壶 | 27,204 | 5.94 | `build_refined.py` | **T18-9 已完成精修**：原单网格拆 6 个 `CS_*` 对象（13,480 面/27,204 三角面零增零减守恒）；`CS_Spout` 平直着色显八角棱线；refined albedo 清除旧散点并重绘腹前后褐彩鱼藻纹（柔边+晕散）packed；另存 refined glb（6 节点/6.40MB）+ 3 张 1400² 渲染；提示词 1.5 万上限原版已超，按不删面约束保持并记录；原资产未改 | **P1（本轮已完成）** |
| 10 | `bamboo_maitreya` | 圆雕五子戏弥勒 | 27,688 | 9.91 | `build_refined.py` | **T18-10 已完成精修**：原 8 对象 27,688 面逐一未减；新增 6 个 `Refined_*` 子对象共 1,360 面（五童子发髻 400 + 弥勒衣襟/袍纹浅浮衣褶 960）→ 29,048 ≤3 万；refined 2048² albedo/normal/rough（竖向细直竹纤维+斜向刀削浅痕+低对比包浆）packed、不覆盖原 textures；另存 refined glb（14 节点/13.87 MB/3 贴图）+ 3 张 1400² 渲染；原资产未改 | **P1（本轮已完成）** |
| 11 | `pottery_eagle_dou` | 鹰形陶豆 | 26,146 | 7.36 | 无 | 鹰首/羽纹/盘壁衔接为程序化近似，可补细节 | **P2** |
| 12 | `celadon_begonia_cup` | 越窑划花卉海棠杯 | 11,968 | 6.75 | `build_refined.py` | **T18-11 已完成精修**：原单网格 27 连通分量拆 7 个 `YW_*` 对象（11,968 三角面守恒），补原缺失内底 `Refined_BottomCap` 336 面 → 12,304 ≤1.5 万；refined 2048² 秘色青绿/疏细冰裂三贴图 packed、校色去泛白；`M_Celadon_Begonia_Carving` 积釉深色材质使划花/弦纹读作凹刻线；另存 refined glb（8 节点/12.60 MB）+ 3 张 1400² 渲染；原资产未改 | **P2（已完成）** |
| 13 | `celadon_pillow` | 绞胎灵芝纹伏兽脉枕 | 11,732 | 6.76 | 无 | 绞胎嵌片边缘有像素台阶、伏兽细部简化 | **P2** |
| 14 | `celadon_mise_bowl` | 越窑秘色瓷碗 | 10,720 | 6.73 | `build_refined.py` | **T18-12 已完成精修**：原单网格拆 7 个 `YW_*` 对象（釉体 3,800 面/7,600 三角面 + 露胎带 1,000/2,000 + 五支烧泥点各 128/224，10,720 三角面零增零减）；修正内底误上胎 1,200 面、五泥点重叠原点、内底零壁厚共面；内底上抬 4.5 mm 并移正支烧痕；深秘色釉面/极淡冰裂 refined 2048² 三贴图 + 露胎 1024² 细砂/火石红三贴图 packed；另存 refined glb（7 节点/16.66 MB/6 贴图）+ 3 张 1400² 渲染；原资产未改 | **P2（已完成）** |
| 15 | `celadon_lotus_cup_saucer` | 越窑荷叶盏托 | 18,240 | 6.88 | 无 | 开片随机、釉色偏白、卷边/叶脉简化、缺支烧痕 | **P2** |
| 16 | `bamboo_pine_cup` | 竹根圆雕盘松杯 | 21,250 | 5.45 | 无 | 松针/枝干细节有限，杯壁与松干嵌合可在近景加强 | **P2** |
| 17 | `bamboo_brushpot` | 浅刻「蕺山鸟扇」竹笔筒 | 7,788 | 2.67 | 无 | 线画为程序白描图解，造型朴素；可增刻线深浅层次 | **P2** |
| 18 | `wood_clog` | 河姆渡文化木屐（二件） | 21,242 | 9.62 | 无 | 板面凹度浅；两件均为左脚（史实取舍）；木纹/磨痕可细化 | **P2** |
| 19 | `bronze_yue_rowing` | 羽人竞渡纹铜钺 | 4,160 | 6.69 | `build_step1_body.py`、`build_step2_finish.py`、`build_step3_export.py` | 面数最少、纹饰表现偏贴图，可补边缘铸造质感与展陈底座说明 | **P2** |

> 合计 393,190 三角面、GLB 约 114 MB；每目录均有 README 与三视图（部分含拆解验证帧）。另 T23 十二兽首 12 件（100,960 面）为独立批次，已标注 5 件「推测复原，非文物实测」，不在本轮 19 件范围。所有精修均不得减面，因此细节提升优先通过新增局部小件/高亮辅助件或重排动画实现。

## 2. 基线盘点：5 件可拆解实时拆解资产

统计口径：`<id>_explode_meta.json` 的 `parts`、`highlights`、`labels`、`animation`，以及 `*_explode.glb` 文件体积（含 HL 高亮副本）。

| 目录 | 节点数 | 含面数 | 移动件 | 元数据阶段 | 高亮 | 标注 | 时长 | GLB (MB) | 主要改进点 |
| --- | ---: | ---: | ---: | --- | ---: | ---: | ---: | ---: | --- |
| `silver_palace` | 90 | 21,572 | 58 | 1–3 级（4 级台基固定） | 30 | 4 | 15 s / 450 帧 | 4.36 | 同层子阶段错峰、展开线性窗口、停留 3 s、镜头与阈值优化 → **本轮完成 refined** |
| `silver_pagoda` | 340 | 21,152 | 97 | 元数据仅 1 级（由 Tier 空物体分层） | 12 | 2 | 15 s / 450 帧 | 1.26 | 显式分层阶段窗口（塔刹先升 → Tier7..2 逐层 → 垂链外张）、标注可读性、垂链复位防交叉校验 |
| `sedan_chair` | 102 | 23,039 | 64 | 1–4 级 | 21 | 2 | 18 s / 540 帧 | 1.35 | 花板顺时针错峰节奏（显式 `board_stagger` 梯度）、牌楼/围板过渡、预留「可抬」状态镜头与标注 |
| `bamboo_deer_cup` | 18 | 30,620 | 3 | 1–2 级 | 3 | 2 | 12 s / 360 帧 | 3.06 | 微距剖面机位与标注尺寸、银箔背面高亮表达、鹿首分段/细节增强（不删面） |
| `celadon_chicken_ewer` | 12 | 28,216* | 8 | 1–2 级 | 6 | 3 | 12 s / 360 帧 | 7.11 | 优先补模型人物/兽形提梁/颈羽，再细化三阶段顺序与内腔视角；必须保留「盘口无盖、结构分区示意，非实际装配」 |

\* CE 的 `parts` 面数 27,880 未计入 5 个 `CE_Section_*` 断面（140 面）；GLB 总面 28,216。

**共性问题**：① 部分件（尤其 silver_pagoda）靠父级空物体带动，部件级 `stage` 元数据不完整，Unity 逐级展开节奏不够清晰；② 高亮/标注阈值与停留窗口普遍偏短（原 T11 多为 2 s 停留）；③ 素材导出体积受内嵌贴图影响（多数 6–7 MB），本轮不做减面/压缩破坏兼容，只保证新增 refined 版本可独立加载与回退。

## 3. 第一批精修范围与另存/回退策略

### 3.1 策略

- **只增不改旧**：新增文件名统一加 `_refined`（构建脚本 `build_explode_refined.py`、blend `*_explode_refined.blend`、GLB `*_explode_refined.glb`、元数据 `*_explode_refined_meta.json`、验证帧 `*_refined_0N_*.png`）；旧 `*_explode.glb` / `*_explode_meta.json` / 四张验证帧 / 原三张渲染图 / 原 GLB 保持原样，随时可回退。
- **元数据兼容**：`assets/models/_tools/export_explode_unity.py` 增加可选第 4 参数 `SUFFIX`（默认空，原调用完全不变），精修导出传 `_refined`，`exhibit` 仍为原展品 id，Unity 后续可按需切换读取 refined 资产。
- **面数守恒**：原 19 件不删面、不减面；拆解精修新增高亮副本/标注/断面才允许增加少量辅助面，并在 README 记录总数。
- **验收**：Blender CLI 无头重建（`-b <原>.blend --python build_explode_refined.py -- --render-stills`）→ 打印关键帧位移/显隐 → 导出 GLB+meta → 校验魔法数 `glTF`、节点/移动件/标注数、关键阶段窗口、PNG 尺寸与 LFS 属性。

### 3.2 本轮已完成：`silver_palace` 精修试点（T18-1）

| 项目 | T11 原版 | T18 refined |
| --- | --- | --- |
| 结构层级 | 4 级（屋顶组整体同步起步；斗栱额枋同级；柱门窗同级；台基固定） | 4 级不变，新增 `SEQ_DELAY` 同层子阶段：屋面 0 → 檐瓦 0.02 → 戗脊 0.03 → 正脊 0.05 → 鸱吻 0.09 / 匾额 0.02 / 风铃 0.06；额枋 0 → 斗栱 0.05；立柱 0 → 隔扇门 0.04 → 壶门板 0.08 |
| 展开节奏 | 帧 30–270（8 s），窗口 0.46，BEZIER 全段 | 帧 30–225（6.5 s），窗口 0.34，展开段 LINEAR 精确对齐窗口；停留帧 225–315（3 s）；复位帧 315–420（3.5 s，BEZIER 平滑） |
| 位移 | 屋顶 +Z 0.25 / 匾额 −Y 0.08 / 风铃 −Z 0.04 / 斗栱额枋 +Z 0.15 / 柱门窗径向 0.06 / 台基固定 | 完全一致（不改变装配关系与最终展开姿态） |
| 高亮 / 标注 | `ef>0.90` / `ef>0.86` | 提前到 `ef>0.88` / `0.84`，3 s 停留窗内完整可见；30 个高亮件、4 条标注文字/引线/底板不变 |
| 面数 | 21,212 原模型 + 360 高亮辅助 = GLB 21,572 | 21,212 原模型 + 360 高亮辅助 = 21,572（不删面、不减面） |
| 交付文件 | `silver_palace_explode.blend/.glb/_meta.json` + 4 PNG | `build_explode_refined.py`、`silver_palace_explode_refined.blend`（本地忽略）、`silver_palace_explode_refined.glb`、`silver_palace_explode_refined_meta.json`、4 张 `silver_palace_refined_*.png` |
| 验证 | — | 关键帧 f15/60/110/150/225/270/315/360/400/450 位移与显隐校验通过；GLB 魔法数 `glTF`；90 节点 / 58 移动件 / 30 高亮 / 4 标注；4 张 1600×1200 96 spp 验证帧非空 |

**refined 元数据窗口实测**：`SP_Roof_01` ws 0.00/ww 0.35；`SP_Ridge_01` 0.05/0.35；`SP_Chiwen_L` 0.10/0.30；`SP_Beam_01` 0.20/0.35；`SP_Bracket_01` 0.25/0.35；`SP_Column_01` 0.40/0.35；`SP_Door_01` 0.45/0.35；`SP_Humen_01` 0.50/0.30，缓动均为 `ease_out`；默认 `hold_time=3.0`、`reset_time=3.5`。

### 3.2b 本轮已完成：`celadon_chicken_ewer` 精修（T18-2）

| 项目 | T11 原版 | T18-2 refined |
| --- | --- | --- |
| 节点 / 面数 | 23 节点 / 28,216 面（原 27,880 + 断面 140 + 高亮 196） | 23 节点 / 28,216 面（原 27,880 全保留，不删面不减面） |
| 阶段与窗口 | 3 阶段各占 1/3，smoothstep 同步起步 | stage0 0.00–0.28（鸡首 6 件 seq_delay 0–0.035）、stage1 0.30–0.58（提梁）、stage2 0.60–0.88（双系，Lug_02 seq_delay 0.02），ease_out |
| 时间轴 | 30–210 展开（6 s）、210–270 停留（2 s）、270–330 复位（2 s） | 30–204 展开（5.8 s LINEAR）、204–270 停留（2.2 s）、270–336 复位（2.2 s BEZIER）、336–360 收尾 |
| 高亮 / 标注阈值 | `ef>0.90` / `ef>0.86` | `ef>0.88` / `ef>0.84`（停留窗完整显示 3 条标注） |
| 交付 | `*_explode.blend/.glb/_meta.json` + 4 旧 PNG | `build_explode_refined.py`、`*_explode_refined.blend/.glb/_meta.json`、4 张 `celadon_chicken_ewer_refined_*.png` |
| 事实边界 | 结构分区示意，非实际装配；盘口无盖 | 保持；元数据 `fact_note`/`missing_features` 与标题均标注，无 `CE_Lid` |
| 未补项 | 缺人物贴塑、兽形提梁、颈羽/肉垂 | 仍未补（如实记录，不用粗糙几何充数） |

### 3.2c 本轮已完成：`silver_pagoda` 精修（T18-3）

| 项目 | T11 原版 | T18-3 refined |
| --- | --- | --- |
| 节点 / 面数 | 340 节点 / 97 移动件 / 21,152 面（原 9,451 面全保留 + 高亮副本） | 340 节点 / 97 移动件 / 21,152 面（不删面不减面） |
| 阶段元数据 | Tier 空物体 `stage: null`，元数据仅 mesh stage=1 | Tier_7..Tier_2 = stage 1..6、Finial/Ring/Chain = stage 0；均带 axis/window/seq_delay |
| 时间轴 | f30–270 展开（BEZIER 8 s）、f270–330 停留 2 s、f330–420 复位 3 s | f30–255 展开（7.5 s LINEAR）、f255–336 停留 2.7 s、f336–426 复位 3.0 s BEZIER、f426–450 收尾 |
| 塔刹 / 层级 | 塔刹 0–0.25，Tier 窗口 0.50 起点 0.25/0.30/…/0.50 | 塔刹 0–0.26；Tier 窗口 0.35 起点 0.26 + k×0.05333（错峰 12 帧），末层在 ef 0.877 到位 |
| 高亮 / 标注阈值 | `ef>0.90` / `ef>0.86` | `ef>0.88` / `ef>0.84` |
| 交付 | `*_explode.blend/.glb/_meta.json` + 4 旧 PNG | `build_explode_refined.py`、`*_explode_refined.blend/.glb/_meta.json`、4 张 `silver_pagoda_refined_*.png` |

### 3.2d 本轮已完成：`sedan_chair` 精修（T18-4）

| 项目 | T11 原版 | T18-4 refined |
| --- | --- | --- |
| 节点 / 面数 | 102 节点 / 64 移动件 / 23,039 面（原 10,153 面 + 榫头 192 + 高亮等） | 102 节点 / 64 移动件 / 23,039 面（不删面不减面） |
| 同层错峰 | 牌楼同级同步；玻璃随围板；角饰随龙头 | 中央牌楼/魁星 `seq_delay=0.05`（窗口 0.20）；玻璃 `0.025`（窗口 0.225）；角饰 `0.035`（窗口 0.178333）；花板/排穗 `board_stagger=3` 帧 |
| 时间轴 | f60–420 展开、f420–480 停留 2 s、f480–525 复位、f525–540 收尾 | 相同骨架，展开段 LINEAR 精确对齐窗口；相机新增 4/7/11/15 s 中间关键点与停留轻微侧移 |
| 高亮 / 标注阈值 | `ef>0.90` / `ef>0.86` | `ef>0.88` / `ef>0.84`（15 s 停留帧标注无遮挡、不出画） |
| 交付 | `*_explode.blend/.glb/_meta.json` + 4 旧 PNG | `build_explode_refined.py`、`*_explode_refined.blend/.glb/_meta.json`、4 张 `sedan_chair_refined_*.png` |

### 3.2e 本轮已完成：`bamboo_deer_cup` 精修（T18-5）

| 项目 | T11 原版 | T18-5 refined |
| --- | --- | --- |
| 节点 / 面数 | 18 节点 / 3 移动件 / 30,620 面（原 9 网格 27,416 面全保留） | 18 节点 / 3 移动件 / 30,620 面（不删面不减面） |
| 时间轴 | f30–240 展开 7 s、f240–300 停留 2 s、f300–345 复位 1.5 s、f345–360 收尾 | f36–246 展开 7 s（1.2–8.2 s）、f246–306 停留 2 s、f306–345 复位 1.3 s、f345–360 收尾 |
| 子错峰 / 参数 | 无同层延迟属性 | `BD_DELAY=0.0` 接入鹿首/灵芝/银箔驱动器（可调）；`hold_time=2.0`、`reset_time=1.3` |
| 高亮 / 标注阈值 | `ef>0.90` / `ef>0.86` | `ef>0.88` / `ef>0.84`（9.2 s 停留帧两标注无遮挡、不出画） |
| 交付 | `*_explode.blend/.glb/_meta.json` + 4 旧 PNG | `build_explode_refined.py`、`*_explode_refined.blend/.glb/_meta.json`、4 张 `bamboo_deer_cup_refined_*.png` |

**5 件拆解第二轮精修（T18-1–T18-5）至此全部完成**：`silver_palace`、`celadon_chicken_ewer`、`silver_pagoda`、`sedan_chair`、`bamboo_deer_cup` 均有 `build_explode_refined.py`、`*_explode_refined.glb` + `_meta.json` 与 4 张 `*_refined_*.png`；原 T11 产物均未覆盖。

### 3.2f T18-6：T18-1–T18-5 验收汇总与静态模型试点

#### 5 件拆解 refined 验收汇总（拆解第二轮精修 5/5 完成）

| 目录 | 节点 / 移动件 | 三角面（原模型守恒） | 时长 / 关键帧 | 停留 / 复位 | 高亮 / 标注阈值 | refined 交付 | 原 T11 产物 |
|---|---|---|---|---|---|---|---|
| `silver_palace` | 90 / 58 | 21,572（原 21,212 + 高亮 360） | 15 s；f1/30/225/315/420/450 | 3.0 s / 3.5 s | 0.88 / 0.84 | `build_explode_refined.py`、`*_explode_refined.glb` + `_meta.json`、4 张 1600×1200 PNG | 未改动 |
| `celadon_chicken_ewer` | 23 / 9 | 28,216（原 27,880 + 断面 140 + 高亮 196） | 12 s；f1/30/204/270/336/360 | 2.2 s / 2.2 s | 0.88 / 0.84 | 同名模板 + 4 张 1600×1200 PNG；`fact_note` 含「结构分区示意，非实际装配」、无 `CE_Lid` | 未改动 |
| `silver_pagoda` | 340 / 97 | 21,152（原 9,451 + 高亮副本） | 15 s；f1/30/255/336/426/450 | 2.7 s / 3.0 s | 0.88 / 0.84 | 同名模板 + 4 张 1200×1600 PNG | 未改动 |
| `sedan_chair` | 102 / 64 | 23,039（原 10,153 + 榫头 192 + 高亮等） | 18 s；f1/60/420/480/525/540 | 2.0 s / 1.5 s | 0.88 / 0.84 | 同名模板 + 4 张 1600×1200 PNG | 未改动 |
| `bamboo_deer_cup` | 18 / 3 | 30,620（原 27,416 + 高亮副本等） | 12 s；f1/36/246/306/345/360 | 2.0 s / 1.3 s | 0.88 / 0.84 | 同名模板 + 4 张 1600×1200 PNG | 未改动 |

验收核对：5 件均有 `build_explode_refined.py`、`*_explode_refined.glb`（魔数 `glTF`）、`*_explode_refined_meta.json` 与 4 张非空 `*_refined_*.png`；meta 中 `parts`/`moving`/`highlights`/`labels`/关键帧/阈值齐备。T18-1 `silver_palace` 的 refined meta 原缺失 `label_show_ef`/`highlight_show_ef` 字段（脚本常量虽为 0.84/0.88，导出的 `visible_when` 回落到 0.86/0.90），本轮已在 `build_explode_refined.py` 补写控制属性并重导 meta，现统一为 `label_show_ef=0.84`、`highlight_show_ef=0.88`。

#### 静态模型试点：`bronze_mirror_chariot`（T18-6）

- 基线：`bronze_mirror_chariot.blend` 中 `Bronze_Mirror` 单网格 33,526 顶点 / 35,175 多边形 / 66,220 三角面 / 2 材质（`M_Bronze_Mirror_V2`、`M_Mirror_Face.001`）；213 个连通分量。
- 精修：新增 `assets/models/bronze_mirror_chariot/build_refined.py`，按连通分量 + 语义区域拆为 17 个 `BM_*` 对象（镜体 16,512 三角面、镜钮 1,948、四场景 2,672–2,952、四乳钉 1,920×4、四乳钉座环 528×4、短斜线 4,320、锯齿 5,760、绳纹珠 16,464）；`verify faces 35175 / tris 66220 / objects 17` 与原完全一致（不删面不减面）。
- 交付：`bronze_mirror_chariot_refined.glb`（17 节点 / 2 材质 / 3 内嵌贴图 / 9.07 MB）、`bronze_mirror_chariot_refined.blend`（本地忽略）、3 张 `bronze_mirror_chariot_refined_{front,3q,detail}.png`（1400×1400，Cycles 160 spp，AgX）；原 `.glb`（9.51 MB）/三张原图/`textures/` 未改动。

### 3.2g T18-7：`celadon_stack_jar` 静态模型精修第二批

- 原 7 对象（`Jar` 3,264 / `Shoulder_Ring` 1,792 / `Tier1_Figures` 3,724 / `Tier2_Birds_Beasts` 2,608 / `Tier3_Pavilion` 2,260 / `Top_Finial` 384 / `Applique` 1,696 = 15,728 三角面）面数逐一核对未变。
- 新增 4 子对象：`Refined_RoofTiles` 4,320（主楼阁+两小亭 60 道瓦垄 + 60 枚瓦当）、`Refined_RoofEaves` 744（主楼阁四角飞檐/2 脊端鸱吻卷尾 + 两侧小亭外角飞檐/4 卷尾）、`Refined_FigurineCoils` 1,440（10 尊人物根部泥条贴塑圈）、`Refined_ClayChips` 320（肩/肩环/沿口 + 楼阁墙脚 2 处共 5 处露胎片）；新增 6,824 面，总 **22,552 面 ≤ 4.5 万**。
- `M_Celadon_Stack`：由原 albedo 生成 refined 贴图（2048² packed，不覆盖原 textures），按 v 高度带在圈足/肩环/堆塑层/楼阁台基/檐口压深积釉（趋近 `#5C7563`）并叠纵向流釉条纹，`Mix` 系数 0.30→0.22；粗糙度/法线/次表面/清漆不变。
- 交付：`build_refined.py`、`celadon_stack_jar_refined.glb`（11 节点 / 22,552 面 / 2 材质 / 3 内嵌贴图 / 8.01 MB）、`celadon_stack_jar_refined.blend`（本地忽略）、3 张 `celadon_stack_jar_refined_{front,3q,detail}.png`（1400×1400，Cycles 160 spp / AgX / exposure −0.10）；原 glb/3 张原图/textures 未改。

### 3.2h T18-8：`celadon_crane_ewer` 静态模型精修第三批

- 原单网格 `YW_Crane_Ewer`（9,056 面 / 18,616 三角面，11 个连通分量）按提示词分组拆为 5 个可编辑对象并逐一守恒：`YW_Body` 6,800 面/13,600 三角面、`YW_Lid` 774/1,908（含盖体 482 + 宝珠钮 194 + 内子口 98 面）、`YW_Spout` 596/1,172、`YW_Handle` 596/1,172、`YW_Foot` 290/764。
- 新增：`YW_Crane_Pair` 1,064（前后面各 20 条折线经 `ray_cast` 贴体投射成三角截面浅浮雕线，宽 1.1 mm / 高 0.55 mm，深青绿 `M_Celadon_Crane_Relief`）、`YW_LidLip` 160、`YW_RootBead` 144；新增 1,368 面，总 **19,984 <= 2 万上限**。
- 材质：`M_Celadon_Crane_Refined` 使用程序化生成并 packed 的 2048² refined albedo（8 道瓜棱凹槽 u=0/0.125/... 压深积釉趋近 `#5C7A63` + 圈足/肩颈/盖沿轻积釉 + 流釉条纹），粗糙度/法线/次表面/清漆不变；`M_Celadon_Crane_Relief` 共用贴图但 Mix 至深青绿线性色。
- 交付：`build_refined.py`、`celadon_crane_ewer_refined.glb`（8 节点 / 19,984 面 / 2 材质 / 3 内嵌贴图 / 7.65 MB）、`celadon_crane_ewer_refined.blend`（本地忽略）、3 张 `celadon_crane_ewer_refined_{front,3q,detail}.png`（1400×1400，Cycles 160 spp / AgX / exposure −0.12）；原 glb/3 张原图/textures 未改。

### 3.2i T18-9：`changsha_ewer` 静态模型精修第四批

- 基线：原单网格 `CS_Changsha_Ewer` 13,480 面 / 27,204 三角面 / 13 连通分量 / 1 材质 `M_Changsha.004`；原 GLB 6,232,616 bytes（1 节点 / 3 贴图）。
- 拆件（不增不减）：`CS_Body` 8,064 面/16,128 三角面、`CS_Foot` 386/1,020、`CS_Spout` 98/252、`CS_Handle` 860/1,700、`CS_Lug_Front` 2,036/4,052、`CS_Lug_Back` 2,036/4,052，合计 13,480 面 / 27,204 三角面。
- 精修：`CS_Spout` 98 面改平直着色显出八角短流棱线（0 增面）；`M_Changsha_Refined` 生成 2048² packed refined albedo：清除旧散点/团花（lum<0.485 掩膜 1.3%，局部模糊背景软边回填）并在腹前/后 u=0.25/0.75 重绘褐彩鱼藻纹（侧身鱼 + 背/腹/胸鳍 + 眼/鳃/鳞 + 两侧水藻 + 水波弧线 + 气泡，柔边 2 px + 晕散 6 px，褐彩加深 `(0.300,0.160,0.085)`）；rough/normal/次表面/清漆不变。
- 说明：提示词历史三角面上限 1.5 万，原版已 27,204 面，本轮按不删面约束保持 27,204（不删不增），在 README 如实记录。
- 交付：`build_refined.py`、`changsha_ewer_refined.glb`（6 节点 / 27,204 面 / 1 材质 / 3 内嵌贴图 / 6.40 MB）、`changsha_ewer_refined.blend`（本地忽略）、3 张 `changsha_ewer_refined_{front,3q,detail}.png`（1400×1400，Cycles 160 spp / AgX / exposure −0.10）；原 glb/3 张原图/textures 未改。

### 3.2j T18-10：`bamboo_maitreya` 静态模型精修第五批

- 基线：原 8 个模型对象 27,688 三角面（Maitreya 12,186、Belly 4,462、Child_1..5 2,228/1,792/2,324/2,016/2,296、Base 384），2 材质（`M_Bamboo`/`M_Bamboo_Base`）、3 张 2048² 贴图；原 GLB 10,386,172 bytes（8 节点/9.91 MB）。
- 贴图精修（packed，新图像不覆盖原 textures）：`bamboo_maitreya_refined_albedo.png`（4 层竖向细直竹纤维谱 + 170 根暗丝 + 轻微摆动 + 74 道斜向刀削浅痕 + σ=38 低对比包浆斑，以原 albedo 均值 `(0.591,0.487,0.299)` 派生明暗，保持 `#A98B5F` 基调）、`_normal.png`（同高度场梯度，斜率 RMS≈0.38，OpenGL 约定）、`_rough.png`（0.05–0.95）；材质名不变，节点结构/Mix/法线强度保持，两材质共享新图。
- 几何细节（新增 1,360 面 ≤2,312 余量，总 29,048 ≤30,000）：`Refined_Child_{1..5}_HairKnot` 各 80 面（半嵌入头顶小发髻，父级为对应 Child_i）；`Refined_RobeFolds` 960 面（12 段贴面椭球浅浮衣褶：2 条 5 点 V 形衣襟线 + 2 条 3 点肩侧袍纹线，`ray_cast` 贴合 Maitreya 表面，父级 Maitreya）；新件均补圆柱投影 UV 并加入 `Refined_Details` 集合。
- 交付：`build_refined.py`、`bamboo_maitreya_refined.glb`（14 节点 / 29,048 面 / 2 材质 / 3 内嵌贴图 / 13.87 MB）、`bamboo_maitreya_refined.blend`（本地忽略）、3 张 `bamboo_maitreya_refined_front/3q/detail.png`（1400²，Cycles 160 spp / AgX Medium High Contrast / exposure −0.38）；原 glb/3 张原图/textures 未改。

### 3.2k T18-11：`celadon_begonia_cup` 静态模型精修第六批

- 盘点结论：原 P1（1–10）已全部完成；剩余 11–19 号为 P2。快速盘点候选中：`celadon_begonia_cup` 11,968 面/单网格 27 连通分量/预算 1.5 万，`celadon_mise_bowl` 10,720 面/单网格（釉+露胎 2 材质），`celadon_lotus_cup_saucer` 18,240 面/2 对象，`pottery_eagle_dou` 26,146 面/7 对象，`bamboo_pine_cup` 21,250 面/7 对象（`Needles` 无 UV、贴图 1024²）；本轮选 `celadon_begonia_cup`（拆件+釉面校色+缺失内底补全的收益/风险比最佳）。
- 基线：`YW_Begonia_Cup.001` 5,984 面 / 11,968 三角面 / 6,294 顶点 / 27 连通分量 / 1 材质 `M_Celadon_Begonia.001` / 3 张 2048² 贴图；原 GLB 7,078,108 bytes（1 节点/3 images）；原三图 1,799,094 / 1,930,230 / 1,886,843 bytes。
- 拆件（面数守恒）：`YW_Cup_Body` 3,360 面/6,720 三角面、`YW_Foot_Ring` 320/640、`YW_StringLine` 960/1,920、`YW_Flower_Front/Back/Left/Right` 各 336/672；新增 `Refined_BottomCap` 336 三角面（48 边×4 环浅碟，BVH 扫描内壁下缘 z 0.0047–0.0063、中心 z 0.00391、搭接 1.5 mm）→ 总 12,304 ≤15,000。
- 材质/贴图：`M_Celadon_Begonia_Refined`（原材质改名）Mix Factor 0.34→0.25、B 改为线性 `(0.125,0.225,0.150)`，Normal 强度 0.10→0.35；新 packed 2048² `celadon_begonia_cup_refined_{albedo,normal,rough}.png`（原 albedo r=18 模糊去密裂 + 压深 `(0.78,0.89,0.83)` + σ46 积釉斑 + σ9.5/3.3 等值线冰裂；法线斜率 RMS 0.12；rough 0.40+0.30crack+…）；新增 `M_Celadon_Begonia_Carving`（Mix 0.55、深青绿 B `(0.050,0.105,0.068)`、rough 0.06–0.20、coat 0.42）赋弦纹与四朵划花。
- 交付：`build_refined.py`、`celadon_begonia_cup_refined.glb`（8 节点 / 12,304 面 / 2 材质 / 3 内嵌贴图 / 12.60 MB）、`celadon_begonia_cup_refined.blend`（本地忽略）、3 张 `celadon_begonia_cup_refined_{front,3q,detail}.png`（1400²，Cycles 160 spp / AgX Medium High Contrast / exposure −0.12）；原 glb/3 图/textures 未改。

### 3.2l T18-12：`celadon_mise_bowl` 静态模型精修第七批

- 基线：`YW_Mise_Bowl.001` 单网格 5,440 面 / 10,720 三角面 / 5,370 顶点 / 6 连通分量（杯体 4,800 面/9,600 三角面 + 5 枚支烧泥点各 128 面/224 三角面；釉材质 2,600 面/5,200 三角面、胎材质 2,840 面/5,520 三角面）；原 GLB 7,054,800 bytes（1 节点/2 材质/3 images）；原三图 1,778,944 / 1,911,101 / 1,752,375 bytes。
- 发现并修正的原缺陷（不删面）：① 内底朝上 1,200 面/2,400 三角面被按高度误赋露胎材质 → 归回釉面；② 5 枚泥点全部重叠于原点 → 移正到 r=20 mm 五等分环、XY×0.85、z 贴合内底表面（中心 z≈0.0034）；③ 内底中心 z=0 与器底/展台共面（零壁厚） → 内底 1,200 顶点按 `dz=4.5 mm×(1−(r/27.5 mm)²)` 平滑上抬，中心 z=0.0045。
- 拆件：`YW_Bowl_Glaze` 3,800 面/7,600 三角面、`YW_Foot_Band` 1,000/2,000、`YW_SpurMark_01..05` 各 128/224；合计 5,440 面 / 10,720 三角面（零增零减，预算 12,000）。
- 材质/贴图：`M_Mise_Glaze_Refined`（Mix Factor 0.26、B 线性 `(0.095,0.176,0.114)`、Normal 0.30）+ 2048² packed albedo/normal/rough（σ48 积釉、σ11/3.6 等值线冰裂 alpha 0.32，压深 `(.73,.85,.79)`）；`M_Mise_Biscuit_Refined` 改为 1024² packed 细砂/火石红 albedo/normal/rough（基色 #9D8F7B）；露胎带与支烧泥点共用。
- 交付：`build_refined.py`、`celadon_mise_bowl_refined.glb`（7 节点 / 10,720 面 / 2 材质 / 6 内嵌贴图 / 16.66 MB）、`celadon_mise_bowl_refined.blend`（本地忽略）、3 张 `celadon_mise_bowl_refined_{front,3q,detail}.png`（1400²，Cycles 160 spp / AgX / exposure −0.12）；原 glb/3 图/textures 未改。

### 3.3 后续批次建议顺序

1. ~~**T18-2 `celadon_chicken_ewer`**~~ ✅ **已完成（2026-12-16）**：`build_explode_refined.py`、`celadon_chicken_ewer_explode_refined.glb` + `_meta.json`、4 张 `celadon_chicken_ewer_refined_*.png`；三阶段窗口 0–0.28 / 0.30–0.58 / 0.60–0.88，同层 `seq_delay`（鸡首组 0–0.035、`CE_Lug_02` 0.02），展开帧 30–204 LINEAR、停留 204–270（2.2 s）、复位 270–336 BEZIER；23 节点 / 9 移动件 / 28,216 面（原 27,880 全保留 + 断面 140 + 高亮 196 ≤3 万）；原模型人物提梁/颈羽仍未补（元数据 `missing_features` 如实记录），盘口无盖、结构分区示意声明保留。
2. ~~**T18-3 `silver_pagoda`**~~ ✅ **已完成（2026-12-16）**：`build_explode_refined.py`、`silver_pagoda_explode_refined.glb` + `_meta.json`、4 张 `silver_pagoda_refined_*.png`；450 帧：f30–255 LINEAR 展开（塔刹 ef 0–0.26 先升、Tier7→Tier2 窗口 0.35 错峰 12 帧到 ef 0.877）、f255–336 停留 2.7 s（高亮 0.88/标注 0.84）、f336–426 BEZIER 复位、f426–450 收尾；340 节点 / 97 移动件 / 21,152 面（原 9,451 面全保留 + 高亮副本）；导出工具补齐空物体/网格 stage/axis/seq_delay 字段。
3. ~~**T18-4 `sedan_chair`**~~ ✅ **已完成（2026-12-16）**：`build_explode_refined.py`、`sedan_chair_explode_refined.glb` + `_meta.json`、4 张 `sedan_chair_refined_*.png`；18 s/540 帧，f60–420 LINEAR 展开（牌楼中央/魁星 +0.05 ef、玻璃 +0.025、角饰 +0.035，花板顺时针 3 帧错峰、排穗 +0.05 m），f420–480 停留 2 s（高亮 0.88/标注 0.84），f480–525 BEZIER 复位；102 节点 / 64 移动件 / 23,039 面（原 10,153 面全保留）。
4. ~~**T18-5 `bamboo_deer_cup`**~~ ✅ **已完成（2026-12-16）**：`build_explode_refined.py`、`bamboo_deer_cup_explode_refined.glb` + `_meta.json`、4 张 `bamboo_deer_cup_refined_*.png`；12 s/360 帧：f36–246 LINEAR（鹿首 +0.04/+0.015、灵芝再 +0.02、银箔 +0.035）、f246–306 停留 2 s（高亮 0.88/标注 0.84）、f306–345 BEZIER 复位 1.3 s；18 节点 / 3 移动件 / 30,620 面（原 27,416 面全保留）；`BD_DELAY` 接入驱动器。
5. ~~**T18-6 验收汇总 + 静态模型试点**~~ ✅ **已完成（2026-12-16）**：5 件 refined 资产验收全部通过（含修正 T18-1 `silver_palace` refined meta 阈值字段为 0.84/0.88）；静态模型试点 `bronze_mirror_chariot` 拆为 17 个 `BM_*` 对象，66,220 面全保留，另存 `bronze_mirror_chariot_refined.glb` + 3 张 1400² 渲染。
6. ~~**T18-7 静态模型精修第二批**~~ ✅ **已完成（2026-12-16）**：`celadon_stack_jar` 原 7 对象 15,728 面全保留，新增 `Refined_RoofTiles`（4,320）/`Refined_RoofEaves`（744）/`Refined_FigurineCoils`（1,440）/`Refined_ClayChips`（320），总 22,552 面；釉面 refined albedo 积釉压深并 pack；另存 `celadon_stack_jar_refined.glb`（11 节点/8.01 MB）+ 3 张 1400² 渲染。
7. ~~**T18-8 静态模型精修第三批**~~ ✅ **已完成（2026-12-16）**：`celadon_crane_ewer` 原单网格拆为 5 个可编辑对象（18,616 面守恒），新增 `YW_Crane_Pair`（几何浅浮雕双鹤流云 1,064）/`YW_LidLip`（160）/`YW_RootBead`（144）→ 总 19,984 ≤2 万；refined albedo 瓜棱凹槽积釉压深；另存 `celadon_crane_ewer_refined.glb`（8 节点/7.65 MB）+ 3 张 1400² 渲染。
8. ~~**T18-9 静态模型精修第四批**~~ ✅ **已完成（2026-12-16）**：`changsha_ewer` 原单网格拆 6 个 `CS_*` 对象（13,480 面/27,204 三角面零增零减）；`CS_Spout` 平直着色显八角棱线；refined albedo 清旧散点并重绘腹前后褐彩鱼藻纹（柔边+晕散）packed；另存 `changsha_ewer_refined.glb`（6 节点/6.40 MB）+ 3 张 1400² 渲染。
9. ~~**T18-10 静态模型精修第五批**~~ ✅ **已完成（2026-12-16）**：`bamboo_maitreya` 原 8 对象 27,688 面守恒 + 6 个 `Refined_*` 子对象 1,360 面 → 29,048 ≤3 万（五童子发髻 + 弥勒 V 形衣襟/袍纹浅浮衣褶）；refined 2048² 竖向竹纤维/刀削浅痕/包浆三贴图 packed；另存 `bamboo_maitreya_refined.glb`（14 节点/13.87 MB）+ 3 张 1400² 渲染。
10. ~~**T18-11 静态模型精修第六批**~~ ✅ **已完成（2026-12-16）**：经盘点确认原 P1（1–10）已全部完成，剩余 11–19 号为 P2；选 `celadon_begonia_cup`：原单网格拆 7 个 `YW_*` 对象（11,968 面守恒）+ 补缺失内底 `Refined_BottomCap` 336 面 → 12,304 ≤15,000；refined 2048² 秘色青绿/疏细冰裂三贴图 packed + Mix 校色去泛白；`M_Celadon_Begonia_Carving` 深色积釉材质赋划花/弦纹；另存 `celadon_begonia_cup_refined.glb`（8 节点/12.60 MB）+ 3 张 1400² 渲染。
11. ~~**T18-12 静态模型精修第七批**~~ ✅ **已完成（2026-12-16）**：`celadon_mise_bowl` 原单网格拆 7 个 `YW_*` 对象（釉体 3,800 面/7,600 三角面、露胎带 1,000/2,000、五支烧泥点各 128/224 → 10,720 面守恒）；修正内底误上胎 1,200 面、五泥点重叠原点、内底零壁厚 z=0 共面（内底平滑上抬 4.5 mm、泥点移正至 r=20 mm 五等分环）；深秘色釉面/极淡冰裂 2048² + 细砂火石红胎质 1024² 共 6 贴图 packed；另存 `celadon_mise_bowl_refined.glb`（7 节点/16.66 MB）+ 3 张 1400² 渲染。
12. **T18-13 静态模型精修第八批**：按第 1 节继续剩余 P2 件，优先 `celadon_pillow`（绞胎灵芝纹伏兽脉枕，11,732 面；可先查连通分量/贴图台阶与伏兽细节），其次 `celadon_lotus_cup_saucer` / `bamboo_pine_cup` / `pottery_eagle_dou` / `bamboo_brushpot` / `wood_clog` / `bronze_yue_rowing`；不删面、不覆盖原资产，沿用另存/对照/校验/README 模板。

## 4. 风险与依赖

- 精修脚本直接读取原 `.blend`，**修改脚本时不得改动源对象坐标/拓扑**；另存 refined `.blend` 且 `.blend` 被 `.gitignore` 忽略，仅本地保留（文档写明可由脚本重建）。
- 新增高亮/断面辅助面会略增 GLB 面数，须在 README 注明「原模型面数守恒 + 辅助面增量」，不得把辅助面算作模型减面或替换。
- Unity 编辑器当前被 PID 33236 占用（旧记录 PID 23584 已过期），无法 batchmode/Play 验证；合并远端后 T12 入口缺失且未重跑完整 Play；refined meta 的拟合窗口由导出脚本逐件采样生成，已通过数值校验，但真机/Unity 播放仍列待手测项。
- 未经用户确认不删除旧 `*_explode.*` 与旧展示页；refined 资产与旧版并行，后续再由用户确认切换。