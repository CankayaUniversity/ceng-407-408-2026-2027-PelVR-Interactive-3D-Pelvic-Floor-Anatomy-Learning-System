"""İnternet varken hızlı/doğal servisler: Groq (cevap, konuşma tanıma) ve Edge-TTS (ses).

Her fonksiyon başarısız olursa None döner ve çağıran yerel sisteme geçer. Hata veren servis bir
süre denenmez; böylece internet yokken her soruda zaman aşımı beklenmez.
Tamamen yerel çalışmak için: PELVR_OFFLINE=1
"""
import asyncio
import os
import time
from pathlib import Path

from dotenv import load_dotenv

load_dotenv(Path(__file__).with_name(".env"))

OFFLINE = os.getenv("PELVR_OFFLINE", "0") == "1"
# Ücretsiz Groq hesabında her modelin dakikalık limiti ayrıdır; biri dolunca sıradaki kullanılır.
CHAT_MODELS = os.getenv(
    "PELVR_GROQ_MODELS", "openai/gpt-oss-120b,qwen/qwen3.8-27b,openai/gpt-oss-20b"
).split(",")
STT_MODEL = "whisper-large-v3-turbo"
VOICES = {"tr": "tr-TR-EmelNeural", "en": "en-US-AvaNeural", "pt": "pt-BR-FranciscaNeural"}

_paused_until: dict[str, float] = {}
_client = None


def _available(service: str) -> bool:
    return not OFFLINE and time.monotonic() >= _paused_until.get(service, 0)


def _pause(service: str, error: Exception, seconds: float = 60) -> None:
    response = getattr(error, "response", None)
    if response is not None and response.status_code == 429:
        try:
            seconds = min(float(response.headers.get("retry-after", 20)), 600)
        except ValueError:
            seconds = 20
    _paused_until[service] = time.monotonic() + seconds
    print(f"UYARI: {service} {seconds:.0f} sn devre dışı -> {type(error).__name__}: {str(error)[:160]}")


def _groq():
    global _client
    if _client is None and os.getenv("GROQ_API_KEY"):
        from groq import Groq

        _client = Groq(api_key=os.environ["GROQ_API_KEY"], timeout=8, max_retries=0)
    return _client


def cloud_ready() -> bool:
    try:
        return _groq() is not None and any(_available(model) for model in CHAT_MODELS)
    except ImportError:
        return False


def chat(system: str, user: str, as_json: bool = False, max_tokens: int = 400) -> tuple[str, str] | None:
    """(metin, model) veya None."""
    if not cloud_ready():
        return None
    for model in CHAT_MODELS:
        if not _available(model):
            continue
        try:
            options = {"response_format": {"type": "json_object"}} if as_json else {}
            options["reasoning_effort"] = "low" if "gpt-oss" in model else "none"
            response = _groq().chat.completions.create(
                model=model,
                temperature=0,
                max_completion_tokens=max_tokens + 500,  # gpt-oss kısa bir düşünme payı da harcar
                messages=[{"role": "system", "content": system}, {"role": "user", "content": user}],
                **options,
            )
            text = (response.choices[0].message.content or "").strip()
            if text and response.choices[0].finish_reason == "stop":
                return text, model
        except Exception as error:
            _pause(model, error)
            if type(error).__name__ in ("APIConnectionError", "APITimeoutError", "AuthenticationError"):
                for other in CHAT_MODELS:  # İnternet/anahtar sorunu bütün modeller için geçerli
                    _paused_until[other] = _paused_until[model]
                return None
    return None


def transcribe(audio: bytes, language: str, prompt: str) -> str | None:
    if not _available("groq-stt"):
        return None
    try:
        if _groq() is None:
            return None
        extension = "wav" if audio[:4] == b"RIFF" else "webm" if audio[:4] == b"\x1aE\xdf\xa3" else "mp4"
        result = _groq().audio.transcriptions.create(
            model=STT_MODEL, file=(f"question.{extension}", audio), language=language, prompt=prompt, temperature=0
        )
        return result.text.strip()
    except Exception as error:
        _pause("groq-stt", error)
        return None


async def speech_stream(text: str, language: str):
    """Doğal sesli MP3 parçaları (ilk parça hazır olunca döner) veya None."""
    if not _available("edge-tts"):
        return None
    try:
        import edge_tts

        source = edge_tts.Communicate(text, VOICES[language]).stream()

        async def audio():
            async for chunk in source:
                if chunk["type"] == "audio":
                    yield chunk["data"]

        chunks = audio()
        first = await asyncio.wait_for(anext(chunks), timeout=5)
    except Exception as error:
        _pause("edge-tts", error)
        return None

    async def stream():
        yield first
        try:
            async for data in chunks:
                yield data
        except Exception as error:  # Ses yarıda kaldı; sonraki istek yerel sese gider
            _pause("edge-tts", error)

    return stream()
