using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Lets the explorer run on a computer without the Education_v1 package: the interface texts, layers and view presets come from a
    /// shared core asset, and the structures are listed from the model's own database. Names are taken over as they are;
    /// descriptions stay empty, because only the education package has them.
    /// </summary>
    public static class AnatomyCatalogFallback
    {
        public static AnatomyEducationCatalog Build(AnatomyEducationCatalog core, AnatomyConceptCatalog model)
        {
            var result = ScriptableObject.CreateInstance<AnatomyEducationCatalog>();
            result.name = "ModelOnlyCatalog";
            result.hideFlags = HideFlags.DontSave;
            result.version = core.version;
            result.categories = core.categories;
            result.uiStrings = core.uiStrings;
            result.explorer = core.explorer;

            var concepts = new Dictionary<string, EducationConcept>(StringComparer.Ordinal);
            var keys = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var entry in model.Entries)
            {
                if (string.IsNullOrEmpty(entry.ConceptId) || entry.Kind == ConceptEntryKind.Landmark) continue;
                if (!concepts.TryGetValue(entry.ConceptId, out var concept))
                {
                    concept = new EducationConcept
                    {
                        conceptId = entry.ConceptId, name = entry.Term != null ? entry.Term.name : entry.Name, layer = entry.Layer, category = CategoryOf(core, entry.Layer),
                        role = RoleOf(entry.Kind), laterality = entry.Term?.laterality, modelStatus = "in_model",
                    };
                    concepts.Add(entry.ConceptId, concept);
                    keys.Add(entry.ConceptId, new List<string>());
                    result.concepts.Add(concept);
                }
                else if (concept.role == "detail_contact_region") concept.role = RoleOf(entry.Kind);
                keys[entry.ConceptId].Add(entry.Kind == ConceptEntryKind.WholeBone ? entry.PrimaryStructureId : entry.Key);
            }
            var children = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var concept in result.concepts)
            {
                concept.selectionIds = keys[concept.conceptId].ToArray();
                string parent = model.Database.GetTerm(concept.conceptId)?.parentConcept;
                if (string.IsNullOrEmpty(parent) || parent == concept.conceptId || !concepts.ContainsKey(parent)) continue;
                concept.parent = new[] { parent };
                if (!children.TryGetValue(parent, out var list)) children[parent] = list = new List<string>();
                list.Add(concept.conceptId);
            }
            foreach (var pair in children) concepts[pair.Key].children = pair.Value.ToArray();
            return result;
        }

        static string CategoryOf(AnatomyEducationCatalog core, string layer)
        {
            foreach (var category in core.categories)
                if (!category.showLandmarks && Array.IndexOf(category.selectableLayers, layer) >= 0) return category.id;
            return null;
        }

        static string RoleOf(ConceptEntryKind kind)
        {
            switch (kind)
            {
                case ConceptEntryKind.Region: return "region";
                case ConceptEntryKind.Group: return "group";
                case ConceptEntryKind.ContactMask:
                case ConceptEntryKind.SourceSubdivision:
                case ConceptEntryKind.SchematicRegion: return "detail_contact_region";
                default: return "structure";
            }
        }
    }
}
