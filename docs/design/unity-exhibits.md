# Unity 展品系统：glTF 加载、清单缓存与交互（T5–T8）

> 合并自原 `gltf-loading-spike.md`、`exhibit-manager.md`、`exhibit-interaction.md`、`exhibit-inspect.md`（2026-12-16 文档整理）。
> 当前环境：Unity **2022.3.62f3c1** · glTFast **6.0.1** · 目标设备 PICO Neo3（PICO SDK 2.5.3 内嵌）。
> 相关源码：`UnityVR/Assets/Scripts/Exhibits/`、`UnityVR/Assets/Editor/GltfSpike.cs`、`PicoXrSetup.cs`；头显置顶着色器 `UnityVR/Assets/Resources/Shaders/ExhibitOverlayUI.shader`；后端契约见 [API.md](../API.md) §2。

## 1. 现状总览

`SampleScene` 运行时由 `[RuntimeInitializeOnLoadMethod]` 自动创建/挂载展品系统，**不修改场景文件**（登录场景已移除，`SampleScene` 是唯一启用场景）：

```text
GET {baseUrl}/exhibits  ──►  ExhibitManager + ExhibitCache（本地缓存/跨版本复用）
                                  ├─ glTFast 6.0.1 加载 glb → 展示尺寸分档 + 四种展台 + 斜面铭牌
                                  │                           + 聚光灯（按距离点亮）+ 单盒碰撞体 + Turntable + ExhibitInfo
                                  ├─ ExhibitLighting → 环境光 / 大厅灯亮度 / 相机随动补光（总像素光预算 4 盏）
                                  ├─ ExhibitSignage → 入口导览牌 + 五条展线吊牌（世界空间文字，NB9Sans 字体）
                                  └─ ExhibitInteractor（射线拾取/高亮）→ ExhibitInfoPanel（面板）
                                                                         ├─ ExhibitWorldUI（头显世界空间信息卡 / 提示 / 观察条）
                                                                         └─ ExhibitInspectController（放大观察/取出模式，左右 + 上下旋转）
```

- 清单字段与 `/exhibits`、`/assets/{path}`、`/exhibitions/presets|switch` 契约见 [API.md](../API.md) §2；
- 当前清单 `backend/content/exhibits.json` 为 version 8（31 件主展品 = 19 件宁波五条展线 + 12 件圆明园兽首北侧专题区，另 12 块展板），7 个换展预设与 5 批 7/7/5/7/5 见 `backend/content/`；
- 展陈样式、导视与 Neo3 适配见本文 §6，头显端交互迁移与灯光调参见 §6.5；实测截图：`docs/images/gltf-spike-*.png`、`exhibit-manager-play.png`、`exhibit-hall-layout.png`、`exhibit-preset-focus.png`、`exhibit-info-panel.png`、`exhibit-inspect-mode.png`、`exhibit-lighting-entrance.png`、`exhibit-lighting-close.png`、`exhibit-inspect-pitch.png`、`exhibit-guide-board.png`、`exhibit-lane-banner.png`、`exhibit-worldui-prompt.png`、`exhibit-worldui-panel.png`、`exhibit-worldui-inspect.png`、`exhibit-vr-menu.png`、`exhibit-vr-inspect-hint.png`、`t27-unity-audio-desktop.png`、`t27-unity-audio-vr.png`；全键位映射与性能优化见 §6.6。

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
4. 按展陈规范摆放（详见 §6）：主展品按 `varyDisplayScale` 叠加展示尺寸倍率（大件 1.10–1.26、小件 0.78–0.90，统一保底降为 0.40 m，最多 1.8 倍）；展台按 `varyPedestals` 稳定分配四种造型（圆台 / 方形阶梯台 / 宽矮鼓台 / 高脚细柱台，高 0.58–1.10 m，半径按台型与实际 footprint 计算）+ 前倾 36° 的铭牌（琥珀衬边 + 深色牌面，名称过长自动折两行，第二行「编号 · 年代 · 类型」）+ 一盏暖白斜照聚光灯（默认每件一盏，`maxActiveSpotlights = 3` 只点亮离观众最近的 3 盏，最近一盏投柔和阴影；第 4 盏是 `ExhibitLighting` 挂在相机下的弱随动补光，总像素光保持 4 盏）+ `Turntable`（默认 0.8 rpm，观众 9 m 外自动停转）；特别展 69 件同样混搭四种展台，展示目标长边按名称/类别分为 0.78–1.40 m 三档；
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
| `ExhibitLighting.cs` | 展厅灯光统一调节：环境光（略冷）、`InteriorLights` 大厅灯缩放与暖调着色、相机随动弱补光 `_ViewerFill`（冷白）、放大观察时增强补光（§6.5） |
| `ExhibitWorldUI.cs` | 头显端世界空间 UI：信息卡 / 准星提示条 / 放大观察标题与提示（仅 XR 模式懒构建，材质用 `NB9/OverlayUI` 置顶） |

Inspector 字段：`baseUrl`、`requestTimeoutSeconds`、`loadOnStart`、`maxConcurrentLoads`（预留）、`createPedestals`、`pedestalHeight`、`varyPedestals`、`varyDisplayScale`、`turntableRpm`、`addColliders`、`minDisplayExtent`、`maxDisplayBoost`、`plaqueWidth`、`plaqueTilt`、`addSpotlights`、`maxActiveSpotlights`、`spotlightIntensity`、`spotlightRange`、`spotlightAngle`、`fallbackPosition`、`fallbackScale`。只读状态：`Status`、`CurrentVersion`、`TotalCount`、`LoadedCount`、`FailedCount`、`IsRunning`。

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

**已知限制**：`maxConcurrentLoads` 目前为顺序占位；PICO 真机打包与性能实测未做（见 §6.4）；展板文案（`/panels`）已由导览牌 / 展线吊牌承载主题，12 块展板的独立贴图展示仍在 T15。

## 4. 射线拾取 + 信息面板（T7）

| 能力 | 实现 |
| --- | --- |
| 对准检测 | `ExhibitInteractor` 每帧从主相机（或可选 XR 手柄 `rayOrigin`）发 `Physics.Raycast`（默认 8 m），命中向上找 `ExhibitInfo`；未命中时按视线夹角 ≤ 8° 兜底（视线无遮挡） |
| 高亮 | 只对展品本体（`Model` 下的 `Renderer`）用 `MaterialPropertyBlock` 叠加暖色：glTFast 材质写 `baseColorFactor` / `emissiveFactor`（`_EMISSION`），Standard 写 `_Color` / `_EmissionColor`；移开 `SetPropertyBlock(null)` 恢复，不改共享材质。**不再高亮展台 / 台面 / 铭牌**（旧版会把整座展台和铭牌染白） |
| 提示与选中 | 桌面提示条「按 E / 扳机 查看 · 展品名」改为**底部居中胶囊**（与门禁 `PanoramaHUD` 提示同款同位置：宽 `min(w-48, 520)`、高 40、底边距 156、深色底 + 琥珀细边 + 左侧 4 px 琥珀竖条，不再压在准星下方遮住展台铭牌）；头显端（XR 模式）改用 `ExhibitWorldUI` 的世界空间提示条「扳机  查看 · 展品名」（同一胶囊样式，相机前 1.05 m、下方 0.40 m 避开铭牌）。`E` / `F`（桌面）、鼠标左键（锁定视角时）或手柄扳机（`PlayerInputRouter.Active.InteractDown`）触发 `Selected` 事件 |
| 信息面板 | 桌面：`ExhibitInfoPanel` OnGUI 右侧卡片（深色半透明底 + 细边框 + 左侧 5 px 琥珀竖条 + `NB9Sans` 字体），卡片宽 `min(w-92, 560)`，按 0.72 画幅统一缩放字号（eyebrow 12.5 / 标题 28 / meta 14 / 正文 15.5 / 提示 12.5 / 主按钮 15）与网格化间距（左右 34 px、顶部 26 px、段间 16–18 px、标题-副题 8 px）：顶行左 `EXHIBIT 07 / 19 · 已看 3 / 19`（件序与本次已浏览件数）右「关闭」描边按钮（悬停提亮）；标题（过长自动折行）/ `年代 · 类型` / 分隔线 / 3 px 琥珀竖条 + 「简介」小标签 / 简介正文（按内容自动撑高）/ 分隔线 / 提示 `提示：教学示意性复刻，非馆藏真品 · 按 E / 扳机 放大观察 · Esc 关闭` / 底部整宽琥珀主按钮「放大观察」（悬停提亮）；整体在顶部 HUD 与底部导航栏之间垂直居中。头显：`ExhibitWorldUI` 世界空间信息卡（挂在主相机下、相机前 1.15 m，`1040×620 × 0.0011`，底色 alpha 0.985，标题 46 / meta 25 / 正文 25 / 提示 21 / 按钮 27），底部琥珀条「扳机  放大观察    ·    B  关闭」，材质用 `NB9/OverlayUI`（`ZTest Always`）避免被近处展品遮挡 |
| 收起 | 桌面：关闭按钮、`Esc` 或再次交互键；头显：`B`（`JumpDown` 边沿；扳机仍由 `ExhibitInteractor` 用于进入放大观察）；`Show()` 暂停该展品转台，`Hide()` 恢复 |
| 挂载 | `ExhibitUIAutoSetup`（`[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`）：仅 `SampleScene` 且存在 `_VR_Player` 时挂 `ExhibitInteractor`，新建 `_ExhibitUI`（`ExhibitInfoPanel` + `ExhibitWorldUI`）并统一注入 `router / view / panel / interactor / inspect` 引用，不改场景文件；`ExhibitWorldUI` 仅在 XR 模式首次需要时懒构建，切回桌面自动隐藏 |

关键参数（`ExhibitInteractor`）：`distance=8`、`assistAngle=8°`、`highlightColor=#FFAD38`、`highlightIntensity=0.10`、`highlightTint=0.06`。

验证（2026-12-16，Unity 2022.3.62f3c1 Play，后端 v6 联调 + `ScriptedInputProvider` 模拟 XR）：缓存进入 `成功=19`；把相机移到青瓷堆塑罐前约 1.8 m 调 `Scan()` → `Current=celadon_stack_jar`、`displayIndex=3/19`、`lane=0`、`Prompt=按 E / 扳机 查看 · 青瓷堆塑罐` 并出现轻微暖色高亮（展台、铭牌保持原色）；`Select()` → 面板显示 `EXHIBIT 03 / 19 · 已看 1 / 19`、转台暂停；`Hide()` → 恢复；Console 0 error。XR 模拟：`mode=XR` 时提示变 `扳机  查看 · 越窑绞胎灵芝纹伏兽脉枕`（截图 `exhibit-worldui-prompt.png`），单帧扳机脉冲后 `InfoCanvas=True`（截图 `exhibit-worldui-panel.png`，文字正常），再脉冲进入放大观察（`exhibit-worldui-inspect.png`）；切回桌面后 `worldUI.visible=False`、OnGUI 面板照常。

**已知限制**：桌面端 OnGUI 在 VR 头显内不可见，头显端已由 `ExhibitWorldUI` 世界空间 Canvas + `NB9/OverlayUI` 置顶着色器承接（信息卡 / 提示 / 观察标题与操作条；头显内按钮仅作提示，靠扳机 / B 操作，未接入手部射线点击；特别展条目的信息卡在简介后追加许可/来源/署名并使用特别展许可提示，若条目带 `teaching_label`（第 15 项 8 件）则提示行直接显示该教学边界标注（桌面信息面板/头显世界空间信息卡一致，自由换展时随 `InfoSnapshot`/换展目录同步保留），放大观察底部条补充「特别展 · 许可」说明）；真机未实测（见 §6.5）；glTFast 的 `_EMISSION` 变体打包时可能被剔除（届时退化为颜色 tint）；与门交互共用 `E` 键但距离互不冲突（XR 下门禁与展品共用扳机，由距离/朝向决定命中对象）。

## 5. 放大观察（「取出」模式，T8）

1. **入口**：选中展品、面板打开时再按交互键（`E` / `F` / 扳机）或点面板底部「放大观察」按钮；头显端为扳机（`ExhibitInteractor` 在面板显示时收到 `InteractDown` 即调用 `Begin`）。
2. **进入（约 0.42 s SmoothStep）**：关闭面板、暂停转台、禁用 `ExhibitInteractor` 与 `FirstPersonController`；把展品 `Model` 移到相机前方观察位（按 FOV 与包围盒自适应，`fitMargin=1.5`，距离夹在 0.28–1.2 m；青瓷堆塑罐实测约 0.59 m）；包围盒半径超过 `maxObserveRadius=0.32 m` 的大件（如万工轿）等比缩小观察；**暂隐该展品下除 `Model` 外的渲染器（展台、台面、铭牌）**，避免移到眼前后原位置残影透出，退出 / 禁用时恢复；全屏半透明黑遮罩 `dimAlpha=0.52`（0.76 → 0.62 → 0.52 逐次调亮，观察中模型不再发黑）；**锁定观察锚点** `viewOrigin / viewForward / viewRight`（进入瞬间的相机位姿），头显转头不拖拽展品。
3. **左右 + 上下旋转**：`RotationDelta() = Quaternion.AngleAxis(rotateY, Vector3.up) * Quaternion.AngleAxis(rotateX, viewRight)`，俯仰角 `rotateX` 夹在 `±pitchLimit`（默认 `90°`）。
   - 桌面：鼠标左键拖动（水平 = 左右，纵向 = 上下，`dragSensitivity=3.2`）；`A / D`、`← / →` 左右，`↑ / ↓` 上下（`keyRotateSpeed=110°/s`）。
   - 头显 / XR（`router.mode == XR` 或脚本注入 `overrideInput`）：右摇杆 `Active.Look`（`x` 左右、`y` 上下，按 `keyRotateSpeed` 连续旋转）；`FirstPersonController` 在 XR 模式不再读取 `Look`，避免转头视角与模型旋转冲突。
   - 公开接口：`AddRotation(yawDeltaDeg, pitchDeltaDeg)`、`InspectYaw / InspectPitch / InspectZoom`（脚本 / 测试用）。
4. **缩放**：桌面滚轮 / `W·S` / `PageUp·PageDown`；XR 左摇杆上下（`Active.Move.y`，`zoomSpeed=0.7`），范围 0.6–1.55 倍（`minZoom / maxZoom`），`wheelZoomStep=0.08`。
5. **界面**：桌面为 OnGUI（顶部 / 底部各加一条半透明暗带压住视线，中间全屏遮罩 `dimAlpha`）：顶部居中胶囊标题条「放大观察 · 展品名」（宽 `min(w-48, 600)`、高 36、距顶 24、深色半透明底 + 琥珀细边 + 左侧 4 px 琥珀竖条）、右上「返回」描边按钮（76×36、悬停提亮）、底部居中胶囊提示条「鼠标拖动 / A·D 左右旋转 · 鼠标上下 / 方向键上下 上下旋转 · 滚轮 / W·S 缩放 · E / 扳机 / Esc 返回」（宽 `min(w-48, 880)`、高 38、底边距 154），与信息面板同一视觉语言；头显为 `ExhibitWorldUI` 的世界空间标题条「放大观察 · 展品名」（相机前 1.1 m、上方 0.33 m、`960×76`）与底部提示「右摇杆  左右 / 上下旋转   ·   左摇杆上下  缩放   ·   扳机 / B  返回」（相机前 1.15 m、下方 0.33 m、`1120×76`），同一胶囊样式（深色底 + 琥珀细边 / 左侧琥珀竖条）。
6. **返回（约 0.35 s）**：`E / F / 扳机`、`B`（桌面 / XR 副按键）、`Esc` 或「返回」按钮 → 平滑恢复原 world 位姿与 `localScale`、恢复暂隐渲染器、恢复转台、重新启用拾取并 `Scan()`、恢复第一人称；面板保持收起、补光恢复。
7. **灯光配合**：进入观察时 `ExhibitLighting.SetInspecting(true)` 把相机随动补光提到 `fillIntensity × inspectFillScale`（0.34 × 2.2 ≈ 0.75，冷白 `(0.92, 0.94, 0.97)`），补足近处模型暗面、避免原弱补光下展品发闷；退出恢复 `0.34`。

文件：`ExhibitInspectController.cs`（状态机 Idle / Entering / Inspecting / Exiting，公开 `Begin(ExhibitInfo)` / `End()` / `AddRotation(...)` / `IsInspecting` / `CurrentInfo` / `StateName`）、`ExhibitInfoPanel.cs`（「放大观察」按钮）、`ExhibitInteractor.cs`（面板打开时交互键进入取出）、`ExhibitWorldUI.cs`（头显世界空间观察标题 / 提示）。

验证（2026-12-16，缓存 v6，桌面 + XR 模拟）：
- 桌面：选中 `celadon_pillow` → 面板显示 → 进入 `Entering` → `Inspecting`；`AddRotation(0, -45)` 后 `yaw=0 pitch=-45`、模型 `rot=(32.5, 230.4, 33.0)`（出现非零 X / Z 俯仰，截图 `docs/images/exhibit-inspect-pitch.png` 可见顶部纹饰）；`End()` 后 `Idle`、`hiddenRenderers=0`、提示恢复、补光回到 0.34。
- XR 模拟（`router.overrideInput = new ScriptedInputProvider(); router.mode = XR`）：单帧扳机脉冲 → 面板（信息卡显示）；再脉冲 → `Inspecting`（`InspectTitleCanvas / InspectHintCanvas = True`，截图 `exhibit-worldui-inspect.png`，展台铭牌已隐藏）；`xr_stick`（`look=(0.7,0.6)`、`move=(0,-0.5)` 约 0.45 s）→ `yaw=-100.1 pitch=-85.8 zoom=1.45`；`B`（`jumpPressed` 边沿）→ `Idle`、提示恢复、`hiddenRenderersOutsideModel=0`。

**已知限制**：头显端界面为世界空间条（标题 + 提示），不是可点击按钮；大件等比缩小观察（不改写清单 `scale`，返回恢复）；退出时 `Scan()` 依当前朝向重新判定高亮；桌面端 1–9 传送键在取出模式下仍可用（会改变相机位置；观察锚点已锁定，不再跟随相机）。

## 6. 展陈呈现、空间排版与 Neo3 适配（2026-12-16 优化）

### 6.1 五条展线（`backend/content/exhibits.json` version 8；下表为 19 件宁波展品，12 件兽首见北侧专题区）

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

