# 任务池第 15 项 · 开放许可候选模型（8 件，教学示意）

> 日期：2026-12-19 ｜ 分支：`feature/museum-interior` ｜ 状态：已下载、转换并接入扩展索引/语音导览（本地 GLB 副本不提交进 nb9 Git，原件与优化件在 `nb9-assets-annex/models/<id>/`）

## 范围与边界

- 8 件模型均为**教学示意 / 同类器物**，**非文物实测**，**非宁波博物馆馆藏真品**；不并入主展 31 件。
- 许可仅包含 CC BY 4.0（6 件）、CC BY-SA 4.0（1 件：C07 磨制石斧）与 CC0 1.0（1 件：C05 史前陶罐）；其中 C07 的改编模型以 **CC BY-SA 4.0 同方式共享**。
- 来源为 Sketchfab 开放下载模型（用户已登录的本地 Chrome 会话中逐件通过模型页 Download 弹窗下载官方 Converted format GLB；未绕过登录、未抓取 viewer 分片）。
- 为适配展厅统一做以下修改：合并网格、减面至 ≤20k 三角面、贴图缩放至 ≤2048 并 JPEG q88 压缩、去相机/灯光/动画、几何居中且底面落地、不启用 Draco；未添加碰撞体/实时灯/相机/动画。
- **原模型保留、减面另存副本**：原始下载文件永久保留在 annex `models/<id>/<uid>_source.glb`（不覆盖、不就地减面）；优化件 `models/<id>/<id>_optimized.glb` 是为展厅另行创建的副本；本目录下 `<id>/<id>_optimized.glb` 是本地运行副本，由 `.git/info/exclude` 忽略。`RSI/tools/task15_convert_glb.py` 强制输出路径不得与输入相同，并在导出后复核原文件 SHA256 未变化。

## 文件清单

| 候选 | 展品 id | 分区 | 展名 | 作者 / 机构 | 许可 | 原始面数 | 优化面数 | 字节 | SHA256（优化 GLB） |
| --- | --- | --- | --- | --- | --- | ---: | ---: | ---: | --- |
| C01 | `t15_c01_longquan_bowl` | `zone_celadon` | 龙泉窑青瓷碗（教学示意·同类青瓷） | Världskulturmuseerna | CC BY 4.0 | 54,314 | 20,000 | 1,915,076 | `ef960c6510876253559178ef98e71e85b6231beec671f39d1bb218fb0923c76a` |
| C05 | `t15_c05_thai_jar` | `zone_hemudu` | 史前陶罐（泰国，教学示意·同类器物） | Minneapolis Institute of Art | CC0 1.0 | 64,000 | 20,000 | 2,386,468 | `5fd725cfe7c417cd41ad301485a496e58d1d09d7622415efae18c639a6f8fe8b` |
| C07 | `t15_c07_stone_axe` | `zone_hemudu` | 磨制石斧（绳文中期，教学示意·同类石器） | 松戸市立博物館【公式】Matsudo Museum | CC BY-SA 4.0 | 100,000 | 19,999 | 953,844 | `ef4934c7d9c657a6d18980f2be978b688c413a12d3bfd85224fa1b822815c19f` |
| C09 | `t15_c09_chinese_junk_ship` | `zone_port` | 中国古代帆船复原（教学示意） | Nisa Nurul Azizah | CC BY 4.0 | 23,440 | 20,000 | 7,613,160 | `bfade27c6f33d0d8c646c272179a604a38fb1398a34586f02a3558289530242f` |
| C11 | `t15_c11_bronze_seal_hao` | `zone_port` | 铜印「好」（平安时代，教学示意·同类印信） | 福岡市埋蔵文化財センター【公式】 | CC BY 4.0 | 375,970 | 20,000 | 1,072,256 | `a0d763f0e33e38be134e0cd4e72759d36936ee7b19fcf18d034836ab786b0530` |
| C13 | `t15_c13_wedding_basket` | `zone_reddowry` | 双层中式婚嫁礼篮（教学示意·同类民俗器物） | JFN | CC BY 4.0 | 203,583 | 20,000 | 2,025,496 | `2b7f033eeddbfc571bda3dba77a60e3c62f53329c75313bd3e62c025d3a8dbc0` |
| C15 | `t15_c15_official_seal` | `zone_tianyi` | 「晋归义胡王」印（西晋，教学示意·同类文房印信） | Art Museum CUHK（香港中文大学文物馆），3D 模型：香港中文大学图书馆 | CC BY 4.0 | 533,654 | 20,000 | 641,448 | `b9f129c46ca523fde7ebca50ab578a6df117957a4e65c277bb3f562aa00eb9cf` |
| C18 | `t15_c18_round_eave_tile` | `zone_architecture` | 备前国分寺轩丸瓦（教学示意·同类建筑构件） | nonaka（@nonakasabu）；作成者：岩村孝平、所蔵：赤磐市教育委員会 | CC BY 4.0 | 100,000 | 20,000 | 1,973,548 | `6cdd28b24e99fbccb11bb532359096d328544c6a6e291b506202a90667342d64` |

