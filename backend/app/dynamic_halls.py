"""动态展厅配置与后台管理接口（P0）。

在默认五个常设展厅（`exhibition_halls.json`）之外，允许后台自由组合展品、
静态/动态展台与故事文字，生成不同主题的展厅。本模块只管理独立文件
`backend/content/dynamic_halls.json`（可用 `NB9_DYNAMIC_HALLS_FILE` 覆盖），
不修改 `exhibits.json` 的 version，也不修改默认五厅配置。

接口：
- `GET /dynamic-halls`：动态展厅列表（只读）
- `GET /dynamic-halls/{hall_id}`：单个动态展厅
- `POST /dynamic-halls`：新增动态展厅
- `PUT /dynamic-halls/{hall_id}`：整体更新动态展厅
- `DELETE /dynamic-halls/{hall_id}`：删除动态展厅

写接口默认按本地演示/后台管理开放；如设置环境变量
`NB9_DYNAMIC_HALLS_TOKEN`，写请求必须携带请求头 `X-NB9-Admin-Token`。
"""

from __future__ import annotations

import json
import math
import os
import re
import secrets
import threading
from datetime import date, datetime, timezone
from pathlib import Path
from typing import Any, Literal

from fastapi import APIRouter, HTTPException, Request, Response
from pydantic import BaseModel, ConfigDict, Field, field_validator, model_validator

from . import config

router = APIRouter(tags=["dynamic_halls"])

DYNAMIC_HALLS_FILE = config.DYNAMIC_HALLS_FILE
DYNAMIC_HALL_TEMPLATES_FILE = config.DYNAMIC_HALL_TEMPLATES_FILE
_HEX_RE = re.compile(r"^#[0-9A-Fa-f]{6}$")
_ID_RE = re.compile(r"^[a-z][a-z0-9_-]{1,39}$")
_MUSIC_RE = re.compile(r"^[a-z0-9_]{1,40}$")

PEDESTAL_STYLES = ("RoundClassic", "SquareStepped", "WideDrum", "TallSlim", "FeaturedGrand")
PEDESTAL_MODES = ("static", "dynamic")

WALL_CLEARANCE = 0.30
PEDESTAL_CLEARANCE = 0.20
ENTRY_CLEARANCE = 1.40

_lock = threading.RLock()
_cache: dict[str, Any] = {"key": None, "data": None}


def _fail(status_code: int, code: str, message: str) -> None:
    raise HTTPException(status_code=status_code, detail={"code": code, "message": message})


class HallEntry(BaseModel):
    model_config = ConfigDict(extra="forbid")

    x: float = 0.0
    y: float = 0.0
    z: float = 0.0
    yaw: float = 0.0


class HallBounds(BaseModel):
    model_config = ConfigDict(extra="forbid")

    min_x: float
    max_x: float
    min_z: float
    max_z: float

    @model_validator(mode="after")
    def ordered(self) -> "HallBounds":
        if self.min_x >= self.max_x or self.min_z >= self.max_z:
            raise ValueError("bounds 的 min 必须小于 max")
        return self

    def contains(self, x: float, z: float) -> bool:
        return self.min_x <= x <= self.max_x and self.min_z <= z <= self.max_z


class LayoutPosition(BaseModel):
    model_config = ConfigDict(extra="forbid")

    x: float
    z: float


class LayoutItem(BaseModel):
    model_config = ConfigDict(extra="forbid")

    exhibit_id: str = Field(min_length=1, max_length=60)
    position: LayoutPosition
    rotation_y: float = 0.0
    scale: float = Field(default=1.0, ge=0.4, le=2.0)
    pedestal_mode: Literal["static", "dynamic"] | None = None
    pedestal_style: Literal["RoundClassic", "SquareStepped", "WideDrum", "TallSlim", "FeaturedGrand"] = "RoundClassic"
    pedestal_radius: float = Field(default=0.35, ge=0.18, le=1.2)
    pedestal_height: float = Field(default=0.85, ge=0.20, le=1.4)
    featured: bool = False
    story_title: str = Field(default="", max_length=60)
    story: str = Field(default="", max_length=600)
    # 单个展位可覆盖配音：填 audio-scripts 中的导览 id；留空则跟随展品模型默认导览
    voiceover_id: str = Field(default="", max_length=80)


class LayoutItemPatch(BaseModel):
    """PATCH 单个展位：只更新提交的字段；更换模型时未提交的展示字段自动回到新展品默认。"""

    model_config = ConfigDict(extra="forbid")

    exhibit_id: str | None = Field(default=None, min_length=1, max_length=60)
    position: LayoutPosition | None = None
    rotation_y: float | None = None
    scale: float | None = Field(default=None, ge=0.4, le=2.0)
    pedestal_mode: Literal["static", "dynamic"] | None = None
    pedestal_style: Literal["RoundClassic", "SquareStepped", "WideDrum", "TallSlim", "FeaturedGrand"] | None = None
    pedestal_radius: float | None = Field(default=None, ge=0.18, le=1.2)
    pedestal_height: float | None = Field(default=None, ge=0.20, le=1.4)
    featured: bool | None = None
    story_title: str | None = Field(default=None, max_length=60)
    story: str | None = Field(default=None, max_length=600)
    voiceover_id: str | None = Field(default=None, max_length=80)


class DynamicHallConfig(BaseModel):
    model_config = ConfigDict(extra="forbid")

    id: str = Field(min_length=2, max_length=40)
    name: str = Field(min_length=1, max_length=40)
    theme: str = Field(min_length=1, max_length=80)
    era: str = ""
    era_rank: int = Field(default=99, ge=1, le=99)
    color: str = "#C98A4B"
    ambient: str = "#FFFFFF"
    fog: str = "#202020"
    floor_color: str = "#333333"
    story_title: str = Field(default="", max_length=60)
    storyline: str = Field(default="", max_length=600)
    intro: str = Field(default="", max_length=400)
    question: str = Field(default="", max_length=120)
    next_hint: str = Field(default="", max_length=120)
    music: str = ""
    default_pedestal_mode: Literal["static", "dynamic"] = "static"
    tags: list[str] = Field(default_factory=list)
    highlights: list[str] = Field(default_factory=list)
    entry: HallEntry = Field(default_factory=HallEntry)
    bounds: HallBounds
    layout: list[LayoutItem] = Field(min_length=1)

    @field_validator("id")
    @classmethod
    def slug_only(cls, value: str) -> str:
        value = value.strip()
        if not _ID_RE.match(value):
            raise ValueError("展厅 id 须为小写字母开头，仅含小写字母、数字、下划线和连字符（2-40 位）")
        return value

    @field_validator("color", "ambient", "fog", "floor_color")
    @classmethod
    def hex_color(cls, value: str) -> str:
        value = value.strip()
        if not _HEX_RE.match(value):
            raise ValueError("颜色必须是 #RRGGBB")
        return value

    @field_validator("music")
    @classmethod
    def music_track(cls, value: str) -> str:
        value = value.strip()
        if value and not _MUSIC_RE.match(value):
            raise ValueError("music 须为音轨 id（小写字母/数字/下划线，不含扩展名）")
        return value

    @field_validator("tags", "highlights")
    @classmethod
    def clean_list(cls, value: list[str]) -> list[str]:
        out: list[str] = []
        for raw in value:
            text = str(raw).strip()
            if text and text not in out:
                out.append(text)
        return out

    @model_validator(mode="after")
    def validate_layout_geometry(self) -> "DynamicHallConfig":
        if not self.bounds.contains(self.entry.x, self.entry.z):
            raise ValueError(f"展厅 {self.id} 的入口点必须在 bounds 范围内")

        ids: list[str] = []
        for item in self.layout:
            ids.append(item.exhibit_id)
        if len(ids) != len(set(ids)):
            raise ValueError(f"展厅 {self.id} 的 layout 中存在重复展品")
        for hid in self.highlights:
            if hid not in ids:
                raise ValueError(f"展厅 {self.id} 的代表展品不在本厅 layout 中：{hid}")

        b = self.bounds
        for item in self.layout:
            x, z = item.position.x, item.position.z
            r = item.pedestal_radius
            if not b.contains(x, z):
                raise ValueError(f"展厅 {self.id} 的展品 {item.exhibit_id} 摆位超出 bounds")
            if not (
                b.min_x + r + WALL_CLEARANCE <= x <= b.max_x - r - WALL_CLEARANCE
                and b.min_z + r + WALL_CLEARANCE <= z <= b.max_z - r - WALL_CLEARANCE
            ):
                raise ValueError(f"展厅 {self.id} 的展品 {item.exhibit_id} 展台离墙过近或超出边界")
            if math.hypot(x - self.entry.x, z - self.entry.z) < r + ENTRY_CLEARANCE:
                raise ValueError(f"展厅 {self.id} 的展品 {item.exhibit_id} 阻挡入口通道")

        for i in range(len(self.layout)):
            a = self.layout[i]
            for j in range(i + 1, len(self.layout)):
                c = self.layout[j]
                dist = math.hypot(
                    a.position.x - c.position.x,
                    a.position.z - c.position.z,
                )
                need = a.pedestal_radius + c.pedestal_radius + PEDESTAL_CLEARANCE
                if dist < need:
                    raise ValueError(
                        f"展厅 {self.id} 的展品 {a.exhibit_id} 与 {c.exhibit_id} 展台重叠或间距不足"
                    )
        return self


