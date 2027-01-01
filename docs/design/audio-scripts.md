# NB9 语音导览口播稿（113 件：38 件主展品 + 75 件扩展/归档简版）

> 阶段 E-1 / T27 产物：初版范围 109 件（32 主展 + 77 扩展），R80 将 6 件吉金礼器并入主展并扩容为当前 **113 条 = 38 件主展 + 75 件扩展/归档（活跃 69 + 归档课程早期 6）**。所有稿件均为教学示意口播文案，不替代馆方讲解；事实只来自 `backend/content/exhibits.json`（当前 v11）与仓库既有 README，未编造馆藏编号、年代或回归细节。

> **R80/R89 同步说明**：下文主展原表保留初版 32 条编号与内容；由扩展迁入主展的 6 件吉金礼器仍沿用原简版口播（80–220 字 / 20–55 秒），对应原扩展编号 50/51/56/71/110/112，分别是 `si_incense_burner_F1947.15` 青铜带盖香炉、`si_kneeling_winged_monster_F1916.345` 青铜跪姿翼兽、`si_gong_F1961.33` 青铜觥、`si_fangyi_F1930.54` 青铜方彝、`lianhe_fanghu` 春秋·莲鹤方壶、`bronze_jianfou` 战国·曾侯乙铜鉴缶。条目编号与分节标题沿用历史生成结构，音频与 `docs/audio-scripts.json` 顺序以现行 38 主展 + 75 扩展/归档为准。

## 使用说明

- **范围（现行 R89）**：113 条 = 38 件主展品（20 宁波 + 12 兽首 + 6 吉金礼器）+ 75 件扩展/归档（开放许可 12 + 阶段 G 47 + 任务池第 15 项 8 + 2026 新作 2 + 归档课程早期 6）。主展与扩展/归档使用统一索引与播放器，扩展/归档为简版导览；6 件迁入主展的吉金礼器保留简版长度。
- **语速/时长**：按中文口播约 4 字/秒估算；一般主展 180–300 字 / 45–75 秒（6 件迁入主展的吉金礼器沿用简版 80–220 字 / 20–55 秒），扩展/归档 80–220 字 / 20–55 秒；`duration_sec = round(estimated_chars / 4, 1)`。
- **事实边界**：113 件均含「教学示意」「非文物实测」；主展 19 件宁波展品与兽首的补充规则如下：5 件推测复原兽首（龙/蛇/羊/鸡/狗）口播稿必须原样包含「推测复原，非文物实测」；7 件已回归主题兽首写明「原件已回归」并说明模型是教学示意转换版，不展开回归经过；`celadon_chicken_ewer` 说明盘口无盖、拆解为结构分区示意；`celadon_crane_ewer` 说明纹饰为贴图线描。
- **读音/表达**：见每条“口播注意”；数字用中文读法自然带过。
- **配套数据**：`docs/audio-scripts.json` 供 E-2 音频生成与程序校验直接读取。

## 32 件主展品口播稿与事实核对表（初版 32 条；R80 另有 6 件吉金礼器迁入主展，见顶部同步说明）

| # | id | 中文名 | 估算字数/时长 | 推测复原 | 事实来源 | 核对结论 |
| ---: | --- | --- | --- | --- | --- | --- |
| 1 | `bronze_yue_rowing` | 羽人竞渡纹铜钺 | 188 字 / 47.0 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 2 | `bronze_mirror_chariot` | 神人马车画像铜镜 | 185 字 / 46.2 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 3 | `celadon_stack_jar` | 青瓷堆塑罐 | 185 字 / 46.2 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 4 | `celadon_chicken_ewer` | 越窑提梁人物鸡头壶 | 204 字 / 51.0 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 5 | `celadon_lotus_cup_saucer` | 越窑荷叶盏托 | 182 字 / 45.5 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 6 | `celadon_begonia_cup` | 越窑划花卉海棠杯 | 182 字 / 45.5 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 7 | `celadon_pillow` | 越窑绞胎灵芝纹伏兽脉枕 | 197 字 / 49.2 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 8 | `celadon_mise_bowl` | 越窑秘色瓷碗 | 193 字 / 48.2 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 9 | `celadon_crane_ewer` | 越窑双鹤纹壶 | 196 字 / 49.0 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 10 | `changsha_ewer` | 长沙窑褐彩鱼藻纹执壶 | 187 字 / 46.8 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 11 | `silver_palace` | 镂银天封塔地宫（银殿） | 196 字 / 49.0 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 12 | `silver_pagoda` | 「绍兴十四年」铭银塔 | 193 字 / 48.2 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 13 | `wood_clog` | 河姆渡文化木屐（二件） | 191 字 / 47.8 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 14 | `pottery_eagle_dou` | 河姆渡文化鹰形陶豆 | 197 字 / 49.2 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 15 | `sedan_chair` | 万工轿 | 183 字 / 45.8 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 16 | `qiangong_bed` | 千工床（甬式朱金木雕拔步床） | 226 字 / 56.5 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 17 | `bamboo_maitreya` | 圆雕五子戏弥勒 | 197 字 / 49.2 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 18 | `bamboo_pine_cup` | 竹根圆雕盘松杯 | 183 字 / 45.8 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 19 | `bamboo_deer_cup` | 竹圆雕卧鹿衔芝杯 | 188 字 / 47.0 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 20 | `bamboo_brushpot` | 浅刻「蕺山鸟扇」竹笔筒 | 195 字 / 48.8 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 教学示意+非文物实测 |
| 21 | `zodiac_rat` | 圆明园兽首·鼠首 | 187 字 / 46.8 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 原件已回归+教学示意转换版 |
| 22 | `zodiac_ox` | 圆明园兽首·牛首 | 186 字 / 46.5 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 原件已回归+教学示意转换版 |
| 23 | `zodiac_tiger` | 圆明园兽首·虎首 | 186 字 / 46.5 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 原件已回归+教学示意转换版 |
| 24 | `zodiac_rabbit` | 圆明园兽首·兔首 | 186 字 / 46.5 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 原件已回归+教学示意转换版 |
| 25 | `zodiac_dragon` | 圆明园兽首·龙首 | 185 字 / 46.2 秒 | 是 | exhibits.json: summary/description; assets/models/README.md | 强制标注已含 |
| 26 | `zodiac_snake` | 圆明园兽首·蛇首 | 189 字 / 47.2 秒 | 是 | exhibits.json: summary/description; assets/models/README.md | 强制标注已含 |
| 27 | `zodiac_horse` | 圆明园兽首·马首 | 186 字 / 46.5 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 原件已回归+教学示意转换版 |
| 28 | `zodiac_goat` | 圆明园兽首·羊首 | 183 字 / 45.8 秒 | 是 | exhibits.json: summary/description; assets/models/README.md | 强制标注已含 |
| 29 | `zodiac_monkey` | 圆明园兽首·猴首 | 186 字 / 46.5 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 原件已回归+教学示意转换版 |
| 30 | `zodiac_rooster` | 圆明园兽首·鸡首 | 183 字 / 45.8 秒 | 是 | exhibits.json: summary/description; assets/models/README.md | 强制标注已含 |
| 31 | `zodiac_dog` | 圆明园兽首·狗首 | 183 字 / 45.8 秒 | 是 | exhibits.json: summary/description; assets/models/README.md | 强制标注已含 |
| 32 | `zodiac_pig` | 圆明园兽首·猪首 | 186 字 / 46.5 秒 | 否 | exhibits.json: summary/description; assets/models/README.md | 原件已回归+教学示意转换版 |

## 逐条口播稿、读音与核对

### 1. 羽人竞渡纹铜钺（`bronze_yue_rowing`）

- 估算：188 字 / 47.0 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：钺读 yuè；鄞读 yín。

> 请看这件战国羽人竞渡纹铜钺。它高九点八厘米，刃宽十二点一厘米，一九七六年出土于鄞县云龙镇甲村石秃山。钺身呈凤字形，一面素面，另一面铸有双龙与四人持桨竞渡的纹饰，被认为与现存最早的竞渡纹相关，也让人联想到江南水乡的舟楫生活。本模型为教学示意复刻，非文物实测。大家可以走近观察它一侧的素面与另一侧的纹饰对比，体会青铜钺在礼器与权力象征之外的装饰趣味，也感受鄞地先秦文化的独特气息。

### 2. 神人马车画像铜镜（`bronze_mirror_chariot`）

- 估算：185 字 / 46.2 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 接下来是东汉神人马车画像铜镜。镜直径一百八十二毫米，半球形钮，四枚乳钉把纹饰带分成四区，浮雕神人、车马、奔兽与歌舞人物。它反映了会稽山阴、江夏武昌两大铸镜中心以及吴地工匠东渡的影响。镜面微凸，镜背浮雕高一点七五毫米。本模型为教学示意复刻，非文物实测。不妨绕镜背细看四乳钉之间的分区布局，人物、车马与奔兽彼此呼应，既像一幅缩小的社会画卷，也体现了汉代画像镜精湛的铸镜工艺。

### 3. 青瓷堆塑罐（`celadon_stack_jar`）

- 估算：185 字 / 46.2 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 这件西晋越窑青瓷堆塑罐，也叫谷仓罐，通高四百五十毫米。它由东汉五联罐演变而来，肩部三层堆塑十尊人物、八只鸟兽和主楼阁、小亭，顶部收尖，腹壁贴塑铺首兽面。部分胡人形象，让人看到佛教初传与中外交流的线索。本模型为教学示意复刻，非文物实测。从罐肩向上看，人物、鸟兽与楼阁层层叠叠，既像一座微缩庄园，也寄托了当时人们对来世生活的想象，是理解西晋越窑青瓷造型与堆塑技艺的一扇窗口。

### 4. 越窑提梁人物鸡头壶（`celadon_chicken_ewer`）

- 估算：204 字 / 51.0 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：喙读 huì；系读 xì。

