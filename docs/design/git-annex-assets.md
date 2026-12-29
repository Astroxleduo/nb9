# git-annex 托管资产清单与协作拷贝手册

> 更新：2026-12-19 ｜ 用途：把本机由 git-annex 管理的文件完整、可核对地交给协作者。
> 独立资产仓：`E:\GitRepositories\MetaCourseDesign\nb9-assets-annex`（与 `nb9` 平级；本地仓，无 GitHub 远端；分支 `adjusted/main(unlocked)`，当前提交 `dd8df8d`）。
> 关联流程文档：[git-annex-asset-plan.md](git-annex-asset-plan.md)、[release-v0.7.md](../releases/release-v0.7.md) 第五节。

## 一、结论：到底哪些东西归 git-annex 管

**一句话：只有 `nb9-assets-annex` 里的阶段 G 49 件开放许可模型（47 件 GLB 真正走 git-annex，另 2 件小于 1 MB 的 GLB 直存 Git）。** `nb9` 主仓的既有 51 件展品、贴图、Unity 插件、音频等不归这个 annex 仓管，仍按 `nb9` 原方式（Git / Git LFS）管理，不要把两个仓库混在一起。

| 类别 | 数量 / 大小 | 存储方式 | 说明 |
| --- | ---: | --- | --- |
| 阶段 G 模型 `.glb`（`models/<id>/`） | 49 件 / 145,701,988 B（约 139.0 MiB） | 47 件由 git-annex（SHA256E）管理；2 件直存 Git | 49 件均已在 `manifest.json` 登记 SHA256 / 字节数 / 许可 |
| ├ Smithsonian CC0 1.0 | 25 件 / 91,792,828 B | 同上 | 可自由使用；仍须保留来源/署名记录 |
| └ Zenodo CC BY-NC-ND 4.0 | 24 件 / 53,909,160 B | 同上 | 仅原样、非商业、署名使用，禁止改编/二次分发改版 |
| 缩略图 `.png` | 2 件 / 888,865 B | 直存 Git（小于 1 MB，未进 annex） | `zenodo_adria_21482`、`zenodo_adria_21517` |
| 清单与说明 | `manifest.json` 60,133 B；`README.md` 733 B | 直存 Git | 逐件元数据、许可、来源 URL、SHA256 |
| 历史遗留临时文件 | `*.glb.part` 1 件（524,288 B）、`*.png.tmp` 1 件（757,760 B） | 直存 Git（历史提交遗留） | `zenodo_adria_9001`、`zenodo_adria_9016` 目录下；不是正式模型，见第七节清理建议 |

- 工作区 `models/` 合计 51 个文件、146,590,853 B（49 GLB + 2 PNG + 1 `.part` + 1 `.tmp`），`git status` 干净。
- `git annex info` 当前：本地 annex 键 48 个、本地 annex 大小约 146.01 MB，工作区 annex 文件 47 个、约 143.91 MB；**没有配置可用的第二个副本远程**（`pilotplain` / `pilotplain2` 只是临时目录远程，且标记 untrusted，不能当作可靠备份）。
- 进 annex 的条件：`annex.largefiles=largerthan=1mb`，因此两个小于 1 MB 的 GLB 留在 Git 普通对象里；`annex.addunlocked=true`，工作区直接是普通文件，Unity / Blender / Windows 可直接读取。
- 历史沿革：阶段 G 的 49 件原本已从 `nb9` 历史剔除，不随 `nb9` 的 GitHub 仓库或 Git LFS 分发；`nb9` 当前工作区 `assets/models/stage_g/` 是人工复制过去、已被 `.git/info/exclude` 忽略的本地副本，不算 annex 仓内容。

## 二、给协作者：拿文件的三种方式

### 方式 A：直接拷贝整个 annex 仓（推荐，保留 git-annex 校验能力）

