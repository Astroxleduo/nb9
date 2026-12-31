# PICO / VR 手柄映射与左右转盘交互规划（R52，2026-12-31）

> 适用版本：Unity 2022.3.62f3c1 + PICO Neo3（PXR SDK）。当前在保留桌面键鼠路径不变的前提下，为 XR 漫游叠加**左右手长按 Y / B 弹出不同功能的转盘轮盘**；PICO 真机/APK 验收仍留人工，本轮以 Unity Play + `ScriptedInputProvider` 模拟 XR 完成验证。

## 1. 输入分发总览

- `PlayerInputRouter` 根据 `mode` 选择输入源：桌面 `DesktopInputProvider`、头显 `XrInputProvider`；自动化可注入 `ScriptedInputProvider`。
- `XrInputProvider` 的 `Poll()` 每帧遍历 `InputDevices.GetDevicesWithCharacteristics(GenericXRDevice)`，左右手用 `XRControllerCharacteristics` 特征区分：
  - 左/右摇杆分别取 `primary2DAxis`（单手柄时右摇杆退到 `secondary2DAxis`）；
  - 扳机 / A·X / 菜单 / 握持 / L3 / R3 使用任意手柄；
  - **Y / B（`secondaryButton`）按左、右设备分别读取**：用于区分左手转盘与右手转盘。
- 新增 `IPlayerInput` 属性：`LeftSecondaryHeld/RightSecondaryHeld`（按住）、`LeftSecondaryDown/RightSecondaryDown`、`LeftSecondaryUp/RightSecondaryUp`（边沿）；桌面实现恒 `false`；`ScriptedInputProvider` 提供 `HoldLeftSecondary(bool)` / `HoldRightSecondary(bool)` / `ClearSecondaryEdges()`。

## 2. 现有 PICO 键位映射（完整）

| 物理键 | 输入事件 | 漫游（无面板） | 信息卡 / 放大观察 | 场景导览菜单 `≡` | 左右转盘打开时 |
| --- | --- | --- | --- | --- | --- |
| 左摇杆 | `Move` | 移动（方向跟随头部水平朝向） | 上下推：缩放；左右不控 | 上下选择导览点 | **左轮盘：推方向选择扇区** |
| 右摇杆 | `Look` | 左右 30° 分段转向（阈值 0.65 / 回中 0.30） | 左右水平旋转 / 上下俯仰（±90°） | — | **右轮盘：推方向选择扇区** |
| 扳机 Trigger（任一） | `InteractDown` | 对准展品开门/看展；对准门开关门 | 再按进入观察 / 观察中返回 | 确认传送 | 确认当前扇区（等同松开 Y/B） |
| `A / X` | `JumpDown` | 跳跃（信息卡打开时不跳） | 进入观察 / 观察复位 / 自动旋转暂停 | 确认传送 | — |
| **左手 `Y`** | `LeftSecondaryHeld/Down/Up` | **短按（<0.28 s）：视角回正**（松开帧触发 `BackDown`）；**长按（≥0.28 s）：打开左侧「场景导航轮盘」** | 短按：关闭信息卡 / 返回；长按：暂由轮盘屏蔽条件排除 | 短按关闭菜单 | 推左摇杆选扇区，**松开 Y 确认**；未选取消 |
| **右手 `B`** | `RightSecondaryHeld/Down/Up` | **短按（<0.28 s）：视角回正**；**长按（≥0.28 s）：打开右侧「展品工具轮盘」** | 短按：关闭信息卡 / 返回；长按：暂由轮盘屏蔽条件排除 | 短按关闭菜单 | 推右摇杆选扇区，**松开 B 确认**；未选取消 |
| 菜单键 `≡` | `MenuDown` | 打开「暂停 / 场景导览菜单」 | — | 关闭菜单 | 取消并关闭轮盘 |
| 左摇杆按下 L3 | `LeftStickClickDown` | 快走锁定开/关 | 快放缩放 1.4× / 1.0× | 定位当前最近热点 | — |
| 右摇杆按下 R3 | `RightStickClickDown` | 返回上一传送点 | 自动旋转开/关 | — | — |
| 握持 Grip（按住） | `RunHeld` | 按住快走加速 | 精细旋转/缩放（×0.35） | — | — |

