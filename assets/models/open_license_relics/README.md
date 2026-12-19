# 开放许可外部文物模型合集（Open-license Relics Batch 01）

> 本目录是 **独立的外部参考/备选素材批次**，**不加入**现有 `backend/content/exhibits.json` 的 19 件宁波博物馆展品，也不影响现有后端/Unity 功能；仅存放免费、开放许可来源的 GLB 模型与来源元数据，供后续展厅/预览页/建模参考选用。

- 采集日期：2026-12-16
- 模型总数：**14** 件，GLB 合计 **69.0 MB**
- 机器可读清单：`manifest.json`（每件含来源 URL、许可、作者/署名、字节数、SHA-256、GLB 网格/材质/扩展信息）
- 采集网络：下载时临时使用本机代理加速（不影响仓库配置）；已逐件校验 GLB 文件头与 JSON 块

## 一、来源与许可（请先看）

### 1) Zenodo · XRculture D2.2 · `MIC_Adria_1`（8 件，意大利罗马时期玻璃器）
- 数据提供：Museo archeologico nazionale di Adria（意大利阿德里亚国家考古博物馆）；XRculture 项目 D2.2 交付数据集。
- DOI / 记录：https://doi.org/10.5281/zenodo.18444353 （记录 18444353）
- 许可：**CC BY-NC-ND 4.0**（署名—非商业性使用—禁止演绎）
- 使用限制（重要）：**仅限非商业教学/研究展示，必须署名，禁止修改/二次改编（ND），禁止商用**；请原样使用本目录中的 GLB，不要将其改模/减面/重导出来规避许可。许可全文见 `zenodo_xrculture_adria/LICENSE_CC-BY-NC-ND-4.0.txt`；对象级元数据与来源链接见 `metadata_index.csv` 与 `manifest.json`。
- 署名：XRculture / Museo archeologico nazionale di Adria；原始 3D：Altair4 Multimedia Srl、Inception Srl；数据集作者：Medici, Marco; Bevilacqua, Matteo; Sterpin, Andrea; Remondino, Fabio; Farella, Elisa Mariarosaria; Rigon, Simone; Bertolasi, Gianluca; Perda, Giulio; Morelli, Luca。
- 格式说明：多数 GLB 使用 `KHR_draco_mesh_compression` 压缩（网页/three.js 可用 `DRACOLoader`；Unity 工程已嵌入 `com.unity.cloud.draco 5.2.0` + `glTFast 6.4.0`，Play 验证 8 件原样解码加载；**不要改模/减面/重导出来规避许可**）。每件附 `*_optimized_thumb.png` 官方缩略图。

### 2) Smithsonian Open Access · National Museum of Asian Art（6 件，中国文物）
- 来源：Smithsonian Institution, National Museum of Asian Art（Freer Gallery of Art / Arthur M. Sackler Gallery），Smithsonian Open Access 3D API。
- 许可：**CC0 1.0 公共领域**（可自由使用、修改、商用，无需许可；仍建议保留来源记录）。
- 文件：150k/4096 标准（未 Draco 压缩）GLB，可直接被 glTF/Unity/Blender 读取；对象编号与来源页见下表及 `manifest.json`。

### 3) 暂未纳入的来源（避免违规抓取）
- **British Library 3D Models（Sketchfab 托管，CC BY 4.0）**：Sketchfab API 确认有可下载模型（如 Oracle Bone, Or 7694/1988 Part 1，`cb359fa04ae740e1afae703b029fb9ec`），但匿名下载接口返回 `401 Unauthorized`，需作者/用户登录授权后手动下载；**未绕过授权**。需要的话请登录 Sketchfab 下载后放入 `british_library/` 并在 `manifest.json` 补一条署名（CC BY 4.0）。
- **cgmszj.com（CG美术之家）**：页面显示提供 glb/gltf/fbx，但下载条款/授权不明确且有会员/登录限制，**未下载**。
- **Objaverse / Sketchfab 通用检索**：体量大、逐件许可混杂（且 Sketchfab 下载需登录），本批未批量抓取。

## 二、本批模型清单

