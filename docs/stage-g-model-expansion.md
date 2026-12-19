# 阶段 G：免费展品模型扩充至 100 件（执行记录）

> 目标：可加载展品模型由 51 件（31 主 + 20 扩展）扩充至约 100 件，还需约 49 件。只选免费/开放许可模型；大文件放独立 git-annex 本地资产仓，不进 `nb9` / Git LFS。

## G-1 环境准备与资产仓初始化（2026-12-19，已完成）

- **git-annex 安装**：通过官方 `git-annex-installer.exe`（39.6 MB）静默安装成功，`git annex version` → `10.20261215-...`。原安装器要求 `C:\Program Files\Git`，而本机 Git 位于 `E:\Git`，已建目录联接 `C:\Program Files\Git` → `E:\Git` 后安装通过。
- **独立资产仓**：`E:\GitRepositories\MetaCourseDesign\nb9-assets-annex`（位于 `nb9` 之外，`git init -b main`）。
  - `git annex init "nb9-local-model-vault"` 成功；文件系统不支持 FIFO，自动进入 adjusted 分支 `adjusted/main(unlocked)`（文件为普通文件，便于 Unity/Blender 读取）。
  - 配置：`annex.largefiles=largerthan=1mb`、`annex.addunlocked=true`、`numcopies=2`；UUID `469fd747-1b15-478b-96aa-b7e0078a1a03`。
  - `README.md` 与 `manifest.json`（version 1，`existing_in_nb9=51`、`need_new=49`、`models=[]`）已提交，最新提交 `c7cbe54`。
- **试点验证**：
  - 小文件（<1 MB）走 Git 普通对象；2 MB `large.bin` 走 annex：`git annex add` → `whereis` 显示本地 1 份 → `fsck --fast` 提示仅有 1/2 副本（预期，备份远程尚未建）。
  - 目录特殊远程导出：`initremote ... type=directory exporttree=yes` + `git annex export HEAD --to ...` 导出普通文件树成功（导出文件 2,097,152 B），随后已移除试点远程并清理 `_pilot`。
- **未验证/待办**：`backup` 目录远程（需要移动硬盘/另一块盘，暂未接入）；模型下载尚未开始。

## G-2 下一步（模型筛选与下载）

1. 在开放许可来源（Smithsonian Open Access、Europeana、Zenodo、Sketchfab Open Heritage 等）筛选适合博物馆展陈、许可允许课程展示/再分发的模型，优先 glb/gltf，记录许可、来源 URL、作者/机构、署名要求。
2. 逐件下载到 annex 仓 `models/<id>/`，`git annex add` + `git commit`，记录 SHA256、bytes、三角面、贴图尺寸；同步更新 `manifest.json` 与本文件。
3. 达到约 49 件后统一评估分区（主展/扩展/新专题）、网页/Unity 接入与性能；未经确认不导入 `nb9` 主清单。

## G-2 首批执行结果（2026-12-19，已下载 24 件）

- **来源筛选**：
  - **Smithsonian Open Access 3D API**（`3d-api.si.edu`）：按 chinese/bronze/jade/ceramic/ritual 等关键词检索 High 质量 glb（每查询固定返回 10 行），去重后得到 64 件候选；原有 6 件已在 nb9，本批选 12 件 CC0 模型。
  - **Zenodo record 18444353（XRculture D2.2 · MIC_Adria_1，罗马玻璃器）**：共 69 个文件、34 个 glb；原有 8 件已在 nb9，本批下载另 12 件（另有 21620/21656 两件 75–89 MB 大模型与其余 12 件留待后续批次）。
- **资产仓提交**：`E:\GitRepositories\MetaCourseDesign\nb9-assets-annex` 提交 `d6e595e feat(stage-g2): 首批24件开放许可模型入库(12 Smithsonian CC0 + 12 Zenodo)`。
- **容量与许可**：24 件 glb 合计 83,976,936 B（约 80.1 MiB）；`CC0 1.0 (Smithsonian Open Access)` 12 件、`CC BY-NC-ND 4.0`（Zenodo，非商业/署名/禁止改编）12 件；另有 2 个 Zenodo 缩略图（<1 MB，普通 Git 对象）。大文件均走 annex（git blob 为 102 B 指针），`git annex whereis` 显示 `nb9-local-model-vault [here]` 1 份；`git annex fsck --fast` 提示 24 件均仅 1/2 副本（备份远程未建，预期）。
- **统计口径**：`need_new=49`，`downloaded_new=24`，`still_needed=25`；SHA256、bytes、许可、来源 URL、目录号全部记录在 annex 仓 `manifest.json`，下表同列。

