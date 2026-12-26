// Compiled only when Burcu's bone model package (shared on Google Drive, not in Git) is imported.
// BoneModelDefine (Editor/BoneModel) sets PELVR_BONE_MODEL automatically when it finds the package.
#if PELVR_BONE_MODEL
using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace PelVR.Anatomy
{
    /// <summary>
    /// Connects Burcu's anatomy model (bones: one mesh per bone, with regions such as ilium/ischium/pubis painted inside each mesh)
    /// to PelVR's anatomy system. Each PelVR structure id becomes a <see cref="BoneRegionStructure"/>, so the info
    /// card, name tag, layer toggles, guided learning and assessment work unchanged. Pointing and the trigger come
    /// from the XR controller rays (the mesh-region lookup needs the hit triangle, which UI pointer events don't carry).
    /// Highlights go through the model's own region shader. When the full model is on this computer (see
    /// <see cref="FullModelLoader"/>), its muscles, ligaments, joints and connective tissue become structures too.
    /// </summary>
    [DefaultExecutionOrder(-70)]
    public class BoneModelAdapter : MonoBehaviour
    {
        // PelVR structure id -> layer. The bone model's concept ids use the same names.
        static readonly (string id, string layer)[] Mapping =
        {
            ("ilium", "bones"), ("ischium", "bones"), ("pubis", "bones"), ("sacrum", "bones"), ("coccyx", "bones"),
            ("femur", "bones"), ("l4", "bones"), ("l5", "bones"),
            ("sacroiliac_joint", "joints"), ("pubic_symphysis", "joints"),
        };

        // Layer of each soft-tissue mesh in the full model -> PelVR layer.
        static readonly Dictionary<string, string> TissueLayers = new Dictionary<string, string>
        {
            { "Muscles", "muscles" }, { "Ligaments", "ligaments" }, { "Joints", "joints" }, { "ConnectiveTissue", "connective_tissue" },
        };

        // Joint tissue that belongs to a joint PelVR already has a card for.
        static readonly Dictionary<string, string> TissueOfJoint = new Dictionary<string, string>
        {
            { "sacroiliac_joint_tissue", "sacroiliac_joint" }, { "interpubic_disc", "pubic_symphysis" },
        };

        [SerializeField] AnatomySelectionService service;
        [SerializeField] float maxRayDistance = 10f;
        [SerializeField] LayerMask rayLayers = ~0;
        [Tooltip("Seconds a ray must stay on a neighbouring structure before it takes over, so a shaky hand on a border doesn't flicker.")]
        [SerializeField] float switchDelay = 0.06f;
        [Tooltip("Seconds a ray may slip off the model (gaps between bones) before the structure is let go.")]
        [SerializeField] float releaseDelay = 0.12f;
        [Tooltip("Seconds to rest on a smaller area inside the held structure (a joint surface on a bone) before it takes over.")]
        [SerializeField] float innerDelay = 0.45f;

        static readonly int HighlightColorId = Shader.PropertyToID("_HighlightColor");
        static readonly int HoverColorId = Shader.PropertyToID("_HoverColor");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        readonly List<BoneRegionStructure> regions = new List<BoneRegionStructure>();
        readonly Dictionary<RegionMeshBinding, Color> boneColors = new Dictionary<RegionMeshBinding, Color>();
        readonly List<RegionMeshBinding> unmapped = new List<RegionMeshBinding>();
        readonly List<ConceptEntry> selectedEntries = new List<ConceptEntry>();
        readonly HashSet<int> hiddenAtoms = new HashSet<int>();
        // Mesh id -> region id -> the region's outermost points, worked out once while the room loads.
        readonly Dictionary<string, Dictionary<int, Vector3[]>> outlines = new Dictionary<string, Dictionary<int, Vector3[]>>();
        MaterialPropertyBlock block;
        NearFarInteractor[] interactors = System.Array.Empty<NearFarInteractor>();
        float nextInteractorScan;
        readonly Dictionary<NearFarInteractor, Pointing> pointings = new Dictionary<NearFarInteractor, Pointing>();
        NearFarInteractor leading; // the controller that captured something last decides what is highlighted
        BoneRegionStructure hovered;
        readonly HashSet<string> dirtyMeshes = new HashSet<string>();
        bool allDirty = true;
        bool bonesLayerShown = true;

        public void Configure(AnatomySelectionService selectionService) => service = selectionService;

        void Awake()
        {
            if (service == null) service = GetComponentInChildren<AnatomySelectionService>(true);
            if (service == null)
            {
                Debug.LogError("BoneModelAdapter: no AnatomySelectionService under the model.", this);
                enabled = false;
                return;
            }
            service = FullModelLoader.Swap(service, transform);
            service.Initialize();
            block = new MaterialPropertyBlock();
            var tissue = TissueById();

            foreach (var (id, layer) in Mapping)
            {
                var entries = new List<ConceptEntry>();
                foreach (var e in service.Catalog.Entries)
                    if (e.ConceptId == id && (e.Kind == ConceptEntryKind.Region || e.Kind == ConceptEntryKind.JointGroup || e.Kind == ConceptEntryKind.WholeBone))
                        entries.Add(e);
                if (tissue.TryGetValue(id, out var own))
                {
                    entries.AddRange(own.entries);
                    tissue.Remove(id);
                }
                if (entries.Count == 0) continue;
                AddStructure(id, layer, entries, null);
            }
            foreach (var pair in tissue) AddStructure(pair.Key, pair.Value.layer, pair.Value.entries, pair.Value.meshes);

            foreach (var b in service.Bindings)
            {
                if (b == null) continue;
                var mat = b.DefaultMaterial != null ? b.DefaultMaterial : b.Renderer != null ? b.Renderer.sharedMaterial : null;
                boneColors[b] = mat != null && mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : new Color(0.93f, 0.90f, 0.83f);
                bool used = false;
                foreach (var r in regions) used |= r.Touches(b.StructureId);
                if (!used) unmapped.Add(b); // femurs, L4, L5: shown with the bones layer, not selectable yet
            }
        }

        // The atlas switches the adapter off while it uses the model; coming back, everything is drawn again.
        void OnEnable() => allDirty = true;

        void OnDisable()
        {
            pointings.Clear();
            leading = null;
            if (hovered != null && AnatomySelection.Instance != null) AnatomySelection.Instance.SetHovered(hovered.Id, false);
            hovered = null;
        }

        void AddStructure(string id, string layer, List<ConceptEntry> entries, List<RegionMeshBinding> movable)
        {
            var go = new GameObject("Region_" + id);
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            if (movable != null)
            {
                // The meshes move with the structure, so "Place the muscles" can lift them out of the model.
                var bounds = movable[0].Renderer.bounds;
                foreach (var b in movable) bounds.Encapsulate(b.Renderer.bounds);
                var space = service.transform; // life-size model space, which turns and zooms with the model
                while (space.name != "Model" && space.parent != null && space != transform) space = space.parent;
                go.transform.SetParent(space, false);
                go.transform.position = bounds.center;
                foreach (var b in movable) b.transform.SetParent(go.transform, true);
            }
            var region = go.AddComponent<BoneRegionStructure>();
            region.Configure(id, layer);
            // A joint is partly a surface on the bones: hiding the joints layer stops it being pointed at, but must
            // not cut holes in the bones. Only meshes of the structure's own layer are hidden.
            region.Setup(this, entries, structureId => LayerOf(structureId) == layer, AtomsOfMesh);
            regions.Add(region);
            go.SetActive(true);
        }

        string LayerOf(string meshId)
        {
            var mesh = service.Catalog.Database.GetMesh(meshId);
            return mesh != null && TissueLayers.TryGetValue(mesh.layer, out var layer) ? layer : "bones";
        }

        /// <summary>The full model's soft tissue, left and right under one id. Empty for the bones-only model.</summary>
        Dictionary<string, (string layer, List<ConceptEntry> entries, List<RegionMeshBinding> meshes)> TissueById()
        {
            var found = new Dictionary<string, (string layer, List<ConceptEntry> entries, List<RegionMeshBinding> meshes)>();
            foreach (var b in service.Bindings)
            {
                if (b == null || b.Renderer == null) continue;
                var whole = service.Catalog.GetWhole(b.StructureId);
                if (whole == null || !TissueLayers.TryGetValue(whole.Layer, out var layer)) continue;
                string id = TissueOfJoint.TryGetValue(whole.ConceptId, out var joint) ? joint : whole.ConceptId;
                if (!found.TryGetValue(id, out var item))
                    found[id] = item = (layer, new List<ConceptEntry>(), new List<RegionMeshBinding>());
                item.entries.Add(whole);
                item.meshes.Add(b);
                if (whole.Term != null && whole.Term.name != null)
                {
                    var name = whole.Term.name;
                    AnatomyDatabase.SetModelName(id, new LocalizedText(name.tr, name.en, name.pt), name.la);
                }
            }
            return found;
        }

        internal void MarkDirty(IEnumerable<string> meshIds) => dirtyMeshes.UnionWith(meshIds);

        /// <summary>Every region painted on a mesh (for whole-bone entries such as the femur or L4).</summary>
        IEnumerable<int> AtomsOfMesh(string structureId)
        {
            var b = service.GetBinding(structureId);
            if (b == null) return System.Array.Empty<int>();
            b.EnsureLookup();
            return b.PresentIds;
        }

        void Update()
        {
            if (Time.unscaledTime >= nextInteractorScan)
            {
                interactors = FindObjectsByType<NearFarInteractor>();
                nextInteractorScan = Time.unscaledTime + 2f;
            }

            var selection = AnatomySelection.Instance;
            foreach (var interactor in interactors)
            {
                if (interactor == null) continue;
                if (!pointings.TryGetValue(interactor, out var pointing)) pointings[interactor] = pointing = new Pointing();
                if (!interactor.isActiveAndEnabled)
                {
                    pointing.Held = pointing.Next = null;
                    continue;
                }
                bool onModel = TryPoint(interactor, out var hit);
                bool pressed = onModel && interactor.uiPressInput.ReadWasPerformedThisFrame();
                if (Follow(pointing, onModel, hit, pressed)) leading = interactor;
                if (pressed && pointing.Held != null)
                {
                    leading = interactor;
                    if (selection != null) selection.Click(pointing.Held.Id);
                }
            }

            BoneRegionStructure pointed = HeldBy(leading);
            if (pointed == null)
                foreach (var interactor in interactors)
                    if (pointed == null) pointed = HeldBy(interactor);

            if (pointed != hovered && selection != null)
            {
                if (pointed != null) selection.SetHovered(pointed.Id, true); // replaces the previous one
                else selection.SetHovered(hovered.Id, false);
                hovered = pointed;
            }

            bool bonesShown = AnatomyLayerController.Instance == null || AnatomyLayerController.Instance.IsVisible("bones");
            if (bonesShown != bonesLayerShown)
            {
                bonesLayerShown = bonesShown;
                foreach (var b in unmapped)
                {
                    if (b.Renderer != null) b.Renderer.enabled = bonesShown;
                    if (b.Collider != null) b.Collider.enabled = bonesShown;
                }
            }
        }

        /// <summary>What one controller holds, and what may take over from it.</summary>
        class Pointing
        {
            public BoneRegionStructure Held, Next; // Next is null while the ray is off the model
            public float NextSince;
            public float OnHeldAt; // last time the ray was on the held structure
        }

        BoneRegionStructure HeldBy(NearFarInteractor interactor) =>
            interactor != null && pointings.TryGetValue(interactor, out var pointing) ? pointing.Held : null;

        /// <summary>Whether this controller's ray reaches a visible part of the model.</summary>
        bool TryPoint(NearFarInteractor interactor, out AnatomyHit result)
        {
            result = default;
            var caster = interactor.farInteractionCaster;
            var origin = caster != null && caster.effectiveCastOrigin != null ? caster.effectiveCastOrigin : interactor.transform;
            if (!Physics.Raycast(origin.position, origin.forward, out var hit, maxRayDistance, rayLayers, QueryTriggerInteraction.Ignore)) return false;
            // A UI panel in front of the model takes the ray. The UI system also reports solid objects, the model
            // itself included, slightly behind a moving ray: those must not count, or the model blocks itself.
            if (interactor.TryGetCurrentUIRaycastResult(out var ui) && ui.isValid && !(ui.module is TrackedDevicePhysicsRaycaster)
                && ui.distance < hit.distance) return false;
            return service.TryResolveHit(hit, out result) && !result.Binding.IsAtomHidden(result.AtomicId);
        }

        /// <summary>
        /// Keeps the held structure for as long as the ray is on it, and lets go only once the ray has really left.
        /// Returns true when a new structure was captured.
        /// </summary>
        bool Follow(Pointing pointing, bool onModel, AnatomyHit hit, bool pressed)
        {
            if (pointing.Held != null && !pointing.Held.IsVisible) pointing.Held = null;
            var under = onModel ? Resolve(hit) : null;
            float now = Time.unscaledTime;
            if (under == pointing.Held)
            {
                pointing.Next = under;
                pointing.OnHeldAt = now;
                return false;
            }

            if (pointing.Next != under)
            {
                pointing.Next = under;
                pointing.NextSince = now;
            }
            bool stillOnHeld = under != null && pointing.Held != null && pointing.Held.Contains(hit.Binding.StructureId, hit.AtomicId);
            float wait = pointing.Held == null || (pressed && !stillOnHeld) ? 0f
                : stillOnHeld ? innerDelay
                : under == null ? releaseDelay
                : switchDelay;
            if (stillOnHeld) pointing.OnHeldAt = now;
            // Wandering between several other structures must not keep the old one held.
            bool longGone = now - pointing.OnHeldAt >= releaseDelay;
            if (now - pointing.NextSince < wait && !longGone) return false;
            pointing.Held = under;
            pointing.OnHeldAt = now;
            return under != null;
        }

        /// <summary>The most specific visible region under the hit (a joint surface wins over the bone around it).</summary>
        BoneRegionStructure Resolve(AnatomyHit h)
        {
            BoneRegionStructure best = null;
            foreach (var r in regions)
                if (r.IsVisible && r.Contains(h.Binding.StructureId, h.AtomicId) && (best == null || r.AtomCount < best.AtomCount))
                    best = r;
            return best;
        }

        void LateUpdate()
        {
            if (!allDirty && dirtyMeshes.Count == 0) return;
            foreach (var b in service.Bindings)
            {
                if (b == null || b.Renderer == null) continue;
                if (!allDirty && !dirtyMeshes.Contains(b.StructureId)) continue; // only meshes whose look changed
                Color bone = boneColors.TryGetValue(b, out var c) ? c : Color.white;

                // The shader has two highlight channels: "selected" (strongest tint wins) and "hover".
                selectedEntries.Clear();
                ConceptEntry hoverEntry = null;
                Color strongest = Color.clear, hoverTint = Color.clear;
                int strongestRank = 0;
                hiddenAtoms.Clear();
                bool allHidden = b.PresentIds.Count > 0;
                foreach (var r in regions)
                {
                    var entry = r.EntryOn(b.StructureId);
                    if (entry == null) continue;
                    if (!r.IsVisible && r.HidesOn(b.StructureId)) r.CollectAtoms(b.StructureId, hiddenAtoms);
                    if (r.Kind == HighlightKind.None) continue;
                    if (r.Kind == HighlightKind.Hover) { hoverEntry = entry; hoverTint = r.Tint; continue; }
                    selectedEntries.Add(entry);
                    if ((int)r.Kind > strongestRank) { strongestRank = (int)r.Kind; strongest = r.Tint; }
                }
                foreach (var id in b.PresentIds) allHidden &= hiddenAtoms.Contains(id);

                b.Renderer.GetPropertyBlock(block);
                if (strongest.a > 0f) block.SetColor(HighlightColorId, Color.Lerp(bone, strongest, strongest.a));
                if (hoverTint.a > 0f) block.SetColor(HoverColorId, new Color(hoverTint.r, hoverTint.g, hoverTint.b, 1f));
                b.Renderer.SetPropertyBlock(block);
                b.SetHiddenAtoms(hiddenAtoms);
                b.SetHighlight(selectedEntries, hoverEntry);
                if (b.Collider != null) b.Collider.enabled = !allHidden;
                if (!unmapped.Contains(b)) b.Renderer.enabled = !allHidden; // nothing left to draw: skip it completely
            }
            allDirty = false;
            dirtyMeshes.Clear();
        }

        /// <summary>
        /// What is needed to find a structure's size in any pose: the renderers of whole meshes, and a few outermost
        /// points of each painted region. Going through every point of a bone region each frame took up to 36 ms.
        /// </summary>
        internal void CollectShape(List<ConceptEntry> entries, List<Renderer> wholes, List<(Transform mesh, Vector3[] points)> regionPoints)
        {
            foreach (var e in entries)
                foreach (var p in e.Parts)
                {
                    var b = service.GetBinding(p.StructureId);
                    if (b == null) continue;
                    if (p.WholeMesh) { wholes.Add(b.Renderer); continue; }
                    var byAtom = OutlinesOf(b);
                    var outline = new Outline();
                    foreach (var id in p.AtomicIds)
                        if (byAtom.TryGetValue(id, out var points))
                            foreach (var v in points) outline.Add(v);
                    if (!outline.IsEmpty) regionPoints.Add((b.transform, outline.Points));
                }
        }

        Dictionary<int, Vector3[]> OutlinesOf(RegionMeshBinding b)
        {
            if (outlines.TryGetValue(b.StructureId, out var result)) return result;
            outlines[b.StructureId] = result = new Dictionary<int, Vector3[]>();
            var mesh = b.LookupMesh;
            if (mesh == null) return result;
            var vertices = new List<Vector3>(mesh.vertexCount);
            var regionIds = new List<Vector2>(mesh.vertexCount);
            mesh.GetVertices(vertices);
            mesh.GetUVs(RegionMeshBinding.RegionUvChannel, regionIds);
            if (regionIds.Count != vertices.Count) return result;
            var found = new Outline[RegionMeshBinding.MaxRegions];
            var seen = new int[RegionMeshBinding.MaxRegions];
            for (int i = 0; i < vertices.Count; i++)
            {
                int id = Mathf.Clamp(Mathf.RoundToInt(regionIds[i].x), 0, RegionMeshBinding.MaxRegions - 1);
                if (seen[id]++ % 4 != 0) continue; // the meshes are dense: every fourth point is plenty
                (found[id] ??= new Outline()).Add(vertices[i]);
            }
            for (int id = 0; id < found.Length; id++)
                if (found[id] != null) result[id] = found[id].Points;
            return result;
        }

        /// <summary>Keeps the point that reaches furthest in each of 26 directions.</summary>
        class Outline
        {
            static readonly Vector3[] Directions = MakeDirections();
            readonly float[] reach = new float[Directions.Length];
            public readonly Vector3[] Points = new Vector3[Directions.Length];
            public bool IsEmpty { get; private set; } = true;

            static Vector3[] MakeDirections()
            {
                var all = new List<Vector3>();
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        for (int z = -1; z <= 1; z++)
                            if (x != 0 || y != 0 || z != 0) all.Add(new Vector3(x, y, z).normalized);
                return all.ToArray();
            }

            public void Add(Vector3 v)
            {
                for (int i = 0; i < Directions.Length; i++)
                {
                    var d = Directions[i];
                    float r = v.x * d.x + v.y * d.y + v.z * d.z;
                    if (!IsEmpty && r <= reach[i]) continue;
                    reach[i] = r;
                    Points[i] = v;
                }
                IsEmpty = false;
            }
        }
    }

    /// <summary>One PelVR structure id on the bone model: a set of mesh regions (e.g. left and right ilium).</summary>
    public class BoneRegionStructure : AnatomyStructure
    {
        BoneModelAdapter adapter;
        readonly List<ConceptEntry> entries = new List<ConceptEntry>();
        // All of this structure's regions on one mesh merged into one entry (the region shader takes one entry per mesh).
        readonly Dictionary<string, ConceptEntry> perMesh = new Dictionary<string, ConceptEntry>();
        readonly Dictionary<string, HashSet<int>> atomsPerMesh = new Dictionary<string, HashSet<int>>();
        readonly HashSet<string> ownMeshes = new HashSet<string>();
        readonly List<Renderer> wholes = new List<Renderer>();
        readonly List<(Transform mesh, Vector3[] points)> regionPoints = new List<(Transform, Vector3[])>();
        bool shown = true;

        public Color Tint { get; private set; } = Color.clear;
        public HighlightKind Kind { get; private set; }
        public int AtomCount { get; private set; }
        public override bool IsVisible => shown;
        public override bool HasOwnGeometry => ownMeshes.Count > 0;
        // The adapter turns the controller ray into hovers and clicks.
        protected override bool UsesPointerEvents => false;

        internal void Setup(BoneModelAdapter owner, List<ConceptEntry> conceptEntries, System.Func<string, bool> isOwnMesh,
            System.Func<string, IEnumerable<int>> atomsOfWholeMesh)
        {
            adapter = owner;
            entries.AddRange(conceptEntries);
            foreach (var e in entries)
                foreach (var p in e.Parts)
                {
                    if (!atomsPerMesh.TryGetValue(p.StructureId, out var set)) atomsPerMesh[p.StructureId] = set = new HashSet<int>();
                    set.UnionWith(p.WholeMesh ? atomsOfWholeMesh(p.StructureId) : p.AtomicIds);
                }
            foreach (var pair in atomsPerMesh)
            {
                var atoms = new int[pair.Value.Count];
                pair.Value.CopyTo(atoms);
                var merged = new ConceptEntry { Key = Id + "@" + pair.Key, ConceptId = Id, Kind = ConceptEntryKind.Group };
                merged.Parts.Add(new ConceptPart(pair.Key, atoms, false));
                perMesh[pair.Key] = merged;
                if (isOwnMesh(pair.Key)) ownMeshes.Add(pair.Key);
                AtomCount += atoms.Length;
            }
            adapter.CollectShape(entries, wholes, regionPoints);
        }

        // No renderers or colliders of its own: the adapter owns pointing and drawing.
        protected override void Awake() { }

        public override void SetVisible(bool show)
        {
            if (shown == show) return;
            shown = show;
            adapter?.MarkDirty(perMesh.Keys);
        }

        public override void SetHighlight(HighlightKind kind, Color tint)
        {
            if (kind == Kind && tint == Tint) return;
            Kind = tint.a <= 0f ? HighlightKind.None : kind;
            Tint = tint;
            adapter?.MarkDirty(perMesh.Keys);
        }

        public override void SetTint(Color tint) => SetHighlight(tint.a > 0f ? HighlightKind.Selected : HighlightKind.None, tint);

        public override bool TryGetBounds(out Bounds bounds)
        {
            bounds = default;
            if (!shown || adapter == null) return false;
            bool any = false;
            foreach (var r in wholes)
            {
                if (r == null) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            foreach (var (mesh, points) in regionPoints)
            {
                if (mesh == null) continue;
                var toWorld = mesh.localToWorldMatrix;
                foreach (var v in points)
                {
                    var w = toWorld.MultiplyPoint3x4(v);
                    if (!any) { bounds = new Bounds(w, Vector3.zero); any = true; }
                    else bounds.Encapsulate(w);
                }
            }
            return any;
        }

        /// <summary>Whether hiding this structure hides its area of that mesh.</summary>
        internal bool HidesOn(string structureId) => ownMeshes.Contains(structureId);

        internal bool Touches(string structureId) => perMesh.ContainsKey(structureId);

        internal ConceptEntry EntryOn(string structureId) => perMesh.TryGetValue(structureId, out var e) ? e : null;

        internal bool Contains(string structureId, int atomId) =>
            atomsPerMesh.TryGetValue(structureId, out var set) && set.Contains(atomId);

        internal void CollectAtoms(string structureId, HashSet<int> into)
        {
            if (atomsPerMesh.TryGetValue(structureId, out var set)) into.UnionWith(set);
        }
    }
}
#endif