- 优化后合计：18,581,296 字节；原始下载合计：228,853,372 字节。
- 下载格式与贴图档位：C01/C05 4k GLB、C07 4k GLB（8k/4k/1k 可选）、C09 1k GLB、C11/C13/C18 8k GLB、C15 无贴图 GLB；最终贴图均压缩到 ≤2048（C09 保留 1k 原尺寸）。

## 逐件署名、展牌与转换记录

### C01 · 龙泉窑青瓷碗（教学示意·同类青瓷）（`t15_c01_longquan_bowl`）

- **来源标题**：Bowl (Longquan celadon)
- **来源 URL**：https://sketchfab.com/3d-models/bowl-e1a982d2903e426b9a2a337ca652fefd
- **作者/机构**：Världskulturmuseerna（@varldskulturmuseerna）
- **许可**：CC BY 4.0（https://creativecommons.org/licenses/by/4.0/）
- **署名（TASL）**：Bowl — Världskulturmuseerna, via Sketchfab, CC BY 4.0 (https://sketchfab.com/3d-models/bowl-e1a982d2903e426b9a2a337ca652fefd). 修改：减面/贴图压缩/转 GLB。修改（已完成）：贴图缩放/压缩并转 GLB（≤20k 三角面）。
- **教学标注**：教学示意·龙泉窑青瓷碗（同类器物，非宁波博物馆馆藏真品）
- **展牌文案**：龙泉窑青瓷碗｜教学示意·同类青瓷 / 器身施灰绿色青釉，口沿可见金漆修补痕迹；可作为越窑青瓷工艺的同类青瓷对照，观察釉色、器形与修复痕迹。 / 教学示意，非文物实测，非宁波博物馆馆藏真品。 / 原作三维扫描：Världskulturmuseerna（瑞典世界文化博物馆）｜CC BY 4.0
- **原始件**：`models/t15_c01_longquan_bowl/e1a982d2903e426b9a2a337ca652fefd_source.glb`（28,767,076 B，SHA256 `20d267dba7b258555b9d766f83779ff15275adce601e06ffe6d7f91b248f3a41`）
- **优化件**：`models/t15_c01_longquan_bowl/t15_c01_longquan_bowl_optimized.glb`（1,915,076 B，20,000 tris，2 material，4 image，SHA256 `ef960c6510876253559178ef98e71e85b6231beec671f39d1bb218fb0923c76a`）
- **转换报告**：`RSI/task15-convert-reports/t15_c01_longquan_bowl.json`；参数：max_tris=20000、max_bytes=10485760、max_tex=2048、JPEG q88、无 Draco。

### C05 · 史前陶罐（泰国，教学示意·同类器物）（`t15_c05_thai_jar`）

- **来源标题**：Thai jar, c. 1000 BCE
- **来源 URL**：https://sketchfab.com/3d-models/thai-jar-c-1000-bce-08f6ae0ff89a49d699de255b58b26b42
- **作者/机构**：Minneapolis Institute of Art（@artsmia）
- **许可**：CC0 1.0（https://creativecommons.org/publicdomain/zero/1.0/）
- **署名（TASL）**：Thai jar, c. 1000 BCE — Minneapolis Institute of Art, via Sketchfab, CC0 1.0 (https://sketchfab.com/3d-models/thai-jar-c-1000-bce-08f6ae0ff89a49d699de255b58b26b42).。修改（已完成）：为适配展厅进行减面至 ≤20k 三角面、贴图缩放/压缩并转 GLB。
- **教学标注**：教学示意·史前陶罐（东南亚同类器物，非宁波博物馆馆藏真品）
- **展牌文案**：史前陶罐（泰国）｜教学示意·同类器物 / 约公元前一千年，现藏于美国明尼阿波利斯艺术博物馆；器表保留手工陶土质感，可与河姆渡早期陶器作跨区域造型对照。 / 教学示意，非文物实测，非宁波博物馆馆藏真品。 / 三维扫描：Minneapolis Institute of Art｜CC0 1.0（公共领域）
- **原始件**：`models/t15_c05_thai_jar/08f6ae0ff89a49d699de255b58b26b42_source.glb`（23,705,560 B，SHA256 `455ae49281d50f93258b14e168205fd9da5270c7c8a64fb8f6b1cd42554c5759`）
- **优化件**：`models/t15_c05_thai_jar/t15_c05_thai_jar_optimized.glb`（2,386,468 B，20,000 tris，1 material，3 image，SHA256 `5fd725cfe7c417cd41ad301485a496e58d1d09d7622415efae18c639a6f8fe8b`）
- **转换报告**：`RSI/task15-convert-reports/t15_c05_thai_jar.json`；参数：max_tris=20000、max_bytes=10485760、max_tex=2048、JPEG q88、无 Draco。

### C07 · 磨制石斧（绳文中期，教学示意·同类石器）（`t15_c07_stone_axe`）

- **来源标题**：磨製石斧 stone axe
- **来源 URL**：https://sketchfab.com/3d-models/stone-axe-e32ff470205a404abe8e40cfa53a5e46
- **作者/机构**：松戸市立博物館【公式】Matsudo Museum（@Matsudo_Museum）
- **许可**：CC BY-SA 4.0（https://creativecommons.org/licenses/by-sa/4.0/）
- **署名（TASL）**：磨製石斧 stone axe — 松戸市立博物館【公式】Matsudo Museum, via Sketchfab, CC BY-SA 4.0 (https://sketchfab.com/3d-models/stone-axe-e32ff470205a404abe8e40cfa53a5e46). 本改编模型（减面/转 GLB/材质调整）以 CC BY-SA 4.0 共享 本改编模型以 CC BY-SA 4.0 同方式共享。修改（已完成）：减面至 ≤20k 三角面、贴图缩放压缩并转 GLB。
- **教学标注**：教学示意·磨制石斧（日本绳文同类器物，非宁波博物馆馆藏真品）
- **展牌文案**：磨制石斧｜教学示意·同类石器 / 出自日本千叶县松户市子和清水遗址，属绳文时代中期；可观察磨制痕迹、刃部轮廓与绑缚位置，作为河姆渡石器的同类工具对照。 / 教学示意，非文物实测，非宁波博物馆馆藏真品。 / 来源：松戸市立博物館【公式】Matsudo Museum｜CC BY-SA 4.0（改编需同方式共享）
- **原始件**：`models/t15_c07_stone_axe/e32ff470205a404abe8e40cfa53a5e46_source.glb`（6,759,864 B，SHA256 `56682b8aceb0171357760942f96ecc0da9bac7edefbb74cb55ed18bd6a666645`）
- **优化件**：`models/t15_c07_stone_axe/t15_c07_stone_axe_optimized.glb`（953,844 B，19,999 tris，1 material，1 image，SHA256 `ef4934c7d9c657a6d18980f2be978b688c413a12d3bfd85224fa1b822815c19f`）
- **转换报告**：`RSI/task15-convert-reports/t15_c07_stone_axe.json`；参数：max_tris=20000、max_bytes=10485760、max_tex=2048、JPEG q88、无 Draco。

### C09 · 中国古代帆船复原（教学示意）（`t15_c09_chinese_junk_ship`）

- **来源标题**：Chinese Junk Ship
- **来源 URL**：https://sketchfab.com/3d-models/chinese-junk-ship-a331d56c34ff4d958763114dc8e7c275
- **作者/机构**：Nisa Nurul Azizah（@nisanurulazizah）
- **许可**：CC BY 4.0（https://creativecommons.org/licenses/by/4.0/）
- **署名（TASL）**：Chinese Junk Ship — Nisa Nurul Azizah, via Sketchfab, CC BY 4.0 (https://sketchfab.com/3d-models/chinese-junk-ship-a331d56c34ff4d958763114dc8e7c275). 修改：减面/贴图压缩/转 GLB。修改（已完成）：贴图缩放/压缩并转 GLB（≤20k 三角面）。
- **教学标注**：教学示意·中国古代帆船复原（现代复原示意，非考古出水文物/非宁波博物馆馆藏真品）
- **展牌文案**：中国古代帆船复原｜教学示意 / 以南洋贸易与古代海路交流为背景的数字复原示意，呈现船体、桅杆与帆装基本关系，可用于明州港海丝展区航线与船型讲解。 / 教学示意，非文物实测，并非考古出水文物或宁波博物馆馆藏真品。 / 作者：Nisa Nurul Azizah｜CC BY 4.0
- **原始件**：`models/t15_c09_chinese_junk_ship/a331d56c34ff4d958763114dc8e7c275_source.glb`（15,604,708 B，SHA256 `1e6407fc0a3147237923ee6695e0982dc1c1a8eb3b5ca02ecaccf48528297056`）
- **优化件**：`models/t15_c09_chinese_junk_ship/t15_c09_chinese_junk_ship_optimized.glb`（7,613,160 B，20,000 tris，8 material，14 image，SHA256 `bfade27c6f33d0d8c646c272179a604a38fb1398a34586f02a3558289530242f`）
- **转换报告**：`RSI/task15-convert-reports/t15_c09_chinese_junk_ship.json`；参数：max_tris=20000、max_bytes=10485760、max_tex=2048、JPEG q88、无 Draco。

### C11 · 铜印「好」（平安时代，教学示意·同类印信）（`t15_c11_bronze_seal_hao`）

- **来源标题**：銅印「好」
- **来源 URL**：https://sketchfab.com/3d-models/a9f58a777aa340d28d05736f2b670f2c
- **作者/机构**：福岡市埋蔵文化財センター【公式】（@fukuokacity-maibun）
- **许可**：CC BY 4.0（https://creativecommons.org/licenses/by/4.0/）
- **署名（TASL）**：銅印「好」 — 福岡市埋蔵文化財センター【公式】, via Sketchfab, CC BY 4.0 (https://sketchfab.com/3d-models/a9f58a777aa340d28d05736f2b670f2c). 修改：减面/转 GLB。修改（已完成）：贴图缩放/压缩并转 GLB（≤20k 三角面）。
- **教学标注**：教学示意·东亚港埠出土铜印（同类器物，非宁波博物馆馆藏真品）
- **展牌文案**：铜印「好」｜教学示意·同类印信 / 出自日本福冈鸿胪馆遗址，印文为吉祥字「好」；可作为古代东亚港埠交流与印信制度的同类器物，观察印面、印钮与尺寸。 / 教学示意，非文物实测，非宁波博物馆馆藏真品。 / 发布机构：福岡市埋蔵文化財センター【公式】｜CC BY 4.0
- **原始件**：`models/t15_c11_bronze_seal_hao/a9f58a777aa340d28d05736f2b670f2c_source.glb`（32,099,476 B，SHA256 `e544d6237878b5114f7bfbbb643ecd030586d349cb1306dff8582cfb865ba438`）
- **优化件**：`models/t15_c11_bronze_seal_hao/t15_c11_bronze_seal_hao_optimized.glb`（1,072,256 B，20,000 tris，1 material，1 image，SHA256 `a0d763f0e33e38be134e0cd4e72759d36936ee7b19fcf18d034836ab786b0530`）
- **转换报告**：`RSI/task15-convert-reports/t15_c11_bronze_seal_hao.json`；参数：max_tris=20000、max_bytes=10485760、max_tex=2048、JPEG q88、无 Draco。

### C13 · 双层中式婚嫁礼篮（教学示意·同类民俗器物）（`t15_c13_wedding_basket`）

- **来源标题**：#1 Chinese Wedding Basket (2 Tier)
- **来源 URL**：https://sketchfab.com/3d-models/1-chinese-wedding-basket-2-tier-77cfbcdedb464431ae86f955dee8e9da
- **作者/机构**：JFN（@db4）
- **许可**：CC BY 4.0（https://creativecommons.org/licenses/by/4.0/）
- **署名（TASL）**：#1 Chinese Wedding Basket (2 Tier) — JFN (@db4), project opensourcesarawak, via Sketchfab, CC BY 4.0 (https://sketchfab.com/3d-models/1-chinese-wedding-basket-2-tier-77cfbcdedb464431ae86f955dee8e9da). 修改：减面/转 GLB。修改（已完成）：贴图缩放/压缩并转 GLB（≤20k 三角面）。
- **教学标注**：教学示意·中式婚嫁礼篮（同类器物，非宁波博物馆馆藏真品）
- **展牌文案**：双层中式婚嫁礼篮｜教学示意·同类民俗器物 / 竹编两层提篮，传统用于男方送聘礼至女方家；呈现上下两层篮身、提梁与编织纹理，可与十里红妆展区嫁妆器具对照。 / 教学示意，非文物实测，非宁波博物馆馆藏真品。 / 作者：JFN｜CC BY 4.0（同主题替补原候选 C12）
- **原始件**：`models/t15_c13_wedding_basket/77cfbcdedb464431ae86f955dee8e9da_source.glb`（74,623,792 B，SHA256 `a4c1fbe8fc6db155a9c34ea5e7f5df91c41f2ddc38abd1587480f90ee5a5e618`）
- **优化件**：`models/t15_c13_wedding_basket/t15_c13_wedding_basket_optimized.glb`（2,025,496 B，20,000 tris，2 material，2 image，SHA256 `2b7f033eeddbfc571bda3dba77a60e3c62f53329c75313bd3e62c025d3a8dbc0`）
- **转换报告**：`RSI/task15-convert-reports/t15_c13_wedding_basket.json`；参数：max_tris=20000、max_bytes=10485760、max_tex=2048、JPEG q88、无 Draco。

### C15 · 「晋归义胡王」印（西晋，教学示意·同类文房印信）（`t15_c15_official_seal`）

- **来源标题**：「晉歸義胡王」印 Official seal with five characters
- **来源 URL**：https://sketchfab.com/3d-models/official-seal-with-five-characters-6bc08bd7ad1040ae91acdb90ecb87338
- **作者/机构**：Art Museum CUHK（香港中文大学文物馆），3D 模型：香港中文大学图书馆（@artmuseumcuhk）
- **许可**：CC BY 4.0（https://creativecommons.org/licenses/by/4.0/）
- **署名（TASL）**：「晉歸義胡王」印 Official seal with five characters — Art Museum CUHK（香港中文大学文物馆）, 3D 模型由香港中文大学图书馆制作, via Sketchfab, CC BY 4.0 (https://sketchfab.com/3d-models/official-seal-with-five-characters-6bc08bd7ad1040ae91acdb90ecb87338). 修改：减面/转 GLB。修改（已完成）：贴图缩放/压缩并转 GLB（≤20k 三角面）。
- **教学标注**：教学示意·西晋官印（同类文房印信，非天一阁/宁波博物馆馆藏真品）
- **展牌文案**：「晋归义胡王」印｜教学示意·同类文房印信 / 西晋鎏金铜印，骆驼形印钮，五字印文；原件由香港中文大学文物馆收藏，三维模型由香港中文大学图书馆制作。 / 教学示意，非文物实测，非天一阁或宁波博物馆馆藏真品。 / 署名：Art Museum CUHK（香港中文大学文物馆）／3D 模型：香港中文大学图书馆｜CC BY 4.0
- **原始件**：`models/t15_c15_official_seal/6bc08bd7ad1040ae91acdb90ecb87338_source.glb`（13,500,644 B，SHA256 `2a3c5f17f4c52fc60188fbca525775377518ba4f7054c83749276481a0c632b7`）
- **优化件**：`models/t15_c15_official_seal/t15_c15_official_seal_optimized.glb`（641,448 B，20,000 tris，1 material，0 image，SHA256 `b9f129c46ca523fde7ebca50ab578a6df117957a4e65c277bb3f562aa00eb9cf`）
- **转换报告**：`RSI/task15-convert-reports/t15_c15_official_seal.json`；参数：max_tris=20000、max_bytes=10485760、max_tex=2048、JPEG q88、无 Draco。

### C18 · 备前国分寺轩丸瓦（教学示意·同类建筑构件）（`t15_c18_round_eave_tile`）

- **来源标题**：軒丸瓦_図126・11_備前国分寺跡
- **来源 URL**：https://sketchfab.com/3d-models/12611-acb19ef71a6c4dd8a6212c7af34858f6
- **作者/机构**：nonaka（@nonakasabu）；作成者：岩村孝平、所蔵：赤磐市教育委員会（@nonakasabu）
- **许可**：CC BY 4.0（https://creativecommons.org/licenses/by/4.0/）
- **署名（TASL）**：軒丸瓦_図126・11_備前国分寺跡 — 作成者：岩村孝平、所蔵：赤磐市教育委員会；Sketchfab 发布：nonaka, CC BY 4.0 (https://sketchfab.com/3d-models/12611-acb19ef71a6c4dd8a6212c7af34858f6). 修改：减面/转 GLB。修改（已完成）：贴图缩放/压缩并转 GLB（≤20k 三角面）。
- **教学标注**：教学示意·古代轩丸瓦（同类建筑构件，非宁波博物馆馆藏真品）
- **展牌文案**：备前国分寺轩丸瓦｜教学示意·同类建筑构件 / 出自日本冈山县赤磐市备前国分寺遗址，由赤磐市教育委员会收藏；呈现瓦当圆形轮廓与纹饰层次，可与序厅瓦爿墙主题对照。 / 教学示意，非文物实测，非宁波博物馆馆藏真品。 / 作者/收藏：nonaka（@nonakasabu）；作成者：岩村孝平、所蔵：赤磐市教育委員会｜CC BY 4.0
- **原始件**：`models/t15_c18_round_eave_tile/acb19ef71a6c4dd8a6212c7af34858f6_source.glb`（33,792,252 B，SHA256 `5ad37fb4eac777e0d435a376087f3004f65345860e7e0ce43f9f7db5bb6045da`）
- **优化件**：`models/t15_c18_round_eave_tile/t15_c18_round_eave_tile_optimized.glb`（1,973,548 B，20,000 tris，1 material，2 image，SHA256 `6cdd28b24e99fbccb11bb532359096d328544c6a6e291b506202a90667342d64`）
- **转换报告**：`RSI/task15-convert-reports/t15_c18_round_eave_tile.json`；参数：max_tris=20000、max_bytes=10485760、max_tex=2048、JPEG q88、无 Draco。

## 封面缩略图

8 件封面由优化 GLB 经 Blender 5.3 Eevee 正交机位渲染（透明底 600×450 RGBA，WebP q86），存放于 `assets/models/covers/<exhibit_id>.webp`，并在 `assets/models/extended_index.json` 的 `task15_open_license` 条目 `cover` 字段引用：

`t15_c01_longquan_bowl.webp`、`t15_c05_thai_jar.webp`、`t15_c07_stone_axe.webp`、`t15_c09_chinese_junk_ship.webp`、`t15_c11_bronze_seal_hao.webp`、`t15_c13_wedding_basket.webp`、`t15_c15_official_seal.webp`、`t15_c18_round_eave_tile.webp`（单件 5.7–21.7 KB，合计 84,200 B）。

## 验证

```powershell
D:\Program\Python\Python313\python.exe docs\validate_extended_layout.py
D:\Program\Python\Python313\python.exe docs\validate_audio_scripts.py
D:\Program\Python\Python313\python.exe docs\validate_audio_index.py
backend\.venv\Scripts\python.exe -m pytest -q
```
