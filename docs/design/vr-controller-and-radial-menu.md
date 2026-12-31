# PICO / VR 手柄映射与左右转盘交互规划（R52 起，R67 更新：R62 方案已在 Unity 落地）

> **R67 当前生效口径（优先于下文 R58/R64 历史表）**：左右轮盘 = 按住左/右握持 **Grip** ≥0.22s；**L3 短按** = 冲刺（快走）开关；**右摇杆** = 连续平滑转向（可切回 30° 分段）；**右手 B** = 统一返回/关闭/取消（无界面时默认返回上一传送点）；**左手 Y 短按** = 视角回正（不再绑定返回），**长按左手 Y** = DeepSeek 语音助手；**左手 X** = 快捷功能面板；右手 A = 跳跃/确认；扳机 = 交互/确认；≡ = 场景导览菜单。`VrKeyBindingProfile` 已切到 `nb9.vr.bind.v2.*`（6 项可调：左右轮盘触发、快捷面板键、返回键、回正方式、右摇杆转向），旧 R58/R64 配置不再沿用。
>
> 适用版本：Unity 2022.3.62f3c1 + PICO Neo3（PXR SDK）。下文 §1–§3 保留 R52–R64 的历史实现记录用于对照归档，实际以本段与 §3.5（R67 落地说明）为准。PICO 真机/APK 验收仍留人工，R67 以 Unity Roslyn 编译与静态路径校验为准。

## 1. 输入分发总览

- `PlayerInputRouter` 根据 `mode` 选择输入源：桌面 `DesktopInputProvider`、头显 `XrInputProvider`；自动化可注入 `ScriptedInputProvider`。
- `XrInputProvider` 的 `Poll()` 每帧遍历 `InputDevices.GetDevicesWithCharacteristics(GenericXRDevice)`，左右手用 `XRControllerCharacteristics` 特征区分：
  - 左/右摇杆分别取 `primary2DAxis`（单手柄时右摇杆退到 `secondary2DAxis`）；
  - 扳机 / A·X / 菜单 / 握持 / L3 / R3 使用任意手柄；
  - **Y / B（`secondaryButton`）按左、右设备分别读取**；**L3 / R3（`primary2DAxisClick`）按左右设备分别读取**；
  - `VrKeyBindingProfile` 决定轮盘触发键来源（默认 L3/R3，可选 Y/B 或两者均可），并输出逻辑信号 `LeftRadialHeld / RightRadialHeld`；
  - **L3/R3 短按在松开帧触发**：按住时长 `< 0.22 s` 才发 `Left/RightStickClickDown`，长按完全让给轮盘，避免开轮盘时顺手触发快走锁定或返回上一处。
- 新增 `IPlayerInput` 属性：`LeftRadialHeld / RightRadialHeld`（轮盘触发键按住）；`LeftSecondaryHeld/RightSecondaryHeld` 仍保留原始 Y/B 状态；桌面实现恒 `false`；`ScriptedInputProvider` 提供 `HoldLeftRadial` / `HoldRightRadial`，保留 `HoldLeftSecondary` / `HoldRightSecondary` 兼容旧脚本。
- **R64 长按 Y 语音助手（XR 漫游全局）**：`RuntimeAiManager.HandleXrYVoiceShortcut()` 监听 `IPlayerInput.LeftSecondaryHeld`，按住左手 Y 达 `VrKeyBindingProfile.AiVoiceHoldSeconds`（0.22 秒，与短按阈值一致）后调用 `BeginPushToTalk()` 自动打开 AI 世界面板并开始录音，松开 Y 调用 `EndPushToTalk()` 自动识别发送；短按 Y 仍走 `BackDown`（返回/双击回正），长按松开不会触发返回。若左轮盘在键位设置中被改为占用 Y，则 Y 长按归轮盘、语音助手让位，键位设置页与教程会提示；快捷面板第 1 项和 AI 面板内仍保留「按住扳机说话」兼容入口。
- **键位设置页（R57，R58 扩为 5 项）**：`VrKeyBindingProfile` 把 5 项设置保存到 `PlayerPrefs`（`nb9.vr.bind.*`）：左/右轮盘触发、快捷面板键、回正/返回短按键、视角回正方式（双击防误触 / 单击旧版）；`VrUtilityPanel` 第 10 项「键位设置」可逐行修改，第 11 项「键位教程」为 6 页动态教程。