class DynamicHallsContent(BaseModel):
    model_config = ConfigDict(extra="forbid")

    schema_version: int = 1
    version: int = 1
    updated_at: str = ""
    description: str = ""
    max_halls: int = Field(default=8, ge=1, le=32)
    max_exhibits_per_hall: int = Field(default=12, ge=1, le=24)
    halls: list[DynamicHallConfig] = Field(default_factory=list)

    @model_validator(mode="after")
    def validate_content(self) -> "DynamicHallsContent":
        if len(self.halls) > self.max_halls:
            raise ValueError(f"动态展厅数量 {len(self.halls)} 超过上限 {self.max_halls}")
        seen: set[str] = set()
        for hall in self.halls:
            if hall.id in seen:
                raise ValueError(f"动态展厅 id 重复：{hall.id}")
            seen.add(hall.id)
            if len(hall.layout) > self.max_exhibits_per_hall:
                raise ValueError(
                    f"展厅 {hall.id} 展品数量 {len(hall.layout)} 超过单厅上限 {self.max_exhibits_per_hall}"
                )
        return self


class DynamicHallBatchRequest(BaseModel):
    """按主题模板批量新建/覆盖动态展厅；template_ids 为空表示按顺序处理全部模板。"""

    model_config = ConfigDict(extra="forbid")

    template_ids: list[str] = Field(default_factory=list, max_length=12)
    overwrite: bool = False


class DynamicHallDraftRequest(BaseModel):
    """AI 辅助策展草案请求：给定展品组合与可选主题提示，返回不落盘的主题/故事/展线草案。"""

    model_config = ConfigDict(extra="forbid")

    exhibit_ids: list[str] = Field(min_length=1, max_length=12)
    prompt: str = Field(default="", max_length=200)
    name: str = Field(default="", max_length=40)
    palette: str = Field(default="auto", max_length=20)
    use_ai: bool = True


class DynamicHallImportRequest(BaseModel):
    """导入动态展厅配置：兼容导出信封 {content:{...}} 与原始 dynamic_halls.json 内容。"""

    model_config = ConfigDict(extra="allow")

    content: dict[str, Any] | None = None
    halls: list[dict[str, Any]] | None = None
    mode: Literal["merge", "replace"] = "merge"


_TEMPLATE_PALETTES: dict[str, dict[str, str]] = {
    "celadon": {
        "color": "#5C8F8C", "ambient": "#E8F3EE", "fog": "#1F2C2B", "floor_color": "#2A3D3A", "music": "celadon_breeze",
    },
    "gold": {
        "color": "#C98A4B", "ambient": "#FFF1DA", "fog": "#2A2118", "floor_color": "#3A2C1E", "music": "silver_moon",
    },
    "silver": {
        "color": "#9FB4CC", "ambient": "#EDF4FF", "fog": "#1C2430", "floor_color": "#2B3340", "music": "silver_moon",
    },
    "bamboo": {
        "color": "#6C9A62", "ambient": "#EEF7E6", "fog": "#1B261B", "floor_color": "#293728", "music": "bamboo_wind",
    },
    "crimson": {
        "color": "#B6543F", "ambient": "#FFE9DA", "fog": "#2B1814", "floor_color": "#3A201B", "music": "zodiac_echo",
    },
}


def _auto_slots(n: int) -> list[tuple[float, float]]:
    """与后台一键生成一致的网格摆位（x, z），保证入口与边界净距。"""
    if n == 1:
        return [(0.0, 1.8)]
    if n == 2:
        return [(-2.4, 1.0), (2.4, 1.0)]
    if n == 3:
        return [(-2.7, 1.8), (0.0, 0.2), (2.7, 1.8)]
    if n == 4:
        return [(-2.7, -1.6), (2.7, -1.6), (-2.7, 1.8), (2.7, 1.8)]
    slots: list[tuple[float, float]] = []
    for z in (-1.8, 1.0, 3.8):
        for x in (-3.0, -1.0, 1.0, 3.0):
            slots.append((x, z))
    return slots[:n]


def _build_hall_from_template(tpl: dict[str, Any], hall_id: str, manifest: dict[str, Any]) -> DynamicHallConfig:
    ids: list[str] = list(tpl["exhibit_ids"])
    slots = _auto_slots(len(ids))
    pal = _TEMPLATE_PALETTES.get(str(tpl.get("palette") or "gold"), _TEMPLATE_PALETTES["gold"])
    featured_id = str(tpl["featured_id"])
    first_era = ""
    layout: list[dict[str, Any]] = []
    for i, eid in enumerate(ids):
        ex = manifest.get(eid)
        name = getattr(ex, "name", None) or eid
        if not first_era:
            first_era = str(getattr(ex, "era", "") or "")
        story = (str(getattr(ex, "description", "") or getattr(ex, "summary", "") or "")).strip()[:600]
        x, z = slots[i]
        is_feat = eid == featured_id
        style = "FeaturedGrand" if is_feat else ("WideDrum" if i % 3 == 1 else ("SquareStepped" if i % 3 == 2 else "RoundClassic"))
        layout.append(
            {
                "exhibit_id": eid,
                "position": {"x": x, "z": z},
                "rotation_y": 0,
                "scale": 1,
                "pedestal_mode": "static",
                "pedestal_style": style,
                "pedestal_radius": 0.72 if is_feat else 0.45,
                "pedestal_height": 0.95 if is_feat else 0.85,
                "featured": is_feat,
                "story_title": name,
                "story": story,
                "voiceover_id": "",
            }
        )
    raw = {
        "id": hall_id,
        "name": tpl["name"],
        "theme": tpl["theme"],
        "era": first_era,
        "era_rank": 99,
        "color": pal["color"],
        "ambient": pal["ambient"],
        "fog": pal["fog"],
        "floor_color": pal["floor_color"],
        "story_title": tpl.get("story_title") or tpl["name"],
        "storyline": tpl.get("storyline") or "",
        "intro": tpl.get("intro") or "",
        "question": tpl.get("question") or "",
        "next_hint": tpl.get("next_hint") or "",
        "music": tpl.get("music") or pal["music"],
        "default_pedestal_mode": "static",
        "tags": ["主题模板", str(tpl["name"])],
        "highlights": [featured_id],
        "entry": {"x": 0, "y": 0, "z": -5.2, "yaw": 0},
        "bounds": {"min_x": -4.5, "max_x": 4.5, "min_z": -6.0, "max_z": 6.0},
        "layout": layout,
    }
    return DynamicHallConfig.model_validate(raw)


