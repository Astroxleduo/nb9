# PICO 真机调试桥（R70）

> 2026-12-31 · 仅调试包可用（`NB9_TEST_BRIDGE` / `UNITY_EDITOR`），**正式 `NB9-VR.apk` 不包含任何调试桥代码**。
> 适用：PICO Neo 3（`PA7N10MGG5051162W`，Android 10）真机检验 `nb9` UnityVR 项目；正式功能仍按项目原有输入体系运行。

## 1. 它解决什么问题

普通 `adb` 只能装包、启停、截一张 2D 投屏图、看日志和发简单 `input keyevent`，**无法注入 OpenXR 手柄按键语义（Grip 长按轮盘、Y 短按/长按、摇杆按住、L3 冲刺锁定）、无法替人走路/传送、也无法读取运行时状态或抓干净的左右眼帧**。R70 在场景里内置一个只监听 `127.0.0.1:9877` 的本地调试桥，PC 通过 `adb forward` 用一行行文本命令操控头显里的应用：

- **所有手柄按键语义**：`y / b / x / a / trigger / l3 / r3 / menu / grip_l / grip_r` 的 `down / up / tap / hold`，左右摇杆 `stick` 与位移 `move`，短按/长按时序按 `XrInputProvider` 规则复现（Grip 0.22s 轮盘、Y 短按回正/长按 DeepSeek 语音、B 返回、L3 冲刺等）。
- **自动巡馆 + 手动巡馆**：15 个热点（9 个静态导览点 + 6 个动态厅）自动逐站巡游并截图；也可以 `tour start/pause/resume/next/prev/goto/stop` 逐步操控，或 `goto`/`tp`/`look`/`turn` 自由控制。
- **状态观测**：`status` 一次返回 JSON（位置/朝向/帧率/当前厅/面板/轮盘/拆解/观察/巡馆/按键映射/当前 toast 等）。
- **快捷操作**：直接打开/选择/确认场景菜单、快捷功能面板、左右轮盘、AI 面板，不依赖手柄也能测到各面板内部功能。
- **截图与双目抓帧**：`shot` 单眼截屏；`stereo` 用离屏相机分别渲染左右眼 1024×1024 PNG，便于看视差/双目一致性。

## 2. 文件与开关

| 文件 | 作用 |
| --- | --- |
| `UnityVR/Assets/Scripts/Debug/VrTestBridge.cs` | 调试桥本体；整个文件包在 `#if UNITY_EDITOR \|\| NB9_TEST_BRIDGE` 内，`[DefaultExecutionOrder(-200)]`，`SampleScene` 若没有 `_VrTestBridge` 会自动创建 |
| `UnityVR/Assets/Editor/Nb9AndroidBuild.cs` | 新增 `Nb9AndroidBuild.BuildTestBridgeApk()`（菜单 `NB9/PICO/打包 Android 测试桥 APK（R70 调试）`）；构建时临时给 Android 宏追加 `NB9_TEST_BRIDGE`，`finally` 恢复原宏，输出独立 APK 与报告 |
| `tools/pico_bridge.py` | PC 端命令行客户端：任意命令、`seq` 脚本、`--wait-tour`、`--keep-awake` |
| `tools/pico_verify_example.txt` | 可直接跑的示例脚本（冻结视角→传送青瓷厅→双目→模拟 L3/右摇杆/Y/左 Grip 轮盘→巡馆片段） |
| `UnityVR/Build/Android/NB9-VR-TestBridge.apk` | R70 测试包（约 71.7MB，`com.DefaultCompany.qmyyz`，`0.2(2)`） |
| `UnityVR/Build/Android/last-build-testbridge.txt` | 最近一次测试包构建报告（2026-12-31 23:49:22 OK，34s，0 errors） |
| `docs/images/r70-*.jpg` | 本轮真机抓图归档（15 站单眼巡馆图 + 双目左/右眼） |

## 3. 打包、安装、连接（Windows / PowerShell）