> 说明：当前 `XrInputProvider` 以 `secondaryButton` 区分左右手，`SecondaryButton` 在 PICO Neo3 上通常对应右手 **B** / 左手 **Y**。若真机固件把 Y/B 上报为其它 `InputFeatureUsage`，可在 `XrInputProvider` 的 `xrSecondaryFeature` 或 `PlayerInputRouter` 的 `xrBackButton` 中调整（需人工真机确认，不改默认行为）。短按现在在**松开帧**触发 `BackDown`，避免长按过程误触返回/回正。

## 3. 左右转盘轮盘（新）

实现：`UnityVR/Assets/Scripts/UI/VrRadialMenu.cs`（`[DefaultExecutionOrder(-35)]`，由 `VrSceneMenu.Awake()` 自动挂载到 `_VR_Player`）。

- **手势**：仅在 XR 模式下启用。`Y`（左）或 `B`（右）按住达到 `openHoldSeconds = 0.28 s` 打开；推对应摇杆（死区 0.45）进入 8 扇区选择并高亮；**松开 Y/B** 确认选中扇区，或按 **扳机** 确认；没推摇杆直接松开 = 取消（toast「已取消 · 未选择」）；按菜单 `≡` 取消。
- **屏蔽条件**：AI 阻塞中、`VrSceneMenu.IsOpen`、信息卡已显示、放大观察中、实时拆解进行中、自由换展面板打开时不会弹出；轮盘打开期间 `VrSceneMenu.BlocksInteraction / BlocksPlayerMovement` 纳入 `VrRadialMenu.IsOpen`，冻结移动、展品拾取、门禁与场景菜单（`VrSceneMenu.Update` 直接 return），避免误触。
- **视觉**：世界空间 Canvas（640×640，`uiScale=0.001`，相机前 `localOffset=(0,-0.02,1.05)`，`sortingOrder=85`，挂在主相机下跟随视线）；运行时生成 256×256 环形 8 扇区透明贴图 + 高亮扇区贴图、128×128 中心圆与深色半透明背板（保证亮砖墙/室外背景上文字可读）；复用 `NB9/OverlayUI` 着色器（贴图 alpha × 顶点色）；左轮盘青色 accent，右轮盘琥珀色 accent；中心显示徽标与当前选区名，顶部标题、底部操作提示、8 个扇区标签。
- **扇区方向**：以摇杆 `(x,y)` 的 `atan2(x,y)` 角度对应扇区索引 `round(angle/45°) % 8`：上=0，右上=1，右=2，右下=3，下=4，左下=5，左=6，左上=7。

### 3.1 左手 Y 长按 →「场景导航轮盘」（青色）

| 扇区 | 标签 | 动作 |
| --- | --- | --- |
| 0 | 入口大厅 | `PanoramaHUD.TeleportTo(0)` 入口门厅 |
| 1 | 河姆渡民俗 | `TeleportTo(1)` 河姆渡·民俗厅 |
| 2 | 越窑青瓷 | `TeleportTo(2)` 越窑青瓷厅 |
| 3 | 青铜银器 | `TeleportTo(3)` 青铜银器厅 |
| 4 | 明清竹刻 | `TeleportTo(4)` 明清竹刻厅 |
| 5 | 圆明园兽首 | `TeleportTo(8)` 二层兽首厅 |
| 6 | 特别展区 | `FirstPersonController.Teleport((-36.5,-0.55,-30.75)) + SetLook(0,0)`（特别展 A 区主题背景前，不封墙/不影响室外连通） |
| 7 | 返回上一处 | `PanoramaHUD.ReturnToPrevious()` 与上一传送点互换 |

### 3.2 右手 B 长按 →「展品工具轮盘」（琥珀色）