- **展示尺寸与保底**：`varyDisplayScale = true` 时，主展品在清单 `scale` 上叠加展示倍率（如万工轿 1.16、银塔 1.26、铜钺 1.10、青瓷小杯/竹刻 0.78–0.84），有效保底降为 `min(minDisplayExtent, 0.40 m)`（最多 `maxDisplayBoost = 1.8` 倍），让大件与小件形成明显大小对比；特别展区按名称/类别分大/中/小三档，目标长边范围 0.78–1.40 m（基准 `targetMaxExtent = 1.15 m`）。铭牌与聚光按实际包围盒生成，原清单 `scale` 不改。
- **展台（四种造型）**：`ExhibitPedestalBuilder` 提供 `RoundClassic` 圆台、`SquareStepped` 方形阶梯台（暖石材台身 + 暖色展垫）、`WideDrum` 宽矮鼓台（蓝灰板岩台身 + 大直径台面，高约 0.58 m）、`TallSlim` 高脚细柱台（高约 1.10 m）；`PickStyle` 按展品 id/名称/类别稳定分配（大件优先宽矮台/方台，小件多配高脚台/圆台，12 件兽首四种轮换），`HeightFor` 控制 0.58–1.10 m 高低错落，`RadiusFor` 按台型与 footprint 计算半径（宽矮台 0.58–1.02 m、方台 0.42–0.88 m、高脚台 0.30–0.50 m、圆台 0.38–0.76 m，且始终 ≥ 半 footprint + 0.08 m）。材质共享缓存（`enableInstancing`），每座仍为 4 个层级子节点（`PedestalFoot/Body/Trim/Top`）+ 根节点 1 个 `BoxCollider`；主展区 `ExhibitManager` 与特别展区 `ExtendedExhibitManager` 共用。两个 `vary*` 开关可在 Inspector 关闭回退到旧版统一圆台/统一尺寸。
- **铭牌**：整块挂台前缘、后仰 `plaqueTilt = 36°` 的斜面牌，上沿搭在展台前缘（不埋进台体）；琥珀色衬边（宽高各 +28 mm）+ 深色牌面；名称与「编号 · 年代 · 类型」两行居中，字号按牌宽自适应：单行被压到量得高度 < 0.09 时自动拆成均衡两行，16 个字的名称也能在 0.84 m 牌宽内清晰可读；所有铭牌宽 `plaqueWidth = 0.84 m`（或展台直径，取小）。
- **字体**：`Resources/Fonts/NB9Sans.ttf` —— 思源黑体（Noto Sans SC，字重 500）按清单文案 + 全工程脚本出现的字符（约 1230 字）裁剪的子集（约 385 KB）；TextMesh、信息面板、放大观察界面与头显世界空间 UI 统一使用，不依赖 Windows 字体，Android 构建可用。新增文案若含子集外汉字，重新生成字体即可（覆盖 `Assets/Scripts/**/*.cs` 与 `backend/content/*.json`）。
- **聚光灯**：每件展品一盏 `Spot`（`range 9 m`、`spotAngle 50°`、`intensity 2.8`、暖白 `(1, 0.89, 0.78)`），布置在展台**左前上方**（x 偏移 `max(0.42, 半径 × 0.52)`、高度 `topY + 2.75 m`、展台前 `半径 + 0.85 m`），斜向下照向模型中部形成明暗层次；**仅离观众最近的一盏开启柔化阴影**（`LightShadows.Soft`、`shadowStrength 0.62`、`shadowBias 0.05`、`shadowNormalBias 0.4`），其余聚光关闭投影以控制开销；展台台身与台面开启投影（`shadowCastingMode On`），铭牌 / 导杆 / 导视牌不投影。`ExhibitManager.Update` 每 0.25 s 只点亮离相机最近的 `maxActiveSpotlights = 3` 盏，其余关闭；第 4 盏像素光预算留给 `ExhibitLighting` 的相机随动补光（详见 §6.5）。
- **转台**：默认 `turntableRpm = 0.8`（约 4.8°/s）；`Turntable.activeRadius = 9 m`，更远的展品停转（远处小件看不清转动，同时省性能）。

### 6.3 视觉引导（`ExhibitSignage`）

- **入口总导览牌**：入口右侧 (3.15, 地面, -53.35)、朝入口斜摆 38° 的立式灯箱牌（底座 0.86×0.07×0.48 + 立柱 0.16×0.72×0.12 + **1.92 m × 1.44 m** 牌面 + 左侧琥珀竖条），版面按左右 0.17 m 留白、顶部 0.135 m 起排并放大标题与行距：`EXHIBITION GUIDE · 展厅导览` / `宁波博物馆 · 虚拟展厅` / `19 件展品 · 5 条展线 · 建议自南向北逐线参观` / 分隔线 / 五条展线目录（`lineSpacing 1.24`）/ 底部两行操作提示「对准展品按 E / 扳机 查看 · 数字键 1-9 传送 / Tab 鼠标导航」；牌面加高加大后入口 3 m 外即可读清目录（截图 `exhibit-guide-board.png`）。
- **展线吊牌**：每条展线第一排前上方 (x = 展线 x, 地面 + 2.62 m, z = -48.65) 的 2.2 m × 0.60 m 深色吊牌，两根细吊杆向上延伸 1.8 m；内容为琥珀色编号（01–05）+ 白色主题 + 灰色「N 件展品 · 说明」。入口抬头即可分辨五条展线，走近后吊牌在头顶上方不遮挡展品。
- 所有导视牌均为静态世界空间网格，无碰撞体、无阴影、共享 3 个材质；`ExhibitManager` 每轮加载完在 `_Exhibits/_ExhibitSigns` 下重建，`ClearExhibits` 一并清理。

### 6.4 Neo3 性能 / 可读性 / 交互可用性

| 维度 | 已做处理 |
| --- | --- |
| 碰撞体 | 19 件展品的逐网格 `MeshCollider`（`silver_pagoda` 单件 319 个）→ 每件 1 个 `BoxCollider` + 展台 1 个简化 `BoxCollider`；拾取与行走阻挡不变，物理查询数量从数百降到 38 |
| 实时光源 | 3 盏就近展品聚光（暖白斜照，仅最近一盏 Soft 阴影）+ 1 盏相机随动补光（冷白，共 4 盏，正好匹配 `QualitySettings.pixelLightCount = 4`）、短射程；大厅灯压暗到 0.51× 并偏暖 (1, 0.90, 0.78)、环境光调为略冷 (0.23, 0.245, 0.265)，暖主体与冷环境形成色温层次（§6.5） |
| 材质与阴影 | 展台 / 台面 / 铭牌 / 导视共享 6 个材质并开启 GPU Instancing；展台台身与台面开启投影（由最近一盏聚光灯投下柔和阴影），铭牌与导视牌不投影（`shadowCastingMode Off`） |
| 转台 | 观众 9 m 外停转；信息面板 / 放大观察时照旧暂停 |
| 可读性 | 铭牌名称字身约 9–11 cm、副行约 5 cm，牌面深底浅字 + 琥珀衬边高对比；吊牌主题字身约 12 cm；导览牌 1.92×1.44 m、标题约 15 cm、目录行距 1.24 倍，入口即可读清；全部使用打包字体，不依赖 OS 字体；世界空间文字在头显内同样可见；头显端信息卡 / 提示 / 观察条为世界空间 Canvas + `NB9/OverlayUI` 置顶 |
| 交互 | 准星提示条改为底部居中胶囊（桌面与门禁提示同位置，头显下移至相机下方 0.40 m）避开铭牌；高亮只作用于模型且幅度减弱（不再整座展台发白）；信息面板按网格排布并显示件序与已看进度；导览牌 / 吊牌给出「按 E / 扳机 查看」提示；头显端扳机选择 / 进入观察、右摇杆左右 + 上下旋转、左摇杆上下缩放、B 返回或关闭面板 |
| 仍待真机验证 | APK 构建体积（字体 +0.39 MB）、Neo3 上 4 盏像素光 + 最近一盏聚光灯 Soft 阴影（展台/台面投影）与 19 件展品的帧率与发热、XR 手柄按键映射与 `rayOrigin` 实际指向、`TrackedPoseDriver` 头部追踪、世界空间 UI（新位置：提示 y=-0.40、观察标题 +0.33 / 提示 -0.33）在头显内的清晰度与位置、`XRGeneralSettings.asset` 中 PXR Loader 初始化 |

### 6.5 灯光调优与头显端交互迁移（2026-12-16）

**灯光（`ExhibitLighting.cs` + `ExhibitManager` 参数）**

| 项 | 旧值 | 现值 |
| --- | --- | --- |
| 环境光 | Flat (0.48, 0.47, 0.44)，强度 1.3 | Flat **(0.23, 0.245, 0.265)**，强度 **1.0**（略偏冷，暖主体 / 冷环境对比；`tuneAtmosphere=false` 可关闭） |
| 大厅灯 `InteriorLights` 8 盏 Point | intensity 2.2（range 34 / 50），原色 (1, 0.95, 0.88) | × `interiorLightScale = 0.51` → **1.12**，并着色为暖调 `(1, 0.90, 0.78)`（`InteriorLights2F` 6 盏不变） |
| 展品聚光灯（`ExhibitManager`） | 最多亮 4 盏 × 2.2 / 7 m / 48° | 最多亮 **3** 盏 × **2.8 / 9 m / 50°**，色 `(1, 0.89, 0.78)`；左前上方斜照（x 偏移 `max(0.42, 半径 × 0.52)`、`topY + 2.75 m`、展台前 `半径 + 0.85 m`）；**最近一盏 `LightShadows.Soft`（`shadowStrength 0.62`）**，其余 `None` |
| 展台 / 台面阴影 | 不投影（`shadowCastingMode Off`） | `shadowCastingMode On`、`receiveShadows true`，由最近一盏聚光灯投下柔和落地阴影；铭牌 / 导杆 / 导视仍不投影 |
| 相机随动补光 `_ViewerFill`（新增） | — | Spot，局部位置 **(-0.14, 0.11, 0.02)**（相机左上偏侧），**70° / 12 m / 0.34**，冷白 `(0.92, 0.94, 0.97)`，无阴影、Auto，挂在主相机下 |
| 放大观察时补光 | — | × `inspectFillScale = 2.2`（≈ **0.75**，增强补足近处暗面），退出恢复 |
| 像素光总数 | 4 | 仍为 4（匹配 `QualitySettings.pixelLightCount = 4`） |

- 实现：`ExhibitLighting` 由 `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` 在 `SampleScene` 自动创建（`_ExhibitLighting`），`Start` 保存并改写 ambient / 大厅灯，并在主相机下创建补光；`OnDestroy` 还原原始灯光。通过 `SetInspecting(bool)` 与放大观察联动（`ExhibitInspectController.Begin / End / OnDisable` 调用）。
- 效果对比：`docs/images/exhibit-lighting-entrance.png`（入口远景：暖白聚光斜照展台、地面柔和投影、远处展品更亮更清晰）、`exhibit-lighting-close.png`（近处展品暖光 + 冷白补光提亮暗面、展台软阴影落地不过曝）。
- 试灯记录（同机位截图对比 8 组，2026-12-16）：先压低环境光 + 略暗大厅灯让展品从环境里「跳」出来；精修轮对比了 A 组（聚光 2.9 / 色 (1, 0.895, 0.785)、补光 0.36 / 70°）与 B 组（聚光 2.8 / `(1, 0.89, 0.78)`、补光 0.34、大厅灯 1.12 / 暖调、环境光 `(0.23, 0.245, 0.265)`），选用 **B 组**：暖主光 + 冷环境/冷白补光的色温对比更清晰、大厅不过亮；聚光左前上方斜照并让最近一盏投 Soft 阴影 + 展台 / 台面投影，展品与台面有落地感、明暗层次更自然；观察时补光 ×2.2 让近看模型不过闷。

**头显端（XR）交互与 UI**

| 能力 | 实现 |
| --- | --- |
| XR 模式检测 | `PlayerInputRouter.autoDetectXr = true`：`Awake / Start` 检查 `XRSettings.isDeviceActive`（或移动平台且 `loadedDeviceName` 非空、`XRSettings.enabled`）自动 `SetMode(XR)` 并输出 `[XR]` 日志；桌面 / 编辑器保持 Desktop，可手动改 `mode` 或用脚本 `overrideInput` 模拟 |
| 头部追踪 | XR 模式下 `EnsureHeadTracking()` 给 `PlayerCamera` 加 `TrackedPoseDriver`（`GenericXRDevice / Center`、`RotationOnly`、`UpdateAndBeforeRender`、`UseRelativeTransform = false`）；`FirstPersonController` 在 XR 模式忽略 `Look`（右摇杆留给放大观察）、不锁鼠标；眼高固定 1.6 m（仅旋转追踪，无 6DoF 位移） |
| 手柄输入（`XrInputProvider`） | 按 `Left / Right` 特征区分手柄：左摇杆 `primary2DAxis` → `Move`（移动 / 放大观察缩放），右摇杆 `primary2DAxis` → `Look`（漫游分段转向 / 放大观察左右 + 上下旋转），死区 `deadzone = 0.15`；单手柄时 `Look` 退到 `secondary2DAxis`；扳机 / A·X / B·Y / 菜单键 / 握持键 / L3 / R3 的完整独立映射见 **§6.6（取代本节早期“B = `JumpDown`、握持 = 奔跑”的临时方案）** |
| 选择与进入观察 | 扳机 = `InteractDown`：对准展品 → 打开信息卡；信息卡打开时再按扳机或 A/X → 进入放大观察（`ExhibitInteractor` 面板显示时调用 `Begin`）；观察中扳机 / B → 返回；A/X = 复位、R3 = 自动旋转、L3 = 快速缩放、握持 = 精细控制（§6.6） |
| 关闭面板 / 退出观察 | `B`（`BackDown` 边沿）：`ExhibitInfoPanel` 在 XR 下监听 `BackDown` 关闭；放大观察 `ReadReturnDown()` 含 `BackDown`；A/X（`JumpDown`）不再承担关闭 / 返回 |
| 世界空间 UI | `ExhibitWorldUI`（懒构建，仅在 XR 模式创建）：挂在主相机下的 `InfoCanvas`（信息卡 1040×620，底色 alpha 0.985，网格化排版：顶行 eyebrow / 右对齐关闭提示、标题 46、meta 25、分隔线、琥珀竖条「简介」、正文 25 行距 1.18、提示 21、底部琥珀主条 27）/ `PromptCanvas`（相机前 1.05 m、**下方 0.40 m** 的胶囊提示「扳机  查看 · 展品名」，800×76，避开展台铭牌）/ `InspectTitleCanvas`（相机前 1.1 m、**上方 0.33 m**，「放大观察 · 名称」，960×76）/ `InspectHintCanvas`（相机前 1.15 m、**下方 0.33 m**，「右摇杆 左右 / 上下旋转 · 左摇杆上下 缩放 · 扳机 / B 返回」，1120×76）；胶囊条统一为深色底 + 琥珀细边 + 左侧 7 px 琥珀竖条；所有 Image / Text 使用 `Resources/Shaders/ExhibitOverlayUI.shader`（`NB9/OverlayUI`：Transparent、无光照、不写深度、`ZTest Always`），避免观察时被近处展品遮挡；`ExhibitInfoPanel / ExhibitInteractor / ExhibitInspectController` 在 XR 下跳过 OnGUI，统一把文本推给 `ExhibitWorldUI` |
| 字体 | `NB9Sans.ttf` 重新裁剪（1246 字符 / 约 390 KB，399,600 bytes），覆盖世界 UI 与新一轮文案（2026-12-17 新增按键文案后重裁为 **1277 字符 / 408,312 bytes**，见 §6.6） |

**界面与布局精修（2026-12-16）**

- 桌面信息卡（`ExhibitInfoPanel.OnGUI`）：改为恒定网格排版——卡片宽 `min(w-92, 560)`、左右 34 px 内边距、顶部 26 px，「顶行（eyebrow + 右上关闭按钮）/ 标题 / meta / 分隔线 / 简介标签 / 正文 / 分隔线 / 提示 / 主按钮」逐段定高或按 `CalcHeight` 自适应，段间 8–18 px 节奏一致；标题 28 px、正文 15.5 px、主按钮整宽 46 px 居中，卡片整体在顶部 HUD 与底部导航栏之间垂直居中；提示行合并为一行 `提示：教学示意性复刻，非馆藏真品 · 按 E / 扳机 放大观察 · Esc 关闭`。
- 提示条统一：展品准星提示改为底部居中胶囊（宽 `min(w-48, 520)`、高 40、底边距 156、深色底 + 琥珀细边 + 左侧 4 px 琥珀竖条），与 `PanoramaHUD` 门禁提示同款同位置，不再在准星下方遮住展台铭牌。
- 放大观察界面（`ExhibitInspectController.OnGUI`）：全屏遮罩外加顶部 76 px / 底部 72 px 暗带聚焦中间模型；顶部居中胶囊标题条「放大观察 · 名称」（`min(w-48, 600)` × 36）+ 右上 76×36「返回」描边按钮（悬停提亮）；底部居中胶囊提示条（`min(w-48, 880)` × 38、底边距 154）。
- 头显端世界空间 UI（`ExhibitWorldUI`）：信息卡底色 alpha 0.94 → 0.985 提升可读性；`PromptCanvas` 下移到相机前 1.05 m / 下方 0.40 m 避开铭牌；观察标题条与底部提示条分别定为上方 0.33 m / 下方 0.33 m，胶囊统一为深色底 + 琥珀细边（顶 / 底 1.5 px）+ 左侧 7 px 琥珀竖条。
- 入口导览牌（`ExhibitSignage`）：牌面放大为 1.92×1.44 m、底座与立柱相应调整，版面按左右 0.17 m、顶部 0.135 m 重排并放大标题 / 副题 / 目录行距 / 两行底部提示。
- 验证（Unity 2022.3.62f3c1 Play，`AssetDatabase.Refresh` 后 0 编译错误；缓存 source=cache 19/19）：灯光实值 `ambient=(0.23, 0.245, 0.265)`、大厅灯 8 盏 1.12 `(1, 0.90, 0.78)`、`Spot 2.8 / 9 m / 50° / (1, 0.89, 0.78)` 3 盏开启且**仅最近一盏 `Soft`**、`_ViewerFill 0.34 (0.92, 0.94, 0.97) 70° 12 m`；桌面 `E` 面板（`exhibit-info-panel.png`）、放大观察（`exhibit-inspect-mode.png`）、入口（`exhibit-lighting-entrance.png`）、近景（`exhibit-lighting-close.png`）、导览牌（`exhibit-guide-board.png`）、吊牌（`exhibit-lane-banner.png`）截图正常；XR 模拟信息卡 / 提示 / 观察条三张（`exhibit-worldui-panel.png`、`exhibit-worldui-prompt.png`、`exhibit-worldui-inspect.png`）位置与排版正常；Console 无 error。

