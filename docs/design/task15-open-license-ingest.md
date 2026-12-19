# 任务池第 15 项：开放许可候选模型入库与接入（8 件，教学示意）

> 日期：2026-12-19 ｜ 分支：`feature/museum-interior` ｜ 范围：任务池第 15 项第二阶段（下载 → 转换 → annex 入库 → 扩展索引/语音/Unity 接入）

## 1. 结论

- 8 件优先候选 **C01 / C05 / C07 / C09 / C11 / C13 / C15 / C18** 已通过本地 Chrome 已登录的 Sketchfab 会话（用户 `Astroxleduo`）在模型页 Download 弹窗逐件合法下载官方 **Converted format GLB**；未绕过登录、未抓取 viewer 分片。
- 原优先候选 C12 页面与 API 连续 404，维持弃用并由同主题候补 **C13 双层中式婚嫁礼篮（CC BY 4.0）** 替补。
- 8 件原始 GLB（合计 228,853,372 B）与优化 GLB（合计 18,581,296 B，≤20,000 tris、≤10 MB）已落入 `nb9-assets-annex`，本地提交 `cf1016d`（模型入库）与 `2009a68`（接入状态标记）；annex 模型总数由 49 增至 57。未推送远端、未 `git annex push`。
- nb9 侧已接入 `assets/models/extended_index.json` 第 4 组 `task15_open_license`、`assets/models/task15/README.md`、8 条试听转正式 MP3 与 100→108 条语音导览索引；`backend/content/exhibits.json` 主清单 31 件/12 展板/5 批保持不变。

## 2. 8 件清单与优化结果

| 候选 | 展品 id | 分区 | 展名 | 作者/机构 | 许可 | 原面数 | 优化面数 | 优化字节 | 优化 GLB SHA256 |
| --- | --- | --- | --- | --- | --- | ---: | ---: | ---: | --- |
| C01 | `t15_c01_longquan_bowl` | `zone_celadon` | 龙泉窑青瓷碗（教学示意·同类青瓷） | Världskulturmuseerna | CC BY 4.0 | 54,314 | 20,000 | 1,915,076 | `ef960c6510876253559178ef98e71e85b6231beec671f39d1bb218fb0923c76a` |
| C05 | `t15_c05_thai_jar` | `zone_hemudu` | 史前陶罐（泰国，教学示意·同类器物） | Minneapolis Institute of Art | CC0 1.0 | 64,000 | 20,000 | 2,386,468 | `5fd725cfe7c417cd41ad301485a496e58d1d09d7622415efae18c639a6f8fe8b` |
| C07 | `t15_c07_stone_axe` | `zone_hemudu` | 磨制石斧（教学示意·同类石器） | 松戸市立博物館【公式】Matsudo Museum | CC BY-SA 4.0 | 100,000 | 19,999 | 953,844 | `ef4934c7d9c657a6d18980f2be978b688c413a12d3bfd85224fa1b822815c19f` |
| C09 | `t15_c09_chinese_junk_ship` | `zone_port` | 中国古代帆船复原（教学示意） | Nisa Nurul Azizah | CC BY 4.0 | 23,440 | 20,000 | 7,613,160 | `bfade27c6f33d0d8c646c272179a604a38fb1398a34586f02a3558289530242f` |
| C11 | `t15_c11_bronze_seal_hao` | `zone_port` | 铜印「好」（教学示意·同类印信） | 福岡市埋蔵文化財センター【公式】 | CC BY 4.0 | 375,970 | 20,000 | 1,072,256 | `a0d763f0e33e38be134e0cd4e72759d36936ee7b19fcf18d034836ab786b0530` |
| C13 | `t15_c13_wedding_basket` | `zone_reddowry` | 双层中式婚嫁礼篮（教学示意·同类民俗器物） | JFN | CC BY 4.0 | 203,583 | 20,000 | 2,025,496 | `2b7f033eeddbfc571bda3dba77a60e3c62f53329c75313bd3e62c025d3a8dbc0` |
| C15 | `t15_c15_official_seal` | `zone_tianyi` | 「晋归义胡王」印（教学示意·同类文房印信） | Art Museum CUHK（香港中文大学文物馆），3D 模型：香港中文大学图书馆 | CC BY 4.0 | 533,654 | 20,000 | 641,448 | `b9f129c46ca523fde7ebca50ab578a6df117957a4e65c277bb3f562aa00eb9cf` |
| C18 | `t15_c18_round_eave_tile` | `zone_architecture` | 备前国分寺轩丸瓦（教学示意·同类建筑构件） | nonaka（@nonakasabu）；作成者：岩村孝平、所藏：赤磐市教育委員会 | CC BY 4.0 | 100,000 | 20,000 | 1,973,548 | `6cdd28b24e99fbccb11bb532359096d328544c6a6e291b506202a90667342d64` |

