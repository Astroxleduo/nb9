# NB9 v0.11 发布说明

> 日期：2027-01-01　｜　代码基线：`main`（`136a6ae` 之后，含 R71–R74 工作树整理提交）　｜　tag `v0.11`  
> 发布依据：2026-12-29 发布 v0.10 后至 2027-01-01 的连续迭代（R47–R74），含 2026 新作接入、PICO 电子屏修复、PICO 真机全功能走查、配图游玩流程与 AI 会话限流修复。既有 `v0.2`–`v0.10` tag 与 Release 保持不变，本版为增量发布说明。

## 一、本版亮点

1. **2026 新作接入与实时拆解（R71）**：
   - 新增 4 件特别展扩展展品：春秋·莲鹤方壶 `lianhe_fanghu`、唐·葡萄花鸟纹银香囊 `grape_silver_sachet`、战国·曾侯乙铜鉴缶/“铜冰鉴” `bronze_jianfou`、河姆渡文化骨耜 `hemudu_bone_si`；含 glb 模型、封面、51 份语音稿对应 MP3、烘焙拆解轨道与引线标注、桌面与 PICO 拆解相机取景。
   - 活跃扩展 71→**75**、可加载模型 103→**107**、语音导览 109→**113**（32 主展详版 + 81 扩展/归档简版）、实时拆解 7→**11** 件；校验脚本、后端测试与基线文档同步。
2. **PICO 电子屏 A+B 修复（R72）**：
   - A：新增 `Nb9AndroidManifestPostprocessor.cs`，在生成 Gradle 清单时注入 `android:usesCleartextTraffic="true"`，放行 targetSdk 35 下 `http://127.0.0.1:8000` 视频播放；
   - B：6 条 12 秒循环视频拷入 `UnityVR/Assets/StreamingAssets/screens/`（13,572,871 B），`ScreenDisplay` 在线优先 + 5 s 超时/错误自动改播本地副本，`VrTestBridge` 新增 `screens` / `screen play|stop|pause|resume` 调试命令；
   - R72 测试桥 APK 88,787,348 B（84.7 MiB）构建并安装 PICO Neo 3，6 块视频屏真机 HTTP 实播通过，本地兜底实测 `screen_lobby` 通过。
3. **PICO 真机全功能走查与配图游玩流程（R73）**：
   - 新增 `docs/planning/PICO真机全功能走查与待优化分析_2027-01-01_R73.md`：15 站自动巡馆、47 张归档实拍图、逐项功能实测、15 站帧率扫描（均值 44.3 fps、中位 42.9 fps，5/15 站 <30 fps，最低河姆渡约 17.5 fps）；六维综合 **71 分**（70–75 区间），距 90+ 约 15–19 分。
   - 记录待修项：右 Grip 展品轮盘注视类动作失效（P0-1）、快捷面板“数字印章”无法盖章（P0-2）、语音导览冷启动永久失败/信息卡入口提示不一致（P0-3）、低帧率厅（P0-4），以及 AI 面板裁切、拆解取景、美术收口、自动巡馆站点错配、离线依赖 PC 等待优化项。
   - 新增 `docs/游玩流程_PICO_R73.md`：按八站顺序、内嵌 16 张 PICO 实拍图的游玩流程指南，含键位速查、当前避坑替代走法与答辩演示路线。
4. **AI 助手会话限流修复（R74）**：
   - 修复“AI_RATE_LIMITED: 本会话云端请求已达上限”整局永久锁死：客户端由整局累计 30 次改为 **240 次/小时滚动窗口**（过期自动恢复、提示恢复分钟数）；后端 `NB9_AI_MAX_REQUESTS_PER_SESSION` 默认 30→**240**（1 小时滚动窗口）；ASR/TTS/VLM 请求携带当前观展会话 `session_id`，不再共用固定 `"unity"` 限流桶。
5. **交互/键位与展示能力整合（v0.10 之后、R73 之前）**：
   - PICO 键位与快捷面板：左右 Grip 轮盘、短按 L3 冲刺、右摇杆连续转向、B 统一返回、长按左 Y 语音助手、自由换展与印章清单面板、键位设置与 5 页键位教程、`VrTestBridge` 全按键模拟/自动与手动巡馆/离屏截图。
   - 空间与内容：一层四纵厅开放高空间、二层兽首厅与连接桥、特别展四区与整批换展预设、三厅/河姆渡叙事节点、原始外壳与室外连通恢复、静态厅网格合并与 Neo3 渲染/贴图预算收紧、6 块视频屏与同步屏接入。

## 二、验证结果

