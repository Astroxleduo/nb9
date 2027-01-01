# NB9 v0.12 发布说明

> 日期：2027-01-02　｜　代码基线：分支 `feat/r89-batch-swap`，提交 `fe70d64`（含 R85–R92，位于 `main` `91ac92e` 之上）　｜　tag `v0.12`  
> 发布依据：v0.11 之后至 2027-01-02 的连续迭代（R85–R92），覆盖展览性能、语音音量、钢琴资产、地图导览、AI 与自选批量换展、AI 界面、离线资源包与 VR 远距文字可读性。既有 `v0.2`–`v0.11` tag 与 Release 保持不变，本版为增量发布说明。

## 一、本版亮点

1. **全展品离线 LOD1 与 PICO 性能验收（R85）**：全展品离线 LOD1 减面，完成 P0-6 真机验收；静态装饰分区合并优化（R82）与北馆展亭聚落、二层西厅第六常设厅、北大厅卵石中轴净空等场景调整一并纳入。
2. **PICO 语音音量与北大厅钢琴（R86–R87）**：降低头显端导览语音与 AI 语音默认音量并完成真机回归；北大厅钢琴岛替换为 CC0 的 `grand-piano-light` 资产。
3. **地图与导览同步（R88）**：参观地图、VR 导览与北馆语音导航同步到最新展厅布局，并完成真机验证。
4. **AI 与自选整批换展（R89）**：玩家可自选一整批展品换展，也可只换单件；AI 助手支持整批换展调用，单件换展能力保留。现行基线统一为 **主展 38 件 + 12 展板 / 扩展 69 件（另有 6 件课程早期资产归档）/ 可加载模型 107 件 / 常设厅 6 个 + 动态厅 6 个 / 语音导览 113 条**。
5. **AI 助手界面现代化（R90）**：桌面 F2 面板、顶部语音/思考悬浮胶囊与 XR 世界空间面板统一为深海军蓝 + 暖金圆角卡片视觉；能力、快捷键和公开 API 保持不变。
6. **R73 避坑清单修正与 APK 离线资源包（R91）**：修正 XR 侧 AI 长回答分页与快捷提问、自动巡馆入口与站点 1·3·7 取景、B 键退出让位、拆解取景与大字标注去重、准星提示条压铭牌等问题；新增约 268.8 MB 的 APK 离线资源包（主展 38 / 主展语音 38 / 语音 113 / 扩展 69 / 扩展语音 69），只戴头显不连 PC 时主展、语音导览、扩展展品、本机印章与 AI 离线 Mock 快捷提问可用；ASR 语音识别与 6 个动态厅仍需后端。
7. **VR 远处文字清晰可读（R92）**：`NB9/Text3D` 着色器做约 1 texel 极轻字形加粗与对比度收口，不改原牌字号/颜色/排版；新增 `DistantTextReader`，在 XR 模式下注视 2.1–24 m 外视角小于 1.28° 的铭牌、叙事牌、导览牌、章节牌 0.26 s 后，在视野下方弹出 940 px 宽的深海军蓝 + 琥珀“远距阅读”卡（固定 1.2 m、紧凑自适应高度、完整显示长文本），走近到视角 1.6° 或视线移开 0.38 s 自动还原；快捷面板、径向菜单、展品信息卡、放大、拆解、换展、自动巡馆与 AI 面板打开时自动让位。Editor Play XR 实测：13.1 m 河姆渡叙事牌 5 行完整显示，6.1 m 自动还原，5.7 m 木屐小铭牌紧凑卡不遮挡交互提示，快捷面板打开时隐藏、关闭后恢复。

## 二、验证结果

