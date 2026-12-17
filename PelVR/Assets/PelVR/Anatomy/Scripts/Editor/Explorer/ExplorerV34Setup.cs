using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PelVR.Anatomy.Explorer.EditorTools
{
    /// <summary>
    /// Menu: PelVR > Explorer V3.4 > Create V3.4 Explorer.
    /// New scene only: reuses (read-only) the V3.3 database and combined prefab as a nested instance; V1/V2/V3/V3.3 scenes,
    /// prefabs and materials are not written. V3.4 assets live in LocalLicensePending/V3_4.
    /// </summary>
    public static class ExplorerV34Setup
    {
        public const string Folder = MusclesV1DataImporter.LocalFolder + "/V3_4";
        public const string ScenePath = MusclesV1DataImporter.LocalFolder + "/PelVR_AnatomyExplorer_V3_4.unity";
        public const string OverlayShaderName = "PelVR/Anatomy/Overlay";
        public const string OverlayMatPath = Folder + "/M_PelVR_V34_MeasureOverlay.mat";
        public const string MarkerMatPath = Folder + "/M_PelVR_V34_Marker.mat";

        [MenuItem("PelVR/Explorer V3.4/1 - Create V3.4 Explorer")]
        public static void CreateMenu()
        {
            if (!LocalAssetGuard.Ensure("Anatomy Explorer V3.4", LocalAssetGuard.ExplorerV34)) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var log = new StringBuilder();
            Create(log);
            Debug.Log("[PelVR V3.4] " + log);
        }

        private static Material Mat(string path, Color c)
        {
            var shader = Shader.Find(OverlayShaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) }; AssetDatabase.CreateAsset(m, path); }
            if (m.shader != shader) m.shader = shader;
            m.SetColor("_Color", c);
            m.renderQueue = (int)RenderQueue.Transparent + 50;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static void Create(StringBuilder log)
        {
            Directory.CreateDirectory(Folder);
            var edu = EducationV1DataImporter.Import(log);
            var db = AssetDatabase.LoadAssetAtPath<AnatomyConceptDatabase>(AtlasLearningExplorerSetup.DatabasePath);
            var combined = AssetDatabase.LoadAssetAtPath<GameObject>(AtlasLearningExplorerSetup.CombinedPrefabPath);
            if (db == null || combined == null) { log.AppendLine("FAIL  V3.3 database or combined prefab missing (build V3.3 first)"); return; }
            if (Shader.Find(OverlayShaderName) == null) { log.AppendLine("FAIL  overlay shader missing"); return; }
            var overlay = Mat(OverlayMatPath, new Color32(0x1D, 0x5F, 0xD1, 255));
            var marker = Mat(MarkerMatPath, new Color32(0x0B, 0x3D, 0x91, 255));
            var mats = BoneExplorerSetup.GetOrCreateMaterials();
            BoneMuscleExplorerSetup.BuildScene(db, mats, combined, ScenePath, "PelVR_BoneMuscleSoftTissue", "PelVR_AnatomyExplorer_V3_4");

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var app = BoneExplorerSetup.FindOrCreate(scene, "PelVR_AnatomyExplorer_V3_4");
            var explorer = app.GetComponent<BoneAnatomyExplorer>();
            // the V3 desktop UI and input are replaced in this scene only
            foreach (var c in new Component[] { app.GetComponent<BoneExplorerUI>(), app.GetComponent<DesktopAnatomyInput>() }) if (c != null) Object.DestroyImmediate(c);
            var display = GameObject.Find("AnatomyDisplayRoot").transform;
            var view = ExplorerUtil.GetOrAdd<AnatomyViewStateService>(app);
            view.EditorSetup(explorer.Selection, mats.ghost);
            var multi = ExplorerUtil.GetOrAdd<AnatomyMultiSelection>(app);
            multi.EditorSetup(explorer.Selection);
            var focus = ExplorerUtil.GetOrAdd<AnatomyFocusService>(app);
            focus.EditorSetup(explorer.Selection, multi, view, explorer.Orbit, display);
            focus.TargetScreenFraction = 0.3f;   // focused structure ≈ 30 % of the free view: close enough, with surrounding anatomy
            EditorUtility.SetDirty(focus);
            var labels = ExplorerUtil.GetOrAdd<AnatomyLabelService>(app);
            labels.EditorSetup(explorer.Selection, multi, edu);
            var pelv = ExplorerUtil.GetOrAdd<PelvimetryTool>(app);
            pelv.EditorSetup(explorer.Measurements, overlay);
            var ctrl = ExplorerUtil.GetOrAdd<ExplorerV34Controller>(app);
            ctrl.EditorSetup(explorer, edu, view, multi, focus, labels, pelv, marker);
            ExplorerUtil.GetOrAdd<ExplorerV34Input>(app).EditorSetup(ctrl);
            ExplorerUtil.GetOrAdd<ExplorerV34UI>(app).EditorSetup(ctrl);
            foreach (var c in app.GetComponents<Component>()) EditorUtility.SetDirty(c);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.66f, 0.67f, 0.70f);
            var key = BoneExplorerSetup.FindOrCreate(scene, "Key Light").GetComponent<Light>();
            key.intensity = 1.0f; key.color = new Color(1f, 0.98f, 0.95f);
            key.transform.rotation = Quaternion.Euler(32f, -28f, 0f);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            log.AppendLine("OK    V3.4 scene: " + ScenePath);
        }
    }
}