```powershell
# 1) 打包测试桥 APK（Unity 菜单或批处理；约 30~110 秒）
& 'I:\soft\Unity\Editor\2022.3.62f3c1\Editor\Unity.exe' -batchmode -quit `
  -projectPath 'E:\GitRepositories\MetaCourseDesign\nb9\UnityVR' -buildTarget Android `
  -executeMethod Nb9AndroidBuild.BuildTestBridgeApk -logFile "$env:TEMP\nb9_build_testbridge.log"

# 2) 安装并启动（会覆盖同签名旧包，不影响正式包文件）
$adb = 'E:\Rea\tools\platform-tools\adb.exe'
$dev = 'PA7N10MGG5051162W'
& $adb -s $dev install -r 'E:\GitRepositories\MetaCourseDesign\nb9\UnityVR\Build\Android\NB9-VR-TestBridge.apk'
& $adb -s $dev shell am start -n com.DefaultCompany.qmyyz/com.unity3d.player.UnityPlayerActivity

# 3) 端口：9877 调试桥；8000 后端/DeepSeek 代理（不连后端也能用控制/巡馆/截图，AI 会显示未就绪）
& $adb -s $dev forward tcp:9877 tcp:9877
& $adb -s $dev reverse tcp:8000 tcp:8000

# 4) 唤醒（未佩戴时 PICO 很快息屏，息屏后 Unity 主线程暂停，桥命令会超时）
& $adb -s $dev shell 'input keyevent KEYCODE_WAKEUP; input keyevent 82'
```

启动后场景会弹 toast「调试桥已启动 :9877」。客户端：

```powershell
cd E:\GitRepositories\MetaCourseDesign\nb9
$py = 'D:\Program\Python\Python313\python.exe'
& $py tools\pico_bridge.py status
```

> **长时间任务**：自动巡馆/等待加载时建议加 `--keep-awake --serial PA7N10MGG5051162W`（脚本后台线程每 1.2 秒发一次唤醒键），或自行用 `Start-Job` 定时发 `KEYCODE_WAKEUP`。
> 若 `status` 报连接失败：先确认 `adb devices` 设备在线、`adb forward tcp:9877 tcp:9877` 还在、头显已唤醒且游戏在前台。若返回 `ERR timeout waiting main thread`，几乎都是头显息屏，唤醒后再试。

## 4. 快速命令示例

```powershell
$cli = 'tools\pico_bridge.py'
# 观察
& $py $cli status                 # 完整运行时 JSON
& $py $cli hotspots               # 15 个导览热点（索引/标题/坐标/朝向导览）
& $py $cli halls                  # 11 个展厅（5 静态 + 6 动态）

# 视角与传送
& $py $cli freeze on
& $py $cli look 120 10             # 冻结视角下强制 yaw=120 pitch=10
& $py $cli goto 越窑青瓷厅          # 传送到热点并立即加载对应厅（含动态厅）
& $py $cli tp -16.5 -0.55 -56.5 0 # 自定义坐标传送

# 自动巡馆：15 站；默认每站 dwell=2s 并截图；会等切厅/加载完成后才计时和抓图
& $py $cli --keep-awake --serial PA7N10MGG5051162W --wait-tour tour start 0
& $py $cli tour pause / tour resume / tour next / tour prev / tour goto 8 / tour stop
& $py $cli tour dwell 1.2
& $py $cli tour shots off

# 模拟手柄（任一输入命令会切到 ScriptedInputProvider；sim off 还原真实手柄）
& $py $cli sim on
& $py $cli tap l3                  # 冲刺（快走）锁定开/关
& $py $cli stick right 1 0 400     # 右摇杆连续转向 400ms（约 45°）
& $py $cli tap y                   # 短按 Y：视角回正
& $py $cli down y; sleep 0.5; & $py $cli up y   # 长按 Y：DeepSeek 语音（按住说话，松开发送）
& $py $cli down grip_l; sleep 0.3; & $py $cli stick left 0 1; sleep 0.2; & $py $cli up grip_l  # Grip 轮盘选点传送
& $py $cli tap b                   # B：关闭界面 / 返回上一处
& $py $cli sim off

# 截图 / 双目
& $py $cli shot demo               # 单眼 PNG → /storage/emulated/0/Android/data/com.DefaultCompany.qmyyz/files/bridge_shots/
& $py $cli stereo stereo_demo      # 左右眼 1024×1024 PNG（bridge_shots/stereo_demo_left.png / _right.png）
& $adb -s $dev pull /storage/emulated/0/Android/data/com.DefaultCompany.qmyyz/files/bridge_shots/. .\shots

# 脚本批量执行
& $py $cli --keep-awake seq tools\pico_verify_example.txt
```

