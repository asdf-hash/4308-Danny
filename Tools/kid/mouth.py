"""The instructor's talking mouth: a sheet of drawn mouth shapes and the patch on the face that shows one of them.

Used by make_instructor.py, which writes instructor_mouth.png (4 x 2 cells) next to instructor.fbx. The game flips through
the cells while the voice plays (InstructorMouth.cs; FRAMES is its Shape enum, same order). The cells are filled with the
skin colour, so the patch needs no transparency and hides the mouth modelled into the face under it.
"""
import bpy
import numpy as np

FRAMES = ["closed", "small", "mid", "wide", "ee", "oh", "oo", "bite"]
COLS, ROWS, CELL = 4, 2, (256, 128)
X, Z0, Z1 = 16.0, 501.0, 519.5                 # the patch, in sheet pixels: just under the nose, onto the chin


def lips(x, z, w, h, top=513.6, curl=2.2, power=2.4):
    """An open mouth: corners up a little, the lower lip hanging h below the upper one."""
    t = np.clip(np.abs(x) / w, 0, 1)
    upper = top + curl * (t ** 2 - 1) + 1.0
    lower = upper - h * (1 - t ** power)
    return (np.abs(x) < w) & (z < upper) & (z > lower), upper, lower


def cell(name, mk):
    """One mouth shape as an (h, w, 3) picture."""
    ss = 4
    w, h = CELL[0] * ss, CELL[1] * ss
    r, c = np.mgrid[0:h, 0:w]
    x = ((c + 0.5) / w * 2 - 1) * X
    z = Z1 - (r + 0.5) / h * (Z1 - Z0)
    im = np.ones((h, w, 3)) * np.array(mk.COLOURS["Skin"])
    dark, tongue, line = (np.array(mk.SWATCH[k]) for k in ("mouth", "tongue", "smile"))
    white = np.array((1.0, 0.98, 0.96))

    def opened(w, h, teeth=0.0, tongue_h=0.0, **k):
        e = 0.75                                                         # the lip line round the opening
        im[lips(x, z, w + e, h + 2 * e, top=k.pop("top", 513.6) + e, **k)[0]] = line
        inside, up, _ = lips(x, z, w, h, **k)
        im[inside] = dark
        if tongue_h:
            low = z[inside].min()
            im[inside & ((x / (w * 0.62)) ** 2 + ((z - low) / tongue_h) ** 2 < 1)] = tongue
        if teeth:
            im[inside & (z > up - teeth) & (np.abs(x) < w * 0.86)] = white

    def ring(rx, rz, cz, tongue_h=0.0):
        im[(x / (rx + 1.1)) ** 2 + ((z - cz) / (rz + 1.1)) ** 2 < 1] = line
        inside = (x / rx) ** 2 + ((z - cz) / rz) ** 2 < 1
        im[inside] = dark
        if tongue_h:
            im[inside & ((x / (rx * 0.7)) ** 2 + ((z - cz + rz) / tongue_h) ** 2 < 1)] = tongue

    if name == "closed":                                                 # the same line as make_instructor.mouth()
        t = np.abs(x) / 11
        im[(t < 1) & (np.abs(z - (514 + 2.6 * t ** 2 - 2.6)) < 0.95 * np.sqrt(np.clip(1 - t ** 4, 0, 1)))] = line
    elif name == "small":
        opened(8.0, 3.2)
    elif name == "mid":
        opened(9.5, 6.4, 1.7, 2.4)
    elif name == "wide":
        opened(10.5, 10.0, 2.2, 4.0)
    elif name == "ee":
        opened(12.0, 5.2, 3.0)
    elif name == "oh":
        ring(6.0, 6.0, 510.6, 3.2)
    elif name == "oo":
        ring(3.6, 3.8, 511.4)
    elif name == "bite":
        opened(9.0, 3.0, 1.9)
    return im.reshape(CELL[1], ss, CELL[0], ss, 3).mean((1, 3))


def texture(path, mk):
    sheet = np.ones((ROWS * CELL[1], COLS * CELL[0], 3))
    for i, n in enumerate(FRAMES):
        r, c = divmod(i, COLS)
        sheet[r * CELL[1]:(r + 1) * CELL[1], c * CELL[0]:(c + 1) * CELL[0]] = cell(n, mk)
    img = bpy.data.images.new("instructor_mouth", sheet.shape[1], sheet.shape[0])
    px = np.ones((*sheet.shape[:2], 4), np.float32)
    px[..., :3] = sheet[::-1]
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw, img.file_format = path, "PNG"
    img.save()
    return img


def patch(mk):
    """A sheet of skin over the mouth, above the modelled one, flowing into the face at its rim; UVs on the first cell."""
    nu, nv = 25, 15
    o, uv, lift = [], [], []
    for i in range(nu):
        for j in range(nv):
            u, v = i / (nu - 1), j / (nv - 1)
            o.append((mk.lerp(-X, X, u), -150, mk.lerp(Z0, Z1, v)))
            uv.append((mk.lerp(0.002, 0.998, u) / COLS, 1 - (1 - mk.lerp(0.004, 0.996, v)) / ROWS))
            edge = min(u, 1 - u) * 2 * X, min(v, 1 - v) * (Z1 - Z0)
            lift.append(mk.lerp(0.15, 1.35, min(1, min(edge) / 1.5)))
    o = np.array(o, float)
    return mk.patch(mk.f_head, o, np.tile(mk.V(0, 1, 0), (len(o), 1)), nu, nv, np.array(lift)[:, None], "Mouth", np.array(uv), skirt=1.0)
