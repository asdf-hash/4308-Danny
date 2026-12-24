"""Joins PoseFilm strips into labelled sheets: film_sheet.py <out dir> [rows per sheet]"""
import sys, glob, os
from PIL import Image, ImageDraw
out, rows = sys.argv[1], int(sys.argv[2]) if len(sys.argv) > 2 else 5
for ix in glob.glob(out + '/*/index.txt'):
    d = os.path.dirname(ix)
    for f in glob.glob(d + '/sheet-*'): os.remove(f)
    lines = [l.rstrip('\n').split('\t') for l in open(ix)]
    for s in range(0, len(lines), rows):
        part = [(l, Image.open(f'{d}/{l[0]}.jpg')) for l in lines[s:s + rows] if os.path.exists(f'{d}/{l[0]}.jpg')]
        if not part: continue
        w, h = part[0][1].size
        im = Image.new('RGB', (w, h * len(part)))
        dr = ImageDraw.Draw(im)
        for i, (l, p) in enumerate(part):
            im.paste(p, (0, i * h))
            dr.text((5, i * h + 4), f'{l[0]} f{l[1]} ' + l[2][:200], fill=(160, 0, 0))
        im.save(f'{d}/sheet-{s // rows:02d}.jpg', quality=85)
    print(d, len(lines), 'pictures')