- 完整原始/优化字节、原始 SHA256、贴图尺寸与逐件署名/展牌文案见 `assets/models/task15/README.md` 与 `RSI/task15-ingest-manifest.json`。
- **C07 许可要求**：原件 CC BY-SA 4.0，改编后的优化 GLB、README、展牌与扩展条目均注明 **CC BY-SA 4.0 同方式共享**；其余 6 件 CC BY 4.0 与 1 件 CC0 1.0 均保留来源署名。
- **教学边界**：8 件全部为教学示意/同类器物，**非文物实测、非宁波博物馆馆藏真品**；展牌与口播稿均保留该边界说明。

## 3. 下载与转换流程

- 下载渠道：本地 Chrome 已登录 Sketchfab 会话（`Astroxleduo`）→ 模型页 `Download 3D Model` → 选择官方 Converted format GLB（优先 4k；C09 仅 1k、C11/C13/C18 仅 8k、C15 无贴图；C07 在 8k/4k/1k 中选 4k）。
- annex 目录：`nb9-assets-annex/models/<exhibit_id>/<uid>_source.glb`（原始保留）与 `<exhibit_id>_optimized.glb`（展厅用）。
- 转换脚本：`RSI/tools/task15_convert_glb.py`（Blender 5.3 无头 `--background --factory-startup`）；参数 `--max-tris 20000 --max-bytes 10485760 --tex 2048 --image-format JPEG --jpeg-quality 88`；合并网格、collapse 减面、贴图缩放 ≤2048 并 JPEG q88、去相机/灯光/动画、几何居中且底面 Z=0、不启用 Draco；未添加碰撞体/实时灯/相机/动画。
- 转换报告：`RSI/task15-convert-reports/<exhibit_id>.json`（8/8 `status=ok`）。
- 本地运行副本：`assets/models/task15/<exhibit_id>/<exhibit_id>_optimized.glb`（由 `.git/info/exclude` 忽略，不入 nb9 Git/LFS）。

## 4. nb9 接入点

