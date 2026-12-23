"""Cartoon pines in the style of the main menu picture (Resources/SkiSafe/Menu/menu_bg.png): stacked puffy skirts with
scalloped rims, a snow tip, scalloped snow collars, a short trunk. Own work, no licences.

  blender -b --factory-startup -P Tools/trees/make_trees.py -- <out dir> [preview.png]

Writes Pine_<Name>.fbx (meshes <Name>_LOD0.._LOD2, one material, y up, pivot at the trunk base, metres) and
tree_pine.png (one row of vertical gradients: deep green, fresh green, snow, bark; every part's UVs point into it).
PineTrees.cs turns them into prefabs. Edit VARIANTS to change the trees; the mesh is deterministic."""
import math, os, random, sys
import bpy

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(argv[0])
PREVIEW = os.path.abspath(argv[1]) if len(argv) > 1 else None

# collar = (tier from the top, share of the tier's length covered, centre angle, half width in degrees; >= 180 = all round)
VARIANTS = [
    dict(name="Classic", seed=1, height=3.2, radius=1.02, tiers=4, green=0, tip=0.42,
         collars=[(2, 0.66, 0, 180)]),
    dict(name="Tall", seed=2, height=4.3, radius=1.05, tiers=5, green=0, tip=0.62,
         collars=[(1, 0.5, 40, 95), (2, 0.62, 0, 180), (4, 0.4, 200, 75)]),
    dict(name="Sapling", seed=3, height=1.9, radius=0.74, tiers=3, green=1, tip=0.5,
         collars=[(2, 0.45, 90, 80)]),
    dict(name="Snowy", seed=4, height=3.3, radius=1.1, tiers=4, green=0, tip=0.8,
         collars=[(1, 0.72, 0, 180), (2, 0.74, 0, 180), (3, 0.7, 0, 180)]),
    dict(name="Green", seed=5, height=2.8, radius=0.98, tiers=4, green=1, tip=0.2,
         collars=[(2, 0.42, 150, 55), (3, 0.36, 320, 50)]),
]
# segments per scallop, profile rings
LODS = [dict(seg=4, rings=(0, .4, .74, .92, 1)), dict(seg=2, rings=(0, .6, 1)), dict(seg=1, rings=(0, 1))]
SNOW_RINGS = [(0, .45, .8, 1), (0, .6, 1), (0, 1)]
LOBES = 7
COLUMNS = 4
SNOW, BARK = 2, 3


class Mesh:
    def __init__(self): self.v, self.f, self.uv = [], [], []

    def ring(self, pts, col, shade):
        first = len(self.v)
        self.v += pts
        self.uv += [((col + .5) / COLUMNS, s) for s in shade]
        return first

    def band(self, a, b, n):
        """quads between two rings going down / outward (a above b), facing out"""
        for i in range(n):
            j = (i + 1) % n
            self.f.append((a + i, b + i, b + j, a + j))


def lobe(theta, phase, n):
    """0 in the notch between two scallops, 1 in the middle of one"""
    return abs(math.sin((theta - phase) * n / 2)) ** .8


def smooth(a, b, x):
    x = min(1, max(0, (x - a) / (b - a)))
    return x * x * (3 - 2 * x)


class Tier:
    def __init__(self, rng, top, bottom, r_top, r_rim):
        self.top, self.bottom, self.r_top, self.r_rim = top, bottom, r_top, r_rim
        self.h = top - bottom
        self.phase = rng.uniform(0, 2 * math.pi)
        self.length = [rng.uniform(.93, 1.05) for _ in range(LOBES)]
        k = r_rim * .035
        self.cx, self.cy = rng.uniform(-k, k), rng.uniform(-k, k)

    def surface(self, theta, t, out=0.):
        """point at share t down the skirt; out = metres off the surface"""
        lb = lobe(theta, self.phase, LOBES)
        grow = self.length[int(((theta - self.phase) % (2 * math.pi)) / (2 * math.pi) * LOBES) % LOBES]
        grow = 1 + (grow - 1) * lb
        s = t ** 1.8
        r = self.r_top + (self.r_rim - self.r_top) * (.86 * t + .14 * t * t)
        r *= 1 - .15 * (1 - lb) * s
        r *= 1 + (grow - 1) * s
        z = self.top - self.h * t * (1 - .13 * (1 - lb) * s) * (1 + (grow - 1) * s)
        slope = math.atan2(self.r_rim - self.r_top, self.h)
        r += out * math.cos(slope)
        z += out * math.sin(slope)
        return (self.cx + r * math.cos(theta), self.cy + r * math.sin(theta), z)


def angles(phase, seg, n=LOBES):
    m = n * seg
    if seg == 1:   # far away: corners in the middle of the scallops
        return [phase + (i + .5) * 2 * math.pi / m for i in range(m)]
    return [phase + i * 2 * math.pi / m for i in range(m)]


