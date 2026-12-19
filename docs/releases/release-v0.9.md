# NB9 v0.9 发布说明

> 日期：2026-12-19　｜　对应 `main`：`0847cbe`（发布文档提交，tag 指向此提交；代码基线 `0877523`）　｜　tag `v0.9`
> 发布依据：用户 2026-12-19 指示“你整理发布一下今天的任务到此结束了”；按既有约定，未在自动环境完成的 Unity Play / PICO 真机验收项在本文如实标注；不复用/不改动 `v0.2`–`v0.8`。

## 一、本版亮点

1. **宁波博物馆内部场景还原并入 `main`（`feature/museum-interior` 全量合入）**：
   - 阶段 0–4：`backend/content/museum_interior_layout.json` 布局规范（7 分区 / 13 prefab / 47 摆放点）、`docs/validate_museum_interior.py` 与后端布局测试；`MuseumInteriorSetup.cs` 幂等场景层生成器（菜单 ⑦ / ⑦b）、`MuseumInteriorRuntimeSetup.cs`、`MuseumInteriorController.cs`；9 个共享材质 `M_Int_*` 与 11 张内部纹理；入口大厅 `AtmosphereFill` 485 件、二层西厅/东厅/望楼平台与中庭木船 `V2_SecondFloor` 485 件 / `V2_CentralAtrium` 128 件、大厅巨型瓦爿墙建筑切片 `V3_HallLandmark` 62→17 合并件。
   - 性能：常驻静态陈设按材质合并网格（`CombineStaticDecor`/`CombineLandmarkModules`）、`ExtendedExhibitManager.limitOneBatchInNormalTour` 与 `ExhibitManager.maxLoadedBatches=1` 限批、展品/扩展聚光阴影恒 None；合并网格资产 49 个，根渲染件 2211→489，不新增碰撞/实时灯（实时灯 2 盏、无阴影）。
   - 北侧大厅 V4 装饰与钢琴岛（用户 2026-12-19 追加）：`BuildV4NorthHall` / `AddV4GrandPiano` / `AddV4Bench`，含圆形低台三角钢琴、展牌、瓦爿墙背板/发光龛、声学云、东墙木格栅墙、西墙展板、长椅/展柜/竹盆/梁格灯带/垂幅/吊灯/地面导引线；`V4北侧大厅原始件=611→合并后=9`，避让 x=-20 北向主通道；`docs/images/museum-interior-v4-north-hall.png`、`museum-interior-v4-piano.png`。
   - 验证截图：`docs/images/museum-interior-perf2-{atrium,2f-west,2f-east}.png` 及阶段 2–4 / V2 / V4 系列；设计与回退见 `docs/design/museum-interior-restoration.md`。
2. **任务池第 15 项：8 件开放许可教学示意模型接入**：
   - C01 龙泉窑青瓷碗、C05 史前陶罐、C07 磨制石斧、C09 中国古代帆船复原、C11 铜印「好」、C13 双层中式婚嫁礼篮、C15「晋归义胡王」印、C18 备前国分寺轩丸瓦；许可 6 件 CC BY 4.0、1 件 CC BY-SA 4.0（C07）、1 件 CC0 1.0（C05）；均为教学示意/同类器物、非宁波博物馆馆藏真品。
   - **原模型保留、减面另存副本**：原始下载 GLB 保留在 annex `models/<id>/<uid>_source.glb`（228,853,372 B），优化件为独立副本 `models/<id>/<id>_optimized.glb`（18,581,296 B / 160,000 tris）；`RSI/tools/task15_convert_glb.py` 拒绝输出覆盖输入并在导出后复核原 SHA256（未入库 RSI 工具）。
   - 接入：`assets/models/extended_index.json` 新增第 4 组 `task15_open_license`（扩展 69→77 件、总模型 108 件）；特别展 Stage G + 任务 15 共用 64 槽、已用 57 槽；8 张 `.webp` 封面、8 条语音导览入 `docs/audio/`；网页图鉴/数据/文档同步至 108 件、语音 108 条（25,142,647 B）；教学边界 `teaching_label` 透传至桌面/头显信息卡、放大观察卡片与语音导览事实行。
3. **T12 实时拆解入口补全（桌面 + 头显）**：`ExhibitUIAutoSetup` 自动挂载 `ExhibitDisassemblyController`；桌面信息卡「结构拆解（实时）」按钮；头显 R3 进入、右摇杆拖动进度、R3 暂停/播放、A/X 复位、B/Y 返回；世界空间标注与锚点引线、L3 开关标注；加载态即暂停控制与失败恢复。
4. **工程与体验细节**：`PXR_SDKSettingAsset` 忽略 PICO SDK 推荐配置弹窗（`03aa6e7`）；`ExhibitAudioGuide.FactLine` 特别展事实行、`ExhibitWorldUI` 信息卡 best-fit 下限与行距收紧、`ExhibitInspectController` 特别展卡片高度/字号适配；新增 `docs/design/task15-open-license-ingest.md`、`assets/models/task15/README.md` 并同步 `docs/design/git-annex-assets.md`（annex 合计 57 件）。

