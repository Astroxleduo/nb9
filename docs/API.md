# NB9 接口文档

> 面向 Unity 客户端与后端联调的接口契约。
> 维护：后端（成员 C）　|　最近更新：2027-01-01（R89 同步：`exhibits.json` v11 / 38 主展、6 常设厅、113 语音 38+75、`swap_exhibit` 支持 `action=batch`）
> 依据：`backend/app/*`、`docs/planning/团队分工.md` 第 3.2 节、`docs/planning/PRD_v0.1.md`（F5 / F6 / F8）

- **已实现**：健康检查、Swagger 文档、展品清单与资源下载（`GET /exhibits`、`GET /exhibits/version`、`GET /exhibits/{id}`、`GET /panels`、`GET /panels/{id}`、`GET /exhibits/batches`、`GET /exhibits/batches/{zone}`、`GET /screens`、`GET /screens/{id}`、`GET /audio/guides`、`GET /audio/guides/{id}`、`GET/HEAD /assets/{path}`，含 `ETag` / 304 缓存校验）、后台换展（`GET /exhibitions/presets`、`GET /exhibitions/presets/{id}`、`POST /exhibitions/switch`）、多展厅目录（`GET /halls`、`GET /halls/{hall_id}`）、动态展厅与后台自由组合布展（`GET/POST /dynamic-halls`、`GET /dynamic-halls/version`、`GET /dynamic-halls/templates`、`GET /dynamic-halls/admin-status`、`GET /dynamic-halls/export`、`POST /dynamic-halls/import`、`POST /dynamic-halls/batch`、`POST /dynamic-halls/ai-draft`、`GET /dynamic-halls/{hall_id}/narration`、`GET/PUT/DELETE /dynamic-halls/{hall_id}`、`PATCH /dynamic-halls/{hall_id}/layout/{exhibit_id}`，2026-12-29 P0–P3；后台页 `/admin`、`/admin/dynamic-halls`）、扩展/特别展只读索引（`GET /exhibits/extended`，C-1）、AI 与本地观展数据（`/ai/*`）
- **已移除 / 暂缓**：登录页、注册、登录、当前用户、退出（`/login`、`/auth/*`）与 SQLite 用户库已从工程移除，登录与用户系统留到项目最后阶段再实现；除动态展厅写接口可选 `NB9_DYNAMIC_HALLS_TOKEN` + `X-NB9-Admin-Token` 外，其余均为公开只读/演示接口
- **待实现**：无（动态展厅写权限/导出导入/权限状态已实现；主清单当前 38 件 = 20 宁波 + 12 兽首 + 6 吉金礼器 + 12 展板）
- **回归保障**：`backend/tests/` 当前基线 **122 passed**（排除既有脏 `test_screens.py`；17 个测试文件，含 `test_dynamic_halls.py` 19 例与动态展厅校验/CRUD/单展位 PATCH/模板/批量/口播稿/AI 草案/导出导入/幂等/admin-status，`test_extended.py` 对活跃扩展 69 件/归档课程早期 6 件与活跃总模型 107 的校验）；CI `.github/workflows/backend.yml` 执行 pytest + docker build。主清单 `exhibits.json` 当前 **version 11**（38 件展品 = 20 宁波 + 12 圆明园兽首 + 6 吉金礼器 + 12 块展板 + **14 个换展预设** + 6 批 7/7/6/7/5/6），常设厅 `exhibition_halls.json` version 3（**6 个常设厅**），动态厅 `dynamic_halls.json` version 3（6 厅，上限 8 厅/单厅 12 件，模板 5 套），语音导览 113 条（38 主展 + 75 扩展/归档；主展 38 件全覆盖）；活跃扩展 69 件（另归档课程早期 6 件），活跃模型共 107 件。
- **相关文档**：Unity 端清单拉取/缓存/回退与展品交互见 [unity-exhibits.md](design/unity-exhibits.md)；内容清单说明见 [backend/content/README.md](../backend/content/README.md)。

---

## 0. 通用约定

| 项目 | 约定 |
| --- | --- |
| 服务地址 | 本机：`http://127.0.0.1:8000`；PICO 真机：`http://<电脑局域网IP>:8000`（需同一 Wi-Fi） |
| 端口 | `8000` |
| 数据格式 | UTF-8 JSON，请求头 `Content-Type: application/json` |
| 时间格式 | ISO 8601 字符串，如 `2026-12-15T09:19:26.268494` |
| 鉴权方式 | 无（全部接口公开只读；登录 / 用户系统已移除，留到项目最后阶段） |
| 交互式文档 | `GET /docs`（Swagger UI）、`GET /openapi.json` |
| 跨域 | 开发阶段 CORS 放行所有来源，上线前需收紧 |

### 0.1 统一错误格式

所有错误返回：

```json
{ "code": "ERROR_CODE", "message": "中文可读说明" }
```

| HTTP 状态 | code | 场景 |
| --- | --- | --- |
| 404 | `PRESET_NOT_FOUND` / `EXHIBIT_NOT_FOUND` | 换展预设不存在 / 展品不存在或当前未展出 |
| 404 | `ASSET_NOT_FOUND` | 资源文件不存在、后缀不允许或路径越界 |
| 422 | `VALIDATION_ERROR` | 请求体字段不合规（缺少字段、格式错误等） |
| 503 / 500 | `MANIFEST_MISSING` / `MANIFEST_INVALID` / `PRESETS_INVALID` | 清单或预设文件缺失 / 校验失败 |

> 其它未定义错误走兜底：`code` 为 `HTTP_<状态码>`。

---

## 1. 基础接口

### 1.1 健康检查

`GET /ping`

响应 200：

```json
{ "message": "pong", "status": "ok" }
```

用途：部署探活、Unity 客户端启动前测试后端连通性。

### 1.2 其它

| 接口 | 说明 |
| --- | --- |
| `GET /` | 307 跳转到 `/docs`（不出现在 OpenAPI schema） |
| `GET /docs` / `GET /openapi.json` | FastAPI 自动生成的接口文档 |
| `GET /login`、`POST /auth/register`、`POST /auth/login`、`GET /auth/me`、`POST /auth/logout` | **已移除（404）**；登录与用户系统留到项目最后阶段，测试 `test_health.py` 会守住这些路径不再被误加回来 |

### 1.3 调用示例

```bash
# 健康检查
curl http://127.0.0.1:8000/ping

# 展品清单（带版本校验）
curl -i http://127.0.0.1:8000/exhibits
curl -H 'If-None-Match: "6"' http://127.0.0.1:8000/exhibits   # 未换展时返回 304

# 换展后再取（version = manifest version + revision）
curl -X POST http://127.0.0.1:8000/exhibitions/switch \
  -H "Content-Type: application/json" -d '{"preset":"all"}'
```

---

## 2. 展品清单与资源接口（已实现）

> **实现状态（2026-12-16 更新）**：`backend/app/exhibits.py` 已实现本节全部接口，清单来源 `backend/content/exhibits.json`
>（38 件主展品 = 20 件宁波博物馆展品 + 12 件圆明园兽首 + 6 件吉金礼器厅青铜重器，另 12 块展板，`version` 9），资源根目录为仓库 `assets/models/`（见 `backend/app/config.py` 的 `ASSET_ROOT` / `CONTENT_FILE`）。
> 2.3 的客户端接入已由 Unity 端 T6–T8 完成（`Assets/Scripts/Exhibits/`），换展接口见 2.5。
> 与早期团队草案的差异（以实现为准）：
>
> 1. **鉴权**：清单、展板与资源均为**公开只读**，不需要令牌（登录 / 用户系统已移除，见第 1 节）。
> 2. **新增可选字段**：清单条目额外返回 `era`、`category`（PRD F3 信息面板需要「年代 / 类型」），客户端可忽略。
> 3. **资源路径**：`/assets/{path}` 支持多级相对路径（如 `/assets/bronze_yue_rowing/bronze_yue_rowing.glb`），不只单层文件名；只放行
>    `.glb` / `.gltf` / `.bin` / `.png` / `.jpg` / `.jpeg` / `.webp` / `.ktx2` / `.mp4` / `.json`，路径穿越与其它后缀一律 `404 ASSET_NOT_FOUND`；`.json` 仅用于拆解元数据 `<id>_explode_meta.json`（PICO 远程下载），返回 `application/json`；MP4 供电子屏预渲染循环视频使用，`HEAD` 与 `Range` 206 同样适用。
> 4. **`version`**：整数版本号 = 清单文件里的 `version` 字段（每次增删改 `+1`）**+ 换展修订号 `revision`**；
>    不换展时等于清单 `version`（当前为 8）。
> 5. **附加接口**：新增 `GET /exhibits/version`、`GET /exhibits/{id}`、`GET /panels`、`GET /exhibitions/presets`、`POST /exhibitions/switch`。

**字段改动先在群里通知，再改代码与本文档。**

### 2.1 展品清单 `GET /exhibits`

获取**当前展出**的展厅清单（未换展时即全部 38 件；换展后只返回激活集合，见 2.5）。客户端启动时拉取，按 `version` 判断是否需要更新本地缓存。

- **鉴权**：无（公开只读）。
- **响应头**：`ETag: "<version>"`、`Cache-Control: no-cache`；请求带 `If-None-Match` 且命中时返回 **304**（无响应体）。
- **响应 200**：

```json
{
  "version": 6,
  "exhibits": [
    {
      "id": "bronze_yue_rowing",
      "name": "羽人竞渡纹铜钺",
      "model_url": "/assets/bronze_yue_rowing/bronze_yue_rowing.glb",
      "cover_url": "/assets/bronze_yue_rowing/bronze_yue_full.png",
      "description": "展品简介（≤100 字，取清单 summary 字段）",
      "position": [5.5, -0.7, -47.0],
      "rotation": [0.0, 180.0, 0.0],
      "scale": 4.0,
      "era": "战国",
      "category": "青铜器"
    }
  ]
}
```

字段说明：

| 字段 | 类型 | 必填 | 说明 |
| --- | --- | --- | --- |
| `version` | int | 是 | 清单版本号；任何展品增删改都要递增（只增不减）。客户端据此判断是否更新 |
| `exhibits` | array | 是 | 展品列表（展板走 `GET /panels`，不混在此数组） |
| `exhibits[].id` | string | 是 | 小写英文 / 数字 / 下划线，不含空格，与 `assets/models/<id>/` 目录同名，同时作为展位/缓存键 |
| `exhibits[].name` | string | 是 | 展品名称，信息面板标题 |
| `exhibits[].model_url` | string | 是 | 模型相对路径，如 `/assets/bronze_yue_rowing/bronze_yue_rowing.glb`；**不要写死 host**，客户端与 baseUrl 拼接 |
| `exhibits[].cover_url` | string | 是 | 封面图相对路径（该件渲染图 `_front.png` 或 `_full.png`） |
| `exhibits[].description` | string | 是 | 简介，≤ 100 字（清单文件里的 `summary` 字段） |
| `exhibits[].position` | [number, number, number] | 是 | 展位落地点，单位米（Unity 世界坐标）；y 为地面高度（一层大厅地面 y = -0.7），展台从该点向上立起 |
| `exhibits[].rotation` | [number, number, number] | 是 | 欧拉角，单位为度 |
| `exhibits[].scale` | number | 是 | 缩放系数，1 为原始比例（小件放大展示、万工轿缩小，不改模型文件本身） |
| `exhibits[].era` | string | 否 | 年代（附加字段，可为空串） |
| `exhibits[].category` | string | 否 | 类型（附加字段，可为空串） |

- **版本规则**：
  - 每次增删改展品、摆位或更换资源文件后必须 `version + 1`（当前为 8）；五条展线布局（x = -11 / -5.5 / 0 / 5.5 / 11，z = -47 / -41.5 / -36 / -30.5）见 `backend/content/README.md`。
  - 只改 `version` 不变更资源时，客户端应刷新清单文本（名称/简介/坐标），不重复下载未变化资源。
  - 后台换展（2.5）不修改清单文件里的 `version`，而是让有效版本号 `version + revision` 递增，客户端 ETag 随之失效并重新拉取。
