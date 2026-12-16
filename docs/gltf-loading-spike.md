# Unity 运行时 glTF 加载验证（T5 spike）

> 验证时间：2026-12-16　环境：Unity 2022.3.62f3c1（`I:\soft\Unity\Editor\2022.3.62f3c1`）· Windows DX11 · 已装 MCP for Unity
> 结论先行：**采用 glTFast `com.unity.cloud.gltfast@6.0.1`**，零编译错误，两件 19 件清单中的展品 `.glb` 均可直接运行时加载并还原贴图/材质，**无需走 FBX 静态导入兜底**。

## 1. 结论

| 项目 | 结论 |
| --- | --- |
| 方案 | Unity 官方包 **glTFast**（UPM 包名 `com.unity.cloud.gltfast`，版本 `6.0.1`，声明支持 Unity 2020.3+，在 2022.3.62f3c1 实测可用） |
| 依赖解析 | 直接走 `packages.unity.com`（无需代理），自动解析 `com.unity.burst@1.8.21`、`com.unity.mathematics@1.3.1` |
| 编译 | 0 error，0 warning（新增代码）；控制台仅剩原有 `com.unity.collab-proxy` 版本提示与 MCP WebSocket 噪声 |
| 材质 / 贴图 | GLB 内嵌贴图（albedo 2048×1024、2048×512）自动生成 `glTF/PbrMetallicRoughness` 材质，金属度/法线关键字（`_METALLICGLOSSMAP` / `_NORMALMAP`）正确挂上 |
| 透明材质 | 万工轿彩绘玻璃 `M_Sedan_Glass` 被自动判定为透明（`renderQueue=3000`，关键字 `_ALPHAPREMULTIPLY_ON`），半透明混合正常 |
| 加载耗时（编辑器，本地 file://） | 七千面级 ~260 ms 加载 + ~37 ms 实例化；一万八千面级 ~172 ms + ~32 ms |
| 结论 | 选 glTFast 6.0.1；`docs/后续制作计划.md` 的 Q1 按此拍板 |

## 2. 集成步骤（复现）

1. `UnityVR/Packages/manifest.json` 的 `dependencies` 增加一行：

   ```json
   "com.unity.cloud.gltfast": "6.0.1"
   ```

   同时自动写入 `UnityVR/Packages/packages-lock.json`（新增 gltfast / burst / mathematics 条目）。
2. 让编辑器重新解析包：直接改 manifest 后 Unity 不一定马上响应，本次通过 Unity MCP 调
   `manage_packages {"action":"resolve_packages"}` 触发重解析（约 25 s 后 `Library/PackageCache/` 出现
   `com.unity.cloud.gltfast@6.0.1`、`com.unity.burst@1.8.21`、`com.unity.mathematics@1.3.1`），随后
   `refresh_unity` 触发编译（首次含 Burst 编译约 40–60 s）。
3. 新增编辑器脚本 `UnityVR/Assets/Editor/GltfSpike.cs`（不参与构建），菜单 **`NB9/glTF Spike/`**：
   - `Load Bamboo Brushpot (2.7 MB)` / `Load Sedan Chair (1.2 MB)`：用 `GltfImport` 以 `file:///E:/.../assets/models/<id>/<id>.glb` 加载并
     `InstantiateMainSceneAsync` 到 `SampleScene` 入口外广场（`x=-0.65, z=-70, y=地面 0.20`），把过小的展品等比放大到 0.8 m 高便于观察；
     结果写 JSON 报告到 `%TEMP%/nb9_gltf_spike_report.json` 并在 Console 打 `[GltfSpike] ...` 日志。
   - `Clear Spike Objects`：删除 `GltfSpikeRoot`。
   - 验证后已清理对象并重载 `SampleScene`（`isDirty=false`、`rootCount=4`，场景文件未改动）。

### 两个踩坑记录

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| 菜单执行后报 `InvalidOperationException: The following game object is invoking the DontDestroyOnLoad method: glTF-StableFramerate` | `new GltfImport()` 默认构造在 `deferAgent==null` 时会 `new GameObject("glTF-StableFramerate") + DontDestroyOnLoad(...)`，编辑模式不允许 | 编辑器内改用 `new GltfImport(deferAgent: new UninterruptedDeferAgent())`（不分帧，一次性加载完）；运行时（T6）仍用默认 `TimeBudgetPerFrameDeferAgent` 分帧加载 |
| 编译警告 `CS0618: 'GltfImportBase.InstantiateMainScene(Transform)' is obsolete` | glTFast 6 推荐异步版本 | 改为 `await _gltf.InstantiateMainSceneAsync(root.transform)`，用 `EditorApplication.update` 轮询 Task 完成后再统计与写报告 |

## 3. 验证结果

