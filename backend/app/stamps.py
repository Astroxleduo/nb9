"""F-3 运行时 AI：本地数字印章收集（只存本机 JSON，不上传云端）。

印章目录来自 backend/content/exhibits.json 的主展品；数据文件默认
``backend/data/ai_stamps.json``（已被 .gitignore 忽略，可用 ``NB9_AI_STAMPS_FILE`` 覆盖）；
``NB9_AI_STAMPS_ENABLED=0`` 可关闭。最多保留 20 个会话，不保存用户文本或个人信息。
"""

from __future__ import annotations

import json
import os
import threading
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

from fastapi import APIRouter, HTTPException, Query
from pydantic import BaseModel, ConfigDict, Field

from . import config, knowledge

API_VERSION = "ai-stamps-1"
BASE_DIR = Path(__file__).resolve().parent.parent
DEFAULT_FILE = BASE_DIR / "data" / "ai_stamps.json"
MAX_SESSIONS = 20
MAX_STAMPS_PER_SESSION = 64
_LOCK = threading.Lock()

router = APIRouter(prefix="/ai", tags=["runtime-ai"])


class _StrictModel(BaseModel):
    model_config = ConfigDict(extra="forbid")


class StampCollect(_StrictModel):
    session_id: str = Field(default="default", min_length=1, max_length=64, pattern=r"^[A-Za-z0-9_.-]+$")
    exhibit_id: str = Field(min_length=1, max_length=64, pattern=r"^[A-Za-z0-9_.-]+$")


def _enabled() -> bool:
    raw = os.getenv("NB9_AI_STAMPS_ENABLED")
    if raw is None or raw.strip() == "":
        return True
    return raw.strip().lower() in ("1", "true", "yes", "on", "allow")


def _file_path() -> Path:
    return Path(os.getenv("NB9_AI_STAMPS_FILE") or DEFAULT_FILE)


def _content_path() -> Path:
    return Path(os.getenv("NB9_CONTENT_FILE") or config.CONTENT_FILE)


def _batches_path() -> Path:
    return Path(os.getenv("NB9_BATCHES_FILE") or config.BATCHES_FILE)


def _zone_by_id() -> dict[str, int]:
    """读取展品分区映射（只读；文件缺失或非法时返回空映射，不影响印章基础功能）。"""
    path = _batches_path()
    if not path.is_file():
        return {}
    try:
        raw = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        return {}
    batches = raw.get("batches") if isinstance(raw, dict) else None
    if not isinstance(batches, list):
        return {}
    zones: dict[str, int] = {}
    for batch in batches:
        if not isinstance(batch, dict):
            continue
        try:
            zone = int(batch.get("zone"))
        except (TypeError, ValueError):
            continue
        ids = batch.get("exhibit_ids")
        if not isinstance(ids, list):
            continue
        for eid in ids:
            eid_clean = str(eid or "").strip()
            if eid_clean:
                zones[eid_clean] = zone
    return zones


def _now_iso() -> str:
    return datetime.now(timezone.utc).replace(microsecond=0).isoformat()


def _error(status_code: int, code: str, message: str) -> None:
    raise HTTPException(status_code=status_code, detail={"code": code, "message": message})


def _require_enabled() -> None:
    if not _enabled():
        _error(403, "AI_STAMPS_DISABLED", "本地数字印章未开启。")


def _catalog() -> list[dict[str, str]]:
    path = _content_path()
    if not path.is_file():
        _error(503, "AI_STAMPS_CATALOG_MISSING", "展品清单缺失，暂时无法读取印章目录。")
    try:
        raw = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        _error(500, "AI_STAMPS_CATALOG_INVALID", "展品清单格式异常。")
    exhibits = raw.get("exhibits") if isinstance(raw, dict) else None
    if not isinstance(exhibits, list):
        _error(500, "AI_STAMPS_CATALOG_INVALID", "展品清单缺少 exhibits。")
    items: list[dict[str, str]] = []
    for row in exhibits:
        if not isinstance(row, dict):
            continue
        eid = str(row.get("id") or "").strip()
        if not eid:
            continue
        items.append({
            "exhibit_id": eid,
            "name": str(row.get("name") or "").strip(),
            "category": str(row.get("category") or "").strip(),
            "era": str(row.get("era") or "").strip(),
        })
    if not items:
        _error(500, "AI_STAMPS_CATALOG_INVALID", "展品清单为空。")
    return items


