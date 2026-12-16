# NB9 后端（Python / FastAPI）

前后端分离架构中的服务端，负责提供账号认证、展品清单、展板、模型/图片资源下载与后台换展接口，供 Unity VR 客户端调用。

## 首次配置

1. 进入 `backend/`，创建虚拟环境并安装依赖：

```bash
python -m venv .venv
source .venv/bin/activate        # Windows PowerShell: .venv\Scripts\Activate.ps1
pip install -r requirements.txt
```

2. 配置密钥：复制 `.env.example` 为 `.env`，把 `JWT_SECRET` 换成至少 32 位的随机字符串（`.env` 已被忽略，不会提交到仓库）。

3. 启动服务：

```bash
uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
```

- 健康检查：`GET http://localhost:8000/ping`
- 接口文档：`http://localhost:8000/docs`
- 接口契约：[docs/API.md](../docs/API.md)
- 中文登录页：`http://localhost:8000/login`（访问 `http://localhost:8000` 会自动跳转）
- 首次启动会自动创建 `data/nb9.db` 并建好 `users` 表；数据库文件已被忽略，不提交仓库。

## 测试与 CI

```bash
# 仓库根目录（Windows）
backend\.venv\Scripts\python.exe -m pytest backend\tests -q
# Linux/macOS
backend/.venv/bin/python -m pytest backend/tests -q
```

- 当前基线：**52 passed**（`tests/` 覆盖 `/ping`、认证正常与错误码/限流、`/exhibits`、`/exhibits/version`、`/exhibits/{id}`、`/panels`、`/assets` GET/HEAD/304/206/404/目录穿越、清单与预设异常、换展切换与复位）。
- 依赖见 `requirements-dev.txt`（pytest、httpx）；pytest 配置见 `pytest.ini`。
- CI：`.github/workflows/backend.yml`（push/PR 触发：pytest + docker build）。

## Docker（可选）

在仓库根目录执行：

```bash
cp backend/.env.example backend/.env   # 首次：把 JWT_SECRET 改成 >=32 位随机字符串
docker compose up --build -d
```

- 访问地址不变：`http://localhost:8000`（`/docs`、`/login`、`/ping`、`/exhibits`）
- 镜像基于 `python:3.13-slim`，非 root 用户 `appuser` 运行，监听 8000
- SQLite 数据持久化在命名卷 `nb9-data`（容器内 `/app/data/nb9.db`）
- `docker compose logs -f backend` 看日志；`docker compose down` 停止（加 `-v` 会清空数据卷）
- 仅后端进容器；Unity 客户端仍在主机上打包/运行，真机联调时把 `baseUrl` 指向电脑的局域网 IP:8000

## 接口一览

所有错误统一返回 `{"code": "...", "message": "..."}`（详见 [docs/API.md](../docs/API.md)）。

### 认证（`/auth/*`，JWT）

| 接口 | 说明 | 成功 |
| --- | --- | --- |
| `POST /auth/register` | 注册，请求体 `{username, password}` | 201，返回 `{id, username, created_at}` |
| `POST /auth/login` | 登录，请求体 `{username, password}` | 200，返回 `{token, token_type, expires_in, user}` |
| `GET /auth/me` | 校验令牌并返回当前用户（Bearer） | 200，返回 `{id, username, created_at}` |
| `POST /auth/logout` | 退出登录（JWT 无状态，客户端需删除本地令牌） | 204 |

- 校验规则：用户名 3–20 位字母/数字/下划线（统一转小写）；密码 3–64 位且 UTF-8 不超过 72 字节；密码不能与用户名相同。
- 密码使用 bcrypt 加盐哈希存储，数据库与接口均不返回明文/哈希；同一用户名 5 分钟内失败 5 次后返回 429。
- 令牌默认有效期 120 分钟，可用 `.env` 的 `ACCESS_TOKEN_EXPIRE_MINUTES` 调整。

### 展品、展板与资源（公开只读）

清单源文件 `backend/content/exhibits.json`（当前 **version 5**：19 件展品 + 12 块展板），资源根目录 `assets/models/`（可用 `.env` 的 `NB9_CONTENT_FILE`、`NB9_ASSET_ROOT`、`NB9_PRESETS_FILE` 覆盖）；清单按文件修改时间自动重载，**改清单不用重启服务**。