| 展品 | 文件 | 加载 | 实例化 | MeshRenderer | 三角面 | 顶点 | 材质 | 贴图 | 原始包围盒 (m) | 报告 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `bamboo_brushpot` 浅刻「蕺山鸟扇」竹笔筒 | 2.80 MB GLB | 263.5 ms | 37.2 ms | 8 | 7,788 | 4,679 | 1 | 1（`bamboo_brushpot_albedo` 2048×1024） | 0.091 × 0.140 × 0.091（预览放大 5.71×） | `%TEMP%/nb9_gltf_spike_report_brushpot.json` |
| `sedan_chair` 万工轿 | 1.20 MB GLB | 172.4 ms | 31.6 ms | 75 | 18,529 | 28,243 | 5 | 2（`sedan_eave_albedo` 2048×512、`sedan_glass_albedo` 2048×1024） | 1.14 × 2.22 × 2.44 | `%TEMP%/nb9_gltf_spike_report_sedan.json` |

材质明细（来自报告）：

- `bamboo_brushpot`：`M_Brushpot_Bamboo` / `glTF/PbrMetallicRoughness` / renderQueue 2000 / 关键字 `_METALLICGLOSSMAP`, `_NORMALMAP`。
- `sedan_chair`：`M_Sedan_Lacquer`、`M_Sedan_Gold`、`M_Sedan_Wood`、`M_Sedan_EaveBoard`（带檐板贴图）、`M_Sedan_Glass`（renderQueue 3000、`transparent=true`、关键字 `_ALPHAPREMULTIPLY_ON`）。

截图（Scene 视图，`manage_camera screenshot capture_source=scene_view` 采集，已存至 `docs/images/`）：

![万工轿](images/gltf-spike-sedan_chair.png)

![竹笔筒](images/gltf-spike-bamboo_brushpot.png)

实测三角面与 `assets/models/README.md` 的统计一致（7788 / 18529），说明 GLB 忠实还原了 Blender 源模型；竹笔筒的贴图刻线人物与竹纹、万工轿的朱漆/金顶/排穗/龙头/彩绘玻璃在 Unity 默认渲染管线下观感正常。

## 4. 已知限制与 T6 注意事项

1. **编辑器验证用的是 `file://` 本地路径**；PICO / Android 真机不支持 `file://`，T6 必须改为 HTTP：
   `UnityWebRequest` 拉 `http://<PC 局域网 IP>:8000/exhibits`，再让 glTFast `Load(url)`（默认 DownloadProvider 内部走 UnityWebRequest）下载 `/assets/<id>/<id>.glb`，或先下载到 `persistentDataPath/cache` 再 `Load(byte[])`。
2. **DeferAgent**：运行时不要传 `UninterruptedDeferAgent`（会卡主线程），用默认（`TimeBudgetPerFrameDeferAgent`）分帧加载并配进度回调；编辑器 spike 只是为绕开 `DontDestroyOnLoad` 限制。
3. **透明材质排序**：glTFast 自动把玻璃设为 renderQueue 3000 + Premultiply。编辑器观感正常；PICO 立体渲染下多层透明（彩绘玻璃 + 排穗）若出现排序问题，T6/T13 时可给 `M_Sedan_Glass` 单独指定材质或拆渲染层。
4. **面数预算**：19 件合计约 39.3 万三角面（单件最大 `bronze_mirror_chariot` 6.6 万）。按计划同屏 ≤ 6 件、远离卸载；T10 再视真机内存决定是否出 1024 贴图 `_lite.glb`。
5. **首次编译/打包**：引入 Burst 1.8.21 后首次编译变慢（约 1 分钟）；打 Android/PICO 包时若 glTFast 的 shader 变体被剔除，把 `glTF/PbrMetallicRoughness` 加入 Graphics → Always Included Shaders（T13 真机打包时确认）。
6. **API 变化**：glTFast 6 用 `GltfImport.Load(string url)` + `InstantiateMainSceneAsync(Transform)`，旧教程里的同步 `InstantiateMainScene` 已过时，别混用。
7. **WebGL 无关**：本项目目标是 PICO/Android 与桌面编辑器，不需要 glTFast 的 Coroutine/WebGL 兜底路径。

## 5. 回退方案（未启用）

若后续真机集成出现不可解问题（如内存超限 / 与 XR 渲染冲突）：用 Blender 批量把 glb 转 FBX 静态导入 +「本地清单切换 prefab」兜底，动态加载用 Web 预览页（T17）补证。当前 spike 已通过，不启用。

## 6. 相关文件

- `UnityVR/Packages/manifest.json`、`UnityVR/Packages/packages-lock.json`
- `UnityVR/Assets/Editor/GltfSpike.cs`（+ `.meta`）
- `docs/images/gltf-spike-sedan_chair.png`、`docs/images/gltf-spike-bamboo_brushpot.png`