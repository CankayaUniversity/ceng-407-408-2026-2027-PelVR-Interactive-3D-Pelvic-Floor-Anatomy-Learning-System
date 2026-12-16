import json
import os
import re

# --- AYARLAR ---
# Klasördeki text dosyalarını ve JSON'da görünecek kaynak isimlerini buraya ekle
TXT_FILES = [
     #Başka bir text dosyan daha varsa aşağıdaki gibi ekleyebilirsin:
    {
         "file": "solace.txt",
         "source_name": "Solace"
    }
]

OUTPUT_JSON = "pelvis_dataset4.json"
CHUNK_SIZE = 750      # Her parçanın hedef karakter uzunluğu
CHUNK_OVERLAP = 120   # Parçalar arası bağlam örtüşmesi


def clean_raw_text(text: str) -> str:
    """Tarayıcıdan kopyalanan metindeki gürültüleri temizler ve paragraf yapısını düzeltir."""
    # 1. [1], [2, 5], [14] gibi akademik atıf numaralarını temizle (vektör aramasını bozar)
    text = re.sub(r'\[\d+(?:,\s*\d+)*\]', '', text)

    # 2. Windows/Mac satır sonlarını standartlaştır
    text = text.replace('\r\n', '\n').replace('\r', '\n')

    # 3. Satırları tek tek incele ve gürültüleri ele
    lines = text.split('\n')
    cleaned_blocks = []
    current_heading = ""

    # Web sayfalarından kopyalanırken gelen gereksiz kalıp kelimeler
    noise_patterns = [
        r'^contents$', r'^references$', r'^related articles$', 
        r'^read more$', r'^edit$', r'^sign up$', r'^log in$',
        r'^categories:', r'^retrieved from'
    ]

    for line in lines:
        line = re.sub(r'\s+', ' ', line).strip()
        if not line:
            continue

        # Gürültü kelimesiyse atla
        if any(re.match(pat, line.lower()) for pat in noise_patterns):
            continue

        # Eğer satır kısa ve sonunda nokta/soru işareti yoksa muhtemelen bir BAŞLIKTIR
        if len(line) < 70 and line[-1] not in '.!?:;':
            current_heading = line
            continue

        # Çok kısa anlamsız satırları atla
        if len(line) < 25:
            continue

        # Eğer bir başlık yakalandıysa, onu hemen altındaki paragrafın başına ekle (bağlam kaybolmasın)
        if current_heading:
            cleaned_blocks.append(f"{current_heading}: {line}")
            current_heading = ""
        else:
            cleaned_blocks.append(line)

    return "\n\n".join(cleaned_blocks)


def smart_split_text(text: str, chunk_size: int = CHUNK_SIZE, overlap: int = CHUNK_OVERLAP) -> list[str]:
    """Paragraf ve cümle bütünlüğünü bozmadan metni örtüşmeli parçalara böler."""
    paragraphs = [p.strip() for p in text.split("\n\n") if p.strip()]
    chunks = []
    current_chunk = ""

    for para in paragraphs:
        if len(current_chunk) + len(para) + 2 <= chunk_size:
            current_chunk = f"{current_chunk}\n\n{para}".strip()
        else:
            if current_chunk:
                chunks.append(current_chunk)

            # Tek bir paragraf bile chunk_size'dan büyükse cümle sonlarından böl
            if len(para) > chunk_size:
                sentences = re.split(r'(?<=[.!?])\s+', para)
                temp_chunk = ""
                for sentence in sentences:
                    if len(temp_chunk) + len(sentence) + 1 <= chunk_size:
                        temp_chunk = f"{temp_chunk} {sentence}".strip()
                    else:
                        if temp_chunk:
                            chunks.append(temp_chunk)
                        temp_chunk = sentence
                current_chunk = temp_chunk
            else:
                # Önceki parçanın sonundan overlap kadar bağlam al
                overlap_text = chunks[-1][-overlap:] if chunks else ""
                if " " in overlap_text:
                    overlap_text = overlap_text.split(" ", 1)[1]
                current_chunk = f"{overlap_text} {para}".strip()

    if current_chunk:
        chunks.append(current_chunk)

    return chunks


def main():
    all_data = []

    for file_idx, item in enumerate(TXT_FILES, start=1):
        filepath = item["file"]
        source_name = item["source_name"]

        if not os.path.exists(filepath):
            print(f"HATA: '{filepath}' dosyası klasörde bulunamadı!")
            continue

        print(f"İşleniyor: {filepath}")
        with open(filepath, "r", encoding="utf-8") as f:
            raw_text = f.read()

        clean_text = clean_raw_text(raw_text)
        chunks = smart_split_text(clean_text)

        print(f" -> {len(chunks)} adet temiz parça oluşturuldu.")

        for idx, chunk in enumerate(chunks, start=1):
            all_data.append({
                "id": f"txt_{file_idx}_c{idx}",
                "source": source_name,
                "content": chunk
            })

    with open(OUTPUT_JSON, "w", encoding="utf-8") as f:
        json.dump(all_data, f, ensure_ascii=False, indent=2)

    print(f"\nTamamlandı! Toplam {len(all_data)} parça '{OUTPUT_JSON}' dosyasına kaydedildi.")


if __name__ == "__main__":
    main()