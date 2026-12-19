"""F-3 运行时 AI：本地只读统计（便签 / 反馈 / 印章 / 用量），不创建或修改任何数据文件。"""

from __future__ import annotations

import json
from datetime import datetime, timezone

from fastapi import APIRouter

from . import ai, notes, stamps

API_VERSION = "ai-stats-1"
router = APIRouter(prefix="/ai", tags=["runtime-ai"])


def _now_iso() -> str:
    return datetime.now(timezone.utc).replace(microsecond=0).isoformat()


def _notes_stats() -> dict:
    path = notes._file_path()
    result = {
        "present": path.is_file(),
        "valid": True,
        "sessions": 0,
        "total": 0,
        "by_tag": {},
        "by_exhibit": {},
        "by_anchor": {"session": 0, "exhibit": 0, "position": 0},
        "by_anchor_id": {},
        "by_zone": {},
        "by_category": {},
        "by_era": {},
        "latest_at": None,
    }
    if not path.is_file():
        return result
    try:
        raw = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        result["valid"] = False
        return result
    sessions = raw.get("sessions") if isinstance(raw, dict) else None
    if not isinstance(sessions, dict):
        result["valid"] = False
        return result
    by_tag: dict[str, int] = {}
    by_exhibit: dict[str, int] = {}
    by_anchor = {"session": 0, "exhibit": 0, "position": 0}
    by_anchor_id: dict[str, int] = {}
    by_zone: dict[str, int] = {}
    by_category: dict[str, int] = {}
    by_era: dict[str, int] = {}
    try:
        zones = stamps._zone_by_id()
    except Exception:
        zones = {}
    try:
        catalog = stamps._catalog()
        categories = {item["exhibit_id"]: item["category"] for item in catalog}
        eras = {item["exhibit_id"]: item["era"] for item in catalog}
    except Exception:
        categories = {}
        eras = {}
    total = 0
    latest: str | None = None
    for session in sessions.values():
        if not isinstance(session, dict):
            continue
        items = session.get("notes")
        if not isinstance(items, list):
            continue
        for item in items:
            if not isinstance(item, dict):
                continue
            total += 1
            tag = str(item.get("tag") or "note")
            by_tag[tag] = by_tag.get(tag, 0) + 1
            anchor = notes._item_anchor_type(item)
            by_anchor[anchor] = by_anchor.get(anchor, 0) + 1
            anchor_id = str(item.get("anchor_id") or "").strip()
            if anchor_id:
                by_anchor_id[anchor_id] = by_anchor_id.get(anchor_id, 0) + 1
            exhibit = item.get("exhibit_id")
            if exhibit:
                key = str(exhibit)
                by_exhibit[key] = by_exhibit.get(key, 0) + 1
                zone = zones.get(key)
                if zone is not None:
                    zone_key = str(zone)
                    by_zone[zone_key] = by_zone.get(zone_key, 0) + 1
                category = categories.get(key)
                if category:
                    by_category[category] = by_category.get(category, 0) + 1
                era = eras.get(key)
                if era:
                    by_era[era] = by_era.get(era, 0) + 1
            created = item.get("created_at")
            if isinstance(created, str) and (latest is None or created > latest):
                latest = created
    result.update(
        {
            "sessions": len(sessions),
            "total": total,
            "by_tag": dict(sorted(by_tag.items())),
            "by_exhibit": dict(sorted(by_exhibit.items(), key=lambda kv: (-kv[1], kv[0]))),
            "by_anchor": by_anchor,
            "by_anchor_id": dict(sorted(by_anchor_id.items(), key=lambda kv: (-kv[1], kv[0]))),
            "by_zone": dict(sorted(by_zone.items(), key=lambda kv: int(kv[0]) if kv[0].isdigit() else 999)),
            "by_category": dict(sorted(by_category.items(), key=lambda kv: (-kv[1], kv[0]))),
            "by_era": dict(sorted(by_era.items(), key=lambda kv: (-kv[1], kv[0]))),
            "latest_at": latest or (max((s.get("updated_at", "") for s in sessions.values() if isinstance(s, dict)), default=None) or None),
        }
    )
    return result


