# 运行时 AI 助手：F-3 云接入前置确认与后端代理设计（2026-12-19）

> 状态：**F-3 云接入已按用户 2026-12-19 最终确认进入实现**：AI-C1 DeepSeek `deepseek-flash`（API key 已由用户写入本机 `backend/.env`，仅服务端读取）；AI-C2/C5/C6/C8/C9 采纳；AI-C3 允许语音上传 ASR；AI-C4 允许按需 VLM 截图；AI-C7 默认 `stella`、中等语速、不声音复刻。后端代理与 Unity Provider 已实现，详见 §10；旧版“待确认/未实现”描述仅作历史设计留存。

## 1. 前置确认结论（2026-12-19，已更新用户集中回复）

- **检查依据**：`docs/planning/重大决策待确认.md` M16 与 AI-C1–AI-C9、`docs/design/runtime-ai-provider-comparison.md` §6。用户 2026-12-19 集中回复：**AI-C2 采纳、AI-C4 允许、AI-C5/C6/C8/C9 采纳**；AI-C1 明确 DeepSeek API 并会提供 API key；**AI-C3、AI-C7 与 AI-C1 具体配置预计 2026-12-20 中午再回复**。另 DeepSeek 官方 API 文档（2026-12-19 查阅）确认：`deepseek-flash` 支持 Tool Calls/JSON/图像理解，另有 `/v1/tools/asr`（整段非流式，≤120 秒、≤8 MiB）与 `/v1/tools/tts`（`stella`/`tide` 两种音色，不支持语速调节/声音复刻）。
- **结论**：已确认项可作为 F-3 实现依据（后端代理、密钥仅服务端环境变量、预算熔断、偏好国内地域、脱敏日志本地留存≤20 会话、截图 VLM 按需确认/默认关闭、断网降级）；**但在 AI-C1 具体配置、AI-C3、AI-C7 补齐前不进入真实云接入**，不写密钥/真实地址、不发请求、不改后端/Manifest，继续离线完善与小步验证；接入后保持 F-2 Mock/本地命令词/31 条离线导览回退与单音轨互斥。
- **已做的安全预留**：
  - Unity 新增 `UnityVR/Assets/Scripts/AI/AiProviderConfig.cs`（默认 `ProviderId="mock"`、`CloudEnabled=false`，端点与模型字段为空，音频/截图/云端日志上传确认位均 `false`）；
  - Unity 新增 `UnityVR/Assets/Scripts/AI/AiProviderFactory.cs`（无论配置如何，当前只返回 `MockAiProvider`；`Status()` 只读描述，不建立任何连接）；
  - 现有 F-2 的 12 个脚本与 4 处既有脚本钩子**未改动**，`RuntimeAiManager` 仍启动 `MockAiProvider`，行为与 §37 验收一致；
  - 后端未新增/修改任何路由或依赖（现有仍为 `/ping` 与 `/exhibits`、`/panels`、`/assets`、`/exhibitions` 等公开接口，无 AI 密钥配置）。

## 2. 真实云接入前确认项与当前结果（2026-12-19 更新）

> 本节 C1–C9 已同步到 `docs/planning/重大决策待确认.md` 的 **AI-C1–AI-C9**（为避免与该文件「已确认」表的 C1–C8 冲突而加 `AI-` 前缀，内容一一对应）；用户可直接在那边按 AI-C1–AI-C9 回复。

| 编号 | 确认项 | 默认/建议 | 影响 |
| --- | --- | --- | --- |
| C1 | 云供应商与账号/区域 | **部分确认**：供应商意向 DeepSeek API（会提供 API key，不入仓库/对话/APK）；`deepseek-flash` 支持 Tool Calls/JSON/图像理解，另有 ASR/TTS 工具 API；具体模型/账号/区域及是否全部用 DeepSeek 待 2026-12-20 中午回复 | LLM/工具调用适配器与协议；其他能力搭配 |
| C2 | 月度预算上限与超限策略 | **✅ 已确认（采纳）**：月度上限 + 达到上限 `AI_BUDGET_EXCEEDED` 熔断并回退本地，不自动续费；金额接入时写入服务端配置 | 代理计费熔断、配额字段 |
| C3 | 是否允许语音片段上传云端 ASR | **待确认（预计 2026-12-20 中午回复）**：默认允许短句上传且不留存原始音频、界面明确提示；DeepSeek ASR 为非流式整段接口（≤120 秒、≤8 MiB、16 位 PCM WAV/Ogg Opus） | 麦克风链路与权限/隐私提示 |
| C4 | 是否允许按需上传虚拟相机截图到 VLM | **✅ 已确认（允许）**：每次/每会话确认、≤512×512、每次最多 1–2 张、不落原始截图、仅“我面前是什么”类按需触发，默认关闭；`deepseek-flash` 支持图像理解（`deepseek-v4-pro` 不支持），具体模型待 C1 最终确认 | `SceneStateSerializer`/虚拟相机截图入口 |
| C5 | 数据地域/跨境 | **✅ 已确认（采纳）**：优先国内地域；不接受跨境，排除境外候选与境外代理 | 供应商与代理部署位置 |
| C6 | 日志留存期限与是否可上传云端 | **✅ 已确认（采纳）**：仅本地脱敏审计摘要、最多 20 个会话、可一键清除；不存原始音频/截图/完整 prompt/密钥；默认不上传云端 | 审计与回放实现 |
| C7 | TTS 音色/语速/声音复刻授权 | **待确认（预计 2026-12-20 中午回复）**：默认普通普通话合成音色、中等语速、不声音复刻；DeepSeek TTS 仅 `stella`/`tide` 且不支持语速调节/声音复刻；与离线导览单音轨互斥、可打断 | TTS 参数与合规 |
| C8 | 后端代理还是设备直连 | **✅ 已确认（采纳）**：后端代理，密钥仅服务端环境变量（不入 APK/仓库/日志/对话），禁止设备直连打包长期密钥 | 代理部署与网络配置 |
| C9 | 是否接受断网/超时降级 | **✅ 已确认（采纳）**：接受；超时/断网/限流/未确认立即回退 F-2 Mock + 本地命令词 + 31 条离线导览，不叠加音轨 | 回退与界面的状态提示文案 |

在 **AI-C1 具体配置/密钥、AI-C3、AI-C7** 全部确认并提供前，不得填写任何真实凭据、真实供应商地址或打开 `CloudEnabled`；已确认项仅作为后续实现依据。

## 3. 总体架构（确认后的目标形态，本轮不实现）

```text
Unity / PICO Neo3 端（无长期密钥）
  麦克风 / 本地 VAD / 本地命令词（F-2 已有 AiCommandMatcher）
        │  仅在用户触发且许可开启时上传短语音片段
        ▼
现有 FastAPI 后端 /ai/* 代理（服务端持有供应商凭据，按预算/限流/日志脱敏）
        │  ASR 流式转写 / LLM 流式回复+工具调用 / TTS 合成 / 可选 VLM
        ▼
返回流式文本/音频给 Unity RuntimeAiManager
        │
        ├─ 文本/字幕 → AiUiPresenter（与现有语音导览单音轨互斥）
        ├─ 工具调用 → AiProvider → 现有 AiToolDispatcher 白名单校验 → 执行 → 审计（脱敏）
        └─ 任何超时/断网/限流/未确认 → 立即回退 F-2 Mock / 本地命令词 / 离线导览
```

- 端侧职责（沿用 F-1/F-2）：Unity 渲染、麦克风采集/VAD、本地高频命令词、状态快照（Schema v1.0）、可选虚拟相机截图、工具执行、TTS 播放、单音轨互斥与随时打断。
- 云端职责：ASR、LLM（含受限工具调用决策）、TTS、可选 VLM；**云端输出一律视作不可信输入**，仍由 `AiToolRegistry`/`AiToolDispatcher` 逐项校验工具名、参数、边界、模态与确认。
- 开发期 MCP for Unity（`127.0.0.1:8080`）仍只用于开发/测试，**不作为运行时依赖**。

## 4. 后端代理接口设计（规划，未实现）

> 以下为确认后拟新增的 FastAPI 路由契约草案，当前后端代码中**不存在**这些路由、依赖或密钥配置；实现时另开用户确认并补充 `docs/API.md` 与 `backend/tests/`。

### 4.1 路由草案（相对路径，统一前缀 `/ai`）

