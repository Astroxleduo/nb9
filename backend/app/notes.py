"""F-3 运行时 AI：本地观展便签与会话复盘（只存本机 JSON，不上传云端）。

数据文件默认 ``backend/data/ai_notes.json``（已被 .gitignore 忽略，可用 ``NB9_AI_NOTES_FILE`` 覆盖）；
``NB9_AI_NOTES_ENABLED=0`` 可关闭。最多保留 20 个会话、每会话 50 条便签；文本入口脱敏密钥/邮箱/手机号。
"""

from __future__ import annotations

import json
import os
import re
import threading
import uuid
from datetime import datetime, timezone
from pathlib import Path
from typing import Literal

from fastapi import APIRouter, HTTPException, Query
from pydantic import BaseModel, ConfigDict, Field

from . import knowledge, stamps

API_VERSION = "ai-notes-1"
BASE_DIR = Path(__file__).resolve().parent.parent
DEFAULT_FILE = BASE_DIR / "data" / "ai_notes.json"
MAX_SESSIONS = 20
MAX_NOTES_PER_SESSION = 50
MAX_TEXT = 300
_LOCK = threading.Lock()

router = APIRouter(prefix="/ai", tags=["runtime-ai"])


class _StrictModel(BaseModel):
    model_config = ConfigDict(extra="forbid")


class NoteCreate(_StrictModel):
    session_id: str = Field(default="default", min_length=1, max_length=64, pattern=r"^[A-Za-z0-9_.-]+$")
    exhibit_id: str | None = Field(default=None, max_length=64, pattern=r"^[A-Za-z0-9_.-]+$")
    anchor_type: Literal["session", "exhibit", "position"] | None = None
    anchor_id: str | None = Field(default=None, max_length=64, pattern=r"^[A-Za-z0-9_.,:=\-]+$")
    text: str = Field(min_length=1, max_length=500)
    tag: str = Field(default="note", max_length=16, pattern=r"^[a-z_]+$")


def _enabled() -> bool:
    raw = os.getenv("NB9_AI_NOTES_ENABLED")
    if raw is None or raw.strip() == "":
        return True
    return raw.strip().lower() in ("1", "true", "yes", "on", "allow")


def _file_path() -> Path:
    return Path(os.getenv("NB9_AI_NOTES_FILE") or DEFAULT_FILE)


def _now_iso() -> str:
    return datetime.now(timezone.utc).replace(microsecond=0).isoformat()


def _error(status_code: int, code: str, message: str) -> None:
    raise HTTPException(status_code=status_code, detail={"code": code, "message": message})


def _require_enabled() -> None:
    if not _enabled():
        _error(403, "AI_NOTES_DISABLED", "本地便签未开启。")


def _sanitize(text: str) -> str:
    value = text.replace("\r", " ").replace("\n", " ").strip()
    value = re.sub(r"sk-[A-Za-z0-9_-]{8,}", "[redacted-key]", value)
    value = re.sub(r"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}", "[redacted-email]", value)
    value = re.sub(r"(?<!\d)1[3-9]\d{9}(?!\d)", "[redacted-phone]", value)
    return value[:MAX_TEXT]


def _empty_store() -> dict:
    return {"schema_version": 1, "sessions": {}}


def _load() -> dict:
    path = _file_path()
    if not path.is_file():
        return _empty_store()
    try:
        raw = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        _error(500, "AI_NOTES_STORE_FAILED", "本地便签读取失败。")
    if not isinstance(raw, dict) or not isinstance(raw.get("sessions"), dict):
        _error(500, "AI_NOTES_STORE_FAILED", "本地便签格式异常。")
    return raw


def _save(store: dict) -> None:
    path = _file_path()
    try:
        path.parent.mkdir(parents=True, exist_ok=True)
        tmp = path.with_suffix(path.suffix + ".tmp")
        tmp.write_text(json.dumps(store, ensure_ascii=False, indent=2), encoding="utf-8")
        tmp.replace(path)
    except OSError:
        _error(500, "AI_NOTES_STORE_FAILED", "本地便签保存失败。")


def _prune_sessions(store: dict) -> None:
    sessions = store["sessions"]
    if len(sessions) <= MAX_SESSIONS:
        return
    ordered = sorted(sessions.items(), key=lambda kv: kv[1].get("updated_at", ""))
    for sid, _ in ordered[: len(sessions) - MAX_SESSIONS]:
        sessions.pop(sid, None)


