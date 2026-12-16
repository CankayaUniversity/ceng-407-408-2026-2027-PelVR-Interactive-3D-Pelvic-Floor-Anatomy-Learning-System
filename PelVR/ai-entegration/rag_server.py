import time
import os
from pathlib import Path
import chromadb
from fastapi import FastAPI, HTTPException
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel
from google import genai
from google.genai import types
from groq import Groq
from dotenv import load_dotenv

# --- AYARLAR ---
load_dotenv(Path(__file__).with_name(".env"))
GEMINI_API_KEY = os.getenv("GEMINI_API_KEY")
GROQ_API_KEY = os.getenv("GROQ_API_KEY")
if not GEMINI_API_KEY or not GROQ_API_KEY:
    raise RuntimeError("GEMINI_API_KEY and GROQ_API_KEY are required; set them in the local .env file.")

DB_PATH = "./pelvis_chroma_db"
COLLECTION_NAME = "pelvis_anatomy"

app = FastAPI(title="PelVR Resilient Medical RAG API")

app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_methods=["*"],
    allow_headers=["*"],
)

gemini_client = genai.Client(api_key=GEMINI_API_KEY)
groq_client = Groq(api_key=GROQ_API_KEY)

chroma_client = chromadb.PersistentClient(path=DB_PATH)
collection = chroma_client.get_collection(name=COLLECTION_NAME)


class QuestionRequest(BaseModel):
    question: str
    top_k: int = 4


class AnswerResponse(BaseModel):
    answer: str
    sources: list[str]
    model_used: str  # Hangi modelin cevap verdiğini görmek için


def generate_with_fallback(system_instruction: str, user_prompt: str) -> tuple[str, str]:
    """Önce güncel Gemini modellerini, ardından Groq hesabındaki aktif modelleri otomatik dener."""
    # 1. AŞAMA: Google Gemini Modelleri (Yoğunluğu en düşük olandan başlayarak)
    for gemini_model in [ "gemini-3.8-flash"]:
        try:
            response = gemini_client.models.generate_content(
                model=gemini_model,
                contents=user_prompt,
                config=types.GenerateContentConfig(
                    system_instruction=system_instruction,
                    temperature=0.1
                )
            )
            return response.text.strip(), f"Google ({gemini_model})"
        except Exception as e:
            print(f"UYARI: {gemini_model} atlandı -> {e}")

    # 2. AŞAMA: Groq Hesabındaki Aktif Modelleri Otomatik Bul ve Çalıştır
    try:
        # Hesabının erişebildiği tüm aktif modelleri Groq'tan canlı çek
        available_models = [
            m.id for m in groq_client.models.list().data
            if "whisper" not in m.id.lower() and "guard" not in m.id.lower()
        ]
        # Varsa Llama veya Qwen gibi büyük modelleri öne al
        preferred = [m for m in available_models if any(k in m.lower() for k in ["llama", "qwen", "gemma", "gpt"])]
        target_model = preferred[0] if preferred else available_models[0]

        chat_completion = groq_client.chat.completions.create(
            model=target_model,
            temperature=0.1,
            messages=[
                {"role": "system", "content": system_instruction},
                {"role": "user", "content": user_prompt}
            ]
        )
        return chat_completion.choices[0].message.content.strip(), f"Groq ({target_model})"
    except Exception as e:
        raise HTTPException(status_code=503, detail=f"Tüm yapay zeka servisleri şu an meşgul: {str(e)}")


@app.post("/ask", response_model=AnswerResponse)
async def ask_pelvr(req: QuestionRequest):
    if not req.question.strip():
        raise HTTPException(status_code=400, detail="Soru boş olamaz.")

    # Vektör araması (Embedding için 1 kez kısa retry ekli)
    q_emb = None
    for attempt in range(3):
        try:
            q_emb = gemini_client.models.embed_content(
                model="gemini-embedding-001",
                contents=req.question
            ).embeddings[0].values
            break
        except Exception:
            time.sleep(1)

    if q_emb is None:
        raise HTTPException(status_code=503, detail="Embedding servisi geçici olarak meşgul, lütfen tekrar deneyin.")

    results = collection.query(
        query_embeddings=[q_emb],
        n_results=req.top_k
    )

    retrieved_docs = results["documents"][0]
    retrieved_metas = results["metadatas"][0]

    if not retrieved_docs:
        return AnswerResponse(
            answer="I could not find relevant information in the approved medical curriculum.",
            sources=[],
            model_used="None"
        )

    context_blocks = []
    unique_sources = []
    for doc, meta in zip(retrieved_docs, retrieved_metas):
        src = meta.get("source", "Unknown Source")
        context_blocks.append(f"[{src}]\n{doc}")
        if src not in unique_sources:
            unique_sources.append(src)

    context_text = "\n\n---\n\n".join(context_blocks)

    system_instruction = (
        "You are an AI medical anatomy tutor inside a VR nursing and midwifery training simulation (PelVR). "
        "Answer the student's question STRICTLY using ONLY the provided medical context below. "
        "Do NOT use outside knowledge, do NOT guess, and do NOT hallucinate. "
        "If the answer is not explicitly contained in the context, state clearly: "
        "'This topic is not covered in the approved course materials.' "
        "Keep explanations clear, accurate, and concise (3-5 sentences) so they are easy to read in VR."
    )

    user_prompt = f"Approved Medical Context:\n{context_text}\n\nStudent Question: {req.question}"

    answer_text, model_name = generate_with_fallback(system_instruction, user_prompt)

    return AnswerResponse(
        answer=answer_text,
        sources=unique_sources,
        model_used=model_name
    )