> 请看这件西晋越窑提梁人物鸡头壶，通高二百二十毫米。盘口、短颈、鼓腹，肩部贴塑鸡首作为流，鸡首由颈、头、喙、肉冠和双眼五部分贴塑而成；后设曲柄，两侧双系，腹壁有六道竖棱。需要说明，这件器物的盘口没有盖；拆解展示是结构分区示意，并非实际装配。本模型为教学示意复刻，非文物实测。大家可以留意鸡首与壶身、提梁之间的比例关系，以及腹壁竖棱带来的节奏感；这类鸡头壶既实用又富有生活情趣，是西晋越窑青瓷中很有代表性的器形。

### 5. 越窑荷叶盏托（`celadon_lotus_cup_saucer`）

- 估算：182 字 / 45.5 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：盏托连读，语速稍缓。

> 这一组是唐五代风格的越窑荷叶盏托。茶盏口径一百二十毫米，五出花口，口沿瓣峰外扬、瓣谷内收；盏托口径一百六十毫米，作五瓣荷叶形，中心下凹成承盏圈，可与茶盏错位半瓣叠放。青绿釉色润泽，属于越窑秘色瓷风格的示意复刻。本模型为教学示意，非文物实测。大家可以想象把茶盏轻轻放在托上，花瓣形的轮廓彼此呼应；一器一托，既方便端持，也体现了唐五代茶事中对器物造型与釉色之美的追求。

### 6. 越窑划花卉海棠杯（`celadon_begonia_cup`）

- 估算：182 字 / 45.5 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 接下来是晚唐越窑划花卉海棠杯。口径约一百四十乘一百毫米，口沿作四曲海棠形，长轴两端外撇，短轴两侧内收，口沿高度随花口起伏三点四毫米。椭圆圈足，内壁用极细线条划出四朵五瓣花与花心，展示晚唐越窑划花工艺。本模型为教学示意复刻，非文物实测。请沿着杯口慢慢看一圈，四曲花口与内壁四朵划花相互映衬，线条纤细流畅，在青绿釉色下若隐若现，很适合近距离体会越窑划花工艺的含蓄之美。

### 7. 越窑绞胎灵芝纹伏兽脉枕（`celadon_pillow`）

- 估算：197 字 / 49.2 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：绞胎读 jiǎo tāi。

> 这件是唐越窑绞胎灵芝纹伏兽脉枕，长约一百六十毫米。椭圆枕面中央微凹，嵌有一块双色泥绞胎灵芝纹片；枕下伏卧神兽为座，四足蜷伏，兽身长约一百一十六毫米，底部承圆角方形托板。绞胎纹理通过顶点色表现。本模型为教学示意复刻，非文物实测。请留意枕面与伏兽座之间的比例，灵芝纹片的双色纹理与兽身轮廓形成对比；作为脉枕，它把日常医疗用具也做成了富有想象力的艺术品。也让人看到唐代越窑在实用与审美之间的巧妙平衡。

### 8. 越窑秘色瓷碗（`celadon_mise_bowl`）

- 估算：193 字 / 48.2 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 请看五代越窑秘色瓷碗。口径一百六十毫米，高六十毫米，撇口、浅弧腹、圈足外撇，口沿有五处微弱花口起伏。内底留五枚扁泥点支烧痕，圈足下部露灰白胎；釉面青绿匀净，呈现五代秘色瓷的风貌。本模型为教学示意复刻，非文物实测。大家可以留意碗口微弱的花口起伏和内底支烧痕，这些细节记录了当时装烧工艺的特点；匀净的青绿釉色，则让人直观感受到秘色瓷清雅温润的气质。请放慢脚步，细细体会这份克制而耐看的青绿。

### 9. 越窑双鹤纹壶（`celadon_crane_ewer`）

- 估算：196 字 / 49.0 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 这一件是五代越窑双鹤纹瓜棱执壶，通高二百毫米。壶身作八瓣瓜棱，配短流、曲柄和覆碗形盖，盖上有宝珠钮，矮圈足外撇。腹部正反两面各有一组双鹤与流云纹饰。需要说明，纹饰以贴图线描表现，不是胎体刻划。本模型为教学示意复刻，非文物实测。请靠近壶腹看看双鹤与流云的布局，八瓣瓜棱让器身更显修长；盖上宝珠钮与曲柄相互呼应，整件器物既适合执握倒酒，也充满吉祥寓意。不妨在壶前多停留片刻，感受纹样与器形的和谐。

### 10. 长沙窑褐彩鱼藻纹执壶（`changsha_ewer`）

- 估算：187 字 / 46.8 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 接下来是唐代长沙窑褐彩鱼藻纹执壶，通高二百三十五毫米。喇叭口外撇，多棱短流、双系、曲柄，鼓腹有八道轮制棱，平底外撇圈足。青釉偏黄、光泽较低、几乎不开片，以褐绿点彩装饰，这正是长沙窑区别于越窑的鲜明面貌。本模型为教学示意复刻，非文物实测。大家可以对比它的釉色与越窑青瓷的差别，偏黄的青釉上点缀褐绿彩斑，活泼自然；喇叭口与多棱短流也让壶身显得挺拔，是唐代长沙窑瓷器的常见面貌。

### 11. 镂银天封塔地宫（银殿）（`silver_palace`）

- 估算：196 字 / 49.0 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：斗栱读 dǒu gǒng；鸱吻读 chī wěn；鎏金读 liú jīn。

> 请看南宋天封塔地宫出土的镂银银殿，通体鎏金，总高三百毫米。它是微型殿宇：须弥座台基、栏杆、十根立柱，额枋上有二十朵一斗三升斗栱，单檐歇山顶带鸱吻、戗脊与瓦垄，正面有隔扇门和匾额，四角悬风铃。模型用锤揲法线与氧化斑贴图表现银面。本模型为教学示意复刻，非文物实测。大家可以想象把这座银殿放大到真实建筑尺度：台基、栏杆、立柱、斗栱与屋顶一应俱全，风铃悬在檐角，仿佛把一座南宋殿宇凝缩在方寸银片之上。

### 12. 「绍兴十四年」铭银塔（`silver_pagoda`）

- 估算：193 字 / 48.2 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：刹读 chà（塔刹）。

> 这座是南宋“绍兴十四年”铭银塔，通高二百八十七毫米。七层六面塔身，下有须弥座、栏杆、斗拱带、壁龛与刻文面，顶部立塔刹并配环扣链条。模型带有展示动画，可看到转台、逐层上移拆解和复位推近，共三百六十帧、每秒三十帧。银材质配有氧化斑。本模型为教学示意复刻，非文物实测。除了整体造型，也请留意塔身每一层的收分和垂链的细部；拆解动画会带我们逐层看清塔身、塔刹与链条的关系，感受南宋银器工艺的精巧。

### 13. 河姆渡文化木屐（二件）（`wood_clog`）

- 估算：191 字 / 47.8 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 这一组是河姆渡文化木屐，共两件，均为左脚，一件完整、一件后跟残缺。每件长约二百二十毫米，取整木挖制，前掌宽、后跟窄，板面中部微凹三点八毫米，前端上翘约三度，板面钻有六个直径八毫米的穿绳孔。两件沿横向并排陈列，木纹配土沁贴图。本模型为教学示意复刻，非文物实测。大家可以观察木屐的弧度与穿绳孔位置，想象它穿在脚上的样子；两件一完整一残缺并排摆放，也提醒我们木质文物能够保存至今十分不易。

### 14. 河姆渡文化鹰形陶豆（`pottery_eagle_dou`）

- 估算：197 字 / 49.2 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 请看河姆渡文化鹰形陶豆。浅盘直径约二百毫米，盘口两侧堆塑鹰首与鹰尾，盘腹两侧展开双翅，翼展约三百零四毫米；下承束腰喇叭柄与圈足，通高约一百八十二毫米。器表呈夹炭陶质感并做旧处理，形态生动。本模型为教学示意复刻，非文物实测。请从正面和侧面看鹰首、鹰尾与双翅的组合，陶豆原本是盛放食物的器皿，河姆渡先民却在实用器物上塑造出飞鹰形象，透出原始艺术的想象力。它不仅是一件食器，也是一件充满想象力的雕塑。

### 15. 万工轿（`sedan_chair`）

- 估算：183 字 / 45.8 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：轿读 jiào；魁星读 kuí xīng。

> 这件清末民初宁波万工轿，通高约二点七四米。朱漆木构配金箔贴饰与彩绘玻璃，四面围板下部朱漆、上部玻璃绘有麒麟送子、百子喜庆等题材；轿檐一周有十六块朱金花板并配排穗，四角龙头挂元宝；顶置五座牌楼与魁星像。本模型为教学示意复刻，非文物实测。大家可以由下向上看：轿杠、围板、花板排穗、角部龙头与顶部牌楼层层展开，朱红、金色与彩玻璃交相辉映，呈现出清末民初宁波花轿的喜庆气象。

### 16. 千工床（甬式朱金木雕拔步床）（`qiangong_bed`）

- 估算：226 字 / 56.5 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：甬式读 yǒng shì；拔步床读 bá bù chuáng；镂空读 lòu kōng。

> 这件是清同治年间的甬式朱金木雕拔步床，俗称千工床，是宁波民间婚俗中极具代表性的家具。它由床盖、床体、三面围屏、垂挂花篮与底座虎腾腿等部分组成，三面围屏设三十六扇窗，床盖分三段，月洞门与八只垂挂花篮层层围合，形成相对私密又庄重的睡眠空间。本模型为教学示意复刻，非文物实测；比例按同类甬式千工床与展厅照片估算，约宽二点四米、深一点八米、高二点六米；镂空牙口、博古板与人物故事采用风格化金漆浮雕示意，并非测绘数据。请结合实物照片观察朱金木雕的层次与装饰节奏。

### 17. 圆雕五子戏弥勒（`bamboo_maitreya`）

