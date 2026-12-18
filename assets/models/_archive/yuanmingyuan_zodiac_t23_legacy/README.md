# 圆明园十二兽首铜像（T23 · 12 件）

> **项目定位**：圆明园海晏堂十二生肖兽首铜像的**教学示意三维建模**，依据公开实拍新闻图片、公开资料与 `assets/models/模型提示词/圆明园十二兽首铜像_建模提示词.md` 制作；**不是文物扫描件，也不代表馆方官方复原或结论**。尺寸除马首为公开实测值外，其余均为**示意值**，不可作为文物实测数据引用。
>
> **事实边界（必须遵守）**：7 件已回归原件（鼠、牛、虎、兔、马、猴、猪）按公开实拍特征写实建模；5 件原件下落不明（**龙、蛇、羊、鸡、狗**）为**艺术化推测复原**（龙首 2018 年疑似拍品未获官方证实），相关 README、模型说明与后续展签必须醒目标注「**推测复原，非文物实测**」。

## 一、12 件总表（按十二生肖顺序）

| 生肖 | 目录 | 中文名 | 事实状态 | 对象前缀 | 对象数 | 三角面 | 尺寸 宽X×深Y×高Z（m） | GLB | 三视图 | 说明 |
| --- | --- | --- | --- | --- | ---: | ---: | --- | --- | --- | --- |
| 子鼠 | `rat/` | 鼠首 | 已回归原件 · 中国国家博物馆藏 | `ZS_Rat` | 10 | 6,936 | 0.250×0.320×0.420 | `rat/圆明园十二兽首_鼠首.glb` | `rat_{full,3q,detail}.png` | [README](rat/README.md) |
| 丑牛 | `ox/` | 牛首 | 已回归原件 · 保利艺术博物馆藏 | `ZS_Ox` | 12 | 7,152 | 0.400×0.320×0.420 | `ox/圆明园十二兽首_牛首.glb` | `ox_{full,3q,detail}.png` | [README](ox/README.md) |
| 寅虎 | `tiger/` | 虎首 | 已回归原件 · 保利艺术博物馆藏 | `ZS_Tiger` | 12 | 6,960 | 0.360×0.360×0.440 | `tiger/圆明园十二兽首_虎首.glb` | `tiger_{full,3q,detail}.png` | [README](tiger/README.md) |
| 卯兔 | `rabbit/` | 兔首 | 已回归原件 · 中国国家博物馆藏 | `ZS_Rabbit` | 12 | 6,536 | 0.220×0.300×0.450 | `rabbit/圆明园十二兽首_兔首.glb` | `rabbit_{full,3q,detail}.png` | [README](rabbit/README.md) |
| 辰龙 | `dragon/` | 龙首 | ⚠️ **推测复原，非文物实测**（原件下落不明） | `ZS_Dragon` | 16 | 12,328 | 0.340×0.360×0.460 | `dragon/圆明园十二兽首_龙首.glb` | `dragon_{full,3q,detail}.png` | [README](dragon/README.md) |
| 巳蛇 | `snake/` | 蛇首 | ⚠️ **推测复原，非文物实测**（原件下落不明） | `ZS_Snake` | 15 | 8,408 | 0.260×0.340×0.420 | `snake/圆明园十二兽首_蛇首.glb` | `snake_{full,3q,detail}.png` | [README](snake/README.md) |
| 午马 | `horse/` | 马首 | 已回归原件 · 圆明园管理处藏（**有实测**） | `ZS_Horse` | 11 | 9,168 | **0.273×0.407×0.393**（长40.7×宽27.3×高39.3 cm） | `horse/圆明园十二兽首_马首.glb` | `horse_{full,3q,detail}.png` | [README](horse/README.md) |
| 未羊 | `goat/` | 羊首 | ⚠️ **推测复原，非文物实测**（原件下落不明） | `ZS_Goat` | 14 | 11,064 | 0.340×0.330×0.450 | `goat/圆明园十二兽首_羊首.glb` | `goat_{full,3q,detail}.png` | [README](goat/README.md) |
| 申猴 | `monkey/` | 猴首 | 已回归原件 · 保利艺术博物馆藏 | `ZS_Monkey` | 12 | 7,256 | 0.210×0.300×0.430 | `monkey/圆明园十二兽首_猴首.glb` | `monkey_{full,3q,detail}.png` | [README](monkey/README.md) |
| 酉鸡 | `rooster/` | 鸡首 | ⚠️ **推测复原，非文物实测**（原件下落不明） | `ZS_Rooster` | 12 | 9,056 | 0.220×0.300×0.420 | `rooster/圆明园十二兽首_鸡首.glb` | `rooster_{full,3q,detail}.png` | [README](rooster/README.md) |
| 戌狗 | `dog/` | 狗首 | ⚠️ **推测复原，非文物实测**（原件下落不明） | `ZS_Dog` | 16 | 8,480 | 0.260×0.320×0.430 | `dog/圆明园十二兽首_狗首.glb` | `dog_{full,3q,detail}.png` | [README](dog/README.md) |
| 亥猪 | `pig/` | 猪首 | 已回归原件 · 保利艺术博物馆藏 | `ZS_Pig` | 13 | 7,616 | 0.280×0.360×0.420 | `pig/圆明园十二兽首_猪首.glb` | `pig_{full,3q,detail}.png` | [README](pig/README.md) |

