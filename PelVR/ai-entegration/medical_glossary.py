"""TR/PT -> EN pelvik anatomi sözlüğü.

Dataset İngilizce kaldığı için iki yerde kullanılır:
  * arama: sorudaki terimlerin İngilizce karşılıkları sorguya eklenir,
  * cevap: modele doğru Türkçe/Portekizce terim verilir ("sacrum" -> "sakrum").

Yeni terim eklemek için: (İngilizce, Türkçe karşılıklar, Portekizce karşılıklar).
İlk karşılık cevaplarda kullanılır, hepsi soruda aranır. Kelime başı eşleştiği
için ek almış biçimler ("sakrumun", "kaslarının") de yakalanır.
"""
import re
import unicodedata

TERMS = [
    ("how many", ["kaç"], ["quantos", "quantas"]),  # Çeviride kaybolunca soru değişiyor
    ("pelvic floor", ["pelvik taban"], ["assoalho pélvico", "pavimento pélvico"]),
    ("pelvic organ prolapse", ["pelvik organ sarkması", "pelvik organ prolapsusu"], ["prolapso de órgãos pélvicos"]),
    ("prolapse", ["prolapsus", "sarkma"], ["prolapso"]),
    ("pelvic inlet", ["pelvis girişi", "pelvik giriş"], ["abertura superior da pelve", "entrada pélvica"]),
    ("pelvic outlet", ["pelvis çıkışı", "pelvik çıkış"], ["abertura inferior da pelve", "saída pélvica"]),
    ("pelvis", ["pelvis", "leğen"], ["pelve", "bacia"]),
    ("levator ani", ["levator ani"], ["levantador do ânus", "elevador do ânus"]),
    ("coccygeus", ["koksigeus"], ["coccígeo"]),
    ("puborectalis", ["puborektalis"], ["puborretal"]),
    ("pubococcygeus", ["pubokoksigeus"], ["pubococcígeo"]),
    ("iliococcygeus", ["iliokoksigeus"], ["iliococcígeo"]),
    ("urogenital diaphragm", ["ürogenital diyafram"], ["diafragma urogenital"]),
    ("perineum", ["perine"], ["períneo"]),
    ("interspinous diameter", ["interspinöz çap"], ["diâmetro interespinhoso"]),
    ("midpelvis", ["orta pelvis"], ["pelve média"]),
    ("intra-abdominal pressure", ["karın içi basıncı"], ["pressão intra-abdominal"]),
    ("sexual sensation", ["cinsel duyu"], ["sensação sexual"]),
    ("bowel movements", ["dışkılama"], ["evacuação"]),
    ("involuntary", ["istemsiz"], ["involuntário"]),
    ("voluntary", ["istemli"], ["voluntário"]),
    ("skeletal muscle", ["iskelet kası"], ["músculo esquelético"]),
    ("fused", ["birleşmiş"], ["fundidas"]),
    ("(pelvic)", ["(pelvik)"], ["(pélvica)"]),
    ("(dorsal)", ["(dorsal)"], ["(dorsal)"]),
    ("midstream", ["idrar akışının ortasında"], ["no meio do jato"]),
    ("sacrum", ["sakrum", "kuyruk sokumu"], ["sacro"]),
    ("coccyx", ["koksiks", "kuyruk kemiği"], ["cóccix"]),
    ("ilium", ["ilium"], ["ílio"]),
    ("ischium", ["iskium"], ["ísquio"]),
    ("ischial spine", ["spina iskiadika", "iskial spina"], ["espinha isquiática"]),
    ("pubic bone", ["pubis kemiği", "pubis"], ["osso púbico", "púbis"]),
    ("pubic symphysis", ["simfizis pubis"], ["sínfise púbica"]),
    ("vertebrae", ["omur", "vertebra"], ["vértebras", "vértebra"]),
    ("sacral vertebrae", ["sakral omur"], ["vértebras sacrais"]),
    ("hip bone", ["kalça kemiği"], ["osso do quadril"]),
    ("ligament", ["ligament", "bağ dokusu"], ["ligamento"]),
    ("fascia", ["fasya"], ["fáscia"]),
    ("pudendal nerve", ["pudendal sinir"], ["nervo pudendo"]),
    ("nerve", ["sinir"], ["nervo"]),
    ("innervation", ["innervasyon", "sinirsel uyarı"], ["inervação"]),
    ("sacral plexus", ["sakral pleksus"], ["plexo sacral"]),
    ("internal iliac artery", ["internal iliak arter", "iç iliak arter"], ["artéria ilíaca interna"]),
    ("anterior trunk", ["ön trunkus"], ["tronco anterior"]),
    ("posterior trunk", ["arka trunkus"], ["tronco posterior"]),
    ("artery", ["arter", "atardamar"], ["artéria"]),
    ("vein", ["ven", "toplardamar"], ["veia"]),
    ("blood supply", ["kanlanma", "kan akışı"], ["irrigação sanguínea", "irriga"]),
    ("uterus", ["uterus", "rahim"], ["útero"]),
    ("bladder", ["mesane", "idrar kesesi"], ["bexiga"]),
    ("vagina", ["vajina"], ["vagina"]),
    ("urethra", ["üretra"], ["uretra"]),
    ("rectum", ["rektum"], ["reto"]),
    ("external anal sphincter", ["dış anal sfinkter", "eksternal anal sfinkter"], ["esfíncter anal externo"]),
    ("sphincter", ["sfinkter"], ["esfíncter"]),
    ("incontinence", ["inkontinans", "idrar kaçırma"], ["incontinência"]),
    ("continence", ["kontinans"], ["continência"]),
    ("muscle", ["kas"], ["músculo"]),
    ("slow-twitch", ["yavaş kasılan"], ["de contração lenta"]),
    ("fibers", ["lifler", "lif"], ["fibras", "fibra"]),
    ("contraction", ["kasılma"], ["contração"]),
    ("Kegel exercises", ["Kegel egzersizleri", "Kegel"], ["exercícios de Kegel", "Kegel"]),
    ("fracture", ["kırık"], ["fratura"]),
    ("gynecoid pelvis", ["jinekoid pelvis", "jinekoid"], ["pelve ginecoide", "ginecoide"]),
    ("android pelvis", ["android pelvis"], ["pelve androide"]),
    ("anthropoid pelvis", ["antropoid pelvis", "antropoid"], ["pelve antropoide", "antropoide"]),
    ("platypelloid pelvis", ["platipelloid pelvis", "platipelloid"], ["pelve platipeloide", "platipeloide"]),
    ("childbirth", ["doğum"], ["parto"]),
    ("pregnancy", ["gebelik", "hamilelik"], ["gravidez"]),
    ("narrowest", ["en dar"], ["mais estreita", "mais estreito"]),
    # Doğum eylemi (pelvis_dataset5)
    ("cervix", ["serviks", "rahim ağzı"], ["colo do útero", "cérvix"]),
    ("cervical dilation", ["servikal dilatasyon", "rahim ağzının açılması"], ["dilatação do colo do útero", "dilatação cervical"]),
    ("dilation", ["dilatasyon", "açılma"], ["dilatação"]),
    ("effacement", ["silinme", "efasman"], ["extinção", "apagamento"]),
    ("uterine contractions", ["uterus kasılmaları", "rahim kasılmaları", "doğum sancısı"], ["contrações uterinas"]),
    ("endometrium", ["endometriyum"], ["endométrio"]),
    ("myometrium", ["miyometriyum"], ["miométrio"]),
    ("fundus", ["fundus"], ["fundo do útero"]),
    ("tachysystole", ["taşisistol"], ["taquissistolia"]),
    ("nutation", ["nütasyon"], ["nutação"]),
    ("counternutation", ["kontrnütasyon"], ["contranutação"]),
    ("lithotomy", ["litotomi"], ["litotomia", "posição ginecológica"]),
    ("squatting", ["çömelme"], ["cócoras"]),
    ("all-fours", ["dört ayak", "emekleme pozisyonu"], ["quatro apoios"]),
    ("levator avulsion", ["levator avülsiyonu"], ["avulsão do elevador"]),
    ("episiotomy", ["epizyotomi"], ["episiotomia"]),
    ("fetal head", ["fetal baş", "bebeğin başı"], ["cabeça fetal"]),
    ("labor", ["doğum eylemi"], ["trabalho de parto"]),
    ("support", ["destek"], ["sustentação", "suporte"]),
]