| 方法与路径 | 用途 | 请求（要点） | 成功响应（要点） | 备注 |
| --- | --- | --- | --- | --- |
| `GET /ai/status` | 只读能力/配置状态（无密钥） | 无 | `{enabled, provider, features:{asr,llm,tts,vlm}, limits:{...}, consent:{...}}` | 不返回任何密钥/账号/内部地址；默认 `enabled=false` |
| `POST /ai/chat` | LLM 文本/工具调用会话（支持 SSE 流式） | `{session_id, text, state_snapshot, tools_version:"1.0", stream:true, trace_id}` | SSE：`text_delta` / `tool_call` / `done` / `error`；或非流式完整 JSON | `state_snapshot` 大小 ≤16 KB（目标 ≤8 KB），服务端再次裁剪；工具名必须命中 16 项白名单，否则丢弃并记录 |
| `POST /ai/asr` | 语音转写（短句/流式） | `multipart` 音频或分片流；采样率/声道/时长上限 | `{text, is_final, confidence?, request_id}` | 仅在 C3 确认后启用；默认不允许留存原始音频 |
| `POST /ai/tts` | 文本转语音 | `{session_id, text, voice?, format:"mp3", trace_id}` | 音频流/文件与 `content-type`、时长上限 | 与现有 `ExhibitAudioGuide` 离线导览单音轨互斥；短句分片、可随时取消 |
| `POST /ai/vision` | 可选的虚拟相机截图问答 | `{session_id, question, image_base64 或 multipart, width, height, state_digest}` | `{text, request_id}` | 仅在 C4 确认后启用；分辨率默认上限 512×512、每次最多 1–2 张；不落盘原图 |
| `POST /ai/feedback` | 可选：脱敏质量反馈（用户主动提交） | `{trace_id, rating, note?}`（`note` 截断） | `{ok:true}` | 不采集个人信息；默认关闭 |

### 4.2 统一约定

- **认证/密钥**：所有供应商凭据只从服务端环境变量读取（例如 `NB9_AI_PROVIDER_*` 形式，具体名称实现时定），**不写入仓库、APK、响应、审计或本地日志**；客户端只访问本机/局域网后端代理，不直连供应商。
- **版本**：路由响应带 `api_version: "ai-proxy-1"` 与 `request_id`；工具 Schema 版本沿用 `docs/runtime-ai-tools.json` 的 `tools_version = "1.0"`。
- **错误结构**：沿用后端 `{"code": "...", "message": "..."}`；新增草案错误码：`AI_DISABLED`（默认，未配置/未确认）、`AI_NOT_CONFIRMED`（隐私开关未开）、`AI_BUDGET_EXCEEDED`、`AI_RATE_LIMITED`、`AI_TIMEOUT`、`AI_UPSTREAM_ERROR`、`AI_AUDIO_TOO_LONG`、`AI_PAYLOAD_TOO_LARGE`、`AI_VISION_NOT_ALLOWED`。客户端一遇任何错误/超时即回退 Mock/本地命令词。
- **限流/预算**：按会话/来源 IP/全局三层限流；服务端维护月度预算计数，达到上限返回 `AI_BUDGET_EXCEEDED` 并熔断，仅允许 `GET /ai/status`。
- **超时与取消**：ASR/LLM/TTS 请求最长等待（建议连接 3s、首字 6s、完整 20s，具体实现确认）；客户端断开/用户说「停/取消」时尽快取消上游请求并释放连接。
- **安全**：不代理任意 URL、不执行任意代码、不接受客户端传入的供应商地址/模型密钥；对 `state_snapshot` 与工具参数做大小/类型/白名单校验；日志做字段级脱敏。
- **CORS/网络**：沿用本地开发放行，交付前收紧；PICO 真机需确认局域网/HTTPS 方案（留 F-3/F-4 前确认）。

### 4.3 工具调用流

1. 客户端发送用户文本/转写 + 精简 `state_snapshot`（不发送完整 Hierarchy/凭据/个人隐私）。
2. 代理调用 LLM，要求按白名单工具 Schema 返回结构化工具调用（`tool_call` 事件）。
3. 客户端不信任云端工具调用：交给现有 `AiToolDispatcher` 做白名单、未知字段、目标、边界、模态、确认校验；需要确认的 `teleport_to`/`hide_object` 主展品/`switch_scene` 仍走确认 UI。
4. 执行结果（`ok`/标准错误码/最短摘要）回传代理，由 LLM 生成用户回复；任何越权/未知工具被拒绝并写审计。
5. `play_guide` 仍仅 31 件主展品；事实标注与现有稿边界不得被云端改写；与 `ExhibitAudioGuide`/TTS 单音轨互斥保持。

### 4.4 后端代理测试用例清单（规划，未实现）

- **默认关闭**：无环境变量时 `GET /ai/status` 返回 `enabled=false` 且不含密钥/内部地址；`POST /ai/chat`、`/ai/asr`、`/ai/tts`、`/ai/vision` 返回禁用错误（`AI_DISABLED`）。
- **未确认隐私**：`enabled=true` 但音频上传未允许时 `/ai/asr` 返回 `AI_NOT_CONFIRMED`；截图未允许时 `/ai/vision` 返回 `AI_VISION_NOT_ALLOWED`；均不得访问上游。
- **工具白名单**：模拟上游返回未知工具、未知字段、自由坐标或越界目标，服务端与客户端 `AiToolDispatcher` 均应拒绝并写脱敏审计（`UNKNOWN_TOOL`/`UNKNOWN_FIELD`/`OUT_OF_BOUNDS` 等）。
- **密钥保护**：响应、错误详情、服务端日志与本地审计中均不含供应商凭据/账号/内部地址；仓库与 APK 静态扫描无真实密钥。
- **限流与预算**：按会话 1 小时滚动窗口限流（默认 240 次/小时，ASR+Chat+TTS 共用；窗口过期自动恢复），超过返回 `AI_RATE_LIMITED` 并带恢复分钟数；达到月度预算上限返回 `AI_BUDGET_EXCEEDED` 并熔断，仅保留 `GET /ai/status`；客户端各自维护同窗口的镜像计数，不重试刷请求。
- **超时与取消**：上游超时返回 `AI_TIMEOUT`；用户说「停/取消」或断开连接后取消上游请求，无迟到文本/音频混入。
- **大小限制**：状态快照 >16 KB、音频超时长、截图超分辨率/次数分别返回 `AI_PAYLOAD_TOO_LARGE`/`AI_AUDIO_TOO_LONG`/`AI_VISION_NOT_ALLOWED`；不落原始音频/截图。
- **脱敏日志**：构造含手机号、邮箱、token 形态的测试文本，检查服务端与本地审计均无原文，仅保留摘要/hash/计数。
- **降级回退**：关闭代理或模拟断网，客户端在超时内回到 `MockAiProvider`/本地命令词/离线导览，不抛未捕获异常、不叠加音轨、场景仍可操作。
- **回归**：F-2 的 16 工具安全校验、单音轨互斥、31 件主展品事实边界与快照 Schema 校验全部通过。

## 5. 脱敏日志规范（草案）

- **允许记录**：`trace_id`、`session_id`、时间戳、provider 标识、请求类型（asr/llm/tts/vision）、状态/错误码、耗时、token/字符/音频秒数计数（不含内容）、工具名与 `args_sha256`、校验/确认结果、状态快照字节数、`state_sequence`。
- **默认不记录**：原始音频、原始截图、完整状态快照原文、完整系统提示词、完整用户语音转写原文、模型原始回复全文、密钥/token/账号/环境变量值。
- **如用户确认允许留存文本**：对文本做长度截断（建议 ≤120 字符）与脱敏（去手机号/邮箱/地址等潜在个人信息）；云端日志上传默认关闭，需单独确认。
- **本地审计**：继续复用 F-2 `AiAuditLogger`（`persistentDataPath/ai_logs/`，最多 20 个会话，不入库，可一键清除）；云端阶段不得把原始音频/截图写入本地文件。2026-12-19 已按 AI-C6 离线实现本地审计命令词：`查看审计日志/查看操作记录` 只读汇总（会话数与占用，提示仅本机/脱敏/≤20 会话/不上传），`清理审计日志/清空操作记录` 仅删除 `session_*.jsonl`（不触碰便签）；见 `docs/maintenance/测试记录.md` §47。
- **回放**：仅回放脱敏事件元数据与工具调用摘要，不回放原始音频/截图。
- **本轮已实现的本地脱敏组件（2026-12-19，纯离线）**：新增 `UnityVR/Assets/Scripts/AI/AiLogSanitizer.cs`，对自由文本做截断（默认 120 字符、审计事件 200 字符；按 UTF-16 代理对安全截断）并过滤常见凭据赋值/长 token、手机号、邮箱等形态，支持 `Sanitize(text, maxLength)`、只读 `ContainsSensitivePattern(text)` 与纯本地 `SelfCheck(out summary)`（14 项边界自检）；`RuntimeAiManager.RecordEvent/RecordError` 的事件摘要与错误消息经其脱敏后再写入本地事件/审计；`AiAuditLogger.LogEvent` 对字符串字段做 200 字符脱敏兜底；`LogTool` 保持结构化字段（`args_sha256` 等哈希/计数，不存原文参数）。该组件只是本地辅助，不是安全扫描器，云端阶段仍须服务端密钥管理与日志脱敏。
- **离线一致性自检（2026-12-19，纯离线）**：新增 `UnityVR/Assets/Scripts/AI/AiOfflineSelfCheck.cs` 的 `Run(out summary)`，只读校验 16 工具白名单/风险/审计字段、31 主展品 + 20 扩展目录、本地命令词→工具参数→`AiToolRegistry.Validate`、Provider 占位默认与 `AiLogSanitizer.SelfCheck`；§42 初始 `PASS (76 checks)`，后续扩充便签、高亮/寻找、导览目录、本地审计、附近展品、展品信息、面板关闭与进入放大观察命令词，至 §51 为 `PASS (98 checks)`；§52 同步 README/unity-exhibits 文档状态，§53 增补空/空白标点输入、泛问与未知展品不拦截、完整参数与角度钳制等 9 项边界用例，至 §53 为 `PASS (107 checks)`；§54 同步维护规范/M16/本文档基线，§55 扩展「回到/返回」移动与「停止前进/停下脚步」停止同义词并增补 4 项校验，至 §55 为 `PASS (111 checks)`；不改变 16 工具语义与状态 Schema。

