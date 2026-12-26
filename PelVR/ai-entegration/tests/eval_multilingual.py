"""Üç dilde demo ölçümü. Sunucu gerekmez, Ollama açık olmalı.

    python tests/eval_multilingual.py            # tr, en, pt
    python tests/eval_multilingual.py tr         # tek dil
    python tests/eval_multilingual.py tr sacrum  # tek soru
Başarı: konu içi soruda doğru parça bulunur ve cevap verilir; konu dışı soru reddedilir.
Cevap metninin tıbbi doğruluğunu insan okumalıdır; cevaplar bu yüzden yazdırılır.
"""
import json
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
sys.stdout.reconfigure(encoding="utf-8")
from local_rag_server import QuestionRequest, ask_pelvr  # noqa: E402

questions = json.loads((ROOT / "tests" / "questions.json").read_text(encoding="utf-8"))
passed = total = 0
args = sys.argv[1:]
only = [a for a in args if a not in ("tr", "en", "pt")]
for language in [a for a in args if a in ("tr", "en", "pt")] or ["tr", "en", "pt"]:
    for q in questions:
        if only and q["id"] not in only:
            continue
        start = time.time()
        try:
            r = ask_pelvr(QuestionRequest(question=q[language], language=language))
        except Exception as error:  # Bir hata kalan soruları durdurmasın
            total += 1
            print(f"HATA {language} {q['id']}: {error}", flush=True)
            continue
        if q["gold"] is None:
            ok = not r.covered
        else:
            ok = r.covered and any(all(g in e.text.lower() for g in q["gold"]) for e in r.evidence)
        passed += ok
        total += 1
        print(f"{'OK  ' if ok else 'FAIL'} {language} {q['id']:<13}{time.time() - start:5.1f}s  {r.answer}", flush=True)
print(f"\n{passed}/{total}")