def _empty_store() -> dict[str, Any]:
    return {"schema_version": 1, "sessions": {}}


def _load() -> dict[str, Any]:
    path = _file_path()
    if not path.is_file():
        return _empty_store()
    try:
        raw = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        _error(500, "AI_STAMPS_STORE_FAILED", "本地数字印章读取失败。")
    if not isinstance(raw, dict) or not isinstance(raw.get("sessions"), dict):
        _error(500, "AI_STAMPS_STORE_FAILED", "本地数字印章格式异常。")
    return raw


def _save(store: dict[str, Any]) -> None:
    path = _file_path()
    try:
        path.parent.mkdir(parents=True, exist_ok=True)
        tmp = path.with_suffix(path.suffix + ".tmp")
        tmp.write_text(json.dumps(store, ensure_ascii=False, indent=2), encoding="utf-8")
        tmp.replace(path)
    except OSError:
        _error(500, "AI_STAMPS_STORE_FAILED", "本地数字印章保存失败。")


def _prune_sessions(store: dict[str, Any]) -> None:
    sessions = store["sessions"]
    if len(sessions) <= MAX_SESSIONS:
        return
    ordered = sorted(sessions.items(), key=lambda kv: kv[1].get("updated_at", ""))
    for sid, _ in ordered[: len(sessions) - MAX_SESSIONS]:
        sessions.pop(sid, None)


def _session_stamps(store: dict[str, Any], session_id: str) -> dict[str, str]:
    session = store["sessions"].get(session_id)
    if not isinstance(session, dict):
        return {}
    raw = session.get("stamps")
    if not isinstance(raw, dict):
        return {}
    return {str(k): str(v) for k, v in raw.items() if isinstance(k, str) and isinstance(v, str)}


@router.get("/stamps")
def list_stamps(
    session_id: str = Query(default="default", min_length=1, max_length=64, pattern=r"^[A-Za-z0-9_.-]+$"),
    category: str | None = Query(default=None, min_length=1, max_length=30),
    zone: int | None = Query(default=None, ge=1, le=99),
    collected: bool | None = Query(default=None, description="可选：true 仅已收集，false 仅未收集"),
    q: str | None = Query(default=None, min_length=1, max_length=40, description="可选关键词，忽略大小写匹配 exhibit_id/name/category/era"),
    era: str | None = Query(default=None, min_length=1, max_length=20, description="可选年代过滤，支持“唐代/宋代”等口语匹配"),
) -> dict[str, Any]:
    _require_enabled()
    q_raw = str(q).strip() if q is not None else None
    if q is not None and not q_raw:
        _error(422, "VALIDATION_ERROR", "q 不能为空。")
    if q_raw is not None:
        if zone is None:
            zone = knowledge._zone_hint(q_raw)
        q_text = knowledge._strip_zone_hint(q_raw).casefold()
    else:
        q_text = None
    era_text = str(era).strip() if era is not None else None
    if era is not None and not era_text:
        _error(422, "VALIDATION_ERROR", "era 不能为空。")
    catalog = _catalog()
    if q_text is not None:
        def _stamp_haystack(item: dict[str, str]) -> str:
            aliases = " ".join(knowledge._ALIASES.get(item["exhibit_id"], ()))
            return "\n".join((item["exhibit_id"], item["name"], item["category"], item["era"], aliases)).casefold()
        catalog = [item for item in catalog if q_text in _stamp_haystack(item)]
    category_needle = str(category).strip().casefold() if category is not None else ""
    if category is not None and not category_needle:
        _error(422, "VALIDATION_ERROR", "category 不能为空。")
    if category_needle:
        catalog = [item for item in catalog if knowledge._field_matches(category_needle, item["category"].casefold(), "category")]
    if era_text is not None:
        era_needle = era_text.casefold()
        catalog = [item for item in catalog if knowledge._field_matches(era_needle, item["era"].casefold(), "era")]
    if zone is not None:
        zones = _zone_by_id()
        catalog = [item for item in catalog if zones.get(item["exhibit_id"]) == zone]
    collected_filter = collected
    with _LOCK:
        stamps = _session_stamps(_load(), session_id)
    items = []
    collected_count = 0
    for item in catalog:
        stamp_time = stamps.get(item["exhibit_id"])
        collected = bool(stamp_time)
        if collected:
            collected_count += 1
        items.append({**item, "collected": collected, "collected_at": stamp_time})
    total = len(catalog)
    if collected_filter is not None:
        items = [item for item in items if item["collected"] == collected_filter]
    return {
        "api_version": API_VERSION,
        "enabled": True,
        "session_id": session_id,
        "collected": collected_filter,
        "q": q_raw,
        "era": era_text,
        "collected_count": collected_count,
        "total": total,
        "completed": collected_count == total and total > 0,
        "items": items,
    }


