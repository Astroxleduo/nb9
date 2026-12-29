# AI 指令理解与执行机制说明

> 适用范围：`NB9` 宁波博物馆沉浸式虚拟展厅运行时 AI 助手（Unity 客户端 + FastAPI 后端）。
> 相关源码：`UnityVR/Assets/Scripts/AI/`、`UnityVR/Assets/Scripts/Exhibits/HallManager.cs`、`HallCatalog.cs`、`backend/app/ai.py`、`backend/app/halls.py`。
> 更新时间：2026-12-29。

## 1. 总体链路

AI 助手不是让大模型直接操作 Unity，而是把每条用户输入按“先本地、后云端、统一安全执行”的顺序处理：

1. **画面类问题**先走视觉问答：虚拟相机截图 → 上传后端 `/ai/vision` → 多模态模型回答。
2. **其他文本或语音指令**先走本地命令匹配器 `AiCommandMatcher`；命中就直接执行，不联网、延迟低。
3. 本地没有命中时，才把原话与当前状态快照发给后端 `/ai/chat`，由云端大模型做语义理解。
4. 无论动作来自本地规则还是云端模型，最终都只能通过 `AiToolRegistry` 校验和 `AiToolDispatcher` 执行。
5. 执行结果统一回到 AI 面板；云端回复同时走 TTS 播报，并写入操作审计日志。

```text
用户文本/语音
    │
    ├─ 画面类问题 → 截图 → POST /ai/vision → 多模态回答
    │
    └─ 其他输入 → AiCommandMatcher 本地匹配
                      ├─ 命中：本地动作 / 本地生成白名单工具调用
                      └─ 未命中 → RuntimeAiManager 组装状态快照
                                    → POST /ai/chat（DeepSeek，18 个白名单工具）
                                    → 模型返回自然语言 + 最多 3 个 tool_calls
                                    │
                                    ▼
                    AiToolRegistry.Validate（白名单/参数/边界）
                                    ▼
                    AiToolDispatcher.Execute（执行/确认/审计）
                                    ▼
                          UI 消息 + TTS + 审计日志
```

## 2. 输入分流与本地命令层

### 2.1 输入入口

`RuntimeAiManager.SubmitText()` 接收文本（语音经 ASR 转成文本后进入同一入口），先做长度限制与事件记录，然后：

- 判断是否为画面类问题：只要包含“画面里是什么”“我面前是什么”“识别一下”“看看这个展品”等表达，就调用 `RequestVisionQuestion()`，进入截图问答链路。
- 否则调用 `AiCommandMatcher.TryMatch()`；本地命中则进入 `HandleMatch()`。
- 本地未命中且没有正在处理上一条指令时，启动 `ProviderRoutine()` 请求云端。

### 2.2 本地匹配范围

本地规则覆盖项目里的高频、确定性操作，按优先级依次识别，主要包括：

| 类型 | 示例 | 执行方式 |
| --- | --- | --- |
| 导览控制 | “播放羽人竞渡纹铜钺导览”“下一段”“停止导览” | 白名单工具 `play_guide` 或本地导览控制 |
| 自由换展 | “换模型，银塔”“换下一件”“给我前面换一个模型” | 本地 `exhibit_swap`，走 `ExhibitSwapController` |
| 展厅点名 | “去第一展厅”“去第二展厅”“带我去镇馆之宝” | 本地生成 `switch_hall` 工具调用 |
| 第二展厅分组切换 | “换到兽首组”“看青瓷那组”“下一组”“上一组” | 本地生成 `switch_hall_group`（`group_id` 或 `action=next/prev`；跨厅自动带组进入并传送） |
| 展厅候选追问 | “第二个”“就去第一展厅吧” | 读取 `HallManager` 的候选列表并生成 `switch_hall` |
| 展厅模糊表达 | “想看更早的东西”“换到青瓷组”“换个展厅” | 前两者本地 `hall_intent` 交给 `HallManager` 判断；`换组/换一组` 直接走 `switch_hall_group`，其余 `hall_intent` 语义判断 |
| 设置与氛围 | “打开设置”“安静模式”“打开雨天” | 本地控制器直接执行 |
| 建筑拆解 / 观展搭子 | “拆解建筑”“打开观展搭子” | 本地控制器直接执行 |
| 相对移动、停止、确认、取消、转向 | “向前走 2 米”“停下”“确认”“取消”“左转 30 度” | 本地动作或白名单工具 |
| 面板、静音、便签、查询 | “打开助手”“静音”“保存便签：…”“当前任务” | 本地动作或白名单工具 |
| 高亮、隐藏、恢复 | “帮我找万工轿”“演示隐藏” | 白名单工具或本地封装 |
| 移动、传送 | “去二楼大厅”“传送到入口广场” | 白名单工具 `move_to` / `teleport_to` |

