"""Builds the kid character (own work, from the user's character sheet) in headless Blender.

    blender -b --factory-startup -P Tools/kid/make_kid.py -- <out dir> [--girl]

Writes kid.fbx + kid_face.png, and kid.blend beside this script; with --girl, kid_girl.fbx and kid_girl.blend
(same body, bones and face texture; what differs is in girl.py). Clothes are greyscale and split into materials so the game can
tint each one. Bones use skier_1's names. Shapes are signed distance fields in "sheet pixels"
(front view of the sheet: x from the centre line, z up from the ground, the kid looks at -y), scaled by K.
"""
import math
import os
import sys
import types

import bpy
import numpy as np
import openvdb
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1:]
GIRL = "--girl" in ARGS
ARGS = [a for a in ARGS if a != "--girl"]
NAME = "kid_girl" if GIRL else "kid"
OUT = os.path.abspath(ARGS[0])
PREVIEW = os.path.abspath(ARGS[1]) if len(ARGS) > 1 else None
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import girl  # noqa: E402

K = 1.5 / 538.0          # sheet pixels -> metres (kid is 1.5 m tall)

# linear-looking sRGB values; clothes are pure greys
COLOURS = {
    "Skin": (1.00, 0.78, 0.62), "Hair": (0.43, 0.26, 0.21),
    "Jacket": (0.62,) * 3, "Jacket Dark": (0.46,) * 3, "Jacket Cuff": (0.56,) * 3, "Jacket Trim": (0.82,) * 3, "Jacket Stripe": (0.96,) * 3,
    "Pants": (0.31,) * 3, "Gloves": (0.27,) * 3,
    "Boots": (0.58,) * 3, "Boots Dark": (0.40,) * 3, "Boots Stripe": (0.94,) * 3, "Boots Sole": (0.24,) * 3,
    "Face": (1, 1, 1),
}
if GIRL:
    COLOURS["Hair Tie"] = (0.62,) * 3


# ───────────────────────────── distance fields ─────────────────────────────

def V(*a):
    return np.array(a, float)


