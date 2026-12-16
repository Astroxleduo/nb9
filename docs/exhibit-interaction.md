# 展品交互：射线拾取 + 信息面板（T7）

> 对应计划：`docs/后续制作计划.md` T7「射线拾取 + 展品信息面板」
> 依赖：T6 的 `ExhibitInfo`（展签数据）与 `MeshCollider`（每件展品已自动添加）

## 1. 功能概览

| 能力 | 实现 |
| --- | --- |
| 对准检测 | 每帧从主相机（或可选 XR 手柄 `rayOrigin`）发 `Physics.Raycast`，默认 8 m，命中后向上找 `ExhibitInfo`；射线未命中时按视线夹角 ≤ 8° 做兜底（需视线未被其他物体遮挡） |
| 高亮 | 对展品全部 `Renderer` 用 `MaterialPropertyBlock` 叠加：glTFast 材质写 `baseColorFactor` / `emissiveFactor`（`EnableKeyword("_EMISSION")`），Standard 材质写 `_Color` / `_EmissionColor`；移开后 `SetPropertyBlock(null)` 恢复，**不改共享材质** |
| 提示 | 对准时屏幕下方出现提示条：`按 E / 扳机 查看 · 展品名` |
| 选中 | 按 `E` / `F`（桌面）或手柄扳机（`PlayerInputRouter.Active.InteractDown`），鼠标锁定视角时左键也可；触发 `ExhibitInteractor.Selected` 事件并打开面板 |
| 信息面板 | 右侧 OnGUI 卡片（与 `PanoramaHUD` / `LoginScreen` 同一视觉语言：深色半透明底 + 细边框 + 琥珀色竖条 + 系统微软雅黑）：`EXHIBIT · 展品信息` / **名称** / `年代 · 类型` / **简介**（`description`，空则占位）/ 固定标注 `教学示意性复刻，非馆藏真品 · 按 Esc 关闭` / 右上角「关闭」按钮 |
| 收起 | 右上角「关闭」按钮、`Esc`、或再次按交互键；`Show()` 会暂停该展品的 `Turntable`，`Hide()` 恢复旋转 |
| 挂载 | `ExhibitUIAutoSetup`（`[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`）：仅 `SampleScene` 且存在 `_VR_Player` 时，把 `ExhibitInteractor` 挂到玩家根节点并新建 `_ExhibitUI`（`ExhibitInfoPanel`）；**不改场景文件**，`LoginScene` 不创建 |

## 2. 文件

| 文件 | 说明 |
| --- | --- |
| `UnityVR/Assets/Scripts/Exhibits/ExhibitInteractor.cs` | 射线拾取、视线角兜底、MPB 高亮、输入读取、`Select()`、`Selected` 事件（T8 放大观察直接订阅） |
| `UnityVR/Assets/Scripts/Exhibits/ExhibitInfoPanel.cs` | `ExhibitInfoPanel`（OnGUI 面板 + 提示条 + `Show()` / `Hide()` / `IsShown` / `CurrentInfo`）与 `ExhibitUIAutoSetup` 自动挂载 |

关键可调参数（`ExhibitInteractor`）：`distance=8`、`assistAngle=8°`、`highlightColor=#FFAD38`、`highlightIntensity=0.14`、`highlightTint=0.22`。

## 3. 联调验证（2026-12-16，Unity 2022.3.62f3c1 编辑器 Play）

1. 后端不启动、用缓存进入 Play：`[Exhibit] 总结：成功=19 失败=0 version=3 source=cache`，同时控制台出现
   `[Exhibit] 自动挂载 ExhibitInteractor + ExhibitInfoPanel（场景 SampleScene）`。
2. 通过 Unity MCP `execute_code` 把相机移到青瓷堆塑罐正前方 2.4 m 并调用 `interactor.Scan()`：
   - `interactor.Current = celadon_stack_jar`
   - `interactor.Prompt = 按 E / 扳机 查看 · 青瓷堆塑罐`
   - 展品出现琥珀色高亮（截图可见，原青瓷绿仍然保留）
3. `interactor.Select(interactor.Current)` → `panel.IsShown = true`、`panel.CurrentInfo = celadon_stack_jar`，屏幕右侧出现信息面板卡片（`docs/images/exhibit-info-panel.png`），该展品转台暂停。
4. `panel.Hide()` → `panel.IsShown = false`，`Turntable.running = true` 恢复自转。
5. 全程 Console 0 条 error。

## 4. 已知限制 / 后续

- **VR 头显里 OnGUI 不显示**：本面板与现有 `PanoramaHUD` / `PreviewHUD` 一样是桌面 OnGUI 方案，适合编辑器和桌面演示；真机 UI（world-space Canvas / 手柄面板）留到真机联调阶段统一迁移。
- **高亮的 `_EMISSION` 关键字**：编辑器与当前材质正常；打包 PICO 时若 `glTF/PbrMetallicRoughness` 的 `_EMISSION` 变体被剔除，高亮会退化成仅颜色 tint（仍可辨识），T13 打包时把它加入 Always Included Shaders 或在 T8 改用更稳定的描边方案。
- **与门交互共用 E 键**：`DoorInteractor` 只在 3.5 m 内对准门时响应；展厅展品离门较远，暂未发现冲突。如后续有展品靠近门口，可给 `ExhibitInteractor` 加「门被选中时不拾取」的优先级判断。
- 拾取依赖 `MeshCollider`（T6 已自动加，19 件总和约 39 万三角面，静态碰撞体开销可接受）；若真机性能吃紧，T10/T14 可改为每件一个简化包围盒 Collider。
- 选中事件 `ExhibitInteractor.Selected` 已预留，供 T8「单独放大观察」使用。