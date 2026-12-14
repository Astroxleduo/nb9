# 行星齿轮减速器（Sculta 生成）

用 Sculta（纯 Rust 无头建模引擎）参数化生成的行星齿轮减速器展品模型，11 个命名零件，可直接导入 Unity 做拆装演示。

![剖切版预览](gearbox_cutaway.png)

## 文件清单

| 文件 | 说明 |
| --- | --- |
| `planetary_gearbox.sculta` | 生成脚本（Sculta-Pipe，mm 单位），可改参数重新生成 |
| `gearbox_cutaway.glb` | 剖切版模型（切掉 x>0, y<0 象限，露出内部啮合） |
| `gearbox_cutaway.png` | 剖切版 4 视图渲染（零 GPU） |
| `gearbox_cutaway.svg` | 剖切版带尺寸标注的工程蓝图 |
| `gearbox_full.glb` | 完整装配版模型 |
| `gearbox_full.png` | 完整版 4 视图渲染 |
| `gearbox_cutaway.blend` | 剖切版 Blender 工程（由本机 Blender 5.3 桥接导出，11 个对象 + 8 个材质） |
| `gearbox_full.blend` | 完整版 Blender 工程 |

## 规格

| 项目 | 数值 |
| --- | --- |
| 模数 / 压力角 | 2 mm / 20° |
| 太阳轮 | 18 齿，分度圆 ⌀36 mm |
| 行星轮 | 27 齿 × 3，分度圆 ⌀54 mm，中心距 45 mm |
| 内齿圈 | 72 齿，分度圆 ⌀144 mm，外径 ⌀164 mm |
| 齿宽 | 12 mm |
| 行星架 | 三臂星形，厚 12 mm，行星销 ⌀8 mm |
| 输入轴 / 输出轴 | ⌀12 mm / ⌀16 mm |
| 壳体 | 铝合金，⌀180 × 90 mm，两端盖 + 轴承座 |
| 紧固件 | 上端盖 6 颗 M4 内六角圆柱头螺钉 |
| 减速比 | 1 + 72/18 = **5:1**（已在壳体顶面标注） |

装配条件校验：(18 + 72) / 3 = 30（整数），三行星轮 120° 均布可同时与太阳轮、内齿圈啮合。

## 校验结果

- 全部 11 个零件 `WT=ok NM=0 B=0`（水密、无非流形边、无边界），生成耗时约 220 ms。
- 太阳轮与行星轮最小间隙 0.0849 mm（正常侧隙，无干涉）。
- 行星轮与内齿圈为接触状态（间隙 0），齿面贴合。
- 零件命名：`Sun` / `Planet1`–`Planet3` / `Ring` / `Carrier` / `InputShaft` / `OutputShaft` / `Housing` / `Fasteners` / `Label`。
- 已知提示：`Fasteners` 是 6 颗互不相连的螺钉，lint 会报 `FLOATING_SHELL` 警告，属预期。

## 重新生成

```powershell
$sc = "$env:APPDATA\npm\sculta.cmd"
$dir = "E:\GitRepositories\MetaCourseDesign\nb9\assets\models\planetary_gearbox"

# 剖切版（脚本原样）
Get-Content "$dir\planetary_gearbox.sculta" -Raw | & $sc eval --strict --critique --scene `
  --out "$dir\gearbox_cutaway.glb" --render "$dir\gearbox_cutaway.png" --draw "$dir\gearbox_cutaway.svg"

# 完整版（去掉脚本里的 | cut(_quad) 三行）
$code = (Get-Content "$dir\planetary_gearbox.sculta" -Raw) -replace '(?m)^\s*\|\s*cut\(_quad\)\r?\n', ''
$code | & $sc eval --strict --critique --scene --out "$dir\gearbox_full.glb" --render "$dir\gearbox_full.png"
```

## 与提示词的差异

提示词（`assets/models/模型提示词/模型提示词_展厅展品.md`）里的以下内容 Sculta 无法完成，需在 Unity 或 Blender 中补：

- 24 秒拆解 / 爆炸图 / 啮合动画时间轴（Sculta 只生成静态几何）。
- Cycles 写实工业灯光（预览图为内置零 GPU 渲染）。
- 渐开线齿形的"可近看计数"精度：Sculta 用内置 `gear()` 生成，齿形为合理近似。

## 导出 .blend

Sculta 的 `.blend` 导出需要本机 Blender 可执行文件，通过环境变量 `BLENDER_BIN` 指定：

```powershell
$env:BLENDER_BIN = 'I:\soft\Blender Foundation\Blender 5.3\blender.exe'
Get-Content "$dir\planetary_gearbox.sculta" -Raw | & $sc eval --strict --scene --out "$dir\gearbox_cutaway.blend"
```

也可以在 Blender 里直接导入 `.glb`：文件 → 导入 → glTF 2.0 (.glb/.gltf)。

## Unity 导入提示

- `.glb` 导出时已按 Sculta 规则缩放为**米**，整机在 Unity 中约为 0.18 × 0.18 × 0.09 m。
- 建议放在 `UnityVR/Assets/Models/PlanetaryGearbox/`，按零件名设置抓取与高亮。
- 材质为 PBR 基础参数（颜色 / 金属度 / 粗糙度），无贴图。