1. 用 U 盘 / 移动硬盘 / 校内共享复制整个目录 `nb9-assets-annex`（**必须包含隐藏的 `.git` 目录**，真实内容在 `.git/annex/objects/`，只拷 `models/` 会丢 annex 映射关系）。
2. 对方电脑安装 Git 与 git-annex（Windows 安装包见 <https://git-annex.branchable.com/install/Windows/>）后核对：

```powershell
Set-Location <拷贝后的目录>\nb9-assets-annex
git status
git annex fsck --fast
```

3. 若只需核对文件是否完整，可用 `manifest.json` 里的 `sha256` / `bytes` 逐件比对；`git annex fsck --fast` 只做快速存在性检查，完整校验可用 `git annex fsck`。

### 方式 B：只需普通文件（对方不装 git-annex）

直接把整个 `models/` 目录 + `manifest.json` 拷给对方即可（源目录本身就是可读的普通 `.glb` 文件）。若希望得到一份干净的导出树，可在本机执行（目标目录需先建立）：

```powershell
Set-Location 'E:\GitRepositories\MetaCourseDesign\nb9-assets-annex'
New-Item -ItemType Directory -Force 'F:\nb9-share-plain' | Out-Null
git annex initremote plain type=directory directory=F:\nb9-share-plain encryption=none exporttree=yes
git annex export HEAD --to plain
```

导出后的 `F:\nb9-share-plain` 直接是 `models/...` + `manifest.json`，不依赖 `.git`；`exporttree=yes` 的目录只用于导出，不要在里面手改文件。

### 方式 C：增量同步（后续继续加模型时）

1. 发送方建立目录远程并复制全部 annex 内容：

```powershell
Set-Location 'E:\GitRepositories\MetaCourseDesign\nb9-assets-annex'
New-Item -ItemType Directory -Force 'F:\nb9-share-annex' | Out-Null
git annex initremote usb type=directory directory=F:\nb9-share-annex encryption=none
git annex copy --to usb --all
git annex fsck --from usb --fast
```

2. 协作者拿到 annex 仓后启用/配置同一远程再按需取回：

```powershell
git annex enableremote usb directory=F:\nb9-share-annex   # 或 initremote usb ...
git annex get models/
git annex whereis models/<id>/<文件名>.glb
```

### 拿到文件后怎么放回 `nb9`

1. 从 GitHub 克隆 `nb9`（阶段 G 模型二进制不在 GitHub 里，也不必对 phase G 执行 `git lfs pull`）。
2. 按 `manifest.json` 的 `models[].file`，把 `models/<id>/<原文件名>` 复制到 `nb9/assets/models/stage_g/<id>/<原文件名>`；两个 `_thumb.png` 放到对应目录。
3. `assets/models/stage_g/` 下的 glb/png 已被 `nb9/.git/info/exclude` 忽略，只放本地工作区，**不要 `git add`**。
4. 验证：在 `nb9` 里运行 `backend\.venv\Scripts\python.exe -m pytest -q`（当前基线 124 passed，2026-12-29），以及 `docs\build_preview_data.py`、`docs\validate_extended_layout.py`、`docs\validate_audio_scripts.py`。

## 三、许可与再分发注意事项

| 许可 | 件数 | 字节数 | 协作者必须遵守 |
| --- | ---: | ---: | --- |
| CC0 1.0（Smithsonian Open Access） | 25 | 91,792,828 | 可自由使用、修改、再分发；学术/汇报中仍建议注明 Smithsonian 来源与原始链接 |
| CC BY-NC-ND 4.0（Zenodo / XRculture / Museo archeologico nazionale di Adria） | 24 | 53,909,160 | 必须署名（作者/机构见 `manifest.json` 的 `attribution`）；仅非商业使用；禁止改编及分发改编版；保持模型原样展示 |

- 不要把 annex 仓推到 GitHub，也不要把 `models/` 下大文件 `git add` 进 `nb9`（会触发 `nb9` 的 LFS/容量问题）。
- 再分发前逐件查看 `manifest.json` 的 `license`、`source`、`source_url`、`attribution`、`notes`；许可不明的模型不要外发。
- 对外说明请保留“教学示意、非文物实测/非馆方官方复原”的既有声明。

