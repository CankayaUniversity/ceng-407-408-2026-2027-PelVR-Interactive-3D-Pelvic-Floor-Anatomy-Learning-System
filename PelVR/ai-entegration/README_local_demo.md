# PelVR demo (TR / EN / PT)

Yazılı veya sesli soru alır, İngilizce ders dataset'inden cevap bulur ve seçilen dilde yazılı/sesli yanıtlar.

| | İnternet varken | İnternet yokken (otomatik) |
|---|---|---|
| Cevap | Groq (`gpt-oss-120b`), yaklaşık 1-2 sn | Ollama `gemma3:4b`, yaklaşık 5-10 sn |
| Konuşma tanıma | Groq Whisper large | Yerel Whisper small |
| Ses | Edge-TTS (doğal) | Piper |

İnternet varken soru, ses kaydı ve ilgili ders metni Groq'a, cevap metni Microsoft'a gider. Hiçbir şey
dışarı gitmesin istenirse sunucudan önce `PELVR_OFFLINE=1` ayarlayın. Hasta bilgisi girmeyin.

## Çalıştırma

PowerShell:

```powershell
.venv\Scripts\python local_rag_server.py
```

Git Bash:

```bash
.venv/Scripts/python local_rag_server.py
```

Tarayıcıda http://127.0.0.1:8000 adresini açın. Ollama açık olmalı. İlk soru modeli yüklediği için
daha uzun sürer; sunumdan önce her dilde bir yazılı ve bir sesli soru sorun.

## Kurulum (yeni bilgisayar)

```powershell
ollama pull gemma3:4b
python -m venv .venv
.venv\Scripts\python -m pip install -r requirements.txt
```

Groq için `.env` dosyasına `GROQ_API_KEY=...` yazın. Anahtar yoksa yerel model kullanılır.

Ses modelleri git'e eklenmez, `models/` altına indirilir:

- `models/whisper-small/`: https://huggingface.co/Systran/faster-whisper-small
  (`config.json`, `model.bin`, `tokenizer.json`, `vocabulary.txt`)
- `models/piper/`: https://huggingface.co/rhasspy/piper-voices
  (`tr_TR-dfki-medium`, `en_US-lessac-medium`, `pt_BR-faber-medium`; her birinin `.onnx` ve `.onnx.json` dosyası)

Ses modelleri yoksa yazılı sohbet yine çalışır.

## Nasıl çalışır

1. Soru İngilizceye çevrilir, `medical_glossary.py` içindeki terimler aramaya eklenir.
2. İngilizce JSON dataset'inde ilgili parçalar bulunur. **Dataset'i çevirmek gerekmez.**
3. Model yalnızca bu parçalardan İngilizce cevap yazar; ikinci bir çağrı cevabı parçalarla karşılaştırır.
4. Onaylanan cevap seçilen dile çevrilir. Onaylanmayan, konu dışı ve ilaç/doz soruları reddedilir.

Yanlış çevrilen bir terim görürseniz `medical_glossary.py` dosyasına ekleyin.

## Sınırlar

- Halüsinasyon azaltılır, sıfırlanmaz. Çeviri adımı ayrıca doğrulanmaz; cevabın altındaki
  "Kaynak metinler" bölümü kontrol içindir. Demo sorularının cevaplarını önceden okuyun.
- Whisper bazı terimleri (levator ani, jinekoid) yanlış yazabilir.

- 8 GB RAM'de Chrome, VS Code ve Unity'yi kapatın. Bellek azalırsa sunucu modeli kendisi yeniler; o soru
  yaklaşık 15 sn uzar.

## Sesli giriş çalışmıyorsa

Mikrofona ilk basıştan sonra altta mikrofon listesi çıkar. "Oculus Virtual Audio Device" gözlük bağlı
değilken sessizlik kaydeder; bilgisayarın kendi mikrofonunu seçin.

## Dataset

- `pelvis_dataset.json` - `4.json`: Kenhub, Physiopedia ve Solace metinleri
- `pelvis_dataset5.json`: ESEP doğum eylemi sunumları (Bölüm I ve IV), sayfa numaralarıyla İngilizceye çevrildi
- `pelvis_dataset6.json`: Kenhub özet tabloları

Kaynaklar telifli olabilir; proje dışında yayımlamadan önce izinleri kontrol edin.

## Ayarlar

| Değişken | Varsayılan | Açıklama |
|---|---|---|
| `PELVR_OFFLINE` | `0` | `1` = yalnızca yerel |
| `PELVR_NUM_GPU` | `99` | Model GPU'ya sığmıyorsa `auto` |
| `PELVR_PROFILE` | `multilingual` | `light` = qwen2.5:3b (yalnızca İngilizce) |
| `PELVR_PORT` | `8000` | Sunucu portu |

## Kontrol

```powershell
.venv\Scripts\python tests\eval_multilingual.py tr sacrum
```

Dil ve soru verilmezse tüm set çalışır (birkaç dakika). Test yalnızca doğru parçanın bulunduğunu ve
reddetmeyi ölçer; cevap metnini insan okumalıdır.
