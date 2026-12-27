using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using UnityEngine;
using UnityEngine.Rendering;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>
    /// A thin dark contour around the selection, in addition to the yellow highlight. One extra draw per selected mesh, on objects of its
    /// own: the model's renderers and materials stay as they are. Left out when more is selected than a headset should draw twice.
    /// </summary>
    [DisallowMultipleComponent]
    public class AtlasSelectionOutline : MonoBehaviour
    {
        class Copy
        {
            public MeshFilter filter;
            public MeshRenderer renderer;
            public RegionMeshBinding of;
        }

        [SerializeField] Material material;
        [Tooltip("No contour above this many triangles in the selected meshes together: on a PC (Quest Link) and in the headset itself. The hip bones have 144,000 each.")]
        [SerializeField] int triangleLimit = 300000;
        [SerializeField] int mobileTriangleLimit = 60000;

        static readonly int SelId = Shader.PropertyToID("_PelvrSel"), HideId = Shader.PropertyToID("_PelvrHide");
        readonly List<Copy> copies = new List<Copy>();
        readonly float[] selected = new float[RegionMeshBinding.MaxRegions], hidden = new float[RegionMeshBinding.MaxRegions];
        ExplorerV34Controller explorer;
        MaterialPropertyBlock block;
        bool dirty;
        int used;

        /// <summary>Meshes with a contour now, and their triangles.</summary>
        public int Count => used;
        public int Triangles { get; private set; }

        public void Configure(Material outline) => material = outline;

        public void Begin(ExplorerV34Controller controller)
        {
            explorer = controller;
            explorer.SelectionChanged += MarkDirty;
            explorer.ViewChanged += MarkDirty;
            enabled = dirty = true;
        }

        public void End()
        {
            if (explorer != null)
            {
                explorer.SelectionChanged -= MarkDirty;
                explorer.ViewChanged -= MarkDirty;
            }
            explorer = null;
            enabled = false;
            foreach (var copy in copies) copy.renderer.gameObject.SetActive(false);
            used = 0;
        }

        void MarkDirty() => dirty = true;

        void LateUpdate()
        {
            if (explorer == null) return;
            if (dirty) Collect();
            for (int i = 0; i < used; i++)
            {
                var copy = copies[i];
                var from = copy.of.transform;
                var to = copy.renderer.transform;
                to.SetPositionAndRotation(from.position, from.rotation);
                to.localScale = from.lossyScale; // the parent is not scaled
                if (copy.renderer.enabled != copy.of.Renderer.enabled) copy.renderer.enabled = copy.of.Renderer.enabled;
            }
        }

        void Collect()
        {
            dirty = false;
            used = 0;
            Triangles = 0;
            foreach (var b in explorer.Selection.Bindings) if (b != null && b.IsHighlighted) Triangles += b.TriangleCount;
            if (Triangles <= (Application.isMobilePlatform ? mobileTriangleLimit : triangleLimit))
                foreach (var b in explorer.Selection.Bindings)
                {
                    if (b == null || !b.IsHighlighted) continue;
                    if (used == copies.Count) copies.Add(Create());
                    var copy = copies[used++];
                    copy.of = b;
                    copy.filter.sharedMesh = b.GetComponent<MeshFilter>().sharedMesh;
                    for (int id = 0; id < selected.Length; id++)
                    {
                        selected[id] = b.SelectedValue(id);
                        hidden[id] = b.IsAtomHidden(id) ? 1f : 0f;
                    }
                    block ??= new MaterialPropertyBlock();
                    block.SetFloatArray(SelId, selected);
                    block.SetFloatArray(HideId, hidden);
                    copy.renderer.SetPropertyBlock(block);
                    copy.renderer.gameObject.SetActive(true);
                }
            for (int i = used; i < copies.Count; i++) copies[i].renderer.gameObject.SetActive(false);
        }

        Copy Create()
        {
            var go = new GameObject("Contour");
            go.transform.SetParent(transform, false);
            var copy = new Copy { filter = go.AddComponent<MeshFilter>(), renderer = go.AddComponent<MeshRenderer>() };
            copy.renderer.sharedMaterial = material;
            copy.renderer.shadowCastingMode = ShadowCastingMode.Off;
            copy.renderer.receiveShadows = false;
            copy.renderer.lightProbeUsage = LightProbeUsage.Off;
            copy.renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return copy;
        }
    }
}
