"""A 6 second standing idle for a kid made by make_kid.py (the instructor gets a calmer 8 second one): breathing, a weight shift each way, a look round, one rock up
onto the toes, blinks, and arms and ponytail that trail behind the body.
blender -b --factory-startup -P Tools/kid/idle.py -- Tools/kid/kid.blend <out dir> [--measure | --frames a,b,c | --export]
--export writes <name>@Idle.fbx to the out dir instead of rendering (blinks are a face swap, so they are not in it)."""
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from motion import FPS, GROWN, NAME, SOLE, TOE, Kid, export, pose, render, turn, verts          # noqa: E402

SECONDS = 8.0 if GROWN else 6.0
N = int(SECONDS * FPS)
BLINKS = (1.6, 4.3, 6.9) if GROWN else (0.95, 2.75, 4.72, 4.98)          # seconds; the kids' last two are a quick double


def keys(*pairs):
    """Looping curve through (second, value) pairs, easing in and out of every key."""
    def at(t):
        t %= SECONDS
        ks = list(pairs) + [(pairs[0][0] + SECONDS, pairs[0][1])]
        if t < ks[0][0]:
            t += SECONDS
        for (a, x), (b, y) in zip(ks, ks[1:]):
            if a <= t <= b:
                u = (t - a) / (b - a)
                return x + (y - x) * u * u * u * (u * (6 * u - 15) + 10)
    return at


def trail(target, freq, damp):
    """What hangs from the body: a damped spring chasing target(t), run until it loops."""
    x, v, out = target(0), 0.0, []
    w, sub = 2 * math.pi * freq, 8
    for i in range(3 * N * sub):
        t = i / (FPS * sub)
        if i >= 2 * N * sub and i % sub == 0:
            out.append(x)
        v += (w * w * (target(t) - x) - 2 * damp * w * v) / (FPS * sub)
        x += v / (FPS * sub)
    return lambda f: out[f % N]


# +1 = standing on the left leg, -1 = on the right
weight = keys((0.0, 0.85), (1.35, 1.0), (2.25, -0.85), (3.55, -1.0), (4.15, 0.0), (5.05, 0.05), (5.75, 0.8))
look_yaw = keys((0.0, 0), (0.75, 0), (1.15, 21), (2.0, 23), (2.55, -15), (3.45, -18), (3.95, 0))
look_up = keys((0.0, 0), (0.75, 1), (1.15, -3), (2.0, -4), (2.3, 3), (2.6, -6), (3.45, -8), (3.95, 2), (4.5, -3), (5.2, 1))
tilt = keys((0.0, 1.5), (1.15, -4), (2.0, -4.5), (2.6, 5), (3.45, 5.5), (4.1, 0), (5.2, 0))
# rock onto the toes: a dip first, up, a short hang, down with a soft landing
heels = keys((0.0, 0), (4.22, 0), (4.52, 1), (4.72, 1), (4.98, 0))
dip = keys((0.0, 0), (3.92, 0), (4.17, 1), (4.42, 0), (4.88, 0), (5.06, 0.8), (5.42, 0))

if GROWN:           # the instructor: slower and smaller, one easy look each way, boots flat on the snow
    weight = keys((0.0, 0.45), (1.2, 0.5), (3.4, -0.45), (5.2, -0.5), (7.4, 0.42))
    look_yaw = keys((0.0, 0), (1.3, 0), (2.4, 10), (3.7, 11), (5.0, -8), (6.2, -9), (7.5, 0))
    look_up = keys((0.0, 0), (2.4, -1), (3.7, -1.5), (5.0, -2), (6.2, -2), (7.5, 0))
    tilt = keys((0.0, 0.5), (2.4, -1.2), (3.7, -1.4), (5.0, 1.4), (6.2, 1.6), (7.5, 0.5))
    heels = dip = lambda t: 0.0


def breath(t):
    """0..1 twice a loop: in a little faster than out."""
    u = (t / (SECONDS / 2)) % 1
    u = 0.5 * u / 0.42 if u < 0.42 else 0.5 + 0.5 * (u - 0.42) / 0.58
    return 0.5 - 0.5 * math.cos(2 * math.pi * u)


def chest_roll(t):
    return 3.2 * weight(t - 0.07)


def chest_yaw(t):
    return 2.5 * weight(t - 0.07) + 0.22 * look_yaw(t - 0.12)


def head_yaw(t):
    return chest_yaw(t) * 0.5 + look_yaw(t)


def head_roll(t):
    return tilt(t - 0.03)


def lift(t):
    return 0.03 * heels(t) - 0.016 * dip(t)


arm_side = trail(lambda t: chest_roll(t) + 120 * 0.022 * weight(t), 1.15, 0.38)
arm_turn = trail(chest_yaw, 1.2, 0.38)
arm_up = trail(lambda t: 1000 * lift(t), 1.5, 0.35)
tail_side = trail(lambda t: head_roll(t) + 0.45 * head_yaw(t) + 150 * 0.022 * weight(t), 1.25, 0.30)
tail_up = trail(lambda t: 1000 * lift(t) + 0.8 * look_up(t), 1.6, 0.30)
tip_side = trail(lambda t: tail_side(int(round(t * FPS))), 1.5, 0.35)


