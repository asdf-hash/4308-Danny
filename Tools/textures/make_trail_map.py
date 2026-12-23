#!/usr/bin/env python3
"""Paints the lodge's framed trail map: a made-up mountain (Pip's Peaks), own work, not any real resort.

Usage: python3 Tools/textures/make_trail_map.py ["Assets/Imported/Textures/trail map.png"]
Needs Pillow and numpy. Coordinates are in final pixels (1243 x 778); drawn at S times that, then shrunk.
"""
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets/Imported/Textures/trail map.png")
FONT = os.path.join(ROOT, "Assets/Personal/Fonts/Fredoka-SemiBold.ttf")
W, H, S, MAP_H = 1243, 778, 2, 648
random.seed(7)
rng = np.random.default_rng(7)

GREEN, BLUE, BLACK, RED = (58, 160, 84), (38, 128, 208), (34, 36, 44), (216, 52, 56)
INK, TEAL = (44, 58, 84), (24, 112, 150)
LEFT, RIGHT = (480, 140), (862, 84)          # the two peaks

# number, name, colour, centre line, where the number badge sits (0..1 along the line)
TRAILS = [
    (1, "Waddle Way", GREEN, [RIGHT, (955, 165), (1015, 255), (915, 325), (965, 415), (860, 500), (700, 562)], .40),
    (2, "Flipper Fun", BLUE, [RIGHT, (862, 180), (812, 270), (832, 360), (757, 450), (690, 555)], .52),
    (3, "Ice Cube", BLACK, [RIGHT, (785, 150), (722, 235), (742, 325), (697, 425), (667, 552)], .42),
    (4, "Pebble Path", BLUE, [(1015, 255), (1098, 320), (1082, 415), (980, 482), (860, 500)], .42),
    (5, "Belly Slide", BLUE, [LEFT, (532, 215), (512, 300), (578, 390), (592, 470), (628, 552)], .42),
    (6, "Herring Hop", BLACK, [LEFT, (582, 190), (632, 280), (622, 390), (647, 552)], .50),
    (7, "Snowball", GREEN, [LEFT, (430, 220), (412, 310), (478, 385), (455, 465), (565, 566)], .40),
    (8, "Igloo Loop", BLUE, [LEFT, (372, 200), (308, 295), (332, 395), (455, 465)], .52),
    (9, "Tiny Toes", GREEN, [(318, 505), (350, 545), (430, 592)], .45),
    (10, "Pip's Patch", GREEN, [(392, 492), (420, 535), (478, 584)], .45),
]
LIFTS = [("A", "Penguin Express", (724, 552), (880, 98)), ("B", "Snowbird Chair", (574, 530), (470, 158)),
         ("C", "Magic Carpet", (372, 602), (290, 520))]


def font(px):
    return ImageFont.truetype(FONT, int(px * S))


def s(p):
    return [(x * S, y * S) for x, y in p]


def blur1(v, sigma, axis=-1):
    """Gaussian blur along one axis, wrapping at the ends."""
    n = v.shape[axis]
    f = np.exp(-2 * (np.pi * sigma * np.fft.rfftfreq(n)) ** 2)
    shape = [1] * v.ndim
    shape[axis] = -1
    return np.fft.irfft(np.fft.rfft(v, axis=axis) * f.reshape(shape), n, axis=axis)


def curve(pts, n=240):
    """Catmull-Rom curve through the points (n of them)."""
    p = np.array(pts, float)
    p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    for u in np.linspace(0, len(pts) - 1, n):
        i = min(int(u), len(pts) - 2)
        t, (a, b, c, e) = u - i, p[i:i + 4]
        out.append(tuple(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - e) * t ** 2 + (3 * b - a - 3 * c + e) * t ** 3)))
    return out


def stroke(d, pts, width, fill):
    r = width * S / 2
    for x, y in s(pts):
        d.ellipse((x - r, y - r, x + r, y + r), fill=fill)


