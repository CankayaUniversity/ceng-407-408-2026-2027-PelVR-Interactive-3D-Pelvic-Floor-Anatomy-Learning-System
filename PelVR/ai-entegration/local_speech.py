"""İnternetsiz konuşma tanıma (faster-whisper) ve seslendirme (Piper).

Paketler veya modeller yoksa sunucu yine açılır; yalnızca ses özellikleri kapanır.
Sunucu açılışında preload() ile, aksi halde ilk kullanımda yüklenir.
"""
import importlib.util
import io
import os
import threading
import wave
from pathlib import Path

# MKL, Whisper için ~2 GB fazladan bellek ayırıyor; kapalıyken aynı model ~0,3 GB kullanır.
os.environ.setdefault("CT2_USE_MKL", "0")

MODELS_DIR = Path(__file__).resolve().parent / "models"
WHISPER_DIR = MODELS_DIR / "whisper-small"
VOICES = {
    "tr": MODELS_DIR / "piper" / "tr_TR-dfki-medium.onnx",
    "en": MODELS_DIR / "piper" / "en_US-lessac-medium.onnx",
    "pt": MODELS_DIR / "piper" / "pt_BR-faber-medium.onnx",
}
# Whisper'ın alan terimlerini doğru yazması için örnek cümleler.
PROMPTS = {
    "tr": "Pelvik taban, levator ani, sakrum, pudendal sinir ve Kegel egzersizleri hakkında bir soru.",
    "en": "A question about the pelvic floor, levator ani, sacrum, pudendal nerve and Kegel exercises.",
    "pt": "Uma pergunta sobre o assoalho pélvico, levantador do ânus, sacro, nervo pudendo e exercícios de Kegel.",
}

_lock = threading.Lock()
_whisper = None
_voices = {}


def stt_available() -> bool:
    return importlib.util.find_spec("faster_whisper") is not None and (WHISPER_DIR / "model.bin").exists()


def tts_languages() -> list[str]:
    if importlib.util.find_spec("piper") is None:
        return []
    return [language for language, path in VOICES.items() if path.exists()]


def _load_whisper():
    global _whisper
    if _whisper is None:
        from faster_whisper import WhisperModel

        _whisper = WhisperModel(str(WHISPER_DIR), device="cpu", compute_type="int8", cpu_threads=4)


def _load_voice(language: str):
    if language not in _voices:
        from piper import PiperVoice

        _voices[language] = PiperVoice.load(str(VOICES[language]))


def preload() -> None:
    try:
        with _lock:
            if stt_available():
                _load_whisper()
            for language in tts_languages():
                _load_voice(language)
        print("Ses modelleri hazır.")
    except Exception as error:
        print(f"UYARI: ses modelleri yüklenemedi: {error}")


def transcribe(audio, language: str) -> str:
    with _lock:
        _load_whisper()
        segments, _ = _whisper.transcribe(
            audio,
            language=language,
            initial_prompt=PROMPTS[language],
            vad_filter=True,  # Sessizlikte uydurma metin üretmesini önler
            beam_size=2,
            condition_on_previous_text=False,
        )
        return " ".join(segment.text.strip() for segment in segments).strip()


def synthesize(text: str, language: str) -> bytes:
    with _lock:
        _load_voice(language)
        buffer = io.BytesIO()
        with wave.open(buffer, "wb") as wav:
            _voices[language].synthesize_wav(text, wav)
        return buffer.getvalue()
