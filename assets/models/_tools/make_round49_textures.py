# -*- coding: utf-8 -*-
"""生成 R49 七件展品优化版使用的轻量 PBR 贴图（512×512，固定随机种子，可重复生成）。
输出目录由第一个参数指定；GLB 导出时由 Blender 打包进文件，不覆盖原资产。
"""
from __future__ import annotations
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

SIZE = 512
rng = np.random.default_rng(20261231)
out = Path(sys.argv[1] if len(sys.argv) > 1 else "nb9_tex49")
out.mkdir(parents=True, exist_ok=True)


def smooth_noise(size: int, cells: int, seed: int) -> np.ndarray:
    r = np.random.default_rng(seed)
    low = r.random((cells, cells)).astype(np.float32)
    img = Image.fromarray((low * 255).astype(np.uint8), mode="L").resize((size, size), Image.BICUBIC)
    return np.asarray(img, dtype=np.float32) / 255.0


def fbm(size: int, seed: int, octaves=(4, 8, 16, 32), weights=(0.45, 0.25, 0.2, 0.1)) -> np.ndarray:
    acc = np.zeros((size, size), dtype=np.float32)
    for i, (c, w) in enumerate(zip(octaves, weights)):
        acc += smooth_noise(size, c, seed + i * 17) * w
    acc -= acc.min()
    acc /= max(1e-6, acc.max())
    return acc


def save_rgb(arr: np.ndarray, name: str):
    a = np.clip(arr, 0.0, 1.0)
    Image.fromarray((a * 255).astype(np.uint8), mode="RGB").save(out / name)


def save_gray(arr: np.ndarray, name: str):
    a = np.clip(arr, 0.0, 1.0)
    Image.fromarray((a * 255).astype(np.uint8), mode="L").save(out / name)


def normal_from_height(h: np.ndarray, strength: float = 2.0) -> np.ndarray:
    gy, gx = np.gradient(h.astype(np.float32))
    nx = -gx * strength
    ny = -gy * strength
    nz = np.ones_like(nx)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    return np.stack([(nx / l) * 0.5 + 0.5, (ny / l) * 0.5 + 0.5, (nz / l) * 0.5 + 0.5], axis=-1)