- 估算：197 字 / 49.2 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：袒读 tǎn；弥勒读 mí lè。

> 接下来是明代竹根圆雕五子戏弥勒，通高一百一十五毫米。弥勒袒胸露腹、盘腿而坐，双耳垂肩；五个童子各高约二十毫米，攀附于肩臂与腹侧嬉戏。下承竹根截面托座，表现竹皮包浆质感，展示明代竹刻圆雕的生动趣味。本模型为教学示意复刻，非文物实测。请数一数五个童子的位置，他们或攀肩、或倚臂、或伏在腹侧，姿态各不相同；弥勒的笑意与童子的顽皮相互映衬，让整件竹雕充满生活气息。请放慢脚步，感受竹根雕刻的细腻与温度。

### 18. 竹根圆雕盘松杯（`bamboo_pine_cup`）

- 估算：183 字 / 45.8 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 这件是明崇祯竹根圆雕盘松杯，高一百毫米、口径九十一毫米。取一段竹根为杯，杯壁厚约四毫米，内腔光滑；外壁圆雕一株盘曲老松，枝干缠绕杯身，松枝垂悬、松针成簇，三根枝条与松针向外挑出。竹根肌理与松鳞法线表现苍老质感。本模型为教学示意复刻，非文物实测。大家可以凑近观察松枝外挑的层次和杯口内壁的平滑处理，一粗一细形成对比；竹根天然的形状被巧妙保留，体现出因材施艺的竹刻智慧。

### 19. 竹圆雕卧鹿衔芝杯（`bamboo_deer_cup`）

- 估算：188 字 / 47.0 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：镌读 juān。

> 请看清雍正至乾隆时期的竹圆雕卧鹿衔芝杯，长一百一十三毫米。卧鹿回首衔灵芝，鹿角、双耳、四蹄俱全，两只犀角眼嵌于眼眶；鹿身掏出椭圆杯口，约九十一乘三十一毫米，内壁包银箔，臀部镌有“牧山”印。竹、犀角、银箔三种材质均为示意。本模型为教学示意复刻，非文物实测。请留意鹿首回望的姿态和杯口在鹿身上的位置，竹、犀角与银箔三种材质在小小一件器物上相遇，既有观赏性，也兼顾了实用杯具的功能。

### 20. 浅刻「蕺山鸟扇」竹笔筒（`bamboo_brushpot`）

- 估算：195 字 / 48.8 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：蕺山读 jí shān；媪读 ǎo。

> 最后看这件清同治至光绪浅刻竹笔筒，外径九十毫米、高一百四十毫米、壁厚约五毫米，内底保留竹节横隔。外壁用浅刻兼毛雕表现“蕺山鸟扇”故事：老媪持扇、王羲之伏案挥毫，周围衬以山石、竹丛与桥栏。本模型为教学示意复刻，非文物实测。大家可以顺着筒壁看一圈，人物、山石、竹丛与桥栏层层展开，像一幅微型故事画；浅刻线条在竹色上若隐若现，值得放慢脚步细细品味。它也让我们看到文人生活与民间故事在竹刻中的相遇。

### 21. 圆明园兽首·鼠首（`zodiac_rat`）

- 估算：187 字 / 46.8 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 接下来是圆明园十二兽首中的鼠首，对应十二生肖的子鼠。鼠首的造型机敏灵动，位居十二生肖之首，原件已回归，这里作为主题展示。需要说明：本模型是由雕塑文件只读转换而来的教学示意转换版，非文物实测，也不是文物扫描件；展示高度约零点四四米，正面朝前，帮助我们认识兽首的造型特征与圆明园十二兽首的文化记忆。请大家结合展签了解兽首主题，欣赏造型细节的同时，也思考文化遗产保护与回归的意义。

### 22. 圆明园兽首·牛首（`zodiac_ox`）

- 估算：186 字 / 46.5 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 接下来是圆明园十二兽首中的牛首，对应十二生肖的丑牛。牛首的造型沉稳勤劳，象征耕耘与力量，原件已回归，这里作为主题展示。需要说明：本模型是由雕塑文件只读转换而来的教学示意转换版，非文物实测，也不是文物扫描件；展示高度约零点四四米，正面朝前，帮助我们认识兽首的造型特征与圆明园十二兽首的文化记忆。请大家结合展签了解兽首主题，欣赏造型细节的同时，也思考文化遗产保护与回归的意义。

### 23. 圆明园兽首·虎首（`zodiac_tiger`）

- 估算：186 字 / 46.5 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 接下来是圆明园十二兽首中的虎首，对应十二生肖的寅虎。虎首的造型威猛雄健，象征勇气与守护，原件已回归，这里作为主题展示。需要说明：本模型是由雕塑文件只读转换而来的教学示意转换版，非文物实测，也不是文物扫描件；展示高度约零点四四米，正面朝前，帮助我们认识兽首的造型特征与圆明园十二兽首的文化记忆。请大家结合展签了解兽首主题，欣赏造型细节的同时，也思考文化遗产保护与回归的意义。

### 24. 圆明园兽首·兔首（`zodiac_rabbit`）

- 估算：186 字 / 46.5 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 接下来是圆明园十二兽首中的兔首，对应十二生肖的卯兔。兔首的造型温顺敏捷，寓意吉祥与祥和，原件已回归，这里作为主题展示。需要说明：本模型是由雕塑文件只读转换而来的教学示意转换版，非文物实测，也不是文物扫描件；展示高度约零点四四米，正面朝前，帮助我们认识兽首的造型特征与圆明园十二兽首的文化记忆。请大家结合展签了解兽首主题，欣赏造型细节的同时，也思考文化遗产保护与回归的意义。

### 25. 圆明园兽首·龙首（`zodiac_dragon`）

- 估算：185 字 / 46.2 秒；推测复原：是；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 请看圆明园十二兽首中的龙首，对应十二生肖的辰龙。龙首的造型形象威严神秘，象征祥瑞与雨水，是圆明园兽首主题中极具辨识度的一件。需要特别说明：这件原件下落不明，本模型仅为推测复原，非文物实测，是教学示意转换版；展示高度约零点四四米，便于观察轮廓与神情，绝不能当作真实文物或官方复原。请大家结合展签理解它的推测性质，欣赏造型的同时也记住文物原件仍下落不明，期待未来有更多线索。

### 26. 圆明园兽首·蛇首（`zodiac_snake`）

- 估算：189 字 / 47.2 秒；推测复原：是；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 请看圆明园十二兽首中的蛇首，对应十二生肖的巳蛇。蛇首的造型姿态灵动，在传统文化中寓意智慧与变化，是圆明园兽首主题中极具辨识度的一件。需要特别说明：这件原件下落不明，本模型仅为推测复原，非文物实测，是教学示意转换版；展示高度约零点四四米，便于观察轮廓与神情，绝不能当作真实文物或官方复原。请大家结合展签理解它的推测性质，欣赏造型的同时也记住文物原件仍下落不明，期待未来有更多线索。

### 27. 圆明园兽首·马首（`zodiac_horse`）

- 估算：186 字 / 46.5 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 接下来是圆明园十二兽首中的马首，对应十二生肖的午马。马首的造型昂扬矫健，象征奋进与活力，原件已回归，这里作为主题展示。需要说明：本模型是由雕塑文件只读转换而来的教学示意转换版，非文物实测，也不是文物扫描件；展示高度约零点四四米，正面朝前，帮助我们认识兽首的造型特征与圆明园十二兽首的文化记忆。请大家结合展签了解兽首主题，欣赏造型细节的同时，也思考文化遗产保护与回归的意义。

### 28. 圆明园兽首·羊首（`zodiac_goat`）

- 估算：183 字 / 45.8 秒；推测复原：是；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 请看圆明园十二兽首中的羊首，对应十二生肖的未羊。羊首的造型温顺祥和，寓意吉祥与美好，是圆明园兽首主题中极具辨识度的一件。需要特别说明：这件原件下落不明，本模型仅为推测复原，非文物实测，是教学示意转换版；展示高度约零点四四米，便于观察轮廓与神情，绝不能当作真实文物或官方复原。请大家结合展签理解它的推测性质，欣赏造型的同时也记住文物原件仍下落不明，期待未来有更多线索。

### 29. 圆明园兽首·猴首（`zodiac_monkey`）

- 估算：186 字 / 46.5 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 接下来是圆明园十二兽首中的猴首，对应十二生肖的申猴。猴首的造型机灵活泼，象征聪慧与敏捷，原件已回归，这里作为主题展示。需要说明：本模型是由雕塑文件只读转换而来的教学示意转换版，非文物实测，也不是文物扫描件；展示高度约零点四四米，正面朝前，帮助我们认识兽首的造型特征与圆明园十二兽首的文化记忆。请大家结合展签了解兽首主题，欣赏造型细节的同时，也思考文化遗产保护与回归的意义。

### 30. 圆明园兽首·鸡首（`zodiac_rooster`）

- 估算：183 字 / 45.8 秒；推测复原：是；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 请看圆明园十二兽首中的鸡首，对应十二生肖的酉鸡。鸡首的造型昂首报晓，象征勤勉与守信，是圆明园兽首主题中极具辨识度的一件。需要特别说明：这件原件下落不明，本模型仅为推测复原，非文物实测，是教学示意转换版；展示高度约零点四四米，便于观察轮廓与神情，绝不能当作真实文物或官方复原。请大家结合展签理解它的推测性质，欣赏造型的同时也记住文物原件仍下落不明，期待未来有更多线索。

### 31. 圆明园兽首·狗首（`zodiac_dog`）

- 估算：183 字 / 45.8 秒；推测复原：是；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 请看圆明园十二兽首中的狗首，对应十二生肖的戌狗。狗首的造型忠诚警觉，寓意守护与陪伴，是圆明园兽首主题中极具辨识度的一件。需要特别说明：这件原件下落不明，本模型仅为推测复原，非文物实测，是教学示意转换版；展示高度约零点四四米，便于观察轮廓与神情，绝不能当作真实文物或官方复原。请大家结合展签理解它的推测性质，欣赏造型的同时也记住文物原件仍下落不明，期待未来有更多线索。

