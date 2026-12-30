# modeling_2026 · 2026-12 重点展品精修建模（运行时副本）

本目录只保留 Web 预览与 Unity 运行时需要的 **组装 GLB + 封面**，由 `nb9-assets-annex` 的 `modeling/2026-12/<id>/` 源资料复制而来；`.glb` 与 `.png` 被 `.git/info/exclude` 忽略，**不进入 nb9 Git / Git LFS**，大文件继续由 git-annex 管理。

| 展品 id | 展品 | 零件 / 三角面 | 运行时文件 | 源资料（annex） |
| --- | --- | ---: | --- | --- |
| `sedan_chair` | 万工轿（2026 精修级） | 215 / 105,500 | `sedan_chair/sedan_chair.glb` | `modeling/2026-12/sedan_chair/` |
| `qiangong_bed` | 千工床（甬式朱金木雕拔步床） | 280 / 189,403 | `qiangong_bed/qiangong_bed.glb` | `modeling/2026-12/qiangong_bed/` |
| `celadon_lotus_cup_saucer` | 唐·越窑青瓷荷叶形带托茶盏 | 47 / 36,336 | `celadon_lotus_cup_saucer/celadon_lotus_cup_saucer.glb` | `modeling/2026-12/celadon_lotus_cup_saucer/` |
| `silver_palace` | 南宋“天封塔地宫殿”铭银殿 | 461 / 126,594 | `silver_palace/silver_palace.glb` | `modeling/2026-12/silver_palace/` |

- 四个源文件夹（原 `assets/万工轿建模/`、`assets/千工床建模/`、`assets/荷花托盏建模/`、`assets/银殿建模/`）已整体移入 `nb9-assets-annex/modeling/2026-12/`，包含资料汇编 docx、参考资料图、Blender 工程、爆炸拆解 MP4、审查截图、零件清单与复现脚本。
- `nb9-assets-annex/manifest.json` 的 `modeling_2026` 记录每件模型的 SHA256、字节数、面数与源文件路径。
- 运行时副本只放 `assets/models/modeling_2026/<id>/`；协作者从 annex 取回时，把对应源目录中的 `模型与动画/*_组装模型.glb` 重命名复制到本目录即可（文件名需与展品 id 一致），封面取源目录 `模型与动画/审查截图/` 的装配态图。
- 许可与边界：小组自制，教学示意复刻，仅课程使用；比例按公开资料或同类器估算，非文物实测，不能当作馆藏真品扫描或官方复原。
- 展览接入：`backend/content/exhibits.json` 中三件既有展品已指向本目录的新 GLB，并新增 `qiangong_bed`；`exhibition_halls.json`、`exhibition_presets.json`、`exhibit_batches.json`、Unity `AiMainCatalog` / `HallCatalog` 已同步。
- Unity 实时拆解：第 36 轮已从 annex 的 `万工轿_爆炸拆解.blend`、`千工床_爆炸拆解.blend`、`荷花托盏_爆炸拆解.blend` 只读导出 T12 资产到 `assets/models/sedan_chair/sedan_chair_explode.*`（新版）、`assets/models/qiangong_bed/qiangong_bed_explode.*`、`assets/models/celadon_lotus_cup_saucer/celadon_lotus_cup_saucer_explode.*`；复现脚本 `assets/models/_tools/export_modeling2026_explode.py`。