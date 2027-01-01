# 宁波博物馆多展厅：空间隔断与叙事提升方案

> **现行基线注（2027-01-01 R89 同步）**：当前项目为 **6 个常设厅 + 6 个动态厅**、主展 **38 件**（20 宁波 + 12 兽首 + 6 吉金礼器）+ 12 展板（`exhibits.json` v11）、扩展/特别展 **69 件**活跃（另归档 6 件）= **107 件可加载模型**、语音导览 **113 条**（38 主展 + 75 扩展/归档）。本文早期章节中“五个展厅/32 件/71 件”等为当时方案记录，现状以 [docs/README.md](../README.md) 与 [项目现状与后续完善清单](../planning/项目现状与后续完善清单.md) 为准；R80 已启用第六常设厅「吉金礼器厅」（`hall_bronze_ritual`）。
>
> 状态：2026-12-29 初版落地；**2026-12-30 第二十一轮空间扩展**——一层四厅扩为 4 条 11×51 m 纵厅，新增共享廊道与中轴出口，圆明园兽首厅迁至二层东厅，并新建二层连接桥直达既有楼梯平台；**2026-12-30 第二十七轮厅内叙事空间**——打破四厅“直廊到底”的单一布局，为每厅建立独立空间原型与廊道衔接牌（见 §9）；**2027-01-01 R79**——按用户要求移除二层连接桥 `UpperAccessBridge` 全段并恢复大楼梯平台东沿原 `LandingParapet`，二层回到既有半开放露台动线（见 §16）。运行效果与验证见 [unity-exhibits.md](unity-exhibits.md) §20、§23。

## 1. 目标

把原来并排敞开的五个展厅，整理成一条有入口、有章节、有终章的参观动线，并充分利用宁波博物馆模型的一、二层空间：

**南侧入口 → 四个主题厅之一 → 共享廊道 → 中轴大厅 → 二层楼梯与连接桥 → 圆明园兽首终章**

同时解决两个问题：

1. **空间没有边界且利用率低**：初版五厅挤在约 30×38 m 区域内，建筑一、二层大量空间闲置；扩展后展厅面积由约 1,128 ㎡ 提升到约 2,916 ㎡（不含共享廊道），四厅各 561 ㎡、兽首厅 532 ㎡。
2. **叙事没有章节**：五个厅各有主题，但缺少“为什么按这个顺序看”的问题牵引，观众容易变成随机逛展。

方案的核心是用**三道实体隔墙 + 南北门洞 + 门楣导视**，把四个主题厅变成半封闭纵厅；用每厅一个“本章问题”和一个“下一章”提示，把五厅串成“五条线索，读懂一座宁波城”。

## 2. 空间布局（2026-12-30 扩展版）

配置源：`backend/content/museum_partitions.json`（schema_version 2，Unity 生成器与后端校验共同读取）；展厅边界与入口见 `backend/content/exhibition_halls.json`，展品新坐标见 `backend/content/exhibits.json`。

| 项目 | 数值 / 位置 |
| --- | --- |
| 一层地面 / 隔墙高 / 墙厚 | `floor_y = -0.65`；墙高 4.4 m；墙厚 0.22 m |
| 门洞净高 / 南门宽 / 北门宽 | 3.1 m / 3.0 m / 3.0 m |
| 一层范围 | x [-22, 22]、z [-59, -0.8]，外围墙高 9.2 m |
| 南侧入口门洞（z=-59） | 4 个，净宽 3.0 m，中心对齐各厅 `entry.x`（-16.5 / -5.5 / 5.5 / 16.5） |
| 北侧通往廊道门洞（z=-8） | 4 个，净宽 3.0 m，中心同上 |
| 纵向隔墙 | x = -11 / 0 / 11 三道，z [-59, -8] |
| 一层四主题厅 | 青瓷 [-22,-11]、河姆渡 [-11,0]、青铜银器 [0,11]、竹刻 [11,22]；z [-59,-8]，各 11×51 m |
| 共享廊道 | x [-22,22] × z [-8,-0.8]；北端单开口中轴出口 x=-0.65、宽 3.4 m（`exit_title=中轴大厅 · 出口`） |
| 二层兽首厅 | x [8,22] × z [-58,-20]，地面 y=13.26，墙高 6.6 m，14×38 m；西墙门洞 z=-30、宽 2.8 m、净高 3.2 m |
| 二层连接桥 | x [-26.2,-4.0]、z [-9.0±1.4]，桥面顶 y=13.26，2.8 m 宽；连接既有大楼梯顶部平台（x -30..-26, z=-8）与既有二层中廊（x≈-4..10） |

规则与原因：

- 四个一层主题厅之间**不直接开侧门**；北端统一进入共享廊道，再由中轴出口穿既有建筑 z≈-0.1 墙体主开口（x=-0.65）进入北大厅。
- 换厅通过南侧入口、共享廊道或中轴大厅完成，保证每厅都有独立入口与出口；一层不再直接连到兽首厅，终章移到二层由中轴大堂楼梯上行。
- 既有建筑中部 z≈-0.1 为真实墙体，仅主开口 x=-0.65 与西侧开口 x≈-30.2；共享廊道中轴出口精确对齐主开口，避免新墙与旧墙错位。
- 二层既有东厅（地图区间 x≈7..23）连续净空；二层东侧 x[8,22] z[-58,-20] 作为兽首厅，入口设在西墙 z=-30，正对既有二层中廊与原门洞 x≈6.2。
- 既有二层结构中庭空洞使楼梯平台到中廊横向不连通，故新增 `UpperAccessBridge` 连接桥；同时仅隐藏平台东沿 `LandingParapet`（x=-25）并用桥口北侧短栏杆补齐，保留西沿栏杆。
- 旧 `V2_SecondFloor` 装饰无碰撞且会遮挡新二层展陈，`MuseumInteriorController` 与隔断生成器在运行时/编辑态将其隐藏（对象保留可恢复）。

## 3. 五厅叙事

叙事主线：**五条线索，读懂一座宁波城**。每个厅一个“本章问题”和出口“下一章”，配置在 `backend/content/exhibition_halls.json`，由 `backend/app/halls.py` 输出，Unity `HallDto / HallCatalog` 读取。

| 展厅 | 本章问题 | 叙事作用 | 出口提示 |
| --- | --- | --- | --- |
| 河姆渡·民俗厅 | 宁波人从哪里开始生活？ | 生活起点 | 下一章：沿共享廊道与中轴主厅上二层，看十二兽首的流失与回归 |
| 越窑青瓷厅 | 一捧土怎样变成一件青瓷？ | 技艺 | 同上 |
| 青铜银器厅 | 礼器与信仰怎样被铸造？ | 礼制与信仰 | 同上 |
| 明清竹刻厅 | 文人怎样在一截竹子上写心？ | 文人匠心 | 同上 |
| 圆明园兽首厅 | 国宝为什么流失，又怎样回归？ | 终章情感高潮（二层东厅） | 无 |