def _item_anchor_type(item: dict) -> str:
    value = item.get("anchor_type")
    if value in ("session", "exhibit", "position"):
        return str(value)
    return "exhibit" if item.get("exhibit_id") else "session"


def _era_ids(era: str | None) -> set[str] | None:
    if era is None:
        return None
    needle = era.strip().casefold()
    if not needle:
        _error(422, "VALIDATION_ERROR", "era 不能为空。")
    try:
        catalog = stamps._catalog()
    except Exception:
        catalog = []
    return {
        item["exhibit_id"] for item in catalog
        if knowledge._field_matches(needle, str(item.get("era") or "").casefold(), "era")
    }


def _item_matches(
    item: dict,
    exhibit_id: str | None,
    anchor_type: str | None,
    needle: str | None,
    tag: str | None = None,
    zone_ids: set[str] | None = None,
    category_ids: set[str] | None = None,
    era_ids: set[str] | None = None,
    meta_by_id: dict[str, str] | None = None,
    anchor_id: str | None = None,
) -> bool:
    if exhibit_id is not None and item.get("exhibit_id") != exhibit_id:
        return False
    if zone_ids is not None and item.get("exhibit_id") not in zone_ids:
        return False
    if category_ids is not None and item.get("exhibit_id") not in category_ids:
        return False
    if era_ids is not None and item.get("exhibit_id") not in era_ids:
        return False
    if anchor_type is not None and _item_anchor_type(item) != anchor_type:
        return False
    if anchor_id is not None and str(item.get("anchor_id") or "") != anchor_id:
        return False
    if tag is not None and str(item.get("tag") or "note") != tag:
        return False
    if needle is not None:
        haystack = " ".join(
            str(item.get(key) or "") for key in ("text", "tag", "exhibit_id", "anchor_id")
        ).casefold()
        if meta_by_id:
            eid = str(item.get("exhibit_id") or "")
            if eid and meta_by_id.get(eid):
                haystack = haystack + " " + meta_by_id[eid]
        if needle not in haystack:
            return False
    return True


def _catalog_search_meta() -> dict[str, str]:
    meta: dict[str, str] = {}
    try:
        for row in stamps._catalog():
            eid = row["exhibit_id"]
            aliases = " ".join(knowledge._ALIASES.get(eid, ()))
            meta[eid] = " ".join(
                [str(row.get(key) or "") for key in ("name", "category", "era")] + [aliases]
            ).casefold()
    except Exception:
        return {}
    return meta


def _session_items(
    session_id: str,
    exhibit_id: str | None = None,
    limit: int = 100,
    anchor_type: str | None = None,
    q: str | None = None,
    tag: str | None = None,
    zone_ids: set[str] | None = None,
    category_ids: set[str] | None = None,
    era_ids: set[str] | None = None,
    anchor_id: str | None = None,
) -> tuple[dict | None, list[dict], int, list[str]]:
    store = _load()
    session = store["sessions"].get(session_id)
    if not isinstance(session, dict):
        return None, [], 0, []
    needle = q.strip().casefold() if q and q.strip() else None
    meta_by_id = _catalog_search_meta() if needle else {}
    all_items = [item for item in session.get("notes", []) if isinstance(item, dict)]
    items = [
        item for item in all_items
        if _item_matches(item, exhibit_id, anchor_type, needle, tag, zone_ids, category_ids, era_ids, meta_by_id, anchor_id)
    ]
    tags = sorted({str(item.get("tag", "note")) for item in all_items})
    return session, items[:limit], len(items), tags


