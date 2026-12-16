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
from pathlib import Path
from urllib.parse import quote

from fastapi import APIRouter, HTTPException, Request, Response, status
from fastapi.responses import FileResponse, JSONResponse
from pydantic import BaseModel, Field, ValidationError, field_validator, model_validator

from .config import ASSET_ROOT, CONTENT_FILE

router = APIRouter(tags=["exhibits"])

# 只对外提供这些类型，避免把 .blend / .env 等文件暴露出去
ALLOWED_SUFFIXES = {".glb", ".gltf", ".bin", ".png", ".jpg", ".jpeg", ".webp", ".ktx2"}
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
    """只返回版本号与条目数，客户端可先查它再决定是否拉全量清单。"""
    manifest = load_manifest()
    return {
        "version": manifest.version,
        "updated_at": manifest.updated_at,
        "exhibit_count": len(manifest.exhibits),
        "panel_count": len(manifest.panels),
    }


@router.get("/exhibits", summary="展品清单（客户端启动时拉取）")
def list_exhibits(request: Request):
    """按 docs/API.md 2.1 返回 `{version, exhibits[]}`。

    清单带 `ETag`（值等于 version）。客户端把上次的版本号放进
    `If-None-Match` 再请求，未变更时直接回 304。
    """
    manifest = load_manifest()
    etag = f'"{manifest.version}"'
    headers = {"ETag": etag, "Cache-Control": MANIFEST_CACHE_CONTROL}
    if _not_modified(request, etag):
        return Response(status_code=status.HTTP_304_NOT_MODIFIED, headers=headers)
    payload = {
        "version": manifest.version,
        "exhibits": [_exhibit_summary(item) for item in manifest.exhibits],
    }
    return JSONResponse(content=payload, headers=headers)


@router.get("/exhibits/{exhibit_id}", summary="单件展品详情（长文案与资源校验信息）")
def get_exhibit(exhibit_id: str) -> dict:
    manifest = load_manifest()
    for exhibit in manifest.exhibits:
        if exhibit.id == exhibit_id:
            return _exhibit_detail(exhibit)
    raise HTTPException(
        status.HTTP_404_NOT_FOUND,
        detail={"code": "EXHIBIT_NOT_FOUND", "message": f"展品不存在：{exhibit_id}"},
    )


@router.get("/panels", summary="展板文案清单（PRD F7）")
def list_panels() -> dict:
    manifest = load_manifest()
    return {"version": manifest.version, "panels": [item.model_dump() for item in manifest.panels]}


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