## 5. 命令速查

### 5.1 状态与空间

| 命令 | 说明 |
| --- | --- |
| `status` / `state` | 返回 JSON；字段见 §5.5 |
| `ping` / `help` / `clear` | 连通性、命令帮助、清空日志视图 |
| `hotspots` | 列出 15 个热点：`索引 标题 @(x,y,z) yaw` |
| `halls` | 列出 11 个厅（`id|名称|static/dyn|展品数`）与当前厅 |
| `hall <id|名称片段>` | 调 `HallManager.SwitchHall(id, true, ...)` 切厅并传送到入口 |
| `goto <热点索引|标题片段>` | 传送到热点，并立即按落点坐标请求切厅（不等步行探测） |
| `tp <x> <y> <z> [yaw]` / `teleport ...` | 自定义坐标/朝向传送 |
| `look <yaw> [pitch]` | 直接设置视角（跟 `freeze` 配合稳定抓图） |
| `turn <deg>` | 在当前朝向上水平转 deg 度 |
| `freeze on|off` | 冻结/解冻 `TrackedPoseDriver` 视角（巡馆会自动处理） |
| `toast <文本>` | 在头显里弹提示，验证 UI 提示通路 |

### 5.2 自动/手动巡馆

| 命令 | 说明 |
| --- | --- |
| `tour list` | 列出 15 站（标题/落点坐标/朝向） |
| `tour start [i]` | 从第 i 站开始，自动逐站走完到最后一站 |
| `tour stop` / `pause` / `resume` | 停止 / 暂停 / 继续 |
| `tour next` / `prev` | 在运行中手动切到下一站/上一站 |
| `tour goto <i|标题片段>` | 跳到指定站；未在巡馆时等同于从该站开始 |
| `tour dwell <秒>` | 每站停留秒数（夹在 0.3–30，默认 2.0） |
| `tour shots on|off` | 每站是否抓单眼图（默认 on，文件名 `tour_XX_hotspotYY.png`） |
| `tour status` | 返回等价 status 的 JSON |

巡馆行为：`GoTourIndex` 先 `PanoramaHUD.TeleportTo` + `SetLook`；`UpdateTour` 若发现落点属于某厅且当前厅不同，会调用 `RequestHallSyncAtPlayer` 立即切厅，并在 `HallManager.IsSwitching` 期间暂停本景点的 dwell 计时与抓图，等首批展品加载完成后再截图和进入下一站。因此自动巡馆每站看到的都是该站对应的真实展厅内容，而不是 1.2 秒前上一厅的残留。入口门厅/廊道/大楼梯/二层桥不算任何厅边界，会保留上一厅主题环境（与原手动漫游一致）。

### 5.3 模拟手柄

键名：`y`（左 Y）、`b`（右 B）、`x`（左 X）、`a`（右 A）、`trigger`（扳机/交互，别名 `trig/interact`）、`l3`（左摇杆按下）、`r3`（右摇杆按下）、`menu`（≡，别名 `≡/menukey`）、`grip_l`（左 Grip，别名 `gl/gripl/leftgrip`）、`grip_r`（右 Grip，别名 `gr/gripr/rightgrip`）。

