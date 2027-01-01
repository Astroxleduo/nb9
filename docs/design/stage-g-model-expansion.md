# 阶段 G：免费展品模型扩充至 100 件（历史执行记录）

> **现行基线注（2027-01-01 R89 同步）**：当前活跃模型共 **107 件**（主展 38 + 扩展/特别展 69，另归档 6 件），语音 113 条，6 个常设厅 + 6 个动态厅；阶段 G 最终活跃贡献 47 件（其余早期并入/调整见 `assets/models/extended_index.json` 与 `docs/README.md`）。本文为阶段 G 执行记录，文中历史目标与当时数字仅作沿革参考。
>
> 历史目标：可加载展品模型由 51 件（31 主 + 20 扩展）扩充至约 100 件，还需约 49 件。只选免费/开放许可模型；大文件放独立 git-annex 本地资产仓，不进 `nb9` / Git LFS。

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

## G-2 第二批执行结果（2026-12-19，再下载 25 件，阶段 G 目标达成）

- **下载结果**：本批 25 件全部成功（0 失败）：Zenodo MIC_Adria_1 剩余 12 件小模型（9011/9017/9027/9080/9083/9093/9094/9095/9096/9107/9130/9159）+ Smithsonian CC0 13 件（拆信刀、门环、铸铁吊锅、Poor Cupid、银章、冰箱专利模型、消防头盔、连衣裙、牛铃、法军头盔、Colonoware 陶罐、Old Arrow Maker、Greek Slave 石膏模型）。
- **资产仓提交**：`dd8df8d feat(stage-g2): 第二批25件开放许可模型入库，阶段G目标49件达成`；`manifest.json` 现记 49 件新增模型（`downloaded_new=49`、`still_needed=0`、`stage_g_status=target_reached`）。
- **累计达标**：49 件新增模型合计 145,701,988 B（约 139.0 MiB）；许可分布：CC0 1.0（Smithsonian）25 件、CC BY-NC-ND 4.0（Zenodo）24 件。加上 nb9 原有 51 件，数量口径 51 + 49 = **100 件**。
- **范围说明**：新增 49 件目前只存在独立 annex 仓 `E:\GitRepositories\MetaCourseDesign\nb9-assets-annex`，尚未导入 nb9 主清单 / 网页 / Unity；Zenodo 剩余 21620、21656 两件大模型（约 75/89 MB）未下载（超出目标的可选补充）。

| ID | 分类 / 标题 | 来源 | 许可 | bytes | SHA256 |
| --- | --- | --- | --- | ---: | --- |
| `zenodo_adria_9093` | coppa Isings forma 44a | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 1714076 | `bd9aab6d2f771139f3de90b50c83f4fc4c641444084f02cda8135c74cbc5c8c8` |
| `zenodo_adria_9094` | coppa Isings forma 1 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 1421248 | `2fc7dd47952e945b69a62a3e245a8d6a10d8b9fb2891b047d8c0675baec7a736` |
| `zenodo_adria_9011` | coppa Isings 12 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 1893412 | `3a9dcafa4a0f3a85d1328bd7646dee9772e5e90b7b5c96ad209e96f67e1342e9` |
| `zenodo_adria_9080` | balsamario Isings 28b/ De Tommaso 42 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 1644648 | `0b00a20c66a2df46b55086137f29faa76d8e0670b57a491f1f9c3cf33f9a350d` |
| `zenodo_adria_9083` | coppa Isings 12 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 1902236 | `de7a9a43575012fea125c29153f68c3c4eff5417dd5dd54e4decc7683a2ea4e4` |
| `zenodo_adria_9017` | bottiglia Isings forma 55a/ Calvi p. 60, tav. 8:4 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 1896664 | `7f4d2581630e83347cb7ab1d9d12201b1957f0e04a7add278bc1714012ed31b2` |
| `zenodo_adria_9027` | rhyton Isings 73a | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 2997492 | `7b2590a61ccbae37b48045694f70233c88bbfdf5f6a27f8d095ed711e3fee463` |
| `zenodo_adria_9095` | bicchiere | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 3676348 | `c5567b4a3e8371d33d670172d2d429f8c4ad79ca0ca5ded5d71ef22834a6f6eb` |
| `zenodo_adria_9096` | coppa Isings forma 1 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 1836380 | `14a5ed1b4df7346950294cea0937fc8391c26750c7888061cf834e908badf734` |
| `zenodo_adria_9159` | balsamario Isings forma 6/ Calvi gruppo I/ De Tommaso tipo 7 | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 1224500 | `4a7b28b8a5bc2c3e1ae2fc9a7dcb480d858bebd2a558b7e75986cf0641ff33cd` |
| `si_cast_iron_cauldron` | 铸铁吊锅（生活器具） | Smithsonian | CC0 1.0 | 1235408 | `205a1fd69ae75d98abe9c104b781b8a44938857db03ea19a766a22eef477c6ef` |
| `si_table_knocker_elks` | 金属门饰（Elks 俱乐部桌形门环） | Smithsonian | CC0 1.0 | 921604 | `ac9b8166fab52b017bbad169cd6ab1ef5c6de4eea376e3ce858183540787cadc` |
| `zenodo_adria_9107` | amphoriskos a nastri pizzicat | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 4124268 | `0cc32808e4b49a531233ae061290ebdb7461c22866f1afdfd825ff7759c35baa` |
| `zenodo_adria_9130` | bicchiere con corpo a doppio tronco di cono | Zenodo MIC_Adria_1 | CC BY-NC-ND 4.0 | 3024460 | `8064cfde27e2700c38372b311a0db1d6bacb2cfa20a5c03fde5faab8767e5d9c` |
| `si_letter_opener_black_star_line` | 纪念品/工艺刀具（Black Star Line 拆信刀） | Smithsonian | CC0 1.0 | 866360 | `6e147fb9d4346f3c0ab8e95d33d61b7ffa392ae936010b40571fb099bd09009d` |
| `si_poor_cupid_SAAM1983.95.182` | 雕塑（Poor Cupid） | Smithsonian | CC0 1.0 | 1494096 | `2602ff1697b064ca1df07781396b60058032e528e3eecd3f444c13721f1cc0f8` |
| `si_andrew_jackson_medal` | 纪念银章（安德鲁·杰克逊） | Smithsonian | CC0 1.0 | 2120164 | `2c8284a2f67fad46d149aefa29e7b36f6bb52b38ddf0a81fe9bebfacc97d9d58` |
| `si_cowbell_nmah_2018.0174.01` | 牛铃（金属工艺） | Smithsonian | CC0 1.0 | 3217172 | `23f93bf80de45b570fa44239b00fce6f2b32f00ac6a813eaec73069a81d8c5d0` |
| `si_dress_1piece` | 服饰（连衣裙） | Smithsonian | CC0 1.0 | 3016804 | `2b78e39c50cd963d531a4af88f24f2af58b3799bcf704a6447442abfa1ed4439` |
| `si_fire_hat_mechanic_engine` | 消防头盔（工艺/服饰） | Smithsonian | CC0 1.0 | 3003356 | `b79b4215eed27cb9947ccb09f59358a5a622d1aff68e0ecd3bbbe8ba4e5a70b0` |
| `si_refrigerator_patent_2012.113.2` | 专利模型（冰箱，Thomas Elkins） | Smithsonian | CC0 1.0 | 2483916 | `e70b8ccd3abb1f0979009fa69008295c7ee4f81bb7674f8a8c37e7bf035c5596` |
| `si_french_adrian_helmet_2017.111.9` | 军用头盔（法国阿德里安盔） | Smithsonian | CC0 1.0 | 3452208 | `9aa3386341e0aa896122cd4856538abc02a4e1b36a4ac770b84c3471c54a51f4` |
| `si_old_arrow_maker` | 人物雕塑（Old Arrow Maker） | Smithsonian | CC0 1.0 | 3887220 | `8d69ed8fef920a977a516db12eeff5aa20f312b932f947b8ba6784ef1eaf1448` |
| `si_greek_slave_plaster_cast` | 雕塑石膏模型（Greek Slave） | Smithsonian | CC0 1.0 | 4790820 | `f6341b995e7d6562e0615915f7caedbd2566ab2c7d6f931588002cc6f7a01813` |
| `si_colonoware_pot_2017.108.1.1` | 陶罐（Colonoware） | Smithsonian | CC0 1.0 | 3880192 | `5813dd930472d5cb2b8917b37252115dd129d05900007ec50a3761215fa8cf1a` |