合计：**12 件**（7 件已回归原件 + 5 件推测复原）· **100,960 三角面** · 12 个 `.glb` · 36 张 1400×1000 视图（每件 `_full` / `_3q` / `_detail`）· 12 份单件 README。`.blend` 源文件被 `.gitignore` 忽略，仅本地保留。

## 二、统一规格

- **坐标**：米制，Z 轴向上，**正面朝 +Y**，原点在颈部底面中心（颈底 Z=0，X 居中）；左右以兽首自身左右命名（面向 +Y 时右侧 = +X，左侧 = −X）。
- **结构**：中空外壳 + 内壁空腔，壁厚约 6 mm（示意值）；真实空腔连通「口部喷水孔 → 口腔 → 颈部底口」，独立 `*_Cavity` 内壳 + 底口/口部环缘 + `*_Spout` 外翻喷口。
- **对象**：统一 `ZS_<Zodiac>_*` 前缀（`Head`、`Neck`、`Cavity`、`Spout`、`Ear_L/R`、`Eye_L/R`、`Nostril_L/R` 等，按件增加 `Horn`/`Mane`/`Whisker`/`Tusk`/`Comb`/`Wattle`/`Mark` 等）；不删面、不减件。
- **材质（全场共享 3 个）**：`M_Bronze_Skin`（红铜深褐 #3A–#40 系，金属度 0.94、粗糙度 0.44，带铜锈/砂眼噪声凹凸与铜色渐变）、`M_Bronze_Interior`（内壁/鼻孔暗褐、粗糙度 0.70）、`M_Bronze_Eye`（眼/牙/角须等略亮金属，粗糙度 0.28）。不新建材质副本。
- **面数上限**：马/虎/龙/蛇/羊/牛/猪 ≤3.0 万、鸡/狗 ≤2.8 万、猴 ≤2.6 万、兔 ≤2.4 万、鼠 ≤2.2 万；全部合格（详见各件 README）。
- **渲染**：每件 3 张 1400×1000，Cycles CPU / 96 spp / AgX Medium High Contrast / 85 mm，深蓝灰渐变背景 + 顶光/主辅/轮廓三灯（`make_backdrop_and_lights()` 摄影棚模板）。
- **glb 导出**：仅导出 `ZS_*` 模型对象（`export_yup=True`、`use_selection=True`、`export_apply=True`、`export_materials='EXPORT'`），**不含相机、灯光、背景/展台**；内嵌 3 材质。

## 三、可复现构建

脚本：[`build_zodiac.py`](build_zodiac.py)（Blender 5.3，无头运行；支持 `horse|ox|rat|tiger|rabbit|monkey|pig|dragon|snake|goat|rooster|dog|all`）。

```powershell
# 单件重建 + 正式渲染（覆盖该件本地 .blend/.glb 与三视图）
& "I:\soft\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup --python build_zodiac.py -- --piece rat --render
# 仅小样预览（700×500，16 spp，生成 <piece>_preview_*.png）
& "I:\soft\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup --python build_zodiac.py -- --piece dragon --render --preview
# 全部 12 件重建（耗时长，按需使用）
& "I:\soft\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup --python build_zodiac.py -- --piece all --render
```

脚本包含：椭圆截面 Catmull-Rom 放样中空头颈外壳（`build_head_and_cavity`）、内壁空腔与环缘、共享材质与摄影棚、扫掠耳/角/须/鬃/牙/羽（`make_ear` / `add_sweep` / `combine_tubes` / `merge_sweeps` / `combine_ellipsoids`）及各生肖 `build_*()` 与机位表。

## 四、验收记录（T23d）

- 12 个目录各含 1 个 `.glb`（共 12）+ 3 张 `{dir}_{full,3q,detail}.png`（共 36）+ `README.md`：全部存在，PNG 均 1400×1000 且 >100 KB。
- 12 个 glb：魔数均为 `glTF`；节点全部为 `ZS_*` 模型节点（无相机/灯光/其他节点）；各含 3 个共享材质（`M_Bronze_Skin`/`M_Bronze_Interior`/`M_Bronze_Eye`）；三角面数全部低于对应上限（最高龙首 12,328 ≤ 30,000）。
- 单件 README：7 件已回原件首段含「已回归原件」事实说明；5 件推测复原首段与标题均含「推测复原，非文物实测」。
- 复现性：临时目录复制 `build_zodiac.py` 单独运行 `--piece rat` 与 `--piece dog` 可正常重建（输出统计与入库数据一致，不触碰仓库文件）。
- 未改动后端/Unity 代码与现有 19 件宁波博物馆资产；12 件尚未加入 `backend/content/exhibits.json`，接入后端/展厅编排另议（见本地 `RSI/后续制作计划.md`）。

## 五、已知不足与后续

- 全部为**程序化简化写实**模型（放样外壳 + 扫掠/椭球配件），非高精度雕塑或文物扫描复刻；毛流、鳞片、皱褶等微细节仅作体块/局部浅浮雕表达。
- 除马首外尺寸均为示意值；5 件推测复原仅作艺术化设计参考，不代表历史原貌定论。
- 后续如接入展厅：需在 T20/T19 体系下补充展签与事实标注（推测复原醒目标识）、按件按需加载与 `.glb` 性能评估；本轮不改清单与后端。
