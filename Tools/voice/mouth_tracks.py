"""Mouth tracks: which mouth shape the instructor shows when, for every voice clip, so his mouth follows the voice.

    python3 Tools/voice/mouth_tracks.py [--preview out.mp4 --clips en/<id>,fr/<id>]     (numpy + ffmpeg; about 10 s)

Reads Resources/SkiSafe/Voice/<lang>/*.ogg, writes Resources/SkiSafe/Voice/mouth-<lang>.txt, one line per clip:
    <clip id> <shape><steps> <shape><steps> ...          shape = InstructorMouth.Shape (0-7), 1 step = 1/50 s
generate.py runs this after making clips. It listens to the sound only, so every language works the same way:
loudness and the first resonance (F1) say how far the jaw is open, the second (F2) spread (ee) or round (oo),
hiss means teeth, quiet means closed. The shapes are then the cheapest path through the clip, where every change costs
SWITCH and no shape lasts less than HOLD: raise those two for a calmer mouth.
"""
import os
os.environ.setdefault("OMP_NUM_THREADS", "1")          # one process per core instead
os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")
import argparse, subprocess, tempfile
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
VOICE = ROOT / "Assets/Personal/Resources/SkiSafe/Voice"
SHEET = ROOT / "Assets/Personal/Models/Kid/instructor_mouth.png"
LANGS = ("en", "fr", "zh-Hans")
RATE, STEPS = 16000, 50
HOLD = 7                 # steps: 0.14 s, the shortest any shape shows
SWITCH = 1.1             # cost of changing shape, against the per-step costs below

# shape: (jaw open 0..1, spread +1 / round -1); order = InstructorMouth.Shape
SHAPES = {"closed": (0.0, 0.0), "small": (0.28, 0.0), "mid": (0.6, 0.2), "wide": (1.0, 0.1),
          "ee": (0.42, 1.0), "oh": (0.68, -0.8), "oo": (0.32, -1.0), "bite": (0.2, 0.3)}
CLOSED, BITE = 0, 7


def load(path):
    raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", str(path), "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"],
                         check=True, capture_output=True).stdout
    return np.frombuffer(raw, np.float32).astype(float)