## 2. 现有 PICO 键位映射（完整）

| 物理键 | 输入事件 | 漫游（无面板） | 信息卡 / 放大观察 | 场景导览菜单 `≡` | 左右转盘打开时 |
| --- | --- | --- | --- | --- | --- |
| 左摇杆 | `Move` | 移动（方向跟随头部水平朝向） | 上下推：缩放；左右不控 | 上下选择导览点 | **左轮盘：推方向选择扇区** |
| 右摇杆 | `Look` | 左右 30° 分段转向（阈值 0.65 / 回中 0.30） | 左右水平旋转 / 上下俯仰（±90°） | — | **右轮盘：推方向选择扇区** |
| 扳机 Trigger（任一） | `InteractDown` | 对准展品开门/看展；对准门开关门 | 再按进入观察 / 观察中返回 | 确认传送 | 确认当前扇区（等同松开触发键） |
| `A / X` | `JumpDown` / `LeftPrimaryDown` | 右手 A 跳跃；左手 X 打开快捷功能面板 | 进入观察 / 观察复位 / 自动旋转暂停 | 确认传送 | — |
| **左摇杆按下 L3** | `LeftStickClickDown` 短按 / `LeftRadialHeld` 长按 | **短按（松开时 `<0.22s`）：快走锁定开/关**；**长按 ≥0.22s：打开左侧「场景导航轮盘」**（默认；可在键位设置改为左手 Y） | 短按：快速缩放 1.4× / 1.0×；长按不触发观察操作 | 短按：定位当前最近热点 | **左轮盘：松开 L3 / 扳机确认** |
| **右摇杆按下 R3** | `RightStickClickDown` 短按 / `RightRadialHeld` 长按 | **短按（松开时 `<0.22s`）：返回上一传送点**；**长按 ≥0.22s：打开右侧「展品工具轮盘」**（默认；可在键位设置改为右手 B） | 短按：自动旋转开/关；拆解中播放/暂停 | — | **右轮盘：松开 R3 / 扳机确认** |
| **左手 `Y`** | `BackDown` 短按 / `LeftRadialHeld`（可选） / 长按 AI 语音 | **短按（`<0.22s`）：双击（0.35s 内）视角回正；单击提示再按一次 / 返回**；**长按 ≥0.22s：全局触发 DeepSeek 语音助手（按住说话，松开自动识别发送）**；左轮盘若改为占用 Y 则长按归轮盘 | 短按：关闭信息卡 / 返回；长按：AI 语音提问 | 短按关闭菜单；不可用（菜单打开时屏蔽语音助手） | 仅当键位设置启用 Y 触发时参与左轮盘，此时不触发语音助手 |
| **右手 `B`** | `BackDown` 短按 / `RightRadialHeld`（可选） | **双击（0.35s 内）：视角回正；单击：提示再按一次 / 返回**（键位设置可切回单击回正）；长按默认不触发轮盘（键位设置改为 B 或「均可」时长按开右轮盘） | 短按：关闭信息卡 / 返回 | 短按关闭菜单 | 仅当键位设置启用 B 触发时参与右轮盘 |
| 菜单键 `≡` | `MenuDown` | 打开「暂停 / 场景导览菜单」 | 重播语音 | 关闭菜单 | 取消并关闭轮盘 |
| 左摇杆按下 L3 | `LeftStickClickDown` | 快走锁定开/关（短按） | 快放缩放 1.4× / 1.0×（短按） | 定位当前最近热点（短按） | — |
| 右摇杆按下 R3 | `RightStickClickDown` | 返回上一传送点（短按） | 自动旋转开/关（短按） | — | — |
| 握持 Grip（按住） | `RunHeld` | 按住快走加速 | 精细旋转/缩放（×0.35） | — | — |

