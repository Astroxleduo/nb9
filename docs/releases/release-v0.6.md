# NB9 v0.6 发布说明

> 日期：2026-12-19　｜　对应 `main`：E-4 Unity / VR 语音导览合并提交（tag `v0.6`）
> 发布依据：用户已授权「重大更新完成后即可继续发 Release，不强制先做 Unity Play 验收，但发布说明须如实标注未验证项」（`docs/planning/重大决策待确认.md` M12/M13）。

## 一、本版亮点

1. **T27 语音导览 E-4：Unity / VR 导览（31 件主展品）**：新增 `ExhibitAudioGuide.cs`，与 `ExhibitInfoPanel`、`ExhibitInspectController`、`ExhibitWorldUI` 联动；仅 31 件主展品（19 宁波 + 12 兽首）且在 `voice_index.json`/`audio-scripts.json` 中的 id 启用，扩展 20 件与旧归档/非索引 id 无语音入口。
2. **按需加载与单音源**：不自动播放，首次点击播放时才经后端 `GET /assets/docs/audio/<id>.mp3` 下载并缓存 `AudioClip`；全场仅一个 2D `AudioSource`；切换展品、关闭面板、退出放大观察或展品批次卸载时停止并释放 `AudioClip`；加载失败显示「音频不可用」且可重试，不阻塞 3D 浏览与其它交互。
3. **播放控制**：桌面信息面板新增语音导览区（播放/暂停、重播、静音、音量±、状态/时间），快捷键 P 播放/暂停、R 重播、M 静音；XR 信息卡 `R3` 播放/暂停、`≡` 重播，放大观察时 `B` 退出；进入放大观察时同一展品语音继续播放并在检视字幕条显示。
4. **同步字幕与世界空间 UI**：按口播稿标点分句，按 `AudioSource.time / clip.length` 按句长权重估算当前句并高亮，显示上下文；桌面 IMGUI 面板与 XR 世界空间 `AudioCanvas`/`InspectAudioCanvas` 均显示状态、上一句/当前句/下一句与提示；5 件推测复原显示「推测复原，非文物实测」，其余显示「教学示意 · 非文物实测」；鸡头壶保留「盘口没有盖」「结构分区示意，并非实际装配」原稿边界。
5. **后端只读音频路由**：新增 `GET/HEAD /assets/docs/audio/{file_name}`（仅单层 `.mp3`/`.json`，ETag/304、Range/206、mp3 immutable、json no-cache）与 `GET/HEAD /assets/audio-scripts.json`；拒绝目录穿越/未知后缀（`404 ASSET_NOT_FOUND`）；不复制音频到 `assets/models`，不改 `/exhibits` 清单/换展/批次接口与 version 8。
6. **既有内容保持**：E-1/E-2 的 31 条口播稿与 31 条 64 kbps 单声道 MP3（LFS）保持入库；E-3 网页语音导览播放器（v0.5）保持；`validate_audio_scripts.py`、`validate_audio_index.py` 通过；v0.4/v0.5 保持不动。

## 二、验证结果

