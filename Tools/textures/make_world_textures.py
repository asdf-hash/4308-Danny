#!/usr/bin/env python3
"""Paints the cartoon world textures (our own work: no downloads, no licence) into
Assets/Personal/Textures/World/. Tiling ones wrap on all sides. Most are near-white detail that the material colour
tints (so palettes stay in the builders); door, window, view and tiles carry their own colours.
Run: python3 Tools/textures/make_world_textures.py [out dir]"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

N = 512
SS = 2                      # drawn at 2x, then reduced: clean anti-aliased edges
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "../../Assets/Personal/Textures/World")


def noise(cx, cy, seed, n=N):
    """Smooth value noise, cx x cy cells, wraps. 0..1"""
    g = np.random.default_rng(seed).random((cy, cx))
    x = np.arange(n) * cx / n; y = np.arange(n) * cy / n
    x0 = x.astype(int); y0 = y.astype(int)
    fx = x - x0; fy = (y - y0)[:, None]
    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy)
    a = g[y0][:, x0]; b = g[y0][:, (x0 + 1) % cx]
    c = g[(y0 + 1) % cy][:, x0]; d = g[(y0 + 1) % cy][:, (x0 + 1) % cx]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def step(v, edge, soft=0.03):
    return np.clip((v - edge) / soft + 0.5, 0, 1)


def grey(v):
    return np.repeat(np.clip(v, 0, 1)[..., None], 3, 2)


def tint(v, dark, light=(1, 1, 1)):
    """v 0..1 -> dark..light colour"""
    v = np.clip(v, 0, 1)[..., None]
    return np.array(dark) * (1 - v) + np.array(light) * v


def save(name, rgb):
    if isinstance(rgb, np.ndarray):
        rgb = Image.fromarray((np.clip(rgb, 0, 1) * 255 + 0.5).astype(np.uint8))
    rgb.save(os.path.join(OUT, name + ".png"), optimize=True)


def grain(seed, rings=9, knots=()):
    """Cartoon wood grain along x: a few crisp darker lines that bend round knots."""
    y = np.arange(N)[:, None] / N; x = np.arange(N)[None, :] / N
    f = y * rings + 0.9 * noise(3, 5, seed) + 0.25 * noise(8, 12, seed + 1)
    ring = np.zeros((N, N))
    for kx, ky, r in knots:
        dx = (x - kx + 0.5) % 1 - 0.5; dy = (y - ky + 0.5) % 1 - 0.5
        d = np.sqrt((dx * 0.55) ** 2 + dy ** 2) / r
        f = f + 1.6 * np.exp(-d * d) * np.sign(dy)
        ring = np.maximum(ring, np.where(d < 0.42, 1, 0) * 0.8 + np.where((d > 0.55) & (d < 0.68), 0.45, 0))
    t = np.abs((f % 1) - 0.5) * 2                       # 0 on a line
    broken = step(noise(7, 20, seed + 2), 0.38, 0.12)   # lines fade in and out
    line = (1 - step(t, 0.13, 0.1)) * broken
    tone = np.floor(noise(2, 7, seed + 3) * 3) / 3      # broad flat tones
    return line, tone, ring


def wood():
    line, tone, ring = grain(11, 8, [(0.27, 0.36, 0.09), (0.74, 0.8, 0.07)])
    return tint(1 - 0.5 * line - 0.12 * tone - 0.55 * ring, (0.42, 0.25, 0.14))


def planks():
    """4 boards, end joints staggered, nails, a dark gap with a light lip under it."""
    line, tone, ring = grain(23, 14, [(0.62, 0.13, 0.05), (0.2, 0.62, 0.045), (0.83, 0.88, 0.05)])
    v = 1 - 0.34 * line - 0.45 * ring
    B = N // 4
    joints = [90, 330, 200, 440]
    tones = [0.0, 0.12, 0.04, 0.16]
    for b in range(4):
        rows = slice(b * B, b * B + B)
        v[rows] -= tones[b]
        v[b * B:b * B + 7] = 0.12
        v[b * B + 7:b * B + 12] = np.minimum(1, v[b * B + 7:b * B + 12] + 0.14)
        for j in (joints[b],):
            for k in range(-2, 3): v[rows, (j + k) % N] = 0.15
            for side in (-16, 16):
                for ny in (0.28, 0.76):
                    yy, xx = np.mgrid[0:N, 0:N]
                    dx = (xx - j - side + N // 2) % N - N // 2; dy = yy - (b * B + ny * B)
                    v = np.where(dx * dx + dy * dy < 17, 0.2, v)
    return tint(v, (0.3, 0.17, 0.1))


def panel():
    """Painted sheet metal: 2 x 2 panels, bevelled seams, rivets, soft diagonal sheen bands."""
    y, x = np.mgrid[0:N, 0:N]
    v = np.full((N, N), 0.93)
    d = ((x + y) % N) / N
    v = np.where((d > 0.18) & (d < 0.32), 1.0, v); v = np.where((d > 0.36) & (d < 0.4), 1.0, v)
    P = N // 2
    ex = np.minimum(x % P, P - 1 - x % P); ey = np.minimum(y % P, P - 1 - y % P); e = np.minimum(ex, ey)
    v = np.where(e < 10, 0.84, v); v = np.where(e < 4, 0.5, v)
    for cy in range(28, P, 50):
        for cx in range(28, P, 50):
            if 40 < cx < P - 40 and 40 < cy < P - 40: continue
            dx = x % P - cx; dy = y % P - cy
            v = np.where((dx - 2) ** 2 + (dy - 2) ** 2 < 42, 0.66, v)
            v = np.where(dx ** 2 + dy ** 2 < 36, 1.0, v)
    return grey(v)


def steel():
    """Galvanised steel: big flat spangles of slightly different grey plus a few scratches."""
    rng = np.random.default_rng(5)
    pts = rng.random((70, 2)) * N; tone = rng.choice([0.93, 0.955, 0.98, 1.0], 70)
    y, x = np.mgrid[0:N, 0:N]
    best = np.full((N, N), 1e9); v = np.ones((N, N))
    for (px, py), t in zip(pts, tone):
        dx = np.abs(x - px); dx = np.minimum(dx, N - dx); dy = np.abs(y - py); dy = np.minimum(dy, N - dy)
        dd = dx + dy + 0.4 * np.maximum(dx, dy)
        v = np.where(dd < best, t, v); best = np.minimum(best, dd)
    s = 1 - step(np.abs((np.arange(N)[:, None] / N * 9 + 0.3 * noise(4, 3, 8)) % 1 - 0.5), 0.02, 0.02)
    return grey(v - 0.1 * s * step(noise(5, 9, 9), 0.6, 0.1))


def wrapped(draw_fn, bg):
    """Runs a PIL drawing on a 3x3 repeat so shapes over the edge wrap."""
    S = N * SS
    im = Image.new("RGB", (S, S), bg); d = ImageDraw.Draw(im)
    for oy in (-S, 0, S):
        for ox in (-S, 0, S): draw_fn(d, ox, oy, S)
    return im.resize((N, N), Image.LANCZOS)


def stone():
    """Rounded field stones in uneven courses with pale mortar, lit from the top left."""
    rng = np.random.default_rng(4)
    rows = []; y = 0.0
    for h in (0.2, 0.17, 0.23, 0.18, 0.22):
        cuts = np.cumsum(rng.uniform(0.7, 1.5, 4)); cuts = cuts / cuts[-1]; off = rng.random()
        rows.append((y, h, [((a + off), (b - a)) for a, b in zip(np.r_[0, cuts[:-1]], cuts)])); y += h
    tones = {}
    def draw(d, ox, oy, S):
        for r, (ry, h, cells) in enumerate(rows):
            for c, (cx, w) in enumerate(cells):
                k = tones.setdefault((r, c), (rng.choice([0.72, 0.8, 0.88, 0.95]), rng.uniform(-0.03, 0.03)))
                g = 9
                x0 = (cx % 1) * S + g + ox; y0 = ry * S + g + oy; x1 = x0 + w * S - 2 * g; y1 = y0 + h * S - 2 * g
                col = lambda m: tuple(int(255 * min(1, max(0, k[0] * m + s))) for s in (k[1], 0, -k[1]))
                R = 40
                d.rounded_rectangle((x0, y0, x1, y1), R, fill=col(0.72))
                d.rounded_rectangle((x0, y0, x1 - 10, y1 - 14), R, fill=col(1.0))
                d.rounded_rectangle((x0 + 22, y0 + 16, x0 + 22 + (x1 - x0) * 0.42, y0 + 30), 7, fill=col(1.12))
    return wrapped(draw, (108, 101, 95))


def tiles():
    """Terracotta floor tiles, 4 x 4 as before (0.5 m each)."""
    rng = np.random.default_rng(9); T = N * SS // 4
    pal = [(152, 112, 88), (164, 122, 96), (142, 104, 84), (172, 132, 104), (156, 118, 98)]
    pick = rng.integers(0, len(pal), (4, 4)); chip = rng.random((4, 4))
    def draw(d, ox, oy, S):
        for r in range(4):
            for c in range(4):
                b = np.array(pal[pick[r, c]]); x0 = c * T + ox + 7; y0 = r * T + oy + 7; x1 = x0 + T - 14; y1 = y0 + T - 14
                f = lambda m: tuple(int(min(255, v)) for v in b * m)
                d.rounded_rectangle((x0, y0, x1, y1), 16, fill=f(0.82))
                d.rounded_rectangle((x0, y0, x1 - 5, y1 - 6), 16, fill=f(1.0))
                if chip[r, c] > 0.45:
                    a = x0 + 30 + chip[r, c] * 60; d.line((a, y0 + 50, a + 60, y0 + 34), fill=f(1.12), width=9)
                    d.line((a + 14, y0 + 74, a + 46, y0 + 65), fill=f(1.12), width=7)
    return wrapped(draw, (118, 100, 88))


def plaster():
    """Hand-trowelled plaster: overlapping flat patches, very low contrast."""
    v = 0.95 + 0.05 * step(noise(5, 7, 31) * 0.7 + noise(13, 17, 32) * 0.3, 0.5, 0.04)
    v = v - 0.05 * step(noise(4, 9, 33) * 0.7 + noise(15, 19, 34) * 0.3, 0.62, 0.04)
    return tint((v - 0.8) / 0.2, (0.9, 0.885, 0.86))


def shingles():
    """Roof shingles: 6 offset courses, each with a shadow under its edge."""
    rng = np.random.default_rng(6); tone = rng.choice([0.72, 0.8, 0.88, 0.97], (6, 6))
    def draw(d, ox, oy, S):
        h = S / 6; w = S / 6
        for r in range(6):
            for c in range(6):
                x0 = (c + 0.5 * (r % 2)) * w + ox; y0 = r * h + oy; g = lambda m: (int(255 * tone[r, c] * m),) * 3
                d.rectangle((x0 + 4, y0, x0 + w - 4, y0 + h - 12), fill=g(1))
                d.rectangle((x0 + 4, y0, x0 + w - 4, y0 + 18), fill=g(0.66))
    return wrapped(draw, (92, 92, 96))


def needles():
    """Fir foliage: rows of short drooping strokes in three tones."""
    rng = np.random.default_rng(12)
    st = [(rng.random(), (i // 14) / 13 + rng.uniform(0, 0.04), rng.uniform(-0.03, 0.03), rng.uniform(0.09, 0.14), rng.choice([0.78, 0.84, 1.0])) for i in range(182)]
    def draw(d, ox, oy, S):
        for x, y, dx, l, t in st:
            c = (int(255 * t), int(255 * t), int(235 * t)); X = x * S + ox; Y = y * S + oy
            d.polygon([(X - 20, Y), (X + 20, Y), (X + dx * S, Y + l * S)], fill=c)
    return wrapped(draw, (232, 233, 222))


def bark():
    line, tone, _ = grain(41, 11)
    return tint(1 - 0.75 * line - 0.25 * tone, (0.35, 0.28, 0.26))


def snow():
    """Wind-packed snow: soft drifts, a few small dimples and sparkles; stays almost white."""
    a = step(noise(4, 7, 51) * 0.7 + noise(9, 16, 52) * 0.3, 0.52, 0.05)
    v = 1 - 0.38 * a
    y, x = np.mgrid[0:N, 0:N]; rng = np.random.default_rng(53)
    for _ in range(26):
        px, py, r = rng.random() * N, rng.random() * N, rng.uniform(4, 9)
        dx = (x - px + N / 2) % N - N / 2; dy = ((y - py + N / 2) % N - N / 2) * 1.8
        v = np.where(dx * dx + dy * dy < r * r, 0.35, v); v = np.where(dx * dx + (dy + 3) ** 2 < (r - 1) ** 2, 1, v)
    return tint(v, (0.88, 0.93, 1.0))


def rock():
    """Snowy mountain side: small slanting rock outcrops (lit left, shaded right) showing through snow."""
    rng = np.random.default_rng(61)
    st = [(rng.random(), rng.random(), rng.uniform(0.03, 0.075), rng.uniform(0.07, 0.2), rng.uniform(-0.03, 0.05)) for _ in range(46)]
    def draw(d, ox, oy, S):
        for x, y, w, h, lean in st:
            X = x * S + ox; Y = y * S + oy; w *= S; h *= S; q = lean * S
            foot = [(X - w, Y + h), (X - w * .45, Y + h * .82), (X - w * .1, Y + h * 1.04), (X + w * .35, Y + h * .8), (X + w, Y + h * .96)]
            d.polygon([(X + q, Y)] + foot, fill=(164, 182, 212))
            d.polygon([(X + q, Y), foot[2], foot[3], foot[4]], fill=(134, 154, 190))
    return wrapped(draw, (250, 252, 255))


def stripes():
    """Hazard-pole bands along u: colour, then a white band."""
    y, x = np.mgrid[0:N, 0:N]
    return np.where((x > N * 0.62)[..., None], np.array((1.0, 1.0, 1.0)), np.array((1.0, 0.45, 0.1)))


def picture(w, h, fn):
    im = Image.new("RGB", (w * SS, h * SS)); d = ImageDraw.Draw(im); fn(d, w * SS, h * SS)
    return im.resize((w, h), Image.LANCZOS)


def hut_window(d, W, H):
    d.rectangle((0, 0, W, H), fill=(244, 238, 226))                                 # frame
    d.rectangle((40, 40, W - 40, H - 40), fill=(86, 132, 176))
    d.rectangle((40, H * 0.55, W - 40, H - 40), fill=(70, 112, 156))                 # room behind the glass
    d.polygon([(W * .12, H - 40), (W * .3, 40), (W * .42, 40), (W * .24, H - 40)], fill=(150, 192, 224))
    d.polygon([(W * .62, H - 40), (W * .8, 40), (W * .85, 40), (W * .67, H - 40)], fill=(150, 192, 224))
    d.polygon([(40, 40), (W * .2, 40), (40, H * .75)], fill=(214, 74, 62)); d.polygon([(W - 40, 40), (W * .8, 40), (W - 40, H * .75)], fill=(214, 74, 62))
    d.rectangle((W / 2 - 16, 0, W / 2 + 16, H), fill=(244, 238, 226))
    d.rectangle((0, H - 48, W, H - 30), fill=(196, 184, 166))
    pts = [(0, H)] + [(W * i / 12, H - 34 - 26 * abs(np.sin(i * 1.7))) for i in range(13)] + [(W, H)]
    d.polygon(pts, fill=(252, 254, 255))                                            # snow on the sill


def hut_door(d, W, H):
    d.rectangle((0, 0, W, H), fill=(58, 66, 88))
    for i in range(4):
        x = 28 + i * (W - 56) / 4
        d.rectangle((x + 4, 28, x + (W - 56) / 4 - 4, H), fill=(74, 110, 150) if i % 2 else (82, 120, 162))
    for y in (H * .52, H * .86):
        d.rectangle((28, y, W - 28, y + 54), fill=(62, 94, 132)); d.rectangle((28, y, W - 28, y + 8), fill=(110, 150, 190))
    d.rounded_rectangle((W * .24, H * .1, W * .76, H * .38), 20, fill=(244, 238, 226))
    d.rounded_rectangle((W * .3, H * .13, W * .7, H * .35), 12, fill=(255, 214, 128))
    d.rectangle((W / 2 - 6, H * .13, W / 2 + 6, H * .35), fill=(244, 238, 226))
    d.ellipse((W * .78, H * .6, W * .78 + 46, H * .6 + 46), fill=(250, 196, 60)); d.ellipse((W * .78 + 8, H * .6 + 6, W * .78 + 24, H * .6 + 22), fill=(255, 240, 180))


def sign(d, W, H):
    d.rectangle((0, 0, W, H), fill=(150, 104, 62)); d.rectangle((0, 0, W, 10), fill=(186, 136, 88))
    d.rounded_rectangle((20, 20, W - 20, H - 20), 26, fill=(255, 253, 246))
    for x in (46, W - 46):
        for y in (46, H - 46): d.ellipse((x - 11, y - 11, x + 11, y + 11), fill=(150, 156, 170))


def view(d, W, H):
    """What the lodge windows look out on: sky, sun, peaks, a piste and fir trees (snow line at 40 % height)."""
    for y in range(H):
        t = y / H; d.line((0, y, W, y), fill=(int(96 + 130 * t), int(176 + 62 * t), int(240 + 10 * t)))
    d.ellipse((W * .74, H * .08, W * .74 + 130, H * .08 + 130), fill=(255, 246, 206))
    for cx, cy, s in ((.2, .14, 1.0), (.36, .3, .6)):
        for ox, oy, r in ((-60, 0, 34), (-15, -20, 48), (40, -4, 38), (76, 6, 24)):
            d.ellipse((cx * W + s * (ox - r), cy * H + s * (oy - r), cx * W + s * (ox + r), cy * H + s * (oy + r)), fill=(255, 255, 255))
    base = H * .66
    for x, w, h, c, k in ((.12, .5, .34, (150, 178, 214), 0), (.55, .62, .46, (126, 156, 198), 1), (.95, .5, .36, (146, 174, 212), 2)):
        X, hw, top = x * W, w * W / 2, base - h * H
        d.polygon([(X - hw, base), (X, top), (X + hw, base)], fill=c)
        d.polygon([(X, top), (X + hw, base), (X + hw * .15, base)], fill=tuple(int(v * .87) for v in c))
        t = .36; a, b, y = X - hw * t, X + hw * t, top + (base - top) * t
        d.polygon([(X, top), (b, y), (X + hw * .2, y - 26), (X + hw * .08, y + 30), (X - hw * .08, y - 18), (X - hw * .2, y + 22), (a, y)], fill=(255, 255, 255))
    d.rectangle((0, base - 4, W, H), fill=(236, 243, 252))
    d.ellipse((-W * .4, base - 30, W * .7, H * 1.3), fill=(248, 251, 255)); d.ellipse((W * .4, base - 10, W * 1.6, H * 1.4), fill=(226, 236, 250))
    for x, y, s in ((.08, .82, 1.25), (.2, .73, .8), (.32, .7, .55), (.9, .84, 1.3), (.78, .74, .8), (.67, .7, .5)):
        X, Y = x * W, y * H; u = 100 * s
        d.rectangle((X - u * .09, Y - u * .1, X + u * .09, Y + u * .18), fill=(104, 72, 54))
        for i, (ww, yy) in enumerate(((.62, 0), (.5, .42), (.36, .84))):
            p = [(X - u * ww, Y - u * yy), (X, Y - u * (yy + .72)), (X + u * ww, Y - u * yy)]
            d.polygon(p, fill=(44, 122, 78)); d.polygon([p[1], p[2], (X, p[0][1])], fill=(34, 98, 66))
            q = .42; d.polygon([p[1], (X + u * ww * q, Y - u * (yy + .72 * (1 - q))), (X, Y - u * (yy + .3)), (X - u * ww * q, Y - u * (yy + .72 * (1 - q)))], fill=(250, 253, 255))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for f in (wood, planks, panel, steel, stone, tiles, plaster, shingles, needles, bark, snow, rock, stripes): save(f.__name__, f())
    save("hut_window", picture(512, 256, hut_window)); save("hut_door", picture(256, 512, hut_door))
    save("sign", picture(512, 256, sign)); save("view", picture(512, 512, view))
    print("ok", len(os.listdir(OUT)), "files in", os.path.abspath(OUT))
