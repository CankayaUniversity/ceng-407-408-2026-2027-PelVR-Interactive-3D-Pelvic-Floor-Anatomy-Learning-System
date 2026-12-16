import json
import os
from pathlib import Path
import re
import requests
from fastapi import FastAPI, HTTPException
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel
from sklearn.feature_extraction.text import TfidfVectorizer
from sklearn.metrics.pairwise import cosine_similarity

# --- AYARLAR ---
DATA_DIR = Path(__file__).resolve().parent
JSON_FILES = [
    "pelvis_dataset.json",
    "pelvis_dataset2.json",
    "pelvis_dataset3.json",
    "pelvis_dataset4.json"
]

OLLAMA_URL = "http://localhost:11434/api/chat"

# Kullanılabilir Model Profilleri (İstediğin zaman tek satırla değiştirebilirsin)
MODEL_PROFILES = {
    "light": "qwen2.5:3b",    # 8 GB RAM / Unity VR ile aynı anda kullanım için ideal
    "ultra_light": "qwen2.5:1.5b", # Çok düşük sistem yükü için
    "heavy": "qwen2.5:7b"     # Güçlü laboratuvar PC'si ve detaylı analiz için
}

DEFAULT_PROFILE = "light"  # Varsayılan olarak hafif Qwen 3B çalışır

app = FastAPI(title="PelVR Offline JSON + Qwen RAG API")

app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_methods=["*"],
    allow_headers=["*"],
)

# --- JSON VERİLERİNİ BELLEĞE YÜKLE (ChromaDB'siz Hafif Yapı) ---
knowledge_base = []
for file_name in JSON_FILES:
    file_path = DATA_DIR / file_name
    if os.path.exists(file_path):
        with open(file_path, "r", encoding="utf-8") as f:
            data = json.load(f)
            knowledge_base.extend(data)
            print(f"Yüklendi: {file_name} ({len(data)} parça)")
    else:
        print(f"UYARI: {file_name} bulunamadı.")

if not knowledge_base:
    raise RuntimeError("Hiçbir JSON veri dosyası yüklenemedi!")

# TF-IDF Vektörleştiriciyi hazırla (RAM dostu, milisaniyelik arama)
corpus = [item["content"] for item in knowledge_base]
vectorizer = TfidfVectorizer(stop_words="english")
tfidf_matrix = vectorizer.fit_transform(corpus)


class QuestionRequest(BaseModel):
    question: str
    top_k: int = 4
    profile: str = DEFAULT_PROFILE  # İstek atarken "light" veya "heavy" seçilebilir


class AnswerResponse(BaseModel):
    answer: str
    sources: list[str]
    model_used: str


def retrieve_from_json(query: str, top_k: int) -> list[dict]:
    """ChromaDB olmadan doğrudan JSON parçaları arasından en alakalıları bulur."""
    query_vec = vectorizer.transform([query])
    similarities = cosine_similarity(query_vec, tfidf_matrix).flatten()
    top_indices = similarities.argsort()[::-1][:top_k]

    results = []
    for idx in top_indices:
        if similarities[idx] > 0.05:  # Tamamen alakasız parçaları ele
            results.append(knowledge_base[idx])
    return results


def translate_query_for_retrieval(query: str, model: str) -> str:
    payload = {
        "model": model,
        "stream": False,
        "options": {"temperature": 0},
        "messages": [
            {
                "role": "system",
                "content": (
                    "Translate Turkish medical-anatomy questions into English for document search. "
                    "Glossary: pelvik taban = pelvic floor; kas = muscle; kasları = muscles; "
                    "rahim = uterus; mesane = bladder; vajina = vagina. "
                    "Preserve anatomical meaning; do not answer the question. "
                    "Return only the English translation."
                )
            },
            {"role": "user", "content": query}
        ]
    }

    try:
        res = requests.post(OLLAMA_URL, json=payload, timeout=60)
        res.raise_for_status()
    except requests.RequestException as e:
        raise HTTPException(
            status_code=503,
            detail=f"Ollama servisine bağlanılamadı ({model}). Hata: {e}"
        )

    try:
        response_data = res.json()
    except ValueError as e:
        raise HTTPException(status_code=502, detail="Ollama geçerli bir JSON yanıtı döndürmedi.") from e

    message = response_data.get("message") if isinstance(response_data, dict) else None
    translated_query = message.get("content") if isinstance(message, dict) else None
    if not isinstance(translated_query, str) or not translated_query.strip():
        raise HTTPException(status_code=502, detail="Ollama geçerli bir çeviri döndürmedi.")
    return translated_query.strip()


