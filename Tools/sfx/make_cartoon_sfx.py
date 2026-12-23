"""Makes the cartoon sound effects (boops, blops) that replace the lessons' realistic foley (user: "turn off all the
tactile sound effects, replace them with boops and blops"). Pure synthesis, so they are ours (no licence needed).
Writes Assets/Personal/Resources/SkiSafe/Sfx/<name>.ogg. Run: Tools/voice/.venv/bin/python -I Tools/sfx/make_cartoon_sfx.py"""
import subprocess, sys, tempfile, wave
from pathlib import Path
import numpy as np

SR = 44100
OUT = Path(__file__).resolve().parents[2] / "Assets/Personal/Resources/SkiSafe/Sfx"

def tone(f0, f1, dur, attack=0.004, release=0.6, vib=0.0, vib_hz=0.0, harm=0.25, curve="exp"):
    t = np.arange(int(SR * dur)) / SR
    k = t / dur
    f = f0 * (f1 / f0) ** k if curve == "exp" else f0 + (f1 - f0) * k
    if vib: f = f * (1 + vib * np.sin(2 * np.pi * vib_hz * t))
    ph = 2 * np.pi * np.cumsum(f) / SR
    x = np.sin(ph) + harm * np.sin(2 * ph) + harm * 0.3 * np.sin(3 * ph)
    env = np.minimum(1, t / attack) * np.exp(-k * 3.0 * release / 0.6)
    tail = np.minimum(1, (dur - t) / 0.01)          # no click at the end
    return x * env * tail

def cat(*parts, gap=0.0):
    out = []
    for p in parts:
        out += [p, np.zeros(int(SR * gap))]
    return np.concatenate(out)

SOUNDS = {
    "boop":  lambda: tone(520, 300, 0.18),                                   # sit down / soft landing
    "blop":  lambda: tone(280, 950, 0.10, release=0.4),                      # water-drop blop (skis touch)
    "pip":   lambda: tone(1150, 1050, 0.06, harm=0.1),                       # tiny blip (steps; pitch varied in code)
    "boing": lambda: tone(220, 620, 0.38, vib=0.06, vib_hz=18, release=0.5), # spring up (push up)
    "whee":  lambda: tone(480, 1400, 0.45, vib=0.03, vib_hz=7, harm=0.08, release=0.25, curve="lin"),  # slide whistle (push off / glide)
    "bonk":  lambda: cat(tone(660, 620, 0.09), tone(880, 840, 0.12), gap=0.015),  # two-note bloop (bar, ski click)
}

def write(name, x):
    x = x / np.max(np.abs(x)) * 0.55
    # silence up to 1 s: web builds turn clips into AAC, and Firefox on Android fails to decode one of only a few frames
    x = np.pad(x, (0, max(0, SR - len(x))))
    pcm = (x * 32767).astype(np.int16)
    OUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as d:
        w = Path(d) / "x.wav"
        with wave.open(str(w), "wb") as f:
            f.setnchannels(1); f.setsampwidth(2); f.setframerate(SR); f.writeframes(pcm.tobytes())
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(w), "-c:a", "libvorbis", "-q:a", "6", str(OUT / f"{name}.ogg")], check=True)

for n, fn in SOUNDS.items():
    write(n, fn())
    print("wrote", OUT / f"{n}.ogg")