**Android / PICO 配置**

- 编辑器菜单 `NB9/PICO/配置 Android XR 加载器`（`Assets/Editor/PicoXrSetup.cs`）：为 `BuildTargetGroup.Android` 创建 / 复用 `Assets/XR/XRGeneralSettings.asset`（`InitManagerOnStart = true`），并通过 `XRPackageMetadataStore.AssignLoader` 指派 `Unity.XR.PXR.PXR_Loader`；结果登记在 `ProjectSettings/EditorBuildSettings.asset` 的 `m_configObjects.com.unity.xr.management.loader_settings`（Android 条目 `m_Loaders` 含 `PXR Loader.asset`）。已执行验证：`activeLoaders=1, loader=Unity.XR.PXR.PXR_Loader`。若切换平台目标或清空 `Assets/XR/`，在非 Play 状态重新执行一次该菜单即可。
- 真机打包（2026-12-18）：菜单 `NB9/PICO/打包 Android APK`（`Assets/Editor/Nb9AndroidBuild.cs`，`BuildApk()`）先校验 PXR Loader / `PXR_ProjectSetting.asset` / `PXR Settings.asset`，统一设置 IL2CPP、ARM64、OpenGLES3、minSdk 29、关闭 AppBundle，并把 `Unity.XR.PXR.Settings` 注册进 `EditorBuildSettings.asset`（缺失时 PXR 清单后处理会抛空引用，APK 漏写 `pvr.app.type=vr` 等标记），然后构建到 `Build/Android/NB9-VR.apk` 并写 `Build/Android/last-build.txt`。**Unity Android 工具不支持中文工程路径**，需在纯英文路径的工程副本（如 `D:\UnityProject\nb9`）上构建：`Unity.exe -batchmode -quit -projectPath D:\UnityProject\nb9 -executeMethod Nb9AndroidBuild.BuildApk`。
- 真机部署（2026-12-18，PICO Neo3 `PA7N10MGG5051162W`）：实测构建成功（58.3 MB，errors=0，arm64-v8a，minSdk 29 / targetSdk 35，manifest 含 `pvr.app.type=vr`、`rendering_mode=1`、`color_Space=0`、`WRITE_SETTINGS`），`adb install -r` 安装成功，启动日志 `[PxrUnity]` 与 `Unity` 正常；ToB 固件会被 `com.pvr.seethrough.setting` 安全边界引导页抢前台，需在头显里选「原地游戏」后再进 `qmyyz`。
- 真机佩戴确认（Neo3 已安装 APK，2026-12-18）：PXR Loader 初始化、手柄按键映射（`Trigger / Button / JumpButton`、`gripButton`、`primary2DAxis / secondary2DAxis`）、Neo3 上 4 盏像素光 + 19 件展品帧率与发热、世界空间 UI 清晰度与视场位置、头显默认眼高、`baseUrl` 改为电脑局域网 IP。

### 6.6 手柄全键位映射与头显性能优化（2026-12-17，2026-12-18 补充重置视角 / 暂停菜单 / 舒适移动）

> 目标：手柄上的每一个按键都有独立、可用的功能（无闲置、无冲突），并针对 Neo3 头显降低渲染 / 拾取 / UI 开销。桌面键鼠操作保持不变（`DesktopInputProvider` 新增接口一律返回 `false`）。

**输入事件（`IPlayerInput` 新增）**：`BackDown`（返回 / 关闭）、`MenuDown`（导览菜单）、`LeftStickClickDown`（L3）、`RightStickClickDown`（R3）；`ScriptedInputProvider` 增加对应 `PressBack/Menu/LeftStickClick/RightStickClick` 与 `backPressed` 等字段供自动化测试；`PlayerInputRouter` 的 `xrJumpButton` 改为 `xrPrimaryButton`（默认 `PrimaryButton` = A/X）与 `xrBackButton`（默认 `SecondaryButton` = B/Y），`xrInteractButton` 默认 `Trigger`；`XrInputProvider.Poll()` 每次遍历全部手柄做边沿检测：扳机 `triggerButton`、A/X `primaryButton`、B/Y `secondaryButton`、菜单键 `menuButton`、握持 `gripButton`、摇杆按下 `primary2DAxisClick`（左 = 左手，右 = 右手）；`run` 只由握持键驱动（若握持被重映射成其他键则不重复占用）；摇杆左右手区分逻辑与死区 `0.15` 不变。

| 物理按键 | 输入事件 | 漫游（无界面） | 信息卡打开 | 放大观察中 | 场景导览菜单打开 |
| --- | --- | --- | --- | --- | --- |
| 左摇杆 | `Move` | 移动（方向跟随头部水平朝向 `HeadRelativeMove`，6DoF 转头后推前即朝视线走） | —（冻结） | 上下推：缩放（`zoomSpeed 0.7`） | 上下推：选择导览点（首尾循环，长按 0.16 s 连续滚动；阈值 0.55 / 回中 0.30） |
| 右摇杆 | `Look` | 左右推：**30° 分段转向**（`xrSnapTurnAngle 30`，阈值 0.65，回中 0.30 后才可再转一次，减轻晕动）；上下不控视角 | — | 左右：水平旋转；上下：俯仰旋转（`pitchLimit ±90°`） | — |
| 扳机 Trigger（任一） | `InteractDown` | 对准展品：打开信息卡；对准门：开门 / 关门 | 再按：进入放大观察 | 返回（`End()`，约 0.35 s 平滑归位） | 确认传送到选中导览点（`ConfirmSelected`） |
| A / X | `JumpDown` | 跳跃（`jumpHeight 0.9`）；**信息卡打开时不跳** | 确认 → 进入放大观察（`ExhibitInteractor` 在面板显示时读 `JumpDown` 调 `Begin`；`FirstPersonController` 以 `ExhibitInfoPanel.AnyShown` 屏蔽同时跳跃） | **复位观察**：yaw / pitch / zoom 归零、关闭自动旋转，toast「已复位观察」 | 确认传送（等同扳机） |
| B / Y | `BackDown` | **重置视角**（`FirstPersonController.RecenterView()`：读取相机本地追踪偏航 `headYaw`，令身体朝向 = `homeYaw - headYaw`，使相机世界朝向回到出生点 / 最近一次传送落点的推荐朝向，俯仰归零；toast「视角已回正」） | 关闭信息卡（`ExhibitInfoPanel` XR 分支） | 返回（`ReadReturnDown()` 含 `BackDown`） | 关闭菜单（恢复漫游 / 拾取 / 门禁） |
| 菜单键 ≡ | `MenuDown` | **打开「暂停 / 场景导览菜单」**（菜单打开即冻结移动 / 拾取 / 门禁；菜单内 ≡ 为关闭） | — | — | 关闭菜单 |
| 左摇杆按下 L3（左手） | `LeftStickClickDown` | 切换「快走锁定」（toast「快走模式：开 / 关」；锁定后全速 `runSpeed 7 m/s`，再次切换解除） | — | 快速缩放档位在 `1.4×` 与 `1.0×` 间切换（toast「近看 1.4× / 缩放 1.0×」） | 「定位当前」：选中离当前位置最近的导览点并暂停长按滚动 |
| 右摇杆按下 R3（右手） | `RightStickClickDown` | **返回上一传送点**（`PanoramaHUD.ReturnToPrevious()`，与上次传送位置互换，toast「已返回 · 地点名」；无历史则回入口广场） | — | 切换「自动旋转」（`xrAutoRotateSpeed 16°/s`，toast「自动旋转：开 / 关」；手动推右摇杆或 A 复位即暂停） | — |
| 握持键 Grip（任一，按住） | `RunHeld` | 按住快走加速（与 L3 锁定叠加，松开恢复步行） | — | **精细控制**：旋转 / 缩放速度 × `0.35`（`xrFineControlScale`） | — |

- **场景导览菜单（新增 `UI/VrSceneMenu.cs`）**：`[DefaultExecutionOrder(-40)]`；打开时冻结 `FirstPersonController / ExhibitInteractor / DoorInteractor` 并保存原 `enabled`，静态 `BlocksInteraction` 在菜单打开及确认传送同帧阻断移动 / 拾取 / 门禁，避免误触；关闭时恢复。`PanoramaHUD` 在 XR 下不再跑 `Update / OnGUI`（原桌面版场景条隐藏），继续提供 `HotspotCount / HotspotTitle / HotspotIsUpper / NearestHotspotIndex / TeleportTo / ReturnToPrevious` 给菜单使用。`ExhibitWorldUI` 新增 `SceneMenuCanvas`（900×736，相机前 1.35 m，行高 54、间距 6，选中行琥珀底深色字 + 右侧 `1F / 2F` 标签，顶部 `PAUSED · 暂停 / 场景导览 / 选择传送地点 / 左摇杆 上下选择 · 扳机 / A 传送 · L3 定位当前 · B / ≡ 返回`）与 `ToastCanvas`（720×60，相机前 1.05 m、上方 0.24 m，1.4 s 自动消失）及静态 `ExhibitWorldUI.Toast(text)`；`ShowToast` 先 `EnsureBuilt` 再写文本，`LateUpdate` 同步文字并在每帧只切 Canvas 激活状态（不重建）。`ExhibitInfoPanel.AnyShown` 静态属性供跳跃互斥；所有提示 / 标签仅在文本变化时写 `Text`，避免每帧 Canvas rebuild。
- **暂停 / 场景导览菜单**：菜单键 ≡ 打开（`VrSceneMenu.Update` 漫游分支只监听 `MenuDown`；原 B 打开菜单的逻辑已改为重置视角），菜单期间禁用 `FirstPersonController / ExhibitInteractor / DoorInteractor` 并阻断 `BlocksInteraction`，等价「暂停 + 传送」。B/Y 仅在菜单打开 / 信息卡打开 / 放大观察中承担返回关闭，漫游无界面时触发视角回正。
- **第一人称头部相对移动与舒适调校**：XR 漫游左摇杆输入经 `HeadRelativeMove()` 把相机水平前向 / 右向换算到角色本地轴，转头后推前即沿视线走；`FirstPersonController.Step(..., bool xrComfort = false)` 在 XR 下启用 `xrAcceleration = 12 m/s²`（起步 / 换向）与 `xrDeceleration = 16 m/s²`（松杆 / 减速），桌面调用保持原 `acceleration = 30 m/s²`（5 参数旧调用不变）；空中沿用 `acceleration * 0.35`；`Teleport` 清零水平 / 垂直速度避免传送后滑步。碰撞仍由场景 `CharacterController` 负责：半径 0.3 / 高 1.8 / `stepOffset 0.35` / `slopeLimit 45°` / `skinWidth 0.02` / 中心 `(0,0.9,0)`，双脚胶囊 + 边缘保护 `ledgeGuardDrop 1.2`（不会踩空进水池）；眼高固定 1.6 m、无走路晃动，右摇杆 `Look` 在 XR 漫游时只做 30° 分段转向（阈值 0.65 / 回中 0.30），死区 `deadzone = 0.15`，视角旋转仍由主相机 `TrackedPoseDriver.RotationOnly` 头部追踪驱动。
- **重置视角（B/Y）**：`FirstPersonController.RecenterView()`；`homeYaw` 在 `Awake` 记为初始朝向、在 `SetLook`（出生 / 传送 / 返回上一处）时更新为落点 yaw；XR 下读取 `PlayerCamera.localEulerAngles.y`（即 `TrackedPoseDriver` 写入的头部追踪偏航）`headYaw`，令身体 `yaw = Repeat(homeYaw - headYaw, 360)` 并将 `pitch` 归零，使相机世界偏航恰好回到 `homeYaw`、之后继续转头仍按相对增量变化；桌面模式仅 `SetLook(yaw, 0)` 俯仰归零。新增只读属性 `CurrentYaw / CurrentPitch / HomeYaw / HorizontalVelocity / XrSprintLatched` 供验证脚本读取。

**头显性能优化**

| 项 | 旧 | 新 |
| --- | --- | --- |
| 立体渲染模式 | `PXR Settings.asset` `stereoRenderingModeAndroid: 0`（MultiPass，每帧两次绘制提交） | **`1`（Multiview / Single Pass Instanced）**；自定义着色器 `NB9/OverlayUI`、`NB9/Text3D`、`Nbbwg/DoubleSided` 均补 `#pragma multi_compile_instancing` + `UNITY_VERTEX_OUTPUT_STEREO / UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO`，保证世界 UI 与建筑贴图在单通道立体下双眼正确 |
| 运行期渲染预算（`Player/VrPerformance.cs`，进入 XR 时自动 `Ensure()` 挂 `_VR_Performance`，仅 XR 生效） | 沿用 Ultra：阴影距离 150 m、4 级联、High、实时反射探针、软粒子、公告板朝向相机、HDR | 阴影距离 **14 m**、级联 **1**、分辨率 **Medium**（场景仅最近聚光灯 Soft 阴影射程 9 m，方向光只保留近处接触阴影）；`realtimeReflectionProbes=false`、`softParticles=false`、`billboardsFaceCameraPosition=false`；保留 **4 盏像素光**、**2× MSAA**；`Camera.main.allowHDR = false`；`XRSettings.useOcclusionMesh = true`；Android 真机调用 `PXR_FoveationRendering.SetFoveationLevel(Low, ETFR=false)`（`foveationLevel` 0–3 可调）；启动日志 `[XR] 性能配置已应用：…` |
| 文字着色器 | 世界空间 `TextMesh` 用内置 `GUI/Text Shader`（单通道立体下存在只画单眼风险） | 新增 `Resources/Shaders/ExhibitText3D.shader`（`NB9/Text3D`，等效透明字形 + `ZTest Always` + SPI / instancing），`ExhibitStyle.Typeface` 取字体时自动替换字体材质着色器 |
| 展品拾取（`ExhibitInteractor`） | 每帧 `FindObjectsOfType<ExhibitInfo>` 兜底、`Vector3.Angle`、每次选中 `GetComponentsInChildren`、`GetMaterials` 分配数组 | 准星扫描节流 `scanInterval = 0.07 s`（≈14 Hz），按交互键 / 关闭面板下一帧立即重扫；兜底候选的 `focus` 包围盒中心缓存（`ExhibitManager.LoadedCount` 变化才重建）；点积 + 平方距离替代开方 / 三角函数；`GetSharedMaterials` 复用静态 List；仅关键字未启用时才 `EnableKeyword("_EMISSION")`；`OnDisable` 清提示与高亮 |
| 门禁拾取（`DoorInteractor`） | 每 0.5 s 对全场景所有 `MonoBehaviour` 做 `FindObjectsOfType` 并逐个接口强转找门 | 只遍历 `FindObjectsOfType<DoorController>()`；注册表刷新间隔 1 s → **3 s**；射线扫描节流 `scanInterval = 0.08 s`（≈12 Hz），按交互键立即扫描；`OnEnable / OnDisable` 清缓存 |
| 世界 UI（`ExhibitWorldUI`） | `LateUpdate` 每帧 `ResolveRefs()`（多次 `FindObjectOfType`）；`SetPrompt` 每帧写 `Text` | 引用在 `Awake / Start` 一次性解析（`ExhibitUIAutoSetup.Bootstrap` 直接注入 `hud / doorInteractor` 并挂 `VrSceneMenu`）；提示 / 观察标题 / 菜单 / toast 仅在文字变化时赋值；门禁文案「按 E …」在 XR 下换算为「扳机 …」且仅在变化时重算；桌面模式 `LateUpdate` 直接跳过 |
| 全景 HUD（`PanoramaHUD`） | XR 下仍每帧 `Update / OnGUI`（不可见） | XR 模式下两处直接 `return`，仅保留 API 供菜单调用 |
| 着色器变体 / 立体安全 | `ExhibitOverlayUI.shader` 无 instancing / 立体输出 | 已补 `multi_compile_instancing`、`UNITY_VERTEX_INPUT_INSTANCE_ID`、`UNITY_VERTEX_OUTPUT_STEREO`、`UNITY_SETUP_INSTANCE_ID`、`UNITY_INITIALIZE_OUTPUT`、`UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO`；`Nbbwg/DoubleSided` 补 `multi_compile_instancing` |
| 字体子集 | 1246 字符 / 399,600 bytes | 重跑 `_make_font.py`：**1281 字符 / 409,968 bytes**（覆盖新按键提示 / 暂停菜单 / 回正 toast 文案） |

**验证记录（2026-12-17，Unity 2022.3.62f3c1 Play，`ScriptedInputProvider` 模拟 XR，逐帧手工调用组件 Update 做按键脉冲，全部通过）**

- 编译：`VrPerformance.cs` / `VrSceneMenu.cs` 等新脚本编译 0 error；3 个自定义着色器无 Shader error；Play 全程 Console 无 Exception / NullReference。
- 桌面回归：`tp` 到展品前 → `Scan()` 命中 `celadon_pillow`，`Prompt=按 E / 扳机 查看 · 越窑绞胎灵芝纹伏兽脉枕`，`Select()` 后面板显示（`InfoCanvas` 逻辑未变）；桌面 `PanoramaHUD / OnGUI` 正常。
- 菜单：B 打开 → `IsOpen=True`、`fpc/inter/door` 全部 `False`、`BlocksInteraction=True`（下一帧 `SceneMenuCanvas` 可见，截图 `exhibit-vr-menu.png`）；左摇杆下拨 1 → 选中 2；L3 → 定位最近点 1；上拨两次（首尾循环）→ 选中 8「北观景台」；扳机确认 → 菜单关闭、`fpc/inter/door=True`、角色移动 **134.2 m**、toast「已传送 · 北观景台」；菜单键可开、B 可关。
- 漫游：R3 → 回到传送前位置（距离 0.00 m），toast「已返回 · 一层 · 南门大厅（临展区）」；L3 切换快走 toast「快走模式：开 / 关」；右摇杆脉冲 yaw `0 → 30 → 60 → 30`（回中才再次触发）；头部转向 90° 后推前位移方向与视线水平方向点积 **1.00**；握持键对照 8 帧位移 0.43 m → 1.04 m；A/X 跳跃最高抬升 **0.88 m**。
- 信息卡 / 观察：扳机开面板 → `AnyShown=True`；B 关 → `False`；再扳机开 → 扳机或 A/X 进入观察（`Entering → Inspecting`）；A/X 在面板显示时不再跳跃（`FirstPersonController` 屏蔽）；观察中右摇杆 `(0.8,0.5)` 使 yaw `0→-1.4`、pitch `0→-0.9`，左摇杆 `(0,-0.5)` 使 zoom `1.00→1.01`；握持精细增量比 **0.35**；L3 快速缩放 `1.01→1.40` toast「近看 1.4×」；R3 自动旋转 `InspectAutoRotate=True`、yaw 递增、toast「自动旋转：开」；A/X 复位 `yaw=0 pitch=0 zoom=1 auto=False` toast「已复位观察」；扳机或 B 返回 → `Exiting → Idle`、提示条恢复、`fpc/inter` 恢复启用。世界 UI 标题 / 提示截图 `exhibit-vr-inspect-hint.png`（含 toast）。
- 性能配置：`router.SetMode(XR)` 后 `VrPerformance.Instance.Applied=True`，摘要 `shadowDistance=14 cascades=1 shadowRes=Medium pixelLights=4 msaa=2 hdr=False FFR=编辑器/桌面跳过`，`Camera.main.allowHDR=False`、`realtimeReflectionProbes=False`、`softParticles=False`；`ExhibitStyle.Typeface.material.shader = NB9/Text3D`、`ExhibitWorldUI.overlayMat.shader = NB9/OverlayUI`；编辑器内非真实 XR 设备故 `occlusionMesh=False`、FFR 跳过（日志已注明）。
**2026-12-18 补充验证（重置视角 / 暂停菜单 / 舒适移动，Unity 2022.3.62f3c1 Play + `ScriptedInputProvider`）**