## 二、验证结果

| 项目 | 结果 |
| --- | --- |
| 后端测试 | `backend\.venv\Scripts\python.exe -m pytest -q` → **98 passed** |
| 内部场景布局校验 | `docs\validate_museum_interior.py` → **ok=true**（zones=7 / prefabs=13 / placements=47 / errors=[]） |
| 展示数据 | `docs\build_preview_data.py --check` → **ok=true**（扩展 77 / 任务 15 8 / 总模型 108；主展 31 / 面板 12 / 拆解 5） |
| 布局校验 | `docs\validate_extended_layout.py` → **ok=true**（扩展 77 / task15_slots 8 / 25 批 / 最小槽间距 3.5 m） |
| 音频校验 | `docs\validate_audio_scripts.py`、`docs\validate_audio_index.py` → **ok=true / count=108**（31 主 + 77 扩展） |
| Unity 静态编译 | Roslyn 全量 `csc` → **exit 0**（0 error，仅既有 CS0649/CS0414 warning） |
| Unity 菜单 ⑦ + Play（MCP 实测） | 菜单 ⑦ 保存成功：`V3=62→17`、`V4=611→9`、合并后组渲染件 `7/9/7/9`、合并网格资产 49、根渲染件 `2211→489`、`保存场景=True`；Play 中 `V4_NorthHall` 9 Renderer / 0 Collider / 0 Light；全场景 Light `total=23 / enabled=21 / shadowNonNone=1`；Console 脚本错误 0（仅 MCP ScreenshotUtility 工具提示 5 条） |
| Git/LFS | 本版相对 `v0.8` 共 37 个提交、133 个文件变更；40 个 LFS 文件（内部纹理 10、任务 15 音频 8、场景截图 22）随 `main` 上传；阶段 G 49 件与任务 15 原始/优化 GLB 仍由本地 `nb9-assets-annex` 托管，不入 nb9 Git/LFS |

## 三、已知限制 / 未验证

- **PICO Neo3 真机与 30 s Profiler 人工验收未完成**：Editor Play 与 MCP 已验证菜单 ⑦/场景生成/V4 截图/静态合并与灯光基线；F-3 语音互斥（导览加载中 `IsLoading` 期间停止 TTS 的注释一致性小缺口）与 PICO 真机链路仍待后续轮次/人工复测。
- **内部场景为本地生成态**：`UnityVR/Assets/Scenes/SampleScene.unity` 的 V4 生成状态与 `UnityVR/Assets/Generated/InteriorMeshes/` 未提交进仓库；克隆后需在 Unity 中执行菜单 `Tools/宁波博物馆/⑦ 生成内部场景层（阶段2·共享材质与灯光）` 重新生成并保存（回退用 ⑦b）。`MuseumInteriorSetup.cs` 与共享材质/纹理已在本版入库。
- **阶段 G 49 件与任务池第 15 项模型二进制不在 GitHub/LFS**：需从 `nb9-assets-annex` 或团队网盘补齐；阶段 G 49 件与任务 15 8 件本地运行副本在 `assets/models/` 被 `.git/info/exclude` 忽略。
- **V3/V4 未含碰撞体与实时灯**（沿用 V2 视觉陈设约定）；北侧大厅若后续需要阻挡穿模，可单独补简单 BoxCollider。
- 电子屏 `ScreenAnchor_<id>`/`media` 锚点与服务/临展占位仍待配置；本版未改后端既有主展品/换展协议与 version 8 清单。

## 四、发布记录

- 基线提交：`main` `0877523`（将 `feature/museum-interior` 快进合入 `main`，随后本文件及文档同步提交后打 annotated tag `v0.9`）。
- Tag：`v0.9`（GitHub Release 标题：NB9 v0.9 · 博物馆内部场景还原、8 件开放许可模型与 T12 拆解补全）；`v0.2`–`v0.8` 保持不变。
- 推送：`origin/main` 快进到 v0.9 发布提交；本版 40 个 LFS 对象（内部纹理、8 条任务 15 语音、场景截图）随 `git push origin main` 上传；不推送阶段 G/任务 15 GLB 与任何大模型文件。
- GitHub Release：https://github.com/Astroxleduo/nb9/releases/tag/v0.9（2026-12-19 已发布，标记 Latest；tag `v0.9` → 提交 `0847cbe`）。
- 回退：如需回退，可在 `main` 上对 v0.9 范围提交做 revert 后发布补丁；旧 tag `v0.2`–`v0.8` 不受影响；内部场景可执行菜单 ⑦b 一键回退基线。
