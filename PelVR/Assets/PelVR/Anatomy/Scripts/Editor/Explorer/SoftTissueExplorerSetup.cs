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
    /// Menu: PelVR > Bones + Muscles + Soft Tissue (local) > ...
    /// Builds the local Version 3 explorer (bones, muscles, ligaments, connective tissue, joints) from the committed bone prefab,
    /// the local muscle prefab and the SoftTissue_v1 FBX files. Licence-pending meshes are only used when their FBX is present.
    /// </summary>
    public static class SoftTissueExplorerSetup
    {
        public const string DataFolder = "Assets/PelVR/Anatomy/Data/SoftTissue_v1";
        public const string UiStringsPath = "Assets/PelVR/Anatomy/Data/Explorer/PelVR_Explorer_UIStrings_SoftTissue.json";
        public const string DatabasePath = MusclesV1DataImporter.LocalFolder + "/PelVR_BonesMusclesSoftTissue_ConceptDatabase.asset";
        public const string SoftTissuePrefabPath = MusclesV1DataImporter.LocalFolder + "/PelVR_SoftTissue.prefab";
        public const string CombinedPrefabPath = MusclesV1DataImporter.LocalFolder + "/PelVR_BoneMuscleSoftTissue.prefab";
        public const string ScenePath = MusclesV1DataImporter.LocalFolder + "/BoneMuscleLigamentJointExplorer.unity";
        public static readonly string[] Layers = { "Ligaments", "ConnectiveTissue", "Joints" };
        private static readonly Dictionary<string, Color> LayerColor = new Dictionary<string, Color>
        {
            { "Ligaments", new Color(0.56f, 0.69f, 0.86f, 1f) },
            { "ConnectiveTissue", new Color(0.55f, 0.78f, 0.60f, 1f) },
            { "Joints", new Color(0.73f, 0.62f, 0.87f, 1f) },
        };

        public static bool LicensePendingAvailable => File.Exists(SoftTissueV1FbxPostprocessor.LicensePendingFbx);

        public static MusclesV1DataImporter.Module Module() => new MusclesV1DataImporter.Module
        {
            Label = "soft-tissue",
            RegionsPath = DataFolder + "/PelVR_SoftTissue_Regions.json", IndexPath = DataFolder + "/PelVR_SoftTissue_ExplorerIndex.json",
            AttachmentsPath = DataFolder + "/PelVR_SoftTissue_Attachments.json", TerminologyPath = DataFolder + "/PelVR_SoftTissue_Terminology.csv",
            UiStringsPath = UiStringsPath, AssetStatusColumn = "asset_status_softtissue_v1", DefaultLayer = "Ligaments",
            VisibilityGroup = m => "st_" + S(m, "group"),
            Include = m => LicensePendingAvailable || !B(m, "license_pending")
        };

        [MenuItem("PelVR/Bones + Muscles + Soft Tissue (local)/Create Version 3 Explorer")]
        public static void CreateMenu()
        {
            if (!LocalAssetGuard.Ensure("Version 3 explorer", LocalAssetGuard.SoftTissue)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var log = new StringBuilder();
            Create(log);
            Debug.Log("[PelVR Soft Tissue] " + log);
        }

        public static AnatomyConceptDatabase ImportData(StringBuilder log)
        {
            var db = BonesV1DataImporter.Import(log, DatabasePath);
            MusclesV1DataImporter.Append(db, log);
            int n = MusclesV1DataImporter.AppendModule(db, log, Module());
            log.AppendLine("INFO  soft-tissue meshes in database: " + n + (LicensePendingAvailable ? " (incl. licence-pending)" : " (licence-pending FBX absent: shared meshes only)"));
            db.InvalidateIndex();
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            return db;
        }

        public static void Create(StringBuilder log)
        {
            BoneMuscleExplorerSetup.Create(log);   // keeps Version 2 assets current (muscle prefab used below)
            var fbxPaths = new List<string>(SoftTissueV1FbxPostprocessor.SharedFbx);
            if (LicensePendingAvailable) fbxPaths.Add(SoftTissueV1FbxPostprocessor.LicensePendingFbx);
            foreach (var p in fbxPaths)
            {
                var importer = AssetImporter.GetAtPath(p) as ModelImporter;
                if (importer == null) { log.AppendLine("FAIL  soft-tissue FBX missing: " + p); return; }
                if (!BonesV1FbxPostprocessor.IsConfigured(importer)) { BonesV1FbxPostprocessor.Configure(importer); importer.SaveAndReimport(); }
            }
            var db = ImportData(log);
            var mats = BoneExplorerSetup.GetOrCreateMaterials();
            var shader = Shader.Find(BoneExplorerSetup.ShaderName);
            var layerMats = new Dictionary<string, (Material, Material)>();
            foreach (var l in Layers) layerMats[l] = LayerMaterials(shader, l);

            var stPrefab = BuildSoftTissuePrefab(db, fbxPaths, layerMats, log);
            var bonePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoneExplorerSetup.PrefabPath);
            var musclePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoneMuscleExplorerSetup.PrefabPath);
            bool exists = File.Exists(CombinedPrefabPath);
            var root = exists ? PrefabUtility.LoadPrefabContents(CombinedPrefabPath) : new GameObject("PelVR_BoneMuscleSoftTissue");
            try
            {
                BoneMuscleExplorerSetup.Nested(root.transform, bonePrefab, "PelVR_Bones");
                BoneMuscleExplorerSetup.Nested(root.transform, musclePrefab, "PelVR_Muscles");
                BoneMuscleExplorerSetup.Nested(root.transform, stPrefab, "PelVR_SoftTissue");
                PrefabUtility.SaveAsPrefabAsset(root, CombinedPrefabPath);
            }
            finally { if (exists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root); }
            var combined = AssetDatabase.LoadAssetAtPath<GameObject>(CombinedPrefabPath);
            BoneMuscleExplorerSetup.BuildScene(db, mats, combined, ScenePath, "PelVR_BoneMuscleSoftTissue", "BoneMuscleLigamentJointExplorer");
            AssetDatabase.SaveAssets();
            log.AppendLine("OK    combined prefab: " + CombinedPrefabPath);
            log.AppendLine("INFO  scene ready: " + ScenePath);
        }

        private static (Material, Material) LayerMaterials(Shader shader, string layer)
        {
            var c = LayerColor[layer];
            var mat = BoneMuscleExplorerSetup.GetOrCreate(BoneExplorerSetup.MaterialsFolder + $"/M_PelVR_{layer}Region.mat", shader);
            mat.SetColor("_BaseColor", c); mat.renderQueue = (int)RenderQueue.Geometry;
            var ghost = BoneMuscleExplorerSetup.GetOrCreate(BoneExplorerSetup.MaterialsFolder + $"/M_PelVR_{layer}Region_Ghost.mat", shader);
            ghost.SetColor("_BaseColor", c); ghost.SetFloat("_Alpha", 0.18f);
            ghost.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); ghost.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); ghost.SetFloat("_ZWrite", 0f);
            ghost.SetOverrideTag("RenderType", "Transparent"); ghost.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat); EditorUtility.SetDirty(ghost);
            return (mat, ghost);
        }

        private static AnatomyLayer ToLayer(string l) => l == "Ligaments" ? AnatomyLayer.Ligaments : l == "Joints" ? AnatomyLayer.Joints : AnatomyLayer.ConnectiveTissue;

        /// <summary>PelVR_SoftTissue.prefab: one child per FBX, every mesh with collider, region binding and layer material.</summary>
        private static GameObject BuildSoftTissuePrefab(AnatomyConceptDatabase db, List<string> fbxPaths, Dictionary<string, (Material, Material)> layerMats, StringBuilder log)
        {
            bool exists = File.Exists(SoftTissuePrefabPath);
            var root = exists ? PrefabUtility.LoadPrefabContents(SoftTissuePrefabPath) : new GameObject("PelVR_SoftTissue");
            int n = 0, expected = 0;
            try
            {
                foreach (Transform old in new List<Transform>(root.GetComponentsInChildren<Transform>(true)))
                    if (old != null && old.parent == root.transform && !fbxPaths.Exists(p => Path.GetFileNameWithoutExtension(p) == old.name)) Object.DestroyImmediate(old.gameObject);
                foreach (var p in fbxPaths)
                    BoneMuscleExplorerSetup.Nested(root.transform, AssetDatabase.LoadAssetAtPath<GameObject>(p), Path.GetFileNameWithoutExtension(p));
                foreach (var m in db.meshes)
                {
                    if (System.Array.IndexOf(Layers, m.layer) < 0) continue;
                    expected++;
                    var t = BoneExplorerSetup.FindDeep(root.transform, m.meshObject);
                    if (t == null || !t.TryGetComponent<MeshFilter>(out var filter) || !t.TryGetComponent<MeshRenderer>(out var rend))
                    { log.AppendLine("FAIL  soft-tissue mesh missing in FBX: " + m.meshObject); continue; }
                    var (mat, ghost) = layerMats[m.layer];
                    rend.sharedMaterial = mat; rend.shadowCastingMode = ShadowCastingMode.Off;
                    var col = ExplorerUtil.GetOrAdd<MeshCollider>(t.gameObject);
                    col.sharedMesh = filter.sharedMesh; col.convex = false;
                    ExplorerUtil.GetOrAdd<RegionMeshBinding>(t.gameObject).EditorSetup(m.structureId, col, rend, ghost);
                    var st = ExplorerUtil.GetOrAdd<PelvicAnatomyStructure>(t.gameObject);
                    st.EditorSetMetadata(m.structureId, m.wholeName.en, m.wholeName.tr, m.wholeName.pt, m.wholeName.la, ToLayer(m.layer));
                    n++;
                }
                PrefabUtility.SaveAsPrefabAsset(root, SoftTissuePrefabPath);
            }
            finally { if (exists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root); }
            log.AppendLine((n == expected && n > 0 ? "OK    " : "FAIL  ") + $"soft-tissue prefab configured: {n}/{expected} meshes");
            return AssetDatabase.LoadAssetAtPath<GameObject>(SoftTissuePrefabPath);
        }
    }
}
