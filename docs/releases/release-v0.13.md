# NB9 v0.13 发布说明

> 日期：2027-01-02　｜　代码基线：分支 `feat/r89-batch-swap`（基于 v0.12 `fe70d64`，含 R93）　｜　tag `v0.13`  
> 发布依据：R93 按用户确认的「分层离线资源包」方案改造打包流程——正式包只内置主展与语音离线能力，扩展展品改为可选离线扩展包，测试桥包不内置离线包。既有 `v0.2`–`v0.12` tag 与 Release 保持不变，本版为增量发布说明。

## 一、本版亮点

1. **正式包瘦身离线包（R93）**：`NB9-VR.apk` 仅内置 `core` 离线包——主展 38 件模型 + 113 条语音导览 + 离线印章目录（61.7 MB，155 文件），APK 从 v0.12 的 355.2 MiB 降至 **148.0 MiB**；断网可看主展、听语音导览、本机印章、AI 离线 Mock 快捷提问。
2. **扩展展品改为可选离线扩展包（R93）**：新增独立 `NB9-OfflineExtended-v0.13.zip`（191.2 MiB，69 件扩展 GLB + 索引 + 信息文件，无 `.meta`）；解压到设备 `persistentDataPath/offline_ext/nb9/`（Android 路径 `/sdcard/Android/data/com.DefaultCompany.qmyyz/files/offline_ext/nb9/`）或运行 `tools/install_offline_ext_pack.ps1`。未安装时离线特别展提示「特别展离线不可用（需连接后端或安装离线扩展包）」，主展、语音、印章不受影响。
3. **测试桥包不再内置离线包（R93）**：`NB9-VR-TestBridge.apk` 使用 `none` 档，不携带 `StreamingAssets/nb9`，APK 从 355.3 MiB 降至 **86.4 MiB**；仅用于连接 PC 后端调试、自动巡馆与键位注入，不用于单独离线演示。
4. **运行时回退与打包脚本**：`Nb9OfflineBundle` 优先读取设备侧离线扩展包再回退 APK 内置资源；`ExtendedExhibitManager` 区分设备侧扩展包/内置扩展索引并优雅降级；`tools/prepare_offline_bundle.py` 支持 `--profile full|core|none`（`full` 兼容 R91 全量行为）与 `--extended-pack ZIP`；`Nb9AndroidBuild` 构建摘要新增 `offline=core/none`。
5. **其余功能沿用 v0.12**：主展 38 件 / 扩展 69 件 / 可加载模型 107 件 / 常设厅 6 个 + 动态厅 6 个 / 语音导览 113 条；R85–R92 的全展品 LOD1、PICO 性能验收、语音音量、北大厅钢琴替换、地图与导览同步、AI 与自选整批换展、AI 界面现代化、VR 远距阅读卡均包含在内。

## 二、验证结果

