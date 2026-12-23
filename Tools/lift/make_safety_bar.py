"""The chairlift's safety bar, modelled after the chair (Assets/Imported/Models/chairlift.fbx): chamfered square beams,
clipped corners, a boxy hinge clamp with an octagonal bolt like the cable grip, one chamfered pad per seat.
Own work, no licences.

  blender -b --factory-startup -P Tools/lift/make_safety_bar.py -- Assets/Personal/Models/Lift/safety_bar.fbx [preview folder]

Metres in the "Safety Bar" pivot's space (x right, y up, z forward along the arm), origin = hinge line. HALF and ARM must
match LiftChairGeo.BarHalfWidth / BarArm (LiftModels warns when they drift). Material slots: 0 = steel, 1 = pads.
The preview puts the bar on the chair, open and closed, and prints any angle where it touches the chair past the hinge."""
import math, os, sys
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.abspath(ARGS[0])
SCALE = 1.5                          # LiftChairGeo.ModelScale
HALF, ARM = .81 * SCALE, .99         # LiftChairGeo.BarHalfWidth, BarArm
BEAM_ARM, BEAM_BAR = (.066, .074), (.058, .058)   # beam width (in the bar's plane) x height: arms, crossbar
FLARE = .045                         # side arms step outward past the hinge like the armrests: room for the instructor's arm
CORNER = .17                         # clipped corner, like the chair's top frame
SEATS = [-.6, -.183, .192, .6]       # seat centres on the chair model
PAD, PAD_LEN = .072, .42
STEEL, PADS = 0, 1

verts, faces, slots = [], [], []


def section(w, h, bevel=.28):
    """chamfered rectangle, 8 corners"""
    c = min(w, h) * bevel
    a, b = w / 2, h / 2
    return [(a, -b + c), (a, b - c), (a - c, b), (-a + c, b), (-a, b - c), (-a, -b + c), (-a + c, -b), (a - c, -b)]


def loft(rings, slot):
    """skin over rings of points, both ends closed; wound outward by recalc in build()"""
    base, n = len(verts), len(rings[0])
    for r in rings: verts.extend(r)
    for k in range(len(rings) - 1):
        for i in range(n):
            j = (i + 1) % n
            faces.append((base + k * n + i, base + k * n + j, base + (k + 1) * n + j, base + (k + 1) * n + i)); slots.append(slot)
    faces.append(tuple(base + i for i in reversed(range(n)))); slots.append(slot)
    faces.append(tuple(base + (len(rings) - 1) * n + i for i in range(n))); slots.append(slot)


def sweep(path, slot):
    """path = [(point, (width, height))] in the y = 0 plane, mitred at the bends"""
    pts, rings = [Vector(p) for p, _ in path], []
    for i, (p, (w, h)) in enumerate(path):
        a = (pts[i] - pts[i - 1]).normalized() if i else (pts[1] - pts[0]).normalized()
        b = (pts[i + 1] - pts[i]).normalized() if i < len(pts) - 1 else a
        t = (a + b).normalized()
        side = Vector((t.z, 0, -t.x)) / max(.3, t.dot(a))
        rings.append([pts[i] + side * u + Vector((0, v, 0)) for u, v in section(w, h)])
    loft(rings, slot)


def block(c, size, slot, chamfer=.18):
    """box along x with chamfered long edges and pinched ends"""
    sx, sy, sz = size
    pinch = min(size) * chamfer
    rings = []
    for x, k in ((-sx / 2, 1), (-sx / 2 + pinch, 0), (sx / 2 - pinch, 0), (sx / 2, 1)):
        rings.append([Vector(c) + Vector((x, v, u)) for u, v in section(sz - 2 * pinch * k, sy - 2 * pinch * k)])
    loft(rings, slot)


def bolt(x0, x1, r, slot):
    ring = [(r * math.cos(math.radians(22.5 + 45 * i)), r * math.sin(math.radians(22.5 + 45 * i))) for i in range(8)]
    loft([[Vector((x, u, v)) for u, v in ring] for x in (x0, x1)], slot)


