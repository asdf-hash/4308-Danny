"""Shared by walk.py and idle.py: poses a kid's skeleton from a few numbers, measures the result and renders it."""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

BLEND, OUT = [os.path.abspath(a) for a in sys.argv[sys.argv.index("--") + 1:][:2]]
NAME = os.path.splitext(os.path.basename(BLEND))[0]
FPS = 30
GROWN = NAME == "instructor"
TOE, HEEL, SOLE = (0.268, 0.150, 0.158) if GROWN else (0.218, 0.140, 0.123)     # sole corners from the ankle: ahead, behind, below


def turn(x=0, y=0, z=0):
    """Degrees. +x leans forward (the kid faces -y), +y drops the left side, +z turns to the kid's left."""
    r = math.radians
    return Matrix.Rotation(r(z), 3, "Z") @ Matrix.Rotation(r(y), 3, "Y") @ Matrix.Rotation(r(x), 3, "X")


def elbow_roll(rest, n, turned, chest, upper, fore, out, weight):
    """Rolls the upper arm about its own length until the elbow bends within 80 degrees of the way it can (the rest
    pose's): the forearm is placed on its own, so it stays put. Without it a raised forearm bends the elbow backwards."""
    u, l = rest["hand." + n], rest["hand_2." + n]
    can = turned @ (u.tail_local - u.head_local).cross(l.tail_local - l.head_local)
    r = math.radians(fore)
    wants = upper.cross(chest @ Vector((out, math.sin(r), -math.cos(r))))
    axis = upper.normalized()
    can, wants = can - axis * can.dot(axis), wants - axis * wants.dot(axis)
    if can.length < 1e-6 or wants.length < 1e-6:
        return Matrix.Identity(3)
    off = math.atan2(axis.dot(can.cross(wants)), can.dot(wants))
    over = max(abs(off) - math.radians(80), 0.0)
    return Matrix.Rotation(math.copysign(over * weight, off), 3, axis)


def pose(rig, frame, p):
    """p: hips (offset, rotation), body, chest, head = rotations from rest; L and R = dicts with ankle, toe (radians,
    toe up), shrug, swing, bend, wrist, out (upper, lower); tail = two rotations. Returns how far the legs reach."""
    pb, rest = rig.pose.bones, rig.data.bones
    M = {"General": rest["General"].matrix_local.copy()}

    def place(name, head, rot):
        M[name] = Matrix.Translation(head) @ rot.to_4x4() @ rest[name].matrix_local.to_3x3().to_4x4()

    def follow(name, parent, rot):
        rel = rest[parent].matrix_local.inverted() @ rest[name].head_local
        place(name, M[parent] @ rel, rot)

    place("Bone.002", rest["Bone.002"].head_local + Vector(p["hips"][0]), p["hips"][1])
    chest, head = p["chest"], p["head"]
    follow("Body", "Bone.002", p["body"])
    follow("Body_2", "Body", chest)
    follow("head", "Body_2", head)
    follow("mouth", "head", head)
    reach = 0
    for s, n in ((1, "L"), (-1, "R")):
        q = p[n]
        # leg: two-bone IK onto the ankle, knee forward
        ankle = Vector(q["ankle"])
        follow("leg." + n, "Bone.002", Matrix.Identity(3))
        hip = M["leg." + n].translation
        a, b = rest["leg." + n].length, rest["shin." + n].length
        d = ankle - hip
        reach = max(reach, d.length / (a + b))
        L = min(d.length, (a + b) * 0.999)
        d.normalize()
        fwd = Vector((s * 0.12, -1, 0))
        fwd = (fwd - d * fwd.dot(d)).normalized()
        u = (a * a - b * b + L * L) / (2 * L)
        knee = hip + d * u + fwd * math.sqrt(max(a * a - u * u, 0))
        for bone, h, t in (("leg." + n, hip, knee), ("shin." + n, knee, hip + d * L)):
            was = rest[bone].tail_local - rest[bone].head_local
            place(bone, h, was.rotation_difference(t - h).to_matrix())
        toe = Matrix.Rotation(-q["toe"], 3, "X")
        place("ik." + n, ankle, toe)
        place("foot." + n, ankle, toe)
        # arm: hangs from the shoulder, + swing is back
        follow("H." + n, "Body_2", chest @ turn(y=-s * q.get("shrug", 0)))
        fore = q["swing"] - q["bend"]
        up, low = q.get("out", (0.50, 0.36))
        for bone, par, ang, out in (("hand." + n, "H." + n, q["swing"], up), ("hand_2." + n, "hand." + n, fore, low),
                                    ("fingers." + n, "hand_2." + n, fore - q.get("wrist", 6), low)):
            r = math.radians(ang)
            to = chest @ Vector((s * out, math.sin(r), -math.cos(r)))
            was = rest[bone].tail_local - rest[bone].head_local
            turned = was.rotation_difference(to).to_matrix()
            if bone.startswith("hand.") and q.get("align", 0):
                turned = elbow_roll(rest, n, turned, chest, to, fore, s * low, q["align"]) @ turned
            follow(bone, par, turned)
    if "ponytail" in rest:
        follow("ponytail", "head", head @ p["tail"][0])
        follow("ponytail_2", "ponytail", head @ p["tail"][1])
    for b in rest:                                 # parents come first in the list
        if b.name in M:
            pb[b.name].matrix = M[b.name]
            bpy.context.view_layer.update()
        for path in ("location", "rotation_quaternion"):
            pb[b.name].keyframe_insert(path, frame=frame)
    return reach