@router.get("/notes", summary="列出本地观展便签（可按 session_id / exhibit_id / anchor_type / tag / q / zone / category 过滤）")
def list_notes(
    session_id: str | None = Query(default=None, max_length=64),
    exhibit_id: str | None = Query(default=None, max_length=64),
    anchor_type: Literal["session", "exhibit", "position"] | None = Query(default=None),
    anchor_id: str | None = Query(default=None, max_length=120),
    tag: str | None = Query(default=None, min_length=1, max_length=16, pattern=r"^[a-z_]+$"),
    q: str | None = Query(default=None, min_length=1, max_length=50),
    zone: int | None = Query(default=None, ge=1, le=99),
    category: str | None = Query(default=None, min_length=1, max_length=30),
    era: str | None = Query(default=None, min_length=1, max_length=20),
    limit: int = Query(default=100, ge=1, le=100),
) -> dict:
    _require_enabled()
    store = _load()
    sessions = store["sessions"]
    anchor_id_filter = anchor_id.strip() if anchor_id is not None else None
    if anchor_id is not None and not anchor_id_filter:
        _error(422, "VALIDATION_ERROR", "anchor_id 不能为空。")
    q_raw = q.strip() if q is not None else None
    if q is not None and not q_raw:
        _error(422, "VALIDATION_ERROR", "q 不能为空。")
    q_clean = None
    if q_raw is not None:
        if zone is None:
            zone = knowledge._zone_hint(q_raw)
        q_clean = knowledge._strip_zone_hint(q_raw)
        needle = q_clean.casefold()
    else:
        needle = None
    zone_ids: set[str] | None = None
    if zone is not None:
        try:
            zones = stamps._zone_by_id()
        except Exception:
            zones = {}
        zone_ids = {eid for eid, value in zones.items() if value == zone}
    era_ids = _era_ids(era)
    category_ids: set[str] | None = None
    if category is not None:
        category_text = category.strip()
        if not category_text:
            _error(422, "VALIDATION_ERROR", "category 不能为空。")
        try:
            catalog = stamps._catalog()
        except Exception:
            catalog = []
        category_needle = category_text.casefold()
        category_ids = {
            item["exhibit_id"] for item in catalog
            if knowledge._field_matches(category_needle, str(item.get("category") or "").casefold(), "category")
        }
    if session_id:
        session, items, total, tags = _session_items(session_id, exhibit_id, limit, anchor_type, q_clean, tag, zone_ids, category_ids, era_ids, anchor_id_filter)
        return {
            "api_version": API_VERSION,
            "enabled": True,
            "session_id": session_id,
            "count": len(items),
            "total": total,
            "tags": tags,
            "items": items,
        }
    all_items: list[dict] = []
    meta_by_id = _catalog_search_meta() if needle else {}
    for sid, session in sessions.items():
        if not isinstance(session, dict):
            continue
        for item in session.get("notes", []):
            if isinstance(item, dict) and _item_matches(item, exhibit_id, anchor_type, needle, tag, zone_ids, category_ids, era_ids, meta_by_id, anchor_id_filter):
                all_items.append({**item, "session_id": sid})
    all_items.sort(key=lambda item: item.get("created_at", ""), reverse=True)
    return {
        "api_version": API_VERSION,
        "enabled": True,
        "session_id": None,
        "count": len(all_items[:limit]),
        "total": len(all_items),
        "session_count": len(sessions),
        "items": all_items[:limit],
    }


