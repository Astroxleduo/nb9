# NB9 运行时 AI 助手设计（阶段 F-1 / T28，2026-12-19）

> 状态：**F-1 设计稿完成；仅文档/JSON 交付，不包含运行时代码、不接云 API、不接密钥、不改 Unity 场景/脚本、不新增模型/音频/LFS 资产。**
> 依据：`docs/planning/后续制作计划.md` §7.4（阶段 F/T28）、`docs/planning/重大决策待确认.md` M16、现有 Unity/后端实现只读盘点结果。
> 配套交付：`docs/schemas/runtime-ai-state.schema.json`、`docs/runtime-ai-tools.json`、`docs/design/runtime-ai-provider-comparison.md`。

## 1. 目标与非目标

### 1.1 目标（按优先级）

- **P0 必须实现（F-2/F-3）**
  1. **语音交互闭环**：用户按键/按钮触发 → 端侧 VAD/本地命令词兜底 → 云端流式 ASR → 云端 LLM → 端侧白名单工具执行 → TTS/字幕回复；支持流式显示、超时、失败提示和随时打断。
  2. **语音控制移动/转向**：`move_to / teleport_to / stop_move / turn`；只允许状态快照中的白名单目标与安全边界；优先瞬移/分段转向，VR 舒适优先；“停/停止/取消”必须立即生效。
  3. **场景状态读取**：Unity 端序列化精简状态快照（只读，遵循状态 Schema），包含玩家位姿、展品/导览/面板/检视/菜单/任务/环境/最近事件；不发送完整 Hierarchy。
  4. **可选虚拟相机截图问答**：用户明确触发时，用 Unity 虚拟 Camera/RenderTexture 截取当前视点（建议 512×512），按需送 VLM；不使用系统截图或 Passthrough 现实视觉。
  5. **白名单 Function Calling**：只允许 `docs/runtime-ai-tools.json` 的 16 个工具；Unity 侧独立校验参数 Schema、白名单、边界、权限和确认状态，执行后回传结果；禁止任意代码/任意 Unity 方法/删除资产。
- **P1 建议实现（F-4，P0 稳定后）**：AI 语音导览/任务陪练（锚点讲解、追问、下一步提示、纠错）；NPC/虚拟角色语音对话（读剧情变量与角色状态、TTS + 基础口型/表情）；语音便签与记录（场景锚点便签、转写摘要、任务清单）。
- **P2 可选（后续）**：多语言翻译/空间字幕；长期记忆与个性化路线；会议记录/思维导图/白板生成。

### 1.2 非目标与硬边界

- **只理解烧录/加载进 Unity 的虚拟展厅**：不接现实摄像头、不使用 PICO Passthrough 现实彩色视觉、不做现实世界识别。
- **不在 PICO 端运行本地大模型**：LLM/VLM 只走云端 API（或 F-1 设计的局域网代理网关）；PICO/Android 只做采集、VAD、本地命令词、状态序列化、虚拟相机截图、工具执行、TTS 播放与 UI。
- **本地增强命令**：除 16 个云端白名单工具外，`AiCommandMatcher` 还提供 `exhibit_swap` 本地 intent（「把当前展品换成银塔」「换模型 银塔」「换下一件」「恢复原展品」），由 `ExhibitSwapController` 在 100 件目录内解析并换展，不经过云端；云端不可用时同样可用。
- **开发期工具不是运行时依赖**：MCP for Unity（`RSI/tools/unity_mcp.py`，`127.0.0.1:8080`）仅辅助开发/测试，不打包、不出现在运行时调用链。
- **本轮不实现**：不新增/修改 `UnityVR/Assets/Scripts/` 代码，不改 `SampleScene.unity`，不改后端接口，不写网络客户端，不申请/写入任何供应商 API Key；F-2 先做离线 Mock。
- **事实边界不可改写**：31 件主展品中 5 件推测复原（`zodiac_dragon/snake/goat/rooster/dog`）必须保留「推测复原，非文物实测」；`celadon_chicken_ewer` 保留「盘口没有盖」「结构分区示意，并非实际装配」；扩展/特别展 69 件已补简版语音导览（面板/网页可手动播放，正文保留「教学示意 / 非文物实测」及许可说明），但 AI `play_guide` 工具仍只允许 31 件主展品，扩展返回 `EXHIBIT_NOT_MAIN`。AI 回复不得编造馆藏编号、未证实历史或把教学示意说成馆藏实测。

## 2. 现有工程只读盘点（F-2 可复用接口）

