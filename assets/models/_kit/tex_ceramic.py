"""陶瓷类贴图生成（青釉 / 褐彩 / 绞胎共用一套分母函数）。

用法：
    python tex_ceramic.py --out <dir> --prefix celadon_mise_bowl --color 7E9C86 --crack 0.6
"""
import argparse
import os
import numpy as np
from PIL import Image

SIZE = 2048


def smooth_noise(size, cells, rng):
    small = rng.random((cells, cells)).astype(np.float32)
    img = Image.fromarray((small * 255).astype(np.uint8))
    img = img.resize((size, size), Image.BICUBIC)
    return np.asarray(img, dtype=np.float32) / 255.0


def fbm(size, cells, octaves=5, gain=0.5, rng=None):
    rng = rng or np.random.default_rng(7)
    total = np.zeros((size, size), dtype=np.float32)
    amp, norm = 1.0, 0.0
    for _ in range(octaves):
        total += smooth_noise(size, cells, rng) * amp
        norm += amp
        amp *= gain
        cells *= 2
    return total / norm


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0 + 1e-8), 0, 1)
    return t * t * (3 - 2 * t)


def hex_rgb(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], dtype=np.float32)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--prefix", required=True)
    ap.add_argument("--color", default="7E9C86")
    ap.add_argument("--color2", default="9DBBA4")
    ap.add_argument("--crack", type=float, default=0.55)
    ap.add_argument("--seed", type=int, default=11)
    args = ap.parse_args()

    os.makedirs(args.out, exist_ok=True)
    rng = np.random.default_rng(args.seed)

    base = hex_rgb(args.color)
    lite = hex_rgb(args.color2)

    big = fbm(SIZE, 3, 4, rng=rng)
    mid = fbm(SIZE, 10, 5, rng=rng)
    fine = fbm(SIZE, 60, 4, rng=rng)

    t = np.clip(big * 0.7 + mid * 0.3, 0, 1)
    albedo = base[None, None, :] * (1 - t)[..., None] + lite[None, None, :] * t[..., None]

    # 积釉：凹处偏深偏饱和
    pool = smoothstep(0.55, 0.25, mid)
    albedo *= (1 - 0.18 * pool)[..., None]

    # 开片：两条等值线叠加成网
    f1 = fbm(SIZE, 26, 4, rng=rng)
    f2 = fbm(SIZE, 47, 4, rng=rng)
    c1 = smoothstep(0.012, 0.0, np.abs(f1 - 0.5))
    c2 = smoothstep(0.010, 0.0, np.abs(f2 - 0.5))
    crack = np.clip((c1 + c2 * 0.8) * args.crack, 0, 1)
    albedo *= (1 - 0.35 * crack)[..., None]

    rough = 0.14 + 0.10 * mid + 0.28 * crack + 0.04 * fine
    rough = np.clip(rough, 0.05, 0.9)
    metal = np.zeros((SIZE, SIZE), dtype=np.float32)

    pits = fbm(SIZE, 260, 2, rng=rng)
    height = 0.45 * fine + 0.35 * pits - 0.25 * crack
    gy, gx = np.gradient(height)
    strength = 1.1
    nx, ny = -gx * strength, -gy * strength
    nz = np.ones_like(nx)
    L = np.sqrt(nx * nx + ny * ny + nz * nz)
    normal = np.stack([nx / L * 0.5 + 0.5, ny / L * 0.5 + 0.5, nz / L * 0.5 + 0.5], axis=-1)

    def save_rgb(arr, name):
        Image.fromarray((np.clip(arr, 0, 1) * 255).astype(np.uint8)).save(
            os.path.join(args.out, name))

    def save_gray(arr, name):
        a = (np.clip(arr, 0, 1) * 255).astype(np.uint8)
        save_rgb(np.stack([a, a, a], axis=-1), name)

    save_rgb(albedo, args.prefix + "_albedo.png")
    save_gray(rough, args.prefix + "_rough.png")
    save_gray(metal, args.prefix + "_metal.png")
    save_rgb(normal, args.prefix + "_normal.png")
    print("TEX_OK", args.out, args.prefix)


if __name__ == "__main__":
    main()