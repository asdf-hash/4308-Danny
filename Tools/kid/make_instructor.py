"""Builds the ski instructor (own work, from the user's character sheet) in headless Blender.

    blender -b --factory-startup -P Tools/kid/make_instructor.py -- <out dir>

Writes instructor.fbx + instructor_mouth.png (the talking mouth: mouth.py), and instructor.blend beside this script. Same method, helpers and bone names as make_kid.py; the
shapes here are in the instructor sheet's own pixels (x from the centre line, z up from the ground, facing -y).
Clothes, helmet and boots are greyscale; the goggle lens keeps its blue. The chest lettering is its own object
("Instructor Text"), so a translated game can hide or replace it.
"""
import math
import os
import sys

import bpy
import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import mouth as talk                                                                       # noqa: E402
import make_kid as mk                                                                       # noqa: E402
from make_kid import (V, Piece, along, arc, box, cast, cone, disc, ellipsoid, field_piece, grad, lerp, mirror,   # noqa: E402
                      only, patch, ramp, sided, smax, smin, stroke, taper, tube)

HEIGHT = 1.9                       # metres, to the top of the helmet
mk.K = HEIGHT / 625.0
FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/Personal/Fonts/Fredoka-SemiBold.ttf")

mk.COLOURS.update({
    "Helmet": (0.62,) * 3, "Helmet Stripe": (0.94,) * 3, "Helmet Strap": (0.33,) * 3, "Helmet Pads": (0.27,) * 3,
    "Goggle Frame": (0.24,) * 3, "Lens": (0.13, 0.58, 0.98), "Lens Shine": (0.50, 0.92, 1.0),
    "Jacket Band": (0.74,) * 3, "Badge": (0.96,) * 3, "Badge Shade": (0.80,) * 3,
    "Mouth": (1, 1, 1),
})


# ───────────────────────────── body and clothes ─────────────────────────────

def f_torso(p):
    d = tube(p, [295, 312, 340, 380, 420, 445, 462, 476], [67, 66, 61, 60, 62, 62, 54, 40],
             [46, 46, 46, 47, 46, 43, 37, 29], [-4, -4, -3, 0, 4, 7, 7, 7], 295, 477, 14, 2.8)
    d = smin(d, ellipsoid(p, (0, 32, 441), (46, 26, 30)), 14)
    return d + 1.8 * np.exp(-((p[:, 2] - 310) / 3) ** 2)


ARM, CUFF = (62, 18, 440), (108, 33, 303)


def f_sleeve(m):
    t = along(m, ARM, CUFF)
    d = cone(m, ARM, CUFF, 24, 26.5, 1.12)
    folds = np.sin(t * 17 + 0.6 + m[:, 1] * 0.03) * np.exp(-((t - 0.52) / 0.22) ** 2)
    return d - 2.8 * folds


def f_jacket(p):
    return smin(f_torso(p), f_sleeve(mirror(p)), 9)


def f_cuff(p):
    m = mirror(p)
    a, b = V(*ARM), V(*CUFF)
    ax = (b - a) / np.linalg.norm(b - a)
    q = m - (b + ax * 1)
    h = q @ ax
    r = np.linalg.norm((q - h[:, None] * ax) * V(1, 0.93, 1), axis=1)
    return smax(r - 27.5, np.abs(h) - 9.5, 7)


def collar_top(p):
    return 500 + 0.15 * np.minimum(p[:, 1] - 40, 0)


def f_collar(p):
    """A stand-up collar, open at the throat, on a softer fold where it meets the jacket."""
    q = p - V(0, 7, 0)
    e = np.sqrt((q[:, 0] / 49) ** 2 + (q[:, 1] / 44) ** 2)
    r = (e - 1) * 46
    d = smax(np.abs(r + 5) - 5.5, p[:, 2] - collar_top(p), 5)
    d = smax(d, 464 - p[:, 2], 4)
    slot = smax(np.abs(p[:, 0]) - 6.5, smax(481 - p[:, 2], p[:, 1], 2), 3)
    d = smax(d, -slot, 3)
    z = p[:, 2] - (467 - 0.10 * (p[:, 1] - 7) * -1)
    fold = (np.sqrt(((r + 4) / 9) ** 2 + (z / 11) ** 2) - 1) * 9
    return smin(d, fold, 3)