def add_note(
    session_id: str,
    text: str,
    exhibit_id: str | None = None,
    tag: str = "note",
    anchor_type: str | None = None,
    anchor_id: str | None = None,
) -> dict:
    """新增一条本地便签（供 /ai/notes 与 /ai/chat save_note 工具共用）。"""
    if not re.fullmatch(r"[A-Za-z0-9_.-]{1,64}", session_id or ""):
        _error(422, "VALIDATION_ERROR", "session_id 不合规。")
    if exhibit_id is not None and not re.fullmatch(r"[A-Za-z0-9_.-]{1,64}", exhibit_id):
        _error(422, "VALIDATION_ERROR", "exhibit_id 不合规。")
    if not re.fullmatch(r"[a-z_]{1,16}", tag or ""):
        _error(422, "VALIDATION_ERROR", "tag 不合规。")
    if anchor_type is None:
        anchor_type = "exhibit" if exhibit_id else "session"
    if anchor_type not in ("session", "exhibit", "position"):
        anchor_type = "session"
    if anchor_type == "exhibit":
        if anchor_id is None:
            anchor_id = exhibit_id
        elif exhibit_id is None and re.fullmatch(r"[A-Za-z0-9_.-]{1,64}", anchor_id or ""):
            exhibit_id = anchor_id
    if anchor_id is not None:
        anchor_id = re.sub(r"[^A-Za-z0-9_.,:=\-]", "", str(anchor_id))[:64] or None
    if anchor_type == "session":
        anchor_id = None
    _require_enabled()
    text = _sanitize(text)
    if not text:
        _error(422, "VALIDATION_ERROR", "便签内容不能为空。")
    with _LOCK:
        store = _load()
        sessions = store["sessions"]
        session = sessions.get(session_id)
        if not isinstance(session, dict):
            session = {"created_at": _now_iso(), "updated_at": _now_iso(), "notes": []}
            sessions[session_id] = session
        notes = session.get("notes")
        if not isinstance(notes, list):
            notes = []
            session["notes"] = notes
        if len(notes) >= MAX_NOTES_PER_SESSION:
            _error(409, "AI_NOTES_LIMIT", f"当前会话便签已达上限（{MAX_NOTES_PER_SESSION} 条）。")
        now = _now_iso()
        note = {
            "id": "note_" + uuid.uuid4().hex[:12],
            "session_id": session_id,
            "exhibit_id": exhibit_id or None,
            "anchor_type": anchor_type,
            "anchor_id": anchor_id,
            "tag": tag,
            "text": text,
            "created_at": now,
        }
        notes.append(note)
        session["updated_at"] = now
        _prune_sessions(store)
        _save(store)
        session_count = len(sessions)
    return {
        "api_version": API_VERSION,
        "stored": True,
        "note": note,
        "session_note_count": len(notes),
        "session_count": session_count,
    }


@router.post("/notes", summary="新增本地观展便签（脱敏后保存，最多 20 会话 / 每会话 50 条）")
def create_note(req: NoteCreate) -> dict:
    return add_note(req.session_id, req.text, req.exhibit_id, req.tag, anchor_type=req.anchor_type, anchor_id=req.anchor_id)

def _stamps_review(session_id: str) -> dict:
    empty = {"available": False, "collected_count": 0, "total": 0, "completed": False, "items": []}
    try:
        if not stamps._enabled():
            return empty
        catalog = stamps._catalog()
        store = stamps._load()
        collected = stamps._session_stamps(store, session_id)
    except Exception:
        return empty
    by_id = {item["exhibit_id"]: item for item in catalog}
    items = []
    for exhibit_id, stamp_time in collected.items():
        meta = by_id.get(exhibit_id)
        if not meta:
            continue
        items.append({
            "exhibit_id": exhibit_id,
            "name": meta.get("name", ""),
            "category": meta.get("category", ""),
            "collected_at": stamp_time,
        })
    total = len(catalog)
    count = len(items)
    return {
        "available": True,
        "collected_count": count,
        "total": total,
        "completed": count == total and total > 0,
        "items": items,
    }