def model():
    c, x = CORNER, HALF + FLARE
    right = [((HALF, 0, .02), BEAM_ARM), ((HALF, 0, .09), BEAM_ARM), ((x, 0, .22), BEAM_ARM), ((x, 0, ARM - c), BEAM_BAR),
             ((x - c * .30, 0, ARM - c * .30), BEAM_BAR), ((x - c, 0, ARM), BEAM_BAR)]
    left = [((-p[0], p[1], p[2]), b) for p, b in right]
    sweep(left + right[::-1], STEEL)
    for s in (-1, 1):
        block((s * HALF, 0, 0), (.092, .125, .135), STEEL)
        bolt(s * (HALF - .066), s * (HALF + .078), .036, STEEL)   # inner end short: the instructor's shoulder is right beside it
    for x in SEATS: block((x * SCALE, 0, ARM), (PAD_LEN, PAD, PAD), PADS)


def to_blender(p): return Vector((-p[0], -p[2], p[1]))   # game space (left-handed) -> Blender, as in make_gear.py


def build():
    import bmesh
    me = bpy.data.meshes.new("Safety Bar")
    me.from_pydata([to_blender(v) for v in verts], [], faces)
    for n in ("steel", "pads"): me.materials.append(bpy.data.materials.new(n))
    for f, s in zip(me.polygons, slots): f.material_index = s; f.use_smooth = False
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    assert all(e.is_manifold for e in bm.edges)
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new("Safety Bar", me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def export(ob):
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="FACE", bake_anim=False, path_mode="STRIP")
    print("SAFETY_BAR", sum(len(f.vertices) - 2 for f in ob.data.polygons), "tris", [round(v, 3) for v in ob.dimensions])


def preview(bar, folder):
    """on the chair (LiftChairGeo: hinge at native y 0.75, z -0.28 + the grip's 0.04), open and closed"""
    bpy.ops.import_scene.fbx(filepath="Assets/Imported/Models/chairlift.fbx")
    chair = next(o for o in bpy.context.selected_objects if o.type == "MESH")
    mw = chair.matrix_world.copy()
    chair.parent = None
    chair.data.transform(Matrix.Scale(SCALE, 4) @ mw); chair.matrix_world = Matrix()
    grey, red = (.68, .70, .72, 1), (.78, .16, .14, 1)
    chair.data.materials.clear()
    for n, c in (("frame", grey), ("seat", red)):
        m = bpy.data.materials.new(n); m.diffuse_color = c; chair.data.materials.append(m)
    for f in chair.data.polygons:
        f.material_index = 1 if abs(f.center.x) < .8 * SCALE and f.center.z < .5 * SCALE else 0
    bar.data.materials[0].diffuse_color, bar.data.materials[1].diffuse_color = grey, red
    hinge = to_blender((0, .75 * SCALE, (-.28 + .04) * SCALE))
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light, sc.display.shading.color_type, sc.display.shading.show_cavity = "STUDIO", "MATERIAL", True
    sc.world = bpy.data.worlds.new("w"); sc.world.color = (.7, .82, .92)
    sc.render.film_transparent = False
    sc.render.resolution_x, sc.render.resolution_y = 900, 700
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    tree = BVHTree.FromPolygons([v.co for v in chair.data.vertices], [p.vertices for p in chair.data.polygons])
    for a in range(-51, 33):
        m = Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(a), 4, "X")
        hit = tree.overlap(BVHTree.FromPolygons([m @ v.co for v in bar.data.vertices], [p.vertices for p in bar.data.polygons]))
        # the clamp and the first bend grip the frame on purpose; anything further along the arm is a clash
        far = {j for _, j in hit if min((m @ bar.data.vertices[v].co - hinge).yz.length for v in bar.data.polygons[j].vertices) > .15}
        if far: print("SAFETY_BAR touches the chair at", a, "degrees:", len(far), "faces")
    centre = Vector((0, 0, 1.0))
    for pose, a in (("open", -51), ("closed", 32)):
        bar.matrix_world = Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(a), 4, "X")
        for view, d in (("front", (2.1, -3.6, 1.3)), ("side", (4.4, -.6, .3)), ("hinge", None)):
            c = hinge + Vector((HALF, 0, 0)) if d is None else centre
            cam.location = c + Vector(d or (.8, -.75, .4))
            cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
            sc.render.filepath = os.path.join(folder, f"bar_{pose}_{view}.png"); bpy.ops.render.render(write_still=True)


bpy.ops.wm.read_factory_settings(use_empty=True)
model()
bar = build()
export(bar)
if len(ARGS) > 1: preview(bar, os.path.abspath(ARGS[1]))
