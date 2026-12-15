"""NB9 后端服务入口。

前后端分离架构中的 Python 后端，基于 FastAPI。
Unity VR 客户端通过 HTTP / WebSocket 与本服务通信。

启动：
    uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
接口文档：
    http://localhost:8000/docs
"""

from contextlib import asynccontextmanager
from pathlib import Path

from fastapi import FastAPI, HTTPException, Request
from fastapi.exceptions import RequestValidationError
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import FileResponse, JSONResponse, RedirectResponse
from pydantic import BaseModel

from .auth import router as auth_router
from .db import init_db
from .exhibits import router as exhibits_router

LOGIN_PAGE = Path(__file__).resolve().parent / "static" / "login.html"


@asynccontextmanager
async def lifespan(app: FastAPI):
    init_db()
    yield


app = FastAPI(title="NB9 VR Backend", version="0.3.0", lifespan=lifespan)

# 允许 Unity 客户端跨域访问（开发阶段放行所有来源，上线前请收紧）
app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

app.include_router(auth_router)
app.include_router(exhibits_router)


@app.exception_handler(HTTPException)
async def http_exception_handler(request: Request, exc: HTTPException):
    """把错误统一成 {"code": ..., "message": ...} 结构。"""
    detail = exc.detail
    if isinstance(detail, dict) and "code" in detail:
        body = {"code": detail["code"], "message": detail.get("message", "")}
    else:
        body = {"code": f"HTTP_{exc.status_code}", "message": str(detail)}
    return JSONResponse(status_code=exc.status_code, content=body, headers=exc.headers)


@app.exception_handler(RequestValidationError)
async def validation_exception_handler(request: Request, exc: RequestValidationError):
    """参数校验失败统一返回 422 与可读的中文提示。"""
    message = "参数不合规"
    errors = exc.errors()
    if errors:
        first = errors[0]
        raw = str(first.get("msg", ""))
        raw = raw.replace("Value error, ", "").strip()
        if raw == "Field required":
            field = ".".join(str(p) for p in first.get("loc", [])[1:]) or "请求体"
            message = f"缺少必填字段：{field}"
        elif raw.startswith("JSON decode error"):
            message = "请求体不是合法的 JSON"
        elif raw:
            message = raw
    return JSONResponse(status_code=422, content={"code": "VALIDATION_ERROR", "message": message})


class PingResponse(BaseModel):
    message: str
    status: str = "ok"


@app.get("/", include_in_schema=False)
def root():
    """浏览器访问根路径时直接进入中文登录页。"""
    return RedirectResponse(url="/login")


@app.get("/login", include_in_schema=False)
def login_page():
    """中文登录界面（静态单页，调用 /auth 接口完成登录）。"""
    return FileResponse(LOGIN_PAGE, media_type="text/html", headers={"Cache-Control": "no-store"})


@app.get("/ping", response_model=PingResponse)
def ping():
    """健康检查接口，Unity 客户端可用它测试后端连通性。"""
    return PingResponse(message="pong")


# 展品清单与资源下载见 exhibits.py；需要登录的业务接口用 Depends(get_current_user) 保护。

