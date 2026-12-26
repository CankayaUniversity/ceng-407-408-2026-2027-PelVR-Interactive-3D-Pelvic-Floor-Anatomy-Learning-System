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
            public TMP_Text text;
            public CanvasGroup group;
            public LineRenderer line;
            public Transform dot;
        }

        [SerializeField] AtlasSettings settings;
        [Tooltip("The room's name tag; its look is copied.")]
        [SerializeField] StructureNameTag template;
        [SerializeField] Material lineMaterial;

        readonly List<Tag> tags = new List<Tag>();
        ExplorerV34Controller explorer;
        SharedAnatomyModel model;
        AnatomyModelPresenter presenter;
        float nextRefresh;
        int used;

        public int VisibleCount => used;

        public void Configure(AtlasSettings atlasSettings, StructureNameTag nameTag, Material line)
        {
            settings = atlasSettings; template = nameTag; lineMaterial = line;
        }

        public void Begin(ExplorerV34Controller controller, SharedAnatomyModel shared)
        {
            explorer = controller; model = shared; presenter = shared.GetComponent<AnatomyModelPresenter>();
            enabled = true;
            nextRefresh = 0f;
        }

        public void End()
        {
            enabled = false;
            foreach (var tag in tags) tag.go.SetActive(false);
            used = 0;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (explorer == null || cam == null) return;
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + settings.labelInterval;
                explorer.Labels.Refresh(cam, explorer.Language, cam.pixelRect); // which labels are visible; costs a few rays
            }

            used = 0;
            var language = explorer.Language;
            foreach (var part in model.Parts.Parts)
                if (part.IsHeld) Show(NameOf(part.Id, language), part.Binding.Renderer.bounds.center, cam, true);

            var hovered = explorer.Selection.Hovered;
            if (used == 0 && hovered != null && !explorer.Multi.Contains(hovered) && explorer.Labels.TryGetAnchor(hovered, out var point, out _))
                Show(hovered.GetName(language), point, cam, true);

            if (explorer.Pelvimetry.Active && explorer.Pelvimetry.Current != null && explorer.Pelvimetry.Current.Supported)
                Show(explorer.Pelvimetry.ValueText(language), explorer.Pelvimetry.LabelWorld, cam, false);
            else
                foreach (var item in explorer.Labels.Items)
                    if (item.Entry != null && explorer.Labels.TryGetAnchor(item.Entry, out var anchor, out _))
                        Show(item.Text, anchor, cam, true);

            for (int i = used; i < tags.Count; i++)
                if (tags[i].go.activeSelf) tags[i].go.SetActive(false);
        }

        string NameOf(string structureId, AnatomyLanguage language)
        {
            var whole = explorer.Selection.Catalog.GetWhole(structureId);
            return whole != null ? whole.GetName(language) : structureId;
        }

        void Show(string text, Vector3 anchor, Camera cam, bool leader)
        {
            var tag = used < tags.Count ? tags[used] : Add();
            used++;
            if (!tag.go.activeSelf) tag.go.SetActive(true);
            if (tag.text.text != text) tag.text.text = text;
            tag.group.alpha = 1f;

            // Outside the model on the side of the anchor, a little towards the user, so labels neither cover it nor sink into it.
            Vector3 eye = cam.transform.position, middle = presenter.Current.Center;
            Vector3 toEye = (eye - anchor).normalized;
            Vector3 outwards = Vector3.ProjectOnPlane(anchor - middle, toEye);
            float reach = outwards.magnitude;
            outwards = reach < 0.005f ? Vector3.up : outwards / reach;
            float gap = leader ? Mathf.Max(0.06f, 0.16f * settings.labelReach) : 0.05f;
            // Without a line the text sits in front of the model: a measured line often runs through the bones.
            Vector3 position = anchor + (outwards + Vector3.up * 0.8f).normalized * gap + toEye * (leader ? 0.06f : settings.valueInFront);
            for (int i = 0; i < used - 1; i++) // stack labels that would cover each other
                if (Vector3.ProjectOnPlane(tags[i].go.transform.position - position, toEye).magnitude < 0.055f) position += Vector3.up * 0.06f;

            var t = tag.go.transform;
            t.SetPositionAndRotation(position, Quaternion.LookRotation(position - eye, Vector3.up));
            t.localScale = Vector3.one * (UITheme.Current.worldCanvasScale * settings.labelScale);
            tag.line.enabled = leader;
            tag.dot.gameObject.SetActive(leader);
            if (!leader) return;
            Vector3 start = anchor + toEye * 0.004f;
            tag.line.SetPosition(0, start);
            tag.line.SetPosition(1, position);
            tag.dot.position = start;
            tag.dot.localScale = Vector3.one * (settings.anchorDotSize / t.localScale.x);
        }

        Tag Add()
        {
            var go = Instantiate(template.gameObject, transform);
            go.name = "AtlasLabel";
            DestroyImmediate(go.GetComponent<StructureNameTag>()); // the copy keeps only the look
            var tag = new Tag { go = go, text = go.GetComponentInChildren<TMP_Text>(true), group = go.GetComponent<CanvasGroup>() };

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
            tags.Add(tag);
            return tag;
        }
    }
}