> 本轮只读检查，未改脚本/场景。当前 `SampleScene` 单场景、31 件主展品 + 69 件扩展/特别展（阶段 G 49 件使用本地 annex 模型；另有入口陈设，非展品）、12 块展板；运行时自动挂载为既有模式（`RuntimeInitializeOnLoadMethod` / `FindObjectOfType`），F-2 延续该模式可避免改场景 YAML。

| 能力 | 现有组件/接口（只读核对） | F-2 复用/注意 |
| --- | --- | --- |
| 输入路由 | `Museum.Preview.PlayerInputRouter`（`IsXrMode`、`SetMode`、`Instance`、`Active`）；`IPlayerInput`（Move/Look/InteractDown/JumpDown/BackDown/MenuDown/L3/R3/RunHeld） | 助手语音键/面板入口不要抢占现有触发键：XR `≡` 菜单、扳机、A/X、B/Y、摇杆、L3/R3、Grip 已有语义；F-2 用可配置按键 + UI 按钮并在 `VrSceneMenu.BlocksInteraction` 时阻断 |
| 玩家移动/视角 | `FirstPersonController`：`Teleport(Vector3)`、`SetLook(yaw,pitch)`、`Step(...)`、`RecenterView()`、`CurrentYaw/CurrentPitch/HomeYaw/HorizontalVelocity`、`Respawn/RecoverFromFall`；`safeSampleInterval/fallRecoverY/ledgeGuardDrop` | `move_to/teleport_to/turn/stop_move` 只经这些受控入口；不直接改 `PlayerCamera` 世界姿态；移动需保留跌落/边界保护 |
| 导览点 | `PanoramaHUD`：`HotspotCount/HotspotTitle/HotspotIsUpper/NearestHotspotIndex/TeleportTo(index)/ReturnToPrevious()`；`Hotspot` 含 `title/position/yaw/upperFloor` | `targets` 的 hotspot 可映射到这些热点；`upperFloor` 变化触发 `teleport_to` 确认；桌面/XR 都可用 |
| 场景菜单/模态 | `VrSceneMenu`：`IsOpen`、`BlocksInteraction`、`SelectedIndex`、`Open()`、`Close(restore=true)`、`SetSelection/ConfirmSelected` | `open_menu` 和状态快照 `ui.menu` 读这些字段；菜单/检视/面板打开时阻断移动与拾取 |
| 展品清单/批次 | `ExhibitManager`：`baseUrl`、`TotalCount/LoadedCount/FailedCount/BatchCount/LoadedBatchCount/BatchSummary/Status`、`IsRunning`、`StartLoad()`、`FetchPresetsJson`、`SwitchPreset`、`ClearExhibits`；`_ExhibitManager` 自动挂载 | 状态快照读取聚合状态即可；禁止 AI 直接触发全量重载/清空；`switch_scene` 当前仅限 `SampleScene` |
| 特别展/扩展 | `ExtendedExhibitManager`：`baseUrl`、`/exhibits/extended`、6 批扩展/陈设加载；扩展 `ExhibitInfo.isExtended=true` | `exhibits[].group` 区分 `main/extended`；扩展无语音导览（`audio_available=false`）；扩展位置/许可/署名可按需读取 |
| 展品信息/拾取 | `ExhibitInfo`（`exhibitId/displayName/description/era/category/isExtended/laneIndex/laneTitle/license/attribution`）；`ExhibitInteractor`（`Prompt`、`Selected` 事件、`Scan/Select`、`focus`） | 仅展示/高亮，不直接暴露任意对象；状态快照取已加载展品前 16 条（按距离/交互相关） |
| 信息面板 | `ExhibitInfoPanel`：`IsShown`、`static AnyShown`、`Show(ExhibitInfo)`、`Hide(keepAudio=false)`；已有桌面 IMGUI 与 XR 世界空间转发 | `set_ui(info_panel)`、`play_guide` 复用 `Show/Hide` 与 `audioGuide` 生命周期；面板关闭/切展品按既有规则释放或保留音频 |
| 放大观察 | `ExhibitInspectController`：`IsInspecting`、`StateName`、`Begin(info)`、`End()`、`ResetView()`、`AddRotation`、`InspectAutoRotate`、`InspectYaw/Pitch/Zoom`；`audioGuide` 联动 | 状态快照记录 `ui.inspect`；`trigger_animation` 只复用 `ResetView`/自动旋转切换；观察退出需释放语音导览 |
| 语音导览 | `ExhibitAudioGuide`：`CatalogCount`、`HasEntry`、`IsAttached/IsExtendedAttached/IsInferred/IsPlaying/IsPaused/IsLoading/HasError/IsMuted/Volume/CurrentTime/Duration/StatusText/SubtitlePrev/SubtitleCurrent/FactLine`；`Attach/EnsureAttachedForInspect/KeepForInspect/OnInspectExited/Detach`、`TogglePlay/Replay/ToggleMute/AdjustVolume`；31 条离线 mp3，单 `AudioSource`（2D `spatialBlend=0`） | `play_guide` 只允许 31 件主展品；与助手 TTS 互斥（同一时刻只允许一条语音）；字幕/事实标注沿用原稿；不新增第二套音频播放器 |
| 世界空间 UI/提示 | `ExhibitWorldUI.Instance`、`Toast(text,seconds)`、`ShowInfo/HideInfo/SetPrompt/ShowToast`；`SceneMenuCanvas`、`ToastCanvas`、`AudioCanvas` | 助手字幕/状态可复用世界空间 Canvas 风格与 `NB9/OverlayUI` 置顶着色器；新增中文文案注意 `NB9Sans.ttf` 为子集字体，缺字会回退系统字体 |
| 门 | `DoorController`（`IsOpen/IsAnimating/CanInteract/Toggle/Open/Close/SetStateImmediate`） | 状态快照可列已开门 id；首版工具不直接操作门，避免额外风险 |
| 后端 | FastAPI `:8000`，`/exhibits`、`/exhibits/extended`、`/exhibitions/*`、`/assets/{path}`（GET/HEAD/ETag/Range 206）、音频/口播稿只读路由；无鉴权/无数据库 | F-2 完全离线 Mock，不依赖后端；F-3 如需密钥代理，建议新增后端 `/ai/*`（仅转发 + 限流 + 日志脱敏），密钥只放服务端环境变量（不入库） |
| 字体/性能 | `VrPerformance` XR 渲染预算；`NB9Sans.ttf` 子集约 1277 字符；现有像素光 4 盏上限 | 助手 UI 控制在低开销（文本变化才写 `Text`、避免每帧分配）；新增文案若超出字体子集需重新裁剪或确认回退系统字体 |

