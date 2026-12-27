using System.Collections.Generic;
using PelVR.Anatomy.Explorer;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>Interface text the explorer's own catalog doesn't have (book, assembly, VR hints). Latin falls back to English.</summary>
    public static class AtlasStrings
    {
        static readonly Dictionary<string, LocalizedText> table = new Dictionary<string, LocalizedText>
        {
            ["close_book"] = new LocalizedText("Kitabı kapat", "Close book", "Fechar livro"),
            ["open_book"] = new LocalizedText("Kitabı aç", "Open book", "Abrir livro"),
            ["book_subtitle"] = new LocalizedText("Etkileşimli Pelvik Anatomi Atlası", "Interactive Atlas of Pelvic Anatomy", "Atlas Interativo de Anatomia Pélvica"),
            ["more"] = new LocalizedText("Diğer", "More", "Mais"),
            ["labels"] = new LocalizedText("Etiketler", "Labels", "Etiquetas"),
            ["language"] = new LocalizedText("Dil", "Language", "Idioma"),
            ["assembly"] = new LocalizedText("Parçalar", "Assembly", "Montagem"),
            ["explore"] = new LocalizedText("İncele", "Explore", "Explorar"),
            ["disassemble"] = new LocalizedText("Parçala", "Disassemble", "Desmontar"),
            ["spread"] = new LocalizedText("Modeli parçalara ayır", "Disassemble model", "Desmontar modelo"),
            ["restore_last"] = new LocalizedText("Son parçayı geri koy", "Restore last part", "Repor última peça"),
            ["restore_all"] = new LocalizedText("Tüm parçaları geri koy", "Restore all parts", "Repor todas as peças"),
            ["detached"] = new LocalizedText("Ayrılan parça: {0}", "Detached parts: {0}", "Peças separadas: {0}"),
            ["explore_hint"] = new LocalizedText(
                "Yan tuş (grip) modelin tamamını tutar. İki elle tutup ellerinizi açarak büyütün, yaklaştırarak küçültün.",
                "The grip holds the whole model. Hold it with both hands and move them apart to enlarge it, together to shrink it.",
                "O botão lateral segura o modelo inteiro. Segure com as duas mãos e afaste-as para ampliar ou aproxime-as para reduzir."),
            ["disassemble_hint"] = new LocalizedText(
                "Yan tuş (grip) yalnızca işaret ettiğiniz parçayı tutar. Her elinizle ayrı bir parça tutabilirsiniz; yerine yaklaştırınca parça oturur.",
                "The grip takes only the part you point at. Each hand can hold its own part; near its place a part snaps back in.",
                "O botão lateral pega apenas na peça apontada. Cada mão pode segurar uma peça; perto do seu lugar, a peça encaixa."),
            ["reference_value"] = new LocalizedText("Referans değer", "Reference value", "Valor de referência"),
            ["no_descriptions"] = new LocalizedText(
                "Açıklama metinleri bu bilgisayarda yüklü değil. Yapı adları ve model araçları kullanılabilir.",
                "The descriptions are not installed on this computer. Structure names and model tools work.",
                "As descrições não estão instaladas neste computador. Os nomes das estruturas e as ferramentas do modelo funcionam."),
            ["select_hint"] = new LocalizedText(
                "Bir yapıyı seçmek için ona doğrultun ve tetiğe basın.",
                "Point at a structure and pull the trigger to select it.",
                "Aponte para uma estrutura e pressione o gatilho para selecioná-la."),
            ["view_anterior"] = new LocalizedText("Ön", "Anterior", "Anterior"),
            ["view_posterior"] = new LocalizedText("Arka", "Posterior", "Posterior"),
            ["view_superior"] = new LocalizedText("Üst", "Superior", "Superior"),
            ["view_inferior"] = new LocalizedText("Alt", "Inferior", "Inferior"),
            ["view_left"] = new LocalizedText("Sol yan", "Left lateral", "Lateral esquerda"),
            ["view_right"] = new LocalizedText("Sağ yan", "Right lateral", "Lateral direita"),
            ["previous_view"] = new LocalizedText("Önceki görünüm", "Previous view", "Vista anterior"),
        };

        public static string Get(string key, AnatomyLanguage language) =>
            table.TryGetValue(key, out var text)
                ? text.Get(language == AnatomyLanguage.Turkish ? Lang.TR : language == AnatomyLanguage.Portuguese ? Lang.PT : Lang.EN)
                : null;

        public static string Get(string key, Lang language) => table.TryGetValue(key, out var text) ? text.Get(language) : key;
    }
}
