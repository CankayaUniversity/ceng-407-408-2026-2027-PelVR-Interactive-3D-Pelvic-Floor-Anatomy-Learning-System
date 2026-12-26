#if PELVR_BONE_MODEL
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PelVR.Anatomy.Explorer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PelVR.Anatomy.Atlas.EditorTools
{
    /// <summary>
    /// The rooms' full model has no landmarks (they were removed when it was built), so pelvimetry couldn't work on it. This makes
    /// a local-only copy with the original landmark objects of the V3.4 explorer. Nothing is estimated: a landmark is copied only
    /// if its bone sits in both models at the same place and with the same mesh.
    /// </summary>
    public static class AtlasModelBuilder
    {
        const string LocalResources = "Assets/PelVR/Sandbox/Burcu/LocalLicensePending/Resources/";
        const string SampleScene = "Assets/_PelVRDistribution/Explorer/PelVR_AnatomyExplorer_V3_4_Sample.unity";
        public const string ResourcePath = "PelVR_LocalOnly/PelVR_AtlasModel";
        const float Tolerance = 1e-4f; // 0.1 mm

        [MenuItem("PelVR/Atlas/1 - Build Atlas Model (team only)", priority = 90)]
        public static bool Build()
        {
            var full = Resources.Load<GameObject>(FullModelLoader.ResourcePath);
            if (full == null || !File.Exists(SampleScene))
            {
                Debug.LogWarning("PelVR atlas: the full model or the V3.4 sample scene is not on this computer; the rooms' own model is used, without pelvimetry.");
                return false;
            }
            var scene = EditorSceneManager.OpenScene(SampleScene, OpenSceneMode.Additive);
            var copy = Object.Instantiate(full);
            copy.name = "PelVR_AtlasModel";
            try
            {
                var roots = scene.GetRootGameObjects();
                var measured = roots.Select(r => r.GetComponentInChildren<AnatomyMeasurementSystem>(true)).First(m => m != null).AnatomyRoot;
                var original = Bindings(measured.gameObject);
                var target = Bindings(copy);
                string anchor = original.Keys.First(target.ContainsKey);

                // The object that holds the anatomy in the copy, found through a bone and not through its name.
                var space = target[anchor].transform;
                for (var t = original[anchor].transform; t != measured; t = t.parent) space = space.parent;
                if (!space.TryGetComponent<AnatomyReferenceSpace>(out _)) space.gameObject.AddComponent<AnatomyReferenceSpace>();
                if (!Mathf.Approximately(measured.lossyScale.x, 1f)) Debug.LogWarning($"PelVR atlas: the reference space is scaled by {measured.lossyScale.x}.");

                int copied = 0;
                var refused = new List<string>();
                foreach (var marker in measured.GetComponentsInChildren<LandmarkMarker>(true))
                {
                    var bone = marker.GetComponentInParent<RegionMeshBinding>(true);
                    var parent = Counterpart(marker.transform.parent, measured, space);
                    bool same = parent != null && Same(measured, marker.transform.parent, space, parent);
                    if (bone != null)
                        same &= target.TryGetValue(bone.StructureId, out var twin) && twin.LookupMesh == bone.LookupMesh && Same(measured, bone.transform, space, twin.transform);
                    if (!same) { refused.Add(marker.LandmarkId); continue; }
                    var clone = Object.Instantiate(marker.gameObject, parent, false);
                    clone.name = marker.name;
                    foreach (var extra in clone.GetComponentsInChildren<FbxUserProperties>(true)) Object.DestroyImmediate(extra);
                    copied++;
                }
                PrefabUtility.SaveAsPrefabAsset(copy, LocalResources + ResourcePath + ".prefab", out bool saved);
                Debug.Log($"PelVR atlas model: {target.Count} parts, {copied} landmarks copied" + (refused.Count > 0 ? ", refused: " + string.Join(", ", refused) : "") + (saved ? "." : ", NOT SAVED."));
                return saved;
            }
            finally
            {
                Object.DestroyImmediate(copy);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static Dictionary<string, RegionMeshBinding> Bindings(GameObject root) =>
            root.GetComponentsInChildren<RegionMeshBinding>(true).ToDictionary(b => b.StructureId);

        /// <summary>The same object in the other model: both come from the same hierarchy.</summary>
        static Transform Counterpart(Transform t, Transform from, Transform to)
        {
            if (t == from) return to;
            var parent = t.parent == null ? null : Counterpart(t.parent, from, to);
            if (parent == null) return null;
            foreach (Transform child in parent) if (child.name == t.name) return child;
            return null;
        }

        static bool Same(Transform spaceA, Transform a, Transform spaceB, Transform b)
        {
            var x = spaceA.worldToLocalMatrix * a.localToWorldMatrix;
            var y = spaceB.worldToLocalMatrix * b.localToWorldMatrix;
            for (int i = 0; i < 16; i++) if (Mathf.Abs(x[i] - y[i]) > Tolerance) return false;
            return true;
        }
    }
}
#endif
