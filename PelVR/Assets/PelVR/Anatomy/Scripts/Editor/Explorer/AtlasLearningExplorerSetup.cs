using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static PelVR.Anatomy.Explorer.EditorTools.MiniJson;

namespace PelVR.Anatomy.Explorer.EditorTools
{
    /// <summary>
    /// Menu: PelVR > Learning (V3.3) > Create V3.3 Explorer.
    /// Local V3.3 scene (Learning + Atlas modes) built from the bone prefab, the Version 2 muscle prefab and the SoftTissue_v1_1 FBX.
    /// Version 1/2/3 scenes, prefabs, materials and databases are not written. Everything V3.3-specific lives in LocalLicensePending/V3_3.
    /// </summary>
    public static class AtlasLearningExplorerSetup
    {
        public const string Folder = MusclesV1DataImporter.LocalFolder + "/V3_3";
        public const string ScenePath = MusclesV1DataImporter.LocalFolder + "/PelVR_AnatomyExplorer_V3_3.unity";
        public const string DatabasePath = Folder + "/PelVR_V3_3_ConceptDatabase.asset";
        public const string SoftTissuePrefabPath = Folder + "/PelVR_SoftTissue_v1_1.prefab";
        public const string CombinedPrefabPath = Folder + "/PelVR_BoneMuscleSoftTissue_v1_1.prefab";
        public const string OpenSurfacesPath = Folder + "/PelVR_V3_3_OpenSurfaces.json";
        public const string SharedModelFolder = "Assets/PelVR/Anatomy/Models/SoftTissue_v1_1";
        public const string LocalModelFolder = MusclesV1DataImporter.LocalFolder + "/SoftTissue_v1_1";
        public static readonly string[] SharedFbx = { SharedModelFolder + "/PelVR_Ligaments.fbx", SharedModelFolder + "/PelVR_ConnectiveTissue.fbx", SharedModelFolder + "/PelVR_Joints.fbx" };
        public const string LicensePendingFbx = LocalModelFolder + "/PelVR_SoftTissue_PV.fbx";
        public static bool LicensePendingAvailable => File.Exists(LicensePendingFbx);

        // V3.2 visual pass: calmer, less saturated soft-tissue colours so bone and muscle stay readable behind ligaments (proposal).
        public static readonly Dictionary<string, Color> LayerColor = new Dictionary<string, Color>
        {
            { "Ligaments", new Color(0.64f, 0.71f, 0.80f, 1f) },
            { "ConnectiveTissue", new Color(0.60f, 0.76f, 0.64f, 1f) },
            { "Joints", new Color(0.72f, 0.66f, 0.82f, 1f) },
        };

