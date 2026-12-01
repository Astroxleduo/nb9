# NB9 后端（Python / FastAPI）

前后端分离架构中的服务端，负责提供数据接口与业务服务，供 Unity VR 客户端调用。

## 启动

```bash
python -m venv .venv
source .venv/bin/activate        # Windows: .venv\Scripts\activate
pip install -r requirements.txt
uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
```

- 健康检查：`GET http://localhost:8000/ping`
- 接口文档：`http://localhost:8000/docs`

## 与 Unity 联调

PICO 设备与电脑需处于同一局域网，Unity 客户端将请求地址指向 `http://<电脑局域网IP>:8000`。
当前开发阶段 CORS 已放行所有来源，正式部署前请按实际域名收紧。

## 目录

```text
backend/
├── app/
│   ├── __init__.py
│   └── main.py       # 服务入口与路由
└── requirements.txt
```