- **验收（F5 / F6）**：修改清单后重新运行客户端，展品与介绍随之变化，**APK 不变**。
- **错误**：清单缺失 `503 MANIFEST_MISSING`、清单字段或资源路径不合规 `500 MANIFEST_INVALID`（均走 `{code, message}`）。

### 2.2 资源下载 `GET /assets/{path}`（同时支持 `HEAD`）

下载展品模型、封面图与展板贴图。URL 直接来自清单中的 `model_url` / `cover_url`。

- **鉴权**：公开只读。
- **成功 200（HEAD 200，无响应体）**：文件二进制；`Content-Type` 按扩展名（`.glb` → `model/gltf-binary`，`.gltf` → `model/gltf+json`，图片按后缀）。
- **响应头**：`ETag: "<size>-<mtime>"`、`Cache-Control: public, max-age=31536000, immutable`；`If-None-Match` 命中返回 **304**；支持 `Range` 请求返回 **206**。
- **错误**：
  - `404 ASSET_NOT_FOUND`：文件不存在、后缀不允许，或路径穿越（如 `../`、绝对路径）越出资源目录。
- **实现**：`backend/app/exhibits.py` → `download_asset`，`_resolve()` 负责路径校验。

### 2.3 客户端使用流程（联调约定）

1. 启动后直接进入 `SampleScene`（登录已移除）；若仍需登录，等最后阶段重新加回登录场景并在进入主场景前校验。
2. 拉取 `GET /exhibits`，比较本地缓存的 `version`。
3. 版本不同 → 下载新增/变更的 `model_url`、`cover_url` → 更新本地缓存。
4. 按 `exhibits[]` 的 `id / position / rotation / scale` 在场景中摆放展品；面板读取 `name / description`。
5. 换展品：后台改清单（`version + 1`）或调用 `POST /exhibitions/switch`（`revision + 1`，有效 `version` 递增）→ 客户端下次启动重新拉取清单，只实例化当前展出的展品，APK 不变；模型文件未变时客户端直接跨版本复用本地缓存，不重复下载。
6. 降级：后端不可用时使用本地缓存清单（对应 PRD 中"本地清单切换"兜底）。

### 2.4 其它展品相关接口（附加，公开只读）

| 接口 | 响应 | 说明 |
| --- | --- | --- |
| `GET /exhibits/version` | `{version, manifest_version, revision, updated_at, exhibit_count, total_exhibit_count, panel_count, preset}` | 轻量轮询版本号；当前（未换展）`exhibit_count = total_exhibit_count = 31`，`manifest_version = 8`，`revision = 0` |
| `GET /exhibits/batches`（可选 `?zone=1..5`） | `{version, preset, title, revision, batch_size, zone, batch_count, configured_batch_count, active_exhibit_count, exhibit_count, total_exhibit_count, batches[]}`；`batches[]` 项含 `id/zone/load_group/name/exhibit_ids/count/total_count` | 按需加载批次/分区（T20）：独立配置 `backend/content/exhibit_batches.json` 按展区分组（宁波展线 19 件 → 3 批 7/7/5；兽首专题区 12 件 → 2 批 7/5），组内按入口 `(-0.65, -55)` 距离升序（zone/load_group=1..5）；换展后仅返回含当前激活展品的批次并过滤 `exhibit_ids`（空批次省略），`version = 清单 version + revision`；合法 zone 无激活展品时返回空 `batches`；未知 zone 返回 `422 VALIDATION_ERROR`；配置缺失 `503 BATCHES_MISSING`，配置非法（JSON/字段/重复/遗漏/超 `batch_size`/未知展品）返回 `500 BATCHES_INVALID` |
| `GET /exhibits/batches/{zone}` | 同 `GET /exhibits/batches?zone=` 响应 | 按分区路径读取单批加载清单；未知 zone 同样返回 `422 VALIDATION_ERROR` |
| `GET /exhibits/extended` | `{version, generated, note, group_count, total_items, total_tris, total_bytes, groups[], archived[]}`（详见 §2.6） | 扩展/特别展资产只读索引（C-1）；独立数据源 `assets/models/extended_index.json`，不并入主清单/不参与换展与分批；ETag/304；缺失 `503 EXTENDED_MISSING`，非法 `500 EXTENDED_INVALID` |
| `GET /exhibits/{id}` | 清单摘要字段（`id/name/description/model_url/cover_url/position/rotation/scale/era/category`）+ `detail`（长文案）`tags` `parts` `triangles` `license` `model_bytes` `model_sha256` | 单件展品详情；当前未展出或不存在均返回 `404 EXHIBIT_NOT_FOUND` |
| `GET /panels` | `{version, q, exhibit_id, panel_count, panels[]}`，`panels[]` 字段 `id/title/body/position/rotation/width/height/exhibit_id` | 展板文案；当前 12 块；支持可选 `q`（1..50 字，忽略大小写匹配标题/正文）与 `exhibit_id`（按关联展品精确过滤）组合并回显，空/纯空格 422，`panel_count` 按过滤后子集统计 |
  - **年代过滤（2026-12-19）**：`GET /panels` 新增可选 `era`（1..20 字，复用“代/朝”口语匹配，如 `唐代`）按关联展品年代过滤并回显，可与 q/exhibit_id 组合；空/纯空格 422。