导览衔接：

- `HallCatalog.BuildReply` 与 `HallManager.GuidedIntro` 在切厅和步行进入展厅时，把“本章问题”追加到回复 / 提示中；`HallCatalog.Builtin` 兜底目录同步为新 bounds / entry / next_hint。
- 一层南门门楣挂“厅名 + 入口 + 本章问题”，北门门楣挂“下一章”；共享廊道北端中轴出口挂“中轴大厅 · 出口 / 沿主轴上二层 · 圆明园兽首厅”导视；二层西墙门楣挂“圆明园兽首厅 · 二层入口”。
- 出口文案统一指向“沿共享廊道与中轴主厅上二层，看十二兽首的流失与回归”，让观众带着问题走向终章。

## 4. 空间与视觉实现

- **生成器**：`UnityVR/Assets/Editor/MuseumHallPartitionBuilder.cs`，菜单 `Tools/宁波博物馆/⑨ 固化展厅隔断与门洞`，读取 `museum_partitions.json` 后生成并保存到 `SampleScene.unity`；扩展版生成报告为 33 段墙、10 个门洞（含中轴出口）、105 处文字、9.2 m 共享挑高屋顶、25 道木梁、34 片高窗、24 根壁柱、8 条天光条、15 条吊挂灯带、28 m 长天穹巨舟；第 27 轮再由 `MuseumHallPartitionBuilder.Narrative.cs`（`partial class`，主流程 7c 之后、天穹巨舟之前调用 `BuildInteriorNarrativeLayout`）新增 622 个厅内叙事节点（含新增文字 53 处、独立材质 16 个）。
- **二层兽首厅**：14×38 m 地面覆层无碰撞（沿用既有楼板碰撞），四周新建墙、踢脚、主题色腰带、屋顶、木梁、天光条与两列吊灯；地面加石材地砖分缝线；东西墙高窗使用蓝灰反光玻璃材质 `M_HallPartition_UpperGlass` 与深色窗框竖梃，避免成为整块米色/白色空白板。
- **不放进 `_Halls/Hall_<id>` 的原因**：`HallManager.BuildStage` 切厅时会显隐 `_Halls` 下的静态展厅节点；隔断挂进常驻 `_HallPartitions`，保证切厅墙体、廊道、二层厅外壳与连接桥始终存在。
- **材质复用**：隔墙沿用 `M_Int_WapanWall` / `M_Int_ConcreteBamboo` / `M_Int_Wood`；新增 `M_HallPartition_UpperFloor`、`M_HallPartition_UpperGrout`、`M_HallPartition_UpperGlass` 三个隔断材质并随仓库提交。
- **门框与门槛**：门框立柱放在洞口外侧，不缩窄净宽；门楣挂双行文字；门槛为主题色薄板，无碰撞。
- **旧地标 / 旧布景处理**：`V3_HallLandmark` 若激活则隐藏；生成器额外隐藏 `AtmosphereFill`、`V2_CentralAtrium`、`V2_SecondFloor` 与其余 `Zone_zone_*` 旧分区布景；`MuseumInteriorController` 在 `_suppressLegacyHallProps` 分支同样隐藏 `V2_SecondFloor`；二次构建时只隐藏 `GrandStair` 下 x=-25 的东沿 `LandingParapet`，保留 x=-31 西沿。

## 5. AI 切厅与寻路兼容

- `HallManager.FindHallAt(x,z,y)` 增加楼层过滤：`y>6` 视为二层，仅匹配 `entry.y>6` 的展厅；`ResolveStartHall`、`Update`、`PanoramaHUD` 均传入实际 `y`，避免二层兽首厅水平投影与一层青铜/竹刻厅重叠时误判。
- 四个一层厅 `entry` 为 z=-57.4 朝北，兽首厅 `entry=(10.2,13.27,-30)` 朝东（yaw=90）；`SwitchHall` / 语义切厅仍只做切换 `_Halls`、按目标厅过滤并加载展品、把玩家定位到目标 `entry` 三件事。
- 隔断的 BoxCollider 进入 `RuntimeAiManager` 网格 A* 障碍检测（`OverlapCapsuleNonAlloc`）；A* 路径从一、二层门洞与连接桥通过，不穿墙。
- 门楣导视牌和门槛无碰撞，不参与寻路阻挡；动态展厅位于独立分馆区域（x≥60），不受本次坐标扩展影响。
- 电子屏挂点同步新布局：三块立面屏挂南墙 z=-59.18、朝南（`screen_wall x=-11`、`screen_lobby x=0`、`screen_sync x=11`）；四厅侧墙屏由 `titleBoard` 位置加 3.6 m 运行时挂东墙；`HallSignage.wideHall` 阈值由 20 改为 13（一层 11 m 宽走窄厅侧墙牌、二层 14 m 宽走对称后置牌），编辑态固化静态厅时不创建 `ScreenManager`；`ScreenDisplay.Configure` 对非激活父级的屏幕延迟到 `OnEnable` 加载海报，消除切厅时 `StartCoroutine` 报错。

## 6. 验证记录（2026-12-30 扩展版）

- 后端：`pytest -q` **124 passed**；`test_halls.py` 校验新 outer_bounds / corridor / upper_hall 与各厅边界、`entry.y` 分层、32 件展品坐标落在所属厅 bounds 内且高度与地面一致；`/halls` 配置不再携带 schema 不允许的额外字段。
- Unity：编译 0 error；重建 `_HallPartitions` 与 `_Halls` 并保存场景；Play 加载 7 厅（5 默认 + 2 动态）成功、`IsReady=True`、无 Console Error；`FindHallAt(15,-30,0)=hall_bamboo`、`FindHallAt(15,-30,13.4)=hall_zodiac`。
- 一层四厅与兽首厅逐厅传送截图：四厅为 11×51 m 挑高纵厅，共享穹顶/木梁/天光条与天穹巨舟视觉连续；兽首厅为独立 14×38 m 二层展厅，地砖分缝、蓝灰高窗与窗框、吊灯、12 兽首都可正常显示；立面三屏与厅内电子屏回归正常（`screen_lobby=video_playing`，`screen_wall=poster`，`screen_port=poster`，`screen_reddowry` 在非当前厅保持非激活并延迟加载）。
- 实际行走测试（脚本化输入 + CharacterController）：从一层 `(-28,-0.63,-34)` 沿既有大楼梯上行至二层平台 `(-28,13.275,-9.6)`；再从平台 `(-28,13.3,-8.5)` 经新建连接桥 → 既有二层中廊 x≈4 → 南行至 z=-30 → 旧门洞/新西墙门进入兽首厅 `(10.5,13.279,-30)`，`HallManager.Current` 自动切换为 `hall_zodiac`；Console 0 Error。
- 历史基线（2026-12-29 初版）：pytest 104 passed；`_HallPartitions` 75 节点 / 39 Collider；3 道纵墙阻挡、8 个门洞可通行、A* 绕行序厅、门楣 8 块一致；`AiOfflineSelfCheck` PASS（155 checks）。