| 扇区 | 标签 | 动作 |
| --- | --- | --- |
| 0 | 信息卡 | 优先取当前信息卡展品或准星展品 `interactor.Current` → `ExhibitInteractor.Select(info)` 打开信息卡；无目标 toast「请先注视一件展品」 |
| 1 | 语音导览 | 若信息卡未开先 `Select(info)` 挂载音频，再 `ExhibitAudioGuide.TogglePlay()` 播放/暂停 |
| 2 | 放大观察 | `ExhibitInspectController.Begin(info)` 进入放大观察 |
| 3 | 结构拆解 | `CanDisassemble(id)` 成立时 `ExhibitDisassemblyController.Begin(info)`（7 件可拆解：万工轿/千工床/荷叶带托茶盏/银殿含 2026 专属动画等）；否则 toast「该展品暂无实时拆解」 |
| 4 | 换下一件 | `ExhibitSwapController.HandleAiCommand("给我面前换一个模型")` |
| 5 | 恢复原展品 | `ExhibitSwapController.HandleAiCommand("恢复原展品")` |
| 6 | 停止语音 | `ExhibitAudioGuide.StopPlaybackForSettings()` |
| 7 | 视角回正 | 信息卡打开时 `ExhibitInfoPanel.Hide()`；否则 `FirstPersonController.RecenterView()` |

### 3.3 与既有交互的冲突规则

- **短按 Y/B**：在 `XrInputProvider` 中松开时若按住时长 `<0.28 s` 才产生 `BackDown`，因此原有「视角回正 / 返回到关闭 / 菜单关闭 / 观察返回」不变；长按不产生 `BackDown`，由 `VrRadialMenu` 独占。
- **长按打开期间**：`VrSceneMenu.Update` 直接 return，不抢 `MenuDown/BackDown`；`FirstPersonController` 移动、`ExhibitInteractor` 拾取、`DoorInteractor` 开关门均被 `BlocksInteraction/BlocksPlayerMovement` 冻结；松开确认后下一帧恢复。
- **测试 API**：`VrRadialMenu.OpenLeft/OpenRight/SelectSector(i)/ConfirmSelection/ExecuteLeft(i)/ExecuteRight(i)`，`IsOpen/ActiveSide/SelectedIndex/HasSelection/IsVisible/IsBuilt`；`ScriptedInputProvider.HoldLeftSecondary/HoldRightSecondary/ClearSecondaryEdges`，便于 Play 无头自动化回归。

## 4. 验证记录（2026-12-31，Unity Play + ScriptedInputProvider 模拟 XR）

- Roslyn 全量 csc（`%TEMP%\nb9_csc_check\check_r52.rsp`，273 文件 + 3 Editor）exit 0；Unity Refresh 0 error；进入 Play：`halls=11 ext=71 rad=True`，新脚本自动挂载成功。
- 左轮盘：`HoldLeftSecondary(true)` 0.6s → `IsOpen=True side=1 IsVisible=True IsBuilt=True`；`SetMove(-1,0)` → `SelectedIndex=6 HasSelection=True`；松开 → 轮盘关闭、角色传送至特别展区 A 区背景前、yaw=0，toast 正常；截图 `docs/images/vr-radial-r52-left.png`。
- 右轮盘：`HoldRightSecondary(true)` 0.6s → `IsOpen=True side=2`；`look=(-0.7,0.7)` → `SelectedIndex=7`（视角回正）；松开后轮盘关闭、视角按 `RecenterView` 调整；取消路径（未推摇杆松开）`open=False` 且位置不变；截图 `docs/images/vr-radial-r52-right.png`（亮砖墙+特别展区 A 标牌前文字仍清晰）。
- Console 0 error；退出 Play 未保存场景，`SampleScene.unity` 无改动。

## 5. 后续 VR 交互规划（建议按优先级）