def idle(kid, f):
    t = f / FPS
    w, b, hl, dp = weight(t), breath(t), heels(t), dip(t)
    roll = 2.6 * w                                       # the hip rises over the standing leg
    toe = -11 * hl
    r = math.radians(toe)
    # the boot turns about its toe, so the ankle rises and moves a little forward
    up = -TOE * math.sin(r) + SOLE * math.cos(r)
    ahead = -(TOE - (TOE * math.cos(r) + SOLE * math.sin(r)))
    y0 = kid.rig.data.bones["shin.L"].tail_local
    side = 0.022 * w
    hips = (side, -0.006 - 0.020 * hl + 0.010 * dp, -0.013 + lift(t) + 0.0018 * b - 0.003 * w * w)
    lean = 1.2 - 1.6 * b + 3.5 * dp - 2.0 * hl
    cr, cy, hy = chest_roll(t), chest_yaw(t), head_yaw(t)
    # how far the arms lag behind the body
    ls = arm_side(f) - (cr + 120 * side)
    lt = arm_turn(f) - cy
    lu = arm_up(f) - 1000 * lift(t)
    float_up = 0.5 * (lu + math.sqrt(lu * lu + 150)) - 6      # arms drift out when the body drops, with no corner
    p = {"hips": (hips, turn(x=0.5 + 2 * dp, y=-roll, z=-1.5 * w)),
         "body": turn(x=0.6 + 0.4 * lean, y=-0.2 * roll + 0.3 * cr, z=0.4 * cy),
         "chest": turn(x=lean, y=cr, z=cy),
         "head": turn(x=look_up(t) + 0.5 * b - 0.8 + 1.5 * dp, y=head_roll(t), z=hy)}
    ts = tail_side(f) - (head_roll(t) + 0.45 * hy + 150 * side)
    tu = tail_up(f) - (1000 * lift(t) + 0.8 * look_up(t))
    tt = tip_side(f) - tail_side(f)
    p["tail"] = [turn(x=0.35 * tu, y=0.8 * ts, z=0.3 * ts), turn(x=0.6 * tu, y=1.2 * ts + 0.8 * tt, z=0.4 * ts)]
    for s, n in ((1, "L"), (-1, "R")):
        out = 0.015 * b + 0.0065 * float_up + 0.05 * hl
        swing = -1.0 - 0.9 * s * lt + 7 * dp - 5 * hl + (1.5 if s > 0 else -1.0)
        p[n] = {"ankle": (s * y0.x, y0.y + ahead, up), "toe": r,
                "shrug": 2.4 * b + 5 * hl - 1.5 * dp, "swing": swing,
                "bend": 17 + 1.5 * b + 5 * hl + 4 * dp - 0.5 * s * lt + (2 if s < 0 else 0),
                "wrist": 5 + 0.35 * lu,
                "out": (0.47 + out - 0.016 * s * ls, 0.35 + 1.3 * out - 0.026 * s * ls)}
    return p


def face(f):
    return "Blink" if any(0 <= f - round(b * FPS) < 4 for b in BLINKS) else "Neutral"


def main():
    kid = Kid(N)
    reach = max(pose(kid.rig, f + 1, idle(kid, f)) for f in range(N + 1))
    v = kid.boots
    front = [side & (v[:, 2] < 0.006) & (v[:, 1] < v[side, 1].min() + 0.02) for side in (kid.left, ~kid.left)]
    track, low, tips = [], [], []
    names = ("head", "hand_2.L", "hand_2.R", "Bone.002", "ponytail_2")
    for f in range(N):
        kid.sc.frame_set(f + 1)
        track.append([kid.rig.pose.bones[n].tail[:] for n in names if n in kid.rig.pose.bones])
        if f % 3 == 0:
            v = verts(kid.obs["Boots"])
            low.append(v[:, 2].min())
            tips.append([v[q, 1].mean() for q in front])
            kid.stretch(f + 1)
    x = np.array(track)
    acc = np.linalg.norm(np.roll(x, -1, 0) - 2 * x + np.roll(x, 1, 0), axis=2) * 1000       # wraps, so it tests the loop
    print("IDLE", NAME, "leg reach %.3f, boots %.1f..%.1f mm over the floor, toe slip %.1f mm" %
          (reach, min(low) * 1000, max(low) * 1000, np.ptp(np.array(tips), axis=0).max() * 1000))
    for i, n in enumerate([n for n in names if n in kid.rig.pose.bones]):
        print("IDLE", NAME, n, "range %s mm, sharpest change %.2f mm/frame2 at %d, at the loop %.2f" %
              ((np.ptp(x[:, i], axis=0) * 1000).round().astype(int).tolist(), acc[:, i].max(), acc[:, i].argmax(), acc[[0, -1], i].max()))
    kid.report("IDLE")
    if "--measure" in sys.argv:
        return
    if "--export" in sys.argv:
        export(kid, "Idle", N)
        return
    z, tall = (0.96, 2.12) if GROWN else (0.76, 1.68)
    fr, views, size = range(N), {"idle": (-24, 0.45, z, tall)}, (480, 540)
    if "--frames" in sys.argv:
        fr = [int(q) for q in sys.argv[sys.argv.index("--frames") + 1].split(",")]
        views = {"q": (-24, 0.45, z, tall), "s": (80, 0.2, z, tall)}
    render(kid, fr, views, size, faces=face, samples=12)


if __name__ == "__main__":
    main()
