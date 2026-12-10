using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Pelvic diameters from the exported measurement definitions.
    /// Values are computed in the anatomy root's local space (mm), so presentation transforms / zoom never change them,
    /// and they are recomputed from the bones' current transforms (ready for future motion).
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
            public int PointCount;
            public LineRenderer Line;
            public Vector3 LabelWorld;
        }

        public event Action Changed;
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
            // Recompute only if a bone (or pivot above it) moved; presentation-only camera motion is free.
            bool moved = false;
            foreach (var b in selection.Bindings)
                if (b != null && b.transform.hasChanged) { moved = true; b.transform.hasChanged = false; }
            if (moved) Recalculate();
        }

        /// <summary>Recomputes every supported measurement from current transforms.</summary>
        public void Recalculate()
        {
            foreach (var s in States)
            {
                if (!s.Supported) continue;
                var pts = s.Record.points;
                s.PointCount = pts.Length;
                // first point is a landmark; surface/centroid points depend on it
                for (int i = 0; i < pts.Length; i++)
                    s.World[i] = ResolvePoint(pts[i], s.World[0]);
                var r0 = ToRootMm(s.World[0]);
                var r1 = ToRootMm(s.World[1]);
                if (s.Record.isAngle && pts.Length >= 3)
                {
                    var r2 = ToRootMm(s.World[2]);
                    s.Value = Vector3.Angle(r1 - r0, r2 - r0);
                    s.LabelWorld = s.World[0];
                }
                else
                {
                    s.Value = Vector3.Distance(r0, r1);
                    s.LabelWorld = (s.World[0] + s.World[1]) * 0.5f;
                }
                if (s.Line != null)
                {
                    if (s.Record.isAngle && pts.Length >= 3)
                    {
                        s.Line.positionCount = 3;
                        s.Line.SetPosition(0, s.World[1]);
                        s.Line.SetPosition(1, s.World[0]);
                        s.Line.SetPosition(2, s.World[2]);
                    }
                    else
                    {
                        s.Line.positionCount = 2;
                        s.Line.SetPosition(0, s.World[0]);
                        s.Line.SetPosition(1, s.World[1]);
                    }
                }
            }
            Changed?.Invoke();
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

#if UNITY_EDITOR
        public void EditorSetup(AnatomySelectionService s, Transform root, Material line)
        {
            selection = s; anatomyRoot = root; lineMaterial = line;
        }
#endif
    }
}
