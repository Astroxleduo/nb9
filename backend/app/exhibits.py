"""展品清单与资源下载接口（PRD F5 / F6 / F7，契约见 docs/API.md 第 2 节）。

布展方只改 `backend/content/exhibits.json`，再把模型/封面丢进 `assets/models/`，
客户端按清单加载，不必重新打包。清单带整数版本号，客户端用 `If-None-Match`
校验，没变化时服务端只回 304。
"""

from __future__ import annotations

import hashlib
import json
import mimetypes
import threading
from datetime import datetime, timezone
from pathlib import Path
from typing import Annotated, Literal
from urllib.parse import quote

from fastapi import APIRouter, HTTPException, Query, Request, Response, status
from fastapi.responses import FileResponse, JSONResponse
from pydantic import BaseModel, ConfigDict, Field, ValidationError, field_validator, model_validator

from . import knowledge
from .config import (
    ACTIVE_STATE_FILE, ASSET_ROOT, AUDIO_DIR, AUDIO_SCRIPTS_FILE, BATCHES_FILE, CONTENT_FILE,
    EXTENDED_INDEX_FILE, PRESETS_FILE, SCREENS_FILE,
)

router = APIRouter(tags=["exhibits"])

# 只对外提供这些类型，避免把 .blend / .env 等文件暴露出去
# .json 仅用于拆解 meta（<id>_explode_meta.json）：PICO/Android 需经 /assets/<id>/ 下载
ALLOWED_SUFFIXES = {".glb", ".gltf", ".bin", ".png", ".jpg", ".jpeg", ".webp", ".ktx2", ".mp4", ".json"}
# 资源按“文件名不变、内容不变”使用，可长时间缓存
ASSET_CACHE_CONTROL = "public, max-age=31536000, immutable"
MANIFEST_CACHE_CONTROL = "no-cache"


# ---------------------------------------------------------------- 数据模型
class Transform(BaseModel):
    """展品在展厅中的摆位（Unity 世界坐标，单位米，欧拉角单位为度）。"""

    position: list[float] = Field(default_factory=lambda: [0.0, 0.0, 0.0])
    rotation: list[float] = Field(default_factory=lambda: [0.0, 0.0, 0.0])
    scale: float = 1.0

    @field_validator("position", "rotation")
    @classmethod
    def exactly_three(cls, value: list[float]) -> list[float]:
        if len(value) != 3:
            raise ValueError("必须是 [x, y, z] 三个数")
        return value


class ExhibitContent(BaseModel):
    id: str
    name: str
    summary: str
    description: str = ""
    era: str = ""
    category: str = ""
    model: str
    cover: str
    parts: int | None = None
    triangles: int | None = None
    license: str = ""
    transform: Transform = Field(default_factory=Transform)
    tags: list[str] = Field(default_factory=list)

    @field_validator("id")
    @classmethod
    def slug_only(cls, value: str) -> str:
        value = value.strip()
        if not value or "/" in value or "\\" in value:
            raise ValueError("展品 id 不能为空，也不能包含斜杠")
        return value

    @field_validator("model", "cover")
    @classmethod
    def relative_path(cls, value: str) -> str:
        value = value.strip().replace("\\", "/").lstrip("/")
        if not value:
            raise ValueError("资源路径不能为空")
        return value

    @field_validator("summary")
    @classmethod
    def summary_length(cls, value: str) -> str:
        value = value.strip()
        if not value:
            raise ValueError("summary 不能为空（客户端信息面板要用）")
        if len(value) > 100:
            raise ValueError("summary 不超过 100 字，长文案放 description")
        return value


class PanelContent(BaseModel):
    id: str
    title: str
    body: str = ""
    position: list[float] = Field(default_factory=lambda: [0.0, 1.6, 0.0])
    rotation: list[float] = Field(default_factory=lambda: [0.0, 0.0, 0.0])
    width: float = 1.8
    height: float = 1.2
    exhibit_id: str | None = None

    @field_validator("position", "rotation")
    @classmethod
    def exactly_three(cls, value: list[float]) -> list[float]:
        if len(value) != 3:
            raise ValueError("必须是 [x, y, z] 三个数")
        return value


class Exhibition(BaseModel):
    id: str = ""
    title: str = ""
    subtitle: str = ""
    notice: str = ""


class Manifest(BaseModel):
    schema_version: int = 1
    version: int
    updated_at: str = ""
    exhibition: Exhibition = Field(default_factory=Exhibition)
    exhibits: list[ExhibitContent] = Field(default_factory=list)
    panels: list[PanelContent] = Field(default_factory=list)

    @field_validator("version")
    @classmethod
    def version_positive(cls, value: int) -> int:
        if value < 1:
            raise ValueError("version 从 1 开始，每次增删改展品都要 +1")
        return value

    @model_validator(mode="after")
    def ids_unique(self) -> "Manifest":
        for label, items in (("展品", self.exhibits), ("展板", self.panels)):
            seen: set[str] = set()
            for item in items:
                if item.id in seen:
                    raise ValueError(f"{label} id 重复：{item.id}")
                seen.add(item.id)
        return self


class PresetItem(BaseModel):
    """换展预设：一组要展出的展品 id；exhibit_ids 为 null 表示清单内全部展品。

    extended_ids 为 null 表示特别展/扩展区保持全部活跃资产；非 null 时只展示其中列出的扩展资产。
    keep_main=true 时切换预设不改变当前主展厅展品集合（仅切换特别展/扩展区）。
    """

    id: str
    title: str
    description: str = ""
    exhibit_ids: list[str] | None = None
    extended_ids: list[str] | None = None
    keep_main: bool = False


class PresetFile(BaseModel):
    schema_version: int = 1
    presets: list[PresetItem] = Field(default_factory=list)


class BatchEntrance(BaseModel):
    """批次排序参考入口（Unity 世界坐标 x/z，仅作说明与校验参考）。"""

    x: float = -0.65
    z: float = -55.0


class BatchItem(BaseModel):
    """一个加载批次/分区：id、zone/load_group（1..N）与展品 id 列表。"""

    id: str
    zone: int = Field(ge=1)
    load_group: int = Field(ge=1)
    name: str = ""
    exhibit_ids: list[str] = Field(default_factory=list)

    @field_validator("id")
    @classmethod
    def id_not_empty(cls, value: str) -> str:
        value = value.strip()
        if not value:
            raise ValueError("批次 id 不能为空")
        return value


class BatchFile(BaseModel):
    """backend/content/exhibit_batches.json：独立批次配置，不修改清单 version。"""

    schema_version: int = 1
    description: str = ""
    batch_size: int = Field(default=7, ge=1, le=19)
    entrance: BatchEntrance = Field(default_factory=BatchEntrance)
    batches: list[BatchItem] = Field(default_factory=list)


class ScreenItem(BaseModel):
    """电子屏配置条目（GET /screens 用；只读，不直接绑定场景对象）。"""

    id: str
    name: str
    zone: str = ""
    role: Literal["main", "process", "background", "niche", "ambient", "sync"] = "process"
    mode: Literal["video", "live_sync"] = "video"
    media: str | None = None
    poster: str | None = None
    exhibit_id: str | None = None
    muted: bool = True
    subtitle: bool = True
    autoplay: bool = False
    allow_live_sync: bool = False
    note: str = ""

    @field_validator("id", "name")
    @classmethod
    def screen_text_not_empty(cls, value: str) -> str:
        value = value.strip()
        if not value:
            raise ValueError("电子屏 id/name 不能为空")
        return value