- 编译 0 error（日志中早期 `error CS` 为往轮旧记录）；Play 无 Exception / NullReference；场景 `_VR_Player` / `CameraPivot` / `PlayerCamera` 层级与组件引用无需改动（`cameraPivot = CameraPivot`、`PlayerCamera` 为其子物体、`TrackedPoseDriver` 运行时添加；场景序列化的 `xrInteractButton = Trigger`，新增字段未序列化时取脚本默认值 `xrPrimaryButton = PrimaryButton`、`xrBackButton = SecondaryButton`，已实测）。
- 舒适加减速（手动 `Step` 固定步长 `1/72 s`，落点入口广场）：XR `xrComfort=true` 速度 0.17→0.50→1.00→2.00→4.00 m/s（第 24 帧到 4 m/s），松杆 16 m/s² 约 0.25 s 停稳；桌面 `xrComfort=false` 对照 0.42→1.25→2.50→4.00（第 12 帧到 4 m/s），松杆 12 帧归零，与原实现一致。真实帧更新下：头部偏航 90° 后推左摇杆前进，位移与相机水平前向点积 **1.000**、最大速度 **4.00 m/s**、松手速度归零。
- 重置视角：`home=0`、身体 0°、相机本地追踪偏航 +40° → 按 B 后身体 `320°`、相机世界朝向 `0°`，继续转头 +10° 后相机世界朝向 `10°`（相对增量保持）；`home=180°`（模拟传送落点）、头部追踪 +90° → 按 B 后身体 `90°`、相机世界朝向 `180°`；toast「视角已回正」写入并实际显示，菜单不被打开。
- 暂停 / 导览菜单：≡ 打开后 `IsOpen=true`、`Blocking=true`、`FirstPersonController / ExhibitInteractor / DoorInteractor` 全部禁用、菜单可见（新截图 `docs/images/exhibit-vr-menu.png`，顶栏已显示 `PAUSED · 暂停 / 场景导览`）；B 关闭后全部恢复。
- 交互回归：菜单关闭后的新帧，扳机对准 `celadon_pillow` 开信息卡（`AnyShown=true`）→ 再扳机进入 `Entering → Inspecting`；右摇杆旋转 `yaw -1.17 / pitch -0.73` → A/X 复位归零、toast「已复位观察」→ B 返回 `Exiting → Idle`、`FirstPersonController / ExhibitInteractor` 恢复启用、`bodyYaw` 未被误改（B 在观察内只作返回）。桌面路径（`DesktopInputProvider` 新接口恒 `false`、`Step` 默认参数）行为不变。

- **真机待确认**：`menuButton` 是否被 PICO 系统占用并上报（现为暂停 / 导览菜单唯一入口；若被占用需把打开菜单改回 B/Y 或改绑）；L3 / R3 是否上报 `primary2DAxisClick`（区分左右手特征是否齐全）；A/X `primaryButton`、B/Y `secondaryButton` 实际键值；`RecenterView` 读取的 `PlayerCamera.localEulerAngles.y` 是否与 PICO 头部追踪一致（编辑器内用手动设置相机本地旋转模拟）；Multiview 下 glTFast 模型材质、建筑 `Nbbwg/DoubleSided`、`NB9/OverlayUI`、`NB9/Text3D` 的双眼正确性与清晰度；FFR 档位（默认 Low）对清晰度 / 帧率 / 发热的权衡；`occlusionMesh` 在真机是否生效；PICO 默认 72 Hz 是否需改 90 Hz（`PXR Settings.systemDisplayFrequency` 未改）；控制器默认 `rayOrigin` 为空时仍用主相机视线拾取（未接入手柄指向射线）。

## 7. 文件与截图索引

- 运行时脚本：`UnityVR/Assets/Scripts/Exhibits/ExhibitModels.cs`、`ExhibitCache.cs`、`ExhibitManager.cs`、`ExhibitStyle.cs`、`ExhibitSignage.cs`、`Turntable.cs`、`ExhibitInfo.cs`、`ExhibitInteractor.cs`、`ExhibitInfoPanel.cs`、`ExhibitInspectController.cs`、`ExhibitAudioGuide.cs`、`ExhibitLighting.cs`、`ExhibitWorldUI.cs`；`UnityVR/Assets/Scripts/Player/`（`FirstPersonController.cs`、`PlayerInputRouter.cs`、`IPlayerInput.cs`、`XrInputProvider.cs`、`DesktopInputProvider.cs`、`ScriptedInputProvider.cs`、`VrPerformance.cs`）；`UnityVR/Assets/Scripts/UI/`（`PanoramaHUD.cs`、`PreviewHUD.cs`、`VrSceneMenu.cs`）
- 着色器：`UnityVR/Assets/Resources/Shaders/ExhibitOverlayUI.shader`（`NB9/OverlayUI`，头显世界空间 UI 置顶 + SPI）、`UnityVR/Assets/Resources/Shaders/ExhibitText3D.shader`（`NB9/Text3D`，世界 `TextMesh` 字体 + SPI）、`UnityVR/Assets/Shaders/NbbwgDoubleSided.shader`（建筑双面 Standard + instancing）
- 立体渲染配置：`UnityVR/Assets/XR/Settings/PXR Settings.asset`（`stereoRenderingModeAndroid: 1` Multiview）、`UnityVR/Assets/Resources/PXR_ProjectSetting.asset`
- 字体资源：`UnityVR/Assets/Resources/Fonts/NB9Sans.ttf` + `.meta`
- 编辑器与配置：`UnityVR/Assets/Editor/GltfSpike.cs`、`PicoXrSetup.cs`（Android XR Loader 指派）、`UnityVR/Assets/XR/XRGeneralSettings.asset`、`UnityVR/ProjectSettings/EditorBuildSettings.asset`（`m_configObjects`）
- 依赖：`UnityVR/Packages/manifest.json`（`com.unity.cloud.gltfast: 6.0.1`、XRI 2.0.0、PICO SDK 2.5.3 内嵌）
- 文档相关截图：`docs/images/gltf-spike-sedan_chair.png`、`gltf-spike-bamboo_brushpot.png`、`exhibit-manager-play.png`、`exhibit-hall-layout.png`、`exhibit-preset-focus.png`、`exhibit-info-panel.png`、`exhibit-inspect-mode.png`、`exhibit-lighting-entrance.png`、`exhibit-lighting-close.png`、`exhibit-inspect-pitch.png`、`exhibit-guide-board.png`、`exhibit-lane-banner.png`、`exhibit-worldui-prompt.png`、`exhibit-worldui-panel.png`、`exhibit-worldui-inspect.png`、`exhibit-vr-menu.png`、`exhibit-vr-inspect-hint.png`

## 8. 实时拆解（T12，正式交付形态）

> 5 件可拆解装配（T11 5/5）统一按 **Unity 实时拆解** 交付：Blender 分件 → `*_explode.glb` + `*_explode_meta.json` → `ExhibitDisassemblyController` 按 `explode_factor` 实时驱动；mp4 仅本地预览、不入库。

### 8.1 数据与资产

- 位置：`assets/models/<id>/<id>_explode.glb` 与 `<id>_explode_meta.json`（5 件：`silver_palace`、`silver_pagoda`、`sedan_chair`、`bamboo_deer_cup`、`celadon_chicken_ewer`）。
- **T18 精修版（2026-12-16，另存未覆盖原文件）**：5 件目录各有 `*_explode_refined.glb` + `*_explode_refined_meta.json`（管线 `assets/models/_tools/export_explode_unity.py` 支持第 4 参数后缀 `_refined`；部件 stage/窗口/距离字段、`label_show_ef=0.84`、`highlight_show_ef=0.88`）及 4 张 `*_refined_*.png`。当前 `ExhibitDisassemblyController`/T22 展示页仍读取原始 `*_explode.*`，是否切换到 refined 见 [后续制作计划](../planning/后续制作计划.md) D3。
- 前四件由 `assets/models/_tools/export_explode_unity.py` 从各自 `*_explode.blend` 只读导出：遍历部件/层级节点，按 `explode_factor=0..1` 采样拟合 `window_start / window_width / easing`（`ease_out` / `smoothstep` / `linear` / `ease_in`），记录 Unity 局部位移向量、部件面数、高亮节点、标注文本与关键帧；`celadon_chicken_ewer_explode_meta.json` 由 `build_explode.py` 直接生成（`stages` + `axis/distance_m` 格式，控制器兼容两种格式）。
- glb 仅含模型节点（`SP_*`/`ST_*`/`SC_*`/`BD_*`/`CE_*` 部件 + 必要空物体层级 + `HL_*` 高亮节点），不含相机/灯光/背景/标注文字。节点统计：银殿 90 节点 / 21,464 面，银塔 340 / 21,152，万工轿 102 / 23,039，卧鹿杯 18 / 30,620，鸡头壶 23 / 28,216。
- 坐标系：导出 `export_yup=True`（glTF Y-up）。glTFast 将 glTF 转为 Unity 时翻转 X 轴，控制器用 `GltfToUnity(x,y,z)=(-x,y,z)`；鸡头壶 CE meta 为 Blender Z-up，用 `BlenderToUnity(x,y,z)=(-x,z,-y)`。位移基于加载后节点 `localPosition` 记录基位，避免层级差异。

### 8.2 `ExhibitDisassemblyController.cs`

- 文件：`UnityVR/Assets/Scripts/Exhibits/ExhibitDisassemblyController.cs`、`ExhibitExplodeMeta.cs`。**入口恢复（2026-12-19）**：`ExhibitUIAutoSetup.Bootstrap` 已把 `ExhibitDisassemblyController` 自动挂到 `_VR_Player` 并注入 `panel/interactor/view/router`；`ExhibitInfoPanel` 新增 `disassembly` 字段并在 5 件可拆解展品的信息卡底部与「放大观察」同排展示「**结构拆解（实时）**」按钮（其余展品仍为整行「放大观察」），提示行补充“可点「结构拆解」实时拆解”；`GameSettingsController` 的 `inspect` 开关同时门控/收尾实时拆解；`ExhibitManager`/`ExtendedExhibitManager` 的 `IsExhibitProtected`/`IsSlotProtected` 仍引用控制器。
- 入口：点击后关闭面板、暂停转台、禁用拾取与第一人称，实例化 `_ExplodeModel` 并隐藏原 `Model`；退出恢复原模型/相机/控制并 `Scan()`。**头显端入口（2026-12-19）**：信息卡操作条对 5 件可拆解展品追加「R3 结构拆解」，`ExhibitInteractor` 在信息卡打开时检测 `RightStickClickDown` 进入拆解；`ExhibitWorldUI` 复用顶部/底部条显示「结构拆解 · 展名」与「R3 播放/暂停 · 右摇杆 拖动 · L3 标注 · A 复位 · B 返回 · 播放中/已暂停 xx%」，并新增世界空间标注层：当 `ef > 0.86` 且标注开启时，在左侧列出拆解标注卡（最多 6 条），经透视投影到相机前 1.35 m 的 Canvas 平面后绘制琥珀引线与锚点圆点到部件位置；`ExhibitDisassemblyController` 暴露 `TryGetVisibleLabel(index, out text, out worldAnchor)` 供头显端读取标注；`ExhibitDisassemblyController.Update` 在 XR 下处理 B/Y 返回、R3 播放/暂停、右摇杆左右拖动播放进度、L3 开关标注、A/X 复位，且 XR 下不调用 `SetupOrbitCamera`/鼠标轨道相机（相机姿态由头显驱动，避免搬动 `Camera.main` 与 XR 跟踪冲突）；`VrSceneMenu` 在拆解期间让出输入（避免 B 被当成视角回正）。桌面 OnGUI 路径保持不变。`Begin` 在进入 `Loading` 时即调用 `PauseControls()` 暂停转台/第一人称/拾取并隐藏面板，`ExhibitManager`/`ExtendedExhibitManager` 以 `IsEngaged` 保护 Loading/Active 两阶段不被批次卸载；加载中 Esc（桌面）或 B/Y（XR）可取消，失败路径 `FinishEnterFailed` 恢复交互并 `Scan()`。
- 驱动：每帧计算 `ef`（时间轴或外部 `SetExplodeFactor`），对每个 moving 节点：`localPosition = base + delta × dist_scale × ease(clamp01((ef - window_start)/window_width))`；未移动/固定节点自动跳过；支持空物体父级带动子级（银塔 `Tier_7..2`、`Finial`、`Chains`）。
- 高亮：加载时 `HL_*` 一律隐藏，`ef > 0.90` 自动显示（meta `highlights` 仅作清单；材质/发光沿用 glb 内 `M_Highlight_*` 或自发光材质）。
- 标注：`ef > 0.86 && label_visible` 时在 OnGUI 叠加层显示 meta `labels` 文本卡片，并用琥珀引线连到锚点屏幕投影；角色裁切/位置已在 5 件验证帧对齐。
- 时间轴：从 meta `animation` 读取 fps/frame_start/frame_end/keyframes（CE 无 keyframes 时用内置 360 帧/12 s 曲线）；默认进入自动播放一遍，提供播放/暂停（Space）、复位（R）、进度滑块（拖动即暂停并实时刷新）、标注开关（L）、鼠标左键旋转/滚轮缩放、Esc 或右上角关闭。公开接口：`Begin(ExhibitInfo)`、`End()`、`Play()`、`Pause()`、`ResetPlayback()`、`SetExplodeFactor(float)`、`CanDisassemble(id)`、`DistScale`、`HighlightStrength`、`LabelVisible`、`CurrentMeta`。
- 事实语义：鸡头壶 `fact_note` 已注明「一体铸造、盘口无盖；结构分区示意，非实际装配」，面板/控制器直接显示该说明，不出现可分件拆卸/拆装表述。

### 8.3 验证与已知限制

- 静态编译检查（历史，合并远端前）：用 Unity 2022.3.62f3c1 自带引用程序集（`UnityEngine.*Module`、`glTFast.dll`）+ Roslyn `csc` 对 `ExhibitDisassemblyController.cs` / `ExhibitExplodeMeta.cs`（桩类型）与当时的 `ExhibitInfoPanel.cs` 编译通过，无语法/API 错误；5 件原始 glb 魔数 `glTF`、meta 的 parts/highlights 节点名与 glb 节点 100% 对齐。**2026-12-19 入口恢复及头显端入口后重跑全量 Roslyn 静态编译 exit 0（0 error / 31 既有 warning）。**
- **阻塞与现状（2026-12-19）**：入口代码已恢复并通过 Roslyn；Unity Play/PICO 尚未复验（需人工确认 PXR 窗口与 Play 测试：面板「结构拆解（实时）」→ 5 件逐一进入、播放/拖动/复位/关闭、观察高亮与标注、Console 无 error）；历史记录中旧 PID 33236/缓存 v5 问题已过期，不作为当前阻塞。
- 已知限制：控制器桌面 UI 为 OnGUI（编辑/桌面演示可见，VR 头显由 `ExhibitWorldUI` 顶部/底部条显示状态/操作提示，并显示世界空间标注卡与引线；桌面进度滑块在头显端由右摇杆左右拖动替代）；字体使用 `NB9Sans`，如新标注字的子集未覆盖需重生成字体；成功实例化的 `GltfImport` 未 Dispose（同 `ExhibitManager` 教训，退出时仅 Destroy 实例，重复进入会重新加载）；真机 PICO 打包未测；`speed`/`hold_time`/`reset_time` 等 Blender 属性仅存在于 meta `default_params`，Unity 以帧关键帧时间轴为准，未暴露逐项调参 UI。

## 9. 分批按需加载与展线分区（T19）