def _clip_text(value: Any, limit: int) -> str:
    return str(value or "").strip()[:limit]


def _clean_draft_theme(raw: str) -> str:
    """从自然语言提示中提炼一个简短主题名称，例如「想做一个关于宁波海洋文化的厅」→「宁波海洋文化」。"""
    text = _clip_text(raw, 200)
    prefixes = ("请帮我", "帮我", "我想做", "我想", "想做一个", "做一个", "做", "请", "生成", "策划", "设计", "一个", "一套", "关于", "主题")
    changed = True
    while changed and text:
        changed = False
        for prefix in prefixes:
            if text.startswith(prefix) and len(text) > len(prefix):
                text = text[len(prefix):].strip()
                changed = True
                break
    for suffix in ("的主题展厅", "主题展厅", "主题厅", "展厅", "的厅"):
        if text.endswith(suffix) and len(text) > len(suffix):
            text = text[: -len(suffix)].strip()
    return text[:40]


def _draft_palette_key(prompt: str, exs: list[Any], requested: str) -> str:
    if requested in _TEMPLATE_PALETTES:
        return requested
    hay = " ".join(
        [prompt]
        + [str(getattr(ex, "category", "") or "") for ex in exs]
        + [str(getattr(ex, "name", "") or "") for ex in exs]
    )
    if any(k in hay for k in ("青瓷", "越窑", "瓷", "瓯窑")):
        return "celadon"
    if any(k in hay for k in ("银", "月白")):
        return "silver"
    if any(k in hay for k in ("竹", "竹刻", "墨")):
        return "bamboo"
    if any(k in hay for k in ("兽首", "生肖", "宫", "皇家", "朱砂", "圆明园")):
        return "crimson"
    if any(k in hay for k in ("青铜", "河姆渡", "史前", "金", "铜")):
        return "gold"
    return "gold"


def _build_local_draft(req: DynamicHallDraftRequest, exs: list[Any]) -> dict[str, Any]:
    """本地确定性策展草案：只用展品清单中的名称/年代/类别/描述，不编造馆藏事实。"""
    ids = [str(getattr(ex, "id", "") or "") for ex in exs]
    n = len(exs)
    prompt_clean = _clean_draft_theme(req.prompt)
    explicit_name = _clip_text(req.name, 40)
    if explicit_name:
        name = explicit_name
    elif prompt_clean:
        name = prompt_clean[:40]
    else:
        eras = list(dict.fromkeys(_clip_text(getattr(ex, "era", ""), 30) for ex in exs if getattr(ex, "era", "")))
        cats = list(dict.fromkeys(_clip_text(getattr(ex, "category", ""), 30) for ex in exs if getattr(ex, "category", "")))
        if len(eras) == 1 and eras[0]:
            name = f"{eras[0]}·器物对话"[:40]
        elif len(cats) == 1 and cats[0]:
            name = f"{cats[0]}里的故事"[:40]
        elif n > 1:
            name = f"{_clip_text(getattr(exs[0], 'name', ids[0]), 16)}与{_clip_text(getattr(exs[1], 'name', ids[1]), 16)}"[:40]
        else:
            name = _clip_text(getattr(exs[0], "name", ids[0]), 24)
    if prompt_clean and prompt_clean != name:
        theme = f"{name} · {prompt_clean}"[:80]
    else:
        theme = f"{name} · 由 {n} 件展品串联的主题展厅"[:80]
    palette_key = _draft_palette_key(req.prompt, exs, req.palette)
    pal = _TEMPLATE_PALETTES[palette_key]
    names = [str(getattr(ex, "name", "") or getattr(ex, "id", "")) for ex in exs]
    names_text = "、".join(names)
    eras = list(dict.fromkeys(_clip_text(getattr(ex, "era", ""), 30) for ex in exs if getattr(ex, "era", "")))
    era_span = "、".join(eras[:3]) if eras else "不同时期"
    storyline = (
        f"沿着「{name}」的主题，本厅把 {names_text} 这 {n} 件展品重新编排在一条参观线上。"
        f"它们来自{era_span}，可以围绕材质、造型与生活经验来相互对照：从第 1 站的「{names[0]}」出发，"
        "依次比较每件器物的形态与用途，想一想它们为什么会在同一个主题下相遇。"
        "（本厅文案为教学示意策展文本，具体馆藏信息以展签与官方说明为准。）"
    )[:600]
    intro = f"欢迎来到「{name}」。本厅从展品库中选取 {n} 件展品，围绕“{prompt_clean or name}”展开一场跨越时空的对话。"[:400]
    question = f"如果让你从这 {n} 件展品里选一件作为「{name}」的封面，你会选哪一件？它最能说明什么？"[:120]
    next_hint = f"带着你的选择继续向前，看看下一件展品如何回应「{name}」。"[:120]
    prompt_lower = req.prompt.lower()
    featured_id = ""
    for ex in exs:
        ex_name = str(getattr(ex, "name", "") or "")
        if ex_name and (ex_name in req.prompt or ex_name.lower() in prompt_lower):
            featured_id = str(getattr(ex, "id", "") or "")
            break
    if not featured_id:
        featured_id = ids[0]

    exhibits: list[dict[str, Any]] = []
    for i, ex in enumerate(exs):
        eid = ids[i]
        ex_name = names[i]
        desc = _clip_text(getattr(ex, "summary", "") or getattr(ex, "description", ""), 440)
        if not desc:
            desc = f"{ex_name}是一件值得近距离观看的展品。"
        prev_name = names[i - 1] if i > 0 else ""
        next_name = names[i + 1] if i + 1 < n else ""
        pos = f"在「{name}」的展线上，它位于第 {i + 1} 站（共 {n} 件）"
        if prev_name and next_name:
            pos += f"，前接「{prev_name}」、后连「{next_name}」"
        elif next_name:
            pos += f"，下一站是「{next_name}」"
        elif prev_name:
            pos += f"，承接「{prev_name}」"
        story = f"{desc} {pos}；观看时可以留意它的材质、造型与使用场景，并与其他展品相互对照。"[:600]
        exhibits.append(
            {
                "exhibit_id": eid,
                "exhibit_name": ex_name,
                "story_title": ex_name[:60],
                "story": story,
            }
        )
    return {
        "name": name,
        "theme": theme,
        "palette": palette_key,
        "color": pal["color"],
        "ambient": pal["ambient"],
        "fog": pal["fog"],
        "floor_color": pal["floor_color"],
        "music": pal["music"],
        "story_title": name[:60],
        "storyline": storyline,
        "intro": intro,
        "question": question,
        "next_hint": next_hint,
        "featured_id": featured_id,
        "tags": ["智能策展", name][:8],
        "exhibit_ids": ids,
        "exhibits": exhibits,
    }