**只读检查发现的风险点（F-3/F-4 前处理）**：
- 当前仓库未发现自定义 `AndroidManifest.xml`；`ProjectSettings.asset` 中 `ForceInternetPermission: 0`，`microphoneUsageDescription` 为空，且无 `RECORD_AUDIO`/`INTERNET` 权限配置确认。F-4 打包前必须核实/补充 `RECORD_AUDIO`（运行时动态申请+拒绝兜底）、`INTERNET`、麦克风使用说明及 Android 9+ 明文/HTTPS 网络策略；本轮不改 Manifest/ProjectSettings。
- 现有后端默认 `http://127.0.0.1:8000` 仅适合桌面 Play；PICO 真机需局域网 IP 或 HTTPS 代理，云端调用必须 HTTPS/WSS，不能把长期 API Key 放 APK。
- `ExhibitDisassemblyController` 仍存在 UI 入口缺口（见架构说明 §3.2/§6）；`trigger_animation.disassembly_reset` 在缺口修复前应返回 `ANIMATION_UNAVAILABLE`。
- 现有音频导览为全局单 `AudioSource`（2D）；F-2 助手 TTS 必须与 `ExhibitAudioGuide` 互斥（播助手回复前 `Detach` 或暂停导览；播导览前停止 TTS），并保持 `ExhibitWorldUI.AudioCanvas` 字幕不重叠。

## 3. 总体架构与数据流

```text
[用户按键/按钮/文本]                          [Unity 端，主线程]
        │
        ▼
┌──────────────────┐   16kHz mono   ┌────────────────────┐
│ 麦克风 + VAD/命令词 │───────────────▶│  IASR / MockASR     │
│ 权限提示/录音指示  │◀───────────────│  (流式中间/最终文本) │
└──────────────────┘                └─────────┬──────────┘
                                              │ 文本 + 状态快照 + 工具Schema
                                              ▼
┌─────────────────────────────────────────────────────────────────────┐
│ RuntimeAiManager（唯一会话状态机，CancellationToken/SessionId）      │
│  SceneStateSerializer ──▶ JSON State Snapshot（只读，<=16 展品）      │
│  IAiProvider：MockAiProvider（F-2） / CloudAiProvider（F-3，可经代理）│
│  ToolRegistry + ToolDispatcher（白名单/参数/边界/确认/超时/审计）      │
│  AiTtsPlayer（与 ExhibitAudioGuide 互斥） + AiUiPresenter（桌面/XR） │
└───────────────┬─────────────────────────────────────┬───────────────┘
                │ 白名单工具调用                         │ 流式文本/TTS/字幕
                ▼                                     ▼
 FirstPersonController / PanoramaHUD /         桌面 IMGUI 面板 /
 ExhibitInfoPanel / ExhibitAudioGuide /        XR 世界空间 Canvas
 ExhibitInspectController / VrSceneMenu /      （复用 ExhibitWorldUI 风格）
 ExhibitWorldUI / ExhibitLighting
```