## 7. 取舍与后续可选项

- **不做侧门**：牺牲少量串厅便利，换来每厅完整叙事与入口仪式感；共享廊道已让四厅北侧互通，若后续觉得动线偏长，可在廊道加“快速前往”导览牌。
- **隔墙不随厅切换**：减少运行时重建成本，也避免墙体闪烁；代价是隔墙材质统一，不能每个厅单独换肤。
- **二层竖向动线**：目前上二层依赖既有大楼梯 + 新建连接桥（走廊→中轴大厅→西侧开口→西侧走道→楼梯底 z≈-34→上行平台→桥→中廊→兽首厅西门）；后续如需更快可增加电梯/直达楼梯或在一层廊道加二层导视牌。
- **旧布景隐藏而非删除**：`V3_HallLandmark`、`V2_SecondFloor` 等保留对象仅失活，后续可复用或重新定位。
- **一层北大厅**：z[25,64] 的既有北大厅仍保留作公共空间，未纳入常设展厅；若后续需要更大特别展/临展区可再评估。

## 8. 与动态展厅的关系（2026-12-29，2026-12-30 复核）

- 本方案的隔墙、门洞、门楣、二层兽首厅外壳、连接桥与 `_HallPartitions`（324 节点 / 55 Collider）只服务**默认 5 个常设厅**，保存在 `SampleScene.unity`，不随后台动态厅改动。
- 后台自由组合生成的**动态展厅**（`/dynamic-halls`）不插入默认五厅的门洞体系，而是在独立分馆区域（`OriginBaseX=60 / OriginBaseZ=-40 / OriginSpacingX=14`）由 `DynamicHallBuilder` 为每厅生成地面、四面墙、梁架、灯光、名牌与故事牌；新增/删除动态厅不会改变默认厅隔断、寻路障碍或 `_Halls` 静态节点。
- 两套体系共用统一展厅目录与 `switch_hall`、按厅加载展品、厅内故事牌与 AI 切厅播报；区别是默认厅有门洞动线与“本章问题/下一章”叙事收束，动态厅按后台配置主题、故事与展品顺序独立成厅，上限 8 厅、每厅 12 件。
- 若未来要让动态厅复用隔断模板（例如给动态厅也开南/北门洞），需要把 `museum_partitions.json` 参数化到每厅配置，并同步 `DynamicHallBuilder` 与寻路障碍；当前不做，列入完善清单 P2。

## 9. 厅内叙事空间原型（2026-12-30 第二十七轮）

针对“四厅都是直廊、一眼望到底、缺少故事转折”的问题，在不改动 `museum_partitions.json` 边界、不动既有展品坐标与隔断外壳的前提下，按各厅主题在既有 11×51 m / 14×38 m 纵厅内部置入**不封死视线与通行的空间节点**；全部挂在常驻 `_HallPartitions`，可随场景保存、随构建器重复生成。实现位于 `UnityVR/Assets/Editor/MuseumHallPartitionBuilder.Narrative.cs`，由 `MuseumHallPartitionBuilder.BuildPartitions()` 的 7d 步骤调用，构建报告追加「厅内叙事空间（第27轮）」摘要。

| 展厅 | 空间原型 | 具体构成与动线 | 叙事作用 |
| --- | --- | --- | --- |
| 河姆渡·民俗厅 | 干栏门楼 + 曲巷屏（错位折线） | 入口 z=-55.8 双柱木门楼悬匾「干栏人家」；曲巷屏 A z=-37.8 自西墙伸至 x=-2.35，屏 B z=-24.3 自 x=-8.55 伸至东墙，南北双面竖向木格栅 + 叙事牌；通道先在屏 A 东侧（≈2.2 m）绕过，再折到屏 B 西侧（≈2.3 m） | 由“架木为巢”的门楼进入，穿过曲巷才见千工床/万工轿，模拟聚落巷道“转折—豁然”的日常节奏 |
| 越窑青瓷厅 | 龙窑拱券甬道（四道错位拱门） | z=-53.6 / -45.6 / -36.8 / -28.0 四道横跨全厅的砖砌拱券墙，中心偏移 0 / +0.8 / -0.9 / +0.5 m（错位形成之字绕行）；净洞宽 3.2 m、起拱高 1.9 m；砖墩带碰撞、石基座、主题腰线与窑火发光槽；楔形拱砖 + 竖片填拱肩；四墩挂牌「壹 入窑 / 贰 窑火 / 叁 出窑 / 肆 秘色」 | 把参观变成“走进窑膛”的连续拱洞序列，一道拱门对应一个烧成阶段，强化技艺过程的纵深与温度感 |
| 青铜银器厅 | 两进门阙 + 中央礼制方亭 | 入口 z=-54.0 牌坊「第一进·青铜礼器」、出口 z=-24.7 牌坊「第二进·南宋银作」（双柱 + 雀替 + 双主梁 + 金线 + 悬匾 + 吊灯）；厅心 (5.5,-38.0) 四柱方亭（半跨 1.7 m）带井字内梁、吊灯、南北双面匾「礼器·银作」与地面十字嵌线/方框（无碰撞） | 以门阙分“礼器 / 银作”两进，中段方亭形成停留与环视中心，把四件左右对称的展品组织成“入阙—登亭—再入阙”的仪式轴线 |
| 明清竹刻厅 | 月洞门 ×2 + 竹影屏（双屏错位） | 入口 z=-52.4 粉墙月洞门「月洞门·竹影入境」、出口 z=-24.3「月洞门·竹风送客」：墙高 3.6 m、洞心高 1.35 m、净半径 1.28 m、外环 1.55 m，24 段旋转圆环+不可见碰撞形成真实圆洞；竹影屏 W z=-40.0（西墙→x=15.2）、E z=-34.2（x=17.8→东墙），双排交错竹竿 + 竹节环 + 裙板 + 叙事牌「疏影横斜 / 竹刻春秋」 | 月洞门框景“入园”，两片竹影屏错开中央视线，参观者在竹影之间折行看竹刻，呼应文人园林“移步换景、含蓄内敛”的审美 |
| 圆明园兽首厅（二层） | 海晏堂殿门 + 十二时辰盘 | 南端 z=-54.2 朱红殿门（双柱高 4.2 m + 金柱帽 + 双梁 + 檐板 + 两盏宫灯 + 北向悬匾「海晏堂·十二时辰」）；厅心 (15.4,-39.2) 石/金双环十二时辰盘（外径 2.25 m、内盘 1.22 m、24 刻度、12 地支平铺文字）+ 中心石座与 -24° 斜置铜晷针（带碰撞） | 殿门作为终章“仪式背景”，时辰盘呼应十二兽首与海晏堂报时水法，把原本沿墙两列直立的兽首组织成可绕行观看的“时刻”中心 |
| 共享廊道 | 三块叙事衔接牌 | 北墙朝廊道面 z=northZ+thickness/2+0.035，x=-11 / 0 / 11 三块 3.15×1.30 m 牌，朝南（yaw=180），铜色强调饰条，标题「从窑火到聚落 / 从日常到礼制 / 从金银到竹木」 | 观众从任一层展厅回到廊道时，用一句话把两厅的叙事逻辑接上，鼓励继续看下一厅而不是直接离场 |

