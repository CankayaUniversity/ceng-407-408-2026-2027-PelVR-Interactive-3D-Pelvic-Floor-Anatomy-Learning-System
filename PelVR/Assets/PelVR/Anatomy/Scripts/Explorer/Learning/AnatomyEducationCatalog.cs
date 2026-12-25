using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    public enum ExplorerMode { Atlas = 0, Learning = 1 }

    [Serializable]
    public class EducationCategory
    {
        public string id;                // stable id: bones | joints | muscles | ligaments_support | pelvimetry | organs
        public int order;                // display order only
        public bool active = true;       // false = shown but not usable yet (organs)
        public string view = "anterior"; // default camera view for the category
        public bool showLandmarks;       // pelvimetry
        public LocalizedName name = new LocalizedName();
        public string[] selectableLayers = Array.Empty<string>();
        public string[] visibleLayers = Array.Empty<string>();
        public string[] referenceLayers = Array.Empty<string>();
    }

    [Serializable]
    public class EducationSource
    {
        public string id;
        public string title;
        public string url;
        public string kind;
    }

    [Serializable]
    public class EducationConcept
    {
        public string conceptId;
        public string category;          // learning category id (see EducationCategory.id)
        public string role;              // structure | region | group | detail_contact_region | landmark | measurement | organ_future_phase | space
        public string layer;
        public string laterality;
        public LocalizedName name = new LocalizedName();
        public bool hasWholeStructureLabel;
        public string modelStatus;       // in_model | missing_documented | not_modelled | landmark_data | measurement_data
        public string licenseStatus;     // public | license_pending | n/a
        public string[] selectionIds = Array.Empty<string>();
        public string coursePages;
        public string[] coursePagesText = Array.Empty<string>();
        public string[] coursePagesVisual = Array.Empty<string>();
        public bool hasInfoText;
        public LocalizedName infoText = new LocalizedName();
        public string infoStatus;        // draft_from_sources | no_description_source | no_source_yet
        public string[] sources = Array.Empty<string>();
        public string infoNote;
        // V3.4 structured card fields (split from the same sourced text; empty when not separable)
        public bool hasDefinition, hasLocation, hasFunction;
        public LocalizedName definition = new LocalizedName();
        public LocalizedName location = new LocalizedName();
        public LocalizedName function = new LocalizedName();
        public string reviewStatus = "pending_expert_review";
        public string[] parent = Array.Empty<string>();
        public string[] children = Array.Empty<string>();
        public string[] modelContacts = Array.Empty<string>();

        public bool InModel => modelStatus == "in_model";
        /// <summary>In the 3D model, or available as model data (measurement, landmark).</summary>
        public bool IsAvailable => InModel || modelStatus == "measurement_data" || modelStatus == "landmark_data";
    }

    /// <summary>
    /// Learning/Atlas education data (Education_v1), built in the editor from PelVR_Anatomy_Education_v1.json.
    /// All texts are drafts awaiting expert review. Selection ids are copied unchanged from the region packages.
    /// </summary>
    [CreateAssetMenu(menuName = "PelVR/Anatomy Education Catalog", fileName = "PelVR_Anatomy_EducationCatalog")]
    public class AnatomyEducationCatalog : ScriptableObject
    {
        public string version;
        public string reviewStatus;
        public List<EducationCategory> categories = new List<EducationCategory>();
        public List<EducationConcept> concepts = new List<EducationConcept>();
        public List<EducationSource> sources = new List<EducationSource>();
        public List<UiString> uiStrings = new List<UiString>();
        /// <summary>V3.4 explorer configuration (layers, view presets, tree placement, opacity levels, default view). Unused by V3.3.</summary>
        public ExplorerConfig explorer = new ExplorerConfig();

        [NonSerialized] private Dictionary<string, EducationConcept> byId;
        [NonSerialized] private Dictionary<string, EducationConcept> bySelection;
        [NonSerialized] private Dictionary<string, string[]> searchKeys;

        public void InvalidateIndex() { byId = null; bySelection = null; searchKeys = null; }

        private void BuildIndex()
        {
            byId = new Dictionary<string, EducationConcept>(StringComparer.Ordinal);
            bySelection = new Dictionary<string, EducationConcept>(StringComparer.Ordinal);
            searchKeys = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (var c in concepts)
            {
                byId[c.conceptId] = c;
                foreach (var s in c.selectionIds)
                    if (!bySelection.ContainsKey(s) || c.role != "detail_contact_region") bySelection[s] = c;
                searchKeys[c.conceptId] = new[]
                {
                    Normalize(c.name.en), Normalize(c.name.tr), Normalize(c.name.pt), Normalize(c.name.la), Normalize(c.conceptId.Replace('_', ' '))
                };
            }
        }

        public EducationConcept Get(string conceptId)
        {
            if (byId == null) BuildIndex();
            return conceptId != null && byId.TryGetValue(conceptId, out var c) ? c : null;
        }

        /// <summary>Education concept for a selected catalog entry (by selection key, then by concept id).</summary>
        public EducationConcept ForEntry(ConceptEntry entry)
        {
            if (entry == null) return null;
            if (byId == null) BuildIndex();
            if (entry.Key != null && bySelection.TryGetValue(entry.Key, out var c)) return c;
            return Get(entry.ConceptId);
        }

        public EducationCategory GetCategory(string id) => categories.Find(c => c.id == id);

        public List<EducationConcept> InCategory(string id, bool learningItemsOnly = true)
        {
            var list = new List<EducationConcept>();
            foreach (var c in concepts)
                if (c.category == id && (!learningItemsOnly || IsLearningItem(c))) list.Add(c);
            return list;
        }

        /// <summary>Items shown in the student lists: structures, groups, regions, pelvimetry items. Contact masks stay technical.</summary>
        public static bool IsLearningItem(EducationConcept c) =>
            c.role == "structure" || c.role == "group" || c.role == "region" || c.role == "measurement" || c.role == "landmark" || c.role == "space";

        public string Ui(string key, AnatomyLanguage language)
        {
            var s = uiStrings.Find(u => u.key == key);
            return s != null ? s.text.Get(language) : key;
        }

        public EducationSource GetSource(string sourceRef)
        {
            if (string.IsNullOrEmpty(sourceRef)) return null;
            var id = sourceRef.Split(':')[0].Trim();
            return sources.Find(s => s.id == id);
        }

        /// <summary>Search across EN/TR/PT/LA names and concept ids. Accent-, case- and Turkish-dotted-i-insensitive.</summary>
        public List<EducationConcept> Search(string query, string categoryId = null, bool learningItemsOnly = true)
        {
            if (byId == null) BuildIndex();
            var q = Normalize(query);
            var result = new List<EducationConcept>();
            if (q.Length == 0) return result;
            var tokens = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var c in concepts)
            {
                if (categoryId != null && c.category != categoryId) continue;
                if (learningItemsOnly && !IsLearningItem(c)) continue;
                var keys = searchKeys[c.conceptId];
                bool all = true;
                foreach (var t in tokens)
                {
                    bool found = false;
                    foreach (var k in keys) if (k.Contains(t)) { found = true; break; }
                    if (!found) { all = false; break; }
                }
                if (all) result.Add(c);
            }
            return result;
        }

        /// <summary>Lower-case, accents removed, Turkish ı/İ folded to i, punctuation to spaces.</summary>
        public static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (var ch in s)
            {
                switch (ch)
                {
                    case 'İ': case 'I': case 'ı': case 'i': sb.Append('i'); continue;
                    case 'ß': sb.Append("ss"); continue;
                }
                sb.Append(ch);
            }
            var decomposed = sb.ToString().Normalize(NormalizationForm.FormD);
            sb.Clear();
            foreach (var ch in decomposed)
            {
                var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat == UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
                else if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
            }
            return sb.ToString().Trim();
        }
    }
}