def features(path):
    """Per step: loudness (dB below the clip's loud parts), hiss share, F1, F2 (Hz)."""
    y = load(path)
    hop, win = RATE // STEPS, 480
    n = max(1, int(np.ceil(len(y) / hop)))
    pad = np.pad(y, (win // 2, win + hop))
    fr = np.stack([pad[i * hop + hop // 2:i * hop + hop // 2 + win] for i in range(n)]) * np.hamming(win)
    power = np.abs(np.fft.rfft(fr, 1024)) ** 2
    hz = np.fft.rfftfreq(1024, 1 / RATE)
    total = power[:, hz > 80].sum(1) + 1e-9
    db = 10 * np.log10(total)
    db -= np.percentile(db, 95)
    hiss = power[:, hz > 3500].sum(1) / total
    # resonances: linear prediction on the band under 5 kHz (selective LPC on the spectrum), then the roots
    band = power[:, hz <= 5000] * (1 + (hz[hz <= 5000] / 300) ** 2)        # + pre-emphasis
    order = 11
    ac = np.fft.irfft(band, axis=1)[:, :order + 1]
    ac[:, 0] = ac[:, 0] * 1.0005 + 1e-9
    toep = ac[:, np.abs(np.subtract.outer(np.arange(order), np.arange(order)))]
    a = np.linalg.solve(toep, ac[:, 1:, None])[..., 0]
    comp = np.zeros((n, order, order))
    comp[:, 0], comp[:, np.arange(1, order), np.arange(order - 1)] = a, 1
    r = np.linalg.eigvals(comp)
    f = np.angle(r) * 5000 / np.pi
    bw = -np.log(np.abs(r) + 1e-9) * 10000 / np.pi
    f = np.sort(np.where((f > 180) & (f < 4500) & (bw < 700), f, np.inf), axis=1)
    f1, f2 = np.where(f[:, 0] < 1100, f[:, 0], np.nan), np.where(f[:, 1] < 3300, f[:, 1], np.nan)
    return db, hiss, f1, f2


def smooth(x, k):
    """Median over k steps, skipping gaps."""
    p = np.pad(x, k // 2, constant_values=np.nan)
    w = np.lib.stride_tricks.sliding_window_view(p, k)
    ok = ~np.isnan(w).all(1)
    out = np.full(len(x), np.nan)
    out[ok] = np.nanmedian(w[ok], axis=1)
    return out


def scale(x, lo, hi):
    return np.clip((x - lo) / (hi - lo), 0, 1)


def track(feat, norm):
    db, hiss, f1, f2 = feat
    f1lo, f1hi, f2lo, f2mid, f2hi = norm
    vowel = (db > -22) & (hiss < 0.25)
    jaw = scale(smooth(np.where(vowel, f1, np.nan), 5), f1lo, f1hi)
    g = smooth(np.where(vowel, f2, np.nan), 5)
    spread = np.where(g > f2mid, scale(g, f2mid, f2hi), scale(g, f2lo, f2mid) - 1)
    loud = scale(db, -26, -4)
    jaw = np.where(np.isnan(jaw), 0.4, jaw)
    spread = np.where(np.isnan(spread), 0, spread)
    opened = loud * (0.35 + 0.65 * jaw)
    teeth = scale(hiss, 0.25, 0.6) * (db > -32)
    quiet = db < -32

    cost = np.empty((len(db), len(SHAPES)))
    for i, (o, s) in enumerate(SHAPES.values()):
        cost[:, i] = 2.2 * (opened - o) ** 2 + 0.35 * (spread - s) ** 2 * loud
    cost += teeth[:, None] * 0.5
    cost[:, BITE] = 0.45 * (1 - teeth) + 0.1
    cost[quiet] = 0.8
    cost[quiet, CLOSED] = 0
    return path(cost)


def path(cost):
    """Cheapest run of (shape, steps) with no run under HOLD steps."""
    n, k = cost.shape
    if n < 2 * HOLD:
        return [(CLOSED, n)] if n < HOLD else [(int(cost.sum(0).argmin()), n)]
    cum = np.vstack([np.zeros(k), np.cumsum(cost, 0)])
    best = np.full((n + 1, k), np.inf)       # cheapest way to be at step t inside (or ending) a run of shape s that is long enough
    came = np.zeros((n + 1, k, 2), int)      # (run start, shape before)
    for t in range(HOLD, n + 1):
        s0 = t - HOLD
        if s0 == 0:
            best[t], came[t] = cum[t], (0, -1)
            continue
        fresh = np.full(k, np.inf)
        before = np.zeros(k, int)
        if s0 >= HOLD:
            m = best[s0] + SWITCH
            for s in range(k):
                o = m.copy(); o[s] = np.inf
                before[s] = o.argmin(); fresh[s] = o.min() + cum[t, s] - cum[s0, s]
        longer = best[t - 1] + cost[t - 1]
        take = fresh < longer
        best[t] = np.where(take, fresh, longer)
        came[t] = np.where(take[:, None], np.stack([np.full(k, s0), before], 1), came[t - 1])
    runs, t, s = [], n, int(best[n].argmin())
    while t > 0:
        start, prev = came[t, s]
        runs.append((s, t - int(start)))
        t, s = int(start), int(prev)
    return runs[::-1]


def ranges(feats):
    """The voice's own resonance ranges, from the loud vowels of all its clips."""
    db, hiss, f1, f2 = (np.concatenate(x) for x in zip(*feats))
    v = (db > -12) & (hiss < 0.15)
    return (*np.nanpercentile(f1[v], [12, 88]), *np.nanpercentile(f2[v], [8, 50, 92]))


def main(langs=LANGS):
    tracks = {}
    with ProcessPoolExecutor(max_workers=max(1, (os.cpu_count() or 2) - 2)) as pool:
        for lang in langs:
            clips = sorted((VOICE / lang).glob("*.ogg"))
            if not clips:
                continue
            feats = list(pool.map(features, clips, chunksize=8))
            norm = ranges(feats)
            runs = list(pool.map(track, feats, [norm] * len(feats), chunksize=8))
            text = "".join(f"{c.stem} " + " ".join(f"{s}{n}" for s, n in r) + "\n" for c, r in zip(clips, runs))
            (VOICE / f"mouth-{lang}.txt").write_text(text, encoding="ascii", newline="\n")
            total = sum(n for r in runs for _, n in r)
            share = np.zeros(len(SHAPES))
            for r in runs:
                for s, n in r:
                    share[s] += n / total
            print(f"{lang}: {len(clips)} clips, {sum(len(r) - 1 for r in runs) / (total / STEPS):.1f} changes/s, ranges "
                  + " ".join(f"{x:.0f}" for x in norm) + ", " + " ".join(f"{k} {v:.0%}" for k, v in zip(SHAPES, share)))
            tracks.update({f"{lang}/{c.stem}": r for c, r in zip(clips, runs)})
    return tracks


def preview(tracks, names, out):
    """An mp4 of the mouth sheet playing over the clips, to judge the timing without the game."""
    with tempfile.TemporaryDirectory() as tmp:
        parts = []
        for i, name in enumerate(names):
            clip, lst = VOICE / f"{name}.ogg", Path(tmp) / f"{i}.txt"
            for s in range(8):
                png = Path(tmp) / f"{s}.png"
                if not png.exists():
                    subprocess.run(["ffmpeg", "-loglevel", "error", "-i", str(SHEET), "-vf",
                                    f"crop=256:128:{s % 4 * 256}:{s // 4 * 128},scale=768:384", str(png)], check=True)
            lst.write_text("".join(f"file '{tmp}/{s}.png'\nduration {n / STEPS}\n" for s, n in tracks[name]) + f"file '{tmp}/0.png'\n")
            part = Path(tmp) / f"{i}.mp4"
            subprocess.run(["ffmpeg", "-loglevel", "error", "-f", "concat", "-safe", "0", "-i", str(lst), "-i", str(clip),
                            "-vf", "fps=50,format=yuv420p", "-af", "apad", "-shortest", "-c:v", "libx264", "-c:a", "aac", "-ar", "24000", str(part)], check=True)
            parts.append(f"file '{part}'\n")
        (Path(tmp) / "all.txt").write_text("".join(parts))
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-f", "concat", "-safe", "0", "-i", f"{tmp}/all.txt", "-c", "copy", str(out)], check=True)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--preview", default="")
    ap.add_argument("--clips", default="", help="for --preview: lang/id,lang/id")
    a = ap.parse_args()
    made = main()
    if a.preview:
        preview(made, a.clips.split(","), Path(a.preview).resolve())