### 32. 圆明园兽首·猪首（`zodiac_pig`）

- 估算：186 字 / 46.5 秒；推测复原：否；事实来源：exhibits.json: summary/description; assets/models/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字按中文读法。

> 接下来是圆明园十二兽首中的猪首，对应十二生肖的亥猪。猪首的造型圆润敦厚，象征富足与福气，原件已回归，这里作为主题展示。需要说明：本模型是由雕塑文件只读转换而来的教学示意转换版，非文物实测，也不是文物扫描件；展示高度约零点四四米，正面朝前，帮助我们认识兽首的造型特征与圆明园十二兽首的文化记忆。请大家结合展签了解兽首主题，欣赏造型细节的同时，也思考文化遗产保护与回归的意义。

## 扩展/归档 75 件（简版导览；活跃 69 件 + 归档课程早期 6 件；R80 已迁入主展的 6 件吉金礼器仍保留于下方原编号）

> 扩展/归档 75 件来自 `assets/models/extended_index.json`（活跃 69 + 归档课程早期 6；另有 6 件吉金礼器已迁入 `exhibits.json` 主展，仍按原简版口播保留本文与音频索引中）。口播只复述索引中的名称、类别、来源、年代原文与许可信息，不补写未经来源支持的馆藏编号、年代或回归细节。CC BY-NC-ND 条目明确说明原样展示、不修改模型；CC0 与课程自建条目分别说明许可与教学资产属性。

| # | id | 中文名 | 估算字数/时长 | 推测复原 | 事实来源 | 核对结论 |
| ---: | --- | --- | --- | --- | --- | --- |
| 33 | `early_e61_espresso` | E61 半自动咖啡机（第一版） | 99 字 / 24.8 秒 | 否 | assets/models/extended_index.json#early_e61_espresso; assets/models/e61_espresso/README.md | 教学示意+非文物实测 |
| 34 | `early_e61_espresso2` | E61 半自动咖啡机（第二版） | 91 字 / 22.8 秒 | 否 | assets/models/extended_index.json#early_e61_espresso2 | 教学示意+非文物实测 |
| 35 | `early_longcase_clock` | 落地长摆钟（Sculta 方案） | 93 字 / 23.2 秒 | 否 | assets/models/extended_index.json#early_longcase_clock; assets/models/longcase_clock/sculta/README.md | 教学示意+非文物实测 |
| 36 | `early_planetary_gearbox` | 行星齿轮减速器（整机） | 89 字 / 22.2 秒 | 否 | assets/models/extended_index.json#early_planetary_gearbox; assets/models/planetary_gearbox/README.md | 教学示意+非文物实测 |
| 37 | `early_planetary_gearbox_cutaway` | 行星齿轮减速器（剖切） | 88 字 / 22.0 秒 | 否 | assets/models/extended_index.json#early_planetary_gearbox_cutaway; assets/models/planetary_gearbox/README.md | 教学示意+非文物实测 |
| 38 | `early_yue_lotus_cup` | 越窑青釉荷叶带托茶盏（旧版示意） | 89 字 / 22.2 秒 | 否 | assets/models/extended_index.json#early_yue_lotus_cup; assets/models/yue_ware_lotus_cup_saucer/README.md | 教学示意+非文物实测 |
| 39 | `zenodo_adria_13079` | 罗马玻璃杯（coppa Isings 17） | 133 字 / 33.2 秒 | 否 | assets/models/extended_index.json#zenodo_adria_13079; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md | 教学示意+非文物实测 |
| 40 | `zenodo_adria_21414` | 罗马玻璃罐（olla Isings 64） | 138 字 / 34.5 秒 | 否 | assets/models/extended_index.json#zenodo_adria_21414; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md | 教学示意+非文物实测 |
| 41 | `zenodo_adria_21493` | 罗马玻璃瓶（bottiglia Isings 50a） | 134 字 / 33.5 秒 | 否 | assets/models/extended_index.json#zenodo_adria_21493; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md | 教学示意+非文物实测 |
| 42 | `zenodo_adria_21657` | 罗马玻璃扁壶（askos Isings 59） | 131 字 / 32.8 秒 | 否 | assets/models/extended_index.json#zenodo_adria_21657; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md | 教学示意+非文物实测 |
| 43 | `zenodo_adria_22039` | 罗马玻璃托盘（vassoio） | 138 字 / 34.5 秒 | 否 | assets/models/extended_index.json#zenodo_adria_22039; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md | 教学示意+非文物实测 |
| 44 | `zenodo_adria_4562` | 罗马玻璃盘（piatto Isings 97c） | 139 字 / 34.8 秒 | 否 | assets/models/extended_index.json#zenodo_adria_4562; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md | 教学示意+非文物实测 |
| 45 | `zenodo_adria_9061` | 罗马玻璃梨形刻纹瓶（bottiglia con corpo piriforme） | 128 字 / 32.0 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9061; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md | 教学示意+非文物实测 |
| 46 | `zenodo_adria_9212` | 罗马玻璃带盖小盒（pisside） | 141 字 / 35.2 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9212; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md | 教学示意+非文物实测 |
| 47 | `si_baluster_vase_F1980.191` | 中国瓷瓶（观音尊式） | 111 字 / 27.8 秒 | 否 | assets/models/extended_index.json#si_baluster_vase_F1980.191; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md | 教学示意+非文物实测 |
| 48 | `si_beaker_vase_F1980.194` | 中国瓷瓶（觚形花觚） | 113 字 / 28.2 秒 | 否 | assets/models/extended_index.json#si_beaker_vase_F1980.194; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md | 教学示意+非文物实测 |
| 49 | `si_gathering_buddhas_F1921.1` | 佛教浮雕/诸佛菩萨集会 | 114 字 / 28.5 秒 | 否 | assets/models/extended_index.json#si_gathering_buddhas_F1921.1; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md | 教学示意+非文物实测 |
| 50 | `si_incense_burner_F1947.15` | 青铜带盖香炉（博山炉式） | 113 字 / 28.2 秒 | 否 | assets/models/extended_index.json#si_incense_burner_F1947.15; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md | 教学示意+非文物实测 |
| 51 | `si_kneeling_winged_monster_F1916.345` | 青铜跪姿翼兽 | 106 字 / 26.5 秒 | 否 | assets/models/extended_index.json#si_kneeling_winged_monster_F1916.345; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md | 教学示意+非文物实测 |
| 52 | `si_western_paradise_F1921.2` | 佛教浮雕/西方净土变 | 113 字 / 28.2 秒 | 否 | assets/models/extended_index.json#si_western_paradise_F1921.2; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md | 教学示意+非文物实测 |
| 53 | `si_beaker_vase_F1980.193` | 中国瓷瓶（觚形花觚，F1980.193） | 110 字 / 27.5 秒 | 否 | assets/models/extended_index.json#si_beaker_vase_F1980.193; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 54 | `si_figure_of_a_dancer` | 人物雕塑（舞者） | 109 字 / 27.2 秒 | 否 | assets/models/extended_index.json#si_figure_of_a_dancer; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 55 | `si_morse_vail_telegraph_key` | 电磁电报键（通信技术文物） | 105 字 / 26.2 秒 | 否 | assets/models/extended_index.json#si_morse_vail_telegraph_key; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 56 | `si_gong_F1961.33` | 青铜觥（商周礼器，F1961.33 part_01） | 115 字 / 28.8 秒 | 否 | assets/models/extended_index.json#si_gong_F1961.33; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 57 | `zenodo_adria_21517` | 罗马玻璃杯（bicchiere Isings 31） | 131 字 / 32.8 秒 | 否 | assets/models/extended_index.json#zenodo_adria_21517; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 58 | `zenodo_adria_21482` | 罗马玻璃杯（bicchiere） | 126 字 / 31.5 秒 | 否 | assets/models/extended_index.json#zenodo_adria_21482; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 59 | `zenodo_adria_9016` | 罗马玻璃罐（olla Isings 64） | 135 字 / 33.8 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9016; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 60 | `zenodo_adria_9004` | 罗马玻璃执壶（brocca Isings 14） | 137 字 / 34.2 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9004; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 61 | `zenodo_adria_9028` | 罗马玻璃执壶（brocca Isings 58） | 134 字 / 33.5 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9028; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 62 | `zenodo_adria_9120` | 罗马玻璃杯（coppa Isings 41b / Calvi gruppo F） | 134 字 / 33.5 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9120; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 63 | `zenodo_adria_9003` | 罗马玻璃盘（piatto Isings 47） | 134 字 / 33.5 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9003; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 64 | `zenodo_adria_9145` | 罗马玻璃罐（olla Isings 64 variante） | 140 字 / 35.0 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9145; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 65 | `zenodo_adria_9009` | 罗马玻璃执壶（brocca Isings 53） | 134 字 / 33.5 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9009; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 66 | `zenodo_adria_9001` | 罗马玻璃双耳瓶（anfora Isings 15） | 131 字 / 32.8 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9001; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 67 | `zenodo_adria_9082` | 罗马玻璃杯（coppa Isings forma 17 / Calvi gruppo G） | 135 字 / 33.8 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9082; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 68 | `zenodo_adria_9090` | 罗马玻璃盘（piatto Isings 46a / Calvi gruppo A） | 137 字 / 34.2 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9090; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 69 | `si_stereoscope_2017.111.16` | 立体镜（Stereoscope，光学器材） | 106 字 / 26.5 秒 | 否 | assets/models/extended_index.json#si_stereoscope_2017.111.16; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 70 | `si_buddha_realms_desire` | 佛教造像（Buddha draped in robes portraying the Realms of Desire） | 109 字 / 27.2 秒 | 否 | assets/models/extended_index.json#si_buddha_realms_desire; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 71 | `si_fangyi_F1930.54` | 青铜方彝（商周礼器，F1930.54 part_01） | 114 字 / 28.5 秒 | 否 | assets/models/extended_index.json#si_fangyi_F1930.54; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 72 | `si_john_deere_plow` | 农具（约翰迪尔钢犁，John Deere Plow） | 108 字 / 27.0 秒 | 否 | assets/models/extended_index.json#si_john_deere_plow; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 73 | `si_tin_madame_cj_walker` | 商业包装铁盒（Madame C.J. Walker’s Wonderful Hair Grower） | 105 字 / 26.2 秒 | 否 | assets/models/extended_index.json#si_tin_madame_cj_walker; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 74 | `si_side_chair_1750_60` | 家具（英式边椅，Side Chair England 1750-60） | 128 字 / 32.0 秒 | 否 | assets/models/extended_index.json#si_side_chair_1750_60; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 75 | `si_stoneware_jug_commeraw` | 炻器水罐（Thomas Commeraw，Stoneware jug） | 113 字 / 28.2 秒 | 否 | assets/models/extended_index.json#si_stoneware_jug_commeraw; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 76 | `si_cabinet_door_panel` | 木雕装饰（橱柜门板，late 16th-early 17th century） | 131 字 / 32.8 秒 | 否 | assets/models/extended_index.json#si_cabinet_door_panel; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 77 | `zenodo_adria_9093` | 罗马玻璃杯（coppa Isings forma 44a） | 132 字 / 33.0 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9093; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 78 | `zenodo_adria_9094` | 罗马玻璃杯（coppa Isings forma 1） | 141 字 / 35.2 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9094; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 79 | `zenodo_adria_9011` | 罗马玻璃杯（coppa Isings 12） | 131 字 / 32.8 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9011; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 80 | `zenodo_adria_9080` | 罗马玻璃小瓶（balsamario Isings 28b / De Tommaso 42） | 138 字 / 34.5 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9080; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 81 | `zenodo_adria_9083` | 罗马玻璃杯（coppa Isings 12） | 130 字 / 32.5 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9083; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 82 | `zenodo_adria_9017` | 罗马玻璃瓶（bottiglia Isings forma 55a / Calvi tav. 8:4） | 138 字 / 34.5 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9017; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 83 | `zenodo_adria_9027` | 罗马玻璃角杯（rhyton Isings 73a） | 138 字 / 34.5 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9027; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 84 | `zenodo_adria_9095` | 罗马玻璃杯（bicchiere） | 131 字 / 32.8 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9095; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 85 | `zenodo_adria_9096` | 罗马玻璃杯（coppa Isings forma 1） | 139 字 / 34.8 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9096; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 86 | `zenodo_adria_9159` | 罗马玻璃小瓶（balsamario Isings forma 6 / Calvi gruppo I / De Tommaso tipo 7） | 133 字 / 33.2 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9159; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 87 | `si_cast_iron_cauldron` | 铸铁吊锅（Cast iron hanging kettle cauldron，生活器具） | 103 字 / 25.8 秒 | 否 | assets/models/extended_index.json#si_cast_iron_cauldron; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 88 | `si_table_knocker_elks` | 金属门饰（Elks 夜总会桌形门环，Table knocker from the Elk's Rendezvous nightclub） | 109 字 / 27.2 秒 | 否 | assets/models/extended_index.json#si_table_knocker_elks; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 89 | `si_letter_opener_black_star_line` | 拆信刀（Black Star Line 纪念品，Letter opener） | 106 字 / 26.5 秒 | 否 | assets/models/extended_index.json#si_letter_opener_black_star_line; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 90 | `si_poor_cupid_SAAM1983.95.182` | 雕塑（Poor Cupid，SAAM 1983.95.182） | 113 字 / 28.2 秒 | 否 | assets/models/extended_index.json#si_poor_cupid_SAAM1983.95.182; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 91 | `si_andrew_jackson_medal` | 纪念银章（安德鲁·杰克逊，Andrew Jackson） | 111 字 / 27.8 秒 | 否 | assets/models/extended_index.json#si_andrew_jackson_medal; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 92 | `si_cowbell_nmah_2018.0174.01` | 牛铃（Cowbell，NMNH 2018.0174.01） | 103 字 / 25.8 秒 | 否 | assets/models/extended_index.json#si_cowbell_nmah_2018.0174.01; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 93 | `si_dress_1piece` | 服饰（单件连衣裙，dress, 1-piece） | 107 字 / 26.8 秒 | 否 | assets/models/extended_index.json#si_dress_1piece; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 94 | `si_fire_hat_mechanic_engine` | 消防头盔（Mechanic Engine Company Fire Hat） | 110 字 / 27.5 秒 | 否 | assets/models/extended_index.json#si_fire_hat_mechanic_engine; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 95 | `zenodo_adria_9107` | 罗马玻璃双耳小瓶（amphoriskos a nastri pizzicati） | 126 字 / 31.5 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9107; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 96 | `zenodo_adria_9130` | 罗马玻璃杯（bicchiere con corpo a doppio tronco di cono） | 135 字 / 33.8 秒 | 否 | assets/models/extended_index.json#zenodo_adria_9130; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 97 | `si_refrigerator_patent_2012.113.2` | 专利模型（冰箱，Thomas Elkins，2012.113.2） | 112 字 / 28.0 秒 | 否 | assets/models/extended_index.json#si_refrigerator_patent_2012.113.2; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 98 | `si_french_adrian_helmet_2017.111.9` | 军用头盔（法国阿德里安头盔，2017.111.9） | 110 字 / 27.5 秒 | 否 | assets/models/extended_index.json#si_french_adrian_helmet_2017.111.9; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 99 | `si_old_arrow_maker` | 人物雕塑（造箭老人，Old Arrow Maker） | 115 字 / 28.8 秒 | 否 | assets/models/extended_index.json#si_old_arrow_maker; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 100 | `si_greek_slave_plaster_cast` | 雕塑石膏模型（希腊奴隶雕像，Model of the Greek Slave） | 117 字 / 29.2 秒 | 否 | assets/models/extended_index.json#si_greek_slave_plaster_cast; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |
| 101 | `si_colonoware_pot_2017.108.1.1` | 陶罐（Colonoware 陶罐，Cooper River，2017.108.1.1） | 102 字 / 25.5 秒 | 否 | assets/models/extended_index.json#si_colonoware_pot_2017.108.1.1; assets/models/stage_g/README.md; assets/models/stage_g/README.md | 教学示意+非文物实测 |