> 说明：`XrInputProvider` 继续以 `secondaryButton` 读取 Y/B，以 `primary2DAxisClick` 读取 L3/R3；PICO Neo3 上 Y/B 通常上报 `secondaryButton`、摇杆按下上报 `primary2DAxisClick`（需真机人工确认）。R57 起 L3/R3 短按在**松开帧**产生 `Left/RightStickClickDown`，长按（≥0.22 s）不再触发短按动作；R58 将长按阈值由 0.28 s 收紧到 0.22 s。若真机固件把按键上报为其它 `InputFeatureUsage`，在 `XrInputProvider` 中调整对应 usage（不改默认行为）。

## 3. 左右转盘轮盘（新）

实现：`UnityVR/Assets/Scripts/UI/VrRadialMenu.cs`（`[DefaultExecutionOrder(-35)]`，由 `VrSceneMenu.Awake()` 自动挂载到 `_VR_Player`）。

- **手势（R58 默认）**：仅在 XR 模式下启用。默认**按住左摇杆按下 L3 / 右摇杆按下 R3** 达到 `openHoldSeconds = 0.22 s` 打开对应轮盘；推对应摇杆（进入选择死区 `0.35`）进入 8 扇区选择并高亮；推出去后**回中到 `≤0.18` 且保持 0.18 s** 会清空选区（主动回中取消），避免松开触发键瞬间抬拇指误取消；**松开触发键**确认选中扇区，或按 **扳机** 确认；没推摇杆直接松开 = 取消（toast「已取消 · 未选择」）；按 **B / Y 短按**或菜单 `≡` 取消（取消后到触发键松开前不会马上重弹）。键位设置可把触发改为左手 Y / 右手 B 长按或「摇杆 + 副按键均可」。
- **屏蔽条件**：AI 阻塞中、`VrSceneMenu.IsOpen`、信息卡已显示、放大观察中、实时拆解进行中、自由换展面板打开时不会弹出；轮盘打开期间 `VrSceneMenu.BlocksInteraction / BlocksPlayerMovement` 纳入 `VrRadialMenu.IsOpen`，冻结移动、展品拾取、门禁与场景菜单（`VrSceneMenu.Update` 直接 return），避免误触。
- **视觉**：世界空间 Canvas（640×640，`uiScale=0.001`，相机前 `localOffset=(0,-0.02,1.05)`，`sortingOrder=85`，挂在主相机下跟随视线）；运行时生成 256×256 环形 8 扇区透明贴图 + 高亮扇区贴图、128×128 中心圆与深色半透明背板（保证亮砖墙/室外背景上文字可读）；复用 `NB9/OverlayUI` 着色器（贴图 alpha × 顶点色）；左轮盘青色 accent，右轮盘琥珀色 accent；中心显示徽标与当前选区名，顶部标题、底部操作提示、8 个扇区标签。
- **扇区方向**：以摇杆 `(x,y)` 的 `atan2(x,y)` 角度对应扇区索引 `round(angle/45°) % 8`：上=0，右上=1，右=2，右下=3，下=4，左下=5，左=6，左上=7。

### 3.1 左侧轮盘（默认长按 L3）→「场景导航轮盘」（青色）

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

### 3.2 右侧轮盘（默认长按 R3）→「展品工具轮盘」（琥珀色）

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

