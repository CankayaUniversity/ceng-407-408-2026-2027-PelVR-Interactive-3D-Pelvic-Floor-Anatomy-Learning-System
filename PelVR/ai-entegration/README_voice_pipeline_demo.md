# PelVR Voice Pipeline Demo

Bu demo; Quest mikrofonundan gelen WAV kaydini STT ile metne cevirir, mevcut PelVR RAG `/ask`
endpoint'ine gonderir ve cevabi Edge-TTS ile MP3 olarak Unity'ye dondurur.

## Calistirma

1. RAG sunucusunu baslatin (varsayilan port 8000):

   ```powershell
   uvicorn rag_server:app --host 127.0.0.1 --port 8000
   ```

2. Ayri terminalde ses pipeline'ini baslatin:

   ```powershell
   pip install -r requirements_voice_pipeline_demo.txt
   python voice_pipeline_demo.py
   ```

Varsayilan ses pipeline portu `8001`'dir. Farkli RAG adresi icin:

```powershell
$env:PELVR_RAG_URL="http://127.0.0.1:8000/ask"
python voice_pipeline_demo.py
```

## Endpoint'ler

- `GET /health`
- `POST /ask-voice`: multipart `audio` (`.wav`) ve `language` (`tr`, `en`, `pt`, `la`)
- `POST /tts`: form `text` ve `language`
- `POST /voice-turn`: multipart `audio` ve `language`; transkript, RAG cevabi ve base64 MP3 dondurur

Latince icin Whisper'a varsayilan olarak otomatik dil algilama uygulanir; ses icin varsayilan fallback
`it-IT-ElsaNeural` kullanilir. Bu, manuel fonetik/telaffuz optimizasyonu yapan bir Latince TTS modeli degildir.

## Notlar

- Edge-TTS yerel/offline degildir; Microsoft Edge-TTS servisine internet baglantisi gerekir.
- Whisper modeli varsayilan olarak `base`, CPU ve `int8` kullanir. Modeli `PELVR_WHISPER_MODEL` ile,
  cihaizi `PELVR_WHISPER_DEVICE` ile degistirebilirsiniz.
- 8 GB RAM'de RAG, Qwen/servisler ve Whisper'i ayni anda kullanirken bellegi izleyin.
- `/voice-turn` demo kolayligi icin MP3'u base64 olarak dondurur. Sonraki surumde JSON + streaming audio
  veya dosya URL'i olarak ayrilmalidir.
