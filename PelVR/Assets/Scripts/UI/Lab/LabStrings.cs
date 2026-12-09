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
        };

        public static string Get(string key) => Get(key, PelVREvents.CurrentLang);

        public static string Get(string key, Lang lang) =>
            table.TryGetValue(key, out var text) ? text.Get(lang) : key;

        public static bool Has(string key) => table.ContainsKey(key);
    }
}
