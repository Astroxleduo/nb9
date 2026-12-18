# 运行时 AI 助手：F-3 云接入前置确认与后端代理设计（2026-12-19）

> 状态：**F-3 前置阶段（未确认，用户已表达供应商意向 DeepSeek）**。截至 2026-12-19，`docs/重大决策待确认.md` M16 与 `docs/runtime-ai-provider-comparison.md` §6 仍无完整 C1–C9 答复；用户补充（2026-12-19）：后续打算接入 **DeepSeek API**，等 AI 助手功能完善得差不多再接入，避免测试消耗过多 token，**预计明日（2026-12-20）再接**。因此当前仍按未确认路径执行：
> - **不接入任何真实云 API / ASR / LLM / TTS / VLM，不写密钥/账号/真实供应商地址，不发起外部网络请求，不修改 AndroidManifest 或权限**；
> - 只完成只读检查、后端代理接口/配置设计、脱敏日志规范、Unity 端 Provider 配置/工厂占位与离线降级说明；
> - 等用户按 §2 确认（包括 DeepSeek 接入方式/预算/隐私/代理）后再进入真实云接入实现（`docs/后续制作计划.md` §7.4 F-3）。

## 1. 前置确认结论（2026-12-19）

- **检查依据**：`docs/重大决策待确认.md` M16 当前写「F-3 待用户确认供应商/预算/隐私后推进」；`docs/runtime-ai-provider-comparison.md` §6 的供应商/账号、预算上限、音频上传、截图上传、数据地域、日志留存、音色授权、接入方式、离线兜底等确认项均未完整答复；**2026-12-19 用户补充：后续打算接入 DeepSeek API，等 AI 助手功能完善得差不多再接，避免测试消耗 token，预计明日（2026-12-20）再接**。
- **结论**：仍按未确认路径执行，保持 F-2 离线 Mock 与本地命令词/离线导览回退为默认运行形态；DeepSeek 仅记录为供应商意向，未写密钥/未配置真实地址/未发请求；接入前先完成 C2–C9（预算、音频/截图上传、日志留存、代理方式/密钥保管、ASR/TTS/VLM 搭配方案等）确认与离线功能完善。
- **已做的安全预留**：
  - Unity 新增 `UnityVR/Assets/Scripts/AI/AiProviderConfig.cs`（默认 `ProviderId="mock"`、`CloudEnabled=false`，端点与模型字段为空，音频/截图/云端日志上传确认位均 `false`）；
  - Unity 新增 `UnityVR/Assets/Scripts/AI/AiProviderFactory.cs`（无论配置如何，当前只返回 `MockAiProvider`；`Status()` 只读描述，不建立任何连接）；
  - 现有 F-2 的 12 个脚本与 4 处既有脚本钩子**未改动**，`RuntimeAiManager` 仍启动 `MockAiProvider`，行为与 §37 验收一致；
  - 后端未新增/修改任何路由或依赖（现有仍为 `/ping` 与 `/exhibits`、`/panels`、`/assets`、`/exhibitions` 等公开接口，无 AI 密钥配置）。

## 2. 进入真实云接入前必须由用户确认（等待答复）

> 本节 C1–C9 已同步到 `docs/重大决策待确认.md` 的 **AI-C1–AI-C9**（为避免与该文件「已确认」表的 C1–C8 冲突而加 `AI-` 前缀，内容一一对应）；用户可直接在那边按 AI-C1–AI-C9 回复。

| 编号 | 确认项 | 默认/建议 | 影响 |
| --- | --- | --- | --- |
| C1 | 云供应商与账号/区域 | **用户意向 DeepSeek API（2026-12-19，预计 2026-12-20 后接入，避免测试耗 token）**；具体模型/账号/区域及 ASR/TTS/VLM 是否搭配其他供应商待确认 | LLM/工具调用适配器与协议；其他能力搭配 |
| C2 | 月度预算上限与超限策略 | 设月度上限，耗尽/超限自动停止云请求并回退本地 | 代理计费熔断、配额字段 |
| C3 | 是否允许语音片段上传云端 ASR | 默认允许短句流式上传、不留存原始音频；需明确提示 | 麦克风链路与权限/隐私提示 |
| C4 | 是否允许按需上传虚拟相机截图到 VLM | 默认关闭；开启后每次/每会话确认、限分辨率与次数 | `SceneStateSerializer`/虚拟相机截图入口 |
| C5 | 数据地域/跨境 | 优先国内地域；不接受跨境则排除境外候选 | 供应商与代理部署位置 |
| C6 | 日志留存期限与是否可上传云端 | 默认仅本地脱敏摘要、最多 20 个会话、不自动上传 | 审计与回放实现 |
| C7 | TTS 音色/语速/声音复刻授权 | 普通普通话合成音色；声音复刻需单独授权确认 | TTS 参数与合规 |
| C8 | 后端代理还是设备直连 | 推荐后端代理，密钥仅在服务端环境配置，不入 APK/仓库/日志 | 代理部署与网络配置 |
| C9 | 是否接受断网/超时降级 | 接受：本地命令词 + 31 条离线导览 + 固定提示 | 回退与界面的状态提示文案 |