| 项目 | 结果 |
| --- | --- |
| 后端测试 | `backend/.venv/Scripts/python.exe -m pytest -q --ignore=tests/test_screens.py` → **122 passed**（含新增会话限流滚动窗口测试；本地 `tests/test_screens.py` 为未提交 WIP，未纳入本版） |
| 文档基线校验 | `docs/validate_docs_consistency.py` → `ok=true, errors=[]`（32 主展 / 12 展板 / 75 活跃扩展 / 107 模型 / 5 默认厅 / 6 动态厅 / 5 模板 / 113 语音） |
| 语音校验 | `docs/validate_audio_scripts.py` → `ok=true`（113 条，errors=[]）；`docs/validate_audio_index.py` → `ok=true`（113 条，27,004,455 B，errors=[]） |
| 扩展布局校验 | `docs/validate_extended_layout.py` → `ok=true`（32/12/15/16，26 批，errors=[]） |
| Unity 编译 | 用 Unity 生成的 `Assembly-CSharp.rsp` + Roslyn 离线编译全部运行时脚本（补入 R71 新文件 `ExhibitExplodeMaterialTuning.cs`）→ exit 0，仅既有 `RuntimeAiManager.started` 未使用警告 |
| PICO 真机 | R72 APK 在 PICO Neo 3（`PA7N10MGG5051162W`）完成 R73 自动巡馆 15 站、快捷面板 13 项、展品信息卡/放大/拆解/语音/换展、6 块电子屏 HTTP 实播、AI 问答/导航与帧率扫描；R72 另实测断网本地兜底 `screen_lobby` |
| 在线接口 | 本机 0.0.0.0:8000 运行中，`/ai/status` → `enabled=true, max_requests_per_session=240` |

## 三、已知限制 / 未验证

- **R73 PICO 待优化项未在本版修复**：右 Grip 展品轮盘注视类动作仍失效、快捷面板“数字印章”仍无法盖章、语音导览冷启动索引失败仍不重试且信息卡入口提示仍是“右手轮盘”、15 站中 5 站帧率 <30 fps、AI 面板固定高度无滚动、竹鹿杯旧拆解取景偏远、自动巡馆第 02/08 站位姿与标题错配、越窑/竹刻/动态厅美术待收口；完整清单与评分见 R73 报告。（注：2027-01-01 补挂到本 Release 的正式 APK 由合并 R75 后的 `main` 构建，已包含 P0-1/P0-2/P0-3 修复，详见 [R75 报告](../planning/PICO真机P0交互修复_2027-01-01_R75.md)；tag `v0.11` 的源码快照本身不含 R75，帧率 P0-4 与 P1 项仍未处理。）
- **PICO 独立运行仍不完整**：仅电子屏有 APK 本地视频兜底；AI、语音导览索引/MP3、印章、扩展展品仍依赖 PC 后端 `127.0.0.1:8000` 与 `adb reverse tcp:8000 tcp:8000`。
- **APK 已随 Release 附带（2027-01-01 补挂）**：正式包 `NB9-VR-v0.11.apk`（不含调试桥），88,640,272 B（84.5 MB），`com.DefaultCompany.qmyyz` 0.2(2)，SHA-256 `E387225BBAD8B17A870F2AE4E49AAF5F759723C68BE490BECCFD85C0CE4ADC8D`；由 `main` `0b701b5`（v0.11 + R75）经 `Nb9AndroidBuild.BuildApk`（Unity 2022.3.62f3c1 批处理）于 2027-01-01 15:15:44 构建，0 error / 24 warning（构建前已清除工作区残留的 `NB9_TEST_BRIDGE` 宏；`global-metadata.dat` 无 `VrTestBridge`/`调试桥已启动`，含 R75 的 `TickStampFeedback`；真机启动后 9877 无监听）。已 `adb install -r` 到 PICO Neo 3（`PA7N10MGG5051162W`）冒烟：Activity 前台、进程存活、logcat 0 异常。`NB9-VR-TestBridge.apk`（88,792,056 B，R75b 测试桥包）仍仅本地产物、被 `.gitignore` 忽略，未上传。
- **真机输入边界**：R73 走查输入通过测试桥模拟手柄完成；真人语音 ASR 只验证到“按下→录音态→松开→静音提示”与重启后 `≡` 播放 37 秒导览，未验真人语音识别；背景音乐/空间声景/情绪氛围/建筑特色只验证开关状态与 Toast，未评价听感。
- **本地未提交 WIP**：工作树中的 `backend/tests/test_screens.py` 本地修改（280 行新增，当前存在缩进错误）、`UnityVR/ProjectSettings/*` 的构建机本地设置（`NB9_TEST_BRIDGE` 等）、`UnityVR/Assets/Screenshots/`、`assets/*建模/` 与 `assets/` 根目录源 GLB 未纳入本版；`docs/reports/课程汇报稿.md` 仍为旧草稿未纳入。
- **数据基线**：动态厅示例 6 个（`dynamic_halls.json` version=3，上限 8 厅/单厅 12 件，模板 5 套）；阶段 G 49 件与任务 15 模型二进制仍由本地 `nb9-assets-annex` 托管，不入 nb9 Git/LFS。

## 四、发布记录

- 代码基线：`main`（`136a6ae` R70 之后整理 R71–R74 与本发布说明的提交）。
- Tag：`v0.11`（annotated tag；GitHub Release 标题：NB9 v0.11 · 2026 新作、PICO 走查与电子屏修复、AI 限流修复）；`v0.2`–`v0.10` 保持不变。
- GitHub Release：https://github.com/Astroxleduo/nb9/releases/tag/v0.11
- Release 资产：`NB9-VR-v0.11.apk`（88,640,272 B，SHA-256 `E387225BBAD8B17A870F2AE4E49AAF5F759723C68BE490BECCFD85C0CE4ADC8D`；2027-01-01 补挂，由含 R75 的 `main` 构建）：https://github.com/Astroxleduo/nb9/releases/download/v0.11/NB9-VR-v0.11.apk
- 回退：v0.10 tag 保持不变；如需回退可在 `main` 上对 v0.10..v0.11 范围提交做 revert 后发布补丁。
