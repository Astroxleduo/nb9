# 电子屏内容规划（7 块屏）

> 对应 `backend/content/screens.json` 与 Unity `Assets/Scripts/Screens/`（`ScreenConfig` / `ScreenDisplay` / `ScreenManager`）。
> 结论沿用《电子屏.md》原则：**少而精、默认静音 + 字幕、最多 1 路实时同步**，不做“每个展台一块屏”的屏幕墙。
> 2026-12-29 第九轮把 4 块主题屏挂到静态厅侧墙、第十五轮把 `screen_wall` 挂到入口南立面、第十七轮把 `screen_lobby`/`screen_sync` 挂到入口大厅两侧隔墙并实现 `screen_sync` 单路相机实时镜像、第十八轮为 6 块 `video` 屏补齐 1280×720 静态海报（`assets/models/screens/<id>.jpg`，均通过 `/assets/screens/<id>.jpg` 加载，约 158–300 KB/张）、第十九轮接通同步屏右侧文物信息栏与 AI 指令（“同步这件到大屏 / 暂停同步 / 继续同步 / 取消同步”），并支持实时镜像随聚焦展品切换而重定向、第二十轮为 6 块 `video` 屏接入 12 秒 1280×720 H.264 静音循环 MP4（`assets/models/screens/<id>.mp4`，1.35–3.75 MB/条，约 13 MB，LFS 管理，经 `/assets/screens/<id>.mp4` 支持 HEAD/Range）；7/7 块均已挂载并可播放视频、显示海报或实时镜像（`screen_sync` 保持 `media/poster=null`）（见 §5）。

## 1. 总体编排

| 项目 | 规划 |
| --- | --- |
| 屏幕数量 | 7 块：大厅主屏 1、过程屏 2、背景大屏 1、壁龛小屏 1、氛围屏 1、公共同步屏 1 |
| 画幅 / 帧率 | 16:9，源文件建议 1280×720 / 24fps；Unity 运行时按 512×288 RenderTexture 播放 |
| 默认播放 | 默认静音 + 底部字幕，循环播放；同一时刻最多 1 路视频解码（`max_concurrent_videos=1`） |
| 触发方式 | 走近展区自动播放（静音）或 AI/语音点播；离开区域暂停；`screen_sync` 在大厅 5 m 内且聚焦展品时自动开启，离开 8 m 释放，也可由 `ScreenManager.PlayScreen/PauseScreen/StopScreen` 或 AI 指令“同步这件到大屏 / 暂停同步 / 继续同步 / 取消同步”控制 |
| 亮度 | 暗色外框 + 中等亮度自发光，避免 VR 刺眼；不自动全屏闪烁 |
| 失败降级 | 无 `media`/网络失败时显示静态占位或 `poster` 静帧（JPG/WebP）与说明文字；`VideoPlayer` 失败释放解码器后降级 |
| 存储建议 | 视频源文件为 H.264 MP4（单条 ≤ 60–120 秒、≤ 10–15 MB），按项目规则 `.mp4` 不进普通 git，后续放发布包/对象存储；海报静帧放后端可访问的静态资源目录 |

## 2. 七块屏的内容方案

### 2.1 `screen_lobby` 大厅主屏（main）

- **定位**：观众进馆 30 秒内看懂“这是什么馆、看什么、怎么走”。
- **时长 / 结构**：60 秒循环，4 段。
  1. 0–12s 建筑记忆：宁波博物馆外立面与瓦爿墙光影，字幕“一座用旧砖瓦砌成的博物馆”。
  2. 12–30s 城市脉络：河姆渡 → 越窑 → 明州港 → 银塔/民俗的 4 个关键词快闪，对应主展厅 5 个分区。
  3. 30–46s 今日路线：推荐 3 条路线——15 分钟主线（主厅 31 件）、25 分钟深度（主厅 + 特别展西侧 69 件）、40 分钟全馆（含屋顶/出口）。
  4. 46–60s 使用提示：AI 助手 F2 / 语音导览 / 数字印章 / 特别展入口位置；末尾留 6 秒固定“今日活动/临展公告”文字位。
- **画面与声音**：实景静帧 + 轻量 2D 地图动线；默认静音，字幕承担信息；避免密集文字，每屏 ≤ 14 字。
- **AI 联动**：`play_screen_media(screen_lobby)` / “大屏放一下博物馆介绍”；与 `screen_sync` 互斥，播放主屏时同步屏暂停。