| `GET /panels/{id}` | `{version, panel}`，`panel` 字段同上 | 单块展板只读文案；不存在返回 `404 PANEL_NOT_FOUND` |
| `GET/HEAD /assets/docs/audio/{file_name}` | 音频或索引文件（仅单层 `.mp3` / `.json`）；`audio/mpeg` / `application/json`；ETag/304、`Range` 206；mp3 长缓存、json `no-cache` | E-4 语音导览：`docs/audio/<id>.mp3` 与 `voice_index.json`，拒绝 `/`、`\`、`..`、未知后缀，错误 `404 ASSET_NOT_FOUND` |
| `GET/HEAD /assets/audio-scripts.json` | `docs/audio-scripts.json`（113 条口播稿：38 主展 + 75 扩展/归档简版）；ETag/304、`no-cache` | E-4 Unity 同步字幕用；缺失 `404 ASSET_NOT_FOUND` |


### 2.6 扩展 / 特别展资产索引 `GET /exhibits/extended`（C-1，独立只读数据源）

读取 `assets/models/extended_index.json`，返回早期机械/器物、开放许可特别展与阶段 G 新增开放许可资产，**不并入 `/exhibits` 主清单、不参与换展预设与分批加载**。

- 响应头：`ETag: "ext-<索引文件 sha256 前 16 位>"`、`Cache-Control: no-cache`；请求带 `If-None-Match` 命中（兼容 `W/` 与多值）返回 `304` 空 body。
- 错误：索引文件缺失 `503 EXTENDED_MISSING`；JSON/字段不合法、分组为空、id 重复（含与 archived 冲突）、glb/cover 不存在或越界、glb 魔数不是 `glTF` → `500 EXTENDED_INVALID`。
- 响应 200 结构：

```json
{
  "version": 1,
  "generated": "2026-12-19",
  "note": "…",
  "group_count": 3,
  "total_items": 69,
  "total_tris": 7953694,
  "total_bytes": 233204932,
  "groups": [
    {
      "id": "early_assets",
      "title": "课程早期机械/器物资产（教学扩展，6 件）",
      "count": 6,
      "items": [
        {
          "id": "early_e61_espresso",
          "name": "E61 半自动咖啡机（第一版）",
          "category": "课程早期机械资产",
          "glb": "assets/models/e61_espresso/E61_Espresso_Machine.glb",
          "model": "e61_espresso/E61_Espresso_Machine.glb",
          "model_url": "/assets/e61_espresso/E61_Espresso_Machine.glb",
          "cover": "assets/models/e61_espresso/preview.jpg",
          "cover_rel": "e61_espresso/preview.jpg",
          "cover_url": "/assets/e61_espresso/preview.jpg",
          "license": "课程自建资产（项目内部使用）",
          "tris": 96710,
          "bytes": 3087980,
          "suggested_use": "教学扩展：拆装演示/机械原理展示",
          "group": "early_assets"
        }
      ]
    },
    { "id": "open_license", "title": "开放许可特别展（14 件，CC0 / CC BY-NC-ND）", "count": 14, "items": ["…14 件…"] },
    { "id": "stage_g", "title": "阶段 G 新增开放许可（已导入 49 件，CC0 / CC BY-NC-ND）", "count": 49, "items": ["…49 件…"] }
  ],
  "archived": [
    { "id": "zizha_niaozun", "path": "assets/models/zizha_niaozun", "reason": "仅 FBX+贴图，无可直接加载的 glb", "action": "…" }
  ]
}
```

- 单件字段：`id` / `name` / `category` / `group` / `glb`（索引原路径）/ `model`（相对 `assets/models/`）/ `model_url`（`/assets/...`）/ `cover` / `cover_rel` / `cover_url`（无封面时为 `null`）/ `license` / `source` / `source_url` / `period` / `attribution` / `notes` / `suggested_use` / `recommendation` / `tris` / `bytes` / `readme`（以及索引里原有扩展字段如 `meshes`/`nodes`/`materials`）。
- 当前活跃数据：开放许可 12 件（1,399,939 面 / 54,032,228 B）+ 阶段 G 47 件（5,691,507 面 / 129,357,512 B）+ 任务池第 15 项 8 件（159,999 面 / 18,581,296 B）另加 2026 新作特别展 2 件（255,028 面 / 18,075,292 B）= **69 件活跃 / 7,506,473 面**（原 6 件 Smithsonian/教学复原青铜器已升格移入第六常设厅主清单）；`archived` 含 `zizha_niaozun` 与课程早期机械/器物 6 件（E61 咖啡机×2、落地摆钟、行星齿轮整机/剖切、旧版荷叶茶盏，保留归档元数据/模型路径，不进入 Unity）。开放许可 14 件与阶段 G 49 件仅原样展示并保留署名（CC BY-NC-ND 4.0 禁止改编/商用；CC0 可自由使用）；阶段 G 模型 glb 与缩略图不入 `nb9` git 历史，由兄弟仓 `nb9-assets-annex` 分发。任务池第 15 项 8 件为教学示意/同类器物（CC BY 4.0 / CC BY-SA 4.0 / CC0 1.0），非宁波博物馆馆藏真品；须保留署名、来源与改编说明，C07 磨制石斧改编模型以 CC BY-SA 4.0 同方式共享。
- 展示页：`docs/exhibit-preview-v2.html` 的「特别展」Tab 在线时调用本接口，离线回退 `docs/exhibit-preview-data.js` 的 `window.NB9_EXTENDED_STATIC`（由 `docs/build_preview_data.py` 生成）。

### 2.5 后台换展（切换展览的模型）`GET /exhibitions/presets`、`POST /exhibitions/switch`

> **实现状态（2026-12-16）**：已实现。预设文件 `backend/content/exhibition_presets.json`（可随时改，不需重启），
> 当前激活状态持久化在 `backend/data/active_exhibition.json`（运行时文件，不进仓库；不存在时默认 `all` / `revision 0`）。
> 无需鉴权（与展品清单同为公开只读/演示接口；若后续加后台管理再收紧）。

- **单预设详情**：`GET /exhibitions/presets/{preset_id}` 返回 `{version, preset:{id,title,description,exhibit_ids,count}}`；不存在 404 `PRESET_NOT_FOUND`。
- **年代过滤（2026-12-19）**：`GET /exhibitions/presets` 新增可选 `era`（1..20 字，复用“代/朝”口语匹配）并回显，仅保留显式列出的展品中有匹配年代的预设（`all` 无显式清单不参与）；可与 q 组合，current 不变，空/纯空格 422。
- **预设关键词过滤（2026-12-19）**：`GET /exhibitions/presets?q=` 新增可选 `q`（1..40 字，忽略大小写匹配预设 `id/title/description`）并回显；响应新增 `preset_count`（过滤后预设数），仅过滤 `presets[]`，`current` 始终保持当前展出状态；空/纯空格返回 422。
- **预设分区过滤与 q 展区提示（2026-12-19）**：`GET /exhibitions/presets` 新增可选 `zone`（1..99，仅保留显式展品含该分区的预设，`all` 不参与）并回显；`q` 含展区短语且未显式传 `zone` 时自动推断并从关键词剥离，显式 `zone` 优先；`current` 不变。
- **整批换展预设扩充（2026-12-31）**：`exhibition_presets.json` 保留原 7 套并追加 `tea_celadon` 唐宋茶事（6 件）、`timeline` 越地时间线（12 件）、`craft` 明州工巧（10 件），共 10 套；随后 R49 追加 4 套特别展主题预设 `special_glass`（罗马玻璃 32 件）、`special_ceramic_bronze`（陶瓷青铜 5 件，R80 移出 4 件升格青铜器后保留陶瓷/炻器）、`special_world_craft`（世界工艺 15 件）、`special_sculpture_faith`（雕塑信仰 15 件），共 **14 套**。预设项新增 `extended_ids`（null=不限制特别展，列表=只显示这些活跃扩展资产）、`extended_count`、`extended_filter_active`、`keep_main`（true=保持当前主展厅展品集合仅切换特别展）；`current` 与 `POST /exhibitions/switch` 响应同步返回 `extended_ids/extended_filter_active/extended_count/keep_main`。Unity `F4` 面板 5×3 预设按钮与 AI 口令「换一批唐宋茶事 / 换一批罗马玻璃 / 恢复全部展品」同样调用。

**`GET /exhibitions/presets`** 响应 200：

```json
{
  "version": 11,
  "current": {
    "preset": "all",
    "title": "全部展品（38 件）",
    "revision": 0,
    "exhibit_ids": ["bronze_yue_rowing", "…共 38 个…"],
    "count": 38
  },
  "presets": [
    { "id": "all", "title": "全部展品（38 件）", "description": "…", "exhibit_ids": null, "count": 38 },
    { "id": "focus", "title": "重点 6 件", "description": "…", "exhibit_ids": ["bronze_yue_rowing", "…"], "count": 6 },
    { "id": "bronze", "title": "青铜器（2 件）", "description": "…", "exhibit_ids": ["bronze_yue_rowing", "bronze_mirror_chariot"], "count": 2 },
    { "id": "celadon", "title": "窑火青瓷（8 件）", "description": "…", "exhibit_ids": ["…8 个…"], "count": 8 },
    { "id": "silver", "title": "银器（2 件）", "description": "…", "exhibit_ids": ["silver_palace", "silver_pagoda"], "count": 2 },
    { "id": "folk", "title": "民俗竹木（8 件）", "description": "…", "exhibit_ids": ["…8 个…"], "count": 8 }
  ]
}
```

**`POST /exhibitions/switch`** 请求体（`preset` 与 `exhibit_ids` 二选一；都传时以 `exhibit_ids` 为准）：

```json
{ "preset": "focus" }
```
或
```json
{ "exhibit_ids": ["bronze_yue_rowing", "sedan_chair"] }
```

- `preset`：预设 id；`"all"` 恢复全部展品；不存在返回 `404 PRESET_NOT_FOUND`。
- `exhibit_ids`：自定义展出集合，不能为空（`422 VALIDATION_ERROR`）；含未知 id 返回 `404 EXHIBIT_NOT_FOUND`；服务端去重并按清单顺序排列；`preset` 记为 `custom`。
- 响应 200：`{version, preset, title, revision, exhibit_ids[], count, batch_count, batches[]}`，其中 `version = 清单 version + revision`，每切换一次 `revision + 1`；`batches[]` 为当前激活集合按批次配置过滤后的结果（字段同 `GET /exhibits/batches`，换展后空批次省略）；批次配置非法时返回 `500 BATCHES_INVALID` 且不写入新换展状态。
- 生效范围：`GET /exhibits`、`GET /exhibits/version`、`GET /exhibits/{id}`、`GET /panels` 的 `version` 以及 `ETag` 都会跟随；`GET /exhibits` 只返回当前激活的展品。
- 客户端：Unity `ExhibitManager` 下次启动/重新拉取清单时即按新集合实例化；模型文件没变时通过 `ExhibitCache.TryFindModelInOtherVersions` 跨版本复用本地缓存，不重复下载。
- 预设文件不合规返回 `500 PRESETS_INVALID`；状态文件损坏时自动回退为 `all`。

---

### 2.8 语音导览只读清单 `GET /audio/guides`（2026-12-19）

- **单条详情**：`GET /audio/guides/{guide_id}` 返回 `{version, scope, voice, format, guide}`；不存在返回 404 `AUDIO_GUIDE_NOT_FOUND`，口播稿/索引缺失或非法沿用原错误码。
- **定位**：汇总 `docs/audio-scripts.json`（113 条口播稿：38 主展 + 75 扩展/归档简版）与 `docs/audio/voice_index.json` + `docs/audio/<id>.mp3`，返回每条导览的音频可得性与时长，客户端/网页/AI 不必自己拼接两套文件。
- **可选过滤**：`GET /audio/guides?zone=1&available=true&q=青瓷` 可按展品批次分区（1..99）、音频可得性（`available=true/false`）与关键词 `q`（1..40 字，忽略大小写匹配 `id/name/口播稿正文/别名`，支持展区短语提示并剥离）过滤，返回的 `count/available_count/missing_ids/total_*` 与 `items[]` 均只统计过滤后条目；`zone` 超出范围 422，每条 `items[]` 含 `zone`（未知展品为 `null`）。
  - **年代过滤（2026-12-19）**：`GET /audio/guides` 新增可选 `era`（1..20 字，复用“代/朝”口语匹配，如 `唐代`）并回显；每条导览新增 `era` 字段，可与 zone/available/q 组合；计数/缺失清单/总时长按过滤后子集统计，空/纯空格 422。
- **响应**：`{version, scope, voice, format, zone, available, q, count, available_count, missing_ids[], total_audio_bytes, total_duration_sec, script_url, voice_index_url, items[]}`；`items[]` 字段：`id/name/zone/has_audio/audio_url/audio_bytes/audio_duration_sec/duration_sec/inferred/script_chars/script_duration_sec/text_preview`（不重复返回全文，字幕仍取 `/assets/audio-scripts.json`）。
- **当前默认**：113 条导览全部 `has_audio=true`，`audio_url=/assets/docs/audio/<id>.mp3`；`duration_sec` 优先取音频实测时长，缺失时回退口播稿估算时长。38 主展有分组 `zone/era`；75 扩展/归档无主清单分区与年代映射，`zone=null`、`era=""`（按 `zone/era` 过滤时不会命中扩展条目，关键词/可用性过滤仍可检索）。
- **错误**：口播稿缺失 `503 AUDIO_SCRIPTS_MISSING`；口播稿非法/条目缺字段/id 重复 `500 AUDIO_SCRIPTS_INVALID`；音频索引存在但非法 `500 AUDIO_GUIDES_INVALID`。旧 `/assets/audio-scripts.json` 与 `/assets/docs/audio/{file_name}` 契约不变。
### 2.7 电子屏只读配置 `GET /screens`（参考《电子屏.md》，2026-12-19）

- **定位**：少而精的电子屏目录配置，独立文件 `backend/content/screens.json`（可用 `NB9_SCREENS_FILE` 覆盖），**不修改** `exhibits.json` 清单版本、不参与换展与分批、不改场景 YAML。
- **响应**：`{schema_version, description, zone, role, mode, has_media, q, screen_count, max_concurrent_videos, default_muted, default_subtitle, screens[]}`；`screens[]` 字段：`id/name/zone/role/mode/media/poster/exhibit_id/muted/subtitle/autoplay/allow_live_sync/note`。
- **可选过滤**：`GET /screens?zone=&role=&mode=&has_media=&q=` 支持按区域（1..40 字，忽略大小写子串）、角色（`main/process/background/niche/ambient/sync`）、模式（`video/live_sync`）、是否有 `media`（`true/false`）与关键词 `q`（1..40 字，忽略大小写匹配 `id/name/zone/note`）组合过滤并回显，`screen_count` 与 `screens[]` 仅统计过滤后条目；空/纯空格 `zone/q` 或非法 `role/mode` 返回 422。
- **单屏详情**：`GET /screens/{screen_id}` 返回 `{schema_version, screen}`；不存在返回 404 `SCREEN_NOT_FOUND`，配置缺失/非法沿用 503 `SCREENS_MISSING` / 500 `SCREENS_INVALID`。
- **约束**：非空且最多 8 块屏（少而精，避免屏幕墙）；`id` 唯一；仅允许 1 块 `mode="live_sync"` 且必须 `allow_live_sync=true`；禁止自动播放带声音视频（`autoplay=true` 时 `muted` 必须为 true）；`max_concurrent_videos` 1..2（默认 1）。
- **当前默认**：7 块屏（大厅主屏、越窑青瓷过程屏、明州港背景屏、瓦爿墙拆解屏、天一阁藏书壁龛屏、十里红妆氛围屏、公共同步屏）；6 块 `video` 屏 `media=assets/screens/<id>.mp4`、`poster=assets/screens/<id>.jpg`（12 秒 1280×720 H.264 静音循环 + 1280×720 海报），`screen_sync` 的 `media/poster` 保持 `null`；默认静音 + 字幕 + 不自动播放。
- **错误**：缺文件 `503 SCREENS_MISSING`；非法 JSON / 字段不合规 `500 SCREENS_INVALID`。
### 2.9 多展厅目录 `GET /halls`、`GET /halls/{hall_id}`（2026-12-22）

> 把主展厅 38 件展品划分为 6 个独立主题展厅，供 Unity 客户端按当前展厅过滤/按需加载展品，并供 `/ai/chat` 注入展厅上下文做语义意图判断。数据来源 `backend/content/exhibition_halls.json`（`NB9_HALLS_FILE` 可覆盖），只读接口，不改 `exhibits.json` 的 `version`。

- **`GET /halls`** 响应 200：

```json
{
  "schema_version": 1,
  "version": 3,
  "updated_at": "2027-01-01",
  "hall_count": 6,
  "default_hall": "hall_hemudu_folk",
  "halls": [
    {
      "id": "hall_celadon",
      "name": "越窑青瓷厅",
      "theme": "千年窑火 · 越窑青瓷从西晋到五代",
      "era": "西晋 — 五代",
      "era_rank": 4,
      "color": "#4FA3A0",
      "ambient": "#D8F3EF",
      "fog": "#1B2B2A",
      "floor_color": "#24403E",
      "storyline": "从西晋堆塑罐、鸡头壶，到唐代荷叶盏托……一条“青瓷如何走进茶盏与生活”的窑火故事线。",
      "intro": "8 件青瓷与长沙窑执壶，看越窑从西晋到五代的釉色与器形演变。",
      "highlights": ["celadon_mise_bowl", "celadon_chicken_ewer"],
      "exhibit_ids": ["celadon_stack_jar", "…共 8 件…"],
      "exhibit_count": 8,
      "exhibits": [{ "id": "celadon_stack_jar", "name": "西晋越窑青瓷堆塑罐" }],
      "entry": { "x": -16.5, "y": -0.64, "z": -57.4, "yaw": 0.0 },
      "bounds": { "min_x": -22.0, "max_x": -11.0, "min_z": -59.0, "max_z": -8.0 },
      "intents": [
        { "label": "青瓷 · 越窑 · 窑火", "words": ["青瓷", "越窑", "秘色", "茶盏"], "weight": 3 }
      ]
    }
  ]
}
```

- 6 个常设展厅（示例仅列出其中 1 个厅的完整结构）：`hall_hemudu_folk` 河姆渡·民俗厅（4 件，`era_rank=1`）、`hall_celadon` 越窑青瓷厅（8 件，4）、`hall_bronze_silver` 青铜银器厅（4 件，3）、`hall_bamboo` 明清竹刻厅（4 件，5）、`hall_zodiac` 圆明园兽首厅（12 件，6）、`hall_bronze_ritual` 吉金礼器厅（6 件，2）。`era_rank` 越小年代越早，用于“想看更古老的东西”这类相对年代的上下文判断；`color/ambient/fog/floor_color` 为 `#RRGGBB` 装饰配色；`entry` 必须落在 `bounds` 内；`bounds` 为观众所在展厅的水平判定区；2026-12-30 空间扩展后一层四厅各为 11×51 m 纵厅（z[-59,-8]），`hall_zodiac` 位于二层东厅（x[8,22]、z[-58,-20]、`entry.y=13.27`），R80 新增二层西侧 `hall_bronze_ritual` 吉金礼器厅（x[-39.8,-25.8]、z[-3.2,21.2]、`y=13.26`）；Unity `FindHallAt(x,z,y)` 以 `y>6` 区分楼层，后端 `entry` 必须落在 `bounds` 内且展品坐标随所属厅地面高度摆放。
- **`GET /halls/{hall_id}`** 返回 `{version, hall:{…}}`；不存在 404 `HALL_NOT_FOUND`。
- **校验与错误**：配置缺失 503 `HALLS_MISSING`；配置非法（字段超出、颜色非 `#RRGGBB`、entry 不在 bounds 内、展品不存在/重复/未全覆盖、highlights 不在厅内、default_hall 无效）500 `HALLS_INVALID`。
- **AI 上下文注入**：`POST /ai/chat` 读取 `state_snapshot.hall.id` 作为“用户当前所在展厅”，注入【展厅目录】系统消息（每厅 id/名称/主题/年代/代表文物/故事线/意图词 + 当前展厅 + 使用规则）；`switch_hall` 与 `swap_exhibit` 已加入后端工具白名单（共 18 个工具，见 `docs/runtime-ai-tools.json`）。规则：模糊表达（如“想看更古老的东西”“带我去有故事的地方”）结合当前展厅与目录做语义判断，唯一确定才调用一次 `switch_hall`（不同时再调 `move_to`/`teleport_to`）；同时符合多个展厅或信息不足时先不调用工具，用一句简短中文推荐 2–3 个候选展厅请用户选择；目标正是当前展厅时直接说明并介绍故事线。`swap_exhibit` 支持 `action=next/prev/restore/set/batch`：`set` 的 `exhibit_id` 可为展品 id 或名称（单件换展，保留）；`batch` 搭配 `preset_id`（整批预设 id，如 `all`/`focus`/`tea_celadon`/`special_glass`，未知预设返回 422 `INVALID_ARGUMENT`）用于云端处理“换掉一批展品/换一批唐宋茶事”等整批换展请求，响应返回 `action`、`preset_id`、`exhibit_count` 等与实际应用结果；本地高频换展词仍由 Unity `exhibit_swap` 快路径处理（R89）。