本地匹配的输出有两类：

- **本地动作 `LocalAction`**：例如 `hall_intent`、`exhibit_swap`、`settings_control`，由 `RuntimeAiManager.HandleMatch()` 调用对应系统执行。
- **白名单工具调用 `ToolName + Args`**：例如 `switch_hall(hall_id="hall_thematic")`、`switch_hall_group(hall_id="hall_thematic", group_id="group_zodiac")`，仍然要走下一节的统一校验与执行流程。

本地命令默认带 `UserExplicit = true`，表示用户已经明确下达意图，移动类校验可以直接接受，不再对用户重复确认。

### 2.3 两展厅 / 分组的本地判断

本地识别到展厅诉求后，`HallCatalog` 和 `HallManager` 分四种情况处理：

1. **点名第二展厅分组**：`HallCatalog.TryResolveGroupIntent()` 识别“换到兽首组 / 看青瓷那组 / 下一组 / 上一组 / 第二组”，生成 `switch_hall_group(hall_id, group_id)` 或 `switch_hall_group(hall_id, action=next|prev)`；普通问答中只出现“兽首”等词而没有切换动词时不会误触发。
2. **明确点名展厅**：`HallCatalog.TryResolveExplicit()` 支持完整厅名（第一展厅 · 镇馆之宝 / 第二展厅 · 主题轮展）、`short_name`、分段短名、别名及“厅/展厅”后缀，唯一命中后生成 `switch_hall`。
3. **候选追问**：上一轮给出候选展厅后，`HallManager` 将候选列表保存 3 分钟；用户回复“第二个 / 就去第一展厅吧”时，`TryResolveCandidateChoice()` 在候选范围内解析为对应展厅。
4. **模糊表达**：`HallCatalog.Decide()` 结合当前所在展厅、两厅 `era_rank` 年代序位、主题、故事线、意图词（含第二展厅 3 个分组的意图词）打分。唯一命中直接切换；同分或信息不足返回 `clarify`，只推荐最多 3 个候选厅；明确要求看展厅列表时返回全部厅。

例如：

- 在第一展厅说“我想看青瓷” → 第二展厅意图词（青瓷组）得分最高 → 切换第二展厅并展示当前组（默认青瓷组）。
- 在第一展厅说“想看更早的东西” → 已在年代最早展厅 → 说明情况并推荐稍晚的第二展厅。
- 在第一展厅说“换到兽首组” → `switch_hall_group(hall_thematic, group_zodiac)` → 跨厅带组进入并传送到第二展厅入口。
- 在第二展厅说“下一组” → `switch_hall_group(hall_thematic, action=next)` → 按配置顺序循环切换（青瓷 → 兽首 → 匠作 → 青瓷）。
- 说“随便逛逛”“换个展厅” → 信息不足 → 简短澄清并给出候选展厅。

## 3. 云端语义理解层

### 3.1 请求内容

本地未命中时，`RuntimeAiManager.BuildProviderRequest()` 组织请求，经 `AiCloudProvider` 调用后端 `/ai/chat`，请求包含：

- 用户原话
- `state_snapshot`：当前位置/朝向、当前所在展厅、当前展品、面板状态、已加载展品、隐藏展品等
- `tools_version`
- `use_tools = true`
- 工具调用上限：客户端每轮最多执行 3 个 `tool_calls`

### 3.2 后端上下文拼装

`backend/app/ai.py` 的 `ai_chat()` 把多段只读信息拼进系统提示，再调用 DeepSeek：

- 总系统规则：能力边界、安全约束、确认规则、展厅语义规则
- 展馆知识库上下文：按用户文本检索的相关展品与当前注视展品
- **展厅/分组目录上下文**：`halls.build_chat_context()` 输出 2 个展厅的主题、年代、年代序位（1=最早）、数字场景绑定、故事线、代表文物、能力位、意图词，第二展厅的 3 个分组（当前展出组与 5 件清单），并明确指出用户当前所在展厅与分组
- 服务信息上下文
- 当前状态快照 JSON

