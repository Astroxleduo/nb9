# UnityVR — NB9 沉浸式虚拟展厅客户端

Unity **2022.3.62f3c1** 工程，目标设备 **PICO Neo3**，桌面编辑器可用键鼠调试（默认走 `DesktopInputProvider`）。

## 版本与依赖

| 项 | 版本 / 位置 |
| --- | --- |
| Unity Editor | **2022.3.62f3c1**（`ProjectSettings/ProjectVersion.txt`） |
| 渲染管线 | Built-in Render Pipeline |
| glTF 运行时加载 | `com.unity.cloud.gltfast` **6.0.1**（`Packages/manifest.json` + `packages-lock.json`） |
| XR 交互 | XR Interaction Toolkit **2.0.0**、XR Management 4.2.0、XR Hands 1.1.0、Input System 1.4.4 |
| PICO | `com.unity.xr.picoxr` **2.5.3**（内嵌 `Packages/`）、`com.unity.pico.livepreview` 1.0.5 |
| 其它 | Timeline 1.7.1、TextMeshPro 3.0.6、Visual Scripting 1.9.7 等（详见 `Packages/manifest.json`） |
| 编辑器辅助 | `com.coplaydev.unity-mcp`（Git URL v10.3.0）——仅编辑器辅助，不参与 APK 构建 |

## 场景与启动顺序

`ProjectSettings/EditorBuildSettings.asset` 只启用一个场景：

1. **`Assets/Scenes/SampleScene.unity`**（index 0）：宁波博物馆室内展厅主场景（第一人称控制器、门禁交互、全景 HUD、展厅内的展品承载点等），展品系统与导视牌由脚本运行时自动挂载，**不需要手改场景文件**。

> 登录场景（`LoginScene` / `LoginScreen` / `AuthClient` / `MuseumLoginSetup`）已按要求整体移除，启动即进入展厅；登录与用户系统留到项目最后阶段再实现。

`baseUrl` 默认 `http://127.0.0.1:8000`（见 `ExhibitManager.cs`）；真机演示需改为电脑局域网 IP。

## 主要脚本结构

```text
Assets/Scripts/
├── Exhibits/                      # T6–T8：清单驱动展品系统（详见 docs/unity-exhibits.md）
│   ├── ExhibitModels.cs           # /exhibits 响应 DTO
│   ├── ExhibitCache.cs            # 清单与 glb 本地缓存、版本枚举、旧版回退、跨版本复用
│   ├── ExhibitManager.cs          # 运行时自动创建：拉清单→缓存/下载→glTFast 实例化→展台/倾斜铭牌/聚光灯/转发台/展线吊牌/导览牌
│   ├── ExhibitStyle.cs            # 展陈视觉规范：配色、字体（Resources/Fonts/NB9Sans 子集字体）、铭牌/吊牌通用绘制与文字量测
│   ├── ExhibitSignage.cs          # 五条展线定义、入口导览牌与展线吊牌生成
│   ├── Turntable.cs               # 展品自转（默认 0.8 rpm，仅靠近观察半径内转动）
│   ├── ExhibitInfo.cs             # 展签数据组件（含展品序号/总数、所属展线）
│   ├── ExhibitInteractor.cs       # 射线拾取 + 仅高亮模型 + 交互提示
│   ├── ExhibitInfoPanel.cs        # OnGUI 信息面板（序号/已看计数/放大观察按钮）+ 自动挂载
│   └── ExhibitInspectController.cs# 取出/放大观察模式（平滑移动、遮罩、旋转缩放、复位）
├── Player/                        # FirstPersonController、DesktopInputProvider、XrInputProvider、ScriptedInputProvider、PlayerInputRouter
├── Interaction/                   # IInteractable、DoorInteractor、DoorController
└── UI/                            # PanoramaHUD、PreviewHUD（OnGUI + 内置字体）
Assets/Resources/Fonts/NB9Sans.ttf # 按 content 清单与脚本内汉字裁剪的思源黑体子集（~0.39 MB，缺字回退系统字体）
Assets/Editor/                     # 场景搭建脚本：MuseumPreplaySetup / MuseumTourSetup / NbbwgImporter / GltfSpike 等
```

## 展品系统要点

