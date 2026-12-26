using System.Text;
using PelVR.Anatomy;

namespace PelVR.UI
{
    /// <summary>
    /// Text for a LearningStep in the current language. Sequences only have TR/EN fields, and unfinished steps hold
    /// "[Fill from ESEP material]"; in those cases the structure's entry in the anatomy database is shown instead,
    /// so students never see a placeholder and Portuguese works.
    /// </summary>
    public static class LearningStepText
    {
        public static string Title(LearningStep step, Lang lang)
        {
            string own = lang == Lang.TR ? step.titleTR : lang == Lang.EN ? step.titleEN : null;
            if (!IsMissing(own)) return own.Trim();
            if (TryInfo(step, out var info)) return info.Name(lang);
            return IsMissing(step.titleEN) ? AnatomyDatabase.PrettifyId(Id(step)) : step.titleEN.Trim();
        }

        public static string Latin(LearningStep step)
        {
            if (!IsMissing(step.titleLatin)) return step.titleLatin.Trim();
            return TryInfo(step, out var info) && !string.IsNullOrEmpty(info.latinName) ? info.latinName : string.Empty;
        }

        public static string Body(LearningStep step, Lang lang)
        {
            string own = lang == Lang.TR ? step.bodyTR : lang == Lang.EN ? step.bodyEN : null;
            if (!IsMissing(own)) return own.Trim();

            if (TryInfo(step, out var info))
            {
                var sb = new StringBuilder();
                Append(sb, "info.location", info.location.Get(lang), lang);
                Append(sb, "info.function", info.function.Get(lang), lang);
                Append(sb, "info.clinical", info.clinicalRelevance.Get(lang), lang);
                if (sb.Length > 0) return sb.ToString().TrimEnd();
            }
            return IsMissing(step.bodyEN) ? LabStrings.Get("info.missing", lang) : step.bodyEN.Trim();
        }

        /// <summary>True when the step's own text is still a placeholder and database content is shown.</summary>
        public static bool UsesDatabase(LearningStep step, Lang lang)
        {
            string own = lang == Lang.TR ? step.bodyTR : lang == Lang.EN ? step.bodyEN : null;
            return IsMissing(own) && TryInfo(step, out _);
        }

        static void Append(StringBuilder sb, string headingKey, string text, Lang lang)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            sb.Append("<b>").Append(LabStrings.Get(headingKey, lang)).Append("</b>\n").Append(text.Trim()).Append("\n\n");
        }

        static string Id(LearningStep step) => AnatomyDatabase.NormalizeId(step.structureId);

        static bool TryInfo(LearningStep step, out AnatomyStructureInfo info)
        {
            info = null;
            var db = AnatomyDatabase.Current;
            return db != null && db.TryGet(Id(step), out info) && info != null;
        }

        static bool IsMissing(string text) => string.IsNullOrWhiteSpace(text) || text.TrimStart().StartsWith("[");
    }
}
