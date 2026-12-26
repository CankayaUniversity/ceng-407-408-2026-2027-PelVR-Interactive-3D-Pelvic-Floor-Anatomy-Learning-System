import asyncio
import base64
import os
import tempfile
from pathlib import Path

import httpx
from fastapi import FastAPI, File, Form, HTTPException, UploadFile
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import FileResponse
from pydantic import BaseModel

try:
    from faster_whisper import WhisperModel
except ImportError:
    WhisperModel = None

try:
    import edge_tts
except ImportError:
    edge_tts = None


RAG_URL = os.getenv("PELVR_RAG_URL", "http://127.0.0.1:8000/ask")
WHISPER_MODEL = os.getenv("PELVR_WHISPER_MODEL", "base")
WHISPER_DEVICE = os.getenv("PELVR_WHISPER_DEVICE", "cpu")

VOICE_MAP = {
    "tr": "tr-TR-EmelNeural",
    "en": "en-US-AriaNeural",
    "pt": "pt-BR-FranciscaNeural",
    "la": "it-IT-ElsaNeural",
}

app = FastAPI(title="PelVR Voice Pipeline Demo")
app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_methods=["*"],
    allow_headers=["*"],
)

stt_model = None


class VoiceTurnResponse(BaseModel):
    transcribed_question: str
    answer: str
    sources: list[str]
    model_used: str | None = None
    audio_base64: str


def get_stt_model():
    global stt_model
    if WhisperModel is None:
        raise RuntimeError("faster-whisper is not installed")
    if stt_model is None:
        stt_model = WhisperModel(
            WHISPER_MODEL,
            device=WHISPER_DEVICE,
            compute_type="int8",
        )
    return stt_model


@app.get("/health")
async def health():
    return {
        "status": "ok",
        "rag_url": RAG_URL,
        "whisper_model": WHISPER_MODEL,
        "edge_tts_available": edge_tts is not None,
    }


@app.post("/ask-voice")
async def ask_voice(
    audio: UploadFile = File(...),
    language: str = Form("en"),
):
    language = language.lower()
    if language not in {*VOICE_MAP, "la"}:
        raise HTTPException(status_code=400, detail="language must be tr, en, pt or la")

    with tempfile.NamedTemporaryFile(delete=False, suffix=".wav") as tmp:
        tmp.write(await audio.read())
        audio_path = tmp.name

    try:
        model = get_stt_model()
        whisper_language = None if language == "la" else language
        segments, _ = model.transcribe(audio_path, language=whisper_language)
        question = " ".join(segment.text for segment in segments).strip()
    finally:
        Path(audio_path).unlink(missing_ok=True)

    if not question:
        raise HTTPException(status_code=400, detail="Speech could not be transcribed")

    rag = await call_rag(question, language)
    return {
        "transcribed_question": question,
        "answer": rag["answer"],
        "sources": rag.get("sources", []),
        "model_used": rag.get("model_used"),
    }


async def call_rag(question: str, language: str) -> dict:
    payload = {"question": question}
    if language in {"tr", "en", "pt"}:
        payload["language"] = language
    async with httpx.AsyncClient(timeout=120) as client:
        try:
            response = await client.post(RAG_URL, json=payload)
            response.raise_for_status()
            return response.json()
        except (httpx.HTTPError, httpx.DecodingError) as exc:
            raise HTTPException(status_code=502, detail=f"RAG service unavailable: {exc}") from exc


@app.post("/tts")
async def generate_tts(text: str = Form(...), language: str = Form("en")):
    if edge_tts is None:
        raise HTTPException(status_code=503, detail="edge-tts is not installed")

    language = language.lower()
    voice = VOICE_MAP.get(language, VOICE_MAP["en"])
    output = tempfile.NamedTemporaryFile(delete=False, suffix=".mp3")
    output.close()
    communicate = edge_tts.Communicate(text, voice)
    await communicate.save(output.name)
    return FileResponse(output.name, media_type="audio/mpeg", filename="answer.mp3")


@app.post("/voice-turn", response_model=VoiceTurnResponse)
async def voice_turn(
    audio: UploadFile = File(...),
    language: str = Form("en"),
):
    language = language.lower()
    if language not in VOICE_MAP:
        raise HTTPException(status_code=400, detail="language must be tr, en, pt or la")
    if edge_tts is None:
        raise HTTPException(status_code=503, detail="edge-tts is not installed")

    with tempfile.NamedTemporaryFile(delete=False, suffix=".wav") as tmp:
        tmp.write(await audio.read())
        audio_path = tmp.name

    mp3_path = None
    try:
        model = get_stt_model()
        whisper_language = None if language == "la" else language
        segments, _ = model.transcribe(audio_path, language=whisper_language)
        question = " ".join(segment.text for segment in segments).strip()
        if not question:
            raise HTTPException(status_code=400, detail="Speech could not be transcribed")

        rag = await call_rag(question, language)
        answer = rag["answer"]

        mp3 = tempfile.NamedTemporaryFile(delete=False, suffix=".mp3")
        mp3.close()
        mp3_path = mp3.name
        await edge_tts.Communicate(answer, VOICE_MAP.get(language, VOICE_MAP["en"])).save(mp3_path)
        audio_bytes = Path(mp3_path).read_bytes()

        return VoiceTurnResponse(
            transcribed_question=question,
            answer=answer,
            sources=rag.get("sources", []),
            model_used=rag.get("model_used"),
            audio_base64=base64.b64encode(audio_bytes).decode("ascii"),
        )
    finally:
        Path(audio_path).unlink(missing_ok=True)
        if mp3_path:
            Path(mp3_path).unlink(missing_ok=True)


if __name__ == "__main__":
    import uvicorn

    uvicorn.run(app, host="0.0.0.0", port=8001)
