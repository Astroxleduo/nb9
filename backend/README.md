# NB9 后端（Python / FastAPI）

前后端分离架构中的服务端：提供展品清单、展板、模型/图片资源下载、换展、多展厅与动态展厅配置、AI 代理与本地观展数据，供 Unity VR 客户端、网页图鉴与动态展厅后台调用。

> 账号登录（注册 / 登录 / 令牌）已整体移除，留到项目最后阶段；当前除**动态展厅写接口可选令牌**外均为公开只读/演示接口。接口契约见 [docs/API.md](../docs/API.md)。

## 首次配置与启动

```bash
cd backend
python -m venv .venv
source .venv/bin/activate        # Windows PowerShell: .venv\Scripts\Activate.ps1
pip install -r requirements.txt
uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
```

- 健康检查：`GET http://127.0.0.1:8000/ping`
- 接口文档：`http://127.0.0.1:8000/docs`（访问 `/` 自动跳转）
- **动态展厅后台**：`http://127.0.0.1:8000/admin/dynamic-halls`（单文件页 `app/static/admin_dynamic_halls.html`；`GET /admin` 为入口）
- 无需密钥即可启动；首次换展/写便签/写动态厅时才生成本地运行态文件（`data/*.json`、`content/dynamic_halls.json` 变更受 git 跟踪）

### 可选环境变量（`backend/.env`，已被忽略不提交）

| 变量 | 说明 |
| --- | --- |
| `NB9_DEEPSEEK_API_KEY` | DeepSeek 密钥（仅后端读取；不填则 AI 自动回退本地 Mock） |
| `NB9_DEEPSEEK_MODEL` | 默认 `deepseek-flash` |
| `NB9_DYNAMIC_HALLS_TOKEN` | 可选；设置后动态厅写接口（POST/PUT/PATCH/DELETE、import、batch、ai-draft）需请求头 `X-NB9-Admin-Token`；后台顶部「🔑 令牌」可填写/清除，状态由 `GET /dynamic-halls/admin-status` 查询（不泄露令牌） |
| `NB9_CONTENT_FILE` / `NB9_PRESETS_FILE` / `NB9_BATCHES_FILE` / `NB9_SCREENS_FILE` / `NB9_ACTIVE_STATE_FILE` | 覆盖内容/配置/状态文件路径 |
| `NB9_ASSET_ROOT` / `NB9_EXTENDED_INDEX_FILE` | 模型根目录与扩展索引（默认 `ASSET_ROOT/extended_index.json`） |
| `NB9_AUDIO_DIR` / `NB9_AUDIO_SCRIPTS_FILE` | 语音目录与口播稿索引 |
| `NB9_DYNAMIC_HALLS_FILE` / `NB9_DYNAMIC_HALL_TEMPLATES_FILE` | 动态展厅配置与模板路径 |
| `NB9_AI_NOTES_FILE` / `NB9_AI_NOTES_ENABLED` | 本地便签文件与开关（`0` 关闭） |

## 测试与 CI

```bash
# 仓库根目录（Windows）
backend\.venv\Scripts\python.exe -m pytest backend\tests -q
# Linux/macOS
backend/.venv/bin/python -m pytest backend/tests -q
```

- 当前 **124 passed**（17 个测试文件；`test_dynamic_halls.py` 19 例）；覆盖 `/ping`、`/docs`、登录入口已移除（`/login`、`/auth/*` 返回 404）、`/exhibits*`、`/panels`、`/screens`、`/audio/guides`、`/halls`、静态资源 GET/HEAD/304/206/404/目录穿越、换展切换与复位、默认多厅与隔断、动态厅 CRUD/单展位 PATCH/模板/批量/口播稿/AI 草案回退/导出导入/幂等/校验/admin-status、`/ai/*` 代理与便签/统计/印章。
- 依赖见 `requirements-dev.txt`（`pytest`、`httpx2`）；pytest 配置见 `pytest.ini`。
- CI：`.github/workflows/backend.yml`（push/PR 触发：pytest + docker build）。

## Docker（可选）

在仓库根目录执行 `docker compose up --build -d`：

