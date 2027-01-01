#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""T26 全模型网页数据生成（唯一入口，替代旧 build_extended_static.py 的局部更新）。

输入：
  backend/content/exhibits.json        （v9，38 件主展厅展品 + 12 展板）
  backend/content/exhibition_presets.json
  assets/models/<id>/<id>_explode_meta.json（7 件实时拆解 meta；银殿默认使用 2026 专属 meta 并保留经典旧版 variant）
  assets/models/extended_index.json    （扩展/特别展资产：开放许可 12 + 阶段 G 47 + 任务池第 15 项 8 + 2026 新作特展 2；归档区含早期机械/器物 6）
输出：
  docs/exhibit-preview-data.js         （window.NB9_STATIC_DATA + window.NB9_EXTENDED_STATIC）

约束：旧版归档（_archive/yuanmingyuan_zodiac_t23_legacy）与 zizha_niaozun 只写说明，不生成可加载项。
用法： python docs/build_preview_data.py [--check]
  --check 只做校验与统计，不写入 docs/exhibit-preview-data.js。
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
MODELS = ROOT / "assets" / "models"
EXHIBITS = ROOT / "backend" / "content" / "exhibits.json"
PRESETS = ROOT / "backend" / "content" / "exhibition_presets.json"
EXTENDED = MODELS / "extended_index.json"
DATA_JS = ROOT / "docs" / "exhibit-preview-data.js"
EXPLODE_IDS = [
    "silver_palace",
    "celadon_chicken_ewer",
    "silver_pagoda",
    "sedan_chair",
    "bamboo_deer_cup",
    "qiangong_bed",
    "celadon_lotus_cup_saucer",
]
SILVER_DEDICATED_META = "silver_palace_explode_2026_meta.json"
SILVER_DEDICATED_GLB = "silver_palace_explode_2026.glb"


def _glb_ok(rel: str | None) -> bool:
    if not rel:
        return False
    p = MODELS / rel
    try:
        return p.exists() and p.read_bytes()[:4] == b"glTF"
    except OSError:
        return False


def rel_model(path: str | None) -> str | None:
    if not path:
        return None
    p = str(path).strip().replace("\\", "/")
    prefix = "assets/models/"
    if p.startswith(prefix):
        return p[len(prefix):]
    return p.lstrip("/")


def file_size(rel: str | None) -> int | None:
    if not rel:
        return None
    p = MODELS / rel
    try:
        return p.stat().st_size if p.exists() else None
    except OSError:
        return None


def build_explode() -> dict:
    out = {}
    for eid in EXPLODE_IDS:
        d = MODELS / eid
        base_meta = d / f"{eid}_explode_meta.json"
        base_glb = f"{eid}/{eid}_explode.glb"
        if eid == "silver_palace" and (d / SILVER_DEDICATED_META).exists():
            meta = json.loads((d / SILVER_DEDICATED_META).read_text(encoding="utf-8"))
            meta["explode_model"] = f"{eid}/{SILVER_DEDICATED_GLB}"
            if base_meta.exists() and (MODELS / base_glb).exists():
                legacy = json.loads(base_meta.read_text(encoding="utf-8"))
                legacy["explode_model"] = base_glb
                meta["variants"] = {
                    "legacy": {
                        "label": "经典旧版（保留）",
                        "meta": legacy,
                        "model": base_glb,
                    }
                }
            out[eid] = meta
            continue
        if not base_meta.exists():
            raise FileNotFoundError(f"缺少拆解 meta：{eid}_explode_meta.json")
        meta = json.loads(base_meta.read_text(encoding="utf-8"))
        meta["explode_model"] = base_glb
        out[eid] = meta
    return out


def enrich_main_exhibit(src: dict, explode: dict) -> dict:
    e = dict(src)
    eid = e.get("id")
    model = rel_model(e.get("model"))
    cover = rel_model(e.get("cover"))
    e["model"] = model
    e["cover"] = cover
    e["model_bytes"] = file_size(model)
    e["has_explode"] = eid in explode
    text = " ".join(str(e.get(k) or "") for k in ("name", "summary", "description", "license")) + " " + " ".join(e.get("tags") or [])
    e["inferred"] = "推测复原" in text
    e["is_zodiac"] = e.get("category") == "圆明园兽首"
    if e["inferred"]:
        e["fact_note"] = "推测复原，非文物实测：原件下落不明，本件为教学示意性推测复刻，非文物扫描、非官方复原。"
    elif e["is_zodiac"]:
        e["fact_note"] = "教学示意性三维复刻（用户提供雕塑转换版），非文物实测；与原件回归主题对应，非官方 1:1 复原。"
    else:
        e["fact_note"] = "教学示意性三维模型，非官方 1:1 复原。"
    return e