### 2.2 `screen_celadon` 越窑青瓷过程屏（process）

- **定位**：用 2D 过程片补充青瓷展台实物看不到的“烧成之前”。
- **时长 / 结构**：90 秒循环，4 章，每章 20–22 秒，右上角固定小标题。
  1. **练泥**：采土、淘洗、陈腐、揉泥；字幕“胎土要反复揉练，排出气泡”。
  2. **成型与装饰**：拉坯、修坯、刻花/划花、堆塑；对应展品：堆塑罐、鸡头壶、荷叶盏托、海棠杯、伏兽脉枕。
  3. **施釉装匣**：浸釉/荡釉、釉料配比、匣钵装烧；字幕“胎与釉在高温下一起变化”。
  4. **龙窑窑火**：龙窑装窑、还原焰、约 1200–1300℃、开窑与开片；结尾落版“秘色瓷的青色从何而来”。
- **画面与声音**：器物局部特写 → 工序示意动画 → 展台实物对照；可配轻微窑火声，默认静音。
- **交互**：注视屏幕时按章节显示字幕；AI/语音“大屏放一下青瓷烧制”“重播第 3 步”。

### 2.3 `screen_port` 明州港背景大屏（background）

- **定位**：放在港口/海上丝路区域的远景背景屏，营造环境感，不抢文物焦点。
- **时长 / 结构**：100 秒无缝循环。
  1. 0–25s 潮汐与码头：晨雾、水纹、码头轮廓、装卸人影剪影。
  2. 25–55s 货物与船队：越窑瓷器、丝绸、茶叶、铜钱图标沿航线移动；船队从明州（今宁波）出发。
  3. 55–85s 贸易路线：明州 → 舟山 → 日本/高丽/东南亚/波斯湾，路线逐段亮起。
  4. 85–100s 回到港口全景，落版“明州：唐宋时期重要对外贸易港口”。
- **画面与声音**：低饱和青灰/暖褐色剪影 + 水纹流动；无近景人物；默认静音，字幕短句。
- **注意**：文案只出现“越窑瓷器/外销瓷”字样，避免与 `screen_celadon` 搜索关键词冲突；不做实时 3D 船队。

### 2.4 `screen_wall` 瓦爿墙拆解屏（process）

- **定位**：与 Unity 的建筑特色可视化拆解（`U` 键）互补，讲清“旧砖瓦如何变成墙”。
- **时长 / 结构**：75 秒，3 章。
  1. **材料回收**（0–25s）：旧砖、瓦片、缸片分类堆放；字幕“宁波博物馆大量使用旧城改造回收的砖瓦”。
  2. **墙体构造**（25–50s）：瓦片斜砌纹理、夯土/混凝土内衬、檐口收边；剖面逐层展开（标注“示意，非馆方施工测绘”）。
  3. **光影与雨水**（50–75s）：日光/雨滴打在瓦爿表面的变化，呼应展厅建筑拆解互动。
- **画面与声音**：米灰/砖红/青瓦色；剖面线稿 + 实景瓦墙交替；可配风雨环境声，默认静音。

### 2.5 `screen_tianyi` 天一阁藏书壁龛屏（niche）

- **定位**：小壁龛屏幕，安静讲藏书故事，适合近距离停留。
- **时长 / 结构**：60 秒循环，3 段。
  1. 0–20s 古籍翻页特写：纸页、函套、书脊。
  2. 20–40s 藏书楼与防蠹：芸草、晒书、木柜布局（标注“场景示意，非馆藏原件影像”）。
  3. 40–60s 抄书/刻书的一双手与落版“藏书之难，在于代代守护”。
- **画面与声音**：暖黄纸色、低亮度；默认静音，可叠加轻翻书声（音量上限低于导览/TTS）。

### 2.6 `screen_reddowry` 十里红妆氛围屏（ambient）

- **定位**：民俗区氛围屏，补足万工轿与婚俗器物的仪式感。
- **时长 / 结构**：50 秒循环，3 段。
  1. 0–15s 花轿出门：轿帘、抬轿人影、红绸。
  2. 15–35s 嫁妆队列：箱笼、器物特写沿画面横向移动。
  3. 35–50s 厅堂红烛与落版“十里红妆”。
