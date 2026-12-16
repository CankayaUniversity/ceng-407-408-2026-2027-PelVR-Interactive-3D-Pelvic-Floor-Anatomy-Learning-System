import json
import re
import requests
from bs4 import BeautifulSoup
from langchain_text_splitters import RecursiveCharacterTextSplitter

# --- AYARLAR ---
WEB_URLS = [
    "https://www.kenhub.com/en/library/anatomy/muscles-of-the-pelvic-floor",
    "https://www.kenhub.com/en/library/anatomy/the-pelvis",
    "https://www.physio-pedia.com/Pelvic_Floor_Anatomy", 
    "https://www.solaceforwomen.org/prevention/physical-health/pelvic-floor-anatomy"
]
OUTPUT_JSON = "pelvis_dataset2.json"

# Gerçek bir Chrome tarayıcısı gibi görünmek için başlık bilgisi (Bot korumasını aşar)
HEADERS = {
    "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36",
    "Accept-Language": "en-US,en;q=0.9,tr;q=0.8"
}


def fetch_and_clean_url(url: str) -> str:
    """Siteye tarayıcı gibi bağlanır, menü ve gereksiz etiketleri temizleyip ana metni döndürür."""
    try:
        response = requests.get(url, headers=HEADERS, timeout=15)
        response.raise_for_status()
    except requests.RequestException as e:
        print(f"HATA ({url}): Bağlantı sağlanamadı -> {e}")
        return ""

    soup = BeautifulSoup(response.content, "html.parser")

    # Metin dışı gürültü yaratan tüm etiketleri kaldır
    for tag in soup(["script", "style", "nav", "footer", "header", "aside", "form", "noscript"]):
        tag.decompose()

    # Ana içerik alanını bulmaya çalış (article veya main varsa öncelik ver)
    main_content = soup.find("article") or soup.find("main") or soup.body
    if not main_content:
        return ""

    # Paragrafları ve başlıkları satır sonlarıyla koruyarak al
    lines = []
    for element in main_content.find_all(["h1", "h2", "h3", "h4", "p", "li"]):
        text = element.get_text(separator=" ", strip=True)
        text = re.sub(r'\s+', ' ', text)
        if len(text) > 25:  # Çok kısa buton/menü kalıntılarını ele
            lines.append(text)

    return "\n\n".join(lines)


def main():
    all_data = []

    # Paragraf -> Satır -> Cümle -> Kelime sırasıyla akıllı bölme yapan LangChain aracı
    text_splitter = RecursiveCharacterTextSplitter(
        chunk_size=750,
        chunk_overlap=120,
        separators=["\n\n", "\n", ". ", "? ", "! ", " ", ""]
    )

    for url_idx, url in enumerate(WEB_URLS, start=1):
        print(f"İşleniyor ({url_idx}/{len(WEB_URLS)}): {url}")
        clean_text = fetch_and_clean_url(url)

        if not clean_text:
            print(f"UYARI: {url} adresinden metin alınamadı.")
            continue

        chunks = text_splitter.split_text(clean_text)
        print(f" -> {len(chunks)} adet temiz parça oluşturuldu.")

        for idx, chunk in enumerate(chunks, start=1):
            all_data.append({
                "id": f"web_{url_idx}_c{idx}",
                "source": f"Web Kaynağı {url_idx} ({url})",
                "content": chunk.strip()
            })

    with open(OUTPUT_JSON, "w", encoding="utf-8") as f:
        json.dump(all_data, f, ensure_ascii=False, indent=2)

    print(f"\nTamamlandı! Toplam {len(all_data)} parça '{OUTPUT_JSON}' dosyasına kaydedildi.")


if __name__ == "__main__":
    main()