- **校验**：25 件均通过 GLB 头解析（各 1 mesh，Draco 扩展 `KHR_draco_mesh_compression`）；`git annex whereis` 确认本地 annex 副本，`fsck --fast` 仍提示 1/2 副本（备份远程未接入，预期）。
- **下一步（G-3）**：阶段 G 数量目标已达成，转入分区与接入评估：核对 49 件新增模型的主题/许可/体积分布，提出主展/扩展/新专题分区与网页/Unity 接入顺序，检查许可标注（尤其 CC BY-NC-ND 4.0 原样展示/禁止改编）后再决定是否导入 nb9 主清单。

## G-3 分区与接入评估（2026-12-19，仅文本/JSON 评估，未导入 nb9 主清单/网页/Unity）

### 统计口径

- 新增模型：**49 件**，合计 **145,701,988 B**（约 139.0 MiB）；来源：25 件 Smithsonian Open Access + 24 件 Zenodo MIC_Adria_1。
- 许可：CC0 1.0 (Smithsonian) **25 件**（可自由使用，建议保留来源署名）；CC BY-NC-ND 4.0 (Zenodo) **24 件**（必须署名、仅非商业、**禁止演绎/改编**，仅原样教学展示与分发）。
- 格式与性能线索：49 件均为 GLB，均为 1 mesh / 1 material（清单记录）；含 `KHR_draco_mesh_compression` 扩展 **49/49**；体积分布：<1MB 2 件、1-2MB 16 件、2-3MB 15 件、3-4MB 9 件、>=4MB 7 件。
- Zenodo 年代分布（period）：seconda metà I secolo 10 件、I secolo 6 件、metà I secolo 2 件、fine I secolo a.C. - inizio I secolo d.C. 2 件、sec. I d.C. 1 件、50-150 1 件、prima metà I secolo 1 件、II secolo 1 件（古罗马/晚期罗马玻璃器类型学，Isings 器型编号）。

### 建议分区

