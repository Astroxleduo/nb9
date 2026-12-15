"""按材质类型生成四张 PBR 贴图。

python texgen.py --type celadon --prefix celadon_mise_bowl --out <textures目录> --size 2048
"""
import argparse
import os
import numpy as np
from PIL import Image

PRESETS = {
    "celadon": dict(base=["#6C8C71", "#7E9A83"], accent=["#5C7563", "#8FAF96"],
                    accent_cover=0.30, rough=(0.10, 0.26), metal=(0.0, 0.06),
                    normal=1.0, pattern="crackle"),
    "changsha": dict(base=["#B9AE7E", "#A79A6B"], accent=["#6B4326", "#8A5A32"],
                     accent_cover=0.22, rough=(0.24, 0.42), metal=(0.0, 0.05),
                     normal=1.1, pattern="paint"),
    "bronze": dict(base=["#7E6238", "#A07C46"], accent=["#5F7259", "#54696B"],
                   accent_cover=0.14, rough=(0.22, 0.62), metal=(0.30, 0.95),
                   normal=1.4, pattern="patina"),
    "silver": dict(base=["#B9BDC2", "#D3D6DA"], accent=["#6E7377", "#8A8F94"],
                   accent_cover=0.18, rough=(0.16, 0.48), metal=(0.55, 1.0),
                   normal=1.2, pattern="patina"),
    "bamboo": dict(base=["#A2854F", "#B08F5C"], accent=["#6D5637", "#7E6440"],
                   accent_cover=0.26, rough=(0.42, 0.72), metal=(0.0, 0.03),
                   normal=1.3, pattern="grain"),
    "wood": dict(base=["#8A6B4A", "#7A5D3F"], accent=["#5E4530", "#6E5340"],
                 accent_cover=0.28, rough=(0.60, 0.86), metal=(0.0, 0.02),
                 normal=1.5, pattern="grain"),
    "pottery": dict(base=["#B9A48C", "#A99479"], accent=["#8B7B66", "#7A6A58"],
                    accent_cover=0.32, rough=(0.68, 0.90), metal=(0.0, 0.02),
                    normal=1.6, pattern="clay"),
    "lacquer": dict(base=["#A5231F", "#8E1C19"], accent=["#D4AF37", "#7A5A3C"],
                    accent_cover=0.20, rough=(0.18, 0.40), metal=(0.10, 0.75),
                    normal=1.0, pattern="paint"),
}


def hex_rgb(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], dtype=np.float32)