## 四、完整性核对命令（本机 / 协作者）

```powershell
# 1) annex 仓状态：工作区应干净，fsck 无缺失
Set-Location 'E:\GitRepositories\MetaCourseDesign\nb9-assets-annex'
git status --short
git annex fsck --fast

# 2) 统计：应看到 49 个 GLB、145,701,988 B；47 个 annex 托管 + 2 个直存 Git
(Get-ChildItem models -Recurse -Filter *.glb | Measure-Object Length -Sum).Sum
git annex list | Select-String '^X____ models/.*\.glb$' | Measure-Object

# 3) 用 manifest 逐件比对 SHA256（PowerShell，示例）
$m = Get-Content manifest.json -Raw -Encoding UTF8 | ConvertFrom-Json
$bad = 0
foreach ($x in $m.models) {
  $p = Join-Path (Get-Location) $x.file
  if (!(Test-Path $p)) { Write-Host "MISSING $($x.file)"; $bad++; continue }
  if ((Get-FileHash -Algorithm SHA256 -LiteralPath $p).Hash.ToLower() -ne $x.sha256.ToLower()) { Write-Host "BAD $($x.file)"; $bad++ }
}
"bad=$bad"
```

## 五、两个“直存 Git”的小 GLB（不走 git-annex）

以下两件因小于 1 MB，不满足 `annex.largefiles=largerthan=1mb`，以普通 Git 文件保存（随 annex 仓 Git 历史分发，不在 `.git/annex/objects`）：

| 展品 ID | 文件路径 | 字节数 | SHA256 前 12 位 |
| --- | --- | ---: | --- |
| `si_letter_opener_black_star_line` | `models/si_letter_opener_black_star_line/black-star-line-letter-opener-150k-4096-high.glb` | 866,360 | `6e147fb9d434` |
| `si_table_knocker_elks` | `models/si_table_knocker_elks/2013-223-69_TableKnockerFromTheElksRendezvousNightclub-150k-4096-high.glb` | 921,604 | `ac9b8166fab5` |

> 这两个文件仍然是阶段 G 49 件模型的一部分；只是存储层从 annex 变成了普通 Git 对象。

## 六、49 件模型全量清单

> 文件列路径相对 annex 仓 `models/` 目录；完整 SHA256、来源 URL、作者/机构、对象编号见同级 `manifest.json` 对应 `id` 条目。
> 模型面数合计约 5,991,507 三角面（来源：`assets/models/stage_g/README.md` / 阶段 G 导入记录）。

### Smithsonian CC0 1.0（25 件，91792828 B）