### 2.10 动态展厅 `GET/POST /dynamic-halls`、`GET/PUT/DELETE /dynamic-halls/{hall_id}`、`PATCH /dynamic-halls/{hall_id}/layout/{exhibit_id}` 与后台页（2026-12-29）

> 在默认六个常设展厅之外，后台可自由组合展品、静态/动态展台、摆位、单展位配音与故事文字，生成不同主题的专题/临展厅。数据来源 `backend/content/dynamic_halls.json`（`NB9_DYNAMIC_HALLS_FILE` 可覆盖），独立于 `exhibition_halls.json` 与 `exhibits.json`，不修改默认六厅与清单 `version`。

- **`GET /dynamic-halls`** 响应 200：返回 `{schema_version, version, updated_at, max_halls, max_exhibits_per_hall, hall_count, halls[]}`（当前基线 version=3 共 6 个示例厅：青瓷与银作·对话厅 4 / 史前文明 5 / 宁波人的一生 4 / 竹上文心 4 / 圆明园十二兽首 12 / 唐宋茶事·青瓷雅集 6）。每个动态厅含主题/年代/配色/故事字段（`story_title/storyline/intro/question/next_hint`）、`music`、`default_pedestal_mode`、`tags`、`highlights`、`exhibit_ids/exhibits`、`entry/bounds` 与 `layout[]`；`layout[]` 每项含 `exhibit_id/exhibit_name/position{x,z}/rotation_y/scale/pedestal_mode/pedestal_style/pedestal_radius/pedestal_height/featured/story_title/story/voiceover_id/voiceover_name`，其中 `pedestal_mode` 已按厅级默认值解析为 `static` 或 `dynamic`，`voiceover_id` 为空表示跟随展品模型默认配音，非空时覆盖为指定音频导览（须存在于 `docs/audio-scripts.json`）。
- **`POST /dynamic-halls/ai-draft`**（2026-12-29，P3 AI 辅助策展，只读不落盘）：请求体 `{exhibit_ids: string[], prompt?: string, name?: string, palette?: string, use_ai?: boolean}`（1–12 件、不可重复、须存在于主清单；未知/重复/空列表 422 `DYNAMIC_HALL_DRAFT_INVALID`）；按所选展品与可选主题提示生成主题展厅草案，返回 `{schema_version, generated_from_version, provider("deepseek"|"local"), fallback_reason, draft}`。`draft` 含 `name/theme/palette/color/ambient/fog/floor_color/music/story_title/storyline/intro/question/next_hint/featured_id/tags/exhibit_ids/exhibits[]`（`exhibits[]` 含 `exhibit_id/exhibit_name/story_title/story`）；AI 服务启用时调用 DeepSeek 生成（仅依据展品名称/年代/类别/摘要，不编造未给出的馆藏事实，文案定位教学示意），未启用/预算限流/网络或解析失败时自动回退本地确定性策展并给出 `fallback_reason`。该接口不写入 `dynamic_halls.json`、不改变版本；后台可在预览后继续修改并点击「一键生成主题展厅」，或用「AI 重写当前厅文案」先在预览弹窗中查看打字机草案（点击可跳过）再应用到当前编辑表单（仍需保存才生效）。
- **`GET /dynamic-halls/admin-status`**（2026-12-29，P3 权限管理，只读、须定义在 `GET /dynamic-halls/{hall_id}` 之前）：返回 `{auth_required, authorized, token_present}`；`auth_required` 表示后端是否设置了 `NB9_DYNAMIC_HALLS_TOKEN`，`authorized` 表示当前请求携带的 `X-NB9-Admin-Token` 是否有效（未启用令牌时恒为 true），不泄露令牌内容。
- **`GET /dynamic-halls/export`**（2026-12-29，P3 跨设备同步，只读、须定义在 `GET /dynamic-halls/{hall_id}` 之前）：导出当前全部动态厅配置，返回 `{schema_version, exported_at, app:"nb9-dynamic-halls", version, content:{…完整 dynamic_halls.json 结构…}}`；不写盘、不改版本，供另一台电脑/队友通过后台或 `POST /dynamic-halls/import` 导入。
- **`POST /dynamic-halls/import`**（2026-12-29，P3 跨设备同步，写接口走 `_require_admin`）：导入导出信封 `{content:{…}, mode?}` 或原始 `dynamic_halls.json` 结构 `{halls:[…], mode?}`；`mode="merge"`（默认）按展厅 id 合并，同 id 覆盖更新、保留现有其它厅，`mode="replace"` 用导入内容全量替换动态厅并移除未包含的厅。先做完整 schema/展品与配音引用/上限校验，非法返回 422 `DYNAMIC_HALL_IMPORT_INVALID` 且不破坏旧文件；全部相同（含仅顺序相同）时幂等不改版本；有变更时版本 +1 并原子写回，返回 `{version, hall_count, mode, changed, imported, created[], updated[], removed[], skipped[], hall_ids[]}`。本机 `max_halls/max_exhibits_per_hall` 限制保持不变。
- **`GET /dynamic-halls/version`**（2026-12-29，P3 性能优化，须定义在 `GET /dynamic-halls/{hall_id}` 之前）：轻量版本探针，返回 `{version, hall_count, updated_at, max_halls}`（不含 `halls[]` 与布局明细）；供 Unity 2.5s 轮询先探测版本，仅 `version/hall_count` 变化时才拉取完整 `/dynamic-halls`，未变化时避免每 2.5s 下载整份配置；探针不可用时 Unity 自动回退完整轮询。
- **`GET /dynamic-halls/templates`**（2026-12-29，须定义在 `GET /dynamic-halls/{hall_id}` 之前）：读取 `backend/content/dynamic_hall_templates.json`（`NB9_DYNAMIC_HALL_TEMPLATES_FILE` 可覆盖），返回 `{schema_version, template_count, templates[]}`；每套模板含 `id/name/subtitle/theme/palette/music/exhibit_ids/exhibit_names/featured_id/story_title/storyline/intro/question/next_hint`。预置 5 套主题：`prehistoric`「史前文明」、`ningbo_life`「宁波人的一生」、`celadon_silver`「青瓷与银作·对话厅」、`bamboo_ink`「竹上文心」、`zodiac`「圆明园十二兽首」；模板仅作后台生成时的快捷预设，不自动写入动态厅配置。文件缺失 503 `DYNAMIC_HALL_TEMPLATES_MISSING`，非法/引用未知展品 500 `DYNAMIC_HALL_TEMPLATES_INVALID`。
- **`GET /dynamic-halls/{hall_id}`** 返回 `{version, hall:{…}}`；不存在 404 `DYNAMIC_HALL_NOT_FOUND`。
- **`GET /dynamic-halls/{hall_id}/narration`**（2026-12-29，P3 口播稿批量生成）：按当前已保存的厅配置实时整理语音导览口播稿，返回 `{schema_version, hall_id, hall_name, theme, generated_from_version, words_per_second, voice, format, total_chars, estimated_duration_sec, estimated_duration_label, welcome, sections[], closing, full_text}`；`sections[]` 按展位顺序包含 `index/exhibit_id/exhibit_name/story_title/text/chars/duration_sec/voiceover_id/voiceover_name/voiceover_source(default|custom)/featured`，其中 `voiceover_id` 优先取单展位 `voiceover_id`、为空回退展品默认配音 id；按每秒 4 字估算时长（`chars` 为去除空白后的字符数）。`?format=text` 返回 `text/plain; charset=utf-8` 附件（`narration_<hall_id>.txt`），`full_text` 含【开场】【第 N 件 · 展品名】【结语】结构；不存在 404 `DYNAMIC_HALL_NOT_FOUND`。该接口只读、不落盘、不修改 `docs/audio-scripts.json` 与 `dynamic_halls.json`。
- **后台写接口**：
  - `POST /dynamic-halls/batch`（2026-12-29，P3）按主题模板批量生成/覆盖动态展厅：请求体 `{template_ids?: string[], overwrite?: boolean}`（`template_ids` 为空表示按顺序处理全部 5 套模板，未知模板 422 `DYNAMIC_HALL_BATCH_INVALID`）；按 `id=dyn_<template_id>` 或同名展厅判定已存在——默认跳过（`reason=exists`），`overwrite=true` 时以模板重建并保留原展厅 id；新建受 `max_halls` 上限约束（超限跳过 `reason=max_halls`）；全部新建/覆盖在一次写入中完成、版本只递增 1 次，无可写变更时不落盘不改版本；返回 `{version, hall_count, created[], updated[], skipped[], hall_ids[]}`（条目含 `template_id/id/name`，skipped 另含 `reason`）；
  - `POST /dynamic-halls` 新增（201，`version + 1`；重复 id 409 `DYNAMIC_HALL_EXISTS`）；
  - `PUT /dynamic-halls/{hall_id}` 整体更新（200，`version + 1`；不存在 404；路径 id 与请求体不一致 422）；
  - `PATCH /dynamic-halls/{hall_id}/layout/{exhibit_id}` 单展位局部更新（200，`version + 1`，返回 `{version, hall, booth}`）：请求体为 `LayoutItemPatch`，所有字段可选 —— `exhibit_id`（换模型，同厅不可重复；未同时提交 `story_title/story/voiceover_id` 时自动回到新展品默认）、`position/rotation_y/scale/pedestal_mode/pedestal_style/pedestal_radius/pedestal_height/featured/story_title/story/voiceover_id`；换模型时 `highlights` 中的旧展品 id 自动替换为新 id；未见展位 404 `DYNAMIC_BOOTH_NOT_FOUND`，未知配音/未知模型 422；
  - `DELETE /dynamic-halls/{hall_id}` 删除（200，返回 `{deleted, version, hall_count}`；不存在 404）。
  - 写接口默认开放（本地演示/后台阶段）；设置环境变量 `NB9_DYNAMIC_HALLS_TOKEN` 后，写请求须携带请求头 `X-NB9-Admin-Token`，缺失/错误返回 401 `DYNAMIC_HALLS_UNAUTHORIZED`。读接口始终公开。