        [MenuItem("PelVR/Learning (V3.3)/2 - Create V3.3 Explorer (Learning + Atlas)")]
        public static void CreateMenu()
        {
            if (!LocalAssetGuard.Ensure("Learning / Atlas explorer (V3.3)", LocalAssetGuard.LearningAtlas)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var log = new StringBuilder();
            Create(log);
            Debug.Log("[PelVR V3.3] " + log);
        }

        public static AnatomyConceptDatabase ImportData(StringBuilder log)
        {
            var db = BonesV1DataImporter.Import(log, DatabasePath);
            MusclesV1DataImporter.Append(db, log);
            var mod = SoftTissueExplorerSetup.Module();
            mod.Include = m => LicensePendingAvailable || !B(m, "license_pending");
            int n = MusclesV1DataImporter.AppendModule(db, log, mod);
            log.AppendLine("INFO  soft-tissue meshes (region data SoftTissue_v1, geometry SoftTissue_v1_1): " + n);
            db.InvalidateIndex();
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            return db;
        }

        public static HashSet<string> OpenSurfaces()
        {
            var set = new HashSet<string>();
            if (!File.Exists(OpenSurfacesPath)) return set;
            foreach (var s in Strings(Get(Obj(Parse(File.ReadAllText(OpenSurfacesPath))), "open_surfaces"))) set.Add(s);
            return set;
        }

        public static void Create(StringBuilder log)
        {
            Directory.CreateDirectory(Folder);
            var fbxPaths = new List<string>(SharedFbx);
            if (LicensePendingAvailable) fbxPaths.Add(LicensePendingFbx);
            foreach (var p in fbxPaths)
            {
                var importer = AssetImporter.GetAtPath(p) as ModelImporter;
                if (importer == null) { log.AppendLine("FAIL  SoftTissue_v1_1 FBX missing: " + p); return; }
                if (!BonesV1FbxPostprocessor.IsConfigured(importer)) { BonesV1FbxPostprocessor.Configure(importer); importer.SaveAndReimport(); }
            }
            var edu = EducationV1DataImporter.Import(log);
            var db = ImportData(log);
            var mats = BoneExplorerSetup.GetOrCreateMaterials();
            var shader = Shader.Find(BoneExplorerSetup.ShaderName);
            var open = OpenSurfaces();
            log.AppendLine("INFO  open (double-sided) surfaces listed: " + open.Count);

            var st = BuildSoftTissuePrefab(db, fbxPaths, shader, open, log);
            var bonePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoneExplorerSetup.PrefabPath);
            var musclePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoneMuscleExplorerSetup.PrefabPath);
            if (musclePrefab == null) log.AppendLine("INFO  Version 2 muscle prefab not present: V3.3 is built without muscles");
            bool exists = File.Exists(CombinedPrefabPath);
            var root = exists ? PrefabUtility.LoadPrefabContents(CombinedPrefabPath) : new GameObject("PelVR_BoneMuscleSoftTissue_v1_1");
            try
            {
                BoneMuscleExplorerSetup.Nested(root.transform, bonePrefab, "PelVR_Bones");
                if (musclePrefab != null) BoneMuscleExplorerSetup.Nested(root.transform, musclePrefab, "PelVR_Muscles");
                BoneMuscleExplorerSetup.Nested(root.transform, st, "PelVR_SoftTissue");
                PrefabUtility.SaveAsPrefabAsset(root, CombinedPrefabPath);
            }
            finally { if (exists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root); }
            var combined = AssetDatabase.LoadAssetAtPath<GameObject>(CombinedPrefabPath);
            BoneMuscleExplorerSetup.BuildScene(db, mats, combined, ScenePath, "PelVR_BoneMuscleSoftTissue", "PelVR_AnatomyExplorer_V3_3");

