"""PelVR asistanı: İngilizce JSON dataset ile TR / EN / PT soru-cevap.

İnternet varsa Groq + Edge-TTS, yoksa Ollama + Whisper + Piper kullanılır.

    .venv\\Scripts\\python local_rag_server.py   ->  http://127.0.0.1:8000
"""
import ctypes
import io
import json
import os
import re
import threading
from contextlib import asynccontextmanager
from pathlib import Path
from typing import Literal

# scikit-learn yüklenmeden önce: OpenBLAS iş parçacıkları ~450 MB boşuna ayırıyor.
os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")

import requests
from fastapi import FastAPI, File, Form, HTTPException, Query, UploadFile
from fastapi.concurrency import run_in_threadpool
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import FileResponse, Response, StreamingResponse
from pydantic import BaseModel, Field
from sklearn.feature_extraction.text import TfidfVectorizer
from sklearn.metrics.pairwise import cosine_similarity

import local_speech
import online_services
from medical_glossary import english_terms_in, fold, terminology_for

# --- AYARLAR ---
DATA_DIR = Path(__file__).resolve().parent
JSON_FILES = [
    "pelvis_dataset.json",
    "pelvis_dataset2.json",
    "pelvis_dataset3.json",
    "pelvis_dataset4.json",
    "pelvis_dataset5.json",  # Doğum eylemi ders sunumları (PDF)
    "pelvis_dataset6.json",  # Kenhub özet tabloları
]

# "localhost" Windows'ta önce IPv6 dener ve her isteğe ~2 sn ekler; 127.0.0.1 kullanın.
OLLAMA_BASE = os.getenv("PELVR_OLLAMA_URL", "http://127.0.0.1:11434")

MODEL_PROFILES = {
    "multilingual": "gemma3:4b",   # TR/EN/PT demo
    "light": "qwen2.5:3b",         # Yalnızca İngilizce için yeterli; Türkçesi güvenilir değil
    "ultra_light": "qwen2.5:1.5b",
    "heavy": "qwen2.5:7b",
}
DEFAULT_PROFILE = os.getenv("PELVR_PROFILE", "multilingual")

Language = Literal["tr", "en", "pt"]
LANGUAGE_NAMES = {"tr": "Turkish", "en": "English", "pt": "Brazilian Portuguese"}
NOT_COVERED = {
    "tr": "Bu konu onaylı ders materyallerinde yer almıyor.",
    "en": "This topic is not covered in the approved course materials.",
    "pt": "Este tema não é abordado nos materiais aprovados do curso.",
}
SOURCE_LABELS = {
    "muscles-of-the-pelvic-floor": "Kenhub – Muscles of the pelvic floor",
    "library/anatomy/the-pelvis": "Kenhub – The pelvis",
    "Physiopedia": "Physiopedia – Pelvic Floor Anatomy",
    "Solace": "Solace – Pelvic floor muscles",
}
MIN_SIMILARITY = 0.05
# İlaç/doz soruları modele bırakılmaz: asistan kişisel tedavi önermemeli.
MEDICATION = re.compile(r"\b(drugs?|medications?|medicines?|remed(y|ies)|pills?|dos(e|es|age)|prescri\w+)\b", re.I)
NUM_CTX = 3072
MIN_FREE_GB = 0.7  # Altında model yenilenir (~15 sn); yüksek tutulursa her soruda tetiklenir
# Ollama 4 GB'lık kartta modelin bir kısmını CPU'da bırakıyor (~9 token/sn). Tüm katmanları
# GPU'ya zorlamak ~33 token/sn veriyor. Sığmayan makinede: PELVR_NUM_GPU=auto
NUM_GPU = os.getenv("PELVR_NUM_GPU", "99")



@asynccontextmanager
async def lifespan(_: FastAPI):
    # Ses modelleri, dil modeli belleği doldurmadan önce yerini alsın.
    threading.Thread(target=local_speech.preload, daemon=True).start()
    yield


app = FastAPI(title="PelVR Offline JSON + Ollama RAG API", lifespan=lifespan)
app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_methods=["*"],
    allow_headers=["*"],
)

# --- JSON VERİLERİNİ BELLEĞE YÜKLE (ChromaDB'siz hafif yapı) ---
knowledge_base = []
for file_name in JSON_FILES:
    file_path = DATA_DIR / file_name
    if file_path.exists():
        knowledge_base.extend(json.loads(file_path.read_text(encoding="utf-8")))
    else:
        print(f"UYARI: {file_name} bulunamadı.")
if not knowledge_base:
    raise RuntimeError("Hiçbir JSON veri dosyası yüklenemedi!")