- **短按 L3/R3 与长按轮盘**：默认轮盘由摇杆按下长按触发，`XrInputProvider` 对 L3/R3 采用「短按松开帧发 `Left/RightStickClickDown`，长按（≥0.22 s）抑制短按」；原有「L3 快走锁定 / 快速缩放 / 菜单定位 / 拆解标注、R3 返回上一处 / 自动旋转 / 拆解播放暂停」全部保留。若键位设置把轮盘改为 Y/B，则 L3/R3 恢复按下边沿触发短按。
- **短按 Y/B**：始终只在松开时 `<0.22 s` 产生 `BackDown`；当左轮盘启用 Y 触发时，长按 Y 不产生 `BackDown`；右手 B 同理。若键位设置把快捷面板改为左手 Y，则 Y 短按改开/关面板，`BackDown` 自动不再吃 Y（回正/返回让给右手 B）。
- **长按 Y 语音助手（R64）**：默认左轮盘使用 L3，因此左手 Y 长按 ≥0.22s 由 `RuntimeAiManager` 接管：自动打开 AI 世界面板并开始录音，松开 Y 结束并发送，不触发 `BackDown`；短按 Y 仍保持返回/双击回正。场景菜单、左右轮盘、快捷功能面板、放大观察、结构拆解、自由换展或 AI 面板打开期间不会抢占；若左轮盘被设置为「左手 Y 长按」或「L3 / 左手 Y 均可」，则 Y 长按优先给轮盘，AI 语音需改用面板内按住扳机。
- **视角回正防误触（R58）**：漫游无界面时默认需在 **0.35 s 内双击 B / Y** 才回正，第一次点击只 toast「再按一次 B / Y 视角回正」；可在键位设置第 5 行切回「单击（旧版）」立即回正。信息卡/面板/场景菜单中的单击返回逻辑不受影响；打开界面或执行菜单动作会清零双击计时。
- **长按打开期间**：`VrSceneMenu.Update` 直接 return，不抢 `MenuDown/BackDown`；`FirstPersonController` 移动、`ExhibitInteractor` 拾取、`DoorInteractor` 开关门均被 `BlocksInteraction/BlocksPlayerMovement` 冻结；松开确认后下一帧恢复。
- **测试 API**：`VrRadialMenu.OpenLeft/OpenRight/SelectSector(i)/ConfirmSelection/ExecuteLeft(i)/ExecuteRight(i)`，`IsOpen/ActiveSide/SelectedIndex/HasSelection/IsVisible/IsBuilt`；`ScriptedInputProvider.HoldLeftRadial/HoldRightRadial`（并保留 `HoldLeftSecondary/HoldRightSecondary` 兼容旧脚本）与 `ClearSecondaryEdges`，便于 Play 无头自动化回归。

### 3.4 键位设置页与键位教程页（R57）

快捷功能面板扩为 **11 项**：原 9 项功能前 9 项不变，新增第 10 项「键位设置」与第 11 项「键位教程」（行高压缩到 44 px / 步进 48 px，仍保留完整 1080×720 面板）。

**键位设置页（第 10 项）**：`VrKeyBindingProfile` 持久化到 `PlayerPrefs`（键前缀 `nb9.vr.bind.`），修改立即生效。

| 行 | 可调键位 | 可选方案 | 默认 |
| --- | --- | --- | --- |
| 0 | 左侧轮盘触发 | 左摇杆按下 L3 长按 / 左手 Y 长按 / L3 与左手 Y 均可 | 左摇杆按下 L3 长按 |
| 1 | 右侧轮盘触发 | 右摇杆按下 R3 长按 / 右手 B 长按 / R3 与右手 B 均可 | 右摇杆按下 R3 长按 |
| 2 | 快捷功能面板 | 左手 X / 左手 Y | 左手 X |
| 3 | 视角回正 / 返回短按 | B / Y 短按 / 仅右手 B / 仅左手 Y | B / Y 短按 |
| 4 | 视角回正方式 | 双击（防误触）/ 单击（旧版） | 双击（防误触） |\n| 5 | 恢复默认键位 | 扳机执行，恢复 5 项默认 | — |