1. **PICO Neo3 真机实测（人工）**：确认 Y/B 是否左右手分别上报 `secondaryButton`；`menuButton` 是否被系统占用；L3/R3 是否上报 `primary2DAxisClick`；短按松开触发 `BackDown` 后无延迟感；轮盘在真实 6DoF 视线下的角度/大小/文字清晰度；舒适度与帧率（72Hz、Multiview、FFR）。
2. **手柄射线指针（6DoF）**：当前拾取仍用主相机视线准星；后续接 `XRController` 的 `isTracked/devicePosition/deviceRotation`，左右手各发一条细射线，扳机点击世界空间按钮（轮盘也可改为直接指向扇区，长按仍保留）。
3. **语音快捷入口**：映射手柄麦克风键或「按住 Grip + A」录音，复用桌面 AI 语音/命令词（导览/换展/动态厅/讲解），回答以世界空间字幕条+可选 TTS 呈现；离线命令词与 Mock 保持回退。
4. **轮盘可配置化**：把 8 扇区做成可序列化配置（图标/中文标签/动作 ID/是否启用），支持左利手互换、简化模式（4 扇区）与设置面板里重排；未来支持左手轮盘切换「场景导航 / 讲解模式 / 设置」分页。
5. **手势/手部追踪（PICO 手部）**：手掌朝上捏合弹出微型轮盘、食指捏合确认；无手柄时保留头部视线+手势作为兜底。
6. **触觉反馈**：轮盘打开/切换扇区/确认/取消时发 `SendHapticImpulse` 短脉冲（手柄支持时），减少视觉依赖并提示边界。
7. **无障碍与舒适**：分段转向阈值、轮盘停留角度、字号/对比度、单手模式；避免轮盘遮挡主要视野（可把中心略低于视线并允许设置距离）；长时间使用提供「最小化轮盘」选项。
8. **测试与回归**：保留 `ScriptedInputProvider` 回归脚本与 Play 自动截图；真机验证项列入每轮收尾人工清单，不阻塞编辑态开发。

## 6. 电脑端 → 头显端迁移核对与手柄适配（2026-12-31）

### 6.1 本轮新增 / 改动

- **左手 X → 快捷功能面板（`VrUtilityPanel.cs`）**：把桌面端只能靠键盘快捷键打开的功能搬进世界空间面板（左手 X 开/关，左摇杆上下选择，扳机执行，右摇杆 ←→ 切换选项，B/Y 关闭；面板打开时冻结漫游/拾取/门禁）。共 9 项：AI 语音助手、背景音乐、空间声景、情绪氛围、建筑特色、观展搭子、问答闯关、数字印章、系统设置。全部直接调用现有桌面组件公开 API，不改桌面 UI 与快捷键。
- **输入拆分**：`IPlayerInput` 增加 `InteractHeld`（按住扳机）、`LeftPrimaryDown`（左手 X）、`RightPrimaryDown`（右手 A）。`XrInputProvider` 把原先合并的 A/X 拆开：A = 跳跃/确认（`JumpDown`），X = 快捷功能面板；单手柄时主按键仍归 A。桌面 `DesktopInputProvider` 的 `Left/RightPrimaryDown` 恒为 false、`InteractHeld` = E/F 按住，行为不变。
- **AI 助手头显闭环**：面板选中「AI 语音助手」后按住扳机 = `BeginPushToTalk`，松开 = `EndPushToTalk`；AI 世界面板打开期间 A = `ConfirmPending(true)`、B = 取消待确认或关闭面板；`AiUiPresenter` 世界面板标题/提示改为头显文案。
- **震动反馈（`XrHaptics.cs`）**：分段转向、轮盘打开/切扇区/确认、场景菜单选择/传送、对准展品、选中展品、功能面板选择/执行均发短脉冲（0.07~0.32，15~60 ms），桌面无效自动跳过。
- **冲突修复**：信息卡内可拆解展品的 R3 原本同时触发「结构拆解」与「语音播放/暂停」，现 R3 只归拆解、语音走右手轮盘或观察；拆解中的「2026 专属 / 旧版」切换由桌面 V 键映射到菜单键 ≡。
- **性能**：`VrPerformance` 新增自适应视口缩放（1.5 s 窗口，平均帧时间 > 16.5 ms 每次降 0.05 至 0.70，< 13.2 ms 连续两窗才升回 0.85，启动 4 s 内不统计）；`ScreenManager` 复用候选 List/HashSet 消除每 0.5 s 的 GC，头显端视频并发上限收紧为 1 路。