LEG_Z = [40, 52, 62, 75, 90, 108, 130, 150, 180, 220, 260, 300]
LEG_OUT = [103, 106, 107, 101, 106, 98, 95, 92, 82, 76, 69, 62]
LEG_IN = [29, 27, 26, 28, 21, 23, 17, 17, 15, 9, 3, -2]
LEG_BACK = [70, 73, 74, 67, 72, 65, 63, 58, 46, 38, 36, 36]
LEG_FRONT = [24, 26, 27, 22, 27, 23, 30, 33, 36, 40, 42, 43]
FINE = np.arange(40, 301, 2.0)


def soft(vals):
    """The outline read off the sheet, rounded a little."""
    v = np.interp(FINE, LEG_Z, vals)
    for _ in range(3):
        v = np.convolve(np.pad(v, 1, "edge"), (0.25, 0.5, 0.25), "valid")
    return v


LEG = [soft(v) for v in (LEG_OUT, LEG_IN, LEG_BACK, LEG_FRONT)]


def f_pants(p):
    m = mirror(p)
    o, i, b, f = (np.interp(m[:, 2], FINE, v) for v in LEG)
    rx, ry = (o - i) / 2, (b + f) / 2
    n = 2.35
    e = (np.abs((m[:, 0] - (o + i) / 2) / rx) ** n + np.abs((m[:, 1] - (b - f) / 2) / ry) ** n) ** (1 / n)
    leg = (e - 1) * np.minimum(rx, ry)
    z = m[:, 2]                                                             # cloth folds from the knee down
    leg = leg - 1.8 * np.sin(z * 0.21 + m[:, 1] * 0.05 + m[:, 0] * 0.03) * ramp(z, 66, 84) * (1 - ramp(z, 150, 185))
    leg = smax(leg, 55 - 0.18 * p[:, 1] - p[:, 2], 6)                       # the hem hangs lower at the heel
    leg = smax(leg, p[:, 2] - 285, 10)
    hips = tube(p, [250, 280, 305], [66, 65, 62], [41, 42, 42], [-2, -3, -4], 262, 304, 10)
    d = smin(leg, hips, 7)
    pocket = box(m, (74.5, 1, 224), (7, 25, 29), 5, 0, 0.21)
    flap = box(m, (71, -1, 249), (9.5, 27.5, 11), 4, 0, 0.21)
    return smin(d, np.minimum(pocket, flap), 2)


def f_glove(p):
    m = mirror(p)
    d = smin(cone(m, (112, 32, 296), (119, 32, 262), 17, 18, 1.42), cone(m, (120, 32, 258), (109, 31, 237), 15.5, 11.5, 1.6), 7)
    d = smin(d, cone(m, (102, 14, 280), (95, 12, 253), 9, 8), 5)
    t = ramp(m[:, 2], 268, 250)
    for c in (20, 31, 42):
        d = d + 2.2 * t * np.exp(-((m[:, 1] - c) / 1.8) ** 2)
    return d


# boots: the kid's, longer and turned out more
mk.TOE, mk.SHOE = math.radians(15), V(72, 7, 0)
SCALE = V(0.97, 1.10, 1.06)
_space, _world = mk.shoe_space, mk.shoe_world
mk.shoe_space = lambda p: _space(p) / SCALE
mk.shoe_world = lambda q, side: _world(q * SCALE, side)


# ───────────────────────────── head, helmet, goggles ─────────────────────────────

