"""Pre-recorded voice clips for Ski Safe with Pip.

Default (--engine preset): en/fr = Qwen preset 'aiden', zh = the designed Putonghua voice, all cloned from one
reference take each (see QwenPreset).
--engine clone: every language in the voice actor's own voice, Qwen3-TTS 1.7B Base on the local GPU (~4.5 GB),
cloned from ref/<lang>_raw.mp3 (see QwenClone). Legacy: en = Kokoro am_echo, fr = Kokoro ff_siwis, zh-Hans = Qwen3-TTS
(voice designed once on the HF space -> zh_ref.wav, then every line cloned from it locally).

Clip file = Assets/Personal/Resources/SkiSafe/Voice/<lang>/<id>.ogg, id = FNV-1a 32 of the UTF-8 text
(must match SkiSafe.VoiceClips.Id). Lines with {0} placeholders and grown-up UI keys stay device TTS.

Usage (venv: Tools/voice/.venv):
  .venv/bin/python -I generate.py [--lang en,fr,zh-Hans] [--keys prefix,...] [--limit N] [--force] [--no-prune]
zh needs a Hugging Face token (ZeroGPU quota): run `.venv/bin/hf auth login` once, or set HF_TOKEN.
"""
import argparse, csv, os, re, subprocess, sys, tempfile, time
os.environ.setdefault("PYTORCH_CUDA_ALLOC_CONF", "expandable_segments:True")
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
SKIP_PREFIXES = ("settings.", "parent.", "ui.", "avatar.", "boot.", "menu.", "map.", "cloud.", "lesson.")
# shown, never spoken: lesson titles, title-card tips/hints, result banners, 3D signs, buttons (tile labels stay: some are spoken as hints)
# kept in the table (key tests / dev scene) but never heard in a lesson: no clip
NOT_SPOKEN = {
    "falling.step.sit.big", "falling.step.clear_boot_one.little", "falling.step.step_in_one.little",
    "falling.wrong.side", "falling.wrong.across_below", "falling.wrong.hands", "falling.wrong.trail_side",
    "falling.wrong.first_across", "falling.wrong.loose_above", "falling.wrong.clear_boot_one",
    "falling.wrong.clear_boot_two", "falling.wrong.step_in_one", "falling.wrong.step_in_two",
    "falling.opt.hands", "falling.opt.trail_side", "falling.opt.trail_middle", "falling.opt.clear_boot_one",
    "falling.opt.clear_boot_two", "falling.opt.step_in_one", "falling.opt.step_in_two",
    "lift_on.step.poles.big", "lift_on.step.warn.big", "lift_off.ask.clear",
    "lift_off.opt.stop_bottom", "lift_off.opt.wait_ramp", "lift_off.opt.follow_chair",
    "instructor.hello", "instructor.look", "instructor.good", "instructor.try_again",
    "stars.unlocked", "freeze.demo.question",
}
SKIP_KEY = re.compile(r"\.(title|tip|hint|result|sign|btn)(\.|$)")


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


# adverb + 地 (written form, said "de"): TTS reads it as dì (ground), so the voice gets 的 instead. Clip ids stay on the
# table text. Add any new adverb here when a zh line uses "...地 + verb".
ZH_DE = re.compile(r"(安全|轻轻|慢慢|好好|小心|稳稳|乖乖|开开心心|安安全全|高高兴兴)地")


def spoken(text: str, lang: str = "") -> str:
    """What the voice reads: line breaks become pauses, markup dropped, zh adverbial 地 -> 的."""
    t = re.sub(r"<[^>]+>", "", text)
    if lang == "zh-Hans":
        t = ZH_DE.sub(r"\1的", t)
    return re.sub(r"\s*\n\s*", ". ", t).strip()


def to_ogg(wav: Path, ogg: Path):
    ogg.parent.mkdir(parents=True, exist_ok=True)
    # Loudness first, then the trim, and the trim keeps what is around the speech: the model's takes are quiet, and cutting
    # them at -50 dB before the loudness step took 20-375 ms off the end of nearly every line (soft last sounds: s, f, t).
    trim = "silenceremove=start_periods=1:start_threshold=-60dB:start_silence="
    flt = f"loudnorm=I=-18:TP=-2:LRA=11,{trim}0.03,areverse,{trim}0.2,areverse,apad=pad_dur=0.15"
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