- **管理后台页面**：`GET /admin` 与 `GET /admin/dynamic-halls` 返回单文件管理页 `backend/app/static/admin_dynamic_halls.html`（无外部依赖）。支持**跨设备同步**：顶部「⤓ 导出 JSON」下载当前完整配置（`nb9_dynamic_halls_<时间>.json`），「⤒ 导入 JSON」选择导出文件或 `dynamic_halls.json` 后弹确认框选择合并（确定，同 id 覆盖、保留其它厅）或替换（取消，替换全部动态厅），导入完成后自动刷新列表并载入首个新增/更新厅；顶部「🔑 令牌」可设置/清除保存在 `localStorage` 的 `X-NB9-Admin-Token` 管理令牌（401 时仍会自动弹窗提示输入）；页面启动与每次修改令牌后调用 `GET /dynamic-halls/admin-status` 校验，按钮实时显示「🔑 令牌（开放）」「🔐 需令牌」「🔐 已授权」并在底部提示当前权限状态。另支持展品库搜索与多选（最多 12 件）、**主题模板快捷按钮**（点击自动勾选推荐展品、带入主题名称/配色/故事文案与主展品，仍可继续增删展品或修改主题名）、**「✨ AI 生成主题与故事草案」**（可填可选策展提示，调用 `POST /dynamic-halls/ai-draft` 后在左侧展示 DeepSeek/本地智能策展草案预览，自动填入主题名与配色，点击「一键生成主题展厅」时把故事线/开场/问题/分站故事一并落库）、**「✨ AI 重写当前厅文案」**（按当前展位顺序重写主题/故事线与每件展品故事，先在预览弹窗以打字机动画展示故事线并列出各展品故事，可点击跳过；点「应用到当前编辑表单」后才写入编辑区并标记未保存，再点「保存并同步前端」落库）、**「⚡ 一键补全全部模板厅」**（调用 `POST /dynamic-halls/batch` 一键补齐尚未生成的模板厅，已存在自动跳过、受总厅数上限约束，完成后自动刷新列表并载入新厅）、填写主题名/展厅 id/风格模板后「一键生成主题展厅」自动网格排布；单展位卡片可换模型、换配音（`GET /audio/guides` 列表带试听）、切换静态/动态展台、台型/主展/坐标/朝向/缩放/台径/台高与故事文字；**「复制为新厅」**一键复制当前厅为 `*_copy` 新厅（名称追加“·副本”，展品组合/摆位/故事/配音完整保留，校验厅数上限）；**「🎙 口播稿」**弹窗按当前保存版本实时生成全场口播稿（显示总字数/预计时长/建议音色、按展位分段的默认或指定配音信息），支持一键复制全稿与下载 TXT 附件；右侧每 1.5s 轮询 `/dynamic-halls` 实时预览（含可拖拽 SVG 平面图、全屏预览）；保存走 `PUT /dynamic-halls/{id}`，后台修改后已打开的前端无需刷新即可看到变化。
- **展台与布局模型**：`pedestal_style` 取 Unity `PedestalStyle` 枚举名 `RoundClassic/SquareStepped/WideDrum/TallSlim/FeaturedGrand`；`default_pedestal_mode` 为 `static` 或 `dynamic`，单件可用 `pedestal_mode` 覆盖（静态常驻/动态对象池）。坐标为厅内局部坐标（米），`entry` 必须在 `bounds` 内；每厅默认上限 `max_exhibits_per_hall=12`，总厅数上限 `max_halls=8`。
- **校验与错误**：配置缺失 503 `DYNAMIC_HALLS_MISSING`；文件非法或引用未知展品/配音 500 `DYNAMIC_HALLS_INVALID`。写请求校验失败 422（结构/几何检查为 `VALIDATION_ERROR`，引用/重名默认厅/数量上限为 `DYNAMIC_HALLS_INVALID`）：展品须存在于主清单、同厅不可重复、`highlights` 必须在 `layout` 中、展台离墙 ≥0.30m、两展台边缘间距 ≥0.20m、展台边缘距入口点 ≥1.40m、不得使用默认六厅 id、不得超过厅数/展品数上限。
- **当前示例**：2 个动态厅 ——（1）`dyn_celadon_silver`「青瓷与银作·对话厅」：组合越窑青瓷与南宋银器 4 件，混合 `static`（银殿、银塔主展台 `FeaturedGrand`）与 `dynamic`（鸡头壶、秘色瓷碗）两类展台，配独立主题故事与每件展品故事文字；（2）`dyn_prehistoric`「史前文明」：由后台勾选 5 件展品（河姆渡文化木屐、鹰形陶豆、羽人竞渡纹铜钺、神人马车画像铜镜、青瓷堆塑罐）一键生成，木屐为动态展台+主展台、其余静态展台，展示静态/动态混用与可自由替换展品组合。
- **Unity 端（P2/P3 性能优化）**：动态展厅展位支持 `voiceoverId` 覆盖（`ExhibitAudioGuide.AudioKeyFor` 优先取单展位配音，空则回退展品 id）；`HallManager` 每 2.5s 先轮询轻量 `GET /dynamic-halls/version`（字段 `DynamicHallsVersionResponse`），仅版本/厅数变化或探针失败时才拉取完整 `/dynamic-halls`，并比对布局签名重建当前动态厅展品与展台（当前厅被删除时回退默认厅并传送到入口）；配置未变时跳过重复 `BuildStage`；新增多动态厅缓存清理 `PruneDynamicStagesAndCaches` / `ExhibitManager.PruneDynamicCaches(activeHallIds)`，后台删除动态厅后释放对应舞台根、静态台缓存与动态展台对象池；动态展台按 `厅|展品|台型|台径|台高|碰撞` 键在 `DynamicPedestalPool_<hallId>` 下对象池复用（批次卸载/切厅/`ClearExhibits` 时回收，单厅最多池化 12 座，布局签名变化清空闲旧尺寸池），避免重载反复重建整座展台；后台保存无需重启服务即可在前端看到变化。真机 PICO Neo 3 性能复测仍待设备连接后执行。
- **AI 导览（P3，2026-12-29）**：`POST /ai/chat` 的【展厅目录】系统上下文在默认六厅后追加【动态展厅】段（每厅的 `id/名称/主题/年代/件数/展品名/故事线/问题`），并把 `state_snapshot.hall.id` 命中动态厅的情况注入为“用户当前所在展厅”；AI 可用 `switch_hall` 直接前往动态厅（例如“带我去史前文明厅”）。动态厅不可用/配置非法时安全降级为仅默认六厅，不影响聊天。

---

## 3. 实现状态与分工

| 接口 / 能力 | 状态 | 负责 | 验收 / 备注 |
| --- | --- | --- | --- |
| `GET /ping` | 已实现 | C | 返回 `pong` |
| `GET /docs`、`GET /` | 已实现 | C | Swagger 文档；`/` 307 跳到 `/docs` |
| 登录 / 注册 / 当前用户 / 退出（`GET /login`、`/auth/*`） | **已移除（暂缓）** | — | 应要求先从工程移除登录场景与相关接口，留到项目最后阶段；`test_health.py` 断言这些路径返回 404 |
| `GET /exhibits` | 已实现 | C | 清单 JSON，含 `version` 与资源地址（F5）；38 件主展品（20 宁波 + 12 兽首 + 6 吉金礼器），ETag/304 |
| `GET /exhibits/version` `/exhibits/{id}` `/panels` | 已实现 | C | 轻量版本号、单件详情、展板清单 |
| `GET /exhibits/extended` | 已实现（C-1，2026-12-19 扩充） | C | 读取 `extended_index.json` 的只读索引（开放许可 12 + 阶段 G 47 + 任务池第 15 项 8 + 2026 新作特展 2 = 69 件活跃 / 7,506,473 面；`archived` 含课程早期机械/器物 6 件与 `zizha_niaozun`），ETag/304，校验 id 唯一/glb 存在/魔数 `glTF`；不并入 `/exhibits` |
| `GET /exhibits/batches` | 已实现（T20） | C | 批次/分区元数据与 `?zone=` 查询，随换展 revision 与激活集合联动；独立 `exhibit_batches.json`，不改 `/exhibits` 字段与清单 version |
| `GET/HEAD /assets/{path}` | 已实现 | C | 模型 / 图片下载，`model_url` 可直接访问；仅放行白名单后缀，防目录穿越（F6） |
| `GET /exhibitions/presets` `POST /exhibitions/switch` | 已实现 | C | 后台切换展览的模型（按预设或自定义 id 集合），`revision + 1` → 有效 `version` 递增 |
| `GET /halls` `GET /halls/{hall_id}` | 已实现（2026-12-22 起） | C | 多展厅目录：6 个主题展厅（主题/故事线/装饰配色/入口与边界/展品清单/语义意图词/本章问题与下一章），完整覆盖 38 件展品且互不重叠；只读，不改 `/exhibits` 的 `version`（隔断 `museum_partitions.json` 由 Editor 菜单 ⑨ 固化到场景 `_HallPartitions`，无单独 HTTP 接口） |
| `GET /dynamic-halls/version` `GET /dynamic-halls/templates` `GET /dynamic-halls/admin-status` `GET /dynamic-halls/export` `POST /dynamic-halls/import` `POST /dynamic-halls/batch` `POST /dynamic-halls/ai-draft` `GET /dynamic-halls/{hall_id}/narration` | 已实现（P3，2026-12-29） | C | 版本探针、5 套模板、权限状态、导出/导入（merge/replace，422 不破坏旧文件）、批量补全、AI 策展草案（DeepSeek+本地回退）、口播稿；静态路径均在 `{hall_id}` 之前 |
| `GET/POST /dynamic-halls` `GET/PUT/DELETE /dynamic-halls/{hall_id}` `PATCH /dynamic-halls/{hall_id}/layout/{exhibit_id}` | 已实现（P0–P2，2026-12-29） | C | 动态展厅：默认六厅之外自由组合展品、静态/动态展台、摆位/配音/故事；独立 `dynamic_halls.json`，单展位 PATCH + 几何/配音校验，不修改默认五厅与清单 `version`；写接口可选 `NB9_DYNAMIC_HALLS_TOKEN` |
| 后台管理页 `GET /admin` `/admin/dynamic-halls` | 已实现（P2，2026-12-29） | C | 单文件后台：勾选展品一键生成主题展厅、单展位换模型/配音/静态动态/摆位/故事、1.5s 实时预览 |
| 版本校验与客户端缓存 | 已实现（服务端 ETag/304 + 客户端 T6 缓存、换展跨版本复用） | C + B | 重复启动不重复下载（F8）；换展后只加载激活展品 |
| 语音导览音频 | 已实现（E-4） | C | `GET/HEAD /assets/docs/audio/{file_name}`（单层 `.mp3`/`.json`，ETag/304，Range/206）与 `GET/HEAD /assets/audio-scripts.json`；仅只读 `docs/audio/`、`docs/audio-scripts.json`，不并入 `/exhibits` 清单 |
| 后台管理界面 / 接口 | 已实现（动态展厅页，2026-12-29） | C | `/admin/dynamic-halls` 本地后台页面；其余后台能力待后续规划 |

---

## 3.1 运行时 AI 代理接口（2026-12-19 已实现）

> F-3 运行时 AI 助手云接入代理；AI-C1–AI-C9 已全部确认，后端通过 `backend/app/ai.py` 实现并代理 DeepSeek `deepseek-flash`。密钥仅从服务端环境变量或 `backend/.env` 读取（`NB9_DEEPSEEK_API_KEY`，`.env` 不入库、不随响应/日志返回）；测试可用 `NB9_AI_DISABLE_DOTENV=1` 隔离。完整设计、预算/限流/隐私与降级见 [runtime-ai-cloud-integration.md](design/runtime-ai-cloud-integration.md) §10。