| 接口 | 说明 | 成功 / 备注 |
| --- | --- | --- |
| `GET /exhibits` | 当前展出清单 `{version, exhibits[]}`：`id/name/description/model_url/cover_url/position/rotation/scale`（附 `era`/`category`） | 200，`ETag: "<version>"`、`Cache-Control: no-cache`；`If-None-Match` 命中回 **304** |
| `GET /exhibits/version` | 轻量版本号 `{version, manifest_version, revision, updated_at, exhibit_count, total_exhibit_count, panel_count, preset}` | 200 |
| `GET /exhibits/{id}` | 单件详情：摘要字段 + `detail`/`tags`/`parts`/`triangles`/`license`/`model_bytes`/`model_sha256` | 200；不存在或未展出 404 `EXHIBIT_NOT_FOUND` |
| `GET /panels` | 展板清单 `{version, panels[]}`（12 块，`exhibit_id` 关联或 `null`） | 200 |
| `GET /assets/{path}` | 下载模型 / 封面图（支持多级相对路径，如 `bronze_yue_rowing/bronze_yue_rowing.glb`） | 200；支持 `HEAD`、`Range`（206）、`If-None-Match`（304）；仅放行 `.glb/.gltf/.bin/.png/.jpg/.jpeg/.webp/.ktx2`，目录穿越/其他后缀/不存在 404 `ASSET_NOT_FOUND` |
| `GET /exhibitions/presets` | 换展预设与当前展出状态 | 200；预设见 `backend/content/exhibition_presets.json`（all / focus / bronze / celadon / silver / folk） |
| `POST /exhibitions/switch` | 换展：请求体 `{preset}` 或 `{exhibit_ids}`（都传以 `exhibit_ids` 为准；`preset:"all"` 恢复全部） | 200；状态写入 `backend/data/active_exhibition.json`，`revision + 1` → 有效 `version = 清单 version + revision`，`/exhibits`、`/exhibits/version`、`/exhibits/{id}`、`/panels` 均按当前激活集合过滤；未知预设 404 `PRESET_NOT_FOUND`、未知/空集合 404/422 |

- `/exhibits/{path}` 样式之外的其它路径穿越、`.blend`、`.env` 等一律 404；清单字段或资源路径不合规返回 500 `MANIFEST_INVALID`，清单缺失 503 `MANIFEST_MISSING`。
- 预设文件不合规返回 500 `PRESETS_INVALID`；状态文件损坏时自动回退为 `all`。
- 版本规则与字段说明详见 [docs/API.md](../docs/API.md) §2、`backend/content/README.md`。

## Unity 客户端

- 登录：`UnityVR/Assets/Scripts/AuthClient.cs` 封装注册、登录、启动校验、退出和带令牌请求；`baseUrl` 默认 `http://127.0.0.1:8000`；PICO 真机改为电脑局域网 IP 并保证同一 Wi-Fi；令牌保存在 `PlayerPrefs`，不保存密码。
- 展品：`UnityVR/Assets/Scripts/Exhibits/` 运行时自动从 `/exhibits` 拉清单、下载/缓存 `/assets/<id>/<id>.glb`、glTFast 加载并生成展台/铭牌/转台/拾取/信息面板/放大观察，说明见 [docs/unity-exhibits.md](../docs/unity-exhibits.md)。

## 安全说明（开发阶段）

- 当前 CORS 放行所有来源，仅用于局域网联调，上线前需收紧来源并启用 HTTPS。
- `JWT_SECRET` 只放在 `backend/.env`，不要写进代码或提交仓库。
- JWT 无状态：退出登录只会清除客户端令牌，旧令牌在过期前仍有效，因此有效期不宜设太长。
- 登录限流为单进程内存实现，适合开发演示；生产环境应改为共享存储（如 Redis）并按 IP/账号双维度限制。
- `/exhibits`、`/assets` 与换展接口当前为公开只读/演示接口（无需 Bearer），如后续增加后台管理需补鉴权。