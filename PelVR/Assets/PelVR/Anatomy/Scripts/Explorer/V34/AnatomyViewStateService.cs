using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// V3.4 visibility model, independent of selection, list filter and camera:
    ///   layer settings (visible, opacity 0..1, selectable) + hidden structures + hidden atomic regions (base state, undoable)
    ///   + temporary overlays (isolate / others transparent / focus occluders) that never change the base state.
    /// Applies renderer, collider and material per mesh. Opacity uses the mesh's shared transparent material plus a per-renderer
    /// MaterialPropertyBlock alpha (no material instances). Hidden or non-selectable meshes and hidden regions are never pickable.
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomyViewStateService : MonoBehaviour
    {
        public enum Overlay { None, Isolate, GhostOthers }

        [Serializable]
        public class HiddenItem
        {
            public string key;            // catalog key (whole structure or region entry)
            public string structureId;
            public int[] atoms;           // empty = whole mesh
            public bool IsRegion => atoms != null && atoms.Length > 0;
        }

        private class Snapshot
        {
            public List<LayerSetting> layers;
            public List<HiddenItem> hidden;
        }

        [SerializeField] private AnatomySelectionService selection;
        [SerializeField] private Material fallbackTransparent;
        [SerializeField] private int undoCapacity = 30;

        public event Action Changed;

        public ExplorerConfig Config { get; private set; }
        public Overlay ActiveOverlay { get; private set; }
        public IReadOnlyCollection<string> OverlayFocus => overlayFocus;
        public IReadOnlyList<HiddenItem> Hidden => hidden;
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;
        /// <summary>Restrict opacity to ExplorerConfig.questOpacityLevels (for constrained XR platforms).</summary>
        public bool ConstrainedOpacity { get; set; }

        private readonly Dictionary<string, LayerSetting> layers = new Dictionary<string, LayerSetting>(StringComparer.Ordinal);
        private readonly List<HiddenItem> hidden = new List<HiddenItem>();
        private readonly HashSet<string> overlayFocus = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> occluders = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<Snapshot> undo = new List<Snapshot>();
        private readonly List<Snapshot> redo = new List<Snapshot>();
        private readonly Dictionary<string, HashSet<string>> conceptFilterCache = new Dictionary<string, HashSet<string>>();
        private Func<string, IEnumerable<string>> conceptStructures;
        private Snapshot pendingEdit;
        private readonly HashSet<int> atomScratch = new HashSet<int>();

        public void Initialize(ExplorerConfig config, Func<string, IEnumerable<string>> structuresOfConcept)
        {
            Config = config ?? new ExplorerConfig();
            conceptStructures = structuresOfConcept;
            selection.Initialize();
            layers.Clear();
            foreach (var m in selection.Database.meshes)
                if (!layers.ContainsKey(m.layer)) layers[m.layer] = new LayerSetting { layer = m.layer };
            foreach (var l in Config.layers)
                if (!layers.ContainsKey(l.id)) layers[l.id] = new LayerSetting { layer = l.id, visible = false };
        }

        // ------------------------------------------------------------------ queries
        public LayerSetting GetLayer(string layer) => layers.TryGetValue(layer, out var s) ? s : null;
        public bool LayerHasGeometry(string layer) => selection.Database.HasLayer(layer);
        public string LayerOf(string structureId) => selection.Database.GetMesh(structureId)?.layer;

        /// <summary>Educational meshes counted from the loaded module data (no hard-coded numbers).</summary>
        public Dictionary<string, int> MeshCountByLayer()
        {
            var d = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var b in selection.Bindings)
            {
                var l = LayerOf(b.StructureId) ?? "?";
                d.TryGetValue(l, out var n); d[l] = n + 1;
            }
            return d;
        }

        public bool IsStructureHidden(string structureId) => hidden.Exists(h => h.structureId == structureId && !h.IsRegion);
        public bool IsRendered(string structureId) { var b = selection.GetBinding(structureId); return b != null && b.Renderer.enabled; }
        public bool IsPickable(string structureId) { var b = selection.GetBinding(structureId); return b != null && b.Collider != null && b.Collider.enabled; }
        public float EffectiveOpacity(string structureId) { Compute(structureId, out _, out var a, out _); return a; }

        // ------------------------------------------------------------------ undo / redo (display state only; camera and sliders are not recorded per frame)
        private Snapshot Capture()
        {
            var s = new Snapshot { layers = new List<LayerSetting>(), hidden = new List<HiddenItem>() };
            foreach (var l in layers.Values) s.layers.Add(l.Clone());
            foreach (var h in hidden) s.hidden.Add(new HiddenItem { key = h.key, structureId = h.structureId, atoms = (int[])h.atoms.Clone() });
            return s;
        }

        private void Restore(Snapshot s)
        {
            layers.Clear();
            foreach (var l in s.layers) layers[l.layer] = l.Clone();
            hidden.Clear();
            foreach (var h in s.hidden) hidden.Add(new HiddenItem { key = h.key, structureId = h.structureId, atoms = (int[])h.atoms.Clone() });
        }

        private void Record()
        {
            undo.Add(Capture());
            if (undo.Count > undoCapacity) undo.RemoveAt(0);
            redo.Clear();
        }

        public void Undo()
        {
            if (undo.Count == 0) return;
            redo.Add(Capture());
            Restore(undo[undo.Count - 1]); undo.RemoveAt(undo.Count - 1);
            Apply();
        }

        public void Redo()
        {
            if (redo.Count == 0) return;
            undo.Add(Capture());
            Restore(redo[redo.Count - 1]); redo.RemoveAt(redo.Count - 1);
            Apply();
        }

        /// <summary>Slider drags: call BeginEdit on press and EndEdit on release so a drag is one undo step.</summary>
        public void BeginEdit() { pendingEdit = Capture(); }

        public void EndEdit()
        {
            if (pendingEdit == null) return;
            if (!SameAs(pendingEdit))
            {
                undo.Add(pendingEdit);
                if (undo.Count > undoCapacity) undo.RemoveAt(0);
                redo.Clear();
            }
            pendingEdit = null;
            Changed?.Invoke();
        }

        private bool SameAs(Snapshot s)
        {
            if (s.hidden.Count != hidden.Count) return false;
            foreach (var l in s.layers)
            {
                var c = GetLayer(l.layer);
                if (c == null || c.visible != l.visible || !Mathf.Approximately(c.opacity, l.opacity) || c.selectable != l.selectable || c.concepts.Length != l.concepts.Length) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ base state (undoable)
        public float Quantize(float a)
        {
            a = Mathf.Clamp01(a);
            if (ConstrainedOpacity && Config.questOpacityLevels.Count > 0)
            {
                float best = Config.questOpacityLevels[0];
                foreach (var l in Config.questOpacityLevels) if (Mathf.Abs(l - a) < Mathf.Abs(best - a)) best = l;
                return best;
            }
            float step = Config.opacityStep > 0f ? Config.opacityStep : 0.05f;
            return Mathf.Round(a / step) * step;
        }

        public void SetLayerVisible(string layer, bool on, bool record = true)
        {
            var s = GetLayer(layer); if (s == null) return;
            if (record) Record();
            s.visible = on;
            if (on && s.opacity <= 0f) s.opacity = 1f;
            Apply();
        }

        /// <summary>Opacity 0..1 (0 = hidden). With record = false (slider drag) wrap in BeginEdit/EndEdit.</summary>
        public void SetLayerOpacity(string layer, float opacity, bool record = true)
        {
            var s = GetLayer(layer); if (s == null) return;
            if (record) Record();
            s.opacity = Quantize(opacity);
            s.visible = s.opacity > 0f;
            Apply();
        }

        public void SetLayerSelectable(string layer, bool on, bool record = true)
        {
            var s = GetLayer(layer); if (s == null) return;
            if (record) Record();
            s.selectable = on;
            Apply();
        }

        /// <summary>Clears a layer's concept filter (show every mesh of the layer).</summary>
        public void ClearLayerFilter(string layer, bool record = true)
        {
            var s = GetLayer(layer); if (s == null || s.concepts.Length == 0) return;
            if (record) Record();
            s.concepts = Array.Empty<string>();
            Apply();
        }

        public void ApplyPreset(ViewPreset p, bool record = true)
        {
            if (p == null) return;
            if (record) Record();
            foreach (var l in p.layers) if (layers.ContainsKey(l.layer)) layers[l.layer] = l.Clone();
            hidden.Clear();
            EndOverlay(false);
            ClearFocusOccluders(false);
            Apply();
        }

        /// <summary>Current layer settings as a preset (user-defined custom view).</summary>
        public ViewPreset CaptureAsPreset(string id, LocalizedName name)
        {
            var p = new ViewPreset { id = id, name = name };
            foreach (var l in layers.Values) p.layers.Add(l.Clone());
            return p;
        }

        public void HideEntries(IEnumerable<ConceptEntry> entries, bool regionLevel)
        {
            Record();
            foreach (var e in entries)
            {
                if (e == null) continue;
                foreach (var part in e.Parts)
                {
                    bool region = regionLevel && !part.WholeMesh && e.Kind != ConceptEntryKind.WholeBone && part.AtomicIds.Length > 0;
                    var item = new HiddenItem { key = e.Key, structureId = part.StructureId, atoms = region ? (int[])part.AtomicIds.Clone() : Array.Empty<int>() };
                    if (!hidden.Exists(h => h.structureId == item.structureId && h.key == item.key)) hidden.Add(item);
                }
            }
            Apply();
        }

        /// <summary>Makes the entries visible again: removes hidden items and, if their layer is off, switches the layer on.</summary>
        public void ShowEntries(IEnumerable<ConceptEntry> entries)
        {
            Record();
            foreach (var e in entries)
            {
                if (e == null) continue;
                foreach (var part in e.Parts)
                {
                    hidden.RemoveAll(h => h.structureId == part.StructureId && (!h.IsRegion || Overlaps(h.atoms, part.AtomicIds) || part.WholeMesh || e.Kind == ConceptEntryKind.WholeBone));
                    var l = GetLayer(LayerOf(part.StructureId));
                    if (l != null && (!l.visible || l.opacity <= 0f)) { l.visible = true; l.opacity = 1f; }
                }
            }
            Apply();
        }

        private static bool Overlaps(int[] a, int[] b) { foreach (var x in a) if (Array.IndexOf(b, x) >= 0) return true; return false; }

        public void ShowHidden(HiddenItem item)
        {
            Record();
            hidden.Remove(item);
            Apply();
        }

        public void ShowAllHidden()
        {
            if (hidden.Count == 0) return;
            Record();
            hidden.Clear();
            Apply();
        }

        /// <summary>Show all: every layer with geometry visible, opaque, selectable; no hidden items; overlays end.</summary>
        public void ShowAll()
        {
            Record();
            foreach (var l in layers.Values) { bool g = LayerHasGeometry(l.layer); l.visible = g; l.opacity = 1f; l.selectable = true; l.concepts = Array.Empty<string>(); }
            hidden.Clear();
            EndOverlay(false);
            ClearFocusOccluders(false);
            Apply();
        }

        // ------------------------------------------------------------------ temporary overlays (not recorded; ending restores the base state)
        public void Isolate(IEnumerable<string> structures) { SetOverlay(Overlay.Isolate, structures); }
        public void GhostOthers(IEnumerable<string> structures) { SetOverlay(Overlay.GhostOthers, structures); }

        private void SetOverlay(Overlay o, IEnumerable<string> structures)
        {
            overlayFocus.Clear();
            foreach (var s in structures) overlayFocus.Add(s);
            ActiveOverlay = overlayFocus.Count > 0 ? o : Overlay.None;
            Apply();
        }

        public void EndOverlay(bool apply = true)
        {
            ActiveOverlay = Overlay.None;
            overlayFocus.Clear();
            if (apply) Apply();
        }

        /// <summary>Structures made temporarily transparent (and not pickable) by Focus because they hide the selection.</summary>
        public void SetFocusOccluders(IEnumerable<string> structures)
        {
            occluders.Clear();
            foreach (var s in structures) occluders.Add(s);
            Apply();
        }

        public bool HasFocusOccluders => occluders.Count > 0;

        public void ClearFocusOccluders(bool apply = true)
        {
            if (occluders.Count == 0) return;
            occluders.Clear();
            if (apply) Apply();
        }

        // ------------------------------------------------------------------ apply
        private bool InConceptFilter(LayerSetting l, string structureId)
        {
            if (l.concepts == null || l.concepts.Length == 0 || conceptStructures == null) return true;
            foreach (var c in l.concepts)
            {
                if (!conceptFilterCache.TryGetValue(c, out var set))
                {
                    set = new HashSet<string>(conceptStructures(c), StringComparer.Ordinal);
                    conceptFilterCache[c] = set;
                }
                if (set.Contains(structureId)) return true;
            }
            return false;
        }

        private void Compute(string structureId, out bool visible, out float opacity, out bool pickable)
        {
            var l = GetLayer(LayerOf(structureId) ?? "");
            visible = l != null && l.visible && l.opacity > 0f && InConceptFilter(l, structureId) && !IsStructureHidden(structureId);
            opacity = visible ? l.opacity : 0f;
            pickable = visible && l.selectable;
            if (ActiveOverlay == Overlay.Isolate)
            {
                bool f = overlayFocus.Contains(structureId);
                visible = f; pickable = f; opacity = f ? 1f : 0f;
            }
            else if (ActiveOverlay == Overlay.GhostOthers && visible)
            {
                if (overlayFocus.Contains(structureId)) opacity = 1f;
                else opacity = Mathf.Min(opacity, Config.ghostLevel);
            }
            if (visible && occluders.Contains(structureId)) { opacity = Mathf.Min(opacity, Config.ghostLevel); pickable = false; }
        }

        public void Apply()
        {
            foreach (var b in selection.Bindings)
            {
                Compute(b.StructureId, out var visible, out var opacity, out var pickable);
                b.Renderer.enabled = visible;
                if (b.Collider != null) b.Collider.enabled = pickable;
                bool opaque = opacity >= 0.999f;
                var transparent = b.GhostMaterial != null ? b.GhostMaterial : fallbackTransparent;
                b.Renderer.sharedMaterial = opaque || transparent == null ? b.DefaultMaterial : transparent;
                b.SetAlphaOverride(opaque || transparent == null ? -1f : opacity);
                atomScratch.Clear();
                foreach (var h in hidden) if (h.structureId == b.StructureId && h.IsRegion) foreach (var a in h.atoms) atomScratch.Add(a);
                if (ActiveOverlay == Overlay.Isolate) atomScratch.Clear();   // isolate shows the focus meshes complete
                b.SetHiddenAtoms(atomScratch);
                foreach (var m in b.GetComponentsInChildren<LandmarkMarker>(true)) m.SetBoneVisible(visible);
            }
            Changed?.Invoke();
        }

/// <summary>Wires the service at runtime, before the object is first enabled (rooms that load the anatomy model at start).</summary>
        public void Configure(AnatomySelectionService s, Material transparent)
        {
            selection = s; fallbackTransparent = transparent;
        }

#if UNITY_EDITOR
        public void EditorSetup(AnatomySelectionService s, Material transparent) => Configure(s, transparent);
#endif
    }
}