| 路径 | 用途 | 当前状态 |
| --- | --- | --- |
| `GET /ai/status` | 只读能力/开关/限额/隐私确认状态，不返回密钥或上游地址 | ✅ 已实现 |
| `POST /ai/chat` | 文本/工具调用会话（18 工具白名单，含 `switch_hall` 切换展厅与 `swap_exhibit` 换展；最多 3 调用、预算熔断、可选 SSE 封装；自动注入展厅目录上下文） | ✅ 已实现 |
| `POST /ai/asr` | 语音转写（整段非流式，wav/ogg/opus，≤120 秒、≤8 MiB，不落盘） | ✅ 已实现 |
| `POST /ai/tts` | 文本转语音（`stella`/`tide`，wav/pcm，不落盘；语速不可调） | ✅ 已实现 |
| `POST /ai/vision` | 虚拟相机截图问答（必须 `confirmed=true`、1–2 张、≤512×512、不落原图） | ✅ 已实现 |
| `GET /ai/knowledge?q=&limit=&zone=&category=&source=&era=&tag=` | 本地展品知识检索（主清单 + 扩展索引 + 语音导览稿的轻量 RAG；`/ai/chat` 自动注入前 3 条上下文）；支持常见别名加权（含“青瓷枕/瓷枕”“车马镜/神人车马镜”“十二生肖/生肖兽首”等；别名词也参与二字匹配）、年代/类别短值反含查询匹配（如“唐代有哪些”“青铜器有哪些”）及口语后缀匹配（如“宋代有哪些”“清朝有哪些”“瓷器有哪些”按“代/朝/器”前 1–2 字匹配年代/类别字段；`category` 过滤与单条详情同样支持该口语匹配，如 `category=瓷器` 可匹配越窑青瓷；`source` 可选按来源过滤（如主展品/扩展展品/语音导览，忽略大小写子串匹配）、`era` 可选按年代过滤（1..20 字，复用“代/朝”口语匹配，如 `era=唐代`/`era=宋代`）、`tag` 可选按标签过滤（1..20 字，忽略大小写子串匹配条目 `tags` 任一项））、多关键词（空格/标点分隔）分词加权、可选 `zone` 展区过滤、可选 `category`（1..30 字不区分大小写子串）类别过滤与最低分阈值 `0.5`（过滤仅正文单二字重合的噪声，同时容忍展品名错 1 字如“万工桥”），结果返回 `zone` | ✅ 已实现 |
| `GET /ai/knowledge/{exhibit_id}?zone=&category=&era=&tag=` | 按展品 id 精确读取单条知识（支持可选 `zone`/`category`/`era`/`tag` 过滤；不存在或不匹配返回 404 `KNOWLEDGE_NOT_FOUND`），返回 `{api_version, id, result}` | ✅ 已实现 |
| `POST /ai/feedback` | 可选本地脱敏质量反馈（默认关闭；`NB9_AI_FEEDBACK_ENABLED=1` 开启，仅写本地 JSONL，不上传云端） | ✅ 已实现（默认关闭） |

- **来源过滤（2026-12-19）**：`POST /ai/chat` 新增可选 `source`（1..20 字，忽略大小写子串匹配知识条目来源，如 `主展品`/`扩展展品`/`语音导览`），同步约束知识检索与当前查看展品兜底；空字符串 422。
- **别名扩充（2026-12-19）**：知识检索别名新增“鸡首壶”（`celadon_chicken_ewer`）、“双鹤纹执壶”（`celadon_crane_ewer`）、“神人马车画像镜/车马画像镜”（`bronze_mirror_chariot`）。
- **过滤参数空白校验（2026-12-19）**：`GET /ai/knowledge`、`GET /ai/knowledge/{exhibit_id}` 与 `POST /ai/chat` 对 `category`/`source`/`era`/`tag` 的纯空格值统一返回 422 `VALIDATION_ERROR`，不再静默忽略。
  - **来源过滤（2026-12-19）**：新增可选 `source`（1..20 字，忽略大小写子串匹配条目来源）并参与单条查找，不匹配/不存在 404 `KNOWLEDGE_NOT_FOUND`，空串 422。

- **本地 `save_note` 联动（2026-12-19）**：`/ai/chat` 请求新增可选 `execute_local_tools`（默认 `true`）；为 `true` 时服务端直接执行白名单中的 `save_note`（参数 `text`、`anchor_type=exhibit|position|session`、`anchor_id`，`exhibit` 时写入 `exhibit_id`，并在便签中保留 `anchor_type`/`anchor_id`，`position` 空间锚点仅保留 `anchor_type=position` 与清洗后的 `anchor_id`（不写 `exhibit_id`）），写入本地便签并返回 `tool_results:[{id,name,ok,result|error}]`，该调用不再出现在待执行的 `tool_calls` 中；便签关闭/超限/内容为空时返回 `ok:false` 与 `AI_NOTES_DISABLED`/`AI_NOTES_LIMIT`/`VALIDATION_ERROR` 错误对象，不影响聊天 200。`execute_local_tools=false` 时保持旧行为（`save_note` 留在 `tool_calls` 由客户端处理）。
- **`query_task_state` 协议边界（2026-12-19）**：`execute_local_tools=true`（默认）时服务端只执行白名单 `save_note`；`query_task_state` 始终保留在响应 `tool_calls` 中，由 Unity 客户端读取本地任务状态后执行，服务端不接触任务状态/场景，也不会出现在 `tool_results`。`execute_local_tools=false` 时所有工具均留给客户端。该边界由 `test_ai.py::test_chat_never_executes_query_task_state_server_side` 显式锁定。
- **聊天知识上下文可选展区过滤（2026-12-19）**：`/ai/chat` 请求新增可选 `zone`（整数 1–99）；传入时仅用该展区主展品检索知识上下文与 `knowledge_refs`，不传时保持全库检索；非法 `zone`（如 0）返回 422 `VALIDATION_ERROR`。
- **聊天当前查看展品兜底（2026-12-19）**：`/ai/chat` 从 `state_snapshot.ui` 只读提取当前展品 id（`inspect.active=true` 时取 `inspect.exhibit_id`，否则取 `ui.active_exhibit_id`）；若该 id 命中知识库（并满足可选 `zone` 过滤）且不在检索结果中，则置顶加入知识上下文并标注 `【当前查看】`，同时进入 `knowledge_refs`（`score=0`），用于“它/这个”等指代问答；未知 id 静默忽略。
- **聊天知识上下文可选类别过滤（2026-12-19）**：`/ai/chat` 请求新增可选 `category`（1..30 字）；传入时知识检索与当前查看展品兜底都按条目 `category` 不区分大小写子串过滤，可与 `zone` 组合；非法空字符串返回 422。
- **聊天知识上下文可选年代过滤（2026-12-19）**：`/ai/chat` 请求新增可选 `era`（1..20 字，复用“代/朝”口语匹配，如 `唐代`/`宋代`）；传入时知识检索与当前查看展品兜底都按条目 `era` 过滤，可与 `zone`/`category` 组合；空字符串返回 422。
- **聊天知识上下文可选标签过滤（2026-12-19）**：`/ai/chat` 请求新增可选 `tag`（1..20 字，忽略大小写子串匹配条目 `tags`）；传入时知识检索与当前查看展品兜底都按标签过滤，可与 `zone`/`category`/`era` 组合；空字符串返回 422。
- **服务/临展上下文注入（2026-12-29 更新）**：`/ai/chat` 识别开放时间、门票预约、寄存、无障碍、临展、服务台等关键词时，追加一条本地服务系统消息：已确认（`verified=true`）条目可据此简要回答并提醒以官方最新公告/现场服务台为准，未确认条目禁止编造；信息文件缺失或非法时静默跳过，不影响聊天。
错误码：`AI_DISABLED`、`AI_NOT_CONFIRMED`、`AI_BUDGET_EXCEEDED`、`AI_RATE_LIMITED`、`AI_TIMEOUT`、`AI_UPSTREAM_ERROR`、`AI_AUDIO_TOO_LONG`、`AI_PAYLOAD_TOO_LARGE`、`AI_VISION_NOT_ALLOWED`、`AI_FEEDBACK_DISABLED`、`AI_FEEDBACK_STORE_FAILED`；错误响应结构为 `{"code": "...", "message": "..."}`，客户端在错误/超时/未确认时回退 F-2 离线 Mock/本地命令词/离线导览。
- **会话限流（2027-01-01 更新）**：`/ai/chat` 与 `/ai/asr`、`/ai/tts`、`/ai/vision` 共用每会话 1 小时滚动窗口上限（`NB9_AI_MAX_REQUESTS_PER_SESSION`，默认 240；一次语音问答通常消耗 ASR+Chat+TTS 3 次）；超限返回 429 `AI_RATE_LIMITED`，message 含约多少分钟后恢复；窗口过期自动恢复，不再整局永久锁死。Unity 客户端媒体请求携带当前 `RuntimeAiManager.SessionId`，不再统一使用固定 `"unity"`；客户端本地镜像计数同样按 1 小时滚动窗口自动过期。
- 现有接口（`/ping`、`/exhibits*`、`/panels`、`/assets/*`、`/exhibitions/*`）契约不变。

## 3.2 本地观展便签与会话复盘（2026-12-19 已实现，仅存本机）

