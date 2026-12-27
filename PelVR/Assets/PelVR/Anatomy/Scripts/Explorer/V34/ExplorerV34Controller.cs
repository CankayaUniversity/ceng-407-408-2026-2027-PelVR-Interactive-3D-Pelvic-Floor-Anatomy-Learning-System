using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// V3.4 public API (desktop UI now; XR panels, guided learning, assessment or an AI assistant later).
    /// Four independent states: exploration mode, list category filter, model visibility (AnatomyViewStateService) and
    /// anatomical selection (AnatomyMultiSelection). Changing one never changes another implicitly; presets, Focus and
    /// measurement views are explicit user actions. The camera is only moved by Focus / camera buttons / Reset.
    /// </summary>
    [DisallowMultipleComponent]
    public class ExplorerV34Controller : MonoBehaviour
    {
        public class TreeNode
        {
            public EducationConcept Concept;
            public readonly List<TreeNode> Children = new List<TreeNode>();
            public bool Selectable;          // has geometry that resolves in the catalog
            public bool IsSecondaryPlacement; // reachable from a second parent (same concept)
        }

        [SerializeField] private BoneAnatomyExplorer explorer;
        [SerializeField] private AnatomyEducationCatalog education;
        [SerializeField] private AnatomyViewStateService viewState;
        [SerializeField] private AnatomyMultiSelection multi;
        [SerializeField] private AnatomyFocusService focus;
        [SerializeField] private AnatomyLabelService labels;
        [SerializeField] private PelvimetryTool pelvimetry;
        [SerializeField] private Material markerMaterial;
        [SerializeField] private float markerScale = 0.45f;

        public event Action<ExplorerMode> ModeChanged;
        public event Action<string> CategoryChanged;
        public event Action<AnatomyLanguage> LanguageChanged;
        public event Action SelectionChanged;
        public event Action ViewChanged;
        public event Action ToolChanged;

        public ExplorerMode Mode { get; private set; } = ExplorerMode.Learning;
        public string Category { get; private set; }
        public AnatomyEducationCatalog Education => education;
        public ExplorerConfig Config => education.explorer;
        public BoneAnatomyExplorer Explorer => explorer;
        public AnatomySelectionService Selection => explorer.Selection;
        public AnatomyViewStateService View => viewState;
        public AnatomyMultiSelection Multi => multi;
        public AnatomyFocusService FocusService => focus;
        public AnatomyLabelService Labels => labels;
        public PelvimetryTool Pelvimetry => pelvimetry;
        public AnatomyLanguage Language => ExplorerLanguage.Current;
        public ViewPreset CustomView { get; private set; }
        public string ActivePresetId { get; private set; }
        public bool AllLandmarksShown { get; private set; }
        public bool Initialized { get; private set; }

        /// <summary>What Focus, the view buttons and Reset act on: the desktop orbit camera unless a rig is set (VR turns the model instead).</summary>
        public IAnatomyViewRig ViewRig
        {
            get => viewRig ?? explorer.Orbit;
            set { viewRig = value; focus.Rig = value; }
        }

        private IAnatomyViewRig viewRig;
        private bool defaultViewApplied;

        private readonly Dictionary<string, List<string>> conceptStructureCache = new Dictionary<string, List<string>>();

        private void Start()
        {
            Initialize();
            if (!defaultViewApplied) ApplyDefaultView();
        }

        private void OnDestroy() { ExplorerLanguage.Changed -= OnLanguage; }

        public void Initialize()
        {
            if (Initialized) return;
            Initialized = true;
            Selection.Initialize();
            explorer.Measurements.Initialize();
            multi.Initialize();
            viewState.Initialize(Config, ConceptStructures);
            labels.Initialize(c => ResolveConcept(c, null));
            pelvimetry.Initialize();
            multi.Changed += () => SelectionChanged?.Invoke();
            viewState.Changed += () => ViewChanged?.Invoke();
            pelvimetry.Changed += () => ToolChanged?.Invoke();
            ExplorerLanguage.Changed += OnLanguage;
            RestyleMarkers();
        }

        private void OnLanguage(AnatomyLanguage l) => LanguageChanged?.Invoke(l);

        /// <summary>Landmark markers: small, one neutral colour, hidden by default (data and positions unchanged).</summary>
        private void RestyleMarkers()
        {
            foreach (var m in FindObjectsByType<LandmarkMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                foreach (var r in m.GetComponentsInChildren<Renderer>(true))
                {
                    if (markerMaterial != null) r.sharedMaterial = markerMaterial;
                    r.transform.localScale *= markerScale;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            explorer.Measurements.SetLandmarksVisible(false);
        }

        // ------------------------------------------------------------------ defaults / mode / category
        /// <summary>Data-driven start: ExplorerConfig.defaultPreset, defaultCamera, defaultMode, defaultLabels.</summary>
        public void ApplyDefaultView()
        {
            Initialize();
            defaultViewApplied = true;
            pelvimetry.Exit();
            multi.Clear();
            explorer.Selection.ClearHover();
            explorer.Selection.SetLevel(SelectionLevel.WholeBone);
            Mode = Config.defaultMode == "atlas" ? ExplorerMode.Atlas : ExplorerMode.Learning;
            if (Mode == ExplorerMode.Atlas) explorer.Selection.SetLevel(SelectionLevel.Region);
            labels.SetMode(Config.defaultLabels == "off" ? LabelMode.Off : Config.defaultLabels == "basic" ? LabelMode.Basic : LabelMode.Selected);
            AllLandmarksShown = false;
            explorer.Measurements.HideAll();
            ApplyPreset(Config.defaultPreset, false);
            ViewRig.ResetView();
            ViewRig.SetView(ParseView(Config.defaultCamera), false);
            Category = null;
            ModeChanged?.Invoke(Mode);
            CategoryChanged?.Invoke(Category);
        }

        /// <summary>Keeps camera, layer settings, selection and language. A technical selection is mapped to its structure in Learning.</summary>
        public void SetMode(ExplorerMode mode)
        {
            if (Mode == mode) return;
            Mode = mode;
            if (mode == ExplorerMode.Learning)
            {
                if (AllLandmarksShown) ShowAllLandmarks(false);
                var mapped = new List<ConceptEntry>();
                foreach (var e in multi.Items)
                {
                    var m = LearningEquivalent(e);
                    if (m != null && !mapped.Contains(m)) mapped.Add(m);
                }
                multi.SetItems(mapped);
            }
            ModeChanged?.Invoke(mode);
        }

        /// <summary>Learning shows only student concepts: technical entries map to their whole structure (or are dropped).</summary>
        public ConceptEntry LearningEquivalent(ConceptEntry e)
        {
            if (e == null) return null;
            var c = education.ForEntry(e);
            bool technical = e.Kind == ConceptEntryKind.ContactMask || e.Kind == ConceptEntryKind.SourceSubdivision || e.Kind == ConceptEntryKind.SchematicRegion
                             || e.Kind == ConceptEntryKind.Landmark || c == null || !AnatomyEducationCatalog.IsLearningItem(c);
            if (!technical) return e;
            return e.PrimaryStructureId != null ? Selection.Catalog.GetWhole(e.PrimaryStructureId) : (e.Parts.Count > 0 ? Selection.Catalog.GetWhole(e.Parts[0].StructureId) : null);
        }

        /// <summary>List filter only (no visibility or camera change). null = all categories.</summary>
        public void SetCategory(string categoryId)
        {
            Category = string.IsNullOrEmpty(categoryId) ? null : categoryId;
            labels.CategoryFilter = Category;
            CategoryChanged?.Invoke(Category);
        }

        /// <summary>Explicit "suggested view" for the active category (preset from data).</summary>
        public bool ApplyCategoryView()
        {
            var id = Category != null ? Config.PresetForCategory(Category) : null;
            return id != null && ApplyPreset(id);
        }

        // ------------------------------------------------------------------ presets / layers
        public bool ApplyPreset(string id, bool record = true)
        {
            var p = id == "custom" ? CustomView : Config.GetPreset(id);
            if (p == null) return false;
            viewState.ApplyPreset(p, record);
            ActivePresetId = id;
            if (p.opensTool == "pelvimetry") EnterPelvimetry();
            return true;
        }

        public void ShowWholeModel() => ApplyPreset("whole_model");

        public void SaveCustomView()
        {
            CustomView = viewState.CaptureAsPreset("custom", education.uiStrings.Find(u => u.key == "custom_view")?.text ?? new LocalizedName { en = "Custom view" });
            ActivePresetId = "custom";
            ViewChanged?.Invoke();
        }

        public void SetLayerVisible(string layer, bool on) => viewState.SetLayerVisible(layer, on);
        public void SetLayerOpacity(string layer, float a, bool record = true) => viewState.SetLayerOpacity(layer, a, record);
        public void SetLayerSelectable(string layer, bool on) => viewState.SetLayerSelectable(layer, on);

        // ------------------------------------------------------------------ concepts -> catalog
        public ConceptEntry ResolveKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            var cat = Selection.Catalog;
            var e = cat.Get(key);
            if (e != null) return e;
            int colon = key.IndexOf(':');
            if (colon < 0) return cat.GetWhole(key);
            if (key.StartsWith("bilateral:", StringComparison.Ordinal) || key.StartsWith("group:", StringComparison.Ordinal)) return null;
            var whole = cat.GetWhole(key.Substring(0, colon));
            if (whole == null) return null;
            var concept = key.Substring(colon + 1);
            if (concept.EndsWith(".L") || concept.EndsWith(".R")) concept = concept.Substring(0, concept.Length - 2);
            return whole.ConceptId == concept ? whole : null;
        }

        /// <summary>Entry for a concept: side "L"/"R" or null (bilateral / group / single).</summary>
        public ConceptEntry ResolveConcept(EducationConcept c, string side)
        {
            if (c == null) return null;
            string first = null, sided = null, bilateral = null, group = null;
            foreach (var k in c.selectionIds)
            {
                if (ResolveKey(k) == null) continue;
                first ??= k;
                if (k.StartsWith("bilateral:", StringComparison.Ordinal)) bilateral = k;
                else if (k.StartsWith("group:", StringComparison.Ordinal)) group ??= k;
                else if (side != null && IsSide(k, side)) sided ??= k;
            }
            var key = side != null ? (sided ?? null) : (bilateral ?? group ?? first);
            return key != null ? ResolveKey(key) : null;
        }

        // "OsCoxa_R:ilium.R" is a region of one side, "OsCoxa_R" a whole structure of one side.
        private static bool IsSide(string key, string side) =>
            key.EndsWith("." + side, StringComparison.Ordinal) || (key.IndexOf(':') < 0 && key.EndsWith("_" + side, StringComparison.Ordinal));

        public bool HasSides(EducationConcept c)
        {
            if (c == null) return false;
            bool l = false, r = false;
            foreach (var k in c.selectionIds) { if (IsSide(k, "L") && ResolveKey(k) != null) l = true; if (IsSide(k, "R") && ResolveKey(k) != null) r = true; }
            return l && r;
        }

        private IEnumerable<string> ConceptStructures(string conceptId)
        {
            if (conceptStructureCache.TryGetValue(conceptId, out var list)) return list;
            list = new List<string>();
            var c = education.Get(conceptId);
            if (c != null)
            {
                foreach (var k in c.selectionIds) { var e = ResolveKey(k); if (e != null) foreach (var s in Selection.StructuresOf(e)) if (!list.Contains(s)) list.Add(s); }
                foreach (var ch in c.children) foreach (var s in ConceptStructures(ch)) if (!list.Contains(s)) list.Add(s);
            }
            conceptStructureCache[conceptId] = list;
            return list;
        }

        // ------------------------------------------------------------------ selection (no camera change)
        public void SelectEntry(ConceptEntry e, bool additive = false)
        {
            if (pelvimetry.Active && pelvimetry.Current != null) pelvimetry.Clear();
            multi.Select(e, additive);
        }

        public bool SelectConcept(string conceptId, string side = null, bool additive = false)
        {
            var c = education.Get(conceptId);
            var e = ResolveConcept(c, side);
            if (e == null) return false;
            SelectEntry(e, additive);
            return true;
        }

        /// <summary>Switch the primary selection between both sides / left / right.</summary>
        public bool SetPrimarySide(string side)
        {
            var p = multi.Primary; if (p == null) return false;
            var c = education.ForEntry(p) ?? education.Get(p.ConceptId);
            var e = ResolveConcept(c, side);
            if (e == null) return false;
            multi.Replace(p, e);
            return true;
        }

        public void Deselect(ConceptEntry e) => multi.Remove(e);
        public void ClearSelection() { multi.Clear(); Selection.ClearHover(); }
        public void SetMultiSelect(bool on) => multi.MultiMode = on;
        public void SetSelectionLevel(SelectionLevel l) => Selection.SetLevel(l);

        public EducationConcept ConceptOf(ConceptEntry e) => e == null ? null : (education.ForEntry(e) ?? education.Get(e.ConceptId));

        // ------------------------------------------------------------------ visibility operations on the selection
        /// <summary>True when the primary selection is a part of a mesh (region hiding), false when whole meshes are hidden.</summary>
        public bool HideIsRegionLevel()
        {
            var p = multi.Primary;
            return p != null && p.Kind != ConceptEntryKind.WholeBone && p.Parts.TrueForAll(x => !x.WholeMesh && x.AtomicIds.Length > 0);
        }

        public void HideSelected()
        {
            if (multi.Items.Count == 0) return;
            var list = new List<ConceptEntry>(multi.Items);
            viewState.HideEntries(list, true);
            multi.Clear();
        }

        public void ShowSelected() { if (multi.Items.Count > 0) viewState.ShowEntries(multi.Items); }
        public void IsolateSelected() { if (multi.Items.Count > 0) viewState.Isolate(multi.Structures()); }
        public void GhostOthers() { if (multi.Items.Count > 0) viewState.GhostOthers(multi.Structures()); }
        /// <summary>Ends isolate / others-transparent / focus transparency and returns to the user's own visibility.</summary>
        public void RestorePreviousVisibility() { viewState.ClearFocusOccluders(false); viewState.EndOverlay(); }
        public void ShowAll() => viewState.ShowAll();
        public void Undo() => viewState.Undo();
        public void Redo() => viewState.Redo();
        public bool Focus() => focus.Focus();
        public void BackCamera() => focus.Back();
        public void ResetCamera() { ViewRig.ResetView(); }
        public void SetCameraView(AnatomicalView v) => ViewRig.SetView(v);
        public void ResetAll() => ApplyDefaultView();

        // ------------------------------------------------------------------ pelvimetry
        public void EnterPelvimetry() { multi.Clear(); pelvimetry.Enter(); }
        public void ExitPelvimetry() => pelvimetry.Exit();
        public bool ShowMeasurement(string id) { multi.Clear(); return pelvimetry.Show(id); }
        public void ApplyMeasurementView()
        {
            var root = explorer.Measurements.AnatomyRoot != null ? explorer.Measurements.AnatomyRoot : transform;
            ViewRig.SetView(pelvimetry.SuggestedView(root));
        }

        /// <summary>Atlas option: all landmarks (small neutral dots).</summary>
        public void ShowAllLandmarks(bool on)
        {
            AllLandmarksShown = on && Mode == ExplorerMode.Atlas;
            explorer.Measurements.SetLandmarksVisible(AllLandmarksShown);
            ViewChanged?.Invoke();
        }

        // ------------------------------------------------------------------ labels / language
        public void SetLabelMode(LabelMode m) => labels.SetMode(m);
        public void SetLanguage(AnatomyLanguage l) => ExplorerLanguage.Current = l;

        public static AnatomicalView ParseView(string v)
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

        // ------------------------------------------------------------------ student hierarchy
        /// <summary>
        /// Collapsible tree for one category from the catalog parent relations (+ display placements and secondary parents from data).
        /// Concepts without geometry are excluded (see AdditionalInfo). Concept ids are never changed or duplicated in the data.
        /// </summary>
        public List<TreeNode> BuildTree(string categoryId)
        {
            var display = new Dictionary<string, string>();
            foreach (var kv in Config.displayParent) display[kv.key] = kv.value;
            var items = new Dictionary<string, EducationConcept>();
            foreach (var c in education.InCategory(categoryId)) if (c.role == "structure" || c.role == "group" || c.role == "region") items[c.conceptId] = c;
            // also concepts displayed under this category from another category
            foreach (var kv in display) { var c = education.Get(kv.Key); var p = education.Get(kv.Value); if (c != null && p != null && p.category == categoryId && !items.ContainsKey(c.conceptId)) items[c.conceptId] = c; }
            bool HasGeometry(EducationConcept c) => ResolveConcept(c, null) != null;
            string ParentOf(EducationConcept c) => display.TryGetValue(c.conceptId, out var dp) ? dp : (c.parent.Length > 0 ? c.parent[0] : null);
            var nodes = new Dictionary<string, TreeNode>();
            foreach (var c in items.Values) nodes[c.conceptId] = new TreeNode { Concept = c, Selectable = HasGeometry(c) };
            var roots = new List<TreeNode>();
            foreach (var n in nodes.Values)
            {
                var p = ParentOf(n.Concept);
                if (p != null && nodes.TryGetValue(p, out var pn)) pn.Children.Add(n); else roots.Add(n);
            }
            // multi-parent concepts: the same concept (same concept_id) is also reachable under each extra parent, even from another category
            foreach (var kv in Config.extraParents)
            {
                if (!nodes.TryGetValue(kv.value, out var parent)) continue;
                var cc = nodes.TryGetValue(kv.key, out var own) ? own.Concept : education.Get(kv.key);
                if (cc == null || parent.Children.Exists(x => x.Concept == cc)) continue;
                parent.Children.Add(new TreeNode { Concept = cc, Selectable = HasGeometry(cc), IsSecondaryPlacement = true });
            }
            // prune branches without any geometry; keep folders that contain geometry
            bool Prune(TreeNode n)
            {
                n.Children.RemoveAll(ch => !Prune(ch));
                return n.Selectable || n.Children.Count > 0;
            }
            roots.RemoveAll(r => !Prune(r));
            Comparison<TreeNode> byName = (a, b) => string.Compare(a.Concept.name.Get(Language), b.Concept.name.Get(Language), StringComparison.CurrentCultureIgnoreCase);
            void Sort(List<TreeNode> l) { l.Sort((a, b) => a.Children.Count > 0 != b.Children.Count > 0 ? (a.Children.Count > 0 ? -1 : 1) : byName(a, b)); foreach (var x in l) Sort(x.Children); }
            Sort(roots);
            return roots;
        }

        /// <summary>Concepts without model geometry (missing structures, organs, spaces): information only.</summary>
        public List<EducationConcept> AdditionalInfo()
        {
            var list = new List<EducationConcept>();
            foreach (var c in education.concepts)
            {
                if (c.role == "detail_contact_region" || c.role == "measurement" || c.role == "landmark") continue;
                if (c.InModel && ResolveConcept(c, null) != null) continue;
                if (c.modelStatus == "in_model") continue;
                list.Add(c);
            }
            list.Sort((a, b) => string.Compare(a.name.Get(Language), b.name.Get(Language), StringComparison.CurrentCultureIgnoreCase));
            return list;
        }

/// <summary>Wires the service at runtime, before the object is first enabled (rooms that load the anatomy model at start).</summary>
        public void Configure(BoneAnatomyExplorer e, AnatomyEducationCatalog edu, AnatomyViewStateService v, AnatomyMultiSelection m, AnatomyFocusService f, AnatomyLabelService l, PelvimetryTool p, Material marker)
        {
            explorer = e; education = edu; viewState = v; multi = m; focus = f; labels = l; pelvimetry = p; markerMaterial = marker;
        }

#if UNITY_EDITOR
        public void EditorSetup(BoneAnatomyExplorer e, AnatomyEducationCatalog edu, AnatomyViewStateService v, AnatomyMultiSelection m, AnatomyFocusService f, AnatomyLabelService l, PelvimetryTool p, Material marker) => Configure(e, edu, v, m, f, l, p, marker);
#endif
    }
}