模型每轮主要依据“本轮文本 + 当前状态快照 + 展厅与知识库上下文”判断。连续的候选展厅追问由 Unity 客户端 `HallManager` 在本地记忆，不依赖云端保存完整聊天记录。

### 3.3 模型输出与边界

云端模型被要求：

- 能唯一确定目标展厅时才调用 `switch_hall`，且不要再同时调用 `move_to` / `teleport_to`
- 明确点名第二展厅分组（“换到兽首组”）或“下一组 / 上一组”时调用 `switch_hall_group`（`hall_id` 可省略默认当前厅；`group_id` 与 `action` 二选一）；只是想去第二展厅而未指定组时用 `switch_hall`
- 用户已在目标展厅/分组时直接说明并介绍内容，不重复切换
- 同时符合多个展厅或信息不足时，不调用工具，用一句简短中文说明并推荐候选展厅
- 只能返回自然语言和工具调用，不能输出任意 Unity 方法或代码

模型可用的工具固定为 18 个白名单工具：移动、传送、停止、转向、高亮、隐藏/恢复、面板、菜单、灯光、环境、导览、切场景、动画、便签、任务状态、`switch_hall` 与 `switch_hall_group`。

## 4. 安全校验与执行层

所有工具调用，不论来自本地命令还是云端模型，都会进入 `AiToolDispatcher.Execute()`：

1. `AiToolRegistry.Validate()` 检查工具是否在白名单、参数是否符合 Schema、目标 id 是否合法。
2. `ExecuteValidated()` 分发到对应处理函数：如 `DoMoveTo`、`DoTeleportTo`、`DoSwitchHall`、`DoPlayGuide` 等。
3. 业务处理函数继续检查可达性、安全边界、当前状态、是否正在移动或切换展厅、面板是否阻断操作。
4. 需要用户确认的操作先挂起为 `PendingAction`，30 秒内说“确认”才执行，说“取消”或超时则放弃。
5. 成功或失败都返回结构化结果，失败时给出明确错误码，例如 `UNKNOWN_TARGET`、`TARGET_UNREACHABLE`、`HALL_NOT_FOUND`、`HALL_SWITCH_BUSY`。
6. 每次调用写入审计日志，记录工具名、参数摘要、校验结果、是否确认、耗时和结果。

需要确认的操作主要是云端发起的长距离移动（超过 8 m 或跨楼层）、隐藏主展品、切换场景等。`switch_hall` 与 `switch_hall_group` 按设计无需确认；本地明确指令默认 `UserExplicit = true`，不重复询问。

## 5. 两展厅切换与分组轮换的实际执行

以“去第二展厅”或“换到兽首组”为例，确定目标厅/组后，`HallManager.SwitchRoutine()` 依次执行：

1. 停止当前 AI 移动，关闭展品信息卡、检视和拆解状态。
2. 清空上一轮候选展厅记录，记录切换前展厅/分组与 `_switchEpoch`。
3. 应用 `ExhibitManager.SetHallFilter()`：过滤 id 为 `hall_id`（第一展厅）或 `hall_id/group_id`（第二展厅当前组），卸载旧展品，只按目标 5 件分批加载。
4. 切换场景里的静态展厅节点 `_Halls/Hall_<id>/`；第二展厅再调用 `HallSignage.SetActiveGroup()` 只激活 `Group_<gid>`（分组吊牌、展牌、地毯、立柱、celadon/palace/craft 陈设与点光源随之更换），其余分组隐藏；场景缺失时回退 `HallSignage.Build()` 运行时生成。
5. 展厅切换或跨厅切组时，将玩家传送到目标厅入口；同一展厅内切组不移动观众。
6. 应用该厅或该组的环境光与雾色（组配色优先），统一由 `ExhibitLighting.SetHallAmbient` 管理。
7. 显示 Toast 并语音播报该厅/该组介绍（“已切换到第 N 组「…」：…”）。
8. 等待 5 件展品首批加载完成；本地触发（AI 工具/语音）的分组切换随后 `POST /halls/{hall_id}/group` 同步后端并记录 `revision`。
9. 后端控制路径：客户端在第二展厅每 1.5 s 轻量轮询 `GET /halls/hall_thematic/group`，发现 `active_group` 与本地不同即以 `source=backend` 调 `SwitchRoutine`，不移动观众、不回写后端；本地 `_groupSyncing` 在途时保留本地组，避免被旧值覆盖。

## 6. 典型指令链路