def build_extended(idx: dict) -> dict:
    groups = []
    for group in idx.get("groups", []):
        gid = group.get("id")
        items = []
        for item in group.get("items", []):
            entry = dict(item)
            entry["group"] = gid
            entry["model"] = rel_model(item.get("glb"))
            entry["cover"] = rel_model(item.get("cover"))
            entry["triangles"] = item.get("tris")
            entry["model_bytes"] = item.get("bytes")
            entry["_extended"] = True
            # 统一 fact 文案，供详情弹层直接展示
            lic = item.get("license") or ""
            if gid == "task15_open_license":
                if "BY-SA" in lic:
                    entry["fact_note"] = "任务 15 教学示意 · CC BY-SA 4.0：同类器物，非宁波博物馆馆藏真品；改编模型以 CC BY-SA 4.0 同方式共享，请保留署名、来源与改编说明。"
                elif "BY" in lic:
                    entry["fact_note"] = "任务 15 教学示意 · CC BY 4.0：同类器物，非宁波博物馆馆藏真品；已减面/贴图压缩/转 GLB，请保留署名、来源与改编说明。"
                elif "CC0" in lic:
                    entry["fact_note"] = "任务 15 教学示意 · CC0 1.0：同类器物，非宁波博物馆馆藏真品；请保留来源与署名。"
                else:
                    entry["fact_note"] = "任务 15 教学示意：同类器物，非宁波博物馆馆藏真品；许可与署名见条目。"
            elif gid == "new_models_2026":
                entry["fact_note"] = "2026 新作特展 · 教学复原示意：本项目程序化建模，非馆藏扫描、非官方复原；支持实时结构拆解。"
            elif "BY-NC-ND" in lic:
                entry["fact_note"] = "开放许可特别展 · CC BY-NC-ND 4.0：原样展示，禁止改编 / 商用 / 二次分发，请保留署名与来源。"
            elif "CC0" in lic:
                entry["fact_note"] = "开放许可特别展 · CC0 1.0：仅原样用于教学展示，请保留来源与署名。"
            items.append(entry)
        groups.append({"id": gid, "title": group.get("title"), "count": len(items), "items": items})
    archived = []
    for raw in idx.get("archived", []):
        if not isinstance(raw, dict):
            continue
        if raw.get("glb"):
            entry = dict(raw)
            entry["group"] = "archived_early_assets"
            entry["model"] = rel_model(raw.get("glb"))
            entry["cover"] = rel_model(raw.get("cover"))
            entry["triangles"] = raw.get("tris")
            entry["model_bytes"] = raw.get("bytes")
            entry["_extended"] = True
            entry["_archived"] = True
            entry["fact_note"] = "已归档课程早期机械/器物资产：仅保留归档对照，不进入 Unity 展线/自由换展与默认统计。"
            archived.append(entry)
        else:
            archived.append(dict(raw))
    return {
        "generated_at": idx.get("generated", ""),
        "note": idx.get("note", ""),
        "groups": groups,
        "archived": archived,
    }


