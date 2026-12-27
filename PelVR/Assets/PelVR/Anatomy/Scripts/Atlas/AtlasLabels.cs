using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using PelVR.UI;
using TMPro;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>
    /// Names in the air while the atlas is open: selected or basic labels with a line to their structure, the structure pointed at,
    /// each held part and the value of the current measurement. They look like the classroom's name tag, because they are copies of it.
    /// </summary>
    [DisallowMultipleComponent]
    public class AtlasLabels : MonoBehaviour
    {
        class Tag
        {
            public GameObject go;
            public RectTransform rect;
            public TMP_Text text;
            public CanvasGroup group;
            public LineRenderer line;
            public Transform dot;
            // Where it is and wants to be, in degrees from its anchor as seen from the eyes, and how far away.
            public Vector2 offset, goal;
            public float distance, goalDistance;
            public bool placed;
            public int wantedAt;
            // This frame's request.
            public Vector3 anchor;
            public string structure; // the mesh it names, better left uncovered
            public bool leader;
        }

        [SerializeField] AtlasSettings settings;
        [Tooltip("The room's name tag; its look is copied.")]
        [SerializeField] StructureNameTag template;
        [SerializeField] Material lineMaterial;

        readonly Dictionary<string, Tag> tags = new Dictionary<string, Tag>(); // by what they name, so a label keeps its place
        readonly List<string> gone = new List<string>();
        readonly Stack<Tag> spare = new Stack<Tag>();
        readonly List<Tag> shown = new List<Tag>();
        readonly List<Rect> taken = new List<Rect>();
        readonly List<Rect> panels = new List<Rect>();
        readonly List<(Rect area, float nearest)> solid = new List<(Rect, float)>();
        AtlasUI ui;
        ExplorerV34Controller explorer;
        SharedAnatomyModel model;
        AnatomyModelPresenter presenter;
        float nextRefresh;

        public int VisibleCount => shown.Count;
        /// <summary>The label areas as seen from the camera, for tests.</summary>
        public IEnumerable<RectTransform> Shown { get { foreach (var tag in shown) yield return tag.rect; } }

        public void Configure(AtlasSettings atlasSettings, StructureNameTag nameTag, Material line)
        {
            settings = atlasSettings; template = nameTag; lineMaterial = line;
        }

        public void Begin(ExplorerV34Controller controller, SharedAnatomyModel shared, AtlasUI atlasUI)
        {
            explorer = controller; model = shared; ui = atlasUI; presenter = shared.GetComponent<AnatomyModelPresenter>();
            enabled = true;
            nextRefresh = 0f;
        }

        public void End()
        {
            enabled = false;
            foreach (var tag in tags.Values) Release(tag);
            tags.Clear();
            shown.Clear();
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (explorer == null || cam == null) return;
            bool arrange = Time.unscaledTime >= nextRefresh;
            if (arrange)
            {
                nextRefresh = Time.unscaledTime + settings.labelInterval;
                explorer.Labels.Refresh(cam, explorer.Language, cam.pixelRect); // which labels are visible; costs a few rays
            }

            shown.Clear();
            var language = explorer.Language;
            foreach (var part in model.Parts.Parts)
            {
                if (!part.IsHeld) continue;
                var whole = explorer.Selection.Catalog.GetWhole(part.Id);
                if (!explorer.Labels.TryGetAnchor(whole, out var held, out _)) held = part.Binding.Renderer.bounds.center;
                Want("part " + part.Id, whole != null ? whole.GetName(language) : part.Id, held, true, part.Id);
            }
            bool holding = shown.Count > 0;

            var hovered = explorer.Selection.Hovered;
            if (!holding && hovered != null && !explorer.Multi.Contains(hovered) && explorer.Labels.TryGetAnchor(hovered, out var point, out _))
                Want(hovered.Key, hovered.GetName(language), point, true, hovered.PrimaryStructureId);

            if (explorer.Pelvimetry.Active && explorer.Pelvimetry.Current != null && explorer.Pelvimetry.Current.Supported)
                Want("value", explorer.Pelvimetry.ValueText(language), explorer.Pelvimetry.LabelWorld, false);
            else
                foreach (var item in explorer.Labels.Items)
                    if (item.Entry != null && !(holding && IsHeld(item.Entry)) && explorer.Labels.TryGetAnchor(item.Entry, out var anchor, out _))
                        Want(item.Entry.Key, item.Text, anchor, true, explorer.Labels.Mode == LabelMode.Basic ? null : item.Entry.PrimaryStructureId);

            gone.Clear();
            foreach (var pair in tags) if (pair.Value.wantedAt != Time.frameCount) gone.Add(pair.Key);
            foreach (var key in gone) { Release(tags[key]); tags.Remove(key); }

            var sight = new AtlasSight(cam.transform.position, ui.Facing);
            foreach (var tag in shown) arrange |= !tag.placed;
            if (arrange) Arrange(sight, cam.transform.position);
            float follow = 1f - Mathf.Exp(-settings.labelFollow * Time.unscaledDeltaTime);
            foreach (var tag in shown) Pose(tag, sight, cam.transform.position, follow);
        }

        bool IsHeld(ConceptEntry entry)
        {
            var part = entry.PrimaryStructureId != null ? model.Parts.GetPart(entry.PrimaryStructureId) : null;
            return part != null && part.IsHeld;
        }

        void Want(string key, string text, Vector3 anchor, bool leader, string structure = null)
        {
            if (!tags.TryGetValue(key, out var tag))
            {
                tags[key] = tag = spare.Count > 0 ? spare.Pop() : Create();
                tag.placed = false;
                tag.go.SetActive(true);
                tag.group.alpha = 1f;
            }
            if (tag.wantedAt == Time.frameCount) return;
            tag.wantedAt = Time.frameCount;
            if (tag.text.text != text) tag.text.text = text;
            tag.anchor = anchor;
            tag.leader = leader;
            tag.structure = structure;
            shown.Add(tag);
        }

        void Release(Tag tag)
        {
            tag.go.SetActive(false);
            spare.Push(tag);
        }

        // ------------------------------------------------------------------ free places

        const int Directions = 16;
        static readonly float[] Reaches = { 1f, 1.7f, 2.6f, 3.8f, 5.2f };

        /// <summary>
        /// A few times per second: every label gets the free place nearest to its structure, away from panels and other labels. A label
        /// keeps its place until another one is clearly better, so it neither jumps nor trembles.
        /// </summary>
        void Arrange(AtlasSight sight, Vector3 eye)
        {
            panels.Clear();
            foreach (var panel in ui.Panels) if (panel.IsShown) panels.Add(sight.Area(panel.Root));
            solid.Clear();
            foreach (var b in model.Selection.Bindings)
            {
                if (b == null || !b.Renderer.enabled) continue;
                var area = sight.Area(b.Renderer.bounds, out float nearest);
                solid.Add((area, nearest));
            }
            taken.Clear();
            Vector2 middle = sight.Angles(presenter.Current.Center);
            foreach (var tag in shown)
            {
                Vector2 anchor = sight.Angles(tag.anchor);
                float away = Vector3.Distance(tag.anchor, eye);
                Vector2 half = HalfSize(tag, away);
                Vector2 outwards = anchor - middle + new Vector2(0f, 3f);
                float start = outwards.sqrMagnitude < 1f ? 90f : Mathf.Atan2(outwards.y, outwards.x) * Mathf.Rad2Deg;
                float gap = (tag.leader ? settings.labelGap : 0.03f) / away * Mathf.Rad2Deg;

                float best = float.MaxValue;
                Vector2 goal = tag.goal;
                var own = tag.structure != null ? model.Selection.GetBinding(tag.structure) : null;
                var ownArea = own != null ? sight.Area(own.Renderer.bounds, out _) : default;
                float OnStructure(Vector2 center) => own != null && ownArea.Overlaps(Around(center, half)) ? 1.5f : 0f;
                foreach (float reach in Reaches)
                    for (int i = 0; i < Directions; i++)
                    {
                        int step = (i + 1) / 2 * (i % 2 == 0 ? 1 : -1);
                        float turn = step * (360f / Directions), angle = (start + turn) * Mathf.Deg2Rad;
                        var to = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        // The label's edge, not its middle, keeps the distance.
                        var offset = to * (gap * reach) + new Vector2(to.x * half.x, to.y * half.y);
                        float cost = Cost(anchor + offset, half) + OnStructure(anchor + offset) + reach + Mathf.Abs(turn) / 60f;
                        if (cost < best) { best = cost; goal = offset; }
                    }
                if (tag.placed && Cost(anchor + tag.goal, half) + OnStructure(anchor + tag.goal) + tag.goal.magnitude / Mathf.Max(gap, 0.1f) * 0.5f <= best + settings.labelPatience) goal = tag.goal;
                tag.goal = goal;
                var place = Around(anchor + goal, half);
                taken.Add(place);

                // In front of whatever is behind the label, so it doesn't sink into the model.
                float distance = tag.leader ? away - 0.05f : away - settings.valueInFront;
                foreach (var (area, nearest) in solid) if (area.Overlaps(place)) distance = Mathf.Min(distance, nearest - 0.02f);
                tag.goalDistance = Mathf.Max(settings.labelNearest, distance);
                if (tag.placed) continue;
                tag.offset = tag.goal;
                tag.distance = tag.goalDistance;
                tag.placed = true;
            }
        }

        float Cost(Vector2 center, Vector2 half)
        {
            var place = Around(center, half + new Vector2(0.4f, 0.4f));
            float cost = 0f;
            foreach (var other in taken) if (other.Overlaps(place)) cost += 40f;
            foreach (var panel in panels) if (panel.Overlaps(place)) cost += 20f;
            if (Mathf.Abs(center.x) + half.x > settings.labelField.x || center.y + half.y > settings.labelField.y || center.y - half.y < -settings.labelField.y) cost += 10f;
            return cost;
        }

        static Rect Around(Vector2 center, Vector2 half) => new Rect(center - half, half * 2f);

        // Labels have the same size to the eye wherever they are.
        Vector2 HalfSize(Tag tag, float away) => tag.rect.rect.size * (Scale * 0.5f / away * Mathf.Rad2Deg);

        float Scale => UITheme.Current.worldCanvasScale * settings.labelScale;

        void Pose(Tag tag, AtlasSight sight, Vector3 eye, float follow)
        {
            tag.offset = Vector2.Lerp(tag.offset, tag.goal, follow);
            tag.distance = Mathf.Lerp(tag.distance, tag.goalDistance, follow);
            Vector2 anchor = sight.Angles(tag.anchor);
            float away = Vector3.Distance(tag.anchor, eye);
            Vector3 position = eye + sight.Direction(anchor + tag.offset) * tag.distance;
            var t = tag.go.transform;
            t.SetPositionAndRotation(position, Quaternion.LookRotation(position - eye, Vector3.up));
            t.localScale = Vector3.one * (Scale * tag.distance / away);
            tag.line.enabled = tag.leader;
            if (tag.dot.gameObject.activeSelf != tag.leader) tag.dot.gameObject.SetActive(tag.leader);
            if (!tag.leader) return;
            Vector3 start = tag.anchor + (eye - tag.anchor) * (0.004f / away);
            // The line ends at the label's edge.
            Vector2 half = HalfSize(tag, away), back = -tag.offset;
            float toEdge = Mathf.Min(1f, Mathf.Min(half.x / Mathf.Max(1e-3f, Mathf.Abs(back.x)), half.y / Mathf.Max(1e-3f, Mathf.Abs(back.y))));
            tag.line.SetPosition(0, start);
            tag.line.SetPosition(1, eye + sight.Direction(anchor + tag.offset + back * toEdge) * tag.distance);
            tag.dot.position = start;
            tag.dot.localScale = Vector3.one * (settings.anchorDotSize / t.localScale.x);
        }

        Tag Create()
        {
            var go = Instantiate(template.gameObject, transform);
            go.name = "AtlasLabel";
            DestroyImmediate(go.GetComponent<StructureNameTag>()); // the copy keeps only the look
            var tag = new Tag { go = go, rect = (RectTransform)go.transform, text = go.GetComponentInChildren<TMP_Text>(true), group = go.GetComponent<CanvasGroup>() };

            var line = new GameObject("Leader");
            line.transform.SetParent(transform, false);
            tag.line = line.AddComponent<LineRenderer>();
            tag.line.sharedMaterial = lineMaterial;
            tag.line.widthMultiplier = settings.leaderWidth;
            tag.line.positionCount = 2;
            tag.line.useWorldSpace = true;
            tag.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(dot.GetComponent<Collider>());
            dot.name = "Anchor";
            dot.transform.SetParent(transform, false);
            dot.GetComponent<Renderer>().sharedMaterial = lineMaterial;
            tag.dot = dot.transform;
            // Line and dot belong to the label: they go off with it.
            line.transform.SetParent(go.transform, true);
            dot.transform.SetParent(go.transform, true);
            return tag;
        }
    }
}
