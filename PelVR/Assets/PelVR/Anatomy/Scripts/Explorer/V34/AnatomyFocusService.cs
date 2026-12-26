using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Explicit Focus (never automatic on selection): picks the view direction from which most of the selection is visible,
    /// frames it in the free viewport, and if the selection is still mostly covered makes the covering meshes temporarily
    /// transparent and non-pickable. "Previous camera" restores the view before focusing. With a <see cref="Rig"/> (VR) the model is
    /// turned towards the user instead of moving the camera.
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomyFocusService : MonoBehaviour
    {
        [SerializeField] private AnatomySelectionService selection;
        [SerializeField] private AnatomyMultiSelection multi;
        [SerializeField] private AnatomyViewStateService viewState;
        [SerializeField] private AnatomyOrbitCamera orbit;
        [SerializeField] private Transform displayRoot;
        [SerializeField] private int samples = 24;
        [SerializeField, Range(0f, 1f)] private float occlusionThreshold = 0.55f;

        public struct FocusResult { public Vector3 Direction; public float VisibleFraction, ScreenFraction; public int Occluders; public bool Ok; }

        public event Action Changed;
        public FocusResult Last { get; private set; }
        public bool CanGoBack => history.Count > 0;

        private readonly List<object> history = new List<object>();
        private IAnatomyViewRig ActiveRig => Rig ?? orbit;

        /// <summary>Replaces the desktop orbit camera when set.</summary>
        public IAnatomyViewRig Rig { get; set; }
        private readonly List<Vector3> pts = new List<Vector3>();
        private readonly List<Vector3> extentPts = new List<Vector3>();   // denser set for on-screen size
        private readonly List<(RegionMeshBinding b, bool col)> saved = new List<(RegionMeshBinding, bool)>();

        private Transform Root => displayRoot != null ? displayRoot : transform;

        /// <summary>Candidate directions: 6 anatomical + 12 oblique (root space).</summary>
        private IEnumerable<Vector3> Directions()
        {
            var r = Root;
            Vector3 a = -r.forward, p = r.forward, le = r.right, ri = -r.right, s = r.up, i = -r.up;
            yield return a; yield return p; yield return le; yield return ri; yield return s; yield return i;
            yield return (a + le).normalized; yield return (a + ri).normalized; yield return (p + le).normalized; yield return (p + ri).normalized;
            yield return (a + s).normalized; yield return (a + i).normalized; yield return (p + s).normalized; yield return (p + i).normalized;
            yield return (le + s).normalized; yield return (ri + s).normalized; yield return (le + i).normalized; yield return (ri + i).normalized;
        }

        private void Samples(IReadOnlyList<ConceptEntry> entries)
        {
            pts.Clear();
            var all = new List<Vector3>();
            foreach (var e in entries)
                foreach (var part in e.Parts)
                {
                    var b = selection.GetBinding(part.StructureId);
                    if (b == null) continue;
                    var ids = part.WholeMesh || part.AtomicIds.Length == 0 ? new List<int>(b.PresentIds).ToArray() : part.AtomicIds;
                    var verts = b.GetRegionVertices(ids);
                    var tr = b.transform;
                    int step = Mathf.Max(1, verts.Length / 200);
                    for (int k = 0; k < verts.Length; k += step) all.Add(tr.TransformPoint(verts[k]));
                }
            if (all.Count == 0) return;
            extentPts.Clear();
            int se = Mathf.Max(1, all.Count / 400);
            for (int k = 0; k < all.Count; k += se) extentPts.Add(all[k]);
            int st = Mathf.Max(1, all.Count / samples);
            for (int k = 0; k < all.Count && pts.Count < samples; k += st) pts.Add(all[k]);
        }

        // Occlusion uses every *rendered opaque* mesh, also non-selectable ones (they hide the selection visually); restored afterwards.
        private void BeginOcclusionPhysics()
        {
            saved.Clear();
            foreach (var b in selection.Bindings)
            {
                if (b.Collider == null) continue;
                saved.Add((b, b.Collider.enabled));
                bool opaque = b.Renderer.enabled && b.AlphaOverride < 0f;
                b.Collider.enabled = b.Renderer.enabled && (opaque || targetAtoms.ContainsKey(b.StructureId));
            }
            Physics.SyncTransforms();
        }

        private void EndOcclusionPhysics()
        {
            foreach (var (b, col) in saved) b.Collider.enabled = col;
            saved.Clear();
        }

        // structure -> selected atoms (null = whole mesh)
        private readonly Dictionary<string, HashSet<int>> targetAtoms = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);

        private void BuildTargets(IReadOnlyList<ConceptEntry> entries)
        {
            targetAtoms.Clear();
            foreach (var e in entries)
                foreach (var part in e.Parts)
                {
                    if (part.WholeMesh || e.Kind == ConceptEntryKind.WholeBone) { targetAtoms[part.StructureId] = null; continue; }
                    if (targetAtoms.TryGetValue(part.StructureId, out var set) && set == null) continue;
                    if (set == null) { set = new HashSet<int>(); targetAtoms[part.StructureId] = set; }
                    foreach (var a in part.AtomicIds) set.Add(a);
                }
        }

        /// <summary>Fraction of sample points whose first rendered surface along the view ray belongs to the selection.</summary>
        private float VisibleFraction(Vector3 dir, float dist, HashSet<string> occ)
        {
            if (pts.Count == 0) return 0f;
            int vis = 0;
            foreach (var p in pts)
            {
                if (!Physics.Raycast(p + dir * dist, -dir, out var hit, dist + 0.01f)) { vis++; continue; }
                var b = hit.collider.GetComponent<RegionMeshBinding>();
                if (b == null) continue;
                if (targetAtoms.TryGetValue(b.StructureId, out var atoms) && (atoms == null || atoms.Contains(b.GetAtomIdForTriangle(hit.triangleIndex)))) vis++;
                else if (occ != null && !targetAtoms.ContainsKey(b.StructureId)) occ.Add(b.StructureId);
            }
            return (float)vis / pts.Count;
        }

        /// <summary>Best direction for the current selection without moving the camera (also usable by XR guidance).</summary>
        public FocusResult Evaluate(HashSet<string> occludersOut = null)
        {
            var entries = multi.Items;
            var res = new FocusResult();
            if (entries.Count == 0 || !multi.TryGetBounds(out var bounds)) return res;
            Samples(entries);
            BuildTargets(entries);
            float dist = Mathf.Max(0.5f, bounds.extents.magnitude * 4f + 0.3f);
            BeginOcclusionPhysics();
            try
            {
                float best = -1f; Vector3 bestDir = -Root.forward; int k = 0;
                foreach (var d in Directions())
                {
                    float f = VisibleFraction(d, dist, null) + (k < 6 ? 0.03f : 0f);   // slight preference for anatomical views
                    if (f > best) { best = f; bestDir = d; }
                    k++;
                }
                var occ = new HashSet<string>(StringComparer.Ordinal);
                float vf = VisibleFraction(bestDir, dist, occ);
                res = new FocusResult { Direction = bestDir, VisibleFraction = vf, Occluders = occ.Count, Ok = true };
                if (occludersOut != null) foreach (var o in occ) occludersOut.Add(o);
            }
            finally { EndOcclusionPhysics(); }
            return res;
        }

        public bool Focus()
        {
            if (multi.Items.Count == 0 || !multi.TryGetBounds(out var bounds)) return false;
            history.Add(ActiveRig.CaptureView());
            if (history.Count > 10) history.RemoveAt(0);
            viewState.ClearFocusOccluders();
            var occ = new HashSet<string>(StringComparer.Ordinal);
            var r = Evaluate(occ);
            var up = Mathf.Abs(Vector3.Dot(r.Direction, Root.up)) > 0.9f ? -Root.forward : Root.up;
            ActiveRig.FocusOn(bounds, r.Direction, up);
            if (Rig == null)
            {
                FitToFraction(targetScreenFraction);
                r.ScreenFraction = ProjectedFraction();
            }
            if (r.VisibleFraction < occlusionThreshold && occ.Count > 0) viewState.SetFocusOccluders(occ);
            Last = r;
            Changed?.Invoke();
            return true;
        }

        [Tooltip("Projected size of the focused structure as a fraction of the free viewport (leaves surrounding anatomy visible).")]
        [SerializeField] private float targetScreenFraction = 0.3f;
        public float TargetScreenFraction { get => targetScreenFraction; set => targetScreenFraction = Mathf.Clamp(value, 0.1f, 0.9f); }

        /// <summary>Projected extent of the sampled selection points, as a fraction of the free viewport.</summary>
        public float ProjectedFraction()
        {
            var cam = orbit.Camera; if (cam == null || extentPts.Count == 0) return 0f;
            var vp = orbit.FreeViewport; float w = cam.pixelWidth * vp.width, h = cam.pixelHeight * vp.height;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            foreach (var p in extentPts) { var s = cam.WorldToScreenPoint(p); x0 = Mathf.Min(x0, s.x); x1 = Mathf.Max(x1, s.x); y0 = Mathf.Min(y0, s.y); y1 = Mathf.Max(y1, s.y); }
            return Mathf.Max((x1 - x0) / Mathf.Max(1f, w), (y1 - y0) / Mathf.Max(1f, h));
        }

        // distance is adjusted so the structure fills about the target fraction: small parts come close, long ones stay whole
        public string FitTrace { get; private set; }

        private void FitToFraction(float target)
        {
            FitTrace = $"target {target:F2} pts {extentPts.Count}";
            for (int it = 0; it < 3; it++)
            {
                float f = ProjectedFraction();
                FitTrace += $" | f{it} {f:F2} d {orbit.Distance:F3}";
                if (f <= 1e-4f || Mathf.Abs(f - target) < 0.04f) break;
                var st = orbit.CaptureState();
                st.Distance *= f / target;
                orbit.RestoreState(st);
            }
        }

        public void ClearHistory() => history.Clear();

        public void Back()
        {
            viewState.ClearFocusOccluders();
            if (history.Count == 0) return;
            ActiveRig.RestoreView(history[history.Count - 1]);
            history.RemoveAt(history.Count - 1);
            Changed?.Invoke();
        }

/// <summary>Wires the service at runtime, before the object is first enabled (rooms that load the anatomy model at start).</summary>
        public void Configure(AnatomySelectionService s, AnatomyMultiSelection m, AnatomyViewStateService v, AnatomyOrbitCamera o, Transform root)
        {
            selection = s; multi = m; viewState = v; orbit = o; displayRoot = root;
        }

#if UNITY_EDITOR
        public void EditorSetup(AnatomySelectionService s, AnatomyMultiSelection m, AnatomyViewStateService v, AnatomyOrbitCamera o, Transform root) => Configure(s, m, v, o, root);
#endif
    }
}