### 扩展/特别展逐条口播稿

### 33. E61 半自动咖啡机（第一版）（`early_e61_espresso`）

- 估算：99 字 / 24.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#early_e61_espresso; assets/models/e61_espresso/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这是课程早期自建的 E61 半自动咖啡机第一版模型，包含较完整的零件清单与拆解层级，适合用来观察机械装配关系与拆装顺序。模型仅作教学示意、非文物实测，属于项目内部教学资产，可结合展台与标签一起观察。

### 34. E61 半自动咖啡机（第二版）（`early_e61_espresso2`）

- 估算：91 字 / 22.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#early_e61_espresso2
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这是课程早期自建的 E61 半自动咖啡机第二版模型，零件数量更多、面数更高，可与第一版对照观察结构差异。模型仅作教学示意、非文物实测，属于项目内部教学资产，可结合展台与标签一起观察。

### 35. 落地长摆钟（Sculta 方案）（`early_longcase_clock`）

- 估算：93 字 / 23.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#early_longcase_clock; assets/models/longcase_clock/sculta/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这是课程早期以参数化方式生成的落地长摆钟模型，可用于观察摆锤、齿轮与钟壳的整体关系，理解机械钟表的基本结构。模型仅作教学示意、非文物实测，属于项目内部教学资产，可结合展台与标签一起观察。

### 36. 行星齿轮减速器（整机）（`early_planetary_gearbox`）

- 估算：89 字 / 22.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#early_planetary_gearbox; assets/models/planetary_gearbox/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这是课程早期的行星齿轮减速器整机模型，由十一个命名零件组成，适合观察太阳轮、行星轮与齿圈的装配关系。模型仅作教学示意、非文物实测，属于项目内部教学资产，可结合展台与标签一起观察。

### 37. 行星齿轮减速器（剖切）（`early_planetary_gearbox_cutaway`）

- 估算：88 字 / 22.0 秒；推测复原：否；事实来源：assets/models/extended_index.json#early_planetary_gearbox_cutaway; assets/models/planetary_gearbox/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这是行星齿轮减速器的剖切展示模型，通过切开外壳露出内部传动结构，便于讲解各级齿轮的配合与传动路径。模型仅作教学示意、非文物实测，属于项目内部教学资产，可结合展台与标签一起观察。

### 38. 越窑青釉荷叶带托茶盏（旧版示意）（`early_yue_lotus_cup`）

- 估算：89 字 / 22.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#early_yue_lotus_cup; assets/models/yue_ware_lotus_cup_saucer/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这是越窑青釉荷叶带托茶盏的旧版示意模型，不对应具体馆藏，目前已被新版荷叶盏托取代，仅作归档对照展示。模型仅作教学示意、非文物实测，属于课程内部教学资产，可结合展台与标签一起观察。

### 39. 罗马玻璃杯（coppa Isings 17）（`zenodo_adria_13079`）

- 估算：133 字 / 33.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_13079; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件伊辛斯十七型罗马玻璃杯，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪中叶。可以环绕观察口沿、杯腹与底部的过渡。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 40. 罗马玻璃罐（olla Isings 64）（`zenodo_adria_21414`）

- 估算：138 字 / 34.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_21414; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件伊辛斯六十四型罗马玻璃罐，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪后半叶。可以观察器盖或口沿与腹部轮廓的衔接。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 41. 罗马玻璃瓶（bottiglia Isings 50a）（`zenodo_adria_21493`）

