# -*- coding: utf-8 -*-
"""Procedural PBR maps for 河姆渡文化骨耜 (hemudu_bone_si).

Run with system Python (numpy + Pillow):
  D:\Program\Python\Python313\python.exe assets\models\hemudu_bone_si\make_hemudu_bone_si_textures.py
Outputs 2048² bone maps, 1024² porous/wood/rattan maps into ./textures/.
No external images are used; detail is synthesized from museum reference observations
(see references/SOURCES.md).
"""
from __future__ import annotations

import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
TEX = HERE / "textures"
TEX.mkdir(exist_ok=True)
RNG = np.random.default_rng(20261231)

ZMAX = 0.212
XHALF = 0.066


def smooth_noise(w: int, h: int, gx: int, gy: int, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    arr = (rng.random((max(2, gy), max(2, gx))) * 255).astype(np.uint8)
    im = Image.fromarray(arr, "L").resize((w, h), Image.BICUBIC)
    return np.asarray(im, dtype=np.float32) / 255.0


def fbm(w: int, h: int, octaves, seed: int) -> np.ndarray:
    out = np.zeros((h, w), dtype=np.float32)
    total = 0.0
    for i, (gx, gy, amp) in enumerate(octaves):
        out += amp * smooth_noise(w, h, gx, gy, seed + i * 37)
        total += amp
    return out / max(total, 1e-6)


def blur(arr: np.ndarray, radius: float) -> np.ndarray:
    a = np.clip(arr * 255.0, 0, 255).astype(np.uint8)
    im = Image.fromarray(a, "L").filter(ImageFilter.GaussianBlur(radius))
    return np.asarray(im, dtype=np.float32) / 255.0


def blur_rgb(arr: np.ndarray, radius: float) -> np.ndarray:
    a = np.clip(arr, 0, 255).astype(np.uint8)
    im = Image.fromarray(a, "RGB").filter(ImageFilter.GaussianBlur(radius))
    return np.asarray(im, dtype=np.float32)


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0 + 1e-9), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def normal_from_height(height: np.ndarray, strength: float) -> np.ndarray:
    gy, gx = np.gradient(height)
    nx = -gx * strength
    ny = gy * strength  # image row grows downward, +V grows upward
    nz = np.ones_like(height)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    n = np.stack([nx / ln, ny / ln, nz / ln], axis=-1)
    return np.clip((n * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)


def save_rgb(name: str, arr: np.ndarray):
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB").save(TEX / name, optimize=True)


def save_gray(name: str, arr: np.ndarray):
    Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), "L").save(TEX / name, optimize=True)