- **策略**：`ExhibitManager` 新增 `enableBatching=true`（可关闭回退旧全量行为）、`batchSize=3`（2026-12-18 用户反馈有点卡，由 7 下调）、`batchLoadRadius=9m`、`batchUnloadRadius=14m`（滞回）、`maxLoadedBatches=2`（同时驻留最多 2 批 ≈ 6 件）。清单就绪后按观众初始位置（`_VR_Player`，回退 `Camera.main`/`fallbackPosition`）到展品 `position` 的距离排序，每 3 件划为一批（31 件→11 批）；**首批（最近 3 件）在加载阶段立即实例化**，其余批次仅在 `Update` 每 0.35 s 检查中满足「该批最近展品距离 ≤ `batchLoadRadius` 或为当前最近批次」且当前无批次加载时按需加载（同一时刻只加载 1 批，批内每件之间让出一帧；若已驻留 2 批则先卸载最远批次再加载最近批次）。
- **卸载**：离开某批超过 `batchUnloadRadius` 且该批不是当前最近批次时销毁 `Exhibit_<id>` 实例（保留 `ExhibitCache` 本地文件，重新进入可快速实例化），并清理已销毁聚光灯引用；**卸载保护**：该批任一展品若正处于信息面板打开、放大观察（`ExhibitInspectController.IsInspecting`）或实时拆解（`ExhibitDisassemblyController.IsActive`），整批延迟卸载并输出 `[Exhibit] 延迟卸载批次…` 日志，避免控制器空引用。
- **状态/日志**：公开 `BatchCount`、`LoadedBatchCount`、`VisibleBatchIndex`、`BatchSummary`（如「已加载 6/31 · 批次 2/11 · 最近批次 2」）；Console 输出 `[Exhibit] 分批计划 batchSize=3 batches=11 loadRadius=9m unloadRadius=14m maxLoadedBatches=2`、`[Exhibit] 批次加载 batch=… 本批成功=… 新增=… 累计加载=… 耗时=…s`、`[Exhibit] 批次卸载 batch=… removed=…`；`Status` 显示当前批次与已加载件数。导视牌仍按完整清单生成，不依赖全部批次已实例化。
- **与 T12 协作**：`ExhibitDisassemblyController`/`ExhibitInspectController` 的引用节点在保护窗口内不会被卸载；退出后再移动离开才会触发卸载。
- **后端换展预设**：保持既有 `GET /exhibitions/presets`、`POST /exhibitions/switch` 契约与 `presetsPath`/`switchPresetPath` 字段；`ExhibitManager` 新增 `FetchPresetsJson(Action<string>)` 与 `SwitchPreset(string presetId, Action<bool>)` 协程（POST `{"preset": id}`，成功后 `StartLoad()` 重新拉清单，版本变化后旧批次实例清理、同 URL 模型仍走跨版本缓存复用）；预设切换 UI 按钮未接（可选 UI 未做），可由 T20/后续面板直接调用。
- **验证**：合并远端前用 Unity 2022.3.62f3c1 引用程序集 + Roslyn `csc` 对 `Assets/Scripts/Exhibits/*.cs`、`Player/*.cs`、`Interaction/*.cs`、`UI/PanoramaHUD.cs` 全量静态编译通过（含 T19/T12 脚本，0 error）；`ExhibitModels.cs` 新增 `ExhibitPresetSwitchResponse`。**2026-12-18 现状**：本机 Unity 编辑器 PID **33236** 占用 `UnityVR` 工程，合并远端后未重跑 Roslyn/完整 Play；Editor.log 仅证明后端离线时回退旧 v5 缓存 6 件；本地后端已启动（v6/19 件、3 批 7/7/5），待在已打开编辑器重进 Play 验证首批 7 件加载、走近第二批/第三批、远离卸载、拆解中拒绝卸载、切预设重新拉清单（`[Exhibit]` 日志与 `LoadedCount`）。
- **已知限制**：批次按入口距离排序而非按展线名称分区（展线归属仍由 `ExhibitSignage.LaneOf` 计算）；`maxConcurrentLoads` 仍为串行占位；未做运行中 HUD 批次文字（`BatchSummary` 已暴露）；后端起服/换展预设文件校验与服务端批次字段留待 T20。

## 10. 展板贴图与场景布置（T15 剩余项）

- **牌面贴图（已完成）**：`tools/generate_panel_textures.py` 读取 `backend/content/exhibits.json` 的 `panels[]`（当前 version 8，展板文案自 version 6 起未改）生成 12 张 1024×682 PNG 到 `UnityVR/Assets/Textures/Panels/<panel-id>.png`（附 `.meta`，`maxTextureSize=1024`、sRGB）；深色渐变底 + 琥珀竖条/细线 + 项目字体 `NB9Sans.ttf` 标题/正文 + 顶部 `P01 / 12` 页码 + 底部事实说明；`docs/images/panels/panels-overview.png` 为 4×3 总览预览（PNG 均走 LFS）。复现：`D:\Program\Python\Python313\python.exe tools\generate_panel_textures.py`（需 Pillow）。
- **场景布置脚本（已写并静态编译，尚未在场景执行）**：`UnityVR/Assets/Editor/PanelBoardSetup.cs`（附 `.meta`），菜单 `Tools/宁波博物馆/⑧ 布置展板（12 块）` / `⑧b 移除展板`：
  - 从 `../backend/content/exhibits.json`（相对仓库根）读取 `panels[]`，创建根 `_VR_Panels`（幂等：仅重建该固定根节点），下挂 12 个 `Panel_<id>`；
  - 每个展板：`Board`（Unity Quad，移除 Collider；本地绕 Y 旋转 180°，使可见正面法线为本地 +Z，再套 `rotation` 后面向大厅内侧）材质 `Assets/Materials/Panels/M_Panel_<id>.mat`（Standard，贴图 `Assets/Textures/Panels/<id>.png`，`enableInstancing`）；`Frame` 薄边框/背板（Cube，移除 Collider，本地 z=-0.022，尺寸宽高各 +0.07 m、厚 0.03 m）材质 `M_Panel_Frame.mat`；无碰撞、关闭投影/受影，避免阻挡漫游与射线拾取；
  - 贴图加载 `Assets/Textures/Panels/<id>.png`（不使用 Resources，不修改 `exhibits.json`/后端契约）；面板尺寸取 `width/height`（1.8×1.2 m），位置/朝向取 `position/rotation`。
- **12 块对照表**（来自 `exhibits.json` 当前 version 8，展板字段自 version 6 起未改）：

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
- **校验与阻塞**：12 张 PNG 均为 1024×682、90–108 KB、`git check-attr filter` 为 `lfs`，文案由脚本直接取自 JSON；`PanelBoardSetup.cs` 用 Roslyn `csc` + Unity 2022.3.62f3c1 的 `Managed/UnityEngine.dll`、`Managed/UnityEditor.dll` 静态编译通过（DLL OK，无 error CS）。**本机 Unity 编辑器 PID 23584 正打开 `UnityVR` 工程（2026-12-18 当前为 PID 33236），无法 batchmode/自动执行菜单，因此 `SampleScene.unity` 未被修改，也未做 Play 验证**；待在已打开编辑器刷新脚本后执行菜单 ⑧，按 Game 视图确认 12 块牌面朝向（本地 +Z 正面是否朝向大厅）、与门洞/楼梯/展品/吊牌无遮挡，再保存场景并 Play 回归（T12 拆解 + T19 分批加载 + 20 件/12 板显示）。
- **回退**：`Tools/宁波博物馆/⑧b 移除展板` 删除 `_VR_Panels`；贴图/脚本/材质均在 Assets 下可单独删除或 git 回退；未改旧场景前 `SampleScene.unity` 保持基线。

## 11. T18 精修资产与接入状态（2026-12-18）

- **拆解精修 5/5**（另存，原 T11 未覆盖）：`silver_palace`、`celadon_chicken_ewer`、`silver_pagoda`、`sedan_chair`、`bamboo_deer_cup` 各有 `build_explode_refined.py`、`*_explode_refined.glb` + `*_explode_refined_meta.json`、4 张 `*_refined_*.png`；meta 增加部件 stage/窗口/距离与 `label_show_ef=0.84`/`highlight_show_ef=0.88`。
- **静态精修 7 件**（另存，原 glb/三张渲染/`textures/` 未改）：`bronze_mirror_chariot`（17 个 `BM_*` 对象，66,220 面）、`celadon_stack_jar`（22,552 面）、`celadon_crane_ewer`（19,984 面）、`changsha_ewer`（27,204 面）、`bamboo_maitreya`（29,048 面）、`celadon_begonia_cup`（12,304 面）、`celadon_mise_bowl`（10,720 面）；各有 `build_refined.py`、`*_refined.glb` 与 3 张 1400² refined 渲染。剩余 7 件 P2 静态精修待做，详表见 `docs/design/t18-refinement-plan.md`。
- **接入现状**：当前 Unity `ExhibitManager`/`ExhibitDisassemblyController` 仍加载 `backend/content/exhibits.json` 中原始 `.glb` 与原始 `*_explode.glb`/meta；T22 展示页静态快照也基于原始 5 份 meta。refined 资产尚未替换进客户端或清单（不改后端契约前提下可通过显式映射切换，见 [后续制作计划](../planning/后续制作计划.md) D3）。

## 12. 特别展入口（C-2，已完成代码 + Play 验证 + Draco 5.2.0 接入）

> **状态（2026-12-19 更新）**：C-2 代码与只读校验已合入 `main`；已嵌入 `com.unity.cloud.draco 5.2.0`（配 `glTFast 6.4.0`），2026-12-18 在 Unity Play 中验证当时特别展 20/20 模型（含 8 件 Zenodo Draco）全部加载、占位 0、失败 0；2026-12-19 阶段 G 49 件接入后特别展共 **69 件**（见 §12.5，Unity Play/PICO 未复验）。**后续调整（2026-12-18）**：早期 2 台 E61 咖啡机与落地长摆钟改为入口大厅场景陈设（非展品、不设展台铭牌），特别展展品按 3 件小批次 + 最多驻留 2 批加载；主厅同步改为每批 3 件 + 最多驻留 2 批。§12.2–§12.4 为 20 件基线的历史验证记录。

### 12.1 实现内容

- **独立数据源与缓存**：新增 `UnityVR/Assets/Scripts/Exhibits/ExtendedExhibitManager.cs`，`RuntimeInitializeOnLoadMethod` 自动挂载 `_ExtendedExhibitManager`（不改 `SampleScene.unity`，不依赖场景 YAML，移除脚本即可回退）；读取 `GET /exhibits/extended`，网络失败回退 `persistentDataPath/cache/extended/index.json`；模型缓存到 `cache/extended/models/<相对路径>`，不影响主厅 `cache/exhibits/`。
- **独立区域与落位（大厅西侧，主厅 31 件/12 展板之外）**：
  - 早期展品 3 件（行星齿轮整机/剖切、旧版越窑茶盏）用西侧早期槽前 3 个；早期 2 台 E61 咖啡机与落地长摆钟改为入口大厅场景陈设（非展品）：咖啡机置于西侧入口旁 `Decor_CafeCounter` 台面 `(-8.78,-56.2)` / `(-7.52,-56.2)`（台面 `y=0.18`、目标最大边 0.56 m），落地摆钟立于东侧 `(8.3,-55.8)`（目标最大边 2.05 m）；陈设只建模型 + `Hitbox` + `ExhibitInfo`，不建展台/铭牌/聚光灯/转台；
  - 开放许可组 14 槽：`x = -38 / -34.5 / -31 / -27.5`，`z = -33 / -28.5 / -24 / -19.5`（4×4=16 槽取前 14）；
  - 全部 `y=-0.7`、统一朝向入口（yaw 180°）；校验脚本 `docs/validate_extended_layout.py`：20 槽两两最小 **3.5 m**，距主厅 31 件最小 **15.57 m**，距 12 展板最小 **13.01 m**；导览牌 `(-24.4,-45.8)` 距主展品 13.45 m / 距展板 10.97 m；导览牌面向南侧入口，标注「返回主厅：沿南侧通道向东步行」。
- **独立小批次 + 驻留上限（2026-12-18 调整，不复用主厅批次）**：展品 17 件（早期展品 3 件 + 开放许可 14 件）→ **6 个展品小批次**：`EXT-1` 早期展品 3 件，`EXT-2..EXT-6` 开放许可 14 件按每批 3 件拆为 3/3/3/3/2；`exhibitBatchSize=3`、`maxLoadedBatches=2`（同时最多驻留 2 批 ≈ 6 件，超限先卸载最远批次）、`loadRadius=8 m`、`unloadRadius=11 m`、`preloadFirstBatch=false`（开场不预载特别展）；入口 3 件陈设按单件 `decorLoadRadius=8 m` / `decorUnloadRadius=12 m` 独立加载、不占展品批次；同一时刻只加载一批或一件，批内每件之间让出一帧。
- **展陈**：17 件展品复用 `ExhibitStyle` 的深色展台 + 浅石台面 + 36° 斜面铭牌（`EX01 · 类别 · CC BY-NC-ND/CC0/课程自建`）+ 单盒碰撞 `Hitbox` + `Turntable`；模型按最长边 1.15 m 统一缩放（0.0001–5.5 倍；兼容 cm/mm 大单位源模型，并在展台顶面 XZ 居中）对齐展台顶面，展台半径 0.36–0.68 m；特别展独立聚光灯（默认最多点亮 2 盏，`LightShadows.None`，不占主厅 `maxActiveSpotlights=3` 额度）；入口陈设咖啡机/摆钟按上述目标尺寸缩放并落地/落台，无展台、铭牌、聚光灯与转台式自转，可点击查看许可/来源信息。
- **导视与许可署名**：`Sign_ExtendedGuide`（2.16×1.62 m，标题「早期机械与开放许可馆藏」、分组 A/B/C、返回主厅提示、底部许可署名条「开放许可资产仅原样展示 · Zenodo 8 件禁止改编/商用/二次分发 · Smithsonian 6 件 CC0 1.0」）；`Sign_ExtendedZone` 分区吊牌（4.4×0.56 m）。
- **信息面板 / T25 放大观察兼容**：`ExhibitInfo` 新增 `isExtended/groupTitle/license/source/sourceUrl/attribution/teachingLabel` 与 `SetExtended()`；`ExhibitInfoPanel` 对特别展追加许可/来源/署名（有 `teachingLabel` 时提示行显示完整教学边界），不改主厅文案；`ExhibitInspectController.DrawInfoCard` 对特别展卡片加高至 184*s，第二行显示条目 `teachingLabel`（无则「特别展 · 原样展示」）并显示徽标「特别展 · 遵守许可与署名」；`Begin/End`、旋钮/缩放接口未改，主厅展品仍显示「教学示意 · 非馆藏真品」/「推测复原 · 非文物实测」。
- **Draco 接入（2026-12-18 用户回复「加载」后完成）**：开放许可 14 件中 **8 件 Zenodo 使用 `KHR_draco_mesh_compression`**，Smithsonian 6 件与早期 6 件未压缩。`UnityVR/Packages/manifest.json` 升级 `com.unity.cloud.gltfast 6.4.0` 并嵌入裁剪版 `com.unity.cloud.draco 5.2.0`（`file:com.unity.cloud.draco`，保留 Windows x86_64 `draco_unity.dll` 与 Android arm64-v8a `libdraco_unity.so`，约 22.32 MB/69 文件；`packages-lock.json` 解析 Draco embedded、gltfast 6.4.0、burst 1.8.21）；glTFast 通过 `DRACO_UNITY` 宏真正解码 Draco，`ExtendedExhibitManager` 对全部 20 件 glb 走同一 `GltfImport` 加载路径，仅在 `model == null && draco` 时回退占位牌「Draco 解码失败」并保留展签/许可/署名；不修改模型文件，仍为原样展示、遵守 CC BY-NC-ND 4.0 署名/禁止改编/商用/二次分发。
- **未做/边界**：未改 `backend/content/exhibit_batches.json` 与后端接口；未改 `SampleScene.unity`（运行时自动挂载，全部位置/矮柜/陈设均为脚本生成）；未增 UI 按钮/场景传送（返回主厅为导览牌提示 + 沿南侧通道步行）；主厅 31 件清单与版本保持 v8。

### 12.2 验证结果（2026-12-18）

- Roslyn 静态编译：`Assets/Scripts` **28 个运行时脚本**（新增 `ExtendedExhibitManager.cs`）→ **exit 0，无错误**；
- `backend/.venv/Scripts/python.exe -m pytest -q` → **48 passed, 1 warning**；
- `docs/validate_extended_layout.py` → `ok: true`（槽位间距/主厅与展板净距/批次 6-7-7/20 件 glb 魔数/Draco 8 件）；
- 后端实测 `GET /exhibits/extended` → 20 件；20 个 `model_url` 逐个 `HEAD` → 20/20 200 且 Content-Length>0；
- **Unity Play 验证（2026-12-18 22:30–22:34）**：通过 `RSI/tools/unity_mcp.py` 进入 Play 并移动 `_VR_Player` 触发特别展三批；控制台依次出现 `[Extended] 索引就绪 version=1 items=20 batches=3`、三批完成 `显示 20/20 模型=20 占位=0 失败=0`；8 件 Zenodo（`zenodo_adria_13079/9212/21414/21493/21657/22039/4562/9061`）均输出 `[Extended] 实例化完成 …`，各 99,999–100,000 三角面；无 `Draco 解码失败` 占位牌。修复缩放/居中后全部 20 件最长边 0.69–1.61 m，无早期 22–156 m 级别异常放大；模型与特别展加载逻辑无 Error；控制台有 5 条来自 MCP `Runtime/Helpers/ScreenshotUtility.cs` 的 `PlayerLoop internal function has been called recursively` Error（由 `unity_mcp.py screenshot` 截图调用触发，非展品加载错误）及既有 collab-proxy 与 MCP WebSocket 重连 Warning。Game 视图截图：`docs/images/unity-draco-open-license.png`（开放许可特别展区实景，罗马玻璃罐/托盘等 Draco 模型可见）。
- **环境备注**：Unity 仍在旧会话时导入 5.4.3 + Burst 1.8.24 曾触发 `BurstDirectCall` 编译错误与导入进度卡死，改为 5.2.0/Burst 1.8.21 并重启编辑器（MCP 自动重连）后恢复；5.4.3 的 UPM `add_package` 因认证 token 过期失败，故采用匿名 tarball 裁剪嵌入。此过程不涉及场景文件改动（`SampleScene.unity` 未改）。

### 12.3 后续注意（C-2 复验清单已完成项 ✅）

1. ✅ 重新进入 Play → `ExtendedExhibitManager.cs` 与 Draco 5.2.0/glTFast 6.4.0 编译加载成功，无脚本错误；
2. ✅ `[Extended] 自动创建 _ExtendedExhibitManager`、`索引就绪 version=1 items=20 batches=3`、批次 1 完成（早期 6 件）与批次 2/3 完成（开放许可 14 件）；
3. ✅ 大厅西侧 x≈-26..-38 z≈-43..-19：早期 6 件正常；开放许可两批随距离加载；8 件 Zenodo Draco 真实模型加载（非占位牌）；6 件 Smithsonian 加载；
4. ⏳ 仍需补做：T25 放大观察对特别展许可行/徽标的观感确认、主厅 31 件 5 批全量逐一验收、帧率/内存/首次加载耗时记录；
5. ⏳ PICO/Android 打包未实测（包内已保留 Android arm64-v8a Draco 原生库）；`v0.4` 发布仍以 M12 回复为准。

### 12.4 入口大厅早期陈设 + 更小加载批次（2026-12-18 用户反馈）