def smooth_noise(size, cells, rng):
    small = rng.random((cells, cells)).astype(np.float32)
    img = Image.fromarray((small * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC)
    return np.asarray(img, dtype=np.float32) / 255.0


def fbm(size, cells, octaves, rng, gain=0.5):
    total = np.zeros((size, size), dtype=np.float32)
    amp, norm, c = 1.0, 0.0, cells
    for _ in range(octaves):
        total += smooth_noise(size, c, rng) * amp
        norm += amp
        amp *= gain
        c = min(c * 2, size)
    return total / norm


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a + 1e-8), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def make(kind, size, seed):
    p = PRESETS[kind]
    rng = np.random.default_rng(seed)
    big = fbm(size, 3, 4, rng)
    mid = fbm(size, 9, 5, rng)
    fine = fbm(size, 48, 4, rng)
    grain = fbm(size, 220, 3, rng)

    c0, c1 = hex_rgb(p["base"][0]), hex_rgb(p["base"][1])
    t = np.clip(big * 0.7 + mid * 0.3, 0, 1)[..., None]
    albedo = c0[None, None, :] * (1 - t) + c1[None, None, :] * t

    a0, a1 = hex_rgb(p["accent"][0]), hex_rgb(p["accent"][1])
    field = fbm(size, 6, 5, rng) * 0.65 + fbm(size, 18, 4, rng) * 0.35
    cov = p["accent_cover"]
    mask = smoothstep(1.0 - cov - 0.06, 1.0 - cov + 0.04, field)
    sel = smoothstep(0.35, 0.65, fbm(size, 12, 3, rng))[..., None]
    acol = a0[None, None, :] * (1 - sel) + a1[None, None, :] * sel
    albedo = albedo * (1 - mask[..., None] * 0.85) + acol * mask[..., None] * 0.85

    pat = p["pattern"]
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)

    if pat == "grain":
        lines = np.sin((xx * 0.20 + fbm(size, 20, 3, rng) * 26.0))
        g = smoothstep(0.55, 0.95, np.abs(lines))
        albedo *= (1 - 0.18 * g)[..., None]
        rough_extra = 0.10 * g
    elif pat == "crackle":
        cells = fbm(size, 30, 4, rng)
        edge = smoothstep(0.02, 0.0, np.abs(cells - 0.5) - 0.012)
        albedo *= (1 - 0.22 * edge)[..., None]
        rough_extra = 0.06 * edge
    elif pat == "clay":
        pits = smoothstep(0.72, 0.95, fbm(size, 160, 2, rng))
        albedo *= (1 - 0.14 * pits)[..., None]
        rough_extra = 0.05 * pits
    elif pat == "paint":
        strokes = np.sin(yy * 0.12 + fbm(size, 8, 3, rng) * 12.0) * 0.5 + 0.5
        brush = smoothstep(0.80, 1.0, strokes) * smoothstep(0.5, 0.9, fine)
        albedo *= (1 - 0.10 * brush)[..., None]
        rough_extra = 0.05 * brush
    else:  # patina
        pits = smoothstep(0.70, 0.94, fbm(size, 140, 2, rng))
        albedo *= (1 - 0.16 * pits)[..., None]
        rough_extra = 0.08 * pits

    crev = smoothstep(0.34, 0.0, grain)
    albedo *= (1 - 0.15 * crev)[..., None]

    lo, hi = p["rough"]
    rough = lo + (hi - lo) * (0.55 * mid + 0.45 * fine) + rough_extra
    rough = np.clip(rough + mask * 0.18, 0.04, 0.96)

    mlo, mhi = p["metal"]
    metal = mhi - (mhi - mlo) * (mask * 0.85 + crev * 0.15)
    metal = np.clip(metal, 0, 1)

    pits_h = fbm(size, 300, 2, rng)
    height = 0.45 * grain + 0.30 * fine + 0.25 * pits_h + 0.10 * crev
    if pat == "grain":
        height += 0.12 * np.sin(xx * 0.20 + big * 20.0)
    gy, gx = np.gradient(height)
    s = p["normal"]
    nx, ny, nz = -gx * s, -gy * s, np.ones_like(gx)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    normal = np.stack([nx / ln * 0.5 + 0.5, ny / ln * 0.5 + 0.5, nz / ln * 0.5 + 0.5], axis=-1)
    return np.clip(albedo, 0, 1), rough, metal, normal


def save(arr, path):
    Image.fromarray((np.clip(arr, 0, 1) * 255).astype(np.uint8)).save(path)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--type", default="celadon", choices=list(PRESETS))
    ap.add_argument("--prefix", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--size", type=int, default=2048)
    ap.add_argument("--seed", type=int, default=20261215)
    a = ap.parse_args()

    os.makedirs(a.out, exist_ok=True)
    alb, rou, met, nor = make(a.type, a.size, a.seed)
    save(alb, os.path.join(a.out, a.prefix + "_albedo.png"))
    save(np.stack([rou] * 3, -1), os.path.join(a.out, a.prefix + "_rough.png"))
    save(np.stack([met] * 3, -1), os.path.join(a.out, a.prefix + "_metal.png"))
    save(nor, os.path.join(a.out, a.prefix + "_normal.png"))
    print("TEX_OK", a.prefix, a.type, a.size)


if __name__ == "__main__":
    main()