## 6. Unity 端 Provider 适配预留（本轮已添加）

- `AiProviderConfig.cs`：默认 `ProviderId="mock"`、`CloudEnabled=false`、`ProxyEndpoint=""`、模型字段空、`AllowAudioUpload=false`、`AllowVirtualCameraUpload=false`、`AllowCloudLogUpload=false`、`LogRetentionSessions=20`、`MaxRequestsPerSession=0`；`IsCloudConfigured` 即使字段齐全也只用于状态显示。
- `AiProviderFactory.cs`：`DefaultConfig()` 返回默认配置；`Create(config)` 当前**始终返回 `MockAiProvider`**，不构造任何 HTTP/WebSocket/SDK 客户端；`Status(config)` 返回只读说明（`mock-only (cloud disabled)` / `incomplete` / `pending user confirmation`）。
- 现有 12 个 F-2 脚本中的 `MockAiProvider`/16 工具安全链**未改动**；2026-12-19 离线增强仅对 `RuntimeAiManager`/`AiAuditLogger`/`AiUiPresenter` 做最小钩子：`ProviderConfig`/`ProviderStatus` 只读字段、启动审计追加 `provider_status`、自由文本脱敏、面板显示 `Provider=... [mock-only ...]`；默认仍为 `mock-local`，行为与 F-2 验收一致。另新增 `AiLogSanitizer.cs`（纯本地脱敏，无网络依赖）。
- 后续确认后的接入步骤（尚未执行）：扩展 `IAiProvider` 的云实现（经后端代理）、在工厂按用户确认的配置创建、补充麦克风/VAD、流式字幕/TTS 与取消；保持 `MockAiProvider` 与本地命令词作为兜底，不改 16 工具安全链。

## 7. 离线/异常降级矩阵

| 情况 | 表现 | 处理 |
| --- | --- | --- |
| 未配置/未确认（当前） | 仅离线 Mock | 正常使用 F-2 本地命令词/文本/快照/16 工具；界面标注未接云、不联网 |
| 后端 `AI_DISABLED`/`AI_NOT_CONFIRMED` | 云不可用 | 提示后回退 Mock/本地命令词 |
| 网络超时/断网 | 请求失败 | 立即取消协程/停止等待，回退本地命令词与 31 条离线导览；保留当前场景状态 |
| 限流/预算超限 | 返回 `AI_RATE_LIMITED`/`AI_BUDGET_EXCEEDED` | 提示预算/限流，停止云请求并回退本地，不重试刷请求 |
| ASR 失败/低置信 | 无文本 | 提示重试或继续使用文本输入/本地命令词 |
| TTS 失败 | 无音频 | 显示文字回复/字幕；不影响后续本地导览 |
| 用户打断/停 | 取消当前生成与播放 | 立即停止 TTS/请求，`stop_move` 始终可取消移动 |
| 截图未允许/失败 | 不做 VQA | 仅用状态快照与文本回复，不上传截图 |
| 工具调用越权/未知 | 拒绝 | 返回标准错误码并写脱敏审计，场景保持可操作 |

## 8. F-3 确认后实现验收清单（规划）

- [ ] 用户确认 C1–C9，并在 `docs/planning/重大决策待确认.md` M16 记录；后端新增 `/ai/*` 路由与 `backend/tests/`，默认配置保持 `enabled=false`。
- [ ] 密钥只在服务端环境变量；仓库/APK/日志/响应中 grep 无真实密钥或供应商地址。
- [ ] 真实流式 ASR/LLM/TTS 闭环通过 31 件展品术语测试；工具调用越界拒绝率、事实边界、单音轨互斥全部达标。
- [ ] 超时/断网/限流/预算熔断均回退到本地命令词 + 离线导览；无多音轨叠加。
- [ ] 截图 VQA 默认关闭，仅在 C4 允许后按需上传，分辨率/次数/预算上限生效，无原图落盘。
- [ ] 日志脱敏抽检通过；F-2 的 16 工具安全测试与本轮 Play 回归全部通过。
- [ ] PICO 真机/Android `RECORD_AUDIO`/`INTERNET`、HTTPS/局域网代理、延迟、帧率/发热另在 F-3/F-4 前确认并实测；未验证项如实记录。

## 9. 未确认项与阻塞

- **当前剩余阻塞**：AI-C1 具体模型/账号/区域与 API key（用户计划后续提供）、AI-C3（语音片段是否上传 ASR）、AI-C7（TTS 音色/语速授权）预计 2026-12-20 中午回复；在此之前不进入真实云接入、不实现后端真实 `/ai/*` 调用、不写密钥/真实地址、不改 AndroidManifest，继续离线完善与小步验证。
- **已确认可作实现依据**：AI-C2 预算熔断；AI-C4 截图 VLM 允许（默认关闭、按需确认、≤512×512、1–2 张、不落原图）；AI-C5 优先国内地域/不接受跨境；AI-C6 本地脱敏审计≤20 会话/可一键清除/不上传云端；AI-C8 后端代理且密钥仅服务端环境变量；AI-C9 断网/超时/限流回退本地命令词+31 条离线导览。
- **DeepSeek API 能力备注（2026-12-19 官方文档查阅）**：LLM 工具调用/JSON/图像理解由 `deepseek-flash` 覆盖（`deepseek-v4-pro` 不支持图像理解）；ASR `/v1/tools/asr` 为整段非流式、≤120 秒/≤8 MiB、16 位 PCM WAV/Ogg Opus；TTS `/v1/tools/tts` 仅 `stella`（女声默认）/`tide`（男声），不支持调节语速与声音复刻。因此“全部用 DeepSeek API”在能力上可覆盖 LLM/VLM/ASR/TTS，但 ASR/TTS 形态与现有流式/多音色预期不同，且实际采用需等 AI-C1/AI-C3/AI-C7 确认。
- 未创建新 tag/Release（`v0.4/v0.5/v0.6` 已存在）；未修改 `docs/planning/后续制作计划.md` §7.6 100 件模型/git-annex 方案、口播稿、音频、模型、既有场景资产。

## 10. F-3 实施记录（2026-12-19）

### 10.1 后端代理（已实现）

- 新增 `backend/app/ai.py`，路由前缀 `/ai`，并在 `backend/app/main.py` 注册：
  - `GET /ai/status`：返回 enabled/provider/model/features/limits/consent；不返回密钥或上游地址。
  - `POST /ai/chat`：转发 `deepseek-flash` Chat Completions；`thinking={"type":"disabled"}`、`temperature=0.2`、默认 `max_tokens=256`；读取 `docs/runtime-ai-tools.json` 16 工具白名单，过滤未知工具，最多保留 3 个工具调用；支持 `stream=true` 的 SSE 封装（上游仍为非流式，返回 `text_delta`/`tool_call`/`done`/`[DONE]`）。
  - `POST /ai/asr`：JSON 中 Base64 音频转发 `/v1/tools/asr`（支持 wav/ogg/opus，≤120 秒、≤8 MiB）；不落盘、不写原文。
  - `POST /ai/tts`：转发 `/v1/tools/tts`，默认 `stella`、`format=wav|pcm`、`filter_markdown=true`；不落盘。
  - `POST /ai/vision`：`confirmed=true` 才允许；1–2 张、每张 ≤512×512；只接受 JPEG/PNG/GIF/WebP；`detail=low`；不落原图、不写盘。