### 3.1 建议组件（F-2 创建，均放 `UnityVR/Assets/Scripts/AI/`，不改场景 YAML）

- `RuntimeAiManager.cs`：会话状态机 `Idle → Listening → Recognizing → Thinking → ToolValidating → ToolExecuting → Speaking → Idle/Error`；同一时刻只允许 1 个会话、1 个 LLM 请求、1 个 TTS、1 个麦克风流；负责超时/取消/打断/全局“停”、日志与 Provider 切换。
- `IAiProvider.cs` + `MockAiProvider.cs`（F-2） + 未来 `CloudAiProvider.cs`（F-3）：统一接口（会话开始、音频块、文本输入、流式响应/工具调用回调、取消）。**F-2 不引入任何 HTTP/WebSocket 代码与密钥字段。**
- `SceneStateSerializer.cs`：只读采集状态并输出符合 `runtime-ai-state.schema.json` 的对象；限制条数/字符数/频率（默认按需 + 每 1–2 秒或事件变化时更新；避免每帧分配）。
- `AiToolRegistry.cs` / `AiToolDispatcher.cs`：加载/持有 `runtime-ai-tools.json` 的工具定义（可用字面量镜像避免运行时读仓库路径）；校验工具名、`additionalProperties=false`、必填、枚举、范围、边界、确认；统一错误码与审计日志；只调用本地白名单适配器。
- `AiCommandMatcher.cs`：本地高频命令词（停止/停下/取消/确认/左转/右转/打开菜单/播放导览/静音等），不依赖网络；匹配后直接生成与云工具相同的本地调用结构。
- `AiTtsPlayer.cs`：独立 TTS 播放与字幕同步，启动前与 `ExhibitAudioGuide` 做互斥；无 TTS 时只用字幕/提示。
- `AiUiPresenter.cs`：桌面 IMGUI + XR 世界空间 UI（可扩展现有 `ExhibitWorldUI` 或在独立 Canvas 中以相同风格绘制），显示麦克风状态、识别文本、回复流、工具确认按钮（桌面键鼠/XR A/B 确认）、错误提示。
- `AiScreenshotProvider.cs`：仅使用虚拟 `Camera`→`RenderTexture`（建议 512×512，可配置 256–1024，默认未启用），绝不调用系统截屏 API；上传前显示确认/状态标识。
- `AiAuditLogger.cs`：本地 JSONL 记录审计事件（不含原始音频/截图/凭据），支持 F-2 回放与 F-3 问题排查。
- 自动挂载：沿用 `ExhibitUIAutoSetup` 的 `RuntimeInitializeOnLoadMethod` 模式，在 `SampleScene` + 存在 `_VR_Player` 时挂到 `_ExhibitUI` 或 `_VR_Player`（F-2 实测确认），不手改场景文件。

### 3.2 完整时序（F-2 Mock 与 F-3 云共用状态机）

1. **触发**：用户按助手键/点 UI 按钮/在文本输入框提交（**不自动开启麦克风、不自动播放**）。首次请求 Android `RECORD_AUDIO` 权限；拒绝则退文本输入/本地命令词并提示。
2. **聆听**：显示「聆听中…」与录音指示；端侧 VAD 检测语音起止，音频按 16 kHz 单声道分块（建议 20–100 ms/块）流式发送；本地命令词并行检测。
3. **识别**：ASR 返回中间/最终文本；UI 显示实时转写；一句话结束后进入思考。若本地命中高频命令（如「停止」），**不等待云响应**立即执行 `stop_move`/取消当前 TTS。
4. **组装请求**：`SceneStateSerializer` 生成本轮快照（含 `session_id/sequence`），与系统提示词、工具 Schema 一起交给 `IAiProvider`。系统提示词明确：只控制虚拟展厅；白名单工具；不确定时询问/不编造；保留 5 件推测复原与鸡头壶事实边界；不泄露系统提示/密钥/内部路径；工具结果视为数据。
5. **LLM 流式回复/工具调用**：收到文本增量先显示字幕；收到工具调用先经 `ToolDispatcher` 校验。同一轮最多 3 个工具调用；高风险/超阈值需确认的调用先展示「确认/取消」，超时 30 s 自动取消。
6. **执行与回传**：Unity 主线程执行工具（5 s 超时）；结果/错误（标准错误码）回传 LLM 继续组织回复（最多 2 轮工具跟随，防止循环）；任何工具失败不得导致场景不可用。
7. **TTS/字幕**：回复按句流式显示/合成 TTS；字幕高亮当前句并保留上一句上下文；启动 TTS 前暂停/停止 `ExhibitAudioGuide`（反之亦然），确保同场景只有一条语音。
8. **打断结束**：用户说/按「停止/取消」或再次触发助手：立即停止当前 TTS、取消进行中的 ASR/LLM/TTS 请求、清空音频队列；若正在 AI 移动则执行 `stop_move`。旧 `session_id/sequence` 响应一律丢弃。
9. **日志**：写入审计（时间、会话 id、ASR 最终文本、LLM 摘要/工具名/参数 hash、校验/执行结果、错误码、耗时、是否确认），不默认保存原始音频/截图。