- 面板内：左摇杆上下切换功能项；进入第 10 项后**右摇杆 ↑↓ 选择键位行、←→ 切换方案、扳机恢复当前行默认**；第 6 行扳机恢复全部默认。
- 方案循环自动跳过冲突：左手 Y 划给快捷功能面板时，回正/返回自动改为仅右手 B；再按 ←→ 回正行会提示冲突而不是覆盖。
- 持久化：`Reload()` 可重新从 `PlayerPrefs` 读取（旧配置没有 `recenter` key 时默认双击回正）；Play 启动 `SubsystemRegistration` 时清缓存重新读取；旧版本没有这些 key 时全部取默认（即摇杆长按 L3/R3 开轮盘）。

**键位教程页（第 11 项）**：6 页（30 秒上手 / 漫游与导航 / 左右轮盘 / 展品与观察 / 快捷功能面板 / 组合与排障），右摇杆 ←→ 或 ↑↓ 翻页、扳机下一页；每页动态读取 `VrKeyBindingProfile` 显示当前生效键位，避免改键后教程与操作不一致。

## 4. 验证记录（2026-12-31，Unity Play + ScriptedInputProvider 模拟 XR）

- Roslyn 全量 csc（`%TEMP%\nb9_csc_check\check_r52.rsp`，273 文件 + 3 Editor）exit 0；Unity Refresh 0 error；进入 Play：`halls=11 ext=71 rad=True`，新脚本自动挂载成功。
- 左轮盘：`HoldLeftSecondary(true)` 0.6s → `IsOpen=True side=1 IsVisible=True IsBuilt=True`；`SetMove(-1,0)` → `SelectedIndex=6 HasSelection=True`；松开 → 轮盘关闭、角色传送至特别展区 A 区背景前、yaw=0，toast 正常；截图 `docs/images/vr-radial-r52-left.png`。
- 右轮盘：`HoldRightSecondary(true)` 0.6s → `IsOpen=True side=2`；`look=(-0.7,0.7)` → `SelectedIndex=7`（视角回正）；松开后轮盘关闭、视角按 `RecenterView` 调整；取消路径（未推摇杆松开）`open=False` 且位置不变；截图 `docs/images/vr-radial-r52-right.png`（亮砖墙+特别展区 A 标牌前文字仍清晰）。
- Console 0 error；退出 Play 未保存场景，`SampleScene.unity` 无改动。

## 5. 后续 VR 交互规划（建议按优先级）

1. **PICO Neo3 真机实测（人工）**：确认 L3/R3（`primary2DAxisClick`）左右分别上报且长按 0.22s 不误触短按动作、双击 B/Y 回正手感；Y/B 是否左右手分别上报 `secondaryButton`；`menuButton` 是否被系统占用；短按松开触发后无延迟感；轮盘在真实 6DoF 视线下的角度/大小/文字清晰度；键位设置页第 10/11 项字号在头显里是否清晰；舒适度与帧率（72Hz、Multiview、FFR）。
2. **手柄射线指针（6DoF）**：当前拾取仍用主相机视线准星；后续接 `XRController` 的 `isTracked/devicePosition/deviceRotation`，左右手各发一条细射线，扳机点击世界空间按钮（轮盘也可改为直接指向扇区，长按仍保留）。
3. **语音快捷入口**：映射手柄麦克风键或「按住 Grip + A」录音，复用桌面 AI 语音/命令词（导览/换展/动态厅/讲解），回答以世界空间字幕条+可选 TTS 呈现；离线命令词与 Mock 保持回退。
4. **轮盘可配置化**：把 8 扇区做成可序列化配置（图标/中文标签/动作 ID/是否启用），支持左利手互换、简化模式（4 扇区）与设置面板里重排；未来支持左手轮盘切换「场景导航 / 讲解模式 / 设置」分页。
5. **手势/手部追踪（PICO 手部）**：手掌朝上捏合弹出微型轮盘、食指捏合确认；无手柄时保留头部视线+手势作为兜底。
6. **触觉反馈**：轮盘打开/切换扇区/确认/取消时发 `SendHapticImpulse` 短脉冲（手柄支持时），减少视觉依赖并提示边界。
7. **无障碍与舒适**：分段转向阈值、轮盘停留角度、字号/对比度、单手模式；避免轮盘遮挡主要视野（可把中心略低于视线并允许设置距离）；长时间使用提供「最小化轮盘」选项。
8. **测试与回归**：保留 `ScriptedInputProvider` 回归脚本与 Play 自动截图；真机验证项列入每轮收尾人工清单，不阻塞编辑态开发。