def fold(text: str) -> str:
    """Küçük harf + aksansız: 'İdrar kaçırma' ve 'idrar kacirma' aynı olur."""
    text = text.replace("ı", "i").replace("İ", "i").lower()
    return "".join(c for c in unicodedata.normalize("NFKD", text) if not unicodedata.combining(c))


def _starts_word(term: str, folded_text: str) -> bool:
    # Çok kısa kökler (kas, ven, lif) başka kelimelerin başına da uyar ("kasım", "vena").
    tail = r"(?:lar\w*|ler\w*|in\w*|i|a|e)?\b" if len(term) <= 3 else ""
    return re.search(rf"\b{re.escape(term)}{tail}", folded_text) is not None


def english_terms_in(question: str, language: str) -> list[str]:
    column = {"tr": 1, "pt": 2}.get(language)
    if column is None:
        return []
    folded = fold(question)
    return [row[0] for row in TERMS if any(_starts_word(fold(t), folded) for t in row[column])]


def terminology_for(english_text: str, language: str, limit: int = 25) -> str:
    """İngilizce metinde geçen terimler için 'sacrum = sakrum; ...' listesi."""
    column = {"tr": 1, "pt": 2}.get(language)
    if column is None:
        return ""
    folded = fold(english_text)
    found = [row for row in TERMS if fold(row[0]) in folded]
    found.sort(key=lambda row: -folded.count(fold(row[0])))
    return "; ".join(f"{row[0]} = {row[column][0]}" for row in found[:limit])