| 用户输入 | 实际路径 |
| --- | --- |
| “去第一展厅” | `AiCommandMatcher` 明确点名 → 本地生成 `switch_hall(hall_treasure)` → `AiToolDispatcher` 校验 → `HallManager` 切换、定位并只加载第一展厅 5 件（支持语音 + 拆解） |
| “去第二展厅” | 点名 `hall_thematic` → `switch_hall` → 切换并加载当前分组 5 件，激活该组静态场景 |
| “换到兽首组” | `HallCatalog.TryResolveGroupIntent` → `switch_hall_group(hall_id=hall_thematic, group_id=group_zodiac)` → 跨厅带组切换并同步后端 |
| “下一组 / 上一组” | `switch_hall_group(hall_id=hall_thematic, action=next|prev)` → `HallManager.SwitchGroup` 顺序循环切换 5 件展品与场景 |
| 后台 `POST /halls/hall_thematic/group` | 客户端轮询 → 发现 `active_group` 变化 → 同厅切组并同步更换场景（观众位置不变） |
| “我想看青瓷” | 本地模糊展厅意图 → `HallManager.HandleHallIntent` → `HallCatalog.Decide` 语义打分 → 切换第二展厅当前组 |
| “第二个” | `HallManager.TryResolvePendingChoice` 在当前候选列表中解析为第 2 个厅 → 生成 `switch_hall` → 执行切换 |
| “换模型，银塔” | 本地 `ExhibitSwapController` 换展 → 替换当前展品模型，不涉及云端 |
| “带我去有故事的地方” | 本地识别模糊展厅意图 → `HallManager.HandleHallIntent` → `HallCatalog.Decide` 结合当前厅与故事线判断 → 唯一则切换；多解则给候选厅 |
| “第二个” | `HallManager.TryResolvePendingChoice` 在当前候选列表中解析为第 2 个厅 → 生成 `switch_hall` → 执行切换 |
| “我想看青铜和青瓷” | `Decide` 检测到两个展厅同分 → 返回 `clarify/ambiguous`，不猜，推荐两个候选厅 |
| “换模型，银塔” | 本地 `ExhibitSwapController` 换展 → 替换当前展品模型，不涉及云端 |
| “为什么这个青铜器有铭文？” | 本地未命中 → `/ai/chat` → 后端拼接知识库与状态快照 → 模型返回自然语言回答 → TTS 播报 |
| “我前面是什么？” | 命中画面类问题 → 虚拟相机截图 → `/ai/vision` → 返回当前画面/展品识别结果 |

## 7. 回退与离线行为

- 云端请求失败或未配置密钥时，界面提示“云端请求失败，已回退本地助手”，并切换到 Mock 本地助手。
- 本地命令匹配、展厅切换、导览、移动、传送、换展、设置等确定性能力不依赖云端，离线仍可用。
- 注视到展品并询问展品相关问题时，Mock 回退会优先用当前注视展品的清单字段生成确定性回答。
- 每轮最多执行 3 个云端工具调用，避免一次回复触发过多场景操作。
- 后端不可用时，展厅目录使用客户端内置的 5 厅回退目录，按相同规则切换与加载。

## 8. 关键源码索引

| 功能 | 文件 |
| --- | --- |
| 文本/语音入口、对话与工具循环 | `UnityVR/Assets/Scripts/AI/RuntimeAiManager.cs` |
| 本地命令规则与展厅/展品/目标解析 | `UnityVR/Assets/Scripts/AI/AiCommandMatcher.cs` |
| 白名单工具定义与参数校验 | `UnityVR/Assets/Scripts/AI/AiToolRegistry.cs` |
| 工具执行、确认、错误处理与审计 | `UnityVR/Assets/Scripts/AI/AiToolDispatcher.cs` |
| 状态快照序列化 | `UnityVR/Assets/Scripts/AI/SceneStateSerializer.cs` |
| 展厅目录、模糊语义决策与候选选择 | `UnityVR/Assets/Scripts/Exhibits/HallCatalog.cs` |
| 展厅切换、按需加载、定位与环境切换 | `UnityVR/Assets/Scripts/Exhibits/HallManager.cs` |
| 云端代理、提示词与工具透传 | `backend/app/ai.py` |
| 展厅配置、`/halls` 与提示上下文 | `backend/app/halls.py`、`backend/content/exhibition_halls.json` |
| 工具契约文档 | `docs/runtime-ai-tools.json`、`docs/API.md` |