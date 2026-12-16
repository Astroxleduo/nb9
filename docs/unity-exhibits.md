# Unity 展品系统：glTF 加载、清单缓存与交互（T5–T8）

> 合并自原 `gltf-loading-spike.md`、`exhibit-manager.md`、`exhibit-interaction.md`、`exhibit-inspect.md`（2026-12-16 文档整理）。
> 当前环境：Unity **2022.3.62f3c1** · glTFast **6.0.1** · 目标设备 PICO Neo3（PICO SDK 2.5.3 内嵌）。
> 相关源码：`UnityVR/Assets/Scripts/Exhibits/`、`UnityVR/Assets/Editor/GltfSpike.cs`；后端契约见 [API.md](API.md) §2。

## 1. 现状总览

`SampleScene` 运行时由 `[RuntimeInitializeOnLoadMethod]` 自动创建/挂载展品系统，**不修改场景文件**（登录场景已移除，`SampleScene` 是唯一启用场景）：

```text
GET {baseUrl}/exhibits  ──►  ExhibitManager + ExhibitCache（本地缓存/跨版本复用）
                                  ├─ glTFast 6.0.1 加载 glb → 展示尺寸归一 + 圆形展台 + 斜面铭牌
                                  │                           + 聚光灯（按距离点亮）+ 单盒碰撞体 + Turntable + ExhibitInfo
                                  ├─ ExhibitSignage → 入口导览牌 + 五条展线吊牌（世界空间文字，NB9Sans 字体）
                                  └─ ExhibitInteractor（射线拾取/高亮）→ ExhibitInfoPanel（信息面板）
                                                                               └─ ExhibitInspectController（放大观察/取出模式）
```

- 清单字段与 `/exhibits`、`/assets/{path}`、`/exhibitions/presets|switch` 契约见 [API.md](API.md) §2；
- 当前清单 `backend/content/exhibits.json` 为 version 6（19 件展品按五条展线排布 + 12 块展板），换展预设见 `backend/content/exhibition_presets.json`；
- 展陈样式、导视与 Neo3 适配见本文 §6；实测截图：`docs/images/gltf-spike-*.png`、`exhibit-manager-play.png`、`exhibit-hall-layout.png`、`exhibit-preset-focus.png`、`exhibit-info-panel.png`、`exhibit-inspect-mode.png`。

## 2. glTF 运行时加载选型与验证（T5）

**结论：采用 glTFast `com.unity.cloud.gltfast@6.0.1`**（Unity 2020.3+，实测 2022.3.62f3c1 可用），0 编译错误，无需走 FBX 静态导入兜底。

- 依赖解析：`packages.unity.com` 自动解析 `com.unity.burst@1.8.21`、`com.unity.mathematics@1.3.1`；`Packages/manifest.json` + `packages-lock.json` 已入库。
- 材质/贴图：GLB 内嵌贴图自动生成 `glTF/PbrMetallicRoughness` 材质，金属度/法线关键字正确挂载；万工轿彩绘玻璃 `M_Sedan_Glass` 自动判为透明（`renderQueue=3000`，`_ALPHAPREMULTIPLY_ON`）。
- 编辑器 spike（`Assets/Editor/GltfSpike.cs`，菜单 `NB9/glTF Spike/`，不参与构建；结果写 `%TEMP%/nb9_gltf_spike_report*.json`）：

| 展品 | 文件 | 加载 | 实例化 | 三角面 | 材质/贴图 | 截图 |
| --- | --- | --- | --- | ---: | --- | --- |
| `bamboo_brushpot` | 2.80 MB glb | 263.5 ms | 37.2 ms | 7,788 | 1 材质 / 1 贴图 | `images/gltf-spike-bamboo_brushpot.png` |
| `sedan_chair` | 1.20 MB glb | 172.4 ms | 31.6 ms | 18,529 | 5 材质 / 2 贴图 | `images/gltf-spike-sedan_chair.png` |

**踩坑**：

1. 编辑模式下 `new GltfImport()` 默认会 `DontDestroyOnLoad("glTF-StableFramerate")` 报错 → 编辑器用 `new GltfImport(deferAgent: new UninterruptedDeferAgent())`；运行时（T6）用默认 `TimeBudgetPerFrameDeferAgent` 分帧加载。
2. glTFast 6 使用异步 `await _gltf.InstantiateMainSceneAsync(root.transform)`（旧同步 `InstantiateMainScene` 已过时）。
3. Android/PICO 不支持 `file://`，运行时必须走 HTTP（`UnityWebRequest` 下载到 `persistentDataPath` 再 `Load(byte[])`）。

## 3. ExhibitManager：清单拉取、缓存与生成（T6）

### 3.1 流程