def f_head(p):
    m = mirror(p)
    low = ramp(-p[:, 2], -522, -497)[:, None] * V(5, 2, 0)
    q = (m - V(0, -6, 533)) / (V(41, 42.5, 38.5) - low)
    q[:, 2] -= 0.42 * ramp(p[:, 1], -18, 26) * (q[:, 2] < 0)
    n = 2.7
    d = ((np.abs(q) ** n).sum(1) ** (1 / n) - 1) * 40
    d = smin(d, ellipsoid(p, (0, 4, 556), (46, 48, 44)), 8)
    d = smax(d, -ellipsoid(m, (20, -56, 546), (14, 9, 13)), 5)
    d = smin(d, ellipsoid(p, (0, -47.5, 524), (3.6, 6, 3.6)), 5)            # nose
    d = smin(d, ellipsoid(p, (0, -35, 505), (17, 12, 11)), 8)               # chin
    return smin(d, cone(p, (0, 4, 468), (0, 4, 512), 15.5, 15.5, 1.15), 5)


def rim(p):
    """Height of the helmet's lower edge: high over the brow, low at the nape."""
    f = -p[:, 1]
    return 548 + 0.5 * f - 0.0015 * f * f


SHELL_C, SHELL_R = (0, 0, 562), (63, 63, 63)


def f_shell(p):
    """Round on top, straighter below, so it covers the back of the head."""
    q = p.copy()
    q[:, 2] = np.where(q[:, 2] < 562, 562 + (q[:, 2] - 562) * 0.42, q[:, 2])
    return ellipsoid(q, SHELL_C, SHELL_R)


def f_helmet(p):
    return smax(f_shell(p), rim(p) - p[:, 2], 5)


def f_strap(p):
    return smax(f_shell(p) - 3.2, np.abs(p[:, 2] - rim(p) - 26 - 7 * ramp(p[:, 1], -10, 50)) - 12.5, 2.5)


def f_pads(p):
    m = mirror(p)
    d = ellipsoid(m, (43, 19, 532), (14.5, 30, 28))
    d = smin(d, cone(m, (42, -2, 552), (41, -3, 518), 6, 6), 6)         # the lining round the face
    d = smin(d, cone(m, (41, -3, 518), (31, -8, 499), 6, 4.5), 4)          # chin strap
    return smin(d, cone(m, (31, -8, 499), (10, -16, 488), 4.5, 4), 3)


def outline(p, cz, rx, rz, peak, slope, rnd):
    """The goggles from the front: a soft box with a notch for the nose."""
    n = 2.9
    x, z = np.abs(p[:, 0]), p[:, 2]
    z = z + 0.0062 * x * x * ramp(z, 580, 604)                              # the top edge follows the round helmet
    e = ((x / rx) ** n + (np.abs(z - cz) / rz) ** n) ** (1 / n)
    notch = (x - (peak - z) * slope) / math.hypot(1, slope)
    return smax((e - 1) * rz, -notch, rnd)


def lens_y(p):
    return -(73 - 0.30 * (p[:, 2] - 592)) + 0.0155 * p[:, 0] ** 2


def f_frame(p):
    d = smax(outline(p, 594, 56.5, 28, 589, 0.85, 7), (lens_y(p) - p[:, 1]) * 0.9, 6)
    d = smax(d, p[:, 1] + 12, 4)
    cut = smax(outline(p, 597, 47, 21.5, 603, 0.95, 5), p[:, 1] - lens_y(p) - 4, 2)
    return smax(d, -cut, 2)


def f_lens(p):
    return smax(outline(p, 597, 47.5, 22, 602.5, 0.95, 5), np.abs(p[:, 1] - lens_y(p) - 7) - 4.5, 1.5)


def lens_shine():
    """Two pale streaks on each side of the lens."""
    out = []
    for x0, x1, w in ((-36, -29, 4.6), (35, 28, 3.8)):
        nu, nv = 3, 8
        o = [(lerp(x0, x1, j / 7) + lerp(-w, w, i / 2), -150, lerp(583, 608, j / 7)) for i in range(nu) for j in range(nv)]
        out.append(patch(f_lens, V(*o), np.tile(V(0, 1, 0), (len(o), 1)), nu, nv, 0.5, "Lens Shine", skirt=1))
    return out


