# 展品放大观察（「取出」模式，T8）

> 对应计划：`docs/后续制作计划.md` T8「单独放大观察（展品"取出"模式）」
> 依赖：T7 的 `ExhibitInfoPanel`（信息面板 / 放大观察按钮）、`ExhibitInteractor`（选中事件与面板的交互键处理）

## 1. 交互流程

1. **入口**：选中展品、信息面板打开时——再按一次交互键（`E` / `F` / 手柄扳机）或点击面板底部的琥珀色「放大观察」按钮 → 进入取出模式。
2. **进入（约 0.42 s，SmoothStep）**：
   - 关闭信息面板、暂停该展品转台、禁用 `ExhibitInteractor`（停拾取与高亮）和 `FirstPersonController`（锁住视角）；
   - 把展品的 `Model` 节点（含 glTFast 场景子物体）用世界位姿插值平滑移到相机视线正前方：距离按相机 FOV 和模型包围盒自适应（让包围盒约占画面 2/3，`fitMargin=1.5`，夹在 0.28–1.2 m，青瓷堆塑罐实测约 0.59 m）；
   - 包围盒半径（`extents.magnitude`）超过 `maxObserveRadius=0.32 m` 的大件（如万工轿）会等比缩小到该半径再观察（青瓷堆塑罐、竹笔筒等 0.1–0.45 m 的展品不缩放）；
   - 全屏叠加半透明黑遮罩 `dimAlpha=0.76`，背景变暗。
3. **观察中**：
   - 旋转：鼠标左键拖动（横向 `Mouse X`）或 `A / D`（`IPlayerInput.Move.x`，XR 下即摇杆 X），绕世界 Y 轴旋转；速度字段 `dragSensitivity=3.2`、`keyRotateSpeed=110°/s`；
   - 缩放：滚轮（`wheelZoomStep=0.08`）或 `W / S`（`zoomSpeed=0.7`），范围 `zoom 0.6–1.55` 倍观察距离；
   - 顶部居中标题「放大观察 · 展品名」，右上角「返回」按钮，底部提示「拖动 / A·D 旋转 · 滚轮 / W·S 缩放 · E / 扳机 / Esc 返回」。
4. **返回（约 0.35 s）**：`E / F / 扳机`、`B` 键（桌面 B 或 XR 副按键）、`Esc`、或点「返回」按钮 → 平滑回到原世界位姿与原缩放，精确恢复保存的 position / rotation / localScale，恢复转台旋转、重新启用拾取（并触发一次 `Scan()`）与第一人称控制。返回后信息面板保持收起，对准展品会重新出现提示条。

## 2. 文件与改动

| 文件 | 说明 |
| --- | --- |
| `UnityVR/Assets/Scripts/Exhibits/ExhibitInspectController.cs`（新增） | 取出模式状态机（Idle / Entering / Inspecting / Exiting）、观察位计算、旋转缩放输入、背景遮罩与提示 OnGUI；公开 `Begin(ExhibitInfo)` / `End()` / `IsInspecting` / `CurrentInfo` / `StateName` |
| `UnityVR/Assets/Scripts/Exhibits/ExhibitInfoPanel.cs` | 卡片底部新增琥珀色「放大观察」按钮；`ExhibitUIAutoSetup` 同时自动挂载并接线 `ExhibitInspectController` |
| `UnityVR/Assets/Scripts/Exhibits/ExhibitInteractor.cs` | 面板打开时再按交互键 → 调 `inspect.Begin(panel.CurrentInfo)` 进入取出模式（无控制器时仍为关闭面板） |

可调参数（`ExhibitInspectController` Inspector）：`enterDuration=0.42`、`exitDuration=0.35`、`maxObserveRadius=0.32`、`minDistance=0.28`、`maxDistance=1.2`、`fitMargin=1.5`、`dimAlpha=0.76`、`dragSensitivity=3.2`、`keyRotateSpeed=110`、`zoomSpeed=0.7`、`wheelZoomStep=0.08`、`minZoom=0.6`、`maxZoom=1.55`。

## 3. 联调验证（2026-12-16，Unity 2022.3.62f3c1 编辑器 Play，缓存 v3）

| 步骤 | 观测 |
| --- | --- |
| 进入 Play | `[Exhibit] 总结：成功=19 失败=0 version=3 source=cache`；`[Exhibit] 自动挂载 ExhibitInteractor + ExhibitInfoPanel + ExhibitInspectController（场景 SampleScene）` |
| `interactor.Select(jar)` → `inspect.Begin(jar)` | `panelShown=True` → Begin 后 `state=Entering`、`panelShown=False`、`interactorEnabled=False`；1 s 后 `state=Inspecting`、`info=celadon_stack_jar` |
| 截图 | `docs/images/exhibit-inspect-mode.png`：青瓷堆塑罐居中放大（~0.59 m 观察位），背景压暗，标题/底部提示/右上角返回按钮正常，底部导航条未被遮挡 |
| `inspect.End()` → 0.9 s 后检查 | `state=Idle`；`modelLocal=(0, 0.85, 0)`、`modelWorld=(0, 0.85, -8)`、`localScale=(1,1,1)`（与进入前逐位一致）；`turntableRunning=True`、`interactorEnabled=True`、`firstPersonEnabled=True`、`parent=Exhibit_celadon_stack_jar` |
| Console | 0 条 error；日志含 `[Exhibit] 进入放大观察 celadon_stack_jar … dist=0.59m fitScale=1.00`、`[Exhibit] 退出放大观察 celadon_stack_jar` |

## 4. 已知限制 / 后续

- **VR 头显 UI**：放大观察的标题 / 提示 / 返回按钮同样是 OnGUI，头显里不显示（和 `PanoramaHUD` / `ExhibitInfoPanel` 一致）；真机阶段统一迁移到 world-space UI。XR 下的旋转已通过 `IPlayerInput.Move` 接好，返回支持扳机与 XR 副按键（`JumpDown`）。
- **旋转轴只有竖直轴**：按 T8 计划只做绕 Y 轴旋转 + 缩放；若想看底部（竹根杯底、银殿背面等）需要后续加俯仰或 360° 全轴旋转。
- **大件缩放**：超过 `maxObserveRadius` 的展品是整体等比缩小观察（不改写清单里的 `scale`），返回时恢复原始 `localScale`；想保持 1:1 只看细节可把 `maxObserveRadius` 调大、`maxDistance` 调大。
- **转台 / 高亮**：进入时 `ExhibitInteractor` 被禁用 → 高亮随 `OnDisable` 清除；退出时 `Scan()` 会按当时朝向重新判定对准，若相机没对着展品则不会重新高亮。
- **底部提示位置**：放在 `h - 150*s`，避开底部导航条与顶部 HUD 两行提示（首版曾与二者重叠，已调）。
- 与 `PanoramaHUD` 的 1–9 数字键传送在桌面端取出模式下仍可用（会改变相机位置导致观察位偏移）；VR 端无数字键，暂不影响。后续可加“取出模式时屏蔽导航快捷键”。