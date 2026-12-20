"""Cuts a single piece of art out of a plain white background (ChatGPT badges, logos).
Usage: python3 cut_white.py <image> <out.png> [max size]
White connected to the border becomes transparent, with a soft 1-2 px edge; inner whites (snow, text) stay."""
import sys
from collections import deque
from PIL import Image, ImageFilter
import numpy as np

def main(src, dst, max_size=768):
    src_im = Image.open(src).convert("RGBA")
    src_alpha = np.asarray(src_im)[:, :, 3]
    im = src_im.convert("RGB")
    a = np.asarray(im).astype(int)
    H, W, _ = a.shape
    whiteish = (a.min(axis=2) > 200) & (a.max(axis=2) - a.min(axis=2) < 40)   # white + the soft grey-blue ground shadow
    whiteish |= src_alpha < 128                         # art that already came with transparency
    bg = np.zeros((H, W), bool)
    q = deque((y, x) for y in range(H) for x in (0, W - 1) if whiteish[y, x])
    q.extend((y, x) for x in range(W) for y in (0, H - 1) if whiteish[y, x])
    for y, x in q: bg[y, x] = True
    while q:
        y, x = q.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < H and 0 <= nx < W and not bg[ny, nx] and whiteish[ny, nx]:
                bg[ny, nx] = True; q.append((ny, nx))
    # keep only the piece under the centre (drops shadow smudges and specks)
    keep = np.zeros((H, W), bool)
    q = deque([(H // 2, W // 2)]); keep[H // 2, W // 2] = True
    while q:
        y, x = q.popleft()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < H and 0 <= nx < W and not keep[ny, nx] and not bg[ny, nx]:
                keep[ny, nx] = True; q.append((ny, nx))
    bg = ~keep
    alpha = Image.fromarray(np.where(bg, 0, np.maximum(src_alpha, 0)).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2))
    out = im.convert("RGBA"); out.putalpha(alpha)
    out = out.crop(out.getbbox())
    out.thumbnail((max_size, max_size), Image.LANCZOS)
    out.save(dst, optimize=True)
    print(dst, out.size)

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], *(int(v) for v in sys.argv[3:4]))
