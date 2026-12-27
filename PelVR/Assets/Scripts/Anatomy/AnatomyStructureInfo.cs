using UnityEngine;

namespace PelVR.Anatomy
{
    public enum ContentStatus { Draft, Reviewed }

    /// <summary>
    /// Educational content for one anatomical structure. The id matches AnatomyStructure.structureId on the model
    /// and LearningStep.structureId in guided sequences (lowercase_underscore, e.g. "pubic_symphysis").
    /// </summary>
    [CreateAssetMenu(fileName = "NewStructure", menuName = "PelVR/Anatomy Structure Info")]
    public class AnatomyStructureInfo : ScriptableObject
    {
        [Tooltip("lowercase_underscore id, e.g. pubic_symphysis")]
        public string id;
        [Tooltip("Layer id this structure belongs to, e.g. bones, joints, pelvic_floor")]
        public string layer;

        [Header("Terms")]
        public LocalizedText displayName;
        public string latinName;

        [Header("Content")]
        public LocalizedText location;
        public LocalizedText function;
        public LocalizedText clinicalRelevance;

        [Header("Review")]
        [Tooltip("Draft until an instructor marks it Reviewed. Kept for the team; not shown to students.")]
        public ContentStatus status = ContentStatus.Draft;
        [Tooltip("Where the content was checked, e.g. ESEP lecture notes, chapter 3.")]
        public string source;

        public string Id => AnatomyDatabase.NormalizeId(id);
        public string Name(Lang lang) => displayName.IsEmpty ? AnatomyDatabase.PrettifyId(Id) : displayName.Get(lang);
    }
}