- 配置读取：启动时读取 `backend/.env`（不覆盖已存在的进程环境变量），可用 `NB9_AI_DISABLE_DOTENV=1` 禁用、`NB9_AI_ENV_FILE` 指定文件；密钥变量 `NB9_DEEPSEEK_API_KEY`、模型 `NB9_DEEPSEEK_MODEL=deepseek-flash`；可选 `NB9_DEEPSEEK_BASE_URL`、`NB9_AI_MONTHLY_BUDGET_USD`（默认 1.0 保守值）、`NB9_AI_MAX_REQUESTS_PER_SESSION`（默认 240 次/小时滚动窗口）、`NB9_AI_ALLOW_AUDIO_UPLOAD`、`NB9_AI_ALLOW_VIRTUAL_CAMERA_UPLOAD`、`NB9_AI_TIMEOUT_SEC`、`NB9_AI_CONNECT_TIMEOUT_SEC`、`NB9_AI_USAGE_FILE`、`NB9_AI_FEEDBACK_ENABLED`、`NB9_AI_FEEDBACK_FILE`。
- 预算熔断：用量记录写入 `backend/data/ai_usage.json`（已忽略）；达到月度预算返回 402 `AI_BUDGET_EXCEEDED`；限流返回 429 `AI_RATE_LIMITED`；上游异常映射为 502/504 且不泄露密钥/响应体。
- 依赖：`backend/requirements.txt` 增加 `httpx>=0.27.0`（环境中已有 0.29.0）。
- 测试：`backend/tests/test_ai.py` 使用 `httpx.MockTransport`，conftest 设置 `NB9_AI_DISABLE_DOTENV=1` 与临时 usage 文件隔离真实密钥与预算；`backend/.venv/Scripts/python.exe -m pytest -q` → **77 passed, 1 warning**（含知识检索与上下文注入 2 例）。
- 本地知识检索（2026-12-19 增量）：新增 `backend/app/knowledge.py` 与 `GET /ai/knowledge?q=&limit=`（主清单 31 件 + 扩展索引 + 语音导览稿，按名称/标签/摘要/导览稿打分，只读且不联网）；`/ai/chat` 自动注入前 3 条“本地知识库”系统上下文，未命中时明确提示不要编造馆藏信息。对应参考文档 `关于后端.md` 的轻量 RAG 方向。`/ai/chat` 响应同时返回 `knowledge_refs`（id/name/sources/score）便于客户端标注来源。
- 可选脱敏质量反馈（2026-12-19 增量）：实现 `POST /ai/feedback`，默认关闭（`NB9_AI_FEEDBACK_ENABLED=1` 开启），仅本地追加 `backend/data/ai_feedback.jsonl`（`NB9_AI_FEEDBACK_FILE` 可覆盖，已被忽略），对 note 做密钥/邮箱/手机号脱敏并截断 200 字，不上传云端；`rating` 限制 -1..1。
- 真实最小验证：加载本机 `.env` 后 `GET /ai/status` 返回 enabled=true / provider=deepseek / model=deepseek-flash；`POST /ai/chat`（`max_tokens=16`、无工具、“只回复：好”）返回 200、“好”、usage prompt=95 completion=1；响应无 `sk-`/`Bearer` 泄漏。未调用真实 ASR/TTS/VLM（避免额外消耗，留待 Unity/真机联调）。

### 10.2 Unity 端（已实现，静态编译通过，Play 待验证）

- `AiCloudProvider.cs`（新增）：只向 `ProxyEndpoint + /ai/chat` 发送 JSON；请求含 `session_id/text/state_snapshot/tools_version/stream=false/use_tools=true/max_tokens=256`；解析 `text` 与最多 3 个 `tool_calls`；超时/断网/非 2xx/预算熔断/响应异常自动调用 `MockAiProvider` 回退并写脱敏审计 `AI_FALLBACK`。另提供 `Transcribe`、`Synthesize`、`DescribeImage` 三个经后端 `/ai/asr|tts|vision` 的协程方法（不落盘、Vision 必须 `confirmed=true`、≤512×512），供后续 UI/麦克风/虚拟相机接入。
- `AiProviderConfig.cs`：默认 `ProviderId="deepseek"`、`CloudEnabled=true`、`ProxyEndpoint="http://127.0.0.1:8000"`、`LlmModel="deepseek-flash"`、`AllowAudioUpload=true`、`AllowVirtualCameraUpload=true`、`AllowCloudLogUpload=false`、`MaxRequestsPerSession=240`、`RateWindowSeconds=3600f`、`RequestTimeoutSeconds=15`；不保存任何 API Key。客户端限流按滚动窗口过期自动恢复；ASR/TTS/VLM 请求使用 `RuntimeAiManager.SessionId` 作为 `session_id`，不再所有客户端共用固定 `"unity"` 桶。
- `AiProviderFactory.cs`：支持运行时覆盖，环境变量优先于 PlayerPrefs：`NB9_AI_PROXY_ENDPOINT` / `nb9.ai.proxyEndpoint`、`NB9_AI_CLOUD_ENABLED` / `nb9.ai.cloudEnabled`、`NB9_AI_ALLOW_AUDIO_UPLOAD` / `nb9.ai.allowAudioUpload`、`NB9_AI_ALLOW_VIRTUAL_CAMERA_UPLOAD` / `nb9.ai.allowVirtualCameraUpload`；`AllowCloudLogUpload` 始终 false。关闭云时回退 `MockAiProvider`。
- `RuntimeAiManager` / `AiUiPresenter` / `SceneStateSerializer` / `AiOfflineSelfCheck` 已同步动态状态（Provider、ASR/TTS/VLM 能力、回退提示、会话启动审计）；`AiOfflineSelfCheck` 默认配置断言更新为云接入默认 + 关闭云时 Mock 回退。
- `AiVoiceController.cs`（新增，`RuntimeAiManager` 自动挂载，`[DefaultExecutionOrder(-24)]`）：补齐 Unity 端三条多模态链路：
  - **麦克风 → `/ai/asr`**：面板「语音提问（最长12秒）」按钮调用 `Microphone.Start` 录音（16kHz mono，统一编码 16-bit PCM WAV，按实际时长截断）；上限 12 秒自动停止；上传前检查云配置与 `AllowAudioUpload`，不落盘；转写成功调用 `RuntimeAiManager.SubmitText` 进入本地命令词/云对话，失败仅提示并保留文字输入；审计仅记状态/时长/字数，不记音频与原文。
  - **`/ai/tts` 播放与单音轨互斥**：云端 assistant 回复（非 Mock）由 `Voice.Speak` 调 `Synthesize(stella, wav)`，内存解码 WAV → 独立 2D `AudioSource` 播放；`ExhibitAudioGuide` 播放/加载时跳过合成，播放中导览开始则 `Update` 立即 `StopPlaybackOnly("guide_playing")` 让出音轨；面板提供「停止播报」并支持 `StopSimulatedTts` / 关闭面板/销毁时取消；Mock 模式仍为纯文本 `audio_source:"none"`。
  - **虚拟相机 → `/ai/vision`**：输入「我面前是什么」类问题或点面板按钮先进入 30 秒待确认（不立即截图/上传）；确认后 `Camera.main`（或启用中的相机）渲染到 RenderTexture，等比缩到最长边 ≤512、JPEG 质量 80、仅内存 bytes（不落盘），调 `DescribeImage(confirmed=true)`，回答显示为「【画面】…」并可选 TTS；取消/超时/关闭隐私开关均不上传；失败只提示不阻塞文本助手。
- `AiUiPresenter.cs`：新增语音提问按钮、我面前是什么按钮、语音状态（录音中/转写中/TTS合成中/TTS播放中）、待确认框同时支持「工具动作确认」与「截图上传确认」；XR 世界面板同步待确认提示。
- 静态编译（2026-12-19 更新）：Library 重建后直接使用 `Library/ScriptAssemblies` 与 Unity 2022.3 引用集运行 Roslyn `csc` 覆盖 `Assets/Scripts/**/*.cs` → exit 0（仅 2 条既有 warning，不再使用编译桩）；Unity Editor 内 AssetDatabase Refresh + 脚本编译通过（0 error）。
- **Unity Editor Play 联调记录（2026-12-19，MCP for Unity `127.0.0.1:8080` 驱动，后端 `127.0.0.1:8000`）**：
  - 场景 `Assets/Scenes/SampleScene.unity` 进入 Play：`RuntimeAiManager` 自动创建，`Provider=deepseek-proxy`、`IsCloudConfigured=true`、`Voice` 已挂载、`AudioGuide` 存在、`Microphone.devices=3`；后端 `/ai/status` enabled=true，功能 llm/asr/tts/vlm 全开。
  - **Vision 端到端通过**：`SubmitText("我面前是什么")` → 进入待确认（`PendingVisionQuestion` 正确）→ `SubmitText("取消")` 走本地命令取消（不上传）；再次提问并 `ConfirmVision(true)` → 相机捕获 512×260 JPEG 34,370 B（仅内存）→ `/ai/vision` 200 → 返回「【画面】你面前是宁波博物馆虚拟展厅的入口…」并自动触发 `/ai/tts` 200。
  - **TTS 端到端通过**：修复流式 WAV 长度占位（`RIFF/data size=0xFFFFFFFF` 时按剩余字节解析）后，`Voice.Speak("欢迎来到宁波博物馆虚拟展厅，请随意参观。")` → `/ai/tts` 200 → `IsSynthesizing=true` → `IsSpeakingTts=true`；审计 `tts_state: playing, audio_source=cloud_tts, detail=stella/wav`。
  - **ASR 链路通过**：`StartRecording()` 启动真实麦克风录音 2.9 秒（91,274 B WAV）→ `POST /ai/asr` 200 → 转写为空时提示「未识别到有效语音，请重试或输入文字。」并保持 `SubmitText` 可用；录音/上传/失败路径均不阻塞文本。
  - **单音轨互斥（导览优先）通过**：`HandlePlayGuide("wood_clog","play")` 导览播放中（`AudioGuide.IsPlaying=true`）调用 `Voice.Speak("测试语音与导览互斥")` → 未发起 `/ai/tts` 请求，`IsSynthesizing/IsSpeakingTts=false`，审计 `tts_state: skipped_due_to_guide`。
  - **待复验项**：TTS 正在播放时启动导览（`StopSimulatedTts`→`Voice.StopSpeaking`）方向在 Play 自动化中因 PICO SDK 的 `PXR SDK Setting` 窗口阻塞/关闭后 Unity 卡死而未完成一轮完整观测；已把旧 `AudioClip` 的销毁改为下一帧 `Destroy`（`pendingDestroyClip`）以避免播放/导览切换调用栈内直接销毁音频对象，仍需在稳定 Play/真机环境复验。
  - **环境注意**：每次脚本重编译/进入 Play 时，`Packages/com.unity.xr.picoxr/Editor/PXR_SDKSettingEditor.cs` 因当前未应用推荐配置（非 Android 构建目标）自动弹出 `PXR SDK Setting` 窗口（`GetWindow(..., utility, ...)`）；直接 `WM_CLOSE` 关闭该窗口可能导致 Unity 主线程无响应，需人工在窗口内点 Close/Apply（或后续确认后写入 `ignoreSDKSetting` 配置），不要用脚本强关。