## 6. 电脑端 → 头显端迁移核对与手柄适配（2026-12-31）

### 6.1 本轮新增 / 改动

- **左手 X → 快捷功能面板（`VrUtilityPanel.cs`）**：把桌面端只能靠键盘快捷键打开的功能搬进世界空间面板（左手 X 开/关，左摇杆上下选择，扳机执行，右摇杆 ←→ 切换选项，B/Y 关闭；面板打开时冻结漫游/拾取/门禁）。原 9 项：AI 语音助手、背景音乐、空间声景、情绪氛围、建筑特色、观展搭子、问答闯关、数字印章、系统设置；**R57 新增第 10 项键位设置、第 11 项键位教程**；**R65 新增第 12 项「自由换展」、第 13 项「印章清单」**，共 13 项（左列行高压缩到 38px/步进 40px，仍不压底部提示）。全部直接调用现有桌面组件公开 API，不改桌面 UI 与快捷键。
- **R57 键位与轮盘**：`VrKeyBindingProfile.cs` 管理可调键位与 PlayerPrefs 持久化；`VrRadialMenu` 改用 `LeftRadialHeld/RightRadialHeld`（默认长按 L3/R3）；`XrInputProvider` 对 L3/R3 短按改为松开帧触发并抑制长按；`VrUtilityPanel` 增加键位设置/教程两页。
- **输入拆分**：`IPlayerInput` 增加 `InteractHeld`（按住扳机）、`LeftPrimaryDown`（左手 X）、`RightPrimaryDown`（右手 A）。`XrInputProvider` 把原先合并的 A/X 拆开：A = 跳跃/确认（`JumpDown`），X = 快捷功能面板；单手柄时主按键仍归 A。桌面 `DesktopInputProvider` 的 `Left/RightPrimaryDown` 恒为 false、`InteractHeld` = E/F 按住，行为不变。
- **AI 助手头显闭环**：R64 起漫游中**长按左手 Y**（≥0.22s，松开自动识别发送）可直接唤起 DeepSeek 语音助手；快捷面板选中「AI 语音助手」后也可按住扳机 = `BeginPushToTalk`，松开 = `EndPushToTalk`；AI 世界面板打开期间 A = `ConfirmPending(true)`、B = 取消待确认或关闭面板；`AiUiPresenter` 世界面板标题/提示改为「长按 Y 说话 · A 确认 · B 关闭」。
- **震动反馈（`XrHaptics.cs`）**：分段转向、轮盘打开/切扇区/确认、场景菜单选择/传送、对准展品、选中展品、功能面板选择/执行均发短脉冲（0.07~0.32，15~60 ms），桌面无效自动跳过。
- **冲突修复**：信息卡内可拆解展品的 R3 原本同时触发「结构拆解」与「语音播放/暂停」，现 R3 只归拆解、语音走右手轮盘或观察；拆解中的「2026 专属 / 旧版」切换由桌面 V 键映射到菜单键 ≡。
- **R65 PICO 自由换展 / 印章完整清单**：`ExhibitSwapController` 新增仅 XR 面板使用的公开 API（`PrepareForVrPanel / VrPresetCount / GetPresetIdAt / ApplyPresetById / VrCatalogCount / GetCatalogNameAt / VrCycleTarget / VrApplyCatalogAt / VrRestoreTarget / VrStatusText` 等），`VrUtilityPanel` 新增第 12 项「自由换展」与第 13 项「印章清单」。自由换展 `IsOpen` 保持 false，不触发桌面 OnGUI；整批预设直接调 `ApplyPresetById`，单件模型按目录索引直接调 `StartSwap`；印章清单用 `StampServicePanel.Stamps` 按 7 枚/页渲染 5 页，右摇杆 ←→ 翻页，扳机刷新。
- **性能**：`VrPerformance` 新增自适应视口缩放（1.5 s 窗口，平均帧时间 > 16.5 ms 每次降 0.05 至 0.70，< 13.2 ms 连续两窗才升回 0.85，启动 4 s 内不统计）；`ScreenManager` 复用候选 List/HashSet 消除每 0.5 s 的 GC，头显端视频并发上限收紧为 1 路。