class ScreenFile(BaseModel):
    """backend/content/screens.json：电子屏只读配置（少而精，推荐 5–8 块）。"""

    schema_version: int = 1
    description: str = ""
    max_concurrent_videos: int = Field(default=1, ge=1, le=2)
    default_muted: bool = True
    default_subtitle: bool = True
    screens: list[ScreenItem] = Field(default_factory=list)

    @model_validator(mode="after")
    def screens_valid(self) -> "ScreenFile":
        if not self.screens:
            raise ValueError("screens 不能为空")
        if len(self.screens) > 8:
            raise ValueError("电子屏数量不能超过 8 块（少而精，避免屏幕墙）")
        seen: set[str] = set()
        live_sync = 0
        for item in self.screens:
            if item.id in seen:
                raise ValueError(f"电子屏 id 重复：{item.id}")
            seen.add(item.id)
            if item.mode == "live_sync":
                live_sync += 1
                if not item.allow_live_sync:
                    raise ValueError(f"电子屏 {item.id} 为 live_sync 时 allow_live_sync 必须为 true")
            if item.autoplay and item.muted is False:
                raise ValueError(f"电子屏 {item.id} 不允许自动播放带声音视频")
        if live_sync > 1:
            raise ValueError("最多只允许 1 块实时同步屏（live_sync）")
        return self

class SwitchExhibitionRequest(BaseModel):
    """POST /exhibitions/switch 请求体：preset 与 exhibit_ids 二选一（都传时以 exhibit_ids 为准）。"""

    preset: str | None = None
    exhibit_ids: list[str] | None = None


class ExtendedItem(BaseModel):
    """扩展/特别展资产（assets/models/extended_index.json 里的单件）。"""

    model_config = ConfigDict(extra="allow")

    id: str
    name: str
    glb: str
    cover: str | None = None
    category: str = ""
    tris: int | None = None
    bytes: int | None = None
    license: str = ""
    source: str = ""
    source_url: str | None = None
    period: str | None = None
    attribution: str | None = None
    notes: str | None = None
    suggested_use: str = ""
    recommendation: str | None = None
    readme: str | None = None

    @field_validator("id")
    @classmethod
    def slug_only(cls, value: str) -> str:
        value = value.strip()
        if not value or "/" in value or "\\" in value:
            raise ValueError("扩展资产 id 不能为空，也不能包含斜杠")
        return value

    @field_validator("glb")
    @classmethod
    def glb_required(cls, value: str) -> str:
        value = value.strip().replace("\\", "/")
        if not value:
            raise ValueError("扩展资产 glb 路径不能为空")
        return value


class ExtendedGroup(BaseModel):
    """扩展资产分组（早期机械 / 开放许可特别展等）。"""

    id: str
    title: str
    items: list[ExtendedItem] = Field(default_factory=list)

    @field_validator("id")
    @classmethod
    def id_not_empty(cls, value: str) -> str:
        value = value.strip()
        if not value:
            raise ValueError("分组 id 不能为空")
        return value


class ExtendedIndex(BaseModel):
    """assets/models/extended_index.json：扩展资产索引（与主清单 exhibits.json 相互独立）。"""

    schema_version: int = 1
    generated: str = ""
    note: str = ""
    groups: list[ExtendedGroup] = Field(default_factory=list)
    archived: list[dict] = Field(default_factory=list)

    @model_validator(mode="after")
    def ids_unique(self) -> "ExtendedIndex":
        if not self.groups:
            raise ValueError("groups 不能为空")
        seen: set[str] = set()
        for group in self.groups:
            if not group.items:
                raise ValueError(f"分组 {group.id} 的 items 不能为空")
            for item in group.items:
                if item.id in seen:
                    raise ValueError(f"扩展资产 id 重复：{item.id}")
                seen.add(item.id)
        for entry in self.archived:
            if isinstance(entry, dict):
                aid = str(entry.get("id") or "").strip()
                if aid:
                    if aid in seen:
                        raise ValueError(f"归档条目 id 与已登记扩展资产重复：{aid}")
                    seen.add(aid)
        return self


# ---------------------------------------------------------------- 清单加载
_lock = threading.Lock()
_manifest_cache: tuple[float, Manifest] | None = None
_digest_cache: dict[tuple[str, int, int], str] = {}


def _manifest_error(code: str, message: str, status_code: int = 500) -> HTTPException:
    return HTTPException(status_code=status_code, detail={"code": code, "message": message})


def _asset_error(message: str) -> HTTPException:
    return HTTPException(status.HTTP_404_NOT_FOUND, detail={"code": "ASSET_NOT_FOUND", "message": message})


def _resolve(rel: str, field: str = "资源") -> Path:
    """把清单里的相对路径解析成绝对路径，并挡住目录穿越与不安全的类型。"""
    root = ASSET_ROOT.resolve()
    candidate = (root / rel).resolve()
    if candidate != root and root not in candidate.parents:
        raise _asset_error(f"{field} 超出了资源目录范围：{rel}")
    if candidate.suffix.lower() not in ALLOWED_SUFFIXES:
        raise _asset_error(f"{field} 的类型不允许下载：{rel}")
    if not candidate.is_file():
        raise _asset_error(f"{field} 指向的文件不存在：{rel}")
    return candidate


def load_manifest() -> Manifest:
    """读取并校验清单；文件修改时间变化时自动重载，改清单不用重启服务。"""
    global _manifest_cache

    if not CONTENT_FILE.is_file():
        raise _manifest_error("MANIFEST_MISSING", f"展品清单不存在：{CONTENT_FILE.name}", 503)

    mtime = CONTENT_FILE.stat().st_mtime
    with _lock:
        if _manifest_cache is not None and _manifest_cache[0] == mtime:
            return _manifest_cache[1]

        try:
            raw = json.loads(CONTENT_FILE.read_text(encoding="utf-8"))
        except json.JSONDecodeError as exc:
            raise _manifest_error("MANIFEST_INVALID", f"清单不是合法 JSON：第 {exc.lineno} 行 {exc.msg}")

        try:
            manifest = Manifest.model_validate(raw)
        except ValidationError as exc:
            first = exc.errors()[0]
            where = ".".join(str(part) for part in first.get("loc", ())) or "根字段"
            raise _manifest_error(
                "MANIFEST_INVALID", f"清单字段不合规：{where} —— {str(first.get('msg', '')).replace('Value error, ', '')}"
            )

        # 资源缺失在加载清单时就报出来，避免客户端启动后才发现拼错路径
        for exhibit in manifest.exhibits:
            try:
                _resolve(exhibit.model, f"展品 {exhibit.id} 的 model")
                _resolve(exhibit.cover, f"展品 {exhibit.id} 的 cover")
            except HTTPException as exc:
                raise _manifest_error("MANIFEST_INVALID", exc.detail.get("message", "清单里的资源路径不可用"))

        _manifest_cache = (mtime, manifest)
        return manifest


# ---------------------------------------------------------------- 换展状态与预设
_state_lock = threading.Lock()


def _default_state() -> dict:
    return {
        "preset": "all",
        "title": "全部展品",
        "exhibit_ids": None,
        "extended_ids": None,
        "keep_main": False,
        "revision": 0,
        "updated_at": "",
    }


def load_active_state() -> dict:
    """读取当前展览状态（后台切换展览的模型后持久化在 ACTIVE_STATE_FILE）。

    文件不存在时视为 all / revision 0（与旧行为一致）；文件很小，每次读盘保证切换后立即生效。
    """
    state = _default_state()
    try:
        if ACTIVE_STATE_FILE.is_file():
            raw = json.loads(ACTIVE_STATE_FILE.read_text(encoding="utf-8"))
            if isinstance(raw, dict):
                for key in ("preset", "title", "exhibit_ids", "extended_ids", "keep_main", "revision", "updated_at"):
                    if key in raw:
                        state[key] = raw[key]
    except (OSError, json.JSONDecodeError):
        # 状态文件损坏时回退到“全部展品”，不影响展品清单与资源下载
        return _default_state()

    ids = state.get("exhibit_ids")
    if ids is not None and (not isinstance(ids, list) or not all(isinstance(i, str) for i in ids)):
        state["exhibit_ids"] = None
    ext_ids = state.get("extended_ids")
    if ext_ids is not None and (not isinstance(ext_ids, list) or not all(isinstance(i, str) for i in ext_ids)):
        state["extended_ids"] = None
    state["keep_main"] = bool(state.get("keep_main"))
    try:
        state["revision"] = max(0, int(state.get("revision") or 0))
    except (TypeError, ValueError):
        state["revision"] = 0
    state["preset"] = str(state.get("preset") or "all")
    state["title"] = str(state.get("title") or "")
    state["updated_at"] = str(state.get("updated_at") or "")
    return state


