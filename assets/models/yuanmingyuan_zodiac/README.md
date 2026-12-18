# 圆明园十二兽首铜像（T24 / 用户提供雕塑转换版）

> **项目定位**：本套 12 件兽首由用户提供的现成 `assets/十二生肖雕塑.blend`（3d66 来源，本地保留、按 `.gitignore` 不入库）只读转换导出，用于 NB9 教学示意展厅；**不是文物扫描件，也不是馆方官方复原**。
> **事实边界**：鼠、牛、虎、兔、马、猴、猪按「已回归原件」主题展示；龙、蛇、羊、鸡、狗原件下落不明，相关说明与展签必须保留「**推测复原，非文物实测**」标注。本套为雕塑源文件转换，尺寸仅为展厅统一展示高度（0.44 m），不代表文物实测尺寸。

合计 **12 件** · **532,103 三角面** · **100.39 MB GLB** · 每件 1 个网格节点、1 个材质、3 张内嵌贴图（基色/法线等）+ 3 张 1000×750 预览图（`full`/`3q`/`detail`）。旧版 T23 十二兽首已完整归档到 [`assets/models/_archive/yuanmingyuan_zodiac_t23_legacy/`](../_archive/yuanmingyuan_zodiac_t23_legacy/) 未删除。

## 一、12 件总表（按十二生肖顺序）

| # | 生肖 | 中文名 | 目录 | 源对象（`assets/十二生肖雕塑.blend`） | 三角面 | 展示尺寸 宽×深×高（m） | GLB | 预览图 |
| ---: | --- | --- | --- | --- | ---: | --- | --- | --- |
| 1 | 子鼠 | 鼠首（已回归原件主题） | `rat/` | `3d66-Editable_Poly-31475929-010` | 45,000 | 0.349×0.499×0.440 | `rat/zodiac_rat.glb` | `rat/zodiac_rat_{full,3q,detail}.png` |
| 2 | 丑牛 | 牛首（已回归原件主题） | `ox/` | `3d66-Editable_Poly-31475929-003` | 45,000 | 0.471×0.499×0.440 | `ox/zodiac_ox.glb` | `ox/zodiac_ox_{full,3q,detail}.png` |
| 3 | 寅虎 | 虎首（已回归原件主题） | `tiger/` | `3d66-Editable_Poly-31475529-009` | 44,998 | 0.328×0.371×0.440 | `tiger/zodiac_tiger.glb` | `tiger/zodiac_tiger_{full,3q,detail}.png` |
| 4 | 卯兔 | 兔首（已回归原件主题） | `rabbit/` | `3d66-Editable_Poly-31475929-004` | 44,999 | 0.370×0.801×0.440 | `rabbit/zodiac_rabbit.glb` | `rabbit/zodiac_rabbit_{full,3q,detail}.png` |
| 5 | 辰龙 | 龙首（推测复原主题） | `dragon/` | `3d66-Editable_Poly-31475529-002` | 37,106 | 0.243×0.478×0.440 | `dragon/zodiac_dragon.glb` | `dragon/zodiac_dragon_{full,3q,detail}.png` |
| 6 | 巳蛇 | 蛇首（推测复原主题） | `snake/` | `3d66-Editable_Poly-31475929-007` | 45,000 | 0.281×0.706×0.440 | `snake/zodiac_snake.glb` | `snake/zodiac_snake_{full,3q,detail}.png` |
| 7 | 午马 | 马首（已回归原件主题） | `horse/` | `3d66-Editable_Poly-31475529-013` | 45,000 | 0.353×0.459×0.440 | `horse/zodiac_horse.glb` | `horse/zodiac_horse_{full,3q,detail}.png` |
| 8 | 未羊 | 羊首（推测复原主题） | `goat/` | `3d66-Editable_Poly-31475929-008` | 45,000 | 0.525×0.511×0.440 | `goat/zodiac_goat.glb` | `goat/zodiac_goat_{full,3q,detail}.png` |
| 9 | 申猴 | 猴首（已回归原件主题） | `monkey/` | `3d66-Editable_Poly-31475529-006` | 45,000 | 0.400×0.414×0.440 | `monkey/zodiac_monkey.glb` | `monkey/zodiac_monkey_{full,3q,detail}.png` |
| 10 | 酉鸡 | 鸡首（推测复原主题） | `rooster/` | `3d66-Editable_Poly-31475529-011` | 45,000 | 0.219×0.381×0.440 | `rooster/zodiac_rooster.glb` | `rooster/zodiac_rooster_{full,3q,detail}.png` |
| 11 | 戌狗 | 狗首（推测复原主题） | `dog/` | `3d66-Editable_Poly-31475529-005` | 45,000 | 0.394×0.544×0.440 | `dog/zodiac_dog.glb` | `dog/zodiac_dog_{full,3q,detail}.png` |
| 12 | 亥猪 | 猪首（已回归原件主题） | `pig/` | `3d66-Editable_Poly-31475929-012` | 45,000 | 0.374×0.535×0.440 | `pig/zodiac_pig.glb` | `pig/zodiac_pig_{full,3q,detail}.png` |

## 二、导出规格与可复现脚本