- **定位**：F-3 运行时 AI 的本地记忆最小实现；默认数据文件 `backend/data/ai_notes.json`（已被 `.gitignore` 忽略，`NB9_AI_NOTES_FILE` 可覆盖），`NB9_AI_NOTES_ENABLED=0` 可关闭（关闭后返回 403 `AI_NOTES_DISABLED`）；**不上传云端**。
- **接口**：
  - `GET /ai/notes?session_id=&exhibit_id=&anchor_type=&tag=&q=&zone=&category=&limit=`：列出便签（`anchor_type=session|exhibit|position` 可选过滤，`tag` 可选精确过滤 1..16 位小写字母/下划线，`q` 1..50 字关键词对 `text/tag/exhibit_id/anchor_id` 不区分大小写子串匹配，`zone` 1..99 按展品分区映射过滤且保留 `exhibit_id` 匹配的便签，`category` 可选 1..30 字按展品类别口语匹配过滤，`limit` 1..100，默认 100）；`count` 为当前返回数、`total` 为命中过滤条件的总数；返回 `{api_version, enabled, session_id, count, total, tags, items[], session_count?}`。
  - `POST /ai/notes`：请求体 `{session_id?, exhibit_id?, anchor_type?, anchor_id?, text, tag?}`（`anchor_type` 省略时按 `exhibit_id` 非空推导为 `exhibit`，否则 `session`；`anchor_id` 允许字母数字 `_ . , : = -` 最长 64；`session_id`/`exhibit_id` 仅字母数字 `_ . -`，`tag` 默认 `note`）；文本入口对 `sk-*`/邮箱/手机号脱敏、换行折成空格、截断 300 字；返回 `{api_version, stored, note, session_note_count, session_count}`。
  - `GET /ai/notes/review?session_id=&zone=&category=`：确定性本地复盘（不调用 LLM），可选 `zone`（1..99）与 `category`（1..30 字，类别口语匹配）只统计命中便签并重新计算 `tags/by_zone/by_category/exhibits/latest/summary`（`stamps` 仍为会话整体）；返回 `{api_version, session_id, zone, category, generated_at, note_count, tags, anchors:{session,exhibit,position}, by_zone{}, by_category{}, exhibits[], latest[], stamps:{available,collected_count,total,completed,items[]}, summary}`；`by_category` 按展品类别统计带 `exhibit_id` 的便签数；`anchors` 为各锚点类型数量，`by_zone` 按展品分区统计带 `exhibit_id` 的便签数，存在空间便签时 summary 追加“其中空间便签 N 条”；`stamps` 读取本地印章进度（印章关闭/文件缺失/损坏时 `available=false` 空值，不影响复盘），有收集时 summary 追加“已收集 X/Y 枚数字印章”。
  - **关键词过滤（2026-12-19）**：新增可选 `q`（1..50 字，忽略大小写匹配便签正文、`exhibit_id`、`anchor_id` 或 `tag`，并扩展匹配展品名/类别/年代/知识别名）并回显，可与 `zone`/`category` 组合；过滤后重算 `note_count/tags/anchors/by_zone/by_category/exhibits/latest/summary`，`summary` 标注“关键词 …”，空/纯空格 422。
  - **锚点分布（2026-12-19）**：`GET /ai/notes/review` 响应新增 `by_anchor_id{}`，按非空 `anchor_id` 统计过滤后便签数（带展品便签计入展品 id，空间便签计入坐标键）；随过滤重算，不含便签原文。
  - **标签过滤（2026-12-19）**：`GET /ai/notes/review` 新增可选 `tag`（1..16 字，小写字母/下划线，与便签 tag 精确匹配）并回显，可与 zone/category/q 组合；过滤后重算统计并在 `summary` 标注“标签 …”，非法格式 422。
  - **锚点过滤（2026-12-19）**：`GET /ai/notes/review` 新增可选 `anchor_type=session|exhibit|position` 并回显，可与 zone/category/tag/q 组合；过滤后重算统计并在 `summary` 标注“锚点 …”，非法枚举 422。
  - **展品过滤（2026-12-19）**：`GET /ai/notes/review` 新增可选 `exhibit_id`（≤64 字，按便签 `exhibit_id` 精确过滤）并回显，可与 zone/category/era/anchor_type/tag/q 组合；空/纯空格 422；过滤后重算统计并在 `summary` 标注“展品 …”。
  - **锚点 ID 过滤（2026-12-19）**：`GET /ai/notes/review` 新增可选 `anchor_id`（≤120 字，按便签 `anchor_id` 精确过滤）并回显，可与 anchor_type/zone/category/era/exhibit_id/tag/q 组合；空/纯空格 422；过滤后重算统计并在 `summary` 标注“锚点ID …”。
  - **年代过滤（2026-12-19）**：`GET /ai/notes` 与 `GET /ai/notes/review` 新增可选 `era`（1..20 字，复用“代/朝”口语匹配，如 `唐代`）按展品年代过滤；复盘回显 `era`、重算统计并标注“年代 …”，空/纯空格 422。
  - **空白参数校验（2026-12-19）**：`GET /ai/notes` 的 `q`/`category`、`GET /ai/notes/review` 的 `category` 与 `GET /ai/stamps` 的 `category` 纯空格值统一返回 422 `VALIDATION_ERROR`。
  - **年代聚合（2026-12-19）**：`GET /ai/notes/review` 响应新增 `by_era`（按展品 `era` 统计带 `exhibit_id` 的便签数，随 zone/category/era/tag/锚点/q 等过滤后重算）。
  - **复盘关键词扩元数据（2026-12-19）**：`GET /ai/notes/review` 的 `q` 匹配范围扩展为便签正文、`exhibit_id`、展品名、类别与年代（如搜“民俗器物/清末民初”可命中对应展品便签），仍不区分大小写并随过滤重算统计。
  - **便签关键词扩元数据（2026-12-19）**：`GET /ai/notes` 的 `q` 同步加入展品名/类别/年代匹配，与复盘一致，仍可与 zone/category/era 组合。
  - **标签聚合（2026-12-19）**：`GET /ai/notes/review` 响应新增 `by_tag`（按便签 tag 计数，缺省记为 `note`，随过滤后重算）。
  - **便签列表 q 展区提示（2026-12-19）**：`GET /ai/notes` 的 `q` 含“第一展区/1号展区/展厅一”等展区短语时，未显式传 `zone` 自动按对应展区过滤并剥离短语；显式 `zone` 优先；单会话与跨会话一致。
  - **便签列表锚点 ID 过滤（2026-12-19）**：`GET /ai/notes` 新增可选 `anchor_id`（≤120 字，按便签 `anchor_id` 精确过滤），单会话与跨会话一致；空/纯空格 422；可与 anchor_type/zone/category/era/tag/q 组合。
  - **复盘 q 展区提示（2026-12-19）**：`GET /ai/notes/review` 的 `q` 含“第一展区/1号展区/展厅一”等展区短语时，未显式传 `zone` 自动按对应展区过滤并从关键词中剥离展区短语；显式 `zone` 优先；响应 `q` 回显原输入。
  - **复盘展品条目补元数据（2026-12-19）**：`GET /ai/notes/review` 的 `exhibits[]` 每条新增 `name`、`category`、`era`、`zone`（从展品目录/批次映射，未知 id 为 `null`），原 `exhibit_id/count/latest_text` 不变。
  - **印章 q 展区提示（2026-12-19）**：`GET /ai/stamps` 的 `q` 含“第一展区/1号展区/展厅一”等展区短语时，未显式传 `zone` 自动按对应展区过滤并剥离短语；显式 `zone` 优先；响应 `q` 回显原输入。
  - **印章关键词支持别名（2026-12-19）**：`GET /ai/stamps` 的 `q` 匹配范围加入知识检索别名表（如搜“鸡首壶”命中 `celadon_chicken_ewer`），仍可与 zone/category/era/collected 组合。
  - **导览 q 展区提示（2026-12-19）**：`GET /audio/guides` 的 `q` 含“第一展区/1号展区/展厅一”等展区短语时，未显式传 `zone` 自动按对应展区过滤并剥离短语；显式 `zone` 优先；响应 `q` 回显原输入。
  - **导览关键词支持别名（2026-12-19）**：`GET /audio/guides` 的 `q` 匹配范围加入知识检索别名表（如搜“鸡首壶”命中 `celadon_chicken_ewer`），仍可与 zone/available/era 组合。
  - **展板分区过滤与 q 展区提示（2026-12-19）**：`GET /panels` 新增可选 `zone`（1..99，按关联展品分区过滤并回显，未知/无关联展品的展板不命中）；`q` 含展区短语且未显式传 `zone` 时自动推断并剥离短语，显式 `zone` 优先，响应 `q` 回显原输入。
  - **展板关键词支持别名（2026-12-19）**：`GET /panels` 的 `q` 匹配范围加入关联展品的知识检索别名（如搜“青瓷枕”命中 `p05-celadon-pillow`），仍可与 exhibit_id/era 组合。
  - **展板关键词补匹配 ID（2026-12-19）**：`GET /panels` 的 `q` 匹配范围再扩展至展板 `id` 与关联展品 `exhibit_id`（如搜 `p05-celadon-pillow` 命中对应展板）。
  - **换展预设分区过滤与 q 展区提示（2026-12-19）**：`GET /exhibitions/presets` 的 `q` 支持展区短语推断/剥离并存 `zone` 字段；`zone` 按显式展品分区过滤，`all` 不参与；`current` 不变。
  - **换展预设关键词支持展品别名（2026-12-19）**：`GET /exhibitions/presets` 的 `q` 匹配范围加入显式列出展品的 id/名称/知识别名（如搜“鸡首壶”命中 `focus` 与 `celadon`），`all` 仍不参与；`current` 不受影响。
  - **跨会话便签关键词一致（2026-12-19）**：`GET /ai/notes` 不传 `session_id` 的跨会话列表同样支持 `q` 匹配展品名/类别/年代，与单会话查询和复盘保持一致。
  - **便签关键词支持别名（2026-12-19）**：`GET /ai/notes`（含跨会话）与 `GET /ai/notes/review` 的 `q` 匹配范围加入展品知识别名表（如搜“鸡首壶”命中 `celadon_chicken_ewer`）。
  - **别名评分细化（2026-12-19）**：知识检索别名命中仅对长度 ≥2 的查询做反向子串匹配；查询与别名完全相等时额外 +4 分，`test_ai.py` 断言“双鹤纹执壶”命中 `celadon_crane_ewer` 且得分 ≥14。
  - **口语展区提示（2026-12-19）**：知识检索（含 `/ai/chat` 检索）未显式传 `zone` 时，若查询含“第一展区/1号展区/展厅一/1号厅”等“第?[一二三四五1-5]号?展区/展厅/厅”或“展区/展厅+序号”，自动按对应展区（1..5）过滤；显式 `zone` 优先。
  - **展区提示短语剥离评分（2026-12-19）**：知识检索先剥离展区短语再评分，查询“第一展区 铜钺”与“铜钺”得分一致，避免展区短语影响排序。
  - `GET /ai/notes/{note_id}`：读取单条便签，返回 `{api_version, enabled, session_id, item}`；不存在返回 404 `AI_NOTE_NOT_FOUND`。
  - `DELETE /ai/notes/{note_id}`：删除指定便签；不存在返回 404 `AI_NOTE_NOT_FOUND`。
- **约束与错误**：最多保留 20 个会话（按 `updated_at` 淘汰最旧）、每会话最多 50 条（超限 409 `AI_NOTES_LIMIT`）；存储读写/格式异常 500 `AI_NOTES_STORE_FAILED`；请求参数不合规 422 `VALIDATION_ERROR`。旧 `/ai/*` 与展品接口契约不变。
## 3.3 本地只读统计 `GET /ai/stats`（2026-12-19 已实现）

- **年代聚合（2026-12-19）**：`notes` 与 `stamps` 统计新增 `by_era`（按展品 `era` 聚合，便签按条数、印章按去重展品数）；文件缺失/损坏时安全返回空对象，不写文件、不泄露原文/会话 id。

- **定位**：只读聚合本机便签、反馈与 DeepSeek 用量，不创建/修改文件、不调用云端；数据文件缺失或损坏时安全返回空结果（`present=false` / `notes.valid=false`）。
- **响应**：`{api_version:"ai-stats-1", generated_at, features:{ai_enabled, notes_enabled, stamps_enabled, feedback_enabled}, notes, stamps, feedback, usage}`。
  - `notes`：`{present, valid, sessions, total, by_tag{}, by_exhibit{}, by_anchor{session,exhibit,position}, by_anchor_id{}, by_zone{}, by_category{}, by_era{}, latest_at}`；`by_anchor` 兼容无锚点旧数据（有 `exhibit_id` 视为 exhibit，否则 session）；`by_zone` 按展品分区映射统计带 `exhibit_id` 的便签数（键为分区字符串，未知展品不计）；`by_anchor_id` 按非空 `anchor_id` 统计便签数（带展品的便签落入对应展品 id）；`by_category` 按展品类别映射统计带 `exhibit_id` 的便签数；均不含便签原文与会话 id。
  - `stamps`：`{present, valid, sessions, collected, completed_sessions, unique_exhibits, by_zone{}, by_category{}, latest_at}`；`by_zone`/`by_category` 按分区/展品类别统计已收集的唯一展品数；文件缺失返回 `present=false` 空统计，损坏返回 `valid=false`；不含会话 id。
  - `feedback`：`{present, enabled, count, positive, neutral, negative, average_rating, latest_at, invalid_lines}`；空 JSONL 行忽略、坏行计入 `invalid_lines`。
  - `usage`：`{present, month, requests, spent_usd, budget_usd, remaining_usd}`（本月额度与剩余）。
- **隐私**：统计结果只含计数、标签/展品 id 与金额，不返回便签文本、反馈备注、会话 id、key 或请求日志。旧 `/ai/*` 契约不变。
## 3.4 本地数字印章 `GET /ai/stamps` / `GET /ai/stamps/{exhibit_id}` / `POST /ai/stamps/collect`（2026-12-19 已实现，仅存本机）
  - **年代过滤（2026-12-19）**：`GET /ai/stamps` 新增可选 `era`（1..20 字，复用“代/朝”口语匹配，如 `唐代`）并回显，可与 category/zone/collected/q 组合；统计基于过滤后子集，空/纯空格 422。

