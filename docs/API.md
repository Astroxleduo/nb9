# NB9 接口文档

> 面向 Unity 客户端与后端联调的接口契约。
> 维护：后端（成员 C）　|　最近更新：2026-12-16
> 依据：`backend/app/*`、`docs/团队分工.md` 第 3.2 节、`docs/PRD_v0.1.md`（F5 / F6 / F8）

- **已实现**：健康检查、认证（注册 / 登录 / 当前用户 / 退出）、登录页、Swagger 文档、
  展品清单与资源下载（`GET /exhibits`、`GET /exhibits/version`、`GET /exhibits/{id}`、`GET /panels`、
  `GET/HEAD /assets/{path}`，含 `ETag` / 304 缓存校验）、后台换展（`GET /exhibitions/presets`、`POST /exhibitions/switch`）
- **待实现**：无（T15 展板文案已按 19 件展品重写）
- **回归保障**：`backend/tests/` 共 52 例 pytest（覆盖认证、清单/版本/详情、展板、资源 GET/HEAD/ETag/304/Range/404/目录穿越、清单与预设异常、换展切换）；CI `.github/workflows/backend.yml` 执行 pytest + docker build。清单当前 `version 5`（19 件展品 + 12 块展板 + 6 个换展预设）。
- **相关文档**：Unity 端清单拉取/缓存/回退与展品交互见 [unity-exhibits.md](unity-exhibits.md)；内容清单说明见 [backend/content/README.md](../backend/content/README.md)。

---

## 0. 通用约定

| 项目 | 约定 |
| --- | --- |
| 服务地址 | 本机：`http://127.0.0.1:8000`；PICO 真机：`http://<电脑局域网IP>:8000`（需同一 Wi-Fi） |
| 端口 | `8000` |
| 数据格式 | UTF-8 JSON，请求头 `Content-Type: application/json` |
| 时间格式 | ISO 8601 字符串，如 `2026-12-15T09:19:26.268494` |
| 鉴权方式 | `Authorization: Bearer <token>`（除公开接口外） |
| 交互式文档 | `GET /docs`（Swagger UI）、`GET /openapi.json` |
| 跨域 | 开发阶段 CORS 放行所有来源，上线前需收紧 |

### 0.1 统一错误格式

所有错误返回：

```json
{ "code": "ERROR_CODE", "message": "中文可读说明" }
```

| HTTP 状态 | code | 场景 |
| --- | --- | --- |
| 401 | `TOKEN_MISSING` | 未带令牌或令牌格式错误（同时返回 `WWW-Authenticate: Bearer`） |
| 401 | `TOKEN_INVALID` | 令牌无效、已过期或用户不存在 |
| 401 | `INVALID_CREDENTIALS` | 登录时用户名或密码错误 |
| 409 | `USERNAME_EXISTS` | 注册时用户名已存在 |
| 404 | `PRESET_NOT_FOUND` / `EXHIBIT_NOT_FOUND` | 换展预设不存在 / 展品不存在或当前未展出 |
| 422 | `VALIDATION_ERROR` | 请求体字段不合规（缺少字段、格式错误等） |
| 429 | `TOO_MANY_ATTEMPTS` | 同一用户名 5 分钟内失败 ≥ 5 次，`message` 含重试秒数 |

> 其它未定义错误走兜底：`code` 为 `HTTP_<状态码>`。

---

## 1. 已实现接口

### 1.1 健康检查

`GET /ping`　无需鉴权

响应 200：

```json
{ "message": "pong", "status": "ok" }
```

用途：部署探活、Unity 客户端启动前测试后端连通性。

### 1.2 注册

`POST /auth/register`　无需鉴权

请求体：

```json
{ "username": "alice", "password": "secret123" }
```

字段校验（与 `backend/app/schemas.py` 一致）：

- `username`：3–20 位，仅字母 / 数字 / 下划线；服务端统一转小写
- `password`：3–64 位；UTF-8 编码后 ≤ 72 字节；不能与用户名相同

响应 201：

```json
{ "id": 1, "username": "alice", "created_at": "2026-12-15T09:19:26.268494" }
```

错误：`409 USERNAME_EXISTS`、`422 VALIDATION_ERROR`。

