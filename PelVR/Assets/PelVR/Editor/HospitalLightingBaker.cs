using System.Collections.Generic;
using System.Linq;
using PelVR.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PelVR.EditorTools
{
    public static class HospitalLightingBaker
    {
        const string SceneFolder = "Assets/PelVR/Scenes";
        const string SettingsPath = "Assets/PelVR/Materials/HospitalLighting.lighting";
        const string EnvironmentRoot = "Environment";

        static readonly string[] DynamicNames = { "Patient", "Receptionist", "XR Origin (XR Rig)" };

        static readonly string[] LightmappedModels = { "OakPanel_A", "OakPanel_B", "Door", "FramedPicture", "Skirting", "FeatureWall", "WallScreen", "LabWhiteboard", "ModernCeiling", "ModernFloor", "StonePanel", "WoodPanel", "Column", "TallWindow", "ModernReceptionDesk", "_Ceiling", "_Floor", "StoneWall", "WoodWall", "AccentPanel", "RoomWindow" };

        static readonly string[] FineLightModels = { "StonePanel", "WoodPanel", "StoneWall", "WoodWall", "Column", "ModernReceptionDesk" };

        [MenuItem("PelVR/Bake Hospital Lighting", priority = 2)]
        public static void BakeFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BakeAll();
            EditorUtility.DisplayDialog("PelVR", "Lighting baked for all hospital scenes.", "OK");
        }

        public static void BakeAll()
        {
            foreach (var name in SceneNames.All) BakeScene(name);
        }

        public static void BakeScene(string name)
        {
            string path = $"{SceneFolder}/{name}.unity";
            if (!System.IO.File.Exists(path)) return;
            var settings = EnsureSettings();
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Lightmapping.lightingSettings = settings;
            Prepare(scene);
            var panels = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>()).Where(c => c.enabled).ToList();
            panels.ForEach(c => c.enabled = false);
            Lightmapping.Bake();
            var room = Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Exclude).FirstOrDefault(p => p.bakedTexture != null);
            if (room != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = room.bakedTexture;
            }
            panels.ForEach(c => c.enabled = true);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static LightingSettings EnsureSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(SettingsPath);
            if (settings == null)
            {
                settings = new LightingSettings();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }
            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            settings.lightmapResolution = 14f;
            settings.lightmapPadding = 4;
            settings.lightmapMaxSize = 1024;
            settings.lightmapCompression = LightmapCompression.None;
            settings.directionalityMode = LightmapsMode.NonDirectional;
            settings.ao = true;
            settings.aoMaxDistance = 0.6f;
            settings.aoExponentIndirect = 1.2f;
            settings.aoExponentDirect = 0.4f;
            settings.maxBounces = 3;
            settings.directSampleCount = 128;
            settings.indirectSampleCount = 2048;
            settings.environmentSampleCount = 128;
            settings.filteringMode = LightingSettings.FilterMode.Advanced;
            settings.denoiserTypeDirect = LightingSettings.DenoiserType.OpenImage;
            settings.denoiserTypeIndirect = LightingSettings.DenoiserType.OpenImage;
            settings.denoiserTypeAO = LightingSettings.DenoiserType.OpenImage;
            settings.filterTypeDirect = LightingSettings.FilterType.None;
            settings.filterTypeIndirect = LightingSettings.FilterType.Gaussian;
            settings.filteringGaussianRadiusIndirect = 2;
            settings.filterTypeAO = LightingSettings.FilterType.None;
            settings.indirectScale = 1.5f;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            return settings;
        }

        static void Prepare(UnityEngine.SceneManagement.Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var environment = roots.FirstOrDefault(r => r.name == EnvironmentRoot);
            if (environment == null) return;

            foreach (var renderer in environment.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool dynamic = IsDynamic(renderer.transform, environment.transform);
                bool probeLit = HospitalAssets.IsHospitalModel(renderer) && !LightmappedModels.Any(n => renderer.name.Contains(n));
                var flags = dynamic ? 0 : StaticEditorFlags.ContributeGI | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
                if (!dynamic && !probeLit) flags |= StaticEditorFlags.BatchingStatic;
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, flags);
                if (dynamic) continue;
                renderer.scaleInLightmap = FineLightModels.Any(n => renderer.name.Contains(n)) ? 2.5f : 1f;
                renderer.receiveGI = probeLit ? ReceiveGI.LightProbes : ReceiveGI.Lightmaps;
            }

            foreach (var light in roots.SelectMany(r => r.GetComponentsInChildren<Light>(true)))
            {
                if (light.GetComponentInParent<Canvas>() != null) continue;
                if (light.type == LightType.Directional)
                {
                    light.lightmapBakeType = LightmapBakeType.Baked;
                    light.shadows = LightShadows.Soft;
                }
                else
                {
                    light.lightmapBakeType = LightmapBakeType.Baked;
                    light.shadows = LightShadows.Soft;
                    if (light.type == LightType.Point) light.shapeRadius = 0.4f;
                }
            }

            var bounds = RoomBounds(environment);
            AddProbes(environment.transform, bounds);
        }

        static bool IsDynamic(Transform t, Transform root)
        {
            for (var p = t; p != null && p != root; p = p.parent)
            {
                if (DynamicNames.Contains(p.name)) return true;
                if (p.GetComponent<Canvas>() != null) return true;
                if (p.GetComponents<MonoBehaviour>().Any(m => m != null && m.GetType().Namespace != null && m.GetType().Namespace.StartsWith("PelVR"))) return true;
            }
            return false;
        }

        static Bounds RoomBounds(GameObject environment)
        {
            var floors = environment.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name == "Floor").ToList();
            if (floors.Count == 0) return new Bounds(Vector3.zero, new Vector3(8f, 3f, 8f));
            var b = floors[0].bounds;
            foreach (var f in floors.Skip(1)) b.Encapsulate(f.bounds);
            return b;
        }

        static void AddProbes(Transform parent, Bounds floor)
        {
            var old = parent.Find("BakedProbes");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("BakedProbes");
            root.transform.SetParent(parent, false);

            var group = root.AddComponent<LightProbeGroup>();
            var positions = new List<Vector3>();
            float step = 1.5f;
            for (float x = floor.min.x + 0.4f; x <= floor.max.x - 0.4f + 0.01f; x += step)
                for (float z = floor.min.z + 0.4f; z <= floor.max.z - 0.4f + 0.01f; z += step)
                    foreach (var y in new[] { 0.3f, 1.3f, 2.4f })
                        positions.Add(new Vector3(x, y, z));
            group.probePositions = positions.ToArray();

            var probeGo = new GameObject("ReflectionProbe");
            probeGo.transform.SetParent(root.transform, false);
            probeGo.transform.position = new Vector3(floor.center.x, 1.5f, floor.center.z);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Baked;
            probe.boxProjection = true;
            probe.size = new Vector3(floor.size.x, 3.2f, floor.size.z);
            probe.center = new Vector3(0f, 0.1f, 0f);
            probe.resolution = 128;
            probe.hdr = false;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.8f, 0.79f, 0.76f);
        }
    }
}