async def _deepseek_draft(req: DynamicHallDraftRequest, exs: list[Any], local: dict[str, Any]) -> tuple[dict[str, Any] | None, str | None]:
    """可选调用 DeepSeek 润色策展草案；任何失败均返回 None 并让上层回退本地草案。"""
    from . import ai as ai_mod

    settings = ai_mod.AiSettings()
    if not settings.enabled:
        return None, "AI 服务未启用，已使用本地智能策展"
    try:
        ai_mod._check_budget(settings)
        ai_mod._check_rate("dynamic_hall_ai_draft")
    except HTTPException as exc:
        detail = exc.detail if isinstance(exc.detail, dict) else {}
        reason = str(detail.get("message") or "AI 预算或限流受限")
        return None, reason + "，已使用本地智能策展"
    catalog = [
        {
            "id": str(getattr(ex, "id", "") or ""),
            "name": str(getattr(ex, "name", "") or ""),
            "era": str(getattr(ex, "era", "") or ""),
            "category": str(getattr(ex, "category", "") or ""),
            "description": _clip_text(getattr(ex, "summary", "") or getattr(ex, "description", ""), 400),
        }
        for ex in exs
    ]
    system_prompt = (
        "你是博物馆策展文案助手。只返回一个严格 JSON 对象，不要 markdown 代码块或额外解释。"
        "全部用简体中文。只能依据提供的展品名称/年代/类别/描述写作，不得编造未给出的馆藏事实、年代、尺寸或出处；"
        "文案定位为教学示意。输出字段：name(≤40字)、theme(≤80字)、story_title(≤60字)、storyline(≤600字)、"
        "intro(≤400字)、question(≤120字)、next_hint(≤120字)、featured_id(必须是给定展品id之一)、"
        "stories(数组，每项 {exhibit_id, story_title≤60字, story≤600字}，必须覆盖给定全部展品且顺序一致)。"
    )
    user_payload = {
        "prompt": req.prompt,
        "suggested_name": req.name or local["name"],
        "exhibits": catalog,
    }
    body: dict[str, Any] = {
        "model": settings.model,
        "messages": [
            {"role": "system", "content": system_prompt},
            {"role": "user", "content": json.dumps(user_payload, ensure_ascii=False)},
        ],
        "max_tokens": 1400,
        "temperature": 0.7,
        "stream": False,
        "thinking": {"type": "disabled"},
    }
    try:
        resp = await ai_mod._post_upstream(settings, "/chat/completions", json=body)
        data = ai_mod._safe_json(resp)
        choices = data.get("choices") if isinstance(data.get("choices"), list) else []
        if not choices or not isinstance(choices[0], dict) or not isinstance(choices[0].get("message"), dict):
            raise ValueError("上游未返回有效内容")
        content = choices[0]["message"].get("content")
        if not isinstance(content, str) or not content.strip():
            raise ValueError("上游返回空内容")
        text = content.strip()
        if text.startswith("```"):
            text = re.sub(r"^```[a-zA-Z]*\s*", "", text)
            text = re.sub(r"\s*```$", "", text)
        start, end = text.find("{"), text.rfind("}")
        if start < 0 or end <= start:
            raise ValueError("上游未返回 JSON")
        parsed = json.loads(text[start : end + 1])
        if not isinstance(parsed, dict):
            raise ValueError("上游 JSON 非对象")
        merged = dict(local)
        for key, limit in (
            ("name", 40), ("theme", 80), ("story_title", 60), ("storyline", 600),
            ("intro", 400), ("question", 120), ("next_hint", 120),
        ):
            value = _clip_text(parsed.get(key), limit)
            if value:
                merged[key] = value
        ids = [str(getattr(ex, "id", "")) for ex in exs]
        featured = _clip_text(parsed.get("featured_id"), 80)
        if featured in ids:
            merged["featured_id"] = featured
        raw_stories = parsed.get("stories")
        if not isinstance(raw_stories, list):
            raw_stories = parsed.get("exhibits")
        if not isinstance(raw_stories, list):
            raise ValueError("上游缺少 stories")
        by_id = {
            str(item.get("exhibit_id") or ""): item
            for item in raw_stories
            if isinstance(item, dict) and item.get("exhibit_id")
        }
        merged_exhibits: list[dict[str, Any]] = []
        for i, eid in enumerate(ids):
            base = dict(local["exhibits"][i])
            item = by_id.get(eid)
            if item:
                title = _clip_text(item.get("story_title"), 60)
                story = _clip_text(item.get("story"), 600)
                if title:
                    base["story_title"] = title
                if story:
                    base["story"] = story
            merged_exhibits.append(base)
        merged["exhibits"] = merged_exhibits
        merged["tags"] = ["AI 策展", merged["name"]][:8]
        usage = ai_mod._extract_usage(data)
        charged = ai_mod._estimate_chat_cost(usage)
        if charged > 0:
            ai_mod._charge(charged)
        return merged, None
    except Exception as exc:  # 网络/解析/校验失败都降级到本地草案，不阻断后台生成
        return None, f"AI 生成暂不可用（{type(exc).__name__}），已使用本地智能策展"


def load_dynamic_halls() -> DynamicHallsContent:
    """读取并校验动态展厅配置（mtime 缓存）；缺失/格式错误返回 503/500。"""
    path = Path(DYNAMIC_HALLS_FILE)
    try:
        stat = path.stat()
    except OSError:
        _fail(503, "DYNAMIC_HALLS_MISSING", f"动态展厅配置缺失：{path.name}")
    key = (str(path), stat.st_mtime_ns, stat.st_size)
    with _lock:
        if _cache["key"] == key and _cache["data"] is not None:
            return _cache["data"]
        try:
            raw = json.loads(path.read_text(encoding="utf-8"))
        except (OSError, ValueError) as exc:
            _fail(500, "DYNAMIC_HALLS_INVALID", f"动态展厅配置无法解析：{exc}")
        try:
            content = DynamicHallsContent.model_validate(raw)
        except Exception as exc:
            _fail(500, "DYNAMIC_HALLS_INVALID", f"动态展厅配置校验失败：{exc}")
        _validate_content(content, status_code=500, code="DYNAMIC_HALLS_INVALID")
        _cache["key"] = key
        _cache["data"] = content
        return content


def static_dynamic_halls() -> list[DynamicHallConfig]:
    """不抛异常的读取版本（供 AI 上下文等辅助模块使用）。"""
    try:
        return list(load_dynamic_halls().halls)
    except HTTPException:
        return []


def _validate_content(content: DynamicHallsContent, status_code: int, code: str) -> None:
    from . import exhibits, halls

    static_ids = {hall.id for hall in halls.static_halls()}
    for hall in content.halls:
        if hall.id in static_ids:
            _fail(status_code, code, f"动态展厅 id 不能与默认展厅重名：{hall.id}")

    try:
        manifest = exhibits.load_manifest()
    except HTTPException:
        return # 清单不可用时只校验动态展厅自身结构
    known = {item.id for item in manifest.exhibits}
    guides = _audio_guide_names(allow_missing=True)
    for hall in content.halls:
        for item in hall.layout:
            if item.exhibit_id not in known:
                _fail(status_code, code, f"展厅 {hall.id} 引用了不存在的展品：{item.exhibit_id}")
            if item.voiceover_id and guides is not None and item.voiceover_id not in guides:
                _fail(status_code, code, f"展厅 {hall.id} 的展位 {item.exhibit_id} 引用了不存在的配音：{item.voiceover_id}")


def _audio_guide_names(allow_missing: bool = False) -> dict[str, str] | None:
    """读取 audio-scripts 的 id -> 名称；文件缺失/非法时返回 None（不阻断展厅自身校验）。"""
    path = Path(config.AUDIO_SCRIPTS_FILE)
    try:
        raw = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        if allow_missing:
            return None
        return {}
    items = raw.get("items") if isinstance(raw, dict) else None
    if not isinstance(items, list):
        return None if allow_missing else {}
    out: dict[str, str] = {}
    for item in items:
        if isinstance(item, dict) and item.get("id"):
            out[str(item["id"])] = str(item.get("name") or item["id"])
    return out


def _manifest_names() -> dict[str, str]:
    from . import exhibits

    try:
        manifest = exhibits.load_manifest()
    except HTTPException:
        return {}
    return {item.id: item.name for item in manifest.exhibits}


def _resolved_mode(hall: DynamicHallConfig, item: LayoutItem) -> str:
    return item.pedestal_mode or hall.default_pedestal_mode


