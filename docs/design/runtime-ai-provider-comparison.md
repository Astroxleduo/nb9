# 运行时 AI 助手：语音管道与云服务选型对比（F-1 设计）

> 日期：2026-12-19。状态：**设计评估，未开通任何云服务、未下单、未写入 API Key、未做 PICO 真机实测**。
> 价格与能力信息来自各厂商公开文档（见文末链接，查阅日期 2026-12-19），**以官方最新页面/控制台为准**；活动优惠、免费额度、地域、并发、税率与实际账单可能变化，本文不是报价或采购承诺。

## 1. 结论摘要

- **推荐档位（若接受国内云）**：阿里云百炼或火山引擎二选一做小规模对比试跑（两者都提供中文流式 ASR、LLM 工具调用、TTS，文档和计费透明；先各跑 2–3 天实测识别率、首字延迟、TTS 听感，再定主供应商）。VLM 按需截图，不常驻上传。
- **备选（若已有国际云/企业合规要求）**：Azure AI Speech + Azure OpenAI（或 Azure Voice Live），数据隐私文档较完整，但需考虑从本地/PICO 到境外区域的网络延迟与账号/区域可用性。
- **低预算/断网兜底（必做）**：端侧 VAD + 本地高频命令词 + 31 条离线语音导览 + 固定话术/文本输入；F-2 先做完全离线的 Mock Runtime AI Manager，不依赖任何云服务也能验收。
- **推荐语音管道（MVP）**：端侧 VAD/命令词兜底 → 云端流式 ASR（单句/短流）→ 云端 LLM（流式文本 + Function Calling 白名单工具）→ 端侧执行工具 → 云端 TTS（短句流式或整句合成）→ 世界空间字幕。**端到端实时语音大模型**（Realtime/Voice Live/豆包实时语音）作为 P1 优化，不作为首个可验证闭环的前置依赖。
- 不建议：把供应商 API Key 直接硬编码进 APK/仓库；在 PICO 头显本地运行大模型；默认常开麦克风上传；未经确认上传虚拟相机截图；绕过现有 `ExhibitAudioGuide` 另建第二套音源。

## 2. 端云职责与接口边界

| 层 | 端侧（Unity / PICO Neo3） | 云端 | 约束 |
| --- | --- | --- | --- |
| 语音输入 | 麦克风权限申请、16 kHz 单声道采集、VAD 起止检测、本地高频命令词（停/停止/取消/确认/左转/右转/打开菜单/播放导览） | 流式 ASR（中文为主，可中英混合） | 不自动上传；用户触发后录音状态可见；断网/超时由本地命令词与离线导览兜底 |
| 理解与规划 | 组装精简状态快照 + 工具 Schema；校验/执行工具；流式字幕渲染 | LLM 流式回复 + Function Calling；可选 VLM 截图问答（按需） | 状态快照遵循 `docs/schemas/runtime-ai-state.schema.json`；工具仅 `docs/runtime-ai-tools.json` 白名单 |
| 语音输出 | 播放 TTS/本地兜底话术；与 `ExhibitAudioGuide` 互斥（单音轨） | TTS（中文普通话，可指定音色/语速） | 支持立即打断；不自动播放；与 31 条离线导览互斥 |
| 控制执行 | `FirstPersonController`、`PanoramaHUD`、`ExhibitInfoPanel`、`ExhibitAudioGuide`、`ExhibitInspectController`、`VrSceneMenu` 等既有接口 | 不直接操作 Unity | 任意代码/任意方法/越界瞬移/删除资产一律拒绝；每次调用写审计日志 |
| 密钥与网络 | **客户端不放长期 API Key**；通过现有后端/轻量 AI 代理转发（推荐）或由用户会话临时输入（仅本地演示，不建议用于交付） | 供应商鉴权、限流、计费 | 代理置于 `backend` 未实现前仅在 F-2 用 Mock；F-3 再确认是否加后端 `/ai/*` 代理 |

> 开发期 MCP for Unity（`RSI/tools/unity_mcp.py`，`127.0.0.1:8080`）只用于开发/测试自动化，**不得作为运行时依赖打包进 APK**；运行时使用独立 `RuntimeAiManager` 与 `IAiProvider` 抽象，F-2 实现 `MockAiProvider`。