- **需求**：「老的 2 个咖啡机和钟也放上去，不一定要当展品，可以放在合适位置；这些模型一次加载的少一点，有点卡了。」
- **陈设落位**：`EarlyDecorSpecs` 将 `early_e61_espresso` / `early_e61_espresso2` 放上入口大厅西侧（进门左手）新建的 `Decor_CafeCounter` 矮柜（台面 y=0.18，柜体 2.15×0.66 m，前沿琥珀细条），两台分别 `(-8.78,-56.2)`、`(-7.52,-56.2)`；`early_longcase_clock` 立于入口大厅东侧 `(8.3,-55.8)`，不挡中央通道、导览牌和展线。三者不建展台/铭牌/聚光灯/转台，保留 `ExhibitInfo` 许可/来源字段与 `Hitbox` 可拾取。
- **加载减负**：主厅 `ExhibitManager`：`batchSize=3`（31 件→11 批）、`batchLoadRadius=9 m`、`batchUnloadRadius=14 m`、`maxLoadedBatches=2`（同时驻留 ≤2 批 ≈ 6 件）、同一时刻只加载一批、批内逐件让帧；首批从 7 件降为 3 件。特别展 `ExtendedExhibitManager`：`preloadFirstBatch=false`（开场不预载）、展品 3 件/批（17 展品→6 批）、`maxLoadedBatches=2`、`loadRadius=8 m`、`unloadRadius=11 m`；3 件入口陈设单件按需 `decorLoadRadius=8 m` / `decorUnloadRadius=12 m` 加载/卸载；超限先卸载最远批次。
- **Play 实测（2026-12-18 23:15，Unity 2022.3.62f3c1，PID 43944）**：
  - 开场 `main=完成首批 3/31（version 8，network，批次 1/11）`、`ext=特别展就绪：已显示 0/20（批次 0/6，按需加载）`；主厅中庭停留 10 s 后 `已加载 6/31（批次 2/11）`、`FailedCount=0`；
  - 入口大厅近咖啡机：`early_e61_espresso2`（118,537 tris）与 `early_e61_espresso`（96,710 tris）逐个实例化并显示于矮柜台面，离开约 12 m 自动卸载；近摆钟：`early_longcase_clock`（16,268 tris）立于东侧并显示钟面，离开后卸载；截图 `docs/images/unity-lobby-cafe.png`、`docs/images/unity-lobby-clock.png`（LFS）；
  - 特别展巡游 SW/SE/NE/NW/早期区：6 个展品批次均可触发，驻留始终 ≤2 批（5–6 件），`placeholder=0 fail=0`；8 件 Zenodo Draco（99,999–100,000 面）与 6 件 Smithsonian、3 件早期展品均正常；控制台 0 Error（本次 Play 未出现应用逻辑错误；MCP WebSocket 断连仅在重启服务器时出现）。
- **限制**：特别展 3 件早期展品占用早期槽前 3 个（其余 3 个早期槽空闲）；`docs/validate_extended_layout.py` 仍按原 20 槽几何校验（未改脚本）；性能提升为主观+加载日志验证，未测帧率/内存数值。

### 12.5 阶段 G 49 件导入（2026-12-19，当前特别展 77 件）

- 阶段 G 49 件开放许可模型已全部导入 `assets/models/stage_g/` 并登记到 `assets/models/extended_index.json` 的 `stage_g` 分组（CC0 25 + CC BY-NC-ND 24，145,701,988 B / 5,991,507 三角面，2 张缩略图）；`GET /exhibits/extended` 返回 4 组 / 77 件 / 8,113,693 面（后续任务池第 15 项 8 件导入见 §12.6）。
- 布局与槽位：大厅西侧北段新增 64 槽（4×16），阶段 G 用前 49 槽、任务池第 15 项顺延使用剩余最近 8 槽（已用 57 槽、余 7 槽）；`docs/validate_extended_layout.py` 校验 77 扩展 / 57 Draco / 25 批布局，`ok=true`；`docs/build_preview_data.py` 生成展示页 108 模型 / 特别展 77 与后端测试一致；`pytest` 98 passed。
- Unity 端未改业务脚本/场景 YAML：`ExtendedExhibitManager` 沿用 64 槽与独立小批次读取 `extended_index.json`；模型 glb/缩略图不入 `nb9` git 历史，由兄弟仓 `nb9-assets-annex`（git-annex）分发，GitHub 克隆后需补齐到 `assets/models/stage_g/`。本轮未做 Unity Play/PICO 真机复验。
- 历史验证（20 件基线）保留在 §12.2–§12.4 与 `docs/maintenance/测试记录.md` §28；阶段 G 结项记录见 `docs/design/stage-g-model-expansion.md`。

### 12.6 任务池第 15 项 8 件导入（2026-12-19，当前特别展 77 件）

- 8 件 Sketchfab 开放许可教学示意模型（C01/C05/C07/C09/C11/C13/C15/C18；CC BY 4.0 / CC BY-SA 4.0 / CC0 1.0，159,999 三角面 / 18,581,296 B / 每人 ≤20k tris、≤10 MB）登记为 `extended_index.json` 第 4 组 `task15_open_license`，均为同类器物/教学示意、非宁波博物馆馆藏真品；C07 改编模型以 CC BY-SA 4.0 同方式共享，署名与许可写入 `assets/models/task15/README.md` 与展签字段。
- `ExtendedExhibitManager.cs` 新增独立小批次 `task15_open_license` 分支、槽位切片（Stage G 49 后取 8 槽）、导览牌 D 行与许可条；`ExhibitInfoPanel.cs` 扩展提示按许可展示教学边界。8 件封面为 `assets/models/covers/t15_*.webp`；glb 本地副本由 `nb9-assets-annex` 分发，不入 nb9 git 历史。
- 验证：`docs/validate_extended_layout.py`（77/8/Draco 57/25 批，min 3.5m）、`docs/build_preview_data.py`（108/77）、`backend` `pytest -q` 98 passed、Roslyn 静态编译 exit 0；Unity Play/PICO 未复验。

## 13. 语音导览（T27 / E-4，2026-12-19）

- **挂载与数据**：`ExhibitAudioGuide.cs` 与 `ExhibitInfoPanel` / `ExhibitWorldUI` 同挂 `_ExhibitUI`（`ExhibitUIAutoSetup.Bootstrap` 自动创建并注入 `panel` / `inspect` / `worldUI` / `router`）。运行时读取后端 `GET /assets/audio-scripts.json` 与 `GET /assets/docs/audio/voice_index.json`（当前 108 条：31 主展 + 77 扩展/特别展）；存在于索引的 108 件均有语音入口，扩展/特别展为简版导览（约 19–35 秒），按插件/许可区分 CC BY-NC-ND 原样展示、CC0 与课程教学资产边界；旧归档/非索引 id 无入口。
- **加载与生命周期**：不自动播放、页面/场景加载不预取音频；首次点击播放才 `UnityWebRequestMultimedia.GetAudioClip("http://127.0.0.1:8000/assets/docs/audio/<id>.mp3", AudioType.MPEG)` 下载并缓存 `AudioClip`；单 `AudioSource`（`playOnAwake=false`、`spatialBlend=0`、`loop=false`，2D 导览避免多音源叠加）；切换展品 / 关闭面板 / 退出放大观察 / 展品批次卸载时 `StopPlayback(true)` 停止并 `Destroy(currentClip)`。音频路由只读 `docs/audio/` 下 `.mp3`/`.json`，支持 HEAD/ETag/304/Range/206，不复制进 `assets/models`。
- **控制**：桌面信息面板语音区：播放/暂停、重播、静音/取消静音、音量±、状态与当前/总时长、当前句高亮字幕与上下文、事实标注；打开面板/放大观察时 `P` 播放/暂停、`R` 重播、`M` 静音。XR 信息卡 `R3` 播放/暂停、`≡` 重播；放大观察时 `B` 退出（`VrSceneMenu.BlocksInteraction` 时忽略输入）。加载/解码失败显示「音频不可用」，重试可重新拉取；失败不阻塞 3D 浏览和面板关闭。
- **同步字幕**：按 `。！？；!?;` 分句（吞并后引号），按 `AudioSource.time / clip.length` 以句长权重估算当前句；`ExhibitInfoPanel.DrawAudioSection` 在桌面 IMGUI 面板显示当前句高亮与上下文；`ExhibitWorldUI` 新增世界空间 `AudioCanvas`（信息卡下方 `y=-0.47, z=1.12`）与 `InspectAudioCanvas`（放大观察下方 `y=-0.17, z=1.05`），显示状态、上一句（灰）、当前句（琥珀高亮）、下一句（灰）与事实/控制提示；桌面模式不创建世界空间 UI，仍走 IMGUI。
- **事实边界与标注**：5 件推测复原（`zodiac_dragon/snake/goat/rooster/dog`）在语音区与字幕提示显示「推测复原，非文物实测」，其余主展品显示「教学示意 · 非文物实测」；扩展/特别展条目优先显示条目 `teachingLabel`（第 15 项 8 件为「教学示意·…非宁波博物馆馆藏真品」），无则回退「特别展 · 许可」，再回退「教学示意 · 非文物实测」；`celadon_chicken_ewer` 原稿保留「盘口没有盖」「结构分区示意，并非实际装配」，未改写。扩展 77 件口播稿均在正文保留「教学示意」「非文物实测」，并按组别保留 CC BY-NC-ND / CC0 / CC BY / CC BY-SA / 教学资产说明。
- **验证与未验证**：历史 31 条主展品 Play 实测见 `docs/maintenance/测试记录.md` §33；2026-12-19 扩展 77 件已补口播稿、离线 MP3、索引、网页/后端数据与 Unity 逻辑，待补 Unity Play/PICO 复验（未人工试听、未 PICO 真机验证、未打 APK）。

## 14. 运行时 AI 助手离线 Mock（T28 / F-2，2026-12-19）

- **范围**：`UnityVR/Assets/Scripts/AI/` 提供完全离线 Mock 闭环（无云 API/ASR/LLM/TTS/VLM、无密钥、无外部网络请求、不改 AndroidManifest/场景 YAML/既有模型与音频）；F-1 设计见 `docs/design/runtime-ai-assistant-design.md`、`docs/schemas/runtime-ai-state.schema.json`、`docs/runtime-ai-tools.json`、`docs/design/runtime-ai-provider-comparison.md`，实测见 `docs/maintenance/测试记录.md` §37。
- **自动挂载与输入**：`RuntimeAiManager` 以 `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` 在 `SampleScene` 自动创建 `_RuntimeAiManager`；桌面 `F2` 开关助手面板（避开既有 ≡/扳机/A·X/B·Y/摇杆/L3/R3/Grip/F1/Tab/E/F/P/R/M/Home/Esc 语义），IMGUI 文本输入/发送/确认取消/停止/关闭；XR 模式使用相机下世界空间只读面板 `_AiWorldCanvas`，真实 PICO 语音/按键入口留 F-4；面板打开与 `VrSceneMenu.BlocksInteraction` 单模态互斥，并阻断现有漫游/拾取/门禁/菜单输入。
- **Provider 与命令词**：`MockAiProvider`（含 `MockReplayProvider`）只返回固定文本/脚本 `AiToolCall`，无网络/密钥字段；`AiCommandMatcher` 支持本地高频命令词（停/停下/确认/取消/左转/右转/开关菜单/开关助手/静音/播放暂停停止重播导览/隐藏恢复展品/去与传送到导览热点/当前任务/我在哪等）；`AiMainCatalog` 内嵌 31 主展品（含 5 件推测复原标记）+ 20 扩展 id/别名。
- **状态快照**：`SceneStateSerializer` 从现有组件真实采集并只读输出严格符合 Schema v1.0 的 16 字段（展品 ≤16、目标 ≤24、最近事件 ≤8、最近错误 ≤5；`capabilities.mock_mode=true`、`asr_available/tts_available=false`）；不输出完整 Hierarchy/凭据/隐私；`query_task_state` 仅返回 task/recent_events 子集；实测快照通过 `jsonschema 4.23.0` Draft 2020-12 校验。
- **工具白名单与安全**：`AiToolRegistry`/`AiToolDispatcher` 实现 16 个白名单工具（`move_to/teleport_to/stop_move/turn/highlight_object/hide_object/show_object/set_ui/open_menu/set_light/set_environment/play_guide/switch_scene/trigger_animation/save_note/query_task_state`）；未知工具/未知字段/自由坐标/越界/未加载/无确认/模态冲突返回标准错误码并写审计；`teleport_to`、`switch_scene` 始终需确认，`hide_object` 主展品需确认（最长 30s 自动恢复），`move_to` 单次 ≤30m、自动开沿途门并带 4s 卡住/25s 超时保护；`stop_move` 随时取消并清零速度；`switch_scene` 仅校验 `SampleScene` 返回 Mock 结果；`play_guide` 仅 31 主展品，扩展/旧归档返回 `EXHIBIT_NOT_MAIN` 且不创建语音入口，与助手模拟 TTS 互斥单音轨；`trigger_animation.disassembly_reset` 返回 `ANIMATION_UNAVAILABLE`；`save_note` 仅本地纯文本写入 `persistentDataPath/ai_notes/`。
- **审计与复用钩子**：`AiAuditLogger` 写本地 JSONL `persistentDataPath/ai_logs/session_<id>.jsonl`（最多 20 会话，不入库），每条工具调用含公共字段 + 工具专属字段；既有脚本仅最小钩子：`ExhibitAudioGuide` 只读句数/索引/目录状态、`ExhibitInspectController.ToggleInspectAutoRotate()`、`ExhibitLighting.SetAiPreset()`、`VrSceneMenu.BlocksInteraction/Update` 纳入 AI 模态。截图：`docs/images/t28-ai-mock-desktop.png`、`docs/images/t28-ai-mock-vr.png`（PNG LFS）。
- **F-3 Provider 适配预留（2026-12-19，未确认）**：新增 `AiProviderConfig.cs`（默认 `mock`、`CloudEnabled=false`、端点/模型为空、音频/截图/云端日志上传确认位均 `false`）与 `AiProviderFactory.cs`（当前始终返回 `MockAiProvider`，不构造网络客户端）；F-2 的 12 个脚本与 4 处钩子未改，默认行为不变；后端代理 `/ai/*` 仅为 `docs/design/runtime-ai-cloud-integration.md` 设计草案，未实现/未接云/无密钥；详见 `docs/maintenance/测试记录.md` §39。
- **F-3 等待确认期间离线增强（2026-12-19）**：新增纯本地 `AiLogSanitizer.cs`（截断 + 过滤常见凭据/手机号/邮箱/长 token，`SelfCheck` 14 项边界自检，支持 UTF-16 代理对安全截断），`RuntimeAiManager.RecordEvent/RecordError` 与 `AiAuditLogger.LogEvent` 自由文本脱敏；`RuntimeAiManager` 只读暴露 `ProviderConfig`/`ProviderStatus`（仍默认 `mock-local [mock-only (cloud disabled)]`），`AiUiPresenter` 状态行显示该状态；`MockAiProvider`/16 工具安全链/Schema 未改，详见 `docs/maintenance/测试记录.md` §40–§41。
- **F-3 等待确认期间离线一致性自检（2026-12-19）**：新增纯本地 `AiOfflineSelfCheck.cs`（`Run(out summary)`，无网络/文件 IO/场景修改），校验 16 工具白名单与审计/风险元数据、31 主展品 + 20 扩展目录与别名、本地命令词→工具参数→`AiToolRegistry.Validate`、`AiProviderConfig`/`AiProviderFactory` 默认仍为 `mock-local / mock-only (cloud disabled)`，并复用 `AiLogSanitizer.SelfCheck`；Play 实测 `PASS (76 checks)`，未改 16 工具安全语义与 Schema，详见 `docs/maintenance/测试记录.md` §42。
- **F-3 等待确认期间离线本地便签命令词（2026-12-19）**：`AiCommandMatcher` 支持「保存便签：内容」调用既有白名单 `save_note`（仍走参数校验与审计）、「查看便签」本地只读列出当前会话最多前 5 条便签；`RuntimeAiManager` 在内存记录会话便签摘要，`MockAiProvider` 帮助文案同步；未新增工具或改变 16 工具语义/Schema，Play `PASS (80 checks)`，详见 `docs/maintenance/测试记录.md` §43。
- **F-3 等待确认期间离线高亮/寻找命令词（2026-12-19）**：`AiCommandMatcher` 支持「高亮XX / 帮我找XX / XX在哪里」生成既有白名单 `highlight_object`（5 秒；未找到或未加载如实提示），`RuntimeAiManager` 补本地提示处理，`MockAiProvider` 帮助文案同步；未新增工具或改变 16 工具语义/Schema，Play `PASS (84 checks)`，详见 `docs/maintenance/测试记录.md` §44。
- **F-3 等待确认期间离线导览目录命令词（2026-12-19）**：`AiCommandMatcher` 支持「有哪些导览 / 导览列表 / 可以听什么」本地只读 `list_guides`，`RuntimeAiManager` 生成“共 31 件主展品、前 6 个示例、说播放展品名导览即可”的提示，`MockAiProvider` 帮助文案同步；未调用/新增工具或改变 Schema，Play `PASS (86 checks)`，详见 `docs/maintenance/测试记录.md` §45。
- **F-3 等待确认期间离线本地审计命令词（2026-12-19）**：`AiAuditLogger` 新增 `BuildLocalAuditSummary()`/`ClearLocalAuditLogs()`（仅统计/清理 `persistentDataPath/ai_logs/session_*.jsonl`，不触碰便签、不上传），`AiCommandMatcher` 支持「查看审计日志 / 查看操作记录」与「清理审计日志 / 清空操作记录」；`RuntimeAiManager`/`MockAiProvider` 同步；不新增工具/不改 Schema，Play `PASS (90 checks)`，详见 `docs/maintenance/测试记录.md` §47。
- **F-3 等待确认期间离线附近展品命令词（2026-12-19）**：`AiCommandMatcher` 支持「查看附近展品 / 附近有什么展品」本地只读 `nearby_exhibits`，`RuntimeAiManager.BuildNearbyExhibitsReply()` 按距离列出已加载展品最近 5 件（名称/米数/隐藏状态），无加载时提示先“去大厅”；不调用/新增工具、未改 Schema，Play `PASS (92 checks)`，详见 `docs/maintenance/测试记录.md` §48。
- **F-3 等待确认期间离线展品信息命令词（2026-12-19）**：`AiCommandMatcher` 支持「介绍XX / 查看XX信息 / 打开XX信息 / 看看XX信息 / 显示XX信息 / XX信息」，解析展品后复用既有白名单 `set_ui`（`info_panel`/`open`/`exhibit_id`），泛问「介绍一下」仍由 Mock 返回展厅介绍；Play `PASS (94 checks)`，详见 `docs/maintenance/测试记录.md` §49。
- **F-3 等待确认期间离线关闭信息面板/退出放大观察命令词（2026-12-19）**：`AiCommandMatcher` 支持「关闭信息面板 / 关闭展品信息 / 关闭介绍」→`set_ui {panel:"info_panel", action:"close"}`，「退出放大观察 / 关闭放大观察 / 退出观察」→`set_ui {panel:"inspect", action:"close"}`；Play `PASS (96 checks)`，详见 `docs/maintenance/测试记录.md` §50。
- **F-3 等待确认期间离线进入放大观察命令词（2026-12-19）**：`AiCommandMatcher` 支持「放大观察XX / 进入放大观察XX」→解析展品后复用 `set_ui {panel:"inspect", action:"open", exhibit_id}`，未解析到展品不拦截；Play `PASS (98 checks)`，详见 `docs/maintenance/测试记录.md` §51。
- **F-3 等待确认期间离线同义命令与自检补充（2026-12-19）**：`AiCommandMatcher` 移动前缀新增「回到」「返回」（复用 `move_to`/`teleport_to`）与停止词「停止前进」「停下脚步」（复用 `stop_move`）；`AiOfflineSelfCheck` 补充空/空白输入、泛问与未知展品不拦截、完整参数、别名与角度钳制等边界用例，至 §55 为 `PASS (111 checks)`；不改 16 工具安全语义/Schema，未接云。