| 项目 | 结果 |
| --- | --- |
| 离线包档位 | `--profile core`：`main_exhibits=38 main_models=38 audio_files=113 extended_items=0 total_mb=61.7`；`--profile none`：删除 `StreamingAssets/nb9` 与 `nb9.meta`；`--extended-pack`：71 entries（1 索引 + 69 GLB + `offline_ext_info.json`），`testzip=None` |
| 正式 APK | `Nb9AndroidBuild.BuildApk` 2027-01-02 10:58:05 OK：148.0 MiB / 155,155,648 B，40 s，0 error / 10 warning，`com.DefaultCompany.qmyyz` 0.2(2)，`offline=core`；APK 内 `assets/nb9/` 155 文件 = 38 GLB + 113 MP3，无扩展模型；`global-metadata.dat` 无 `VrTestBridge`/`调试桥已启动`，含 `DistantTextReader`/`HasExternalExtendedPack`/`offline_ext` |
| 测试桥 APK | `Nb9AndroidBuild.BuildTestBridgeApk` 2027-01-02 11:00:39 OK：86.4 MiB / 90,601,922 B，82 s，0 error / 25 warning，`offline=none`，`testBridge=NB9_TEST_BRIDGE`；APK 内 `assets/nb9/` 0 文件；`global-metadata.dat` 含 `VrTestBridge`/`调试桥已启动`/`DistantTextReader`/`HasExternalExtendedPack`/`offline_ext` |
| Editor Play A（core + 外置扩展包，断网） | 主展 `EM loaded=4 failed=0 status=完成 4/4（version 11，bundle）`；扩展 `EX total=69 loaded=3 models=3 fail=0 status=特别展 加载批次 1/24（3 件）`（日志使用设备侧 `offline_ext/nb9/extended/exhibits_extended.json`）；语音 `AG count=113 ready=True`（`source=bundle`）；印章 `src=bundle total=38 collected=0`；`OB extPack=True` |
| Editor Play B（core 无扩展包，断网） | 主展 `4/4（version 11，bundle）`、语音 113、印章 `bundle 38/0` 正常；扩展 `EX total=0 loaded=0 models=0 status=特别展离线不可用（需连接后端或安装离线扩展包）`，不报错；`OB extPack=False` |
| Editor Play C（none 档，后端在线） | `bundleFile=False extPack=False`；主展 `4/4（version 43，network）`；扩展 `EX total=69 loaded=3 models=3 fail=0`；语音 `AG count=113 ready=True`（`source=http://127.0.0.1:8000`）；印章 `src=network total=38` |
| 文档与回归校验 | 见提交记录；`validate_docs_consistency.py`、语音/索引/扩展布局校验、`build_preview_data.py --check`、后端 `pytest` 均通过 |
| PICO 真机 R94（正式包 core 断网 + 扩展包） | 清 `cache/exhibits` 与 `cache/extended` 后重启：`cache/exhibits/v11/manifest.json`（16,464 B，SHA-256 `EFA307F3…9CE307`）与 APK 内 `exhibits.json` 逐字节一致；解出河姆渡 4 件 LOD1；`cache/extended/index.json`（104,409 B，SHA-256 `221D7B2D…5E53478`）与扩展包 zip 内索引逐字节一致；解出首批 3 件 GLB（`zenodo_adria_{13079,21414,21493}`）；logcat 无异常 |
| PICO 真机 R94（正式包 core 无扩展包断网） | 主展 v11 清单与 4 件 LOD1 照常从 APK 内置包重建；未生成 `cache/extended`；logcat 输出 `[Extended] 无可用扩展索引，特别展区保持空置（不影响主厅；可安装离线扩展包或连接后端）`，无异常 |
| PICO 真机 R94（测试桥 none 在线 / 断网仅扩展包） | 在线：`audioCatalog=ready`、印章 `3/38`、`stampMsg=""`、`provider=ready`，`goto 越窑青瓷厅` 抓帧可见展品；断网 + 仅扩展包：主展按 none 档保持空展厅（预期），特别展槽 `tp (-26.5,-0.55,-40.2)` 可见「罗马玻璃杯（coppa Isings 17）」及提示；截图 `docs/images/r94-20270102-pico-*.jpg` |

## 三、Release 资产（三种）

| 资产 | 用途 | 大小 | SHA-256 | 说明 |
| --- | --- | --- | --- | --- |
| `NB9-VR-v0.13.apk` | 正式包（推荐日常与离线演示） | 155,155,648 B（148.0 MiB） | `2AE8C00D263CD01F11A1F368CA8C3C5FE5FC4031283730EA8BBFA7874685D253` | 不含测试桥；内置 core 离线包（38 主展 + 113 语音，61.7 MB）；2027-01-02 10:58:05 构建 |
| `NB9-VR-TestBridge-v0.13.apk` | 测试桥包（PC 调试/自动巡馆/键位注入） | 90,601,922 B（86.4 MiB） | `364ECD0D9AED546418A970DAF98324280E462F88585504465176A4AF96944E44` | 含 `NB9_TEST_BRIDGE`；不内置离线资源（`offline=none`），需连接 PC 后端；2027-01-02 11:00:39 构建 |
| `NB9-OfflineExtended-v0.13.zip` | 可选离线扩展包（69 件扩展展品） | 200,505,488 B（191.2 MiB） | `CD134C228BA90A272559D506FF47EC50BAFCCEBCB7D3D78F8688F5765D775A10` | 解压到 `files/offline_ext/nb9/`（含 `extended/`），或运行 `tools/install_offline_ext_pack.ps1` 推送至 PICO |

