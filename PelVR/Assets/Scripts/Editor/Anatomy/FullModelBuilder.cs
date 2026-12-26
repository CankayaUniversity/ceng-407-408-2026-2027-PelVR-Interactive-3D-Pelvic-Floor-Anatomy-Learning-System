#if PELVR_BONE_MODEL
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PelVR.Anatomy;
using PelVR.Anatomy.Explorer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PelVR.UI.Editor
{
    /// <summary>
    /// Builds the full anatomy model prefab from the sample scene in Burcu's explorer package (the package has no
    /// ready prefab). The result goes into the Git-ignored, team-only folder: never move it out of there.
    /// </summary>
    public static class FullModelBuilder
    {
        const string SampleScene = "Assets/_PelVRDistribution/Explorer/PelVR_AnatomyExplorer_V3_4_Sample.unity";
        const string BoneRig = "Assets/_PelVRDistribution/BonesOnly/PelVR_BoneExplorer_V3_4_Rig.prefab";
        const string LocalOnlyFolder = "Assets/PelVR/Sandbox/Burcu/LocalLicensePending/Resources/";
        public const string PrefabPath = LocalOnlyFolder + FullModelLoader.ResourcePath + ".prefab";

        [MenuItem("PelVR/Anatomy/Build Full Model (team only)", priority = 62)]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SampleScene) == null)
            {
                Debug.LogWarning("PelVR: Burcu's explorer package is not imported, so the rooms use the bones-only model.");
                return;
            }
            var scene = EditorSceneManager.OpenScene(SampleScene, OpenSceneMode.Additive);
            GameObject root = null;
            try
            {
                var service = scene.GetRootGameObjects()
                    .Select(go => go.GetComponentInChildren<AnatomySelectionService>(true)).First(s => s != null);
                var display = scene.GetRootGameObjects().First(go => go.name == "AnatomyDisplayRoot");

                // The sample scene is never saved, so its objects can be regrouped freely.
                root = new GameObject("PelVR_FullModel");
                SceneManager.MoveGameObjectToScene(root, scene);
                service.transform.SetParent(root.transform, true);
                display.transform.SetParent(root.transform, true);

                // Only the selection data is needed: the rooms have their own camera, input and panels.
                RemoveAllBut(service);
                foreach (var part in root.GetComponentsInChildren<FbxUserProperties>(true)) Object.DestroyImmediate(part);
                foreach (var marker in root.GetComponentsInChildren<LandmarkMarker>(true))
                    if (marker != null) Object.DestroyImmediate(marker.gameObject);

                AlignWithBones(display.transform, root.transform);

                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                AssetDatabase.Refresh();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                Debug.Log(saved
                    ? $"PelVR: full model with {service.Bindings.Count} parts built at {PrefabPath} (team only, ignored by Git)."
                    : "PelVR: the full model prefab could not be saved.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void RemoveAllBut(AnatomySelectionService service)
        {
            // Some of these scripts require each other, so repeat until only the selection service is left.
            for (int pass = 0; pass < 10; pass++)
            {
                var rest = service.GetComponents<MonoBehaviour>().Where(b => b != null && b != service).ToList();
                if (rest.Count == 0) return;
                foreach (var b in rest)
                    if (!rest.Any(o => o != b && Requires(o, b))) Object.DestroyImmediate(b);
            }
        }

        static bool Requires(Component owner, Component other) =>
            owner.GetType().GetCustomAttributes(typeof(RequireComponent), true).Cast<RequireComponent>()
                .SelectMany(r => new[] { r.m_Type0, r.m_Type1, r.m_Type2 })
                .Any(t => t != null && t.IsInstanceOfType(other));

        /// <summary>Moves the full model so its bones lie exactly where the bones-only model has them.</summary>
        static void AlignWithBones(Transform content, Transform root)
        {
            var rig = AssetDatabase.LoadAssetAtPath<GameObject>(BoneRig);
            if (rig == null) return;
            var oldBones = Bones(rig);
            foreach (var pair in Bones(root.gameObject))
            {
                if (!oldBones.TryGetValue(pair.Key, out var old)) continue;
                var target = root.localToWorldMatrix * (rig.transform.worldToLocalMatrix * old.localToWorldMatrix);
                var move = target * pair.Value.worldToLocalMatrix * content.localToWorldMatrix;
                content.SetPositionAndRotation(move.GetColumn(3), move.rotation);
                content.localScale = move.lossyScale;
                return;
            }
        }

        static Dictionary<string, Transform> Bones(GameObject model)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (var b in model.GetComponentsInChildren<RegionMeshBinding>(true)) bones[b.StructureId] = b.transform;
            return bones;
        }
    }
}
#endif
