using System.Text.RegularExpressions;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// What students see of texts that also carry working notes. The data keeps the course pages and review states;
    /// they are left out only where a text is shown.
    /// </summary>
    public static class LearnerText
    {
        // "I:23" or "IV:27-34": part and page of the course material.
        static readonly Regex Page = new Regex(@"\b[IVX]+:\s*\d+(?:\s*[-–]\s*\d+)?\s*[,;]?\s*");
        static readonly Regex Empty = new Regex(@"\s*\(\s*\)");
        static readonly Regex TrailingNote = new Regex(@"\s*\([^()]*\)\s*$");

        /// <summary>"~11 cm (I:23)" becomes "~11 cm"; other remarks in the brackets stay.</summary>
        public static string WithoutPages(string text) =>
            string.IsNullOrEmpty(text) ? string.Empty : Empty.Replace(Page.Replace(text, string.Empty), string.Empty).Trim();

        /// <summary>"Model value (provisional)" becomes "Model value".</summary>
        public static string WithoutNote(string text) =>
            string.IsNullOrEmpty(text) ? string.Empty : TrailingNote.Replace(text, string.Empty);
    }
}
