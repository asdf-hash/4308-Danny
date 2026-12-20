"""Slices the level-selector art (ChatGPT): map background + a 3x2 grid of round icons on white.
Usage: python3 slice_map.py <background image> <icon grid image> <out folder>
Writes map_bg.png and map_icon_<id>.png (round, transparent outside the blue ring, 512 px)."""
import sys
from PIL import Image, ImageDraw
import numpy as np

IDS = ["gearup", "falling", "lift_on", "lift_off", "slope", "help"]   # grid order: row by row

def main(bg_path, grid_path, out):
    Image.open(bg_path).convert("RGB").save(f"{out}/map_bg.png", optimize=True)
    im = Image.open(grid_path).convert("RGB")
    a = np.asarray(im).astype(int)
    ink = (a.min(axis=2) < 225)                       # anything not white-ish
    H, W = ink.shape
    cols = ink.any(axis=0); rows = ink.any(axis=1)
    def runs(mask):
        out, start = [], None
        for i, v in enumerate(mask):
            if v and start is None: start = i
            if not v and start is not None:
                if i - start > 40: out.append((start, i))
                start = None
        if start is not None and len(mask) - start > 40: out.append((start, len(mask)))
        return out
    xs, ys = runs(cols), runs(rows)
    assert len(xs) == 3 and len(ys) == 2, (xs, ys)
    k = 0
    for y0, y1 in ys:
        for x0, x1 in xs:
            sub = ink[y0:y1, x0:x1]
            yy, xx = np.nonzero(sub)
            bx0, bx1, by0, by1 = xx.min(), xx.max() + 1, yy.min(), yy.max() + 1
            cx, cy = x0 + (bx0 + bx1) / 2, y0 + (by0 + by1) / 2
            r = max(bx1 - bx0, by1 - by0) / 2
            box = (int(cx - r), int(cy - r), int(cx + r), int(cy + r))
            crop = im.crop(box)
            S = 4 * crop.width                         # supersampled mask = smooth edge
            m = Image.new("L", (S, S), 0)
            ImageDraw.Draw(m).ellipse((6, 6, S - 6, S - 6), fill=255)
            m = m.resize(crop.size, Image.LANCZOS)
            icon = crop.convert("RGBA"); icon.putalpha(m)
            icon = icon.resize((512, 512), Image.LANCZOS)
            icon.save(f"{out}/map_icon_{IDS[k]}.png", optimize=True)
            print(IDS[k], box)
            k += 1

if __name__ == "__main__":
    main(*sys.argv[1:4])