- **来源**：`assets/十二生肖雕塑.blend`（105,961,381 bytes；25 网格=12 兽首+12 底座+1 地面，569,643 三角面；19 个 VRay 材质、48 张 packed 贴图；无相机/灯光/动作）。本套只导出 12 个兽首，**不含源底座与背景地面**，原几何不删面、不改拓扑。
- **变换**：源场景数值为数百至数千（单位显示米，需缩放）；每件仅做刚体变换：绕 Z 旋转 180°（源正面 -Y → 目标正面 **+Y**）、按包围盒高度统一缩放到 **0.44 m**、XY 居中、底面对齐 Z=0；导出 `export_yup=True` 仅模型节点（节点名 `ZS_<Animal>_Sculpt`）。
- **导出脚本**：[`export_from_sculpture.py`](export_from_sculpture.py)（Blender 5.3 无头只读，不保存源 `.blend`）：
  ```powershell
  & "I:\soft\Blender Foundation\Blender 5.3\blender.exe" -b assets/十二生肖雕塑.blend --python assets/models/yuanmingyuan_zodiac/export_from_sculpture.py -- --out assets/models/yuanmingyuan_zodiac
  ```
- **预览渲染脚本**：[`render_previews.py`](render_previews.py)（Cycles CPU / 12 spp / AgX / 1000×750 小样；可在后续替换为更高采样正式图）。
- **导出清单**：`sculpture_export_manifest.json` 记录对象→生肖映射、源对象名、面数、尺寸、缩放与材质名。

## 三、对象→生肖映射

| 生肖 | 源对象 | 材质 |
| --- | --- | --- |
| 鼠首 (`rat`) | `3d66-Editable_Poly-31475929-010` | `3d66-VRayMtl-31475929-022` |
| 牛首 (`ox`) | `3d66-Editable_Poly-31475929-003` | `3d66-VRayMtl-31475929-020` |
| 虎首 (`tiger`) | `3d66-Editable_Poly-31475529-009` | `3d66-VRayMtl-31475529-023` |
| 兔首 (`rabbit`) | `3d66-Editable_Poly-31475929-004` | `3d66-VRayMtl-31475929-023` |
| 龙首 (`dragon`) | `3d66-Editable_Poly-31475529-002` | `3d66-VRayMtl-31475529-027` |
| 蛇首 (`snake`) | `3d66-Editable_Poly-31475929-007` | `3d66-VRayMtl-31475929-021` |
| 马首 (`horse`) | `3d66-Editable_Poly-31475529-013` | `3d66-VRayMtl-31475529-024` |
| 羊首 (`goat`) | `3d66-Editable_Poly-31475929-008` | `3d66-VRayMtl-31475929-024` |
| 猴首 (`monkey`) | `3d66-Editable_Poly-31475529-006` | `3d66-VRayMtl-31475529-019` |
| 鸡首 (`rooster`) | `3d66-Editable_Poly-31475529-011` | `3d66-VRayMtl-31475529-025` |
| 狗首 (`dog`) | `3d66-Editable_Poly-31475529-005` | `3d66-VRayMtl-31475529-018` |
| 猪首 (`pig`) | `3d66-Editable_Poly-31475929-012` | `3d66-VRayMtl-31475929-025` |

## 四、接入状态

- 已进入主清单 `backend/content/exhibits.json`（version 7），展品 id 为 `zodiac_rat`、`zodiac_ox`、…、`zodiac_pig`；模型路径 `yuanmingyuan_zodiac/<animal>/zodiac_<animal>.glb`，封面为对应 `*_full.png`。
- 每件 45,000 面（龙首 37,106、虎 44,998、兔 44,999、马 45,000 等，合计 532,103 面），单件 GLB 约 7.8–9.6 MB；高面数模型的运行性能与展厅落位/批次在阶段 B 统一验证与调整。
- 旧版 T23 归档保留在 `assets/models/_archive/yuanmingyuan_zodiac_t23_legacy/`；原文件未删除，`assets/十二生肖雕塑.blend` 本地保留不入库。

## 五、单件说明

- [`rat/README.md`](rat/README.md)：鼠首（源对象 `3d66-Editable_Poly-31475929-010`）
- [`ox/README.md`](ox/README.md)：牛首（源对象 `3d66-Editable_Poly-31475929-003`）
- [`tiger/README.md`](tiger/README.md)：虎首（源对象 `3d66-Editable_Poly-31475529-009`）
- [`rabbit/README.md`](rabbit/README.md)：兔首（源对象 `3d66-Editable_Poly-31475929-004`）
- [`dragon/README.md`](dragon/README.md)：龙首（源对象 `3d66-Editable_Poly-31475529-002`）
- [`snake/README.md`](snake/README.md)：蛇首（源对象 `3d66-Editable_Poly-31475929-007`）
- [`horse/README.md`](horse/README.md)：马首（源对象 `3d66-Editable_Poly-31475529-013`）
- [`goat/README.md`](goat/README.md)：羊首（源对象 `3d66-Editable_Poly-31475929-008`）
- [`monkey/README.md`](monkey/README.md)：猴首（源对象 `3d66-Editable_Poly-31475529-006`）
- [`rooster/README.md`](rooster/README.md)：鸡首（源对象 `3d66-Editable_Poly-31475529-011`）
- [`dog/README.md`](dog/README.md)：狗首（源对象 `3d66-Editable_Poly-31475529-005`）
- [`pig/README.md`](pig/README.md)：猪首（源对象 `3d66-Editable_Poly-31475929-012`）