@router.get("/stamps/{exhibit_id}", summary="查询单件展品的数字印章状态")
def get_stamp(
    exhibit_id: str,
    session_id: str = Query(default="default", min_length=1, max_length=64, pattern=r"^[A-Za-z0-9_.-]+$"),
) -> dict[str, Any]:
    _require_enabled()
    catalog = _catalog()
    item = next((row for row in catalog if row["exhibit_id"] == exhibit_id), None)
    if item is None:
        _error(404, "AI_STAMP_NOT_FOUND", "展品不在印章目录中。")
    with _LOCK:
        stamps = _session_stamps(_load(), session_id)
    stamp_time = stamps.get(exhibit_id)
    collected = bool(stamp_time)
    return {
        "api_version": API_VERSION,
        "enabled": True,
        "session_id": session_id,
        "exhibit_id": exhibit_id,
        "collected": collected,
        "collected_at": stamp_time,
        "total": len(catalog),
        "stamp": {**item, "collected": collected, "collected_at": stamp_time},
    }


@router.post("/stamps/collect")
def collect_stamp(req: StampCollect) -> dict[str, Any]:
    _require_enabled()
    catalog = _catalog()
    by_id = {item["exhibit_id"]: item for item in catalog}
    if req.exhibit_id not in by_id:
        _error(404, "AI_STAMP_NOT_FOUND", "展品不在印章目录中。")
    with _LOCK:
        store = _load()
        stamps = _session_stamps(store, req.session_id)
        first_time = req.exhibit_id not in stamps
        if first_time:
            if len(stamps) >= MAX_STAMPS_PER_SESSION:
                _error(409, "AI_STAMPS_LIMIT", "当前会话印章数量已达上限。")
            now = _now_iso()
            stamps[req.exhibit_id] = now
        else:
            now = stamps[req.exhibit_id]
        sessions = store["sessions"]
        session = sessions.get(req.session_id)
        if not isinstance(session, dict):
            session = {}
        session["stamps"] = stamps
        session["updated_at"] = _now_iso()
        sessions[req.session_id] = session
        _prune_sessions(store)
        if first_time:
            _save(store)
        collected_count = len(stamps)
    total = len(catalog)
    return {
        "api_version": API_VERSION,
        "session_id": req.session_id,
        "exhibit_id": req.exhibit_id,
        "first_time": first_time,
        "collected_at": now,
        "collected_count": collected_count,
        "total": total,
        "completed": collected_count == total and total > 0,
        "stamp": {**by_id[req.exhibit_id], "collected": True, "collected_at": now},
    }