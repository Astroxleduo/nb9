# -*- coding: utf-8 -*-
r"""T15 展板牌面贴图生成脚本（读取 backend/content/exhibits.json 的 panels 文案）。

用法（Windows，需 Pillow）：
  D:\Program\Python\Python313\python.exe tools\generate_panel_textures.py
输出：
  UnityVR/Assets/Textures/Panels/<panel-id>.png  (1024x682, 12 块)
  docs/images/panels/panels-overview.png          (4x3 总览图，供文档预览)
文案严格来自 exhibits.json 的 panels 字段（不写死清单版本），不修改后端内容；字体优先使用项目内 NB9Sans.ttf。
"""
from __future__ import annotations

import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
PANELS_JSON = ROOT / "backend" / "content" / "exhibits.json"
FONT_CANDIDATES = [
    ROOT / "UnityVR" / "Assets" / "Resources" / "Fonts" / "NB9Sans.ttf",
    Path(r"C:\Windows\Fonts\msyh.ttc"),
]
OUT_DIR = ROOT / "UnityVR" / "Assets" / "Textures" / "Panels"
PREVIEW_DIR = ROOT / "docs" / "images" / "panels"
W, H = 1024, 682
BG_TOP = (11, 17, 36)
BG_BOTTOM = (18, 26, 52)
INK = (243, 245, 255)
BODY = (205, 213, 245)
MUTED = (143, 158, 200)
AMBER = (255, 179, 0)
LINE = (50, 66, 112)


def pick_font_path() -> Path:
    for p in FONT_CANDIDATES:
        if p.is_file():
            return p
    raise FileNotFoundError("未找到可用中文字体（NB9Sans.ttf / msyh.ttc）")


def wrap_text(draw: ImageDraw.ImageDraw, text: str, font: ImageFont.FreeTypeFont, max_width: int) -> list[str]:
    lines: list[str] = []
    cur = ""
    for ch in text:
        if ch == "\n":
            lines.append(cur)
            cur = ""
            continue
        test = cur + ch
        if cur and draw.textlength(test, font=font) > max_width:
            lines.append(cur)
            cur = ch
        else:
            cur = test
    if cur:
        lines.append(cur)
    return lines


def gradient_bg() -> Image.Image:
    img = Image.new("RGB", (W, H), BG_TOP)
    d = ImageDraw.Draw(img)
    for y in range(H):
        t = y / (H - 1)
        c = tuple(int(BG_TOP[i] + (BG_BOTTOM[i] - BG_TOP[i]) * t) for i in range(3))
        d.line([(0, y), (W, y)], fill=c)
    # subtle warm glow behind title area
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse([-260, -260, 520, 380], fill=(139, 109, 255, 26))
    gd.ellipse([620, 360, 1220, 900], fill=(56, 225, 255, 16))
    img = Image.alpha_composite(img.convert("RGBA"), glow).convert("RGB")
    return img


def draw_panel(panel: dict, idx: int, total: int, font_path: Path) -> Image.Image:
    img = gradient_bg()
    d = ImageDraw.Draw(img)
    # outer frame
    d.rounded_rectangle([26, 26, W - 26, H - 26], radius=22, outline=LINE, width=2)
    # inner subtle frame
    d.rounded_rectangle([38, 38, W - 38, H - 38], radius=16, outline=(34, 46, 84), width=1)
    # amber vertical accent
    d.rounded_rectangle([64, 62, 74, H - 62], radius=5, fill=AMBER)
    # header
    f_eyebrow = ImageFont.truetype(str(font_path), 22)
    f_num = ImageFont.truetype(str(font_path), 22)
    left_x = 100
    right_x = W - 62
    d.text((left_x, 62), "NB9 · 宁波博物馆虚拟展厅", font=f_eyebrow, fill=MUTED)
    num_text = f"P{idx:02d} / {total:02d}"
    nw = d.textlength(num_text, font=f_num)
    d.text((right_x - nw, 62), num_text, font=f_num, fill=AMBER)
    # thin top divider
    d.line([(left_x, 100), (right_x, 100)], fill=LINE, width=1)

    # title
    f_title = ImageFont.truetype(str(font_path), 43)
    title_max = right_x - left_x
    title_lines = wrap_text(d, panel["title"], f_title, title_max)
    y = 122
    for line in title_lines[:2]:
        d.text((left_x, y), line, font=f_title, fill=INK)
        y += 58
    # amber underline below title
    d.rounded_rectangle([left_x, y + 4, left_x + 76, y + 10], radius=3, fill=AMBER)
    body_top = y + 40

    # body (auto-fit size if long; body is 40-120 chars)
    body_text = panel.get("body", "")
    body_max_w = right_x - left_x
    body_max_h = (H - 92) - body_top
    for size, line_gap in ((30, 48), (28, 44), (26, 41), (24, 38), (22, 35)):
        f_body = ImageFont.truetype(str(font_path), size)
        lines = wrap_text(d, body_text, f_body, body_max_w)
        if len(lines) * line_gap <= body_max_h:
            break
    by = body_top
    for line in lines:
        d.text((left_x, by), line, font=f_body, fill=BODY)
        by += line_gap
    # footer
    f_foot = ImageFont.truetype(str(font_path), 18)
    fy = H - 78
    d.line([(left_x, fy - 12), (right_x, fy - 12)], fill=(38, 52, 92), width=1)
    d.text((left_x, fy), "教学示意性展陈 · 非官方 1:1 复原", font=f_foot, fill=MUTED)
    pid = panel.get("id", "")
    pw = d.textlength(pid, font=f_foot)
    d.text((right_x - pw, fy), pid, font=f_foot, fill=(112, 128, 170))
    return img


def main() -> None:
    data = json.loads(PANELS_JSON.read_text(encoding="utf-8"))
    panels = data.get("panels", [])
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    PREVIEW_DIR.mkdir(parents=True, exist_ok=True)
    font_path = pick_font_path()
    images: list[Image.Image] = []
    for i, panel in enumerate(panels, 1):
        img = draw_panel(panel, i, len(panels), font_path)
        out = OUT_DIR / f"{panel['id']}.png"
        img.save(out, "PNG", optimize=True)
        images.append(img)
        print(f"[panel] {panel['id']} -> {out} ({out.stat().st_size//1024} KB)")
    # contact sheet 4 x 3
    if images:
        cols = 4
        rows = (len(images) + cols - 1) // cols
        tw, th = 512, 341
        pad = 16
        sheet = Image.new("RGB", (cols * tw + (cols + 1) * pad, rows * th + (rows + 1) * pad), (7, 11, 26))
        for i, im in enumerate(images):
            r, c = divmod(i, cols)
            thumb = im.resize((tw, th), Image.LANCZOS)
            sheet.paste(thumb, (pad + c * (tw + pad), pad + r * (th + pad)))
        sheet_path = PREVIEW_DIR / "panels-overview.png"
        sheet.save(sheet_path, "PNG", optimize=True)
        print(f"[overview] {sheet_path} ({sheet_path.stat().st_size//1024} KB)")
    print(f"done: {len(panels)} panels, font={font_path.name}")


if __name__ == "__main__":
    main()