def _hall_payload(hall: DynamicHallConfig, names: dict[str, str], guides: dict[str, str] | None = None) -> dict[str, Any]:
    if guides is None:
        guides = _audio_guide_names(allow_missing=True) or {}
    highlights = set(hall.highlights)
    layout: list[dict[str, Any]] = []
    exhibit_ids: list[str] = []
    for item in hall.layout:
        exhibit_ids.append(item.exhibit_id)
        voice_id = item.voiceover_id or item.exhibit_id
        layout.append(
            {
                "exhibit_id": item.exhibit_id,
                "exhibit_name": names.get(item.exhibit_id, item.exhibit_id),
                "position": {"x": item.position.x, "z": item.position.z},
                "rotation_y": item.rotation_y,
                "scale": item.scale,
                "pedestal_mode": _resolved_mode(hall, item),
                "pedestal_style": item.pedestal_style,
                "pedestal_radius": item.pedestal_radius,
                "pedestal_height": item.pedestal_height,
                "featured": item.featured or item.exhibit_id in highlights,
                "story_title": item.story_title,
                "story": item.story,
                "voiceover_id": item.voiceover_id,
                "voiceover_name": guides.get(voice_id, voice_id),
            }
        )
    return {
        "id": hall.id,
        "name": hall.name,
        "theme": hall.theme,
        "era": hall.era,
        "era_rank": hall.era_rank,
        "color": hall.color,
        "ambient": hall.ambient,
        "fog": hall.fog,
        "floor_color": hall.floor_color,
        "story_title": hall.story_title,
        "storyline": hall.storyline,
        "intro": hall.intro,
        "question": hall.question,
        "next_hint": hall.next_hint,
        "music": hall.music,
        "default_pedestal_mode": hall.default_pedestal_mode,
        "tags": list(hall.tags),
        "highlights": list(hall.highlights),
        "exhibit_ids": exhibit_ids,
        "exhibit_count": len(exhibit_ids),
        "exhibits": [
            {"id": eid, "name": names.get(eid, eid)}
            for eid in exhibit_ids
        ],
        "entry": {"x": hall.entry.x, "y": hall.entry.y, "z": hall.entry.z, "yaw": hall.entry.yaw},
        "bounds": {
            "min_x": hall.bounds.min_x,
            "max_x": hall.bounds.max_x,
            "min_z": hall.bounds.min_z,
            "max_z": hall.bounds.max_z,
        },
        "layout": layout,
    }


def _save_content(content: DynamicHallsContent) -> None:
    path = Path(DYNAMIC_HALLS_FILE)
    data = content.model_dump(mode="json", exclude_none=True)
    tmp = path.with_name(path.name + ".tmp")
    tmp.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    os.replace(tmp, path)
    with _lock:
        _cache["key"] = None
        _cache["data"] = None


def _require_admin(request: Request) -> None:
    token = os.getenv("NB9_DYNAMIC_HALLS_TOKEN", "").strip()
    if not token:
        return
    supplied = request.headers.get("x-nb9-admin-token", "").strip()
    if not supplied or not secrets.compare_digest(supplied, token):
        _fail(401, "DYNAMIC_HALLS_UNAUTHORIZED", "缺少或错误的管理令牌 X-NB9-Admin-Token")


@router.get("/dynamic-halls", summary="动态展厅目录（可自由组合展品/展台/故事文字）")
def list_dynamic_halls() -> dict[str, Any]:
    content = load_dynamic_halls()
    names = _manifest_names()
    return {
        "schema_version": content.schema_version,
        "version": content.version,
        "updated_at": content.updated_at,
        "max_halls": content.max_halls,
        "max_exhibits_per_hall": content.max_exhibits_per_hall,
        "hall_count": len(content.halls),
        "halls": [_hall_payload(hall, names) for hall in content.halls],
    }


@router.get("/dynamic-halls/templates", summary="动态展厅主题模板（预置主题名称/故事/推荐展品组合）")
def list_dynamic_hall_templates() -> dict[str, Any]:
    path = Path(DYNAMIC_HALL_TEMPLATES_FILE)
    if not path.exists():
        _fail(503, "DYNAMIC_HALL_TEMPLATES_MISSING", "动态展厅模板文件缺失")
    try:
        raw = json.loads(path.read_text(encoding="utf-8"))
    except Exception as exc:
        _fail(500, "DYNAMIC_HALL_TEMPLATES_INVALID", f"动态展厅模板文件解析失败：{exc}")
    templates = raw.get("templates") if isinstance(raw, dict) else None
    if not isinstance(templates, list) or not templates:
        _fail(500, "DYNAMIC_HALL_TEMPLATES_INVALID", "templates 必须是非空数组")
    names = _manifest_names()
    seen: set[str] = set()
    out: list[dict[str, Any]] = []
    for item in templates:
        if not isinstance(item, dict):
            _fail(500, "DYNAMIC_HALL_TEMPLATES_INVALID", "模板项必须是对象")
        tid = str(item.get("id") or "").strip()
        if not _ID_RE.match(tid) or tid in seen:
            _fail(500, "DYNAMIC_HALL_TEMPLATES_INVALID", f"模板 id 非法或重复：{tid}")
        seen.add(tid)
        exhibit_ids = item.get("exhibit_ids")
        if not isinstance(exhibit_ids, list) or not (1 <= len(exhibit_ids) <= 12):
            _fail(500, "DYNAMIC_HALL_TEMPLATES_INVALID", f"模板 {tid} 的 exhibit_ids 须为 1–12 件")
        clean_ids: list[str] = []
        for eid in exhibit_ids:
            if not isinstance(eid, str) or eid not in names:
                _fail(500, "DYNAMIC_HALL_TEMPLATES_INVALID", f"模板 {tid} 引用未知展品：{eid}")
            if eid in clean_ids:
                _fail(500, "DYNAMIC_HALL_TEMPLATES_INVALID", f"模板 {tid} 展品重复：{eid}")
            clean_ids.append(eid)
        featured = str(item.get("featured_id") or clean_ids[0])
        if featured not in clean_ids:
            _fail(500, "DYNAMIC_HALL_TEMPLATES_INVALID", f"模板 {tid} 的 featured_id 不在展品组合中")
        palette = str(item.get("palette") or "auto")
        if palette not in ("auto", "celadon", "gold", "silver", "bamboo", "crimson"):
            _fail(500, "DYNAMIC_HALL_TEMPLATES_INVALID", f"模板 {tid} 的 palette 非法：{palette}")
        music = str(item.get("music") or "")
        if music and not _MUSIC_RE.match(music):
            _fail(500, "DYNAMIC_HALL_TEMPLATES_INVALID", f"模板 {tid} 的 music 非法：{music}")
        theme = str(item.get("theme") or "").strip()
        name = str(item.get("name") or "").strip()
        if not name or not theme:
            _fail(500, "DYNAMIC_HALL_TEMPLATES_INVALID", f"模板 {tid} 缺少 name/theme")
        out.append(
            {
                "id": tid,
                "name": name,
                "subtitle": str(item.get("subtitle") or ""),
                "theme": theme,
                "palette": palette,
                "music": music,
                "exhibit_ids": clean_ids,
                "exhibit_names": [names[eid] for eid in clean_ids],
                "featured_id": featured,
                "story_title": str(item.get("story_title") or name),
                "storyline": str(item.get("storyline") or ""),
                "intro": str(item.get("intro") or ""),
                "question": str(item.get("question") or ""),
                "next_hint": str(item.get("next_hint") or ""),
            }
        )
    return {"schema_version": int(raw.get("schema_version", 1)), "template_count": len(out), "templates": out}