碰撞与避让规则：所有新增主结构（门楼柱/曲巷屏背板/拱券砖墩/牌坊柱/方亭柱/月洞门环/竹影屏/殿门柱/时盘中心座）均带 BoxCollider 并已接入 `RuntimeAiManager` 的 A* 障碍检测；纯装饰件（梁、枋、格栅条、拱砖、刻度、文字牌面）均无碰撞，避免绊住玩家。四厅新隔断世界高度 ≤ 4.0 m（自 `floor_y` 起），避开约 4.53 m 的既有顶部灯带与 9.2 m 挑高屋顶。实测净宽：曲巷屏 A 东侧 2.24 m、屏 B 西侧 2.34 m、月洞门洞 2.4 m、龙窑拱洞 3.2 m、兽首厅时盘可绕行；Play 截图确认与既有展品/基座/长椅/包柱无穿插。材质新增 16 个 `M_HallPartition_*`（存 `Assets/Materials/Halls/Partitions/`），采用深木、青砖、古铜、朱红、宫金、灰白粉墙、竹绿、石/金晷盘的低饱和配色，避免在现有强光下过曝。

实拍（2026-12-30，Unity 编辑器 Play 1280×720，PNG 走 LFS）：

| 青瓷·四道龙窑拱券（入口总览） | 河姆渡·干栏门楼（入口） | 河姆渡·曲巷屏与展品 |
| --- | --- | --- |
| ![青瓷龙窑拱券](../images/hall-story-20261230-celadon-overview.png) | ![河姆渡门楼](../images/hall-story-20261230-hemudu-gate.png) | ![河姆渡曲巷](../images/hall-story-20261230-hemudu-mid.png) |
| **青铜·礼制方亭与两进门阙** | **竹刻·入口月洞门** | **竹刻·竹影屏** |
| ![青铜方亭](../images/hall-story-20261230-bronze-pavilion.png) | ![竹刻月洞门](../images/hall-story-20261230-bamboo-moongate.png) | ![竹刻竹影屏](../images/hall-story-20261230-bamboo-screens.png) |
| **兽首厅·纵深与海晏堂殿门** | **兽首厅·时盘与十二兽首** | **共享廊道·叙事衔接牌** |
| ![兽首厅总览](../images/hall-story-20261230-zodiac-overview.png) | ![兽首厅全景](../images/hall-story-20261230-zodiac-full.png) | ![廊道衔接牌](../images/hall-story-20261230-corridor-links.png) |

验证（第 27 轮）：`BuildPartitions` 报告「墙体 33 段，门洞 10 个，文字 105 处；河姆渡·曲巷=96件 / 青瓷·龙窑拱券=172件 / 青铜银器·门阙方亭=80件 / 竹刻·月洞竹影=210件 / 兽首·时辰盘殿门=61件 / 廊道衔接牌=3块；新增文字=53处；场景已保存=True」；Unity 编译 0 error；Play 逐厅传送与 360° 截图确认；`probe_obstacles` 验证曲巷东/西通道 2.24/2.34 m、月洞门洞 2.4 m、龙窑入口拱洞 3.2 m 均连通；新结构未改动任何展品坐标、后端配置与寻路逻辑。

## 10. 周边过渡空间室内化（2026-12-30 第二十八轮）

针对第二轮全局走查中“北大厅是毛坯大厅、共享廊道只做了衔接牌、特别展北端是空旷通道、二层到达平台/连接桥/中廊仍是旧白墙和露天结构”的过渡空间断层，本轮在不改五厅边界、不动既有展品与动态厅/后端逻辑的前提下，将各展厅之间的过渡空间统一为**暖木+深色衬墙+金色收边+柔光灯带**的室内展陈环境。实现位于 `UnityVR/Assets/Editor/MuseumHallPartitionBuilder.Surroundings.cs`，由 `MuseumHallPartitionBuilder.BuildPartitions()` 的 7e 步骤调用，构建报告追加「周边过渡空间室内化（第28轮）」摘要，并保持 `_HallPartitions` 常驻静态可重复生成。

| 过渡空间 | 范围 / 位置 | 本轮构成 | 解决的问题 |
| --- | --- | --- | --- |
| 北大厅 | x[-35,23.7] z[-0.82,23.85]，地面 y=0 | 顶部梁架式吊顶 + 3 道缓光吊挂灯带；东/西/南三面软木/深色衬墙与壁柱；高台顶面换成深色石面并加 1.5 m 石缝分格线、木质前立面、深色踢脚、金线与 15 根竖向木格栅；东墙 5 块厅牌、南墙西侧 1 块指引牌、高台两侧 2 块主题大牌；新增 11 盏无阴影暖点光 | 原北大厅裸露旧砖混墙/灰混凝土高台/过曝白顶，缺少入口大厅的接待感与导览信息 |
| 共享廊道端景 | z[-8,-0.8]，西端 x=-20、东端 x=20 | 两端非门洞砖墙段各挂 1 块 2.4×1.35 m 端景牌（「特别展区·大楼梯」「明清竹刻厅」），朝南正对廊道；与既有北墙五厅总览牌配合 | 原端墙空白/旧竖柱遮挡，参观者走到廊道尽头不知道往哪转 |
| 特别展北端屏风 | z=-8.12 一带，x[-39.65,-31.15] / x[-25.05,-22.15] | A/B 两片深色主题屏风 + 竖向木格栅与金属收边，中间保留约 6.1 m 主通道；屏 A 前挂「特别展区 · 早期机械与课程器物」指路牌 | 原特别展北端只有裸露旧中庭木屋顶与蓝幕，展区入口缺少仪式感，补屏风后主通道与视线仍通畅 |
| 二层到达平台 | 大楼梯平台 x[-30.84,-25.05] z[-10.68,-7.28]，y≈13.26 | 木地板补面 + 南北两条金线覆盖原过曝白石地面；「ARRIVAL · 到达平台 / 大楼梯 · 二层起点」牌移至旧门框东侧墙面 (-24.25, f2+1.8, -7.26) 朝南可见 | 原到达平台牌被旧门框遮挡、地面过曝像白模，观众上到二层缺少到达提示 |
| 二层连接桥 | 平台至中廊 x[-25.05,-4.2] z[-10.68,-7.2] | 吊顶 3 段 + 梁架 + 两条柔光带状灯；木地板补面覆盖桥面并加南北金线；桥口西侧不再放壁柱，通道贯通 | 原连接桥是白墙方盒且桥口有巨大木柱挡路，桥面材质与两侧不统一 |
| 二层中廊 | x[-4.2,8] z[-31.95,-7.12]，y≈13.26 | 吊顶梁架 + 灯带；西墙保留原段并新增 4 段阶梯式带碰撞衬墙（沿 x=-3.95→-1.35 收进，逐段踢脚/木腰线/金线）；东墙延长至 z=-28.55 避开兽首厅门洞；木地板延长覆盖北段；南/北/西 3 块导览牌重定位到新衬墙面上 | 原中廊西侧是残余旧白石墙/木结构斜插穿模，走道时宽时窄且露白；衬墙收进后与兽首厅西墙门洞顺接 |
| 旧壳体隐藏（R44 已取消并恢复显示） | 隐藏 5 个旧建筑网格节点：`3d66-PolyMeshObject-23572205-017`、`3d66-Editable_Poly-23572205-006`、`3d66-Editable_Poly-23572205-024`、`3d66-PolyMeshObject-23572205-016`、`3d66-Editable_Poly-23572205-011` | 在 builder 中新增 `legacyGhostShellNames` 列表逐个 `SetActive(false)`，不改其它旧建筑网格、不改 LFS 资产源文件；经大厅/四厅/兽首厅/特别展多视角确认隐藏后无破洞 | 旧建筑外壳残留白板/斜墙/白石碎片穿插在二层中廊、平台和连接桥口，靠新建衬墙无法完全遮住；R44 按用户要求改为恢复显示，见 §14 |