未收到 C1–C9 前，本轮及下一轮不得填写任何真实凭据、真实供应商地址或打开 `CloudEnabled`。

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
- **限流与预算**：超过每会话请求上限返回 `AI_RATE_LIMITED`；达到月度预算上限返回 `AI_BUDGET_EXCEEDED` 并熔断，仅保留 `GET /ai/status`；客户端不重试刷请求。
- **超时与取消**：上游超时返回 `AI_TIMEOUT`；用户说「停/取消」或断开连接后取消上游请求，无迟到文本/音频混入。
- **大小限制**：状态快照 >16 KB、音频超时长、截图超分辨率/次数分别返回 `AI_PAYLOAD_TOO_LARGE`/`AI_AUDIO_TOO_LONG`/`AI_VISION_NOT_ALLOWED`；不落原始音频/截图。
- **脱敏日志**：构造含手机号、邮箱、token 形态的测试文本，检查服务端与本地审计均无原文，仅保留摘要/hash/计数。
- **降级回退**：关闭代理或模拟断网，客户端在超时内回到 `MockAiProvider`/本地命令词/离线导览，不抛未捕获异常、不叠加音轨、场景仍可操作。
- **回归**：F-2 的 16 工具安全校验、单音轨互斥、31 件主展品事实边界与快照 Schema 校验全部通过。

## 5. 脱敏日志规范（草案）

- **允许记录**：`trace_id`、`session_id`、时间戳、provider 标识、请求类型（asr/llm/tts/vision）、状态/错误码、耗时、token/字符/音频秒数计数（不含内容）、工具名与 `args_sha256`、校验/确认结果、状态快照字节数、`state_sequence`。
- **默认不记录**：原始音频、原始截图、完整状态快照原文、完整系统提示词、完整用户语音转写原文、模型原始回复全文、密钥/token/账号/环境变量值。
- **如用户确认允许留存文本**：对文本做长度截断（建议 ≤120 字符）与脱敏（去手机号/邮箱/地址等潜在个人信息）；云端日志上传默认关闭，需单独确认。
- **本地审计**：继续复用 F-2 `AiAuditLogger`（`persistentDataPath/ai_logs/`，最多 20 个会话，不入库，可一键清除）；云端阶段不得把原始音频/截图写入本地文件。
- **回放**：仅回放脱敏事件元数据与工具调用摘要，不回放原始音频/截图。
- **本轮已实现的本地脱敏组件（2026-12-19，纯离线）**：新增 `UnityVR/Assets/Scripts/AI/AiLogSanitizer.cs`，对自由文本做截断（默认 120 字符、审计事件 200 字符；按 UTF-16 代理对安全截断）并过滤常见凭据赋值/长 token、手机号、邮箱等形态，支持 `Sanitize(text, maxLength)`、只读 `ContainsSensitivePattern(text)` 与纯本地 `SelfCheck(out summary)`（14 项边界自检）；`RuntimeAiManager.RecordEvent/RecordError` 的事件摘要与错误消息经其脱敏后再写入本地事件/审计；`AiAuditLogger.LogEvent` 对字符串字段做 200 字符脱敏兜底；`LogTool` 保持结构化字段（`args_sha256` 等哈希/计数，不存原文参数）。该组件只是本地辅助，不是安全扫描器，云端阶段仍须服务端密钥管理与日志脱敏。
- **离线一致性自检（2026-12-19，纯离线）**：新增 `UnityVR/Assets/Scripts/AI/AiOfflineSelfCheck.cs` 的 `Run(out summary)`，只读校验 16 工具白名单/风险/审计字段、31 主展品 + 20 扩展目录、本地命令词→工具参数→`AiToolRegistry.Validate`、Provider 占位默认与 `AiLogSanitizer.SelfCheck`；当前 `PASS (76 checks)`（`docs/测试记录.md` §42），不改变 16 工具语义与状态 Schema。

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

- [ ] 用户确认 C1–C9，并在 `docs/重大决策待确认.md` M16 记录；后端新增 `/ai/*` 路由与 `backend/tests/`，默认配置保持 `enabled=false`。
- [ ] 密钥只在服务端环境变量；仓库/APK/日志/响应中 grep 无真实密钥或供应商地址。
- [ ] 真实流式 ASR/LLM/TTS 闭环通过 31 件展品术语测试；工具调用越界拒绝率、事实边界、单音轨互斥全部达标。
- [ ] 超时/断网/限流/预算熔断均回退到本地命令词 + 离线导览；无多音轨叠加。
- [ ] 截图 VQA 默认关闭，仅在 C4 允许后按需上传，分辨率/次数/预算上限生效，无原图落盘。
- [ ] 日志脱敏抽检通过；F-2 的 16 工具安全测试与本轮 Play 回归全部通过。
- [ ] PICO 真机/Android `RECORD_AUDIO`/`INTERNET`、HTTPS/局域网代理、延迟、帧率/发热另在 F-3/F-4 前确认并实测；未验证项如实记录。

## 9. 未确认项与阻塞

- 当前阻塞：用户已表达 DeepSeek API 意向并计划 2026-12-20 后接入，但尚未正式确认预算/隐私/代理等方式（C2–C9，详见 `docs/重大决策待确认.md` AI-C1–AI-C9）且未提供密钥；在此之前不进入真实云接入，继续离线功能完善与小步验证，接入当日再按确认开关切换。
- 本轮未创建新 tag/Release（`v0.4/v0.5/v0.6` 已存在）；未修改 `docs/后续制作计划.md` §7.6 100 件模型/git-annex 方案、口播稿、音频、模型、既有场景资产。