def noise(sigma):
    n = blur1(blur1(rng.standard_normal((MAP_H * S // 4, W * S // 4)), sigma, 0), sigma, 1)
    n = (n - n.min()) / (n.max() - n.min())
    return np.asarray(Image.fromarray((n * 255).astype("uint8")).resize((W * S, MAP_H * S), Image.BICUBIC)) / 255.0


def ridge(keys, rough):
    """Skyline y for every column: straight flanks between keys plus small crags."""
    xs = np.arange(W * S) / S
    y = np.interp(xs, *zip(*keys))
    crag = blur1(rng.standard_normal(W * S), 5 * S)
    return y + crag / np.abs(crag).max() * rough


def lerp(a, b, t):
    return np.array(a) * (1 - t[..., None]) + np.array(b) * t[..., None]


def paint_ground():
    yy, xx = np.mgrid[0:MAP_H * S, 0:W * S] / S
    img = lerp((112, 184, 236), (222, 240, 252), np.clip(yy / 260, 0, 1))
    far = ridge([(0, 190), (130, 118), (260, 176), (640, 128), (720, 150), (1010, 170), (1130, 92), (1243, 150)], 9)
    img[yy > far] = (176, 204, 234)
    near = ridge([(0, 330), (190, 262), (330, 212), (LEFT[0], LEFT[1] - 18), (610, 196), (690, 206), (770, 142),
                  (RIGHT[0], RIGHT[1] - 22), (960, 132), (1080, 222), (1243, 300)], 5)
    # spurs fan out from each peak: shade depends on the direction from the nearest peak
    shade = np.zeros_like(xx)
    total = np.zeros_like(xx)
    warp = (noise(26) - .5) * 1.1
    for k, (px, py) in enumerate((LEFT, RIGHT)):
        dist = np.hypot(xx - px, yy - py + 25)
        a = np.arctan2(xx - px, yy - py + 25) + warp
        w = 1 / (dist + 20) ** 3
        shade += w * (.5 + .32 * np.sin(a * 7 + k * 2) + .18 * np.sin(a * 15 + k))
        total += w
    t = np.clip(shade / total * .75 + noise(7) * .25, 0, 1)
    land = yy > near
    img[land] = lerp((246, 250, 255), (158, 188, 230), t)[land]
    return Image.fromarray(img.clip(0, 255).astype("uint8")), near


def tree(d, x, y, h, tone):
    x, y, h = x * S, y * S, h * S
    dark = tuple(int(c * tone) for c in (62, 112, 122))
    lite = tuple(min(255, int(c * tone)) for c in (226, 238, 250))
    d.ellipse((x - h * .25, y - h * .08, x + h * .55, y + h * .12), fill=(134, 164, 210))
    for i, (top, wide) in enumerate(((0, .36), (.3, .28), (.58, .19))):
        base, tip = y - h * top, y - h * min(1, top + .5)
        d.polygon([(x - h * wide, base), (x + h * wide, base), (x, tip)], fill=dark)
        d.polygon([(x - h * wide * .9, base - h * .05), (x + h * wide * .1, base - h * .1), (x, tip)], fill=lite)


def badge(d, x, y, label, colour, r=11):
    X, Y, R = x * S, y * S, r * S
    if colour == GREEN:
        d.ellipse((X - R, Y - R, X + R, Y + R), fill=colour, outline="white", width=S * 2)
    elif colour == BLUE:
        d.rounded_rectangle((X - R, Y - R, X + R, Y + R), 3 * S, fill=colour, outline="white", width=S * 2)
    elif colour == BLACK:
        q = R * 1.35
        d.polygon([(X, Y - q - 3 * S), (X + q + 3 * S, Y), (X, Y + q + 3 * S), (X - q - 3 * S, Y)], fill="white")
        d.polygon([(X, Y - q), (X + q, Y), (X, Y + q), (X - q, Y)], fill=colour)
    else:
        d.ellipse((X - R, Y - R, X + R, Y + R), fill="white", outline=colour, width=S * 2)
    if label:
        d.text((X, Y), label, font=font(r * 1.25), fill=colour if colour == RED else "white", anchor="mm")


def house(d, x, y, w, wall):
    h = w * .5
    d.polygon(s([(x - w / 2, y), (x + w / 2, y), (x + w / 2, y - h), (x - w / 2, y - h)]), fill=wall)
    d.polygon(s([(x - w * .64, y - h), (x + w * .64, y - h), (x, y - h * 2.1)]), fill=(246, 250, 255), outline=(120, 146, 190))
    d.rectangle((*s([(x - w * .08, y - h * .6)])[0], *s([(x + w * .08, y)])[0]), fill=(84, 52, 40))
    for k in (-.32, .32):
        d.rectangle((*s([(x + w * k - w * .08, y - h * .75)])[0], *s([(x + w * k + w * .08, y - h * .35)])[0]), fill=(255, 218, 120))


def penguin(d, x, y, h):
    def e(cx, cy, rx, ry, c):
        d.ellipse(((x + (cx - rx) * h) * S, (y + (cy - ry) * h) * S, (x + (cx + rx) * h) * S, (y + (cy + ry) * h) * S), fill=c)
    for k in (-1, 1):
        e(k * .15, -.03, .12, .05, (246, 160, 48))
        e(k * .32, -.4, .08, .2, (40, 52, 84))
    e(0, -.38, .3, .36, (40, 52, 84))
    e(0, -.32, .21, .27, "white")
    e(0, -.76, .24, .23, (40, 52, 84))
    for k in (-1, 1):
        e(k * .09, -.73, .1, .12, "white")
        e(k * .08, -.75, .03, .04, (30, 34, 48))
    d.polygon(s([(x - .07 * h, y - .69 * h), (x + .07 * h, y - .69 * h), (x, y - .59 * h)]), fill=(246, 160, 48))


def panel(img, box, r=10):
    sh = Image.new("RGBA", img.size)
    b = [v * S for v in box]
    ImageDraw.Draw(sh).rounded_rectangle([v + 3 * S for v in b], r * S, fill=(40, 60, 100, 110))
    img.paste(Image.alpha_composite(img.convert("RGBA"), sh.filter(ImageFilter.GaussianBlur(4 * S))).convert("RGB"))
    ImageDraw.Draw(img).rounded_rectangle(b, r * S, fill="white")


def main():
    ground, near = paint_ground()
    img = Image.new("RGB", (W * S, H * S), "white")
    img.paste(ground)
    d = ImageDraw.Draw(img)

    lines = {t[0]: curve(t[3]) for t in TRAILS}
    keep = Image.new("L", (W, MAP_H))         # white = no trees
    k = ImageDraw.Draw(keep)

    def clear(pts, width):
        for x, y in pts:
            k.ellipse((x - width / 2, y - width / 2, x + width / 2, y + width / 2), fill=255)

    # groomed runs
    runs = Image.new("L", img.size)
    rd = ImageDraw.Draw(runs)
    for n, pts in lines.items():
        stroke(rd, pts, 30 if n < 9 else 24, 255)
        clear(pts, 34)
    for box in ((560, 520, 780, 618), (270, 484, 520, 622)):
        rd.ellipse([v * S for v in box], fill=255)
        k.ellipse(box, fill=255)
    img.paste((250, 252, 255), mask=runs.filter(ImageFilter.GaussianBlur(2.5 * S)))
    # learning zone tint
    zone = Image.new("L", img.size)
    ImageDraw.Draw(zone).ellipse([v * S for v in (274, 486, 516, 620)], fill=120)
    img.paste((150, 214, 150), mask=zone.filter(ImageFilter.GaussianBlur(S)))
    # frozen lake and the road past it
    lake = [(985, 560), (1050, 528), (1140, 532), (1200, 562), (1170, 606), (1080, 622), (1000, 604), (985, 560)]
    lake = curve(lake, 120)
    d.polygon(s(lake), fill=(150, 208, 236), outline="white", width=4 * S)
    for x, y, w in ((1040, 560, 46), (1100, 588, 60), (1130, 556, 30)):
        d.line(s([(x, y), (x + w, y - 6)]), fill=(214, 238, 250), width=2 * S)
    k.polygon(lake, fill=255)
    clear(lake, 26)
    road = curve([(690, 600), (790, 588), (880, 604), (960, 640), (1010, 660)])
    stroke(d, road, 15, (174, 184, 202))
    stroke(d, road[::12], 2.5, "white")
    clear(road, 30)
    for _, _, a, b in LIFTS:
        clear([(a[0] + (b[0] - a[0]) * i / 200, a[1] + (b[1] - a[1]) * i / 200) for i in range(201)], 15)

    # forest, back to front, thinning out toward the peaks
    mask, trees = np.asarray(keep), []
    for gy in np.arange(120, MAP_H + 14, 5.2):
        size = 9 + 11 * (gy - 120) / 530
        for gx in np.arange(-5, W + 5, size * .62):
            x, y = gx + random.uniform(-3, 3), gy + random.uniform(-2.5, 2.5)
            ix, iy = int(np.clip(x, 0, W - 1)), int(np.clip(y, 0, MAP_H - 1))
            above = y - near[ix * S]
            if above < 16 or mask[iy, ix] or random.random() > min(.82, (above - 10) / 95):
                continue
            trees.append((y, x, size * random.uniform(.85, 1.25), random.uniform(.88, 1.06)))
    for y, x, h, tone in sorted(trees):
        tree(d, x, y, h, tone)

    # lifts, runs, badges
    for n, _, c, _, _ in TRAILS:
        d.line(s(lines[n]), fill=c, width=int(3.2 * S), joint="curve")
    for _, _, a, b in LIFTS:
        d.line(s([a, b]), fill=RED, width=int(2.6 * S))
        for i in range(1, 8):
            x, y = a[0] + (b[0] - a[0]) * i / 8, a[1] + (b[1] - a[1]) * i / 8
            d.rectangle((x * S - 3 * S, y * S - 2 * S, x * S + 3 * S, y * S + 3 * S), fill=RED)
    for n, _, c, _, at in TRAILS:
        badge(d, *lines[n][int(at * 239)], str(n), c)
    for name, _, a, _ in LIFTS:
        badge(d, *a, name, RED)

    # village, igloo, skaters
    house(d, 652, 604, 58, (186, 76, 58))
    house(d, 604, 598, 30, (92, 132, 178))
    house(d, 700, 590, 26, (214, 150, 74))
    d.pieslice([v * S for v in (1172, 492, 1220, 540)], 180, 360, fill=(240, 247, 255), outline=(130, 164, 212), width=2 * S)
    d.pieslice([v * S for v in (1187, 502, 1205, 530)], 180, 360, fill=(70, 100, 150))
    penguin(d, 1072, 584, 24)
    penguin(d, 1132, 596, 28)
    for (x, y), name in ((LEFT, "Little Flipper"), (RIGHT, "Big Flipper")):
        d.line(s([(x, y - 16), (x, y - 40)]), fill=INK, width=2 * S)
        d.polygon(s([(x, y - 40), (x + 15, y - 35), (x, y - 29)]), fill=RED)
        tw = d.textlength(name, font=font(13)) / S
        d.rounded_rectangle([v * S for v in (x + 20, y - 47, x + 34 + tw, y - 27)], 9 * S, fill=TEAL)
        d.text(((x + 27) * S, (y - 37) * S), name, font=font(13), fill="white", anchor="lm")

    # title and legend on the left
    panel(img, (22, 18, 262, 104))
    d = ImageDraw.Draw(img)
    penguin(d, 60, 94, 66)
    d.text((98 * S, 47 * S), "PIP'S PEAKS", font=font(25), fill=TEAL, anchor="lm")
    d.text((98 * S, 76 * S), "Trail Map", font=font(18), fill=INK, anchor="lm")
    panel(img, (22, 122, 202, 404))
    d = ImageDraw.Draw(img)
    d.text((40 * S, 144 * S), "LEGEND", font=font(18), fill=TEAL, anchor="lm")
    rows = [(GREEN, "", "Easy"), (BLUE, "", "Harder"), (BLACK, "", "Hardest")]
    rows += [(RED, n, name) for n, name, _, _ in LIFTS]
    for i, (c, label, name) in enumerate(rows):
        y = 174 + i * 29
        badge(d, 52, y, label, c, 8 if c == BLACK else 9)
        d.text((76 * S, y * S), name, font=font(14), fill=INK, anchor="lm")
    d.rounded_rectangle([v * S for v in (41, 340, 63, 356)], 4 * S, fill=(178, 226, 178))
    d.text((76 * S, 348 * S), "Learning Zone", font=font(14), fill=INK, anchor="lm")
    d.ellipse([v * S for v in (41, 369, 63, 385)], fill=(150, 208, 236))
    d.text((76 * S, 377 * S), "Skating Pond", font=font(14), fill=INK, anchor="lm")

    # trail list along the bottom
    d.rectangle((0, MAP_H * S, W * S, H * S), fill="white")
    d.rectangle((0, MAP_H * S, W * S, (MAP_H + 5) * S), fill=TEAL)
    d.text((40 * S, 700 * S), "TRAILS", font=font(28), fill=TEAL, anchor="lm")
    d.text((40 * S, 730 * S), "3 lifts", font=font(17), fill=RED, anchor="lm")
    for i, (n, name, c, _, _) in enumerate(TRAILS):
        x, y = 215 + (i // 2) * 205, 692 + (i % 2) * 42
        badge(d, x, y, str(n), c)
        d.text(((x + 24) * S, y * S), name, font=font(18), fill=INK, anchor="lm")

    img.resize((W, H), Image.LANCZOS).save(OUT, optimize=True)
    print("wrote", OUT)


if __name__ == "__main__":
    main()