### 6.2 迁移核对表

| 电脑端能力 | 头显端状态 | 头显操作 / 说明 |
| --- | --- | --- |
| WASD 移动 / Shift 快走 / 空格跳跃 | 已迁移 | 左摇杆（随头部朝向）、握持键或 L3 锁定快走、右手 A |
| 鼠标转视角 | 已迁移 | 6DoF 头部追踪 + 右摇杆 30° 分段转向（带震动） |
| E/F 交互、开门、打开信息卡 | 已迁移 | 扳机 |
| 数字键 1-9 切换场景热点 | 已迁移 | 菜单键 ≡ 打开场景导览菜单，左摇杆选择、扳机/A 确认；左手 Y 长按轮盘也有热点 |
| 信息卡 / Esc 关闭 | 已迁移 | 世界空间信息卡，B/Y 关闭 |
| 放大观察（拖动/滚轮/R/Home/F1） | 已迁移（F1 除外） | 右摇杆旋转、左摇杆缩放、握持精细、L3 快速缩放、R3 自动旋转、A 复位、扳机/B 返回；F1 键位帮助由常驻提示条替代 |
| 拆解动画（空格/R/L/V/拖动/滚轮/Esc） | 已迁移 | R3 播放暂停、A 复位、L3 标注、右摇杆左右拖动进度、≡ 切换 2026/旧版、B 返回 |
| 语音导览（P/R/M） | 已迁移 | 信息卡/轮盘播放暂停、≡ 重播、轮盘「停止语音」与「语音导览」 |
| 右手轮盘换下一件/恢复原展品（F4 部分） | 已迁移 | 右手 B 长按轮盘 |
| 背景音乐 T / 空格 / ←→ | 已迁移 | 快捷功能面板-背景音乐：扳机播放暂停、右摇杆 ←→ 切歌 |
| 声景 I 面板 | 已迁移（子集） | 功能面板：扳机开关、右摇杆 ←→ 切套；音量滑杆/重置未单独映射 |
| 氛围 O 面板 | 已迁移 | 功能面板：扳机/右摇杆 → 下一个模式、← 上一个（7 种） |
| 建筑特色 U 面板 | 已迁移（子集） | 功能面板：扳机展开/收起、右摇杆 ←→ 切换 4 个特色；分层步进未单独映射 |
| 观展搭子 G 面板 | 已迁移（子集） | 功能面板：扳机换一条建议并播报、右摇杆 ←→ 切风格 |
| 问答闯关 K 面板 | 已迁移 | 功能面板：扳机开始/提交/下一题，右摇杆 ←→ 选项 A–D，显示题干/答案/解析/最佳成绩 |
| 数字印章 J 面板 | 已迁移（子集） | 功能面板：扳机为注视展品盖章（无目标刷新列表）；留言编辑需键盘，未迁移 |
| 设置 F3 面板 | 已迁移（子集） | 功能面板-系统设置：12 项开关可切换；恢复默认未映射 |
| AI 助手 F2 / F5 / V | 已迁移（语音路径） | 功能面板按住扳机说话、A 确认、B 取消/关闭；世界面板只读显示对话；文本输入与截图提问需键盘/桌面，未迁移 |
| 小地图 M / 导览图 | 未迁移 | 屏幕空间 HUD 不适配立体渲染且头显内贴脸遮挡视野；导航由场景菜单、轮盘与展厅标识承担 |
| F11 全屏 / H 隐藏界面 / Tab 鼠标锁定 | 不适用 | 头显本身全屏、无鼠标指针；世界空间界面按状态自动显隐 |
| 电脑端文字输入（AI 文本框、印章留言） | 未迁移 | 头显无实体键盘，未接入 PICO 系统软键盘；影响：只能语音/选项操作 |
| 换展 F4 面板（换展列表/预设） | 部分迁移 | 轮盘仅保留换下一件/恢复原展品，完整换展列表仍为桌面功能 |