1. `GET {baseUrl}/exhibits` 拉清单，与本地缓存 `version` 比对（同版本仍刷新 `manifest.json`，不重复下载模型）；
2. 逐件确认 `/assets/<id>/<id>.glb` 已缓存：当前版本目录没有时，先在其它版本缓存里按同一 `model_url` 查找并复制（换展跨版本复用，不联网），仍没有才 `UnityWebRequest` 下载到 `.part` 再改名；
3. glTFast 加载并实例化（`GltfImport.Load(byte[])` + `await InstantiateMainSceneAsync(parent)`），按清单 `position / rotation / scale` 摆放；
4. 按展陈规范摆放（详见 §6）：过小的展品等比放大到展示尺寸（默认长边 ≥ 0.62 m，最多 1.8 倍）；圆形展台（深色台身 + 浅色台面，高 0.85 m，半径按缩放后实际水平尺寸 `clamp(0.5×footprint+0.17, 0.42, 0.95)`）+ 前倾 36° 的铭牌（琥珀衬边 + 深色牌面，名称过长自动折两行，第二行「编号 · 年代 · 类型」）+ 一盏无阴影聚光灯（默认每件一盏，运行时只点亮离观众最近的 4 盏）+ `Turntable`（默认 0.8 rpm，观众 9 m 外自动停转）；
5. 每件展品只加 1 个包住模型的 `BoxCollider`（`Hitbox`），展台另加 1 个简化方盒阻挡行走，不再逐网格加 `MeshCollider`；挂 `ExhibitInfo`（id / name / description / era / category / model_url / manifestVersion / displayIndex / displayTotal / laneIndex / laneTitle）；
6. 全部装完后 `ExhibitSignage.Build` 生成入口导览牌与各展线吊牌；Console 输出 `[Exhibit]` 日志：清单就绪、下载/缓存命中/跨版本复用/实例化（含 `boost`、`pedestalR`）、导视牌生成、`总结：成功=19 失败=0 version=6 source=network`。

### 3.2 文件与可调参数

| 文件 | 说明 |
| --- | --- |
| `ExhibitModels.cs` | `ExhibitDto` / `ExhibitListResponse`（与 `/exhibits` 对齐，`JsonUtility` 可反序列化） |
| `ExhibitCache.cs` | 缓存路径、清单读写、版本枚举与清理、旧版本单件回退、`TryFindModelInOtherVersions` 跨版本复用 |
| `ExhibitManager.cs` | 主流程：拉清单 → 缓存/下载 → 实例化 → 展示尺寸归一 / 展台 / 铭牌 / 聚光灯 / 碰撞体 / 转台 → 导视牌 → 回退 |
| `ExhibitStyle.cs` | 展陈视觉规范：色板、共享材质、字体加载（`Resources/Fonts/NB9Sans`）、无碰撞薄板/圆柱、TextMesh 创建/测量/自适应缩放工具 |
| `ExhibitSignage.cs` | 入口总导览牌 + 五条展线吊牌生成；`Lanes`（展线 x 坐标 / 编号 / 主题）与内容清单摆位对应 |
| `Turntable.cs` | 绕世界 Y 轴自转（`rpm` 可调）；观众距离超过 `activeRadius` 自动停转 |
| `ExhibitInfo.cs` | 每件展品的展签数据组件（T7 面板读取），含序号、所属展线 |

Inspector 字段：`baseUrl`、`requestTimeoutSeconds`、`loadOnStart`、`maxConcurrentLoads`（预留）、`createPedestals`、`pedestalHeight`、`turntableRpm`、`addColliders`、`minDisplayExtent`、`maxDisplayBoost`、`plaqueWidth`、`plaqueTilt`、`addSpotlights`、`maxActiveSpotlights`、`spotlightIntensity`、`spotlightRange`、`spotlightAngle`、`fallbackPosition`、`fallbackScale`。只读状态：`Status`、`CurrentVersion`、`TotalCount`、`LoadedCount`、`FailedCount`、`IsRunning`。

### 3.3 缓存目录与回退

`Application.persistentDataPath/cache/exhibits/`（Windows 本机示例：`C:\Users\<用户>\AppData\LocalLow\DefaultCompany\qmyyz\cache\exhibits\`）：

```text
cache/exhibits/
├── v6/
│   ├── manifest.json                  # 该版本 /exhibits 原始响应
│   └── models/<id>/<id>.glb           # model_url 去掉 /assets/ 后的相对路径
└── v<旧版本>/ …                        # 最多保留 1 个旧版本，供离线回退
```

- 同版本只下载一次；新版本加载结束后 `PruneVersions(version, 1)` 清理更老目录；
- 回退顺序：网络清单成功（下载失败时旧版本同 `model_url` 兜底）→ 本地最近 `v*/manifest.json`（`source=cache`）→ 内置兜底（`persistentDataPath/fallback_exhibit.glb`、`StreamingAssets/fallback_exhibit.glb`、开发机 `assets/models/sedan_chair/sedan_chair.glb`，版本号 0）→ 仅告警不生成；
- 实测：首次联网 19/19 下载实例化；二次进入缓存命中约 8 秒；停后端 `source=cache` 19/19；version 4→5→6 之间模型文件未变时通过跨版本复制缓存目录切换，不重复下载；切 `focus` 预设（有效 version = 清单 version + revision）6/6 跨版本复用缓存。

**踩坑**：`GltfImport.Dispose()` 会销毁已实例化资源（仅失败分支 Dispose）；自动挂载改运行时创建，避免污染 `SampleScene.unity`；Unity MCP 域重载后会短暂断连，可用 `uvx --from mcpforunityserver==10.3.0 mcp-for-unity --transport http --http-url http://127.0.0.1:8080 --project-scoped-tools` 重连。