# Quiz reklamı, kaynakça ve menü paragrafları cevap içermez ama aramada öne çıkıyor.
# JSON dosyaları değişmez; yalnızca bellekteki kopyadan bu paragraflar çıkarılır.
BOILERPLATE = re.compile(
    r"want to learn more|\bquiz|video tutorial|study units|Kenhub cut|prefer to learn|Reviewer:"
    r"|\(\d{4}\)\. |^Functions Weight-bearing|^Clinical relations Pelvic|^Weight-bearing and ambulation$"
    r"|^Blood supply and innervation of the pelvis Arterial|^Greater pelvis .* Pelvic diameters$|^Hip bone anatomy"
    r"| - (Liene Znotina|Yousun Koh)$",
    re.I,
)


def clean_chunk(item: dict) -> dict | None:
    paragraphs = [p.strip() for p in re.split(r"\n\s*\n", item["content"])]
    text = "\n\n".join(p for p in paragraphs if p and not BOILERPLATE.search(p))
    return {**item, "content": text} if len(text) >= 60 else None


knowledge_base = [cleaned for item in knowledge_base if (cleaned := clean_chunk(item))]

vectorizer = TfidfVectorizer(stop_words="english", sublinear_tf=True, ngram_range=(1, 2))
tfidf_matrix = vectorizer.fit_transform(item["content"] for item in knowledge_base)


class QuestionRequest(BaseModel):
    question: str = Field(max_length=1000)
    top_k: int = Field(default=4, ge=1, le=6)
    language: Language | None = None  # Verilmezse sorudan tahmin edilir
    profile: str = DEFAULT_PROFILE


class Evidence(BaseModel):
    source: str
    text: str


class AnswerResponse(BaseModel):
    answer: str
    sources: list[str]
    model_used: str
    language: Language
    covered: bool
    evidence: list[Evidence] = []


answer_cache: dict[tuple, AnswerResponse] = {}


def source_label(source: str) -> str:
    return next((label for key, label in SOURCE_LABELS.items() if key in source), source)


def detect_language(question: str) -> Language:
    lowered = question.replace("I", "ı").replace("İ", "i").lower()
    tokens = set(re.findall(r"\w+", lowered))
    if re.search(r"[ğışİ]", lowered.replace("ı", "")) or tokens & {
        "nedir", "nelerdir", "nasıl", "nasil", "hangi", "kaç", "kac", "nerede", "neden",
        "için", "icin", "neresidir", "vardır", "vardir", "midir", "açıkla", "acikla", "anlat", "pelvik", "kasları", "kaslari",
    }:
        return "tr"
    if re.search(r"[ãõáéíóúâêô]", lowered) or tokens & {
        "que", "qual", "quais", "como", "onde", "quantos", "quantas", "são", "sao",
        "músculos", "musculos", "assoalho", "pelve", "explique",
    }:
        return "pt"
    return "en"


def retrieve_from_json(query: str, top_k: int) -> list[dict]:
    """En alakalı parçalar; dataset 1 ve 3'te tekrar eden metinler bir kez alınır."""
    scores = cosine_similarity(vectorizer.transform([query]), tfidf_matrix).flatten()
    chosen: list[int] = []
    for index in scores.argsort()[::-1]:
        if scores[index] <= MIN_SIMILARITY or len(chosen) == top_k:
            break
        if chosen and cosine_similarity(tfidf_matrix[index], tfidf_matrix[chosen]).max() > 0.8:
            continue
        chosen.append(int(index))
    # Metindeki sıra korunur: tanım, alt türlerden ve ayrıntılardan önce okunur.
    return [knowledge_base[i] for i in sorted(chosen)]


def free_commit_gb() -> float:
    """Windows'ta ayrılabilir bellek (RAM + sayfa dosyası); başka sistemde sınırsız sayılır."""
    if os.name != "nt":
        return float("inf")

    class Status(ctypes.Structure):
        _fields_ = [("length", ctypes.c_ulong), ("load", ctypes.c_ulong)] + [
            (name, ctypes.c_ulonglong)
            for name in ("phys", "phys_free", "commit", "commit_free", "virt", "virt_free", "ext")
        ]

    status = Status(length=ctypes.sizeof(Status))
    ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(status))
    return status.commit_free / 1024**3


def release_model_if_memory_low(model: str) -> None:
    """Ollama her yeni soruda önbellek biriktirir (12 GB'ı aştığı görüldü); azalınca modeli yeniler."""
    if free_commit_gb() < MIN_FREE_GB:
        print("Bellek azaldı, model yeniden yükleniyor (~15 sn).")
        try:
            requests.post(f"{OLLAMA_BASE}/api/generate", json={"model": model, "keep_alive": 0}, timeout=30)
        except requests.RequestException as error:
            print(f"UYARI: model boşaltılamadı: {error}")


