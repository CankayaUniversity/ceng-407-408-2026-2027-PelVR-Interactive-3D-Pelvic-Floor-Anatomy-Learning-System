using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using PelVR.UI;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>
    /// Everything the project already knows about a structure, joined by its stable id: Education_v1, the classroom's info cards
    /// (AnatomyDatabase) and the attachments in the model's database. Texts are shown as they are, in the wanted language or else
    /// in English; Education_v1 comes first where two sources have the same field. Nothing is translated or completed here.
    /// </summary>
    public static class StructureCard
    {
        public readonly struct Field
        {
            public readonly string Heading, Text;
            /// <summary>The wanted language doesn't have this text, so the English one is shown.</summary>
            public readonly bool InEnglish;
            public Field(string heading, string text, bool inEnglish) { Heading = heading; Text = text; InEnglish = inEnglish; }
        }

        public static List<Field> Fields(EducationConcept concept, ConceptEntry entry, AnatomyConceptDatabase model, System.Func<string, string> ui, AnatomyLanguage language)
        {
            var fields = new List<Field>();
            void Add(string heading, string text, bool translated)
            {
                if (!string.IsNullOrWhiteSpace(text)) fields.Add(new Field(heading, text.Trim(), !translated && language != AnatomyLanguage.English));
            }
            void Named(string heading, bool has, LocalizedName text) => Add(heading, has ? text.Get(language) : null, text.Has(language));
            var lang = ToApp(language);
            void Card(string heading, LocalizedText text) => Add(heading, text.Get(lang), Has(text, language));

            AnatomyStructureInfo info = null;
            var classroom = AnatomyDatabase.Current;
            if (concept != null && classroom != null) classroom.TryGet(concept.conceptId, out info);

            if (concept != null)
            {
                bool divided = concept.hasDefinition || concept.hasLocation || concept.hasFunction;
                Named(ui("definition"), concept.hasDefinition, concept.definition);
                Named(null, !divided && concept.hasInfoText, concept.infoText); // one text that isn't divided into fields
                if (concept.hasLocation) Named(ui("location"), true, concept.location);
                else if (info != null) Card(ui("location"), info.location);
            }
            var attachment = entry != null && entry.Kind == ConceptEntryKind.WholeBone ? model.GetReference(entry.PrimaryStructureId) : null;
            if (attachment != null)
            {
                Add(ui("origin"), attachment.origin, false); // the data has these in English only
                Add(ui("insertion"), attachment.insertion, false);
            }
            if (concept != null && concept.hasFunction) Named(ui("function"), true, concept.function);
            else if (info != null) Card(ui("function"), info.function);
            if (info != null) Card(LabStrings.Get("info.clinical", lang), info.clinicalRelevance);
            return fields;
        }

        static bool Has(LocalizedText text, AnatomyLanguage language) =>
            language != AnatomyLanguage.Latin && !string.IsNullOrWhiteSpace(language == AnatomyLanguage.Turkish ? text.tr : language == AnatomyLanguage.Portuguese ? text.pt : text.en);

        public static Lang ToApp(AnatomyLanguage language) =>
            language == AnatomyLanguage.Turkish ? Lang.TR : language == AnatomyLanguage.Portuguese ? Lang.PT : Lang.EN;
    }
}
