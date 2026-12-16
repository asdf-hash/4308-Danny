# Voice clips

`generate.py` makes the pre-recorded lines in `Assets/Personal/Resources/SkiSafe/Voice/<lang>/<id>.ogg`
(id = FNV-1a 32 of the line text, same as `SkiSafe.VoiceClips.Id`). Lines without a clip use device TTS.

- en: Kokoro-82M `am_echo`, fr: Kokoro-82M `ff_siwis` (Apache-2.0, hexgrad/Kokoro-82M), run locally.
- zh-Hans: Qwen3-TTS (Apache-2.0) via the `Qwen/Qwen3-TTS` HF space: voice designed once (`zh_ref.wav`),
  every line cloned from it. Needs a Hugging Face login for ZeroGPU quota: `.venv/bin/hf auth login`.

Setup (Python 3.12; 3.14 can't build spaCy):
    pip install uv && uv venv --python 3.12 .venv && uv pip install --python .venv/bin/python kokoro soundfile gradio_client pip
Run after every `strings.csv` edit (resumes, skips existing, prunes orphans):
    .venv/bin/python -I generate.py            # all languages
    .venv/bin/python -I generate.py --lang zh-Hans --limit 5
