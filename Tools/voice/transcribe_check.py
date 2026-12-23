"""Transcribe every voice clip with a whisper-server on port 18179 and compare with the script. Start one first:
  whisper-server -m ~/ai/models/ggml-large-v3-turbo-q5_0.bin --host 127.0.0.1 --port 18179
(not 8178: that one is the user's own and may sleep). Writes review/transcript-check.md, worst match first."""
import csv, difflib, json, re, subprocess, sys, tempfile, unicodedata, urllib.request, uuid
from pathlib import Path
HERE = Path(__file__).resolve().parent
OUT = HERE.parent.parent / "Assets/Personal/Resources/SkiSafe/Voice"
URL = "http://127.0.0.1:18179/inference"
PROMPT = {"zh-Hans": "以下是普通话的句子，使用简体中文。"}
sys.path.insert(0, str(HERE))
import generate  # spoken(): what the voice actually read (zh 地 -> 的)

def ask(wav: Path, lang: str) -> str:
    b = uuid.uuid4().hex; body = b""
    fields = {"response_format": "json", "language": lang.split("-")[0], "temperature": "0"}
    if lang in PROMPT: fields["prompt"] = PROMPT[lang]
    for k, v in fields.items():
        body += f"--{b}\r\nContent-Disposition: form-data; name=\"{k}\"\r\n\r\n{v}\r\n".encode()
    body += f"--{b}\r\nContent-Disposition: form-data; name=\"file\"; filename=\"a.wav\"\r\nContent-Type: audio/wav\r\n\r\n".encode()
    body += wav.read_bytes() + f"\r\n--{b}--\r\n".encode()
    req = urllib.request.Request(URL, body, {"Content-Type": f"multipart/form-data; boundary={b}"})
    return json.loads(urllib.request.urlopen(req, timeout=120).read())["text"].strip()

def norm(t: str, lang: str) -> str:
    t = unicodedata.normalize("NFKC", t).lower().replace("’", "'")
    if lang == "zh-Hans":
        return "".join(c for c in t if "\u4e00" <= c <= "\u9fff" or c.isalnum())
    t = re.sub(r"[^\w' ]+", " ", t)
    return " ".join(t.split())

res = []
with tempfile.TemporaryDirectory() as tmp:
    for lang in ["en", "fr", "zh-Hans"]:
        for r in csv.DictReader(open(HERE / f"manifest-{lang}.csv", encoding="utf-8")):
            text = generate.spoken(r["text"].replace("\\n", "\n"), lang)
            wav = Path(tmp) / "a.wav"
            subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(OUT / lang / f"{r['id']}.ogg"),
                            "-ar", "16000", "-ac", "1", str(wav)], check=True)
            heard = ask(wav, lang)
            a, h = norm(text, lang), norm(heard, lang)
            seq = (list(a), list(h)) if lang == "zh-Hans" else (a.split(), h.split())
            score = difflib.SequenceMatcher(None, *seq).ratio()
            res.append((score, lang, r["key"], r["id"], text, heard))
            print(f"{lang} {score:.2f} {r['key']}", flush=True)
res.sort()
R = HERE / "review"; R.mkdir(exist_ok=True)
md = ["# Transcript check (whisper vs script, 1.00 = identical)", "", "| score | lang | key | script | heard |", "|---|---|---|---|---|"]
md += [f"| {s:.2f} | {l} | `{k}` | {t} | {h} |".replace("\n", " ") for s, l, k, i, t, h in res]
(R / "transcript-check.md").write_text("\n".join(md) + "\n", encoding="utf-8")
for l in ["en", "fr", "zh-Hans"]:
    sc = [s for s, ll, *_ in res if ll == l]
    print(f"{l}: {len(sc)} clips, below 0.85: {sum(s < 0.85 for s in sc)}, below 0.7: {sum(s < 0.7 for s in sc)}")
