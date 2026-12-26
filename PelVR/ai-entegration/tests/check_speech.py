"""Ses gidiş-dönüş kontrolü: Piper soruyu okur, Whisper yazıya döker (model gerekmez)."""
import io
import json
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
sys.stdout.reconfigure(encoding="utf-8")
import local_speech  # noqa: E402

questions = json.loads((ROOT / "tests" / "questions.json").read_text(encoding="utf-8"))[:6]
for language in ("tr", "en", "pt"):
    for q in questions:
        a = time.time()
        wav = local_speech.synthesize(q[language], language)
        b = time.time()
        text = local_speech.transcribe(io.BytesIO(wav), language)
        print(f"{language} tts {b - a:.1f}s stt {time.time() - b:.1f}s | {q[language]} -> {text}", flush=True)
silence = io.BytesIO()
import wave  # noqa: E402
with wave.open(silence, "wb") as w:
    w.setnchannels(1); w.setsampwidth(2); w.setframerate(16000); w.writeframes(b"\0\0" * 48000)
silence.seek(0)
print("sessizlik ->", repr(local_speech.transcribe(silence, "tr")))
