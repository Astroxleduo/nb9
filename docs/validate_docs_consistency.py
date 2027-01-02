#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""校验现行文档基线数字与数据源、音频索引一致（P1-1）。

检查：
- 主展品 / 展板 / 扩展模型 / 可加载模型 / 默认展厅 / 动态展厅 / 语音条数从配置动态计算；
- 语音口播稿、语音索引、离线 MP3 三者 id 顺序一致且文件存在；
- README、docs/README、使用手册、架构说明、API、维护规范、项目现状清单等现行文档
  仍包含当前基线数字，且不残留已关闭的旧口径（如 qiangong_bed 暂无语音、108 条语音、
  旧基线 32/71/103/5 厅/109/121 等；历史说明、历史报告与版本记录不误报）。
不修改任何文件；失败返回 exit 1。
"""
from __future__ import annotations

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


def load(rel: str):
    return json.loads((ROOT / rel).read_text(encoding="utf-8"))


def main() -> int:
    errors: list[str] = []
    exhibits = load("backend/content/exhibits.json")
    extended = load("assets/models/extended_index.json")
    halls = load("backend/content/exhibition_halls.json")
    dynamic = load("backend/content/dynamic_halls.json")
    templates = load("backend/content/dynamic_hall_templates.json")
    scripts = load("docs/audio-scripts.json")
    voice = load("docs/audio/voice_index.json")

    main_ids = [str(e["id"]) for e in exhibits.get("exhibits", [])]
    panel_count = len(exhibits.get("panels", exhibits.get("boards", [])))
    ext_ids = [str(x["id"]) for g in extended.get("groups", []) for x in g.get("items", [])]
    archived_early_ids = [
        str(a["id"]) for a in extended.get("archived", [])
        if isinstance(a, dict) and str(a.get("id", "")).startswith("early_") and a.get("glb")
    ]
    main_count = len(main_ids)
    ext_count = len(ext_ids)
    total_models = main_count + ext_count
    default_halls = len(halls.get("halls", []))
    dyn_halls = len(dynamic.get("halls", []))
    templates_count = len(templates.get("templates", []))
    audio_count = len(scripts.get("items", []))
    audio_main = sum(1 for x in scripts.get("items", []) if x.get("id") in set(main_ids))
    voice_items = voice.get("items", [])

    # 1) 数据源与音频索引一致性（109 条语音保留已归档课程早期 6 条，排在扩展最前）
    expected_ids = main_ids + archived_early_ids + ext_ids
    script_ids = [x.get("id") for x in scripts.get("items", [])]
    voice_ids = [x.get("id") for x in voice_items]
    if script_ids != expected_ids:
        errors.append("audio-scripts.json id 顺序与主展+扩展清单不一致")
    if voice_ids != script_ids:
        errors.append("voice_index.json id 顺序与 audio-scripts.json 不一致")
    for it in voice_items:
        f = ROOT / "docs/audio" / str(it.get("file", ""))
        if not f.exists():
            errors.append(f"语音文件缺失：{it.get('file')}")
        elif f.stat().st_size != it.get("bytes"):
            errors.append(f"语音文件大小与索引不一致：{it.get('file')}")
    scope = str(scripts.get("scope", ""))
    if f"{audio_count} exhibits" not in scope or f"{audio_main} main" not in scope:
        errors.append(f"audio-scripts scope 未匹配当前计数：{scope}")
    if voice.get("scope") != scope:
        errors.append("voice_index scope 与 audio-scripts scope 不一致")

    facts = {
        "main_exhibits": main_count,
        "panels": panel_count,
        "extended": ext_count,
        "total_models": total_models,
        "default_halls": default_halls,
        "dynamic_halls": dyn_halls,
        "dynamic_templates": templates_count,
        "audio_total": audio_count,
        "audio_main": audio_main,
    }

    # 2) 现行文档必须包含当前基线口径
    required = {
        "README.md": [
            f"{main_count} 件主展品", f"{total_models} 件可加载模型",
            f"{audio_count} 条离线语音导览", f"{audio_count} 条离线 MP3 导览",
            f"{default_halls} 个默认常设展厅",
        ],
        "docs/README.md": [
            f"主展品 **{main_count} 件**", f"扩展/特别展 **{ext_count} 件**",
            f"可加载模型 **{total_models} 件**", f"语音导览 **{audio_count} 条**",
            f"默认展厅 **{default_halls} 个**", f"动态展厅示例 **{dyn_halls} 个**",
        ],
        "docs/使用手册.md": [
            f"{audio_count} 条中文离线语音", f"{total_models} 件模型", f"{audio_count} 条可用音频",
        ],
        "docs/架构说明.md": [
            f"{audio_count} 条语音导览", f"{total_models} 件", f"{main_count} 件主展品",
        ],
        "backend/README.md": [f"{audio_count} 条语音导览"],
        "UnityVR/README.md": [f"{audio_count} 条语音"],
        "docs/design/unity-exhibits.md": [f"{audio_count} 条语音"],
        "docs/API.md": [f"语音导览 {audio_count} 条", f"{audio_count} 条导览全部"],
        "docs/maintenance/项目维护规范.md": [
            f"{audio_count} 条语音导览", f"{total_models} 件可加载模型",
        ],
        "docs/planning/项目现状与后续完善清单.md": [
            f"**{audio_count} 条**离线 MP3", f"{main_count} 件主展详版",
            f"{dyn_halls} 个示例厅",
        ],
    }
    for rel, tokens in required.items():
        p = ROOT / rel
        if not p.exists():
            errors.append(f"文档不存在：{rel}")
            continue
        text = p.read_text(encoding="utf-8")
        for token in tokens:
            if token not in text:
                errors.append(f"{rel} 缺少当前基线口径「{token}」")

    # 3) 现行文档不得残留已关闭的旧口径
    stale_patterns = [
        r"qiangong_bed[^\n]{0,20}(暂无|无语音|缺专属)",
        r"暂无专属语音",
        r"主展语音缺 1 件",
        r"108 条语音",
        r"108 条离线",
        r"语音导览 \*\*108",
        # 旧基线（32 主展 / 71 扩展 / 103 可加载 / 5 常设厅 / 109 语音 / 121 passed）现行表述
        r"默认 5 个主题厅",
        r"返回 5 个默认厅",
        r"exhibition_halls\(5\)",
        r"5 个默认厅 \+ 6 个动态厅",
        r"103 件可加载模型",
        r"可加载模型总数 \| \*\*103",
        r"活跃总量 \*\*103",
        r"pytest 121 passed",
        r"当前基线 \*\*121 passed\*\*",
        r"当前基线 121",
        r"共 32 枚|全部 32 枚|32 枚印章",
        r"7 件实时拆解：|与 7 件 `\*_explode`",
        r"109 条离线语音 mp3|语音导览 109 条|109 条语音导览|语音导览只读清单（109",
        r"主展 32 / 71 扩展|32 主展 / 71",
    ]
    current_docs = [
        "README.md", "docs/README.md", "docs/使用手册.md", "docs/架构说明.md",
        "docs/API.md", "backend/README.md", "UnityVR/README.md",
        "docs/design/unity-exhibits.md", "docs/maintenance/项目维护规范.md",
        "docs/planning/项目现状与后续完善清单.md",
        "docs/新成员上手.md", "docs/协作者上手指南.md", "docs/游玩流程.md",
        "docs/design/vr-headset-manual.md",
    ]
    for rel in current_docs:
        p = ROOT / rel
        if not p.exists():
            continue
        text = p.read_text(encoding="utf-8")
        for pat in stale_patterns:
            if re.search(pat, text):
                errors.append(f"{rel} 残留旧口径：/{pat}/")

    report = {"ok": not errors, "facts": facts, "errors": errors}
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0 if not errors else 1


if __name__ == "__main__":
    sys.exit(main())