REF_DIR = HERE / "ref"
# the voice actor's reference takes (<lang>_raw.mp3) and exactly what was read in them
REF_TEXT = {
    "en": "The system checks the input, saves a backup copy, and then restarts the server. If an error appears, the log will show the exact time and the line number.",
    "fr": "Le système vérifie les données, enregistre une copie de sauvegarde, puis redémarre le serveur. En cas d'erreur, le journal indique l'heure exacte et le numéro de ligne.",
    "zh": "系统会先检查输入数据，保存一份备份，然后重新启动服务器。如果出现错误，日志会显示具体的时间和行号。",
}
QWEN_LANG = {"en": "English", "fr": "French", "zh": "Chinese"}
# French clones the timbre of the English take (the actor's French take carried a harsh accent even timbre-only)
REF_SOURCE = {"fr": "en"}


class Batched:
    def make_fit(self, lang, texts, wavs):
        """make_batch, halving the batch on CUDA out-of-memory (other apps share the GPU). Returns the size that worked.
        The retry runs outside the except block: the caught error's traceback holds the failed batch's tensors."""
        import gc, torch
        for wait in (10, 20, 40, 80, 0):
            try:
                self.make_batch(lang, texts, wavs)
                return len(texts)
            except (torch.OutOfMemoryError, RuntimeError) as e:   # a nearly full GPU also fails as a plain CUBLAS RuntimeError
                if "CUDA" not in str(e) or (len(texts) == 1 and wait == 0):
                    raise
            gc.collect(); torch.cuda.empty_cache()
            if len(texts) > 1:
                break
            print(f"  GPU full (other apps use it too), trying this line again in {wait} s", flush=True)
            time.sleep(wait)
        h = len(texts) // 2
        print(f"  out of GPU memory at batch {len(texts)}, trying {h}", flush=True)
        return min(self.make_fit(lang, texts[:h], wavs[:h]), self.make_fit(lang, texts[h:], wavs[h:]))


def tail_voicing(wav) -> float:
    """Share of the last 30 % of the sound frames that are voiced (pitched). A take that fades into a whisper drops
    well below the rest of the line. Reliable for en/fr; Mandarin's unvoiced initials make it noisy there."""
    import librosa, numpy as np
    y, sr = librosa.load(str(wav), sr=16000)
    _, voiced, _ = librosa.pyin(y, fmin=60, fmax=400, sr=sr, frame_length=1024)
    rms = librosa.feature.rms(y=y, frame_length=1024, hop_length=256)[0][:len(voiced)]
    tail = slice(int(len(voiced) * 0.7), None)
    m = rms[tail] > 0.1 * rms.max()
    return float(voiced[tail][m].mean()) if m.any() else 1.0


def ends_abruptly(w, sr) -> bool:
    """The sound drops from loud to nothing within 30 ms: the take stops on (or inside) its last sound."""
    import numpy as np
    n = sr // 200   # 5 ms
    w = np.asarray(w, dtype=float)
    db = 10 * np.log10(np.array([np.mean(w[i:i + n] ** 2) for i in range(0, len(w) - n, n)]) + 1e-12)
    db -= np.percentile(db, 95)
    return (np.where(db > -45)[0][-1] - np.where(db > -15)[0][-1]) * 5 <= 30