- 估算：134 字 / 33.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_21493; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件伊辛斯五十系列罗马玻璃瓶，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪后半叶。可以观察细颈、器腹到足部的轮廓变化。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 42. 罗马玻璃扁壶（askos Isings 59）（`zenodo_adria_21657`）

- 估算：131 字 / 32.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_21657; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件伊辛斯五十九型罗马玻璃扁壶，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪。可以留意扁圆器腹与口沿的过渡。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 43. 罗马玻璃托盘（vassoio）（`zenodo_adria_22039`）

- 估算：138 字 / 34.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_22039; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件罗马玻璃托盘，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。来源记录给出简略年代标注，具体信息可对照展签与来源页。可以环绕观察浅腹、口沿与底足的起伏。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 44. 罗马玻璃盘（piatto Isings 97c）（`zenodo_adria_4562`）

- 估算：139 字 / 34.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_4562; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件伊辛斯九十七系列罗马玻璃盘，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代约为一世纪末至三世纪初。可以留意盘面、口沿与底足的比例。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 45. 罗马玻璃梨形刻纹瓶（bottiglia con corpo piriforme）（`zenodo_adria_9061`）

- 估算：128 字 / 32.0 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9061; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件罗马玻璃梨形刻纹瓶，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元二世纪。可以观察细颈、器腹到足部的轮廓变化。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 46. 罗马玻璃带盖小盒（pisside）（`zenodo_adria_9212`）

- 估算：141 字 / 35.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9212; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件罗马玻璃带盖小盒，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。来源记录给出简略年代标注，具体信息可对照展签与来源页。可以观察器盖或口沿与腹部轮廓的衔接。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 47. 中国瓷瓶（观音尊式）（`si_baluster_vase_F1980.191`）

- 估算：111 字 / 27.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_baluster_vase_F1980.191; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件观音尊式中国瓷瓶，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以环绕观察它的口颈、器腹与圈足轮廓。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 48. 中国瓷瓶（觚形花觚）（`si_beaker_vase_F1980.194`）

- 估算：113 字 / 28.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_beaker_vase_F1980.194; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件觚形花觚中国瓷瓶，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以留意瓶口、器腹到圈足的线条变化。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 49. 佛教浮雕/诸佛菩萨集会（`si_gathering_buddhas_F1921.1`）

- 估算：114 字 / 28.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_gathering_buddhas_F1921.1; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件诸佛菩萨集会佛教浮雕，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以环绕观察整体构图、人物姿态与浮雕层次。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 50. 青铜带盖香炉（博山炉式）（`si_incense_burner_F1947.15`）

- 估算：113 字 / 28.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_incense_burner_F1947.15; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件博山炉式青铜带盖香炉，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以留意器腹、口沿与表面纹饰的层次。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 51. 青铜跪姿翼兽（`si_kneeling_winged_monster_F1916.345`）

- 估算：106 字 / 26.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_kneeling_winged_monster_F1916.345; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件青铜跪姿翼兽，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以环绕观察器形轮廓与表面纹饰。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 52. 佛教浮雕/西方净土变（`si_western_paradise_F1921.2`）

- 估算：113 字 / 28.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_western_paradise_F1921.2; assets/models/open_license_relics/README.md; assets/models/open_license_relics/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件西方净土变佛教浮雕，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以留意人物组合与浮雕起伏的层次。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 53. 中国瓷瓶（觚形花觚，F1980.193）（`si_beaker_vase_F1980.193`）

- 估算：110 字 / 27.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_beaker_vase_F1980.193; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件觚形花觚中国瓷瓶，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以环绕观察它的口颈、器腹与圈足轮廓。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 54. 人物雕塑（舞者）（`si_figure_of_a_dancer`）

- 估算：109 字 / 27.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_figure_of_a_dancer; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件舞者人物雕塑，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以留意衣纹、轮廓与人物神态的层次。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 55. 电磁电报键（通信技术文物）（`si_morse_vail_telegraph_key`）

- 估算：105 字 / 26.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_morse_vail_telegraph_key; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件电磁电报键，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以环绕观察整体结构与细部纹理。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 56. 青铜觥（商周礼器，F1961.33 part_01）（`si_gong_F1961.33`）

- 估算：115 字 / 28.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_gong_F1961.33; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件青铜觥，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。名称标注为商周礼器。模型保留了器物的整体轮廓与表面纹理，可以留意器腹、口沿与整体比例。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 57. 罗马玻璃杯（bicchiere Isings 31）（`zenodo_adria_21517`）

- 估算：131 字 / 32.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_21517; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件伊辛斯三十一型罗马玻璃杯，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪。可以环绕观察口沿、杯腹与底部的过渡。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 58. 罗马玻璃杯（bicchiere）（`zenodo_adria_21482`）

- 估算：126 字 / 31.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_21482; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件罗马玻璃杯，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪。可以留意杯口、杯腹与底足的轮廓变化。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 59. 罗马玻璃罐（olla Isings 64）（`zenodo_adria_9016`）

- 估算：135 字 / 33.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9016; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件伊辛斯六十四型罗马玻璃罐，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪后半叶。可以留意口沿、肩部与鼓腹的比例关系。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 60. 罗马玻璃执壶（brocca Isings 14）（`zenodo_adria_9004`）

- 估算：137 字 / 34.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9004; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件伊辛斯十四型罗马玻璃执壶，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪后半叶。可以观察执壶的口沿、流与把手关系。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 61. 罗马玻璃执壶（brocca Isings 58）（`zenodo_adria_9028`）

- 估算：134 字 / 33.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9028; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件伊辛斯五十八型罗马玻璃执壶，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪后半叶。可以留意口部、流、柄与器腹的组合。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 62. 罗马玻璃杯（coppa Isings 41b / Calvi gruppo F）（`zenodo_adria_9120`）

- 估算：134 字 / 33.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9120; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件伊辛斯四十一系列罗马玻璃杯，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪。可以留意杯口、杯腹与底足的轮廓变化。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 63. 罗马玻璃盘（piatto Isings 47）（`zenodo_adria_9003`）

- 估算：134 字 / 33.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9003; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件伊辛斯四十七型罗马玻璃盘，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪中叶。可以环绕观察浅腹、口沿与底足的起伏。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 64. 罗马玻璃罐（olla Isings 64 variante）（`zenodo_adria_9145`）

- 估算：140 字 / 35.0 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9145; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件伊辛斯六十四型变体罗马玻璃罐，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪后半叶。可以观察器盖或口沿与腹部轮廓的衔接。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 65. 罗马玻璃执壶（brocca Isings 53）（`zenodo_adria_9009`）

- 估算：134 字 / 33.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9009; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件伊辛斯五十三型罗马玻璃执壶，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪后半叶。可以留意口部、流、柄与器腹的组合。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 66. 罗马玻璃双耳瓶（anfora Isings 15）（`zenodo_adria_9001`）

- 估算：131 字 / 32.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9001; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件伊辛斯十五型罗马玻璃双耳瓶，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪。可以观察两侧耳部与器身的连接。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 67. 罗马玻璃杯（coppa Isings forma 17 / Calvi gruppo G）（`zenodo_adria_9082`）

- 估算：135 字 / 33.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9082; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件伊辛斯十七型变体罗马玻璃杯，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪中叶。可以环绕观察口沿、杯腹与底部的过渡。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 68. 罗马玻璃盘（piatto Isings 46a / Calvi gruppo A）（`zenodo_adria_9090`）

- 估算：137 字 / 34.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9090; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件伊辛斯四十六系列罗马玻璃盘，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪后半叶。可以留意盘面、口沿与底足的比例。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 69. 立体镜（Stereoscope，光学器材）（`si_stereoscope_2017.111.16`）

- 估算：106 字 / 26.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_stereoscope_2017.111.16; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件光学立体镜，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以观察镜体、目镜与支架等结构部件。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 70. 佛教造像（Buddha draped in robes portraying the Realms of Desire）（`si_buddha_realms_desire`）

- 估算：109 字 / 27.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_buddha_realms_desire; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件袈裟佛教造像，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以留意衣纹、轮廓与人物神态的层次。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 71. 青铜方彝（商周礼器，F1930.54 part_01）（`si_fangyi_F1930.54`）

- 估算：114 字 / 28.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_fangyi_F1930.54; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件青铜方彝，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。名称标注为商周礼器。模型保留了器物的整体轮廓与表面纹理，可以环绕观察器形轮廓与表面纹饰。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 72. 农具（约翰迪尔钢犁，John Deere Plow）（`si_john_deere_plow`）

- 估算：108 字 / 27.0 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_john_deere_plow; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件约翰迪尔钢犁，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以留意各金属部件的连接方式。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 73. 商业包装铁盒（Madame C.J. Walker’s Wonderful Hair Grower）（`si_tin_madame_cj_walker`）

- 估算：105 字 / 26.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_tin_madame_cj_walker; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件商业包装铁盒，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以观察盒体外形与表面图案层次。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 74. 家具（英式边椅，Side Chair England 1750-60）（`si_side_chair_1750_60`）

- 估算：128 字 / 32.0 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_side_chair_1750_60; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件英式边椅，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。名称标注为1750至1760年间的英式边椅。模型保留了器物的整体轮廓与表面纹理，可以留意椅背曲线与座面的结构关系。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 75. 炻器水罐（Thomas Commeraw，Stoneware jug）（`si_stoneware_jug_commeraw`）

- 估算：113 字 / 28.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_stoneware_jug_commeraw; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件托马斯·科默罗炻器水罐，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以注意口沿、把手与器腹的造型关系。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 76. 木雕装饰（橱柜门板，late 16th-early 17th century）（`si_cabinet_door_panel`）