| ID | 分类 / 标题 | 来源 | 许可 | bytes | SHA256 |
| --- | --- | --- | --- | ---: | --- |
| `zenodo_adria_21517` | bicchiere Isings 31 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 3430512 | `298fd82e636acd0ea5c4ee4f3a39391ef1df6f5d0ed3995014f62e8297eb48a4` |
| `zenodo_adria_21482` | bicchiere | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 2246452 | `e559121815d130abf1a489908e17f917451cbbbc988b6df812336204830825dd` |
| `zenodo_adria_9016` | olla Isings 64 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 2215812 | `b60d327e4522348bebeb0f2d6b0a5ecdaa466b20f88bf8a4d4d8e77bc3b656ea` |
| `zenodo_adria_9004` | brocca Isings 14 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 1896960 | `07af4da549aacadc6c302a42166c14000617dedaec3f431584f0b8684eedc541` |
| `zenodo_adria_9028` | brocca Isings 58 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 1678868 | `aa269184a6abb368d2bd69cfcba67ce3ba78375d97378bc9e52175fb81ab742f` |
| `zenodo_adria_9120` | coppa Isings 41b/ Calvi gruppo F | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 2095012 | `e1876a0bf8bddf935bb1e8fe7175914cef0feb5633715073a4b6ac54d6a02b0c` |
| `zenodo_adria_9003` | piatto Isings 47 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 2232744 | `9971c8a933003f416e414a10c8a07172da63510f819489ddc013f06e2c4a919d` |
| `zenodo_adria_9145` | olla Isings 64 variante | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 2143800 | `5783a3f75b2ce990ee350b02d5cb3f8dc51d69138978c2268f95ff1422dc4145` |
| `zenodo_adria_9009` | brocca Isings 53 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 2541772 | `4bdeaa54a0d7a6880c820edd75dbdf4b07d1c30f8c65f9307643869ec6e457fb` |
| `zenodo_adria_9001` | anfora Isings 15 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 2317240 | `a2fcfd87e0a860f901445872fff967cdb89ec26d366247b890961d4e8c995a38` |
| `zenodo_adria_9082` | coppa Isings forma 17/ Calvi gruppo G, pp. 70-71, tav. C:11 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 1991336 | `d213b7cc2824d6e61bd5143e3fe0e6266d001c1e873ad98316bee1b6ca06e0b8` |
| `zenodo_adria_9090` | piatto Isings 46a/ Calvi gruppo A | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 1762920 | `7d78a6cc131f8138e9b6b36e51ee9d6216a4afc30b509a83514481f580349ab8` |
| `si_beaker_vase_F1980.193` | 中国瓷瓶（觚形花觚） | Smithsonian | CC0 1.0 | 1672792 | `4196bd686311b6534795680f9d5d8adf5dbb923b2a0dc50281660e69a1c793f9` |
| `si_figure_of_a_dancer` | 人物雕塑 | Smithsonian | CC0 1.0 | 2387960 | `9fa215801e145ee6b8df573095a7dca1f553b1f1e9eb3406f92c6ed5adab15b5` |
| `si_morse_vail_telegraph_key` | 电磁电报键（通信技术文物） | Smithsonian | CC0 1.0 | 3374652 | `c0c96ef81ee1d2df1062bf7d2f9467688084168879610495c4b217dda26d3dd1` |
| `si_gong_F1961.33` | 青铜觥（商周礼器） | Smithsonian | CC0 1.0 | 7430968 | `4ac50362b85ebd9491590910d5d4d6acfd1cbd881209f723586ee29efc083680` |
| `si_stereoscope_2017.111.16` | 立体镜（光学器材） | Smithsonian | CC0 1.0 | 2449100 | `a5c44c993af6292665a5eeef5ea7785b925925d89ac54d7c9bb0e750ed4f0db6` |
| `si_buddha_realms_desire` | 佛教造像 | Smithsonian | CC0 1.0 | 6729976 | `14f43c3f76e2dc0fb4e3e76c3996d69d0fdfeea5700fc0eb804e6a57ea01fe9c` |
| `si_fangyi_F1930.54` | 青铜方彝（商周礼器） | Smithsonian | CC0 1.0 | 8913508 | `ec4e0f17f0cbd2e3c95f26b6e6ad05fec895347110535bc323a9d0e31d8a692d` |
| `si_john_deere_plow` | 农具（约翰迪尔钢犁） | Smithsonian | CC0 1.0 | 6060092 | `4143c1fa993243a5a8cb8e6bcfbd49e4e93351442106ad847091ec80282e8ee0` |
| `si_tin_madame_cj_walker` | 商业包装铁盒 | Smithsonian | CC0 1.0 | 2111512 | `a16398a1a0d70f7292cec8cec7766037cc24ab8f59659eebedf8331e97a15a79` |
| `si_side_chair_1750_60` | 家具（英式边椅） | Smithsonian | CC0 1.0 | 4218176 | `452367890760115985f0584a53731eb98ae49f9e5a3f28dd856b5a933d63f1de` |
| `si_stoneware_jug_commeraw` | 炻器水罐（Thomas Commeraw） | Smithsonian | CC0 1.0 | 3305648 | `5123149e1ba791bb05ad948922084d2233a168ca66be0143feb10f2f9d45cffb` |
| `si_cabinet_door_panel` | 木雕装饰（橱柜门板） | Smithsonian | CC0 1.0 | 8769124 | `9e29c51bf8ac2b0ce530a6ff19d9874f6da1d9da61764757c231679f6c59c089` |

- **校验**：24 件 glb 均通过 GLB 头解析（各 1 mesh；Draco 扩展 `KHR_draco_mesh_compression`）；下载过程 0 失败。
- **说明**：`si_fangyi_F1930.54` 与 `si_gong_F1961.33` 为馆方分件 `part_01`；Zenodo 模型为本批新增，仍遵守原数据集 CC BY-NC-ND 4.0（仅原样教学展示，不改版/不商用）。
- **后续（G-2 第二批）**：补齐剩余 25 件（优先 Zenodo 其余 12 件 + Smithsonian 其他合适 CC0 模型，含 2 件大模型单独评估）；达标后统一评估分区、网页/Unity 接入与性能，未经确认不导入 nb9 主清单。
