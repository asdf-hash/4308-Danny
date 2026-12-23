#!/usr/bin/env python3
"""Paints the low-poly mountain panorama for the SkiSafe/Sky Mountains skybox (our own work: no downloads, no licence)
into Assets/Personal/Textures/Sky/mountains.png. A real faceted height field is ray-cast from the middle, so ridges
overlap and are lit properly. The strip covers 180 degrees (used twice round the sky, wraps) and elevations
ELEV_LO..ELEV_HI; centre = straight up the slope (+Z). Alpha = mountain, clear = sky.
Run: python3 Tools/textures/make_mountain_sky.py [out.png] [width]"""
import os, sys
import numpy as np
from PIL import Image

OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "../../Assets/Personal/Textures/Sky/mountains.png")
W = int(sys.argv[2]) if len(sys.argv) > 2 else 4096
H = W // 4
SS = 2
ELEV_LO, ELEV_HI = -10.0, 35.0      # keep in step with SkyMountains.shader
CELL = 0.27                         # facet size
SUN_RIGHT, SUN_UP, SUN_BACK = np.array([0.72, 0.56, 0.41])           # from the right and behind the viewer, wherever they look
rng = np.random.default_rng(11)

# (azimuth from the centre, distance, summit elevation, steepness): the hand-placed view up the trail
PEAKS = [(4, 11, 17.4, 1.35), (-7.5, 12, 15.2, 1.25), (13, 10.5, 14.8, 1.3), (-15.5, 10, 16.2, 1.3),
         (-2.5, 17, 14.2, 1.1), (9, 18, 14.4, 1.1), (-11.5, 18, 14.0, 1.1), (22, 12, 16.6, 1.3)]
a = 31.0
while a < 157:                      # the rest of the half circle, at random
    PEAKS.append((a, rng.uniform(10, 13), rng.uniform(13.5, 17), rng.uniform(1.2, 1.4)))
    PEAKS.append((a + 4.5, rng.uniform(16, 19), rng.uniform(12.5, 14.5), 1.1))
    a += rng.uniform(8, 11)
PEAKS += [(p[0] + 180,) + p[1:] for p in PEAKS]                      # both half circles alike: the ends meet
SPURS = [(rng.integers(3, 6), rng.uniform(0, 6.28)) for _ in PEAKS]


def value_noise(x, y, seed):
    g = np.random.default_rng(seed).random((256, 256))
    xi, yi = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = x - xi, y - yi
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    p = lambda i, j: g[(yi + j) & 255, (xi + i) & 255]
    return (p(0, 0) * (1 - fx) + p(1, 0) * fx) * (1 - fy) + (p(0, 1) * (1 - fx) + p(1, 1) * fx) * fy


def height(x, z):
    h = np.full(x.shape, .2)
    for (az, d, el, steep), (n, ph) in zip(PEAKS, SPURS):
        t = np.radians(az)
        dx, dz = x - d * np.sin(t), z - d * np.cos(t)
        r = np.hypot(dx, dz)
        spur = 1 + .28 * np.cos(n * np.arctan2(dz, dx) + ph)            # ridges running down from the summit
        h = np.maximum(h, d * np.tan(np.radians(el)) - steep * r * spur * (1 - .06 * np.minimum(r, 8)))
    return h + .4 * (value_noise(x * .9, z * .9, 1) - .5) + .32 * (value_noise(x * 2.1, z * 2.1, 2) - .5)


# the height field as a grid of flat triangles
R = 24.0
N = int(2 * R / CELL) + 2
gx, gz = np.meshgrid(np.arange(N) * CELL - R, np.arange(N) * CELL - R)
j = np.random.default_rng(5)
G = height(gx + j.uniform(-.1, .1, gx.shape), gz + j.uniform(-.1, .1, gz.shape))
TINT = j.uniform(-1, 1, (N, N, 2))