碰撞与照明规则：新建二层中廊 4 段阶梯衬墙带 BoxCollider（共 15 段带碰撞衬墙计入报告），其余装饰梁、格栅、金线、牌面、灯带均无碰撞；新增无阴影暖点光 11 盏（避开阴影开销），灯带使用低发光材质 `M_HallPartition_LobbyStripWarm` 避免过曝；新材质 7 个 `M_HallPartition_{LobbyPanel,LobbyFloor,RampStone,LobbyGoldTrim,UpperCorridorPanel,LobbyGrout,LobbyStripWarm}.mat` 存 `Assets/Materials/Halls/Partitions/`。本轮未改动任何展品坐标、五厅隔断、动态厅、后端配置与寻路 A* 逻辑。

实拍（2026-12-30，Unity 编辑器 Play 1280×720，PNG 走 LFS）：

| 北大厅·高台木饰面/金线格栅/柔光灯带 | 北大厅·南望高台与出口 | 共享廊道·五厅总览牌 |
| --- | --- | --- |
| ![北大厅高台](../images/layout-r28-20261230-lobby-north.png) | ![北大厅南望](../images/layout-r28-20261230-lobby-south.png) | ![廊道总览牌](../images/layout-r28-20261230-corridor-overview.png) |
| **共享廊道·西端端景牌（正拍）** | **特别展北端·屏风 A 与指路牌** | **二层到达平台·新牌与木地板** |
| ![廊道西端牌](../images/layout-r28-20261230-corridor-west-end.png) | ![特别展屏风](../images/layout-r28-20261230-special-screen.png) | ![二层到达平台](../images/layout-r28-20261230-upper-platform.png) |
| **二层连接桥·吊顶/灯带/木地板** | **二层中廊·向南（无白石碎片）** | **二层中廊·向北（干净衬墙）** |
| ![二层连接桥](../images/layout-r28-20261230-upper-bridge.png) | ![中廊向南](../images/layout-r28-20261230-upper-corridor-south.png) | ![中廊向北](../images/layout-r28-20261230-upper-corridor-north.png) |
| **二层中廊·西墙导览牌（正对）** | **二层中廊西望·连接桥通道贯通** | |
| ![中廊西墙牌](../images/layout-r28-20261230-upper-corridor-west.png) | ![桥口贯通](../images/layout-r28-20261230-upper-bridge-mouth.png) | |

验证（第 28 轮）：`BuildPartitions` 报告「墙体 33 段，门洞 10 个，文字 156 处；周边过渡空间室内化（第28轮）：北大厅吊顶/梁架/灯带/三面衬墙+导览牌(2大牌+5厅牌+1西牌)、高台顶面 1 处、坡道换材 0 段；二层吊顶3段/衬墙10段/木地板+灯带/6牌；新增子节点 215，新增文字 51 处，新增无阴影点光 11 盏，新增带碰撞衬墙 15 段；旧中庭白色壳体隐藏=5；场景已保存=True」；Unity 编译 0 error，Play 全流程 `console_clear` 后保持 `(empty)`；15 张 v4 截图逐张确认北大厅高台/南望/廊道总览/端景牌/特别展屏风/到达平台/连接桥/中廊南北西与桥口均无白石碎片、无旧木柱遮挡，Console 无错误。

已知边界：特别展通道内大青瓷执壶等瓷器（16/28 轮遗留，x≈-31,z≈-28）离中轴偏近，本轮未调整；特别展屏风间向北仍可见旧中庭木屋顶与蓝幕（不在本轮范围）；北大厅地面高台前中央保留原旧灰色坡道梯形，未拆除旧几何；静态厅性能（P1-G）与 PICO Neo3 真机/APK 按用户要求继续跳过，后续再处理。
## 11. 特别展门厅上部收口与大楼梯底面换材（2026-12-30 第二十九轮）

针对第 28 轮遗留的“特别展屏风仅 5.2 m 高、上方露旧中庭木屋架/蓝幕；大楼梯底面与栏板仍为米色旧结构，从门厅或展区仰视像巨大米色楔形”问题，本轮继续在 `MuseumHallPartitionBuilder.Surroundings.cs` 的特别展门厅段落做局部收口，不改展品、动线、五厅隔断、动态厅与后端逻辑。