def skirt(m, t, lod, col, last):
    seg = LODS[lod]["seg"]
    th = angles(t.phase, seg)
    n = len(th)
    prev = None
    for k in LODS[lod]["rings"]:
        # dark under the tier above, bright on the face, darker on the rolled rim
        s = .25 + .75 * smooth(0, .5, k) - .3 * smooth(.85, 1, k)
        puff = t.h * .07 * smooth(.3, .85, k) * (1 - .6 * smooth(.93, 1, k))   # plump just above the rim
        cur = m.ring([t.surface(a, k, puff * lobe(a, t.phase, LOBES)) for a in th], col, [s - .1 * (1 - lobe(a, t.phase, LOBES)) * k for a in th])
        if prev is not None: m.band(prev, cur, n)
        prev = cur
    thick = t.h * .11
    if lod < 2:   # rolled rim
        def under(a, drop, inset):
            x, y, z = t.surface(a, 1, t.h * .028 * lobe(a, t.phase, LOBES))
            x, y = t.cx + (x - t.cx) * inset, t.cy + (y - t.cy) * inset
            return x, y, z - drop
        cur = m.ring([under(a, thick * .9, .93) for a in th], col, [.3] * n)
        m.band(prev, cur, n)
        prev = cur
    if last or lod < 2:
        c = m.ring([(t.cx + (t.r_rim * .3) * math.cos(a), t.cy + (t.r_rim * .3) * math.sin(a), t.bottom + t.h * .12) for a in th], col, [.02] * n)
        m.band(prev, c, n)


def snow(m, t, lod, cover, centre, half, phase, thick, tip):
    """a puffy scalloped blanket on a skirt; outside its sector it sinks into the skirt and its hidden faces go"""
    seg = LODS[lod]["seg"]
    lobes = 5 if tip else 6
    th = angles(phase, max(seg, 1), lobes)
    n = len(th)
    rnd = random.Random(int(phase * 1000))
    length = [rnd.uniform(.82, 1.08) for _ in range(lobes)]

    def mask(a):
        if half >= 180: return 1
        d = abs((a - math.radians(centre) + math.pi) % (2 * math.pi) - math.pi)
        return 1 - smooth(math.radians(half) * .72, math.radians(half), d)

    def reach(a):
        lb = lobe(a, phase, lobes)
        g = length[int(((a - phase) % (2 * math.pi)) / (2 * math.pi) * lobes + 1e-6) % lobes]
        return cover * (1 - .3 * (1 - lb)) * (1 + (g - 1) * lb) * (.55 + .45 * mask(a))

    rows = []
    for k in SNOW_RINGS[lod]:
        puff = {0: .55}.get(k, 1.) if not tip else .35 + .65 * k
        pts, shade = [], []
        for a in th:
            q = mask(a)
            lb = lobe(a, phase, lobes)
            o = thick * puff * (.62 + .38 * lb)
            pts.append(t.surface(a, reach(a) * k, o * q - thick * .9 * (1 - q)))
            shade.append(1 - .25 * smooth(.8, 1, k) - .2 * (1 - lb) * k)
        rows.append(m.ring(pts, SNOW, shade))
    pts = [t.surface(a, reach(a) * (.97 if lod else 1.03), -thick * .5) for a in th]   # rolls under into the skirt
    rows.append(m.ring(pts, SNOW, [.25] * n))
    for a, b in zip(rows, rows[1:]):
        for i in range(n):
            j = (i + 1) % n
            if mask(th[i]) <= 0 and mask(th[j]) <= 0: continue
            m.f.append((a + i, b + i, b + j, a + j))


def build(v, lod):
    rng = random.Random(v["seed"])
    m = Mesh()
    H, R, n = v["height"], v["radius"], v["tiers"]
    trunk = H * .13
    # tiers from the top: each a bit longer and wider, tucked under the one above
    total = H - trunk
    w = [1.25 if i == 0 else .8 + .12 * i for i in range(n)]
    step = [x * total / sum(w) for x in w]
    tiers, z = [], H
    for i in range(n):
        bottom = z - step[i]
        rim = R * (.36 + .64 * i / (n - 1)) if n > 1 else R
        top = z if i == 0 else z + step[i] * .3
        r_top = .012 * H if i == 0 else tiers[-1].r_rim * .5
        tiers.append(Tier(rng, top, bottom, r_top, rim * rng.uniform(.97, 1.03)))
        z = bottom
    for i, t in enumerate(tiers): skirt(m, t, lod, v["green"], i == n - 1)
    thick = R * .085
    phases = [rng.uniform(.1, 6) for _ in range(n + 1)]
    snow(m, tiers[0], lod, v["tip"], 0, 180, phases[n], thick * .5, True)
    for tier, cover, centre, half in v["collars"]:
        snow(m, tiers[tier], lod, cover + .12, centre, half, phases[tier], thick * 1.4, False)
    # apex
    top = len(m.v)
    m.v.append((tiers[0].cx, tiers[0].cy, H + .035 * H)); m.uv.append(((SNOW + .5) / COLUMNS, 1))
    k = 5 * LODS[lod]["seg"]
    first = tip_first(m, tiers[0], phases[n], lod)
    for i in range(k): m.f.append((top, first + i, first + (i + 1) % k))
    # trunk
    k = [8, 6, 4][lod]
    r = R * .15
    ring = lambda z, s, sh: m.ring([(r * s * math.cos(i * 2 * math.pi / k), r * s * math.sin(i * 2 * math.pi / k), z) for i in range(k)], BARK, [sh] * k)
    a, b = ring(trunk + tiers[-1].h * .25, .9, .15), ring(trunk * .55, .95, .8)
    c = ring(-.12 * H / 3, 1.12, 1)
    m.band(a, b, k); m.band(b, c, k)
    return m


