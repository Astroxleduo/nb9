# 扩展 / 特别展资产索引（77 件，不入主清单）

> **C-1 状态（2026-12-18）**：已提供只读接口 `GET /exhibits/extended`（`backend/app/exhibits.py`，ETag/304，校验 id 唯一 + glb 存在 + 魔数 `glTF`）与展示页 `docs/exhibit-preview-v2.html`「特别展 · 20」分区（分组卡片、许可署名、懒加载 glb、失败回退；静态回退数据由 `docs/build_preview_data.py` 生成到 `docs/exhibit-preview-data.js` 的 `NB9_EXTENDED_STATIC`）。
> **C-2 状态（2026-12-18）**：Unity 端独立特别展区（`ExtendedExhibitManager.cs`，大厅西侧展品槽 + 入口大厅咖啡机/摆钟陈设、独立小批次 3 件/批×6、最多驻留 2 批、导览牌/返回主厅提示/开放许可署名条、许可/署名信息面板与 T25 卡片兼容）已完成；**已嵌入 `com.unity.cloud.draco 5.2.0` + `glTFast 6.4.0`**，并在 Play 验证特别展 **20/20 可加载**（17 件展品 + 3 件入口陈设；含 8 件 Zenodo Draco，占位 0 / 失败 0），同时修复 `minScale=0.0001` 缩放与展台 XZ 居中；见 `docs/design/unity-exhibits.md` §12 与 `docs/maintenance/测试记录.md` §28。早期 `early_e61_espresso` / `early_e61_espresso2` 放在入口大厅西侧矮柜台面，`early_longcase_clock` 立于入口大厅东侧，均作为场景陈设（非展品）。
> **T26 状态（2026-12-18，2026-12-19 扩充；2026-12-29 文档整理为 109）**：展示页已升级为全模型 **109** 件图鉴（主展厅 32 + 特别展 77 = 早期 6 + 开放许可 14 + 阶段 G 49 + 任务池第 15 项 8），数据由 `docs/build_preview_data.py` 生成到 `docs/exhibit-preview-data.js`，各特别展分组独立分页/分组展示并保留许可署名。
> **阶段 G 状态（2026-12-19）**：阶段 G 49 件开放许可模型（CC0 25 + CC BY-NC-ND 24，145,701,988 B / 5,991,507 三角面）已在 `extended_index.json` 的 `stage_g` 分组登记，逐件信息见 [`stage_g/README.md`](stage_g/README.md)；模型 glb 与缩略图不入 nb9 git 历史，由兄弟仓 `nb9-assets-annex`（git-annex）分发。
> **任务池第 15 项状态（2026-12-19）**：`extended_index.json` 新增第 4 组 `task15_open_license` 8 件 Sketchfab 开放许可教学示意模型（C01/C05/C07/C09/C11/C13/C15/C18；CC BY 4.0 / CC BY-SA 4.0 / CC0 1.0，合计 159,999 三角面 / 18,581,296 B），逐件署名/许可/教学边界见 [`task15/README.md`](task15/README.md)；封面 WebP 在 `assets/models/covers/t15_*.webp`，glb 本地副本由 `nb9-assets-annex` 分发。

> 生成于 2026-12-18（阶段 A-2）；**当前主清单为 v8 / 32 件（2026-12-29 核对）**。这些资产**不在** `backend/content/exhibits.json` 主清单内，**不参与** Unity 分批加载与换展预设；用途是特别展入口、展示页分区与资料引用。原文件全部保留原位，未移动/覆盖。

合计 **77 件可加载 glb**：早期机械/器物 6 件（262,249 三角面 / 约 15.2 MB）+ 开放许可 14 件（1,699,938 三角面 / 约 72.3 MB）+ 阶段 G 49 件（5,991,507 三角面 / 145,701,988 B）+ 任务池第 15 项 8 件（159,999 三角面 / 18,581,296 B），总计 **8,113,693 三角面 / 251,786,228 B（约 240.1 MiB）**；另有 `zizha_niaozun` 仅素材（FBX+贴图，无可加载 glb）。

## 一、为什么暂不进主展厅

- 196 万三角面 / 约 85 MB 若一次性加入主清单，会让主展厅加载批次从 5 批涨到 8–9 批，并把单批内存与首屏时间拉高一个量级；而早期咖啡机、齿轮箱、摆钟与宁波博物馆常设展品在叙事上也不属于同一展线。
- 因此按 M10 默认：**全部整理归档并建立可检索索引**，特别展/扩展入口作为阶段 B 之后的独立任务（是否上线见 `docs/planning/重大决策待确认.md` M11）。

## 二、早期机械/器物资产（6 件）