**已知限制**：`maxConcurrentLoads` 目前为顺序占位；PICO 真机打包与性能实测未做（见 §6.4）；展板文案（`/panels`）已由导览牌 / 展线吊牌承载主题；12 块展板的独立贴图与 `PanelBoardSetup.cs` 布置脚本已在 T15 剩余项完成（见 §9），场景菜单执行因 Unity 编辑器占用待手动运行。

## 4. 射线拾取 + 信息面板（T7）

| 能力 | 实现 |
| --- | --- |
| 对准检测 | `ExhibitInteractor` 每帧从主相机（或可选 XR 手柄 `rayOrigin`）发 `Physics.Raycast`（默认 8 m），命中向上找 `ExhibitInfo`；未命中时按视线夹角 ≤ 8° 兜底（视线无遮挡） |
| 高亮 | 只对展品本体（`Model` 下的 `Renderer`）用 `MaterialPropertyBlock` 叠加暖色：glTFast 材质写 `baseColorFactor` / `emissiveFactor`（`_EMISSION`），Standard 写 `_Color` / `_EmissionColor`；移开 `SetPropertyBlock(null)` 恢复，不改共享材质。**不再高亮展台 / 台面 / 铭牌**（旧版会把整座展台和铭牌染白） |
| 提示与选中 | 准星下方提示条「按 E / 扳机 查看 · 展品名」（`h*0.5+96px`，避开铭牌）；`E` / `F`（桌面）、鼠标左键（锁定视角时）或手柄扳机（`PlayerInputRouter.Active.InteractDown`）触发 `Selected` 事件 |
| 信息面板 | `ExhibitInfoPanel` OnGUI 右侧卡片（深色半透明底 + 细边框 + 琥珀色竖条 + `NB9Sans` 字体）：顶部 `EXHIBIT 07 / 19 · 已看 3 / 19`（件序与本次已浏览件数）/ 名称 / `年代 · 类型` / 简介 / 提示「教学示意性复刻，非馆藏真品 · 按 E / 扳机 放大观察 · Esc 关闭」/ 「关闭」与「放大观察」按钮 |
| 收起 | 关闭按钮、`Esc` 或再次交互键；`Show()` 暂停该展品转台，`Hide()` 恢复 |
| 挂载 | `ExhibitUIAutoSetup`（`[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`）：仅 `SampleScene` 且存在 `_VR_Player` 时挂 `ExhibitInteractor` 并新建 `_ExhibitUI`（`ExhibitInfoPanel`），不改场景文件 |

关键参数（`ExhibitInteractor`）：`distance=8`、`assistAngle=8°`、`highlightColor=#FFAD38`、`highlightIntensity=0.10`、`highlightTint=0.06`。

验证（2026-12-16，Unity 2022.3.62f3c1 Play）：缓存进入 `成功=19`；把相机移到青瓷堆塑罐前约 1.8 m 调 `Scan()` → `Current=celadon_stack_jar`、`displayIndex=3/19`、`lane=0`、`Prompt=按 E / 扳机 查看 · 青瓷堆塑罐` 并出现轻微暖色高亮（展台、铭牌保持原色）；`Select()` → 面板显示 `EXHIBIT 03 / 19 · 已看 1 / 19`、转台暂停；`Hide()` → 恢复；Console 0 error。

**已知限制**：OnGUI 在 VR 头显不显示（编辑器/桌面演示用；头显里可读的是世界空间铭牌、展线吊牌与导览牌，信息面板迁移到世界空间 UI 留后续）；glTFast 的 `_EMISSION` 变体打包时可能被剔除（届时退化为颜色 tint）；与门交互共用 `E` 键但距离互不冲突。

## 5. 放大观察（「取出」模式，T8）

1. **入口**：选中展品、面板打开时再按交互键（`E` / `F` / 扳机）或点面板底部「放大观察」按钮。
2. **进入（约 0.42 s SmoothStep）**：关闭面板、暂停转台、禁用 `ExhibitInteractor` 与 `FirstPersonController`；把展品 `Model` 移到相机前方观察位（按 FOV 与包围盒自适应，`fitMargin=1.5`，距离夹在 0.28–1.2 m；青瓷堆塑罐实测约 0.59 m）；包围盒半径超过 `maxObserveRadius=0.32 m` 的大件（如万工轿）等比缩小观察；全屏半透明黑遮罩 `dimAlpha=0.62`（较旧版 0.76 调亮，观察中的展品不至于发黑）。
3. **观察中**：鼠标左键拖动 / `A·D`（`IPlayerInput.Move.x`，XR 摇杆 X）绕世界 Y 轴旋转（`dragSensitivity=3.2`、`keyRotateSpeed=110°/s`）；滚轮 / `W·S` 缩放（`zoomSpeed=0.7`、`wheelZoomStep=0.08`，范围 0.6–1.55 倍）；顶部标题、右上「返回」、底部操作提示。
4. **返回（约 0.35 s）**：`E / F / 扳机`、`B`（桌面/XR 副按键）、`Esc` 或「返回」按钮 → 平滑恢复原 world 位姿与 `localScale`，恢复转台、重新启用拾取并 `Scan()`、恢复第一人称；面板保持收起。