def validate(main_exhibits: list[dict], panels: list, explode: dict, ext: dict) -> dict:
    errors = []
    warnings = []
    if len(main_exhibits) != 38:
        errors.append(f"主展品数量={len(main_exhibits)} != 38")
    if len(panels) != 12:
        errors.append(f"展板数量={len(panels)} != 12")
    if len(explode) != len(EXPLODE_IDS):
        errors.append(f"拆解 meta 数量={len(explode)} != {len(EXPLODE_IDS)}")
    for eid, meta in explode.items():
        if not _glb_ok(meta.get("explode_model")):
            errors.append(f"拆解 {eid} 缺少/非法 explode_model: {meta.get('explode_model')}")
        if not isinstance(meta.get("parts"), list) or not meta.get("parts"):
            errors.append(f"拆解 {eid} meta 缺少 parts")
        for vk, variant in (meta.get("variants") or {}).items():
            if not _glb_ok(variant.get("model")):
                errors.append(f"拆解 {eid}/{vk} 缺少/非法 variant model: {variant.get('model')}")
            vmeta = variant.get("meta") or {}
            if not isinstance(vmeta.get("parts"), list) or not vmeta.get("parts"):
                errors.append(f"拆解 {eid}/{vk} variant meta 缺少 parts")
    ext_items = [it for g in ext["groups"] for it in g["items"]]
    if len(ext_items) < 20:
        errors.append(f"扩展资产数量不足：{len(ext_items)} < 20")
    if len(main_exhibits) + len(ext_items) < 51:
        errors.append(f"总模型数不足：{len(main_exhibits) + len(ext_items)} < 51")
    open_n = sum(len(g["items"]) for g in ext["groups"] if g["id"] == "open_license")
    early_n = sum(len(g["items"]) for g in ext["groups"] if g["id"] == "early_assets")
    stage_g_n = sum(len(g["items"]) for g in ext["groups"] if g["id"] == "stage_g")
    task15_n = sum(len(g["items"]) for g in ext["groups"] if g["id"] == "task15_open_license")
    new_models_n = sum(len(g["items"]) for g in ext["groups"] if g["id"] == "new_models_2026")
    archived_early = [a for a in ext.get("archived", []) if isinstance(a, dict) and a.get("glb") and a.get("_archived")]
    if open_n != 12 or early_n != 0:
        errors.append(f"分组数量异常 open={open_n} early={early_n}")
    if stage_g_n != 47:
        errors.append(f"阶段 G 分组数量异常 stage_g={stage_g_n} != 47")
    if task15_n != 8:
        errors.append(f"任务 15 分组数量异常 task15={task15_n} != 8")
    if new_models_n != 2:
        errors.append(f"2026 新作特展分组数量异常 new_models_2026={new_models_n} != 2")
    if len(archived_early) != 6:
        errors.append(f"归档早期资产数量异常 archived_early={len(archived_early)} != 6")
    if len(ext_items) != open_n + early_n + stage_g_n + task15_n + new_models_n:
        errors.append("存在未知扩展分组或数量不一致")
    seen_ids = set()
    for label, items in (("main", main_exhibits), ("ext", ext_items), ("archived", archived_early)):
        for e in items:
            eid = e.get("id")
            if not eid or eid in seen_ids:
                errors.append(f"重复/空 id: {eid}")
            seen_ids.add(eid)
            model = e.get("model")
            if not model or not (MODELS / model).exists():
                errors.append(f"{label}/{eid} 缺少 glb: {model}")
            elif (MODELS / model).read_bytes()[:4] != b"glTF":
                errors.append(f"{label}/{eid} glb 魔数非法: {model}")
            cover = e.get("cover")
            if cover and not (MODELS / cover).exists():
                warnings.append(f"{label}/{eid} 缺少封面: {cover}")
            if label == "main" and model and e.get("model_bytes") is None:
                errors.append(f"main/{eid} model_bytes 为空")
            if eid and "_archive" in str(eid) and label != "archived":
                errors.append(f"旧版归档不应进入模型列表: {eid}")
    inferred = [e["id"] for e in main_exhibits if e.get("inferred")]
    zodiac = [e["id"] for e in main_exhibits if e.get("is_zodiac")]
    if len(zodiac) != 12:
        errors.append(f"兽首数量={len(zodiac)} != 12")
    return {
        "ok": not errors,
        "errors": errors,
        "warnings": warnings,
        "counts": {
            "main_exhibits": len(main_exhibits),
            "main_ningbo": len(main_exhibits) - len(zodiac),
            "main_zodiac": len(zodiac),
            "panels": len(panels),
            "explode": len(explode),
            "open_license": open_n,
            "early_assets": early_n,
            "archived_early_assets": len(archived_early),
            "stage_g": stage_g_n,
            "task15_open_license": task15_n,
            "new_models_2026": new_models_n,
            "extended_items": len(ext_items),
            "total_models": len(main_exhibits) + len(ext_items),
        },
        "inferred_ids": inferred,
        "inferred_count": len(inferred),
        "zodiac_ids": zodiac,
        "archived": ext.get("archived", []),
    }