| id | 名称 | glb | 三角面 | 大小 | 封面 | 建议 |
| --- | --- | --- | ---: | ---: | --- | --- |
| `early_e61_espresso` | E61 半自动咖啡机（第一版） | `e61_espresso/E61_Espresso_Machine.glb` | 96,710 | 2.94 MB | `e61_espresso/preview.jpg` | 可接入主清单（需决定展区） |
| `early_e61_espresso2` | E61 半自动咖啡机（第二版） | `e61_espresso2/E61_EspressoMachine.glb` | 118,537 | 2.95 MB | — | 建议保留其一，另一件归档 |
| `early_longcase_clock` | 落地长摆钟（Sculta 方案） | `longcase_clock/sculta/clock.glb` | 13,332 | 0.52 MB | `longcase_clock/sculta/clock.png` | 可接入主清单或展示页扩展 |
| `early_planetary_gearbox` | 行星齿轮减速器（整机） | `planetary_gearbox/gearbox_full.glb` | 6,990 | 0.24 MB | `planetary_gearbox/gearbox_full.png` | 可接入主清单或展示页扩展 |
| `early_planetary_gearbox_cutaway` | 行星齿轮减速器（剖切） | `planetary_gearbox/gearbox_cutaway.glb` | 6,096 | 0.21 MB | `planetary_gearbox/gearbox_cutaway.png` | 与整机配套使用 |
| `early_yue_lotus_cup` | 越窑青釉荷叶带托茶盏（旧版示意） | `yue_ware_lotus_cup_saucer/yue_ware_lotus_cup_saucer.glb` | 20,584 | 7.64 MB | — | 按 M10 归档，不接入主清单 |

## 三、开放许可特别展（14 件）

| id | 类别 | 来源 | 许可 | 三角面 | 大小 | 缩略图 |
| --- | --- | --- | --- | ---: | ---: | --- |
| `zenodo_adria_13079` | 罗马玻璃杯（coppa Isings 17） | Zenodo XRculture | CC BY-NC-ND 4.0 | 99,999 | 2.51 MB | `open_license_relics/zenodo_xrculture_adria/13079_optimized_thumb.png` |
| `zenodo_adria_21414` | 罗马玻璃罐（olla Isings 64） | Zenodo XRculture | CC BY-NC-ND 4.0 | 100,000 | 2.58 MB | `open_license_relics/zenodo_xrculture_adria/21414_optimized_thumb.png` |
| `zenodo_adria_21493` | 罗马玻璃瓶（bottiglia Isings 50a） | Zenodo XRculture | CC BY-NC-ND 4.0 | 100,000 | 3.20 MB | `open_license_relics/zenodo_xrculture_adria/21493_optimized_thumb.png` |
| `zenodo_adria_21657` | 罗马玻璃扁壶（askos Isings 59） | Zenodo XRculture | CC BY-NC-ND 4.0 | 100,000 | 2.37 MB | `open_license_relics/zenodo_xrculture_adria/21657_optimized_thumb.png` |
| `zenodo_adria_22039` | 罗马玻璃托盘（vassoio） | Zenodo XRculture | CC BY-NC-ND 4.0 | 100,000 | 1.97 MB | `open_license_relics/zenodo_xrculture_adria/22039_optimized_thumb.png` |
| `zenodo_adria_4562` | 罗马玻璃盘（piatto Isings 97c） | Zenodo XRculture | CC BY-NC-ND 4.0 | 100,000 | 2.71 MB | `open_license_relics/zenodo_xrculture_adria/4562_optimized_thumb.png` |
| `zenodo_adria_9061` | 罗马玻璃梨形刻纹瓶（bottiglia con corpo piriforme） | Zenodo XRculture | CC BY-NC-ND 4.0 | 100,000 | 1.36 MB | `open_license_relics/zenodo_xrculture_adria/9061_optimized_thumb.png` |
| `zenodo_adria_9212` | 罗马玻璃带盖小盒（pisside） | Zenodo XRculture | CC BY-NC-ND 4.0 | 99,999 | 2.01 MB | `open_license_relics/zenodo_xrculture_adria/9212_optimized_thumb.png` |
| `si_baluster_vase_F1980.191` | 中国瓷瓶（观音尊式） | Smithsonian | CC0 1.0 (Smithsonian Open Access) | 149,999 | 5.62 MB | — |
| `si_beaker_vase_F1980.194` | 中国瓷瓶（觚形花觚） | Smithsonian | CC0 1.0 (Smithsonian Open Access) | 149,999 | 5.40 MB | — |
| `si_gathering_buddhas_F1921.1` | 佛教浮雕/诸佛菩萨集会 | Smithsonian | CC0 1.0 (Smithsonian Open Access) | 149,976 | 11.29 MB | — |
| `si_incense_burner_F1947.15` | 青铜带盖香炉（博山炉式） | Smithsonian | CC0 1.0 (Smithsonian Open Access) | 150,000 | 7.05 MB | — |
| `si_kneeling_winged_monster_F1916.345` | 青铜跪姿翼兽 | Smithsonian | CC0 1.0 (Smithsonian Open Access) | 149,999 | 10.37 MB | — |
| `si_western_paradise_F1921.2` | 佛教浮雕/西方净土变 | Smithsonian | CC0 1.0 (Smithsonian Open Access) | 149,967 | 10.49 MB | — |

许可注意：Zenodo 8 件为 **CC BY-NC-ND 4.0**（署名·非商业·禁止改编），只能原样展示、不得改模/二次分发；Smithsonian 6 件为 **CC0 1.0**。逐件来源、作者与 sha256 见 `open_license_relics/manifest.json`。

## 四、归档（不可直接加载）

- `zizha_niaozun/`：`子乍弄鸟尊_兼容版.fbx`（3.87 MB）+ `bronze_albedo/height/roughness.png`；无 glb/gltf，当前禁止建模，仅保留素材。

## 五、机器可读索引

- `extended_index.json`：上述 77 件（`early_assets` 6 + `open_license` 14 + `stage_g` 49 + `task15_open_license` 8）+ 归档项的 id/路径/面数/字节/许可/来源/建议用途，供后续特别展、展示页或脚本直接读取（字段稳定，后续新增只追加）。
