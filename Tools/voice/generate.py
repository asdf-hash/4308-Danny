"""Pre-recorded voice clips for Ski Safe with Pip.

en = Kokoro am_echo, fr = Kokoro ff_siwis (local GPU/CPU), zh-Hans = Qwen3-TTS
(voice designed once on the HF space -> zh_ref.wav, then every line cloned from it locally (1.7B Base, ~4.5 GB) so the voice stays the same).

Clip file = Assets/Personal/Resources/SkiSafe/Voice/<lang>/<id>.ogg, id = FNV-1a 32 of the UTF-8 text
(must match SkiSafe.VoiceClips.Id). Lines with {0} placeholders and grown-up UI keys stay device TTS.

Usage (venv: Tools/voice/.venv):
  .venv/bin/python -I generate.py [--lang en,fr,zh-Hans] [--keys prefix,...] [--limit N] [--force] [--no-prune]
zh needs a Hugging Face token (ZeroGPU quota): run `.venv/bin/hf auth login` once, or set HF_TOKEN.
"""
import argparse, csv, os, re, subprocess, sys, tempfile, time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CSV = ROOT / "Assets/Personal/Localization/strings.csv"
OUT = ROOT / "Assets/Personal/Resources/SkiSafe/Voice"
HERE = Path(__file__).resolve().parent
ZH_REF = HERE / "zh_ref.wav"
ZH_REF_TEXT = "小朋友们好！我是你们的滑雪教练。我们一起开开心心、安安全全地滑雪吧！"
ZH_VOICE = ("一位温和友善的成年男性普通话滑雪教练，声音温暖、亲切、有活力，语速稍慢，吐字清楚，"
            "像在耐心地给四到十岁的小朋友讲解。")
LANGS = {"en": "en", "fr": "fr", "zh-Hans": "zh"}
SKIP_PREFIXES = ("settings.", "parent.", "ui.", "avatar.", "boot.", "menu.", "map.")


def fnv1a(text: str) -> str:
    h = 2166136261
    for b in text.encode("utf-8"):
        h = ((h ^ b) * 16777619) & 0xFFFFFFFF
    return f"{h:08x}"


def rows():
    with open(CSV, encoding="utf-8-sig", newline="") as f:
        r = csv.reader(f)
        head = [h.strip().lower() for h in next(r)]
        ki, cols = head.index("key"), {l: head.index(l.lower()) for l in LANGS}
        for row in r:
            if not row or not row[ki].strip() or row[ki].strip().startswith("#"):
                continue
            key = row[ki].strip()
            for lang, ci in cols.items():
                text = row[ci].replace("\\n", "\n") if ci < len(row) else ""
                yield key, lang, text


def spoken(text: str) -> str:
    """What the voice reads: line breaks become pauses, markup dropped."""
    t = re.sub(r"<[^>]+>", "", text)
    return re.sub(r"\s*\n\s*", ". ", t).strip()


def to_ogg(wav: Path, ogg: Path):
    ogg.parent.mkdir(parents=True, exist_ok=True)
    flt = ("silenceremove=start_periods=1:start_threshold=-50dB,areverse,"
           "silenceremove=start_periods=1:start_threshold=-50dB,areverse,"
           "loudnorm=I=-18:TP=-2:LRA=11,apad=pad_dur=0.08")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(wav), "-af", flt,
                    "-ac", "1", "-ar", "24000", "-c:a", "libvorbis", "-q:a", "4", str(ogg)], check=True)


class Kokoro:
    def __init__(self):
        from kokoro import KPipeline
        self.p = {"en": (KPipeline(lang_code="a", repo_id="hexgrad/Kokoro-82M"), "am_echo"),
                  "fr": (KPipeline(lang_code="f", repo_id="hexgrad/Kokoro-82M"), "ff_siwis")}

    def make(self, lang, text, wav: Path):
        import numpy as np, soundfile as sf
        pipe, voice = self.p[lang]
        audio = [x.audio.numpy() for x in pipe(text, voice=voice, speed=0.95) if x.audio is not None]
        sf.write(wav, np.concatenate(audio), 24000)


def _hf_token():
    try:
        from huggingface_hub import get_token
        return get_token()
    except Exception:
        return None