| # | 展品 ID | 文件（models/<id>/） | 字节数 | SHA256 前 12 位 |
| --- | --- | --- | ---: | --- |
| 1 | `si_andrew_jackson_medal` | `si_andrew_jackson_medal/andrew-jackson-silver-medal-150k-4096-high.glb` | 2,120,164 | `2c8284a2f67f` |
| 2 | `si_beaker_vase_F1980.193` | `si_beaker_vase_F1980.193/f1980_193-smooth-textured-150k-4096-high.glb` | 1,672,792 | `4196bd686311` |
| 3 | `si_buddha_realms_desire` | `si_buddha_realms_desire/cosmic-buddha-laser-scan-150k-4096-high.glb` | 6,729,976 | `14f43c3f76e2` |
| 4 | `si_cabinet_door_panel` | `si_cabinet_door_panel/panel-for-a-cabinet-door,-late-16th-to-early-17th-century-150k-4096-high.glb` | 8,769,124 | `9e29c51bf8ac` |
| 5 | `si_cast_iron_cauldron` | `si_cast_iron_cauldron/nmaahc_2011_139_1a-cauldron-polish-120k-2048-high.glb` | 1,235,408 | `205a1fd69ae7` |
| 6 | `si_colonoware_pot_2017.108.1.1` | `si_colonoware_pot_2017.108.1.1/2017_108_1_1-ColonoPottery_BlurMasked-Filtered_RENDER-150k-4096-high.glb` | 3,880,192 | `5813dd930472` |
| 7 | `si_cowbell_nmah_2018.0174.01` | `si_cowbell_nmah_2018.0174.01/nmah-2018_0174_01-cowbell-150k-4096-high.glb` | 3,217,172 | `23f93bf80de4` |
| 8 | `si_dress_1piece` | `si_dress_1piece/cs_257409-150k-4096-high.glb` | 3,016,804 | `2b78e39c50cd` |
| 9 | `si_fangyi_F1930.54` | `si_fangyi_F1930.54/f1930_54-part_01-smartscan-fixed-textured-150k-4096-high.glb` | 8,913,508 | `ec4e0f17f0cb` |
| 10 | `si_figure_of_a_dancer` | `si_figure_of_a_dancer/figure-of-a-dancer-150k-4096-high.glb` | 2,387,960 | `9fa215801e14` |
| 11 | `si_fire_hat_mechanic_engine` | `si_fire_hat_mechanic_engine/Mechanic_Engine_Company_Fire_Hat-150k-4096-high.glb` | 3,003,356 | `b79b4215eed2` |
| 12 | `si_french_adrian_helmet_2017.111.9` | `si_french_adrian_helmet_2017.111.9/2017-111-9_FrenchAdrianHelmet-RENDER-150k-4096-high.glb` | 3,452,208 | `9aa3386341e0` |
| 13 | `si_gong_F1961.33` | `si_gong_F1961.33/f1961_33-part_01-laser-ortery_texture-150k-4096-high.glb` | 7,430,968 | `4ac50362b85e` |
| 14 | `si_greek_slave_plaster_cast` | `si_greek_slave_plaster_cast/greek-slave-plaster-cast-150k-4096-high.glb` | 4,790,820 | `f6341b995e7d` |
| 15 | `si_john_deere_plow` | `si_john_deere_plow/John_Deere_Plow-150k-4096-high.glb` | 6,060,092 | `4143c1fa9932` |
| 16 | `si_letter_opener_black_star_line` | `si_letter_opener_black_star_line/black-star-line-letter-opener-150k-4096-high.glb` | 866,360 | `6e147fb9d434` |
| 17 | `si_morse_vail_telegraph_key` | `si_morse_vail_telegraph_key/morse-telegraph-key-150k-4096-high.glb` | 3,374,652 | `c0c96ef81ee1` |
| 18 | `si_old_arrow_maker` | `si_old_arrow_maker/Old_Arrow_Maker-150k-4096-high.glb` | 3,887,220 | `8d69ed8fef92` |
| 19 | `si_poor_cupid_SAAM1983.95.182` | `si_poor_cupid_SAAM1983.95.182/saam_1983_95_182-poor_cupid-polish-main-meshdr-cleaned-75k-2048-high.glb` | 1,494,096 | `2602ff1697b0` |
| 20 | `si_refrigerator_patent_2012.113.2` | `si_refrigerator_patent_2012.113.2/p0-2012_113_2_low_complete-100k-4096.glb` | 2,483,916 | `e70b8ccd3abb` |
| 21 | `si_side_chair_1750_60` | `si_side_chair_1750_60/chair-(england),-1750-60-150k-4096-high.glb` | 4,218,176 | `452367890760` |
| 22 | `si_stereoscope_2017.111.16` | `si_stereoscope_2017.111.16/2017_111_16_Stereoscope_RENDER-150k-4096-high.glb` | 2,449,100 | `a5c44c993af6` |
| 23 | `si_stoneware_jug_commeraw` | `si_stoneware_jug_commeraw/2011_61-StonewareJug-Recolor-FixBase-FixTexture-FINAL-150k-4096-high.glb` | 3,305,648 | `5123149e1ba7` |
| 24 | `si_table_knocker_elks` | `si_table_knocker_elks/2013-223-69_TableKnockerFromTheElksRendezvousNightclub-150k-4096-high.glb` | 921,604 | `ac9b8166fab5` |
| 25 | `si_tin_madame_cj_walker` | `si_tin_madame_cj_walker/tin-for-madame-c-150k-4096-high.glb` | 2,111,512 | `a16398a1a0d7` |