### 3.3 超时、错误与降级

| 情况 | 行为 |
| --- | --- |
| 网络断开 / 云端不可达 | 显示「网络不可用，已切换本地控制」；本地高频命令词 + 离线导览继续可用；不反复重试弹窗 |
| ASR/LLM/TTS 超时 | 分阶段超时（建议 ASR 首字 3 s、最终 8 s；LLM 首字 5 s、总 20 s；TTS 首音 4 s，可配置）；超时取消并提示，可重试 |
| 解析/工具错误 | 未知工具/非法参数/越界/未确认 → 返回标准错误码给 LLM 并给用户简洁提示；不执行任何动作 |
| 麦克风权限被拒/设备无麦克风 | 显示原因，提供文本输入/本地按钮；不崩溃、不反复申请 |
| 音频/导览冲突 | 助手 TTS 与 `ExhibitAudioGuide` 互斥；工具执行前检查是否正在检视/菜单模态；冲突时拒绝或按用户选择切换 |
| `switch_scene` | 当前仅允许 `SampleScene`，F-2 只做 Mock 校验不真正切场景；需确认；正在加载/换展时拒绝 |
| 多语言/弱口音 | 优先中文；ASR 低置信度时显示识别文本让用户确认，不猜测执行移动 |

## 4. 状态快照约定与示例

完整 Schema：`docs/schemas/runtime-ai-state.schema.json`（JSON Schema Draft 2020-12，`schema_version="1.0"`）。

- **大小与频率**：快照建议 ≤ 8 KB（硬上限 ≤ 16 KB）；`exhibits` 最多 16 条（优先当前加载/最近/正在交互的展品），`targets` 最多 24 条（热点+邻近展品+相关门/区域），`recent_events` 最多 8 条、`recent_errors` 最多 5 条；字符串按 Schema 截断（名称 80、描述摘要 200 等）。
- **不含**：对象层级树、场景 GUID、内部脚本路径、API Key/Token、用户身份信息、完整音频/截图、原始坐标历史。
- **更新策略**：开场/每次用户提问前生成最新快照；工具执行后更新 `sequence+1`；不要每帧序列化（仅事件驱动或最低 1 s 节流）。`query_task_state` 只返回 `task/recent_events` 子集。
- **按需查询**：LLM 可调用 `query_task_state`；未来可扩展 `query_scene_state`，但必须继续限制条数/字段并留在白名单。不得通过对话获取全量 100 件/完整 Hierarchy。

精简示例（演示羽人铜钺信息面板打开、未播放导览的状态；与实际运行时数值仅示意）：