### 1.3 登录

`POST /auth/login`　无需鉴权

请求体：`{ "username": "alice", "password": "secret123" }`

响应 200：

```json
{
  "token": "<JWT>",
  "token_type": "bearer",
  "expires_in": 7200,
  "user": { "id": 1, "username": "alice", "created_at": "2026-12-15T09:19:26.268494" }
}
```

- `expires_in` 单位为秒，默认 7200（由 `.env` 的 `ACCESS_TOKEN_EXPIRE_MINUTES` 控制，默认 120 分钟）。
- 错误：`401 INVALID_CREDENTIALS`、`429 TOO_MANY_ATTEMPTS`、`422 VALIDATION_ERROR`。

### 1.4 当前用户

`GET /auth/me`　需鉴权

请求头：`Authorization: Bearer <token>`

响应 200：`{ "id": 1, "username": "alice", "created_at": "..." }`

错误：`401 TOKEN_MISSING`、`401 TOKEN_INVALID`。

### 1.5 退出登录

`POST /auth/logout`　需鉴权

响应 204（无响应体）。

> JWT 为无状态：服务端不清除令牌，客户端需删除本地保存的 token（Unity 端由 `AuthClient.Logout` 处理）。

### 1.6 其它

| 接口 | 说明 |
| --- | --- |
| `GET /` | 307 跳转到 `/login`（不出现在 OpenAPI schema） |
| `GET /login` | 返回中文登录页 HTML（静态页，调用 `/auth/*` 接口） |
| `GET /docs` / `GET /openapi.json` | FastAPI 自动生成的接口文档 |

### 1.7 调用示例

```bash
# 注册
curl -X POST http://127.0.0.1:8000/auth/register \
  -H "Content-Type: application/json" \
  -d '{"username":"alice","password":"secret123"}'

# 登录并取 token
TOKEN=$(curl -s -X POST http://127.0.0.1:8000/auth/login \
  -H "Content-Type: application/json" \
  -d '{"username":"alice","password":"secret123"}' | python3 -c "import sys,json;print(json.load(sys.stdin)['token'])")

# 带令牌访问
curl http://127.0.0.1:8000/auth/me -H "Authorization: Bearer $TOKEN"
```

---

## 2. 展品清单与资源接口（已实现）

> **实现状态（2026-12-16 更新）**：`backend/app/exhibits.py` 已实现本节全部接口，清单来源 `backend/content/exhibits.json`
>（19 件宁波博物馆展品 + 12 块展板，`version` 5），资源根目录为仓库 `assets/models/`（见 `backend/app/config.py` 的 `ASSET_ROOT` / `CONTENT_FILE`）。
> 2.3 的客户端接入已由 Unity 端 T6–T8 完成（`Assets/Scripts/Exhibits/`），换展接口见 2.5。
> 与早期团队草案的差异（以实现为准）：
>
> 1. **鉴权**：清单、展板与资源当前**公开只读**，未要求 Bearer；若要收紧，改 `Depends(get_current_user)` 即可。
> 2. **新增可选字段**：清单条目额外返回 `era`、`category`（PRD F3 信息面板需要「年代 / 类型」），客户端可忽略。
> 3. **资源路径**：`/assets/{path}` 支持多级相对路径（如 `/assets/bronze_yue_rowing/bronze_yue_rowing.glb`），不只单层文件名；只放行
>    `.glb` / `.gltf` / `.bin` / `.png` / `.jpg` / `.jpeg` / `.webp` / `.ktx2`，路径穿越与其它后缀一律 `404 ASSET_NOT_FOUND`。
> 4. **`version`**：整数版本号 = 清单文件里的 `version` 字段（每次增删改 `+1`）**+ 换展修订号 `revision`**；
>    不换展时等于清单 `version`（当前为 5）。
> 5. **附加接口**：新增 `GET /exhibits/version`、`GET /exhibits/{id}`、`GET /panels`、`GET /exhibitions/presets`、`POST /exhibitions/switch`。

**字段改动先在群里通知，再改代码与本文档。**

### 2.1 展品清单 `GET /exhibits`

获取**当前展出**的展厅清单（未换展时即全部 19 件；换展后只返回激活集合，见 2.5）。客户端启动时拉取，按 `version` 判断是否需要更新本地缓存。