- 估算：131 字 / 32.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_cabinet_door_panel; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件木雕橱柜门板，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。名称标注为十六世纪末至十七世纪初的橱柜门板。模型保留了器物的整体轮廓与表面纹理，可以留意门板边框与雕刻面的层次。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 77. 罗马玻璃杯（coppa Isings forma 44a）（`zenodo_adria_9093`）

- 估算：132 字 / 33.0 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9093; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件伊辛斯四十四系列罗马玻璃杯，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪。可以环绕观察口沿、杯腹与底部的过渡。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 78. 罗马玻璃杯（coppa Isings forma 1）（`zenodo_adria_9094`）

- 估算：141 字 / 35.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9094; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件伊辛斯一型罗马玻璃杯，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代约为公元前一世纪末至公元一世纪初。可以留意杯口、杯腹与底足的轮廓变化。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 79. 罗马玻璃杯（coppa Isings 12）（`zenodo_adria_9011`）

- 估算：131 字 / 32.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9011; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件伊辛斯十二型罗马玻璃杯，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪。可以环绕观察口沿、杯腹与底部的过渡。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 80. 罗马玻璃小瓶（balsamario Isings 28b / De Tommaso 42）（`zenodo_adria_9080`）

- 估算：138 字 / 34.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9080; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件伊辛斯二十八系列罗马玻璃小瓶，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪后半叶。可以留意瓶口、细颈与器腹的线条。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 81. 罗马玻璃杯（coppa Isings 12）（`zenodo_adria_9083`）

- 估算：130 字 / 32.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9083; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件伊辛斯十二型罗马玻璃杯，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪。可以环绕观察口沿、杯腹与底部的过渡。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 82. 罗马玻璃瓶（bottiglia Isings forma 55a / Calvi tav. 8:4）（`zenodo_adria_9017`）

- 估算：138 字 / 34.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9017; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件伊辛斯五十五系列罗马玻璃瓶，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代约为公元五十至一百五十年。可以留意瓶口、器腹与底部的比例。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 83. 罗马玻璃角杯（rhyton Isings 73a）（`zenodo_adria_9027`）

- 估算：138 字 / 34.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9027; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件伊辛斯七十三系列罗马玻璃角杯，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪后半叶。可以环绕观察角形杯身与口部的整体轮廓。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 84. 罗马玻璃杯（bicchiere）（`zenodo_adria_9095`）

- 估算：131 字 / 32.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9095; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件罗马玻璃杯，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪后半叶。可以留意杯口、杯腹与底足的轮廓变化。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 85. 罗马玻璃杯（coppa Isings forma 1）（`zenodo_adria_9096`）

- 估算：139 字 / 34.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9096; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件伊辛斯一型罗马玻璃杯，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代约为公元前一世纪末至公元一世纪初。可以环绕观察口沿、杯腹与底部的过渡。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 86. 罗马玻璃小瓶（balsamario Isings forma 6 / Calvi gruppo I / De Tommaso tipo 7）（`zenodo_adria_9159`）

- 估算：133 字 / 33.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9159; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件伊辛斯六型罗马玻璃小瓶，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪前半叶。可以留意瓶口、细颈与器腹的线条。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 87. 铸铁吊锅（Cast iron hanging kettle cauldron，生活器具）（`si_cast_iron_cauldron`）

- 估算：103 字 / 25.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_cast_iron_cauldron; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件铸铁吊锅，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以观察锅体、提梁与悬挂结构。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 88. 金属门饰（Elks 夜总会桌形门环，Table knocker from the Elk's Rendezvous nightclub）（`si_table_knocker_elks`）

- 估算：109 字 / 27.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_table_knocker_elks; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件夜总会桌形门环，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以留意主体轮廓与环件的层次。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 89. 拆信刀（Black Star Line 纪念品，Letter opener）（`si_letter_opener_black_star_line`）

- 估算：106 字 / 26.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_letter_opener_black_star_line; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件黑星航运纪念拆信刀，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以观察细长造型与表面装饰。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 90. 雕塑（Poor Cupid，SAAM 1983.95.182）（`si_poor_cupid_SAAM1983.95.182`）

- 估算：113 字 / 28.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_poor_cupid_SAAM1983.95.182; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件《可怜的丘比特》雕塑，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以留意衣纹、轮廓与人物神态的层次。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 91. 纪念银章（安德鲁·杰克逊，Andrew Jackson）（`si_andrew_jackson_medal`）

- 估算：111 字 / 27.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_andrew_jackson_medal; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件安德鲁·杰克逊纪念银章，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以观察正面人物浮雕与边缘层次。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 92. 牛铃（Cowbell，NMNH 2018.0174.01）（`si_cowbell_nmah_2018.0174.01`）

- 估算：103 字 / 25.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_cowbell_nmah_2018.0174.01; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件牛铃，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以留意铃口与顶部连接部件。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 93. 服饰（单件连衣裙，dress, 1-piece）（`si_dress_1piece`）

- 估算：107 字 / 26.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_dress_1piece; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件单件连衣裙，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以环绕观察剪裁轮廓、领口与布料褶皱。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 94. 消防头盔（Mechanic Engine Company Fire Hat）（`si_fire_hat_mechanic_engine`）

- 估算：110 字 / 27.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_fire_hat_mechanic_engine; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件机械消防公司消防头盔，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以留意帽顶、帽檐与整体比例。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 95. 罗马玻璃双耳小瓶（amphoriskos a nastri pizzicati）（`zenodo_adria_9107`）

- 估算：126 字 / 31.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9107; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件罗马玻璃双耳小瓶，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元二世纪。可以留意双耳、颈部与器腹的比例。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 96. 罗马玻璃杯（bicchiere con corpo a doppio tronco di cono）（`zenodo_adria_9130`）

- 估算：135 字 / 33.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#zenodo_adria_9130; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件双截锥腹罗马玻璃杯，来自开放许可特别展的罗马玻璃专题，来源为意大利阿德里亚国家考古博物馆的开放数据。据来源标注，年代为公元一世纪后半叶。可以留意杯口、杯腹与底足的轮廓变化。本模型仅作教学示意、非文物实测，依 CC BY-NC-ND 许可原样展示，不修改模型。

### 97. 专利模型（冰箱，Thomas Elkins，2012.113.2）（`si_refrigerator_patent_2012.113.2`）

- 估算：112 字 / 28.0 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_refrigerator_patent_2012.113.2; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件托马斯·埃尔金斯冰箱专利模型，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以观察各部件结构与装配关系。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 98. 军用头盔（法国阿德里安头盔，2017.111.9）（`si_french_adrian_helmet_2017.111.9`）

- 估算：110 字 / 27.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_french_adrian_helmet_2017.111.9; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 眼前这件法国阿德里安军用头盔，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以留意帽顶、帽檐与整体比例。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 99. 人物雕塑（造箭老人，Old Arrow Maker）（`si_old_arrow_maker`）

- 估算：115 字 / 28.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_old_arrow_maker; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这一件《造箭老人》人物雕塑，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以环绕观察人物姿态、衣纹层次与整体比例。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 100. 雕塑石膏模型（希腊奴隶雕像，Model of the Greek Slave）（`si_greek_slave_plaster_cast`）

- 估算：117 字 / 29.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_greek_slave_plaster_cast; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 接下来看这件《希腊奴隶》雕塑石膏模型，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以留意衣纹、轮廓与人物神态的层次。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

### 101. 陶罐（Colonoware 陶罐，Cooper River，2017.108.1.1）（`si_colonoware_pot_2017.108.1.1`）

- 估算：102 字 / 25.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#si_colonoware_pot_2017.108.1.1; assets/models/stage_g/README.md; assets/models/stage_g/README.md
- 核对：未出现馆藏编号或未经来源支持的细节；边界词已保留。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件库珀河陶罐，来自史密森尼学会开放获取三维数字化项目，陈列在开放许可特别展中。模型保留了器物的整体轮廓与表面纹理，可以观察器腹轮廓与表面肌理。本模型仅作教学示意、非文物实测，采用 CC0 公共领域许可。

## 任务池第 15 项开放许可候选（教学示意，8 件，编号 102–109）

> 任务池第 15 项 8 件开放许可候选模型（教学示意/同类器物，非宁波博物馆馆藏真品）；来源 Sketchfab，许可 CC BY 4.0 / CC BY-SA 4.0 / CC0 1.0；C07 改编模型以 CC BY-SA 4.0 同方式共享。

### 102. 龙泉窑青瓷碗（教学示意·同类青瓷）（`t15_c01_longquan_bowl`）

- 估算：136 字 / 34.0 秒；推测复原：否；事实来源：assets/models/extended_index.json#t15_c01_longquan_bowl; assets/models/task15/README.md; https://sketchfab.com/3d-models/bowl-e1a982d2903e426b9a2a337ca652fefd
- 核对：未出现馆藏编号或未经来源支持的细节；含「教学示意」「非文物实测」边界词与许可说明。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件龙泉窑青瓷碗来自瑞典世界文化博物馆的开放馆藏三维扫描，器身施灰绿色青釉，口沿可见金漆修补痕迹。它可作为越窑青瓷工艺的同类青瓷对照，帮助观察釉色、器形与修复痕迹。本模型为教学示意、非文物实测，非宁波博物馆馆藏真品；采用 CC BY 4.0 许可，需署名原作者与来源机构。

### 103. 史前陶罐（泰国，教学示意·同类器物）（`t15_c05_thai_jar`）

- 估算：118 字 / 29.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#t15_c05_thai_jar; assets/models/task15/README.md; https://sketchfab.com/3d-models/thai-jar-c-1000-bce-08f6ae0ff89a49d699de255b58b26b42
- 核对：未出现馆藏编号或未经来源支持的细节；含「教学示意」「非文物实测」边界词与许可说明。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件泰国史前陶罐约公元前一千年，现藏于美国明尼阿波利斯艺术博物馆。器表保留手工陶土的质感，适合与河姆渡早期陶器作跨区域的造型对照，观察敞口、鼓腹与底部比例。本模型为教学示意、非文物实测，非宁波博物馆馆藏真品；采用 CC0 公共领域许可。