def make_bone():
    W = H = 2048
    u = np.linspace(0.0, 1.0, W, dtype=np.float32)[None, :]
    v = np.linspace(1.0, 0.0, H, dtype=np.float32)[:, None]
    x = -XHALF + u * (2 * XHALF)
    z = v * ZMAX

    # approximate right/left outlines (for border staining only; geometry carries real outline)
    x_r = 0.0485 - 0.113 * z
    x_l = -0.012 - 0.30 * (0.20 - z) - 0.02 * np.exp(-((z - 0.03) / 0.025) ** 2)

    def ell(cx, cz, rx, rz):
        return np.sqrt(((x - cx) / rx) ** 2 + ((z - cz) / rz) ** 2)

    r_hl = ell(-0.0165, 0.0600, 0.0072, 0.0152)
    r_hr = ell(0.0112, 0.0585, 0.0056, 0.0135)
    rim_l = np.exp(-((r_hl - 1.0) / 0.55) ** 2)
    rim_r = np.exp(-((r_hr - 1.0) / 0.55) ** 2)
    hole_rim = np.clip(rim_l * 0.85 + rim_r * 0.85, 0, 1)
    hole_in = np.clip(np.exp(-(r_hl / 1.08) ** 4) + np.exp(-(r_hr / 1.08) ** 4), 0, 1)

    glen = np.exp(-(((x - 0.0025) / 0.0105) ** 2 + ((z - 0.1935) / 0.0042) ** 2) * 1.0)
    glen_rim = np.exp(-((ell(0.0025, 0.1930, 0.0120, 0.0062) - 1.25) / 0.45) ** 2)

    # right vertebral-border rough strip (narrow, scalloped, darker umber patina)
    strip_c = x_r - 0.0032
    right_strip = np.exp(-((x - strip_c) / 0.0044) ** 2) * smoothstep(0.012, 0.045, z) * (1 - smoothstep(0.175, 0.200, z))
    scallop = 0.5 + 0.5 * np.sin(2 * math.pi * z / 0.0062 + 2.8 * np.sin(z * 130.0) + 0.8 * np.sin(z * 310.0))
    right_strip *= 0.45 + 0.55 * scallop

    # lower-left worn corner: irregular umber porous blotch (geometry itself has a small rounded break)
    chip = np.exp(-(((x + 0.0540) / 0.0125) ** 2 + ((z - 0.0180) / 0.0220) ** 2) * 1.3)
    chip_rim = np.exp(-((ell(-0.0520, 0.0200, 0.0160, 0.0270) - 1.10) / 0.40) ** 2)

    keel = np.exp(-((x - 0.0040) / 0.0105) ** 2) * smoothstep(0.030, 0.060, z) * (1 - smoothstep(0.182, 0.200, z))
    bottom_edge = np.exp(-(z / 0.0075) ** 2)
    left_edge = np.exp(-((x - x_l) / 0.007) ** 2) * (1 - smoothstep(0.15, 0.20, z))
    top_edge = smoothstep(0.198, 0.212, z)

    # ---- fields ----
    n_low = fbm(W, H, [(4, 5, 0.55), (9, 12, 0.30), (21, 26, 0.15)], 101)
    n_mid = fbm(W, H, [(14, 30, 0.5), (32, 70, 0.32), (76, 150, 0.18)], 202)
    # very soft bone grain (low contrast, no dark dashes)
    grain = blur(fbm(W, H, [(38, 10, 0.5), (90, 22, 0.3), (180, 44, 0.2)], 303), 2.2)
    grain2 = blur(fbm(W, H, [(20, 6, 0.55), (58, 14, 0.45)], 404), 1.8)
    # subtle vertical bone grain + sparse pores (no dark ticks; polished bone surface)
    pores = fbm(W, H, [(260, 330, 0.5), (480, 560, 0.5)], 606)
    pore_dots = smoothstep(0.80, 0.92, pores) * smoothstep(0.30, 0.75, fbm(W, H, [(60, 60, 1.0)], 707))
    # mineral mottling / weathering patches
    stain = smoothstep(0.50, 0.78, fbm(W, H, [(6, 7, 0.45), (14, 17, 0.30), (33, 42, 0.25)], 808))
    pale = smoothstep(0.45, 0.78, fbm(W, H, [(8, 8, 0.50), (19, 23, 0.30), (45, 50, 0.20)], 909))
    dark_patch = smoothstep(0.60, 0.86, fbm(W, H, [(5, 6, 0.50), (12, 15, 0.30), (28, 33, 0.20)], 1010))
    grey = smoothstep(0.55, 0.82, fbm(W, H, [(7, 9, 0.5), (17, 22, 0.3), (40, 50, 0.2)], 1110))

    # warm aged ivory-ochre palette (sRGB 0-255) — matched to National Museum / Zhejiang Museum photos
    dark = np.array([122, 92, 59], dtype=np.float32)
    mid = np.array([190, 155, 108], dtype=np.float32)
    light = np.array([224, 196, 150], dtype=np.float32)
    pale_c = np.array([235, 216, 181], dtype=np.float32)
    grey_c = np.array([158, 143, 116], dtype=np.float32)

    m = np.clip(0.58 + 0.34 * (n_low - 0.5) + 0.28 * (n_mid - 0.5), 0, 1)
    alb = dark[None, None, :] * (1 - m[..., None]) + mid[None, None, :] * m[..., None]
    # polished raised areas (keel, neck) warm highlight
    pol = np.clip(0.55 * keel + 0.20 * (1 - smoothstep(0.07, 0.20, z)) * (0.4 + 0.6 * n_low), 0, 1)
    alb = alb * (1 - 0.30 * pol[..., None]) + light[None, None, :] * (0.30 * pol[..., None])
    # pale calcified & cooler mineral patches
    alb = alb * (1 - 0.24 * pale[..., None]) + pale_c[None, None, :] * (0.24 * pale[..., None])
    alb = alb * (1 - 0.16 * grey[..., None]) + grey_c[None, None, :] * (0.16 * grey[..., None])
    # umber staining / root spots (soft, non-streaky) + darker patina in crevices
    alb = alb * (1 - 0.32 * stain[..., None]) + dark[None, None, :] * (0.32 * stain[..., None])
    alb = alb * (1 - 0.17 * dark_patch[..., None])
    alb *= (0.985 + 0.03 * grain[..., None]) * (0.992 + 0.016 * grain2[..., None])
    alb *= (1 - 0.25 * pore_dots[..., None])

    # crevice / rough zone darkening
    crev = np.clip(0.78 * hole_in + 0.52 * hole_rim + 0.58 * right_strip + 0.55 * chip + 0.34 * bottom_edge +
                   0.28 * left_edge + 0.52 * glen + 0.22 * glen_rim + 0.20 * top_edge +
                   0.18 * smoothstep(0.13, 0.20, z) * (0.5 + 0.5 * n_low), 0, 1)
    crev_col = np.array([56, 38, 23], dtype=np.float32)
    alb = alb * (1 - 0.66 * crev[..., None]) + crev_col[None, None, :] * (0.66 * crev[..., None])
    # porous cancellous flecks on chipped/rough areas
    trab = smoothstep(0.50, 0.62, fbm(W, H, [(360, 400, 0.55), (620, 700, 0.45)], 1212))
    por2 = np.clip(0.80 * chip + 0.55 * right_strip + 0.45 * hole_rim + 0.55 * glen, 0, 1)
    alb = alb * (1 - 0.35 * por2[..., None] * (1 - trab[..., None]))
    alb += por2[..., None] * trab[..., None] * np.array([68, 52, 34], dtype=np.float32)

    im = Image.fromarray(np.clip(alb, 0, 255).astype(np.uint8), "RGB")
    dr = ImageDraw.Draw(im, "RGBA")

    def to_px(xx, zz):
        return ((xx + XHALF) / (2 * XHALF) * (W - 1), (1 - zz / ZMAX) * (H - 1))

    cracks = [
        [(0.004, 0.176, 0.004), (0.011, 0.150, 0.004), (0.015, 0.133, 0.003)],
        [(-0.033, 0.108, 0.003), (-0.039, 0.090, 0.003), (-0.042, 0.073, 0.003)],
        [(0.033, 0.104, 0.003), (0.036, 0.082, 0.003), (0.034, 0.064, 0.002)],
        [(-0.017, 0.037, 0.003), (-0.023, 0.026, 0.003)],
        [(0.021, 0.028, 0.002), (0.027, 0.017, 0.003)],
        [(0.022, 0.160, 0.003), (0.019, 0.142, 0.003)],
        [(-0.044, 0.052, 0.003), (-0.036, 0.041, 0.003)],
    ]
    for path in cracks:
        pts = []
        for (cx, cz, jitter) in path:
            for _ in range(5):
                pts.append(to_px(cx + RNG.normal(0, jitter), cz + RNG.normal(0, jitter)))
        dr.line(pts, fill=(86, 58, 34, 100), width=2)
        dr.line([(px + 1, py + 1) for px, py in pts], fill=(230, 205, 162, 36), width=1)
    # a few short pale scrape marks
    for _ in range(10):
        sx = RNG.uniform(-0.050, 0.040)
        sz = RNG.uniform(0.045, 0.170)
        ln = RNG.uniform(0.006, 0.014)
        ang = RNG.normal(0.0, 0.25)
        p0 = to_px(sx, sz)
        p1 = to_px(sx + math.sin(ang) * ln, sz + math.cos(ang) * ln)
        dr.line([p0, p1], fill=(234, 212, 168, 28), width=1)
    alb = np.asarray(im, dtype=np.float32)
    save_rgb("bone_si_albedo.png", alb)

    # roughness: polished ~0.36, porous/crevice ~0.78
    rough = 0.32 + 0.16 * (n_mid - 0.5) + 0.12 * grey
    rough -= 0.08 * pol
    rough += 0.32 * np.clip(hole_rim + hole_in + glen + chip + right_strip + bottom_edge * 0.5 + left_edge * 0.4, 0, 1)
    rough += 0.12 * pore_dots
    save_gray("bone_si_rough.png", np.clip(rough, 0.22, 0.93))

    # normal: organic micro-relief + sparse pores; polished bone surface
    micro = fbm(W, H, [(180, 180, 0.5), (340, 340, 0.5)], 555)
    height = 0.45 * n_mid + 0.35 * micro + 0.22 * pore_dots
    height -= 0.10 * hole_rim + 0.08 * glen + 0.10 * chip + 0.08 * right_strip * scallop
    height = blur(height, 1.0)
    save_rgb("bone_si_normal.png", normal_from_height(height, 6.0))


