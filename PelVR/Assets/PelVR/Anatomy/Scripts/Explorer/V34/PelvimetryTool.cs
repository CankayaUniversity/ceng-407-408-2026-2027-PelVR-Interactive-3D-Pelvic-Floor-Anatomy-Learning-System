using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Pelvimetry as a separate review tool. Uses the measurement data of AnatomyMeasurementSystem (values are computed there) but
    /// draws its own minimal visuals: one line (or two legs + arc for an angle), only the 2–3 points of the active measurement as
    /// small neutral dots, drawn on top of the bone so the line stays readable from any side. All landmark markers stay hidden.
    /// While active, model clicks do not replace the measurement card (see BlocksModelSelection).
    /// </summary>
    [DisallowMultipleComponent]
    public class PelvimetryTool : MonoBehaviour
    {
        [SerializeField] private AnatomyMeasurementSystem measurements;
        [SerializeField] private Material overlayMaterial;      // PelVR/Anatomy/Overlay (ZTest Always)
        [SerializeField] private Color lineColor = new Color32(0x1D, 0x5F, 0xD1, 255);
        [SerializeField] private Color pointColor = new Color32(0x0B, 0x3D, 0x91, 255);
        [SerializeField] private float lineWidth = 0.0012f;
        [SerializeField] private float pointDiameter = 0.0035f;

        public event Action Changed;
        public bool Active { get; private set; }
        public AnatomyMeasurementSystem.MeasurementState Current { get; private set; }
        public bool BlocksModelSelection => Active && Current != null;
        public IReadOnlyList<AnatomyMeasurementSystem.MeasurementState> States => measurements.States;
        /// <summary>World position for the value label (midpoint, or the vertex for an angle).</summary>
        public Vector3 LabelWorld => Current != null ? Current.LabelWorld : Vector3.zero;
        public int VisiblePointCount { get; private set; }

        private LineRenderer line, arc;
        private readonly List<Transform> dots = new List<Transform>();
        private MaterialPropertyBlock mpb;

        /// <summary>Line and dots keep their proportion to the model when it is shown enlarged (VR); off on the desktop, where the model is life-size.</summary>
        public bool ScaleWithModel { get; set; }

        private bool following;

        public void Initialize()
        {
            measurements.Initialize();
            if (following) return;
            following = true;
            measurements.PresentationMoved += FollowModel;
            measurements.Changed += FollowModel;
        }

        private void OnDestroy() 
        {
            if (!following) return;
            measurements.PresentationMoved -= FollowModel;
            measurements.Changed -= FollowModel;
        }

        private void FollowModel() { if (Active && Current != null && Current.Supported) Draw(Current); }

        public void Enter()
        {
            Initialize();
            Active = true;
            Clear(false);
            Changed?.Invoke();
        }

        public void Exit()
        {
            Active = false;
            Clear(false);
            Changed?.Invoke();
        }

        /// <summary>Shows one measurement (clears the previous). Returns false for measurements not computed in this model.</summary>
        public bool Show(string id)
        {
            Initialize();
            if (!Active) Active = true;
            Clear(false);
            AnatomyMeasurementSystem.MeasurementState s = null;
            foreach (var st in measurements.States) if (st.Record.id == id) s = st;
            Current = s;
            if (s == null || !s.Supported) { Changed?.Invoke(); return false; }
            measurements.Recalculate();
            Draw(s);
            Changed?.Invoke();
            return true;
        }

        private void Draw(AnatomyMeasurementSystem.MeasurementState s)
        {
            EnsureVisuals();
            float size = ScaleWithModel ? measurements.AnatomyRoot.lossyScale.x : 1f;
            line.widthMultiplier = lineWidth * size;
            arc.widthMultiplier = lineWidth * 0.8f * size;
            if (s.Record.isAngle && s.PointCount >= 3)
            {
                line.positionCount = 3;
                line.SetPosition(0, s.World[1]); line.SetPosition(1, s.World[0]); line.SetPosition(2, s.World[2]);
                DrawArc(s.World[0], s.World[1], s.World[2]);
                arc.enabled = true;
            }
            else
            {
                line.positionCount = 2;
                line.SetPosition(0, s.World[0]); line.SetPosition(1, s.World[1]);
                arc.enabled = false;
            }
            line.enabled = true;
            VisiblePointCount = Mathf.Min(s.PointCount, 3);
            for (int i = 0; i < dots.Count; i++)
            {
                bool on = i < VisiblePointCount;
                dots[i].gameObject.SetActive(on);
                if (!on) continue;
                dots[i].position = s.World[i];
                dots[i].localScale = Vector3.one * (pointDiameter * size);
            }
        }

        public void Clear() => Clear(true);

        private void Clear(bool notify)
        {
            Current = null;
            VisiblePointCount = 0;
            measurements.SetLandmarksVisible(false);
            foreach (var st in measurements.States) if (st.Visible) measurements.SetVisible(st, false);
            if (line != null) line.enabled = false;
            if (arc != null) arc.enabled = false;
            foreach (var d in dots) d.gameObject.SetActive(false);
            if (notify) Changed?.Invoke();
        }

        /// <summary>Anatomical view in which the active line appears longest on screen.</summary>
        public AnatomicalView SuggestedView(Transform root)
        {
            if (Current == null || !Current.Supported) return AnatomicalView.Anterior;
            var a = Current.World[0]; var b = Current.World[1];
            if (Current.Record.isAngle && Current.PointCount >= 3) b = (Current.World[1] + Current.World[2]) * 0.5f;
            var seg = (b - a).normalized;
            var views = new (AnatomicalView v, Vector3 d)[]
            {
                (AnatomicalView.Anterior, -root.forward), (AnatomicalView.Posterior, root.forward), (AnatomicalView.Superior, root.up),
                (AnatomicalView.Inferior, -root.up), (AnatomicalView.LeftLateral, root.right), (AnatomicalView.RightLateral, -root.right)
            };
            float best = 2f; var bv = AnatomicalView.Anterior;
            foreach (var (v, d) in views) { float c = Mathf.Abs(Vector3.Dot(seg, d)); if (c < best - 1e-3f) { best = c; bv = v; } }
            if (Current.Record.isAngle) bv = AnatomicalView.Inferior;   // the subpubic angle lies under the arch
            return bv;
        }

        public string ValueText(AnatomyLanguage lang)
        {
            if (Current == null) return "";
            if (!Current.Supported) return "";
            return Current.Record.isAngle ? $"{Current.Value:0.0}°" : $"{Current.Value:0.0} mm";
        }

        private void EnsureVisuals()
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            if (line == null) line = MakeLine("Pelvimetry_Line", lineWidth);
            if (arc == null) arc = MakeLine("Pelvimetry_Arc", lineWidth * 0.8f);
            while (dots.Count < 3)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "Pelvimetry_Point" + dots.Count;
                var col = go.GetComponent<Collider>();
                if (col != null) { if (Application.isPlaying) Destroy(col); else DestroyImmediate(col); }   // never blocks picking
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * pointDiameter;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = overlayMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mpb.SetColor("_Color", pointColor); r.SetPropertyBlock(mpb);
                go.SetActive(false);
                dots.Add(go.transform);
            }
        }

        private LineRenderer MakeLine(string name, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = overlayMaterial;
            lr.widthMultiplier = width;
            lr.useWorldSpace = true;
            lr.numCapVertices = 3;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.startColor = lr.endColor = lineColor;
            mpb.SetColor("_Color", lineColor); lr.SetPropertyBlock(mpb);
            lr.enabled = false;
            return lr;
        }

        private void DrawArc(Vector3 vertex, Vector3 p1, Vector3 p2)
        {
            var a = p1 - vertex; var b = p2 - vertex;
            float r = Mathf.Min(a.magnitude, b.magnitude) * 0.3f;
            const int n = 24;
            arc.positionCount = n + 1;
            for (int i = 0; i <= n; i++)
                arc.SetPosition(i, vertex + Vector3.Slerp(a.normalized, b.normalized, i / (float)n) * r);
        }

/// <summary>Wires the service at runtime, before the object is first enabled (rooms that load the anatomy model at start).</summary>
        public void Configure(AnatomyMeasurementSystem m, Material overlay)
        {
            measurements = m; overlayMaterial = overlay;
        }

#if UNITY_EDITOR
        public void EditorSetup(AnatomyMeasurementSystem m, Material overlay) => Configure(m, overlay);
#endif
    }
}