| 分区 | 件数 | 内容与许可约束 | 接入建议 |
| --- | --- | --- | --- |
| A 主展 / 现有区 | 现有 31 件主展 + 20 件扩展 | 保持不变，不修改现有 51 件资产与 LFS | — |
| B 新增扩展区：跨文明工艺与生活（Smithsonian CC0 25 件） | 25 | 可从 CC0 25 件中优先接入；按 4 个小组：①中国/亚洲器物（瓷瓶、方彝、觥、佛教造像、舞者、木雕等）；②近现代技术与生活（电报键、立体镜、冰箱专利、钢犁、铸铁锅、牛铃、水罐、陶罐、包装铁盒等）；③服饰与军事（连衣裙、消防头盔、阿德里安盔、银章、门环、拆信刀）；④雕塑（Poor Cupid、Old Arrow Maker、Greek Slave 石膏模型）。 | 网页/Unity 扩展馆或新专题「世界工艺与生活」；可按单件逐件确认接入 |
| C 新专题：亚得里亚古罗马玻璃器（Zenodo CC BY-NC-ND 4.0 24 件） | 24 | 按器型分组展示（coppa/bicchiere/olla/brocca/balsamario/bottiglia/anfora/piatto/rhyton/amphoriskos）；必须保留原样文件，禁止 Draco 重压缩、网格简化、材质/贴图改写或改名重组为衍生模型；界面固定显示作者（XRculture / Museo archeologico nazionale di Adria；Altair4 Multimedia Srl、Inception Srl）、许可链接与「非商业·禁止演绎·原样展示」标识。 | 定位为独立设区/专题页，不与主展混排；建议在页面/展台显著位置给出许可与来源链接，仅教学非商业使用 |

### 网页 / Unity 接入优先级

1. **先接入 CC0 Smithsonian 25 件中体积最小、单网格的 8–10 件**（如 `si_letter_opener_black_star_line` 0.87MB、`si_table_knocker_elks` 0.92MB、`si_cast_iron_cauldron` 1.24MB、`si_poor_cupid` 1.49MB 等）做流程验证：GLB 头有效、Draco 扩展可解；确认后再扩到全部 25 件。
2. **Zenodo CC BY-NC-ND 24 件**放到下一批：先在网页/展台确认许可标识与署名展示，再接入；ND 约束下不做任何文件级转换/压缩，原 GLB 直接加载。
3. **Unity 端**：项目已有 glTFast + Draco 运行时（`Library/ScriptAssemblies/Draco.dll`、`glTFast.dll`），优先用 glTFast 按需加载 + 单展台一个实例；`RuntimeAiManager`/`AiMainCatalog` 主展目录不自动加入新增 49 件，需用户确认后单独维护扩展目录与场景引用；不修改现有 51 件模型。
4. **网页端**：需配置 DRACOLoader 与 decoder 资源，按展品懒加载；列表页使用缩略图/元数据，点击后再加载 GLB；不一次性加载 145.7MB。

### 性能与许可注意事项

- **Draco**：49 件全部使用 Draco 压缩，网页必须配 `DRACOLoader`；Unity 需确认 glTFast Draco 插件启用；解压发生在加载时，建议单件加载 + 进度/加载动画，避免同屏多件大网格同时解压。
- **贴图/材质**：清单显示基本 1 mesh/1 material；导入前检查内嵌贴图分辨率与压缩格式（GLB 内嵌，需注意移动端内存）；加载后释放临时 RenderTexture/未使用缓存。
- **体积**：单件 0.87–4.79MB，49 件共 145.7MB；建议网页按需加载、Unity 分展台异步加载，不纳入首屏/初始场景。
- **CC BY-NC-ND 4.0（24 件）**：署名（TASL：Title/Author/Source/License）+ 非商业 + 禁止改编；仅可原样展示与分发，不得重压缩、重拓扑、改材质贴图、改成其他格式后作为改编作品发布；UI 与文档需写明来源 Zenodo record 18444353 与许可 URL。
- **CC0（25 件）**：可自由使用/修改，但建议仍保留 Smithsonian 对象号、来源链接与署名，便于追溯。
- **备份/副本**：annex 目前仅本地 1 份（`fsck --fast` 报 1/2 副本），需后续配置第二副本/备份远程；本轮未推送任何远端。

### 本批模型清单（按来源）

**Smithsonian CC0（25 件，按体积升序）**