文件：`ExhibitInspectController.cs`（新增状态机 Idle / Entering / Inspecting / Exiting，公开 `Begin(ExhibitInfo)` / `End()` / `IsInspecting` / `CurrentInfo` / `StateName`）、`ExhibitInfoPanel.cs`（「放大观察」按钮）、`ExhibitInteractor.cs`（面板打开时交互键进入取出）。

验证（2026-12-16，缓存 v3）：`Begin(jar)` → `Entering` → `Inspecting`（0.59 m 观察位，截图 `docs/images/exhibit-inspect-mode.png`）；`End()` → `Idle`，`modelLocal=(0, 0.85, 0)`、`localScale=(1,1,1)`，`turntableRunning=True`、`interactorEnabled=True`、`firstPersonEnabled=True`，Console 0 error。

**已知限制**：标题/提示/返回按钮同为 OnGUI，VR 头显不显示（XR 旋转已接 `IPlayerInput.Move`，返回接扳机与 `JumpDown`）；仅绕竖直轴旋转 + 缩放；大件等比缩小观察（不改写清单 `scale`，返回恢复）；退出时 `Scan()` 依当前朝向重新判定高亮；桌面端 1–9 传送键在取出模式下仍可用（会改变相机位置）。

## 6. 展陈呈现、空间排版与 Neo3 适配（2026-12-16 优化）

### 6.1 五条展线（`backend/content/exhibits.json` version 6）

| 展线 | x | 主题（吊牌标题） | 展品（自南向北，z = -47 → -30.5） |
| --- | ---: | --- | --- |
| 01 | -11 | 越窑青瓷 · 西晋至唐 | 青瓷堆塑罐、越窑提梁人物鸡头壶、越窑荷叶盏托、越窑划花卉海棠杯 |
| 02 | -5.5 | 唐五代 · 越窑与长沙窑 | 越窑绞胎灵芝纹伏兽脉枕、越窑秘色瓷碗、越窑双鹤纹壶、长沙窑褐彩鱼藻纹执壶 |
| 03 | 0 | 河姆渡文化 · 万工轿 | 河姆渡文化木屐（二件）、河姆渡文化鹰形陶豆、（第三排留空作横向通道）、万工轿（尽头主位） |
| 04 | 5.5 | 青铜器 · 南宋银器 | 羽人竞渡纹铜钺、神人马车画像铜镜、镂银天封塔地宫（银殿）、「绍兴十四年」铭银塔 |
| 05 | 11 | 明清竹刻 | 圆雕五子戏弥勒、竹根圆雕盘松杯、竹圆雕卧鹿衔芝杯、浅刻「蕺山鸟扇」竹笔筒 |

- 四条展位 z = -47 / -41.5 / -36 / -30.5；每条展线 4 件（03 展线 3 件），入口在 (-0.65, -55) 附近朝北，五条展线像扇形展开，03 展线正对入口、第三排留空可一眼看到尽头的万工轿。
- 展品归属哪条展线由 `ExhibitSignage.LaneOf(dto)` 按 x 最近匹配（容差 1.4 m），挪动展品只要保持列对齐即可；新增/减少展品时吊牌件数与导览牌目录自动跟随。

### 6.2 展陈规范（`ExhibitStyle` + `ExhibitManager`）

- **展示尺寸归一**：按缩放后包围盒长边，小于 `minDisplayExtent = 0.62 m` 的小件等比放大（最多 `maxDisplayBoost = 1.8` 倍），解决竹刻、银塔、铜钺等 0.2–0.45 m 小件在 5 m 外看不清的问题；铭牌与聚光按放大后的实际包围盒生成。原清单 `scale` 不改。
- **展台**：半径按放大后实际水平尺寸计算 `clamp(0.5×footprint + 0.17, 0.42, 0.95) m`（旧代码把已缩放包围盒又乘了一次 `scale`，导致竹刻配 2 m 宽大圆台、铜钺配 3 m 台）；深色圆柱台身（`#1B1D20`）+ 浅色石质台面薄盘（半径 +18 mm，`#34302A`）；材质使用共享缓存（`enableInstancing`），不再每件新建材质。
- **铭牌**：整块挂台前缘、后仰 `plaqueTilt = 36°` 的斜面牌，上沿搭在展台前缘（不埋进台体）；琥珀色衬边（宽高各 +28 mm）+ 深色牌面；名称与「编号 · 年代 · 类型」两行居中，字号按牌宽自适应：单行被压到量得高度 < 0.09 时自动拆成均衡两行，16 个字的名称也能在 0.84 m 牌宽内清晰可读；所有铭牌宽 `plaqueWidth = 0.84 m`（或展台直径，取小）。
- **字体**：`Resources/Fonts/NB9Sans.ttf` —— 思源黑体（Noto Sans SC，字重 500）按清单文案 + 全工程脚本出现的字符（约 1200 字）裁剪的子集（约 380 KB）；TextMesh、信息面板、放大观察界面统一使用，不依赖 Windows 字体，Andorid 构建可用。新增文案若含子集外汉字，重新生成字体即可（覆盖 `Assets/Scripts/**/*.cs` 与 `backend/content/*.json`）。
- **聚光灯**：每件展品一盏 `Spot`（无阴影、`range 7 m`、`spotAngle 48°`、`intensity 2.2`、暖白），位置在展台前上方 2.9 m，照向模型中部；`ExhibitManager.Update` 每 0.25 s 只点亮离相机最近的 `maxActiveSpotlights = 4` 盏，其余关闭。
- **转台**：默认 `turntableRpm = 0.8`（约 4.8°/s）；`Turntable.activeRadius = 9 m`，更远的展品停转（远处小件看不清转动，同时省性能）。