def ollama_chat(model: str, system: str, user: str, schema: dict | None = None, max_tokens: int = 400) -> str:
    options = {"temperature": 0, "num_ctx": NUM_CTX, "num_predict": max_tokens}
    if NUM_GPU != "auto":
        options["num_gpu"] = int(NUM_GPU)
    payload = {
        "model": model,
        "stream": False,
        "keep_alive": "30m",
        "options": options,
        "messages": [{"role": "system", "content": system}, {"role": "user", "content": user}],
    }
    if schema:
        payload["format"] = schema
    try:
        response = requests.post(f"{OLLAMA_BASE}/api/chat", json=payload, timeout=120)
        if response.status_code == 500 and "repeat" in response.text:
            options.update(temperature=0.3, repeat_penalty=1.15)
            response = requests.post(f"{OLLAMA_BASE}/api/chat", json=payload, timeout=120)
        response.raise_for_status()
        return response.json()["message"]["content"].strip()
    except requests.RequestException as error:
        raise HTTPException(503, f"Ollama ({model}): {error}") from error
    except (ValueError, KeyError) as error:
        raise HTTPException(502, "Ollama: invalid response") from error


_used = threading.local()  # Bu istekte hangi modellerin cevap verdiği


def chat(model: str, system: str, user: str, schema: dict | None = None, max_tokens: int = 400) -> str:
    """Önce bulut; internet yoksa, limit dolduysa veya hata olursa yerel Ollama."""
    result = online_services.chat(system, user, as_json=schema is not None, max_tokens=max_tokens)
    if result is None:
        release_model_if_memory_low(model)
        result = ollama_chat(model, system, user, schema, max_tokens), model
    text, used = result
    if used not in _used.models:
        _used.models.append(used)
    return text


def chat_json(*args, **kwargs) -> dict:
    try:
        return json.loads(chat(*args, **kwargs))
    except json.JSONDecodeError as error:  # num_predict sınırında kesilmiş cevap
        raise HTTPException(502, "Ollama: incomplete response") from error


def translate_query_for_retrieval(query: str, model: str, hints: list[str]) -> str:
    system = (
        "Translate the student's pelvic-anatomy question into English for document search. "
        "Keep it a complete question with its question word (which, what, how, how many, why). "
        "Do not answer it. Return only the English question."
    )
    if hints:
        system += " It mentions these terms: " + ", ".join(hints) + "."
    return chat(model, system, query, max_tokens=80)


CHECK_SCHEMA = {
    "type": "object",
    "properties": {"supported": {"type": "boolean"}},
    "required": ["supported"],
}


def tutor_system(context: str) -> str:
    """Cevap ve kontrol çağrılarında aynı önek: Ollama bağlamı ikinci kez işlemez."""
    return (
        "You work for an anatomy course for nursing and midwifery students. "
        "The approved course context below is your only source of facts. "
        "Never add outside knowledge and never guess.\n\nContext:\n" + context
    )


def generate_answer(question: str, context: str, model: str) -> str | None:
    """Bağlama dayalı İngilizce cevap; bağlamda cevap yoksa None."""
    user = (
        f"Question: {question}\n\n"
        "If the context does not answer the question, or the question asks for a personal diagnosis, medication "
        "or dose, reply with exactly NOT_COVERED. "
        "Otherwise answer in 1-3 short, simple sentences, staying close to the wording "
        "of the context. "
        "State only what answers this exact question; leave out side topics. "
        "Never present a fact about one subtype or example as the definition of the whole. "
        "Do not mention the context. Plain text, no markdown."
    )
    # JSON şeması kullanılmaz: gemma3 bazı sorularda şemayla tekrar döngüsüne giriyor.
    answer = chat(model, tutor_system(context), user, max_tokens=250)
    return None if not answer or "NOT_COVERED" in answer.upper().replace(" ", "_") else answer


def translate_answer(answer: str, language: Language, model: str) -> str:
    name = LANGUAGE_NAMES[language]
    system = (
        f"You are a medical translator. Translate the anatomy text into natural, correct {name} for nursing students. "
        "Keep every fact and number, add nothing, leave nothing out. Return only the translation."
    )
    terms = terminology_for(answer, language)
    if terms:
        system += f" Use these terms, inflected as needed: {terms}."
    return chat(model, system, answer, max_tokens=400)


def is_supported(answer: str, english_question: str, context: str, model: str) -> bool:
    """İkinci kontrol: cevaptaki sayılar bağlamda olmalı ve model iddiaları onaylamalı."""
    if set(re.findall(r"\d+", answer)) - set(re.findall(r"\d+", context + english_question)) - {
        str(n) for n, word in enumerate(
            "zero one two three four five six seven eight nine ten".split())
        if re.search(rf"\b{word}\b", fold(context))
    }:
        return False
    user = (
        f"Question: {english_question}\nProposed answer: {answer}\n\n"
        "Check this answer against the context. Set supported to false if it contradicts the context, "
        "states a fact that is not in it, or does not address the question. Otherwise set supported to true. "
        'Reply as JSON: {"supported": true} or {"supported": false}.'
    )
    return bool(chat_json(model, tutor_system(context), user, CHECK_SCHEMA, 20).get("supported"))


