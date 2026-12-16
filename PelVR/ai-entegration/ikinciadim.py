
import json
import os
import time
from pathlib import Path
import chromadb
from google import genai
from google.genai.errors import ClientError
from dotenv import load_dotenv

# --- AYARLAR ---
load_dotenv(Path(__file__).with_name(".env"))
GEMINI_API_KEY = os.getenv("GEMINI_API_KEY")
if not GEMINI_API_KEY:
    raise RuntimeError("GEMINI_API_KEY is required; set it in the local .env file.")

JSON_FILES = [
    "pelvis_dataset.json",
    "pelvis_dataset2.json",
    "pelvis_dataset3.json",
    "pelvis_dataset4.json",


]

DB_PATH = "./pelvis_chroma_db"
COLLECTION_NAME = "pelvis_anatomy"

gemini_client = genai.Client(api_key=GEMINI_API_KEY)


def get_gemini_embeddings_safe(texts: list[str]) -> list[list[float]]:
    """Kota limitine takılmadan güvenli şekilde embedding alır; 429 alırsa bekleyip tekrar dener."""
    while True:
        try:
            response = gemini_client.models.embed_content(
                model="gemini-embedding-001",
                contents=texts
            )
            return [emb.values for emb in response.embeddings]
        except ClientError as e:
            if "429" in str(e) or "RESOURCE_EXHAUSTED" in str(e):
                print(" -> Ücretsiz kota sınırına yaklaşıldı, 30 saniye bekleniyor...")
                time.sleep(30)
            else:
                raise e


def main():
    client = chromadb.PersistentClient(path=DB_PATH)

    try:
        client.delete_collection(name=COLLECTION_NAME)
    except Exception:
        pass

    collection = client.create_collection(name=COLLECTION_NAME)
    total_added = 0

    for file_path in JSON_FILES:
        if not os.path.exists(file_path):
            print(f"UYARI: '{file_path}' bulunamadı, atlanıyor...")
            continue

        with open(file_path, "r", encoding="utf-8") as f:
            dataset = json.load(f)

        if not dataset:
            continue

        file_prefix = os.path.splitext(os.path.basename(file_path))[0]
        ids = [f"{file_prefix}_{item['id']}" for item in dataset]
        documents = [item["content"] for item in dataset]
        metadatas = [{"source": item["source"], "dataset_file": file_path} for item in dataset]

        # Dakikada 100 limitini aşmamak için 25'erli paketler halinde gönder
        batch_size = 25
        for i in range(0, len(documents), batch_size):
            batch_ids = ids[i:i + batch_size]
            batch_docs = documents[i:i + batch_size]
            batch_metas = metadatas[i:i + batch_size]

            print(f"'{file_path}' işleniyor ({i + 1}-{min(i + batch_size, len(documents))} / {len(documents)})...")
            batch_embeddings = get_gemini_embeddings_safe(batch_docs)

            collection.add(
                ids=batch_ids,
                documents=batch_docs,
                embeddings=batch_embeddings,
                metadatas=batch_metas
            )

            # Kota dolmaması için her paketten sonra 16 saniye nefes aldır
            time.sleep(16)

        total_added += len(dataset)
        print(f"-> '{file_path}' içinden toplam {len(dataset)} parça veritabanına eklendi.\n")

    print(f"İşlem tamam! Toplam {total_added} metin parçası '{DB_PATH}' içine gömüldü.")


if __name__ == "__main__":
    main()