# -*- coding: utf-8 -*-
"""把 assets/models/extended_index.json 写入 docs/exhibit-preview-data.js 的 NB9_EXTENDED_STATIC 段。

只追加/替换文件末尾的 `// --- NB9_EXTENDED_STATIC` 段，不改动原有 NB9_STATIC_DATA。
用法： python docs/build_extended_static.py
"""
from __future__ import annotations

import json
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
INDEX = ROOT / "assets" / "models" / "extended_index.json"
DATA_JS = ROOT / "docs" / "exhibit-preview-data.js"
MARKER = "\n// --- NB9_EXTENDED_STATIC"


def rel_model(path: str | None) -> str | None:
    if not path:
        return None
    p = str(path).strip().replace("\\", "/")
    prefix = "assets/models/"
    if p.startswith(prefix):
        return p[len(prefix):]
    return p.lstrip("/") if not p.startswith("/") else p.lstrip("/")


def build() -> dict:
    idx = json.loads(INDEX.read_text(encoding="utf-8"))
    groups = []
    for group in idx.get("groups", []):
        items = []
        for item in group.get("items", []):
            entry = dict(item)
            entry["group"] = group.get("id")
            entry["model"] = rel_model(item.get("glb"))
            entry["cover"] = rel_model(item.get("cover"))
            entry["triangles"] = item.get("tris")
            entry["model_bytes"] = item.get("bytes")
            entry["_extended"] = True
            items.append(entry)
        groups.append({"id": group.get("id"), "title": group.get("title"), "count": len(items), "items": items})
    return {
        "generated_at": idx.get("generated", ""),
        "note": idx.get("note", ""),
        "groups": groups,
        "archived": idx.get("archived", []),
    }


def main() -> None:
    payload = build()
    text = DATA_JS.read_text(encoding="utf-8")
    if MARKER in text:
        text = text[: text.index(MARKER)]
    text = text.rstrip() + MARKER + " (generated from assets/models/extended_index.json) ---\n"
    text += "window.NB9_EXTENDED_STATIC = " + json.dumps(payload, ensure_ascii=False, separators=(",", ":")) + ";\n"
    DATA_JS.write_text(text, encoding="utf-8")
    total = sum(len(g["items"]) for g in payload["groups"])
    print(f"extended static written: {len(payload['groups'])} groups / {total} items / {DATA_JS.stat().st_size} bytes")


if __name__ == "__main__":
    main()