- **画面与声音**：暖红/深木色，动作缓慢，禁止频闪；默认静音，避免与空间声景/导览 TTS 抢声。

### 2.7 `screen_sync` 公共同步屏（sync / live_sync）

- **定位**：全馆唯一允许实时同步的公共屏，用于大厅演示/多人观看；**不要复制到每个展台**。
- **显示内容**：
  - 左侧约 64%：当前聚焦/点选的文物实时镜像（限制单路相机 + 512×288 RenderTexture）。
  - 右侧约 36%：运行时叠加信息栏 `SyncInfoPanel`，展示文物名、年代 · 类别、自动换行的看点摘要（最多 4 行）、来源（`ExhibitInfo.source/attribution`）与本地集章进度（读取 `StampServiceClient.StampsCacheKey` 缓存，如「印章 29 / 32 · 本件已收集」；无缓存时提示按 J 查看）。
  - 无聚焦时：显示屏面引导“请注视一件文物，或对 AI 说「同步这件到大屏」”。
- **交互与限制**：同一时刻只有这一块实时屏；默认静音；自动模式下玩家位于大厅 5 m 内且 `ExhibitGazeTarget` 聚焦展品时开启，8 m 外释放；聚焦展品变化时 `RetargetLiveSync` 释放旧相机并按新展品包围盒重建（仍单路 512×288）。AI 指令：`同步这件到大屏`（显式保持开启，直至暂停/取消或离开 8 m）、`暂停同步`（保留当前文物与信息栏，仅停相机）、`继续同步`、`取消同步`（恢复引导并抑制自动开启，离开 8 m 后恢复自动模式）。对应 `ScreenManager.SyncToScreen/PauseSyncScreen/ResumeSyncScreen/CancelSyncScreen` 与 `PlayScreen/PauseScreen/StopScreen`。
- **性能**：限制相机 Culling Mask 与分辨率；离开大厅或主屏视频播放时暂停同步；不做多相机多 RenderTexture。

## 3. 落地顺序建议

1. **P0（已完成）**：`screens.json` 7 条配置与占位/字幕；6 块视频屏各 1 张 1280×720 静态海报（`poster`），即使无视频也能看到“这块屏讲什么”。
2. **P1（预渲染短片，第二十轮已完成最小可演示版）**：6 块 `video` 屏均已接入 12 秒、24 fps、1280×720 的 H.264 Main / yuv420p 静音循环短片（3 个镜头：标题建立 → 章节推近 → 海报收束，含缓慢推拉、字幕淡入淡出与进度条）；如需正式 50–100 秒长片，可沿用同一素材与脚本延长分镜。
3. **P2（同步与交互，2026-12-29 第十九轮已完成）**：`screen_sync` 单路相机镜像、右侧文物信息栏、AI 指令与聚焦切换重定向均已接入并有 Play 截图验证；在 `SampleScene` 布置 `ScreenAnchor_<id>` 锚点后屏幕自动出现。
4. **验收要点**：默认静音 + 字幕；同时最多 1 路视频；无 media 时仍显示清晰占位/海报；离屏释放 VideoPlayer/RenderTexture；不遮挡展台/不穿墙；VR 亮度不刺眼。

## 4. 配置字段约定（当前 `screens.json`）

- 固定字段：`id` / `name` / `zone` / `role` / `mode` / `muted` / `subtitle` / `autoplay` / `allow_live_sync` / `note` 保持不变，测试依赖 7 块、1 路 `live_sync`、默认静音字幕。
- `note` 作为屏幕底部字幕/说明摘要（当前 6 条为 12 秒循环内容要点）；`poster` 填 16:9 静帧路径，当前 6 块 `video` 屏为 `assets/screens/<id>.jpg`（后端映射到 `assets/models/screens/<id>.jpg`，经 `/assets/screens/<id>.jpg` 提供；因 `ScreenConfig.ResolveAssetUrl` 直接拼 `baseUrl + "/" + poster`，字段需带 `assets/` 前缀）；`media` 填 H.264 MP4 路径，当前 6 块视频屏为 `assets/screens/<id>.mp4`（对应磁盘 `assets/models/screens/<id>.mp4`，经 `/assets/screens/<id>.mp4` 提供，后端 `ALLOWED_SUFFIXES` 已放行 `.mp4`，支持 GET/HEAD/Range 206）；`screen_sync` 的 `media/poster` 保持 `null`。
- 修改配置只动 `backend/content/screens.json`，不动 `SampleScene.unity` YAML；屏幕锚点由后续场景布置或运行时 `EnsureScreen` 生成。

