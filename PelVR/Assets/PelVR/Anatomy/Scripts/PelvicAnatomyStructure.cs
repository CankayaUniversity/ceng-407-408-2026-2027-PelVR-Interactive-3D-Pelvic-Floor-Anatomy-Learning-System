using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>Anatomical layer a structure belongs to. Used for show/hide.</summary>
    public enum AnatomyLayer
    {
        Bones,
        Ligaments,
        Muscles,
        ConnectiveTissue,
        Joints
    }

    /// <summary>
    /// One individually selectable anatomical structure (e.g. OsCoxa_L).
    /// Holds its names / educational text and handles its own highlight.
    /// Requires a Collider on the same GameObject for ray selection.
    /// </summary>
    [DisallowMultipleComponent]
    public class PelvicAnatomyStructure : MonoBehaviour
    {
        [Header("Identity")]
        [SerializeField] private string structureId;
        [SerializeField] private AnatomyLayer layer = AnatomyLayer.Bones;

        [Header("Names (English = primary app language)")]
        [SerializeField] private string displayNameEn;
        [SerializeField] private string latinName;

        [Header("Other languages (not shown yet - for later localization)")]
        [SerializeField] private string displayNameTr;
        [SerializeField] private string displayNamePt;

        [Header("Educational content in English (to be written by the team)")]
        [TextArea(3, 12)]
        [SerializeField] private string educationalInfo;

        [Header("Highlight")]
        [SerializeField] private Color highlightColor = new Color(1f, 0.78f, 0.25f, 1f);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Renderer[] renderers;
        private MaterialPropertyBlock propertyBlock;

        public string StructureId => structureId;
        public AnatomyLayer Layer => layer;
        public string DisplayNameEn => displayNameEn;
        public string DisplayNameTr => displayNameTr;
        public string DisplayNamePt => displayNamePt;
        public string LatinName => latinName;
        public string EducationalInfo => educationalInfo;
        public bool IsHighlighted { get; private set; }

        private void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        /// <summary>Tints the structure with the highlight colour (no material copies are created).</summary>
        public void SetHighlighted(bool on)
        {
            IsHighlighted = on;
            if (renderers == null || renderers.Length == 0)
                renderers = GetComponentsInChildren<Renderer>(true);

            foreach (var r in renderers)
            {
                if (r == null) continue;
                if (!on)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }

                if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();
                r.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(BaseColorId, highlightColor); // URP Lit
                propertyBlock.SetColor(ColorId, highlightColor);     // Built-in fallback
                r.SetPropertyBlock(propertyBlock);
            }
        }

#if UNITY_EDITOR
        /// <summary>Editor-only: fills identity/name fields (used by the FBX postprocessor and setup tool).</summary>
        public void EditorSetMetadata(string id, string nameEn, string nameTr, string namePt, string latin, AnatomyLayer anatomyLayer)
        {
            structureId = id;
            displayNameEn = nameEn;
            if (string.IsNullOrEmpty(displayNameTr)) displayNameTr = nameTr;
            if (string.IsNullOrEmpty(displayNamePt)) displayNamePt = namePt;
            latinName = latin;
            layer = anatomyLayer;
        }
#endif
    }
}
