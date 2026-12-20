using System.Collections.Generic;
using System.IO;
using System.Text;
using PelVR.Anatomy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PelVR.Anatomy.Explorer.EditorTools
{
    /// <summary>
    /// Menu: PelVR > Bones + Muscles (local) > ...
    /// Builds the local, licence-pending Bone &amp; Muscle Explorer from the committed bone prefab and the local muscle FBX.
    /// Everything it writes that depends on the muscle geometry stays in LocalLicensePending (excluded from Git locally).
    /// </summary>
    public static class BoneMuscleExplorerSetup
    {
        public const string PrefabPath = MusclesV1DataImporter.LocalFolder + "/PelVR_Muscles.prefab";
        public const string ScenePath = MusclesV1DataImporter.LocalFolder + "/BoneMuscleAnatomyExplorer.unity";
        public const string CombinedPrefabPath = MusclesV1DataImporter.LocalFolder + "/PelVR_BoneMuscle.prefab";
        public const string MuscleMatPath = BoneExplorerSetup.MaterialsFolder + "/M_PelVR_MuscleRegion.mat";
        public const string MuscleGhostMatPath = BoneExplorerSetup.MaterialsFolder + "/M_PelVR_MuscleRegion_Ghost.mat";
        private static readonly Color MuscleColor = new Color(0.74f, 0.37f, 0.34f, 1f);

        [MenuItem("PelVR/Bones + Muscles (local)/1 - Import Combined Data")]
        public static void ImportMenu()
        {
            if (!LocalAssetGuard.Ensure("Bone & Muscle explorer", LocalAssetGuard.Muscles)) return;
            var log = new StringBuilder();
            MusclesV1DataImporter.ImportCombined(log);
            Debug.Log("[PelVR Muscles] combined data import\n" + log);
        }

        [MenuItem("PelVR/Bones + Muscles (local)/2 - Create Bone & Muscle Explorer")]
        public static void CreateMenu()
        {
            if (!LocalAssetGuard.Ensure("Bone & Muscle explorer", LocalAssetGuard.Muscles)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var log = new StringBuilder();
            Create(log);
            Debug.Log("[PelVR Muscles] " + log);
        }

        public static void Create(StringBuilder log)
        {
            var importer = AssetImporter.GetAtPath(MusclesV1FbxPostprocessor.FbxPath) as ModelImporter;
            if (importer == null) { log.AppendLine("FAIL  muscle FBX missing: " + MusclesV1FbxPostprocessor.FbxPath); return; }
            if (!BonesV1FbxPostprocessor.IsConfigured(importer)) { BonesV1FbxPostprocessor.Configure(importer); importer.SaveAndReimport(); }
            var db = MusclesV1DataImporter.ImportCombined(log);
            var mats = BoneExplorerSetup.GetOrCreateMaterials();
            var shader = Shader.Find(BoneExplorerSetup.ShaderName);
            var muscle = GetOrCreate(MuscleMatPath, shader);
            muscle.SetColor("_BaseColor", MuscleColor);
            muscle.renderQueue = (int)RenderQueue.Geometry;
            var ghost = GetOrCreate(MuscleGhostMatPath, shader);
            ghost.SetColor("_BaseColor", MuscleColor);
            ghost.SetFloat("_Alpha", 0.18f);
            ghost.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            ghost.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            ghost.SetFloat("_ZWrite", 0f);
            ghost.SetOverrideTag("RenderType", "Transparent");
            ghost.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(muscle); EditorUtility.SetDirty(ghost);

            var musclePrefab = BuildMusclePrefab(db, muscle, ghost, log);
            var bonePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoneExplorerSetup.PrefabPath);
            var combined = BuildCombinedPrefab(bonePrefab, musclePrefab, log);
            BuildScene(db, mats, combined);
            AssetDatabase.SaveAssets();
            log.AppendLine("INFO  scene ready: " + ScenePath);
        }

        internal static Material GetOrCreate(string path, Shader shader)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static GameObject BuildMusclePrefab(AnatomyConceptDatabase db, Material mat, Material ghost, StringBuilder log)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(MusclesV1FbxPostprocessor.FbxPath);
            bool exists = File.Exists(PrefabPath);
            var root = exists ? PrefabUtility.LoadPrefabContents(PrefabPath) : (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            int n = 0;
            try
            {
                foreach (var m in db.meshes)
                {
                    if (m.layer != "Muscles") continue;
                    var t = BoneExplorerSetup.FindDeep(root.transform, m.meshObject);
                    if (t == null || !t.TryGetComponent<MeshFilter>(out var filter) || !t.TryGetComponent<MeshRenderer>(out var rend))
                    { log.AppendLine("FAIL  muscle mesh missing in FBX: " + m.meshObject); continue; }
                    rend.sharedMaterial = mat;
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    var col = ExplorerUtil.GetOrAdd<MeshCollider>(t.gameObject);
                    col.sharedMesh = filter.sharedMesh; col.convex = false;
                    ExplorerUtil.GetOrAdd<RegionMeshBinding>(t.gameObject).EditorSetup(m.structureId, col, rend, ghost);
                    var st = ExplorerUtil.GetOrAdd<PelvicAnatomyStructure>(t.gameObject);
                    st.EditorSetMetadata(m.structureId, m.wholeName.en, m.wholeName.tr, m.wholeName.pt, m.wholeName.la, AnatomyLayer.Muscles);
                    n++;
                }
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root);
            }
            log.AppendLine((n == 17 ? "OK    " : "FAIL  ") + "muscle prefab configured: " + n + " meshes");
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }

        /// <summary>PelVR_BoneMuscle.prefab = nested instances of the committed bone prefab and the local muscle prefab.</summary>
        private static GameObject BuildCombinedPrefab(GameObject bonePrefab, GameObject musclePrefab, StringBuilder log)
        {
            bool exists = File.Exists(CombinedPrefabPath);
            var root = exists ? PrefabUtility.LoadPrefabContents(CombinedPrefabPath) : new GameObject("PelVR_BoneMuscle");
            try
            {
                Nested(root.transform, bonePrefab, "PelVR_Bones");
                Nested(root.transform, musclePrefab, "PelVR_Muscles");
                PrefabUtility.SaveAsPrefabAsset(root, CombinedPrefabPath);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root);
            }
            log.AppendLine("OK    combined prefab: " + CombinedPrefabPath);
            return AssetDatabase.LoadAssetAtPath<GameObject>(CombinedPrefabPath);
        }

        internal static void Nested(Transform parent, GameObject prefab, string name)
        {
            var t = parent.Find(name);
            if (t != null && PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) != prefab) { Object.DestroyImmediate(t.gameObject); t = null; }
            if (t == null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.name = name;
                inst.transform.SetParent(parent, false);
                t = inst.transform;
            }
            t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
        }

        private static Transform Instance(Scene scene, Transform parent, GameObject prefab, string name)
        {
            var t = parent.Find(name);
            if (t != null && PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) == null) { Object.DestroyImmediate(t.gameObject); t = null; }
            if (t == null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                inst.name = name;
                inst.transform.SetParent(parent, false);
                t = inst.transform;
            }
            t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
            return t;
        }

        internal static void BuildScene(AnatomyConceptDatabase db, BoneExplorerSetup.Mats mats, GameObject combinedPrefab,
            string scenePath = ScenePath, string modelName = "PelVR_BoneMuscle", string appName = "BoneMuscleAnatomyExplorer")
        {
            Scene scene;
            if (File.Exists(scenePath)) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            else { scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); EditorSceneManager.SaveScene(scene, scenePath); }
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.64f, 0.68f);

            var camGo = BoneExplorerSetup.FindOrCreate(scene, "Main Camera");
            camGo.tag = "MainCamera";
            var cam = ExplorerUtil.GetOrAdd<Camera>(camGo);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0xE4, 0xE9, 0xEF, 255);
            cam.fieldOfView = 35f; cam.nearClipPlane = 0.01f;
            var lightGo = BoneExplorerSetup.FindOrCreate(scene, "Key Light");
            var light = ExplorerUtil.GetOrAdd<Light>(lightGo);
            light.type = LightType.Directional; light.intensity = 1.1f; light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(40f, -35f, 0f);

            var display = BoneExplorerSetup.FindOrCreate(scene, "AnatomyDisplayRoot");
            display.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            display.transform.localScale = Vector3.one;
            foreach (Transform old in display.transform)
                if (old.name == "PelVR_Bones" || old.name == "PelVR_Muscles") { Object.DestroyImmediate(old.gameObject); break; }
            var model = Instance(scene, display.transform, combinedPrefab, modelName);
            var bones = model.Find("PelVR_Bones");
            var bindings = display.GetComponentsInChildren<RegionMeshBinding>(true);

            var app = BoneExplorerSetup.FindOrCreate(scene, appName);
            var selection = ExplorerUtil.GetOrAdd<AnatomySelectionService>(app);
            var visibility = ExplorerUtil.GetOrAdd<AnatomyVisibilityController>(app);
            var measures = ExplorerUtil.GetOrAdd<AnatomyMeasurementSystem>(app);
            var orbit = ExplorerUtil.GetOrAdd<AnatomyOrbitCamera>(app);
            var explorer = ExplorerUtil.GetOrAdd<BoneAnatomyExplorer>(app);
            var input = ExplorerUtil.GetOrAdd<DesktopAnatomyInput>(app);
            var ui = ExplorerUtil.GetOrAdd<BoneExplorerUI>(app);
            ExplorerUtil.GetOrAdd<ExplorerRuntimeSelfTest>(app);
            selection.EditorSetup(db, bindings);
            visibility.EditorSetup(selection, mats.region, mats.ghost);
            measures.EditorSetup(selection, bones, mats.line);
            var renderers = new List<Renderer>();
            foreach (var b in bindings) renderers.Add(b.GetComponent<MeshRenderer>());
            orbit.EditorSetup(cam, display.transform, renderers.ToArray());
            explorer.EditorSetup(selection, visibility, measures, orbit);
            input.EditorSetup(selection, orbit, explorer);
            var so = new SerializedObject(ui);
            so.FindProperty("explorer").objectReferenceValue = explorer;
            so.ApplyModifiedPropertiesWithoutUndo();
            foreach (var c in new Component[] { selection, visibility, measures, orbit, explorer, input, ui }) EditorUtility.SetDirty(c);

            var es = BoneExplorerSetup.FindOrCreate(scene, "EventSystem");
            ExplorerUtil.GetOrAdd<EventSystem>(es);
#if ENABLE_INPUT_SYSTEM
            ExplorerUtil.GetOrAdd<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(es);
#else
            ExplorerUtil.GetOrAdd<StandaloneInputModule>(es);
#endif
            cam.transform.SetPositionAndRotation(new Vector3(0f, 0f, -0.75f), Quaternion.identity);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
        }
    }
}