### 6.3 视觉引导（`ExhibitSignage`）

- **入口总导览牌**：入口右侧 (3.15, 地面, -53.35)、朝入口斜摆 38° 的立式灯箱牌（底座 + 立柱 + 1.8 m × 1.24 m 牌面 + 琥珀竖条）：`EXHIBITION GUIDE · 展厅导览` / `宁波博物馆 · 虚拟展厅` / `19 件展品 · 5 条展线 · 建议自南向北逐线参观` / 五条展线目录 / 底部操作提示（按 E / 扳机 查看、数字键 1-9 传送、Tab 鼠标导航）。
- **展线吊牌**：每条展线第一排前上方 (x = 展线 x, 地面 + 2.62 m, z = -48.65) 的 2.2 m × 0.60 m 深色吊牌，两根细吊杆向上延伸 1.8 m；内容为琥珀色编号（01–05）+ 白色主题 + 灰色「N 件展品 · 说明」。入口抬头即可分辨五条展线，走近后吊牌在头顶上方不遮挡展品。
- 所有导视牌均为静态世界空间网格，无碰撞体、无阴影、共享 3 个材质；`ExhibitManager` 每轮加载完在 `_Exhibits/_ExhibitSigns` 下重建，`ClearExhibits` 一并清理。

### 6.4 Neo3 性能 / 可读性 / 交互可用性

| 维度 | 已做处理 |
| --- | --- |
| 碰撞体 | 19 件展品的逐网格 `MeshCollider`（`silver_pagoda` 单件 319 个）→ 每件 1 个 `BoxCollider` + 展台 1 个简化 `BoxCollider`；拾取与行走阻挡不变，物理查询数量从数百降到 38 |
| 实时光源 | 聚光灯只点亮最近 4 盏、无阴影、短射程；`QualitySettings.pixelLightCount = 4` 时不会因 19 盏灯互相抢占导致明暗跳动 |
| 材质与阴影 | 展台 / 台面 / 铭牌 / 导视共享 6 个材质并开启 GPU Instancing；牌面、展台关闭投影 |
| 转台 | 观众 9 m 外停转；信息面板 / 放大观察时照旧暂停 |
| 可读性 | 铭牌名称字身约 9–11 cm、副行约 5 cm，牌面深底浅字 + 琥珀衬边高对比；吊牌主题字身约 12 cm；导览牌标题约 12 cm；全部使用打包字体，不依赖 OS 字体；世界空间文字在头显内同样可见 |
| 交互 | 准星提示条下移避开铭牌；高亮只作用于模型且幅度减弱（不再整座展台发白）；信息面板显示件序与已看进度；导览牌 / 吊牌给出「按 E / 扳机 查看」提示 |
| 仍待真机验证 | APK 构建体积（字体 +0.38 MB）、Neo3 上 4 盏聚光灯 + 19 件展品的帧率与发热、XR 手柄 `rayOrigin` 实际指向；OnGUI 信息面板在头显内不可见（后续换世界空间面板） |

## 7. 文件与截图索引

- 运行时脚本：`UnityVR/Assets/Scripts/Exhibits/ExhibitModels.cs`、`ExhibitCache.cs`、`ExhibitManager.cs`、`ExhibitStyle.cs`、`ExhibitSignage.cs`、`Turntable.cs`、`ExhibitInfo.cs`、`ExhibitInteractor.cs`、`ExhibitInfoPanel.cs`、`ExhibitInspectController.cs`
- 字体资源：`UnityVR/Assets/Resources/Fonts/NB9Sans.ttf` + `.meta`
- 编辑器验证：`UnityVR/Assets/Editor/GltfSpike.cs`
- 依赖：`UnityVR/Packages/manifest.json`（`com.unity.cloud.gltfast: 6.0.1`、XRI 2.0.0、PICO SDK 2.5.3 内嵌）
- 文档相关截图：`docs/images/gltf-spike-sedan_chair.png`、`gltf-spike-bamboo_brushpot.png`、`exhibit-manager-play.png`、`exhibit-hall-layout.png`、`exhibit-preset-focus.png`、`exhibit-info-panel.png`、`exhibit-inspect-mode.png`

## 7. 实时拆解（T12，正式交付形态）

> 5 件可拆解装配（T11 5/5）统一按 **Unity 实时拆解** 交付：Blender 分件 → `*_explode.glb` + `*_explode_meta.json` → `ExhibitDisassemblyController` 按 `explode_factor` 实时驱动；mp4 仅本地预览、不入库。

### 7.1 数据与资产

