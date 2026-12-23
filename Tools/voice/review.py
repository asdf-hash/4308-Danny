"""Join every voice clip into one file to listen through: review/voice-review.ogg + review/voice-review.md (timestamp,
language, key, text). Order = language (en, fr, zh-Hans), then the string table's order. 0.8 s gap between lines."""
import csv, subprocess, sys
from pathlib import Path
HERE = Path(__file__).resolve().parent
OUT = HERE.parent.parent / "Assets/Personal/Resources/SkiSafe/Voice"
R = HERE / "review"; R.mkdir(exist_ok=True)
GAP = 0.8
order = {}
with open(HERE.parent.parent / "Assets/Personal/Localization/strings.csv", encoding="utf-8") as f:
    for i, row in enumerate(csv.reader(f)):
        if row: order.setdefault(row[0], i)
items = []
for lang in ["en", "fr", "zh-Hans"]:
    rows = list(csv.DictReader(open(HERE / f"manifest-{lang}.csv", encoding="utf-8")))
    rows.sort(key=lambda r: order.get(r["key"], 1e9))
    items += [(lang, r["key"], r["text"], OUT / lang / f"{r['id']}.ogg") for r in rows]
dur = lambda p: float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0",
                                      str(p)], capture_output=True, text=True).stdout)
gap = R / "gap.wav"
subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-f", "lavfi", "-i", f"anullsrc=r=24000:cl=mono", "-t", str(GAP), str(gap)], check=True)
lst, md, t = [], ["# Voice review", "", "| time | lang | key | text |", "|---|---|---|---|"], 0.0
for lang, key, text, p in items:
    if not p.exists():
        print("missing", lang, key); continue
    md.append(f"| {int(t // 60)}:{t % 60:04.1f} | {lang} | `{key}` | {text.replace('|', '/')} |")
    wav = R / f"_{lang}_{p.stem}.wav"
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(p), "-ar", "24000", "-ac", "1", str(wav)], check=True)
    lst += [f"file '{wav}'", f"file '{gap}'"]; t += dur(wav) + GAP
(R / "list.txt").write_text("\n".join(lst))
subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-f", "concat", "-safe", "0", "-i", str(R / "list.txt"),
                "-c:a", "libvorbis", "-q:a", "5", str(R / "voice-review.ogg")], check=True)
(R / "voice-review.md").write_text("\n".join(md) + "\n", encoding="utf-8")
for f in R.glob("_*.wav"): f.unlink()
gap.unlink(); (R / "list.txt").unlink()
print(f"review: {len(md) - 4} lines, {int(t // 60)} min {int(t % 60)} s -> {R}")
