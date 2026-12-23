using System;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>Shared language state for every Explorer view (UI, labels, future XR panels).</summary>
    public static class ExplorerLanguage
    {
        private static AnatomyLanguage current = AnatomyLanguage.English;

        public static event Action<AnatomyLanguage> Changed;

        public static AnatomyLanguage Current
        {
            get => current;
            set
            {
                if (current == value) return;
                current = value;
                Changed?.Invoke(current);
            }
        }

        /// <summary>Two-letter code used on the language buttons.</summary>
        public static string Code(AnatomyLanguage language)
        {
            switch (language)
            {
                case AnatomyLanguage.Turkish: return "TR";
                case AnatomyLanguage.Portuguese: return "PT";
                case AnatomyLanguage.Latin: return "LA";
                default: return "EN";
            }
        }
    }
}