### Zenodo CC BY-NC-ND 4.0（24 件，53909160 B）

| # | 展品 ID | 文件（models/<id>/） | 字节数 | SHA256 前 12 位 |
| --- | --- | --- | ---: | --- |
| 1 | `zenodo_adria_21482` | `zenodo_adria_21482/21482_optimized.glb` | 2,246,452 | `e559121815d1` |
| 2 | `zenodo_adria_21517` | `zenodo_adria_21517/21517_optimized.glb` | 3,430,512 | `298fd82e636a` |
| 3 | `zenodo_adria_9001` | `zenodo_adria_9001/9001_optimized.glb` | 2,317,240 | `a2fcfd87e0a8` |
| 4 | `zenodo_adria_9003` | `zenodo_adria_9003/9003_optimized.glb` | 2,232,744 | `9971c8a93300` |
| 5 | `zenodo_adria_9004` | `zenodo_adria_9004/9004_optimized.glb` | 1,896,960 | `07af4da549aa` |
| 6 | `zenodo_adria_9009` | `zenodo_adria_9009/9009_optimized.glb` | 2,541,772 | `4bdeaa54a0d7` |
| 7 | `zenodo_adria_9011` | `zenodo_adria_9011/9011_optimized.glb` | 1,893,412 | `3a9dcafa4a0f` |
| 8 | `zenodo_adria_9016` | `zenodo_adria_9016/9016_optimized.glb` | 2,215,812 | `b60d327e4522` |
| 9 | `zenodo_adria_9017` | `zenodo_adria_9017/9017_optimized.glb` | 1,896,664 | `7f4d2581630e` |
| 10 | `zenodo_adria_9027` | `zenodo_adria_9027/9027_optimized.glb` | 2,997,492 | `7b2590a61ccb` |
| 11 | `zenodo_adria_9028` | `zenodo_adria_9028/9028_optimized.glb` | 1,678,868 | `aa269184a6ab` |
| 12 | `zenodo_adria_9080` | `zenodo_adria_9080/9080_optimized.glb` | 1,644,648 | `0b00a20c66a2` |
| 13 | `zenodo_adria_9082` | `zenodo_adria_9082/9082_optimized.glb` | 1,991,336 | `d213b7cc2824` |
| 14 | `zenodo_adria_9083` | `zenodo_adria_9083/9083_optimized.glb` | 1,902,236 | `de7a9a435750` |
| 15 | `zenodo_adria_9090` | `zenodo_adria_9090/9090_optimized.glb` | 1,762,920 | `7d78a6cc131f` |
| 16 | `zenodo_adria_9093` | `zenodo_adria_9093/9093_optimized.glb` | 1,714,076 | `bd9aab6d2f77` |
| 17 | `zenodo_adria_9094` | `zenodo_adria_9094/9094_optimized.glb` | 1,421,248 | `2fc7dd47952e` |
| 18 | `zenodo_adria_9095` | `zenodo_adria_9095/9095_optimized.glb` | 3,676,348 | `c5567b4a3e83` |
| 19 | `zenodo_adria_9096` | `zenodo_adria_9096/9096_optimized.glb` | 1,836,380 | `14a5ed1b4df7` |
| 20 | `zenodo_adria_9107` | `zenodo_adria_9107/9107_optimized.glb` | 4,124,268 | `0cc32808e4b4` |
| 21 | `zenodo_adria_9120` | `zenodo_adria_9120/9120_optimized.glb` | 2,095,012 | `e1876a0bf8bd` |
| 22 | `zenodo_adria_9130` | `zenodo_adria_9130/9130_optimized.glb` | 3,024,460 | `8064cfde27e2` |
| 23 | `zenodo_adria_9145` | `zenodo_adria_9145/9145_optimized.glb` | 2,143,800 | `5783a3f75b2c` |
| 24 | `zenodo_adria_9159` | `zenodo_adria_9159/9159_optimized.glb` | 1,224,500 | `4a7b28b8a5bc` |