def sample(x, z):
    """height, normal, facet random number at (x, z)"""
    u, v = (x + R) / CELL, (z + R) / CELL
    i, k = np.clip(u.astype(int), 0, N - 2), np.clip(v.astype(int), 0, N - 2)
    fu, fv = u - i, v - k
    h00, h10, h01, h11 = G[k, i], G[k, i + 1], G[k + 1, i], G[k + 1, i + 1]
    low = fu + fv < 1
    sx = np.where(low, h10 - h00, h11 - h01); sz = np.where(low, h01 - h00, h11 - h10)
    h = np.where(low, h00 + sx * fu + sz * fv, h11 - sx * (1 - fu) - sz * (1 - fv))
    n = np.stack([-sx / CELL, np.ones_like(h), -sz / CELL], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return h, n, TINT[k, i, low.astype(int)]


def rgb(*c): return np.array(c, float) / 255


SNOW_LIT, SNOW_MID, SNOW_DARK = rgb(255, 255, 255), rgb(214, 228, 250), rgb(158, 182, 228)
ROCK_LIT, ROCK_MID, ROCK_DARK = rgb(150, 162, 196), rgb(118, 130, 172), rgb(88, 100, 148)
HAZE = rgb(190, 216, 246)


def shade(x, z, n, rnd, dist, up):
    """up = elevation in degrees this pixel shows"""
    right = (n[..., 0] * z - n[..., 2] * x) / dist; back = -(n[..., 0] * x + n[..., 2] * z) / dist
    lit = (right * SUN_RIGHT + n[..., 1] * SUN_UP + back * SUN_BACK) + rnd * .05
    band = np.where(lit > .62, 0, np.where(lit > .34, 1, 2))
    snow = np.stack([SNOW_LIT, SNOW_MID, SNOW_DARK])[band]
    rock = np.stack([ROCK_LIT, ROCK_MID, ROCK_DARK])[band]
    is_snow = (up + rnd * 1.3 + (n[..., 1] - .72) * 9) > 10.9     # snow line by how high it looks
    c = np.where(is_snow[..., None], snow, rock) * (1 + rnd * .025)[..., None]
    far = np.clip((dist - 8) / 14, 0, 1) * .5 + np.clip((11 - up) / 9, 0, 1) * .45
    far = np.maximum(far, np.clip((8 - up) / 5, 0, 1))                  # the feet melt into the haze
    return c * (1 - far[..., None]) + HAZE * far[..., None]


w, hh = W * SS, H * SS
elev = np.tan(np.radians(ELEV_HI - (np.arange(hh) + .5) / hh * (ELEV_HI - ELEV_LO)))    # row -> slope, falling
up = np.degrees(np.arctan(elev))
steps = np.arange(4.5, 21.0, .006)
img = np.zeros((hh, w, 4), np.float32)
WRAP = 20.0
for c0 in range(0, w, 256):
    az = -90 + (np.arange(c0, min(c0 + 256, w)) + .5) / w * 180
    s = np.clip((az - (90 - WRAP)) / WRAP, 0, 1)                        # the last degrees blend into the first ones
    X = np.sin(np.radians(az))[:, None] * steps; Z = np.cos(np.radians(az))[:, None] * steps
    ha = sample(X, Z)[0]; hb = sample(-X, -Z)[0]
    hs = ha * (1 - s[:, None]) + hb * s[:, None]
    top = np.maximum.accumulate(hs / steps, 1)
    for i in range(len(az)):
        hit = np.searchsorted(top[i], elev, side="left")               # first distance that covers this row
        ok = hit < len(steps)
        k = hit[ok]; x, z, d = X[i, k], Z[i, k], steps[k]
        _, na, ra = sample(x, z)
        col = shade(x, z, na, ra, d, up[ok])
        if s[i] > 0:
            _, nb, rb = sample(-x, -z)
            col = col * (1 - s[i]) + shade(-x, -z, nb, rb, d, up[ok]) * s[i]
        img[ok, c0 + i, :3] = np.clip(col, 0, 1); img[ok, c0 + i, 3] = 1

img[..., :3] *= img[..., 3:]
img = img.reshape(H, SS, W, SS, 4).mean((1, 3))
al = img[..., 3:]
rgbs = np.where(al > 0, img[..., :3] / np.maximum(al, 1e-4), HAZE)      # clear texels keep a sky colour: no dark fringe
os.makedirs(os.path.dirname(os.path.abspath(OUT)), exist_ok=True)
Image.fromarray((np.concatenate([rgbs, al], 2) * 255 + .5).astype(np.uint8), "RGBA").save(OUT)
print("ok", OUT, W, "x", H)
