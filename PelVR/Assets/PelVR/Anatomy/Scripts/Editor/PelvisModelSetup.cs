using System;
using System.IO;
using System.Reflection;
using System.Text;
using PelVR.Anatomy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PelVR.EditorTools
{
    /// <summary>
    /// Menu: PelVR > Pelvis > ...
    /// Builds PelvisModel.prefab (a Prefab Variant of the FBX, so FBX updates flow through)
    /// and a separate dev test scene. Never touches existing team scenes.
    /// </summary>
    public static class PelvisModelSetup
    {
        // Team folder structure: Assets/PelVR/Anatomy/{Models,Materials,Prefabs,Scripts} + personal sandbox scene.
        private const string AnatomyRoot = "Assets/PelVR/Anatomy";
        private const string MaterialsFolder = AnatomyRoot + "/Materials";
        private const string PrefabsFolder = AnatomyRoot + "/Prefabs";
        private const string SandboxFolder = "Assets/PelVR/Sandbox/Burcu";

        public const string FbxPath = AnatomyRoot + "/Models/" + PelvisFbxPostprocessor.FbxFileName;
        private const string MaterialPath = MaterialsFolder + "/M_PelvisBone.mat";
        private const string PrefabPath = PrefabsFolder + "/PelvisModel.prefab";
        private const string ScenePath = SandboxFolder + "/PelvisTest.unity";
        private const string ValidationReportPath = "Library/PelVR_PelvisValidation.txt";

        private static readonly Color BoneColor = new Color(0.89f, 0.85f, 0.76f, 1f);

        [MenuItem("PelVR/Pelvis/1 - Apply FBX Import Settings")]
        public static void ApplyImportSettings()
        {
            var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[PelVR] FBX not found at " + FbxPath);
                return;
            }

            PelvisFbxPostprocessor.Configure(importer);
            importer.SaveAndReimport();
            Debug.Log("[PelVR] Import settings applied and FBX reimported.");
        }

        [MenuItem("PelVR/Pelvis/2 - Build Prefab and Test Scene")]
        public static void BuildPrefabAndScene()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (model == null)
            {
                Debug.LogError("[PelVR] FBX not found at " + FbxPath);
                return;
            }

            if (File.Exists(PrefabPath) &&
                !EditorUtility.DisplayDialog("PelVR",
                    "PelvisModel.prefab already exists. Rebuild it? Manual changes on the prefab will be lost.",
                    "Rebuild", "Cancel"))
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(SandboxFolder);

            var material = GetOrCreateBoneMaterial();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            GameObject prefab;
            try
            {
                SetupInstance(instance, material);
                prefab = PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }

            if (prefab == null)
            {
                Debug.LogError("[PelVR] Could not save " + PrefabPath);
                return;
            }

            BuildTestScene(prefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[PelVR] Built " + PrefabPath + " and " + ScenePath);
        }

        [MenuItem("PelVR/Pelvis/3 - Validate Prefab and Scene")]
        public static void Validate()
        {
            var report = new StringBuilder();
            var problems = 0;
            void Ok(string msg) => report.AppendLine("OK    " + msg);
            void Fail(string msg) { report.AppendLine("FAIL  " + msg); problems++; }

            // 1. Assets exist at the agreed paths
            foreach (var path in new[] { FbxPath, MaterialPath, PrefabPath, ScenePath })
            {
                var guid = AssetDatabase.AssetPathToGUID(path);
                if (string.IsNullOrEmpty(guid) || AssetDatabase.LoadMainAssetAtPath(path) == null) Fail("missing asset " + path);
                else Ok(path + "  guid=" + guid);
            }

            // 2. Prefab is a Variant of the FBX
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab != null)
            {
                var type = PrefabUtility.GetPrefabAssetType(prefab);
                if (type == PrefabAssetType.Variant) Ok("PelvisModel.prefab type = Variant");
                else Fail("PelvisModel.prefab type = " + type + " (expected Variant)");

                var source = PrefabUtility.GetCorrespondingObjectFromSource(prefab);
                var sourcePath = source != null ? AssetDatabase.GetAssetPath(source) : "<none>";
                if (sourcePath == FbxPath) Ok("Variant base = " + sourcePath);
                else Fail("Variant base = " + sourcePath + " (expected " + FbxPath + ")");

                // 3. Missing scripts anywhere in the prefab
                var missing = 0;
                foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
                    missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                if (missing == 0) Ok("no missing scripts in prefab");
                else Fail(missing + " missing script(s) in prefab");

                // 4. Controller group references
                var controller = prefab.GetComponent<PelvisModelController>();
                if (controller == null) Fail("PelvisModelController missing on prefab root");
                else
                {
                    var so = new SerializedObject(controller);
                    foreach (var field in new[] { "bonesGroup", "ligamentsGroup", "musclesGroup" })
                    {
                        var value = so.FindProperty(field)?.objectReferenceValue;
                        if (value != null) Ok("controller." + field + " -> " + value.name);
                        else Fail("controller." + field + " is not assigned");
                    }
                }

                // 5. Every structure: metadata, mesh, collider, material
                var structures = prefab.GetComponentsInChildren<PelvicAnatomyStructure>(true);
                if (structures.Length == 3) Ok("3 PelvicAnatomyStructure components found");
                else Fail(structures.Length + " PelvicAnatomyStructure components found (expected 3)");

                foreach (var s in structures)
                {
                    var go = s.gameObject;
                    var mesh = go.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                    var collider = go.GetComponent<MeshCollider>();
                    var renderer = go.GetComponent<MeshRenderer>();
                    var matPath = renderer != null && renderer.sharedMaterial != null
                        ? AssetDatabase.GetAssetPath(renderer.sharedMaterial) : "<none>";

                    var line = go.name + ": id=" + s.StructureId + ", layer=" + s.Layer +
                               ", EN='" + s.DisplayNameEn + "', TR='" + s.DisplayNameTr + "', PT='" + s.DisplayNamePt +
                               "', LA='" + s.LatinName + "', tris=" + TriangleCount(mesh) +
                               ", material=" + matPath;
                    var good = mesh != null && collider != null && collider.sharedMesh == mesh &&
                               matPath == MaterialPath && !string.IsNullOrEmpty(s.StructureId) &&
                               !string.IsNullOrEmpty(s.DisplayNameTr) && !string.IsNullOrEmpty(s.DisplayNamePt);
                    if (good) Ok(line); else Fail(line + " (mesh/collider/material/name problem)");
                }
            }

            // 6. Test scene references (only if it is the open scene)
            var active = SceneManager.GetActiveScene();
            if (active.path == ScenePath)
            {
                var input = UnityEngine.Object.FindAnyObjectByType<PelvisDesktopInput>();
                if (input == null) Fail("PelvisDesktopInput not found in test scene");
                else
                {
                    var so = new SerializedObject(input);
                    var model = so.FindProperty("model")?.objectReferenceValue;
                    var cam = so.FindProperty("viewCamera")?.objectReferenceValue;
                    if (model != null) Ok("DesktopInput.model -> " + model.name); else Fail("DesktopInput.model not assigned");
                    if (cam != null) Ok("DesktopInput.viewCamera -> " + cam.name); else Fail("DesktopInput.viewCamera not assigned");
                }

                var instance = UnityEngine.Object.FindAnyObjectByType<PelvisModelController>();
                var instanceSource = instance != null ? PrefabUtility.GetCorrespondingObjectFromSource(instance.gameObject) : null;
                if (instanceSource != null && AssetDatabase.GetAssetPath(instanceSource) == PrefabPath)
                    Ok("scene PelvisModel is a connected instance of " + PrefabPath);
                else Fail("scene PelvisModel is not a connected instance of " + PrefabPath);
            }
            else
            {
                report.AppendLine("INFO  test scene not open - scene checks skipped (open " + ScenePath + ")");
            }

            report.Insert(0, "PelVR pelvis validation  " + DateTime.Now + "  problems=" + problems + "\n");
            File.WriteAllText(ValidationReportPath, report.ToString());
            if (problems == 0) Debug.Log("[PelVR] Validation passed.\n" + report);
            else Debug.LogError("[PelVR] Validation found " + problems + " problem(s).\n" + report);
        }

        private static long TriangleCount(Mesh mesh)
        {
            if (mesh == null) return 0;
            long indices = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) indices += (long)mesh.GetIndexCount(i);
            return indices / 3;
        }

        private static void SetupInstance(GameObject root, Material material)
        {
            var bones = FindDeep(root.transform, "Bones");
            var ligaments = FindDeep(root.transform, "Ligaments");
            var muscles = FindDeep(root.transform, "Muscles");

            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                renderer.sharedMaterial = material;

            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var go = filter.gameObject;

                if (!go.TryGetComponent<MeshCollider>(out var collider))
                    collider = go.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                collider.convex = false; // exact anatomical shape for selection rays

                if (!go.TryGetComponent<PelvicAnatomyStructure>(out var structure))
                {
                    // Fallback if the FBX custom properties were not imported.
                    structure = go.AddComponent<PelvicAnatomyStructure>();
                    PelvisFbxPostprocessor.TurkishNames.TryGetValue(go.name, out var nameTr);
                    PelvisFbxPostprocessor.PortugueseNames.TryGetValue(go.name, out var namePt);
                    structure.EditorSetMetadata(go.name, go.name, nameTr, namePt, "", AnatomyLayer.Bones);
                    Debug.LogWarning("[PelVR] No FBX metadata for " + go.name + " - filled from object name.");
                }
            }

            if (!root.TryGetComponent<PelvisModelController>(out var controller))
                controller = root.AddComponent<PelvisModelController>();
            controller.EditorAssignGroups(bones, ligaments, muscles);

            TryAddXRGrab(root);
        }

        /// <summary>Adds XRGrabInteractable only if the XR Interaction Toolkit package is installed.</summary>
        private static void TryAddXRGrab(GameObject root)
        {
            var type = Type.GetType("UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable, Unity.XR.Interaction.Toolkit")
                       ?? Type.GetType("UnityEngine.XR.Interaction.Toolkit.XRGrabInteractable, Unity.XR.Interaction.Toolkit");
            if (type == null)
            {
                Debug.Log("[PelVR] XR Interaction Toolkit is not installed - XRGrabInteractable skipped. " +
                          "Run 'PelVR > Pelvis > 2' again after the team adds XRI.");
                return;
            }

            if (!root.TryGetComponent<Rigidbody>(out var body)) body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var grab = root.GetComponent(type);
            if (grab == null) grab = root.AddComponent(type);
            SetProperty(grab, "throwOnDetach", false);
            SetProperty(grab, "useDynamicAttach", true);
        }

        private static void BuildTestScene(GameObject prefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var cam = Camera.main;
            if (cam != null)
            {
                // Anterior view. Verified in Unity: superior = +Y, anterior = -Z, patient's left = +X
                // (the Blender exporter leaves a 90 deg X rotation on PelvisRoot even with Bake Axis Conversion).
                // So the camera sits on -Z looking along +Z.
                cam.transform.SetPositionAndRotation(new Vector3(0f, 0f, -0.55f), Quaternion.identity);
                cam.nearClipPlane = 0.01f;
            }

            var pelvis = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            pelvis.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var inputGo = new GameObject("DesktopInput (dev only)");
            SceneManager.MoveGameObjectToScene(inputGo, scene);
            var input = inputGo.AddComponent<PelvisDesktopInput>();
            input.EditorSetup(pelvis.GetComponent<PelvisModelController>(), cam);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static Material GetOrCreateBoneMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null) return material;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            material = new Material(shader) { name = "M_PelvisBone" };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", BoneColor);
            if (material.HasProperty("_Color")) material.SetColor("_Color", BoneColor);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.3f);

            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (var t in parent.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            Debug.LogWarning("[PelVR] Group '" + name + "' not found in the FBX hierarchy.");
            return null;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void SetProperty(object target, string name, object value)
        {
            var prop = target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
            if (prop != null && prop.CanWrite) prop.SetValue(target, value);
        }
    }
}
