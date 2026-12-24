"""One-shot gestures on top of the idle: a wave and a two-hop cheer, exported like the idle (model@Clip.fbx).
blender -b --factory-startup -P Tools/kid/gestures.py -- Tools/kid/kid.blend <out dir> Wave|Cheer [--frames a,b,c]
Each starts and ends on the idle's first frame, so the game can cross-fade in and out of it."""
import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from idle import idle                                                                 # noqa: E402
from motion import FPS, GROWN, Kid, export, pose, render                              # noqa: E402

CLIP = [a for a in sys.argv if a in ("Wave", "Cheer")][0]
SECONDS = {"Wave": 2.0, "Cheer": 2.2}[CLIP]
N = round(SECONDS * FPS)


def smooth(t):
    t = min(max(t, 0.0), 1.0)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    if isinstance(a, tuple):
        return tuple(mix(x, y, t) for x, y in zip(a, b))
    return a + (b - a) * t


def blend(p, n, arm, t):
    p[n].setdefault("align", 0.0)
    for k, v in dict(arm, align=1.0).items():
        p[n][k] = mix(p[n][k], v, t)


def hop(t, start, length, height):
    u = (t - start) / length
    return height * 4 * u * (1 - u) if 0 < u < 1 else 0.0


def gesture(kid, f):
    t = f / FPS
    p = idle(kid, 0)
    up = smooth(t / 0.45) * smooth((SECONDS - t) / 0.5)              # in, hold, out
    if CLIP == "Wave":
        side = math.sin(2 * math.pi * 2.2 * (t - 0.4))
        # his right hand: upper arm out to the side, forearm up and swinging
        blend(p, "R", {"swing": -112.0, "bend": 55.0 + 6 * side, "wrist": 0.0 + 18 * side,
                       "out": (3.6, 1.15 + 0.7 * side), "shrug": 9.0}, up)
        p["head"] = p["head"] @ __import__("motion").turn(x=-3 * up, y=-5 * up)
    else:
        for n in ("L", "R"):
            blend(p, n, {"swing": -158.0, "bend": 14.0, "wrist": -6.0, "out": (0.75, 0.55), "shrug": 12.0}, up)
        height = 0.07 if GROWN else 0.09
        jump = hop(t, 0.45, 0.5, height) + hop(t, 1.15, 0.5, height)
        dip = sum(math.exp(-((t - c) / 0.09) ** 2) for c in (0.35, 1.05, 1.75)) * 0.035 * up
        (x, y, z), rot = p["hips"]
        p["hips"] = ((x, y, z + jump - dip), rot)
        for n in ("L", "R"):
            ax, ay, az = p[n]["ankle"]
            p[n]["ankle"] = (ax, ay, az + jump)
        p["head"] = p["head"] @ __import__("motion").turn(x=-8 * up)
    return p


def main():
    kid = Kid(N)
    reach = max(pose(kid.rig, f + 1, gesture(kid, f)) for f in range(N + 1))
    print("GESTURE", CLIP, "leg reach %.3f" % reach)
    if "--frames" in sys.argv:
        fr = [int(q) for q in sys.argv[sys.argv.index("--frames") + 1].split(",")]
        z, tall = (1.0, 2.5) if GROWN else (0.85, 2.0)
        render(kid, fr, {"q": (-24, 0.45, z, tall)}, (360, 440), samples=8)
        return
    export(kid, CLIP, N)


main()