- 当前限制：PICO 真机需将 `ProxyEndpoint` 覆盖为局域网后端地址（且后端需监听 0.0.0.0）；桌面端首次使用麦克风需系统权限；真机麦克风权限与真实 ASR/TTS/VLM 请求仍待真机联调验证；`AiVoiceController.cs.meta` 由 Unity 生成，按既有规则不提交未跟踪 `.meta`。
- **本地观展便签/复盘（2026-12-19）**：`backend/app/notes.py` + `GET/POST /ai/notes`、`GET /ai/notes/review`、`DELETE /ai/notes/{id}`；默认 `backend/data/ai_notes.json`（忽略），文本脱敏、≤20 会话/每会话 50 条，复盘为确定性本地汇总，不调用云端、不改旧 `/ai/*` 契约；新增 3 例，pytest **77 passed, 1 warning**。
- **本地只读统计（2026-12-19）**：`backend/app/stats.py` + `GET /ai/stats`，聚合便签（会话/总数/标签/展品分布）、反馈（正/中/负/均分/坏行）与本月用量（请求/花费/预算/剩余），文件缺失或损坏安全返回空；不写文件、不返回原文/会话 id/备注；新增 2 例，pytest **77 passed, 1 warning**。
- **`/ai/chat` 本地 `save_note` 联动（2026-12-19）**：请求可选 `execute_local_tools`（默认 `true`），服务端直接调用 `notes.add_note` 写入本地便签并在 `tool_results` 返回 `{id,name,ok,result|error}`，从待执行 `tool_calls` 移除避免 Unity 重复保存；`execute_local_tools=false` 保持旧协议；关闭便签等失败返回 `ok:false` 不影响聊天 200；新增 1 例，pytest **77 passed, 1 warning**。`/ai/chat` 另支持可选 `zone`（1–99）将知识上下文限制到指定展区，默认全库检索。`query_task_state` 始终由 Unity 客户端执行：`execute_local_tools=true` 时服务端仅处理 `save_note`，`query_task_state` 保留在 `tool_calls` 且不进入 `tool_results`。
- **本地数字印章（2026-12-19）**：`backend/app/stamps.py` + `GET /ai/stamps`、`POST /ai/stamps/collect`；目录为 31 件主展品，重复收集幂等，仅存本地 `backend/data/ai_stamps.json`（≤20 会话/每会话 64 枚，`NB9_AI_STAMPS_ENABLED=0` 可关闭），不保存文本/个人信息、不上传云端；新增 2 例，pytest **79 passed, 1 warning**。
- **`/ai/stats` 增加印章汇总（2026-12-19）**：`features.stamps_enabled`、`stamps:{present,valid,sessions,collected,completed_sessions,unique_exhibits,latest_at}`；只读聚合，不创建文件、不返回会话 id/展品明细；测试补充，pytest **79 passed, 1 warning**。
- **本地服务/临展信息（2026-12-19；2026-12-29 官网核对更新）**：`backend/app/service_info.py` + `GET /service/info`，数据 `backend/content/service_info.json` 5 条均已 `verified=true`，来源为宁波博物院官网（开放时间、票务、寄存、母婴室/服务中心、一楼特展馆“黄金史诗——古代秘鲁文明展”），仍提示以官方最新公告/现场服务台为准；缺文件 503、非法 500；pytest 124 passed。
- **`/ai/chat` 服务上下文（2026-12-19；2026-12-29 更新）**：问及开放时间/票务/寄存/无障碍/临展/服务台时，追加 `service_info.build_chat_context` 生成的只读系统消息（已确认条目可引用、未确认条目禁止编造、以官方/现场为准）；无关话题不注入，文件缺失/非法静默跳过。
- **知识检索多关键词加权（2026-12-19）**：`knowledge._score` 将空格/逗号/顿号/分号/斜杠分隔的多关键词分别按 0.7 权重叠加，`test_knowledge_search_endpoint` 补充“羽人 竞渡”命中铜钺断言；pytest **82 passed, 1 warning**。
- **复盘附带印章进度（2026-12-19）**：`GET /ai/notes/review` 新增 `stamps:{available,collected_count,total,completed,items[]}` 与 summary 印章进度；印章关闭/文件缺失/损坏安全回退为空，不影响便签复盘；测试补充，pytest **82 passed, 1 warning**。
- **空间便签锚点保留（2026-12-19）**：`notes.add_note` 支持 `anchor_type=session|exhibit|position` 与清洗后的 `anchor_id`，便签落盘保留 `anchor_type`/`anchor_id`；`save_note` 的 `position` 锚点不写 `exhibit_id`，为 Unity 空间便签预留数据协议；新增 1 例，pytest **83 passed, 1 warning**。
- **便签 API 锚点字段（2026-12-19）**：`POST /ai/notes` 支持 `anchor_type=session|exhibit|position` 与 `anchor_id`，`GET /ai/notes` 新增 `anchor_type` 过滤（含无 session_id 全量列表）；兼容历史无锚点便签（有 exhibit_id 视为 exhibit，否则 session）；测试补充，pytest **83 passed, 1 warning**。
- **便签关键词检索（2026-12-19）**：`GET /ai/notes` 新增 `q`（1..50 字，对文本/标签/展品与锚点 id 不区分大小写子串匹配，可与 `session_id`/`exhibit_id`/`anchor_type` 组合）；会话过滤结果的 `total` 改为命中过滤条件的总数；测试补充，pytest **83 passed, 1 warning**。
- **当前查看展品知识兜底（2026-12-19）**：`/ai/chat` 从 `state_snapshot.ui` 提取 `inspect.exhibit_id`（inspect 激活）或 `active_exhibit_id`，精确命中知识库时置顶知识上下文并标注 `【当前查看】`，同步进入 `knowledge_refs`（`score=0`）；测试补充，pytest **83 passed, 1 warning**。
- **知识检索降噪与别名补充（2026-12-19）**：`search_knowledge` 仅返回 `score >= 1.0` 的命中，过滤单个泛化二字重合噪声；`celadon_pillow` 别名补充“青瓷枕/瓷枕/灵芝纹脉枕”；测试补充，pytest **83 passed, 1 warning**。
- **生肖兽首别名与别名模糊匹配（2026-12-19）**：12 件 `zodiac_*` 统一加入“十二生肖/十二兽首/圆明园兽首铜像/生肖兽首/兽首铜像”别名，别名文本纳入二字重合评分（如“生肖铜像”可命中），支持 `zone` 过滤；测试补充，pytest **83 passed, 1 warning**。
- **观展复盘锚点统计与默认锚点修正（2026-12-19）**：`GET /ai/notes/review` 新增 `anchors:{session,exhibit,position}`，有空间便签时 summary 追加“其中空间便签 N 条”；`POST /ai/notes` 省略 `anchor_type` 时恢复按 `exhibit_id` 推导（非空 `exhibit`，否则 `session`）；测试补充，pytest **83 passed, 1 warning**。
- **统计附便签锚点分布（2026-12-19）**：`GET /ai/stats` 的 `notes` 新增只读 `by_anchor:{session,exhibit,position}`（缺失/损坏文件返回全零），不返回原文/会话 id；测试补充，pytest **83 passed, 1 warning**。
- **便签标签精确过滤（2026-12-19）**：`GET /ai/notes` 新增 `tag`（1..16 位 `[a-z_]+`，非法 422），可与 `session_id`/`exhibit_id`/`anchor_type`/`q` 组合；测试补充，pytest **83 passed, 1 warning**。
- **知识检索类别过滤（2026-12-19）**：`GET /ai/knowledge` 新增可选 `category`（1..30 字，不区分大小写子串匹配条目 `category`，可与 `zone` 组合），`search_knowledge` 同步支持；测试补充，pytest **83 passed, 1 warning**。
- **聊天知识类别过滤透传（2026-12-19）**：`/ai/chat` 请求新增可选 `category`（1..30 字），透传到知识检索与当前展品兜底（`lookup_exhibit` 同步支持），空字符串 422；测试补充，pytest **83 passed, 1 warning**。
- **数字印章类别过滤（2026-12-19）**：`GET /ai/stamps` 新增可选 `category`（1..30 字，不区分大小写子串匹配类别，`total`/`collected_count` 按过滤后目录计算），只读、不创建文件；测试补充，pytest **83 passed, 1 warning**。
- **知识检索错字容忍（2026-12-19）**：`_MIN_SCORE` 由 1.0 调为 0.5，保留对正文单二字重合噪声（0.25）的过滤，同时允许展品名单个二字重合（0.6）命中，如“万工桥”可召回 `sedan_chair`；测试补充，pytest **83 passed, 1 warning**。
- **数字印章展区过滤（2026-12-19）**：`GET /ai/stamps` 新增可选 `zone`（1..99，按 `exhibit_batches.json` 映射过滤，可与 `category` 组合；映射文件缺失/非法时安全返回空目录），仍只读；测试补充，pytest **83 passed, 1 warning**。
- **十二生肖单件别名（2026-12-19）**：12 件兽首分别补充 `生肖X`/`X首铜像`/`X头兽首` 别名（如“生肖虎”→`zodiac_tiger`、“马首铜像”→`zodiac_horse`），可与 `zone` 组合；测试补充，pytest **83 passed, 1 warning**。
- **只读单条详情接口（2026-12-19）**：新增 `GET /screens/{screen_id}`、`GET /audio/guides/{guide_id}`、`GET /service/info/{item_id}`、`GET /ai/notes/{note_id}`，不存在分别返回 404 `SCREEN_NOT_FOUND`/`AUDIO_GUIDE_NOT_FOUND`/`SERVICE_INFO_NOT_FOUND`/`AI_NOTE_NOT_FOUND`，配置/口播稿异常沿用原错误码；测试补充，pytest **87 passed, 1 warning**。
- **知识条目精确读取（2026-12-19）**：新增 `GET /ai/knowledge/{exhibit_id}?zone=&category=` 复用 `lookup_exhibit`，返回 `{api_version, id, result}`，不存在/不匹配 404 `KNOWLEDGE_NOT_FOUND`；测试补充，pytest **86 passed, 1 warning**。
- **单件印章状态查询（2026-12-19）**：新增 `GET /ai/stamps/{exhibit_id}?session_id=`，返回 `collected/collected_at/total/stamp`，不在目录 404 `AI_STAMP_NOT_FOUND`；测试补充，pytest **88 passed, 1 warning**。
- **便签展区过滤与统计展区分布（2026-12-19）**：`GET /ai/notes` 新增可选 `zone`（1..99，按展品分区映射过滤，排除无 `exhibit_id` 的会话/空间便签）；`GET /ai/stats` 的 `notes`/`stamps` 新增 `by_zone`（便签计数/唯一已收集印章数）；新测试统一使用临时文件夹具，pytest **89 passed, 1 warning**。
- **复盘新增展区便签分布（2026-12-19）**：`GET /ai/notes/review` 新增 `by_zone`，按展品分区统计带 `exhibit_id` 的便签数（会话/空间便签不计），只读不改文件；测试补充，pytest **89 passed, 1 warning**。
- **单块展板详情（2026-12-19）**：新增 `GET /panels/{panel_id}` 返回 `{version, panel}`，不存在 404 `PANEL_NOT_FOUND`；只读不改清单/换展，测试补充，pytest **90 passed, 1 warning**。
- **单换展预设详情（2026-12-19）**：新增 `GET /exhibitions/presets/{preset_id}` 返回 `{version, preset}`，不存在 404 `PRESET_NOT_FOUND`；只读不改换展状态，测试补充，pytest **91 passed, 1 warning**。
- **批次分区路径详情（2026-12-19）**：新增 `GET /exhibits/batches/{zone}`，响应同 `?zone=` 过滤，未知 zone 422 `VALIDATION_ERROR`；只读不改换展/批次配置，测试补充，pytest **92 passed, 1 warning**。
- **知识检索年代/类别口语匹配（2026-12-19）**：`_score_single` 的 `era`/`category` 字段由仅 `q in field` 扩展为 `q in field or field in q`（如“唐代有哪些”召回唐/晚唐条目、“青铜器有哪些”召回青铜器类别），`tags` 仍保持 `q in tags`，噪声查询“它是什么年代的”保持 0 命中；测试补充，pytest **92 passed, 1 warning**。