| 项目 | 实现 | 作用 |
| --- | --- | --- |
| 门厅背墙 | 在屏风背后 z=-7.86、y=4.55~13.55 补 17.5 m 宽 `Surround_Special_Portal_Header`（顶高接二层楼板/屋面下沿），配 `Portal_Cornice` / `CorniceGold` / 南北 `BaseGoldN/S`；门洞上方维持 4.55 m 净空不缩门洞 | 遮住从门厅南北两侧仰视时露出的旧中庭木屋架、木构与蓝幕，保留主门洞通透 |
| 南北立面与题字 | 南北两侧各 19 根竖向深木格栅 `Portal_SlatN/S_i`；`AddSpecialPortalPlaque` 在南北立面各挂 8.8×1.75 m「特别展区」题字牌（副标题分别标注开放许可特展 A–D 区 / 开放许可特展） | 门厅两侧都有主题识别，南北进入均能看见完整标题 |
| 北侧来向导视 | 屏风 A 北面新增 `Surround_Special_ScreenA_EntrySign`（5.4×2.0 m，WAYFINDING · 特别展入口 / A–D 区 · 开放许可特展，正文说明由门洞进入左右绕行及大楼梯上二层兽首厅）；屏风 B 北面新增 `Surround_Special_ScreenB_EntrySign`（2.5×1.7 m，入口 · 由此进入）；原南侧 `ScreenA_Sign` / `ScreenB_Sign` 保留 | 解决从北大厅西侧通道来向只能看到屏风背板、缺少入口指引的问题 |
| 大楼梯底面与栏板换材 | 遍历当前场景活动 Renderer：`Soffit` 共用材质替换为新增 `M_HallPartition_SpecialSoffit`（深木 0.20,0.16,0.13），两侧 `StairParapet` 替换为 `M_HallPartition_SpecialWall`；本轮换材计数 Soffit=1 / StairParapet=2 | 消除旧米色楔形观感，从门厅与两侧展区看大楼梯底面成为深木天花背景 |
| 斜面灯带与横肋 | 沿楼梯底面斜度（k≈0.64056，倾角约 -32.64°）新增 3 条 `Surround_Special_SoffitStrip_i` 柔光灯带（x=-29.7/-28.0/-26.3，长 16.2 m）与 7 条 `Surround_Special_SoffitRib_i` 深木横肋（z=-24.5…-12.5 每 2 m） | 给楼梯底面增加方向引导与层次，避免大面积深色板单调 |
| 眼高异常修复 | 前置修复见维护记录「第一人称眼高异常」：`SampleScene.unity` 的 `PlayerCamera` 局部位置归零、`CameraPivot` 俯仰归零，`FirstPersonController.Awake` 兜底归零相机子节点局部偏移；Play 实测 `eyeRel=1.600`、`camLocal=(0,0,0)` | 修复此前 `PlayerCamera.localPosition.y=-0.9663` 导致的实际眼高约 0.63 m、贴近展台需仰视 |

新增材质 2 个：`Assets/Materials/Halls/Partitions/M_HallPartition_SpecialSlat.mat`、`M_HallPartition_SpecialSoffit.mat`（含 `.meta`）。构建报告第 29 轮摘要：`文本 164 处；特别展门厅背墙(南北题字+格栅 38 根)、入口导视 2 块、楼梯底面/栏板换材 1/2、斜面灯带 3/横肋 7；新增子节点 272，新增文字 59 处；旧中庭白色壳体隐藏=5；场景已保存=True`。

实拍（2026-12-30，Unity 编辑器 Play 1280×720，PNG 走 LFS）：

| 北侧屏风 A 入口导视 | 北侧门洞·题字与收口 | 特别展内部·南北题字与背墙收口 |
| --- | --- | --- |
| ![北侧入口导视](../images/layout-r29-20261230-north-entry.png) | ![北侧门洞](../images/layout-r29-20261230-north-portal.png) | ![特别展内部题字](../images/layout-r29-20261230-inside-portal.png) |
| **大楼梯底面深木+灯带+横肋** | **西侧展区望大楼梯侧** | **东侧展区望大楼梯侧** |
| ![楼梯底面](../images/layout-r29-20261230-understair.png) | ![西侧展区](../images/layout-r29-20261230-west-aisle.png) | ![东侧展区](../images/layout-r29-20261230-east-aisle.png) |
| **正常眼高 1.6 m 看万工轿** | | |
| ![眼高实测](../images/layout-r29-20261230-eyeheight-sedan.png) | | |

验证（第 29 轮）：Unity 编译 0 error；`BuildPartitions` 保存场景成功，Unity 编辑器 Play 实测 `eyeRel=1.600`、`camLocal=(0,0,0)`；Play 内截图确认北侧入口导视可读、南北「特别展区」题字完整、背墙到 13.55 m 后室内正常视角不再从门厅上方看到旧中庭木屋架；大楼梯 `Soffit` 已为深木材质、斜面 3 灯带+7 横肋可见，东西两侧展区望向大楼梯不再出现米色楔形；Console 剔除 MCP 自身 WebSocket 断连提示后无本轮功能错误；后端未改；`pytest -q --ignore=backend/tests/test_screens.py` 120 passed（另 `backend/tests/test_screens.py` 有与本轮无关的本地未提交重复块缩进错误，未改动）。

边界：旧橙色中庭屋面仅在特别展内部贴近东/西侧墙外、越过侧墙高点时仍作为场景外屋顶背景可见，门厅正上方已由背墙遮蔽；东侧展区净宽较窄，保留原布局不挪展柜；静态厅性能（P1-G）、PICO Neo3 真机/APK 按用户要求继续跳过；万工轿两个模型区分与 Blender 精修由另一对话负责，本轮未触碰。

## 12. 中轴大厅（北侧大厅）恢复原始大框架（2026-12-30 第三十三轮）

- **用户确认**：宁波博物馆这一块（共享廊道中轴出口以北的北侧大厅 / 中轴大厅）原本就是空的通高大框架，最早导入的 `宁波博物馆` 模型即原始大框架；第 28 轮新增的吊顶/梁架/三面衬墙/高台面层/导览牌把它填成了小房间，需要恢复原貌。
- **修改**：`UnityVR/Assets/Editor/MuseumHallPartitionBuilder.Surroundings.cs` 删除 A) 北侧大厅的全部 R28 新增物（`Surround_Lobby_Ceiling/BeamX/BeamZ/Strip/Wall/Skirt/Waist/Cornice/Pilaster/DeckTop/DeckTrim/DeckSeam/DeckFascia/Light/Plaque/HallGuide/WestGuide` 等），仅保留原建筑 `宁波博物馆` 大框架；将 `Ramp_Terrace_*` 坡道材质从 `M_HallPartition_RampStone` 还原为原始 `M_TourTravertine`（guid `06566eede2655544bbddff3dfacbac94`）；保留 B) 共享廊道端景、C) 特别展北端屏风、D) 二层平台/连接桥/中廊的 R28 室内化，不动展品、寻路 A*、门洞隔断与既有高台/坡道几何。
- **重建验证**：`BuildPartitions()` 保存场景后 `SampleScene.unity` 中 `Surround_Lobby_*` 节点数为 **0**；Play 走廊中轴出口内望可见原始 `宁波博物馆` 通高木格栅屋顶、蓝色立面与砖墙大框架，北侧大厅内部恢复原始大空间；Console 仅 MCP 自身 WebSocket 断连基建错误，无本轮功能错误；已退出 Play、未保存测试时玩家位置。
- **截图**：`docs/images/layout-r33-20261230-central-lobby-doorway.png`（走廊中轴出口望向原始大框架）、`docs/images/layout-r33-20261230-central-lobby-frame.png`（大厅内部看原始通高屋顶与砖墙）。
- **边界**：R28 的 `M_HallPartition_LobbyPanel/LobbyFloor/RampStone` 等材质资产仍保留但北大厅不再使用；北大厅不再有 R28 的 6 盏暖点光与导览牌，照明回到原始场景灯光；`NB9Sans.ttf`/静态厅性能/PICO Neo3 真机/万工轿 Blender 仍沿用既有边界。

