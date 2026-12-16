# 展品管理器 ExhibitManager（T6）

> 对应计划：`docs/后续制作计划.md` T6「Unity 清单拉取 + 缓存 + 生成展品」
> 验证：Unity 2022.3.62f3c1 编辑器 Play 模式 + 本地后端 `http://127.0.0.1:8000`（10.3.0 glTFast）

## 1. 它做什么

进入 `SampleScene` 后自动创建 `_ExhibitManager`（`[RuntimeInitializeOnLoadMethod]`，**不需要改场景文件**，`LoginScene` 不会创建），然后：

1. `GET {baseUrl}/exhibits` 拉清单；与本地缓存 `version` 比对（同版本时仍以服务端为准刷新 `manifest.json`，不重复下载模型）；
2. 逐件确认 `/assets/<id>/<id>.glb` 已缓存：当前版本目录没有时，先在其他版本缓存里找同一个 `model_url` 并复制过来（换展复用，不联网），都没有才下载（`UnityWebRequest`，下载到 `.part` 再改名，避免半截文件被当成缓存）；
3. 用 glTFast 加载（`GltfImport.Load(byte[])` + `await InstantiateMainSceneAsync(parent)`），按清单 `position / rotation / scale` 摆放；
4. 套圆柱展台（默认高 0.85 m）+ 正面 TextMesh 铭牌（名称 / 年代 · 类型，`Quaternion.identity`，从 -Z 入口方向看是正字）+ `Turntable` 转台（默认 1 rpm ≈ 6°/s）；
5. 给每个 MeshFilter 加 `MeshCollider`（T7 射线拾取用），并挂 `ExhibitInfo`（保存 id / name / description / era / category / model_url / manifestVersion）；
6. Console 输出 `[Exhibit]` 日志：清单就绪、每件下载/缓存命中/跨版本复用/实例化、`总结：成功=19 失败=0 version=4 source=network`。

## 2. 文件

| 文件 | 说明 |
| --- | --- |
| `UnityVR/Assets/Scripts/Exhibits/ExhibitModels.cs` | `ExhibitDto` / `ExhibitListResponse`（与 `/exhibits` 字段对齐，`JsonUtility` 可反序列化） |
| `UnityVR/Assets/Scripts/Exhibits/ExhibitCache.cs` | 缓存路径、清单读写、版本枚举与清理、旧版本单件回退、`TryFindModelInOtherVersions` 跨版本复用 |
| `UnityVR/Assets/Scripts/Exhibits/ExhibitManager.cs` | 主流程：拉清单 → 缓存/下载 → 实例化 → 展台/铭牌/转台/碰撞体 → 回退 |
| `UnityVR/Assets/Scripts/Exhibits/Turntable.cs` | 绕世界 Y 轴自转（`rpm` 可调） |
| `UnityVR/Assets/Scripts/Exhibits/ExhibitInfo.cs` | 每件展品的展签数据组件（T7 面板读取） |

可在 Inspector 调整的字段（`ExhibitManager`）：`baseUrl`、`requestTimeoutSeconds`、`loadOnStart`、`maxConcurrentLoads`（预留）、`createPedestals`、`pedestalHeight`、`turntableRpm`、`addColliders`、`fallbackPosition`、`fallbackScale`；只读状态：`Status`、`CurrentVersion`、`TotalCount`、`LoadedCount`、`FailedCount`、`IsRunning`。

## 3. 缓存目录