| 命令 | 说明 |
| --- | --- |
| `sim on` | 强制 `PlayerInputRouter.overrideInput = ScriptedInputProvider`（隔离真实手柄，便于复现） |
| `sim off` | 清空模拟状态并还原 `overrideInput = null`（交还真实 XR 手柄） |
| `down <键>` / `up <键>` | 按住 / 松开；短按/长按边沿由 `LateUpdate` 的 `XrInputProvider` 语义统一计算 |
| `tap <键> [ms]` | 按下并延迟松开（默认 70ms；如 `tap l3` 短按冲刺；`tap y` 短按回正；`tap b` 返回；`tap x` 面板；`tap menu` 场景菜单） |
| `hold <键> [ms]` | 按住指定毫秒后松开（`hold y 350` 触发长按 Y 语音助手；`hold grip_l 300` 等） |
| `stick left|right <x> <y> [ms]` | 设左/右摇杆向量，可选毫秒后回中（左摇杆移动/选轮盘，右摇杆连续转向） |
| `move <x> <y> [ms]` | 同 `stick left`（兼容旧名） |

默认映射（与 R67/R68 一致）：

| 输入 | 默认功能 |
| --- | --- |
| 左摇杆 | 移动；轮盘打开时选扇区（↑=第 1 项，顺时针） |
| 右摇杆 | 连续平滑转向（无分段；死区 0.15，18–110°/s） |
| 左/右 Grip 按住 ≥0.22s | 打开左导航轮盘 / 右工具轮盘；摇杆选扇区，松开确认，B 取消 |
| L3 短按 | 冲刺/快走模式锁定开/关 |
| R3 短按 | 返回上一传送点 / 放大观察自动旋转 / 拆解暂停（按场景） |
| 右 B | 统一返回：关闭面板/菜单/观察/拆解/退出场景菜单；无界面时返回上一传送点 |
| 左 Y 短按 | 视角回正 |
| 左 Y 长按 ≥0.22s | DeepSeek 语音助手：按住说话、松开自动识别发送（面板打开） |
| 左 X | 快捷功能面板（13 项）开/关 |
| 右 A | 跳跃 / 面板确认（当前界面决定） |
| 扳机 | 交互/确认：展品信息卡、放大观察、拆解、菜单传送、面板选项；AI 面板内可按住说话 |
| ≡ 菜单键 | 场景导览菜单开/关（9 静态 + 6 动态厅，滚动窗口） |

### 5.4 面板/轮盘/AI/设置/截图

| 命令 | 说明 |
| --- | --- |
| `scene open|close|next|prev|select <i>|confirm` | 直接操作场景导览菜单（`select` 序号即 0–14，含动态厅） |
| `utility open [i]|close|select <i>|next|prev` | 打开（可定位到第 i 项）/关闭/移动快捷功能面板（0–12） |
| `radial open left|right` / `select <i>` / `confirm` / `close` | 直接驱动左右轮盘（不依赖 Grip 长按时序） |
| `ai panel open|close|toggle` / `ai say <text>` / `ai stop` | 打开/关闭/切换 AI 面板，文本提问或停止播报 |
| `settings list` / `settings set <id> on|off` | 查看 13 项设置，切换任意设置（如 `ai_tts off` 关播报、`ai_voice off` 关麦克风） |
| `bindings` | 查看当前键位映射摘要 |
| `shot [name]` / `screenshot [name]` | 单眼截屏；Android 上经 `ScreenCapture.CaptureScreenshot("bridge_shots/<name>.png", 1)` 落盘到 `Application.persistentDataPath/bridge_shots/`（返回绝对路径） |
| `stereo [name]` | 离屏相机双目抓帧：临时相机复制主相机设置，`StereoTargetEyeMask.None`，IPD 3.2cm 左右偏移各渲染 1024×1024 PNG |
| `toast <text>` | 头显内弹提示 |

### 5.5 `status` 主要字段

`ok, sim, mode, frame, fps, px,py,pz, yaw,pitch, grounded, sprintLatched, frozen, hallId, hallName, hallSwitching, hotspotCount, nearestHotspot, prompt, exhibit, exhibitInfo, infoPanel, inspect, disassembly, sceneMenu, sceneSelected, utilityPanel, utilitySelected, radialMenu, radialSide, radialSelected, swapPanel, aiPanel, aiMoving, recording, speaking, provider, companionPanel, quizPanel, stampsPanel, settingsPanel, architecturePanel, atmospherePanel, musicPanel, soundscapePanel, tourRunning, tourPaused, tourIndex, tourCount, tourTitle, tourDwell, tourShots, bindings, toast, audioCatalog, audioStatus, audioPlaying, audioHint, utilityDetail, stampCollected, stampTotal, stampMsg`。