def tip_first(m, t, phase, lod):
    """a fresh ring on the snow tip's top edge to close the point"""
    th = angles(phase, LODS[lod]["seg"], 5)
    return m.ring([t.surface(a, .0, .012) for a in th], SNOW, [1] * len(th))


def to_object(m, name, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata(m.v, [], m.f)
    layer = me.uv_layers.new(name="UVMap")
    for loop in me.loops: layer.data[loop.index].uv = (m.uv[loop.vertex_index][0], .02 + .96 * min(1, max(0, m.uv[loop.vertex_index][1])))
    me.materials.append(mat)
    for p in me.polygons: p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.delete_loose()
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.quads_convert_to_tris()
    bpy.ops.object.mode_set(mode="OBJECT")
    ob.select_set(False)
    return ob


# column gradients, bottom (v 0) to top, sRGB
GRADIENTS = [
    [(0, (10, 74, 70)), (.35, (16, 98, 80)), (.7, (40, 130, 86)), (1, (64, 150, 94))],
    [(0, (14, 84, 66)), (.35, (28, 108, 74)), (.7, (62, 142, 84)), (1, (92, 166, 98))],
    [(0, (150, 184, 232)), (.35, (196, 216, 246)), (.75, (240, 246, 255)), (1, (255, 255, 255))],
    [(0, (58, 32, 26)), (.5, (104, 60, 42)), (1, (138, 82, 54))],
]


def write_texture(path):
    w, h = 32, 128
    img = bpy.data.images.new("tree_pine", w, h)
    px = []
    for y in range(h):
        v = y / (h - 1)
        for x in range(w):
            g = GRADIENTS[x * COLUMNS // w]
            for (a, ca), (b, cb) in zip(g, g[1:]):
                if v <= b:
                    f = (v - a) / (b - a)
                    px += [(p + (q - p) * f) / 255 for p, q in zip(ca, cb)] + [1]
                    break
    img.pixels = px
    img.filepath_raw, img.file_format = path, "PNG"
    img.save()
    return img


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    os.makedirs(OUT, exist_ok=True)
    img = write_texture(os.path.join(OUT, "tree_pine.png"))
    mat = bpy.data.materials.new("tree_pine")
    mat.use_nodes = True
    nt = mat.node_tree
    tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = img
    bsdf = next(x for x in nt.nodes if x.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Roughness"].default_value = 1
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    shown = []
    for i, v in enumerate(VARIANTS):
        obs = [to_object(build(v, l), f"{v['name']}_LOD{l}", mat) for l in range(len(LODS))]
        for o in obs: o.select_set(True)
        bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"Pine_{v['name']}.fbx"), use_selection=True, object_types={"MESH"},
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL",
                                 mesh_smooth_type="OFF", bake_anim=False, path_mode="STRIP")
        for o in obs: o.select_set(False)
        print("PINE", v["name"], [len(o.data.polygons) for o in obs], [round(x, 2) for x in obs[0].dimensions])
        for l, o in enumerate(obs): o.location = (i * 2.7 - 5.4, l * 6, 0)
        shown += obs
    if PREVIEW: preview(shown)


def preview(obs):
    sc = bpy.context.scene
    bpy.ops.mesh.primitive_plane_add(size=80)
    bpy.ops.object.light_add(type="SUN", rotation=(.8, .35, .3)); bpy.context.object.data.energy = 3
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (.35, .55, .95, 1)
    bpy.ops.object.camera_add(location=(0, -17, 3.2), rotation=(math.radians(86), 0, 0))
    sc.camera = bpy.context.object
    sc.camera.data.lens = 42
    sc.view_settings.view_transform = "Standard"
    sc.render.engine = "CYCLES"; sc.cycles.samples = 24; sc.cycles.device = "CPU"
    sc.render.resolution_x, sc.render.resolution_y = 1600, 700
    for o in obs: o.hide_render = not o.name.endswith("LOD0")
    sc.render.filepath = PREVIEW
    bpy.ops.render.render(write_still=True)


main()