| ID | 分类/标题 | 许可 | bytes |
| --- | --- | --- | --- |
| si_letter_opener_black_star_line | 纪念品/工艺刀具（Black Star Line 拆信刀） | CC0 1.0 (Smithsonian Open Access) | 866,360 |
| si_table_knocker_elks | 金属门饰（Elks 俱乐部桌形门环） | CC0 1.0 (Smithsonian Open Access) | 921,604 |
| si_cast_iron_cauldron | 铸铁吊锅（生活器具） | CC0 1.0 (Smithsonian Open Access) | 1,235,408 |
| si_poor_cupid_SAAM1983.95.182 | 雕塑（Poor Cupid） | CC0 1.0 (Smithsonian Open Access) | 1,494,096 |
| si_beaker_vase_F1980.193 | 中国瓷瓶（觚形花觚） | CC0 1.0 (Smithsonian Open Access) | 1,672,792 |
| si_tin_madame_cj_walker | 商业包装铁盒 | CC0 1.0 (Smithsonian Open Access) | 2,111,512 |
| si_andrew_jackson_medal | 纪念银章（安德鲁·杰克逊） | CC0 1.0 (Smithsonian Open Access) | 2,120,164 |
| si_figure_of_a_dancer | 人物雕塑 | CC0 1.0 (Smithsonian Open Access) | 2,387,960 |
| si_stereoscope_2017.111.16 | 立体镜（光学器材） | CC0 1.0 (Smithsonian Open Access) | 2,449,100 |
| si_refrigerator_patent_2012.113.2 | 专利模型（冰箱，Thomas Elkins） | CC0 1.0 (Smithsonian Open Access) | 2,483,916 |
| si_fire_hat_mechanic_engine | 消防头盔（工艺/服饰） | CC0 1.0 (Smithsonian Open Access) | 3,003,356 |
| si_dress_1piece | 服饰（连衣裙） | CC0 1.0 (Smithsonian Open Access) | 3,016,804 |
| si_cowbell_nmah_2018.0174.01 | 牛铃（金属工艺） | CC0 1.0 (Smithsonian Open Access) | 3,217,172 |
| si_stoneware_jug_commeraw | 炻器水罐（Thomas Commeraw） | CC0 1.0 (Smithsonian Open Access) | 3,305,648 |
| si_morse_vail_telegraph_key | 电磁电报键（通信技术文物） | CC0 1.0 (Smithsonian Open Access) | 3,374,652 |
| si_french_adrian_helmet_2017.111.9 | 军用头盔（法国阿德里安盔） | CC0 1.0 (Smithsonian Open Access) | 3,452,208 |
| si_colonoware_pot_2017.108.1.1 | 陶罐（Colonoware） | CC0 1.0 (Smithsonian Open Access) | 3,880,192 |
| si_old_arrow_maker | 人物雕塑（Old Arrow Maker） | CC0 1.0 (Smithsonian Open Access) | 3,887,220 |
| si_side_chair_1750_60 | 家具（英式边椅） | CC0 1.0 (Smithsonian Open Access) | 4,218,176 |
| si_greek_slave_plaster_cast | 雕塑石膏模型（Greek Slave） | CC0 1.0 (Smithsonian Open Access) | 4,790,820 |
| si_john_deere_plow | 农具（约翰迪尔钢犁） | CC0 1.0 (Smithsonian Open Access) | 6,060,092 |
| si_buddha_realms_desire | 佛教造像 | CC0 1.0 (Smithsonian Open Access) | 6,729,976 |
| si_gong_F1961.33 | 青铜觥（商周礼器） | CC0 1.0 (Smithsonian Open Access) | 7,430,968 |
| si_cabinet_door_panel | 木雕装饰（橱柜门板） | CC0 1.0 (Smithsonian Open Access) | 8,769,124 |
| si_fangyi_F1930.54 | 青铜方彝（商周礼器） | CC0 1.0 (Smithsonian Open Access) | 8,913,508 |

**Zenodo MIC_Adria_1（24 件，CC BY-NC-ND 4.0）**

| ID | 器型/标题 | 年代 period | bytes |
| --- | --- | --- | --- |
| zenodo_adria_9107 | amphoriskos a nastri pizzicat | II secolo | 4,124,268 |
| zenodo_adria_9001 | anfora Isings 15 | I secolo | 2,317,240 |
| zenodo_adria_9080 | balsamario Isings 28b/ De Tommaso 42 | seconda metà I secolo | 1,644,648 |
| zenodo_adria_9159 | balsamario Isings forma 6/ Calvi gruppo I/ De Tommaso tipo 7 | prima metà I secolo | 1,224,500 |
| zenodo_adria_21482 | bicchiere | sec. I d.C. | 2,246,452 |
| zenodo_adria_9095 | bicchiere | seconda metà I secolo | 3,676,348 |
| zenodo_adria_21517 | bicchiere Isings 31 | I secolo | 3,430,512 |
| zenodo_adria_9130 | bicchiere con corpo a doppio tronco di cono | seconda metà I secolo | 3,024,460 |
| zenodo_adria_9017 | bottiglia Isings forma 55a/ Calvi p. 60, tav. 8:4 | 50-150 | 1,896,664 |
| zenodo_adria_9004 | brocca Isings 14 | seconda metà I secolo | 1,896,960 |
| zenodo_adria_9009 | brocca Isings 53 | seconda metà I secolo | 2,541,772 |
| zenodo_adria_9028 | brocca Isings 58 | seconda metà I secolo | 1,678,868 |
| zenodo_adria_9011 | coppa Isings 12 | I secolo | 1,893,412 |
| zenodo_adria_9083 | coppa Isings 12 | I secolo | 1,902,236 |
| zenodo_adria_9120 | coppa Isings 41b/ Calvi gruppo F | I secolo | 2,095,012 |
| zenodo_adria_9094 | coppa Isings forma 1 | fine I secolo a.C. - inizio I secolo d.C. | 1,421,248 |
| zenodo_adria_9096 | coppa Isings forma 1 | fine I secolo a.C. - inizio I secolo d.C. | 1,836,380 |
| zenodo_adria_9082 | coppa Isings forma 17/ Calvi gruppo G, pp. 70-71, tav. C:11 | metà I secolo | 1,991,336 |
| zenodo_adria_9093 | coppa Isings forma 44a | I secolo | 1,714,076 |
| zenodo_adria_9016 | olla Isings 64 | seconda metà I secolo | 2,215,812 |
| zenodo_adria_9145 | olla Isings 64 variante | seconda metà I secolo | 2,143,800 |
| zenodo_adria_9090 | piatto Isings 46a/ Calvi gruppo A | seconda metà I secolo | 1,762,920 |
| zenodo_adria_9003 | piatto Isings 47 | metà I secolo | 2,232,744 |
| zenodo_adria_9027 | rhyton Isings 73a | seconda metà I secolo | 2,997,492 |

- **决策点（未执行）**：是否将新增 49 件导入 nb9 主清单/网页/Unity、导入范围与展区编排，需用户确认；当前仅存在 annex 仓 `E:\GitRepositories\MetaCourseDesign\nb9-assets-annex`。

