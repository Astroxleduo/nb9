# NB9 接口文档

> 面向 Unity 客户端与后端联调的接口契约。
> 维护：后端（成员 C）　|　最近更新：2026-12-15
> 依据：`backend/app/*`、`docs/团队分工.md` 第 3.2 节、`docs/PRD_v0.1.md`（F5 / F6 / F8）

- **已实现**：健康检查、认证（注册 / 登录 / 当前用户 / 退出）、登录页、Swagger 文档
- **待实现**：展品清单 `GET /exhibits`、资源下载 `GET /assets/{filename}`、版本校验与缓存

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

## 2. 待实现接口

> **实现状态（2026-12-15 更新）**：2.1 / 2.2 已在 `backend/app/exhibits.py` 落地（分支 `feature/exhibits-and-entrance`），2.3 的客户端接入仍待成员 B 实现。
> 实现与本文档的三处差异，需团队确认后回写本节：
>
> 1. **鉴权**：清单与资源当前**公开只读**，未要求 Bearer；若要收紧，改 `Depends(get_current_user)` 即可。
> 2. **新增可选字段**：清单条目额外返回 `era`、`category`（PRD F3 信息面板需要「年代 / 类型」），客户端可忽略。
> 3. **资源路径**：`/assets/{path}` 支持多级相对路径（如 `/assets/longcase_clock/sculta/clock.glb`），不只单层文件名。

以下接口尚未落地，字段以 `docs/团队分工.md` 第 3.2 节与 `docs/PRD_v0.1.md`（F5 / F6 / F8）为准。
**字段改动先在群里通知，再改代码与本文档。**

### 2.1 展品清单 `GET /exhibits`

获取当前展厅清单。客户端启动时拉取，按 `version` 判断是否需要更新本地缓存。

- **鉴权**：推荐需登录（Bearer），与客户端启动校验一致；是否公开访问待与客户端（成员 B）确认并在实现时更新本节。
- **响应 200**：

```json
{
  "version": 1,
  "exhibits": [
    {
      "id": "yue_kiln_cup",
      "name": "越窑青釉荷叶带托茶盏（示意性复刻）",
      "model_url": "/assets/yue_kiln_cup.glb",
      "cover_url": "/assets/yue_kiln_cup.jpg",
      "description": "展品简介（100 字以内）",
      "position": [0, 0, 0],
      "rotation": [0, 0, 0],
      "scale": 1
    }
  ]
}
```

字段说明：

| 字段 | 类型 | 必填 | 说明 |
| --- | --- | --- | --- |
| `version` | int | 是 | 清单版本号；任何展品增删改都要递增（只增不减）。客户端据此判断是否更新 |
| `exhibits` | array | 是 | 展品列表；展板如需复用同一清单，也放在此数组（是否加 `kind` 字段待团队约定） |
| `exhibits[].id` | string | 是 | 小写英文、不含空格，与 `.glb` 文件名一致，同时作为展位/缓存键 |
| `exhibits[].name` | string | 是 | 展品名称，信息面板标题 |
| `exhibits[].model_url` | string | 是 | 模型相对路径，如 `/assets/yue_kiln_cup.glb`；**不要写死 host**，客户端与 baseUrl 拼接 |
| `exhibits[].cover_url` | string | 是 | 封面图相对路径 |
| `exhibits[].description` | string | 是 | 简介，≤ 100 字（按资产规范） |
| `exhibits[].position` | [number, number, number] | 是 | 摆放位置，单位米（Unity 世界坐标，由成员 A/B 约定） |
| `exhibits[].rotation` | [number, number, number] | 是 | 欧拉角（单位与顺序需与客户端确认） |
| `exhibits[].scale` | number | 是 | 缩放系数，1 为原始比例 |

> **待确认的字段缺口**：PRD F3 要求信息面板显示「名称 / 年代 / 简介」，但当前团队清单契约（`docs/团队分工.md` 3.2）只有 `name` 与 `description`，没有「年代 / 类型」字段。实现前需先在群里确认是否新增字段（建议 `era` / `category`），并同步更新本表、`backend/app/schemas.py` 与客户端。

- **版本规则（实现要求）**：
  - 初始 `version` 为 1；每次增删改展品或更换资源文件后必须 `+1`。
  - 只改 `version` 不变更资源时，客户端应刷新清单文本（名称/简介/坐标），不重复下载未变化资源。
- **验收（F5 / F6）**：修改清单后重新运行客户端，展品与介绍随之变化，**APK 不变**。
- **错误**：`401 TOKEN_MISSING` / `TOKEN_INVALID`（若采用鉴权）。

### 2.2 资源下载 `GET /assets/{filename}`

下载展品模型、封面图与展板贴图。URL 直接来自清单中的 `model_url` / `cover_url`。

- **鉴权**：同 `GET /exhibits`（两者保持一致；若清单公开则资源也公开）。
- **成功 200**：文件二进制；`Content-Type` 按扩展名（`.glb` / `.jpg` / `.png` 等）。
- **错误**：
  - `404 ASSET_NOT_FOUND`：文件不存在（建议实现时补一个 `ASSET_NOT_FOUND` 错误码）
  - 非法路径（如 `../`）一律拒绝，不得越出资源目录。
- **缓存建议（F8）**：返回 `ETag` / `Last-Modified` 与 `Cache-Control`，支持 `If-None-Match` 返回 304；客户端按 `version + 文件名` 缓存，避免重复下载。
- **实现位置建议**：`backend/app/` 下挂载静态目录（如 `backend/assets/` 或 `backend/data/assets/`），与数据库 `data/` 区分。

### 2.3 客户端使用流程（联调约定）

1. 启动 → 调用登录接口获取 token（已实现）；`/auth/me` 校验通过后进入主场景。
2. 拉取 `GET /exhibits`，比较本地缓存的 `version`。
3. 版本不同 → 下载新增/变更的 `model_url`、`cover_url` → 更新本地缓存。
4. 按 `exhibits[]` 的 `id / position / rotation / scale` 在场景中摆放展品；面板读取 `name / description`。
5. 换展品：后台改清单（`version + 1`）与资源 → 客户端下次启动重新拉取，APK 不变。
6. 降级：后端不可用时使用本地缓存清单（对应 PRD 中"本地清单切换"兜底）。

---

## 3. 实现状态与分工

| 接口 / 能力 | 状态 | 负责 | 验收 / 备注 |
| --- | --- | --- | --- |
| `GET /ping` | 已实现 | C | 返回 `pong` |
| `POST /auth/register` `/login` `/me` `/logout` | 已实现 | C | 见第 1 节 |
| `GET /login` 登录页、`/docs` | 已实现 | C | 静态页 + Swagger |
| `GET /exhibits` | **待实现（W2）** | C | 清单 JSON，含 `version` 与资源地址（F5） |
| `GET /assets/{filename}` | **待实现（W2）** | C | 模型 / 图片下载，`model_url` 可直接访问 |
| 版本校验与客户端缓存 | **待实现（W3）** | C（与 B 联调） | 重复启动不重复下载（F8） |
| 语音导览音频 | 后续（F9 Should） | — | 资源可复用 `/assets/`；清单字段变更需先通知 |
| 后台管理界面 / 接口 | 后续（F11 Could，未排期） | — | 接口未设计，暂不约定 |

---

## 4. 变更记录

| 日期 | 变更 |
| --- | --- |
| 2026-12-15 | 首版：记录已实现 auth 接口，定义待实现的 `/exhibits` 与 `/assets/{filename}` |
| 2026-12-15 | 补充 PRD F3 与清单字段的缺口说明（缺「年代 / 类型」字段，待团队确认） |
