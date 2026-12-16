import json
import re
import trafilatura

# --- AYARLAR ---
WEB_URLS = [
    "https://www.kenhub.com/en/library/anatomy/muscles-of-the-pelvic-floor",
    "https://www.kenhub.com/en/library/anatomy/the-pelvis",
    "https://www.physio-pedia.com/Pelvic_Floor_Anatomy", 
    "https://www.solaceforwomen.org/prevention/physical-health/pelvic-floor-anatomy"
]
OUTPUT_JSON = "pelvis_dataset.json"

CHUNK_SIZE = 600   # Her metin parçasının ortalama karakter uzunluğu
OVERLAP = 100      # Bağlamın kopmaması için parçalar arası örtüşme


def clean_text(text: str) -> str:
    """Fazla boşlukları ve bozuk satır atlamalarını temizler."""
    text = re.sub(r'\s+', ' ', text)
    return text.strip()


def split_into_chunks(text: str, chunk_size: int = CHUNK_SIZE, overlap: int = OVERLAP) -> list[str]:
    """Metni cümle sonlarına dikkat ederek örtüşmeli parçalara böler."""
    text = clean_text(text)
    if len(text) <= chunk_size:
        return [text] if text else []

    chunks = []
    start = 0
    while start < len(text):
        end = start + chunk_size
        if end < len(text):
            last_period = text.rfind('.', start, end)
            if last_period != -1 and last_period > start + (chunk_size // 2):
                end = last_period + 1
            else:
                last_space = text.rfind(' ', start, end)
                if last_space != -1:
                    end = last_space

        chunk = text[start:end].strip()
        if len(chunk) > 40:
            chunks.append(chunk)

        start = end - overlap
        if start < 0:
            start = 0
        if end >= len(text):
            break

    return chunks


def main():
    all_data = []

    for url_idx, url in enumerate(WEB_URLS, start=1):
        print(f"Web sitesi çekiliyor ({url_idx}/{len(WEB_URLS)}): {url}")
        downloaded = trafilatura.fetch_url(url)
        
        if not downloaded:
            print(f"HATA: {url} adresine erişilemedi. (Bot koruması olabilir)")
            continue

        extracted_text = trafilatura.extract(downloaded, include_tables=True, include_comments=False)
        if not extracted_text:
            print(f"UYARI: {url} içeriği boş döndü.")
            continue

        chunks = split_into_chunks(extracted_text)
        for idx, chunk in enumerate(chunks, start=1):
            all_data.append({
                "id": f"web_{url_idx}_c{idx}",
                "source": f"Web Kaynağı {url_idx} ({url})",
                "content": chunk
            })

    with open(OUTPUT_JSON, "w", encoding="utf-8") as f:
        json.dump(all_data, f, ensure_ascii=False, indent=2)

    print(f"\nİşlem tamam! Toplam {len(all_data)} metin parçası '{OUTPUT_JSON}' dosyasına kaydedildi.")


if __name__ == "__main__":
    main()