## G-3 第 1 批导入 nb9 主仓（2026-12-19，7/49 件）

- **范围**：从 `nb9-assets-annex` 按 manifest 校验（SHA256/bytes/glTF 魔数）后复制 7 件到 `assets/models/stage_g/<id>/`：`si_beaker_vase_F1980.193`、`si_figure_of_a_dancer`、`si_morse_vail_telegraph_key`、`si_gong_F1961.33`（Smithsonian CC0 1.0，4 件）与 `zenodo_adria_21517`、`zenodo_adria_21482`、`zenodo_adria_9016`（Zenodo CC BY-NC-ND 4.0，3 件）；2 张现有缩略图（21517/21482）一并导入，9016 缩略图为未完成 `.tmp` 不导入（`cover:null`）。
- **总量**：7 件合计 22,759,148 B、899,998 三角面，均为 Draco 压缩 glb；新增目录 `assets/models/stage_g/` 内 `README.md` 记录逐件来源/许可/署名/SHA256。未修改现有 51 件资产文件与既有 LFS 指针，仅按仓库 `.gitattributes` 规则新增 LFS 文件；**未推送 GitHub/LFS 远端**。
- **接入**：
  - `assets/models/extended_index.json` 追加独立分组 `stage_g`（7 件，特别展/扩展区，不并入 31 件主清单），`totals` 增加 `stage_g_items/stage_g_bytes/stage_g_tris`；
  - `backend/tests/test_extended.py` 更新预期为 3 分组 / 27 件扩展 / 58 件总模型（31 主 + 6 早期 + 14 开放许可 + 7 阶段 G）；
  - `docs/build_preview_data.py` 校验改为动态扩展总数并保留早期 6/开放 14 约束，重新生成 `docs/exhibit-preview-data.js`；`docs/exhibit-preview-v2.html` 文案更新为 58 件（特别展 27 件，阶段 G 第 1 批 7 件）；
  - `UnityVR/Assets/Scripts/Exhibits/ExtendedExhibitManager.cs` 新增 `StageGX/StageGZ` 共 64 槽（大厅西侧北段 4×16，行列间距 ≥3.5/4.5 m），`stage_g` 独立分批、独立标题/导览牌计数，不写入 SampleScene；`docs/validate_extended_layout.py` 纳入 64 槽校验并输出 9 个展品小批次（含 3 件入口陈设）。
- **验证**：`docs/build_preview_data.py` ok=true（58 模型）；`docs/validate_extended_layout.py` ok=true；`pytest -q` 96 passed；Roslyn csc 80 源 exit 0（仅既有 `RuntimeAiManager` 2 warning）；Unity refresh 后 0 error；Editor 探针 `%TEMP%\stage_g_probe.cs` 70/70 通过（索引 3 组/27 项、7 件 glb 存在与魔数、64 槽、9 批次、24 展品槽+3 陈设、16 工具、离线自检与旧命令兼容），编辑态未进入 Play。
- **回退方案**：删除 `assets/models/stage_g/` 新增文件；从 `extended_index.json` 移除 `stage_g` 分组及 `totals.stage_g_*`；恢复 `ExtendedExhibitManager.cs` 的 StageG 槽位/分批与导览牌计数；恢复测试与展示页计数（可从提交 diff 反向撤回，不影响既有 51 件资产、主清单 31 件与既有特别展 20 件）。
- **剩余 42 件（第 2 批起每批 ≤7 件）**：`zenodo_adria_9004`, `zenodo_adria_9028`, `zenodo_adria_9120`, `zenodo_adria_9003`, `zenodo_adria_9145`, `zenodo_adria_9009`, `zenodo_adria_9001`, `zenodo_adria_9082`, `zenodo_adria_9090`, `si_stereoscope_2017.111.16`, `si_buddha_realms_desire`, `si_fangyi_F1930.54`, `si_john_deere_plow`, `si_tin_madame_cj_walker`, `si_side_chair_1750_60`, `si_stoneware_jug_commeraw`, `si_cabinet_door_panel`, `zenodo_adria_9093`, `zenodo_adria_9094`, `zenodo_adria_9011`, `zenodo_adria_9080`, `zenodo_adria_9083`, `zenodo_adria_9017`, `zenodo_adria_9027`, `zenodo_adria_9095`, `zenodo_adria_9096`, `zenodo_adria_9159`, `si_cast_iron_cauldron`, `si_table_knocker_elks`, `zenodo_adria_9107`, `zenodo_adria_9130`, `si_letter_opener_black_star_line`, `si_poor_cupid_SAAM1983.95.182`, `si_andrew_jackson_medal`, `si_cowbell_nmah_2018.0174.01`, `si_dress_1piece`, `si_fire_hat_mechanic_engine`, `si_refrigerator_patent_2012.113.2`, `si_french_adrian_helmet_2017.111.9`, `si_old_arrow_maker`, `si_greek_slave_plaster_cast`, `si_colonoware_pot_2017.108.1.1`。

## G-3 第 2 批导入 nb9 主仓（2026-12-19，累计 14/49 件）

