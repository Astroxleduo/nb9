# NB9 后端（Python / FastAPI）

前后端分离架构中的服务端，负责提供数据接口、账号登录与业务服务，供 Unity VR 客户端调用。

## 首次配置

1. 进入 `backend/`，创建虚拟环境并安装依赖：

```bash
python -m venv .venv
source .venv/bin/activate        # Windows: .venv\Scripts\activate
pip install -r requirements.txt
```

2. 配置密钥：复制 `.env.example` 为 `.env`，把 `JWT_SECRET` 换成至少 32 位的随机字符串（`.env` 已被忽略，不会提交到仓库）。

3. 启动服务：

```bash
uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
```

- 健康检查：`GET http://localhost:8000/ping`
- 接口文档：`http://localhost:8000/docs`
- 接口契约（已实现 + 待实现）：[docs/API.md](../docs/API.md)
- 中文登录页：`http://localhost:8000/login`（访问 `http://localhost:8000` 会自动跳转）
- 首次启动会自动创建 `data/nb9.db` 并建好 `users` 表；数据库文件已被忽略，不提交仓库。

## Docker（可选）

在仓库根目录执行：

```bash
cp backend/.env.example backend/.env   # 首次：把 JWT_SECRET 改成 >=32 位随机字符串
docker compose up --build -d
```

- 访问地址不变：`http://localhost:8000`（`/docs`、`/login`、`/ping`）
- 镜像基于 `python:3.13-slim`，非 root 用户 `appuser` 运行，监听 8000
- SQLite 数据持久化在命名卷 `nb9-data`（容器内 `/app/data/nb9.db`）
- `docker compose logs -f backend` 看日志；`docker compose down` 停止（加 `-v` 会清空数据卷）
- 仅后端进容器；Unity 客户端仍在主机上打包/运行，真机联调时把 `baseUrl` 指向电脑的局域网 IP:8000

## 登录接口

所有错误统一返回 `{"code": "...", "message": "..."}`。

| 接口 | 说明 | 成功 |
| --- | --- | --- |
| `POST /auth/register` | 注册，请求体 `{username, password}` | 201，返回 `{id, username, created_at}` |
| `POST /auth/login` | 登录，请求体 `{username, password}` | 200，返回 `{token, token_type, expires_in, user}` |
| `GET /auth/me` | 校验令牌并返回当前用户 | 200，返回 `{id, username, created_at}` |
| `POST /auth/logout` | 退出登录（JWT 无状态，客户端需删除本地令牌） | 204 |

- 需要登录的接口在请求头带 `Authorization: Bearer <token>`。
- 校验规则：用户名 3–20 位字母/数字/下划线（统一转小写）；密码 3–64 位（演示阶段放宽，正式上线建议 8 位以上）且 UTF-8 不超过 72 字节；密码不能与用户名相同。
- 密码使用 bcrypt 加盐哈希存储，数据库中不保存明文，接口也不返回哈希。
- 同一用户名 5 分钟内失败 5 次后返回 429。
- 令牌默认有效期 120 分钟，可用 `.env` 中的 `ACCESS_TOKEN_EXPIRE_MINUTES` 调整。

## Unity 客户端

`UnityVR/Assets/Scripts/AuthClient.cs` 已封装注册、登录、启动校验、退出和带令牌请求：

1. 在登录场景挂载 `AuthClient` 组件。
2. 本机调试保持 `baseUrl = http://127.0.0.1:8000`；PICO 真机联调改为电脑的局域网 IP，并保证设备与电脑在同一 Wi-Fi。
3. 登录按钮事件里调用 `StartCoroutine(auth.Login(username, password, onSuccess, onError))`。
4. 启动时调用 `CheckSession`：通过则进主场景，未授权则显示登录页。
5. 登录成功后的令牌保存在 `PlayerPrefs`，不保存密码；退出登录调用 `Logout`。

## 安全说明（开发阶段）

- 当前 CORS 放行所有来源，仅用于局域网联调，上线前需收紧来源并启用 HTTPS。
- `JWT_SECRET` 只放在 `backend/.env`，不要写进代码或提交仓库。
- JWT 无状态：退出登录只会清除客户端令牌，旧令牌在过期前仍有效，因此有效期不宜设太长。
- 登录限流为单进程内存实现，适合开发演示；生产环境应改为共享存储（如 Redis）并按 IP/账号双维度限制。