## 3. 语音管道方案对比

| 方案 | 组成 | 优点 | 风险/成本 | 适用结论 |
| --- | --- | --- | --- | --- |
| A. 分层流式（推荐 MVP） | 端侧 VAD/命令词 + 云流式 ASR + 云 LLM(工具调用) + 云 TTS | 各环节可替换；中文识别/工具调用成熟；可只用短音频；断网可退本地命令词+离线导览；成本按量可控 | 需要拼接 3 个接口与状态机；首字延迟受网络影响；需处理打断取消 | **F-3 首选**，先用两家国内云小流量对比 |
| B. 端到端实时语音（Realtime / Voice Live / 豆包实时语音） | 单一实时 WebSocket/WebRTC 会话承载 ASR+LLM+TTS | 低延迟、打断自然、语音交互体验好 | 供应商锁定更强；工具调用/场景控制需确认协议支持；计费与地域限制需核实；调试与日志回放复杂 | P1 体验优化；不作为 F-2/F-3 首版阻塞项 |
| C. 全离线命令词 + 离线导览 | 本地规则/ASR 小模型 + 预录 31 条 MP3 + 固定 UI | 零 API 成本、隐私最好、展厅网络差也能演示 | 只能覆盖固定指令，无法开放式问答/复杂任务；端侧小 ASR 需额外模型体积与性能验证 | **强制兜底**；F-2 Mock 即覆盖本地命令词与固定话术 |
| D. 局域网 PC 网关/自托管模型 | PICO → 局域网 PC 上的代理/本地 LLM/ASR/TTS（或自建开源模型） | 数据不出本地网络；可复用开发机 GPU | 仍需维护模型与算力；PC 不在线时不可用；延迟/并发/发热需实测 | 可选隐私增强方案；不改变“不在 PICO 本地跑大模型”的约束 |

## 4. 主流云候选对比（查阅 2026-12-19，未下单验证）

> 表中“能力”按公开文档/官方页面摘要整理；延迟、识别率、TTS 自然度**必须用本项目展厅术语与真实设备复测**，不能仅凭宣传判断。价格单位均为官方页面原值示例，实际以控制台最新计费为准。