- **范围**：从 annex 仓校验 SHA256/bytes/glTF 魔数后新增导入 7 件 Zenodo MIC_Adria_1（CC BY-NC-ND 4.0）到 `assets/models/stage_g/`：`zenodo_adria_9004`、`zenodo_adria_9028`、`zenodo_adria_9120`、`zenodo_adria_9003`、`zenodo_adria_9145`、`zenodo_adria_9009`、`zenodo_adria_9001`；合计 14,906,396 B、699,998 三角面，均为 Draco glb；本批无可用缩略图（`cover:null`），annex 中 `9001_optimized.glb.part` 未导入。`assets/models/stage_g/README.md` 已更新为累计 14 件逐件署名/许可/SHA256。
- **接入与校验**：`assets/models/extended_index.json` 的 `stage_g` 分组追加 7 件（保留第 1 批 7 件顺序与字段），`totals` 更新为 14 件 / 37,665,544 B / 1,599,996 三角面；后端测试预期更新为 3 组 / 34 扩展 / 65 总模型（31 主 + 6 早期 + 14 开放许可 + 14 阶段 G）；`docs/build_preview_data.py` 重新生成 `docs/exhibit-preview-data.js` 与 `docs/exhibit-preview-v2.html`（65 件，特别展 34）；Unity `ExtendedExhibitManager` 既有 64 槽足够容纳 14 件，无需改槽位/场景 YAML；`docs/validate_extended_layout.py` 校验 34 件扩展（22 件 Draco）ok=true；`pytest -q` 96 passed。
- **回退方案**：删除本批 `assets/models/stage_g/<7个新id>/` 文件；从 `extended_index.json` `stage_g.items` 移除本批 7 条并恢复 `totals` 与 README；恢复测试/展示数据/文案计数；不影响第 1 批 7 件、现有 51 件资产与既有特别展 20 件。未推送 GitHub/LFS，新增 glb 仅本地 LFS 指针。
- **剩余 35 件（第 3 批起每批 ≤7 件）**：`zenodo_adria_9082`, `zenodo_adria_9090`, `si_stereoscope_2017.111.16`, `si_buddha_realms_desire`, `si_fangyi_F1930.54`, `si_john_deere_plow`, `si_tin_madame_cj_walker`, `si_side_chair_1750_60`, `si_stoneware_jug_commeraw`, `si_cabinet_door_panel`, `zenodo_adria_9093`, `zenodo_adria_9094`, `zenodo_adria_9011`, `zenodo_adria_9080`, `zenodo_adria_9083`, `zenodo_adria_9017`, `zenodo_adria_9027`, `zenodo_adria_9095`, `zenodo_adria_9096`, `zenodo_adria_9159`, `si_cast_iron_cauldron`, `si_table_knocker_elks`, `zenodo_adria_9107`, `zenodo_adria_9130`, `si_letter_opener_black_star_line`, `si_poor_cupid_SAAM1983.95.182`, `si_andrew_jackson_medal`, `si_cowbell_nmah_2018.0174.01`, `si_dress_1piece`, `si_fire_hat_mechanic_engine`, `si_refrigerator_patent_2012.113.2`, `si_french_adrian_helmet_2017.111.9`, `si_old_arrow_maker`, `si_greek_slave_plaster_cast`, `si_colonoware_pot_2017.108.1.1`。

## G-3 第 3 批导入 nb9 主仓（2026-12-19，累计 21/49 件）

- **范围**：从 annex 仓校验 SHA256/bytes/glTF 魔数后新增导入 7 件到 `assets/models/stage_g/`：`zenodo_adria_9082`、`zenodo_adria_9090`（Zenodo MIC_Adria_1，CC BY-NC-ND 4.0，2 件）与 `si_stereoscope_2017.111.16`、`si_buddha_realms_desire`、`si_fangyi_F1930.54`、`si_john_deere_plow`、`si_tin_madame_cj_walker`（Smithsonian CC0 1.0，5 件）；合计 30,018,444 B、946,911 三角面；Zn 2 件为 Draco glb，Smithsonian 5 件为普通 glb；本批无可用缩略图（`cover:null`）。`assets/models/stage_g/README.md` 已更新为累计 21 件逐件来源/许可/署名/SHA256。
- **接入与校验**：`assets/models/extended_index.json` 的 `stage_g` 分组追加到 21 件（保留前两批 14 件顺序/字段），`totals` 为 21 件 / 67,683,988 B / 2,546,907 三角面；后端测试更新为 3 组 / 41 扩展 / 72 总模型并 96 passed；`docs/build_preview_data.py` 重新生成 `docs/exhibit-preview-data.js`，`docs/exhibit-preview-v2.html` 同步 72 件（特别展 41）；`docs/validate_extended_layout.py` ok=true（41 扩展/29 Draco）；Unity `ExtendedExhibitManager` 64 槽足够容纳 21 件（后续到 49 件仍足够），本轮未改 Unity 代码/场景 YAML。
- **回退方案**：删除本批 `assets/models/stage_g/<7个新id>/`；从 `extended_index.json` `stage_g.items` 移除本批 7 条并恢复 `totals` 与 README；恢复测试/展示数据/文案计数；不影响前两批 14 件、现有 51 件资产与既有特别展 20 件。未推送 GitHub/LFS，新增 glb 仅本地 LFS 指针。
- **剩余 28 件（第 4 批起每批 ≤7 件）**：`si_side_chair_1750_60`, `si_stoneware_jug_commeraw`, `si_cabinet_door_panel`, `zenodo_adria_9093`, `zenodo_adria_9094`, `zenodo_adria_9011`, `zenodo_adria_9080`, `zenodo_adria_9083`, `zenodo_adria_9017`, `zenodo_adria_9027`, `zenodo_adria_9095`, `zenodo_adria_9096`, `zenodo_adria_9159`, `si_cast_iron_cauldron`, `si_table_knocker_elks`, `zenodo_adria_9107`, `zenodo_adria_9130`, `si_letter_opener_black_star_line`, `si_poor_cupid_SAAM1983.95.182`, `si_andrew_jackson_medal`, `si_cowbell_nmah_2018.0174.01`, `si_dress_1piece`, `si_fire_hat_mechanic_engine`, `si_refrigerator_patent_2012.113.2`, `si_french_adrian_helmet_2017.111.9`, `si_old_arrow_maker`, `si_greek_slave_plaster_cast`, `si_colonoware_pot_2017.108.1.1`。

