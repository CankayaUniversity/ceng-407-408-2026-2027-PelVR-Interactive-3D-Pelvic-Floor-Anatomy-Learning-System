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
            public Field(string heading, string text) { Heading = heading; Text = text; }
        }

        public static List<Field> Fields(EducationConcept concept, ConceptEntry entry, AnatomyConceptDatabase model, System.Func<string, string> ui, AnatomyLanguage language)
        {
            var fields = new List<Field>();
            void Add(string heading, string text)
            {
                if (!string.IsNullOrWhiteSpace(text)) fields.Add(new Field(heading, text.Trim()));
            }
            var lang = ToApp(language);
            AnatomyStructureInfo info = null;
            var classroom = AnatomyDatabase.Current;
            if (concept != null && classroom != null) classroom.TryGet(concept.conceptId, out info);

            bool split = concept != null && (concept.hasDefinition || concept.hasLocation || concept.hasFunction);
            if (concept != null)
            {
                if (concept.hasDefinition) Add(ui("definition"), concept.definition.Get(language));
                else if (!split && concept.hasInfoText) Add(null, concept.infoText.Get(language)); // one text that isn't divided into fields
                Add(ui("location"), concept.hasLocation ? concept.location.Get(language) : info != null ? info.location.Get(lang) : null);
            }
            var attachment = entry != null && entry.Kind == ConceptEntryKind.WholeBone ? model.GetReference(entry.PrimaryStructureId) : null;
            if (attachment != null)
            {
                Add(ui("origin"), attachment.origin); // these exist in English only
                Add(ui("insertion"), attachment.insertion);
            }
            if (concept != null) Add(ui("function"), concept.hasFunction ? concept.function.Get(language) : info != null ? info.function.Get(lang) : null);
            if (info != null) Add(LabStrings.Get("info.clinical", lang), info.clinicalRelevance.Get(lang));
            return fields;
        }

        public static Lang ToApp(AnatomyLanguage language) =>
            language == AnatomyLanguage.Turkish ? Lang.TR : language == AnatomyLanguage.Portuguese ? Lang.PT : Lang.EN;
    }
}