class Qwen:
    def __init__(self):
        from gradio_client import Client
        self.c = Client("Qwen/Qwen3-TTS", token=os.environ.get("HF_TOKEN") or _hf_token())
        if not ZH_REF.exists():
            print("zh: designing the voice once ->", ZH_REF)
            self._copy(self._call(ZH_REF_TEXT, "Chinese", ZH_VOICE, api_name="/generate_voice_design"), ZH_REF)

    def _call(self, *args, api_name):
        for attempt in range(8):
            try:
                return self.c.predict(*args, api_name=api_name)
            except Exception as e:  # ZeroGPU quota / queue hiccups
                msg = str(e)
                if "quota" in msg.lower() and "0s left" in msg and attempt >= 1:
                    sys.exit("zh: ZeroGPU quota used up. Log in (`.venv/bin/hf auth login`) or try later; "
                             "rerun resumes where it stopped.")
                wait = 20 * (attempt + 1)
                print(f"zh: {msg.splitlines()[-1][:160]} - retry in {wait}s")
                time.sleep(wait)
        raise RuntimeError("zh: gave up")

    @staticmethod
    def _copy(result, dst: Path):
        src = result[0] if isinstance(result, (list, tuple)) else result
        if isinstance(src, dict):
            src = src.get("path") or src.get("value")
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(src), str(dst)], check=True)

    def make(self, lang, text, wav: Path):
        from gradio_client import handle_file
        r = self._call(handle_file(str(ZH_REF)), ZH_REF_TEXT, text, "Chinese", False, "1.7B",
                       api_name="/generate_voice_clone")
        self._copy(r, wav)


class QwenLocal:
    """Qwen3-TTS 1.7B Base on the local GPU, cloning zh_ref.wav (made once by the space's voice design)."""
    def __init__(self):
        import torch
        from qwen_tts import Qwen3TTSModel
        if not ZH_REF.exists():
            sys.exit("zh: zh_ref.wav missing; run once with --zh-engine space to design the voice")
        self.m = Qwen3TTSModel.from_pretrained("Qwen/Qwen3-TTS-12Hz-1.7B-Base", device_map="cuda:0",
                                               dtype=torch.bfloat16, attn_implementation="sdpa")
        self.prompt = self.m.create_voice_clone_prompt(ref_audio=str(ZH_REF), ref_text=ZH_REF_TEXT)

    def make(self, lang, text, wav: Path):
        import soundfile as sf
        wavs, sr = self.m.generate_voice_clone(text=text, language="Chinese", voice_clone_prompt=self.prompt)
        sf.write(wav, wavs[0], sr)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--lang", default="en,fr,zh-Hans")
    ap.add_argument("--keys", default="", help="comma-separated key prefixes")
    ap.add_argument("--limit", type=int, default=0, help="max new clips per language")
    ap.add_argument("--zh-engine", default="local", choices=["local", "space"])
    ap.add_argument("--force", action="store_true")
    ap.add_argument("--no-prune", action="store_true")
    a = ap.parse_args()
    langs = a.lang.split(",")
    prefixes = tuple(p for p in a.keys.split(",") if p)

    want = {}  # (lang, id) -> (key, text)
    for key, lang, text in rows():
        if not text.strip() or "{" in text or key.startswith(SKIP_PREFIXES):
            continue
        if prefixes and not key.startswith(prefixes):
            continue
        want.setdefault((lang, fnv1a(text)), (key, text))

    engines, made = {}, {}
    with tempfile.TemporaryDirectory() as tmp:
        for (lang, cid), (key, text) in want.items():
            if lang not in langs:
                continue
            ogg = OUT / lang / f"{cid}.ogg"
            if ogg.exists() and not a.force:
                continue
            if a.limit and made.get(lang, 0) >= a.limit:
                continue
            kind = "zh" if lang == "zh-Hans" else "kokoro"
            if kind not in engines:
                engines[kind] = (QwenLocal() if a.zh_engine == "local" else Qwen()) if kind == "zh" else Kokoro()
            wav = Path(tmp) / f"{cid}.wav"
            engines[kind].make(LANGS[lang], spoken(text), wav)
            to_ogg(wav, ogg)
            made[lang] = made.get(lang, 0) + 1
            print(f"{lang} {cid} {key}: {spoken(text)[:60]}")

    # manifest + prune (only when the whole table was in scope)
    for lang in langs:
        d = OUT / lang
        if not d.exists():
            continue
        ids = {cid: kt for (l, cid), kt in want.items() if l == lang}
        if not prefixes and not a.no_prune:
            for f in d.glob("*.ogg"):
                if f.stem not in ids:
                    f.unlink(); Path(str(f) + ".meta").unlink(missing_ok=True)
                    print("pruned", lang, f.stem)
        with open(HERE / f"manifest-{lang}.csv", "w", encoding="utf-8", newline="") as f:
            w = csv.writer(f)
            w.writerow(["id", "key", "text"])
            for cid, (key, text) in sorted(ids.items(), key=lambda kv: kv[1][0]):
                if (d / f"{cid}.ogg").exists():
                    w.writerow([cid, key, text.replace("\n", "\\n")])
    print("done:", made or "nothing new")


if __name__ == "__main__":
    main()
