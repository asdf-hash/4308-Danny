"""Preview renders for make_kid.py: front / three-quarter / side / back, the four faces and a pose test."""
import math
import os

import bpy
from mathutils import Matrix, Vector


def look(cam, at, yaw, height, scale, dist=6):
    a = math.radians(yaw)
    cam.location = Vector((math.sin(a) * dist, -math.cos(a) * dist, height))
    cam.rotation_euler = (Vector(at) - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.ortho_scale = scale


def render(out):
    os.makedirs(out, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 24
    sc.cycles.use_denoising = False
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.95, 0.97, 1, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.85
    sc.world = w
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy, sun.data.angle = 1.5, 0.3
    sun.rotation_euler = (math.radians(48), 0, math.radians(-28))
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type = "ORTHO"
    sc.collection.objects.link(sun)
    sc.collection.objects.link(cam)
    sc.camera = cam
    rig = bpy.data.objects["Armature"]

    def face(n):
        for o in bpy.data.objects:
            if o.name.startswith("Face "):
                o.hide_render = o.name != "Face " + n

    def shot(name, wid, hei):
        sc.render.resolution_x, sc.render.resolution_y = wid, hei
        sc.render.filepath = os.path.join(out, name + ".png")
        bpy.ops.render.render(write_still=True)

    face("Neutral")
    for n, yaw in (("front", 0), ("quarter", -28), ("side", 90), ("back", 180)):
        look(cam, (0, 0, 0.77), yaw, 0.77 + (0.5 if n == "quarter" else 0), 1.62)
        shot(n, 560, 620)
        if n in ("side", "back"):
            look(cam, (0, 0, 1.2), yaw - 20, 1.4, 0.8)
            shot("head_" + n, 700, 700)
    for n in ("Neutral", "Happy", "Surprised", "Wink"):
        face(n)
        look(cam, (0, 0, 1.17), -22, 1.3, 0.76)
        shot("face_" + n.lower(), 420, 420)
    face("Happy")
    pose = {"leg": ("X", -75), "shin": ("X", 80), "hand": ("Y", -70), "hand_2": ("X", -70)}
    for b, (ax, deg) in pose.items():
        for s, m in (("L", 1), ("R", -1)):
            pb = rig.pose.bones[b + "." + s]
            piv = pb.matrix.translation.copy()
            q = Matrix.Rotation(math.radians(deg * (m if ax == "Y" else 1)), 4, ax)
            pb.matrix = Matrix.Translation(piv) @ q @ Matrix.Translation(-piv) @ pb.matrix
            bpy.context.view_layer.update()
    for s in "LR":
        pb = rig.pose.bones["ik." + s]
        m = pb.matrix.copy()
        m.translation = rig.pose.bones["shin." + s].tail
        pb.matrix = m
    look(cam, (0, 0, 0.77), -40, 1.2, 1.75)
    shot("pose", 560, 620)
    for pb in rig.pose.bones:
        pb.matrix_basis = Matrix()
    for o in (sun, cam):
        bpy.data.objects.remove(o)