def smin(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b * (1 - h) + a * h - k * h * (1 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def ellipsoid(p, c, r):
    q = (p - V(*c)) / V(*r)
    k0 = np.linalg.norm(q, axis=1)
    k1 = np.linalg.norm(q / V(*r), axis=1)
    return np.where(k1 > 1e-9, k0 * (k0 - 1) / np.maximum(k1, 1e-9), -min(r))


def along(p, a, b):
    a, b = V(*a), V(*b)
    d = b - a
    return np.clip(((p - a) @ d) / (d @ d), 0, 1)


def cone(p, a, b, ra, rb, flat=1.0):
    """Round cone; flat < 1 squashes it front to back."""
    t = along(p, a, b)
    q = p - (V(*a) + t[:, None] * (V(*b) - V(*a)))
    q = q * V(1, 1 / flat, 1)
    return (np.linalg.norm(q, axis=1) - (ra + (rb - ra) * t)) * min(1, flat)


def box(p, c, half, r, yaw=0.0, lean=0.0):
    q = p - V(*c)
    cy, sy = math.cos(yaw), math.sin(yaw)
    q = np.stack([q[:, 0] * cy + q[:, 1] * sy, -q[:, 0] * sy + q[:, 1] * cy, q[:, 2]], 1)
    cl, sl = math.cos(lean), math.sin(lean)
    q = np.stack([q[:, 0] * cl + q[:, 2] * sl, q[:, 1], -q[:, 0] * sl + q[:, 2] * cl], 1)
    d = np.abs(q) - (V(*half) - r)
    return np.linalg.norm(np.maximum(d, 0), axis=1) + np.minimum(d.max(1), 0) - r


def tube(p, zs, rx, ry, cy, zlo, zhi, rnd, power=2.4):
    """Upright body with a superellipse section that changes with height."""
    z = p[:, 2]
    a, b, c = np.interp(z, zs, rx), np.interp(z, zs, ry), np.interp(z, zs, cy)
    e = (np.abs(p[:, 0] / a) ** power + np.abs((p[:, 1] - c) / b) ** power) ** (1 / power)
    d = (e - 1) * np.minimum(a, b)
    return smax(smax(d, z - zhi, rnd), zlo - z, rnd * 0.6)


def mirror(p):
    q = p.copy()
    q[:, 0] = np.abs(q[:, 0])
    return q


def f_head(p):
    m = mirror(p)
    skull = ellipsoid(p, (0, 4, 432), (72, 75, 76))
    # lower face: a soft box with full cheeks, whose underside climbs toward the ears
    low = ramp(-p[:, 2], -372, -346)[:, None] * V(9, 0, 0)
    q = (m - V(0, -11, 393)) / (V(62.5, 62, 48) - low)
    q[:, 2] -= 20 / 48 * ramp(p[:, 1], -34, 34) * (q[:, 2] < 0)
    n = 2.9
    jaw = ((np.abs(q) ** n).sum(1) ** (1 / n) - 1) * 50
    d = smin(skull, jaw, 16)
    d = smax(d, -ellipsoid(m, (35, -86, 405), (22, 16, 20)), 8)          # shallow eye sockets
    d = smin(d, ellipsoid(p, (0, -71, 382.5), (5, 8.5, 5)), 7)            # button nose
    # ears: a round cup with a rolled rim, narrower at the lobe
    e = m - V(74, 15, 384)
    a = 0.35
    e = np.stack([e[:, 0] * math.cos(a) + e[:, 1] * math.sin(a) * -1, e[:, 0] * math.sin(a) + e[:, 1] * math.cos(a), e[:, 2]], 1)
    squeeze = 1 - 0.010 * np.minimum(e[:, 2] + 4, 0) * -1
    ear = ellipsoid(e / np.stack([np.ones(len(e)), squeeze, np.ones(len(e))], 1), (0, 0, 0), (11, 18.5, 21.5))
    ear = smax(ear, -ellipsoid(e, (12, -3, 1.5), (7.5, 11, 14)), 3)
    d = smin(d, ear, 6)
    d = smin(d, ellipsoid(p, (0, -52, 363), (27, 21, 16)), 12)           # chin
    return smin(d, cone(p, (0, 3, 312), (0, 3, 360), 15, 15, 1.5), 6)


def f_torso(p):
    d = tube(p, [195, 215, 260, 300, 325, 340], [63, 63, 56, 51, 45, 36], [51, 51, 45, 41, 37, 30],
             [-8, -8, -6, -2, 2, 3], 194, 334, 20)
    groove = np.exp(-((p[:, 2] - 209) / 3.2) ** 2) * 1.8
    return d + groove


def f_jacket(p):
    m = mirror(p)
    a, b = (43, 5, 304), (104, 22, 241)       # arms hang a little behind the body, deeper than wide
    sl = cone(m, a, b, 23.5, 24, 1.14)
    t = along(m, a, b)
    sl = sl - 1.2 * np.sin(t * math.pi * 3.2 + 0.4) * np.clip(t * 3, 0, 1)
    return smin(f_torso(p), sl, 9)


def f_cuff(p):
    m = mirror(p)
    a, b = V(103, 22, 241), V(114, 25, 229)
    d = (b - a) / np.linalg.norm(b - a)
    h = (m - (a + b) / 2) @ d
    q = m - (a + b) / 2 - h[:, None] * d
    return smax(np.linalg.norm(q * V(1, 0.93, 1), axis=1) - 25.5, np.abs(h) - 9, 7)


def f_hood(p):
    # collar: a thick soft roll round the neck, dipping at the throat
    q = p - V(0, 4, 0)
    dip = np.clip(1 - (np.abs(q[:, 0]) - 9) / 38, 0, 1) * ramp(-q[:, 1], 5, 28)
    z = q[:, 2] - 333 + 17 * dip + 0.10 * q[:, 1]
    e = np.sqrt((q[:, 0] / 47) ** 2 + (q[:, 1] / 40) ** 2)
    roll = (np.sqrt((((e - 1) * 43 - 0.15 * z) / 11.5) ** 2 + (z / 16) ** 2) - 1) * 12
    bag = ellipsoid(p, (0, 34, 316), (60, 32, 38))
    bag = smax(bag, -(p[:, 1] - 6), 12)
    d = smin(roll, bag, 12)
    d = smax(d, -ellipsoid(p, (0, 4, 352), (37, 31, 30)), 5)
    return d


HIP, HEM = (29, -5, 180), (50.5, 10, 62)


def leg_axis(m):
    return along(m, HIP, HEM)


def f_pants(p):
    m = mirror(p)
    t = leg_axis(m)
    leg = cone(m, HIP, HEM, 30, 37.5, 1.19)
    leg = smax(leg, 47 - p[:, 2], 6)
    leg = leg - 1.8 * np.sin(t * 15 + 1.2 + m[:, 1] * 0.03) * np.clip((t - 0.35) * 3, 0, 1)
    leg = leg + np.exp(-((p[:, 2] - 66) / 3.4) ** 2) * 2.6
    hips = tube(p, [160, 200, 215], [57, 56, 53], [38, 43, 42], [-3, -4, -5], 170, 212, 10)
    d = smin(leg, hips, 6)
    pocket = box(m, (70.5, 2, 138), (6.5, 20, 23), 5, 0, 0.16)
    flap = box(m, (67.5, 1, 158), (9, 22.5, 8.5), 4, 0, 0.16)
    return smin(d, np.minimum(pocket, flap), 2.0)


TOE = math.radians(7)
SHOE = V(56, 2, 0)


def shoe_space(p):
    m = mirror(p) - SHOE
    c, s = math.cos(TOE), math.sin(TOE)
    return np.stack([m[:, 0] * c + m[:, 1] * s, -m[:, 0] * s + m[:, 1] * c, m[:, 2]], 1)


def shoe_world(q, side):
    c, s = math.cos(TOE), math.sin(TOE)
    m = np.stack([q[:, 0] * c - q[:, 1] * s, q[:, 0] * s + q[:, 1] * c, q[:, 2]], 1) + SHOE
    m[:, 0] *= side
    return m


def shoe_upper(q):
    n = 2.35
    t = np.abs((q - V(0, -28, 14)) / V(39, 40, 38.5))
    toe = ((t ** n).sum(1) ** (1 / n) - 1) * 39
    heel = ellipsoid(q, (0, 18, 24), (32, 34.5, 40))
    return smax(smin(toe, heel, 12), 10 - q[:, 2], 3)


def f_shoe(p):
    return shoe_upper(shoe_space(p))


def f_sole(p):
    q = shoe_space(p)
    w = np.interp(q[:, 1], [-70, -25, 25, 55], [42, 42, 36, 36])
    d2 = ((np.abs(q[:, 0]) / w) ** 2.6 + (np.abs(q[:, 1] + 6.5) / 63.5) ** 2.6) ** (1 / 2.6)
    d = (d2 - 1) * w
    return smax(d, np.abs(q[:, 2] - 8.5) - 8.5, 4)


def f_glove(p):
    m = mirror(p)
    palm = cone(m, (118, 26, 225), (139, 28, 201), 18, 17.5, 1.36)
    wrist = cone(m, (108, 23, 236), (118, 26, 225), 16, 16, 1.2)
    thumb = cone(m, (119, 12, 214), (109, 6, 194), 9.5, 9)
    d = smin(smin(palm, wrist, 8), thumb, 5)
    # creases between the fingers, fading out toward the wrist
    t = ramp(along(m, (112, 25, 232), (146, 28, 190)), 0.42, 0.75)
    for c in (19, 28, 37):
        d = d + 2.2 * t * np.exp(-((m[:, 1] - c) / 1.7) ** 2)
    return d


def grad(f, p, e=0.4):
    g = np.zeros_like(p)
    for i in range(3):
        d = np.zeros(3)
        d[i] = e
        g[:, i] = (f(p + d) - f(p - d)) / (2 * e)
    n = np.linalg.norm(g, axis=1, keepdims=True)
    return g / np.maximum(n, 1e-6), n[:, 0]


# ───────────────────────────── mesh pieces ─────────────────────────────

class Piece:
    def __init__(self, verts, faces, normals, mat, uv=None):
        self.v, self.f, self.n, self.mat, self.uv = verts, faces, normals, mat, uv


def field_piece(f, lo, hi, step, tris, mat):
    """Mesh a distance field, thin it out, snap back to the surface, take normals from the field."""
    lo, hi = V(*lo), V(*hi)
    n = np.ceil((hi - lo) / step).astype(int) + 1
    ax = [lo[i] + np.arange(n[i]) * step for i in range(3)]
    g = np.stack(np.meshgrid(*ax, indexing="ij"), -1).reshape(-1, 3)
    d = f(g).reshape(n)
    grid = openvdb.FloatGrid(1e3)
    grid.copyFromArray(d.astype(np.float32))
    pts, quads = grid.convertToQuads(0.0)
    pts = pts * step + lo
    me = bpy.data.meshes.new("tmp")
    me.from_pydata(pts.tolist(), [], quads[:, ::-1].tolist())
    ob = bpy.data.objects.new("tmp", me)
    bpy.context.collection.objects.link(ob)
    tri = ob.modifiers.new("t", "TRIANGULATE")
    dec = ob.modifiers.new("d", "DECIMATE")
    dec.ratio = min(1, tris / (2 * len(quads)))
    ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    v = np.array([x.co[:] for x in ev.vertices])
    faces = [list(q.vertices) for q in ev.polygons]
    bpy.data.objects.remove(ob)
    for _ in range(4):
        gr, ln = grad(f, v)
        v = v - gr * np.clip(f(v) / np.maximum(ln, 0.3), -2, 2)[:, None]
    nrm, _ = grad(f, v, 0.8)
    a, b, c = (v[[q[i] for q in faces]] for i in range(3))
    if (np.cross(b - a, c - a) * nrm[[q[0] for q in faces]]).sum() < 0:
        faces = [q[::-1] for q in faces]
    return Piece(v, faces, nrm, mat)


def cast(f, o, d, far=260.0):
    """March rays (origin, direction) onto a field."""
    t = np.zeros(len(o))
    sign = -1 if f(o[:1])[0] < 0 else 1
    for _ in range(140):
        t = np.minimum(t + sign * np.clip(f(o + d * t[:, None]), -4, 4) * 0.7, far)
    return o + d * t[:, None]


def patch(f, o, d, nu, nv, lift, mat, uv=None, closed=False, skirt=3.0):
    """A (nu x nv) grid of rays laid on a surface like a sticker, with its rim sunk into the surface."""
    p = cast(f, o, d)
    n, _ = grad(f, p, 0.8)
    top = p + n * lift
    idx = np.arange(nu * nv).reshape(nu, nv)
    faces = []
    for i in range(nu if closed else nu - 1):
        for j in range(nv - 1):
            k = (i + 1) % nu
            faces.append([idx[i, j], idx[k, j], idx[k, j + 1], idx[i, j + 1]])
    if closed:
        loops = [idx[:, 0], idx[::-1, -1]]
    else:
        loops = [np.concatenate([idx[:, 0], idx[-1, 1:], idx[-2::-1, -1], idx[0, -2:0:-1]])]
    v, nn, uvs = [top], [n], [uv] if uv is not None else None
    base = nu * nv
    mid = top.mean(0)
    for lp in loops:
        m = len(lp)
        run = np.roll(top[lp], -1, 0) - np.roll(top[lp], 1, 0)
        rim = np.cross(run, n[lp])
        rim /= np.maximum(np.linalg.norm(rim, axis=1, keepdims=True), 1e-6)
        if closed:          # both loops of a ring: away from the ring's middle line
            rim *= np.sign(((top[lp] - top.reshape(nu, nv, 3).mean(1)[lp // nv]) * rim).sum(1, keepdims=True) + 1e-9)
        elif ((top[lp] - mid) * rim).sum() < 0:
            rim = -rim
        rim = rim + n[lp] * 0.5
        rim /= np.linalg.norm(rim, axis=1, keepdims=True)
        v += [top[lp], p[lp] - n[lp] * skirt]
        nn += [rim, rim]
        if uvs is not None:
            uvs += [uv[lp], uv[lp]]
        for i in range(m):
            k = (i + 1) % m
            q = [base + k, base + i, base + m + i, base + m + k]
            a = np.cross(v[-2][i] - v[-2][k], v[-1][i] - v[-2][k])
            faces.append(q if a @ rim[i] > 0 else q[::-1])
        base += 2 * m
    v, nn = np.concatenate(v), np.concatenate(nn)
    faces = [[int(x) for x in q] for q in faces]
    main = nu * (nv - 1) if closed else (nu - 1) * (nv - 1)
    q = faces[main // 2 + 1]
    if np.cross(v[q[1]] - v[q[0]], v[q[2]] - v[q[0]]) @ nn[q[0]] < 0:
        faces[:main] = [q[::-1] for q in faces[:main]]
    return Piece(v, faces, nn, mat, np.concatenate(uvs) if uvs is not None else None)


def lerp(a, b, t):
    return a + (b - a) * t


# ───────────────────────────── clothes details ─────────────────────────────

def stripe():
    nu, nv = 44, 3
    o, d = [], []
    for i in range(nu):
        a = 2 * math.pi * i / nu
        s, c = math.sin(a), -math.cos(a)
        for j in range(nv):
            z = (281 - 12 * abs(s) ** 2.4 if c < 0 else 265 - 2.5 * abs(s)) + (j - 1) * 6.5
            o.append((0, -2, z))
            d.append((s, c, 0))
    return patch(f_torso, V(*o), V(*d), nu, nv, 1.3, "Jacket Stripe", closed=True)


def placket():
    nu, nv = 5, 14
    o = [(lerp(-9.5, 9.5, i / 4), -150, lerp(197, 322, j / 13)) for i in range(nu) for j in range(nv)]
    return patch(f_torso, V(*o), np.tile(V(0, 1, 0), (len(o), 1)), nu, nv, 3.4, "Jacket Trim", skirt=4)


def throat_tab():
    nu, nv = 5, 8
    o = [(lerp(-9.5, 9.5, i / 4), -150, lerp(305, 331, j / 7)) for i in range(nu) for j in range(nv)]
    return patch(f_hood, V(*o), np.tile(V(0, 1, 0), (len(o), 1)), nu, nv, 2.4, "Jacket Trim", skirt=5)


def collar_inside():
    nu, nv = 32, 4
    o, d = [], []
    for i in range(nu):
        a = 2 * math.pi * i / nu
        s, c = math.sin(a), -math.cos(a)
        front = min(1, max(0, 1 - (abs(s) * 47 - 9) / 38)) * (c < 0)
        for j in range(nv):
            o.append((0, 4, lerp(322, 343, j / 3) - 17 * front - 3 * c))
            d.append((s, c, 0))
    return patch(f_hood, V(*o), V(*d), nu, nv, 0.5, "Jacket Dark", closed=True, skirt=1.5)


def hem_accents():
    out = []
    for side in (-1, 1):
        nu, nv = 5, 6
        o, d = [], []
        for i in range(nu):
            for j in range(nv):
                t = j / (nv - 1)
                a = math.radians(lerp(lerp(46, 51, t), lerp(66, 55, t), i / (nu - 1)))
                o.append((0, -6, lerp(197, 226, t)))
                d.append((side * math.sin(a), -math.cos(a), 0))
        out.append(patch(f_torso, V(*o), V(*d), nu, nv, 1.2, "Jacket Trim"))
    return out


def shoe_stripes():
    out = []
    for side in (-1, 1):
        nu, nv = 18, 4
        o, d = [], []
        for i in range(nu):
            a = lerp(0.03, math.pi - 0.03, i / (nu - 1))
            for j in range(nv):
                y = lerp(11, -21, j / 3) - 35 * math.sin(a)
                o.append((0, y, 17))
                d.append((math.cos(a), 0, math.sin(a)))
        pc = patch(shoe_upper, V(*o), V(*d), nu, nv, 1.4, "Boots Stripe")
        pc.v = shoe_world(pc.v, side)
        pc.n = shoe_world(pc.n, side) - shoe_world(np.zeros((1, 3)), side)
        if side < 0:
            pc.f = [q[::-1] for q in pc.f]
        out.append(pc)
    return out


def shoe_heels():
    """The darker ankle over the heel, behind the white band."""
    out = []
    for side in (-1, 1):
        nu, nv = 22, 4
        o, d = [], []
        for i in range(nu):
            a = math.radians(lerp(-112, 112, i / (nu - 1)))
            for j in range(nv):
                o.append((0, 12, lerp(36, 56, j / 3)))
                d.append((math.sin(a), math.cos(a), 0))
        pc = patch(shoe_upper, V(*o), V(*d), nu, nv, 0.8, "Boots Dark")
        pc.v = shoe_world(pc.v, side)
        pc.n = shoe_world(pc.n, side) - shoe_world(np.zeros((1, 3)), side)
        if side < 0:
            pc.f = [q[::-1] for q in pc.f]
        out.append(pc)
    return out


# ───────────────────────────── hair ─────────────────────────────

HC = V(0, 4, 432)        # centre of the hair


def h(x, z, lift=0.0, back=False):
    """A point on the hair's round hull seen from the front (or the back)."""
    rr = 88 + lift
    y = math.sqrt(max(rr * rr - x * x - (z - HC[2]) ** 2, 0))
    return HC + V(x, y if back else -y, z - HC[2])


def clump(pts, width, thick, segs=14, belly=0.45, root=0.55, blunt=2.3, centre=None):
    """One lock of hair: a ridged leaf with a soft point, swept along the given points."""
    P = np.array(pts, float)
    centre = HC if centre is None else centre
    n = len(P)
    ext = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
    C = []
    for s in (1 - (1 - np.linspace(0, 1, segs)) ** 1.5) * (n - 1):
        i = min(int(s), n - 2)
        t = s - i
        a, b, c, d = ext[i], ext[i + 1], ext[i + 2], ext[i + 3]
        C.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    C = np.array(C)
    T = np.gradient(C, axis=0)
    T /= np.linalg.norm(T, axis=1, keepdims=True)
    sec = [(-1, -0.1), (-0.86, 0.36), (-0.5, 0.76), (0, 1), (0.5, 0.76), (0.86, 0.36), (1, -0.1), (0.55, -0.6), (-0.55, -0.6)]
    m = len(sec)
    v = []
    for i in range(segs - 1):
        s = 1 - (1 - i / (segs - 1)) ** 1.5
        k = lerp(root, 1, math.sin(s / belly * math.pi / 2)) if s < belly else \
            max(0.0, 1 - ((s - belly) / (1 - belly)) ** blunt) ** 0.8
        out = C[i] - centre
        out -= T[i] * (out @ T[i])
        out /= np.linalg.norm(out)
        side = np.cross(T[i], out)
        for x, y in sec:
            v.append(C[i] + side * x * width * k + out * y * thick * (0.25 + 0.75 * k))
    v.append(C[-1])
    f = []
    for i in range(segs - 2):
        for j in range(m):
            q = (j + 1) % m
            f.append([i * m + j, i * m + q, (i + 1) * m + q, (i + 1) * m + j])
    tip = len(v) - 1
    for j in range(m):
        f.append([(segs - 2) * m + j, (segs - 2) * m + (j + 1) % m, tip])
    f.append(list(range(m))[::-1])
    v = np.array(v)
    q = f[2 * m + 2]
    if np.cross(v[q[1]] - v[q[0]], v[q[2]] - v[q[0]]) @ (v[q[0]] - C[2]) < 0:
        f = [q[::-1] for q in f]
    return Piece(v, f, None, "Hair")


CAP_C, CAP_R = V(-1, 0, 432), V(83, 82, 82)
CROWN = V(8, -34, 508)


def f_cap(p):
    q = p.copy()
    q[:, 2] = np.where(q[:, 2] < CAP_C[2], CAP_C[2] + (q[:, 2] - CAP_C[2]) * 82 / 88, q[:, 2])
    d = ellipsoid(q, CAP_C, CAP_R)
    # open at the face, cut at the nape
    face = ellipsoid(p, (0, -95, 402), (68, 72, 58))
    d = smax(d, -face, 6)
    d = smax(d, -smax(p[:, 1] - 10, p[:, 2] - 418, 14), 5)      # the side of the face, up to behind the ears
    return smax(d, 354 - p[:, 2], 8)


def over(tip, start=CROWN, n=11, sink=-4):
    """A path over the head from the crown to a tip: hugs the cap, then lifts off toward the tip."""
    tip, a = V(*tip), (V(*start) - CAP_C) / CAP_R
    b = (tip - CAP_C) / CAP_R
    ra, rb = np.linalg.norm(a), np.linalg.norm(b)
    a, b = a / ra, b / rb
    w = math.acos(np.clip(a @ b, -1, 1))
    out = []
    for t in np.linspace(0, 1, n):
        d = (math.sin((1 - t) * w) * a + math.sin(t * w) * b) / math.sin(w)
        k = 1 + sink / 82 + (rb - 1 - sink / 82) * t ** 3.2
        out.append(CAP_C + d * CAP_R * k)
    return np.array(out)


def soft_line(pts, n=17):
    """Evenly spaced points on a soft curve through pts."""
    P = np.array(pts, float)
    e = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
    out = []
    for s in np.linspace(0, len(P) - 1, 80):
        i = min(int(s), len(P) - 2)
        t = s - i
        a, b, c, d = e[i:i + 4]
        out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    out = np.array(out)
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(out, axis=0), axis=1))]
    return np.stack([np.interp(np.linspace(0, L[-1], n), L, out[:, k]) for k in range(3)], 1)


def f_lock(p, pts, w, t, root=0.4, belly=0.52, tip=0.17):
    """A flat pointed leaf along a line: half width w across the head, t up from it."""
    line = soft_line(pts)
    T = np.gradient(line, axis=0)
    T /= np.linalg.norm(T, axis=1, keepdims=True)
    up = line - CAP_C
    up -= T * (up * T).sum(1, keepdims=True)
    up /= np.linalg.norm(up, axis=1, keepdims=True)
    s = np.linspace(0, 1, len(line))
    rad = w * np.where(s < belly, root + (1 - root) * np.sin(np.minimum(s / belly, 1) * math.pi / 2),
                       tip + (1 - tip) * (1 - (np.maximum(s - belly, 0) / (1 - belly)) ** 1.8))
    out = np.full(len(p), 40.0)
    near = np.nonzero(((p > line.min(0) - w - 12) & (p < line.max(0) + w + 12)).all(1))[0]      # the rest is far away
    if not len(near):
        return out
    p = p[near]
    best = None
    for i in range(len(line) - 1):
        ax = line[i + 1] - line[i]
        L2 = ax @ ax
        q = p - line[i]
        h = np.clip(q @ ax / L2, 0, 1)
        q = q - h[:, None] * ax
        u = (q * (up[i] + h[:, None] * (up[i + 1] - up[i]))).sum(1)
        flat = np.sqrt(np.maximum((q * q).sum(1) - u * u, 0) + (u * w / t) ** 2)
        d = (flat - (rad[i] + (rad[i + 1] - rad[i]) * h)) * (0.5 + 0.5 * t / w)
        best = d if best is None else np.minimum(best, d)
    out[near] = np.minimum(best, 40)
    return out


def boy_locks():
    """Tips read off the sheet's three views; every lock fans out from the crown."""
    return [
        # fringe leaf, down to between the brows, and its inside, which rests on the forehead
        ([(9, -42, 505), (8, -68, 492), (5, -84, 474), (2, -91, 454), (0, -90, 435), (-2, -84, 417)], 29, 12, {}),
        ([(8, -60, 490), (5, -74, 470), (2, -78, 450), (0, -78, 434), (-2, -78, 421)], 22, 10, {}),
        # swept over the temples
        ([(6, -44, 502), (-28, -62, 484), (-62, -56, 457), (-86, -26, 428), (-101, 8, 404)], 33, 13, {}),
        ([(12, -44, 502), (34, -62, 484), (62, -56, 457), (80, -26, 428), (89, 8, 399)], 32, 13, {}),
        # out to the sides
        (over((-109, 44, 448)), 29, 12, {}), (over((99, 44, 440)), 29, 12, {}),
        # high, to the back corners
        (over((-84, 58, 507)), 25, 11, {}), (over((88, 54, 495)), 25, 11, {}),
        # back: a pair, and the big leaf down the middle
        (over((-64, 92, 432)), 30, 11, {}), (over((64, 92, 432)), 30, 11, {}),
        (over((-2, 74, 379), n=14), 35, 14, dict(root=0.3, belly=0.6)),
        # the two tufts
        ([(12, -34, 500), (-2, -24, 516), (-18, -10, 528), (-36, 4, 536)], 14, 10, dict(root=0.8)),
        ([(18, -36, 498), (24, -44, 512), (30, -51, 522), (34, -55, 528)], 13, 11, dict(root=0.9, tip=0.45)),
        # the nape, seen below the ears
        ([(-52, 48, 398), (-56, 42, 378), (-59, 31, 361)], 15, 7, {}), ([(52, 48, 398), (55, 42, 378), (57, 31, 361)], 15, 7, {}),
        # in front of the ears
        ([(-70, -12, 432), (-70, -11, 410), (-64, -8, 386)], 13, 8, dict(root=0.9, belly=0.3)),
        ([(70, -12, 432), (70, -11, 410), (63, -8, 388)], 13, 8, dict(root=0.9, belly=0.3)),
    ]


def f_boy_hair(p):
    d = f_cap(p)
    for line, w, t, o in boy_locks():
        d = smin(d, f_lock(p, line, w, t, **o), 2.5)
    return d


# ───────────────────────────── face ─────────────────────────────

EYE = (35.5, 401) if GIRL else (32.2, 400.5)
EYE_R = (16.2, 18.8) if GIRL else (14.8, 18.8)
IRIS = 31.0 if GIRL else 27.6
ATLAS = 256              # left half: the eye; right half: flat colour swatches
SWATCH = {"dark": (0.17, 0.11, 0.15), "brow": (0.36, 0.20, 0.16), "mouth": (0.50, 0.14, 0.13),
          "tongue": (0.93, 0.47, 0.42), "smile": (0.76, 0.40, 0.31), "white": (1, 1, 1), "nose": (0.95, 0.60, 0.46)}


def face_texture(path):
    n, ss = ATLAS, 4
    h, w = n * ss, n * ss
    y, x = np.mgrid[0:h, 0:w]
    u, v = (x + 0.5) / w * 2 - 1, 1 - (y + 0.5) / h * 2
    im = np.ones((h, w, 3)) * V(0.98, 0.98, 1.0)

    def put(mask, col):
        im[mask] = col[mask] if isinstance(col, np.ndarray) and col.ndim == 3 else col

    top = np.clip((v - 0.15) / 0.6, 0, 1)[..., None]
    im = im * (1 - top) + V(0.80, 0.78, 0.90) * top          # the lid's shadow on the white
    # tall iris, close to the nose (drawn for the kid's left eye, mirrored for the right)
    iu = u + 0.31
    t = np.clip((0.30 - v) / 1.0, 0, 1)[..., None]
    put((iu / 0.70) ** 2 + (v / 0.95) ** 2 < 1, V(0.07, 0.17, 0.42) * (1 - t) + V(0.06, 0.42, 0.76) * t)
    put((iu / 0.36) ** 2 + ((v + 0.02) / 0.50) ** 2 < 1, V(0.05, 0.09, 0.27))
    eye = im.reshape(n, ss, n, ss, 3).mean((1, 3))
    sheet = np.ones((n, n * 2, 3))
    sheet[:, :n] = eye
    cw = n // 4
    for i, c in enumerate(SWATCH.values()):
        r, k = divmod(i, 4)
        sheet[r * cw:(r + 1) * cw, n + k * cw:n + (k + 1) * cw] = c
    img = bpy.data.images.new("kid_face", n * 2, n)
    px = np.ones((n, n * 2, 4), np.float32)
    px[..., :3] = sheet[::-1]
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    return img


def swatch_uv(name, count):
    r, k = divmod(list(SWATCH).index(name), 4)
    return np.tile(V(0.5 + (k + 0.5) / 8, 1 - (r + 0.5) / 4), (count, 1))


def face_patch(pts, nu, nv, lift, uv, closed=False):
    o = np.array([(x, -150, z) for x, z in pts], float)
    return patch(f_head, o, np.tile(V(0, 1, 0), (len(o), 1)), nu, nv, lift, "Face", uv, closed, skirt=1.5)


def disc(cx, cz, rx, rz, lift, colour, nu=20, nv=4, shape=None):
    pts, uv = [], []
    for i in range(nu):
        a = 2 * math.pi * i / nu
        for j in range(nv):
            r = lerp(0.002, 1, j / (nv - 1))
            x, z = r * math.cos(a), r * math.sin(a)
            if shape:
                x, z = shape(x, z)
            pts.append((cx + x * rx, cz + z * rz))
            uv.append((0.25 + x * 0.245 * (1 if cx >= 0 else -1), 0.5 + z * 0.49))
    uv = np.array(uv) if colour is None else swatch_uv(colour, len(pts))
    return face_patch(pts, nu, nv, lift, uv, True)


def stroke(line, widths, lift, colour):
    line = np.array(line, float)
    t = np.gradient(line, axis=0)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    side = np.stack([-t[:, 1], t[:, 0]], 1)
    pts = []
    for q, s, w in zip(line, side, widths):
        for j in (-1, 0, 1):
            pts.append(q + s * w * j)
    return face_patch(pts, len(line), 3, lift, swatch_uv(colour, len(pts)))


def arc(cx, cz, rx, rz, a0, a1, n):
    return [(cx + rx * math.cos(math.radians(lerp(a0, a1, i / (n - 1)))),
             cz + rz * math.sin(math.radians(lerp(a0, a1, i / (n - 1))))) for i in range(n)]


def taper(n, w, lo=0.25):
    return [w * lerp(lo, 1, math.sin(math.pi * i / (n - 1)) ** 0.6) for i in range(n)]


def eye_open(s):
    cx, cz = s * EYE[0], EYE[1]
    # lid line: starts thin over the inner corner, thickest over the outer half, ends in a point
    n = 16
    line = [(cx + s * (EYE_R[0] + 1.2) * math.cos(math.radians(q)), cz + (EYE_R[1] + 1.0) * math.sin(math.radians(q)))
            for q in np.linspace(140, -8, n)]
    w = [(3.0 if GIRL else 2.5) * min(1, 0.35 + i / (n - 1) * 2.2) * min(1, (1 - i / (n - 1)) * 2.6 + 0.12) for i in range(n)]
    eye = [disc(cx, cz, *EYE_R, 0.5, None, 26, 5), stroke(line, w, 1.1, "dark"),
           disc(s * IRIS - 4.8, 409, 2.6, 3.4, 1.0, "white", 12, 2)]
    return eye + girl.lashes(ME, s) if GIRL else eye


def eye_shut(s):
    return [stroke(arc(s * EYE[0], EYE[1] - 9, 16.5, 11, 8, 172, 14), taper(14, 2.9, 0.4), 1.1, "dark")]


def eye_blink(s):
    """A lid closed for a moment: a soft downward line, not the upward arc of a laugh."""
    return [stroke(arc(s * EYE[0], EYE[1] - 5, 16.5, 7, 188, 352, 14), taper(14, 2.9, 0.45), 1.1, "dark")]


def brow(s, up=0):
    line = [(s * lerp(21.5, 43.5, t), 430 + up + (3 if GIRL else 0) + 4.5 * math.sin(math.pi * (0.2 + 0.62 * t)) - 2.5 * t) for t in np.linspace(0, 1, 9)]
    return stroke(line, [(2.7 if GIRL else 3.3) * k for k in (0.45, 0.9, 1, 1, 1, 0.95, 0.85, 0.65, 0.25)], 1.1, "brow")


def smile(w=14, d=5, z=369):
    line = [(x, z + d * (x / w) ** 2 - d) for x in np.linspace(-w, w, 11)]
    return stroke(line, taper(11, 1.15, 0.5), 0.8, "smile")


def faces():
    happy = lambda x, z: (x * (1 if z > 0 else 0.97), (z if z < 0 else z * 0.05) + 0.12 * x * x)
    egg = lambda x, z: (x * (1 - 0.18 * z), z)
    both = lambda f: [q for s in (-1, 1) for q in f(s)]
    return {
        "Face Neutral": both(eye_open) + [brow(-1), brow(1), smile()],
        "Face Happy": both(eye_shut) + [brow(-1, 3), brow(1, 3), disc(0, 371.5, 18.5, 17.5, 0.8, "mouth", 26, 4, happy),
                                        disc(0, 360.5, 10, 4.2, 1.3, "tongue", 14, 3)],
        "Face Surprised": both(eye_open) + [brow(-1, 5), brow(1, 5), disc(0, 366, 9, 10, 0.8, "mouth", 20, 4, egg),
                                            disc(0, 360.5, 5.8, 3.4, 1.3, "tongue", 12, 3)],
        "Face Blink": both(eye_blink) + [brow(-1, -1), brow(1, -1), smile()],
        "Face Wink": (eye_shut(-1) + eye_open(1) if GIRL else eye_open(-1) + eye_shut(1)) + [brow(-1), brow(1), smile()],
    }


# ───────────────────────────── bones and weights ─────────────────────────────

SH, EL, WR, FT = V(40, 4, 306), V(75, 16, 271), V(111, 24, 232), V(146, 28, 193)
HP, KN, AN = V(29, -4, 178), V(39, -1, 114), V(50, 10, 44)


def bones():
    b = {"General": (V(0, 0, 0), V(0, 0, 100), None),
         "Bone.002": (V(0, 0, 192), V(0, 0, 168), "General"),
         "Body": (V(0, 0, 192), V(0, 4, 255), "Bone.002"),
         "Body_2": (V(0, 4, 255), V(0, 4, 318), "Body"),
         "head": (V(0, 3, 335), V(0, 3, 420), "Body_2"),
         "mouth": (V(0, -40, 372), V(0, -66, 366), "head")}
    for s, n in ((1, "L"), (-1, "R")):
        m = V(s, 1, 1)
        b["H." + n] = (V(0, 4, 306), SH * m, "Body_2")
        b["hand." + n] = (SH * m, EL * m, "H." + n)
        b["hand_2." + n] = (EL * m, WR * m, "hand." + n)
        b["fingers." + n] = (WR * m, FT * m, "hand_2." + n)
        b["leg." + n] = (HP * m, KN * m, "Bone.002")
        b["shin." + n] = (KN * m, AN * m, "leg." + n)
        b["ik." + n] = (AN * m, AN * m - V(0, 0, 6), "General")
        b["foot." + n] = (AN * m, AN * m - V(0, 60, 0), "ik." + n)
    return girl.bones(b) if GIRL else b


def ramp(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)         # a > b gives a falling ramp
    return t * t * (3 - 2 * t)


def spine_w(p):
    z = p[:, 2]
    up, mid = ramp(z, 235, 285), ramp(z, 190, 232)
    return {"Body_2": up, "Body": (1 - up) * mid, "Bone.002": (1 - up) * (1 - mid)}


def w_jacket(p):
    m = mirror(p)
    a = (m - SH) @ ((WR - SH) / np.linalg.norm(WR - SH))
    arm = ramp(f_torso(p), 5, 17) * ramp(a, -14, 10)
    fore = ramp(a, 34, 64)
    w = {k: v * (1 - arm) for k, v in spine_w(p).items()}
    for s, n in ((1, "L"), (-1, "R")):
        on = (p[:, 0] * s > 0) * arm
        w["hand." + n], w["hand_2." + n] = on * (1 - fore), on * fore
    return w


def sided(p, name):
    return {name + ".L": (p[:, 0] > 0) * 1.0, name + ".R": (p[:, 0] <= 0) * 1.0}


def w_pants(p):
    z, x = p[:, 2], p[:, 0]
    leg = 1 - ramp(z, 150, 196)
    shin = 1 - ramp(z, 94, 134)
    # cargo pockets ride rigidly on the thigh, or a bent leg shears them
    pocket = ramp(np.abs(x), 57, 64) * ramp(z, 104, 114) * (1 - ramp(z, 168, 178))
    leg = leg + (1 - leg) * pocket
    shin = shin * (1 - pocket)
    left = ramp(x, -7, 7)
    return {"Bone.002": 1 - leg, "leg.L": leg * (1 - shin) * left, "leg.R": leg * (1 - shin) * (1 - left),
            "shin.L": leg * shin * left, "shin.R": leg * shin * (1 - left)}


def w_head(p):
    h = ramp(p[:, 2], 322, 348)
    return {"head": h, "Body_2": 1 - h}


only = lambda name: (lambda p: {name: np.ones(len(p))})
W = {"Head": w_head, "Hair": only("head"), "Jacket": w_jacket, "Hood": only("Body_2"),
     "Cuffs": lambda p: sided(p, "hand_2"), "Gloves": lambda p: sided(p, "fingers"), "Pants": w_pants,
     "Boots": lambda p: sided(p, "foot")}


# ───────────────────────────── Blender objects ─────────────────────────────

def material(name, image):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes["Principled BSDF"]
    c = [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in COLOURS[name]]
    bsdf.inputs["Base Color"].default_value = (*c, 1)
    bsdf.inputs["Roughness"].default_value = 0.9
    bsdf.inputs["Specular IOR Level"].default_value = 0.1
    m.diffuse_color = (*c, 1)
    if name == "Face":
        t = m.node_tree.nodes.new("ShaderNodeTexImage")
        t.image = image
        m.node_tree.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    return m


def fit_hair(v):
    """Squeeze the girl's hair about its centre so its outline lands on the sheet's in all three views."""
    # left (-x), right (+x), front (-y), back (+y), top
    xl, xr, yf, yb, zt = 0.965, 0.94, 0.98, 0.97, 0.925
    d = v - HC
    d[:, 0] *= np.where(d[:, 0] > 0, xr, xl)
    d[:, 1] *= np.where(d[:, 1] > 0, yb, yf)
    d[:, 2] *= np.where(d[:, 2] > 0, zt, 1)
    return HC + d


SOFTEN = {"Jacket": 10, "Pants": 5}


def soften(w, v, pieces, rounds):
    """Blur the weights over the cloth (piece 0) so it bends without creases; trims copy the cloth under them."""
    n = len(pieces[0].v)
    e = np.array([(q[i], q[i - 1]) for q in pieces[0].f for i in range(len(q))])
    e = np.vstack([e, e[:, ::-1]])
    count = np.bincount(e[:, 0], minlength=n)
    out = {}
    d, near = [], []
    for p in v[n:]:
        r = ((v[:n] - p) ** 2).sum(1)
        i = np.argpartition(r, 4)[:4]
        near.append(i)
        d.append(1 / (r[i] + 1))
    for k, x in w.items():
        y = np.array(x[:n], float)
        for _ in range(rounds):
            y = 0.5 * y + 0.5 * np.bincount(e[:, 0], y[e[:, 1]], minlength=n) / count
        if len(near):
            y = np.r_[y, (y[np.array(near)] * np.array(d)).sum(1) / np.array(d).sum(1)]
        out[k] = y
    return out


def build(name, pieces, weights, mats, rig):
    v = np.concatenate([p.v for p in pieces])
    faces, mi, off = [], [], 0
    used = list(dict.fromkeys(p.mat for p in pieces))
    for p in pieces:
        faces += [[int(i) + off for i in q] for q in p.f]
        mi += [used.index(p.mat)] * len(p.f)
        off += len(p.v)
    me = bpy.data.meshes.new(name)
    raw = v
    if GIRL:
        if name in ("Hair", "Hair Cap"):
            v = fit_hair(v)
        v = girl.stretch(v)
    me.from_pydata((v * K).tolist(), [], faces)
    for u in used:
        me.materials.append(mats[u])
    me.polygons.foreach_set("material_index", mi)
    me.polygons.foreach_set("use_smooth", [True] * len(faces))
    uvl = me.uv_layers.new(name="UVMap")
    uv = np.concatenate([p.uv if p.uv is not None else np.zeros((len(p.v), 2)) for p in pieces])
    li = np.zeros(len(me.loops), int)
    me.loops.foreach_get("vertex_index", li)
    uvl.data.foreach_set("uv", uv[li].ravel())
    if all(p.n is not None for p in pieces):
        me.normals_split_custom_set_from_vertices(np.concatenate([p.n for p in pieces]).tolist())
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    w = weights(raw)
    if name in SOFTEN:
        w = soften(w, raw, pieces, SOFTEN[name])
    if len(w) > 4:                                 # Unity skins with four bones at most
        x = np.array(list(w.values()), float)
        x[x < np.sort(x, axis=0)[-4]] = 0
        w = dict(zip(w, x))
    tot = sum(w.values())
    for b, x in w.items():
        g = ob.vertex_groups.new(name=b)
        for i in np.nonzero(x / tot > 0.005)[0]:
            g.add([int(i)], float(x[i] / tot[i]), "REPLACE")
    ob.parent = rig
    ob.modifiers.new("Armature", "ARMATURE").object = rig
    return ob


def armature():
    arm = bpy.data.armatures.new("Armature")
    rig = bpy.data.objects.new("Armature", arm)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for n, (h, t, par) in bones().items():
        e = arm.edit_bones.new(n)
        if GIRL:
            h, t = girl.stretch(np.array([h, t]))
        e.head, e.tail = Vector(h * K), Vector(t * K)
        if par:
            e.parent = arm.edit_bones[par]
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    img = face_texture(os.path.join(OUT, "kid_face.png"))
    mats = {n: material(n, img) for n in COLOURS}
    rig = armature()
    F = field_piece
    parts = {
        "Head": [F(f_head, (-98, -86, 308), (98, 90, 516), 2.5, 2600, "Skin")],
        "Hair": [] if GIRL else [F(f_boy_hair, (-118, -118, 346), (112, 112, 544), 2, 7500, "Hair")],
        "Jacket": [F(f_jacket, (-138, -68, 186), (138, 62, 344), 2.5, 2200, "Jacket"),
                   stripe(), placket(), *hem_accents()],
        "Hood": [F(f_hood, (-72, -58, 268), (72, 76, 362), 2.5, 1300, "Jacket"), throat_tab(), collar_inside()],
        "Cuffs": [F(f_cuff, (-148, -14, 196), (148, 62, 272), 2.5, 500, "Jacket Cuff")],
        "Gloves": [F(f_glove, (-166, -16, 172), (166, 62, 262), 2, 2000, "Gloves")],
        "Pants": [F(f_pants, (-96, -56, 40), (96, 62, 220), 2.5, 2400, "Pants")],
        "Boots": [F(f_shoe, (-114, -84, 4), (114, 70, 74), 2.5, 900, "Boots"),
                  F(f_sole, (-114, -88, -4), (114, 74, 22), 2, 700, "Boots Sole"), *shoe_heels(), *shoe_stripes()],
    }
    total = 0
    for n, pieces in parts.items():
        if n == "Hair" and GIRL:
            ob = build("Hair Cap", [F(lambda p: girl.f_hair(ME, p), (-112, -108, 338), (106, 112, 530), 2, 6500, "Hair")],
                       W[n], mats, rig)
            extra = [build("Hair", girl.locks(ME), W[n], mats, rig),
                     build("Ponytail", [F(lambda p: girl.f_tail(ME, p), (-112, 50, 262), (34, 146, 392), 2, 2200, "Hair")], lambda p: girl.w_tail(ME, p), mats, rig),
                     build("Hair Tie", [F(lambda p: girl.tie(ME, p), (-34, 56, 348), (18, 108, 404), 2, 360, "Hair Tie")],
                           W[n], mats, rig)]
            for e in extra:
                e.data.calc_loop_triangles()
                total += len(e.data.loop_triangles)
        elif n == "Hair":
            ob = build("Hair", pieces, W[n], mats, rig)
        else:
            ob = build(n, pieces, W[n], mats, rig)
        ob.data.calc_loop_triangles()
        total += len(ob.data.loop_triangles)
    for n, pieces in faces().items():
        ob = build(n, pieces, only("head"), mats, rig)
        ob.data.calc_loop_triangles()
        print("KID", n, len(ob.data.loop_triangles))
    print("KID tris without faces", total)
    finish(NAME, img)


def finish(name, img):
    """Save <name>.blend beside the scripts and <name>.fbx in the out dir."""
    if PREVIEW:
        import preview
        preview.render(PREVIEW)
    for o in bpy.data.objects:
        o.hide_render = False
        o.hide_set(o.name.startswith("Face ") and o.name != "Face Neutral")
    img.pack()
    here = os.path.dirname(os.path.abspath(__file__))    # not in Assets: Unity would import a .blend
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(here, name + ".blend"))
    for o in bpy.data.objects:
        o.hide_set(False)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), object_types={"ARMATURE", "MESH"},
                             add_leaf_bones=True, bake_anim=False, mesh_smooth_type="OFF",
                             apply_scale_options="FBX_SCALE_ALL", use_armature_deform_only=False)
    print("KID done")


kid_bones = bones                             # make_instructor.py swaps bones() for its own
ME = types.SimpleNamespace(**globals())      # the shared helpers, for girl.py
if __name__ == "__main__":
    main()
