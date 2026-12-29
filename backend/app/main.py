"""NB9 后端服务入口。

前后端分离架构中的 Python 后端，基于 FastAPI。
Unity VR 客户端通过 HTTP 与本服务通信（展品清单、资源下载、换展）。

启动：
    uvicorn app.main:app --reload --host 0.0.0.0 --port 8000
接口文档：
    http://localhost:8000/docs

说明：账号登录功能已整体移除，留到项目最后阶段再实现。
"""

from fastapi import FastAPI, HTTPException, Request
from fastapi.exceptions import RequestValidationError
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import JSONResponse, RedirectResponse
from pydantic import BaseModel

from .ai import router as ai_router
from .notes import router as notes_router
from .stamps import router as stamps_router
from .service_info import router as service_info_router
from .stats import router as stats_router
from .exhibits import router as exhibits_router
from .halls import router as halls_router
from .dynamic_halls import router as dynamic_halls_router
from .admin import router as admin_router

app = FastAPI(title="NB9 VR Backend", version="0.4.0")

# 允许 Unity 客户端跨域访问（开发阶段放行所有来源，上线前请收紧）
app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

app.include_router(exhibits_router)
app.include_router(halls_router)
app.include_router(dynamic_halls_router)
app.include_router(admin_router)
app.include_router(ai_router)
app.include_router(notes_router)
app.include_router(stamps_router)
app.include_router(service_info_router)
app.include_router(stats_router)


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
    """浏览器访问根路径时直接进入接口文档。"""
    return RedirectResponse(url="/docs")


@app.get("/ping", response_model=PingResponse)
def ping():
    """健康检查接口，Unity 客户端可用它测试后端连通性。"""
    return PingResponse(message="pong")


# 展品清单、资源下载与换展接口见 exhibits.py。