## 5. 运行时挂载现状（2026-12-29 第九轮）

- **静态厅**：`HallManager.ActivateStaticHall` 激活 `_Halls/Hall_<hallId>` 后调用 `TryAttachStaticHallScreen`，按该厅 `HallTitleBoard` 同侧墙前移 3.6 m、离地 1.92 m 挂屏，朝向厅内。映射：`hall_hemudu_folk → screen_reddowry`、`hall_celadon → screen_celadon`、`hall_bronze_silver → screen_port`、`hall_bamboo → screen_tianyi`；动态厅回退 `HallSignage.Build` 使用同一映射。若场景尚无 `ScreenManager`，运行时自动创建并指向 `Nb9Backend.BaseUrl`。
- **占位展示**：`ScreenDisplay.BuildPlaceholderText` 在无 `media` 且有 `note` 时，从 `screens.json.note` 去掉时长前缀与分号后说明，按中点分隔为 2–3 行显示「本厅导览」要点；底部 `Caption` 标注「视频待接入 · 语音导览已上线」。接入 `media` 后仍自动切到按需 `VideoPlayer` + 字幕/失败降级逻辑，无需改场景或代码。
- **入口立面（第十五轮）**：`HallManager.TryAttachFacadeScreens` 在首次挂静态厅屏时调用，将 `screen_wall` 挂到入口南立面瓦爿墙右侧 `(3.05, 1.35, -51.82)`、yaw 0 朝南，父级为常驻 `_ScreenManager`；Play 初始 `DisplayCount=2`（首厅屏 + 立面屏），入口右转可见「瓦爿墙拆解屏」及「本厅导览 / 旧砖瓦回收 → 瓦片斜砌构造 / 光影/雨水变化（示意）」文字，Console 0 Error。
- **入口大厅两侧隔墙（第十七轮）**：`TryAttachFacadeScreens` 同时挂 `screen_lobby` `(-2.57, 1.55, -47.4)` yaw 270 朝东、`screen_sync` `(2.57, 1.55, -47.4)` yaw 90 朝西，贴大厅隔墙内侧；`z=-49.6` 会被 `HallPylon` `(±1.55, -48.75)` 遮挡，南墙门洞两侧被隔断墙 `x=±2.75` 夹住放不下 2.2 m 屏，故移到隔离柱北侧。启动首厅后 `DisplayCount=4`（`screen_reddowry`+`screen_wall`+`screen_lobby`+`screen_sync`），两块内厅屏在近距离侧视截图完整可见。
- **公共同步屏实现**：`ScreenDisplay.StartLiveSync()` 在 `Mode=live_sync` 时创建 1 路 `LiveSyncCamera` + 512×288 RenderTexture，以当前 `ExhibitGazeTarget` 展品包围盒为中心实时渲染；`ScreenManager.EvaluateDemand` 在玩家距屏 ≤5 m 且存在聚焦展品时开启，>8 m 调用 `StopVideo()` 释放相机与 RT；无聚焦时显示原静态引导占位。Play 实测：对准 `pottery_eagle_dou` 后 `gaze=pottery_eagle_dou`、`active=True state=live_sync_active`、`cams=1`、屏面显示展品实时画面；传送到 `z=-38` 后 `active=False state=live_sync_placeholder`；Console 0 Error。
- **同步屏信息栏与 AI 指令（第十九轮）**：`ScreenDisplay` 在 `live_sync` 屏右侧 36% 叠加 `SyncInfoPanel`（文物名/年代·类别/4 行看点/来源/本地集章进度），`StartLiveSync(info)`/`UpdateLiveSyncInfo`/`RetargetLiveSync` 支持指定展品与换展重定向；`ScreenManager` 增加手动同步模式（0 自动 / 1 保持开启 / 2 取消抑制至离开 8 m）与 `SyncToScreen/PauseSyncScreen/ResumeSyncScreen/CancelSyncScreen`；`AiCommandMatcher` + `RuntimeAiManager` 接入本地 `screen_sync` 动作（不新增白名单工具）。Play 实测：对准 `pottery_eagle_dou` 自动开启后执行 `取消同步→同步这件到大屏→暂停同步→继续同步→取消同步`，状态依次 `live_sync_placeholder → live_sync_active(panel=True) → live_sync_paused → live_sync_active → live_sync_placeholder(panel=False)`；关扫描器切到 `wood_clog` 后 0.9 s 内 `SyncExhibitId=wood_clog` 且右侧名称更新为「河姆渡文化木屐（二件）」；取消后 1 s 内未被自动重新开启，走到 `z=-37.8`（>8 m）再回大厅聚焦 `pottery_eagle_dou` 后自动模式恢复 `live_sync_active`；Console 0 Error。
- **预渲染视频（第二十轮）**：6 块视频屏新增 `assets/models/screens/<id>.mp4`（12 秒、24 fps、1280×720、H.264 Main/yuv420p、无音轨、约 1.35–3.75 MB/条，共约 12.9 MB，LFS）；`screens.json` 为 6 条填 `media: assets/screens/<id>.mp4`、同步更新 `note` 为“12秒循环…”；`ScreenConfig.BuildFallback` 同步内置 media/poster，避免离线兜底退回无媒体占位；后端 `ALLOWED_SUFFIXES` 放行 `.mp4` 并支持 Range 206；`test_screens.py` 校验 6 条 media 路径、全部 HEAD 200 `video/mp4` 且 >500KB、lobby GET 200 与 Range 206 返回 1024 字节，pytest 124 passed。Play 实测：首厅初始 `screen_reddowry/screen_wall/screen_lobby` 均有 `media=True` 并显示 `poster`；站到大厅主屏前 `screen_lobby=video_playing`、`VideoPlayer.isPlaying=True, time=3.38s, length=12.00s, isLooping=True`，截图确认视频画面正向显示；手动 `PlayScreen("screen_wall")` 后 `active=1, screen_wall=video_playing, time=2.42s, length=12.00s`（并发仍为 1）；停止并走到入口广场 `(0,1.6,10)` 后 `active=0`，全部 VideoPlayer 释放；Console 0 Error。
- **海报与加载修复（第十八轮）**：`screens.json` 的 6 块 `video` 屏填入 `poster: assets/screens/<id>.jpg`，对应 1280×720 中文主题海报存于 `assets/models/screens/`（LFS 管理）；`ScreenManager.ApplyConfig` 在网络配置晚于首厅建屏时回填既有屏的 `poster/note`（修复先用内置兜底建屏、网络海报不生效的问题）；`ScreenDisplay.MakeScreenMaterial` 对 `_MainTex` 做 180° ST 翻转（`scale=(-1,-1)/offset=(1,1)`），修正 Cube `-Z` 面海报/视频/相机画面倒置。Play 实测首厅 `state=poster`×3（`screen_reddowry`/`screen_wall`/`screen_lobby`）+ `screen_sync=live_sync_placeholder`，大厅主屏海报文字方向正确；切 `hall_celadon` 后 `DisplayCount=5` 且 `screen_celadon=poster`；Console 0 Error。`media` 视频素材仍待接入。
- **实测**：Unity Play 逐厅切换 `HallManager.SwitchHall`，`ScreenManager.DisplayCount` 启动首厅为 4（加立面与内厅屏后），依次切换青瓷/青铜/竹刻后室内屏相应出现；四厅入口截图均可见屏体、标题与海报/导览文字，Console 0 Error。全部 7 块配置屏均已有运行时挂载点。
## 6. R72 PICO 电子屏播放修复（2027-01-01）

- **A 明文 HTTP**：`Nb9AndroidManifestPostprocessor` 在打包时向 Android 清单注入 `android:usesCleartextTraffic="true"`，PICO 上 VideoPlayer 可直接播放后端 `http://127.0.0.1:8000/assets/screens/<id>.mp4`，后端换视频/文案可热更新。
- **B 本地兜底**：6 条 `screen_*.mp4` 同时随 APK 放于 `UnityVR/Assets/StreamingAssets/screens/`；`ScreenDisplay` 在线优先，HTTP 5 秒未准备好或报错即把本地副本复制到 `persistentDataPath/screens/` 并以 `file://` 播放；本地也失败才降级静态占位。
- **真机验收**：大厅三块视频屏（`screen_lobby / screen_wall / screen_reddowry`）HTTP 播放成功；停后端后 `screen_lobby` 5s 超时自动切本地副本并播放成功。详见 `docs/planning/PICO电子屏播放修复_2027-01-01_R72.md`。