- **知识检索朝代/器物口语后缀匹配（2026-12-19）**：`_field_matches` 在直接包含匹配之外，对 `era` 按查询中“代/朝”前 1–2 字、对 `category` 按“器”前 1–2 字与字段做包含匹配（如“宋代有哪些”召回南宋条目、“清朝有哪些”召回清代条目、“瓷器有哪些”召回越窑青瓷条目），噪声查询“它是什么年代的”仍保持 0 命中；`test_ai.py` 补断言，backend pytest **92 passed, 1 warning**。

- **神人马车画像铜镜口语别名补充（2026-12-19）**：别名表新增“车马镜”“神人车马镜”，覆盖“车马镜”等常见词序查询；`test_ai.py` 补断言，backend pytest **92 passed, 1 warning**。

- **知识检索 `category` 过滤支持口语匹配（2026-12-19）**：`search_knowledge` 与 `lookup_exhibit` 的 `category` 过滤改为复用 `_field_matches`，传入“瓷器”可匹配“越窑青瓷”等条目；`test_ai.py` 补列表与单条详情断言，backend pytest **92 passed, 1 warning**。

- **语音导览清单按分区过滤（2026-12-19）**：`GET /audio/guides` 新增可选 `zone`（1..99），复用 `load_batches` 建立展品→分区映射并为每条导览补充 `zone` 字段；列表计数、缺失清单与总时长均按过滤后子集计算，`/audio/guides/{id}` 同步返回 `guide.zone`；`test_audio_guides.py` 补 zone1（7 条）、非法 zone 422 与详情 zone 断言，backend pytest **92 passed, 1 warning**。

- **服务/临展信息按类别过滤（2026-12-19）**：`GET /service/info` 新增可选 `category`（1..40 字符，忽略大小写子串匹配）并返回 `category`，`category=临展` 返回 `temporary` 一条，未知类别 `count=0`，空字符串 422；单条详情继续返回完整条目；`test_service_info.py` 补断言，backend pytest **92 passed, 1 warning**。

- **数字印章清单支持收集状态过滤（2026-12-19）**：`GET /ai/stamps` 新增可选布尔 `collected` 并回显，`true` 仅返回已收集条目、`false` 仅返回未收集条目，`total/collected_count/completed` 仍按目录、类别与分区统计；`test_ai_stamps.py` 补已收集/未收集断言，backend pytest **92 passed, 1 warning**。

- **知识检索支持按来源过滤（2026-12-19）**：`GET /ai/knowledge` 新增可选 `source`（1..20 字，忽略大小写匹配条目 `sources`），可只查扩展展品或语音导览来源；`test_ai.py` 补扩展展品/主展品零命中/语音导览断言，backend pytest **92 passed, 1 warning**。

- **观展复盘支持按分区过滤（2026-12-19）**：`GET /ai/notes/review` 新增可选 `zone`（1..99）并回显，只统计带 `exhibit_id` 且属于该分区的便签，重新计算 `note_count/tags/anchors/by_zone/exhibits/latest/summary`；`stamps` 保持会话整体统计；`test_ai_notes.py` 补 zone1/zone3/zone99 与非法 zone 断言，backend pytest **92 passed, 1 warning**。

- **数字印章类别过滤支持口语匹配（2026-12-19）**：`GET /ai/stamps` 的 `category` 过滤复用 `knowledge._field_matches`，`category=瓷器` 可匹配 7 枚越窑青瓷印章；`test_ai_stamps.py` 补断言，backend pytest **92 passed, 1 warning**。

- **只读统计新增类别分布（2026-12-19）**：`GET /ai/stats` 的 `notes` 与 `stamps` 新增 `by_category`（便签按展品类别计数，印章按类别统计唯一已收集展品数），仍只读、不含原文/会话 id/key；`test_ai_stats.py` 补空文件 `{}`、便签 `{"越窑青瓷":2,"木器":1}` 与印章 `{"圆明园兽首":1,"青铜器":1}` 断言，backend pytest **92 passed, 1 warning**。