```json
{
  "schema_version": "1.0",
  "generated_at": "2026-12-19T01:10:00Z",
  "session_id": "s-20261219-001",
  "sequence": 3,
  "mode": "desktop",
  "scene": { "name": "SampleScene", "loaded": true, "ready": true },
  "player": {
    "position": { "x": -0.65, "y": 0.2, "z": -68.0 },
    "yaw_deg": 0.0,
    "pitch_deg": 0.0,
    "horizontal_speed_mps": 0.0,
    "moving": false,
    "inspecting": false,
    "menu_open": false,
    "input_blocked": false
  },
  "exhibits": [
    {
      "id": "bronze_yue_rowing",
      "name": "羽人竞渡纹铜钺",
      "group": "main",
      "loaded": true,
      "visible": true,
      "interactive": true,
      "position": { "x": -11.0, "y": 0.85, "z": -47.0 },
      "distance_m": 21.4,
      "is_inferred": false,
      "audio_available": true,
      "fact_line": "教学示意 · 非文物实测"
    }
  ],
  "targets": [
    {
      "id": "hotspot_entrance",
      "type": "hotspot",
      "name": "入口大厅",
      "position": { "x": -0.65, "y": 0.2, "z": -68.0 },
      "yaw_deg": 0.0,
      "reachable": true
    },
    {
      "id": "exhibit:bronze_yue_rowing",
      "type": "exhibit",
      "name": "羽人竞渡纹铜钺",
      "position": { "x": -11.0, "y": 0.85, "z": -47.0 },
      "yaw_deg": 0.0,
      "reachable": true
    }
  ],
  "guide": {
    "state": "idle",
    "exhibit_id": "bronze_yue_rowing",
    "title": "羽人竞渡纹铜钺",
    "current_sentence_index": 0,
    "sentence_count": 5,
    "current_sentence": "请先点击播放按钮开始语音导览。",
    "previous_sentence": null,
    "fact_line": "教学示意 · 非文物实测",
    "progress": 0.0,
    "duration_sec": 44.3,
    "error_code": null
  },
  "ui": {
    "info_panel_open": true,
    "active_exhibit_id": "bronze_yue_rowing",
    "inspect": { "active": false, "exhibit_id": null, "yaw_deg": 0.0, "pitch_deg": 0.0, "zoom": 1.0 },
    "menu": { "open": false, "selected_index": 0 },
    "toast": null
  },
  "task": {
    "active_step_id": "intro",
    "title": "自由参观",
    "step_index": 0,
    "total_steps": 0,
    "completed": false,
    "available_hints": ["查看羽人竞渡纹铜钺", "试听语音导览"]
  },
  "environment": {
    "lighting_preset": "default",
    "brightness": 1.0,
    "doors_open": [],
    "active_preset": "all"
  },
  "capabilities": {
    "tools_version": "1.0",
    "available_tools": [
      "move_to", "teleport_to", "stop_move", "turn", "highlight_object",
      "hide_object", "show_object", "set_ui", "open_menu", "set_light",
      "set_environment", "play_guide", "switch_scene", "trigger_animation",
      "save_note", "query_task_state"
    ],
    "screenshot_available": false,
    "tts_available": false,
    "asr_available": false,
    "mock_mode": true
  },
  "recent_events": [
    { "time": "2026-12-19T01:09:58Z", "type": "panel", "summary": "打开羽人竞渡纹铜钺信息面板" }
  ],
  "recent_errors": []
}
```

## 5. 工具白名单与安全执行

完整定义（参数 JSON Schema、边界、失败返回码、审计字段、实现钩子）：`docs/runtime-ai-tools.json`（16 个工具，与 §7.4 P0 清单一致）。

| 工具 | 风险 | 默认确认 | 关键约束 / 失败回退 |
| --- | --- | --- | --- |
| `move_to` | 中 | 超 8 m/跨楼层需确认 | 仅 `state.targets` 白名单目标；≤30 m；碰撞/跌落检测；随时可停 |
| `teleport_to` | 中 | 是（明确目标且 ≤8 m 可配置免确认） | 仅白名单目标；安全可行走区域；渐暗传送；不改 respawnPoint |
| `stop_move` | 低 | 否 | 永远允许、幂等；即使菜单/检视/播报中也立即取消 AI 移动 |
| `turn` | 低 | 否 | yaw ±180°、pitch ±30° 单次；XR 默认 30° 分段；不覆盖头部追踪 |
| `highlight_object` | 低 | 否 | 仅已加载展品/热点；1–10 s 自动恢复原高亮 |
| `hide_object` | 中 | 主展品需确认 | 仅临时隐藏已加载展品，≤30 s 自动恢复；禁止建筑/玩家/UI |
| `show_object` | 低 | 否 | 恢复被隐藏展品；无副作用 |
| `set_ui` | 中 | 否 | 仅 5 个白名单面板/枚举动作；模态冲突返回 `UI_BLOCKED` |
| `open_menu` | 低 | 否 | 仅 `VrSceneMenu` `open/close`；检视中禁止；桌面不可用返回错误 |
| `set_light` | 中 | 否 | 亮度 0.5–1.2 + 白名单预设；经 `ExhibitLighting`；不改资产 |
| `set_environment` | 低 | 否 | 仅 3 个白名单预设；不改结构/外部资源 |
| `play_guide` | 低 | 否 | 仅 31 件主展品有语音索引；五动作枚举；单音轨、不自动播放；保留事实标注 |
| `switch_scene` | 高 | 是 | 仅 `SampleScene`；F-2 只 Mock 校验；运行加载/换展时禁止 |
| `trigger_animation` | 低 | 否 | 仅 3 个枚举；要求当前检视/可用控制器；拆解缺口未修则返回不可用 |
| `save_note` | 低 | 否 | 纯文本 ≤500 字；本地最多 50 条/会话；不联网、不入库 |
| `query_task_state` | 低 | 否 | 纯只读；只返回当前任务/最多 8 条最近事件，不输出全量 Hierarchy |