- 访问地址不变：`http://localhost:8000`（`/docs`、`/ping`、`/exhibits`）。
- 镜像基于 `python:3.13-slim`，非 root 用户 `appuser`，监听 8000。
- 换展状态持久化在命名卷 `nb9-data`（容器内 `/app/data/active_exhibition.json`）。
- compose 还挂载 `docs/audio` 与 `docs/audio-scripts.json`（语音导览）并设置 `NB9_EXTENDED_INDEX_FILE`，使 `/exhibits/extended` 与 `/audio/guides` 在容器内可用；单独 `docker run` 时需自行挂载或改用本机 venv。
- 仅后端进容器；Unity 客户端仍在主机上打包/运行。`docker compose down` 停止（`-v` 会清空数据卷）。

## 数据基线（2026-12-29）

| 文件 | 当前内容 |
| --- | --- |
| `content/exhibits.json` | version **9**：**38 件主展品**（20 宁波 + 12 圆明园兽首 + 6 吉金礼器）+ 12 块展板；改清单需 `version+1` |
| `content/exhibition_presets.json` | 14 个换展预设（原 10 套 + special_glass/special_ceramic_bronze/special_world_craft/special_sculpture_faith；特别展预设带 extended_ids 与 keep_main=true） |
| `content/exhibit_batches.json` | 6 批 7/7/6/7/5/6，覆盖 38 件主展品、按 zone 分组 |
| `content/exhibition_halls.json` | 6 个默认厅：`hall_hemudu_folk`(4)、`hall_celadon`(8)、`hall_bronze_silver`(4)、`hall_bamboo`(4)、`hall_zodiac`(12)、`hall_bronze_ritual`(6)；含主题、故事、本章问题/下一章 |
| `content/museum_partitions.json` | 默认六厅隔断参数（含二层西侧吉金礼器厅地面嵌线与吊灯） |
| `content/dynamic_halls.json` | 动态展厅：**version 3**、6 个示例厅 `dyn_celadon_silver`(4)、`dyn_prehistoric`(5)、`dyn_ningbo_life`(4)、`dyn_bamboo_ink`(4)、`dyn_zodiac`(12)、`dyn_tea_celadon`(6)，上限 `max_halls=8`、`max_exhibits_per_hall=12` |
| `content/dynamic_hall_templates.json` | 5 套模板：`prehistoric`、`ningbo_life`、`celadon_silver`、`bamboo_ink`、`zodiac` |
| `content/screens.json` | 7 块电子屏配置（6 块 12 秒 H.264 循环视频+海报，1 块 `live_sync`） |
| `content/service_info.json` | 5 条服务/临展信息（2026-12-29 依据宁波博物院官网核对，全部 `verified=true`） |
| `assets/models/extended_index.json`（仓库根） | 69 件活跃扩展/特别展（open 12 + stage_g 47 + task15 8 + new_models_2026 2）+ 归档课程早期 6 件 |
| `docs/audio-scripts.json` + `docs/audio/`（仓库根） | 113 条语音导览（38 主展 + 75 扩展/归档；主展 38 件全覆盖） |
| `data/*.json` | 本地运行态：换展状态、AI 用量/审计、便签、印章等（已忽略不入库） |

## 接口一览

所有错误统一返回 `{"code": "...", "message": "..."}`（详见 [docs/API.md](../docs/API.md)）。

### 展品、展板与资源

| 接口 | 说明 |
| --- | --- |
| `GET /exhibits` | 当前展出清单 `{version, exhibits[]}`；ETag、`If-None-Match`→304 |
| `GET /exhibits/version` | 轻量版本信息 |
| `GET /exhibits/{id}` | 单件详情（`detail/tags/parts/triangles/license/...`） |
| `GET /exhibits/extended` | 69 件活跃扩展/特别展索引与分组（独立于主清单） |
| `GET /exhibits/batches(?zone=)` | 按当前激活展品过滤的分批加载配置（6 批 7/7/6/7/5/6） |
| `GET /panels` | 12 块展板文案与位置 |
| `GET /exhibitions/presets` | 换展预设与当前激活状态 |
| `POST /exhibitions/switch` | 换展：`{preset}` 或 `{exhibit_ids}`；写 `data/active_exhibition.json`，`revision+1` |
| `GET /assets/{path}` | 模型/封面等静态资源；支持 HEAD / Range 206 / 304；白名单 `.glb/.gltf/.bin/.png/.jpg/.jpeg/.webp/.ktx2`，目录穿越 404 |
| `GET /screens` | 7 块电子屏只读配置 |
| `GET /audio/guides` | 113 条语音导览清单与可用性（`?zone=` 过滤） |
| `GET /service/info` | 服务/临展占位信息 |

