# NB9 v1.0 发布说明

> 日期：2027-01-02　｜　代码基线：分支 `feat/r89-batch-swap`（含 R98–R103、系统设计文档）　｜　tag `v1.0`
> 本版为课程设计正式版：在 v0.13 分层离线包基础上，汇总 R98–R103 的显示、性能、换展、铭牌与界面修复，Android 版本号统一升级为 `1.0.0(100)`，三份发布资产重新构建（正式包 core / 测试桥包 none / 可选扩展包）。

## 一、本版亮点

1. **文物蓝灰根因修复（R98–R100）**：定位 3d66 GLB 极小节点缩放导致法线矩阵溢出，`ExhibitDisplayPolish.RepairMeshNormals` 对叶节点烘焙缩放并重算法线/切线；牛首、莲鹤方壶、十二兽首、北馆 A 等全部恢复彩色，21 站巡馆实拍确认。
2. **结构拆解性能与退出（R100–R101）**：进入拆解记录并关闭全部非方向 Light、新建无阴影暖色方向主光 `_DisassemblyKeyLight`；实测进入 4 s 45–49 FPS（此前 3.45 FPS 卡死），B 键退出 75.7 FPS 并正确还原灯光；HUD/标注与取景修正。
3. **入口主屏视频与电子屏（R100）**：入口主屏正常播放内置视频，海报回退保留；7 块屏配置不变。
4. **AI 助手整批换展与界面（R90/R99/R102）**：AI 面板深海军蓝 + 暖金现代圆角卡片；整批口令容错（“换一批/重点6件/6件”等数量短语识别）；`swap_exhibit` 支持 `action=batch` + `preset_id`；问答退出、教程文案修正。
5. **固定展台铭牌排版（R101）**：名称未变保留场景烘焙两行排版，换展改名才按牌面重算字号与折行，修复吉金礼器厅铭牌大白字溢出与拆解底栏遮挡。
6. **自选多件批量换展漏展台修复（R102）**：`_originIds` 记录原始展台 id + `HallDto.bounds` 空间归属判定，修复静态厅换 1 件后候选展台减少的问题；河姆渡厅 4 展台自选 2 件 2/2 成功，动态十二兽首 12 展台 2/2 无回归。
7. **二层平台过曝压暗（R103，v1.0 测试桥包真机复验通过）**：真机材质探针定位顶棚材质 `3d66-Standardmaterial-23572205-031_DS`，`MuseumInteriorController` 新增材质名提示 + `openAirRoofColorScale=0.45` 独立压暗（不改共享材质）；在 PICO Neo 3 上用 v1.0 测试桥包 `goto 7` 抓帧对比，顶棚由奶油白裁切（裁切区 RGB 均值 251/247/218、大量 255 饱和）降为暖灰带纹理（134/120/94），不再过曝。
8. **沿用 v0.13 全部能力**：38 主展 + 12 展板 / 69 扩展（可加载 107 件）/ 113 条语音 / 6 常设厅 + 6 动态厅 / 14 预设 / 11 件实时拆解 / 38 印章 / 14 项快捷功能 / 分层离线包（正式包 core 61.7 MB、测试桥 none、可选扩展包 191.2 MiB）。
9. **课程交付文档**：新增《系统设计文档_NB9博物馆VR.md》（架构、模块、数据、关键技术、接口、环境配置、测试验收、组员协作记录、发布流程）。

## 二、验证结果

| 项目 | 结果 |
| --- | --- |
| 正式 APK | `Nb9AndroidBuild.BuildApk` 2027-01-02 17:42:50 OK：147.9 MiB / 155,126,392 B，82 s，0 error / 25 warning，`com.DefaultCompany.qmyyz` `1.0.0(100)`，`offline=core`；APK 内 `assets/nb9/` 155 文件 = 38 GLB + 113 MP3 |
| 测试桥 APK | `Nb9AndroidBuild.BuildTestBridgeApk` 2027-01-02 17:44:48 OK：86.4 MiB / 90,598,934 B，81 s，0 error / 26 warning，`version=1.0.0(100)`，`offline=none`，`testBridge=NB9_TEST_BRIDGE`；`assets/nb9/` 0 文件 |
| 可选扩展包 | `prepare_offline_bundle.py --profile core --extended-pack NB9-OfflineExtended-v1.0.zip`：200,505,486 B（191.2 MiB），71 entries（索引 + 69 GLB + 信息文件） |
| 文档与回归校验 | `validate_docs_consistency.py` `errors=[]`；文档基线 38/12/69/107/6/6/113 一致；`pytest` 基线 122 passed（排除既有脏 `tests/test_screens.py`） |
| 真机验证（沿用已测轮次） | R94 v0.13 分层离线包四场景；R100 蓝灰/拆解/屏幕/AI/问答/教程；R101 铭牌/拆解/B 退出/北馆 A yaw；R102 自选 2 件与 AI 6 件口令（build36）；R103 已用 v1.0 测试桥包在 PICO 真机复验通过 |
| PICO 真机 R103（v1.0 测试桥包，2027-01-02 晚） | 安装 `NB9-VR-TestBridge-v1.0.apk` 成功（`version 1.0.0`，测试桥监听 9877）；`goto 7` 二层平台 `stereo` 抓帧：顶棚裁切区 RGB 均值 251/247/218 → 134/120/94，恢复暖灰纹理，无裁白；对比图 `docs/images/r103-20270102-before-after.jpg`。拆解标注阶段（吉金礼器厅莲鹤方壶）连续采样 2.5/4/8/12/15/18 s：37.8/31.7/28.1/35.3/31.3/36.1 FPS，B 退出 `disassembly=false`、恢复原展品、34.6 FPS |