def load_presets() -> list[PresetItem]:
    """读取换展预设文件；缺文件时退回只有 all 的默认预设。"""
    fallback = [PresetItem(id="all", title="全部展品", description="清单内全部展品", exhibit_ids=None)]
    if not PRESETS_FILE.is_file():
        return fallback
    try:
        raw = json.loads(PRESETS_FILE.read_text(encoding="utf-8"))
        data = PresetFile.model_validate(raw)
    except json.JSONDecodeError as exc:
        raise _manifest_error("PRESETS_INVALID", f"换展预设不是合法 JSON：第 {exc.lineno} 行 {exc.msg}")
    except ValidationError as exc:
        raise _manifest_error("PRESETS_INVALID", f"换展预设字段不合规：{exc.errors()[0].get('msg', '')}")
    return data.presets if data.presets else fallback


def load_batches() -> BatchFile:
    """读取批次/分区配置文件；缺文件 503 BATCHES_MISSING，非法 JSON/字段 500 BATCHES_INVALID。"""
    if not BATCHES_FILE.is_file():
        raise _manifest_error("BATCHES_MISSING", f"批次配置文件不存在：{BATCHES_FILE.name}", 503)
    try:
        raw = json.loads(BATCHES_FILE.read_text(encoding="utf-8"))
        config = BatchFile.model_validate(raw)
    except json.JSONDecodeError as exc:
        raise _manifest_error("BATCHES_INVALID", f"批次配置不是合法 JSON：第 {exc.lineno} 行 {exc.msg}")
    except ValidationError as exc:
        first = exc.errors()[0]
        where = ".".join(str(part) for part in first.get("loc", ())) or "根字段"
        raise _manifest_error(
            "BATCHES_INVALID", f"批次配置字段不合规：{where} —— {str(first.get('msg', '')).replace('Value error, ', '')}"
        )
    return config


def load_screens() -> ScreenFile:
    """读取电子屏只读配置；缺文件 503 SCREENS_MISSING，非法 JSON/字段 500 SCREENS_INVALID。"""
    if not SCREENS_FILE.is_file():
        raise _manifest_error("SCREENS_MISSING", f"电子屏配置文件不存在：{SCREENS_FILE.name}", 503)
    try:
        raw = json.loads(SCREENS_FILE.read_text(encoding="utf-8"))
        config = ScreenFile.model_validate(raw)
    except json.JSONDecodeError as exc:
        raise _manifest_error("SCREENS_INVALID", f"电子屏配置不是合法 JSON：第 {exc.lineno} 行 {exc.msg}")
    except ValidationError as exc:
        first = exc.errors()[0]
        where = ".".join(str(part) for part in first.get("loc", ())) or "根字段"
        raise _manifest_error(
            "SCREENS_INVALID", f"电子屏配置字段不合规：{where} —— {str(first.get('msg', '')).replace('Value error, ', '')}"
        )
    return config

def _validated_batches(manifest: Manifest) -> BatchFile:
    """校验批次配置与当前展品清单一致（id 唯一、展品存在、无重复/遗漏、不超 batch_size）。"""
    config = load_batches()
    if not config.batches:
        raise _manifest_error("BATCHES_INVALID", "批次配置的 batches 不能为空")
    known = {item.id for item in manifest.exhibits}
    seen_batch_ids: set[str] = set()
    seen_zones: set[int] = set()
    seen_exhibit_ids: set[str] = set()
    for batch in config.batches:
        if batch.id in seen_batch_ids:
            raise _manifest_error("BATCHES_INVALID", f"批次 id 重复：{batch.id}")
        seen_batch_ids.add(batch.id)
        if batch.zone in seen_zones:
            raise _manifest_error("BATCHES_INVALID", f"批次分区 zone 重复：{batch.zone}")
        seen_zones.add(batch.zone)
        if not batch.exhibit_ids:
            raise _manifest_error("BATCHES_INVALID", f"批次 {batch.id} 的 exhibit_ids 不能为空")
        if len(batch.exhibit_ids) > config.batch_size:
            raise _manifest_error(
                "BATCHES_INVALID",
                f"批次 {batch.id} 超过 batch_size={config.batch_size}（共 {len(batch.exhibit_ids)} 件）",
            )
        unknown = [i for i in batch.exhibit_ids if i not in known]
        if unknown:
            raise _manifest_error("BATCHES_INVALID", f"批次 {batch.id} 引用了不存在的展品：{'、'.join(unknown)}")
        dup_in_batch = len(batch.exhibit_ids) != len(set(batch.exhibit_ids))
        if dup_in_batch:
            raise _manifest_error("BATCHES_INVALID", f"批次 {batch.id} 内有重复展品 id")
        repeated = sorted(seen_exhibit_ids & set(batch.exhibit_ids))
        if repeated:
            raise _manifest_error("BATCHES_INVALID", f"展品被重复分到多个批次：{'、'.join(repeated)}")
        seen_exhibit_ids.update(batch.exhibit_ids)
    missing = [item.id for item in manifest.exhibits if item.id not in seen_exhibit_ids]
    if missing:
        raise _manifest_error("BATCHES_INVALID", f"批次配置未覆盖以下展品：{'、'.join(missing)}")
    return config


def _active_batch_payloads(manifest: Manifest, active: list[ExhibitContent], config: BatchFile, zone: int | None = None) -> list[dict]:
    """按当前激活展品过滤批次；空批次不返回；zone 过滤在合法分区内生效。"""
    active_set = {item.id for item in active}
    known_zones = {batch.zone for batch in config.batches}
    if zone is not None and zone not in known_zones:
        raise HTTPException(
            422,
            detail={"code": "VALIDATION_ERROR", "message": f"未知分区 zone={zone}；可选：{'、'.join(str(z) for z in sorted(known_zones))}"},
        )
    payloads: list[dict] = []
    for batch in config.batches:
        if zone is not None and batch.zone != zone:
            continue
        ids = [i for i in batch.exhibit_ids if i in active_set]
        if not ids:
            continue
        payloads.append(
            {
                "id": batch.id,
                "zone": batch.zone,
                "load_group": batch.load_group,
                "name": batch.name or batch.id,
                "exhibit_ids": ids,
                "count": len(ids),
                "total_count": len(batch.exhibit_ids),
            }
        )
    return payloads


def _batches_response(manifest: Manifest, state: dict, active: list[ExhibitContent], version: int, zone: int | None = None) -> dict:
    config = _validated_batches(manifest)
    payloads = _active_batch_payloads(manifest, active, config, zone)
    return {
        "version": version,
        "preset": state["preset"],
        "title": state["title"],
        "revision": state["revision"],
        "batch_size": config.batch_size,
        "zone": zone,
        "batch_count": len(payloads),
        "configured_batch_count": len(config.batches),
        "active_exhibit_count": len(active),
        "exhibit_count": sum(item["count"] for item in payloads),
        "total_exhibit_count": len(manifest.exhibits),
        "batches": payloads,
    }


def _extended_active_ids() -> set[str]:
    """当前活跃（未归档）扩展/特别展资产 id 集合；索引不可用时回退为空集。"""
    try:
        index, _ = load_extended_index()
    except HTTPException:
        return set()
    return {item.id for group in index.groups for item in group.items}


def _active_exhibit_list(manifest: Manifest, state: dict) -> list[ExhibitContent]:
    """按当前状态过滤展品；exhibit_ids 为 None 时返回全部，顺序与清单一致。"""
    ids = state.get("exhibit_ids")
    if ids is None:
        return list(manifest.exhibits)
    wanted = set(ids)
    return [item for item in manifest.exhibits if item.id in wanted]


def _effective_version(manifest: Manifest, state: dict) -> int:
    """对客户端暴露的版本号 = 清单 version + 换展修订号（切换一次 +1，ETag 随之变化）。"""
    return manifest.version + int(state.get("revision") or 0)


