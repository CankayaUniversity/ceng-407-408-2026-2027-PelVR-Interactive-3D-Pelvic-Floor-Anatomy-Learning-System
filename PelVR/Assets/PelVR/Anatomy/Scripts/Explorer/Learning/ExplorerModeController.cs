using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Public API for Learning / Atlas modes (desktop now, XR panels later). UI classes call this instead of the services directly.
    /// Learning: one category at a time (stable ids: bones, joints, muscles, ligaments_support, pelvimetry, organs); only the category's
    /// structures are selectable, reference layers are transparent and not pickable. Atlas: the Version 3 explorer behaviour.
    /// </summary>
    [DisallowMultipleComponent]
    public class ExplorerModeController : MonoBehaviour
    {
        public const string DefaultCategory = "bones";

        [SerializeField] private BoneAnatomyExplorer explorer;
        [SerializeField] private AnatomyEducationCatalog education;
        [SerializeField] private ExplorerMode startMode = ExplorerMode.Learning;
        [SerializeField] private string startCategory = DefaultCategory;

        public event Action<ExplorerMode> ModeChanged;
        public event Action<string> CategoryChanged;
        public event Action<AnatomyLanguage> LanguageChanged;
        /// <summary>Selected catalog entry and its education concept (either may be null).</summary>
        public event Action<ConceptEntry, EducationConcept> SelectionChanged;

        public ExplorerMode Mode { get; private set; } = ExplorerMode.Atlas;
        public string Category { get; private set; }
        public AnatomyEducationCatalog Education => education;
        public BoneAnatomyExplorer Explorer => explorer;
        public AnatomyLanguage Language => ExplorerLanguage.Current;
        public EducationConcept SelectedConcept { get; private set; }
        /// <summary>Concept shown without a 3D selection (missing structure, measurement, landmark).</summary>
        public EducationConcept InfoOnlyConcept { get; private set; }
        public IReadOnlyCollection<string> SelectableStructures => selectable;

        private readonly HashSet<string> selectable = new HashSet<string>(StringComparer.Ordinal);
        private bool initialized;

        private void Start()
        {
            Initialize();
            SetMode(startMode);
        }

        private void OnDestroy()
        {
            ExplorerLanguage.Changed -= OnLanguage;
            if (explorer != null && explorer.Selection != null) explorer.Selection.SelectionChanged -= OnSelection;
        }

        public void Initialize()
        {
            if (initialized) return;
            initialized = true;
            explorer.Selection.Initialize();
            explorer.Measurements.Initialize();
            explorer.Selection.SelectionChanged += OnSelection;
            ExplorerLanguage.Changed += OnLanguage;
        }

        private void OnLanguage(AnatomyLanguage l) => LanguageChanged?.Invoke(l);

        private void OnSelection(ConceptEntry e)
        {
            if (e != null) InfoOnlyConcept = null;
            SelectedConcept = education != null ? education.ForEntry(e) : null;
            SelectionChanged?.Invoke(e, SelectedConcept);
        }

        // ------------------------------------------------------------------ mode / category
        public void SetMode(ExplorerMode mode)
        {
            Initialize();
            Mode = mode;
            InfoOnlyConcept = null;
            explorer.Selection.Clear();
            explorer.Selection.ClearHover();
            explorer.Visibility.ResetAll();
            explorer.Measurements.HideAll();
            selectable.Clear();
            if (mode == ExplorerMode.Learning)
            {
                explorer.Selection.SetLevel(SelectionLevel.WholeBone);
                ApplyCategory(string.IsNullOrEmpty(Category) ? startCategory : Category, false, true);
            }
            else
            {
                explorer.Selection.SetLevel(SelectionLevel.Region);
                explorer.Orbit.ResetView();
            }
            ModeChanged?.Invoke(mode);
        }

        /// <summary>Category by stable id. Inactive categories (organs) are refused and return false.</summary>
        public bool SetCategory(string categoryId)
        {
            var cat = education != null ? education.GetCategory(categoryId) : null;
            if (cat == null || !cat.active) return false;
            if (Mode != ExplorerMode.Learning) { Category = categoryId; SetMode(ExplorerMode.Learning); return true; }
            ApplyCategory(categoryId, true, true);
            return true;
        }

        public bool IsCategoryActive(string categoryId)
        {
            var cat = education != null ? education.GetCategory(categoryId) : null;
            return cat != null && cat.active;
        }

        private void ApplyCategory(string id, bool clearSelection, bool moveCamera)
        {
            var cat = education != null ? education.GetCategory(id) : null;
            if (cat == null || !cat.active) cat = education != null ? education.GetCategory(DefaultCategory) : null;
            if (cat == null) return;
            Category = cat.id;
            InfoOnlyConcept = null;
            if (clearSelection) explorer.Selection.Clear();
            explorer.Selection.SetLevel(SelectionLevel.WholeBone);
            var vis = explorer.Visibility;
            vis.ClearReferences();
            selectable.Clear();
            var selectableLayers = new HashSet<string>(cat.selectableLayers);
            foreach (var c in education.InCategory(cat.id, false))
            {
                if (c.role == "detail_contact_region") continue;
                foreach (var s in c.selectionIds) AddStructures(s);
            }
            // categories that select whole layers (bones, pelvimetry) also allow every mesh of that layer
            foreach (var m in explorer.Selection.Database.meshes)
                if (selectableLayers.Contains(m.layer) && (m.layer == "Bones" || cat.id == "pelvimetry")) selectable.Add(m.structureId);
            var visibleLayers = new HashSet<string>(cat.visibleLayers);
            var referenceLayers = new HashSet<string>(cat.referenceLayers);
            foreach (var m in explorer.Selection.Database.meshes)
            {
                bool inLayer = visibleLayers.Contains(m.layer);
                bool show = inLayer || referenceLayers.Contains(m.layer);
                vis.SetVisible(m.structureId, show, false);
                bool pickable = inLayer && selectableLayers.Contains(m.layer) && selectable.Contains(m.structureId);
                if (!pickable) selectable.Remove(m.structureId);
                if (show && !pickable) vis.SetReference(m.structureId, true, false);
            }
            vis.NotifyChanged();
            explorer.Measurements.HideAll();
            if (cat.showLandmarks) explorer.Measurements.SetLandmarksVisible(true);
            if (moveCamera) explorer.Orbit.SetView(ParseView(cat.view), false);
            CategoryChanged?.Invoke(cat.id);
        }

        private static AnatomicalView ParseView(string v)
        {
            switch (v)
            {
                case "posterior": return AnatomicalView.Posterior;
                case "superior": return AnatomicalView.Superior;
                case "inferior": return AnatomicalView.Inferior;
                case "left": return AnatomicalView.LeftLateral;
                case "right": return AnatomicalView.RightLateral;
                default: return AnatomicalView.Anterior;
            }
        }

        private void AddStructures(string selectionKey)
        {
            var e = ResolveKey(selectionKey);
            if (e != null) foreach (var s in explorer.Selection.StructuresOf(e)) selectable.Add(s);
        }

        /// <summary>
        /// Catalog entry for an education selection id. Whole-mesh concepts are listed in the region data as
        /// "Structure:concept[.side]" but live in the catalog as the structure's whole entry; both forms resolve here.
        /// </summary>
        public ConceptEntry ResolveKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            var cat = explorer.Selection.Catalog;
            var e = cat.Get(key);
            if (e != null) return e;
            int colon = key.IndexOf(':');
            if (colon < 0) return cat.GetWhole(key);
            if (key.StartsWith("bilateral:", StringComparison.Ordinal) || key.StartsWith("group:", StringComparison.Ordinal)) return null;
            var whole = cat.GetWhole(key.Substring(0, colon));
            if (whole == null) return null;
            var concept = key.Substring(colon + 1);
            int dot = concept.LastIndexOf('.');
            if (dot > 0 && (concept.EndsWith(".L") || concept.EndsWith(".R"))) concept = concept.Substring(0, dot);
            return whole.ConceptId == concept ? whole : null;
        }

        public void SetSelectionLevel(SelectionLevel level) => explorer.Selection.SetLevel(level);

        // ------------------------------------------------------------------ selection / information
        /// <summary>
        /// Shows a concept. In-model structures are selected in 3D (bilateral key first, then group, then side, then first part);
        /// measurements are drawn; missing structures and landmarks are shown as information only (no misleading highlight).
        /// Returns true when something was selected or drawn in 3D.
        /// </summary>
        public bool SelectConcept(string conceptId, string side = null)
        {
            var c = education != null ? education.Get(conceptId) : null;
            if (c == null) return false;
            if (Mode == ExplorerMode.Learning && c.category != Category && IsCategoryActive(c.category)) ApplyCategory(c.category, false, false);
            if (c.role == "measurement") return ShowMeasurement(c);
            var key = c.InModel ? BestKey(c, side) : null;
            var entry = key != null ? ResolveKey(key) : null;
            if (entry == null)
            {
                ShowInfoOnly(c);
                return false;
            }
            if (Mode == ExplorerMode.Learning)
            {
                // members outside the category's pickable layers (e.g. SI joint surfaces on the bones, the SI joint inside the sacroiliac
                // ligament group) are shown as reference: the highlight is drawn opaque on the transparent mesh; they stay non-pickable
                // and are reset with the next category
                bool changed = false;
                foreach (var st in explorer.Selection.StructuresOf(entry))
                    if (!explorer.Visibility.IsVisible(st)) { explorer.Visibility.SetVisible(st, true, false); explorer.Visibility.SetReference(st, true, false); changed = true; }
                if (changed) explorer.Visibility.NotifyChanged();
            }
            explorer.Selection.Select(entry);
            explorer.FocusSelection();
            return true;
        }

        public void ShowInfoOnly(EducationConcept c)
        {
            explorer.Selection.Clear();
            InfoOnlyConcept = c;
            SelectionChanged?.Invoke(null, c);
        }

        private bool ShowMeasurement(EducationConcept c)
        {
            var ms = explorer.Measurements;
            AnatomyMeasurementSystem.MeasurementState state = null;
            foreach (var s in ms.States) ms.SetVisible(s, false);
            foreach (var s in ms.States) if (s.Record.id == c.conceptId) state = s;
            ShowInfoOnly(c);
            if (state == null || !state.Supported) return false;
            ms.SetVisible(state, true);
            explorer.Orbit.SetView(MeasurementView(c.conceptId), false);
            return true;
        }

        /// <summary>Camera view in which a measurement line is not hidden by bone.</summary>
        public static AnatomicalView MeasurementView(string id)
        {
            switch (id)
            {
                case "anatomical_conjugate": case "obstetric_conjugate": case "diagonal_conjugate":
                case "transverse_inlet_diameter": case "oblique_inlet_diameter": return AnatomicalView.Superior;   // inlet plane
                default: return AnatomicalView.Inferior;   // interspinous, intertuberous, AP outlet, subpubic angle
            }
        }

        /// <summary>Model value line for a measurement concept, or null.</summary>
        public string DescribeMeasurement(string conceptId)
        {
            foreach (var s in explorer.Measurements.States)
                if (s.Record.id == conceptId) return explorer.Measurements.Describe(s, Language, explorer.Selection.Database);
            return null;
        }

        private string BestKey(EducationConcept c, string side)
        {
            if (c == null || c.selectionIds.Length == 0) return null;
            string first = null, sided = null, bilateral = null, group = null;
            foreach (var k in c.selectionIds)
            {
                if (ResolveKey(k) == null) continue;
                first ??= k;
                if (k.StartsWith("bilateral:", StringComparison.Ordinal)) bilateral = k;
                else if (k.StartsWith("group:", StringComparison.Ordinal)) group ??= k;
                else if (side != null && k.EndsWith("." + side, StringComparison.Ordinal)) sided ??= k;
            }
            return sided ?? bilateral ?? group ?? first;
        }

        public EducationConcept GetConceptInformation(string conceptId) => education != null ? education.Get(conceptId) : null;

        /// <summary>Parent, children and model-contact neighbours that exist in the education data (student-facing items only).</summary>
        public List<EducationConcept> GetRelatedConcepts(string conceptId)
        {
            var list = new List<EducationConcept>();
            var c = GetConceptInformation(conceptId);
            if (c == null) return list;
            void Add(string id)
            {
                var r = education.Get(id);
                if (r != null && r != c && AnatomyEducationCatalog.IsLearningItem(r) && !list.Contains(r)) list.Add(r);
            }
            foreach (var id in c.parent) Add(id);
            foreach (var id in c.children) Add(id);
            foreach (var id in c.modelContacts) Add(id);
            return list;
        }

        public List<EducationConcept> Search(string query, bool currentCategoryOnly = false) =>
            education != null ? education.Search(query, currentCategoryOnly && Mode == ExplorerMode.Learning ? Category : null) : new List<EducationConcept>();

        // ------------------------------------------------------------------ language / visibility / view
        public void SetLanguage(AnatomyLanguage language) => ExplorerLanguage.Current = language;

        public void SetLayerVisibility(string layer, bool on) => explorer.Visibility.SetLayerVisible(layer, on);

        /// <summary>Keeps mode, category and language; clears selection and restores the mode's default visibility and camera.</summary>
        public void ResetView()
        {
            explorer.ResetAll();
            InfoOnlyConcept = null;
            if (Mode == ExplorerMode.Learning) ApplyCategory(Category ?? startCategory, true, true);
            SelectionChanged?.Invoke(null, null);
        }

#if UNITY_EDITOR
        public void EditorSetup(BoneAnatomyExplorer e, AnatomyEducationCatalog edu, ExplorerMode mode = ExplorerMode.Learning)
        {
            explorer = e; education = edu; startMode = mode; startCategory = DefaultCategory;
        }
#endif
    }
}