R75 新增的诊断字段：`audioCatalog`（`idle/loading/ready/failed`，语音导览索引加载状态）、`audioStatus`（信息卡语音条当前文案，如「点击播放」「播放中 00:01 / 00:39」「已暂停 …」）、`audioPlaying`、`audioHint`（信息卡底部语音按键提示）、`utilityDetail`（快捷面板当前详情文本）、`stampCollected / stampTotal`（本地印章列表进度）、`stampMsg`（最近一条印章结果/错误提示，冷启动后端不可达时为「后端不可用，显示上次缓存：…」）。

`provider` 显示后端 DeepSeek 代理状态；本机未启动后端时显示未就绪，但不影响传送/巡馆/按键/截图。

## 6. 本轮真机实测记录（2026-12-31，PICO Neo 3）

测试包构建：`2026-12-31 23:49:22 OK size=71.7MB time=34s errors=0 warnings=11 testBridge=NB9_TEST_BRIDGE`；`adb install -r` 覆盖安装成功。

| 检验项 | 结果 |
| --- | --- |
| 启动与连接 | 启动后 toast「调试桥已启动 :9877」；`status` 正常返回，初始位置 `(-28,-0.63,-38.5)`、`mode=XR`、`fps≈40~60`、`provider=deepseek via proxy (ready)` |
| 热点/展厅 | 15 个热点、11 个厅（5 静态 + 6 动态）；修复后动态厅热点为 `(60,0.11,-45.2)` 起、X 间隔 14m（见 §7） |
| 自动巡馆（15 站） | `dwell=0.8 shots off` 全程 55.3s 完成；逐站记录 `hallId` 与站点匹配：河姆渡→越窑→青铜→竹刻→兽首→青瓷银作→史前→宁波人一生→竹上文心→十二兽首→唐宋茶事，无残留上一厅；`dwell=1.2 shots on` 全程 63.4s，15 张单眼截图全部落盘并拉取归档 |
| 模拟手柄 | `tap l3` 两次：`sprintLatched=true→false`；`tap x` 开关快捷面板，`utility select 3` 选中；`tap menu` 打开场景菜单，`tap b` 关闭；`scene select 2` 后 `tap trigger` 确认：`sceneMenu=false`、传送到越窑青瓷厅 `(-16.5,-56.5)` 并切到 `hall_celadon`；`down grip_l` + `stick left 0 1` + `up grip_l` 传送到入口门厅；`down grip_r` 打开右工具轮盘（`radialMenu=true, radialSide=2`），`up grip_r` 关闭；`stick right 1 0 400` yaw 0→44°（连续转向）；`tap y` yaw 44.1→0、toast「视角已回正」；`down y` 0.55s：`recording=true`、`aiPanel=true`、toast「正在聆听…」；`up y`：`recording=false`，返回「未识别到有效语音」（无麦克风输入路径正常） |
| 传送/切厅 | `goto 越窑青瓷厅` 位置 `(-16.5,-0.58,-56.5)` 并切到 `hall_celadon`；`tp`/`look 120 10`/`freeze` 正常 |
| 截图 | 单眼 `shot test_single` 落盘 4.2MB（3664×1920，左眼画面 + 右侧黑区，PICO 原生单眼截屏格式）；`stereo` 左右眼各 1024×1024 PNG 有轻微视差 |
| 序列脚本 | `tools/pico_verify_example.txt` 完整执行 exit 0（freeze/goto/stereo/sim/tap/radial/tour/还原） |
| `--keep-awake`/`--wait-tour` | 从第 14 站启动巡馆，等待完成 2 站并 exit 0；`--wait-tour` 非巡馆命令自动忽略并提示 |

### 自动巡馆 15 站单眼截图

