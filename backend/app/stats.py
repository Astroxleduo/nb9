"""F-3 运行时 AI：本地只读统计（便签 / 反馈 / 用量），不创建或修改任何数据文件。"""

from __future__ import annotations

import json
from datetime import datetime, timezone

from fastapi import APIRouter

from . import ai, notes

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
            exhibit = item.get("exhibit_id")
            if exhibit:
                key = str(exhibit)
                by_exhibit[key] = by_exhibit.get(key, 0) + 1
            created = item.get("created_at")
            if isinstance(created, str) and (latest is None or created > latest):
                latest = created
    result.update(
        {
            "sessions": len(sessions),
            "total": total,
            "by_tag": dict(sorted(by_tag.items())),
            "by_exhibit": dict(sorted(by_exhibit.items(), key=lambda kv: (-kv[1], kv[0]))),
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


@router.get("/stats", summary="本地只读统计（便签/反馈/用量，汇总不含原文或会话 id）")
def ai_stats() -> dict:
    """只读聚合本机数据；文件缺失或损坏时安全返回空/valid=false，不写文件、不调用云端。"""
    return {
        "api_version": API_VERSION,
        "generated_at": _now_iso(),
        "features": {
            "ai_enabled": ai.AiSettings().enabled,
            "notes_enabled": notes._enabled(),
            "feedback_enabled": ai._as_bool("NB9_AI_FEEDBACK_ENABLED", False),
        },
        "notes": _notes_stats(),
        "feedback": _feedback_stats(),
        "usage": _usage_stats(),
    }