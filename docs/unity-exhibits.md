# Unity 展品系统：glTF 加载、清单缓存与交互（T5–T8）

> 合并自原 `gltf-loading-spike.md`、`exhibit-manager.md`、`exhibit-interaction.md`、`exhibit-inspect.md`（2026-12-16 文档整理）。
> 当前环境：Unity **2022.3.62f3c1** · glTFast **6.0.1** · 目标设备 PICO Neo3（PICO SDK 2.5.3 内嵌）。
> 相关源码：`UnityVR/Assets/Scripts/Exhibits/`、`UnityVR/Assets/Editor/GltfSpike.cs`；后端契约见 [API.md](API.md) §2。

## 1. 现状总览

`SampleScene` 运行时由 `[RuntimeInitializeOnLoadMethod]` 自动创建/挂载展品系统，**不修改场景文件**（`LoginScene` 不创建）：

```text
GET {baseUrl}/exhibits  ──►  ExhibitManager + ExhibitCache（本地缓存/跨版本复用）
                                  ├─ glTFast 6.0.1 加载 glb → 展台 + 铭牌 + Turntable 转台 + MeshCollider + ExhibitInfo
                                  └─ ExhibitInteractor（射线拾取/高亮）→ ExhibitInfoPanel（信息面板）
                                                                               └─ ExhibitInspectController（放大观察/取出模式）
```

- 清单字段与 `/exhibits`、`/assets/{path}`、`/exhibitions/presets|switch` 契约见 [API.md](API.md) §2；
- 当前清单 `backend/content/exhibits.json` 为 version 5（19 件展品 + 12 块展板），换展预设见 `backend/content/exhibition_presets.json`；
- 实测截图：`docs/images/gltf-spike-*.png`、`exhibit-manager-play.png`、`exhibit-hall-layout.png`、`exhibit-preset-focus.png`、`exhibit-info-panel.png`、`exhibit-inspect-mode.png`。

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
4. 套圆柱展台（默认高 0.85 m）+ 正面 TextMesh 铭牌（名称 / 年代 · 类型，`Quaternion.identity`，从 -Z 入口方向正读，字号 `clamp(radius*0.06, 0.022, 0.06)`）+ `Turntable`（默认 1 rpm ≈ 6°/s）；
5. 每个 `MeshFilter` 加 `MeshCollider`，挂 `ExhibitInfo`（id / name / description / era / category / model_url / manifestVersion）；
6. Console 输出 `[Exhibit]` 日志：清单就绪、下载/缓存命中/跨版本复用/实例化、`总结：成功=19 失败=0 version=4 source=network`。

### 3.2 文件与可调参数

| 文件 | 说明 |
| --- | --- |
| `ExhibitModels.cs` | `ExhibitDto` / `ExhibitListResponse`（与 `/exhibits` 对齐，`JsonUtility` 可反序列化） |
| `ExhibitCache.cs` | 缓存路径、清单读写、版本枚举与清理、旧版本单件回退、`TryFindModelInOtherVersions` 跨版本复用 |
| `ExhibitManager.cs` | 主流程：拉清单 → 缓存/下载 → 实例化 → 展台/铭牌/转台/碰撞体 → 回退 |
| `Turntable.cs` | 绕世界 Y 轴自转（`rpm` 可调） |
| `ExhibitInfo.cs` | 每件展品的展签数据组件（T7 面板读取） |

Inspector 字段：`baseUrl`、`requestTimeoutSeconds`、`loadOnStart`、`maxConcurrentLoads`（预留）、`createPedestals`、`pedestalHeight`、`turntableRpm`、`addColliders`、`fallbackPosition`、`fallbackScale`。只读状态：`Status`、`CurrentVersion`、`TotalCount`、`LoadedCount`、`FailedCount`、`IsRunning`。

### 3.3 缓存目录与回退