def helmet_stripe():
    nu, nv = 56, 3
    o, d = [], []
    for i in range(nu):
        a = 2 * math.pi * i / nu
        s, c = math.sin(a), -math.cos(a)
        z = rim(V((0, 60 * c, 0)))[0]
        for j in range(nv):
            o.append((0, 0, z + 7 * max(c, 0) + lerp(38, 46, j / 2)))
            d.append((s, c, 0))
    return patch(f_helmet, V(*o), V(*d), nu, nv, 1.0, "Helmet Stripe", closed=True)


def hair():
    mk.HC = V(0, 0, 545)
    c = mk.clump
    out = [c([(5, -47, 580), (2, -55, 568), (-6, -53, 550)], 13, 6, belly=0.4, root=0.9)]
    for s in (-1, 1):
        out.append(c([(s * 30, -42, 586), (s * 37, -38, 574), (s * 42, -31, 562), (s * 44, -23, 546)], 7, 5, belly=0.45, root=0.8))
    return out


def f_nape(p):
    d = ellipsoid(p, (0, 12, 540), (41, 38, 46))
    return smax(smax(d, 497 - p[:, 2], 6), -4 - p[:, 1], 5)


# ───────────────────────────── details on the clothes ─────────────────────────────

def ring(f, z, nu=48, nv=3, half=8.0, lift=1.3, mat="Jacket Stripe"):
    o, d = [], []
    for i in range(nu):
        a = 2 * math.pi * i / nu
        s, c = math.sin(a), -math.cos(a)
        for j in range(nv):
            o.append((0, -2, z(s, c) + lerp(-half, half, j / (nv - 1))))
            d.append((s, c, 0))
    return patch(f, V(*o), V(*d), nu, nv, lift, mat, closed=True)


def strip(f, line, half, lift, mat, nu=4, back=False, skirt=3):
    """A band laid on the front (or back) of a field along (x, z) points."""
    nv = len(line)
    sgn = 1 if back else -1
    o = [(x + lerp(-w, w, i / (nu - 1)), sgn * 150, z) for i in range(nu) for (x, z), w in zip(line, half)]
    return patch(f, V(*o), np.tile(V(0, -sgn, 0), (len(o), 1)), nu, nv, lift, mat, skirt=skirt)


def jacket_trims():
    out = [ring(f_torso, lambda s, c: 414 - 7 * abs(s) ** 2.2 if c < 0 else 404 - 3 * abs(s) ** 2),
           strip(f_torso, [(0, z) for z in np.linspace(298, 462, 16)], [6.7] * 16, 3.2, "Jacket Trim", skirt=4)]
    n = 16
    for s in (-1, 1):
        for back in (False, True):
            line = [(s * lerp(54, 42, t), lerp(299, 352, t)) for t in np.linspace(0, 1, n)]
            out.append(strip(f_torso, line, [lerp(5.5, 2.2, t) for t in np.linspace(0, 1, n)], 1.9, "Jacket Band", back=back))
    return out


def sleeve_bands():
    a, b = V(*ARM), V(*CUFF)
    ax = (b - a) / np.linalg.norm(b - a)
    u = np.cross(ax, V(0, 1, 0))
    u /= np.linalg.norm(u)
    w = np.cross(ax, u)
    out = []
    for s in (-1, 1):
        nu, nv = 26, 3
        o, d = [], []
        for i in range(nu):
            t = 2 * math.pi * i / nu
            r = u * math.cos(t) + w * math.sin(t)
            for j in range(nv):
                q = b - ax * lerp(30, 17, j / 2)
                o.append(q * V(s, 1, 1))
                d.append(r * V(s, 1, 1))
        out.append(patch(lambda p: f_sleeve(mirror(p)), V(*o), V(*d), nu, nv, 1.2, "Jacket Band", closed=True))
    return out


def decal(f, tris, mat, lift, back=False):
    """Flat triangles (x, z) pressed onto the front or back of a field."""
    pts = np.array([q for t in tris for q in t], float)
    sgn = 1 if back else -1
    d = np.tile(V(0, -sgn, 0), (len(pts), 1))
    p = cast(f, np.stack([pts[:, 0], np.full(len(pts), sgn * 150.0), pts[:, 1]], 1), d)
    n, _ = grad(f, p, 0.8)
    faces = []
    for i in range(0, len(pts), 3):
        a, b, c = p[i], p[i + 1], p[i + 2]
        faces.append([i, i + 1, i + 2] if np.cross(b - a, c - a) @ n[i] > 0 else [i, i + 2, i + 1])
    return Piece(p + n * lift, faces, n, mat)


