"""Slices the player avatar art (ChatGPT): a 4x2 grid of round animal portraits with a blue ring, on white.
Usage: python3 slice_avatars.py <grid image> <out folder>
Writes avatar_<animal>.png (inside of the blue ring only, round, transparent outside, 256 px):
the game draws the profile colour as the ring."""
import sys
from PIL import Image, ImageDraw
import numpy as np

INNER = 0.86    # inside edge of the blue ring, as a share of its outer radius (measured; the sky is blue too, so no colour search)
IDS = ["fox", "bear", "rabbit", "penguin", "moose", "beaver", "raccoon", "deer"]   # grid order: row by row

def runs(mask, min_len=40):
    out, start = [], None
    for i, v in enumerate(mask):
        if v and start is None: start = i
        if not v and start is not None:
            if i - start > min_len: out.append((start, i))
            start = None
    if start is not None and len(mask) - start > min_len: out.append((start, len(mask)))
    return out

def main(grid_path, out):
    im = Image.open(grid_path).convert("RGB")
    a = np.asarray(im).astype(int)
    ink = a.min(axis=2) < 225
    xs, ys = runs(ink.any(axis=0)), runs(ink.any(axis=1))
    assert len(xs) == 4 and len(ys) == 2, (xs, ys)
    k = 0
    for y0, y1 in ys:
        for x0, x1 in xs:
            yy, xx = np.nonzero(ink[y0:y1, x0:x1])
            cx, cy = x0 + (xx.min() + xx.max() + 1) / 2, y0 + (yy.min() + yy.max() + 1) / 2
            r = max(xx.max() - xx.min(), yy.max() - yy.min()) / 2
            ri = r * INNER
            box = (int(cx - ri), int(cy - ri), int(cx + ri), int(cy + ri))
            crop = im.crop(box)
            S = 4 * crop.width
            m = Image.new("L", (S, S), 0)
            ImageDraw.Draw(m).ellipse((2, 2, S - 2, S - 2), fill=255)
            m = m.resize(crop.size, Image.LANCZOS)
            icon = crop.convert("RGBA"); icon.putalpha(m)
            icon.resize((256, 256), Image.LANCZOS).save(f"{out}/avatar_{IDS[k]}.png", optimize=True)
            print(IDS[k], box)
            k += 1

if __name__ == "__main__":
    main(*sys.argv[1:3])
