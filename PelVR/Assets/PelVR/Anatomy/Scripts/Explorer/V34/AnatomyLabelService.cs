using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// UI-independent label model. Computes which structures get an on-model label and where its anchor is.
    /// Anchors are display anchors derived from the selected region's own surface (vertex nearest to the region centroid) — they are
    /// not anatomical landmarks and are never stored as such. A label is only produced when its structure is rendered, the anchor
    /// is in front of the camera and faces it, and no other opaque pickable surface lies in front of it.
    /// A desktop overlay (ExplorerV34UI) or a world-space XR panel renders the Items.
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomyLabelService : MonoBehaviour
    {
        public struct LabelItem
        {
            public string Key;
            public ConceptEntry Entry;
            public string Text;
            public Vector3 AnchorWorld;
            public Vector3 Screen;        // pixels (x,y) + depth
            public bool Primary;
        }

        [SerializeField] private AnatomySelectionService selection;
        [SerializeField] private AnatomyMultiSelection multi;
        [SerializeField] private AnatomyEducationCatalog education;

        public LabelMode Mode { get; private set; } = LabelMode.Selected;
        public event Action Changed;
        public IReadOnlyList<LabelItem> Items => items;
        /// <summary>Optional list filter (category) for Basic labels.</summary>
        public string CategoryFilter { get; set; }

        private readonly List<LabelItem> items = new List<LabelItem>();
        private readonly Dictionary<string, (Vector3 p, Vector3 n)> anchorCache = new Dictionary<string, (Vector3, Vector3)>();
        private Func<EducationConcept, ConceptEntry> resolveWhole;

        public void Initialize(Func<EducationConcept, ConceptEntry> resolveConceptEntry) { resolveWhole = resolveConceptEntry; }

        public void SetMode(LabelMode m) { Mode = m; Changed?.Invoke(); }

        /// <summary>Surface anchor (local to the structure) for an entry, cached.</summary>
        public bool TryGetAnchor(ConceptEntry e, out Vector3 world, out Vector3 normal)
        {
            world = normal = Vector3.zero;
            if (e == null || e.Parts.Count == 0) return false;
            var part = e.Parts[0];
            var b = selection.GetBinding(part.StructureId);
            if (b == null) return false;
            if (!anchorCache.TryGetValue(e.Key, out var a))
            {
                var mesh = b.LookupMesh;
                var ids = part.WholeMesh || part.AtomicIds.Length == 0 || e.Kind == ConceptEntryKind.WholeBone ? new List<int>(b.PresentIds).ToArray() : part.AtomicIds;
                var verts = b.GetRegionVertices(ids);
                if (verts.Length == 0) return false;
                var c = Vector3.zero; foreach (var v in verts) c += v; c /= verts.Length;
                // nearest region vertex to the centroid, then its normal from the mesh
                int bi = 0; float bd = float.MaxValue;
                for (int i = 0; i < verts.Length; i++) { float d = (verts[i] - c).sqrMagnitude; if (d < bd) { bd = d; bi = i; } }
                var mv = mesh.vertices; var mn = mesh.normals; Vector3 n = Vector3.up;
                for (int i = 0; i < mv.Length; i++) if (mv[i] == verts[bi]) { n = i < mn.Length ? mn[i] : Vector3.up; break; }
                a = (verts[bi], n);
                anchorCache[e.Key] = a;
            }
            world = b.transform.TransformPoint(a.p);
            normal = b.transform.TransformDirection(a.n).normalized;
            return true;
        }

        private bool Visible(Camera cam, ConceptEntry e, Vector3 w, Vector3 n, out Vector3 screen)
        {
            screen = cam.WorldToScreenPoint(w);
            if (screen.z <= 0f) return false;
            foreach (var s in selection.StructuresOf(e)) { var b = selection.GetBinding(s); if (b == null || !b.Renderer.enabled) return false; }
            foreach (var part in e.Parts)   // hidden region: no label
            {
                var pb = selection.GetBinding(part.StructureId);
                if (pb != null && part.AtomicIds.Length > 0 && !part.WholeMesh && System.Array.TrueForAll(part.AtomicIds, pb.IsAtomHidden)) return false;
            }
            var toCam = (cam.transform.position - w).normalized;
            if (Vector3.Dot(n, toCam) < 0.05f && e.Kind == ConceptEntryKind.WholeBone) return false;
            var dir = w - cam.transform.position;
            if (Physics.Raycast(cam.transform.position, dir.normalized, out var hit, dir.magnitude - 0.003f))
            {
                var hb = hit.collider.GetComponent<RegionMeshBinding>();
                if (hb != null && !selection.StructuresOf(e).Contains(hb.StructureId) && hb.AlphaOverride < 0f) return false;
            }
            return true;
        }

        /// <summary>Recomputes items for the camera. Call when camera, selection, visibility, language or mode change.</summary>
        public void Refresh(Camera cam, AnatomyLanguage lang, Rect viewportPixels)
        {
            items.Clear();
            if (cam == null || Mode == LabelMode.Off) { Changed?.Invoke(); return; }
            if (Mode == LabelMode.Selected)
            {
                for (int i = 0; i < multi.Items.Count; i++)
                {
                    var e = multi.Items[i];
                    if (!TryGetAnchor(e, out var w, out var n)) continue;
                    if (!Visible(cam, e, w, n, out var sp) || !viewportPixels.Contains(sp)) continue;
                    items.Add(new LabelItem { Key = e.Key, Entry = e, Text = e.GetName(lang), AnchorWorld = w, Screen = sp, Primary = e == multi.Primary });
                }
            }
            else if (education != null)
            {
                var cands = new List<LabelItem>();
                foreach (var id in education.explorer.basicLabelConcepts)
                {
                    var c = education.Get(id);
                    if (c == null || !c.InModel) continue;
                    if (!string.IsNullOrEmpty(CategoryFilter) && c.category != CategoryFilter) continue;
                    var e = resolveWhole != null ? resolveWhole(c) : null;
                    if (e == null || !TryGetAnchor(e, out var w, out var n)) continue;
                    if (!Visible(cam, e, w, n, out var sp) || !viewportPixels.Contains(sp)) continue;
                    cands.Add(new LabelItem { Key = e.Key, Entry = e, Text = c.name.Get(lang), AnchorWorld = w, Screen = sp });
                }
                var center = viewportPixels.center;
                cands.Sort((a, b) => ((Vector2)a.Screen - center).sqrMagnitude.CompareTo(((Vector2)b.Screen - center).sqrMagnitude));
                for (int i = 0; i < cands.Count && items.Count < Mathf.Max(1, education.explorer.basicLabelMax); i++) items.Add(cands[i]);
            }
            Changed?.Invoke();
        }

/// <summary>Wires the service at runtime, before the object is first enabled (rooms that load the anatomy model at start).</summary>
        public void Configure(AnatomySelectionService s, AnatomyMultiSelection m, AnatomyEducationCatalog edu)
        {
            selection = s; multi = m; education = edu;
        }

#if UNITY_EDITOR
        public void EditorSetup(AnatomySelectionService s, AnatomyMultiSelection m, AnatomyEducationCatalog edu) => Configure(s, m, edu);
#endif
    }
}