def split(tris, longest):
    """Cut triangles until no side is longer than this, so a flat badge can follow a round chest."""
    out = []
    for a, b, c in tris:
        s = [(math.dist(a, b), a, b, c), (math.dist(b, c), b, c, a), (math.dist(c, a), c, a, b)]
        d, p, q, r = max(s, key=lambda k: k[0])
        if d <= longest:
            out.append((a, b, c))
        else:
            m = ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2)
            out += split([(p, m, r), (m, q, r)], longest)
    return out


def mountains(cx, z, w, back=False):
    """Three peaks: a tall one in the middle, each with a shaded right side."""
    k = w / 68.0
    sgn = -1 if back else 1
    at = lambda x, y: (cx + sgn * x * k, z + y * k)
    light, shade = [], []
    for x, y, half in ((-17, 18, 18), (19, 18, 17), (1, 31, 21)):
        light.append((at(x - half, 0), at(x, y), at(x + half, 0)))
        a, b, c, d = (at(x + half * u, y * v) for u, v in ((0.05, 0.34), (0.42, 0.56), (0.92, 0.02), (0.38, 0.02)))
        shade += [(a, b, c), (a, c, d)]
    return [decal(f_torso, split(light, 7), "Badge", 1.0, back), decal(f_torso, split(shade, 7), "Badge Shade", 1.5, back)]


def lettering():
    cu = bpy.data.curves.new("t", "FONT")
    cu.body, cu.align_x, cu.resolution_u = "INSTRUCTOR", "CENTER", 3
    if os.path.exists(FONT):
        cu.font = bpy.data.fonts.load(FONT)
    ob = bpy.data.objects.new("t", cu)
    bpy.context.collection.objects.link(ob)
    me = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    me.calc_loop_triangles()
    v = np.array([q.co[:2] for q in me.vertices])
    v = (v - (v.min(0) + v.max(0)) / 2) / np.ptp(v, axis=0) * (41, 10.5) + (36.5, 435)
    tris = [tuple(tuple(v[i]) for i in t.vertices) for t in me.loop_triangles]
    bpy.data.objects.remove(ob)
    return decal(f_torso, split(tris, 6), "Badge", 1.2)


# ───────────────────────────── faces ─────────────────────────────

EX, EZ, ER = 20.0, 542.0, (10.2, 12.0)


def eye(s):
    cx = s * EX
    line = [(cx + s * (ER[0] + 0.7) * math.cos(math.radians(q)), EZ + (ER[1] + 0.6) * math.sin(math.radians(q)))
            for q in np.linspace(145, -5, 16)]
    w = [1.9 * min(1, 0.35 + i / 15 * 2.2) * min(1, (1 - i / 15) * 2.6 + 0.12) for i in range(16)]
    return [disc(cx, EZ, *ER, 0.4, None, 26, 5), stroke(line, w, 0.9, "dark"),
            disc(s * 18.2 - 3.2, 547.5, 1.8, 2.4, 0.8, "white", 12, 2)]


def lid(s, up):
    a = arc(s * EX, EZ - 5, 11.5, 7.5, 8, 172, 14) if up else arc(s * EX, EZ - 2, 11.5, 4.8, 188, 352, 14)
    return [stroke(a, taper(14, 2.0, 0.4), 0.9, "dark")]


def brow(s, inner=558.0, outer=558.0, bend=2.6):
    line = [(s * lerp(9.5, 31, t), lerp(inner, outer, t) + bend * math.sin(math.pi * (0.15 + 0.7 * t))) for t in np.linspace(0, 1, 9)]
    return stroke(line, [2.9 * k for k in (0.55, 0.95, 1, 1, 1, 0.95, 0.8, 0.6, 0.2)], 1.6, "brow")