- 位置：`assets/models/<id>/<id>_explode.glb` 与 `<id>_explode_meta.json`（5 件：`silver_palace`、`silver_pagoda`、`sedan_chair`、`bamboo_deer_cup`、`celadon_chicken_ewer`）。
- 前四件由 `assets/models/_tools/export_explode_unity.py` 从各自 `*_explode.blend` 只读导出：遍历部件/层级节点，按 `explode_factor=0..1` 采样拟合 `window_start / window_width / easing`（`ease_out` / `smoothstep` / `linear` / `ease_in`），记录 Unity 局部位移向量、部件面数、高亮节点、标注文本与关键帧；`celadon_chicken_ewer_explode_meta.json` 由 `build_explode.py` 直接生成（`stages` + `axis/distance_m` 格式，控制器兼容两种格式）。
- glb 仅含模型节点（`SP_*`/`ST_*`/`SC_*`/`BD_*`/`CE_*` 部件 + 必要空物体层级 + `HL_*` 高亮节点），不含相机/灯光/背景/标注文字。节点统计：银殿 90 节点 / 21,464 面，银塔 340 / 21,152，万工轿 102 / 23,039，卧鹿杯 18 / 30,620，鸡头壶 23 / 28,216。
- 坐标系：导出 `export_yup=True`（glTF Y-up）。glTFast 将 glTF 转为 Unity 时翻转 X 轴，控制器用 `GltfToUnity(x,y,z)=(-x,y,z)`；鸡头壶 CE meta 为 Blender Z-up，用 `BlenderToUnity(x,y,z)=(-x,z,-y)`。位移基于加载后节点 `localPosition` 记录基位，避免层级差异。

### 7.2 `ExhibitDisassemblyController.cs`

- 文件：`UnityVR/Assets/Scripts/Exhibits/ExhibitDisassemblyController.cs`、`ExhibitExplodeMeta.cs`；`ExhibitUIAutoSetup` 在 `SampleScene` 自动挂到 `_VR_Player` 并注入 `panel/interactor/view/router`，无需改场景文件。
- 入口：展品信息面板底部在「放大观察」下新增「**结构拆解（实时）**」按钮（仅当 5 件存在 `*_explode.glb` + meta 时显示）。点击后关闭面板、暂停转台、禁用拾取与第一人称，实例化 `_ExplodeModel` 并隐藏原 `Model`；退出恢复原模型/相机/控制并 `Scan()`。
- 驱动：每帧计算 `ef`（时间轴或外部 `SetExplodeFactor`），对每个 moving 节点：`localPosition = base + delta × dist_scale × ease(clamp01((ef - window_start)/window_width))`；未移动/固定节点自动跳过；支持空物体父级带动子级（银塔 `Tier_7..2`、`Finial`、`Chains`）。
- 高亮：加载时 `HL_*` 一律隐藏，`ef > 0.90` 自动显示（meta `highlights` 仅作清单；材质/发光沿用 glb 内 `M_Highlight_*` 或自发光材质）。
- 标注：`ef > 0.86 && label_visible` 时在 OnGUI 叠加层显示 meta `labels` 文本卡片，并用琥珀引线连到锚点屏幕投影；角色裁切/位置已在 5 件验证帧对齐。
- 时间轴：从 meta `animation` 读取 fps/frame_start/frame_end/keyframes（CE 无 keyframes 时用内置 360 帧/12 s 曲线）；默认进入自动播放一遍，提供播放/暂停（Space）、复位（R）、进度滑块（拖动即暂停并实时刷新）、标注开关（L）、鼠标左键旋转/滚轮缩放、Esc 或右上角关闭。公开接口：`Begin(ExhibitInfo)`、`End()`、`Play()`、`Pause()`、`ResetPlayback()`、`SetExplodeFactor(float)`、`CanDisassemble(id)`、`DistScale`、`HighlightStrength`、`LabelVisible`、`CurrentMeta`。
- 事实语义：鸡头壶 `fact_note` 已注明「一体铸造、盘口无盖；结构分区示意，非实际装配」，面板/控制器直接显示该说明，不出现可分件拆卸/拆装表述。

### 7.3 验证与已知限制

- 静态编译检查：用 Unity 2022.3.62f3c1 自带引用程序集（`UnityEngine.*Module`、`glTFast.dll`）+ Roslyn `csc` 对 `ExhibitDisassemblyController.cs` / `ExhibitExplodeMeta.cs`（桩类型）与修改后的 `ExhibitInfoPanel.cs` 编译通过，无语法/API 错误；5 件 glb 魔数 `glTF`、meta 的 parts/highlights 节点名与 glb 节点 100% 对齐。
- **阻塞**：本机 Unity 编辑器（PID 23584）已打开 `UnityVR` 工程，Unity 不允许同工程再开 batchmode，因此未能在本轮执行真实工程全量 batchmode 编译与 Play 模式验证；需在已打开的编辑器中等待脚本刷新后，按以下项手测：面板「结构拆解（实时）」→ 5 件逐一进入、播放/拖动/复位/关闭、观察高亮与标注、Console 无 error（后续可补 Play 自动化）。
- 已知限制：控制器 UI 为 OnGUI（编辑/桌面演示可见，VR 头显不显示，与 T7/T8 现状一致）；字体使用 `NB9Sans`，如新标注字的子集未覆盖需重生成字体；成功实例化的 `GltfImport` 未 Dispose（同 `ExhibitManager` 教训，退出时仅 Destroy 实例，重复进入会重新加载）；真机 PICO 打包未测；`speed`/`hold_time`/`reset_time` 等 Blender 属性仅存在于 meta `default_params`，Unity 以帧关键帧时间轴为准，未暴露逐项调参 UI。

