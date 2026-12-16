import os
from pathlib import Path
import chromadb
from fastapi import FastAPI, HTTPException
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel
from google import genai
from google.genai import types
from dotenv import load_dotenv

# --- AYARLAR ---
load_dotenv(Path(__file__).with_name(".env"))
GEMINI_API_KEY = os.getenv("GEMINI_API_KEY")
if not GEMINI_API_KEY:
    raise RuntimeError("GEMINI_API_KEY is required; set it in the local .env file.")
DB_PATH = "./pelvis_chroma_db"
COLLECTION_NAME = "pelvis_anatomy"

app = FastAPI(title="PelVR Medical RAG API")

# Unity ve yerel istemcilerin erişebilmesi için CORS izni
app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_methods=["*"],
    allow_headers=["*"],
)

gemini_client = genai.Client(api_key=GEMINI_API_KEY)
chroma_client = chromadb.PersistentClient(path=DB_PATH)
collection = chroma_client.get_collection(name=COLLECTION_NAME)


class QuestionRequest(BaseModel):
    question: str
    top_k: int = 4  # 4 kaynak olduğu için en alakalı 4 parçayı çekelim


class AnswerResponse(BaseModel):
    answer: str
    sources: list[str]


@app.post("/ask", response_model=AnswerResponse)
async def ask_pelvr(req: QuestionRequest):
    if not req.question.strip():
        raise HTTPException(status_code=400, detail="Soru boş olamaz.")

    # 1. Soruyu vektöre çevir ve ChromaDB'de ara
    q_emb = gemini_client.models.embed_content(
        model="gemini-embedding-001",
        contents=req.question
    ).embeddings[0].values

    results = collection.query(
        query_embeddings=[q_emb],
        n_results=req.top_k
    )

    retrieved_docs = results["documents"][0]
    retrieved_metas = results["metadatas"][0]

    if not retrieved_docs:
        return AnswerResponse(
            answer="I could not find relevant information in the approved medical curriculum.",
            sources=[]
        )

    context_blocks = []
    unique_sources = []
    for doc, meta in zip(retrieved_docs, retrieved_metas):
        src = meta.get("source", "Unknown Source")
        context_blocks.append(f"[{src}]\n{doc}")
        if src not in unique_sources:
            unique_sources.append(src)

    context_text = "\n\n---\n\n".join(context_blocks)

    # 2. Halüsinasyonu engelleyen katı sistem talimatı
    system_instruction = (
        "You are an AI medical anatomy tutor inside a VR nursing and midwifery training simulation (PelVR). "
        "Answer the student's question STRICTLY using ONLY the provided medical context below. "
        "Do NOT use outside knowledge, do NOT guess, and do NOT hallucinate. "
        "If the answer is not explicitly contained in the context, state clearly: "
        "'This topic is not covered in the approved course materials.' "
        "Keep explanations clear, accurate, and concise (3-5 sentences) so they are easy to read in VR."
    )

    user_prompt = f"Approved Medical Context:\n{context_text}\n\nStudent Question: {req.question}"

    response = gemini_client.models.generate_content(
        model="gemini-3.8-flash",
        contents=user_prompt,
        config=types.GenerateContentConfig(
            system_instruction=system_instruction,
            temperature=0.1
        )
    )

    return AnswerResponse(
        answer=response.text.strip(),
        sources=unique_sources
    )