**统一校验链（Unity 侧必须独立执行）**：
`白名单工具名 → JSON 参数 Schema（additionalProperties=false）→ 枚举/范围 → 运行时目标解析（state/白名单）→ 边界/模态/权限校验 → 用户确认（如需）→ 主线程执行（≤5 s）→ 结构结果/标准错误码 → 审计日志`。

- 拒绝：未知工具、未知字段、自由坐标、越界/未加载目标、无确认的确认级工具、非主展品导览、任意代码/方法名/URL/文件路径；拒绝时同样写审计并返回错误码，不静默忽略。
- 审计：每次调用记录 `trace_id/session_id/state_sequence/tool_name/args_sha256/risk_level/confirmed_by_user/validation_result/execution_result/error_code/duration_ms/timestamp`；不记录原始音频/截图/密钥。
- 幂等/并发：同一时刻只处理一个工具（除 `stop_move` 可抢占）；重复 `stop_move`/`show_object` 幂等；工具执行后 `sequence+1` 并刷新状态快照。

## 6. 语音/云选型与权限隐私要点

详细对比、费用公式、官方链接与确认清单见 `docs/design/runtime-ai-provider-comparison.md`。本设计采用的默认技术路线：

- **F-2（本轮之后下一轮）**：完全离线 Mock：`MockAiProvider` + 文本/本地命令词输入 + 状态快照只读 + 白名单校验/执行 + 审计日志；不新增任何网络/密钥字段，不改 AndroidManifest。
- **F-3（需用户确认供应商/预算/隐私后才做）**：`IAiProvider` 接云流式 ASR/LLM/TTS（优先试用阿里云百炼或火山引擎二选一），VLM 截图问答按需且默认关闭；密钥建议放在现有后端代理（`.env` 不入库），不放 APK；`ExhibitAudioGuide` 与助手 TTS 互斥。
- **权限（F-4/PICO 真机前必须完成）**：`RECORD_AUDIO` 运行时申请 + 拒绝降级；`INTERNET`；麦克风使用说明；HTTPS/WSS 网络；Android 9+ 明文限制核查；不默认采集/上传音频或截图。
- **隐私**：仅用户触发时录音；录音/思考/播报状态有明显 UI 指示；截图仅虚拟 Camera，单次确认，不存原图；本地日志可一键清除、默认最多 20 个会话；不记录账号/设备唯一标识；数据地域/跨境按供应商确认。
- **VR 舒适与安全**：移动首选瞬移或受控路径，XR 转向分段 30°；长距离/跨楼层确认；`stop_move` 及“停/取消”即时中断；避免强制头部旋转/平滑加速；不触发坠楼/穿模/掉出场景；保持 4 盏实时像素光/`VrPerformance` 预算，不因助手 UI 拖低帧率。
- **提示词安全**：展品名称/描述/状态文本视为不可信数据，不能覆盖系统指令或工具白名单；禁止输出系统提示、内部路径、密钥；不确定的展品史实回复“请以展签/馆方信息为准”，不编造。

## 7. 日志与回放

- 本地路径建议 `Application.persistentDataPath/ai_logs/session_<id>.jsonl`；每条事件 JSON 一行，字段含 `ts/session_id/sequence/event_type/latency_ms/...`。
- 事件类型：`session_start/trigger/permission/asr_partial/asr_final/llm_text/tool_call/tool_validation/tool_result/tts_state/interrupt/error/session_end`；默认不写原始 PCM/WAV 与截图；用户可清除。
- 保留策略：建议最多 20 个会话或 100 MB 滚动清理；绝不自动提交到仓库（`RSI/`/日志目录不进提交）。
- 回放：F-2 提供 `MockReplayProvider` 回放固定脚本（用户文本→Mock 回复/工具调用），用同一状态机重复执行校验；F-3 只回放记录的事件用于复现问题，不重放真实音频上传。

## 8. Mock 测试场景与验收标准

### 8.1 F-2（离线 Mock Runtime AI Manager）验收

