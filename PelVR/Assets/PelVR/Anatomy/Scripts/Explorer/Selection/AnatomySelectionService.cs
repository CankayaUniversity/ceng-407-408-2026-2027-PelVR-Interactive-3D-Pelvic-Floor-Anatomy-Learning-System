using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>Result of resolving a physics hit on a region-aware bone.</summary>
    public struct AnatomyHit
    {
        public RegionMeshBinding Binding;
        public int TriangleIndex;
        public int AtomicId;
        public Vector3 Point;
        public bool IsValid => Binding != null && AtomicId >= 0;
    }

    /// <summary>
    /// Input-independent selection logic. Desktop mouse, tests and (later) XR ray interactors all call
    /// <see cref="TryResolveHit"/> / <see cref="SelectAtHit"/> / <see cref="Select"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomySelectionService : MonoBehaviour
    {
        [SerializeField] private AnatomyConceptDatabase database;
        [SerializeField] private RegionMeshBinding[] bindings = Array.Empty<RegionMeshBinding>();
        [SerializeField] private SelectionLevel level = SelectionLevel.Region;

        public event Action<ConceptEntry> SelectionChanged;
        public event Action<ConceptEntry> HoverChanged;
        public event Action<SelectionLevel> LevelChanged;

        public AnatomyConceptCatalog Catalog { get; private set; }
        public ConceptEntry Selected { get; private set; }
        public ConceptEntry Hovered { get; private set; }
        public AnatomyHit LastHit { get; private set; }
        public SelectionLevel Level => level;
        public IReadOnlyList<RegionMeshBinding> Bindings => bindings;
        public AnatomyConceptDatabase Database => database;

        private readonly Dictionary<Collider, RegionMeshBinding> byCollider = new Dictionary<Collider, RegionMeshBinding>();
        private readonly Dictionary<string, RegionMeshBinding> byStructure = new Dictionary<string, RegionMeshBinding>(StringComparer.Ordinal);

        private void Awake() => Initialize();

        /// <summary>Idempotent; also called by editor validation (edit mode).</summary>
        public void Initialize()
        {
            if (Catalog != null) return;
            Catalog = new AnatomyConceptCatalog(database);
            byCollider.Clear();
            byStructure.Clear();
            foreach (var b in bindings)
            {
                if (b == null) continue;
                b.EnsureLookup();
                if (b.Collider != null) byCollider[b.Collider] = b;
                byStructure[b.StructureId] = b;
            }
            ApplyHighlights();
        }

        public RegionMeshBinding GetBinding(string structureId) =>
            structureId != null && byStructure.TryGetValue(structureId, out var b) ? b : null;

        /// <summary>Maps a hit to mesh + triangle (of the collider's own mesh) + mesh-local atomic id.</summary>
        public bool TryResolveHit(RaycastHit hit, out AnatomyHit result)
        {
            result = default;
            if (hit.collider == null || !byCollider.TryGetValue(hit.collider, out var binding)) return false;
            result.Binding = binding;
            result.TriangleIndex = hit.triangleIndex;
            result.AtomicId = binding.GetAtomIdForTriangle(hit.triangleIndex);
            result.Point = hit.point;
            return result.IsValid;
        }

        public ConceptEntry ResolveConcept(AnatomyHit hit, SelectionLevel atLevel) =>
            hit.IsValid ? Catalog.Resolve(hit.Binding.StructureId, hit.AtomicId, atLevel) : null;

        public List<ConceptEntry> CandidatesAt(AnatomyHit hit) =>
            hit.IsValid ? Catalog.CandidatesAt(hit.Binding.StructureId, hit.AtomicId) : new List<ConceptEntry>();

        public void SelectAtHit(RaycastHit hit)
        {
            if (!TryResolveHit(hit, out var h)) { Select(null); return; }
            LastHit = h;
            Select(ResolveConcept(h, level));
        }

        public void HoverAtHit(RaycastHit hit)
        {
            SetHover(TryResolveHit(hit, out var h) ? ResolveConcept(h, level) : null);
        }

        public void ClearHover() => SetHover(null);

        public void SetHover(ConceptEntry entry)
        {
            if (Hovered == entry) return;
            Hovered = entry;
            ApplyHighlights();
            HoverChanged?.Invoke(Hovered);
        }

        public void Select(ConceptEntry entry)
        {
            if (Selected == entry) return;
            Selected = entry;
            if (entry == null) LastHit = default;
            ApplyHighlights();
            SelectionChanged?.Invoke(Selected);
        }

        public void SelectByKey(string key) => Select(Catalog.Get(key));

        public void Clear() { LastHit = default; Select(null); }

        /// <summary>Changing level re-resolves the last clicked point so the user stays at the same spot.</summary>
        public void SetLevel(SelectionLevel newLevel)
        {
            if (level == newLevel) return;
            level = newLevel;
            if (LastHit.IsValid) Select(ResolveConcept(LastHit, level));
            LevelChanged?.Invoke(level);
        }

        public void ApplyHighlights()
        {
            var hoverShown = Hovered == Selected ? null : Hovered;
            foreach (var b in bindings)
                if (b != null) b.SetHighlight(Selected, hoverShown);
        }

        /// <summary>Structures that contain any part of the entry (for isolate / ghost / focus).</summary>
        public HashSet<string> StructuresOf(ConceptEntry entry)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (entry == null) return set;
            foreach (var p in entry.Parts) set.Add(p.StructureId);
            if (entry.Kind == ConceptEntryKind.Landmark && entry.Landmark != null)
            {
                var parent = entry.Landmark.parent;
                if (byStructure.ContainsKey(parent)) set.Add(parent);
            }
            return set;
        }

        /// <summary>World-space bounds of the selected regions (falls back to renderer bounds).</summary>
        public bool TryGetBounds(ConceptEntry entry, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            if (entry == null) return false;
            foreach (var p in entry.Parts)
            {
                var b = GetBinding(p.StructureId);
                if (b == null) continue;
                if (p.WholeMesh) { Encap(ref bounds, ref any, b.Renderer.bounds); continue; }
                var verts = b.GetRegionVertices(p.AtomicIds);
                var tr = b.transform;
                for (int i = 0; i < verts.Length; i += 4)
                {
                    var w = tr.TransformPoint(verts[i]);
                    if (!any) { bounds = new Bounds(w, Vector3.zero); any = true; } else bounds.Encapsulate(w);
                }
            }
            return any;
        }

        private static void Encap(ref Bounds b, ref bool any, Bounds add)
        {
            if (!any) { b = add; any = true; } else b.Encapsulate(add);
        }

#if UNITY_EDITOR
        public void EditorSetup(AnatomyConceptDatabase db, RegionMeshBinding[] b)
        {
            database = db; bindings = b; Catalog = null;
        }
#endif
    }
}
