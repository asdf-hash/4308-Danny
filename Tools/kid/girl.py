"""The girl: the boy's body (make_kid.py) stretched to her sheet's proportions, with her own hair, ponytail, lashes
and wink. Everything here is in the boy's space; stretch() lifts it to hers at the end (her head sits 17 higher)."""
import math

import numpy as np

TIE = np.array([-7.0, 80.0, 373.0])
TIE_AXIS = np.array([-0.10, 0.76, -0.64])
TAIL_MID, TAIL_END = np.array([-34.0, 102.0, 338.0]), np.array([-42.0, 92.0, 288.0])


def stretch(v):
    """Her sheet against his, height for height: same boots, longer legs and jacket, head 17 higher."""
    v = v.copy()
    v[:, 2] = np.interp(v[:, 2], [-20, 55, 110, 165, 195, 280, 332, 345, 700], [-20, 55, 113, 171, 202, 295, 348, 362, 717])
    return v


def cap(k, p):
    """Smooth hair combed back into the tie: an egg with soft strands that all run to the ponytail."""
    c = np.array([0.0, 12.0, 432.0])
    d = k.ellipsoid(p, c, (85, 92, 88))
    ax = (TIE - c) / np.linalg.norm(TIE - c)
    u = np.cross(ax, [1.0, 0, 0])
    u /= np.linalg.norm(u)
    q = p - c
    phi = np.arctan2(q @ np.cross(ax, u), q @ u)
    strand = np.abs(np.sin(phi * 5 + 0.35 * np.sin(phi * 3 + 1))) ** 0.5
    d = d - 5 * strand * k.ramp(np.linalg.norm(np.cross(q, ax), axis=1), 8, 45)
    d = k.smin(d, k.cone(p, (0, 62, 392), TIE, 34, 13), 16)             # gathers toward the tie
    d = k.smax(d, -k.ellipsoid(p, (0, -95, 402), (68, 74, 86)), 6)       # face
    d = k.smax(d, -k.smax(p[:, 1] - 20, p[:, 2] - 440 + 33 * k.ramp(p[:, 1], -34, 2), 10), 5)           # side of the face, up to behind the ears
    return k.smax(d, 349 + 0.30 * np.maximum(p[:, 1] - 30, 0) - p[:, 2], 8)


def tie(k, p):
    q = p - TIE
    n = TIE_AXIS / np.linalg.norm(TIE_AXIS)
    h = q @ n
    r = np.linalg.norm(q - h[:, None] * n, axis=1)
    return np.sqrt((r - 13.5) ** 2 + (h * 0.8) ** 2) - 5.5


def f_hair(k, p):
    """The combed-back cap with the fringe swept over it, all one surface with shallow creases."""
    h = k.h
    d = cap(k, p)
    for pts, w, t in [
        ([h(18, 500, -7), h(10, 476, -3), h(2, 448, -3), h(-10, 419, -6)], 26, 11),
        ([h(14, 490, -14), h(8, 470, -14), h(0, 446, -13), h(-9, 424, -11)], 20, 10),       # its inside, on the forehead
        # swept off the parting to each side, over the temples and the tops of the ears
        ([(15, -42, 503), (-42, -56, 481), (-77, -28, 446), (-91, 8, 409)], 36, 12),
        ([(14, -32, 506), (-50, -26, 491), (-82, 0, 462), (-88, 28, 424)], 32, 10),
        ([(21, -42, 502), (52, -51, 478), (75, -28, 446), (82, 6, 409)], 35, 12),
        ([(22, -32, 505), (54, -22, 487), (77, 2, 460), (83, 30, 426)], 32, 10),
    ]:
        d = k.smin(d, k.f_lock(p, pts, w, t, root=0.5, tip=0.16), 3)
    return d


def locks(k):
    """The long locks in front of the ears."""
    return [k.clump([(s * 71, -8, 434), (s * 70, -9, 404), (s * 68, -12, 372), (s * 61, -19, 345)], 12.5, 9,
                    belly=0.35, root=0.9) for s in (-1, 1)]


def smooth(pts, n=13):
    """Points along a soft curve through pts (Catmull-Rom)."""
    p = np.array(pts, float)
    e = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    for s in np.linspace(0, len(p) - 1, n):
        i = min(int(s), len(p) - 2)
        t = s - i
        a, b, c, d = e[i:i + 4]
        out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.array(out)


def f_tail(k, p):
    """One full bunch that splits into pointed ends, like the sheet's."""
    d = None
    for pts, r in [
        ([(-8, 84, 372), (-30, 106, 362), (-54, 114, 340), (-68, 112, 314), (-70, 104, 294)], 17),
        ([(-8, 86, 372), (-20, 108, 352), (-32, 112, 320), (-37, 101, 290), (-30, 86, 268)], 21),
        ([(-7, 83, 370), (2, 97, 350), (4, 102, 324), (-2, 92, 302), (-1, 78, 284)], 16),
        ([(-8, 82, 370), (-30, 92, 344), (-51, 92, 318), (-58, 80, 298), (-53, 68, 281)], 16),
    ]:
        c, line = None, smooth(pts)
        t = np.linspace(0, 1, len(line))
        rad = r * np.interp(t, [0, 0.3, 0.55, 0.8, 1], [0.5, 0.95, 1, 0.68, 0.06])
        for a, b, ra, rb in zip(line, line[1:], rad, rad[1:]):
            q = k.cone(p, a, b, ra, rb)
            c = q if c is None else np.minimum(c, q)
        d = c if d is None else k.smin(d, c, 3)
    return d


def w_tail(k, p):
    a = k.ramp(p[:, 2], 372, 350)       # 1 below, 0 at the tie
    b = k.ramp(p[:, 2], 345, 318)
    return {"head": 1 - a, "ponytail": a * (1 - b), "ponytail_2": a * b}


def bones(b):
    b["ponytail"] = (TIE, TAIL_MID, "head")
    b["ponytail_2"] = (TAIL_MID, TAIL_END, "ponytail")
    return b


def lashes(k, s):
    """The flick at the outer corner of an open eye."""
    def flick(a, b, w):
        t = np.linspace(0, 1, 5)
        line = [(s * k.lerp(a[0], b[0], q), k.lerp(a[1], b[1], q) - 1.6 * math.sin(q * math.pi)) for q in t]
        return k.stroke(line, [w * (1 - 0.92 * q) for q in t], 1.3, "dark")
    return [flick((48, 409), (56, 411.5), 3.2)]