- **定位**：F-3“数字印章/集换卡”参考方向的本地最小实现；目录来自 `backend/content/exhibits.json` 主展品（当前 31 枚），只记录是否收集及时间，不保存用户文本或个人信息、不上传云端。
- **存储**：默认 `backend/data/ai_stamps.json`（已被 `.gitignore` 忽略，`NB9_AI_STAMPS_FILE` 可覆盖）；`NB9_AI_STAMPS_ENABLED=0` 关闭（403 `AI_STAMPS_DISABLED`）；最多 20 个会话、每会话 64 枚，超出旧会话按 `updated_at` 清理；重复收集幂等（`first_time=false`）。
- **接口**：
  - `GET /ai/stamps?session_id=&category=&zone=&collected=&q=`：`session_id` 默认 `default`（仅字母数字 `_ . -`）；`category` 可选（1..30 字，不区分大小写，支持如 `瓷器` 匹配 `越窑青瓷` 的口语匹配），`zone` 可选（1..99，按 `exhibit_batches.json` 展区过滤，可与 `category` 组合），`collected` 可选布尔（`true` 仅返回已收集、`false` 仅返回未收集；`total/collected_count` 仍按目录/类别/分区/关键词统计），`q` 可选关键词（1..40 字，忽略大小写匹配 `exhibit_id/name/category/era/别名`，支持展区短语提示并从关键词剥离，可与其他过滤组合，空/纯空格 422），返回 `{api_version:"ai-stamps-1", enabled, session_id, collected, q, collected_count, total, completed, items:[{exhibit_id,name,category,era,collected,collected_at}]}`；未收集时不创建数据文件。
  - `GET /ai/stamps/{exhibit_id}?session_id=`：查询单件展品印章状态，返回 `{api_version, enabled, session_id, exhibit_id, collected, collected_at, total, stamp}`；不在目录返回 404 `AI_STAMP_NOT_FOUND`。
  - `POST /ai/stamps/collect`：请求 `{session_id?, exhibit_id}`；返回 `{api_version, session_id, exhibit_id, first_time, collected_at, collected_count, total, completed, stamp}`；未知展品 404 `AI_STAMP_NOT_FOUND`、达到每会话上限 409 `AI_STAMPS_LIMIT`、存储异常 500 `AI_STAMPS_STORE_FAILED`。
- **目录错误**：清单缺失 503 `AI_STAMPS_CATALOG_MISSING`、清单非法或为空 500 `AI_STAMPS_CATALOG_INVALID`。旧 `/ai/*` 契约不变。

## 3.5 本地服务/临展信息 `GET /service/info`（2026-12-19 已实现；2026-12-29 官网核对）

- **单条详情**：`GET /service/info/{item_id}` 返回 `{api_version, schema_version, verified, notice, item}`；不存在返回 404 `SERVICE_INFO_NOT_FOUND`，文件缺失/非法沿用原错误码。

- **定位**：参考“临展/服务信息助手”方向，提供本地只读 JSON 兜底，不采集个人信息、不在请求时访问网络；2026-12-29 依据宁波博物院官网核对开放时间、票务、寄存、母婴室/服务中心及一楼特展馆“黄金史诗——古代秘鲁文明展”（2026-12-15 至 2027-04-11），数据文件顶层与 5 条均置 `verified=true`；回答仍需提醒以官方最新公告和现场服务台为准。
- **数据**：`backend/content/service_info.json`（`NB9_SERVICE_INFO_FILE` 可覆盖），含 `hours/tickets/locker/accessibility/temporary` 5 条已核对条目（全部 `verified=true`）；如馆方公告更新，替换 `answer` 并更新核对日期。
- **可选类别过滤**：`GET /service/info?category=临展` 按 `category` 子串（忽略大小写）过滤，`count` 与 `items` 只统计过滤后条目并返回 `category`；空字符串 422，未知类别返回 `count=0`。
- **可选关键词过滤（2026-12-19）**：`GET /service/info?q=` 新增可选 `q`（1..40 字，忽略大小写匹配 `id/category/question/answer`）并回显，可与 `category` 组合；空/纯空格 422。
- **响应**：`GET /service/info` → `{api_version:"service-info-1", schema_version, verified, notice, category, q, count, items:[{id, category, question, answer, verified}]}`；文件缺失 503 `SERVICE_INFO_MISSING`，非法/空/重复 id 500 `SERVICE_INFO_INVALID`。旧接口不变。

## 4. 变更记录

| 日期 | 变更 |
| --- | --- |
| 2026-12-15 | 首版：记录已实现 auth 接口，定义待实现的 `/exhibits` 与 `/assets/{filename}` |
| 2026-12-15 | 补充 PRD F3 与清单字段的缺口说明（缺「年代 / 类型」字段，待团队确认） |
| 2026-12-16 | 清单扩为 19 件宁波博物馆展品（`version` 3，`id` 与 `assets/models/<id>/` 目录同名）；§2 按实现回写（公开只读、附加字段 `era`/`category`、多级资源路径、整数 `version`、`/exhibits/version` `/exhibits/{id}` `/panels`）；`/assets` 补 `HEAD` 与 206；`panels` 悬空 `exhibit_id` 置 `null` |
| 2026-12-16 | `version` 4：19 件展品改为大厅落位布局（5 列×4 行，地面 y=-0.7，按件缩放）；新增 §2.5 后台换展接口 `GET /exhibitions/presets`、`POST /exhibitions/switch`，有效版本号 = `manifest version + revision`；`/exhibits/version` 增加 `manifest_version`/`revision`/`total_exhibit_count`/`preset` 字段 |
| 2026-12-16 | `version` 5：T15 —— `panels` 12 块展板按 19 件展品重写（展厅导览、青铜器、西晋越窑、唐五代越窑、绞胎脉枕、长沙窑、南宋银器、河姆渡、万工轿、明清竹刻、参观指引、素材致谢），每块关联 `exhibit_id` 或 `null`，无悬空引用 |
| 2026-12-16 | `version` 6：重排为五条展线（x = -11 / -5.5 / 0 / 5.5 / 11，z = -47 / -41.5 / -36 / -30.5，第 03 展线第三排留空作横向通道）；移除登录页、`/auth/*` 与用户库（暂缓），`/` 改为 307 跳 `/docs`，`GET /login` 等返回 404；测试基线 33 例 |
| 2026-12-16 | T20：新增独立批次配置 `backend/content/exhibit_batches.json`（7/7/5 三批，zone/load_group=1..3）与 `GET /exhibits/batches`（支持 `?zone=`）；`POST /exhibitions/switch` 响应追加 `batch_count`/`batches[]` 且批次配置非法时不写状态；`/exhibits` 字段与清单 version 6 不变；测试基线 39 例 |
| 2026-12-18 | 现状核对（无接口变更）：合并远端 main 后 FastAPI 应用版本仍 `0.4.0`，content version 6（19 展品 + 12 展板）；`/exhibits/batches` 3 批 7/7/5；`backend/.venv` pytest 39 passed, 1 warning；`/assets`、`/exhibitions/*` 契约不变；T18 refined 资产未改清单/接口；`backend/data/nb9.db` 为历史遗留、当前 API 未引用 |
| 2026-12-18 | `exhibits.json` version 7：新增 12 件圆明园兽首 `zodiac_*`（`yuanmingyuan_zodiac/<animal>/zodiac_<animal>.glb`，主清单共 31 件）；`exhibition_presets.json` 增加 `zodiac` 预设（共 7 个）；`exhibit_batches.json` 扩为 5 批 7/7/7/7/3（zone 1..5）；接口契约不变，pytest 39 passed；旧 T23 十二兽首归档至 `assets/models/_archive/yuanmingyuan_zodiac_t23_legacy/` |
| 2026-12-18 | 阶段 A-2 扩展资产整理（无接口变更）：20 件未入库 glb（早期 6 + 开放许可 14，合计 1,962,187 面）登记于 `assets/models/extended_index.json`，**未进入** `/exhibits` 清单；content 仍 version 7 / 31 件 / 7 预设 / 5 批 7/7/7/7/3；pytest 39 passed |
| 2026-12-18 | 阶段 B-1：`exhibits.json` version **8**（12 件兽首移入专题区 `z=-24.2/-18.8`、`scale=1.7`，19 件宁波展品与 12 块展板坐标未动）；`exhibit_batches.json` 改为按展区分组 **5 批 7/7/5/7/5**（宁波 3 批 + 兽首 2 批，不再跨区混批）；接口字段不变；pytest 39 passed |
| 2026-12-19 | 阶段 E-4：新增只读语音路由 `GET/HEAD /assets/docs/audio/{file_name}` 与 `GET/HEAD /assets/audio-scripts.json`（单层 `.mp3`/`.json`、ETag/304、Range/206、目录穿越/未知后缀 404）；`/exhibits` 清单/换展/批次与 `version` 不变；pytest 54 passed, 1 warning |
| 2026-12-19 | `/ai/chat` 增加 `execute_local_tools`（默认 true）：服务端执行白名单 `save_note` 写入本地便签并在 `tool_results` 返回结果，失败返回 `ok:false` 不阻断聊天；`execute_local_tools=false` 保持旧行为；pytest **77 passed, 1 warning** |
| 2026-12-19 | 新增本地只读统计 `GET /ai/stats`（汇总便签/反馈/用量，文件缺失或损坏安全返回空，不创建文件、不泄露原文/会话 id/备注）；pytest **77 passed, 1 warning** |
| 2026-12-19 | 新增本地观展便签与会话复盘 `GET/POST /ai/notes`、`GET /ai/notes/review`、`DELETE /ai/notes/{id}`（默认保存 `backend/data/ai_notes.json`，脱敏、≤20 会话/每会话 50 条、不调用云端；`NB9_AI_NOTES_ENABLED=0` 可关闭）；pytest **77 passed, 1 warning** |
| 2026-12-19 | 新增只读 `GET /audio/guides`（汇总口播稿与离线音频索引，31 条导览均 `has_audio=true`；缺口播稿 503 `AUDIO_SCRIPTS_MISSING`、非法 500 `AUDIO_SCRIPTS_INVALID`、索引非法 500 `AUDIO_GUIDES_INVALID`）；旧音频接口不变；pytest **77 passed, 1 warning** |
| 2026-12-19 | 扩展语音导览：`/audio/guides` 现汇总 100 条（31 主展 + 69 扩展/特别展，全部 `has_audio=true`；扩展条目 `zone=null`、`era=""`）；`audio-scripts.json` 与 `voice_index.json` 同步扩展至 100 条；网页/Unity 播放器对 100 件开放；pytest **96 passed** |
| 2026-12-19 | 任务池第 15 项接入：`extended_index.json` 新增第 4 组 `task15_open_license`（8 件 Sketchfab 开放许可教学示意，≤20k tris / ≤10 MB，CC BY / CC BY-SA / CC0；77 件扩展共 8,113,693 面）；语音导览扩至 108 条（31 主展 + 77 扩展，25,142,647 B）；网页图鉴同步 108 件并补齐 8 件封面；pytest **98 passed** |
| 2026-12-19 | 参考《电子屏.md》新增只读 `GET /screens` 与 `backend/content/screens.json`（7 块占位屏、默认静音+字幕、最多 1 路 live_sync；缺文件 503 `SCREENS_MISSING`、非法 500 `SCREENS_INVALID`）；不改清单 version/换展/场景；pytest **77 passed, 1 warning** |
| 2026-12-18 | 阶段 C-1：新增 `GET /exhibits/extended`（扩展/特别展只读索引，独立数据源，不并入 `/exhibits`，ETag/304，`503 EXTENDED_MISSING` / `500 EXTENDED_INVALID`）；`docs/exhibit-preview-v2.html` 增加「特别展」Tab（早期 6 + 开放许可 14，许可/署名/懒加载 glb，失败回退占位）；主清单/换展/批次接口与 version 8 不变；pytest 新增 `test_extended.py`，共 48 passed |
| 2026-12-19 | 新增本地数字印章 `GET /ai/stamps`、`POST /ai/stamps/collect`（31 枚主展品印章、重复收集幂等、仅本地 `backend/data/ai_stamps.json`、≤20 会话/每会话 64 枚；`NB9_AI_STAMPS_ENABLED=0` 可关闭）；pytest **79 passed, 1 warning** |
| 2026-12-19 | 新增本地服务/临展信息只读 `GET /service/info` 与 `backend/content/service_info.json`（5 条占位条目、全部 verified=false、缺文件 503 `SERVICE_INFO_MISSING`、非法/重复 id 500 `SERVICE_INFO_INVALID`）；pytest **81 passed, 1 warning** |
| 2026-12-29 | 服务/临展 5 条依据宁波博物院官网核对并置 `verified=true`（开放时间、免费免预约/特展购票、免费存包、母婴室/服务中心、一楼特展馆“黄金史诗——古代秘鲁文明展”）；AI 上下文提示同步更新；pytest **124 passed** |
| 2026-12-31 | `exhibition_presets.json` 追加 `tea_celadon`/`timeline`/`craft` 三套主题组合（共 10 套，原 7 套及接口契约不变）；`test_exhibitions_switch.py` 与 `test_extended.py` 断言适配；pytest `--ignore=backend/tests/test_screens.py` **120 passed** |
