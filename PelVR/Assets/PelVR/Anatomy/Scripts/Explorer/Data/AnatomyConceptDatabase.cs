using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>Display language of anatomical terminology. (Named to avoid clashes with other team types such as PelVR.Lang.)</summary>
    public enum AnatomyLanguage { English = 0, Turkish = 1, Portuguese = 2, Latin = 3 }

    /// <summary>How much of the anatomy a click on a bone selects.</summary>
    public enum SelectionLevel { WholeBone = 0, Region = 1, Detail = 2 }

    /// <summary>Anatomy module layers. Only layers with real geometry report as available.</summary>
    public enum ExplorerLayer { Bones = 0, Joints = 1, Ligaments = 2, Muscles = 3, Organs = 4, ConnectiveTissue = 5 }

    [Serializable]
    public class LocalizedName
    {
        public string en = "";
        public string tr = "";
        public string pt = "";
        public string la = "";

        public string Raw(AnatomyLanguage language)
        {
            switch (language)
            {
                case AnatomyLanguage.Turkish: return tr;
                case AnatomyLanguage.Portuguese: return pt;
                case AnatomyLanguage.Latin: return la;
                default: return en;
            }
        }

        /// <summary>Name in the requested language; falls back to English when a translation is missing.</summary>
        public string Get(AnatomyLanguage language)
        {
            var s = Raw(language);
            return string.IsNullOrEmpty(s) ? en : s;
        }

        public bool Has(AnatomyLanguage language) => !string.IsNullOrEmpty(Raw(language));
    }

    /// <summary>One row of PelVR_Anatomy_Terminology.csv.</summary>
    [Serializable]
    public class TermRecord
    {
        public string conceptId;
        public string layer;
        public string selectionType;
        public string laterality;
        public string parentConcept;
        public LocalizedName name = new LocalizedName();
        public string sourcePages;
        public string sourceKind;
        public string implementationNote;
        public string reviewStatus;
        public string genderPt;
        public string genderLa;
        public string assetStatus;
    }

    [Serializable]
    public class AtomicRegion
    {
        public int id;
        public string part;
        public string[] details = Array.Empty<string>();
        public int faces;
    }

    /// <summary>A concept on one mesh = a union of mesh-local atomic region ids.</summary>
    [Serializable]
    public class RegionSelection
    {
        public string selectionId;     // "<structure_id>:<concept_id>[.<side>]"
        public string conceptId;
        public string selectionType;   // optional per-region type (e.g. contact_region_mask, source_subdivision)
        public string side;            // L, R or midline
        public string sourceKey;
        public int[] atomicIds = Array.Empty<int>();
        public int faceCount;
        public LocalizedName name = new LocalizedName();
        public string sourcePages;
        public string validationStatus;
    }

    /// <summary>All region data of one physical mesh. Atomic ids are mesh-local: key = (structureId, atomicId).</summary>
    [Serializable]
    public class MeshRegionSet
    {
        public string structureId;
        public string meshObject;
        public int faceCount;
        public string layer = "Bones";   // Bones | Muscles | Ligaments | ConnectiveTissue | Joints
        public string visibilityGroup;   // pelvis | vertebrae | femurs | muscles_deep | muscles_pelvic_wall | muscles_superficial
        public string geometrySource;
        public bool licensePending;
        public string wholeConceptId;
        public string wholeSide;
        public string wholeNote;
        public string wholeSourcePages;
        public LocalizedName wholeName = new LocalizedName();
        public List<AtomicRegion> atoms = new List<AtomicRegion>();
        public List<RegionSelection> selections = new List<RegionSelection>();
    }

    /// <summary>Joint concept spanning several meshes, or a bilateral (L+R) concept.</summary>
    [Serializable]
    public class ConceptGroup
    {
        public string key;
        public string conceptId;
        public string side;
        public bool wholeMesh;
        public string groupKind = "joint";                   // joint | structure_group
        public string[] members = Array.Empty<string>();     // selection ids
        public string[] landmarks = Array.Empty<string>();   // landmark ids
        public LocalizedName name = new LocalizedName();
        public string sourcePages;
        public string note;
    }

    [Serializable]
    public class LandmarkRecord
    {
        public string id;
        public string objectName;
        public string parent;
        public string conceptId;
        public string side;
        public string status;
        public string note;
        public bool schematic;
        public Vector3 restBlenderMm;   // Blender world mm (+X left, -Y anterior, +Z superior)
        public LocalizedName name = new LocalizedName();
    }

    [Serializable]
    public class MeasurementRecord
    {
        public string id;
        public bool isAngle;
        public string[] points = Array.Empty<string>();
        public bool hasModelValue;
        public float modelValue;        // mm or degrees, rest pose, from the export package
        public bool requiresSurface;
        public string status;
        public string textbookReference;
        public string note;
        public LocalizedName name = new LocalizedName();
    }

    /// <summary>A required structure without geometry; listed so it is never silently dropped.</summary>
    [Serializable]
    public class MissingStructure
    {
        public string conceptId;
        public string reason;
        public LocalizedName name = new LocalizedName();
    }

    /// <summary>Textbook attachment text for a structure (source language English).</summary>
    [Serializable]
    public class StructureReference
    {
        public string structureId;
        public string origin;
        public string insertion;
        public string source;
        public string url;
    }

    [Serializable]
    public class UiString
    {
        public string key;
        public LocalizedName text = new LocalizedName();
    }

    /// <summary>
    /// Data imported from the Bones_v1 export package (Editor: PelVR > Bones > 2 - Import Bones_v1 Data).
    /// Runtime code never parses JSON/CSV; it reads this asset.
    /// </summary>
    [CreateAssetMenu(menuName = "PelVR/Anatomy Concept Database", fileName = "PelVR_ConceptDatabase")]
    public class AnatomyConceptDatabase : ScriptableObject
    {
        public string packageVersion;
        public string idScope;
        public string statusNote;
        public List<TermRecord> terms = new List<TermRecord>();
        public List<MeshRegionSet> meshes = new List<MeshRegionSet>();
        public List<ConceptGroup> jointGroups = new List<ConceptGroup>();
        public List<ConceptGroup> bilateral = new List<ConceptGroup>();
        public List<LandmarkRecord> landmarks = new List<LandmarkRecord>();
        public List<MeasurementRecord> measurements = new List<MeasurementRecord>();
        public List<UiString> uiStrings = new List<UiString>();
        public List<MissingStructure> missing = new List<MissingStructure>();
        public List<StructureReference> references = new List<StructureReference>();

        public bool HasLayer(string layer) => meshes.Exists(m => m.layer == layer);

        public StructureReference GetReference(string structureId) => references.Find(r => r.structureId == structureId);

        [NonSerialized] private Dictionary<string, TermRecord> termIndex;
        [NonSerialized] private Dictionary<string, MeshRegionSet> meshIndex;
        [NonSerialized] private Dictionary<string, UiString> uiIndex;

        private void BuildIndex()
        {
            if (termIndex != null) return;
            termIndex = new Dictionary<string, TermRecord>(StringComparer.Ordinal);
            foreach (var t in terms) if (!string.IsNullOrEmpty(t.conceptId)) termIndex[t.conceptId] = t;
            meshIndex = new Dictionary<string, MeshRegionSet>(StringComparer.Ordinal);
            foreach (var m in meshes) meshIndex[m.structureId] = m;
            uiIndex = new Dictionary<string, UiString>(StringComparer.Ordinal);
            foreach (var u in uiStrings) uiIndex[u.key] = u;
        }

        public void InvalidateIndex() { termIndex = null; meshIndex = null; uiIndex = null; }

        public TermRecord GetTerm(string conceptId)
        {
            BuildIndex();
            return conceptId != null && termIndex.TryGetValue(conceptId, out var t) ? t : null;
        }

        public MeshRegionSet GetMesh(string structureId)
        {
            BuildIndex();
            return structureId != null && meshIndex.TryGetValue(structureId, out var m) ? m : null;
        }

        /// <summary>UI label in the given language (Latin falls back to English labels).</summary>
        public string Ui(string key, AnatomyLanguage language)
        {
            BuildIndex();
            return uiIndex.TryGetValue(key, out var u) ? u.text.Get(language) : key;
        }
    }
}