@router.get("/notes/review", summary="本地会话复盘（确定性汇总，可按 zone/category/q 过滤，不调用云端）")
def review_notes(
    session_id: str = Query(default="default", min_length=1, max_length=64),
    exhibit_id: str | None = Query(default=None, max_length=64),
    zone: int | None = Query(default=None, ge=1, le=99),
    category: str | None = Query(default=None, min_length=1, max_length=30),
    era: str | None = Query(default=None, min_length=1, max_length=20),
    anchor_type: Literal["session", "exhibit", "position"] | None = Query(default=None),
    anchor_id: str | None = Query(default=None, max_length=120),
    tag: str | None = Query(default=None, min_length=1, max_length=16, pattern=r"^[a-z_]+$"),
    q: str | None = Query(default=None, min_length=1, max_length=50),
) -> dict:
    _require_enabled()
    session, items, _total, tags = _session_items(session_id, limit=100)
    notes = [item for item in (session or {}).get("notes", []) if isinstance(item, dict)]
    exhibit_filter = exhibit_id.strip() if exhibit_id is not None else None
    if exhibit_id is not None and not exhibit_filter:
        _error(422, "VALIDATION_ERROR", "exhibit_id 不能为空。")
    anchor_id_filter = anchor_id.strip() if anchor_id is not None else None
    if anchor_id is not None and not anchor_id_filter:
        _error(422, "VALIDATION_ERROR", "anchor_id 不能为空。")
    anchors = {"session": 0, "exhibit": 0, "position": 0}
    by_anchor_id: dict[str, int] = {}
    by_exhibit: dict[str, dict] = {}
    by_zone: dict[str, int] = {}
    by_category: dict[str, int] = {}
    by_era: dict[str, int] = {}
    by_tag: dict[str, int] = {}
    try:
        zones = stamps._zone_by_id()
    except Exception:
        zones = {}
    try:
        catalog = stamps._catalog()
        names = {item["exhibit_id"]: item.get("name", "") for item in catalog}
        categories = {item["exhibit_id"]: item["category"] for item in catalog}
        eras = {item["exhibit_id"]: item["era"] for item in catalog}
    except Exception:
        names = {}
        categories = {}
        eras = {}
    if exhibit_filter is not None:
        notes = [item for item in notes if item.get("exhibit_id") == exhibit_filter]
    if anchor_id_filter is not None:
        notes = [item for item in notes if str(item.get("anchor_id") or "") == anchor_id_filter]
    if zone is not None:
        notes = [
            item for item in notes
            if item.get("exhibit_id") and zones.get(str(item.get("exhibit_id"))) == zone
        ]
    if category is not None:
        needle = category.strip().casefold()
        if not needle:
            _error(422, "VALIDATION_ERROR", "category 不能为空。")
        category_ids = {
            eid for eid, name in categories.items()
            if knowledge._field_matches(needle, str(name or "").casefold(), "category")
        }
        notes = [item for item in notes if item.get("exhibit_id") in category_ids]
    era_text = era.strip() if era is not None else None
    era_ids = _era_ids(era)
    if era_ids is not None:
        notes = [item for item in notes if item.get("exhibit_id") in era_ids]
    if anchor_type is not None:
        notes = [item for item in notes if _item_anchor_type(item) == anchor_type]
    if tag is not None:
        notes = [item for item in notes if str(item.get("tag") or "note") == tag]
    q_raw = q.strip() if q is not None else None
    q_clean = q_raw
    if q is not None and not q_clean:
        _error(422, "VALIDATION_ERROR", "q 不能为空。")
    if q_clean is not None:
        if zone is None:
            zone = knowledge._zone_hint(q_clean)
        q_clean = knowledge._strip_zone_hint(q_clean)
    q_text = q_clean.casefold() if q_clean is not None else None
    if q_text is not None:
        def _q_haystack(item: dict) -> str:
            eid = str(item.get("exhibit_id") or "")
            parts = [str(item.get("text") or ""), eid, str(item.get("anchor_id") or ""), str(item.get("tag") or "")]
            if eid:
                parts.extend([str(names.get(eid) or ""), str(categories.get(eid) or ""), str(eras.get(eid) or "")])
                parts.append(" ".join(knowledge._ALIASES.get(eid, ())))
            return "\n".join(parts).casefold()
        notes = [item for item in notes if q_text in _q_haystack(item)]
    if exhibit_filter is not None or anchor_id_filter is not None or zone is not None or category is not None or era is not None or anchor_type is not None or tag is not None or q_text is not None:
        tags = sorted({str(item.get("tag", "note")) for item in notes})
    for item in notes:
        anchors[_item_anchor_type(item)] += 1
        anchor_value = str(item.get("anchor_id") or "").strip()
        if anchor_value:
            by_anchor_id[anchor_value] = by_anchor_id.get(anchor_value, 0) + 1
        note_tag = str(item.get("tag") or "note")
        by_tag[note_tag] = by_tag.get(note_tag, 0) + 1
        key = str(item.get("exhibit_id") or "")
        entry = by_exhibit.get(key) or {
            "exhibit_id": item.get("exhibit_id"),
            "name": names.get(key) or None,
            "category": categories.get(key) or None,
            "era": eras.get(key) or None,
            "zone": zones.get(key) if key else None,
            "count": 0,
            "latest_text": "",
        }
        entry["count"] += 1
        entry["latest_text"] = str(item.get("text", ""))
        by_exhibit[key] = entry
        exhibit_id = item.get("exhibit_id")
        note_zone = zones.get(str(exhibit_id)) if exhibit_id else None
        if note_zone is not None:
            zone_key = str(note_zone)
            by_zone[zone_key] = by_zone.get(zone_key, 0) + 1
        if exhibit_id:
            category_name = categories.get(str(exhibit_id))
            if category_name:
                by_category[category_name] = by_category.get(category_name, 0) + 1
            era_name = eras.get(str(exhibit_id))
            if era_name:
                by_era[era_name] = by_era.get(era_name, 0) + 1
    exhibits = sorted(by_exhibit.values(), key=lambda e: (-e["count"], str(e["exhibit_id"] or "~")))
    stamp_review = _stamps_review(session_id)
    summary = f"本次观展共保存 {len(notes)} 条便签，涉及 {len([e for e in exhibits if e['exhibit_id']])} 件展品。"
    if not notes:
        summary = "当前会话还没有便签，先收藏或记录感兴趣的内容吧。"
    scope_parts = []
    if exhibit_filter is not None:
        scope_parts.append(f"展品 {exhibit_filter}")
    if zone is not None:
        scope_parts.append(f"展区 {zone}")
    if category is not None:
        scope_parts.append(f"类别 {category}")
    if era_text is not None:
        scope_parts.append(f"年代 {era_text}")
    if anchor_type is not None:
        scope_parts.append(f"锚点 {anchor_type}")
    if anchor_id_filter is not None:
        scope_parts.append(f"锚点ID {anchor_id_filter}")
    if tag is not None:
        scope_parts.append(f"标签 {tag}")
    if q_text is not None:
        scope_parts.append(f"关键词 {q_text}")
    if scope_parts:
        summary += "（仅统计" + "、".join(scope_parts) + "）"
    if anchors["position"]:
        summary += f"其中空间便签 {anchors['position']} 条。"
    if stamp_review["collected_count"]:
        summary += f"已收集 {stamp_review['collected_count']}/{stamp_review['total']} 枚数字印章。"
    return {
        "api_version": API_VERSION,
        "session_id": session_id,
        "exhibit_id": exhibit_filter,
        "zone": zone,
        "category": category,
        "era": era_text,
        "anchor_type": anchor_type,
        "anchor_id": anchor_id_filter,
        "tag": tag,
        "q": q_raw,
        "generated_at": _now_iso(),
        "note_count": len(notes),
        "tags": tags,
        "anchors": anchors,
        "by_anchor_id": dict(sorted(by_anchor_id.items(), key=lambda kv: (-kv[1], kv[0]))),
        "by_zone": dict(sorted(by_zone.items(), key=lambda kv: int(kv[0]) if kv[0].isdigit() else 999)),
        "by_category": dict(sorted(by_category.items(), key=lambda kv: (-kv[1], kv[0]))),
        "by_era": dict(sorted(by_era.items(), key=lambda kv: (-kv[1], kv[0]))),
        "by_tag": dict(sorted(by_tag.items(), key=lambda kv: (-kv[1], kv[0]))),
        "exhibits": exhibits,
        "latest": list(reversed(notes[-10:])),
        "stamps": stamp_review,
        "summary": summary,
    }