| 文件（相对本目录） | 类别/名称 | 来源 | 许可 | 大小 |
| --- | --- | --- | --- | --- |
| `zenodo_xrculture_adria/13079_optimized.glb` | 罗马玻璃杯（coppa Isings 17） | Zenodo | CC BY-NC-ND 4.0 | 2.51 MB |
| `zenodo_xrculture_adria/21414_optimized.glb` | 罗马玻璃罐（olla Isings 64） | Zenodo | CC BY-NC-ND 4.0 | 2.58 MB |
| `zenodo_xrculture_adria/21493_optimized.glb` | 罗马玻璃瓶（bottiglia Isings 50a） | Zenodo | CC BY-NC-ND 4.0 | 3.20 MB |
| `zenodo_xrculture_adria/21657_optimized.glb` | 罗马玻璃扁壶（askos Isings 59） | Zenodo | CC BY-NC-ND 4.0 | 2.37 MB |
| `zenodo_xrculture_adria/22039_optimized.glb` | 罗马玻璃托盘（vassoio） | Zenodo | CC BY-NC-ND 4.0 | 1.97 MB |
| `zenodo_xrculture_adria/4562_optimized.glb` | 罗马玻璃盘（piatto Isings 97c） | Zenodo | CC BY-NC-ND 4.0 | 2.71 MB |
| `zenodo_xrculture_adria/9061_optimized.glb` | 罗马玻璃梨形刻纹瓶（bottiglia con corpo piriforme） | Zenodo | CC BY-NC-ND 4.0 | 1.36 MB |
| `zenodo_xrculture_adria/9212_optimized.glb` | 罗马玻璃带盖小盒（pisside） | Zenodo | CC BY-NC-ND 4.0 | 2.01 MB |
| `smithsonian_nmaa/baluster_vase_F1980.191.glb` | 中国瓷瓶（观音尊式） | Smithsonian Open Access | CC0 1.0 | 5.62 MB |
| `smithsonian_nmaa/beaker_vase_F1980.194.glb` | 中国瓷瓶（觚形花觚） | Smithsonian Open Access | CC0 1.0 | 5.40 MB |
| `smithsonian_nmaa/gathering_buddhas_F1921.1.glb` | 佛教浮雕/诸佛菩萨集会 | Smithsonian Open Access | CC0 1.0 | 11.29 MB |
| `smithsonian_nmaa/incense_burner_F1947.15.glb` | 青铜带盖香炉（博山炉式） | Smithsonian Open Access | CC0 1.0 | 7.05 MB |
| `smithsonian_nmaa/kneeling_winged_monster_F1916.345.glb` | 青铜跪姿翼兽 | Smithsonian Open Access | CC0 1.0 | 10.37 MB |
| `smithsonian_nmaa/western_paradise_F1921.2.glb` | 佛教浮雕/西方净土变 | Smithsonian Open Access | CC0 1.0 | 10.49 MB |

> 备注：Zenodo `21656_optimized.glb`（罗马玻璃来通/角杯，约 72 MB）因单件过大未纳入本批，可按需从原记录重新下载。

## 三、目录结构与使用建议

```
assets/models/open_license_relics/
├── manifest.json                 # 机器可读清单（路径/来源/许可/sha256/面数对象信息）
├── README.md                     # 本文件
├── zenodo_xrculture_adria/       # 8 件罗马玻璃 GLB + 缩略图 + LICENSE + metadata_index.csv
└── smithsonian_nmaa/             # 6 件中国文物 GLB（CC0，未压缩 150k/4096）
```

- **不要直接放进现有 `assets/models/` 19 件清单目录**；若要接入展品/预览页，建议新建 `external_relics` 分类，并在 `backend/content/exhibits.json` 下一版本（version 6+）单独登记，同时保留本目录 `manifest.json` 的许可与署名信息。
- **版权合规**：Zenodo 的 8 件只能原样、非商业、署名展示（ND）；Smithsonian 的 6 件 CC0 可自由改/用。若后续要修改/减面/重烘焙 Zenodo 模型，请改用 Smithsonian/其他 CC-BY 来源，或联系权利人另行许可。
- 模型未做二次清理/减面/重命名（保持下载原样，便于对照 SHA-256）；Zenodo 缩略图来自官方记录，Smithsonian 无缩略图可查 `source_url`。
- 未改动 `backend/content/exhibits.json`、pytest、Unity 场景/脚本与现有 19 件资产。

## 四、特别展接入状态与索引（2026-12-18 阶段 A-2）

- **未并入主展厅清单**：本目录 14 件（8 件 Zenodo CC BY-NC-ND + 6 件 Smithsonian CC0）**不在** `backend/content/exhibits.json`（v7 / 31 件）内，也不参与 Unity 分批加载；原因是合计约 1,699,938 三角面 / 约 69 MB，一次性进主清单会把批次从 5 批抬到 8–9 批并明显拖慢首屏。
- **已建立机器可读索引**：`assets/models/extended_index.json`（`groups[].id == "open_license"`）逐件给出 id / glb 路径 / 缩略图 / 来源 / 许可 / 三角面 / 字节 / 建议用途；人读版见 `assets/models/EXTENDED.md` §三。
- **建议 id 规范**：沿用 manifest 中的 id（`zenodo_adria_*`、`si_*`），接入特别展时不要改名，便于与 manifest 的 sha256/许可信息对齐。
- **许可红线**：Zenodo 8 件为 CC BY-NC-ND 4.0 —— 只能原样展示（非商业、署名、禁止改编/二次分发）；Smithsonian 6 件为 CC0 1.0。任何"精修/改模"都不允许作用于 Zenodo 8 件。
- **后续入口**：是否做「开放许可特别展」独立入口（分批/分页加载）待用户在 `docs/planning/重大决策待确认.md` M11 确认。