def is_turkish_question(question: str) -> bool:
    if any(character in question.casefold() for character in "çğıöşü"):
        return True

    tokens = set(re.findall(r"\w+", question.casefold()))
    turkish_tokens = {
        "açıkla", "anlat", "bulunur", "destekler", "görevleri", "hangi",
        "hangileri", "için", "işlevleri", "kaslari", "nedir", "nelerdir", "pelvik",
        "nasıl", "neden", "nerede", "oluşur", "yapar"
    }
    return bool(tokens & turkish_tokens)


@app.post("/ask", response_model=AnswerResponse)
async def ask_pelvr(req: QuestionRequest):
    if not req.question.strip():
        raise HTTPException(status_code=400, detail="Soru boş olamaz.")

    selected_model = MODEL_PROFILES.get(req.profile, MODEL_PROFILES[DEFAULT_PROFILE])

    # 1. Doğrudan JSON listesinden en alakalı parçaları çek
    matched_chunks = retrieve_from_json(req.question, req.top_k)
    if not matched_chunks and is_turkish_question(req.question):
        translated_query = translate_query_for_retrieval(req.question, selected_model)
        matched_chunks = retrieve_from_json(translated_query, req.top_k)

    if not matched_chunks:
        return AnswerResponse(
            answer=(
                "Bu konu onaylı ders materyallerinde yer almıyor."
                if is_turkish_question(req.question)
                else "This topic is not covered in the approved course materials."
            ),
            sources=[],
            model_used=selected_model
        )

    context_blocks = []
    unique_sources = []
    for item in matched_chunks:
        src = item.get("source", "Approved Course Material")
        context_blocks.append(f"[{src}]\n{item['content']}")
        if src not in unique_sources:
            unique_sources.append(src)

    context_text = "\n\n---\n\n".join(context_blocks)

    # 2. Lokal Qwen Modeline Gönder
    language_instruction = (
        "Answer in Turkish."
        if is_turkish_question(req.question)
        else "Answer in the same language as the student's question."
    )
    system_prompt = (
        "You are an AI medical anatomy tutor inside a VR nursing and midwifery training simulation (PelVR). "
        "Answer the student's question STRICTLY using ONLY the provided medical context below. "
        "Do NOT use outside knowledge, do NOT guess, and do NOT hallucinate. "
        "If the answer is not explicitly contained in the context, state clearly: "
        "'This topic is not covered in the approved course materials.' "
        f"{language_instruction} "
        "Keep explanations clear, accurate, and concise (3-5 sentences) so they are easy to read in VR."
    )

    user_prompt = f"Approved Medical Context:\n{context_text}\n\nStudent Question: {req.question}"

    payload = {
        "model": selected_model,
        "stream": False,
        "options": {
            "temperature": 0.1,
            "num_ctx": 2048  # 8 GB RAM'i yormamak için bağlam penceresini optimize et
        },
        "messages": [
            {"role": "system", "content": system_prompt},
            {"role": "user", "content": user_prompt}
        ]
    }

    try:
        res = requests.post(OLLAMA_URL, json=payload, timeout=60)
        res.raise_for_status()
        answer_text = res.json()["message"]["content"].strip()
    except requests.RequestException as e:
        raise HTTPException(
            status_code=503,
            detail=f"Ollama servisine bağlanılamadı ({selected_model}). Ollama'nın arka planda açık olduğundan emin olun. Hata: {e}"
        )

    return AnswerResponse(
        answer=answer_text,
        sources=unique_sources,
        model_used=selected_model
    )


if __name__ == "__main__":
    import uvicorn
    uvicorn.run("local_rag_server:app", host="127.0.0.1", port=8000, reload=True)
    