### 6.2 迁移核对表

| 电脑端能力 | 头显端状态 | 头显操作 / 说明 |
| --- | --- | --- |
| WASD 移动 / Shift 快走 / 空格跳跃 | 已迁移 | 左摇杆（随头部朝向）、握持键或 L3 锁定快走、右手 A |
| 鼠标转视角 | 已迁移 | 6DoF 头部追踪 + 右摇杆 30° 分段转向（带震动） |
| E/F 交互、开门、打开信息卡 | 已迁移 | 扳机 |
| 数字键 1-9 切换场景热点 | 已迁移 | 菜单键 ≡ 打开场景导览菜单，左摇杆选择、扳机/A 确认；左摇杆按下 L3 长按轮盘也有热点 |
| 信息卡 / Esc 关闭 | 已迁移 | 世界空间信息卡，B/Y 关闭 |
| 放大观察（拖动/滚轮/R/Home/F1） | 已迁移（F1 除外） | 右摇杆旋转、左摇杆缩放、握持精细、L3 快速缩放、R3 自动旋转、A 复位、扳机/B 返回；F1 键位帮助由常驻提示条替代 |
| 拆解动画（空格/R/L/V/拖动/滚轮/Esc） | 已迁移 | R3 播放暂停、A 复位、L3 标注、右摇杆左右拖动进度、≡ 切换 2026/旧版、B 返回 |
| 语音导览（P/R/M） | 已迁移 | 信息卡/轮盘播放暂停、≡ 重播、轮盘「停止语音」与「语音导览」 |
| 右手轮盘换下一件/恢复原展品（F4 部分） | 已迁移 | 右摇杆按下 R3 长按（≥0.22s）轮盘 |
| 背景音乐 T / 空格 / ←→ | 已迁移 | 快捷功能面板-背景音乐：扳机播放暂停、右摇杆 ←→ 切歌 |
| 声景 I 面板 | 已迁移（子集） | 功能面板：扳机开关、右摇杆 ←→ 切套；音量滑杆/重置未单独映射 |
| 氛围 O 面板 | 已迁移 | 功能面板：扳机/右摇杆 → 下一个模式、← 上一个（7 种） |
| 建筑特色 U 面板 | 已迁移（子集） | 功能面板：扳机展开/收起、右摇杆 ←→ 切换 4 个特色；分层步进未单独映射 |
| 观展搭子 G 面板 | 已迁移（子集） | 功能面板：扳机换一条建议并播报、右摇杆 ←→ 切风格 |
| 问答闯关 K 面板 | 已迁移 | 功能面板：扳机开始/提交/下一题，右摇杆 ←→ 选项 A–D，显示题干/答案/解析/最佳成绩 |
| 数字印章 J 面板 | 已迁移（R65 补齐清单） | 第 8 项：扳机为注视展品盖章（无目标刷新列表）；**第 13 项「印章清单」：完整 32 枚，右摇杆 ←→ 翻 5 页（7 枚/页），✓/○ 标出已收/未收，扳机刷新**；服务/复盘/留言仍只读桌面完整页，留言编辑需键盘未迁移 |
| 设置 F3 面板 | 已迁移（子集） | 功能面板-系统设置：12 项开关可切换；恢复默认未映射 |
| AI 助手 F2 / F5 / V | 已迁移（语音路径） | 漫游中长按左手 Y 说话、松开发送；快捷面板第 1 项 / AI 面板内按住扳机说话；A 确认、B 取消/关闭；世界面板只读显示对话；文本输入与截图提问需键盘/桌面，未迁移 |
| 小地图 M / 导览图 | 未迁移 | 屏幕空间 HUD 不适配立体渲染且头显内贴脸遮挡视野；导航由场景菜单、轮盘与展厅标识承担 |
| F11 全屏 / H 隐藏界面 / Tab 鼠标锁定 | 不适用 | 头显本身全屏、无鼠标指针；世界空间界面按状态自动显隐 |
| 电脑端文字输入（AI 文本框、印章留言） | 未迁移 | 头显无实体键盘，未接入 PICO 系统软键盘；影响：只能语音/选项操作 |
| 换展 F4 面板（换展列表/预设） | 已迁移（R65 完整） | 第 12 项「自由换展」：右摇杆 ←→ 切「整批预设 / 单件模型」页签；整批预设 14 套逐一列出，↑↓ 选行、扳机执行；单件模型含主展 32 件 + 特别展目录（数量以面板实时显示为准），含「切换目标展台」「恢复目标展台原展品」两行 + 滚动窗口，↑↓ 选行、扳机执行；不打开桌面 OnGUI |