def make_porous():
    """Dark cancellous / exposed bone interior material for hole walls, chip & glenoid."""
    W = H = 1024
    x = np.linspace(0, 1, W, dtype=np.float32)[None, :]
    z = np.linspace(0, 1, H, dtype=np.float32)[:, None]
    cell = fbm(W, H, [(26, 26, 0.5), (52, 52, 0.3), (104, 104, 0.2)], 4001)
    pores = smoothstep(0.45, 0.62, cell)
    fine = fbm(W, H, [(90, 90, 0.5), (180, 180, 0.5)], 4002)
    base_dark = np.array([30, 21, 14], dtype=np.float32)
    base_mid = np.array([68, 49, 32], dtype=np.float32)
    base_light = np.array([118, 92, 62], dtype=np.float32)
    # Only the micro-normal map is embedded in the GLB (hole interior uses a dark matte BSDF);
    # albedo/roughness variants are intentionally not generated to avoid unused assets.
    height = 0.55 * pores + 0.30 * fine - 0.25 * cell
    save_rgb("bone_si_porous_normal.png", normal_from_height(blur(height, 0.8), 8.0))


def make_wood():
    W = H = 1024
    u = np.linspace(0, 1, W, dtype=np.float32)[None, :]
    v = np.linspace(0, 1, H, dtype=np.float32)[:, None]
    g1 = fbm(W, H, [(24, 3, 0.5), (64, 6, 0.3), (130, 12, 0.2)], 2001)
    g2 = fbm(W, H, [(80, 4, 0.6), (160, 8, 0.4)], 2002)
    rings = 0.5 + 0.5 * np.sin(2 * math.pi * (u * 4.0 + 0.35 * g1 + 0.10 * np.sin(v * 10.0)))
    n = fbm(W, H, [(8, 5, 0.5), (20, 12, 0.3), (60, 30, 0.2)], 2003)
    dark = np.array([42, 31, 21], dtype=np.float32)
    mid = np.array([92, 66, 42], dtype=np.float32)
    light = np.array([132, 98, 64], dtype=np.float32)
    m = np.clip(0.25 + 0.50 * g1 + 0.20 * rings + 0.15 * n, 0, 1)
    alb = dark[None, None, :] * (1 - m[..., None]) + mid[None, None, :] * m[..., None]
    hi = smoothstep(0.58, 0.86, g2)
    alb = alb * (1 - 0.25 * hi[..., None]) + light[None, None, :] * (0.25 * hi[..., None])
    crack = smoothstep(0.84, 0.92, fbm(W, H, [(24, 4, 1.0)], 2004))
    alb *= (1 - 0.35 * crack[..., None])
    save_rgb("haft_wood_albedo.png", alb)
    rough = np.clip(0.64 + 0.18 * (g1 - 0.5) + 0.12 * crack + 0.08 * (n - 0.5), 0.44, 0.90)
    save_gray("haft_wood_rough.png", rough)
    height = 0.60 * g1 + 0.25 * rings + 0.22 * g2 - 0.28 * crack
    save_rgb("haft_wood_normal.png", normal_from_height(blur(height, 0.9), 6.0))