`Application.persistentDataPath/cache/exhibits/`（Windows 本机示例：`C:\Users\<用户>\AppData\LocalLow\DefaultCompany\qmyyz\cache\exhibits\`）：

```text
cache/exhibits/
├── v4/
│   ├── manifest.json                  # 该版本 /exhibits 原始响应
│   └── models/<id>/<id>.glb           # model_url 去掉 /assets/ 后的相对路径
└── v<旧版本>/ …                        # 最多保留 1 个旧版本，供离线回退
```

- 同版本只下载一次；新版本加载结束后 `PruneVersions(version, 1)` 清理更老目录；
- 回退顺序：网络清单成功（下载失败时旧版本同 `model_url` 兜底）→ 本地最近 `v*/manifest.json`（`source=cache`）→ 内置兜底（`persistentDataPath/fallback_exhibit.glb`、`StreamingAssets/fallback_exhibit.glb`、开发机 `assets/models/sedan_chair/sedan_chair.glb`，版本号 0）→ 仅告警不生成；
- 实测（2026-12-16）：首次联网 19/19 下载实例化；二次进入缓存命中约 8 秒；停后端 `source=cache` 19/19；version 4 大厅落位 5 列×4 行 19/19；切 `focus` 预设（有效 version 5）6/6 跨版本复用缓存。

**踩坑**：`GltfImport.Dispose()` 会销毁已实例化资源（仅失败分支 Dispose）；铭牌 `Quaternion.identity` 才从入口正读；自动挂载改运行时创建，避免污染 `SampleScene.unity`；Unity MCP 域重载后会短暂断连，可用 `uvx --from mcpforunityserver==10.3.0 mcp-for-unity --transport http --http-url http://127.0.0.1:8080 --project-scoped-tools` 重连。

**已知限制**：`maxConcurrentLoads` 目前为顺序占位；展台/铭牌为占位样式（美术化留 T9/T15）；PICO 真机路径未实测；展板（`/panels`）尚未接入 Unity 场景（见 T12/T15）。

## 4. 射线拾取 + 信息面板（T7）

| 能力 | 实现 |
| --- | --- |
| 对准检测 | `ExhibitInteractor` 每帧从主相机（或可选 XR 手柄 `rayOrigin`）发 `Physics.Raycast`（默认 8 m），命中向上找 `ExhibitInfo`；未命中时按视线夹角 ≤ 8° 兜底（视线无遮挡） |
| 高亮 | 对展品全部 `Renderer` 用 `MaterialPropertyBlock` 叠加：glTFast 材质写 `baseColorFactor` / `emissiveFactor`（`_EMISSION`），Standard 写 `_Color` / `_EmissionColor`；移开 `SetPropertyBlock(null)` 恢复，不改共享材质 |
| 提示与选中 | 屏幕下方提示条「按 E / 扳机 查看 · 展品名」；`E` / `F`（桌面）、鼠标左键（锁定视角时）或手柄扳机（`PlayerInputRouter.Active.InteractDown`）触发 `Selected` 事件 |
| 信息面板 | `ExhibitInfoPanel` OnGUI 右侧卡片（深色半透明底 + 细边框 + 琥珀色竖条 + 系统微软雅黑）：`EXHIBIT · 展品信息` / 名称 / `年代 · 类型` / 简介（空则占位）/ 固定标注「教学示意性复刻，非馆藏真品 · 按 Esc 关闭」/ 关闭按钮 |
| 收起 | 关闭按钮、`Esc` 或再次交互键；`Show()` 暂停该展品转台，`Hide()` 恢复 |
| 挂载 | `ExhibitUIAutoSetup`（`[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`）：仅 `SampleScene` 且存在 `_VR_Player` 时挂 `ExhibitInteractor` 并新建 `_ExhibitUI`（`ExhibitInfoPanel`），不改场景文件 |

关键参数（`ExhibitInteractor`）：`distance=8`、`assistAngle=8°`、`highlightColor=#FFAD38`、`highlightIntensity=0.14`、`highlightTint=0.22`。

验证（2026-12-16，Unity 2022.3.62f3c1 Play）：缓存进入 `成功=19`；把相机移到青瓷堆塑罐前 2.4 m 调 `Scan()` → `Current=celadon_stack_jar`、`Prompt=按 E / 扳机 查看 · 青瓷堆塑罐` 并出现琥珀高亮；`Select()` → 面板显示（`docs/images/exhibit-info-panel.png`）、转台暂停；`Hide()` → 恢复；Console 0 error。