def crackle_mask(size: int, lines: int = 90, seed: int = 1) -> np.ndarray:
    r = np.random.default_rng(seed)
    img = np.zeros((size, size), dtype=np.float32)
    for _ in range(lines):
        x, y = r.integers(0, size, 2)
        ang = r.random() * 2 * np.pi
        for _step in range(r.integers(25, 95)):
            ang += r.normal(0, 0.35)
            x = int(x + np.cos(ang) * 2) % size
            y = int(y + np.sin(ang) * 2) % size
            img[y, x] = 1.0
            if r.random() < 0.35:
                img[(y + 1) % size, x] = 1.0
    blur = np.asarray(Image.fromarray((img * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(0.6)), dtype=np.float32) / 255.0
    return np.clip(blur * 2.2, 0, 1)


# ---------------- 青瓷釉 ----------------
n1 = fbm(SIZE, 11)
n2 = fbm(SIZE, 47, octaves=(6, 12, 24), weights=(0.5, 0.3, 0.2))
crack = crackle_mask(SIZE, 110, 7)
base = np.array([0.47, 0.66, 0.55], dtype=np.float32)
light = np.array([0.67, 0.80, 0.71], dtype=np.float32)
dark = np.array([0.30, 0.47, 0.40], dtype=np.float32)
t = np.clip(n1 * 0.7 + n2 * 0.3, 0, 1)[..., None]
alb = base[None, None, :] * (1 - t) + light[None, None, :] * t
alb = alb * (1 - 0.10 * crack[..., None]) + dark[None, None, :] * (0.10 * crack[..., None])
save_rgb(alb, "celadon_albedo.png")
rough = 0.18 + 0.13 * fbm(SIZE, 27) + 0.07 * crack
save_gray(rough, "celadon_rough.png")
height = fbm(SIZE, 63, octaves=(16, 32, 64), weights=(0.4, 0.35, 0.25)) * 0.7 + crack * 0.3
save_rgb(normal_from_height(height, 1.6), "celadon_normal.png")

# ---------------- 青铜锈（深褐绿） ----------------
n1 = fbm(SIZE, 101)
n2 = fbm(SIZE, 133, octaves=(8, 16, 32), weights=(0.5, 0.3, 0.2))
c1 = np.array([0.36, 0.30, 0.18], dtype=np.float32)   # 深青铜
c2 = np.array([0.24, 0.36, 0.28], dtype=np.float32)   # 铜绿
c3 = np.array([0.52, 0.42, 0.24], dtype=np.float32)   # 磨亮
m1 = np.clip((n1 - 0.48) * 4.0, 0, 1)
m2 = np.clip((n2 - 0.55) * 3.0, 0, 1)
alb = c1[None, None, :] * (1 - m1[..., None]) + c3[None, None, :] * m1[..., None]
alb = alb * (1 - 0.55 * m2[..., None]) + c2[None, None, :] * (0.55 * m2[..., None])
save_rgb(alb, "bronze_albedo.png")
rough = 0.34 + 0.22 * n2 + 0.12 * m2
save_gray(rough, "bronze_rough.png")
save_rgb(normal_from_height(fbm(SIZE, 177), 2.2), "bronze_normal.png")

# ---------------- 夹炭陶 ----------------
n1 = fbm(SIZE, 201)
fine = np.random.default_rng(202).random((SIZE, SIZE)).astype(np.float32)
fine = np.asarray(Image.fromarray((fine * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(0.5)), dtype=np.float32) / 255.0
base = np.array([0.67, 0.59, 0.47], dtype=np.float32)
dark = np.array([0.45, 0.37, 0.27], dtype=np.float32)
light = np.array([0.80, 0.72, 0.59], dtype=np.float32)
t = np.clip(n1 * 0.8 + fine * 0.2, 0, 1)[..., None]
alb = base[None, None, :] * (1 - t) + light[None, None, :] * t
speck = (fine > 0.86).astype(np.float32)[..., None]
alb = alb * (1 - 0.35 * speck) + dark[None, None, :] * (0.35 * speck)
save_rgb(alb, "pottery_albedo.png")
save_gray(0.78 + 0.16 * fine, "pottery_rough.png")
save_rgb(normal_from_height(fine * 0.6 + n1 * 0.4, 2.8), "pottery_normal.png")

# ---------------- 竹根包浆 ----------------
# 纵向细纤维 + 轻微色差（避免斑驳皮面感）
x = np.linspace(0, 1, SIZE, dtype=np.float32)[None, :]
y = np.linspace(0, 1, SIZE, dtype=np.float32)[:, None]
fib = np.zeros((SIZE, SIZE), dtype=np.float32)
for k in range(10):
    f = 22.0 + k * 13.0
    fib += (1.0 / (k + 1)) * np.sin(x * 2 * np.pi * f + 0.6 * np.sin(y * 6.0 + k))
fib = (fib - fib.min()) / (fib.max() - fib.min())
n1 = fbm(SIZE, 307)
base = np.array([0.57, 0.40, 0.21], dtype=np.float32)
dark = np.array([0.42, 0.28, 0.13], dtype=np.float32)
light = np.array([0.68, 0.50, 0.27], dtype=np.float32)
t = np.clip(fib * 0.32 + n1 * 0.20, 0, 1)[..., None]
alb = base[None, None, :] * (1 - t) + (dark[None, None, :] * 0.5 + light[None, None, :] * 0.5) * t
save_rgb(alb, "bamboo_albedo.png")
save_gray(0.36 + 0.12 * n1 + 0.08 * fib, "bamboo_rough.png")
save_rgb(normal_from_height(fib * 0.6 + n1 * 0.2, 1.4), "bamboo_normal.png")

# ---------------- 素色补充 ----------------
alb = np.ones((64, 64, 3), dtype=np.float32) * np.array([0.78, 0.78, 0.76], dtype=np.float32)
save_rgb(alb, "silver_albedo.png")
save_gray(np.ones((64, 64), dtype=np.float32) * 0.16, "silver_rough.png")
alb = np.ones((64, 64, 3), dtype=np.float32) * np.array([0.09, 0.07, 0.05], dtype=np.float32)
save_rgb(alb, "dark_albedo.png")
alb = np.ones((64, 64, 3), dtype=np.float32) * np.array([0.34, 0.22, 0.11], dtype=np.float32)
save_rgb(alb, "bamboo_dark_albedo.png")
alb = np.ones((64, 64, 3), dtype=np.float32) * np.array([0.38, 0.22, 0.13], dtype=np.float32)
save_rgb(alb, "lingzhi_albedo.png")
print("textures written to", out)
