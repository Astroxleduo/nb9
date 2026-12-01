"""NB9 后端服务入口。

前后端分离架构中的 Python 后端，基于 FastAPI。
Unity VR 客户端通过 HTTP / WebSocket 与本服务通信。

启动：
    uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
接口文档：
    http://localhost:8000/docs
"""

from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel

app = FastAPI(title="NB9 VR Backend", version="0.1.0")

# 允许 Unity 客户端跨域访问（开发阶段放行所有来源，上线前请收紧）
app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)


class PingResponse(BaseModel):
    message: str
    status: str = "ok"


@app.get("/")
def root():
    return {"project": "NB9", "service": "VR Backend", "version": "0.1.0"}


@app.get("/ping", response_model=PingResponse)
def ping():
    """健康检查接口，Unity 客户端可用它测试后端连通性。"""
    return PingResponse(message="pong")


# TODO: 在此添加业务接口，例如场景数据、用户状态、实时同步等。