**已知限制**：OnGUI 在 VR 头显不显示（编辑器/桌面演示用，真机 UI 留后续统一迁移）；glTFast 的 `_EMISSION` 变体打包时可能被剔除（届时退化为颜色 tint）；与门交互共用 `E` 键但距离互不冲突；拾取依赖 19 件全量 `MeshCollider`。

## 5. 放大观察（「取出」模式，T8）

1. **入口**：选中展品、面板打开时再按交互键（`E` / `F` / 扳机）或点面板底部「放大观察」按钮。
2. **进入（约 0.42 s SmoothStep）**：关闭面板、暂停转台、禁用 `ExhibitInteractor` 与 `FirstPersonController`；把展品 `Model` 移到相机前方观察位（按 FOV 与包围盒自适应，`fitMargin=1.5`，距离夹在 0.28–1.2 m；青瓷堆塑罐实测约 0.59 m）；包围盒半径超过 `maxObserveRadius=0.32 m` 的大件（如万工轿）等比缩小观察；全屏半透明黑遮罩 `dimAlpha=0.76`。
3. **观察中**：鼠标左键拖动 / `A·D`（`IPlayerInput.Move.x`，XR 摇杆 X）绕世界 Y 轴旋转（`dragSensitivity=3.2`、`keyRotateSpeed=110°/s`）；滚轮 / `W·S` 缩放（`zoomSpeed=0.7`、`wheelZoomStep=0.08`，范围 0.6–1.55 倍）；顶部标题、右上「返回」、底部操作提示。
4. **返回（约 0.35 s）**：`E / F / 扳机`、`B`（桌面/XR 副按键）、`Esc` 或「返回」按钮 → 平滑恢复原 world 位姿与 `localScale`，恢复转台、重新启用拾取并 `Scan()`、恢复第一人称；面板保持收起。

文件：`ExhibitInspectController.cs`（新增状态机 Idle / Entering / Inspecting / Exiting，公开 `Begin(ExhibitInfo)` / `End()` / `IsInspecting` / `CurrentInfo` / `StateName`）、`ExhibitInfoPanel.cs`（「放大观察」按钮）、`ExhibitInteractor.cs`（面板打开时交互键进入取出）。

验证（2026-12-16，缓存 v3）：`Begin(jar)` → `Entering` → `Inspecting`（0.59 m 观察位，截图 `docs/images/exhibit-inspect-mode.png`）；`End()` → `Idle`，`modelLocal=(0, 0.85, 0)`、`localScale=(1,1,1)`，`turntableRunning=True`、`interactorEnabled=True`、`firstPersonEnabled=True`，Console 0 error。

**已知限制**：标题/提示/返回按钮同为 OnGUI，VR 头显不显示（XR 旋转已接 `IPlayerInput.Move`，返回接扳机与 `JumpDown`）；仅绕竖直轴旋转 + 缩放；大件等比缩小观察（不改写清单 `scale`，返回恢复）；退出时 `Scan()` 依当前朝向重新判定高亮；桌面端 1–9 传送键在取出模式下仍可用（会改变相机位置）。

## 6. 文件与截图索引

- 运行时脚本：`UnityVR/Assets/Scripts/Exhibits/ExhibitModels.cs`、`ExhibitCache.cs`、`ExhibitManager.cs`、`Turntable.cs`、`ExhibitInfo.cs`、`ExhibitInteractor.cs`、`ExhibitInfoPanel.cs`、`ExhibitInspectController.cs`
- 编辑器验证：`UnityVR/Assets/Editor/GltfSpike.cs`
- 依赖：`UnityVR/Packages/manifest.json`（`com.unity.cloud.gltfast: 6.0.1`、XRI 2.0.0、PICO SDK 2.5.3 内嵌）
- 文档相关截图：`docs/images/gltf-spike-sedan_chair.png`、`gltf-spike-bamboo_brushpot.png`、`exhibit-manager-play.png`、`exhibit-hall-layout.png`、`exhibit-preset-focus.png`、`exhibit-info-panel.png`、`exhibit-inspect-mode.png`