| 项目 | 结果 |
| --- | --- |
| 文档一致性 | `python docs/validate_docs_consistency.py` → `ok=true, errors=[]`（38 主展 / 12 展板 / 69 扩展 / 107 模型 / 6 常设厅 / 6 动态厅 / 5 模板 / 113 语音） |
| 语音与扩展校验 | `validate_audio_scripts.py`、`validate_audio_index.py`、`validate_extended_layout.py` → 均 `ok=true, errors=[]`（113 条语音；69 扩展件、24 批） |
| 预览数据检查 | `python docs/build_preview_data.py --check` → `ok=true, would_write_bytes=686102` |
| 后端回归 | `backend/.venv/Scripts/python.exe -m pytest backend/tests -q --ignore=backend/tests/test_screens.py` → **122 passed in 3.92s** |
| R92 Editor Play XR | 13.1 m 叙事牌弹出阅读卡、6.1 m 自动还原、5.7 m 小铭牌紧凑卡、快捷面板打开让位、关闭恢复，均通过；截图见 `docs/images/r92-20270102-*.jpg` |
| 正式 APK | `Nb9AndroidBuild.BuildApk` 2027-01-02 01:22:49 OK：355.2 MiB / 372,412,562 B，79 s，0 error / 24 warning，`com.DefaultCompany.qmyyz` 0.2(2)；`global-metadata.dat` 无 `VrTestBridge`/`调试桥已启动`/`bridge_shots`，含 `DistantTextReader`、`远距阅读`、`TickStampFeedback` |
| 测试桥 APK | `Nb9AndroidBuild.BuildTestBridgeApk` 2027-01-02 01:15:07 OK：355.3 MiB / 372,573,990 B，54 s，0 error / 13 warning，`NB9_TEST_BRIDGE`；`global-metadata.dat` 含 `VrTestBridge`/`调试桥已启动`/`bridge_shots` 及 `DistantTextReader`、`远距阅读` |

## 三、APK 资产（两种均随 Release 附带）

| 资产 | 用途 | 大小 | SHA-256 | 说明 |
| --- | --- | --- | --- | --- |
| `NB9-VR-v0.12.apk` | 正式包（推荐日常使用） | 372,412,562 B（355.2 MiB） | `B635CA9E38833779D06B988147D2C8A40616D3CC67280CB323F1BBE5E26D826E` | 不含调试桥；含离线资源包与 R85–R92 改动；2027-01-02 01:22:49 构建 |
| `NB9-VR-TestBridge-v0.12.apk` | 测试桥包（PC 调试/自动巡馆/键位注入） | 372,573,990 B（355.3 MiB） | `C2DBDDF036545E46DC0501A530FF4FCC96ED47AA362810920BD42B1E079E738A` | 含 `NB9_TEST_BRIDGE` 测试桥；2027-01-02 01:15:07 构建；已安装于 PICO Neo 3 `PA7N10MGG5051162W`（设备休眠，双目观感待佩戴复测） |

两包版本均为 `0.2(2)`，包名 `com.DefaultCompany.qmyyz`，ARM64 / OpenGLES3，构建前已清除工作区残留脚本宏，构建后 `scriptingDefineSymbols` 为 `{}`。

## 四、已知限制 / 未验证

- **PICO 真机双目观感**：R92 新阅读卡与字形加粗只在 Unity Editor Play XR 验证；新测试桥 APK 已安装到 PICO Neo 3，但设备处于休眠，尚未佩戴做双目实拍复测。
- **离线能力边界**：R91 离线资源包只覆盖主展、语音导览、扩展展品、本机印章与 AI 离线 Mock 快捷提问；ASR 语音识别与 6 个动态厅仍需 PC 后端 `127.0.0.1:8000` 与 `adb reverse tcp:8000 tcp:8000`。
- **分支状态**：`v0.12` tag 指向 `feat/r89-batch-swap` 的 `fe70d64`，该分支尚未合并回 `main`（PR #98–#102 叠放）；本 Release 的两种 APK 均由该提交构建。
- **本地未提交 WIP**：`ProjectSettings.asset` 的构建机本地设置（如 `preloadedAssets`）、`backend/tests/test_screens.py`、`UnityVR/Assets/Screenshots/` 与 `assets/` 根目录未跟踪素材未纳入本版；`UnityVR/StreamingAssets/nb9/` 离线包与 `Build/Android/*.apk` 被 `.gitignore` 忽略，仅作为 Release 资产上传。

## 五、发布记录

- 代码基线：分支 `feat/r89-batch-swap`，提交 `fe70d64`（R85–R92）。
- Tag：`v0.12`（annotated tag）；GitHub Release 标题：NB9 v0.12 · 全展品 LOD1、批量换展、离线 APK 与 VR 远距阅读。
- GitHub Release：https://github.com/Astroxleduo/nb9/releases/tag/v0.12
- Release 资产：
  - 正式包：https://github.com/Astroxleduo/nb9/releases/download/v0.12/NB9-VR-v0.12.apk
  - 测试桥包：https://github.com/Astroxleduo/nb9/releases/download/v0.12/NB9-VR-TestBridge-v0.12.apk
- 回退：如需回退，可安装 v0.11 的 `NB9-VR-v0.11.apk`；`v0.11` tag 与 Release 保持不变。