class QwenPreset(Batched):
    """The game's voices (user's picks, Dec 2026), Qwen3-TTS 1.7B Base on the local GPU, each cloned from one steady
    reference take so the voice can't drift within or between lines:
      en = full clone of ref/aiden_en.wav (Qwen CustomVoice preset 'aiden' reading AIDEN_TEXT, no style prompt);
           up to TAKES takes per line, the first that stays voiced to the end is kept, else the best (presets faded into whispers);
      fr = aiden's timbre only (x-vector; no French preset exists), TAKES takes the same way;
      zh = full clone of zh_ref.wav (the voice designed earlier: standard Putonghua) at low temperature (calmer)."""
    AIDEN = REF_DIR / "aiden_en.wav"
    AIDEN_TEXT = ("Hi there! Today we're going skiing together. First we put on our gear, then we ride the lift up "
                  "the mountain. Stay close to me, and have fun!")
    TAKES = {"en": 3, "fr": 3, "zh": 3}
    SAMPLING = {"zh": dict(temperature=0.6, subtalker_temperature=0.6)}

    def __init__(self):
        import torch
        from qwen_tts import Qwen3TTSModel
        self.m = Qwen3TTSModel.from_pretrained("Qwen/Qwen3-TTS-12Hz-1.7B-Base", device_map="cuda:0",
                                               dtype=torch.bfloat16, attn_implementation="sdpa")
        # the codec runs on the CPU: decoding long lines needed more GPU memory than the other apps leave
        codec = self.m.model.speech_tokenizer
        codec.model.to("cpu", torch.float32); codec.device = torch.device("cpu")
        torch.cuda.empty_cache()
        self.prompts = {}

    def _prompt(self, lang):
        if lang not in self.prompts:
            c = self.m.create_voice_clone_prompt
            self.prompts[lang] = {"en": lambda: c(ref_audio=str(self.AIDEN), ref_text=self.AIDEN_TEXT),
                                  "fr": lambda: c(ref_audio=str(self.AIDEN), x_vector_only_mode=True),
                                  "zh": lambda: c(ref_audio=str(ZH_REF), ref_text=ZH_REF_TEXT)}[lang]()
        return self.prompts[lang]

    GOOD_TAIL = 0.75   # tail_voicing that needs no further take

    def make_batch(self, lang, texts, wavs):
        """One take of every line, then again only for the lines whose ending is not good yet (one take at a time in GPU memory)."""
        import soundfile as sf
        import torch
        best, todo = {}, list(range(len(texts)))
        for take in range(self.TAKES[lang]):
            with torch.inference_mode():
                out, sr = self.m.generate_voice_clone(text=[texts[i] for i in todo], language=QWEN_LANG[lang],
                                                      voice_clone_prompt=self._prompt(lang), **self.SAMPLING.get(lang, {}))
            for i, w in zip(list(todo), out):
                tmp = Path(str(wavs[i]) + ".take.wav"); sf.write(tmp, w, sr)
                v = 1.0 if lang == "zh" else tail_voicing(tmp)   # noisy for Mandarin
                if ends_abruptly(w, sr):
                    v -= 0.5
                if v > best.get(i, -1.0):
                    best[i] = v; tmp.replace(wavs[i])
                else:
                    tmp.unlink()
                if v >= self.GOOD_TAIL:
                    todo.remove(i)
            if not todo:
                break

    def make(self, lang, text, wav: Path):
        self.make_batch(lang, [text], [wav])


