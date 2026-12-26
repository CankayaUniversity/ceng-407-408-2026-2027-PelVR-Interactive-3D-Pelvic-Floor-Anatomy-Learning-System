using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Pelvic diameters from the exported measurement definitions.
    /// Values are computed in the anatomy root's local space (mm), so presentation transforms / zoom never change them,
    /// and they are recomputed only when a bone moved against the others (ready for future motion). Moving, turning or
    /// scaling the whole model just carries the points along.
    /// Every model value is provisional; textbook references are kept separate and never shown as model results.
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomyMeasurementSystem : MonoBehaviour
    {
        [SerializeField] private AnatomySelectionService selection;
        [SerializeField] private Transform anatomyRoot;
        [SerializeField] private Material lineMaterial;
        [SerializeField] private float lineWidth = 0.0012f;

        public sealed class MeasurementState
        {
            public MeasurementRecord Record;
            public bool Supported;
            public string UnsupportedReason;
            public bool Visible;
            public float Value;                // mm or degrees
            public readonly Vector3[] World = new Vector3[3];
            public readonly Vector3[] Local = new Vector3[3];   // the same points in anatomical reference space
            public int PointCount;
            public LineRenderer Line;
            public Vector3 LabelWorld;
        }

        public event Action Changed;
        /// <summary>The whole model was moved, turned or scaled: values are the same, only the world positions changed.</summary>
        public event Action PresentationMoved;
        public readonly List<MeasurementState> States = new List<MeasurementState>();
        public bool LandmarksVisible { get; private set; }

        private readonly Dictionary<string, LandmarkMarker> markers = new Dictionary<string, LandmarkMarker>(StringComparer.Ordinal);
        private bool initialized;

        private void Awake() => Initialize();

        public void Initialize()
        {
            if (initialized) return;
            initialized = true;
            selection.Initialize();
            markers.Clear();
            foreach (var m in anatomyRoot.GetComponentsInChildren<LandmarkMarker>(true)) markers[m.LandmarkId] = m;
            foreach (var rec in selection.Database.measurements)
            {
                var s = new MeasurementState { Record = rec, Supported = true };
                foreach (var p in rec.points)
                    if (!CanResolve(p, out var why)) { s.Supported = false; s.UnsupportedReason = why; }
                States.Add(s);
            }
            Recalculate();
        }

        public Transform AnatomyRoot => anatomyRoot;
        /// <summary>How often the values were computed from the meshes (costly); moving the whole model must not add to it.</summary>
        public int Recalculations { get; private set; }

        public bool TryGetLandmark(string id, out LandmarkMarker marker) => markers.TryGetValue(id, out marker);

        public void SetLandmarksVisible(bool on)
        {
            LandmarksVisible = on;
            foreach (var m in markers.Values) m.SetShown(on);
            Changed?.Invoke();
        }

        public void SetVisible(MeasurementState s, bool on)
        {
            if (!s.Supported) on = false;
            s.Visible = on;
            if (on && s.Line == null) s.Line = CreateLine(s.Record.id);
            if (s.Line != null) s.Line.enabled = on;
            if (on) Recalculate();
            Changed?.Invoke();
        }

        public void HideAll()
        {
            foreach (var s in States) { s.Visible = false; if (s.Line != null) s.Line.enabled = false; }
            SetLandmarksVisible(false);
        }

        private void LateUpdate()
        {
            // Recompute only if a bone (or pivot above it) moved; presentation-only motion is (almost) free.
            bool moved = false;
            foreach (var b in selection.Bindings)
                if (b != null && b.transform.hasChanged) { moved = true; b.transform.hasChanged = false; }
            if (!moved) return;
            if (AnatomicalPoseChanged()) Recalculate();
            else FollowPresentation();
        }

        private const float PoseTolerance = 1e-6f;        // along the parent chain, which the presentation doesn't touch
        private const float OutsideTolerance = 5e-4f;     // for meshes grouped outside the reference space: through world space, so with float noise
        private readonly Dictionary<RegionMeshBinding, Matrix4x4> measuredPose = new Dictionary<RegionMeshBinding, Matrix4x4>();

        private bool AnatomicalPoseChanged()
        {
            foreach (var b in selection.Bindings)
            {
                if (b == null) continue;
                if (!measuredPose.TryGetValue(b, out var old)) return true;
                var now = PoseInRoot(b.transform, out bool inside);
                float tolerance = inside ? PoseTolerance : OutsideTolerance;
                for (int i = 0; i < 16; i++) if (Mathf.Abs(now[i] - old[i]) > tolerance) return true;
            }
            return false;
        }

        private Matrix4x4 PoseInRoot(Transform t, out bool inside)
        {
            var pose = Matrix4x4.identity;
            for (var p = t; p != null; p = p.parent)
            {
                if (p == anatomyRoot) { inside = true; return pose; }
                pose = Matrix4x4.TRS(p.localPosition, p.localRotation, p.localScale) * pose;
            }
            inside = false;
            return anatomyRoot.worldToLocalMatrix * t.localToWorldMatrix;
        }

        private void RememberPose()
        {
            foreach (var b in selection.Bindings) if (b != null) measuredPose[b] = PoseInRoot(b.transform, out _);
        }

        private void FollowPresentation()
        {
            foreach (var s in States)
            {
                if (!s.Supported) continue;
                for (int i = 0; i < s.PointCount; i++) s.World[i] = anatomyRoot.TransformPoint(s.Local[i]);
                Place(s);
            }
            PresentationMoved?.Invoke();
        }

        /// <summary>Recomputes every supported measurement from current transforms.</summary>
        public void Recalculate()
        {
            RememberPose();
            Recalculations++;
            foreach (var s in States)
            {
                if (!s.Supported) continue;
                var pts = s.Record.points;
                s.PointCount = pts.Length;
                // first point is a landmark; surface/centroid points depend on it
                for (int i = 0; i < pts.Length; i++)
                {
                    s.World[i] = ResolvePoint(pts[i], s.World[0]);
                    s.Local[i] = anatomyRoot.InverseTransformPoint(s.World[i]);
                }
                var r0 = ToRootMm(s.World[0]);
                var r1 = ToRootMm(s.World[1]);
                if (s.Record.isAngle && pts.Length >= 3)
                {
                    var r2 = ToRootMm(s.World[2]);
                    s.Value = Vector3.Angle(r1 - r0, r2 - r0);
                }
                else
                {
                    s.Value = Vector3.Distance(r0, r1);
                }
                Place(s);
            }
            Changed?.Invoke();
        }

        /// <summary>Puts the label and the line of a measurement on its current world points.</summary>
        private static void Place(MeasurementState s)
        {
            bool angle = s.Record.isAngle && s.PointCount >= 3;
            s.LabelWorld = angle ? s.World[0] : (s.World[0] + s.World[1]) * 0.5f;
            if (s.Line == null) return;
            s.Line.positionCount = angle ? 3 : 2;
            s.Line.SetPosition(0, angle ? s.World[1] : s.World[0]);
            s.Line.SetPosition(1, angle ? s.World[0] : s.World[1]);
            if (angle) s.Line.SetPosition(2, s.World[2]);
        }

        public Vector3 ToRootMm(Vector3 world) => anatomyRoot.InverseTransformPoint(world) * 1000f;

        private bool CanResolve(string token, out string why)
        {
            why = null;
            if (token.StartsWith("surface:", StringComparison.Ordinal) || token.StartsWith("centroid:", StringComparison.Ordinal))
            {
                foreach (var e in Targets(token)) if (e == null) { why = "no region data for " + token; return false; }
                if (Targets(token).Count == 0) { why = "no region data for " + token; return false; }
                return true;
            }
            if (!markers.ContainsKey(token)) { why = "landmark not found: " + token; return false; }
            return true;
        }

        /// <summary>"surface:pubis_body(L,R)" / "centroid:ischiopubic_ramus.L" -> region entries.</summary>
        private List<ConceptEntry> Targets(string token)
        {
            var list = new List<ConceptEntry>();
            var body = token.Substring(token.IndexOf(':') + 1);
            string concept = body;
            var sides = new List<string>();
            int paren = body.IndexOf('(');
            if (paren > 0)
            {
                concept = body.Substring(0, paren);
                sides.AddRange(body.Substring(paren + 1).TrimEnd(')').Split(','));
            }
            else if (body.EndsWith(".L") || body.EndsWith(".R"))
            {
                concept = body.Substring(0, body.Length - 2);
                sides.Add(body.Substring(body.Length - 1));
            }
            else sides.Add("midline");
            foreach (var side in sides)
            {
                ConceptEntry found = null;
                foreach (var e in selection.Catalog.Entries)
                    if (e.Parts.Count == 1 && e.Kind != ConceptEntryKind.WholeBone && e.ConceptId == concept && e.Side == side.Trim()) { found = e; break; }
                if (found != null) list.Add(found);
                else return new List<ConceptEntry>();
            }
            return list;
        }

        private Vector3 ResolvePoint(string token, Vector3 reference)
        {
            if (markers.TryGetValue(token, out var m)) return m.transform.position;
            bool centroid = token.StartsWith("centroid:", StringComparison.Ordinal);
            Vector3 best = reference, sum = Vector3.zero;
            float bestD = float.MaxValue;
            int n = 0;
            foreach (var e in Targets(token))
            {
                var part = e.Parts[0];
                var b = selection.GetBinding(part.StructureId);
                var verts = b.GetRegionVertices(part.AtomicIds);
                var tr = b.transform;
                foreach (var v in verts)
                {
                    var w = tr.TransformPoint(v);
                    if (centroid) { sum += w; n++; continue; }
                    float d = (w - reference).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = w; }
                }
            }
            return centroid && n > 0 ? sum / n : best;
        }

        private LineRenderer CreateLine(string id)
        {
            var go = new GameObject("Measurement_" + id);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = lineMaterial;
            lr.widthMultiplier = lineWidth;
            lr.useWorldSpace = true;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        /// <summary>One-line text: model value (provisional) + separate textbook reference.</summary>
        public string Describe(MeasurementState s, AnatomyLanguage lang, AnatomyConceptDatabase db)
        {
            var name = s.Record.name.Get(lang);
            if (!s.Supported) return name + " — " + db.Ui("not_computed", lang);
            var unit = s.Record.isAngle ? "°" : " mm";
            var text = $"{name}: {s.Value:0.0}{unit} ({db.Ui("model_value", lang)})";
            if (!string.IsNullOrEmpty(s.Record.textbookReference))
                text += " · " + db.Ui("textbook", lang) + ": " + s.Record.textbookReference;
            return text;
        }

/// <summary>Wires the service at runtime, before the object is first enabled (rooms that load the anatomy model at start).</summary>
        public void Configure(AnatomySelectionService s, Transform root, Material line)
        {
            selection = s; anatomyRoot = root; lineMaterial = line;
        }

#if UNITY_EDITOR
        public void EditorSetup(AnatomySelectionService s, Transform root, Material line) => Configure(s, root, line);
#endif
    }
}