def _feedback_stats() -> dict:
    path = ai._feedback_file()
    result = {
        "present": path.is_file(),
        "enabled": ai._as_bool("NB9_AI_FEEDBACK_ENABLED", False),
        "count": 0,
        "positive": 0,
        "neutral": 0,
        "negative": 0,
        "average_rating": None,
        "latest_at": None,
        "invalid_lines": 0,
    }
    if not path.is_file():
        return result
    count = positive = neutral = negative = invalid = 0
    total_rating = 0
    latest: str | None = None
    try:
        lines = path.read_text(encoding="utf-8").splitlines()
    except OSError:
        return result
    for line in lines:
        line = line.strip()
        if not line:
            continue
        try:
            item = json.loads(line)
        except json.JSONDecodeError:
            invalid += 1
            continue
        if not isinstance(item, dict):
            invalid += 1
            continue
        rating = item.get("rating")
        if not isinstance(rating, int) or isinstance(rating, bool):
            invalid += 1
            continue
        count += 1
        total_rating += rating
        if rating > 0:
            positive += 1
        elif rating < 0:
            negative += 1
        else:
            neutral += 1
        created = item.get("time")
        if isinstance(created, str) and (latest is None or created > latest):
            latest = created
    result.update(
        {
            "count": count,
            "positive": positive,
            "neutral": neutral,
            "negative": negative,
            "average_rating": round(total_rating / count, 4) if count else None,
            "latest_at": latest,
            "invalid_lines": invalid,
        }
    )
    return result


def _stamps_stats() -> dict:
    path = stamps._file_path()
    result = {
        "present": path.is_file(),
        "valid": True,
        "sessions": 0,
        "collected": 0,
        "completed_sessions": 0,
        "unique_exhibits": 0,
        "by_zone": {},
        "by_category": {},
        "by_era": {},
        "latest_at": None,
    }
    if not path.is_file():
        return result
    try:
        raw = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        result["valid"] = False
        return result
    sessions = raw.get("sessions") if isinstance(raw, dict) else None
    if not isinstance(sessions, dict):
        result["valid"] = False
        return result
    collected = 0
    completed = 0
    unique: set[str] = set()
    latest: str | None = None
    catalog_total = 0
    zones: dict[str, int] = {}
    categories: dict[str, str] = {}
    eras: dict[str, str] = {}
    try:
        catalog = stamps._catalog()
        catalog_total = len(catalog)
        zones = stamps._zone_by_id()
        categories = {item["exhibit_id"]: item["category"] for item in catalog}
        eras = {item["exhibit_id"]: item["era"] for item in catalog}
    except Exception:
        catalog_total = 0
    for session in sessions.values():
        if not isinstance(session, dict):
            continue
        raw_stamps = session.get("stamps")
        if not isinstance(raw_stamps, dict):
            continue
        valid_items = {str(k): str(v) for k, v in raw_stamps.items() if isinstance(v, str)}
        count = len(valid_items)
        collected += count
        unique.update(valid_items.keys())
        if catalog_total and count >= catalog_total:
            completed += 1
        for stamp_time in valid_items.values():
            if latest is None or stamp_time > latest:
                latest = stamp_time
    by_zone: dict[str, int] = {}
    by_category: dict[str, int] = {}
    by_era: dict[str, int] = {}
    for exhibit_id in unique:
        zone = zones.get(exhibit_id)
        if zone is not None:
            zone_key = str(zone)
            by_zone[zone_key] = by_zone.get(zone_key, 0) + 1
        category = categories.get(exhibit_id)
        if category:
            by_category[category] = by_category.get(category, 0) + 1
        era = eras.get(exhibit_id)
        if era:
            by_era[era] = by_era.get(era, 0) + 1
    result.update(
        {
            "sessions": len(sessions),
            "collected": collected,
            "completed_sessions": completed,
            "unique_exhibits": len(unique),
            "by_zone": dict(sorted(by_zone.items(), key=lambda kv: int(kv[0]) if kv[0].isdigit() else 999)),
            "by_category": dict(sorted(by_category.items(), key=lambda kv: (-kv[1], kv[0]))),
            "by_era": dict(sorted(by_era.items(), key=lambda kv: (-kv[1], kv[0]))),
            "latest_at": latest,
        }
    )
    return result


def _usage_stats() -> dict:
    settings = ai.AiSettings()
    usage = ai._read_usage()
    spent = float(usage.get("spent_usd", 0.0) or 0.0)
    budget = float(settings.monthly_budget_usd)
    return {
        "present": ai._usage_path().is_file(),
        "month": usage.get("month"),
        "requests": int(usage.get("requests", 0) or 0),
        "spent_usd": round(spent, 8),
        "budget_usd": budget,
        "remaining_usd": round(max(0.0, budget - spent), 8),
    }


@router.get("/stats", summary="本地只读统计（便签/印章/反馈/用量，汇总不含原文或会话 id）")
def ai_stats() -> dict:
    """只读聚合本机数据；文件缺失或损坏时安全返回空/valid=false，不写文件、不调用云端。"""
    return {
        "api_version": API_VERSION,
        "generated_at": _now_iso(),
        "features": {
            "ai_enabled": ai.AiSettings().enabled,
            "notes_enabled": notes._enabled(),
            "stamps_enabled": stamps._enabled(),
            "feedback_enabled": ai._as_bool("NB9_AI_FEEDBACK_ENABLED", False),
        },
        "notes": _notes_stats(),
        "stamps": _stamps_stats(),
        "feedback": _feedback_stats(),
        "usage": _usage_stats(),
    }