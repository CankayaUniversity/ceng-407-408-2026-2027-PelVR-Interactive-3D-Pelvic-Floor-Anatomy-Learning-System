using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Who made the anatomy models and under which licence, shown in "Model and licence". Taken from the ThirdPartyAttribution
    /// files; the attribution these licences ask for must stay reachable in the app.
    /// </summary>
    [CreateAssetMenu(menuName = "PelVR/Anatomy Credits", fileName = "AnatomyCredits")]
    public class AnatomyCredits : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [Tooltip("Part of the geometry source text in the model's database; the entry is shown when the loaded model uses it.")]
            public string source;
            public string title;
            public string creator;
            public string link;
            public string licence;
            [Tooltip("What PelVR changed (the licences ask for it).")]
            [TextArea(1, 4)] public string changes;
        }

        public const string ResourcePath = "PelVR/AnatomyCredits";
        public List<Entry> entries = new List<Entry>();

        static AnatomyCredits current;
        public static AnatomyCredits Current => current != null ? current : current = Resources.Load<AnatomyCredits>(ResourcePath);

        /// <summary>The works the given model is made from.</summary>
        public List<Entry> For(AnatomyConceptDatabase model) =>
            entries.FindAll(e => model.meshes.Exists(m => m.geometrySource != null && m.geometrySource.IndexOf(e.source, StringComparison.OrdinalIgnoreCase) >= 0));

        public static string Describe(Entry e) => $"{e.title}\n{e.creator}\n{e.link}\n{e.licence}. {e.changes}";
    }
}