def mouth(w=11, d=2.6, z=514.0):
    line = [(x, z + d * (x / w) ** 2 - d) for x in np.linspace(-w, w, 11)]
    return stroke(line, taper(11, 0.85, 0.5), 0.7, "smile")


def faces():
    grin = lambda x, z: (x * (1 if z > 0 else 0.97), (z if z < 0 else z * 0.05) + 0.12 * x * x)
    egg = lambda x, z: (x * (1 - 0.18 * z), z)
    both = lambda f, *a: [q for s in (-1, 1) for q in f(s, *a)]
    brows = lambda *a: [brow(-1, *a), brow(1, *a)]
    return {
        "Face Neutral": both(eye) + brows() + [mouth()],
        "Face Happy": both(lid, True) + brows(558, 558, 4) + [disc(0, 516.5, 13, 12.5, 0.6, "mouth", 26, 4, grin),
                                                                 disc(0, 508.6, 7.5, 3.0, 1.0, "tongue", 14, 3)],
        "Face Surprised": both(eye) + brows(559.5, 559, 3.5) + [disc(0, 512, 7.5, 7.5, 0.6, "mouth", 20, 4, egg),
                                                               disc(0, 508, 4.8, 2.6, 1.0, "tongue", 12, 3)],
        "Face Angry": both(eye) + brows(551.5, 561, 0.6) + [mouth(9, -2.2, 511)],
        "Face Blink": both(lid, False) + brows() + [mouth()],
    }


# ───────────────────────────── bones and weights ─────────────────────────────

mk.f_torso, mk.f_head = f_torso, f_head                    # the helpers look their fields up in make_kid
mk.SH, mk.EL, mk.WR, mk.FT = V(56, 11, 446), V(84, 21, 372), V(107, 30, 300), V(114, 30, 236)
mk.HP, mk.KN, mk.AN = V(36, -3, 262), V(55, 13, 156), V(66, 20, 52)


def bones():
    b = mk.kid_bones()
    b["Bone.002"] = (V(0, -2, 288), V(0, -2, 258), "General")
    b["Body"] = (V(0, -2, 288), V(0, 1, 372), "Bone.002")
    b["Body_2"] = (V(0, 1, 372), V(0, 5, 462), "Body")
    b["head"] = (V(0, 4, 488), V(0, 4, 565), "Body_2")
    b["mouth"] = (V(0, -28, 514), V(0, -46, 510), "head")
    for s, n in ((1, "L"), (-1, "R")):
        b["H." + n] = (V(0, 8, 446), mk.SH * V(s, 1, 1), "Body_2")
        b["foot." + n] = (mk.AN * V(s, 1, 1), mk.AN * V(s, 1, 1) - V(0, 70, 0), "ik." + n)
    return b


def w_jacket(p):
    z = p[:, 2]
    up, mid = ramp(z, 340, 415), ramp(z, 288, 338)
    m = mirror(p)
    a = (m - mk.SH) @ ((mk.WR - mk.SH) / np.linalg.norm(mk.WR - mk.SH))
    arm = ramp(f_torso(p), 3, 16) * ramp(a, -16, 14)
    fore = ramp(a, 56, 102)
    w = {"Body_2": up * (1 - arm), "Body": (1 - up) * mid * (1 - arm), "Bone.002": (1 - up) * (1 - mid) * (1 - arm)}
    for s, n in ((1, "L"), (-1, "R")):
        on = (p[:, 0] * s > 0) * arm
        w["hand." + n], w["hand_2." + n] = on * (1 - fore), on * fore
    return w


def w_pants(p):
    z, x = p[:, 2], p[:, 0]
    leg, shin = 1 - ramp(z, 226, 284), 1 - ramp(z, 126, 184)
    pocket = ramp(np.abs(x), 62, 70) * ramp(z, 186, 196) * (1 - ramp(z, 258, 268))
    leg = leg + (1 - leg) * pocket
    shin = shin * (1 - pocket)
    left = ramp(x, -6, 6)
    return {"Bone.002": 1 - leg, "leg.L": leg * (1 - shin) * left, "leg.R": leg * (1 - shin) * (1 - left),
            "shin.L": leg * shin * left, "shin.R": leg * shin * (1 - left)}