## 13. 恢复室外连通：西侧蓝门/露台、二层半开放与二楼顶通路（2026-12-30 第三十四轮）

- **用户反馈**：原来这里有门被墙封住；特别展西侧本来能去另外半个博物馆/馆外露台；二楼弯弯绕绕原本可上楼顶；这类连着室外的场景不要搭建成室内。根因是第 25 轮在西侧特别展加 40m×11m `Special_Facade_Wall` 并隐藏 `Frame_Blue_WestSouth/Door_Blue_WestSouth/Ramp_DoorBlue_WestSouth_Inside/Platform.../Threshold.../Terrace_WestSouth*` 共 9 个原始构件；第 28 轮又在二层平台/连接桥/中廊加了吊顶、梁架、灯带、10 段带碰撞衬墙、木地板、点光与导览牌，把原本半开放、可上楼顶的二层包成室内走廊。
- **修改**：`MuseumHallPartitionBuilder.cs` 删除 7c 西侧特别展区主题立面（`Special_Facade_*` 全部墙体/导览板/立柱），并把 `legacyWestPortalNames` 的 9 个原始蓝门/缓坡/门槛平台/露台及栏板重新 `SetActive(true)`；`MuseumHallPartitionBuilder.Surroundings.cs` 删除 D) 二层全部 R28 新增物（`Surround_Upper_*` 吊顶/梁架/灯带/10 段带碰撞衬墙/木地板覆层/点光/6 牌），A 北大厅与 B/C/C2 其它既有处理不变。
- **重建验证**：`BuildPartitions()` 保存 `SampleScene.unity` 后 `Surround_Upper_*` 计数 0、`Special_Facade_*` 计数 0，`Frame_Blue_WestSouth/Door_Blue_WestSouth/Terrace_WestSouth` 等恢复 `active=True`；Play 实测西侧 `Door_Blue_WestSouth` 显示「按 E 开门」且 `DoorController state=Closed active=True`，四扇蓝门 `Door_Blue_East/North/WestSouth/WestNorth` 均 active；二层到达平台向东可见露天蓝色天空、连接桥通透栏杆与原始建筑外墙，不再有 R28 室内吊顶/衬墙/导览牌；Console 仅 MCP 自身 WebSocket 连断基建错误，无本轮功能错误；测试结束退出 Play。
- **截图**：`docs/images/layout-r34-20261230-west-door-restored.png`（西侧蓝门恢复，提示按 E 开门）、`docs/images/layout-r34-20261230-upper-open-air.png`（二层平台向东恢复半开放/露天视线与连接桥）。
- **边界**：二层 `UpperAccessBridge`、兽首厅外壳与 `_HallPartitions` 其它一层隔断/特别展屏风保留；`V2_SecondFloor` 仍按既有策略隐藏；原 5 件旧建筑外壳在 R44 修复中已恢复显示（见 §14）；原模型二层部分白色外墙/屋顶仍有原始白模/过曝观感，后续如需统一材质另开一轮；PICO Neo3 真机/APK 与万工轿/Blender 仍跳过。

## 14. 原始建筑外壳补回修复（2026-12-30，R43 后）

- **用户反馈**：之前移除新增物时把好多宁波博物馆本来的模型也删掉了，要求根据 `原始的模型/` 补回，并注意截图核对。经核对 `原始的模型/nbbwg_带贴图.blend`：原始模型共 135 个对象（127 mesh + 8 empty，唯一材质/几何完整），而当前场景 `宁波博物馆` 根节点下 136 个 Transform 全部存在，但 5 个原始网格节点自第 28 轮 `8ce4d62` 起被 `SetActive(false)` 隐藏，R33/R34 移除 R28 新增物时未恢复；另外 2 个 `EmptyWall` 为 0 顶点空网格（自初次导入即禁用，非丢失）。未发现对象被删除或 prefab override 丢失。
- **修改**：`UnityVR/Assets/Editor/MuseumHallPartitionBuilder.cs` 将 `legacyGhostShellNames` 隐藏段改为 `legacyShellNames` 恢复段（`SetActive(true)`，幂等），构建报告由「旧中庭白色壳体隐藏=5」改为「原始建筑外壳恢复显示=N」；`UnityVR/Assets/Scenes/SampleScene.unity` 仅将 5 个 `m_IsActive` override 从 0 改 1（另存场景未重排其余 YAML）。涉及 5 个原始对象：`3d66-Editable_Poly-23572205-006`、`011`、`024`、`3d66-PolyMeshObject-23572205-016`、`017`；保留全部原始 `_Cut` 门洞网格与原始碰撞，不删除/不改动任何其它对象。
- **Play 实测**：`宁波博物馆` 根下 active=136/136；5 个恢复节点 active=True；`first-person` 脚本行走实测中轴出口→北大厅 `z=-2.5→12.5`（grounded）、二层到达平台→连接桥 `x=-27→-1.7`（grounded）、北大厅 `x=-1→-21`（grounded）、西侧蓝门通道 `x=-37→-39.9`（grounded）均可走通；西侧蓝门仍显示「按 E 开门」；Console error 0；退出 Play 后场景只保留 5 个 `m_IsActive` 改动。**截图（前后对照）**：`docs/images/restore-r44-20261230-before-north.png` / `restore-r44-20261230-after-north.png`（中轴出口向北）、`restore-r44-20261230-before-upper.png` / `restore-r44-20261230-after-upper.png`（二层到达平台向东）、`restore-r44-20261230-after-west-door.png`（西侧蓝门）、`restore-r44-20261230-after-bridge-mid.png`（连接桥中段）。
- **边界**：原始外壳恢复后北大厅/二层视野回到 `nbbwg_带贴图.blend` 原始建筑灰空间（原始外墙/屋顶大面盖回），此为按原始模型补回的预期结果；此前 R42 白模压曝仅针对 2 个匹配白模，不改原始外壳材质；PICO 真机与 Blender 万工轿仍跳过。

## 15. 一楼展厅不封顶（2026-12-30，用户要求）