## G-3 第 4 批导入 nb9 主仓（2026-12-19，累计 28/49 件）

- **范围**：从 annex 仓校验 SHA256/bytes/glTF 魔数后新增导入 7 件到 `assets/models/stage_g/`：`si_side_chair_1750_60`、`si_stoneware_jug_commeraw`、`si_cabinet_door_panel`（Smithsonian CC0 1.0，3 件）与 `zenodo_adria_9093`、`zenodo_adria_9094`、`zenodo_adria_9011`、`zenodo_adria_9080`（Zenodo CC BY-NC-ND 4.0，4 件）；合计 22,966,332 B、849,988 三角面；本批无可用缩略图（`cover:null`）。`assets/models/stage_g/README.md` 已更新为累计 28 件逐件来源/许可/署名/SHA256。
- **接入与校验**：`assets/models/extended_index.json` 的 `stage_g` 分组追加到 28 件，`totals` 为 28 件 / 90,650,320 B / 3,396,895 三角面；后端测试更新为 3 组 / 48 扩展 / 79 总模型并修正含逗号/括号文件名 URL 编码断言（`unquote` 后比较）→ 96 passed；`docs/build_preview_data.py` 重新生成 `docs/exhibit-preview-data.js`，`docs/exhibit-preview-v2.html` 同步 79 件（特别展 48）；`docs/validate_extended_layout.py` ok=true（48 扩展/36 Draco）；Unity `ExtendedExhibitManager` 64 槽仍足够（28 件），本轮未改 Unity 代码/场景 YAML。
- **回退方案**：删除本批 `assets/models/stage_g/<7个新id>/`；从 `extended_index.json` `stage_g.items` 移除本批 7 条并恢复 `totals` 与 README；恢复测试/展示数据/文案计数与 URL 断言（可保留 unquote 修正）；不影响前三批 21 件、现有 51 件资产与既有特别展 20 件。未推送 GitHub/LFS，新增 glb 仅本地 LFS 指针。
- **剩余 21 件（第 5 批起每批 ≤7 件）**：`zenodo_adria_9083`, `zenodo_adria_9017`, `zenodo_adria_9027`, `zenodo_adria_9095`, `zenodo_adria_9096`, `zenodo_adria_9159`, `si_cast_iron_cauldron`, `si_table_knocker_elks`, `zenodo_adria_9107`, `zenodo_adria_9130`, `si_letter_opener_black_star_line`, `si_poor_cupid_SAAM1983.95.182`, `si_andrew_jackson_medal`, `si_cowbell_nmah_2018.0174.01`, `si_dress_1piece`, `si_fire_hat_mechanic_engine`, `si_refrigerator_patent_2012.113.2`, `si_french_adrian_helmet_2017.111.9`, `si_old_arrow_maker`, `si_greek_slave_plaster_cast`, `si_colonoware_pot_2017.108.1.1`。

## G-3 第 5 批导入 nb9 主仓（2026-12-19，累计 35/49 件）

- **范围**：从 annex 仓校验 SHA256/bytes/glTF 魔数后新增导入 7 件到 `assets/models/stage_g/`：`zenodo_adria_9083`、`zenodo_adria_9017`、`zenodo_adria_9027`、`zenodo_adria_9095`、`zenodo_adria_9096`、`zenodo_adria_9159`（Zenodo CC BY-NC-ND 4.0，6 件，均 Draco）与 `si_cast_iron_cauldron`（Smithsonian CC0 1.0，1 件）；合计 14,769,028 B、719,996 三角面；无可用缩略图（`cover:null`）。`assets/models/stage_g/README.md` 已更新为累计 35 件逐件来源/许可/署名/SHA256。
- **接入与校验**：`assets/models/extended_index.json` 的 `stage_g` 分组追加到 35 件，`totals` 为 35 件 / 105,419,348 B / 4,116,891 三角面；后端测试更新为 3 组 / 55 扩展 / 86 总模型并 96 passed；`docs/build_preview_data.py` 重新生成 `docs/exhibit-preview-data.js`，`docs/exhibit-preview-v2.html` 同步 86 件（特别展 55）；`docs/validate_extended_layout.py` ok=true（55 扩展/43 Draco）；Unity `ExtendedExhibitManager` 64 槽仍足够（35 件），本轮未改 Unity 代码/场景 YAML。
- **回退方案**：删除本批 `assets/models/stage_g/<7个新id>/`；从 `extended_index.json` `stage_g.items` 移除本批 7 条并恢复 `totals` 与 README；恢复测试/展示数据/文案计数；不影响前四批 28 件、现有 51 件资产与既有特别展 20 件。未推送 GitHub/LFS，新增 glb 仅本地 LFS 指针。
- **剩余 14 件（第 6 批起每批 ≤7 件）**：`si_table_knocker_elks`, `zenodo_adria_9107`, `zenodo_adria_9130`, `si_letter_opener_black_star_line`, `si_poor_cupid_SAAM1983.95.182`, `si_andrew_jackson_medal`, `si_cowbell_nmah_2018.0174.01`, `si_dress_1piece`, `si_fire_hat_mechanic_engine`, `si_refrigerator_patent_2012.113.2`, `si_french_adrian_helmet_2017.111.9`, `si_old_arrow_maker`, `si_greek_slave_plaster_cast`, `si_colonoware_pot_2017.108.1.1`。