| 项目 | 结果 |
| --- | --- |
| 后端测试 | `backend\.venv\Scripts\python.exe -m pytest backend\tests -q` → **54 passed, 1 warning**；新增 `test_audio_get_head_and_range`、`test_audio_catalog_and_scripts`、`test_bad_audio_paths_are_404`（404 覆盖不存在 mp3 / 非白名单后缀 / 目录穿越 / 缺失口播稿）；运行中后端已重启，`/assets/docs/audio/voice_index.json` 200 |
| 音频校验 | `docs/validate_audio_scripts.py`、`docs/validate_audio_index.py` 均 exit 0；31 条，单条 276–390 KB（≤1 MB） |
| Unity 编译 | `refresh_unity` 后无 C# 编译错误，Assembly-CSharp 更新；Play 自动挂载 `_ExhibitUI` 并加载语音索引 `CatalogCount=31` |
| `bronze_yue_rowing` | 语音区显示、初始「点击播放」；点击后播放（`clip=45.06s`），4 s 后 `t=4.78s` 且字幕切到第 2 句；暂停（`t=23.27s`）/继续、静音/取消静音、重播（回到 0）正常；全场 `AudioSource=1` |
| `celadon_chicken_ewer` | 切换时旧 `AudioClip` 释放、`playingCount=0`；点击后播放（`39.86s`）；拖到 50% 时当前句「拆解展示是结构分区示意，并非实际装配。」、上一句「需要说明，这件器物的盘口没有盖；」 |
| `zodiac_dragon` | `inferred=true`、事实标注「推测复原，非文物实测」；播放 `43.44s`，字幕正常；XR 模式世界空间 `AudioCanvas` 高亮当前句与手柄提示 |
| 放大观察联动 | `inspect.Begin` 后信息面板关闭但语音保留播放，`InspectAudioCanvas` 显示当前句与「语音继续播放 · B 退出观察」；`inspect.End` 后释放 `AudioClip`、`playingCount=0`、画布隐藏 |
| 扩展展品 | `si_incense_burner_F1947.15` 等扩展卡片 `HasEntry=false`、无语音入口、`TogglePlay` 不播放；入口陈设同属扩展 |
| 失败回退 | 临时阻断 mp3（`baseUrl` 指向 `/blocked`）：2 s 内显示「音频不可用」、错误 `HTTP 404`、面板保持打开且无播放；恢复 `http://127.0.0.1:8000` 后重试成功并播放 `t=3.80s` |
| 截图（PNG LFS） | `docs/images/t27-unity-audio-desktop.png`（189,446 B）、`docs/images/t27-unity-audio-vr.png`（205,122 B） |

## 三、已知限制 / 未验证

- **未人工试听 / 未真机试听**：Unity 端验证了 `AudioSource` 状态、时间推进、字幕切换、暂停/继续/静音/重播与释放逻辑；本机未进行人耳听感/读音核对，TTS 读音与听感仍待人工抽听。
- **未做 PICO Neo3 真机 / Android APK 验证**：当前 `AudioSource` 为 2D 导览（`spatialBlend=0`），未在真机验证空间化音频与性能；按 M12/M13 不强制真机 Play 验收。
- **Unity Play 控制台**：5 条 `PlayerLoop internal function has been called recursively` 来自 MCP `ScreenshotUtility.cs` 截图调用（非语音逻辑）；无语音加载/播放应用错误。
- **Unity 端全量 31 条**：本轮抽检 3 件（`bronze_yue_rowing`、`celadon_chicken_ewer`、`zodiac_dragon`）及扩展/失败回退，剩余条目留待 E-5 汇总验收。
- **网页端**：E-3 播放器保持 v0.5 状态；其 Chrome 无头验证与未人工试听限制同 `docs/releases/release-v0.5.md`；未测 iOS/Android 真机浏览器自动播放策略。
- `docs/validate_extended_layout.py` 仍按旧 20 槽校验；新模型批次（11 件）仅本地整理、未入库且许可未知；T18 剩余 P2 静态精修按用户指示暂停。

## 四、升级 / 回滚

- 升级：`git pull` + `git lfs pull`；重启后端（新增 `/assets/docs/audio/{file_name}` 与 `/assets/audio-scripts.json` 路由，默认读取仓库 `docs/audio` 与 `docs/audio-scripts.json`，可用 `NB9_AUDIO_DIR` / `NB9_AUDIO_SCRIPTS_FILE` 覆盖）；Unity 重新打开 `UnityVR` 进入 Play 即可（运行时会自动挂载，无场景文件修改）。
- 回滚：可回退到上一版本 `v0.5`；旧 tag `v0.2` / `v0.3` / `v0.4` / `v0.5` 保持不动。
- 后续：E-5/T27 验收与阶段收尾（31 条音频双端全量验收、测试记录汇总；`v0.6` 已发布不重复 tag）→ 阶段 F / T28 运行时 AI 助手（`docs/planning/后续制作计划.md` §7.4，不在本轮实现）。