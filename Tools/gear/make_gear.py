"""Ski goggles and skis for the Gear Up skier, modelled after their icons (Assets/Imported/Icons/goggles.png, skis.png).
Own work, no licences.

  blender -b --factory-startup -P Tools/gear/make_gear.py -- Assets/Personal/Models/Gear

goggles.fbx  "Goggles" (frame, lens, foam) + "Strap Helmet" / "Strap Bare" (over the helmet / straight on the head).
             Metres in the skier's space (skier_1, x right, y up, z forward), origin = ORIGIN: made to measure for
             skier_1's face and Assets/Imported/Models/helmet.obj, whose radii are the two tables below.
skis.fbx     "Skis" = the pair base to base, tips +z, 1.2 m long, centred; bindings and two ski straps included.
*_paint.png  what to paint, read by SkierOutfit's GearPaint: R = shade, G = keeps its own grey (white stripes, black foam),
             B = how far the item's colour is lightened (lens)."""
import math, os, sys
import bpy
import numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
ORIGIN = (0, 1.17, 0.41)
# radius round ORIGIN's axis every 6 degrees from the front, measured along the strap's path on helmet + head / head alone
HELMET = [.1735, .1661, .1604, .1568, .155, .155, .1566, .1586, .1625, .1685, .1769, .1885, .204, .2034, .2014, .2017, .2042, .209,
          .2135, .2179, .2251, .2334, .2416, .2404, .2389, .2396, .2428, .2437, .2411, .241, .2436]
BARE = [.1735, .1661, .1604, .1568, .155, .155, .1566, .1575, .1602, .1648, .1717, .1692, .1686, .1691, .1709, .1738, .1694, .1666,
        .1656, .1664, .1691, .1738, .1809, .1907, .1931, .191, .1909, .193, .1973, .204, .204]


class Part:
    """flat-shaded polygons with a uv per corner"""
    def __init__(self): self.f = []

    def poly(self, pts, uvs, out):
        """out = a direction the face must look toward"""
        pts, uvs = [Vector(p) for p in pts], list(uvs)
        n = Vector((0, 0, 0))
        for i in range(1, len(pts) - 1): n += (pts[i] - pts[0]).cross(pts[i + 1] - pts[0])
        if n.length < 1e-9: return
        if n.dot(Vector(out)) < 0: pts.reverse(); uvs.reverse()
        self.f.append((pts, uvs))

    def build(self, name, mat):
        me = bpy.data.meshes.new(name)
        verts, faces, uv = [], [], []
        for pts, uvs in self.f:
            # game space (x right, y up, z forward; left-handed) -> Blender; the mirror flips the winding, hence reversed
            faces.append(list(range(len(verts), len(verts) + len(pts))))
            verts += [(-p.x, -p.z, p.y) for p in reversed(pts)]
            uv += reversed(uvs)
        me.from_pydata(verts, [], faces)
        layer = me.uv_layers.new(name="UVMap")
        for i, c in enumerate(uv): layer.data[i].uv = c
        me.materials.append(mat)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


# ───────────── goggles ─────────────
SW = 16   # palette swatches in a row
FRAME, FRAME_LIT, FRAME_DARK, FOAM, STRAP, STRAP_DARK, STRIPE, RIM = range(8)
LENS = 8  # 8..15 = lens facets, dark to bright
PALETTE = [(.86, 0, 0), (1, 0, .12), (.62, 0, 0), (.13, 1, 0), (.42, 0, 0), (.26, 0, 0), (.97, 1, 0), (.16, 1, 0)] + \
          [(.74 + .26 * i / 7, 0, .12 + .5 * i / 7) for i in range(8)]


def sw(i): return ((i + .5) / SW, .5)


def outline():
    """half the frame's front from the icon (metres, y from the middle), mirrored to a closed loop"""
    half = [(0, .070), (.036, .070), (.078, .062), (.110, .042), (.126, .012), (.129, -.026), (.112, -.050), (.078, -.066), (.040, -.067), (.017, -.034)]
    return half + [(-x, y) for x, y in reversed(half) if x > 0]