            // V3.3 additions (this scene only): modes, learning UI, lighting
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var app = BoneExplorerSetup.FindOrCreate(scene, "PelVR_AnatomyExplorer_V3_3");
            var explorer = app.GetComponent<BoneAnatomyExplorer>();
            var mode = ExplorerUtil.GetOrAdd<ExplorerModeController>(app);
            mode.EditorSetup(explorer, edu, ExplorerMode.Learning);
            var lui = ExplorerUtil.GetOrAdd<LearningModeUI>(app);
            lui.EditorSetup(mode, app.GetComponent<BoneExplorerUI>());
            EditorUtility.SetDirty(mode); EditorUtility.SetDirty(lui);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.66f, 0.67f, 0.70f);
            var key = BoneExplorerSetup.FindOrCreate(scene, "Key Light").GetComponent<Light>();
            key.intensity = 1.0f; key.color = new Color(1f, 0.98f, 0.95f);
            key.transform.rotation = Quaternion.Euler(32f, -28f, 0f);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            log.AppendLine("OK    V3.3 combined prefab: " + CombinedPrefabPath);
            log.AppendLine("INFO  V3.3 scene ready: " + ScenePath);
        }

        private static (Material, Material) Materials(Shader shader, string layer, bool doubleSided)
        {
            var c = LayerColor[layer];
            var suffix = doubleSided ? "_2S" : "";
            var mat = BoneMuscleExplorerSetup.GetOrCreate(Folder + $"/M_PelVR_V33_{layer}{suffix}.mat", shader);
            mat.SetColor("_BaseColor", c); mat.SetFloat("_Ambient", 0.42f); mat.renderQueue = (int)RenderQueue.Geometry;
            mat.SetFloat("_Cull", doubleSided ? (float)CullMode.Off : (float)CullMode.Back);
            var ghost = BoneMuscleExplorerSetup.GetOrCreate(Folder + $"/M_PelVR_V33_{layer}{suffix}_Ghost.mat", shader);
            ghost.SetColor("_BaseColor", c); ghost.SetFloat("_Alpha", 0.18f);
            ghost.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); ghost.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); ghost.SetFloat("_ZWrite", 0f);
            ghost.SetFloat("_Cull", (float)CullMode.Back);
            ghost.SetOverrideTag("RenderType", "Transparent"); ghost.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat); EditorUtility.SetDirty(ghost);
            return (mat, ghost);
        }

        private static AnatomyLayer ToLayer(string l) => l == "Ligaments" ? AnatomyLayer.Ligaments : l == "Joints" ? AnatomyLayer.Joints : AnatomyLayer.ConnectiveTissue;

        private static GameObject BuildSoftTissuePrefab(AnatomyConceptDatabase db, List<string> fbxPaths, Shader shader, HashSet<string> open, StringBuilder log)
        {
            bool exists = File.Exists(SoftTissuePrefabPath);
            var root = exists ? PrefabUtility.LoadPrefabContents(SoftTissuePrefabPath) : new GameObject("PelVR_SoftTissue_v1_1");
            int n = 0, expected = 0, twoSided = 0;
            try
            {
                foreach (Transform old in new List<Transform>(root.GetComponentsInChildren<Transform>(true)))
                    if (old != null && old.parent == root.transform && !fbxPaths.Exists(p => Path.GetFileNameWithoutExtension(p) == old.name)) Object.DestroyImmediate(old.gameObject);
                foreach (var p in fbxPaths)
                    BoneMuscleExplorerSetup.Nested(root.transform, AssetDatabase.LoadAssetAtPath<GameObject>(p), Path.GetFileNameWithoutExtension(p));
                foreach (var m in db.meshes)
                {
                    if (System.Array.IndexOf(SoftTissueExplorerSetup.Layers, m.layer) < 0) continue;
                    expected++;
                    var t = BoneExplorerSetup.FindDeep(root.transform, m.meshObject);
                    if (t == null || !t.TryGetComponent<MeshFilter>(out var filter) || !t.TryGetComponent<MeshRenderer>(out var rend))
                    { log.AppendLine("FAIL  soft-tissue mesh missing in SoftTissue_v1_1 FBX: " + m.meshObject); continue; }
                    bool ds = open.Contains(m.structureId);
                    if (ds) twoSided++;
                    var (mat, ghost) = Materials(shader, m.layer, ds);
                    rend.sharedMaterial = mat; rend.shadowCastingMode = ShadowCastingMode.Off;
                    var col = ExplorerUtil.GetOrAdd<MeshCollider>(t.gameObject);
                    col.sharedMesh = filter.sharedMesh; col.convex = false;
                    ExplorerUtil.GetOrAdd<RegionMeshBinding>(t.gameObject).EditorSetup(m.structureId, col, rend, ghost);
                    var stc = ExplorerUtil.GetOrAdd<PelvicAnatomyStructure>(t.gameObject);
                    stc.EditorSetMetadata(m.structureId, m.wholeName.en, m.wholeName.tr, m.wholeName.pt, m.wholeName.la, ToLayer(m.layer));
                    n++;
                }
                PrefabUtility.SaveAsPrefabAsset(root, SoftTissuePrefabPath);
            }
            finally { if (exists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root); }
            log.AppendLine((n == expected && n > 0 ? "OK    " : "FAIL  ") + $"SoftTissue_v1_1 prefab configured: {n}/{expected} meshes ({twoSided} double-sided open surfaces)");
            return AssetDatabase.LoadAssetAtPath<GameObject>(SoftTissuePrefabPath);
        }
    }
}