## 8. 分批按需加载与展线分区（T19）

- **策略**：`ExhibitManager` 新增 `enableBatching=true`（可关闭回退旧全量行为）、`batchSize=7`（计划 Q8 范围 6–8）、`batchLoadRadius=12m`、`batchUnloadRadius=20m`（滞回）。清单就绪后按观众初始位置（`_VR_Player`，回退 `Camera.main`/`fallbackPosition`）到展品 `position` 的距离排序，每 7 件划为一批（19 件→3 批：7/7/5；批次边界按入口视角由近到远）；**首批（最近 7 件，约入口 1–2 排）在加载阶段立即实例化**，其余批次仅在 `Update` 每 0.35 s 检查中满足「该批最近展品距离 ≤ `batchLoadRadius` 或为当前最近批次」时按需串行加载（先查缓存/跨版本复用，再联网下载，复用 `LoadOne`）；下载缓存逻辑不变。
- **卸载**：离开某批超过 `batchUnloadRadius` 且该批不是当前最近批次时销毁 `Exhibit_<id>` 实例（保留 `ExhibitCache` 本地文件，重新进入可快速实例化），并清理已销毁聚光灯引用；**卸载保护**：该批任一展品若正处于信息面板打开、放大观察（`ExhibitInspectController.IsInspecting`）或实时拆解（`ExhibitDisassemblyController.IsActive`），整批延迟卸载并输出 `[Exhibit] 延迟卸载批次…` 日志，避免控制器空引用。
- **状态/日志**：公开 `BatchCount`、`LoadedBatchCount`、`VisibleBatchIndex`、`BatchSummary`（如「已加载 7/19 · 批次 1/3 · 最近批次 1」）；Console 输出 `[Exhibit] 分批计划 batchSize=7 batches=3 loadRadius=12m unloadRadius=20m`、`[Exhibit] 批次加载 batch=… 本批成功=… 新增=… 累计加载=… 耗时=…s`、`[Exhibit] 批次卸载 batch=… removed=…`；`Status` 显示当前批次与已加载件数。导视牌仍按完整清单生成，不依赖全部批次已实例化。
- **与 T12 协作**：`ExhibitDisassemblyController`/`ExhibitInspectController` 的引用节点在保护窗口内不会被卸载；退出后再移动离开才会触发卸载。
- **后端换展预设**：保持既有 `GET /exhibitions/presets`、`POST /exhibitions/switch` 契约与 `presetsPath`/`switchPresetPath` 字段；`ExhibitManager` 新增 `FetchPresetsJson(Action<string>)` 与 `SwitchPreset(string presetId, Action<bool>)` 协程（POST `{"preset": id}`，成功后 `StartLoad()` 重新拉清单，版本变化后旧批次实例清理、同 URL 模型仍走跨版本缓存复用）；预设切换 UI 按钮未接（可选 UI 未做），可由 T20/后续面板直接调用。
- **验证**：用 Unity 2022.3.62f3c1 引用程序集 + Roslyn `csc` 对 `Assets/Scripts/Exhibits/*.cs`、`Player/*.cs`、`Interaction/*.cs`、`UI/PanoramaHUD.cs` 全量静态编译通过（含新增 T19/T12 脚本，0 error）；`ExhibitModels.cs` 新增 `ExhibitPresetSwitchResponse`。**阻塞同 §7.3**：本机 Unity 编辑器（PID 23584）占用 `UnityVR` 工程，无法并行 batchmode，因此未做 Play 模式实测；待在已打开编辑器刷新脚本后验证首批 7 件加载、走近第二批/第三批、远离卸载、拆解中拒绝卸载、切预设重新拉清单（`[Exhibit]` 日志与 `LoadedCount`）。
- **已知限制**：批次按入口距离排序而非按展线名称分区（展线归属仍由 `ExhibitSignage.LaneOf` 计算）；`maxConcurrentLoads` 仍为串行占位；未做运行中 HUD 批次文字（`BatchSummary` 已暴露）；后端起服/换展预设文件校验与服务端批次字段留待 T20。

## 9. 展板贴图与场景布置（T15 剩余项）