@router.post("/dynamic-halls/ai-draft", summary="AI 辅助生成主题/展线/故事文案草案（只读不落盘）")
async def draft_dynamic_hall(payload: DynamicHallDraftRequest, request: Request) -> dict[str, Any]:
    _require_admin(request)
    from . import exhibits

    content = load_dynamic_halls()
    try:
        manifest = {item.id: item for item in exhibits.load_manifest().exhibits}
    except HTTPException:
        raise
    except Exception as exc:
        _fail(500, "DYNAMIC_HALL_DRAFT_INVALID", f"展品清单不可用：{exc}")
    ids: list[str] = []
    for raw in payload.exhibit_ids:
        eid = str(raw).strip()
        if not eid:
            continue
        if eid in ids:
            _fail(422, "DYNAMIC_HALL_DRAFT_INVALID", f"展品重复：{eid}")
        ids.append(eid)
    if not ids:
        _fail(422, "DYNAMIC_HALL_DRAFT_INVALID", "至少需要选择 1 件展品")
    if len(ids) > content.max_exhibits_per_hall:
        _fail(422, "DYNAMIC_HALL_DRAFT_INVALID", f"单厅展品数量不能超过 {content.max_exhibits_per_hall} 件")
    for eid in ids:
        if eid not in manifest:
            _fail(422, "DYNAMIC_HALL_DRAFT_INVALID", f"未知展品：{eid}")
    exs = [manifest[eid] for eid in ids]
    local = _build_local_draft(payload, exs)
    provider = "local"
    fallback_reason: str | None = None
    draft = local
    if payload.use_ai:
        remote, reason = await _deepseek_draft(payload, exs, local)
        if remote is not None:
            draft = remote
            provider = "deepseek"
        else:
            fallback_reason = reason
    return {
        "schema_version": 1,
        "generated_from_version": content.version,
        "provider": provider,
        "fallback_reason": fallback_reason,
        "draft": draft,
    }


@router.get("/dynamic-halls/admin-status", summary="后台写权限状态（是否启用令牌、当前请求是否已授权；只读）")
def dynamic_halls_admin_status(request: Request) -> dict[str, Any]:
    configured = os.getenv("NB9_DYNAMIC_HALLS_TOKEN", "").strip()
    supplied = request.headers.get("x-nb9-admin-token", "").strip()
    authorized = True if not configured else bool(supplied and secrets.compare_digest(supplied, configured))
    return {
        "auth_required": bool(configured),
        "authorized": authorized,
        "token_present": bool(supplied),
    }


@router.get("/dynamic-halls/export", summary="导出动态展厅配置（可跨设备/跨电脑导入，只读）")
def export_dynamic_halls() -> dict[str, Any]:
    content = load_dynamic_halls()
    return {
        "schema_version": content.schema_version,
        "exported_at": datetime.now(timezone.utc).isoformat(timespec="seconds"),
        "app": "nb9-dynamic-halls",
        "version": content.version,
        "content": content.model_dump(mode="json", exclude_none=True),
    }


@router.post("/dynamic-halls/import", summary="导入动态展厅配置（merge 合并 / replace 全量替换）")
def import_dynamic_halls(payload: DynamicHallImportRequest, request: Request) -> dict[str, Any]:
    _require_admin(request)
    current = load_dynamic_halls()
    raw = payload.content if isinstance(payload.content, dict) else payload.model_dump(exclude_none=True, exclude={"mode"})
    if not isinstance(raw, dict) or not isinstance(raw.get("halls"), list):
        _fail(422, "DYNAMIC_HALL_IMPORT_INVALID", "导入内容缺少 halls 数组")
    try:
        imported = DynamicHallsContent.model_validate(raw)
    except Exception as exc:
        _fail(422, "DYNAMIC_HALL_IMPORT_INVALID", f"导入配置校验失败：{exc}")
    if not imported.halls:
        _fail(422, "DYNAMIC_HALL_IMPORT_INVALID", "导入配置不包含动态展厅")
    _validate_content(imported, status_code=422, code="DYNAMIC_HALL_IMPORT_INVALID")
    if len(imported.halls) > current.max_halls:
        _fail(422, "DYNAMIC_HALL_IMPORT_INVALID", f"导入展厅数 {len(imported.halls)} 超过本机上限 {current.max_halls}")
    for hall in imported.halls:
        if len(hall.layout) > current.max_exhibits_per_hall:
            _fail(
                422,
                "DYNAMIC_HALL_IMPORT_INVALID",
                f"展厅 {hall.id} 展品数 {len(hall.layout)} 超过单厅上限 {current.max_exhibits_per_hall}",
            )

    created: list[dict[str, str]] = []
    updated: list[dict[str, str]] = []
    skipped: list[dict[str, str]] = []
    removed: list[dict[str, str]] = []
    replace_changed = False
    existing_by_id = {hall.id: hall for hall in current.halls}
    if payload.mode == "replace":
        new_ids = {hall.id for hall in imported.halls}
        for hall in current.halls:
            if hall.id not in new_ids:
                removed.append({"id": hall.id, "name": hall.name})
        for hall in imported.halls:
            old = existing_by_id.get(hall.id)
            if old is None:
                created.append({"id": hall.id, "name": hall.name})
            elif old.model_dump(mode="json") == hall.model_dump(mode="json"):
                skipped.append({"id": hall.id, "name": hall.name, "reason": "unchanged"})
            else:
                updated.append({"id": hall.id, "name": hall.name})
        old_dump = [hall.model_dump(mode="json") for hall in current.halls]
        new_dump = [hall.model_dump(mode="json") for hall in imported.halls]
        replace_changed = old_dump != new_dump
        final_halls = list(imported.halls) if replace_changed else list(current.halls)
    else:
        final_list = list(current.halls)
        id_index = {hall.id: i for i, hall in enumerate(final_list)}
        for hall in imported.halls:
            old = existing_by_id.get(hall.id)
            if old is None:
                if len(final_list) >= current.max_halls:
                    _fail(422, "DYNAMIC_HALL_IMPORT_INVALID", f"合并后展厅数量将超过上限 {current.max_halls}")
                final_list.append(hall)
                id_index[hall.id] = len(final_list) - 1
                created.append({"id": hall.id, "name": hall.name})
            elif old.model_dump(mode="json") == hall.model_dump(mode="json"):
                skipped.append({"id": hall.id, "name": hall.name, "reason": "unchanged"})
            else:
                final_list[id_index[hall.id]] = hall
                updated.append({"id": hall.id, "name": hall.name})
        final_halls = final_list

    changed = bool(created or updated or removed or replace_changed)
    final_version = current.version
    if changed:
        candidate = current.model_copy(
            update={
                "version": current.version + 1,
                "updated_at": date.today().isoformat(),
                "halls": final_halls,
            }
        )
        try:
            candidate = DynamicHallsContent.model_validate(candidate.model_dump())
        except Exception as exc:
            _fail(422, "DYNAMIC_HALL_IMPORT_INVALID", f"导入后的配置校验失败：{exc}")
        _validate_content(candidate, status_code=422, code="DYNAMIC_HALL_IMPORT_INVALID")
        _save_content(candidate)
        final_version = candidate.version
    return {
        "version": final_version,
        "hall_count": len(final_halls),
        "mode": payload.mode,
        "changed": changed,
        "imported": len(imported.halls),
        "created": created,
        "updated": updated,
        "removed": removed,
        "skipped": skipped,
        "hall_ids": [hall.id for hall in final_halls],
    }


@router.get("/dynamic-halls/version", summary="动态展厅轻量版本探针（供前端/Unity 轮询判断是否需要拉取完整配置）")
def get_dynamic_halls_version() -> dict[str, Any]:
    content = load_dynamic_halls()
    return {
        "version": content.version,
        "hall_count": len(content.halls),
        "updated_at": content.updated_at,
        "max_halls": content.max_halls,
    }