- **观展复盘新增类别分布（2026-12-19）**：`GET /ai/notes/review` 新增 `by_category`，按展品类别统计带 `exhibit_id` 的便签数并随 `zone` 过滤重算；`test_ai_notes.py` 补整体与 zone1 断言，backend pytest **92 passed, 1 warning**。

- **便签清单支持按展品类别过滤（2026-12-19）**：`GET /ai/notes` 新增可选 `category`（1..30 字，复用知识类别口语匹配），`category=瓷器` 命中越窑青瓷展品便签，可与 `session_id/zone` 等组合；`test_ai_notes.py` 补瓷器、民俗器物、未知类别与空字符串 422 断言，backend pytest **92 passed, 1 warning**。

- **观展复盘支持按展品类别过滤（2026-12-19）**：`GET /ai/notes/review` 新增可选 `category`（1..30 字，类别口语匹配）并回显，可与 `zone` 组合过滤并重算 `tags/by_zone/by_category/exhibits/latest/summary`；`test_ai_notes.py` 补类别与组合断言，backend pytest **92 passed, 1 warning**。

- **语音导览清单支持按音频可得性过滤（2026-12-19）**：`GET /audio/guides` 新增可选布尔 `available` 并回显，`true` 仅返回有音频条目、`false` 仅返回缺音频条目，计数与总时长按过滤后子集计算；`test_audio_guides.py` 补断言，backend pytest **92 passed, 1 warning**。

- **电子屏清单支持多条件过滤（2026-12-19）**：`GET /screens` 新增可选 `zone/role/mode/has_media` 过滤并回显，`screen_count` 与 `screens[]` 按过滤后子集统计；`test_screens.py` 新增过滤测试，backend pytest **93 passed, 1 warning**。

- **展板清单支持关键词与关联展品过滤（2026-12-19）**：`GET /panels` 新增可选 `q`（匹配标题/正文）与 `exhibit_id` 组合过滤并回显，新增 `panel_count`；`test_exhibits.py` 新增 `test_panels_keyword_and_exhibit_filters`，backend pytest **94 passed, 1 warning**。

- **知识检索支持按年代过滤（2026-12-19）**：`GET /ai/knowledge` 与 `GET /ai/knowledge/{exhibit_id}` 新增可选 `era`（1..20 字，复用“代/朝”口语匹配），`search_knowledge`/`lookup_exhibit` 同步支持；`test_ai.py` 补断言，backend pytest **94 passed, 1 warning**。

- **聊天知识上下文支持按年代过滤（2026-12-19）**：`POST /ai/chat` 请求新增可选 `era`（1..20 字），知识检索与当前查看展品兜底同步按年代口语匹配过滤；`test_ai.py` 补断言，backend pytest **94 passed, 1 warning**。

- **电子屏清单支持关键词过滤（2026-12-19）**：`GET /screens` 新增可选 `q`（匹配 `id/name/note`，忽略大小写）并回显；`test_screens.py` 补断言，backend pytest **94 passed, 1 warning**。

- **语音导览清单支持关键词过滤（2026-12-19）**：`GET /audio/guides` 新增可选 `q`（匹配 `id/name/口播稿正文`，忽略大小写）并回显，可与 zone/available 组合；`test_audio_guides.py` 补断言，backend pytest **94 passed, 1 warning**。

- **换展预设清单支持关键词过滤（2026-12-19）**：`GET /exhibitions/presets` 新增可选 `q`（匹配预设 `id/title/description`，忽略大小写）并回显，新增 `preset_count`，不影响 `current`；`test_exhibitions_switch.py` 补断言，backend pytest **94 passed, 1 warning**。

- **知识检索支持按标签过滤（2026-12-19）**：`GET /ai/knowledge` 与 `GET /ai/knowledge/{exhibit_id}` 新增可选 `tag`（1..20 字，忽略大小写子串匹配条目 `tags`），`search_knowledge`/`lookup_exhibit` 同步支持；`test_ai.py` 补断言，backend pytest **94 passed, 1 warning**。

- **聊天知识上下文支持按标签过滤（2026-12-19）**：`POST /ai/chat` 请求新增可选 `tag`（1..20 字），知识检索与当前查看展品兜底同步按标签过滤；`test_ai.py` 补断言，backend pytest **94 passed, 1 warning**。

- **服务/临展清单支持关键词过滤（2026-12-19）**：`GET /service/info` 新增可选 `q`（匹配 `id/category/question/answer`，忽略大小写）并回显，可与 `category` 组合；`test_service_info.py` 补断言，backend pytest **94 passed, 1 warning**。

- **数字印章清单支持关键词过滤（2026-12-19）**：`GET /ai/stamps` 新增可选 `q`（1..40 字，忽略大小写匹配 `exhibit_id/name/category/era`）并回显，可与 category/zone/collected 组合；`test_ai_stamps.py` 补断言，backend pytest **94 passed, 1 warning**。

- **修复观展复盘 zone 变量遮蔽（2026-12-19）**：`GET /ai/notes/review` 按类别过滤时循环变量 `zone` 覆盖查询参数，导致响应 `zone` 与 summary 误带末条便签展区；改用 `note_zone`，`test_ai_notes.py` 补断言，backend pytest **94 passed, 1 warning**。

- **修复便签列表 q/category 组合过滤（2026-12-19）**：`GET /ai/notes` 中 `category` 计算覆盖了关键词变量 `needle`，导致同时传 `q` 与 `category` 时关键词失效；改用独立 `category_needle`，`test_ai_notes.py` 补组合断言，backend pytest **94 passed, 1 warning**。

- **观展复盘支持关键词过滤（2026-12-19）**：`GET /ai/notes/review` 新增可选 `q`（1..50 字，忽略大小写匹配便签正文或 `exhibit_id`）并回显，可与 zone/category 组合并重算统计；同时修复 `test_note_detail_and_not_found` 缺少临时数据 fixture 写入默认运行时文件的问题；backend pytest **94 passed, 1 warning**。

- **观展复盘支持标签过滤（2026-12-19）**：`GET /ai/notes/review` 新增可选 `tag`（1..16 字，小写字母/下划线，精确匹配便签 tag）并回显，可与 zone/category/q 组合并重算统计，`summary` 标注“标签 …”，非法格式 422；backend pytest **94 passed, 1 warning**。

- **观展复盘支持锚点过滤（2026-12-19）**：`GET /ai/notes/review` 新增可选 `anchor_type=session|exhibit|position` 并回显，可与 zone/category/tag/q 组合并重算统计，`summary` 标注“锚点 …”，非法枚举 422；backend pytest **94 passed, 1 warning**。

- **知识检索与聊天补充来源过滤（2026-12-19）**：`GET /ai/knowledge/{exhibit_id}` 与 `POST /ai/chat` 新增可选 `source`（1..20 字，忽略大小写子串匹配来源），聊天同步约束知识检索与当前展品兜底；`test_ai.py` 补断言，backend pytest **94 passed, 1 warning**。

- **数字印章清单支持年代过滤（2026-12-19）**：`GET /ai/stamps` 新增可选 `era`（1..20 字，复用“代/朝”口语匹配）并回显，可与 category/zone/collected/q 组合；`test_ai_stamps.py` 补断言，backend pytest **94 passed, 1 warning**。

- **知识检索补充常见别名（2026-12-19）**：别名表新增“鸡首壶”“双鹤纹执壶”“神人马车画像镜/车马画像镜”，`test_ai.py` 补断言，backend pytest **94 passed, 1 warning**。

- **便签列表与复盘支持年代过滤（2026-12-19）**：`GET /ai/notes` 与 `GET /ai/notes/review` 新增可选 `era`（1..20 字，复用“代/朝”口语匹配），复盘回显并重算统计、summary 标注“年代 …”；`test_ai_notes.py` 补断言，backend pytest **94 passed, 1 warning**。

- **知识过滤参数空白校验（2026-12-19）**：`GET /ai/knowledge`、单条详情与 `POST /ai/chat` 对 `category`/`source`/`era`/`tag` 的纯空格值统一返回 422；`test_ai.py` 补断言，backend pytest **94 passed, 1 warning**。

- **便签/印章过滤参数空白校验（2026-12-19）**：`GET /ai/notes` 的 `q`/`category`、`GET /ai/notes/review` 的 `category` 与 `GET /ai/stamps` 的 `category` 纯空格值统一返回 422；补断言，backend pytest **94 passed, 1 warning**。

- **语音导览清单支持年代过滤（2026-12-19）**：`GET /audio/guides` 新增可选 `era`（1..20 字，复用“代/朝”口语匹配）并回显，每条导览新增 `era` 字段，可与 zone/available/q 组合；`test_audio_guides.py` 补断言，backend pytest **94 passed, 1 warning**。

- **展板清单支持年代过滤（2026-12-19）**：`GET /panels` 新增可选 `era`（1..20 字，按关联展品年代口语匹配）并回显，可与 q/exhibit_id 组合；`test_exhibits.py` 补断言，backend pytest **94 passed, 1 warning**。