- **牌面贴图（已完成）**：`tools/generate_panel_textures.py` 读取 `backend/content/exhibits.json` 的 `panels[]`（version 6，文案不改）生成 12 张 1024×682 PNG 到 `UnityVR/Assets/Textures/Panels/<panel-id>.png`（附 `.meta`，`maxTextureSize=1024`、sRGB）；深色渐变底 + 琥珀竖条/细线 + 项目字体 `NB9Sans.ttf` 标题/正文 + 顶部 `P01 / 12` 页码 + 底部事实说明；`docs/images/panels/panels-overview.png` 为 4×3 总览预览（PNG 均走 LFS）。复现：`D:\Program\Python\Python313\python.exe tools\generate_panel_textures.py`（需 Pillow）。
- **场景布置脚本（已写并静态编译，尚未在场景执行）**：`UnityVR/Assets/Editor/PanelBoardSetup.cs`（附 `.meta`），菜单 `Tools/宁波博物馆/⑧ 布置展板（12 块）` / `⑧b 移除展板`：
  - 从 `../backend/content/exhibits.json`（相对仓库根）读取 `panels[]`，创建根 `_VR_Panels`（幂等：仅重建该固定根节点），下挂 12 个 `Panel_<id>`；
  - 每个展板：`Board`（Unity Quad，移除 Collider；本地绕 Y 旋转 180°，使可见正面法线为本地 +Z，再套 `rotation` 后面向大厅内侧）材质 `Assets/Materials/Panels/M_Panel_<id>.mat`（Standard，贴图 `Assets/Textures/Panels/<id>.png`，`enableInstancing`）；`Frame` 薄边框/背板（Cube，移除 Collider，本地 z=-0.022，尺寸宽高各 +0.07 m、厚 0.03 m）材质 `M_Panel_Frame.mat`；无碰撞、关闭投影/受影，避免阻挡漫游与射线拾取；
  - 贴图加载 `Assets/Textures/Panels/<id>.png`（不使用 Resources，不修改 `exhibits.json`/后端契约）；面板尺寸取 `width/height`（1.8×1.2 m），位置/朝向取 `position/rotation`。
- **12 块对照表**（来自 `exhibits.json` version 6）：

| id | 标题 | 关联展品 | position | rotation | 尺寸 |
| --- | --- | --- | --- | --- | --- |
| p01-intro | 展厅导览 | — | (-6.0, 1.6, -50.8) | (0,0,0) | 1.8×1.2 |
| p02-bronze | 青铜器：羽人竞渡与神人车马 | bronze_yue_rowing | (-13.5, 1.6, -47.0) | (0,90,0) | 1.8×1.2 |
| p03-celadon-jar | 西晋越窑：堆塑罐与鸡头壶 | celadon_stack_jar | (-13.5, 1.6, -42.5) | (0,90,0) | 1.8×1.2 |
| p04-celadon-tea | 唐五代越窑：秘色与茶器 | celadon_lotus_cup_saucer | (-13.5, 1.6, -38.0) | (0,90,0) | 1.8×1.2 |
| p05-celadon-pillow | 唐越窑：绞胎灵芝纹伏兽脉枕 | celadon_pillow | (-13.5, 1.6, -33.5) | (0,90,0) | 1.8×1.2 |
| p06-changsha | 唐长沙窑：褐彩鱼藻纹执壶 | changsha_ewer | (13.5, 1.6, -46.0) | (0,-90,0) | 1.8×1.2 |
| p07-silver | 南宋银器：天封塔地宫瑰宝 | silver_palace | (13.5, 1.6, -38.0) | (0,-90,0) | 1.8×1.2 |
| p08-hemudu | 河姆渡文化：木屐与鹰形陶豆 | wood_clog | (13.5, 1.6, -31.0) | (0,-90,0) | 1.8×1.2 |
| p09-sedan | 万工轿：宁波十里红妆 | sedan_chair | (-4.0, 1.6, -27.8) | (0,180,0) | 1.8×1.2 |
| p10-bamboo | 明清竹刻：圆雕与浅刻 | bamboo_brushpot | (4.0, 1.6, -27.8) | (0,180,0) | 1.8×1.2 |
| p11-visit | 参观与交互指引 | — | (0.0, 1.6, -50.8) | (0,0,0) | 1.8×1.2 |
| p12-credits | 素材来源与致谢 | — | (6.0, 1.6, -50.8) | (0,0,0) | 1.8×1.2 |

  （分布：南入口 3 块 p01/p11/p12、西侧 4 块 p02–p05、东侧 3 块 p06–p08、北侧 2 块 p09–p10；p01/p11/p12 无关联展品。）
- **校验与阻塞**：12 张 PNG 均为 1024×682、90–108 KB、`git check-attr filter` 为 `lfs`，文案由脚本直接取自 JSON；`PanelBoardSetup.cs` 用 Roslyn `csc` + Unity 2022.3.62f3c1 的 `Managed/UnityEngine.dll`、`Managed/UnityEditor.dll` 静态编译通过（DLL OK，无 error CS）。**本机 Unity 编辑器 PID 23584 正打开 `UnityVR` 工程，无法 batchmode/自动执行菜单，因此 `SampleScene.unity` 未被修改，也未做 Play 验证**；待在已打开编辑器刷新脚本后执行菜单 ⑧，按 Game 视图确认 12 块牌面朝向（本地 +Z 正面是否朝向大厅）、与门洞/楼梯/展品/吊牌无遮挡，再保存场景并 Play 回归（T12 拆解 + T19 分批加载 + 20 件/12 板显示）。
- **回退**：`Tools/宁波博物馆/⑧b 移除展板` 删除 `_VR_Panels`；贴图/脚本/材质均在 Assets 下可单独删除或 git 回退；未改旧场景前 `SampleScene.unity` 保持基线。