- `assets/models/extended_index.json`：新增第 4 组 `task15_open_license`（标题“任务池第 15 项开放许可候选（8 件，教学示意）”，8 条，`cover` 指向 `assets/models/covers/<exhibit_id>.webp` 600×450 RGBA 缩略图）；`group_count=4`、`total_items=77`、`total_tris=8,113,693`。主清单 `backend/content/exhibits.json` 未改（31 件/12 展板/5 批）。
- `assets/models/task15/README.md`：逐件来源/作者/许可/署名/教学标注/展牌/原始与优化 SHA256/转换参数。
- 语音导览：`RSI/task15-audio-draft/` 8 条试听 MP3（由 `text_to_audio_plus` 合成并 ffmpeg 转 64 kbps mono 44.1 kHz）复制到 `docs/audio/<exhibit_id>.mp3`；`docs/audio-scripts.json` 与 `docs/audio/voice_index.json` 扩至 **108 条**（31 主展 + 77 扩展/特别展）；`docs/design/audio-scripts.md` 追加第 101–108 条口播稿。
- 后端/校验：`backend/tests/test_extended.py` 4 组/77 件/8,113,693 面与任务 15 许可/路径/教学边界断言；`test_assets.py` 与 `test_audio_guides.py` 108 条断言；`docs/validate_extended_layout.py` 支持任务 15 顺延阶段 G 4×16 剩余最近 8 槽 `(-31,39),(-34.5,39),(-38,39),(-27.5,43.5),(-31,43.5),(-34.5,43.5),(-38,43.5),(-27.5,48)`，25 批（末批 3/3/2）。
- Unity：`ExtendedExhibitManager.cs` 新增 `task15_open_license` 分支与 `BuildTask15Slots` 等效切片（`allStageGSlots.GetRange(stageGSlotCount, task15SlotCount)`）、`_task15Count`、任务 15 独立小批次与导览牌 D 行/许可条/`ShortLicense` 对 CC BY-SA / CC BY 的支持；`ExhibitInfoPanel.cs` 扩展提示改为“按许可展示（教学示意/同类器物以展签为准）”。
- 网页展示：`docs/build_preview_data.py` 支持 `task15_open_license`（审计 8 件、任务 15 专用 `fact_note`、`counts.task15_open_license`、`--check` 只校验不写文件），重新生成 `docs/exhibit-preview-data.js`（108 件/77 特别展，含任务 15 分组）；`docs/exhibit-preview-v2.html` 更新为 108/77 文案、新增“任务池15 · 8”分页与许可提示、离线口播回退补齐 108 条；8 件封面以 Blender 5.3 Eevee 渲染为 600×450 RGBA WebP（`assets/models/covers/t15_*.webp`，共约 84 KB）并写入 `extended_index.json`。

## 5. 验证

| 检查 | 结果 |
| --- | --- |
| `docs/validate_extended_layout.py` | `ok=true`：extended 77 / task15 8 / Draco 57 / 阶段 G 49 / 任务 15 用 8 槽 / 25 批 / 最小槽距 3.5 m / 到主展 15.57 m / 到展板 13.01 m |
| `docs/validate_audio_scripts.py` | `ok=true`：108 条（31 主展 + 77 扩展），errors `[]` |
| `docs/validate_audio_index.py` | `ok=true`：108 条，total_bytes 25,142,647 B，errors `[]` |
| `backend/.venv/Scripts/python.exe -m pytest -q` | **98 passed** |
| Roslyn `dotnet csc.dll @check_museum_stage3.rsp` | exit 0，0 error，31 既有 warning |
| `RSI/tools/task15_prepare_integration.py` | 8/8 ready（本地 GLB、面数/字节/魔数、试听与口播规则通过） |
| `docs/build_preview_data.py --check` | `ok=true`：主展 31 / 展板 12 / 拆解 5 / 扩展 77（开放许可 14 + 早期 6 + 阶段 G 49 + 任务 15 8）/ 总模型 108，无错误与警告 |
| `docs/validate_museum_interior.py` | `ok=true`：7 分区 / 13 prefab / 47 placements，无错误 |

未验证：Unity Play/PICO 真机（PXR SDK Setting 窗口阻塞，未重启 Unity）；未推送 GitHub/LFS/annex 远端。

## 6. 回退方案

- **仅回退 nb9 接入**：`git revert <后续预览同步提交> abd0209`；移除 `assets/models/task15/` 本地副本与 `docs/audio/t15_*.mp3`，将 `extended_index.json`、`docs/audio-scripts.json`、`voice_index.json`、`docs/exhibit-preview-data.js` 与校验/测试恢复至 69/100 基线；Unity 脚本恢复上一提交即可回到 69 件特别展行为（不依赖场景 YAML）。
- **仅回退 annex**：在 `nb9-assets-annex` 中 `git revert 2009a68 cf1016d`（或保留本地分支回退到 `dd8df8d`）；annex 未推送远端，不影响已有 49 件阶段 G 模型。
- **保留原始件排查**：原始下载文件始终保留在 `D:\Backup\Downloads\chrome\` 与 annex `*_source.glb`，可重跑 `RSI/tools/task15_convert_glb.py` 重新生成优化 GLB 与报告。