def inset(loop, d):
    out, n = [], len(loop)
    for i in range(n):
        a, b, c = (Vector(loop[(i + k) % n]) for k in (-1, 0, 1))
        n1, n2 = Vector(((b - a).y, -(b - a).x)).normalized(), Vector(((c - b).y, -(c - b).x)).normalized()
        m = (n1 + n2) / max(.35, 1 + n1.dot(n2))   # the loop runs clockwise: (dy, -dx) looks inward
        out.append(tuple(b + m * d))
    return out


def bow(x): return .226 - 2.9 * x * x          # the front wraps round the face


def back(x, y):
    """just inside the face / fringe, so no gap shows from below"""
    face = .166 + .4 * min(0, y) - (3.2 * x * x + .05 * abs(x))
    return max(.03, min(face - .012, bow(x) - .03))


def goggles():
    p = Part()
    o = outline()
    n = len(o)
    P = lambda q, dz: (q[0], q[1], bow(q[0]) + dz)
    o1, i0, i1 = inset(o, .006), inset(o, .015), inset(o, .019)
    rings = [([(q[0], q[1], back(*q)) for q in o], None),
             ([P(q, -.026) for q in o], FOAM), ([P(q, -.008) for q in o], FRAME),
             ([P(q, .004) for q in o1], FRAME_LIT), ([P(q, .004) for q in i0], FRAME), ([P(q, -.008) for q in i1], RIM)]
    for (a, _), (b, col) in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            mid = Vector(((o[i][0] + o[j][0]) / 2, (o[i][1] + o[j][1]) / 2, 0))
            e = Vector((o[j][0] - o[i][0], o[j][1] - o[i][1], 0))
            outward = Vector((-e.y, e.x, 0)).normalized()
            look = {FOAM: outward, FRAME: outward + Vector((0, 0, .6)), FRAME_LIT: outward + Vector((0, 0, 1)), RIM: -outward + Vector((0, 0, .3))}[col]
            if a is rings[3][0]: look = Vector((0, 0, 1))
            c = col
            if col in (FRAME, FRAME_LIT) and outward.y < -.3: c = FRAME_DARK if col == FRAME else FRAME   # underside in shade
            p.poly([a[i], a[j], b[j], b[i]], [sw(c)] * 4, look)
    # lens: faceted like the icon, bulging a little
    inner = [Vector(q) for q in i1]
    extra = [Vector(q) for q in [(-.082, .006), (-.045, .030), (-.052, -.022), (0, .012), (.045, .030), (.052, -.022), (.082, .006)]]
    vs, _, fs, *_ = delaunay_2d_cdt(inner + extra, [], [list(range(len(inner)))], 1, 1e-6)
    bulge = lambda q: (q.x, q.y, bow(q.x) - .008 + .007 * min(1, min((q - w).length for w in inner) / .03))
    shades = [6, 2, 4, 7, 1, 5, 3, 0]
    for k, f in enumerate(fs):
        pts = [bulge(vs[i]) for i in f]
        c = sum((Vector(q) for q in pts), Vector()) / 3
        glare = 2 if (c.x + c.y * .6) % .09 < .03 else 0
        p.poly(pts, [sw(LENS + min(7, max(0, shades[k % 8] // 2 + 1 + glare + int(c.y * 25))))] * 3, (0, 0, 1))
    return p


def strap_line(table):
    """points (x, z) on the right side from the frame to the middle of the back: a band pulled tight over the table"""
    pts = [Vector((.121, .176))]
    for i, r in enumerate(table):
        a = math.radians(i * 6)
        if i >= 7: pts.append(Vector((math.sin(a) * (r + .003), math.cos(a) * (r + .003))))
    hull = [pts[0]]
    k = 0
    while k < len(pts) - 1:      # gift wrapping: always turn as little as possible away from the outside
        best = k + 1
        for j in range(k + 2, len(pts)):
            d, e = pts[best] - pts[k], pts[j] - pts[k]
            if d.x * e.y - d.y * e.x > 0: best = j
        hull.append(pts[best]); k = best
    # even steps, so the band bends smoothly
    out, step = [hull[0]], .022
    for a, b in zip(hull, hull[1:]):
        m = max(1, round((b - a).length / step))
        out += [a.lerp(b, t / m) for t in range(1, m + 1)]
    return out


def strap(table):
    p = Part()
    line = strap_line(table)
    def y_at(q):
        k = min(1, max(0, (math.degrees(math.atan2(q.x, q.y)) - 38) / 50)); k = k * k * (3 - 2 * k)
        return .010 + .075 * k
    hh, th = .018, .005
    L = [0]
    for a, b in zip(line, line[1:]): L.append(L[-1] + (b - a).length)
    for side in (1, -1):
        rows = []
        for i, q in enumerate(line):
            d = (line[min(i + 1, len(line) - 1)] - line[max(i - 1, 0)]).normalized()
            nrm = Vector((-d.y, d.x))
            if nrm.dot(q) < 0: nrm = -nrm
            if i == len(line) - 1: nrm = Vector((0, -1))
            y, o = y_at(q), q + nrm * th
            rows.append(dict(o=o, i=q, y=y, n=nrm))
        G = lambda q, y: (q.x * side, y, q.y)
        for i in range(len(rows) - 1):
            a, b = rows[i], rows[i + 1]
            out = Vector((a["n"].x * side, 0, a["n"].y))
            p.poly([G(a["o"], a["y"] - hh), G(b["o"], b["y"] - hh), G(b["o"], b["y"] + hh), G(a["o"], a["y"] + hh)], [sw(STRAP)] * 4, out)
            p.poly([G(a["i"], a["y"] + hh), G(b["i"], b["y"] + hh), G(b["o"], b["y"] + hh), G(a["o"], a["y"] + hh)], [sw(STRAP_DARK)] * 4, (0, 1, 0))
            p.poly([G(a["i"], a["y"] - hh), G(b["i"], b["y"] - hh), G(b["o"], b["y"] - hh), G(a["o"], a["y"] - hh)], [sw(STRAP_DARK)] * 4, (0, -1, 0))

        def at(s, h, lift):
            i = max(k for k in range(len(L) - 1) if L[k] <= s)
            f = (s - L[i]) / (L[i + 1] - L[i])
            a, b = rows[i], rows[i + 1]
            q = a["o"].lerp(b["o"], f) + a["n"].lerp(b["n"], f).normalized() * lift
            return G(q, a["y"] + (b["y"] - a["y"]) * f + h), Vector((a["n"].x * side, 0, a["n"].y))
        # two slanted white stripes
        for s0 in (.125, .150):
            for k in range(6):
                h0, h1 = -hh + 2 * hh * k / 6, -hh + 2 * hh * (k + 1) / 6
                q = [at(s0 + (h + hh) * .7 + w, h, .0012) for h, w in ((h0, 0), (h0, .013), (h1, .013), (h1, 0))]
                p.poly([x[0] for x in q], [sw(STRIPE)] * 4, q[0][1])
        # slider buckle
        s0, s1, H, l = .078, .100, hh + .005, .005
        c = [[at(s, h, l)[0] for h in (-H, H)] for s in (s0, s1)]
        g = [[at(s, h, -.004)[0] for h in (-H, H)] for s in (s0, s1)]
        out = at((s0 + s1) / 2, 0, 0)[1]
        fwd = Vector(c[0][0]) - Vector(c[1][0])
        p.poly([c[0][0], c[1][0], c[1][1], c[0][1]], [sw(FRAME)] * 4, out)
        p.poly([c[0][0], c[0][1], g[0][1], g[0][0]], [sw(FRAME_LIT)] * 4, fwd)
        p.poly([c[1][0], c[1][1], g[1][1], g[1][0]], [sw(FRAME_DARK)] * 4, -fwd)
        p.poly([c[0][1], c[1][1], g[1][1], g[0][1]], [sw(FRAME_LIT)] * 4, (0, 1, 0))
        p.poly([c[0][0], c[1][0], g[1][0], g[0][0]], [sw(FRAME_DARK)] * 4, (0, -1, 0))
    return p


def goggles_paint():
    img = np.zeros((8, SW * 8, 4)); img[..., 3] = 1
    for i, c in enumerate(PALETTE): img[:, i * 8:(i + 1) * 8, :3] = c
    return img


# ───────────── skis ─────────────
SKI_L, SKI_T, GAP = 1.2, .012, .0015
TOP_U = .75                 # the top sheet uses the left 3/4 of the picture, swatches the rest
SKI_SW = [(.55, 0, 0), (.12, 1, 0), (.24, 1, 0), (.95, 1, 0), (.8, 0, .1), (.4, 1, 0), (.36, 0, 0), (1, 0, .2)]
EDGE, BLACK, DARK, WHITE, BIND, METAL, BASE, BIND_LIT = range(8)


def ssw(i): return (TOP_U + .125, (i + .5) / 8)


def ski_width(t):
    """half width at t (0 tail .. 1 tip): waisted, round ends"""
    w = np.interp(t, [0, .06, .45, .88, 1], [.039, .041, .031, .043, .041])
    e = .035
    if t > 1 - e: w *= math.sqrt(max(0, 1 - ((t - 1 + e) / e) ** 2))
    if t < e * .7: w *= math.sqrt(max(0, 1 - ((e * .7 - t) / (e * .7)) ** 2)) * .75 + .25
    return max(w, .004)


def curl(t): return .05 * max(0, (t - .86) / .14) ** 2 + .008 * max(0, (.05 - t) / .05) ** 2


def skis():
    p = Part()
    ts = [0, .01, .025, .06, .2, .35, .5, .65, .8, .86, .9, .93, .955, .975, .99, 1]
    for side in (1, -1):
        # base at x = 0+, top sheet looking outward (side), width along y
        def pt(t, w, h): return (side * (GAP + h + curl(t)), w, (t - .5) * SKI_L)
        rim = .004
        for a, b in zip(ts, ts[1:]):
            wa, wb = ski_width(a), ski_width(b)
            ia, ib = max(.001, wa - rim), max(.001, wb - rim)
            uv = lambda t, w: (TOP_U * (.5 + .5 * w / .043 * side * .98), .005 + .99 * t)
            p.poly([pt(a, -ia, SKI_T), pt(a, ia, SKI_T), pt(b, ib, SKI_T), pt(b, -ib, SKI_T)], [uv(a, -ia), uv(a, ia), uv(b, ib), uv(b, -ib)], (side, 0, 0))
            p.poly([pt(a, -wa, 0), pt(a, wa, 0), pt(b, wb, 0), pt(b, -wb, 0)], [ssw(BASE)] * 4, (-side, 0, 0))
            for s in (1, -1):
                p.poly([pt(a, s * wa, SKI_T * .55), pt(b, s * wb, SKI_T * .55), pt(b, s * ib, SKI_T), pt(a, s * ia, SKI_T)], [ssw(EDGE)] * 4, (side, s, 0))
                p.poly([pt(a, s * wa, 0), pt(b, s * wb, 0), pt(b, s * wb, SKI_T * .55), pt(a, s * wa, SKI_T * .55)], [ssw(METAL)] * 4, (0, s, 0))
        for t, d in ((0, -1), (1, 1)):
            w = ski_width(t)
            p.poly([pt(t, -w, 0), pt(t, w, 0), pt(t, w, SKI_T), pt(t, -w, SKI_T)], [ssw(EDGE)] * 4, (0, 0, d))

        def block(z0, z1, w0, w1, h0, h1, col, lit, base=SKI_T):
            """a wedge on the top sheet: half width / height at its back (0) and front (1)"""
            q = lambda z, w, h: (side * (GAP + base + h), w, z)
            p.poly([q(z0, -w0, h0), q(z0, w0, h0), q(z1, w1, h1), q(z1, -w1, h1)], [ssw(lit)] * 4, (side, 0, 0))
            p.poly([q(z0, -w0, 0), q(z0, w0, 0), q(z0, w0, h0), q(z0, -w0, h0)], [ssw(col)] * 4, (0, 0, -1))
            p.poly([q(z1, -w1, 0), q(z1, w1, 0), q(z1, w1, h1), q(z1, -w1, h1)], [ssw(col)] * 4, (0, 0, 1))
            for s in (1, -1):
                p.poly([q(z0, s * w0, 0), q(z1, s * w1, 0), q(z1, s * w1, h1), q(z0, s * w0, h0)], [ssw(col)] * 4, (0, s, 0))
        # binding: plate, toe piece (wings + housing), heel piece with its lever
        block(-.16, .14, .026, .026, .004, .004, BLACK, DARK)
        block(.060, .085, .030, .026, .024, .022, DARK, DARK)
        block(.085, .130, .024, .015, .026, .009, BIND, BIND_LIT)
        block(-.120, -.085, .024, .027, .028, .020, DARK, DARK)
        block(-.155, -.120, .017, .022, .010, .030, BIND, BIND_LIT)
        block(-.185, -.150, .010, .013, .006, .012, METAL, METAL)
    # the two bands that hold the pair together
    for t in (.24, .76):
        z, w = (t - .5) * SKI_L, ski_width(t) + .003
        x, h = GAP + SKI_T + .003, .014
        for s in (1, -1):
            p.poly([(s * x, -w, z - h), (s * x, w, z - h), (s * x, w, z + h), (s * x, -w, z + h)], [ssw(BLACK)] * 4, (s, 0, 0))
            p.poly([(-x, s * w, z - h), (x, s * w, z - h), (x, s * w, z + h), (-x, s * w, z + h)], [ssw(DARK)] * 4, (0, s, 0))
            p.poly([(-x, -w, z + s * h), (x, -w, z + s * h), (x, w, z + s * h), (-x, w, z + s * h)], [ssw(BLACK)] * 4, (0, 0, s))
    return p


def skis_paint(w=192, h=1024):
    """the icon's top sheet: angular dark patches and pairs of slanted white stripes"""
    img = np.zeros((h, w, 4)); img[..., 3] = 1
    n = int(w * TOP_U)
    x, y = np.meshgrid((np.arange(n) + .5) / n, (np.arange(h) + .5) / h)
    slant = y - (x - .5) * .075
    r = np.where((x * 3 + y * 14) % 2 < 1, .86, .80)                    # quiet facets
    g, b = np.zeros_like(r), np.zeros_like(r)
    dark = (slant > .905) | ((y < .115 - abs(x - .5) * .09)) | \
           ((slant > .555) & (y < .69 - abs(x - .5) * .12)) | ((slant > .30) & (slant < .42) & (y - (.5 - x) * .06 > .30))
    r = np.where(dark, .34, r)
    for c in (.765, .800, .185, .220):
        s = abs(slant - c) < .0105
        r, g = np.where(s, .97, r), np.where(s, 1, g)
    img[:, :n, 0], img[:, :n, 1], img[:, :n, 2] = r, g, b
    for i, c in enumerate(SKI_SW): img[i * h // 8:(i + 1) * h // 8, n:, :3] = c
    return img


# ───────────── files ─────────────
def save_png(name, a):
    h, w = a.shape[:2]
    img = bpy.data.images.new(name, w, h)
    img.colorspace_settings.name = "Non-Color"
    img.pixels = a.astype(np.float32).ravel()
    img.filepath_raw, img.file_format = os.path.join(OUT, name + ".png"), "PNG"
    img.save()


def export(name, obs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="FACE", bake_anim=False, path_mode="STRIP")
    for o in obs: print("GEAR", name, o.name, sum(len(f.vertices) - 2 for f in o.data.polygons), "tris", [round(v, 3) for v in o.dimensions])


bpy.ops.wm.read_factory_settings(use_empty=True)
os.makedirs(OUT, exist_ok=True)
mat = bpy.data.materials.new("gear")
save_png("goggles_paint", goggles_paint())
save_png("skis_paint", skis_paint())
export("goggles", [goggles().build("Goggles", mat), strap(HELMET).build("Strap Helmet", mat), strap(BARE).build("Strap Bare", mat)])
export("skis", [skis().build("Skis", mat)])