@app.get("/", include_in_schema=False)
def demo_page():
    return FileResponse(DATA_DIR / "presentation_demo.html", headers={"Cache-Control": "no-cache"})


@app.get("/health")
def health():
    model = MODEL_PROFILES.get(DEFAULT_PROFILE, DEFAULT_PROFILE)
    try:
        tags = requests.get(f"{OLLAMA_BASE}/api/tags", timeout=3).json().get("models", [])
        ready = any(tag["name"] == model for tag in tags)
    except (requests.RequestException, ValueError):
        ready = False
    return {
        "model": model,
        "model_ready": ready,
        "chunks": len(knowledge_base),
        "cloud": online_services.cloud_ready(),
        "stt": local_speech.stt_available(),
        "tts": local_speech.tts_languages(),
    }


# Uç noktalar bilerek "def": FastAPI bunları thread'de çalıştırır, uzun model çağrısı sunucuyu kilitlemez.
@app.post("/ask", response_model=AnswerResponse)
def ask_pelvr(req: QuestionRequest):
    question = re.sub(r"\s+", " ", req.question).strip()
    if not question:
        raise HTTPException(400, "Question is empty.")
    language = req.language or detect_language(question)
    model = MODEL_PROFILES.get(req.profile, MODEL_PROFILES["multilingual"])

    _used.models = []
    cache_key = (language, question.lower(), req.top_k, model)
    if cache_key in answer_cache:
        return answer_cache[cache_key]

    # Dataset İngilizce: soru İngilizceye çevrilir, sözlükteki terimler sorguya eklenir.
    asked_in = detect_language(question)
    if language == "en" and asked_in == "en":
        english_question, query = question, question
    else:
        source_language = asked_in if language == "en" else language
        hints = english_terms_in(question, source_language)
        english_question = translate_query_for_retrieval(question, model, hints)
        query = " ".join([english_question, *hints])

    chunks = [] if MEDICATION.search(english_question) else retrieve_from_json(query, req.top_k)
    context = "\n\n---\n\n".join(chunk["content"] for chunk in chunks)
    answer = generate_answer(english_question, context, model) if chunks else None
    if answer and not is_supported(answer, english_question, context, model):
        print(f"Desteklenmeyen cevap elendi [{language}] {question!r}: {answer!r}")
        answer = None
    if answer and language != "en":
        answer = translate_answer(answer, language, model)

    if answer:
        evidence = [Evidence(source=source_label(c.get("source", "")), text=c["content"]) for c in chunks]
        response = AnswerResponse(
            answer=answer,
            sources=list(dict.fromkeys(e.source for e in evidence)),
            model_used=" + ".join(_used.models),
            language=language,
            covered=True,
            evidence=evidence,
        )
    else:
        response = AnswerResponse(
            answer=NOT_COVERED[language], sources=[], model_used=" + ".join(_used.models) or "-", language=language, covered=False
        )
    if len(answer_cache) >= 500:
        answer_cache.clear()
    answer_cache[cache_key] = response
    return response


@app.post("/stt")
def speech_to_text(audio: UploadFile = File(...), language: Language = Form("tr")):
    data = audio.file.read()
    text = online_services.transcribe(data, language, local_speech.PROMPTS[language])
    if text is not None:
        return {"text": text}
    if not local_speech.stt_available():
        raise HTTPException(503, "Whisper is not installed.")
    try:
        text = local_speech.transcribe(io.BytesIO(data), language)
    except Exception as error:
        raise HTTPException(400, f"Audio could not be decoded: {error}") from error
    return {"text": text}


# GET: tarayıcı sesi indirirken çalmaya başlayabilsin diye (metin yalnızca bu bilgisayardaki sunucuya gider).
@app.get("/tts")
async def text_to_speech(text: str = Query(min_length=1, max_length=3000), language: Language = "tr"):
    natural = await online_services.speech_stream(text, language)
    if natural:
        return StreamingResponse(natural, media_type="audio/mpeg")
    if language not in local_speech.tts_languages():
        raise HTTPException(503, f"No Piper voice installed for '{language}'.")
    audio = await run_in_threadpool(local_speech.synthesize, text, language)
    return Response(audio, media_type="audio/wav")


if __name__ == "__main__":
    import uvicorn

    uvicorn.run(app, host="127.0.0.1", port=int(os.getenv("PELVR_PORT", "8000")))