| 候选 | ASR（中文/流式） | LLM / VLM / 工具调用 | TTS | PICO / Android 接入 | 费用模型（官方页面示例） | 数据/隐私/合规要点 | 断网降级 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| **阿里云百炼（通义千问 + Paraformer/Fun-ASR + CosyVoice/Sambert + Qwen-VL）** | 支持实时/录音文件识别，中文含方言提示、热词，WebSocket/REST | Qwen 系列支持流式与工具调用；Qwen-VL 可做截图理解（按模型确认） | CosyVoice/Sambert，多音色；支持流式/非流式（按型号） | 国内 HTTPS/WSS 直连延迟较低；Android/Unity 用 REST/WebSocket 即可；需实名/开通百炼 | 查阅页面显示：Paraformer 实时约 0.00024 元/秒（≈0.864 元/小时）；Fun-ASR 实时约 0.00033 元/秒（≈1.188 元/小时）；CosyVoice 系列约 0.8–2 元/万字符（不同型号），另有免费额度/有效期；LLM/VLM 按 token 另计 | 中国内地地域（北京）/新加坡可选；数据存储地域按所选部署；需确认服务条款、内容审核与日志策略；API Key 由服务端保管 | 无云时退本地命令词 + 离线导览；不缓存云端回复伪装在线 |
| **火山引擎（豆包大模型/豆包语音）** | 豆包流式语音识别/大模型流式 ASR；中文场景优化；WebSocket 流式 | 豆包 LLM 支持工具调用/流式；豆包视觉模型可截图问答（按型号确认） | 豆包语音合成 2.0 / 大模型语音合成 / 声音复刻（按需，需授权） | 国内节点、文档中文；Android/Unity 接入 REST/WebSocket；需开通豆包语音与方舟账号 | 查阅页面显示：豆包流式语音识别 2.0 约 1 元/小时，大模型流式语音识别约 4.5 元/小时；豆包语音合成 2.0 约 3 元/万字符，大模型语音合成约 5 元/万字符；声音复刻约 8 元/万字符；另有资源包/免费试用 | 需确认数据地域、日志与内容合规；不同模型 ID 单价差异大（如 1 vs 4.5 元/小时），开通前核对控制台 | 同上；离线导览独立可用 |
| **Azure AI Speech + Azure OpenAI / Voice Live** | 实时语音转文本支持流式中间/最终结果；多语言；Azure Speech SDK/REST/WebSocket | Azure OpenAI 支持工具调用/流式；GPT 视觉可做截图问答；Voice Live 提供实时语音 API | Azure Neural TTS，多音色/SSML；Voice Live 可整合实时对话 | 需要 Azure 订阅与区域资源；国内访问境外区域可能需代理/企业网络，PICO 真机网络需实测；SDK 体积与 IL2CPP 兼容需验证 | 按音频小时/字符 + 模型 token 分层计费；Voice Live 按所选生成模型分层（Pro/Basic/Lite）；具体单价以 Azure 零售价页面为准 | 官方文档称实时语音转文本音频仅在服务器内存处理、不静态存储（以最新条款为准）；但 LLM/Voice Live 日志、数据驻留需逐项确认；企业合规文档较完善 | 无网络退本地命令词/离线导览；Azure 离线容器方案不在首版范围 |
| **OpenAI API（Whisper/STT + GPT + TTS + 视觉）** | 语音转文本/翻译；流式实时 API（按模型） | GPT 系列流式/工具调用成熟；视觉模型支持图片输入 | TTS 多音色；Realtime 语音模型可端到端 | 中国大陆网络访问通常需代理/VPN 或海外网关；PICO 真机网络受限；密钥不能入 APK | 按音频分钟/字符与 token 计费，官方 pricing 页面为准（本文不固化单价） | 数据留存/训练策略按 API 企业/平台条款确认；跨境传输与课程合规需确认 | 无网络退本地命令词/离线导览 |
| **Google Cloud（Speech-to-Text + TTS + Vertex AI Gemini）** | 流式/批量 STT，多语言 | Gemini 流式/工具调用/多模态 | Cloud TTS / Chirp 系列（按区域/型号） | 需 GCP 项目/计费；国内访问与延迟需实测；Android/Unity 走 REST/gRPC 代理 | 按音频秒/字符与 token 计费；具体以 Google Cloud 价格页为准 | 需确认区域、数据治理、跨境合规与账号可用性 | 同上 |
| **腾讯云 / 讯飞开放平台（国内备选）** | 实时语音识别、热词、方言（按产品） | 混元/星火 LLM 支持流式/工具调用（按型号）；视觉能力按产品确认 | 多音色 TTS/超拟人合成（按产品） | 国内节点、中文文档；需实名/开通；Unity 走 REST/WebSocket | 按音频时长/字符/token，阶梯资源包；以官方最新价格页为准（未在本文固化） | 需确认数据地域、留存与内容审核；讯飞在中文语音长期有积累，适合作为听感对照候选 | 同上 |

### 4.1 选型建议与试跑评分表

1. **不要一次绑死供应商**：F-2 用 `MockAiProvider`；F-3 用 `IAiProvider` 接口分别接 2 家国内候选的试跑账号（需用户确认后再开通），用同一组展厅口音/术语测试集比较。
2. 试跑指标（各 20–30 条语音指令，包含 31 件展品生僻字：羽人竞渡纹铜钺、鸡头壶、万工轿、秘色瓷等）：
   - ASR 关键词/展品名识别率、首字延迟、断句正确率、静音/噪声误触发；
   - LLM 工具调用正确率（目标 id/参数合法率）、幻觉/越界指令拒绝率、回复长度；
   - TTS 首音延迟、自然度、展品名多音字读音、可打断性；
   - VLM 虚拟相机截图理解正确率与单张成本；
   - 真实网络（校园 Wi-Fi/手机热点）下 PICO 或同网段设备端到端延迟。
