#if PELVR_BONE_MODEL
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PelVR.Anatomy.Explorer;
using PelVR.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PelVR.Anatomy.Modular.EditorTools
{
    /// <summary>
    /// Builds the modular model from the seven layer prefabs, and test copies of the lab and explorer scenes that use it.
    /// The original scenes, prefabs and models are only read.
    /// </summary>
    public static class ModularAnatomyBuilder
    {
        const string LayerFolder = "Assets/_PelVRDistribution/Layers";
        static readonly string[] Layers = { "Bones", "Muscles", "Ligaments", "ConnectiveTissue", "ConnectiveTissue_PV", "Joints", "Joints_PV" };
        const string LocalResources = "Assets/PelVR/Sandbox/Burcu/LocalLicensePending/Resources/";
        public const string PrefabPath = LocalResources + AnatomyModelSource.ModularModelPath + ".prefab";
        const string TestFolder = "Assets/PelVR/Sandbox/Burcu/ModularTest";
        const string LabScene = "Assets/PelVR/Scenes/AnatomyLab.unity";
        const string ExplorerScene = "Assets/_PelVRDistribution/Explorer/PelVR_AnatomyExplorer_V3_4_Sample.unity";
        public const string LabTestScene = TestFolder + "/AnatomyLab_Modular.unity";
        public const string ExplorerTestScene = TestFolder + "/AnatomyExplorer_Modular.unity";

        [MenuItem("PelVR/Modular Anatomy/1 - Build Modular Model", priority = 80)]
        public static void BuildModel()
        {
            var full = Resources.Load<GameObject>(FullModelLoader.ResourcePath);
            if (full == null)
            {
                Debug.LogError("PelVR: build the full model first (PelVR > Anatomy > Build Full Model).");
                return;
            }
            var fullService = full.GetComponentInChildren<AnatomySelectionService>(true);
            var known = fullService.Bindings.ToDictionary(b => b.StructureId);
            var found = new Dictionary<string, RegionMeshBinding>();

            var root = new GameObject("PelVR_ModularModel");
            try
            {
                foreach (var layer in Layers)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{LayerFolder}/PelVR_Layer_{layer}.prefab");
                    if (prefab == null) throw new FileNotFoundException("Layer package not imported: " + layer);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                    foreach (var col in instance.GetComponentsInChildren<MeshCollider>(true))
                    {
                        if (!known.TryGetValue(col.name, out var reference)) throw new InvalidDataException("Not in the anatomy database: " + col.name);
                        var binding = col.gameObject.AddComponent<RegionMeshBinding>();
                        binding.EditorSetup(col.name, col, col.GetComponent<MeshRenderer>(), reference.GhostMaterial);
                        found.Add(col.name, binding);
                    }
                }
                if (found.Count != known.Count) throw new InvalidDataException($"{found.Count} parts instead of {known.Count}.");
                root.AddComponent<AnatomySelectionService>()
                    .EditorSetup(fullService.Database, fullService.Bindings.Select(b => found[b.StructureId]).ToArray());
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                Debug.Log(saved ? $"PelVR: modular model with {found.Count} parts built at {PrefabPath}." : "PelVR: the modular model could not be saved.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [MenuItem("PelVR/Modular Anatomy/2 - Build Test Scenes", priority = 81)]
        static void BuildScenesFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildTestScenes();
        }

        public static void BuildTestScenes()
        {
            Directory.CreateDirectory(TestFolder);
            AssetDatabase.Refresh();
            BuildLab();
            BuildExplorer();
            AssetDatabase.SaveAssets();
        }

        static Scene OpenCopy(string source, string target)
        {
            AssetDatabase.DeleteAsset(target);
            if (!AssetDatabase.CopyAsset(source, target)) throw new IOException("Could not copy " + source);
            return EditorSceneManager.OpenScene(target, OpenSceneMode.Single);
        }

        static void BuildLab()
        {
            var scene = OpenCopy(LabScene, LabTestScene);
            var model = Object.FindAnyObjectByType<BoneModelAdapter>().gameObject;
            model.AddComponent<AnatomyModelSource>();
            var controller = model.AddComponent<ModularAnatomyController>();

            AddButtons(controller);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>The lab panel's buttons for taking the model apart: copies of its own reset button, below it.</summary>
        public static void AddButtons(ModularAnatomyController controller)
        {
            var reset = Object.FindObjectsByType<ModelControlButton>().First(b => b.name == "ResetView");
            var panel = reset.transform.parent.gameObject;
            var toggle = CopyButton(reset, "ModularToggle");
            var part = CopyButton(reset, "ModularReturnPart");
            var all = CopyButton(reset, "ModularReturnAll");
            panel.AddComponent<ModularControlButtons>().Configure(controller, toggle, part, all);
        }

        static Button CopyButton(ModelControlButton source, string name)
        {
            var copy = Object.Instantiate(source.gameObject, source.transform.parent);
            copy.name = name;
            Object.DestroyImmediate(copy.GetComponent<ModelControlButton>());
            foreach (var label in copy.GetComponentsInChildren<LocalizedLabel>(true)) Object.DestroyImmediate(label);
            return copy.GetComponent<Button>();
        }

        static void BuildExplorer()
        {
            var scene = OpenCopy(ExplorerScene, ExplorerTestScene);
            var explorer = Object.FindAnyObjectByType<ExplorerV34Controller>().Explorer;
            var controller = explorer.gameObject.AddComponent<ModularAnatomyController>();
            controller.Configure(explorer.Selection);
            explorer.gameObject.AddComponent<PelvimetryAlignmentGuard>()
                .Configure(controller, explorer.Measurements, explorer.GetComponent<PelvimetryTool>());
            EditorSceneManager.SaveScene(scene);
        }

        // "Play Always Starts In Lobby" is an editor preference shared by every project on the computer, so it is left alone.
        [MenuItem("PelVR/Modular Anatomy/3 - Play Modular Lab", priority = 82)]
        static void PlayLab()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(LabTestScene);
            var usual = EditorSceneManager.playModeStartScene;
            EditorSceneManager.playModeStartScene = null;
            EditorApplication.EnterPlaymode();
            void Restore(PlayModeStateChange change)
            {
                if (change != PlayModeStateChange.EnteredEditMode) return;
                EditorApplication.playModeStateChanged -= Restore;
                EditorSceneManager.playModeStartScene = usual;
            }
            EditorApplication.playModeStateChanged += Restore;
        }
    }
}
#endif
