"""后台管理页面路由：直接提供单文件动态展厅管理后台与实时前端预览。"""

from __future__ import annotations

from pathlib import Path

from fastapi import APIRouter
from fastapi.responses import FileResponse

router = APIRouter(tags=["admin"], include_in_schema=False)

_STATIC_DIR = Path(__file__).resolve().parent / "static"
_ADMIN_PAGE = _STATIC_DIR / "admin_dynamic_halls.html"


@router.get("/admin")
@router.get("/admin/dynamic-halls")
def dynamic_halls_admin_page() -> FileResponse:
    return FileResponse(_ADMIN_PAGE, media_type="text/html; charset=utf-8")