3. 推荐优先档：**阿里云百炼或火山引擎**（中文/国内延迟/人民币结算/文档清晰），先选控制台有免费额度或低价实时模型的型号；Azure 作为有国际合规或已有额度时的备选；OpenAI/Google 仅在用户确认可稳定访问且接受跨境数据时考虑。

## 5. 费用估算模型（公式与示例，不是报价）

设每月使用 `S` 次会话、每次 `T` 分钟语音、每分钟约 `C` 个中文字符、平均 `L` 轮 LLM 对话、每轮输入 `I` tokens/输出 `O` tokens、按需 `V` 张截图：

```text
月 ASR 费用 ≈ S × T × 60 × asr_price_per_sec
月 TTS 费用 ≈ S × T × C ÷ 10000 × tts_price_per_10000_chars
月 LLM 费用 ≈ S × L × (I × llm_in_price_per_M + O × llm_out_price_per_M) ÷ 1,000,000
月 VLM 费用 ≈ S × V × vlm_price_per_image
```

**纯示例（非报价；仅用查阅到的官方页面示例单价估算）**：50 次/月 × 10 分钟/次 = 500 分钟 = 30,000 秒音频；假设每分钟 240 字（10 分钟 ≈ 2,400 字，50 次 = 12 万字符）：

| 项 | 示例公式 | 粗略月费用（元） |
| --- | --- | --- |
| ASR | 30,000 秒 × 0.00024–0.00033 元/秒 | 约 7.2–9.9 |
| TTS（按答复/播报 12 万字符） | 12 万字符 × 0.8–5 元/万字符（不同型号） | 约 9.6–60 |
| LLM | 50 次 × 10 轮 ×（约 2,000 输入 + 300 输出）；按 1M 输入 + 0.15M 输出 token 计 | 取决于型号与官方单价，开通前在控制台估算 |
| VLM（可选） | 50 次 × 5 张 = 250 张/月低分辨率截图 | 取决于模型图片 token/单价；可先关闭/限量 |
| 合计 | 不含 VLM 与具体 LLM 单价 | 约 20–100+ 元/月量级（仅容量级参考，实际以账单为准） |

> 控制成本建议：音频只在按键/唤醒后采集；短会话断开流；限制截图分辨率（如 512×512）与次数（每次问答最多 1–2 张）；限制日志留存；设月度预算上限与熔断；优先缓存离线导览与固定话术，不对固定导览走云 TTS。

## 6. 数据隐私与合规确认项（F-3 前必须由用户确认；2026-12-19 更新）

> **2026-12-19 用户集中回复**：AI-C2 采纳、AI-C4 允许、AI-C5/C6/C8/C9 采纳；AI-C1 明确 DeepSeek API 并会提供 API key（不入仓库/对话/APK）；AI-C1 具体模型/账号/区域、AI-C3、AI-C7 预计 2026-12-20 中午再回复。**在 AI-C1/AI-C3/AI-C7 补齐前不接云/不写密钥/不发外部请求/不实现后端真实 `/ai/*`**。详见 [重大决策待确认.md](../planning/重大决策待确认.md) AI-C1–AI-C9 与 [runtime-ai-cloud-integration.md](runtime-ai-cloud-integration.md) §2。
>
> **DeepSeek API 能力核对（2026-12-19 官方文档）**：`deepseek-flash` 支持 Tool Calls、JSON Output、图像理解（`deepseek-v4-pro` 不支持图像理解）；另有 `/v1/tools/asr`（整段非流式，≤120 秒、≤8 MiB、16 位 PCM WAV/Ogg Opus）与 `/v1/tools/tts`（仅 `stella` 女声默认 / `tide` 男声，不支持语速调节与声音复刻）。因此 DeepSeek API 可覆盖 LLM/工具调用/截图 VLM/ASR/TTS，但 ASR 非流式、TTS 音色与语速受限，实际组合等待 AI-C1/AI-C3/AI-C7 确认。