## 三、Release 资产（三种）

| 资产 | 用途 | 大小 | SHA-256 | 说明 |
| --- | --- | --- | --- | --- |
| `NB9-VR-v1.0.apk` | 正式包（推荐日常与离线演示） | 155,126,392 B（147.9 MiB） | `C3B31F7F1CBCBE693A150F0790853A9E51D7AAEE49B5D4C003FF4E1B611B418C` | 不含测试桥；内置 core 离线包（38 主展 + 113 语音 + 印章目录）；2027-01-02 17:42:48 构建，`1.0.0(100)` |
| `NB9-VR-TestBridge-v1.0.apk` | 测试桥包（PC 调试/自动巡馆/键位注入） | 90,598,934 B（86.4 MiB） | `917AD5D496FA844E11F74F6C5CB2E4095D1ED791A20FC1EC7A9C5C2DE81E0894` | 含 `NB9_TEST_BRIDGE`；不内置离线资源（`offline=none`），需连接 PC 后端 |
| `NB9-OfflineExtended-v1.0.zip` | 可选离线扩展包（69 件扩展展品） | 200,505,486 B（191.2 MiB） | `37073D9920D4095F4EC47283DA0CBEF5551506151325B0BDD28F025FCD4396A4` | 解压到 `files/offline_ext/nb9/`（含 `extended/`），或运行 `tools/install_offline_ext_pack.ps1` |

两包版本均为 `1.0.0(100)`，包名 `com.DefaultCompany.qmyyz`，ARM64 / OpenGLES3。

## 四、离线安装（可选扩展包）

```powershell
# 默认读取 UnityVR\Build\Android\NB9-OfflineExtended-v1.0.zip
powershell -ExecutionPolicy Bypass -File tools\install_offline_ext_pack.ps1 -Zip UnityVR\Build\Android\NB9-OfflineExtended-v1.0.zip
powershell -ExecutionPolicy Bypass -File tools\install_offline_ext_pack.ps1 -Zip UnityVR\Build\Android\NB9-OfflineExtended-v1.0.zip -Serial PA7N10MGG5051162W
```

## 五、已知限制 / 验证状态

- **R103 二层平台顶棚过曝**：已随 `v1.0` 两包发布，并在 PICO Neo 3 上用 v1.0 测试桥包真机复验通过——顶棚由饱和裁白恢复暖灰石膏纹理（详见 `docs/planning/PICO二层平台过曝定位与顶棚压暗_2027-01-02_R103.md`）；当前该机位整帧亮度较 build36 偏暗，顶棚处于中间调且与墙面接近，未见过暗投诉。
- **拆解标注阶段帧率**：v1.0 测试桥包在吉金礼器厅莲鹤方壶实测进入 2.5–18 s 为 28.1–37.8 FPS（均值约 33.4），标注全部显示后仍保持 ≥28 FPS；B 键退出 34.6 FPS。
- **吉金礼器厅热机日常帧率**：约 25 FPS，已定性为 PICO Neo 3 热降频 + 常驻负载，建议冷机演示。
- **离线能力边界**：正式包离线覆盖主展 38 件、113 条语音、本机印章、AI 离线 Mock；扩展 69 件需扩展包；ASR 与 6 个动态厅仍需 PC 后端。
- **本地未提交 WIP**：`ProjectSettings.asset`、Materials、`SkyBoatHull.asset`、`backend/tests/test_screens.py`、`docs/reports/`、`assets/` 根目录素材不纳入本版；`UnityVR/StreamingAssets/nb9/`、`Build/Android/*.apk|zip` 被 `.gitignore` 忽略，仅作为 Release 资产上传。

## 六、发布记录

- 代码基线：分支 `feat/r89-batch-swap`，版本号提交 `b8aff9f`（含 R103 提交 `0ed8c53`、系统设计文档 `254957a` 等）。
- Tag：`v1.0`；GitHub Release 标题：NB9 v1.0 · 正式版（正式 core / 测试桥 none / 可选扩展包）。
- GitHub Release：https://github.com/Astroxleduo/nb9/releases/tag/v1.0
- Release 资产：
  - 正式包：https://github.com/Astroxleduo/nb9/releases/download/v1.0/NB9-VR-v1.0.apk
  - 测试桥包：https://github.com/Astroxleduo/nb9/releases/download/v1.0/NB9-VR-TestBridge-v1.0.apk
  - 可选离线扩展包：https://github.com/Astroxleduo/nb9/releases/download/v1.0/NB9-OfflineExtended-v1.0.zip
- 旧版回退：`v0.13` Release 保留。