def _snapshot() -> tuple[Manifest, dict, list[ExhibitContent], int]:
    manifest = load_manifest()
    state = load_active_state()
    active = _active_exhibit_list(manifest, state)
    return manifest, state, active, _effective_version(manifest, state)


def _resolve_preset(preset_id: str, manifest: Manifest) -> tuple[str, str, list[str] | None, list[str] | None, bool]:
    """把预设 id 解析成 (id, title, exhibit_ids, extended_ids, keep_main)；不存在抛 404 PRESET_NOT_FOUND。"""
    presets = load_presets()
    known = {item.id for item in manifest.exhibits}
    ext_known = _extended_active_ids()
    for item in presets:
        if item.id == preset_id:
            ids = item.exhibit_ids
            if ids is not None:
                missing = [i for i in ids if i not in known]
                if missing:
                    raise _manifest_error("PRESETS_INVALID", f"预设 {preset_id} 引用了不存在的展品：{'、'.join(missing)}")
                ids = [i for i in ids if i in known]
            ext_ids = item.extended_ids
            if ext_ids is not None:
                missing_ext = [i for i in ext_ids if i not in ext_known]
                if missing_ext:
                    raise _manifest_error(
                        "PRESETS_INVALID",
                        f"预设 {preset_id} 引用了不存在或已归档的扩展资产：{'、'.join(missing_ext)}",
                    )
                ext_ids = [i for i in ext_ids if i in ext_known]
                if not ext_ids:
                    raise _manifest_error("PRESETS_INVALID", f"预设 {preset_id} 的 extended_ids 不能为空")
            return (
                item.id,
                item.title,
                (list(ids) if ids is not None else None),
                (list(ext_ids) if ext_ids is not None else None),
                bool(item.keep_main),
            )
    if preset_id == "all":
        return "all", "全部展品", None, None, False
    raise HTTPException(status.HTTP_404_NOT_FOUND, detail={"code": "PRESET_NOT_FOUND", "message": f"换展预设不存在：{preset_id}"})


