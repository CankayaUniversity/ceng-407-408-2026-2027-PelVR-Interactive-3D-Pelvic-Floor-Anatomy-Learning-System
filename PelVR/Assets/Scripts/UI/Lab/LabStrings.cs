using System.Collections.Generic;
using PelVR.Anatomy;

namespace PelVR.UI
{
    /// <summary>Interface text for the Anatomy Laboratory in Turkish, English and Portuguese.</summary>
    public static class LabStrings
    {
        static readonly Dictionary<string, LocalizedText> table = new Dictionary<string, LocalizedText>
        {
            ["lab.title"] = new LocalizedText("Anatomi Laboratuvarı", "Anatomy Laboratory", "Laboratório de Anatomia"),
            ["lab.hint"] = new LocalizedText(
                "Bir yapıyı seçmek için ona doğrultun ve tetiğe basın.",
                "Point at a structure and pull the trigger to select it.",
                "Aponte para uma estrutura e pressione o gatilho para selecioná-la."),
            ["lab.model"] = new LocalizedText("Model", "Model", "Modelo"),
            ["lab.rotate"] = new LocalizedText("Döndür", "Rotate", "Girar"),
            ["lab.tilt"] = new LocalizedText("Eğ", "Tilt", "Inclinar"),
            ["lab.zoom"] = new LocalizedText("Yakınlaştırma", "Zoom", "Zoom"),
            ["lab.reset"] = new LocalizedText("Görünümü sıfırla", "Reset view", "Redefinir vista"),
            ["lab.layers"] = new LocalizedText("Katmanlar", "Layers", "Camadas"),
            ["lab.display"] = new LocalizedText("Görünüm", "Display", "Exibição"),
            ["lab.infocards"] = new LocalizedText("Bilgi kartları", "Info cards", "Cartões de informação"),
            ["lab.language"] = new LocalizedText("Dil", "Language", "Idioma"),
            ["lab.askai"] = new LocalizedText("Yapay zekâ asistanına sor", "Ask the AI assistant", "Perguntar ao assistente de IA"),
            ["lab.placeholder"] = new LocalizedText(
                "Şematik yer tutucu model – anatomik olarak doğru değildir",
                "Schematic placeholder model – not anatomically accurate",
                "Modelo esquemático provisório – não é anatomicamente exato"),
            ["info.title"] = new LocalizedText("Yapı bilgisi", "Structure info", "Informação da estrutura"),
            ["info.terms"] = new LocalizedText("Terimler", "Terms", "Termos"),
            ["info.location"] = new LocalizedText("Konum", "Location", "Localização"),
            ["info.function"] = new LocalizedText("İşlev", "Function", "Função"),
            ["info.clinical"] = new LocalizedText("Klinik önemi", "Clinical relevance", "Relevância clínica"),
            ["info.draft"] = new LocalizedText(
                "Taslak içerik – ders materyaliyle doğrulanmalıdır.",
                "Draft content – to be checked against the course material.",
                "Conteúdo provisório – a verificar com o material do curso."),
            ["info.missing"] = new LocalizedText(
                "Bu yapı için henüz bilgi eklenmedi.",
                "No information has been added for this structure yet.",
                "Ainda não foram adicionadas informações para esta estrutura."),
            ["lab.guided"] = new LocalizedText("Rehberli öğrenme", "Guided learning", "Aprendizagem guiada"),
            ["guided.choose"] = new LocalizedText(
                "Bir etkinlik seçin. Etkinlik sırasında bilgi kartları gizlenir.",
                "Choose an activity. Info cards are hidden while an activity runs.",
                "Escolha uma atividade. Os cartões de informação ficam ocultos durante a atividade."),
            ["guided.tour.bony"] = new LocalizedText("Tur: Kemik pelvis", "Tour: Bony pelvis", "Visita: Pelve óssea"),
            ["guided.tour.floor"] = new LocalizedText("Tur: Pelvik taban", "Tour: Pelvic floor", "Visita: Pavimento pélvico"),
            ["guided.find"] = new LocalizedText("Alıştırma: Yapıyı bul", "Practice: Find the structure", "Prática: Encontre a estrutura"),
            ["guided.place"] = new LocalizedText("Alıştırma: Kasları yerleştir", "Practice: Place the muscles", "Prática: Coloque os músculos"),
            ["guided.back"] = new LocalizedText("Etkinliklere dön", "Back to activities", "Voltar às atividades"),
            ["guided.prev"] = new LocalizedText("Geri", "Back", "Anterior"),
            ["guided.next"] = new LocalizedText("İleri", "Next", "Seguinte"),
            ["guided.finish"] = new LocalizedText("Bitir", "Finish", "Concluir"),
            ["guided.step"] = new LocalizedText("Adım {0} / {1}", "Step {0} of {1}", "Passo {0} de {1}"),
            ["guided.hint"] = new LocalizedText("İpucu", "Hint", "Dica"),
            ["find.instructions"] = new LocalizedText(
                "Adı verilen yapıya doğrultun ve tetiğe basın.",
                "Point at the named structure and pull the trigger.",
                "Aponte para a estrutura indicada e pressione o gatilho."),
            ["find.prompt"] = new LocalizedText("Bulun: {0}", "Find: {0}", "Encontre: {0}"),
            ["find.progress"] = new LocalizedText("Soru {0} / {1}", "Question {0} of {1}", "Pergunta {0} de {1}"),
            ["find.correct"] = new LocalizedText("Doğru!", "Correct!", "Correto!"),
            ["find.wrong"] = new LocalizedText("Seçtiğiniz yapı: {0}. Tekrar deneyin.", "You chose: {0}. Try again.", "Escolheu: {0}. Tente novamente."),
            ["find.hinted"] = new LocalizedText(
                "İpucu: vurgulanan yapıya bakın.", "Hint: look at the highlighted structure.", "Dica: observe a estrutura destacada."),
            ["find.done"] = new LocalizedText(
                "Bitti! {1} yapının {0} tanesini ilk denemede buldunuz.",
                "Done! You found {0} of {1} structures on the first try.",
                "Concluído! Encontrou {0} de {1} estruturas à primeira tentativa."),
            ["find.recorded"] = new LocalizedText("Yanıt kaydedildi", "Answer recorded", "Resposta registada"),
            ["place.instructions"] = new LocalizedText(
                "Kasları modelin önündeki tepsiden alın: kasa doğrultun, tetiği basılı tutun ve işaretli yerine taşıyın.",
                "Take each muscle from the tray in front of the model: point at it, hold the trigger and move it to its marked place.",
                "Pegue cada músculo do tabuleiro à frente do modelo: aponte, mantenha o gatilho pressionado e leve-o ao local marcado."),
            ["place.instructions.assess"] = new LocalizedText(
                "Her kası modeldeki doğru yerine taşıyın, sonra Kontrol et'e basın.",
                "Move each muscle to its correct place on the model, then press Check.",
                "Mova cada músculo para o local correto no modelo e pressione Verificar."),
            ["place.status"] = new LocalizedText("{0} / {1} yerleştirildi", "{0} of {1} placed", "{0} de {1} colocados"),
            ["place.correct"] = new LocalizedText("{0} doğru yerde.", "{0} is in the right place.", "{0} está no local correto."),
            ["place.wrong"] = new LocalizedText("{0} buraya ait değil. Tekrar deneyin.", "{0} doesn't go there. Try again.", "{0} não fica aí. Tente novamente."),
            ["place.done"] = new LocalizedText("Tüm kaslar yerinde!", "All muscles are in place!", "Todos os músculos estão no lugar!"),
            ["place.reset"] = new LocalizedText("Tepsiye geri koy", "Return to tray", "Devolver ao tabuleiro"),
            ["place.check"] = new LocalizedText("Kontrol et", "Check", "Verificar"),
            ["place.none"] = new LocalizedText(
                "Bu modelde yerleştirilecek kas yok.", "This model has no muscles to place.", "Este modelo não tem músculos para colocar."),
            ["assess.title"] = new LocalizedText("Değerlendirme", "Assessment", "Avaliação"),
            ["assess.intro"] = new LocalizedText(
                "{0} yapıyı bulacak ve {1} kası yerine yerleştireceksiniz. İpucu, isim etiketi ve bilgi kartı yoktur; sonuçlar sonunda gösterilir.",
                "You will find {0} structures and place {1} muscles. There are no hints, name tags or info cards; results are shown at the end.",
                "Vai encontrar {0} estruturas e colocar {1} músculos. Não há dicas, etiquetas nem cartões de informação; os resultados são mostrados no fim."),
            ["assess.local"] = new LocalizedText(
                "Sonuçlar yalnızca bu cihazda saklanır.", "Results are stored on this headset only.", "Os resultados são guardados apenas neste dispositivo."),
            ["assess.draft"] = new LocalizedText(
                "Sorular taslak içerik ve yer tutucu model kullanır.",
                "Questions use draft content and the placeholder model.",
                "As perguntas usam conteúdo provisório e o modelo provisório."),
            ["assess.best"] = new LocalizedText("En iyi sonuç: %{0}  ·  Son sonuç: %{1}", "Best score: {0}%  ·  Last score: {1}%", "Melhor resultado: {0}%  ·  Último: {1}%"),
            ["assess.start"] = new LocalizedText("Başla", "Start", "Começar"),
            ["assess.results"] = new LocalizedText("Sonuçlar", "Results", "Resultados"),
            ["assess.score"] = new LocalizedText("{0} / {1} doğru (%{2})", "{0} of {1} correct ({2}%)", "{0} de {1} corretas ({2}%)"),
            ["assess.retry"] = new LocalizedText("Tekrar dene", "Try again", "Tentar novamente"),
            ["assess.review"] = new LocalizedText("Laboratuvarda tekrar et", "Review in the laboratory", "Rever no laboratório"),
            ["assess.item.find"] = new LocalizedText("Bul: {0}", "Find: {0}", "Encontrar: {0}"),
            ["assess.item.place"] = new LocalizedText("Yerleştir: {0}", "Place: {0}", "Colocar: {0}"),
            ["assess.item.chose"] = new LocalizedText("seçilen: {0}", "you chose: {0}", "escolheu: {0}"),
            ["assess.item.notmoved"] = new LocalizedText("taşınmadı", "not moved", "não movido"),
            ["assess.right"] = new LocalizedText("Doğru", "Correct", "Correto"),
            ["assess.wrongword"] = new LocalizedText("Yanlış", "Wrong", "Errado"),
            ["assess.empty"] = new LocalizedText(
                "Bu sahnede değerlendirme için anatomi modeli bulunamadı.",
                "No anatomy model was found in this scene for the assessment.",
                "Não foi encontrado nenhum modelo anatómico nesta cena para a avaliação."),
        };

        public static string Get(string key) => Get(key, PelVREvents.CurrentLang);

        public static string Get(string key, Lang lang) =>
            table.TryGetValue(key, out var text) ? text.Get(lang) : key;

        public static bool Has(string key) => table.ContainsKey(key);
    }
}