## 15. 世界空间文字遮挡修复（2026-12-19）

- **问题**：`NB9/Text3D` 原为 `ZTest Always`，所有 `TextMesh` 铭牌/吊牌/导览牌/特别展标题不受场景深度遮挡，玩家在馆外透过外墙/大门即可看到馆内全部文字。
- **修复**：`ExhibitText3D.shader` 改为 `ZTest LEqual` 并加 `Offset -1, -1`（保留 `ZWrite Off` / `Cull Off` / Multiview instancing）。`ExhibitOverlayUI.shader` 仍为 `ZTest Always`，仅用于相机随动的 `ExhibitWorldUI` 面板，属有意设计。
- **验证**：Play 中馆外入口广场视角不再透出文字；传送到一层大厅后展线吊牌与展品铭牌正常显示；Console 0 Error；详见 `docs/maintenance/测试记录.md` §38。

## 16. 自由换展：展厅内任意模型切换（2026-12-19）

- **目标**：在 Unity 展厅内直接更换展台模型，最终可换 100 件任意模型（31 主展 + 69 扩展/特别展），并支持 AI 助手本地命令。
- **入口**：`F4` 打开「自由换展 · 任意模型」桌面面板；大厅入口处自动生成「自由换展台」（`_SwapBoothRoot/SwapBooth`，位置 (-2.7, -0.7, -52.25)，阶梯方台 + 铭牌 + 提示牌 + 聚光），启动后自动加载目录并换上默认模型 `si_beaker_vase_F1980.193`。
- **任意目标**：面板目标可循环选择任意当前已加载的 `ExhibitInfo` 展台（主厅/特别展）以及入口自由换展台；搜索 100 件目录（`GET /exhibits` + `GET /exhibits/extended`）后点击「换上」；支持「换上一件 / 换下一件 / 恢复原展品」。
- **换展实现（`ExhibitSwapController.cs`）**：下载相对/绝对模型 URL → `GltfImport.Load` + `InstantiateMainSceneAsync` → 按目标展台把最大边归一化到 1.05 m 并对齐台面 → 仅在新模型成功后替换；原 `Model`/`Hitbox`/`Placeholder` 改名并隐藏保留，新模型沿用 `Model` 名称，更新 `ExhibitInfo` 字段与铭牌 TextMesh，重建 `SwapHitbox`、Turntable、青瓷釉面校准与 `ExhibitTransitionController` 升起过渡（0.45 s）。失败不替换旧模型；恢复原展品时销毁换入模型并恢复隐藏节点、展签字段与铭牌文字/字号。
- **AI 助手**：`AiCommandMatcher` 识别换展关键词后走本地 intent `exhibit_swap`（不改 16 个云端白名单工具），`RuntimeAiManager` 调用 `ExhibitSwapController.HandleAiCommand`。支持「把当前展品换成银塔」「把羽人竞渡纹铜钺换成绍兴十四年铭银塔」「换模型 银塔」「换下一件」「换上一件」「恢复原展品」；默认目标为当前信息卡/注视展品，否则最近已加载展台；显式旧展品未加载时提示先走近/打开。异步完成后再追加结果消息；面板与 AI 命令互斥关闭其他桌面面板。
- **边界**：不改既有 100 件模型/展台/电子屏资产与计数，不改后端 API/Schema；换展覆盖只保留到该展台被原批次卸载为止（批次重新加载会恢复原展品），单件换展失败/占位展品也可被替换；Unity 桌面 `F4` 面板在 XR 模式下跳过（语音命令仍可用）。
- **验证**：Roslyn csc（81 源）exit 0，仅既有 `RuntimeAiManager.cs` 两个 warning；后端 `GET /exhibits` 31 条、`GET /exhibits/extended` 69 条、样例 `si_beaker_vase_F1980.193` model_url 正常。Unity Play 运行时验证待 PXR SDK Setting 窗口由用户手动关闭后进行。

## 17. 多展厅浏览：按需加载 + 主题装饰 + AI 语义切换（2026-12-22）

- **后端目录**：`backend/content/exhibition_halls.json`（5 厅：河姆渡·民俗厅 3 件、越窑青瓷厅 8 件、青铜银器厅 4 件、明清竹刻厅 4 件、圆明园兽首厅 12 件；31 件恰好归属一个厅）+ `backend/app/halls.py`（`GET /halls`、`GET /halls/{hall_id}`、`build_chat_context`）；`docs/runtime-ai-tools.json` 新增第 17 个工具 `switch_hall`（`hall_id`，medium，无需确认）；`app/ai.py` 将展厅目录 + 当前展厅注入 `/ai/chat` 系统上下文，并追加语义判断/澄清规则；`state_snapshot.hall` 为可选字段（`docs/schemas/runtime-ai-state.schema.json` 已补）。
- **Unity 端展厅系统**：`HallModels.cs`（DTO）、`HallCatalog.cs`（后端不可用时的内置 5 厅回退目录 + 明确点名解析 + 模糊表达语义判断 `Decide/BuildReply`）、`HallSignage.cs`（入口吊牌、展厅名牌、故事线牌、主题色地毯/立柱/点光源）、`HallManager.cs`（自动创建 `_HallManager`：启动先用内置目录确定当前厅 → `ExhibitManager.SetHallFilter` 只加载该厅展品 → 再拉 `/halls` 刷新；`Update` 每 0.3 s 检测玩家所在 `bounds`，走进另一厅边界自动切换但不传送；`SwitchHall(hallId, teleport)` 供 AI 工具调用；`HandleHallIntent` 处理模糊指令）。切换流程：停止 AI 移动 → 关闭信息卡/检视/拆解 → `SetHallFilter` 重启加载（旧厅展品/展台/导视连同 `_Exhibits` 根一起清掉）→ 生成新厅外观 → 传送到 `entry` 并设朝向 → 应用主题环境（`ExhibitLighting.SetHallAmbient` 环境光 + 线性雾色）→ Toast + 语音 -> 等首批加载完成后收尾。
- **按需加载**：`ExhibitManager` 新增 `SetHallFilter(hallId, ids, restart)`：拉取/缓存完整清单后先过滤 `exhibit_ids` 再分批（`batchSize=3` 等原参数不变），`_restartPending` 让正在进行的加载在展品之间收尾重启；展厅内仍按观众距离分批加载/卸载；离线且本厅不含万工轿时不显示内置兜底。
- **AI 接入**：`AiToolRegistry`/`AiToolDispatcher` 新增 `switch_hall`（错误码 `HALL_NOT_FOUND`/`HALL_UNAVAILABLE`/`HALL_SWITCH_BUSY`/`HALL_SWITCH_FAILED`，审计 `hall_id`/`previous_hall_id`）；`SceneStateSerializer` 输出 `hall{id,name,index,hall_count,theme,switching,exhibit_total}`；`AiCommandMatcher` 在换展命令之后、通用“去/带我去”之前加入：明确点名（去青瓷厅 / 带我去兽首展厅 / 去明清竹刻厅）→ `switch_hall`，模糊表达（想看更古老的东西 / 带我去有故事的地方 / 换个展厅 / 下一个展厅）→ 本地 `hall_intent`，由 `HallManager.HandleHallIntent` 语义决策；`AiOfflineSelfCheck` 同步 17 工具与 11 项多展厅用例（`PASS (147 checks)`）。同时修复“去二楼东听”ASR 别名与“去二楼”歧义不硬猜（“传送到二楼”保持原行为）。
- **语义策略**：结合当前厅与 `era_rank`——从青瓷厅说“想看更古老的东西”→ 青铜银器厅（战国—南宋），从青铜银器厅 → 河姆渡·民俗厅，已在河姆渡则回复“已是年代最早”并推荐稍晚的厅；“带我去有故事的地方”按意图词打分唯一则切圆明园兽首厅，若已在其中则介绍故事线并推荐河姆渡·民俗厅等；“换个展厅”列出全部 5 厅候选；云端可用时 DeepSeek 也拿到同一份展厅目录与当前厅上下文。
- **验证**：Unity 编译 0 error；Play 实测：初始只加载河姆渡 3/31；`switch_hall(hall_celadon)` → 3/8、玩家 (-8.25,-0.63,-50)、环境光 #D8F3EF、雾 #1B2B2A、旧厅展品清空、`_HallStage` 11 个子节点；`hall_nope` → `HALL_NOT_FOUND`；步行到 (11,-44) 自动切竹刻厅（不传送）3/4；语义“想看更古老的东西”（竹刻厅）→ 青瓷厅；“带我去有故事的地方”（青瓷厅）→ 兽首厅 3/12；“换个展厅”不改厅并列出 5 厅；“去青瓷厅” → 切换+定位；Console 0 Error；后端 `pytest` 103 passed。

## 18. 展厅固化为静态场景资源（2026-12-22）

- **目标**：展厅外观固定为场景静态资源（保存在 `SampleScene.unity` 的物体 + `Assets/Materials/Halls/*.mat` 材质 + `Resources/Fonts/NB9Sans` 字体），不再运行时用代码生成；展厅内的文物模型仍由 `ExhibitManager` 从 `GET /exhibits` 动态加载（按当前展厅过滤、厅内分批）。
- **编辑器生成**：`Assets/Editor/MuseumHallStaticBuilder.cs`，菜单 `Tools/宁波博物馆/⑧ 固化展厅为静态资源`（可重复执行，先生成材质再重建，自动保存场景）。读取 `backend/content/exhibition_halls.json`（读不到用 `HallCatalog.Builtin()`），在场景根生成 `_Halls/Hall_<hall_id>/`（每厅 34 个子节点：入口吊牌、展厅名牌、故事线牌、主题色地毯、两侧立柱、1 盏主题点光源、11 段世界空间 TextMesh），每个厅根挂 `HallStaticMarker(hallId, hallName, hallIndex)`，默认厅 `hall_hemudu_folk` 保持激活，其余厅默认隐藏。材质：`M_Hall_SignBack`（共享）+ 每厅 `M_Hall_<id>_Accent` / `M_Hall_<id>_Carpet`，`Standard` 着色器、`enableInstancing=true`。
- **运行时**：`HallManager.ResolveStaticRoot()` 在场景根找 `_Halls` 并按 `HallStaticMarker.hallId` 建映射；`BuildStage(hall)` 激活当前厅静态节点、隐藏其余厅（同时切换点光源），不再创建运行时 `_HallStage`；`EnsureStaticTextStyle()` 首次切换时绑定 `ExhibitStyle.Typeface`（触发 NB9/Text3D 立体安全着色器）。场景里找不到 `_Halls`（或缺少某厅）时自动回退到 `HallSignage.Build` 运行时临时生成，保证旧场景可用。`HallManager.UsesStaticSceneHalls` 可查询当前是否使用静态展厅。
- **配套改动**：`HallSignage.Build` 增加材质覆盖参数（供编辑器传入持久化 `.mat`）；`ExhibitStyle.CreatePlate/CreateCylinder` 在编辑态用 `DestroyImmediate` 移除临时碰撞体；`HallManager.OnDestroy` 只销毁运行时回退节点，不动静态 `_Halls`。
- **维护**：修改 `backend/content/exhibition_halls.json`（名称/主题/故事线/配色/入口/展品清单）后，在 Unity 重新执行菜单 ⑧ 并提交场景与材质文件；展品模型文件变化不需要重新固化。
- **验证**（2026-12-22）：`_Halls` 5 厅共 170 节点 / 55 文字 / 5 灯，渲染器材质引用无空、文字材质 `NB9/Text3D`；Play 启动 `static=True`、仅 `Hall_hall_hemudu_folk` 激活、无 `_HallStage` 运行时节点、展品 3/3；`switch_hall(hall_celadon)` → 仅青瓷厅激活、玩家 (-8.25,-0.63,-50)、展品 3/8、环境光/雾色切换；步行到 (11,-44) → 竹刻厅激活 3/4（不传送）；“带我去有故事的地方” → 兽首厅激活 3/12；Console 0 Error；离线自检 PASS (147 checks)。

## 19. 多展厅语义与多轮澄清补强（2026-12-29）

- **后端语义上下文**：`halls.build_chat_context()` 为每个展厅补充“年代序位第 N 早 / 共 M 厅（1=最早）”，并要求模型结合当前所在展厅解释“更古老 / 更晚 / 最古老”等相对年代表达；仍保持模糊多解时先推荐 2–3 个候选展厅、唯一确定才 `switch_hall`。
- **离线语义扩展**：`HallCatalog` 增加“随便逛逛 / 看点别的 / 你推荐 / 不知道看什么”等无点名词汇的浏览意图门控与“古代 / 旧时 / 历史 / 手艺”等同义线索；无法唯一命中时返回简短澄清并只推荐 3 个候选厅（原本会列 4 个）。两个展厅同分（如“青铜和青瓷”）走 `ambiguous` 澄清分支，不硬猜。
- **多轮澄清上下文**：`HallManager` 记住上一轮澄清 / 列表给出的候选厅（3 分钟有效）；用户追问“第二个 / 就青铜吧 / 青瓷”时，`AiCommandMatcher` 在点名展厅之后、模糊意图之前将其解析为标准 `switch_hall` 调用，随后清空候选，避免把普通问答误判为换厅。
- **验证**（2026-12-29）：后端 `pytest -q` 103 passed（新增 `build_chat_context` 年代序位断言）；Unity 运行时脚本 Roslyn 静态编译 0 error；独立展厅语义逻辑测试 20/20 通过（含候选追问选择与误触拒绝）；`AiOfflineSelfCheck` 增补 7 项语义/候选选择用例（总计 154 checks）。

## 20. 打包前性能优化与构建配置（2026-12-29）

- **目标**：头显未连接前，在保持现有功能与交互不变的前提下完成打包前准备：统一地址配置、启动/加载提速、清理无用资源与日志、降低渲染与内存开销，并产出一个可侧载的新 APK 供下节课真机验证。
- **后端地址统一**：新增 `Assets/Scripts/Common/Nb9Backend.cs`（全局 `Nb9Backend.BaseUrl`，默认仍为 `http://127.0.0.1:8000`）。解析优先级：环境变量 `NB9_BACKEND_URL` → `Application.persistentDataPath/nb9_backend_url.txt` 首行 → `Resources/nb9_backend.json` 的 `base_url` → 默认值；`Source` 可查询来源。原先硬编码地址的 9 个脚本（`ExhibitManager`、`ExtendedExhibitManager`、`HallManager`、`ExhibitSwapController`、`ExhibitAudioGuide`、`ScreenManager`、`StampServicePanel`、`VisitStampCollector`、`AiProviderConfig`）改为读 `Nb9Backend.BaseUrl`；`AiOfflineSelfCheck` 同步断言。真机切换后端地址不需要重打包：`adb push nb9_backend_url.txt /sdcard/Android/data/com.DefaultCompany.qmyyz/files/`（persistentDataPath）或改 `Resources/nb9_backend.json` 重打，或 `adb reverse tcp:8000 tcp:8000`。
- **启动/加载**：`ExhibitManager.manifestTimeoutSeconds=6`（`/exhibits` 清单请求超时，模型下载仍用 30 s）、`ExtendedExhibitManager.manifestTimeoutSeconds=6`（扩展索引）、`HallManager.requestTimeoutSeconds` 15→8；后端不可达时更快回落本地缓存/内置兜底，不再等 30 s。
- **日志**：新增 `Assets/Scripts/Common/Nb9Log.cs`（`[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]` 的 `V(...)`）；`Assets/Scripts` 下 84 处普通 `Debug.Log(` 改为 `Nb9Log.V(`，Release APK 中调用与字符串拼接被编译器剔除（`Debug.LogWarning/LogError` 保留）；`AiOfflineSelfCheck.cs` 整体包在 `#if UNITY_EDITOR` 内，不再进包；编辑器脚本（`Assets/Editor`）里的日志不进 APK，未改。
- **渲染**：`VrPerformance` 新增 `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)] ApplyEarlyBudgetOnAndroid()`（`UNITY_ANDROID && !UNITY_EDITOR`）与 `ApplyQualityBudget(...)`：在 XR 尚未激活时即套用 VR 预算（阴影 14 m / `ShadowResolution.Medium` / 1 级联 / 4 像素光 / 2×MSAA，关实时反射探针、软粒子、billboard 朝向相机），并强制 `QualitySettings.shadows = ShadowQuality.HardOnly`（场景仅 1 盏方向光用软阴影，头显上收益低）；之后 `Apply()` 复用同一函数，不重复设置。
- **纹素预算**：新增 `Assets/Editor/Nb9AssetBudget.cs`（菜单 `NB9/资源与画质/应用 Android 贴图预算（1024）`），对 `Assets/Models/nbbwg.fbm` 的 31 张贴图写 Android 平台覆盖（`overridden=true, maxTextureSize=1024, Compressed, quality 50`），已符合则跳过；`Nb9AndroidBuild.BuildApk()` 构建前自动调用，本次首次执行重导入 31 张。编辑器/PC 端贴图不受影响。
- **资源清理**：删除 `Assets/Textures/3d66Model-23572205-files-001..035.(jpg/tif)` 中 21 个文件及 meta（约 70.8 MB），与 `Assets/Models/nbbwg.fbm/` 同名文件 MD5 完全一致且无任何引用。**未删除、待确认**：`Assets/Artifacts/Pagoda/pagoda.fbx`（55.8 MB 未引用）、`Assets/Models/nbbwg.blend`（1.1 MB）、`Assets/Generated/TourMeshes/*_Original.asset`（约 7.3 MB 未引用，原始网格备份）。
- **构建入口**：`Nb9AndroidBuild.BuildApk()` 新增：`bundleVersion=0.2`、`bundleVersionCode=2`、`Android.forceInternetPermission=true`（真机联网必需，APK 已含 `android.permission.INTERNET`）、构建前自动跑贴图预算。`ProjectSettings.asset` 同步写入上述三项。
- **产物与验证（2026-12-29）**：批处理构建（英文副本 `D:/UnityProject/nb9/UnityVR`，`-batchmode -quit -buildTarget Android -executeMethod Nb9AndroidBuild.BuildApk`）`OK`：`NB9-VR.apk` 57.9 MB（旧版约 69.9 MB）。首次全量 1326 s（含 31 张贴图重导入与首次着色器变体编译，errors=0 warnings=24）；合入 main 的 `e819c53` 多展厅语义补强后增量重打 207 s（贴图重导入 0 张，errors=0 warnings=12，全部为 PICO SDK 的过时/不可达代码警告 + `RuntimeAiManager.started` 未使用字段），仓库内 `UnityVR/Build/Android/NB9-VR.apk` 即最终产物，对应 main `07e4f28`。`aapt dump badging`：`com.DefaultCompany.qmyyz` versionName 0.2 / versionCode 2，minSdk 29 / targetSdk 35，`arm64-v8a`，含 `INTERNET` 权限，`pvr.app.type=vr`、`pvr.sdk.version=XR Platform_2.5.3`、`rendering_mode=1`。未连头显，真机行为待下节课验证。
- **构建注意**：同步到英文副本时 robocopy **不要排除名为 `Build` 的目录**（会漏掉 `Library/PackageCache/com.coplaydev.unity-mcp@*/Editor/Tools/Build/*.cs`，报 CS0234）；`Nb9Log.cs` 内使用 `UnityEngine.Debug.Log`，勿再被批量替换脚本误改。

