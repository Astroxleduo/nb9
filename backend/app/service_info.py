"""F-3 本地服务/临展信息只读清单（占位模板，待馆方确认后替换）。

数据来自 ``backend/content/service_info.json``（可用 ``NB9_SERVICE_INFO_FILE`` 覆盖）；
不访问网络、不采集个人信息。默认全部条目标记 ``verified=false``，用于明确提示
“信息未确认，请以官方公告/现场服务台为准”，避免 AI 编造开放时间、票务或临展事实。
"""

from __future__ import annotations

import json
import os
from pathlib import Path
from typing import Any

from fastapi import APIRouter, HTTPException

from . import config

API_VERSION = "service-info-1"
router = APIRouter(prefix="/service", tags=["runtime-ai"])


def _file_path() -> Path:
    return Path(os.getenv("NB9_SERVICE_INFO_FILE") or config.SERVICE_INFO_FILE)


def _error(status_code: int, code: str, message: str) -> None:
    raise HTTPException(status_code=status_code, detail={"code": code, "message": message})


def _clean(value: Any, limit: int = 300) -> str:
    return str(value or "").strip().replace("\r", " ").replace("\n", " ")[:limit]


@router.get("/info", summary="本地服务/临展信息只读清单（占位模板，需馆方确认）")
def service_info() -> dict[str, Any]:
    path = _file_path()
    if not path.is_file():
        _error(503, "SERVICE_INFO_MISSING", "服务/临展信息文件缺失。")
    try:
        raw = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        _error(500, "SERVICE_INFO_INVALID", "服务/临展信息格式异常。")
    if not isinstance(raw, dict) or not isinstance(raw.get("items"), list):
        _error(500, "SERVICE_INFO_INVALID", "服务/临展信息缺少 items。")
    items: list[dict[str, Any]] = []
    seen: set[str] = set()
    for row in raw["items"]:
        if not isinstance(row, dict):
            _error(500, "SERVICE_INFO_INVALID", "服务/临展条目格式异常。")
        item_id = _clean(row.get("id"), 64)
        question = _clean(row.get("question"), 80)
        answer = _clean(row.get("answer"), 300)
        if not item_id or not question or not answer:
            _error(500, "SERVICE_INFO_INVALID", "服务/临展条目缺少 id/question/answer。")
        if item_id in seen:
            _error(500, "SERVICE_INFO_INVALID", "服务/临展条目 id 重复。")
        seen.add(item_id)
        verified = row.get("verified")
        items.append(
            {
                "id": item_id,
                "category": _clean(row.get("category"), 40) or "服务",
                "question": question,
                "answer": answer,
                "verified": bool(verified) if isinstance(verified, bool) else False,
            }
        )
    if not items:
        _error(500, "SERVICE_INFO_INVALID", "服务/临展信息为空。")
    top_verified = raw.get("verified")
    return {
        "api_version": API_VERSION,
        "schema_version": int(raw.get("schema_version") or 1),
        "verified": bool(top_verified) if isinstance(top_verified, bool) else False,
        "notice": _clean(raw.get("notice"), 400),
        "count": len(items),
        "items": items,
    }