## 4. R67 落地说明（当前生效：R62 方案已写入 Unity）

- **输入层**：`XrInputProvider` 默认 `LeftRadialHeld/RightRadialHeld = Grip 按住`，L3/R3 恢复为按下即触发的短按（L3 冲刺开关、R3 返回上一处）；仅当键位设置改回摇杆长按模式时，才在松开帧过滤长按。新增 `IPlayerInput.RecenterDown`（左手 Y 短按回正，桌面恒 false）；`BackDown` 默认只由右手 B 产生，Y 不再默认返回。
- **移动与转向**：`FirstPersonController` 在 XR 下 `run = xrSprintLatched`（L3 短按切换），不再用 Grip 加速；右摇杆横向改为连续角速度模型（死区 `xrTurnDeadzone=0.15`、最小 18°/s、最大 110°/s、平滑系数 12），键位设置 `TurnSnap30` 可回退 30° 分段。
- **回正 / 返回**：`VrSceneMenu` 漫游无界面时 `RecenterDown` 直接回正；`BackDown` 在回正方式为 B 双击时执行双击回正，否则作为统一返回键调用 `hud.ReturnToPrevious()`。信息卡/观察/拆解/面板/菜单/轮盘仍只由右手 B 关闭或取消。
- **键位配置**：`VrKeyBindingProfile` 使用 `nb9.vr.bind.v2.*` 新键空间（旧 R58/R64 配置不沿用），6 项可调：左侧轮盘（左 Grip 按住 / L3 长按 / 左手 Y 长按）、右侧轮盘（右 Grip 按住 / R3 长按 / 右手 B 长按）、快捷功能面板（左手 X / 左手 Y）、返回键（仅右手 B / B 或 Y 兼容旧版）、视角回正（Y 短按 / B 双击 / 两者 / 关闭）、右摇杆转向（连续 / 30° 分段）。快捷面板改用左手 Y 时回正自动改 B 双击、返回自动只留 B。
- **文案同步**：`VrUtilityPanel` 键位设置页与 6 页教程全部改为 R62/R67 口径；`vr-controller-layout.html` 标记 R67 已落地；`vr-headset-manual.md` 顶部加 R67 修订说明。
- **未验证**：PICO 真机 Grip 是否上报 `CommonUsages.gripButton`、连续转向手感与晕动、Y 短按与长按 0.22s 分界、APK 重打包；本轮只做 Roslyn 编译与静态路径核对。