@router.get("/notes/{note_id}", summary="按 id 读取单条本地便签")
def get_note(note_id: str) -> dict:
    _require_enabled()
    store = _load()
    for sid, session in store["sessions"].items():
        if not isinstance(session, dict):
            continue
        for item in session.get("notes", []):
            if isinstance(item, dict) and item.get("id") == note_id:
                return {"api_version": API_VERSION, "enabled": True, "session_id": sid, "item": item}
    _error(404, "AI_NOTE_NOT_FOUND", f"便签不存在：{note_id}")


@router.delete("/notes/{note_id}", summary="删除指定本地便签")
def delete_note(note_id: str) -> dict:
    _require_enabled()
    if not re.fullmatch(r"note_[A-Za-z0-9]{1,32}", note_id):
        _error(404, "AI_NOTE_NOT_FOUND", "便签不存在。")
    with _LOCK:
        store = _load()
        sessions = store["sessions"]
        for sid, session in sessions.items():
            if not isinstance(session, dict):
                continue
            notes = session.get("notes")
            if not isinstance(notes, list):
                continue
            for index, item in enumerate(notes):
                if isinstance(item, dict) and item.get("id") == note_id:
                    notes.pop(index)
                    session["updated_at"] = _now_iso()
                    _save(store)
                    return {"api_version": API_VERSION, "deleted": True, "id": note_id, "session_id": sid}
    _error(404, "AI_NOTE_NOT_FOUND", "便签不存在。")