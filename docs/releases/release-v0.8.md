# NB9 v0.8 发布说明

> 日期：2026-12-19　｜　对应 `main`：`9371370`（本次发布文档提交随 tag 一并指向）　｜　tag `v0.8`
> 发布依据：用户 2026-12-19 指示“整理一下打 tag 发布发布一下”；按既有约定，未在自动环境完成的 Unity Play / PICO 真机验收项在本文如实标注；不复用/不改动 `v0.2`–`v0.7`。

## 一、本版亮点

1. **100 件语音导览全量补齐**：31 件主展详版 + 69 件扩展/特别展简版口播稿与离线 MP3（合计 100 条、23,327,311 B，LFS 管理，时长 18.674–48.616 秒）；`docs/audio-scripts.json`、`backend/content/voice_index.json`、网页 fallback 与后端 `GET /audio/guides` 均为 100 条；网页详情页对扩展展品开放播放器（字幕高亮/倍速/移动端迷你条/不可用回退）；Unity `ExhibitAudioGuide.cs` 解除扩展限制、容量扩至 128，扩展展品信息面板可播导览（AI `play_guide` 仍限 31 主展）。
2. **Unity 展厅自由换展（任意 100 件模型 + AI 助手）**：新增 `UnityVR/Assets/Scripts/Exhibits/ExhibitSwapController.cs`——入口生成「自由换展台」，`F4` 面板可按名称搜索 100 件目录（31 主展 + 69 扩展），把任意已加载展台或自由换展台换成目标模型，支持上一件/下一件/恢复原展品；下载→glTFast 实例化→归一化最大边 1.05 m 对齐台面→更新铭牌/碰撞/音频与信息面板，失败保留旧模型。AI 助手新增本地 `exhibit_swap` 命令（换模型/把当前展品换成银塔/换下一件/恢复原展品），不新增后端 16 个白名单工具。
3. **展台、电子屏与网页封面**：展台统一为四种造型并做高低错落，文物展示尺寸分档（主展与扩展区统一）；`docs/design/electronic-screens-content.md` 完成 7 块电子屏内容规划与落地顺序；补齐特别展 55 件模型封面 `.webp` 并同步 `docs/exhibit-preview-data.js` 与预览页。
4. **文档整理与协作**：新增 `docs/使用手册.md`（功能总览/后端/网页/Unity 启动/键鼠与 VR 操作/设置/AI/常见问题/剩余任务）；docs 按用途重组为 `design/`、`planning/`、`maintenance/`、`releases/` 并精简顶层导航；新增 `docs/design/git-annex-assets.md` 汇总 `nb9-assets-annex` 托管的 49 件阶段 G 模型清单与协作者拷贝/校验方式；修复 Docker 配置与文档基线。
5. **持续中的内部场景还原（不在本 release 内）**：分支 `feature/museum-interior` 的阶段 0（布局规范/校验）与阶段 1（`MuseumInteriorSetup.cs` 幂等场景层生成器）为本地后续工作，尚未合并 `main`，不计入 `v0.8`。

## 二、验证结果

| 项目 | 结果 |
| --- | --- |
| 后端测试 | `backend\.venv\Scripts\python.exe -m pytest -q` → **96 passed**（主展 31 / 扩展 69 / 语音 100 条相关测试） |
| 展示数据 | `docs\build_preview_data.py --check` → **ok=true**（主展 31、早期 6、开放许可 14、阶段 G 49、扩展 69、总模型 100、封面 55） |
| 布局校验 | `docs\validate_extended_layout.py` → **ok=true**（扩展 69 / Draco 57 / errors []） |
| 音频校验 | `docs\validate_audio_scripts.py`、`docs\validate_audio_index.py` → **ok=true / count=100** |
| 网页实测 | Chrome headless 实测扩展展品 `si_old_arrow_maker` 详情显示语音卡片并成功播放 167,318 B MP3；`early_yue_lotus_cup`、`bronze_yue_rowing` 正常显示语音卡片 |
| Unity 静态编译 | Roslyn csc 81 个 C# 源 **exit 0**（仅既有 `RuntimeAiManager.cs` 2 个 warning） |
| Git/LFS | `docs/audio/*.mp3` 100 条由 Git LFS 跟踪随本版发布；阶段 G 49 件模型仍不入 `nb9` 历史、不走 nb9 LFS（详见 `docs/releases/release-v0.7.md` 第五节与 `docs/design/git-annex-assets.md`） |

## 三、已知限制 / 未验证

- **Unity Play / PICO 真机未完成完整复验**：`v0.8` 的自由换展实际加载/AI 换展命令、TTS 播放中启动导览、PICO 真机链路受 `PXR SDK Setting` 弹窗与自动环境限制，未完成端到端手动验收；代码通过 Roslyn 静态编译与既有 Editor 探针/后端在线校验，相关风险如实保留。
- **阶段 G 49 件模型仍不随 GitHub 仓库分发**：模型二进制仅保存在本地 `nb9-assets-annex` 与源工作区 `assets/models/stage_g/`；协作者克隆后需按 `docs/design/git-annex-assets.md` 或 `release-v0.7.md` 第五节补齐，否则依赖阶段 G 的后端测试/展示页加载会缺文件。
- 电子屏 `ScreenAnchor_<id>`/`media` 未配置时运行时仍保持无屏状态；服务/临展为占位文案待馆方确认；宁波博物馆内部场景还原仍在 `feature/museum-interior` 分阶段推进（阶段 2–4 未完成）。
- 本版未改后端既有主展品/换展协议与 version 8 清单；未改现有 51 件资产与既有 `.gitattributes`。

## 四、发布记录

- 基线提交：`main` `9371370`；本文件及 README/docs 索引/维护与测试记录同步提交后打 annotated tag `v0.8`（本地与远端同名，不移动旧 tag）。
- Tag：`v0.8`（GitHub Release 标题：NB9 v0.8 · 100 条语音导览、自由换展与完整使用手册）；`v0.2`–`v0.7` 保持不变。
- 推送：`origin/main` 从 v0.7 基线快进到本版提交；`docs/audio/*.mp3` 100 条 LFS 对象随 `git push origin main` 上传（实际新增 69 个对象约 13 MB），不上传阶段 G 模型对象。
- GitHub Release：https://github.com/Astroxleduo/nb9/releases/tag/v0.8（2026-12-19T09:48:55Z 已发布，标记 Latest；tag `v0.8` → 提交 `d693702`；随后另有一笔 docs commit 记录本 Release URL，不影响 tag）。
- 回退：如需回退，可在 `main` 上对 v0.8 范围提交做 revert 后发布补丁；旧 tag `v0.2`–`v0.7` 不受影响。