@router.post("/dynamic-halls/batch", summary="按主题模板批量生成动态展厅（已存在默认跳过，可选覆盖）")
def batch_create_dynamic_halls(payload: DynamicHallBatchRequest, request: Request) -> dict[str, Any]:
    _require_admin(request)
    from . import exhibits

    content = load_dynamic_halls()
    templates_data = list_dynamic_hall_templates()["templates"]
    by_template = {str(t["id"]): t for t in templates_data}
    requested: list[str] = []
    for raw_id in payload.template_ids:
        tid = str(raw_id).strip()
        if not tid:
            continue
        if tid not in by_template:
            _fail(422, "DYNAMIC_HALL_BATCH_INVALID", f"未知主题模板：{tid}")
        if tid not in requested:
            requested.append(tid)
    if not requested:
        requested = [str(t["id"]) for t in templates_data]

    try:
        manifest = {item.id: item for item in exhibits.load_manifest().exhibits}
    except HTTPException:
        raise
    except Exception as exc:
        _fail(500, "DYNAMIC_HALL_BATCH_INVALID", f"展品清单不可用：{exc}")

    halls_list = list(content.halls)
    created: list[dict[str, str]] = []
    updated: list[dict[str, str]] = []
    skipped: list[dict[str, str]] = []
    for tid in requested:
        tpl = by_template[tid]
        template_name = str(tpl["name"])
        template_hall_id = f"dyn_{tid}"
        if not _ID_RE.match(template_hall_id):
            _fail(500, "DYNAMIC_HALL_BATCH_INVALID", f"模板 id 无法生成合法展厅 id：{tid}")
        existing_index = next((i for i, h in enumerate(halls_list) if h.id == template_hall_id), None)
        if existing_index is None:
            existing_index = next((i for i, h in enumerate(halls_list) if h.name == template_name), None)
        if existing_index is not None:
            existing = halls_list[existing_index]
            if not payload.overwrite:
                skipped.append(
                    {"template_id": tid, "id": existing.id, "name": existing.name, "reason": "exists"}
                )
                continue
            try:
                built = _build_hall_from_template(tpl, existing.id, manifest)
            except Exception as exc:
                _fail(422, "DYNAMIC_HALLS_INVALID", f"模板 {tid} 生成展厅失败：{exc}")
            halls_list[existing_index] = built
            updated.append({"template_id": tid, "id": built.id, "name": built.name})
            continue
        if len(halls_list) >= content.max_halls:
            skipped.append(
                {"template_id": tid, "id": template_hall_id, "name": template_name, "reason": "max_halls"}
            )
            continue
        try:
            built = _build_hall_from_template(tpl, template_hall_id, manifest)
        except Exception as exc:
            _fail(422, "DYNAMIC_HALLS_INVALID", f"模板 {tid} 生成展厅失败：{exc}")
        halls_list.append(built)
        created.append({"template_id": tid, "id": built.id, "name": built.name})

    final_version = content.version
    if created or updated:
        candidate = content.model_copy(
            update={
                "version": content.version + 1,
                "updated_at": date.today().isoformat(),
                "halls": halls_list,
            }
        )
        try:
            candidate = DynamicHallsContent.model_validate(candidate.model_dump())
        except Exception as exc:
            _fail(422, "DYNAMIC_HALLS_INVALID", f"批量生成校验失败：{exc}")
        _validate_content(candidate, status_code=422, code="DYNAMIC_HALLS_INVALID")
        _save_content(candidate)
        final_version = candidate.version
    return {
        "version": final_version,
        "hall_count": len(halls_list),
        "created": created,
        "updated": updated,
        "skipped": skipped,
        "hall_ids": [h.id for h in halls_list],
    }


@router.get("/dynamic-halls/{hall_id}", summary="按 id 读取单个动态展厅")
def get_dynamic_hall(hall_id: str) -> dict[str, Any]:
    content = load_dynamic_halls()
    names = _manifest_names()
    for hall in content.halls:
        if hall.id == hall_id:
            return {"version": content.version, "hall": _hall_payload(hall, names)}
    _fail(404, "DYNAMIC_HALL_NOT_FOUND", f"动态展厅不存在：{hall_id}")


def _narration_voice_meta() -> dict[str, Any]:
    path = Path(config.AUDIO_DIR) / "voice_index.json"
    try:
        raw = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        raw = {}
    return raw if isinstance(raw, dict) else {}


def _duration_label(seconds: float) -> str:
    total = max(0, int(round(seconds)))
    minutes, sec = divmod(total, 60)
    return f"{minutes}分{sec}秒" if minutes else f"{sec}秒"


def _narration_chars(text: str) -> int:
    return len(re.sub(r"\s+", "", text))


@router.get(
    "/dynamic-halls/{hall_id}/narration",
    summary="动态展厅语音导览口播稿（按当前主题/展品故事批量整理，可选纯文本导出）",
)
def get_dynamic_hall_narration(hall_id: str, format: Literal["json", "text"] = "json") -> Any:
    content = load_dynamic_halls()
    hall = next((item for item in content.halls if item.id == hall_id), None)
    if hall is None:
        _fail(404, "DYNAMIC_HALL_NOT_FOUND", f"动态展厅不存在：{hall_id}")
    names = _manifest_names()
    guides = _audio_guide_names(allow_missing=True) or {}
    voice_meta = _narration_voice_meta()
    wps = 4

    welcome_parts = [f"欢迎来到「{hall.name}」。"]
    intro = hall.intro.strip()
    storyline = hall.storyline.strip()
    if intro:
        welcome_parts.append(intro)
    if storyline and storyline != intro and storyline not in intro:
        welcome_parts.append(storyline)
    welcome = "".join(welcome_parts)

    sections: list[dict[str, Any]] = []
    for index, item in enumerate(hall.layout, start=1):
        exhibit_name = names.get(item.exhibit_id, item.exhibit_id)
        story_title = (item.story_title or exhibit_name).strip() or exhibit_name
        story_body = (item.story or "").strip() or f"请欣赏{exhibit_name}。"
        section_text = f"第{index}件，{story_title}。{story_body}"
        chars = _narration_chars(section_text)
        configured_voice = (item.voiceover_id or "").strip()
        voice_id = configured_voice or item.exhibit_id
        sections.append(
            {
                "index": index,
                "exhibit_id": item.exhibit_id,
                "exhibit_name": exhibit_name,
                "story_title": story_title,
                "text": section_text,
                "chars": chars,
                "duration_sec": round(chars / wps, 1),
                "voiceover_id": voice_id,
                "voiceover_name": guides.get(voice_id, voice_id),
                "voiceover_source": "custom" if configured_voice else "default",
                "featured": bool(item.featured or item.exhibit_id in hall.highlights),
            }
        )

    closing_parts: list[str] = []
    if hall.question.strip():
        closing_parts.append(f"最后留一个问题：{hall.question.strip()}")
    if hall.next_hint.strip():
        closing_parts.append(hall.next_hint.strip())
    closing_parts.append("以上讲解由动态展厅配置自动整理，仅供教学导览参考。")
    closing = "".join(closing_parts)

    total_chars = _narration_chars(welcome) + sum(s["chars"] for s in sections) + _narration_chars(closing)
    total_duration = round(total_chars / wps, 1)

    lines: list[str] = [f"《{hall.name}》语音导览口播稿", f"主题：{hall.theme}", "", "【开场】", welcome, ""]
    for sec in sections:
        lines.append(f"【第{sec['index']}件 · {sec['exhibit_name']}】")
        lines.append(sec["text"])
        lines.append("")
    lines.extend(["【结语】", closing, "", f"（全稿约 {total_chars} 字，按每秒 {wps} 字估算约 {_duration_label(total_duration)}）"])
    full_text = "\n".join(lines)

    payload: dict[str, Any] = {
        "schema_version": 1,
        "hall_id": hall.id,
        "hall_name": hall.name,
        "theme": hall.theme,
        "generated_from_version": content.version,
        "words_per_second": wps,
        "voice": str(voice_meta.get("voice") or "中文普通话女声（约30岁，温和亲切，博物馆导览风格）"),
        "format": str(voice_meta.get("format") or "mp3"),
        "total_chars": total_chars,
        "estimated_duration_sec": total_duration,
        "estimated_duration_label": _duration_label(total_duration),
        "welcome": welcome,
        "sections": sections,
        "closing": closing,
        "full_text": full_text,
    }
    if format == "text":
        return Response(
            content=full_text,
            media_type="text/plain; charset=utf-8",
            headers={"Content-Disposition": f'attachment; filename="narration_{hall.id}.txt"'},
        )
    return payload