`Application.persistentDataPath/cache/exhibits/`（本机为 `C:\Users\<用户>\AppData\LocalLow\DefaultCompany\qmyyz\cache\exhibits\`）：

```
cache/exhibits/
├── v4/
│   ├── manifest.json                  # 该版本 /exhibits 原始响应
│   └── models/<id>/<id>.glb           # model_url 去掉 /assets/ 后的相对路径
└── v<旧版本>/ …                        # 最多保留 1 个旧版本，供离线回退
```

- 同一 `version` 目录内的模型只下载一次，重启进 Play 直接命中缓存（实测第二次进入十秒内完成 19 件）；
- 换展（有效 `version` 递增）时模型文件未变，`TryReuseFromOtherVersion` 从其他版本目录复制过来，不联网下载（实测切到 focus 预设 v5 后 6/6 立即完成）；
- 新版本加载全部结束后调用 `PruneVersions(version, 1)` 删除更老的目录。

## 4. 回退策略（由强到弱）

1. 网络清单成功 → 用网络清单；逐件下载失败时若旧版本缓存里有同 `model_url` 的文件，用旧文件顶上；
2. 网络清单失败 → 读取本地最近一份可用的 `v*/manifest.json`（`source=cache`），模型全部从缓存实例化（**实测停掉后端后进入 Play：`source=cache`，成功 19/19**）；
3. 连清单缓存都没有 → 进入「内置兜底」：按顺序找 `persistentDataPath/fallback_exhibit.glb`、`StreamingAssets/fallback_exhibit.glb`、开发机仓库 `assets/models/sedan_chair/sedan_chair.glb`，找到就生 1 件「万工轿（内置兜底）」（版本号 0，放在 `fallbackPosition` 入口广场处）；都找不到则只打告警、不生成展品，不影响漫游。

## 5. 实测记录（2026-12-16）

| 场景 | 结果 |
| --- | --- |
| 首次联网（后端 8000 在跑） | `[Exhibit] 清单就绪 source=network version=3 count=19` → 19 次「下载完成」→ 19 次「实例化完成」→ `[Exhibit] 总结：成功=19 失败=0 version=3 source=network`；三角面数与 `assets/models/README.md` 一致（7788 / 18529 / 27688 …） |
| 二次进入（缓存已有） | 19 件全部「缓存命中」，约 8 秒完成 |
| 停掉后端再进入 | 拉清单失败告警 → `使用本地缓存清单 version=3 count=19` → `总结：成功=19 失败=0 version=3 source=cache` |
| version 4 大厅落位（2026-12-16） | 19 件落在一层大厅南半区 5 列×4 行（y=-0.7，按件缩放），Play 后 `成功=19 失败=0 version=4`，铭牌从入口方向正读，截图 `docs/images/exhibit-hall-layout.png` |
| 换展 focus 预设（有效 version 5） | 后端 `POST /exhibitions/switch {"preset":"focus"}` → 重进 Play `成功=6 失败=0 version=5`（模型跨版本复用缓存），截图 `docs/images/exhibit-preset-focus.png` |
| 截图 | `docs/images/exhibit-manager-play.png`（Scene 视图：青瓷堆塑罐站在展台上，后方是东汉铜镜等，铭牌文字正常、不镜像） |

联调命令（测试完已停掉后端）：

```powershell
cd backend
.\.venv\Scripts\python.exe -m uvicorn app.main:app --host 127.0.0.1 --port 8000
# Unity 编辑器里直接 Play（当前场景 SampleScene 即可，会触发自动创建 _ExhibitManager）
# 也可通过 Unity MCP：manage_editor play / stop、read_console 过滤 "[Exhibit]"、manage_camera screenshot
```

## 6. 踩坑记录

1. **`GltfImport.Dispose()` 会销毁已实例化的资源**：glTFast 6 的 `Dispose()` 会 `Destroy` 它创建的 Mesh / Material，实例化成功后调用会让展品只剩空节点、不可见。现在只在失败分支 Dispose，成功分支保留（内存由场景对象持有）。
2. **铭牌朝向**：TextMesh 在 `Quaternion.identity` 下从 -Z 方向看是正字，放在展台 `-Z` 面（入口侧）正好面向观众；曾误以为需要绕 Y 转 180°，结果从入口看是镜像反字，已改回 identity；字号按展台半径 `clamp(radius*0.06, 0.022, 0.06)`。
3. **自动创建不污染场景**：曾用编辑器菜单把 `_ExhibitManager` 存进 `SampleScene.unity`，导致 Unity 2022.3 重存场景时整份 scene 反序列化格式大改（+2800 行噪声 diff）。改为运行时 `AutoBootstrap` 后场景文件零改动。
4. **MCP 在域重载后会短暂失联**：`refresh_unity` / 脚本重编译触发域重载时，MCP for Unity 插件的 WebSocket 会断开，自动重启的 `mcp-for-unity` 服务偶发退出；手动执行 `uvx --from mcpforunityserver==10.3.0 mcp-for-unity --transport http --http-url http://127.0.0.1:8080 --project-scoped-tools` 即可重连（不是本功能代码问题）。

## 7. 已知限制 / 待后续

- **摆位已按大厅实测落位**（`exhibits.json` version 4）：一层大厅南半区 5 列×4 行（x ∈ {-10,-5,0,5,10}，z ∈ {-48,-42,-36,-30}，y=-0.7），小件按 `scale` 放大、万工轿缩为 0.42，详见 `backend/content/README.md`；后续若调整展线只改清单的 `transform` 并递增 `version`，客户端无需改代码。
- 后端换展接口（`GET /exhibitions/presets`、`POST /exhibitions/switch`）已实现，客户端下次进入 Play 自动按新集合实例化（见 `docs/API.md` §2.5）。
- `maxConcurrentLoads` 目前只是顺序执行的占位字段（逐件下载+实例化，首轮 19 件实测约 1 分钟可控）；若真机首轮太慢再改并发/分批。
- 展台与铭牌为占位样式（深灰圆柱 + 白色 TextMesh），美术化的展台/展签留 T9/T15。
- PICO 真机路径未实测（`File.ReadAllBytes` + glTFast 默认 defer agent，Android 上缓存目录为应用私有 persistentDataPath）；`fallback_exhibit.glb` 如需真机兜底要把文件放进 `StreamingAssets`。
- `panels`（12 块展板）本任务未接，留 T15。