using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Sits on each physical bone mesh. Owns:
    ///  - the triangle -> atomic region lookup, built once from the collider mesh's own triangles + uv3 (TEXCOORD2),
    ///  - the per-renderer highlight state sent to the PelVR/Anatomy/RegionHighlight shader via a MaterialPropertyBlock.
    /// Atomic ids are mesh-local; the pair (StructureId, atomicId) is the global key.
    /// </summary>
    [DisallowMultipleComponent]
    public class RegionMeshBinding : MonoBehaviour
    {
        public const int MaxRegions = 64;          // must match the shader arrays
        public const int RegionUvChannel = 2;      // Blender UV layer "RegionID" -> Mesh.uv3

        [SerializeField] private string structureId;
        [SerializeField] private MeshCollider meshCollider;
        [SerializeField] private MeshRenderer meshRenderer;
        [SerializeField] private Material ghostMaterial;   // optional per-layer ghost material (null = controller default)

        private static readonly int SelArrayId = Shader.PropertyToID("_PelvrSel");
        private static readonly int HovArrayId = Shader.PropertyToID("_PelvrHov");
        private static readonly int HideArrayId = Shader.PropertyToID("_PelvrHide");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        private byte[] triangleRegion;
        private readonly float[] sel = new float[MaxRegions];
        private readonly float[] hov = new float[MaxRegions];
        private readonly float[] hide = new float[MaxRegions];   // 1 = atomic region not drawn (V3.4 region hiding)
        private float alphaOverride = -1f;                        // < 0 = material value
        private bool alphaWritten;
        private MaterialPropertyBlock block;
        private readonly HashSet<int> presentIds = new HashSet<int>();
        private readonly Dictionary<string, Vector3[]> regionVertexCache = new Dictionary<string, Vector3[]>();

        public string StructureId => structureId;
        public MeshCollider Collider => meshCollider;
        public MeshRenderer Renderer => meshRenderer;
        public Material GhostMaterial => ghostMaterial;
        /// <summary>Material assigned at setup; restored when ghost mode ends.</summary>
        public Material DefaultMaterial { get; private set; }
        public int TriangleCount => triangleRegion != null ? triangleRegion.Length : 0;
        public int InconsistentTriangles { get; private set; }
        public int NonIntegerValues { get; private set; }
        public IReadOnlyCollection<int> PresentIds => presentIds;
        public bool LookupReady => triangleRegion != null;

        /// <summary>Selected / hovered state for tests (1 = highlighted).</summary>
        public float SelectedValue(int atomId) => atomId >= 0 && atomId < MaxRegions ? sel[atomId] : 0f;

        public Mesh LookupMesh => meshCollider != null && meshCollider.sharedMesh != null
            ? meshCollider.sharedMesh
            : (TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null);

        private void Awake() => EnsureLookup();

        /// <summary>Builds the triangle lookup once (no per-click allocation).</summary>
        public void EnsureLookup()
        {
            if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
            if (DefaultMaterial == null && meshRenderer != null) DefaultMaterial = meshRenderer.sharedMaterial;
            if (triangleRegion != null) return;
            var mesh = LookupMesh;
            if (mesh == null) { Debug.LogError("[PelVR Explorer] no mesh on " + name); return; }
            if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();

            var uvs = new List<Vector2>(mesh.vertexCount);
            mesh.GetUVs(RegionUvChannel, uvs);
            var tris = mesh.triangles;   // collider mesh's own triangle order
            triangleRegion = new byte[tris.Length / 3];
            presentIds.Clear();
            InconsistentTriangles = 0;
            NonIntegerValues = 0;
            if (uvs.Count != mesh.vertexCount)
            {
                Debug.LogError($"[PelVR Explorer] {name}: uv3 count {uvs.Count} != vertex count {mesh.vertexCount}");
                return;
            }
            for (int v = 0; v < uvs.Count; v++)
                if (Mathf.Abs(uvs[v].x - Mathf.Round(uvs[v].x)) > 1e-3f) NonIntegerValues++;
            for (int t = 0; t < triangleRegion.Length; t++)
            {
                int a = Mathf.RoundToInt(uvs[tris[3 * t]].x);
                int b = Mathf.RoundToInt(uvs[tris[3 * t + 1]].x);
                int c = Mathf.RoundToInt(uvs[tris[3 * t + 2]].x);
                if (a != b || a != c) InconsistentTriangles++;
                a = Mathf.Clamp(a, 0, MaxRegions - 1);
                triangleRegion[t] = (byte)a;
                presentIds.Add(a);
            }
        }

        public int GetAtomIdForTriangle(int triangleIndex)
        {
            EnsureLookup();
            if (triangleRegion == null || triangleIndex < 0 || triangleIndex >= triangleRegion.Length) return -1;
            return triangleRegion[triangleIndex];
        }

        /// <summary>Writes the highlight masks. Called only when selection/hover changes.</summary>
        public void SetHighlight(ConceptEntry selected, ConceptEntry hovered)
        {
            Fill(sel, selected);
            Fill(hov, hovered);
            Push();
        }

        /// <summary>Union highlight for several selected entries (multi-selection). Atoms shared by overlapping concepts stay lit while any owner is selected.</summary>
        public void SetHighlight(IReadOnlyList<ConceptEntry> selected, ConceptEntry hovered)
        {
            System.Array.Clear(sel, 0, sel.Length);
            if (selected != null)
                foreach (var e in selected)
                {
                    if (e == null) continue;
                    foreach (var p in e.Parts)
                    {
                        if (p.StructureId != structureId) continue;
                        foreach (var id in p.AtomicIds) if (id >= 0 && id < MaxRegions) sel[id] = 1f;
                    }
                }
            Fill(hov, hovered);
            Push();
        }

        /// <summary>Atomic regions not drawn (shader discard). Picking must skip them (see IsAtomHidden).</summary>
        public void SetHiddenAtoms(ICollection<int> atomIds)
        {
            System.Array.Clear(hide, 0, hide.Length);
            if (atomIds != null) foreach (var id in atomIds) if (id >= 0 && id < MaxRegions) hide[id] = 1f;
            Push();
        }

        public bool IsAtomHidden(int atomId) => atomId >= 0 && atomId < MaxRegions && hide[atomId] > 0f;
        public bool HasHiddenAtoms => Contains(hide);

        /// <summary>Per-renderer opacity on the current (transparent) material; a negative value restores the material's own alpha.</summary>
        public void SetAlphaOverride(float alpha)
        {
            if (Mathf.Approximately(alpha, alphaOverride)) return;
            alphaOverride = alpha;
            Push();
        }

        public float AlphaOverride => alphaOverride;

        /// <summary>One MaterialPropertyBlock per renderer (no material instances).</summary>
        private void Push()
        {
            if (block == null) block = new MaterialPropertyBlock();
            if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
            if (alphaOverride < 0f && alphaWritten) { block.Clear(); alphaWritten = false; }   // only way to drop a single property
            else meshRenderer.GetPropertyBlock(block);                                       // keep other users' properties
            block.SetFloatArray(SelArrayId, sel);
            block.SetFloatArray(HovArrayId, hov);
            block.SetFloatArray(HideArrayId, hide);
            if (alphaOverride >= 0f) { block.SetFloat(AlphaId, alphaOverride); alphaWritten = true; }
            meshRenderer.SetPropertyBlock(block);
        }

        public bool IsHighlighted => Contains(sel);

        private static bool Contains(float[] arr) { foreach (var f in arr) if (f > 0f) return true; return false; }

        private void Fill(float[] arr, ConceptEntry entry)
        {
            System.Array.Clear(arr, 0, arr.Length);
            if (entry == null) return;
            foreach (var p in entry.Parts)
            {
                if (p.StructureId != structureId) continue;
                foreach (var id in p.AtomicIds)
                    if (id >= 0 && id < MaxRegions) arr[id] = 1f;
            }
        }

        /// <summary>Local-space vertices of the given atomic regions (cached; used for surface measurements and focus).</summary>
        public Vector3[] GetRegionVertices(int[] atomIds)
        {
            EnsureLookup();
            var key = string.Join(",", atomIds);
            if (regionVertexCache.TryGetValue(key, out var cached)) return cached;
            var mesh = LookupMesh;
            var verts = mesh.vertices;
            var tris = mesh.triangles;
            var used = new HashSet<int>();
            for (int t = 0; t < triangleRegion.Length; t++)
                if (System.Array.IndexOf(atomIds, triangleRegion[t]) >= 0)
                { used.Add(tris[3 * t]); used.Add(tris[3 * t + 1]); used.Add(tris[3 * t + 2]); }
            var result = new Vector3[used.Count];
            int i = 0;
            foreach (var v in used) result[i++] = verts[v];
            regionVertexCache[key] = result;
            return result;
        }

#if UNITY_EDITOR
        public void EditorSetup(string id, MeshCollider col, MeshRenderer rend, Material ghost = null)
        {
            structureId = id; meshCollider = col; meshRenderer = rend; ghostMaterial = ghost;
        }
#endif
    }
}