![自动巡馆 15 站总览](../images/r70-tour-contact-sheet.jpg)

| 站点 | 截图 | 站点 | 截图 |
| --- | --- | --- | --- |
| 0 入口门厅 | ![入口门厅](../images/r70-tour-00-entrance.jpg) | 1 河姆渡·民俗厅 | ![河姆渡·民俗厅](../images/r70-tour-01-hemudu.jpg) |
| 2 越窑青瓷厅 | ![越窑青瓷厅](../images/r70-tour-02-celadon.jpg) | 3 青铜银器厅 | ![青铜银器厅](../images/r70-tour-03-bronze.jpg) |
| 4 明清竹刻厅 | ![明清竹刻厅](../images/r70-tour-04-bamboo.jpg) | 5 共享廊道·中轴出口 | ![共享廊道](../images/r70-tour-05-corridor.jpg) |
| 6 大楼梯 | ![大楼梯](../images/r70-tour-06-stair.jpg) | 7 二层连接桥 | ![二层连接桥](../images/r70-tour-07-bridge.jpg) |
| 8 圆明园兽首厅 | ![圆明园兽首厅](../images/r70-tour-08-zodiac.jpg) | 9 动态厅·青瓷与银作 | ![青瓷与银作](../images/r70-tour-09-dyn-celadon-silver.jpg) |
| 10 动态厅·史前文明 | ![史前文明](../images/r70-tour-10-dyn-prehistoric.jpg) | 11 动态厅·宁波人的一生 | ![宁波人的一生](../images/r70-tour-11-dyn-ningbo-life.jpg) |
| 12 动态厅·竹上文心 | ![竹上文心](../images/r70-tour-12-dyn-bamboo-ink.jpg) | 13 动态厅·圆明园十二兽首 | ![十二兽首](../images/r70-tour-13-dyn-zodiac.jpg) |
| 14 动态厅·唐宋茶事·青瓷雅集 | ![唐宋茶事](../images/r70-tour-14-dyn-tea-celadon.jpg) | 双目抓帧（越窑青瓷厅） | 左 ![左眼](../images/r70-stereo-celadon-left.jpg) 右 ![右眼](../images/r70-stereo-celadon-right.jpg) |

## 7. 本轮顺带修复与真机发现

### 7.1 已修复

1. **单眼截图 Android 路径**：`ScreenCapture.CaptureScreenshot` 在 Android 会把参数按相对 `persistentDataPath` 解析；此前传绝对路径被拼成 `files/storage/emulated/0/.../bridge_shots/x.png` 导致 `Failed to store screen shot`。改为 Android 传 `bridge_shots/<name>.png` 后，`shot test_single` 成功写出 4.2MB PNG。
2. **自动巡馆切厅滞后**：`GoTourIndex` 只传送不切厅，原先 1.2s/站时部分站点显示上一厅内容（动态厅最明显）。新增 `RequestHallSyncAtPlayer()`：传送后按落点 `HallManager.FindHallAt` 找厅，若不同于当前厅则 `SwitchHall(id, false, ...)`；`UpdateTour` 在 `IsSwitching` 期间暂停 dwell 与抓图。实测 15 站全部在正确厅内截图。
3. **R69 动态厅热点坐标重复叠加原点（真机发现）**：`HallManager.ApplyDynamicWorld` 已把分馆原点叠加进 `entry`/`bounds`，`PanoramaHUD.RefreshDynamicHotspots` 又做了一次 `dynamic_origin + entry`，导致动态厅热点落在 `x=120,148,…260, z=-85.2` 的 2 倍偏移空地上（真实动态厅在 `x=60,74,…130, z=-45.2`），在 PICO 上从场景菜单/热点进入动态厅会传到空地、无法切厅。R70 改为直接使用 `h.EntryPosition()`，热点现为 `(60,0.11,-45.2)` 起每 14m 一厅；自动巡馆与 `goto 9..14` 都能真正落到动态厅并加载舞台/展品。

### 7.2 真机观察（本轮未改，供后续排期）