## G-3 第 6 批导入 nb9 主仓（2026-12-19，累计 42/49 件）

- **范围**：从 annex 仓校验 SHA256/bytes/glTF 魔数后新增导入 7 件 Smithsonian CC0 1.0 到 `assets/models/stage_g/`：`si_table_knocker_elks`、`si_letter_opener_black_star_line`、`si_poor_cupid_SAAM1983.95.182`、`si_andrew_jackson_medal`、`si_cowbell_nmah_2018.0174.01`、`si_dress_1piece`、`si_fire_hat_mechanic_engine`；合计 14,639,556 B、974,641 三角面；均 Draco、无可用缩略图（`cover:null`）。`assets/models/stage_g/README.md` 已更新为累计 42 件逐件来源/许可/署名/SHA256。
- **接入与校验**：`assets/models/extended_index.json` 的 `stage_g` 分组追加到 42 件，`totals` 为 42 件 / 120,058,904 B / 5,091,532 三角面（许可累计 CC0 20 件 + CC BY-NC-ND 22 件）；后端测试更新为 3 组 / 62 扩展 / 93 总模型并 96 passed；`docs/build_preview_data.py` 重新生成 `docs/exhibit-preview-data.js`，`docs/exhibit-preview-v2.html` 同步 93 件（特别展 62）；`docs/validate_extended_layout.py` ok=true（62 扩展/50 Draco/StageG 64 槽已用 42）；Unity `ExtendedExhibitManager` 64 槽仍足够（42 件），本轮未改 Unity 代码/场景 YAML。
- **回退方案**：删除本批 `assets/models/stage_g/<7个新id>/`；从 `extended_index.json` `stage_g.items` 移除本批 7 条并恢复 `totals` 与 README；恢复测试/展示数据/文案计数；不影响前五批 35 件、现有 51 件资产与既有特别展 20 件。未推送 GitHub/LFS，新增 glb 仅本地 LFS 指针。
- **剩余 7 件（第 7 批，最后一批）**：`zenodo_adria_9107`（4124268 B / CC BY-NC-ND）, `zenodo_adria_9130`（3024460 B / CC BY-NC-ND）, `si_refrigerator_patent_2012.113.2`（2483916 B / CC0）, `si_french_adrian_helmet_2017.111.9`（3452208 B / CC0）, `si_old_arrow_maker`（3887220 B / CC0）, `si_greek_slave_plaster_cast`（4790820 B / CC0）, `si_colonoware_pot_2017.108.1.1`（3880192 B / CC0）。

## G-3 第 7 批导入 nb9 主仓（2026-12-19，累计 49/49 件，全部导入完成）

- **范围**：从 annex 仓校验 SHA256/bytes/glTF 魔数后新增导入最后 7 件到 `assets/models/stage_g/`：`zenodo_adria_9107`、`zenodo_adria_9130`（Zenodo CC BY-NC-ND 4.0）与 `si_refrigerator_patent_2012.113.2`、`si_french_adrian_helmet_2017.111.9`、`si_old_arrow_maker`、`si_greek_slave_plaster_cast`、`si_colonoware_pot_2017.108.1.1`（Smithsonian CC0 1.0）；合计 25,643,084 B、899,975 三角面；均 Draco、无可用缩略图（`cover:null`）。`assets/models/stage_g/README.md` 已更新为累计 49 件逐件来源/许可/署名/SHA256。
- **接入与校验**：`assets/models/extended_index.json` 的 `stage_g` 分组追加到 49 件，`totals` 为 49 件 / 145,701,988 B / 5,991,507 三角面（许可累计 CC0 25 件 + CC BY-NC-ND 24 件）；后端测试更新为 3 组 / 69 扩展 / 100 总模型并 96 passed；`docs/build_preview_data.py` 重新生成 `docs/exhibit-preview-data.js`，`docs/exhibit-preview-v2.html` 同步 100 件（特别展 69）；`docs/validate_extended_layout.py` ok=true（69 扩展/57 Draco/StageG 64 槽已用 49）；Unity `ExtendedExhibitManager` 64 槽容纳 49 件，本轮未改 Unity 代码/场景 YAML。
- **回退方案**：删除本批 `assets/models/stage_g/<7个新id>/`；从 `extended_index.json` `stage_g.items` 移除本批 7 条并恢复 `totals` 与 README；恢复测试/展示数据/文案计数；不影响前六批 42 件、现有 51 件资产与既有特别展 20 件。未推送 GitHub/LFS，新增 glb 仅本地 LFS 指针。
- **结项总结（49/49）**：目标 49 件已全部导入并接入扩展索引/后端校验/展示页/Unity 特别展读取链路（7 批提交：`0e35c37`、`2d84328`、`1687017`、`afb6ba6`、`2050d20`、`1d48912`、本批）；累计 49 件（Smithsonian CC0 25 件 + Zenodo CC BY-NC-ND 24 件），145,701,988 B / 5,991,507 三角面，2 张缩略图，全部位于独立 `stage_g` 分组（不并入主展厅 31 件），未修改现有 51 件资产、既有 LFS/`.gitattributes` 或主展品/既有特别展 20 件，未向 GitHub/LFS 推送。