## 七、当前已知小问题与清理建议（未改动仓库）

1. **单副本风险**：annex 当前没有可靠第二副本，`pilotplain` / `pilotplain2` 是临时目录远程（untrusted），建议尽快按 `git-annex-asset-plan.md` 第 5 节接移动硬盘/另一块盘做 `backup` 远程并 `git annex copy --all`。
2. **历史遗留临时文件**：`models/zenodo_adria_9001/9001_optimized.glb.part`（524,288 B）与 `models/zenodo_adria_9016/9016_optimized_thumb.png.tmp`（757,760 B）被 Git 跟踪，不是正式资产；确认未被引用后可用 `git rm` 清理并提交（清理前先与协作者确认，避免影响已有拷贝）。
3. **不要把本文件当成 `nb9` Git LFS 清单**：`nb9` 主仓的 606 条 LFS 指针、既有 51 件模型、贴图、音频等不在本 annex 仓内；本文件只回答“哪些东西由 git-annex 管理”。

## 八、任务池第 15 项新增 8 件（2026-12-19，annex 合计 57 件）

- 来源：用户已登录的 Sketchfab 本地浏览器会话逐件合法下载官方 Converted format GLB；原优先候选 C12 页面/API 404 弃用，改由同主题候补 C13（CC BY 4.0）替补。
- 入库：`models/<exhibit_id>/<uid>_source.glb` **永久保留原始下载文件（不覆盖、不减面）**，`models/<exhibit_id>/<exhibit_id>_optimized.glb` 为**另行创建的减面副本**（Blender 5.3 无头减面/贴图压缩，`task15_convert_glb.py` 拒绝输出路径等于输入，并在导出后复核原文件 SHA256 未变）（合计 18,581,296 B / 160,000 三角面），附 `manifest.json` 的 `task15_status` 与 8 条 `models[]` 扩展字段（task/raw_tris/source_file/zone/teaching_label/plaque_text/convert_cmd/status 等）；annex 本地提交 `cf1016d` 与 `2009a68`，未推送远端。
- 许可：6 件 CC BY 4.0、1 件 CC0 1.0、1 件 CC BY-SA 4.0（C07 磨制石斧，改编模型同方式共享）；8 件均为**教学示意/同类器物，非文物实测、非宁波博物馆馆藏真品**。
- 文件：`models/t15_c01_longquan_bowl/`、`t15_c05_thai_jar/`、`t15_c07_stone_axe/`、`t15_c09_chinese_junk_ship/`、`t15_c11_bronze_seal_hao/`、`t15_c13_wedding_basket/`、`t15_c15_official_seal/`、`t15_c18_round_eave_tile/`（每目录含原始 GLB 与优化 GLB；无缩略图）。
- nb9 接入：8 件本地运行副本在 `assets/models/task15/<id>/<id>_optimized.glb`（由 `.git/info/exclude` 忽略）；`assets/models/extended_index.json` 新增第 4 组 `task15_open_license`（8 件），语音导览扩至 108 条；详见 `docs/design/task15-open-license-ingest.md` 与 `assets/models/task15/README.md`。
- 完整性核对：先 `git annex fsck --fast`，再用 `annex/manifest.json` 的 `task15_status` 逐件比对 `bytes`/`sha256`（原始件字段 `source_bytes`/`source_sha256`，优化件 `bytes`/`sha256`）。