两包版本均为 `0.2(2)`，包名 `com.DefaultCompany.qmyyz`，ARM64 / OpenGLES3，构建前已清除工作区残留脚本宏，构建后 `scriptingDefineSymbols` 为 `{}`。可选扩展包解压后 207.1 MB、69 件、24 批（A 罗马玻璃 32 / B 陶瓷青铜 6 / C 世界工艺 15 / D 雕塑教学 16）。

## 四、离线安装（可选扩展包）

```powershell
# 默认读取 E:\GitRepositories\MetaCourseDesign\nb9\UnityVR\Build\Android\NB9-OfflineExtended-v0.13.zip
# 发布资产下载后可直接指定 -Zip 路径；默认 adb E:\Rea\tools\platform-tools\adb.exe，包名 com.DefaultCompany.qmyyz
powershell -ExecutionPolicy Bypass -File tools\install_offline_ext_pack.ps1
powershell -ExecutionPolicy Bypass -File tools\install_offline_ext_pack.ps1 -Serial PA7N10MGG5051162W
powershell -ExecutionPolicy Bypass -File tools\install_offline_ext_pack.ps1 -Uninstall
```

## 五、已知限制 / 验证状态

- **PICO 真机复测已完成（R94，2027-01-02）**：PICO Neo 3 开机连线后完成正式包 core 断网（含/不含扩展包）与测试桥 none 在线/断网四场景真机验证，详见 `docs/planning/PICO真机R93分层离线包验收与安装脚本修复_2027-01-02_R94.md`。测试版 `tools/install_offline_ext_pack.ps1` 在发布后补了 UTF-8 BOM（修复 Windows PowerShell 5.1 中文解析报错），当前源码分支已包含该修复；PICO 上已装最终正式包 v0.13 并保留扩展包离线可用。
- **离线能力边界**：正式包离线覆盖主展 38 件、113 条语音、本机印章、AI 离线 Mock 快捷提问；扩展 69 件需另装可选扩展包；ASR 语音识别与 6 个动态厅仍需 PC 后端 `127.0.0.1:8000` 与 `adb reverse tcp:8000 tcp:8000`。
- **测试桥包离线不可用**：`offline=none` 为有意设计，只用于连 PC 调试/自动巡馆/键位注入，不能单独离线演示。
- **分支状态**：`v0.13` tag 指向 `feat/r89-batch-swap` 上本次 R93 提交，该分支尚未合并回 `main`；PR #98–#102 叠放状态保持不变。
- **本地未提交 WIP**：`ProjectSettings.asset` 既有本地设置差异、`SkyBoatHull.asset`、Materials、`backend/tests/test_screens.py`、`docs/reports/`、`Assets/Screenshots/`、`assets/` 根目录素材未纳入本版；`UnityVR/StreamingAssets/nb9/`、`Build/Android/*.apk` 与 `*.zip` 被 `.gitignore` 忽略，仅作为 Release 资产上传。

## 六、发布记录

- 代码基线：分支 `feat/r89-batch-swap`，R93 提交（见 tag `v0.13`）。
- Tag：`v0.13`（annotated tag）；GitHub Release 标题：NB9 v0.13 · 分层离线包（正式 core / 测试桥 none / 可选扩展包）。
- GitHub Release：https://github.com/Astroxleduo/nb9/releases/tag/v0.13
- Release 资产：
  - 正式包：https://github.com/Astroxleduo/nb9/releases/download/v0.13/NB9-VR-v0.13.apk
  - 测试桥包：https://github.com/Astroxleduo/nb9/releases/download/v0.13/NB9-VR-TestBridge-v0.13.apk
  - 可选离线扩展包：https://github.com/Astroxleduo/nb9/releases/download/v0.13/NB9-OfflineExtended-v0.13.zip
- 旧版回退：v0.12 Release 仍保留两包全量离线版本（355 MiB 级），如需「单包全离线（含扩展 69 件）」可回退 `v0.12`。