class QwenClone(Batched):
    """Every language in the voice actor's voice (Qwen3-TTS 1.7B Base, local GPU). The takes are trimmed and slowed to
    90 % (<lang>_ref.wav). en = full clone of a brightened take (+1 semitone, a little treble) with freer sampling, so it
    sounds livelier than the flat read; fr/zh = timbre only (x-vector), so the model's own accent and pacing replace the
    take's (the actor's French accent and fast Chinese read came out harsh)."""
    def __init__(self):
        import torch
        from qwen_tts import Qwen3TTSModel
        self.m = Qwen3TTSModel.from_pretrained("Qwen/Qwen3-TTS-12Hz-1.7B-Base", device_map="cuda:0",
                                               dtype=torch.bfloat16, attn_implementation="sdpa")
        self.prompts = {}

    @staticmethod
    def _prepare(lang):
        raw, ref, bright = REF_DIR / f"{lang}_raw.mp3", REF_DIR / f"{lang}_ref.wav", REF_DIR / f"{lang}_ref_bright.wav"
        if not raw.exists() and not ref.exists():
            sys.exit(f"{lang}: no reference take ({raw})")
        trim = ("silenceremove=start_periods=1:start_threshold=-40dB,areverse,"
                "silenceremove=start_periods=1:start_threshold=-40dB,areverse")
        if not ref.exists():
            subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(raw), "-af",
                            trim + ",atempo=0.9,loudnorm=I=-18:TP=-2", "-ac", "1", "-ar", "24000", str(ref)], check=True)
        if lang == "en" and not bright.exists():
            subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(ref), "-af",
                            "rubberband=pitch=1.06:formant=preserved,treble=g=3:f=3000", "-ac", "1", "-ar", "24000",
                            str(bright)], check=True)
        return bright if lang == "en" else ref

    def _prompt(self, lang):
        if lang not in self.prompts:
            ref = self._prepare(REF_SOURCE.get(lang, lang))   # en -> the brightened take
            self.prompts[lang] = (self.m.create_voice_clone_prompt(ref_audio=str(ref), ref_text=REF_TEXT[lang])
                                  if lang == "en" else
                                  self.m.create_voice_clone_prompt(ref_audio=str(ref), x_vector_only_mode=True))
        return self.prompts[lang]

    def make_batch(self, lang, texts, wavs):
        import soundfile as sf
        extra = dict(temperature=1.05, subtalker_temperature=1.0) if lang == "en" else {}
        out, sr = self.m.generate_voice_clone(text=list(texts), language=QWEN_LANG[lang],
                                              voice_clone_prompt=self._prompt(lang), **extra)
        for w, path in zip(out, wavs):
            sf.write(path, w, sr)

    def make(self, lang, text, wav: Path):
        self.make_batch(lang, [text], [wav])

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--lang", default="en,fr,zh-Hans")
    ap.add_argument("--keys", default="", help="comma-separated key prefixes")
    ap.add_argument("--limit", type=int, default=0, help="max new clips per language")
    ap.add_argument("--engine", default="preset", choices=["preset", "clone", "legacy"],
                    help="preset = Qwen3-TTS preset voices (QwenPreset); clone = the voice actor's cloned voice; legacy = Kokoro en/fr + designed zh voice")
    ap.add_argument("--zh-engine", default="local", choices=["local", "space"], help="legacy only")
    ap.add_argument("--force", action="store_true")
    ap.add_argument("--batch", type=int, default=8, help="lines per GPU batch (clone engine); lower it if VRAM runs out")
    ap.add_argument("--redo-before", default="", help="resume a stopped --force run: remake clips older than this "
                    "time (YYYY-MM-DD HH:MM, local), keep newer ones")
    ap.add_argument("--no-prune", action="store_true")
    a = ap.parse_args()
    langs = a.lang.split(",")
    prefixes = tuple(p for p in a.keys.split(",") if p)
    redo_before = time.mktime(time.strptime(a.redo_before, "%Y-%m-%d %H:%M")) if a.redo_before else 0

    want = {}  # (lang, id) -> (key, text)
    for key, lang, text in rows():
        if not text.strip() or "{" in text or key.startswith(SKIP_PREFIXES) or SKIP_KEY.search(key) or key in NOT_SPOKEN:
            continue
        if prefixes and not key.startswith(prefixes):
            continue
        want.setdefault((lang, fnv1a(text)), (key, text))

    engines, made, jobs = {}, {}, {}
    for (lang, cid), (key, text) in want.items():
        if lang not in langs:
            continue
        ogg = OUT / lang / f"{cid}.ogg"
        if ogg.exists() and not a.force and not (redo_before and ogg.stat().st_mtime < redo_before):
            continue
        if a.limit and len(jobs.get(lang, [])) >= a.limit:
            continue
        jobs.setdefault(lang, []).append((cid, key, spoken(text, lang), ogg))

    with tempfile.TemporaryDirectory() as tmp:
        for lang, todo in jobs.items():
            kind = a.engine if a.engine != "legacy" else ("zh" if lang == "zh-Hans" else "kokoro")
            if kind not in engines:
                engines[kind] = (QwenPreset() if kind == "preset" else QwenClone() if kind == "clone" else
                                 (QwenLocal() if a.zh_engine == "local" else Qwen()) if kind == "zh" else Kokoro())
            eng = engines[kind]
            # similar lengths per batch, so short lines don't wait on padding behind long ones
            todo.sort(key=lambda j: len(j[2]))
            size = a.batch if hasattr(eng, "make_fit") else 1
            i = 0
            while i < len(todo):
                chunk = todo[i:i + size]
                i += len(chunk)
                wavs = [Path(tmp) / f"{cid}.wav" for cid, _, _, _ in chunk]
                if hasattr(eng, "make_fit"):
                    size = eng.make_fit(LANGS[lang], [t for _, _, t, _ in chunk], wavs)   # keep a size that fit
                else:
                    eng.make(LANGS[lang], chunk[0][2], wavs[0])
                for (cid, key, text, ogg), wav in zip(chunk, wavs):
                    to_ogg(wav, ogg)
                    made[lang] = made.get(lang, 0) + 1
                    print(f"{lang} {cid} {key}: {text[:60]}", flush=True)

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
    # the instructor's mouth follows the clips: their mouth tracks
    subprocess.run([sys.executable, str(HERE / "mouth_tracks.py")], check=True)
    print("done:", made or "nothing new")


if __name__ == "__main__":
    main()