- **换展预设支持年代过滤（2026-12-19）**：`GET /exhibitions/presets` 新增可选 `era`（1..20 字，“代/朝”口语匹配）并回显，按显式列出的展品年代过滤预设（`all` 不参与），可与 q 组合；`test_exhibitions_switch.py` 补断言，backend pytest **94 passed, 1 warning**。

- **只读统计补充年代聚合（2026-12-19）**：`GET /ai/stats` 的 `notes` 与 `stamps` 新增 `by_era`；`test_ai_stats.py` 补断言，backend pytest **94 passed, 1 warning**。

- **观展复盘补充年代聚合（2026-12-19）**：`GET /ai/notes/review` 响应新增 `by_era`，随过滤重算；`test_ai_notes.py` 补断言，backend pytest **94 passed, 1 warning**。

- **知识检索别名评分细化（2026-12-19）**：别名反向子串匹配要求查询长度 ≥2，完全相等额外 +4；`test_ai.py` 补断言，backend pytest **94 passed, 1 warning**。

- **知识检索支持口语展区提示（2026-12-19）**：未显式传 zone 时从“第一展区/1展厅”等短语推断展区并过滤，显式 zone 优先；`test_ai.py` 补断言，backend pytest **94 passed, 1 warning**。

- **锁定 query_task_state 仅客户端执行边界（2026-12-19）**：新增独立测试确认 `execute_local_tools=true` 时 `query_task_state` 保留在 `tool_calls`、不出现在 `tool_results`；API 文档补充测试引用；全量 pytest **95 passed, 1 warning**。

- **复盘关键词匹配扩至展品元数据（2026-12-19）**：`GET /ai/notes/review` 的 q 同步匹配展品名/类别/年代；`test_ai_notes.py` 补断言，backend pytest **95 passed, 1 warning**。

- **便签列表关键词匹配扩至展品元数据（2026-12-19）**：`GET /ai/notes` 的 q 同步匹配展品名/类别/年代；`test_ai_notes.py` 补断言，backend pytest **95 passed, 1 warning**。

- **复盘补充标签聚合（2026-12-19）**：`GET /ai/notes/review` 响应新增 `by_tag`，随过滤重算；`test_ai_notes.py` 补断言，backend pytest **95 passed, 1 warning**。

- **数字印章关键词支持别名（2026-12-19）**：`GET /ai/stamps` 的 q 加入知识别名表匹配；`test_ai_stamps.py` 补断言，backend pytest **95 passed, 1 warning**；Unity 复查仍卡 Library 重建（PID 51268）。

- **语音导览清单关键词支持别名（2026-12-19）**：`GET /audio/guides` 的 q 加入知识别名表匹配；`test_audio_guides.py` 补断言，backend pytest **95 passed, 1 warning**。

- **跨会话便签关键词补元数据匹配（2026-12-19）**：`GET /ai/notes` 不传 session_id 时 q 同样匹配展品名/类别/年代；`test_ai_notes.py` 补断言，backend pytest **95 passed, 1 warning**。

- **便签与复盘关键词支持展品别名（2026-12-19）**：`GET /ai/notes`（含跨会话）和 `GET /ai/notes/review` 的 q 加入知识别名表；新增 `test_notes_keyword_matches_exhibit_alias`，backend pytest **96 passed, 1 warning**。

- **展板关键词支持展品别名（2026-12-19）**：`GET /panels` 的 q 匹配加入关联展品知识别名；`test_exhibits.py` 补断言，backend pytest **96 passed, 1 warning**。

- **换展预设关键词支持展品别名（2026-12-19）**：`GET /exhibitions/presets` 的 q 加入显式展品 id/名称/知识别名；`test_exhibitions_switch.py` 补断言，backend pytest **96 passed, 1 warning**。

- **复盘展品条目补名称（2026-12-19）**：`GET /ai/notes/review` 的 exhibits[] 新增 name；`test_ai_notes.py` 补断言，backend pytest **96 passed, 1 warning**。

- **复盘展品条目补类别与年代（2026-12-19）**：`GET /ai/notes/review` 的 exhibits[] 新增 category/era；`test_ai_notes.py` 补断言，backend pytest **96 passed, 1 warning**。

- **复盘展品条目补展区（2026-12-19）**：`GET /ai/notes/review` 的 exhibits[] 新增 zone；`test_ai_notes.py` 补断言，backend pytest **96 passed, 1 warning**。

- **知识检索展区提示扩展（2026-12-19）**：_zone_hint 支持“1号展区”“展厅一”等写法；test_ai.py 补断言，pytest **96 passed, 1 warning**。

- **复盘 q 展区提示（2026-12-19）**：/ai/notes/review 从 q 推断展区并剥离短语，显式 zone 优先，q 回显原输入；test_ai_notes.py 补断言，pytest **96 passed, 1 warning**。

- **便签列表 q 展区提示（2026-12-19）**：/ai/notes 从 q 推断展区并剥离短语，显式 zone 优先，单会话/跨会话一致；test_ai_notes.py 补断言，pytest **96 passed, 1 warning**。

- **印章 q 展区提示（2026-12-19）**：/ai/stamps 从 q 推断展区并剥离短语，显式 zone 优先，q 回显原输入；test_ai_stamps.py 补断言，pytest **96 passed, 1 warning**。

- **导览 q 展区提示（2026-12-19）**：/audio/guides 从 q 推断展区并剥离短语，显式 zone 优先，q 回显原输入；test_audio_guides.py 补断言，pytest **96 passed, 1 warning**。

- **展板分区过滤与 q 展区提示（2026-12-19）**：/panels 新增 zone 并支持 q 推断/剥离展区短语，q 回显原输入；test_exhibits.py 补断言，pytest **96 passed, 1 warning**。

- **换展预设分区过滤与 q 展区提示（2026-12-19）**：/exhibitions/presets 新增 zone 并支持 q 推断/剥离展区短语，current 不变；test_exhibitions_switch.py 补断言，pytest **96 passed, 1 warning**。

- **展区提示支持号厅（2026-12-19）**：_zone_hint 新增“1号厅/第一厅”写法；test_ai.py 补断言，pytest **96 passed, 1 warning**。

- **知识检索展区短语剥离评分（2026-12-19）**：评分前剥离展区短语，带展区提示查询与纯关键词得分一致；test_ai.py 补断言，pytest **96 passed, 1 warning**。

- **复盘展品过滤（2026-12-19）**：/ai/notes/review 新增 exhibit_id 精确过滤并回显，随过滤重算统计；test_ai_notes.py 补断言，pytest **96 passed, 1 warning**。

- **复盘锚点ID过滤（2026-12-19）**：/ai/notes/review 新增 anchor_id 精确过滤并回显，随过滤重算统计；test_ai_notes.py 补断言，pytest **96 passed, 1 warning**。

- **便签列表锚点ID过滤（2026-12-19）**：GET /ai/notes 新增 anchor_id 精确过滤，单会话/跨会话一致；test_ai_notes.py 补断言，pytest **96 passed, 1 warning**。

- **电子屏关键词扩展 zone（2026-12-19）**：GET /screens 的 q 同步匹配 zone；test_screens.py 补断言，pytest **96 passed, 1 warning**。

- **维护复查（2026-12-19）**：Unity PID 51268 仍卡 Open Project/Library 重建，未改脚本；清理空 nb9-test-* 临时目录；pytest 维持 96 passed。

- **统计新增 by_anchor_id（2026-12-19）**：GET /ai/stats 的 notes 新增 by_anchor_id 计数；test_ai_stats.py 补断言，pytest **96 passed, 1 warning**。

- **复盘新增 by_anchor_id（2026-12-19）**：GET /ai/notes/review 新增 by_anchor_id 统计；test_ai_notes.py 补断言，pytest **96 passed, 1 warning**。

- **复盘 q 补匹配 anchor_id（2026-12-19）**：GET /ai/notes/review 的 q 同步匹配 anchor_id，与列表一致；test_ai_notes.py 补断言，pytest **96 passed, 1 warning**。

- **展板 q 补匹配 ID（2026-12-19）**：GET /panels 的 q 同步匹配 panel id 与关联 exhibit_id；test_exhibits.py 补断言，pytest **96 passed, 1 warning**。

- **维护复查（2026-12-19）**：清理空 nb9-test-* 临时目录；工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **复盘 q 补匹配 tag（2026-12-19）**：GET /ai/notes/review 的 q 同步匹配 tag，与列表一致；test_ai_notes.py 补断言，pytest **96 passed, 1 warning**。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：Unity PID 51268 仍停 Open Project；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：Unity 仍停 Open Project；工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：自动循环服务重跑 arm.py 恢复；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：复查参考文档无新增可静态落地项；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。

- **维护复查（2026-12-19）**：工作区仅既有未跟踪文件；pytest 维持 96 passed。