- **鉴权**：公开只读（无需 Bearer）。
- **响应头**：`ETag: "<version>"`、`Cache-Control: no-cache`；请求带 `If-None-Match` 且命中时返回 **304**（无响应体）。
- **响应 200**：

```json
{
  "version": 5,
  "exhibits": [
    {
      "id": "bronze_yue_rowing",
      "name": "羽人竞渡纹铜钺",
      "model_url": "/assets/bronze_yue_rowing/bronze_yue_rowing.glb",
      "cover_url": "/assets/bronze_yue_rowing/bronze_yue_full.png",
      "description": "展品简介（≤100 字，取清单 summary 字段）",
      "position": [-10.0, -0.7, -48.0],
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
  - 每次增删改展品或更换资源文件后必须 `version + 1`（当前为 5）；布局见 `backend/content/README.md`。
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

1. 启动 → 调用登录接口获取 token（已实现）；`/auth/me` 校验通过后进入主场景。
2. 拉取 `GET /exhibits`，比较本地缓存的 `version`。
3. 版本不同 → 下载新增/变更的 `model_url`、`cover_url` → 更新本地缓存。
4. 按 `exhibits[]` 的 `id / position / rotation / scale` 在场景中摆放展品；面板读取 `name / description`。
5. 换展品：后台改清单（`version + 1`）或调用 `POST /exhibitions/switch`（`revision + 1`，有效 `version` 递增）→ 客户端下次启动重新拉取清单，只实例化当前展出的展品，APK 不变；模型文件未变时客户端直接跨版本复用本地缓存，不重复下载。
6. 降级：后端不可用时使用本地缓存清单（对应 PRD 中"本地清单切换"兜底）。

### 2.4 其它展品相关接口（附加，公开只读）

| 接口 | 响应 | 说明 |
| --- | --- | --- |
| `GET /exhibits/version` | `{version, manifest_version, revision, updated_at, exhibit_count, total_exhibit_count, panel_count, preset}` | 轻量轮询版本号；当前（未换展）`exhibit_count = total_exhibit_count = 19`，`manifest_version = 5`，`revision = 0` |
| `GET /exhibits/{id}` | 清单摘要字段（`id/name/description/model_url/cover_url/position/rotation/scale/era/category`）+ `detail`（长文案）`tags` `parts` `triangles` `license` `model_bytes` `model_sha256` | 单件展品详情；当前未展出或不存在均返回 `404 EXHIBIT_NOT_FOUND` |
| `GET /panels` | `{version, panels[]}`，`panels[]` 字段 `id/title/body/position/rotation/width/height/exhibit_id` | 展板文案；当前 12 块（T15 已按 19 件展品重写，含 `exhibit_id` 关联到对应展品或 `null`，无悬空引用） |

### 2.5 后台换展（切换展览的模型）`GET /exhibitions/presets`、`POST /exhibitions/switch`

> **实现状态（2026-12-16）**：已实现。预设文件 `backend/content/exhibition_presets.json`（可随时改，不需重启），
> 当前激活状态持久化在 `backend/data/active_exhibition.json`（运行时文件，不进仓库；不存在时默认 `all` / `revision 0`）。
> 无需鉴权（与展品清单同为公开只读/演示接口；若后续加后台管理再收紧）。

**`GET /exhibitions/presets`** 响应 200：

```json
{
  "version": 5,
  "current": {
    "preset": "all",
    "title": "全部展品（19 件）",
    "revision": 0,
    "exhibit_ids": ["bronze_yue_rowing", "…共 19 个…"],
    "count": 19
  },
  "presets": [
    { "id": "all", "title": "全部展品（19 件）", "description": "…", "exhibit_ids": null, "count": 19 },
    { "id": "focus", "title": "重点 6 件", "description": "…", "exhibit_ids": ["bronze_yue_rowing", "…"], "count": 6 },
    { "id": "bronze", "title": "青铜器（2 件）", "description": "…", "exhibit_ids": ["bronze_yue_rowing", "bronze_mirror_chariot"], "count": 2 },
    { "id": "celadon", "title": "窑火青瓷（8 件）", "description": "…", "exhibit_ids": ["…8 个…"], "count": 8 },
    { "id": "silver", "title": "银器（2 件）", "description": "…", "exhibit_ids": ["silver_palace", "silver_pagoda"], "count": 2 },
    { "id": "folk", "title": "民俗竹木（7 件）", "description": "…", "exhibit_ids": ["…7 个…"], "count": 7 }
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
- 响应 200：`{version, preset, title, revision, exhibit_ids[], count}`，其中 `version = 清单 version + revision`，每切换一次 `revision + 1`。
- 生效范围：`GET /exhibits`、`GET /exhibits/version`、`GET /exhibits/{id}`、`GET /panels` 的 `version` 以及 `ETag` 都会跟随；`GET /exhibits` 只返回当前激活的展品。
- 客户端：Unity `ExhibitManager` 下次启动/重新拉取清单时即按新集合实例化；模型文件没变时通过 `ExhibitCache.TryFindModelInOtherVersions` 跨版本复用本地缓存，不重复下载。
- 预设文件不合规返回 `500 PRESETS_INVALID`；状态文件损坏时自动回退为 `all`。

---

## 3. 实现状态与分工

| 接口 / 能力 | 状态 | 负责 | 验收 / 备注 |
| --- | --- | --- | --- |
| `GET /ping` | 已实现 | C | 返回 `pong` |
| `POST /auth/register` `/login` `/me` `/logout` | 已实现 | C | 见第 1 节 |
| `GET /login` 登录页、`/docs` | 已实现 | C | 静态页 + Swagger |
| `GET /exhibits` | 已实现 | C | 清单 JSON，含 `version` 与资源地址（F5）；19 件展品，ETag/304 |
| `GET /exhibits/version` `/exhibits/{id}` `/panels` | 已实现 | C | 轻量版本号、单件详情、展板清单 |
| `GET/HEAD /assets/{path}` | 已实现 | C | 模型 / 图片下载，`model_url` 可直接访问；仅放行白名单后缀，防目录穿越（F6） |
| `GET /exhibitions/presets` `POST /exhibitions/switch` | 已实现 | C | 后台切换展览的模型（按预设或自定义 id 集合），`revision + 1` → 有效 `version` 递增 |
| 版本校验与客户端缓存 | 已实现（服务端 ETag/304 + 客户端 T6 缓存、换展跨版本复用） | C + B | 重复启动不重复下载（F8）；换展后只加载激活展品 |
| 语音导览音频 | 后续（F9 Should） | — | 资源可复用 `/assets/`；清单字段变更需先通知 |
| 后台管理界面 / 接口 | 后续（F11 Could，未排期） | — | 接口未设计，暂不约定 |

---

## 4. 变更记录

| 日期 | 变更 |
| --- | --- |
| 2026-12-15 | 首版：记录已实现 auth 接口，定义待实现的 `/exhibits` 与 `/assets/{filename}` |
| 2026-12-15 | 补充 PRD F3 与清单字段的缺口说明（缺「年代 / 类型」字段，待团队确认） |
| 2026-12-16 | 清单扩为 19 件宁波博物馆展品（`version` 3，`id` 与 `assets/models/<id>/` 目录同名）；§2 按实现回写（公开只读、附加字段 `era`/`category`、多级资源路径、整数 `version`、`/exhibits/version` `/exhibits/{id}` `/panels`）；`/assets` 补 `HEAD` 与 206；`panels` 悬空 `exhibit_id` 置 `null` |
| 2026-12-16 | `version` 4：19 件展品改为大厅落位布局（5 列×4 行，地面 y=-0.7，按件缩放）；新增 §2.5 后台换展接口 `GET /exhibitions/presets`、`POST /exhibitions/switch`，有效版本号 = `manifest version + revision`；`/exhibits/version` 增加 `manifest_version`/`revision`/`total_exhibit_count`/`preset` 字段 |
| 2026-12-16 | `version` 5：T15 —— `panels` 12 块展板按 19 件展品重写（展厅导览、青铜器、西晋越窑、唐五代越窑、绞胎脉枕、长沙窑、南宋银器、河姆渡、万工轿、明清竹刻、参观指引、素材致谢），每块关联 `exhibit_id` 或 `null`，无悬空引用 |
