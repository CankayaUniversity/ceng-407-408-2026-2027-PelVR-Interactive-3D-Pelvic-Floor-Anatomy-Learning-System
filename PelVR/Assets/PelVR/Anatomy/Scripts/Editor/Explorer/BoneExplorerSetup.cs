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
    /// Menu: PelVR > Bones > ...  Idempotent: re-running reuses existing assets/objects/components.
    /// Never touches PelvisModel.prefab, PelvisTest.unity, PelVR_Pelvis_Master.fbx, team scenes or build settings.
    /// </summary>
    public static class BoneExplorerSetup
    {
        public const string MaterialsFolder = "Assets/PelVR/Anatomy/Materials";
        public const string PrefabPath = "Assets/PelVR/Anatomy/Prefabs/PelVR_Bones.prefab";
        public const string ScenePath = "Assets/PelVR/Sandbox/Burcu/BoneAnatomyExplorer.unity";
        public const string ShaderName = "PelVR/Anatomy/RegionHighlight";
        public const string RegionMatPath = MaterialsFolder + "/M_PelVR_BoneRegion.mat";
        public const string GhostMatPath = MaterialsFolder + "/M_PelVR_BoneRegion_Ghost.mat";
        public const string LineMatPath = MaterialsFolder + "/M_PelVR_Measurement.mat";
        public const string LandmarkMatPath = MaterialsFolder + "/M_PelVR_Landmark.mat";
        public const string SchematicMatPath = MaterialsFolder + "/M_PelVR_SchematicMarker.mat";

        [MenuItem("PelVR/Bones/1 - Apply Bones_v1 Import Settings")]
        public static void ApplyImportSettings()
        {
            var importer = AssetImporter.GetAtPath(BonesV1FbxPostprocessor.FbxPath) as ModelImporter;
            if (importer == null) { Debug.LogError("[PelVR Bones] FBX missing: " + BonesV1FbxPostprocessor.FbxPath); return; }
            BonesV1FbxPostprocessor.Configure(importer);
            importer.SaveAndReimport();
            Debug.Log("[PelVR Bones] import settings applied");
        }

        [MenuItem("PelVR/Bones/2 - Import Bones_v1 Data")]
        public static void ImportData()
        {
            var log = new StringBuilder();
            BonesV1DataImporter.Import(log);
            Debug.Log("[PelVR Bones] data import\n" + log);
        }

        [MenuItem("PelVR/Bones/3 - Create Bone Anatomy Explorer")]
        public static void CreateExplorerMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreateExplorer();
        }

        public static void CreateExplorer()
        {
            var db = AssetDatabase.LoadAssetAtPath<AnatomyConceptDatabase>(BonesV1DataImporter.DatabasePath);
            if (db == null) { ImportData(); db = AssetDatabase.LoadAssetAtPath<AnatomyConceptDatabase>(BonesV1DataImporter.DatabasePath); }
            var mats = GetOrCreateMaterials();
            var prefab = BuildPrefab(db, mats);
            BuildScene(db, mats, prefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[PelVR Bones] Explorer ready: " + ScenePath);
        }

        public sealed class Mats { public Material region, ghost, line, landmark, schematic; }

        public static Mats GetOrCreateMaterials()
        {
            var shader = Shader.Find(ShaderName);
            if (shader == null) Debug.LogError("[PelVR Bones] shader not found: " + ShaderName);
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Mats
            {
                region = GetOrCreate(RegionMatPath, shader),
                ghost = GetOrCreate(GhostMatPath, shader),
                line = GetOrCreate(LineMatPath, unlit),
                landmark = GetOrCreate(LandmarkMatPath, unlit),
                schematic = GetOrCreate(SchematicMatPath, unlit)
            };
            m.region.renderQueue = (int)RenderQueue.Geometry;
            m.ghost.SetFloat("_Alpha", 0.16f);
            m.ghost.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.ghost.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.ghost.SetFloat("_ZWrite", 0f);
            m.ghost.SetOverrideTag("RenderType", "Transparent");
            m.ghost.renderQueue = (int)RenderQueue.Transparent;
            SetColor(m.line, new Color32(0x1D, 0x5F, 0xD1, 255));
            SetColor(m.landmark, new Color32(0xE8, 0x59, 0x0C, 255));
            SetColor(m.schematic, new Color32(0x7B, 0x4F, 0xB0, 255));
            foreach (var x in new[] { m.region, m.ghost, m.line, m.landmark, m.schematic }) EditorUtility.SetDirty(x);
            return m;
        }

        private static void SetColor(Material mat, Color c)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        }

        private static Material GetOrCreate(string path, Shader shader)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) { if (shader != null && mat.shader != shader) mat.shader = shader; return mat; }
            mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ------------------------------------------------------------------ prefab
        public static GameObject BuildPrefab(AnatomyConceptDatabase db, Mats mats)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(BonesV1FbxPostprocessor.FbxPath);
            if (fbx == null) { Debug.LogError("[PelVR Bones] FBX not imported"); return null; }
            GameObject root;
            bool exists = File.Exists(PrefabPath);
            root = exists ? PrefabUtility.LoadPrefabContents(PrefabPath) : (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            try
            {
                SetupModel(root, db, mats);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root);
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }

        public static void SetupModel(GameObject root, AnatomyConceptDatabase db, Mats mats)
        {
            foreach (var m in db.meshes)
            {
                var t = FindDeep(root.transform, m.meshObject);
                if (t == null) { Debug.LogError("[PelVR Bones] mesh object missing: " + m.meshObject); continue; }
                var go = t.gameObject;
                var filter = go.GetComponent<MeshFilter>();
                var rend = go.GetComponent<MeshRenderer>();
                if (filter == null || rend == null) { Debug.LogError("[PelVR Bones] not a mesh: " + m.meshObject); continue; }
                rend.sharedMaterial = mats.region;
                rend.shadowCastingMode = ShadowCastingMode.Off;
                var col = ExplorerUtil.GetOrAdd<MeshCollider>(go);
                col.sharedMesh = filter.sharedMesh;   // render mesh = region-aware collider (exact triangle mapping)
                col.convex = false;
                var bind = ExplorerUtil.GetOrAdd<RegionMeshBinding>(go);
                bind.EditorSetup(m.structureId, col, rend);
                var st = ExplorerUtil.GetOrAdd<PelvicAnatomyStructure>(go);
                st.EditorSetMetadata(m.structureId, m.wholeName.en, m.wholeName.tr, m.wholeName.pt, m.wholeName.la, AnatomyLayer.Bones);
                EditorUtility.SetDirty(st);
            }
            foreach (var l in db.landmarks)
            {
                var t = FindDeep(root.transform, l.objectName);
                if (t == null) { Debug.LogError("[PelVR Bones] landmark object missing: " + l.objectName); continue; }
                if (t.GetComponent<Collider>() != null) Object.DestroyImmediate(t.GetComponent<Collider>());
                var marker = ExplorerUtil.GetOrAdd<LandmarkMarker>(t.gameObject);
                var vis = t.Find("Marker");
                if (vis == null)
                {
                    var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.DestroyImmediate(sphere.GetComponent<Collider>());
                    sphere.name = "Marker";
                    sphere.transform.SetParent(t, false);
                    vis = sphere.transform;
                }
                vis.localPosition = Vector3.zero;
                vis.localRotation = Quaternion.identity;
                float size = l.schematic ? 0.008f : 0.0045f;
                var ls = t.lossyScale;
                vis.localScale = new Vector3(size / Mathf.Max(ls.x, 1e-6f), size / Mathf.Max(ls.y, 1e-6f), size / Mathf.Max(ls.z, 1e-6f));
                var r = vis.GetComponent<MeshRenderer>();
                r.sharedMaterial = l.schematic ? mats.schematic : mats.landmark;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.enabled = false;
                marker.EditorSetup(l.id, l.schematic, r);
            }
        }

        // ------------------------------------------------------------------ scene
        public static void BuildScene(AnatomyConceptDatabase db, Mats mats, GameObject prefab)
        {
            Scene scene;
            if (File.Exists(ScenePath)) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            else
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.64f, 0.68f);

            var camGo = FindOrCreate(scene, "Main Camera");
            camGo.tag = "MainCamera";
            var cam = ExplorerUtil.GetOrAdd<Camera>(camGo);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0xE4, 0xE9, 0xEF, 255);
            cam.fieldOfView = 35f;
            cam.nearClipPlane = 0.01f;

            var lightGo = FindOrCreate(scene, "Key Light");
            var light = ExplorerUtil.GetOrAdd<Light>(lightGo);
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.color = Color.white;
            light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(40f, -35f, 0f);

            var displayRoot = FindOrCreate(scene, "AnatomyDisplayRoot");
            displayRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            displayRoot.transform.localScale = Vector3.one;
            Transform model = displayRoot.transform.Find("PelVR_Bones");
            if (model != null && PrefabUtility.GetCorrespondingObjectFromSource(model.gameObject) == null) { Object.DestroyImmediate(model.gameObject); model = null; }
            if (model == null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                inst.name = "PelVR_Bones";
                inst.transform.SetParent(displayRoot.transform, false);
                model = inst.transform;
            }
            model.localPosition = Vector3.zero; model.localRotation = Quaternion.identity; model.localScale = Vector3.one;

            var bindings = model.GetComponentsInChildren<RegionMeshBinding>(true);
            var pelvisRoot = FindDeep(model, "PelvisRoot") ?? model;

            var app = FindOrCreate(scene, "BoneAnatomyExplorer");
            var selection = GetOrAdd<AnatomySelectionService>(app);
            var visibility = GetOrAdd<AnatomyVisibilityController>(app);
            var measures = GetOrAdd<AnatomyMeasurementSystem>(app);
            var orbit = GetOrAdd<AnatomyOrbitCamera>(app);
            var explorer = GetOrAdd<BoneAnatomyExplorer>(app);
            var input = GetOrAdd<DesktopAnatomyInput>(app);
            var ui = GetOrAdd<BoneExplorerUI>(app);
            selection.EditorSetup(db, bindings);
            visibility.EditorSetup(selection, mats.region, mats.ghost);
            measures.EditorSetup(selection, model, mats.line);   // model root has unit scale (PelvisRoot carries the FBX x100 unit scale)
            var renderers = new List<Renderer>();
            foreach (var b in bindings) renderers.Add(b.GetComponent<MeshRenderer>());
            orbit.EditorSetup(cam, displayRoot.transform, renderers.ToArray());
            explorer.EditorSetup(selection, visibility, measures, orbit);
            input.EditorSetup(selection, orbit, explorer);
            foreach (var c in new Component[] { selection, visibility, measures, orbit, explorer, input, ui }) EditorUtility.SetDirty(c);
            var uiSo = new SerializedObject(ui);
            uiSo.FindProperty("explorer").objectReferenceValue = explorer;
            uiSo.ApplyModifiedPropertiesWithoutUndo();

            var es = FindOrCreate(scene, "EventSystem");
            GetOrAdd<EventSystem>(es);
#if ENABLE_INPUT_SYSTEM
            GetOrAdd<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(es);
#else
            GetOrAdd<StandaloneInputModule>(es);
#endif
            // initial camera pose for the scene view / first frame
            cam.transform.SetPositionAndRotation(new Vector3(0f, 0f, -0.75f), Quaternion.identity);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        public static GameObject FindOrCreate(Scene scene, string name)
        {
            foreach (var r in scene.GetRootGameObjects()) if (r.name == name) return r;
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go;
        }

        public static T GetOrAdd<T>(GameObject go) where T : Component => ExplorerUtil.GetOrAdd<T>(go);

        public static Transform FindDeep(Transform parent, string name)
        {
            foreach (var t in parent.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
    }
}
