using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>
    /// Drag-and-place session: lifts the chosen structures (all pieces sharing an id move as one group) out of the
    /// model onto a tray in front of it. The student drags each group back; drops are checked against the original
    /// position in model space, so rotating or zooming the model mid-task still works.
    /// Guided mode snaps and locks correct drops; assessment mode only evaluates when asked.
    /// </summary>
    public class AnatomyPlacement : MonoBehaviour
    {
        [Tooltip("Max distance from the true position, in model units, that still counts as correct.")]
        [SerializeField] float tolerance = 0.035f;
        [Tooltip("Centre of the tray in model space: a row just above the model, clear of the side panels.")]
        [SerializeField] Vector3 trayCenter = new Vector3(0f, 0.19f, 0.02f);
        [Tooltip("Spacing of the tray grid in model space: x across, y down.")]
        [SerializeField] Vector2 traySpacing = new Vector2(0.15f, 0.09f);
        [SerializeField] Material targetMaterial;

        struct Original
        {
            public Transform piece, parent;
            public Vector3 localPosition, localScale;
            public Quaternion localRotation;
            public int sibling;
        }

        readonly List<Original> originals = new List<Original>();
        readonly Dictionary<string, PlaceableGroup> groups = new Dictionary<string, PlaceableGroup>();
        readonly Dictionary<string, Vector3> targets = new Dictionary<string, Vector3>();
        readonly Dictionary<string, Vector3> traySlots = new Dictionary<string, Vector3>();
        readonly List<GameObject> markers = new List<GameObject>();
        Transform model;
        bool snapWhenCorrect;

        public static AnatomyPlacement Instance { get; private set; }
        public bool Active { get; private set; }
        public IReadOnlyCollection<string> Ids => groups.Keys;

        /// <summary>id, dropped in the right place.</summary>
        public event Action<string, bool> Dropped;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            End();
            if (Instance == this) Instance = null;
        }

        public void Configure(Material markerMaterial) => targetMaterial = markerMaterial;

        public bool Begin(IList<string> ids, bool snapCorrectDrops, bool showTargets)
        {
            End();
            snapWhenCorrect = snapCorrectDrops;
            var pieces = new Dictionary<string, List<AnatomyStructure>>();
            foreach (var s in AnatomySelection.Structures)
            {
                if (!ids.Contains(s.Id)) continue;
                if (!pieces.TryGetValue(s.Id, out var list)) pieces[s.Id] = list = new List<AnatomyStructure>();
                list.Add(s);
            }
            if (pieces.Count == 0) return false;
            foreach (var list in pieces.Values) { model = list[0].transform.parent; break; }

            int index = 0, count = pieces.Count;
            int columns = Mathf.Min(count, 4);
            int rows = Mathf.CeilToInt(count / (float)columns);
            foreach (string id in ids)
            {
                if (!pieces.TryGetValue(id, out var list)) continue;
                Vector3 centroid = Vector3.zero;
                foreach (var s in list) centroid += model.InverseTransformPoint(s.transform.position);
                centroid /= list.Count;

                var group = new GameObject($"Place_{id}").transform;
                group.SetParent(model, false);
                group.localPosition = centroid;
                foreach (var s in list)
                {
                    var t = s.transform;
                    originals.Add(new Original
                    {
                        piece = t, parent = t.parent, localPosition = t.localPosition, localRotation = t.localRotation,
                        localScale = t.localScale, sibling = t.GetSiblingIndex()
                    });
                    t.SetParent(group, true);
                    s.SetVisible(true);
                }

                int col = index % columns, row = index / columns;
                var slot = trayCenter + new Vector3((col - (columns - 1) * 0.5f) * traySpacing.x,
                    ((rows - 1) * 0.5f - row) * traySpacing.y, 0f);
                traySlots[id] = slot;
                targets[id] = centroid;
                group.localPosition = slot;

                var placeable = group.gameObject.AddComponent<PlaceableGroup>();
                placeable.Init(this, id);
                groups[id] = placeable;
                markers.Add(CreateMarker(id, centroid, showTargets));
                index++;
            }
            Active = true;
            return true;
        }

        GameObject CreateMarker(string id, Vector3 localPosition, bool visible)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = $"Target_{id}";
            Destroy(marker.GetComponent<Collider>());
            marker.transform.SetParent(model, false);
            marker.transform.localPosition = localPosition;
            marker.transform.localScale = Vector3.one * 0.012f;
            if (targetMaterial != null) marker.GetComponent<Renderer>().sharedMaterial = targetMaterial;
            marker.SetActive(visible);
            return marker;
        }

        public void ShowTargets(bool show)
        {
            foreach (var m in markers) if (m != null) m.SetActive(show);
        }

        public bool IsCorrect(string id) =>
            groups.TryGetValue(id, out var g) && Vector3.Distance(g.transform.localPosition, targets[id]) <= tolerance;

        public bool IsLocked(string id) => groups.TryGetValue(id, out var g) && g.Locked;
        public bool HasMoved(string id) => groups.TryGetValue(id, out var g) && g.Moved;

        public int CountLocked()
        {
            int n = 0;
            foreach (var g in groups.Values) if (g.Locked) n++;
            return n;
        }

        public int CountMoved()
        {
            int n = 0;
            foreach (var g in groups.Values) if (g.Moved) n++;
            return n;
        }

        internal void OnDropped(PlaceableGroup group)
        {
            // Depth is hard to judge along a ray, so a drop is slid along the line of sight to the depth of its
            // true position; only where it sits across the student's view decides whether it is correct.
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 eye = cam.transform.position, forward = cam.transform.forward;
                Vector3 target = model.TransformPoint(targets[group.Id]);
                Vector3 dir = (group.transform.position - eye).normalized;
                float cos = Vector3.Dot(dir, forward);
                if (cos > 0.2f) group.transform.position = eye + dir * (Vector3.Dot(target - eye, forward) / cos);
            }

            bool correct = IsCorrect(group.Id);
            if (correct && snapWhenCorrect)
            {
                group.transform.localPosition = targets[group.Id];
                group.Locked = true;
            }
            Dropped?.Invoke(group.Id, correct);
        }

        /// <summary>Puts every piece that is not locked back on the tray.</summary>
        public void ReturnUnlockedToTray()
        {
            foreach (var pair in groups)
                if (!pair.Value.Locked)
                {
                    pair.Value.transform.localPosition = traySlots[pair.Key];
                    pair.Value.Moved = false;
                }
        }

        /// <summary>Restores every piece to its place in the model.</summary>
        public void End()
        {
            foreach (var o in originals)
            {
                if (o.piece == null || o.parent == null) continue;
                o.piece.SetParent(o.parent, false);
                o.piece.localPosition = o.localPosition;
                o.piece.localRotation = o.localRotation;
                o.piece.localScale = o.localScale;
                o.piece.SetSiblingIndex(o.sibling);
            }
            originals.Clear();
            foreach (var g in groups.Values) if (g != null) Destroy(g.gameObject);
            foreach (var m in markers) if (m != null) Destroy(m);
            groups.Clear();
            markers.Clear();
            targets.Clear();
            traySlots.Clear();
            Active = false;
        }
    }
}