def _write_state(state: dict) -> None:
    ACTIVE_STATE_FILE.parent.mkdir(parents=True, exist_ok=True)
    tmp = ACTIVE_STATE_FILE.with_suffix(".tmp")
    tmp.write_text(json.dumps(state, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    tmp.replace(ACTIVE_STATE_FILE)


def _digest(path: Path) -> tuple[str, int]:
    """返回文件的 sha256 与字节数（按路径 + 大小 + 修改时间缓存）。"""
    stat = path.stat()
    key = (str(path), stat.st_size, int(stat.st_mtime))
    cached = _digest_cache.get(key)
    if cached is None:
        hasher = hashlib.sha256()
        with path.open("rb") as handle:
            for chunk in iter(lambda: handle.read(1024 * 1024), b""):
                hasher.update(chunk)
        cached = hasher.hexdigest()
        _digest_cache[key] = cached
    return cached, stat.st_size


# ---------------------------------------------------------------- 扩展 / 特别展索引
_extended_cache: tuple[float, int, ExtendedIndex, str] | None = None
_EXT_PREFIX = "assets/models/"


def _ext_rel(raw: str, field: str) -> str:
    """把索引里的 `assets/models/...` 路径转换成相对 ASSET_ROOT 的路径。"""
    path = str(raw or "").strip().replace("\\", "/").lstrip("/")
    if not path.startswith(_EXT_PREFIX):
        raise _manifest_error("EXTENDED_INVALID", f"{field} 必须以 {_EXT_PREFIX} 开头：{raw}")
    rel = path[len(_EXT_PREFIX):]
    if not rel or ".." in rel.split("/"):
        raise _manifest_error("EXTENDED_INVALID", f"{field} 路径不安全：{raw}")
    return rel


def load_extended_index() -> tuple[ExtendedIndex, str]:
    """读取并校验扩展/特别展资产索引；文件修改后自动重载。

    错误码：缺文件 503 EXTENDED_MISSING；JSON/字段/id/资源/GLB 魔数非法 500 EXTENDED_INVALID。
    返回 (索引, ETag 值)。
    """
    global _extended_cache

    if not EXTENDED_INDEX_FILE.is_file():
        raise _manifest_error("EXTENDED_MISSING", f"扩展资产索引不存在：{EXTENDED_INDEX_FILE.name}", 503)

    stat = EXTENDED_INDEX_FILE.stat()
    with _lock:
        cached = _extended_cache
        if cached is not None and cached[0] == stat.st_mtime and cached[1] == stat.st_size:
            return cached[2], cached[3]

        raw_bytes = EXTENDED_INDEX_FILE.read_bytes()
        try:
            raw = json.loads(raw_bytes.decode("utf-8-sig"))
        except (UnicodeDecodeError, json.JSONDecodeError) as exc:
            raise _manifest_error("EXTENDED_INVALID", f"扩展资产索引不是合法 JSON：{exc}")

        try:
            index = ExtendedIndex.model_validate(raw)
        except ValidationError as exc:
            first = exc.errors()[0]
            where = ".".join(str(part) for part in first.get("loc", ())) or "根字段"
            raise _manifest_error(
                "EXTENDED_INVALID",
                f"扩展资产索引字段不合规：{where} —— {str(first.get('msg', '')).replace('Value error, ', '')}",
            )

        # 资源存在性与 GLB 魔数：索引里的每一件都必须可加载，避免网页/特别展上线后才发现断链
        for group in index.groups:
            for item in group.items:
                rel = _ext_rel(item.glb, f"扩展资产 {item.id} 的 glb")
                try:
                    target = _resolve(rel, f"扩展资产 {item.id} 的 glb")
                except HTTPException as exc:
                    raise _manifest_error("EXTENDED_INVALID", exc.detail.get("message", f"{item.id} 的 glb 不可用"))
                try:
                    with target.open("rb") as handle:
                        magic = handle.read(4)
                except OSError as exc:
                    raise _manifest_error("EXTENDED_INVALID", f"扩展资产 {item.id} 的 glb 无法读取：{exc}")
                if magic != b"glTF":
                    raise _manifest_error("EXTENDED_INVALID", f"扩展资产 {item.id} 的 glb 不是合法的二进制 glTF（魔数不是 glTF）")
                if item.cover:
                    cover_rel = _ext_rel(item.cover, f"扩展资产 {item.id} 的 cover")
                    try:
                        _resolve(cover_rel, f"扩展资产 {item.id} 的 cover")
                    except HTTPException as exc:
                        raise _manifest_error("EXTENDED_INVALID", exc.detail.get("message", f"{item.id} 的 cover 不可用"))

        digest = hashlib.sha256(raw_bytes).hexdigest()[:16]
        etag = f'"ext-{digest}"'
        _extended_cache = (stat.st_mtime, stat.st_size, index, etag)
        return index, etag


def _extended_payload(index: ExtendedIndex) -> dict:
    """序列化 GET /exhibits/extended 响应（单件同时给出原路径、相对路径与 /assets URL）。"""
    groups: list[dict] = []
    total_tris = 0
    total_bytes = 0
    for group in index.groups:
        items: list[dict] = []
        for item in group.items:
            rel = _ext_rel(item.glb, f"扩展资产 {item.id} 的 glb")
            cover_rel = _ext_rel(item.cover, f"扩展资产 {item.id} 的 cover") if item.cover else None
            entry = item.model_dump()
            entry["group"] = group.id
            entry["model"] = rel
            entry["model_url"] = _asset_url(rel)
            entry["cover_rel"] = cover_rel
            entry["cover_url"] = _asset_url(cover_rel) if cover_rel else None
            total_tris += int(item.tris or 0)
            total_bytes += int(item.bytes or 0)
            items.append(entry)
        groups.append({"id": group.id, "title": group.title, "count": len(items), "items": items})
    archived: list[dict] = []
    for raw in index.archived:
        if not isinstance(raw, dict):
            continue
        entry = dict(raw)
        if entry.get("glb"):
            rel = _ext_rel(entry["glb"], f"归档资产 {entry.get('id', '?')} 的 glb")
            cover_rel = _ext_rel(entry["cover"], f"归档资产 {entry.get('id', '?')} 的 cover") if entry.get("cover") else None
            entry["model"] = rel
            entry["model_url"] = _asset_url(rel)
            entry["cover"] = cover_rel
            entry["cover_url"] = _asset_url(cover_rel) if cover_rel else None
            entry["triangles"] = entry.get("tris")
            entry["model_bytes"] = entry.get("bytes")
            entry["archived"] = True
        archived.append(entry)
    return {
        "version": index.schema_version,
        "generated": index.generated,
        "note": index.note,
        "group_count": len(groups),
        "total_items": sum(g["count"] for g in groups),
        "total_tris": total_tris,
        "total_bytes": total_bytes,
        "groups": groups,
        "archived": archived,
    }


# ---------------------------------------------------------------- 序列化
def _asset_url(rel: str) -> str:
    """按契约返回相对路径（不写死 host），客户端与 baseUrl 拼接。"""
    return f"/assets/{quote(rel)}"


def _exhibit_summary(exhibit: ExhibitContent) -> dict:
    """清单里的精简条目，字段与 docs/API.md 2.1 对齐。"""
    return {
        "id": exhibit.id,
        "name": exhibit.name,
        "description": exhibit.summary,
        "model_url": _asset_url(exhibit.model),
        "cover_url": _asset_url(exhibit.cover),
        "position": exhibit.transform.position,
        "rotation": exhibit.transform.rotation,
        "scale": exhibit.transform.scale,
        # 附加字段（可选，客户端可忽略）：PRD F3 需要「年代 / 类型」
        "era": exhibit.era,
        "category": exhibit.category,
    }


def _exhibit_detail(exhibit: ExhibitContent) -> dict:
    digest, size = _digest(_resolve(exhibit.model, f"展品 {exhibit.id} 的 model"))
    payload = _exhibit_summary(exhibit)
    payload.update(
        {
            "detail": exhibit.description,
            "tags": exhibit.tags,
            "parts": exhibit.parts,
            "triangles": exhibit.triangles,
            "license": exhibit.license,
            "model_bytes": size,
            "model_sha256": digest,
        }
    )
    return payload


def _not_modified(request: Request, etag: str) -> bool:
    """判断客户端的 If-None-Match 是否命中，兼容 `W/` 前缀与多值写法。"""
    raw = request.headers.get("if-none-match", "")
    candidates = {item.strip().removeprefix("W/").strip() for item in raw.split(",")}
    return etag in candidates or "*" in candidates


# ---------------------------------------------------------------- 路由
@router.get("/exhibits/version", summary="清单版本号（轻量轮询用）")
def exhibits_version() -> dict:
    """只返回版本号与条目数，客户端可先查它再决定是否拉全量清单。

    `version` = 清单 version + 换展修订号；`exhibit_count` 为当前展出的件数。
    """
    manifest, state, active, version = _snapshot()
    return {
        "version": version,
        "manifest_version": manifest.version,
        "revision": state["revision"],
        "updated_at": state["updated_at"] or manifest.updated_at,
        "exhibit_count": len(active),
        "total_exhibit_count": len(manifest.exhibits),
        "panel_count": len(manifest.panels),
        "preset": state["preset"],
    }


@router.get("/exhibits", summary="展品清单（客户端启动时拉取）")
def list_exhibits(request: Request):
    """按 docs/API.md 2.1 返回 `{version, exhibits[]}`，只包含当前展出的展品。

    清单带 `ETag`（值等于 version）。客户端把上次的版本号放进
    `If-None-Match` 再请求，未变更时直接回 304。
    后台切换展览（POST /exhibitions/switch）后 version 与 ETag 变化，客户端重进即生效。
    """
    manifest, state, active, version = _snapshot()
    etag = f'"{version}"'
    headers = {"ETag": etag, "Cache-Control": MANIFEST_CACHE_CONTROL}
    if _not_modified(request, etag):
        return Response(status_code=status.HTTP_304_NOT_MODIFIED, headers=headers)
    payload = {
        "version": version,
        "exhibits": [_exhibit_summary(item) for item in active],
    }
    return JSONResponse(content=payload, headers=headers)


@router.get("/exhibits/batches", summary="展品批次/分区（按需加载用，可按 zone 过滤）")
def list_exhibit_batches(zone: int | None = Query(default=None, description="可选分区号（1..N，对应批次配置 zone）")):
    """返回当前激活展品按批次/分区的划分，供 Unity 分批加载（T20）。

    - `version` = 清单 version + 换展 revision，随 `/exhibitions/switch` 递增；
    - 换展后只保留含当前激活展品的批次，批次内 `exhibit_ids` 同步过滤（空批次省略）；
    - `zone` 为合法分区时只返回该分区；未知分区返回 422 VALIDATION_ERROR；
    - 配置缺失 503 BATCHES_MISSING，配置非法 500 BATCHES_INVALID。
    """
    manifest, state, active, version = _snapshot()
    return _batches_response(manifest, state, active, version, zone)


@router.get("/exhibits/batches/{zone}", summary="按分区号读取单批展品加载清单")
def get_exhibit_batch(zone: int) -> dict:
    manifest, state, active, version = _snapshot()
    return _batches_response(manifest, state, active, version, zone)


@router.get("/exhibits/extended", summary="扩展/特别展资产索引（独立于主清单，不参与换展与分批）")
def list_extended_exhibits(request: Request):
    """返回 `assets/models/extended_index.json` 的分组资产清单。

    - 独立只读数据源，**不会并入** `/exhibits` 主清单，也不参与换展预设与分批加载；
    - 响应含 ETag（索引文件哈希），支持 `If-None-Match` → 304；
    - 索引缺失 503 `EXTENDED_MISSING`，JSON/字段/id/glb 存在性/GLB 魔数非法 500 `EXTENDED_INVALID`。
    """
    index, etag = load_extended_index()
    headers = {"ETag": etag, "Cache-Control": MANIFEST_CACHE_CONTROL}
    if _not_modified(request, etag):
        return Response(status_code=status.HTTP_304_NOT_MODIFIED, headers=headers)
    return JSONResponse(content=_extended_payload(index), headers=headers)


@router.get("/exhibits/{exhibit_id}", summary="单件展品详情（长文案与资源校验信息）")
def get_exhibit(exhibit_id: str) -> dict:
    manifest, state, active, _ = _snapshot()
    for exhibit in active:
        if exhibit.id == exhibit_id:
            return _exhibit_detail(exhibit)
    if any(item.id == exhibit_id for item in manifest.exhibits):
        raise HTTPException(
            status.HTTP_404_NOT_FOUND,
            detail={"code": "EXHIBIT_NOT_FOUND", "message": f"展品当前未展出：{exhibit_id}"},
        )
    raise HTTPException(
        status.HTTP_404_NOT_FOUND,
        detail={"code": "EXHIBIT_NOT_FOUND", "message": f"展品不存在：{exhibit_id}"},
    )


@router.get("/panels", summary="展板文案清单（PRD F7）")
def list_panels(
    q: Annotated[str | None, Query(min_length=1, max_length=50, description="可选：关键词，忽略大小写匹配标题、正文或关联展品别名")] = None,
    exhibit_id: Annotated[str | None, Query(min_length=1, max_length=80, description="可选：按关联展品 id 过滤")] = None,
    era: Annotated[str | None, Query(min_length=1, max_length=20, description="可选：按关联展品年代过滤，支持“唐代/宋代”等口语匹配")] = None,
    zone: Annotated[int | None, Query(ge=1, le=99, description="可选：按关联展品分区过滤（1..99）")] = None,
) -> dict:
    manifest, state, _, version = _snapshot()
    q_raw = q.strip() if q is not None else None
    if q is not None and not q_raw:
        raise HTTPException(422, detail={"code": "VALIDATION_ERROR", "message": "q 不能为空"})
    if q_raw is not None:
        if zone is None:
            zone = knowledge._zone_hint(q_raw)
        q_text = knowledge._strip_zone_hint(q_raw).lower()
    else:
        q_text = None
    exhibit_filter = exhibit_id.strip() if exhibit_id is not None else None
    if exhibit_id is not None and not exhibit_filter:
        raise HTTPException(422, detail={"code": "VALIDATION_ERROR", "message": "exhibit_id 不能为空"})
    era_text = era.strip() if era is not None else None
    if era is not None and not era_text:
        raise HTTPException(422, detail={"code": "VALIDATION_ERROR", "message": "era 不能为空"})
    era_map = {item.id: item.era for item in manifest.exhibits}
    era_needle = era_text.casefold() if era_text is not None else None
    zone_map = {eid: batch.zone for batch in _validated_batches(manifest).batches for eid in batch.exhibit_ids} if zone is not None else {}
    items = []
    for item in manifest.panels:
        if zone is not None and zone_map.get(item.exhibit_id or "") != zone:
            continue
        if q_text is not None:
            aliases = " ".join(knowledge._ALIASES.get(item.exhibit_id or "", ()))
            if q_text not in f"{item.id}\n{item.exhibit_id or ''}\n{item.title}\n{item.body}\n{aliases}".lower():
                continue
        if exhibit_filter is not None and item.exhibit_id != exhibit_filter:
            continue
        if era_needle is not None and not knowledge._field_matches(era_needle, str(era_map.get(item.exhibit_id or "") or "").casefold(), "era"):
            continue
        items.append(item)
    return {
        "version": version,
        "q": q_raw,
        "exhibit_id": exhibit_filter,
        "era": era_text,
        "zone": zone,
        "panel_count": len(items),
        "panels": [item.model_dump() for item in items],
    }



@router.get("/panels/{panel_id}", summary="按 id 读取单块展板只读文案")
def get_panel(panel_id: str) -> dict:
    manifest, state, _, version = _snapshot()
    for item in manifest.panels:
        if item.id == panel_id:
            return {"version": version, "panel": item.model_dump()}
    raise _manifest_error("PANEL_NOT_FOUND", f"展板不存在：{panel_id}", 404)


@router.get("/screens", summary="电子屏只读配置（少而精：预渲染视频/公共同步屏约占位）")
def list_screens(
    zone: Annotated[str | None, Query(min_length=1, max_length=40, description="可选：按区域过滤，忽略大小写子串匹配")] = None,
    role: Annotated[Literal["main", "process", "background", "niche", "ambient", "sync"] | None, Query(description="可选：按屏幕角色过滤")] = None,
    mode: Annotated[Literal["video", "live_sync"] | None, Query(description="可选：按播放模式过滤")] = None,
    has_media: Annotated[bool | None, Query(description="可选：true 仅返回已配置 media 的条目，false 仅返回占位条目")] = None,
    q: Annotated[str | None, Query(min_length=1, max_length=40, description="可选：关键词，忽略大小写匹配 id/name/note")] = None,
) -> dict:
    config = load_screens()
    zone_q = zone.strip().lower() if zone is not None else None
    q_text = q.strip().lower() if q is not None else None
    if q is not None and not q_text:
        raise HTTPException(422, detail={"code": "VALIDATION_ERROR", "message": "q 不能为空"})
    if zone is not None and not zone_q:
        raise HTTPException(
            422,
            detail={"code": "VALIDATION_ERROR", "message": "zone 不能为空"},
        )
    items = []
    for item in config.screens:
        if zone_q is not None and zone_q not in item.zone.lower():
            continue
        if role is not None and item.role != role:
            continue
        if mode is not None and item.mode != mode:
            continue
        if has_media is not None and bool(item.media) != has_media:
            continue
        if q_text is not None and q_text not in f"{item.id}\n{item.name}\n{item.zone}\n{item.note}".lower():
            continue
        items.append(item)
    return {
        "schema_version": config.schema_version,
        "description": config.description,
        "zone": zone_q,
        "role": role,
        "mode": mode,
        "has_media": has_media,
        "q": q_text,
        "screen_count": len(items),
        "max_concurrent_videos": config.max_concurrent_videos,
        "default_muted": config.default_muted,
        "default_subtitle": config.default_subtitle,
        "screens": [item.model_dump() for item in items],
    }

@router.get("/screens/{screen_id}", summary="按 id 读取单块电子屏只读配置")
def get_screen(screen_id: str) -> dict:
    config = load_screens()
    for item in config.screens:
        if item.id == screen_id:
            return {"schema_version": config.schema_version, "screen": item.model_dump()}
    raise _manifest_error("SCREEN_NOT_FOUND", f"电子屏不存在：{screen_id}", 404)

@router.get("/exhibitions/presets", summary="换展预设与当前展出状态")
def list_exhibition_presets(
    q: Annotated[str | None, Query(min_length=1, max_length=40, description="可选：关键词，忽略大小写匹配预设 id/title/description 与显式展品 id/名称/别名")] = None,
    era: Annotated[str | None, Query(min_length=1, max_length=20, description="可选：按预设显式列出的展品年代过滤，支持“唐代/宋代”等口语匹配")] = None,
    zone: Annotated[int | None, Query(ge=1, le=99, description="可选：按预设显式展品所在分区过滤（1..99）")] = None,
) -> dict:
    """返回可选的换展预设，以及当前正在展出的展品 id 列表；可选 q/era/zone 仅过滤 presets，不影响 current。"""
    q_raw = q.strip() if q is not None else None
    if q is not None and not q_raw:
        raise HTTPException(422, detail={"code": "VALIDATION_ERROR", "message": "q 不能为空"})
    if q_raw is not None:
        if zone is None:
            zone = knowledge._zone_hint(q_raw)
        q_text = knowledge._strip_zone_hint(q_raw).lower()
    else:
        q_text = None
    era_text = era.strip() if era is not None else None
    if era is not None and not era_text:
        raise HTTPException(422, detail={"code": "VALIDATION_ERROR", "message": "era 不能为空"})
    manifest, state, active, version = _snapshot()
    known = {item.id for item in manifest.exhibits}
    ext_known = _extended_active_ids()
    exhibit_search: dict[str, str] = {}
    for item in manifest.exhibits:
        aliases = " ".join(knowledge._ALIASES.get(item.id, ()))
        exhibit_search[item.id] = f"{item.id}\n{item.name}\n{aliases}".lower()
    era_needle = era_text.casefold() if era_text is not None else None
    era_ids = {item.id for item in manifest.exhibits if knowledge._field_matches(era_needle, item.era.casefold(), "era")} if era_needle else set()
    zone_ids = {eid for batch in _validated_batches(manifest).batches for eid in batch.exhibit_ids if batch.zone == zone} if zone is not None else set()
    state_ext_ids = state.get("extended_ids")
    items = []
    for preset in load_presets():
        ids = None if preset.exhibit_ids is None else [i for i in preset.exhibit_ids if i in known]
        ext_ids = None if preset.extended_ids is None else [i for i in preset.extended_ids if i in ext_known]
        items.append(
            {
                "id": preset.id,
                "title": preset.title,
                "description": preset.description,
                "exhibit_ids": ids,
                "extended_ids": ext_ids,
                "extended_count": len(ext_known) if ext_ids is None else len(ext_ids),
                "extended_filter_active": ext_ids is not None,
                "keep_main": bool(preset.keep_main),
                "count": len(known) if ids is None else len(ids),
            }
        )
    if q_text is not None:
        def _preset_matches(item: dict) -> bool:
            text = f"{item['id']}\n{item['title']}\n{item['description']}"
            if item["exhibit_ids"]:
                text += "\n" + "\n".join(exhibit_search.get(eid, "") for eid in item["exhibit_ids"])
            return q_text in text.lower()
        items = [item for item in items if _preset_matches(item)]
    if era_needle is not None:
        items = [item for item in items if item["exhibit_ids"] is not None and any(eid in era_ids for eid in item["exhibit_ids"])]
    if zone is not None:
        items = [item for item in items if item["exhibit_ids"] is not None and any(eid in zone_ids for eid in item["exhibit_ids"])]
    return {
        "version": version,
        "q": q_text,
        "era": era_text,
        "zone": zone,
        "preset_count": len(items),
        "current": {
            "preset": state["preset"],
            "title": state["title"],
            "revision": state["revision"],
            "exhibit_ids": [item.id for item in active],
            "count": len(active),
            "extended_ids": state_ext_ids,
            "extended_filter_active": state_ext_ids is not None,
            "extended_count": len(ext_known) if state_ext_ids is None else len(state_ext_ids),
            "keep_main": bool(state.get("keep_main")),
        },
        "presets": items,
    }


@router.get("/exhibitions/presets/{preset_id}", summary="按 id 读取单个换展预设")
def get_exhibition_preset(preset_id: str) -> dict:
    manifest, state, active, version = _snapshot()
    known = {item.id for item in manifest.exhibits}
    ext_known = _extended_active_ids()
    for preset in load_presets():
        if preset.id == preset_id:
            ids = None if preset.exhibit_ids is None else [i for i in preset.exhibit_ids if i in known]
            ext_ids = None if preset.extended_ids is None else [i for i in preset.extended_ids if i in ext_known]
            return {
                "version": version,
                "preset": {
                    "id": preset.id,
                    "title": preset.title,
                    "description": preset.description,
                    "exhibit_ids": ids,
                    "extended_ids": ext_ids,
                    "extended_count": len(ext_known) if ext_ids is None else len(ext_ids),
                    "extended_filter_active": ext_ids is not None,
                    "keep_main": bool(preset.keep_main),
                    "count": len(known) if ids is None else len(ids),
                },
            }
    raise HTTPException(status_code=404, detail={"code": "PRESET_NOT_FOUND", "message": f"换展预设不存在：{preset_id}"})


@router.post("/exhibitions/switch", summary="切换当前展出的展品（换展）")
def switch_exhibition(payload: SwitchExhibitionRequest) -> dict:
    """后台切换展览的模型：按预设 id（preset）或自定义展品 id 列表（exhibit_ids）切换。

    - 切换后写入 ACTIVE_STATE_FILE，revision + 1 → /exhibits 的 version 与 ETag 随之递增；
    - 客户端无需重装，重新拉清单即可只按新的展出集合实例化（换展）；
    - 传 preset=all 恢复全部展品；preset 不存在返回 404 PRESET_NOT_FOUND，
      自定义 exhibit_ids 里有未知 id 返回 404 EXHIBIT_NOT_FOUND，空列表返回 422。
    """
    manifest = load_manifest()
    order = {item.id: index for index, item in enumerate(manifest.exhibits)}
    ext_known = _extended_active_ids()

    preset_id = (payload.preset or "").strip() or None
    custom_ids = payload.exhibit_ids
    if custom_ids is None and preset_id is None:
        raise HTTPException(
            422,
            detail={"code": "VALIDATION_ERROR", "message": "请提供 preset 或非空的 exhibit_ids"},
        )

    keep_main = False
    ext_ids: list[str] | None = None
    if custom_ids is not None:
        if len(custom_ids) == 0:
            raise HTTPException(
                422,
                detail={"code": "VALIDATION_ERROR", "message": "exhibit_ids 不能为空；恢复全部展品请用 preset=all"},
            )
        missing = [i for i in custom_ids if i not in order]
        if missing:
            raise HTTPException(
                status.HTTP_404_NOT_FOUND,
                detail={"code": "EXHIBIT_NOT_FOUND", "message": "以下展品不在清单里：" + "、".join(missing)},
            )
        resolved: list[str] | None = sorted(set(custom_ids), key=lambda i: order[i])
        preset_name = preset_id or "custom"
        title = f"自定义（{len(resolved)} 件）"
    else:
        preset_name, title, ids, ext_ids, keep_main = _resolve_preset(preset_id, manifest)
        resolved = None if ids is None else sorted(set(ids), key=lambda i: order[i])

    # 先校验批次配置，避免配置错误时已经写入新的换展状态
    config = _validated_batches(manifest)
    with _state_lock:
        previous = load_active_state()
        if keep_main:
            # 特别展主题预设只切换扩展区，主展厅保持当前展出集合不变
            prev_ids = previous.get("exhibit_ids")
            resolved = None if prev_ids is None else list(prev_ids)
        revision = int(previous.get("revision") or 0) + 1
        new_state = {
            "preset": preset_name,
            "title": title,
            "exhibit_ids": resolved,
            "extended_ids": (list(ext_ids) if ext_ids is not None else None),
            "keep_main": keep_main,
            "revision": revision,
            "updated_at": datetime.now(timezone.utc).astimezone().isoformat(timespec="seconds"),
        }
        _write_state(new_state)

    active = _active_exhibit_list(manifest, new_state)
    batch_payloads = _active_batch_payloads(manifest, active, config)
    return {
        "version": manifest.version + revision,
        "preset": preset_name,
        "title": title,
        "revision": revision,
        "exhibit_ids": [item.id for item in active],
        "count": len(active),
        "extended_ids": new_state["extended_ids"],
        "extended_filter_active": new_state["extended_ids"] is not None,
        "extended_count": len(ext_known) if new_state["extended_ids"] is None else len(new_state["extended_ids"]),
        "keep_main": keep_main,
        "batch_count": len(batch_payloads),
        "batches": batch_payloads,
    }


def _resolve_audio(file_name: str) -> Path:
    """解析 docs/audio 下的音频/索引文件，只允许单层文件名与 .mp3/.json。"""
    if not file_name or "/" in file_name or "\\" in file_name or file_name in {".", ".."} or ".." in Path(file_name).parts:
        raise _asset_error("音频路径不合法：" + str(file_name))
    root = AUDIO_DIR.resolve()
    candidate = (root / file_name).resolve()
    if candidate.parent != root:
        raise _asset_error("音频超出了目录范围：" + file_name)
    if candidate.suffix.lower() not in {".mp3", ".json"}:
        raise _asset_error("音频资源类型不允许下载：" + file_name)
    if not candidate.is_file():
        raise _asset_error("音频资源不存在：" + file_name)
    return candidate


def _serve_static_file(target: Path, request: Request, cache_control: str) -> FileResponse:
    stat = target.stat()
    etag = f'"{stat.st_size}-{int(stat.st_mtime)}"'
    headers = {"ETag": etag, "Cache-Control": cache_control}
    if _not_modified(request, etag):
        return Response(status_code=status.HTTP_304_NOT_MODIFIED, headers=headers)
    suffix = target.suffix.lower()
    media_type = "audio/mpeg" if suffix == ".mp3" else ("application/json" if suffix == ".json" else (mimetypes.guess_type(target.name)[0] or "application/octet-stream"))
    return FileResponse(target, media_type=media_type, headers=headers, stat_result=stat)


def _audio_zone_map() -> dict[str, int]:
    try:
        config = load_batches()
    except HTTPException:
        return {}
    return {eid: batch.zone for batch in config.batches for eid in batch.exhibit_ids}


def _audio_era_map() -> dict[str, str]:
    try:
        manifest = load_manifest()
    except HTTPException:
        return {}
    return {item.id: item.era for item in manifest.exhibits}


@router.get("/audio/guides", summary="语音导览只读清单（口播稿 + 离线音频可用性，可按 zone 过滤）")
def list_audio_guides(
    zone: Annotated[int | None, Query(ge=1, le=99, description="可选分区号（1..99，对应批次配置 zone）")] = None,
    available: Annotated[bool | None, Query(description="可选：true 仅返回有音频条目，false 仅返回缺音频条目")] = None,
    q: Annotated[str | None, Query(min_length=1, max_length=40, description="可选：关键词，忽略大小写匹配 id/name/口播稿正文")] = None,
    era: Annotated[str | None, Query(min_length=1, max_length=20, description="可选：年代过滤，支持“唐代/宋代”等口语匹配")] = None,
) -> dict:
    """汇总 docs/audio-scripts.json 与 docs/audio/voice_index.json，返回导览清单与音频可得性。"""
    zone_map = _audio_zone_map()
    era_map = _audio_era_map()
    q_raw = q.strip() if q is not None else None
    if q is not None and not q_raw:
        raise HTTPException(422, detail={"code": "VALIDATION_ERROR", "message": "q 不能为空"})
    if q_raw is not None:
        if zone is None:
            zone = knowledge._zone_hint(q_raw)
        q_text = knowledge._strip_zone_hint(q_raw).lower()
    else:
        q_text = None
    era_text = era.strip() if era is not None else None
    if era is not None and not era_text:
        raise HTTPException(422, detail={"code": "VALIDATION_ERROR", "message": "era 不能为空"})
    texts: dict[str, str] = {}
    if not AUDIO_SCRIPTS_FILE.is_file():
        raise _manifest_error("AUDIO_SCRIPTS_MISSING", f"口播稿文件不存在：{AUDIO_SCRIPTS_FILE.name}", 503)
    try:
        scripts = json.loads(AUDIO_SCRIPTS_FILE.read_text(encoding="utf-8"))
    except json.JSONDecodeError as exc:
        raise _manifest_error("AUDIO_SCRIPTS_INVALID", f"口播稿不是合法 JSON：第 {exc.lineno} 行 {exc.msg}")
    raw_items = scripts.get("items") if isinstance(scripts, dict) else None
    if not isinstance(raw_items, list) or not raw_items:
        raise _manifest_error("AUDIO_SCRIPTS_INVALID", "口播稿的 items 不能为空")
    voice_info: dict[str, dict] = {}
    voice_meta: dict = {}
    index_path = AUDIO_DIR / "voice_index.json"
    if index_path.is_file():
        try:
            voice = json.loads(index_path.read_text(encoding="utf-8"))
        except json.JSONDecodeError as exc:
            raise _manifest_error("AUDIO_GUIDES_INVALID", f"音频索引不是合法 JSON：第 {exc.lineno} 行 {exc.msg}")
        if isinstance(voice, dict):
            voice_meta = voice
            for entry in voice.get("items", []):
                if isinstance(entry, dict) and entry.get("id") and entry.get("file"):
                    voice_info[str(entry["id"])] = entry
    seen: set[str] = set()
    items: list[dict] = []
    for raw in raw_items:
        if not isinstance(raw, dict) or not raw.get("id") or not raw.get("name") or not raw.get("text"):
            raise _manifest_error("AUDIO_SCRIPTS_INVALID", "口播稿条目必须包含 id、name、text")
        guide_id = str(raw["id"])
        if guide_id in seen:
            raise _manifest_error("AUDIO_SCRIPTS_INVALID", f"口播稿 id 重复：{guide_id}")
        seen.add(guide_id)
        audio = voice_info.get(guide_id)
        audio_file = str(audio["file"]) if audio else ""
        audio_path = AUDIO_DIR / audio_file if audio_file else None
        has_audio = bool(audio_file) and "/" not in audio_file and "\\" not in audio_file and audio_path.is_file()
        script_duration = raw.get("duration_sec")
        audio_duration = audio.get("duration_sec") if audio else None
        text = str(raw["text"])
        texts[guide_id] = text
        items.append(
            {
                "id": guide_id,
                "name": str(raw["name"]),
                "zone": zone_map.get(guide_id),
                "era": era_map.get(guide_id) or "",
                "has_audio": has_audio,
                "audio_url": f"/assets/docs/audio/{audio_file}" if has_audio else None,
                "audio_bytes": audio.get("bytes") if has_audio and audio else None,
                "audio_duration_sec": audio_duration if has_audio else None,
                "duration_sec": audio_duration if has_audio and audio_duration is not None else script_duration,
                "inferred": bool(raw.get("inferred")),
                "script_chars": len(text),
                "script_duration_sec": script_duration,
                "text_preview": text[:48],
            }
        )
    if zone is not None:
        items = [item for item in items if item["zone"] == zone]
    available_filter = available
    if available_filter is not None:
        items = [item for item in items if item["has_audio"] is available_filter]
    if q_text is not None:
        def _guide_haystack(item: dict) -> str:
            aliases = " ".join(knowledge._ALIASES.get(item["id"], ()))
            return f"{item['id']}\n{item['name']}\n{texts.get(item['id'], '')}\n{aliases}".lower()
        items = [item for item in items if q_text in _guide_haystack(item)]
    if era_text is not None:
        era_needle = era_text.casefold()
        items = [item for item in items if knowledge._field_matches(era_needle, str(era_map.get(item["id"]) or "").casefold(), "era")]
    available_items = [item for item in items if item["has_audio"]]
    return {
        "version": scripts.get("version", 1),
        "scope": scripts.get("scope", ""),
        "voice": voice_meta.get("voice", ""),
        "format": voice_meta.get("format", "mp3"),
        "zone": zone,
        "available": available_filter,
        "q": q_raw,
        "era": era_text,
        "count": len(items),
        "available_count": len(available_items),
        "missing_ids": [item["id"] for item in items if not item["has_audio"]],
        "total_audio_bytes": sum(int(item["audio_bytes"] or 0) for item in available_items),
        "total_duration_sec": round(sum(float(item["duration_sec"] or 0) for item in items), 2),
        "script_url": "/assets/audio-scripts.json",
        "voice_index_url": "/assets/docs/audio/voice_index.json",
        "items": items,
    }

@router.get("/audio/guides/{guide_id}", summary="按展品 id 读取单条语音导览")
def get_audio_guide(guide_id: str) -> dict:
    data = list_audio_guides()
    for item in data["items"]:
        if item["id"] == guide_id:
            return {"version": data["version"], "scope": data["scope"], "voice": data["voice"], "format": data["format"], "guide": item}
    raise _manifest_error("AUDIO_GUIDE_NOT_FOUND", f"语音导览不存在：{guide_id}", 404)

@router.api_route(
    "/assets/docs/audio/{file_name}",
    methods=["GET", "HEAD"],
    summary="下载语音导览音频与索引（支持 HEAD / Range）",
)
def download_audio_asset(file_name: str, request: Request):
    """E-4：Unity 经后端按需加载 docs/audio/<id>.mp3 与 voice_index.json（不复制进 assets/models）。"""
    target = _resolve_audio(file_name)
    cache_control = MANIFEST_CACHE_CONTROL if target.suffix.lower() == ".json" else ASSET_CACHE_CONTROL
    return _serve_static_file(target, request, cache_control)


@router.api_route(
    "/assets/audio-scripts.json",
    methods=["GET", "HEAD"],
    summary="获取语音导览口播稿（同步字幕用）",
)
def download_audio_scripts(request: Request):
    """E-4：返回 docs/audio-scripts.json，供 Unity 按标点分句显示字幕。"""
    target = AUDIO_SCRIPTS_FILE.resolve()
    if not target.is_file():
        raise _asset_error("口播稿文件不存在：" + target.name)
    return _serve_static_file(target, request, MANIFEST_CACHE_CONTROL)


@router.api_route(
    "/assets/{file_path:path}",
    methods=["GET", "HEAD"],
    summary="下载展品模型与封面（支持 HEAD）",
)
def download_asset(file_path: str, request: Request):
    """按清单里的相对路径下载资源，支持 `HEAD`、`If-None-Match` 与 `Range` 断点续传。"""
    target = _resolve(file_path)
    stat = target.stat()
    etag = f'"{stat.st_size}-{int(stat.st_mtime)}"'
    headers = {"ETag": etag, "Cache-Control": ASSET_CACHE_CONTROL}
    if _not_modified(request, etag):
        return Response(status_code=status.HTTP_304_NOT_MODIFIED, headers=headers)

    media_type = mimetypes.guess_type(target.name)[0] or "application/octet-stream"
    if target.suffix.lower() in {".glb", ".gltf"}:
        media_type = "model/gltf-binary" if target.suffix.lower() == ".glb" else "model/gltf+json"
    return FileResponse(target, media_type=media_type, headers=headers, stat_result=stat)