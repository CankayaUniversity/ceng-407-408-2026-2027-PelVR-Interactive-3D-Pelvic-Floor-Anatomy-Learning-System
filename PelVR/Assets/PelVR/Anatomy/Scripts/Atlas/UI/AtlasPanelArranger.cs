using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>Directions as seen from a point: x to the right and y up in degrees, measured from the way the atlas faces.</summary>
    public readonly struct AtlasSight
    {
        readonly Vector3 eye;
        readonly Quaternion facing, inverse;

        public AtlasSight(Vector3 eyePosition, Vector3 forward)
        {
            eye = eyePosition;
            facing = Quaternion.LookRotation(forward, Vector3.up);
            inverse = Quaternion.Inverse(facing);
        }

        public Vector2 Angles(Vector3 point)
        {
            var p = inverse * (point - eye);
            return new Vector2(Mathf.Atan2(p.x, p.z), Mathf.Atan2(p.y, Mathf.Sqrt(p.x * p.x + p.z * p.z))) * Mathf.Rad2Deg;
        }

        public Vector3 Direction(Vector2 angles) => facing * (Quaternion.Euler(-angles.y, angles.x, 0f) * Vector3.forward);

        static readonly Vector3[] corners = new Vector3[8];

        /// <summary>The area a box covers and how near it comes.</summary>
        public Rect Area(Bounds box, out float nearest)
        {
            Vector3 c = box.center, e = box.extents;
            for (int i = 0; i < 8; i++) corners[i] = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            nearest = Mathf.Sqrt(box.SqrDistance(eye));
            return Around(corners, 8);
        }

        public Rect Area(RectTransform panel)
        {
            var r = panel.rect;
            corners[0] = panel.TransformPoint(new Vector3(r.xMin, r.yMin)); corners[1] = panel.TransformPoint(new Vector3(r.xMax, r.yMin));
            corners[2] = panel.TransformPoint(new Vector3(r.xMin, r.yMax)); corners[3] = panel.TransformPoint(new Vector3(r.xMax, r.yMax));
            return Around(corners, 4);
        }

        Rect Around(Vector3[] points, int count)
        {
            Vector2 min = Angles(points[0]), max = min;
            for (int i = 1; i < count; i++)
            {
                var a = Angles(points[i]);
                min = Vector2.Min(min, a);
                max = Vector2.Max(max, a);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }

    /// <summary>
    /// Keeps the panels and the model apart when the model is enlarged or parts are taken out. A panel first moves aside as far as its
    /// layout allows. If the model still covers it, the panel comes nearer until it really is in front of the model, at the
    /// same size to the eye. Depth stays true for both eyes and for the controller ray; nothing is drawn on top. The model is never limited.
    /// </summary>
    public class AtlasPanelArranger
    {
        readonly List<(Rect area, float nearest)> model = new List<(Rect, float)>();
        float next, crowdedSince = -1f;

        /// <summary>The model covers so much that the panels should be small.</summary>
        public bool Crowded { get; private set; }

        public void Step(IReadOnlyList<AtlasPanel> panels, SharedAnatomyModel shared, AtlasLayout layout, Vector3 eyes, Vector3 facing, bool rest)
        {
            float now = Time.unscaledTime;
            if (!rest && now >= next)
            {
                next = now + layout.arrangeInterval;
                var sight = new AtlasSight(eyes, facing);
                model.Clear();
                foreach (var b in shared.Selection.Bindings)
                {
                    if (b == null || !b.Renderer.enabled) continue;
                    var area = sight.Area(b.Renderer.bounds, out float nearest);
                    model.Add((area, nearest));
                }
                int covered = 0;
                foreach (var panel in panels)
                    if (panel.IsShown && Arrange(panel, layout)) covered++;
                bool crowded = covered >= layout.crowdedPanels;
                // Small panels only after a while, and large ones again only after a while: no flicker at the limit.
                if (crowded == Crowded) crowdedSince = -1f;
                else if (crowdedSince < 0f) crowdedSince = now;
                else if (now - crowdedSince > layout.crowdedDelay) { Crowded = crowded; crowdedSince = -1f; }
            }
            float follow = 1f - Mathf.Exp(-layout.arrangeSpeed * Time.unscaledDeltaTime);
            foreach (var panel in panels) if (!rest) panel.Follow(follow);
        }

        public void Reset() { Crowded = false; crowdedSince = -1f; next = 0f; }

        bool Arrange(AtlasPanel panel, AtlasLayout layout)
        {
            var home = panel.HomeArea;
            var give = panel.Give;
            var aside = Vector2.zero;
            float covered = NearestOver(home, panel.HomeDistance, layout.clearance);
            if (covered < float.MaxValue && give != Vector2.zero)
            {
                // The smallest of a few steps to the outside that gets clear, or else the whole way.
                for (int i = 1; i <= 4; i++)
                {
                    aside = give * (i / 4f);
                    var moved = home;
                    moved.position += aside;
                    covered = NearestOver(moved, panel.HomeDistance, layout.clearance);
                    if (covered == float.MaxValue) break;
                }
            }
            float distance = covered == float.MaxValue ? panel.HomeDistance : Mathf.Clamp(covered - layout.clearance, layout.nearestPanel, panel.HomeDistance);
            panel.SetGoal(aside, distance / panel.HomeDistance);
            return covered < float.MaxValue && home.width > 0f;
        }

        /// <summary>How near the model comes inside an area, if it reaches in front of a panel there.</summary>
        float NearestOver(Rect area, float distance, float clearance)
        {
            float result = float.MaxValue;
            foreach (var (part, nearest) in model)
                if (nearest < distance + clearance && part.Overlaps(area)) result = Mathf.Min(result, nearest);
            return result;
        }
    }
}
