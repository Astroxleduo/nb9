# NB9 后端（Python / FastAPI）

前后端分离架构中的服务端，负责提供展品清单、展板、模型/图片资源下载与后台换展接口，供 Unity VR 客户端调用。

> 账号登录（注册 / 登录 / 令牌）已按要求整体移除，留到项目最后阶段再实现；当前所有接口均为公开只读/演示接口。

## 首次配置

1. 进入 `backend/`，创建虚拟环境并安装依赖：

```bash
python -m venv .venv
source .venv/bin/activate        # Windows PowerShell: .venv\Scripts\Activate.ps1
pip install -r requirements.txt
```

2. 启动服务（不需要任何密钥或 `.env` 文件）：

```bash
uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
```

- 健康检查：`GET http://localhost:8000/ping`
- 接口文档：`http://localhost:8000/docs`（访问 `http://localhost:8000` 会自动跳转）
- 接口契约：[docs/API.md](../docs/API.md)
- 首次切换展览时才会生成 `data/active_exhibition.json`（已被忽略，不提交仓库）

## 测试与 CI

```bash
# 仓库根目录（Windows）
backend\.venv\Scripts\python.exe -m pytest backend\tests -q
# Linux/macOS
backend/.venv/bin/python -m pytest backend/tests -q
```

- 当前 **98 passed（0 warning）**；覆盖 `/ping`、`/docs` 跳转、登录入口与 `/auth/*` 已移除（404）、`/exhibits`、`/exhibits/version`、`/exhibits/{id}`、`/exhibits/extended`（77 件）、`/panels`、`/screens`、`/audio/guides`、`/assets` GET/HEAD/304/206/404/目录穿越、清单与预设异常、换展切换与复位、`/ai/*` 代理与便签/统计。
- 依赖见 `requirements-dev.txt`（`pytest`、`httpx2`；Starlette 1.10 的 `TestClient` 使用 `httpx2`，应用运行时 `app/ai.py` 仍使用 `requirements.txt` 中的 `httpx`）；pytest 配置见 `pytest.ini`。
- CI：`.github/workflows/backend.yml`（push/PR 触发：pytest + docker build）。

## Docker（可选）

在仓库根目录执行：

```bash
docker compose up --build -d
```

- 访问地址不变：`http://localhost:8000`（`/docs`、`/ping`、`/exhibits`）
- 镜像基于 `python:3.13-slim`，非 root 用户 `appuser` 运行，监听 8000
- 换展状态持久化在命名卷 `nb9-data`（容器内 `/app/data/active_exhibition.json`）
- compose 还只读挂载了 `docs/audio` 与 `docs/audio-scripts.json`（语音导览）并设置 `NB9_EXTENDED_INDEX_FILE`，使 `/exhibits/extended` 与 `/audio/guides` 在容器内可用；单独 `docker run` 时需自行挂载或改用本机 venv
- `docker compose logs -f backend` 看日志；`docker compose down` 停止（加 `-v` 会清空数据卷）
- 仅后端进容器；Unity 客户端仍在主机上打包/运行，真机联调时把 `baseUrl` 指向电脑的局域网 IP:8000

## 接口一览

所有错误统一返回 `{"code": "...", "message": "..."}`（详见 [docs/API.md](../docs/API.md)）。

### 展品、展板与资源（公开只读）

清单源文件 `backend/content/exhibits.json`（当前 **version 8**：31 件展品 = 19 宁波 + 12 圆明园兽首 + 12 块展板，7 个预设，5 批 7/7/5/7/5），资源根目录 `assets/models/`（可用环境变量 `NB9_CONTENT_FILE`、`NB9_ASSET_ROOT`、`NB9_PRESETS_FILE`、`NB9_AUDIO_DIR` 等覆盖）；清单按文件修改时间自动重载，**改清单不用重启服务**。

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

- 登录：已整体移除（`LoginScene`、`LoginScreen`、`AuthClient` 与后端 `/auth/*` 均已删除），启动即直接进入 `SampleScene` 展厅；后续最后阶段再设计登录。
- 展品：`UnityVR/Assets/Scripts/Exhibits/` 运行时自动从 `/exhibits` 拉清单、下载/缓存 `/assets/<id>/<id>.glb`、glTFast 加载并生成展台/铭牌/转台/拾取/信息面板/放大观察，说明见 [docs/design/unity-exhibits.md](../docs/design/unity-exhibits.md)。

## 安全说明（开发阶段）

- 当前 CORS 放行所有来源，仅用于局域网联调，上线前需收紧来源并启用 HTTPS。
- `/exhibits`、`/assets` 与换展接口当前为公开只读/演示接口，无鉴权；后续若加入后台管理或登录，再补权限控制。