def build_payload() -> tuple[dict, dict]:
    ex = json.loads(EXHIBITS.read_text(encoding="utf-8"))
    presets_raw = json.loads(PRESETS.read_text(encoding="utf-8"))
    presets = presets_raw.get("presets", []) if isinstance(presets_raw, dict) else presets_raw
    idx = json.loads(EXTENDED.read_text(encoding="utf-8"))
    explode = build_explode()
    main_exhibits = [enrich_main_exhibit(e, explode) for e in ex.get("exhibits", [])]
    panels = ex.get("panels", [])
    ext = build_extended(idx)
    ext_items = [it for g in ext["groups"] for it in g["items"]]

    archive_note = (
        "旧版归档与素材说明（不生成 3D 预览、不加载）："
        "assets/models/_archive/yuanmingyuan_zodiac_t23_legacy/（旧 T23 十二兽首 12 件备份，已由现版 replace/归档）；"
        "assets/models/zizha_niaozun/（仅 FBX + 3 张贴图，无可加载 glb）；"
        "课程早期机械/器物 6 件（E61 咖啡机×2、落地摆钟、行星齿轮整机/剖切、旧版荷叶茶盏）已归档至网页图鉴「归档」标签，"
        "不进入 Unity 展线与自由换展；"
        "assets/十二生肖雕塑.blend 源文件不入库。"
    )
    payload = {
        "generated_at": "2027-01-01",
        "version": ex.get("version", 9),
        "exhibition": ex.get("exhibition", {}),
        "exhibits": main_exhibits,
        "panels": panels,
        "presets": presets,
        "explode": explode,
        "extended": ext,
        "archive_note": archive_note,
        "counts": {
            "main_exhibits": len(main_exhibits),
            "panels": len(panels),
            "presets": len(presets),
            "explode": len(explode),
            "open_license": sum(len(g["items"]) for g in ext["groups"] if g["id"] == "open_license"),
            "early_assets": sum(len(g["items"]) for g in ext["groups"] if g["id"] == "early_assets"),
            "archived_early_assets": len([a for a in ext["archived"] if isinstance(a, dict) and a.get("_archived") and a.get("glb")]),
            "stage_g": sum(len(g["items"]) for g in ext["groups"] if g["id"] == "stage_g"),
            "task15_open_license": sum(len(g["items"]) for g in ext["groups"] if g["id"] == "task15_open_license"),
            "new_models_2026": sum(len(g["items"]) for g in ext["groups"] if g["id"] == "new_models_2026"),
            "extended_items": len(ext_items),
            "total_models": len(main_exhibits) + len(ext_items),
        },
    }
    return payload, ({"main_exhibits": main_exhibits, "panels": panels, "explode": explode, "ext": ext, "ext_items": ext_items})


def main() -> int:
    check_only = "--check" in sys.argv[1:]
    payload, ctx = build_payload()
    report = validate(ctx["main_exhibits"], ctx["panels"], ctx["explode"], ctx["ext"])
    if not report["ok"]:
        print(json.dumps(report, ensure_ascii=False, indent=2))
        print("VALIDATION FAILED", file=sys.stderr)
        return 1
    ext = payload["extended"]
    total_ext = sum(len(g["items"]) for g in ext["groups"])
    total_models = len(payload["exhibits"]) + total_ext
    js = f"/* Auto-generated by docs/build_preview_data.py — 主展厅 v{payload['version']} {len(payload['exhibits'])} 件 + 扩展/特别展资产 {total_ext} = {total_models} 个展品模型；另含展板 {len(payload['panels'])} 块、拆解 meta {len(payload['explode'])} 项；请勿手改。 */\n"
    js += "window.NB9_STATIC_DATA = " + json.dumps(payload, ensure_ascii=False, separators=(",", ":")) + ";\n\n"
    js += "// --- NB9_EXTENDED_STATIC (generated from assets/models/extended_index.json) ---\n"
    js += "window.NB9_EXTENDED_STATIC = " + json.dumps(ext, ensure_ascii=False, separators=(",", ":")) + ";\n"
    if check_only:
        report["check_only"] = True
        report["would_write_bytes"] = len(js.encode("utf-8"))
        print(json.dumps(report, ensure_ascii=False, indent=2))
        return 0
    DATA_JS.write_text(js, encoding="utf-8")
    report["bytes"] = DATA_JS.stat().st_size
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())