def w_head(p):
    a = ramp(p[:, 2], 474, 498)
    return {"head": a, "Body_2": 1 - a}


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(mk.OUT, exist_ok=True)
    img = mk.face_texture(os.path.join(mk.OUT, "kid_face.png"))             # the kids' eyes and swatches
    skip = {"Hair Tie", "Jacket Cuff", "Mouth"}
    mats = {n: mk.material(n, img) for n in mk.COLOURS if n not in skip}
    mouths = talk.texture(os.path.join(mk.OUT, "instructor_mouth.png"), mk)
    mats["Mouth"] = mk.material("Face", mouths)
    mats["Mouth"].name = "Mouth"
    mk.bones = bones
    rig = mk.armature()
    F, head = field_piece, only("head")
    trims = jacket_trims() + sleeve_bands() + mountains(-37, 428.5, 31) + mountains(-3, 420, 68, back=True)
    parts = [
        ("Head", [F(f_head, (-52, -62, 464), (52, 58, 606), 2, 2400, "Skin")], w_head),
        ("Hair", [F(f_nape, (-46, 0, 490), (46, 62, 592), 2.5, 500, "Hair"), *hair()], head),
        ("Helmet", [F(f_helmet, (-68, -70, 505), (68, 70, 632), 2.5, 1800, "Helmet"), helmet_stripe()], head),
        ("Helmet Strap", [F(f_strap, (-70, -72, 520), (70, 72, 624), 2, 1500, "Helmet Strap")], head),
        ("Helmet Pads", [F(f_pads, (-66, -32, 480), (66, 58, 568), 2, 1300, "Helmet Pads")], head),
        ("Goggles", [F(f_frame, (-62, -88, 558), (62, -8, 630), 1.2, 3000, "Goggle Frame"),
                     F(f_lens, (-54, -84, 570), (54, -20, 624), 1.2, 1300, "Lens"), *lens_shine()], head),
        ("Jacket", [F(f_jacket, (-140, -56, 286), (140, 68, 484), 2.5, 3000, "Jacket"), *trims], w_jacket),
        ("Collar", [F(f_collar, (-60, -48, 450), (60, 62, 508), 2, 1700, "Jacket"),
                    strip(lambda p: f_collar(p) - 0.5, [(0, z) for z in np.linspace(456, 480, 7)], [6.7] * 7, 3, "Jacket Trim", skirt=5)],
         only("Body_2")),
        ("Cuffs", [F(f_cuff, (-142, -6, 280), (142, 66, 326), 2.5, 700, "Jacket")], lambda p: sided(p, "hand_2")),
        ("Gloves", [F(f_glove, (-142, -6, 218), (142, 64, 318), 2, 2000, "Gloves")], lambda p: sided(p, "fingers")),
        ("Pants", [F(f_pants, (-114, -52, 38), (114, 82, 310), 2.5, 3000, "Pants")], w_pants),
        ("Boots", [F(mk.f_shoe, (-126, -78, 6), (126, 82, 78), 2.5, 1100, "Boots"),
                   F(mk.f_sole, (-128, -82, -4), (128, 84, 26), 2, 800, "Boots Sole"), *mk.shoe_heels(), *mk.shoe_stripes()],
         lambda p: sided(p, "foot")),
        ("Instructor Text", [lettering()], w_jacket),
    ]
    total = 0
    for n, pieces, w in parts + [(n, q, head) for n, q in faces().items()] + [("Face Talk", [talk.patch(mk)], head)]:
        ob = mk.build(n, pieces, w, mats, rig)
        ob.data.calc_loop_triangles()
        k = len(ob.data.loop_triangles)
        print("KID", n, k)
        total += k * (not n.startswith("Face "))
    print("KID tris without faces", total)
    mouths.pack()
    mk.finish("instructor", img)


if __name__ == "__main__":
    main()
