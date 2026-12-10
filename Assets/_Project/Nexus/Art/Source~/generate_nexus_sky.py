"""Panorama langit Nexus (equirectangular 4096x2048). Butuh numpy dan Pillow.
Noise dihitung di arah 3D pada bola, jadi tidak ada sambungan di tepi maupun jepitan di kutub."""
import os
import numpy as np
from PIL import Image

W, H = 4096, 2048
rng = np.random.default_rng(11)
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Textures", "T_Nexus_Sky.jpg")


def directions(w, h):
    lon = (np.arange(w) + 0.5) / w * 2 * np.pi
    lat = np.pi / 2 - (np.arange(h) + 0.5) / h * np.pi
    lon, lat = np.meshgrid(lon, lat)
    return np.stack([np.cos(lat) * np.sin(lon), np.sin(lat), np.cos(lat) * np.cos(lon)], -1).astype(np.float32)


def noise(p, lattice):
    n = lattice.shape[0]
    i = np.floor(p).astype(int)
    f = p - i
    f = f * f * (3 - 2 * f)
    out = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (f[..., 0] if dx else 1 - f[..., 0]) * (f[..., 1] if dy else 1 - f[..., 1]) * (f[..., 2] if dz else 1 - f[..., 2])
                out = out + w * lattice[(i[..., 0] + dx) % n, (i[..., 1] + dy) % n, (i[..., 2] + dz) % n]
    return out


def fbm(d, scale, octaves, seed):
    r = np.random.default_rng(seed)
    total, amp, norm = 0, 1.0, 0
    for o in range(octaves):
        total = total + amp * noise(d * scale * 2 ** o + 40 + o * 7.3, r.random((32, 32, 32), dtype=np.float32))
        norm += amp
        amp *= 0.52
    return total / norm


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def rgb(h):
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255


d = directions(W // 2, H // 2)
warp = np.stack([fbm(d, 1.6, 4, s) for s in (1, 2, 3)], -1) - 0.5
q = d + warp * 0.9
cloud = fbm(q, 1.9, 6, 4)
dust = fbm(q, 3.4, 6, 5)
hue = fbm(d, 1.1, 3, 6)

# Pita galaksi miring: nebula terkumpul di sana, sisanya tetap gelap dan tenang.
axis = np.array([0.42, 0.86, 0.28], np.float32)
axis /= np.linalg.norm(axis)
band = np.exp(-((d @ axis + (dust - 0.5) * 0.5) / 0.34) ** 2)

up = d[..., 1]
img = rgb("0B0912") + (rgb("1B1530") - rgb("0B0912")) * (np.exp(-(up / 0.45) ** 2))[..., None]
glow = smooth(0.42, 0.78, cloud) * (0.25 + 0.95 * band)
tint = rgb("5A3FA0") * (1 - hue[..., None]) + rgb("2C4F9A") * hue[..., None]
img = img + tint * glow[..., None] * 0.85
img = img + rgb("B86A8E") * (smooth(0.56, 0.84, cloud) * band)[..., None] * 0.38
img = img + rgb("E8C77A") * (smooth(0.64, 0.9, cloud) * band ** 2)[..., None] * 0.35
img = img * (1 - 0.62 * smooth(0.5, 0.72, dust) * band)[..., None]

full = np.asarray(Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC), np.float32) / 255
full = full + rng.normal(0, 0.006, (H, W, 1))  # dither: mencegah garis-garis gradasi di area gelap
density = np.asarray(Image.fromarray((band * 255).astype(np.uint8)).resize((W, H)), np.float32) / 255

colors = np.array([rgb("FFFFFF"), rgb("CFDCFF"), rgb("FFE3B0"), rgb("D9C8FF")])
for _ in range(9000):
    v = rng.normal(size=3)
    v /= np.linalg.norm(v)
    x = (np.arctan2(v[0], v[2]) / (2 * np.pi)) % 1 * W
    y = (np.pi / 2 - np.arcsin(v[1])) / np.pi * H
    if rng.random() > 0.35 + 0.65 * density[min(H - 1, int(y)), int(x) % W]:
        continue
    mag = rng.random() ** 7
    sigma = 0.7 + 1.5 * mag
    stretch = 1 / max(0.12, np.sqrt(1 - v[1] ** 2))  # dekat kutub bintang dilebarkan agar tetap bulat di bola
    rx, ry = int(np.ceil(sigma * 3 * stretch)), int(np.ceil(sigma * 3))
    xs, ys = np.arange(int(x) - rx, int(x) + rx + 1), np.arange(max(0, int(y) - ry), min(H, int(y) + ry + 1))
    g = np.exp(-((xs - x) / stretch) ** 2 / (2 * sigma ** 2))[None] * np.exp(-(ys - y) ** 2 / (2 * sigma ** 2))[:, None]
    full[np.ix_(ys, xs % W)] += g[..., None] * colors[rng.integers(4)] * (0.28 + 0.9 * mag)

Image.fromarray((np.clip(full, 0, 1) * 255).astype(np.uint8)).save(OUT, quality=93)
print(os.path.getsize(OUT) // 1024, "KB")