### 多展厅与隔断

| 接口 | 说明 |
| --- | --- |
| `GET /halls` | 默认 6 厅目录（主题、故事、本章问题/下一章、入口/边界、展品清单） |
| `GET /halls/{hall_id}` | 单个默认厅详情（隔断 `content/museum_partitions.json` 由 Editor 菜单 ⑨ 固化为场景 `_HallPartitions`，无 HTTP 接口） |

### 动态展厅（详见 [docs/API.md](../docs/API.md) §2.10）

> 静态路径（`version`/`templates`/`admin-status`/`export`/`import`/`batch`/`ai-draft`）均在 `GET /dynamic-halls/{hall_id}` 之前注册。写接口在设置 `NB9_DYNAMIC_HALLS_TOKEN` 时要求 `X-NB9-Admin-Token`。

| 接口 | 说明 |
| --- | --- |
| `GET /dynamic-halls` | 动态厅完整清单 `{version, max_halls, max_exhibits_per_hall, halls[], ...}` |
| `GET /dynamic-halls/version` | 轻量版本探针 `{version, hall_count, updated_at, max_halls}`（Unity 每 2.5 s 轮询） |
| `GET /dynamic-halls/templates` | 5 套主题模板及展品名 |
| `GET /dynamic-halls/admin-status` | `{auth_required, authorized, token_present}`（不泄露令牌） |
| `GET /dynamic-halls/export` | 导出信封 `{schema_version, exported_at, app:"nb9-dynamic-halls", version, content}` |
| `POST /dynamic-halls/import` | 导入（merge/replace）；非法 422 `DYNAMIC_HALL_IMPORT_INVALID` 不破坏旧文件；内容一致幂等；有变更 version+1 |
| `POST /dynamic-halls/batch` | 按模板批量生成/补全，整批原子写、版本只 +1；返回 created/updated/skipped 等 |
| `POST /dynamic-halls/ai-draft` | AI 策展草案（DeepSeek + 本地规则回退，只读不落盘） |
| `POST /dynamic-halls` | 新建动态厅；校验展品存在/不重复、禁止占用默认厅 id、厅数与单厅上限、布局边界/重叠/通道、配色/音乐格式 |
| `GET/PUT/DELETE /dynamic-halls/{hall_id}` | 读取/更新/删除；更新校验布局并递增版本、原子写回 |
| `PATCH /dynamic-halls/{hall_id}/layout/{exhibit_id}` | 单展位修改：换模型（同厅去重并更新 `highlights`）、换配音 `voiceover_id`、静态/动态 `pedestal_type`、台型/摆位/故事/主展；未显式提交的故事/配音跟随新展品默认 |
| `GET /dynamic-halls/{hall_id}/narration(?format=text)` | 按已保存配置实时生成口播稿（开场/逐件/结语 + 字数/预计时长/配音来源），只读不落盘 |

### 其他接口

- **AI**：`/ai/status`、`/ai/chat`（DeepSeek 代理 + 17 个白名单工具 + 预算熔断/限流）、`/ai/asr`、`/ai/tts`、`/ai/vision`、`/ai/knowledge`、`/ai/feedback`。
- **本地观展数据**：`GET/POST /ai/notes`、`GET /ai/notes/review`、`DELETE /ai/notes/{id}`（脱敏、限长、不调用 LLM）、`GET /ai/stats`（只读聚合）、`/ai/stamps*`（数字印章，随主展品目录 38 件）。
- **管理页**：`GET /admin`、`GET /admin/dynamic-halls`（单文件后台）。

## 安全说明（开发阶段）

- 当前 CORS 放行所有来源，仅用于局域网联调；上线前需收紧来源并启用 HTTPS。
- 动态厅写接口未设令牌时默认开放；跨设备或公网演示请设置 `NB9_DYNAMIC_HALLS_TOKEN` 并在后台顶部「🔑 令牌」填入。`GET /dynamic-halls/export` 及所有 `GET` 为只读公开。
- `/exhibits`、`/assets`、换展接口为公开只读/演示接口，无鉴权；后续加入用户系统时再补权限控制。
- DeepSeek 密钥只放在 `backend/.env`，不要写进代码、文档或提交记录；截图/音频不会以原始文件落盘。