- **PICO 未佩戴快速息屏**：即使 `svc power stayon true` / `screen_off_timeout` 调大，未佩戴时 `mWakefulness=Asleep`、`Display Power state=OFF`，Unity 主线程暂停，桥命令会等 20s 后返回 `ERR timeout waiting main thread`。操作前/长任务需持续 `KEYCODE_WAKEUP` + `82`；`pico_bridge.py --keep-awake` 已处理。这是设备电源策略，不是桥故障。
- **单眼截屏格式**：PICO `ScreenCapture.CaptureScreenshot` 产出 3664×1920，有效画面在左侧约 2566×1692 区域，右侧黑；用于快速看内容足够，干净逐眼图请用 `stereo`。文档里的 15 张已按非黑区域裁剪。
- **重厅加载时间**：切到圆明园兽首厅（12 件静态展品）约 5s（热启动），切到动态厅「圆明园十二兽首」约 23~24s（12 件，冷启动可能触及 `HallManager.switchWaitSeconds=25s` 上限）；动态巡馆总时长因此明显长于静态段。后续若要压缩自动验收时间，可为动态十二兽首做预加载/缓存或降低 `switchWaitSeconds` 的阻塞等待（本轮未改，以保持真实运行行为）。
- **电子屏视频明文 HTTP 被 Android 拦截**：logcat 出现 `AndroidVideoMedia::OpenExtractor failed ... http://127.0.0.1:8000/assets/screens/screen_lobby.mp4 ... usesCleartextTraffic`，随后 `[Screen] ... 视频加载失败，已降级为静态占位`；这是 R63 之前既有的 PICO 真机问题，调试桥日志里可见，建议后续在 AndroidManifest/network security config 放行 `127.0.0.1` 明文或改本地资源（不在 R70 调试桥范围内改）。

## 8. 常见问题

| 现象 | 处理 |
| --- | --- |
| `ERR timeout waiting main thread` 或客户端 `timed out` | 头显息屏/应用退后台。`adb shell 'input keyevent KEYCODE_WAKEUP; input keyevent 82'`，确认游戏在前台；长任务加 `--keep-awake` |
| 连接被拒绝 | 检查 `adb devices`、`adb forward tcp:9877 tcp:9877`、是否装的是 `NB9-VR-TestBridge.apk`（正式包无桥） |
| 动态厅/巡馆看到上一厅内容 | R70 已修复；若仍出现，看 `status.hallSwitching`，或 `goto` 后等 2~3s；`tour` 会自动等 |
| `shot` 返回 OK 但设备无文件 | 确认是 R70 测试包（含 Android 相对路径修复）；PICO 上可 `adb shell ls /sdcard/Android/data/com.DefaultCompany.qmyyz/files/bridge_shots/`；若 `ScreenCapture` 受系统限制，用 `stereo` 离屏渲染替代 |
| 长按 Y 唤醒语音后提示未识别 | 头显麦克风未收到有效人声/未授权录音权限；`status.recording=true` 说明按键链路通，必要时检查系统麦克风权限或直接 `ai say <文本>` 验证 DeepSeek 文本链路 |
| 想完全不用模拟、回到真实手柄 | 发送 `sim off`（或重启应用）；`status.sim=false`、`mode=XR` 表示真实手柄已接管 |

## 9. 相关文档

- `docs/design/vr-controller-and-radial-menu.md`（键位与轮盘设计）
- `docs/design/vr-headset-manual.md`（头显操作手册）
- `docs/planning/Unity全功能走查与待优化分析_2026-12-31_R63.md`（真机待优化项）
- `docs/maintenance/维护记录.md` / `docs/maintenance/测试记录.md`（R70 记录）

## 10. R72 电子屏调试命令补充（2027-01-01）

- `screens`：返回 `loaded=yes|no source=network|cache|fallback count=N` 以及每块屏的 `state/playing/source/bundled/failed/url`。
- `screen play|stop|pause|resume <screenId>`：手动触发/停止电子屏（`play` 走 `ScreenManager.PlayScreen`，不受 6.5 m 距离限制），用于真机验证 HTTP 与本地兜底。