- [x] **供应商与账号**：**部分确认** — 供应商 DeepSeek API；用户计划后续提供 API key（不入仓库/对话/APK）；具体模型/账号/区域、是否全套用 DeepSeek 待 2026-12-20 中午回复。
- [x] **预算上限**：**已确认（采纳）** — 月度上限 + 超限 `AI_BUDGET_EXCEEDED` 熔断并回退本地，不自动续费；具体金额接入时写入服务端配置。
- [ ] **音频上传（AI-C3）**：待确认（预计 2026-12-20 中午回复）；建议默认允许短句上传、不落盘/不留存原始音频、界面明确提示；未确认前不上传音频。
- [x] **虚拟相机截图（AI-C4）**：**已确认（允许）** — 按需上传、每次/每会话确认、≤512×512、每次最多 1–2 张、不落原图、仅“我面前是什么”类问题、默认关闭；DeepSeek `deepseek-flash` 支持图像理解。
- [x] **数据地域与跨境（AI-C5）**：**已确认（采纳）** — 优先国内地域；不接受跨境，排除境外候选与境外代理；以 DeepSeek 官方最新说明为准。
- [x] **日志留存（AI-C6）**：**已确认（采纳）** — 仅本地脱敏审计摘要，最多 20 个会话、可一键清除；不保存原始音频/截图/完整 prompt/密钥；默认不上传云端日志。
- [ ] **发声与音色（AI-C7）**：待确认（预计 2026-12-20 中午回复）；建议默认普通话合成音色/中等语速/不声音复刻；DeepSeek TTS 仅 `stella`/`tide` 且不支持语速调节与声音复刻；与离线导览单音轨互斥。
- [x] **接入方式（AI-C8）**：**已确认（采纳）** — 通过现有 FastAPI 后端 `/ai/*` 代理转发；密钥仅放服务端环境变量（不入 APK/仓库/日志/对话）；禁止设备直连打包长期密钥。
- [x] **离线兜底（AI-C9）**：**已确认（采纳）** — 接受“本地命令词 + 31 条离线导览 + 固定提示”降级；云超时/错误/限流/断网/未确认立即回退 F-2 Mock，不叠加音轨，场景保持可操作。
- [x] **F-2 先行**：已完成 F-2 离线 Mock 与后续离线增强（本地便签/高亮/导览目录命令词、脱敏自检、一致性自检）；F-3 云接入在剩余确认项补齐后再启动。

## 7. 官方来源（2026-12-19 查阅）

- 阿里云百炼模型价格（ASR/TTS/LLM 费用与免费额度示例）：<https://help.aliyun.com/zh/model-studio/model-pricing>
- 阿里云百炼 Paraformer 实时语音识别：<https://help.aliyun.com/zh/model-studio/paraformer-realtime-v2>
- 火山引擎豆包语音计费说明：<https://docs.volcengine.com/docs/doubao-voice/billing-instructions?lang=zh>
- 火山引擎豆包语音计费概述：<https://docs.volcengine.com/docs/doubao-voice/billing-overview?lang=zh>
- 火山引擎豆包大模型/语音模型价格页：<https://ai.volcengine.com/model>
- Azure Speech 实时语音转文本数据/隐私/安全：<https://learn.microsoft.com/zh-cn/azure/foundry/responsible-ai/speech-service/speech-to-text/data-privacy-security>
- Azure Voice Live 概述与定价分层：<https://learn.microsoft.com/zh-cn/Azure/ai-services/speech-service/voice-live>
- OpenAI API 定价（以官方最新为准）：<https://openai.com/api/pricing/>
- Google Cloud Speech-to-Text 定价：<https://cloud.google.com/speech-to-text/pricing>
- Google Cloud Text-to-Speech 定价：<https://cloud.google.com/text-to-speech/pricing>
- 腾讯云语音识别/合成产品页：<https://cloud.tencent.com/product/asr>、<https://cloud.tencent.com/product/tts>
- 讯飞开放平台语音服务：<https://www.xfyun.cn/services/>

> 再次声明：以上价格数字仅为设计阶段从公开页面摘录的示例，**未注册/未下单/未实际调用验证**；实际计费、模型 ID、并发、地域、免费额度与隐私条款以供应商控制台/合同为准。