def verts(o):
    e = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    m = e.to_mesh()
    v = np.empty(len(m.vertices) * 3)
    m.vertices.foreach_get("co", v)
    e.to_mesh_clear()
    return v.reshape(-1, 3)



class Kid:
    """The opened model, with what is needed to measure stretched cloth."""

    def __init__(self, frames):
        bpy.ops.wm.open_mainfile(filepath=BLEND)
        self.sc = bpy.context.scene
        self.rig = bpy.data.objects["Armature"]
        self.sc.render.fps, self.sc.frame_start, self.sc.frame_end = FPS, 1, frames
        self.obs = {o.name: o for o in bpy.data.objects if o.type == "MESH"}
        self.face("Neutral")
        self.edges = {n: np.array([e.vertices[:] for e in self.obs[n].data.edges]) for n in ("Pants", "Jacket", "Head")}
        self.base = {n: self.length(n) for n in self.edges}
        self.boots = verts(self.obs["Boots"])            # at rest
        self.left = self.boots[:, 0] > 0
        self.worst = {n: (0, 0) for n in self.edges}

    def face(self, name):
        for n, o in self.obs.items():
            if n.startswith("Face "):
                o.hide_render = n != "Face " + name

    def length(self, n):
        v, e = verts(self.obs[n]), self.edges[n]
        return np.linalg.norm(v[e[:, 0]] - v[e[:, 1]], axis=1)

    def stretch(self, frame):
        for n in self.edges:
            g = (self.length(n) - self.base[n]).max()
            if g > self.worst[n][0]:
                self.worst[n] = (g, frame)

    def report(self, tag):
        for n, (g, f) in self.worst.items():
            print(tag, NAME, n, "longest edge growth %.1f mm at frame %d" % (g * 1000, f))


def export(kid, clip, frames):
    """Skeleton-only FBX named model@clip, which Unity reads as an animation of that model. Same axes as the model."""
    kid.sc.frame_start, kid.sc.frame_end = 1, frames + 1          # the last frame repeats the first
    kid.sc.name = clip                                            # the exporter names the clip after the scene
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, NAME + "@" + clip + ".fbx"), object_types={"ARMATURE"},
                             add_leaf_bones=True, bake_anim=True, bake_anim_use_all_actions=False,
                             bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0.0,
                             apply_scale_options="FBX_SCALE_ALL", use_armature_deform_only=False)


def render(kid, frames, views, size, tile=0.21, speed=0.0, faces=None, samples=14):
    """views: name -> (yaw, height, target z, picture height in metres). The striped floor moves by speed a frame."""
    sc = kid.sc
    os.makedirs(OUT, exist_ok=True)
    sc.render.engine = "CYCLES"
    sc.cycles.samples, sc.cycles.use_denoising = samples, False
    sc.view_settings.view_transform = "Standard"
    sc.render.use_persistent_data = True
    sc.render.threads_mode, sc.render.threads = "FIXED", 5
    w = bpy.data.worlds.new("w")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.95, 0.97, 1, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.85
    sc.world = w
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.data.angle = 1.5, 0.3
    sun.rotation_euler = (math.radians(48), 0, math.radians(-28))
    sc.collection.objects.link(sun)
    # striped floor: any slide of the feet shows against it
    me = bpy.data.meshes.new("floor")
    v, fc = [], []
    for i in range(-14, 14):
        y = i * tile / 2
        k = len(v)
        v += [(-3, y, 0), (3, y, 0), (3, y + tile / 2, 0), (-3, y + tile / 2, 0)]
        fc.append((k, k + 1, k + 2, k + 3))
    me.from_pydata(v, [], fc)
    for n, c in (("fa", 0.72), ("fb", 0.55)):
        m = bpy.data.materials.new(n)
        m.use_nodes = True
        m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (c, c * 1.03, c * 1.08, 1)
        me.materials.append(m)
    for i, q in enumerate(me.polygons):
        q.material_index = i % 2
    floor = bpy.data.objects.new("floor", me)
    sc.collection.objects.link(floor)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type = "ORTHO"
    sc.collection.objects.link(cam)
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = size
    for f in frames:
        sc.frame_set(f + 1)
        floor.location.y = (speed * f) % tile
        kid.face(faces(f) if faces else "Neutral")
        for view, (yaw, up, z, tall) in views.items():
            a, at = math.radians(yaw), Vector((0, 0, z))
            cam.data.ortho_scale = tall * max(1, size[0] / size[1])
            cam.location = at + Vector((math.sin(a) * 6, -math.cos(a) * 6, up * 3))
            cam.rotation_euler = (at - cam.location).to_track_quat("-Z", "Y").to_euler()
            sc.render.filepath = os.path.join(OUT, "%s_%s_%03d.png" % (NAME, view, f))
            bpy.ops.render.render(write_still=True)
