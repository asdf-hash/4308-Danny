"""The ski the characters wear: a chunky plank with a binding block at the toe and one at the heel. Own work, no licences.

  blender -b --factory-startup -P Tools/gear/make_worn_skis.py -- Assets/Personal/Models/Gear

worn_ski.fbx  "Plank", "Stripe" and "Toe" / "Heel" bindings. Metres in the character's space (y up, z forward), origin on
              the floor under the boot's middle (x). The sole sits at SOLE, the snow under the ski at -0.02, and the
              plank runs -0.679 .. 1.438: what the lessons and ClipChecks rest on. TOE_Z / HEEL_Z are the boy's boot
              ends; KidPrefabBuilder moves each binding by the difference for another boot."""
import math, os, sys
import bpy
from mathutils import Vector

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
TAIL, TIP, BOTTOM, SOLE, HALF = -.679, 1.438, -.02, .02, .09
TOE_Z, HEEL_Z, BINDING_HALF = .216, -.188, .075


def mesh(name, faces):
    """faces = [(points in game space, a direction it looks)]"""
    me = bpy.data.meshes.new(name)
    verts, idx = [], []
    for pts, out in faces:
        pts = [Vector(p) for p in pts]
        n = Vector((0, 0, 0))
        for i in range(1, len(pts) - 1): n += (pts[i] - pts[0]).cross(pts[i + 1] - pts[0])
        if n.length < 1e-9: continue
        if n.dot(Vector(out)) < 0: pts.reverse()
        idx.append(list(range(len(verts), len(verts) + len(pts))))
        # game space -> Blender (same mapping as make_gear.py)
        verts += [(-p.x, -p.z, p.y) for p in reversed(pts)]
    me.from_pydata(verts, [], idx)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def hexa(c):
    """a box from 8 corners: bottom (back-left, back-right, front-right, front-left), then the top the same way"""
    mid = sum((Vector(p) for p in c), Vector()) / 8
    out = []
    for f in ((0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (1, 2, 6, 5), (3, 0, 4, 7)):
        pts = [c[i] for i in f]
        out.append((pts, sum((Vector(p) for p in pts), Vector()) / 4 - mid))
    return out


def block(z0, z1, w0, w1, y0, y1, h0, h1):
    """half width, floor and roof at the back (0) and front (1)"""
    return hexa([(-w0, y0, z0), (w0, y0, z0), (w1, y0, z1), (-w1, y0, z1), (-w0, h0, z0), (w0, h0, z0), (w1, h1, z1), (-w1, h1, z1)])


def curl(z): return .12 * max(0, (z - .95) / (TIP - .95)) ** 2 + .025 * max(0, (-.6 - z) / (-.6 - TAIL)) ** 2


def half_width(z):
    pts = [(TAIL, .065), (TAIL + .03, .088), (-.45, HALF), (.1, .078), (1.15, .092), (1.3, .09), (1.38, .068), (1.42, .042), (TIP, .012)]
    for (a, wa), (b, wb) in zip(pts, pts[1:]):
        if z <= b: return wa + (wb - wa) * (z - a) / (b - a)
    return pts[-1][1]


ZS = [TAIL, TAIL + .03, -.6, -.45, -.2, .1, .5, .9, 1.0, 1.08, 1.15, 1.2, 1.26, 1.3, 1.35, 1.38, 1.42, TIP]


def plank():
    faces = []
    for a, b in zip(ZS, ZS[1:]):
        wa, wb = half_width(a), half_width(b)
        lo = lambda z, w, s: (s * w, BOTTOM + curl(z), z)
        hi = lambda z, w, s: (s * (w - .008), SOLE + curl(z), z)
        faces.append(([hi(a, wa, -1), hi(a, wa, 1), hi(b, wb, 1), hi(b, wb, -1)], (0, 1, 0)))
        faces.append(([lo(a, wa, -1), lo(a, wa, 1), lo(b, wb, 1), lo(b, wb, -1)], (0, -1, 0)))
        for s in (1, -1): faces.append(([lo(a, wa, s), lo(b, wb, s), hi(b, wb, s), hi(a, wa, s)], (s, .3, 0)))
    for z, d in ((TAIL, -1), (TIP, 1)):
        w = half_width(z)
        faces.append(([(-w, BOTTOM + curl(z), z), (w, BOTTOM + curl(z), z), (w - .008, SOLE + curl(z), z), (.008 - w, SOLE + curl(z), z)], (0, 0, d)))
    return faces


def stripe():
    """two slanted bands on the top sheet ahead of the boot"""
    faces = []
    for z in (.62, .76):
        y, w = SOLE + .002, half_width(z) - .012
        faces.append(([(-w, y, z), (w, y, z + .07), (w, y, z + .14), (-w, y, z + .07)], (0, 1, 0)))
    return faces


def toe():
    """one block against the front of the boot, narrower than it: nothing runs round the sides"""
    return block(TOE_Z - .01, TOE_Z + .07, BINDING_HALF, BINDING_HALF * .8, SOLE, SOLE, .085, .06)


def heel():
    """one block against the back of the boot"""
    return block(HEEL_Z - .07, HEEL_Z + .01, BINDING_HALF * .8, BINDING_HALF, SOLE, SOLE, .075, .10)


def export(name, obs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="FACE", bake_anim=False, path_mode="STRIP")
    for o in obs: print("GEAR", name, o.name, [round(v, 3) for v in o.dimensions])


bpy.ops.wm.read_factory_settings(use_empty=True)
export("worn_ski", [mesh("Plank", plank()), mesh("Stripe", stripe()), mesh("Toe", toe()), mesh("Heel", heel())])