def make_rattan():
    W = H = 1024
    u = np.linspace(0, 1, W, dtype=np.float32)[None, :]
    v = np.linspace(0, 1, H, dtype=np.float32)[:, None]
    n1 = fbm(W, H, [(8, 8, 0.5), (20, 20, 0.3), (50, 50, 0.2)], 3001)
    n2 = fbm(W, H, [(40, 6, 0.5), (100, 12, 0.5)], 3002)
    # braided diagonal fibre bands (rope-like)
    band = 0.5 + 0.5 * np.sin(2 * math.pi * (u * 5.0 + v * 2.0 + 0.4 * n1))
    band2 = 0.5 + 0.5 * np.sin(2 * math.pi * (u * 5.0 - v * 2.0 + 1.1 + 0.3 * n1))
    weave = np.maximum(band, band2) ** 0.75
    fibre = 0.5 + 0.5 * np.sin(2 * math.pi * (v * 24.0 + 0.8 * n2))
    dark = np.array([24, 20, 15], dtype=np.float32)
    mid = np.array([78, 65, 50], dtype=np.float32)
    light = np.array([148, 128, 100], dtype=np.float32)
    m = np.clip(0.15 + 0.60 * weave + 0.22 * fibre + 0.16 * n1, 0, 1)
    alb = dark[None, None, :] * (1 - m[..., None]) + mid[None, None, :] * m[..., None]
    hi = smoothstep(0.52, 0.86, weave)
    alb = alb * (1 - 0.52 * hi[..., None]) + light[None, None, :] * (0.52 * hi[..., None])
    alb *= (0.86 + 0.26 * n1[..., None])
    # dark fibre grooves between braids
    groove = smoothstep(0.42, 0.04, weave)
    alb *= (1 - 0.62 * groove[..., None])
    save_rgb("rattan_albedo.png", alb)
    rough = np.clip(0.66 + 0.18 * (1 - weave) + 0.10 * (n1 - 0.5) - 0.06 * fibre, 0.48, 0.93)
    save_gray("rattan_rough.png", rough)
    height = 0.55 * weave + 0.25 * fibre + 0.20 * n2
    save_rgb("rattan_normal.png", normal_from_height(blur(height, 0.8), 12.0))


if __name__ == "__main__":
    make_bone()
    make_porous()
    make_wood()
    make_rattan()
    print("TEXTURES OK ->", TEX)