## 21. 两展厅重构与第二展厅分组轮换（2026-12-29）

> 本节取代 §17–§19 的「5 厅」布局、旧厅 id（`hall_hemudu_folk` 等）与 17 工具描述；§17/§18 中关于静态展厅固化、按需加载与 AI 切换的机制仍然适用。

- **两展厅 × 数字场景绑定**（`backend/content/exhibition_halls.json`，`schema_version=2, version=2`；`exhibits.json version=9`）：

  | 展厅 | 数字 | 展品 | 能力 | 入口 (x, y, z, yaw) | 区域 bounds |
  | --- | --- | --- | --- | --- | --- |
  | `hall_treasure` 第一展厅 · 镇馆之宝 | **2**（一层大厅 `V3` 数字 2） | 5 件：`celadon_chicken_ewer(-9.5,-0.7,-40.5,s2.4)`、`silver_pagoda(-4.75,-0.7,-43,1.8)`、`sedan_chair(0,-0.7,-44,rotY-20,0.42)`、`silver_palace(4.75,-0.7,-43,1.6)`、`bamboo_deer_cup(9.5,-0.7,-40.5,4.0)` | 语音 ✔ / 拆解 ✔ | (8.0, -0.64, -49.0, -27°) | x[-15,15] z[-56,-25] |
  | `hall_thematic` 第二展厅 · 主题轮展 | **8**（北侧大厅 `V3` 数字 8） | 3 组 × 5 件（见下表） | 语音 ✔ / 拆解 ✘ | (-20.0, -0.64, 30.0, 0°) | x[-34,4] z[26.8,60] |

  - 第一展厅入口从原 (-0.65,-0.64,-55,0) 改到 (8.0,-0.64,-49.0,-27°)：原站位正对场景原有展项 `V3_HallLandmark`（带 Collider，中心射线 5.45 m 即被挡）看不到任何镇馆之宝；新站位经射线扫描 5 件全部可见且无碰撞。
  - 第二展厅 3 组沿 x=-28,-24,-20,-16,-12、z=42 一字排开，模型统一旋转 `(0,180,0)` 面向入口：

  | 组 id | 名称 | 主题 | 场景风格 `scene_style` / 主色 | 5 件展品 |
  | --- | --- | --- | --- | --- |
  | `group_celadon`（默认） | 千峰翠色 · 越窑青瓷 | 越窑青瓷 · 从西晋堆塑到五代秘色 | `celadon` #3FA39A | `celadon_stack_jar(1.5)`、`celadon_lotus_cup_saucer(3.0)`、`celadon_begonia_cup(3.5)`、`celadon_mise_bowl(3.0)`、`celadon_crane_ewer(2.4)` |
  | `group_zodiac` | 海晏堂 · 圆明园兽首 | 圆明园兽首 · 十二时辰与流失回归 | `palace` #C2453A | `zodiac_rat`、`zodiac_ox`、`zodiac_tiger`、`zodiac_rabbit`、`zodiac_horse`（各 1.7） |
  | `group_craft` | 匠人手作 · 竹木陶 | 竹木陶 · 从河姆渡到明清的匠人手艺 | `craft` #7FA25A | `wood_clog(2.0)`、`pottery_eagle_dou(2.0)`、`bamboo_maitreya(3.0)`、`bamboo_pine_cup(3.0)`、`bamboo_brushpot(3.5)` |

  - 主清单 31 件中 20 件进两厅；其余 11 件（`bronze_yue_rowing`、`bronze_mirror_chariot`、`celadon_pillow`、`changsha_ewer`、`zodiac_dragon/snake/goat/monkey/rooster/dog/pig`）不在两厅展出，`GET /halls` 的 `unassigned_exhibit_ids` 会列出，仍保留在 `exhibits.json` 与语音/印章数据里。
  - `/halls` 每厅新增 `scene_number`、`scene_name`、`short_name`、`supports_disassembly`、`supports_voice`、`group_count`、`default_group`、`active_group`；`/halls` 顶层新增 `hall_group_revision` 与未分配清单。

- **后端分组控制**：
  - `GET /halls/{id}/group`：轻量轮询接口，返回 `{hall_id, active_group, revision, group}`（`group` 为当前组完整对象，无分组厅返回 `HALL_NO_GROUPS` 404）。
  - `POST /halls/{id}/group`：body 为 `{"group_id":"group_zodiac"}` 或 `{"action":"next"|"prev"}`（二者必须恰选一个），返回 `{hall_id, hall_name, previous_group, active_group, changed, revision, version}`。按 `next` 到末尾会循环回第一组。
  - 状态持久化在 `backend/data/hall_state.json`（`{"revision":N,"active_groups":{hall_id:group_id}}`，先写临时文件再原子替换），该文件被 `.gitignore` 忽略，不入库；删除后即回到默认 `group_celadon`、revision 0。错误码：404 `HALL_NOT_FOUND` / `GROUP_NOT_FOUND`、400 `HALL_NO_GROUPS`、422、500 `HALL_STATE_WRITE_FAILED`。
  - **AI**：白名单从 17 增到 18 个工具，新增 `switch_hall_group`（`hall_id` 可选，`group_id` 与 `action=next|prev` 二选一，medium，无需二次确认）；`docs/runtime-ai-tools.json`、`backend/app/ai.py`、`halls.build_chat_context()` 同步注入三组主题与当前组。`AiToolRegistry` 新增 `HALL_NO_GROUPS`、`GROUP_NOT_FOUND` 错误码，审计字段 `hall_id/group_id/previous_group_id/action`。

- **Unity 端两厅与分组**：
  - `HallModels.cs` / `HallCatalog.cs`：DTO 增加 `scene_number`、`short_name`、`supports_*`、`groups`、`active_group` 等；`Builtin()` 离线回退目录同步为两厅三组（入口与 json 一致）；新增 `FindBySceneNumber`、`TryResolveGroupIntent` / `TryResolveGroup` / `LooksLikeGroupIntent` / `ScoreGroup` / `ParseGroupOrdinal`，分组同义词（如“兽首组/十二生肖/圆明园”、“青瓷/越窑/秘色”、“竹木陶/匠人/手艺/竹刻”）与“下一组/上一组/换一组”。语义线索补充“古代/古时候/古老/更古老/更早/更晚/老物件”等；原 5 厅年代比较用例改为第一展厅 ↔ 第二展厅比较。
  - `HallManager.cs`：新增 `CurrentGroup/CurrentGroupId/CurrentIndex/HallCount/IsReady/IsSwitching/CatalogSource/UsesStaticSceneHalls/Status/Halls`、`FindBySceneNumber(n)`、`FindHallAt(x,z)`、`TryGetHall(id,out hall)`、`SwitchHall(hallId, teleport, out hall, out errCode, out errMsg)`、`SwitchGroup(hallId, groupId, action, teleport, out hall, out group, out errCode, out errMsg)`、`GroupReply(hall, group)`、`HandleHallIntent(rawText)`、`TryResolvePendingChoice(text, out hall)`。
    - 组切换 `SwitchGroupRoutine`：按组过滤展品重启加载（`SetHallFilter(hallId, group.exhibit_ids, true)` 5 件）→ `BuildStage` 调 `HallSignage.SetActiveGroup(hallRoot, gid)` 只激活该组场景子节点（材质/文字/灯随组切换）→ 应用该组环境色（`ambient`/`fog` 随组）→ Toast + 语音 → 等 `ExhibitManager.IsRunning` 结束；本地触发时再 `POST /halls/{id}/group` 把后端同步过去。同厅切组不传送玩家，跨厅进入带当前组。
    - 轮询 `PollGroupRoutine`：每约 1.5 s `GET /halls/hall_thematic/group`，发现后端 `active_group` 与本地不同即切到该组且不回写后端（`_groupSyncing` 防覆盖）；因此后端 `POST /halls/hall_thematic/group` 后头显端约 1.5–3 s 内自动换组换景。
  - `PanoramaHUD.cs` / `VrSceneMenu.cs`：`TeleportTo(index)` 先查 `hm.FindBySceneNumber(index+1)`，命中绑定展厅（数字 2、8）走 `hm.SwitchHall(bound.id, true, ...)`，其余数字走原传送；热点标题/底部坞站显示绑定的展厅名；区域提示显示「展厅名 · 分组名」；底部提示改为「1-9 切换场景（2 第一展厅 · 8 第二展厅）」。`VrSceneMenu.ConfirmSelected` 同样走 `hud.TeleportTo` 并在切换中显示「正在进入 · ×」。
  - `HallSignage.cs` / `MuseumHallStaticBuilder.cs`：`Build` 增加按组渲染（第二展厅为每组生成一套场景：主色地毯、立柱、屏风/展墙、点光源、主题文字）；编辑器菜单 `Tools/宁波博物馆/⑧ 固化展厅为静态资源` 生成 `_Halls/Hall_<hall_id>/Group_<group_id>` 结构，挂 `HallStaticMarker(hallId, groupId, hallName, hallIndex)`；材质写 `Assets/Materials/Halls/M_Hall_<key>_*.mat`。本次固化结果：`hall_treasure` 56 节点/11 文字/1 灯；`hall_thematic` 179 节点/34 文字/3 灯/3 分组；合计 235 节点/45 文字/4 灯；旧 5 厅遗留的 10 个未引用材质（`M_Hall_hall_{bamboo,bronze_silver,celadon,hemudu_folk,zodiac}_{Accent,Carpet}.mat`）已删除，旧材质目录保留 24 个。
  - `ExhibitSignage.cs`：由原来的每展品名牌/故事线牌改为每厅/每组一块「展品目录牌」（入口左前方约 10.6 m、朝里 8.6 m，位置由 `hall.entry` 推算），标题为分组名或展厅名，副题写明主题/件数/语音/拆解能力，正文列 5 件展品，页脚提示「按数字 2 / 8 进入」或「由后端切换分组」；`Lanes` 置空、`LaneOf` 恒 -1（不再生成每件展品一块牌子，减少文字节点渲染）。
  - `ExhibitManager.cs`：`batchLoadRadius` 15 → **22 m**、`maxLoadedBatches` 1 → **2**，保证站在第一展厅入口 (8,-49) 时最远的鸡头壶/卧鹿杯（约 20 m）也能在首批内加载到 5/5。

- **资源加载与交互优化**：
  - **拆解模型随包 + 下载兜底**：5 件的 `*_explode.glb`、`*_explode_refined_meta.json`、`*_explode_meta.json` 共 17.6 MB 复制到 `UnityVR/Assets/StreamingAssets/explode/<id>/`（`*.glb` 走 Git LFS）。`ExhibitDisassemblyController.TryResolvePaths` 依次查仓库 `assets/models/<id>`、`persistentDataPath/explode/<id>`、桌面 StreamingAssets；Android 上已知 5 件按 APK 内 `jar:` 路径用 `UnityWebRequest` 读取；任一读取失败则回退 `GET {base}/assets/<id>/<id>_explode.glb` 与 `_explode_refined_meta.json`（404 回退旧版 meta）下载缓存到 `persistentDataPath/explode/<id>/` 再加载，下次直接复用缓存。加载过程 `GltfImport.Load(bytes)` 走 Task 逐帧 `yield`，`OnGUI` 显示加载提示与进度百分比（`loadingNote`/`loadingProgress`），失败 `ExhibitWorldUI.Toast(lastLoadError)`；优先使用精修版 meta。
  - **语音 LRU 缓存 + 当前厅/组预取**：`ExhibitAudioGuide` 新增 `clipCache`（上限 `MaxCachedClips=10`，LRU 淘汰，跳过当前播放/绑定项）、`Preload(id)`、`MaybePreloadCurrentHall()`（每 0.5 s 扫描，key=`hall.id:group:ids.Length`）、`PreloadRoutine()`（目录 Ready 且 `HallManager.IsReady` 时后台依次预取当前厅/组 5 件 mp3，每件间让出一帧）。点播时命中缓存立即播放，不再等下载；组切换后自动换 key 预取新一组并淘汰旧组。请求过期但下载完成后仍写入缓存。`StopPlaybackForSettings`/`ReleaseClip` 只解绑不销毁，`OnDestroy` 统一销毁缓存 clip。
  - **场景切换**：静态展厅按组只激活一个 `Group_*` 节点，其余组 SetActive(false)，切组无实例化/销毁开销；环境光/雾色/材质按组切换；HUD 与区域提示同步显示组名。`ExhibitSignage` 不再逐件生成牌匾后，静态文字节点由 5 厅 55 个减至两厅 45 个（含分组），其中第一展厅 11 个。

- **验证（2026-12-29，头显未连接，编辑器 Play 模式）**：
  - 后端：`pytest backend/tests -q` → **105 passed**；`GET /halls` 返回两厅、`hall_group_revision`、11 件 `unassigned_exhibit_ids`；`POST /halls/hall_thematic/group` 切 `group_zodiac`/`group_craft` 后 `GET /halls/hall_thematic/group` 的 `active_group`/`revision` 正确递增，重启后端仍保持；非法组 → 404 `GROUP_NOT_FOUND`，`group_id` 与 `action` 同时传 → 422。
  - Unity 编译：`AssetDatabase.Refresh()` 后 `compiling=False; failed=False`，0 error。
  - Play 启动：`HallManager ready=True source=network static=True current=hall_treasure`，玩家在入口广场（未传送）时 `ExhibitManager loaded=3/5`（仅近处 3 件）；`HUD HotspotCount=9`，数字 2 标题「第一展厅 · 镇馆之宝」，数字 8 标题「第二展厅 · 主题轮展」。
  - 按数字进入：`hud.TeleportTo(1)`（数字 2）→ `hall_treasure`，玩家传送到 (8.00,-0.63,-49.00) yaw 333°，`loaded=5/5`，5 件展品（bamboo_deer_cup@(9.5,-0.7,-40.5)、celadon_chicken_ewer@(-9.5,-0.7,-40.5)、silver_pagoda、silver_palace、sedan_chair）全部在场；`_Halls` 只有 `Hall_hall_treasure=True`，截图可见 5 件与目录牌。
  - 按数字 8：`hud.TeleportTo(7)` → `hall_thematic`，玩家 (-20,-0.63,30)，`loaded=5/5`，`Group_group_celadon=True`；`SwitchGroup(...,"next",false)` → `group_zodiac` 5 件兽首，玩家未移动，`POST` 已把后端同步到 `group_zodiac`（rev 1）；后端 `POST {"group_id":"group_craft"}`（rev 2）后约 6 s 内轮询自动切到 `group_craft`，5 件匠作展品上场、`Group_group_craft=True`、玩家原地不动。
  - 语音预取：第一展厅停留时 `clipCache=5`（5 件 mp3 全部 Loaded）、`preloadKey=hall_treasure:-:5`；进入第二展厅（当时后端为 `group_craft`）后 `cache=10`（5 镇馆 + 5 匠作），`preloadKey=hall_thematic:group_craft:5`；切到 `group_celadon` 后 LRU 维持 10 条，旧镇馆 5 条被淘汰、青瓷 5 条入缓存，`preloadKey=hall_thematic:group_celadon:5`，`preloadTried=15` 无重复预取。
  - 拆解：`CanDisassemble` 对 5 件镇馆之宝均为 `true`，对第二展厅任意一件（`zodiac_rat`/`wood_clog`/`celadon_stack_jar`）为 `false`；Play 中对 `silver_palace` 调 `Begin` → 状态 `Loading` → `Active`，`Play()` 后 2 s `ExplodeFactor` 0.00 → 0.41（3 s 后约 0.51），拆解 UI/标题栏/导航地图正常（截图 `_shots/play_dis_silverpalace.png`），`End()` 后回到 `Idle`。
  - AI：`AiOfflineSelfCheck.Run` → **PASS（176 checks）**，覆盖 18 工具、两厅数字绑定 2/8、3 组×5 件、`switch_hall_group` 校验、分组语义与候选追问；`AiCommandMatcher.TryMatch` 实测：「去第一展厅 / 带我去镇馆之宝」→ `switch_hall hall_treasure`，“去第二展厅 / 切换到主题轮展厅” → `switch_hall hall_thematic`，“换到兽首组 / 看青瓷那组 / 换到竹木陶那组” → `switch_hall_group` 带对应 `group_id`，“下一组 / 上一组” → `action=next/prev`，“带我去有故事的地方 / 换个展厅” → 本地 `hall_intent`，“这个兽首是什么年代”不误判为分组命令。
  - 状态快照：`SceneStateSerializer.Capture` 在 `hall_treasure` 输出 `hall.scene_number=2, supports_disassembly=True, supports_voice=True, group_id=null, group_index=-1, group_count=0`；在 `hall_thematic` 输出 `hall.scene_number=8, supports_disassembly=False, group_id=group_celadon, group_name=千峰翠色 · 越窑青瓷, group_index=0, group_count=3, exhibit_total=15`（15 为全厅三组总数，当前组 5 件见 `exhibit_ids`）。
  - 待真机复验：APK 内 StreamingAssets 拆解资源在 PICO 上的 `jar:` 读取路径与后端下载兜底、语音预取在真机网络下的耗时、按数字进入与分组换景的实际观感；本轮未重新打 APK。