@router.post("/dynamic-halls", status_code=201, summary="新增动态展厅")
def create_dynamic_hall(payload: DynamicHallConfig, request: Request) -> dict[str, Any]:
    _require_admin(request)
    content = load_dynamic_halls()
    if any(hall.id == payload.id for hall in content.halls):
        _fail(409, "DYNAMIC_HALL_EXISTS", f"动态展厅已存在：{payload.id}")
    candidate = content.model_copy(
        update={
            "version": content.version + 1,
            "updated_at": date.today().isoformat(),
            "halls": [*content.halls, payload],
        }
    )
    try:
        candidate = DynamicHallsContent.model_validate(candidate.model_dump())
    except Exception as exc:
        _fail(422, "DYNAMIC_HALLS_INVALID", f"动态展厅校验失败：{exc}")
    _validate_content(candidate, status_code=422, code="DYNAMIC_HALLS_INVALID")
    _save_content(candidate)
    names = _manifest_names()
    return {"version": candidate.version, "hall": _hall_payload(payload, names)}


@router.put("/dynamic-halls/{hall_id}", summary="更新动态展厅")
def update_dynamic_hall(hall_id: str, payload: DynamicHallConfig, request: Request) -> dict[str, Any]:
    _require_admin(request)
    if payload.id != hall_id:
        _fail(422, "DYNAMIC_HALLS_INVALID", f"请求路径 id 与请求体 id 不一致：{hall_id} != {payload.id}")
    content = load_dynamic_halls()
    index = next((i for i, hall in enumerate(content.halls) if hall.id == hall_id), None)
    if index is None:
        _fail(404, "DYNAMIC_HALL_NOT_FOUND", f"动态展厅不存在：{hall_id}")
    halls_list = list(content.halls)
    halls_list[index] = payload
    candidate = content.model_copy(
        update={
            "version": content.version + 1,
            "updated_at": date.today().isoformat(),
            "halls": halls_list,
        }
    )
    try:
        candidate = DynamicHallsContent.model_validate(candidate.model_dump())
    except Exception as exc:
        _fail(422, "DYNAMIC_HALLS_INVALID", f"动态展厅校验失败：{exc}")
    _validate_content(candidate, status_code=422, code="DYNAMIC_HALLS_INVALID")
    _save_content(candidate)
    names = _manifest_names()
    return {"version": candidate.version, "hall": _hall_payload(payload, names)}


@router.patch("/dynamic-halls/{hall_id}/layout/{exhibit_id}", summary="更新单个展位（换模型/换配音/静态动态模式/摆位/故事）")
def patch_dynamic_hall_booth(hall_id: str, exhibit_id: str, payload: LayoutItemPatch, request: Request) -> dict[str, Any]:
    _require_admin(request)
    content = load_dynamic_halls()
    hall_index = next((i for i, hall in enumerate(content.halls) if hall.id == hall_id), None)
    if hall_index is None:
        _fail(404, "DYNAMIC_HALL_NOT_FOUND", f"动态展厅不存在：{hall_id}")
    hall = content.halls[hall_index]
    booth_index = next((i for i, it in enumerate(hall.layout) if it.exhibit_id == exhibit_id), None)
    if booth_index is None:
        _fail(404, "DYNAMIC_BOOTH_NOT_FOUND", f"动态展厅 {hall_id} 中不存在展位：{exhibit_id}")

    patch = payload.model_dump(exclude_unset=True)
    current = hall.layout[booth_index].model_dump()
    old_id = current["exhibit_id"]
    if "exhibit_id" in patch:
        new_id = (patch.get("exhibit_id") or "").strip()
        if not new_id:
            _fail(422, "DYNAMIC_HALLS_INVALID", "展位的新模型 exhibit_id 不能为空")
        if new_id != old_id:
            if any(it.exhibit_id == new_id for i, it in enumerate(hall.layout) if i != booth_index):
                _fail(422, "DYNAMIC_HALLS_INVALID", f"展厅 {hall_id} 已包含同款展品：{new_id}")
            current["exhibit_id"] = new_id
            # 更换模型时，未显式提交的展示/配音字段回到新展品默认值
            if "story_title" not in patch:
                current["story_title"] = ""
            if "story" not in patch:
                current["story"] = ""
            if "voiceover_id" not in patch:
                current["voiceover_id"] = ""
        patch.pop("exhibit_id", None)

    for key, value in patch.items():
        if value is None and key in ("position", "rotation_y", "scale", "pedestal_style", "pedestal_radius", "pedestal_height", "featured", "story_title", "story"):
            _fail(422, "DYNAMIC_HALLS_INVALID", f"展位字段 {key} 不能为 null")
        current[key] = value

    try:
        updated_item = LayoutItem.model_validate(current)
    except Exception as exc:
        _fail(422, "DYNAMIC_HALLS_INVALID", f"展位配置校验失败：{exc}")

    new_layout = list(hall.layout)
    new_layout[booth_index] = updated_item
    highlights = list(hall.highlights)
    if updated_item.exhibit_id != old_id and old_id in highlights:
        highlights = [updated_item.exhibit_id if hid == old_id else hid for hid in highlights]
    new_hall = hall.model_copy(update={"layout": new_layout, "highlights": highlights})
    halls_list = list(content.halls)
    halls_list[hall_index] = new_hall
    candidate = content.model_copy(
        update={
            "version": content.version + 1,
            "updated_at": date.today().isoformat(),
            "halls": halls_list,
        }
    )
    try:
        candidate = DynamicHallsContent.model_validate(candidate.model_dump())
    except Exception as exc:
        _fail(422, "DYNAMIC_HALLS_INVALID", f"动态展厅校验失败：{exc}")
    _validate_content(candidate, status_code=422, code="DYNAMIC_HALLS_INVALID")
    _save_content(candidate)
    names = _manifest_names()
    guides = _audio_guide_names(allow_missing=True) or {}
    hall_payload = _hall_payload(new_hall, names, guides)
    booth_payload = next(
        (b for b in hall_payload["layout"] if b["exhibit_id"] == updated_item.exhibit_id),
        None,
    )
    return {"version": candidate.version, "hall": hall_payload, "booth": booth_payload}


@router.delete("/dynamic-halls/{hall_id}", summary="删除动态展厅")
def delete_dynamic_hall(hall_id: str, request: Request) -> dict[str, Any]:
    _require_admin(request)
    content = load_dynamic_halls()
    halls_list = [hall for hall in content.halls if hall.id != hall_id]
    if len(halls_list) == len(content.halls):
        _fail(404, "DYNAMIC_HALL_NOT_FOUND", f"动态展厅不存在：{hall_id}")
    candidate = content.model_copy(
        update={
            "version": content.version + 1,
            "updated_at": date.today().isoformat(),
            "halls": halls_list,
        }
    )
    try:
        candidate = DynamicHallsContent.model_validate(candidate.model_dump())
    except Exception as exc:
        _fail(422, "DYNAMIC_HALLS_INVALID", f"动态展厅校验失败：{exc}")
    _validate_content(candidate, status_code=422, code="DYNAMIC_HALLS_INVALID")
    _save_content(candidate)
    return {"deleted": hall_id, "version": candidate.version, "hall_count": len(candidate.halls)}