### 104. 磨制石斧（绳文中期，教学示意·同类石器）（`t15_c07_stone_axe`）

- 估算：134 字 / 33.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#t15_c07_stone_axe; assets/models/task15/README.md; https://sketchfab.com/3d-models/stone-axe-e32ff470205a404abe8e40cfa53a5e46
- 核对：未出现馆藏编号或未经来源支持的细节；含「教学示意」「非文物实测」边界词与许可说明。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这把磨制石斧出自日本千叶县松户市子和清水遗址，属绳文时代中期，由松户市立博物馆开放扫描。可观察斧身磨制痕迹、刃部轮廓与绑缚位置，作为河姆渡石器的同类工具对照。本模型为教学示意、非文物实测，非宁波博物馆馆藏真品；采用 CC BY-SA 4.0 许可，改编后需同方式共享。

### 105. 中国古代帆船复原（教学示意）（`t15_c09_chinese_junk_ship`）

- 估算：134 字 / 33.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#t15_c09_chinese_junk_ship; assets/models/task15/README.md; https://sketchfab.com/3d-models/chinese-junk-ship-a331d56c34ff4d958763114dc8e7c275
- 核对：未出现馆藏编号或未经来源支持的细节；含「教学示意」「非文物实测」边界词与许可说明。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这是一艘中国古代帆船的数字复原示意模型，以南洋贸易与古代海路交流为背景。模型呈现船体、桅杆与帆装的基本关系，可用于明州港海上丝绸之路展区的航线与船型讲解。本模型为教学示意、非文物实测，并非考古出水文物或宁波博物馆馆藏真品；采用 CC BY 4.0 许可，需署名原作者。

### 106. 铜印「好」（平安时代，教学示意·同类印信）（`t15_c11_bronze_seal_hao`）

- 估算：133 字 / 33.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#t15_c11_bronze_seal_hao; assets/models/task15/README.md; https://sketchfab.com/3d-models/a9f58a777aa340d28d05736f2b670f2c
- 核对：未出现馆藏编号或未经来源支持的细节；含「教学示意」「非文物实测」边界词与许可说明。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这枚铜印出自日本福冈鸿胪馆遗址，印文为吉祥字“好”，由福冈市埋藏文化财中心发布。它可作为古代东亚港埠交流与印信制度的同类器物，配合明州港海丝展区观察印面、印钮与尺寸。本模型为教学示意、非文物实测，非宁波博物馆馆藏真品；采用 CC BY 4.0 许可，需署名发布机构。

### 107. 双层中式婚嫁礼篮（教学示意·同类民俗器物）（`t15_c13_wedding_basket`）

- 估算：139 字 / 34.8 秒；推测复原：否；事实来源：assets/models/extended_index.json#t15_c13_wedding_basket; assets/models/task15/README.md; https://sketchfab.com/3d-models/1-chinese-wedding-basket-2-tier-77cfbcdedb464431ae86f955dee8e9da
- 核对：未出现馆藏编号或未经来源支持的细节；含「教学示意」「非文物实测」边界词与许可说明。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这件双层中式婚嫁礼篮为竹编提篮结构，传统上用于男方送聘礼至女方家，体现婚嫁礼俗中的器物分工。模型呈现上下两层篮身、提梁与编织纹理，可与十里红妆展区的嫁妆器具对照。本模型为教学示意、非文物实测，非宁波博物馆馆藏真品；采用 CC BY 4.0 许可，替代原候选 C12 梳妆盒入库。

### 108. 「晋归义胡王」印（西晋，教学示意·同类文房印信）（`t15_c15_official_seal`）

- 估算：134 字 / 33.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#t15_c15_official_seal; assets/models/task15/README.md; https://sketchfab.com/3d-models/official-seal-with-five-characters-6bc08bd7ad1040ae91acdb90ecb87338
- 核对：未出现馆藏编号或未经来源支持的细节；含「教学示意」「非文物实测」边界词与许可说明。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这方「晋归义胡王」印为西晋鎏金铜印，骆驼形印钮，原件由香港中文大学文物馆收藏，三维模型由香港中文大学图书馆制作。可用于天一阁藏书文化与文房印信展区，观察印钮造型与五字印文布局。本模型为教学示意、非文物实测，非天一阁或宁波博物馆馆藏真品；采用 CC BY 4.0 许可。

### 109. 备前国分寺轩丸瓦（教学示意·同类建筑构件）（`t15_c18_round_eave_tile`）

- 估算：136 字 / 34.0 秒；推测复原：否；事实来源：assets/models/extended_index.json#t15_c18_round_eave_tile; assets/models/task15/README.md; https://sketchfab.com/3d-models/12611-acb19ef71a6c4dd8a6212c7af34858f6
- 核对：未出现馆藏编号或未经来源支持的细节；含「教学示意」「非文物实测」边界词与许可说明。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法；外文器型统一按中文意译朗读。

> 这枚轩丸瓦出自日本冈山县赤磐市备前国分寺遗址，由赤磐市教育委员会收藏。模型呈现瓦当的圆形轮廓与纹饰层次，可作为传统建筑屋檐瓦当的同类构件，与序厅瓦爿墙主题对照。本模型为教学示意、非文物实测，非宁波博物馆馆藏真品；采用 CC BY 4.0 许可，署名需保留创作者与收藏机构。

### 110. 春秋·莲鹤方壶（教学复原）（`lianhe_fanghu`）

- 估算：210 字 / 52.5 秒；推测复原：否；事实来源：assets/models/extended_index.json#lianhe_fanghu; assets/models/lianhe_fanghu/README.md
- 核对：2026 新作特别展教学复原模型；含「教学示意」「非文物实测」边界词；未出现馆藏编号或未经来源支持的细节。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法。

> 请看这件春秋莲鹤方壶。它一九二三年出土于河南新郑李家楼郑公大墓，原件现藏河南博物院，一般认为属春秋中期青铜礼器。壶盖双层莲瓣向外舒展，中央立一只展翅欲飞的仙鹤；器身两侧有龙形耳，腹部四角攀附飞龙，圈足下由伏兽承托，通体饰蟠螭纹等纹样，是青铜分铸与焊接工艺的代表作。本模型为教学示意复原，非文物实测，非馆藏扫描，细部依据公开图像资料估算。点击结构拆解，可依次观察仙鹤振翅、莲瓣绽放、双龙耳与腹龙外展，以及六道纹饰带的层次。

### 111. 唐·葡萄花鸟纹银香囊（教学复原）（`grape_silver_sachet`）

- 估算：197 字 / 49.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#grape_silver_sachet; assets/models/grape_silver_sachet/README.md
- 核对：2026 新作特别展教学复原模型；含「教学示意」「非文物实测」边界词；未出现馆藏编号或未经来源支持的细节。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法。

> 这件是唐代葡萄花鸟纹银香囊，原件藏于陕西历史博物馆，一九六三年出土于西安沙坡村。香囊直径约四点六厘米，银胎镂空，通体饰葡萄、花鸟纹样；上下两半球以铰链连接，另一侧以钩扣开合。囊内设同心机环和金香盂，无论怎样转动，金盂都能保持平衡，香料不易撒落，体现唐代高超的银器工艺与机械构思。本模型为教学示意复原，非文物实测，非馆藏扫描。拆解动画会呈现链饰升腾、十二瓣壳盛放，以及内外机环与金盂显露的全过程。

### 112. 战国·曾侯乙铜鉴缶 /“铜冰鉴”（教学复原）（`bronze_jianfou`）

- 估算：205 字 / 51.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#bronze_jianfou; assets/models/bronze_jianfou/README.md
- 核对：2026 新作特别展教学复原模型；含「教学示意」「非文物实测」边界词；未出现馆藏编号或未经来源支持的细节。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法。

> 请看战国曾侯乙铜鉴缶，也就是人们常说的铜冰鉴，一九七八年出土于湖北随州曾侯乙墓，原件藏于湖北省博物馆。它由外层方鉴和内层圆缶套合而成：鉴内可盛冰或水，缶内盛酒，利用冰水降温；鉴身有八条攀龙、四面接檐与兽足，缶盖四角设环钮，并配有一柄长勺。整套器物体现了战国青铜铸造、分铸组装与冷饮器具设计的精巧。本模型为教学示意复原，非文物实测，非馆藏扫描。拆解动画可看到方盖悬顶、缶身自鉴内升起、攀龙与接檐飞散以及铜勺斜掠。

### 113. 河姆渡文化骨耜（装柄复原示意）（`hemudu_bone_si`）

- 估算：205 字 / 51.2 秒；推测复原：否；事实来源：assets/models/extended_index.json#hemudu_bone_si; assets/models/hemudu_bone_si/README.md
- 核对：2026 新作特别展教学复原模型；含「教学示意」「非文物实测」边界词；未出现馆藏编号或未经来源支持的细节。
- 口播注意：语速平稳，按中文自然停顿；数字与年份用中文读法。

> 这件是河姆渡文化骨耜的装柄复原示意。骨耜以大型偶蹄类动物的肩胛骨修整而成，骨面可见浅槽与双孔，是河姆渡先民用于翻土耕作的重要农具。本模型参考宁波博物院、中国国家博物馆与余姚河姆渡遗址博物馆公开资料制作，在骨体外复原了木柄残段与十六圈藤条缠缚，帮助理解骨耜如何装柄固定。需说明的是，这是教学示意复刻，非文物实测，木柄与藤条缠缚属于装柄使用示意，并非原件实测数据。在结构拆解中，可以看到藤条上移与木柄前抽两个步骤。

## 自动校验

```powershell
D:\Program\Python\Python313\python.exe docs\validate_audio_scripts.py
D:\Program\Python\Python313\python.exe docs\validate_audio_index.py
```