- **需求**：一楼展厅不要封顶，展现宁波博物馆广阔的原始高空间。
- **实现**：`MuseumHallPartitionBuilder.cs` 新增 `const bool BuildFirstFloorCeiling = false`，将一层四纵厅/共享廊道的 `SkyRoof`（9.2m 屋顶板）、`SkyBeam_Cross/Long`、`SkyStrip`、`Clerestory_*`、`UpperPilaster_*`、`UpperBand_West/East/North/South`、一层四厅 `PendantLight/PendantRod` 与 `CorridorLight_*` 生成逻辑全部包入开关；默认关闭，未来重建 `_HallPartitions` 不再生成低矮封顶。二层圆明园兽首厅的 `UpperSkyRoof`/`UpperBeam`/吊灯保持不变。
- **场景**：`SampleScene.unity` 中 `_HallPartitions` 下 105 个既有低顶/梁架/高窗/灯带节点置为 `inactive`（1 个 SkyRoof + 18 SkyBeam + 5 SkyStrip + 26 Clerestory + 24 UpperPilaster + 4 UpperBand + 8 PendantLight（含杆共 24 个 Pendant 节点） + 3 CorridorLight；总匹配 105 个）；未删除任何节点、未改原建筑外壳、墙体、门洞、地面、展品、碰撞或 2F 结构；`SkyBoat` 悬吊巨舟保留。
- **验证**：Roslyn csc exit 0；清 Console 后 Play `offRoof=1/beams=18/strips=5/cler=26/pil=24/band=4/pend=8/cor=3`，`upperSkyRoofActive=True`；`HallCount=7`、`ext=71/24`、`NorthHallWayfindingNodeCount=2`、`HemuduNarrativeNodeCount=2`、`ThreeHallNarrativeNodeCount=3` 不变；河姆渡/越窑青瓷/共享廊道仰视均见原始高棚与二层连桥空间；Console 0 error；退出 Play，场景只保留 105 处 `is Active` 0 变更。
- **截图**：`docs/images/opentop-20261230-before-hemudu.png` / `after-hemudu.png`、`before-celadon.png` / `after-celadon.png`、`after-corridor.png`、`after-boat.png`。
- **边界**：一层不再有 9.2m 低顶与吊挂灯条，照明改由原始建筑/既有展品灯与入口灯承担；若后续需要恢复旧顶，将 `BuildFirstFloorCeiling` 改回 `true` 并在场景激活对应 `SkyRoof/...` 节点即可；PICO 真机与 Blender 万工轿仍跳过。

## 16. 移除二层连接桥并恢复平台东沿栏杆（2027-01-01，R79）

- **用户反馈**：第一张图要求去掉二层连接桥；后两张图提醒别漏掉桥伸出墙面的部分；第四张图询问二层展厅为何空着。经定位：前三张图中的桥体均为 R21 生成的 `_HallPartitions/UpperAccessBridge_*`（桥面/梁/扶手/中横杆/踢脚/立柱/细竖杆/平台短栏 `UpperAccessBridge_LandingParapetN`）；伸出墙面的木栏杆与灰桥板也是同一批对象，不是原建筑构件。
- **修改**：`MuseumHallPartitionBuilder.cs` 删除连接桥生成段，`BuildPartitions()` 重固化 `_HallPartitions`，场景内 `UpperAccessBridge_*` 计数 **0**；恢复此前被 R21 隐藏的大楼梯平台东沿 `GrandStair/LandingParapet`（x=-25）为 active，与西沿（x=-31）成对；兽首厅 `upperWalls` 回到 4 段。`PanoramaHUD.cs` 将静态热点 08 从「二层连接桥」改为「二层平台」`(-27.8,13.3,-8.2)`，地图/区域标签/底栏同步改为「二层平台」，静态热点仍为 9 个（含 6 个动态厅热点共 15 个）。北大厅两块导视牌与楼梯口落地牌上的「连接桥」文案同步改为「二层平台」。
- **验证**：编辑器重建 `SampleScene.unity` 后 `_HallPartitions` 1351 节点 / 143 Collider，`UpperAccessBridge=0`，两段 `LandingParapet` 均 active=True；Play 中 `hotspots` 第 8 项为「二层平台」，使用 `goto 7` 可正常落在 `(-27.8,13.3,-8.2)`；平台北/东、北侧木露台及原桥中段现场截图确认无桥面/栏杆/伸出墙面的残段；采样确认平台北侧露台仍有连续可行走地面可绕行至二层中廊；AI 导航可从平台到达兽首厅；Console 仅 Unity 自带 collab-proxy 包警告，无本轮功能错误。
- **边界与说明**：未改原建筑 3d66 外壳与既有兽首厅；R34 保留的半开放二层结构不变；`V2_SecondFloor` 仍隐藏；由于桥体已删除，原热点传送改为到平台，步行路线比原直连桥更长，可继续用热点 09 直达兽首厅。PICO 真机本轮仍离线，未做真机验证。
- **第四张图空展厅说明**：该空间为原始 3d66 模型的二层西侧/西北侧厅（约 x[-40,-25.5]、z[-3,21]，木地台 y≈13.3），在 `exhibition_halls.json` 的 5 个默认厅 bounds 之外（`hall_zodiac` 仅覆盖二层东厅 x[8,22]、z[-58,-20]），也没有展品/灯光/隔断配置，因此一直空置；不是加载失败或 Unity 场景丢失。若要利用，可作为第六常设厅/临展厅（需新增展品配置与导视）或二层临展·休憩观景区（保持原建筑外壳，只加长椅与叙事牌），待用户确认方向后实施。

## 17. 二层西侧空展厅正式启用为第六常设厅「吉金礼器厅」（2027-01-01，R80）

- **方案**：按用户「正式第六常设厅」指示，启用 R79 确认的空置原建筑二层西侧厅（x[-39.8,-25.8], z[-3.2,21.2], y=13.26），不改原 3d66 外壳/不封顶/不新衬墙/不动原结构；`hall_bronze_ritual` 吉金礼器厅 era_rank=2、主题「吉金重器 · 商周礼器与春秋战国青铜工艺」，6 件主展品 3 排 2 列（3.6m 间距、4m 行距），入口/导视/故事牌/地毯/地面金线/顶部吊灯由既有多厅构建器生成，另补 3 盏 y=16.4 无阴影暖色点光（`_Halls/Hall_hall_bronze_ritual/HallFillLight_1..3`）照亮后段。
- **配置与导航**：`exhibition_halls.json` v3 追加第 6 厅（bounds x[-39.8,-25.8] z[-3.2,21.2]，entry (-33.5,13.31,0.2)，highlights 含莲鹤方壶/铜鉴缶/青铜觥）；`exhibits.json` v9 由 32 升 38，`extended_index.json` 降至 69 活跃；`exhibit_batches.json` 新增 zone6 `batch-6`（6 件）；`HallCatalog` 内置回退、`PanoramaHUD` 静态热点 9（吉金礼器厅 `(-33.5,13.3,0.2)`）、2F 地图房间块与区域标签同步；楼梯口/北大厅导视补「吉金礼器厅」。
- **验证**：`BuildStaticHalls()` + `BuildPartitions()` 保存成功；Play 中 `goto 9` 自动切厅并加载 6 件展品，六件准星提示与信息卡正确，语音导览 `lianhe_fanghu` 49s 可播放，兽首厅往返切厅正常，Console 无本轮功能错误；`backend pytest` 122 passed（ignore 既有脏 `test_screens.py`）；`docs/validate_docs_consistency.py` 通过；截图 `docs/images/r80-20270101-*.jpg`。