- **运行时自动挂载**：`ExhibitManager`、`ExhibitUIAutoSetup` 等使用 `[RuntimeInitializeOnLoadMethod]`，仅在 `SampleScene` 且存在 `_VR_Player` 时生效；不修改场景序列化内容。
- **五条展线排版（version 6）**：19 件展品按文化脉络排成 5 列（x = -11 / -5.5 / 0 / 5.5 / 11，各 4 或 3 件），z = -47 / -41.5 / -36 / -30.5 四排；第 03 列第三排留空作横向通道。入口左侧立导览牌，各列前上方悬挂展线吊牌（01 越窑青瓷 · 02 唐五代越窑与长沙窑 · 03 河姆渡文化/万工轿 · 04 青铜器/南宋银器 · 05 明清竹刻）。
- **数据来源**：`GET /exhibits`（当前 version 6 / 换展后有效 version 递增）→ 按 `model_url` 从 `/assets/<id>/<id>.glb` 下载或复用缓存；`position/rotation/scale` 以清单为准，`ExhibitManager` 再对小件做最小展示尺寸兜底（`minDisplayExtent`，上限 `maxDisplayBoost`），按模型占地自动算展台半径。
- **展陈呈现**：深色圆柱展台 + 浅色台面边；展品前方 36° 倾斜双色铭牌（中文名 + `序号 · 年代 · 类别`，长名称自动分两行）；每件配一盏暖白聚光灯，但**同时只点亮离摄像机最近的 4 盏**（`maxActiveSpotlights = 4`，每 0.25 s 重算），控制 Neo3 的实时逐像素灯数量。
- **本地缓存**：`Application.persistentDataPath/cache/exhibits/v<version>/manifest.json` 与 `models/<id>/<id>.glb`，最多保留 1 个旧版本用于离线回退；换展（如 `focus` 预设）可直接复用其它版本缓存中的同 URL 模型。
- **交互**：桌面鼠标左键 / `E` / `F` 或 XR 扳机对准展品 → 仅展品模型高亮 + 信息面板（序号 / 已看计数）；面板「放大观察」或再次交互键进入取出模式（约 0.42 s 移到眼前观察位、背景遮罩 0.62、拖动/摇杆旋转、滚轮/`W/S` 缩放；`E`/扳机/`B`/`Esc` 返回），面板提示条上移避免遮住铭牌。
- **Neo3 适配**：铭牌/吊牌/导览牌全部为世界空间 `TextMesh`（头显内可见可读），聚光灯限 4 盏且不开实时阴影，展台/铭牌不投影、不带碰撞体，转发台只在 9 m 内转动。
- 详细说明、实测记录、踩坑与截图：[docs/unity-exhibits.md](../docs/unity-exhibits.md)。

## 联调方法

1. 启动后端：`cd backend && .venv\Scripts\python.exe -m uvicorn app.main:app --host 127.0.0.1 --port 8000`；
2. 用 Unity 2022.3.62f3c1 打开本目录，直接运行 `SampleScene`（启动即进厅，无需登录）；
3. Console 过滤 `[Exhibit]` 可看到清单版本、下载/缓存命中/跨版本复用、实例化数量及 `成功=19 失败=0` 总结，以及 `导视牌已生成：导览牌 1 块 + 展线吊牌 5 块`；
4. 编辑器内使用 `NB9` 菜单或 Unity MCP（`http://127.0.0.1:8080`，`Assets/Editor/McpBridgeAutoStart.cs` 自动起桥）进行自动化验证；glTF 单独验证可用 `NB9/glTF Spike/` 菜单。

## 当前限制

- PICO 真机打包与测试、性能优化/资产轻量化尚未在真机上验证；XR 输入代码已接 `IPlayerInput.Move` / 扳机等，仅桌面键鼠与脚本化输入验证过。
- `ExhibitInfoPanel` / 放大观察的提示与遮罩为 OnGUI（桌面/编辑器可见，VR 头显内不显示；头显内目前可读世界空间铭牌、展线吊牌、导览牌与高亮）。
- 可拆解动画（T12）正式形态为 **Unity 实时拆解**，尚未接入；12 块展板（`/panels`）文案已就绪，展板贴图与场景摆位（T15 剩余项）待做。
- 展厅场景的布局/光照/材质美化（T9）与后续模型精修（T18）见本地 `RSI/后续制作计划.md`。
- 清单 `subtitle` 等标注为「五条展线」的排版约定写在 `ExhibitSignage.Lanes`，若大幅调整展品列位需同步修改该映射；新增中文文案后需重跑字体子集脚本，否则缺字会回退系统字体。
