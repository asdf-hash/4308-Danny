"""Rig test: a looping walk on the spot for a kid made by make_kid.py, rendered and measured.
blender -b --factory-startup -P Tools/kid/walk.py -- Tools/kid/kid.blend <out dir> [--measure | --frames a,b,c]
Writes <name>_<view>_NNN.png and prints WALK lines: boots against the floor, foot slip, leg reach, stretched cloth."""
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from motion import GROWN, HEEL, NAME, SOLE, TOE, Kid, pose, render, turn, verts          # noqa: E402

N = 32                          # one full cycle (two steps)
STRIDE = 0.15 if GROWN else 0.105                  # the foot lands this far ahead of the hip and leaves as far behind
STANCE = 0.60                   # share of the cycle a foot is on the ground
WIDE = 0.17 if GROWN else 0.118                    # feet this far from the centre line


def smooth(t):
    t = min(max(t, 0), 1)
    return t * t * (3 - 2 * t)


def foot(p):
    """Phase 0..1 (0 = heel strike) -> ankle y, ankle z, toe-up angle. The kid faces -y."""
    if p < STANCE:
        t = p / STANCE
        y = -STRIDE + 2 * STRIDE * t
        a = 14 * (1 - smooth(t / 0.22)) - 18 * smooth((t - 0.68) / 0.32)
        lift = 0
    else:
        t = (p - STANCE) / (1 - STANCE)
        y = STRIDE - 2 * STRIDE * smooth(t)
        a = -18 * (1 - smooth(t / 0.55)) + 14 * smooth((t - 0.45) / 0.55)
        lift = 0.045 * math.sin(math.pi * t) ** 1.3
    r = math.radians(a)
    # the ankle height that rests the lower sole corner on the floor
    low = min(TOE * math.sin(r) - SOLE * math.cos(r), -HEEL * math.sin(r) - SOLE * math.cos(r))
    return y, -low + lift, r


def walk(kid, f):
    ph = f / N
    c = 2 * math.pi * ph
    ankle_y = kid.rig.data.bones["shin.L"].tail_local.y - 0.012
    p = {"hips": ((0.012 * math.sin(c), 0, -0.024 - 0.010 * math.cos(2 * c - 0.7)),
                  turn(y=2.5 * math.sin(c), z=-6 * math.cos(c))),
         "body": turn(x=2), "chest": turn(x=3, y=-1.5 * math.sin(c), z=6 * math.cos(c)),
         "head": turn(x=1.2 * math.cos(2 * c), y=-1.0 * math.sin(c), z=1.5 * math.cos(c)),
         "tail": [turn(x=3.5 * k * math.sin(2 * c - lag), y=5 * k * math.sin(c - lag)) for lag, k in ((0.8, 1), (1.5, 1.7))]}
    # left foot lands at 0, right at 0.5; each arm swings against the leg on its side
    for s, n, off in ((1, "L", 0), (-1, "R", 0.5)):
        y, z, r = foot((ph + off) % 1)
        swing = 24 * math.cos(c + 2 * math.pi * off) - 2
        p[n] = {"ankle": (s * WIDE, ankle_y + y, z), "toe": r, "swing": swing, "bend": 26 - 0.35 * swing}
    return p


def main():
    kid = Kid(N)
    reach = max(pose(kid.rig, f + 1, walk(kid, f)) for f in range(N + 1))      # frame N+1 = frame 1: the loop closes
    low, stand, prev, slip = [], [], None, 0
    speed = 2 * STRIDE / (STANCE * N)                        # floor metres per frame
    for f in range(N):
        kid.sc.frame_set(f + 1)
        v = verts(kid.obs["Boots"])
        low.append(v[:, 2].min())
        for side, off in ((kid.left, 0), (~kid.left, 0.5)):
            p = (f / N + off) % 1
            if p < STANCE:
                stand.append(v[side, 2].min())
            if prev is not None and 0.25 * STANCE < p < 0.65 * STANCE:      # flat on the floor
                slip = max(slip, abs((v[side] - prev[side])[:, 1].mean() - speed))
        prev = v
        kid.stretch(f + 1)
    print("WALK", NAME, "leg reach %.3f (over 1 = foot out of reach)" % reach)
    print("WALK", NAME, "lowest boot point %.1f mm, standing foot %.1f..%.1f mm" %
          (min(low) * 1000, min(stand) * 1000, max(stand) * 1000))
    print("WALK", NAME, "foot slip %.2f mm per frame" % (slip * 1000))
    kid.report("WALK")
    if "--measure" not in sys.argv:
        fr = [int(q) for q in sys.argv[sys.argv.index("--frames") + 1].split(",")] if "--frames" in sys.argv else range(N)
        z, tall = (0.95, 2.2) if GROWN else (0.75, 1.75)
        render(kid, fr, {"quarter": (-35, 0.55, z, tall), "side": (90, 0.12, z, tall), "back": (200, 0.4, z, tall)},
               (400, 460), tile=speed * N / 2, speed=speed)


main()