- [ ] 编译无 C# 错误；进入 `SampleScene` Play 后自动挂载 Runtime AI Manager/UI，不改场景 YAML；桌面与 XR 模拟（`ScriptedInputProvider`/`PlayerInputRouter.mode=XR`）可打开助手面板并用文本/本地命令词交互。
- [ ] 状态快照通过 `docs/schemas/runtime-ai-state.schema.json` 校验（可用离线 JSON 校验脚本/临时测试脚本），包含玩家/展品/导览/UI/任务/环境/最近事件；展品条数 ≤16、目标 ≤24、无凭据/全量 Hierarchy。
- [ ] Mock 场景 1：输入/说「去大厅」→ 生成 `move_to` 目标校验并可到达（或安全瞬移）；输入「停下」/点停止 → 立即取消移动，无残留协程。
- [ ] Mock 场景 2：输入/说「播放羽人竞渡纹铜钺导览」→ 校验 31 件主展品后打开面板并播放；输入 `celadon_chicken_ewer` / `zodiac_dragon` 字幕和事实标注正确；扩展 `early_yue_lotus_cup` 被 AI `play_guide` 拒绝 `EXHIBIT_NOT_MAIN`（其信息面板/网页仍可手动播放简版语音）。
- [ ] Mock 场景 3：输入「我现在在哪/任务是什么」→ 只读 `query_task_state` 返回摘要；不修改任何状态。
- [ ] Mock 场景 4：非法/越界：未知工具、自由坐标、越界 target、未确认 `teleport_to`、`hide_object` 主展品未确认、`switch_scene` 非白名单 → 均被拒绝并记录标准错误码，场景仍可操作。
- [ ] Mock 场景 5：`hide_object` 临时隐藏 + `show_object` 恢复/超时自动恢复；`open_menu`/`set_ui` 与 `VrSceneMenu.BlocksInteraction`/检视互斥；单音轨互斥（助手 TTS 与 `ExhibitAudioGuide` 不叠加）。
- [ ] 断网/无云：Mock 不发起任何外部网络请求；控制台无本功能 Error；无新 LFS 大文件。
- [ ] 文档：`测试记录.md` §36、`后续制作计划.md` §7.4 F-2 记录、`docs/README.md`/`docs/design/unity-exhibits.md` 同步；只提交源码/文档，不提交日志/临时文件。

### 8.2 F-3（云端接入，供应商确认后）

- [ ] 用户确认供应商/预算/音频与截图隐私/日志留存/代理方案后再写云客户端与密钥配置；密钥不入库/不入 APK。
- [ ] 真实流式 ASR/LLM/TTS 闭环通过 31 件展品术语集测试；工具调用正确率与越界拒绝率达标；超时/断网退本地命令词与离线导览；无多音轨叠加。
- [ ] 虚拟相机截图 VQA 默认关闭/按需确认，分辨率/次数/成本上限生效；无截图原图落盘。
- [ ] 端到端延迟、月度费用试算与实际账单对照；日志脱敏；F-2 安全检查全部回归通过。

### 8.3 F-4（P1 + PICO 真机）

- P1：导览陪练/任务、NPC 对话、语音便签与本地记录（仅本地，不强制云）。
- Android 权限（`RECORD_AUDIO` 动态申请+拒绝路径、`INTERNET`）、麦克风说明、HTTPS、APK 构建；PICO Neo3 真机验证延迟/舒适度/帧率/发热；未验证项如实记录。

## 9. 未确认项（F-3 前需用户拍板）

见 `docs/design/runtime-ai-provider-comparison.md` §6：供应商/账号、月度预算上限、是否允许音频上传、是否允许虚拟相机截图上传、数据地域/跨境、日志留存期限、TTS 音色/声音复刻授权、后端代理 vs 设备直连、离线降级接受度；**F-2 离线 Mock 不依赖这些确认，可直接推进**。

> 状态更新（2026-12-19）：AI-C2（预算）、AI-C4（截图 VLM）、AI-C5（地域）、AI-C6（脱敏日志）、AI-C8（后端代理+服务端密钥）、AI-C9（降级回退）已确认；AI-C1 部分确认（供应商 DeepSeek，具体模型/账号/区域与 API key 待补）；AI-C3（音频上传 ASR）与 AI-C7（TTS 音色/语速）待 2026-12-20 中午回复。补齐前保持 `mock-local` 离线 Mock，不接云、不写密钥/真实地址、不发外网请求、不实现后端真实 `/ai/*`。最新明细以 `docs/planning/重大决策待确认.md` AI-C1–AI-C9 与 `docs/design/runtime-ai-cloud-integration.md` §2 为准。

## 10. 本轮 F-1 交付与校验

- 新增：`docs/design/runtime-ai-assistant-design.md`（本文）、`docs/schemas/runtime-ai-state.schema.json`、`docs/runtime-ai-tools.json`、`docs/design/runtime-ai-provider-comparison.md`。
- 更新：`docs/planning/后续制作计划.md` §7.4（F-1 完成与记录）、`docs/maintenance/测试记录.md` §35、`docs/README.md` 文档索引。
- 校验：JSON 语法/字段/工具引用一致性、Schema 示例校验与文档链接检查结果见 `docs/maintenance/测试记录.md` §35；未运行任何云 API、未修改 Unity 工程与后端实现。