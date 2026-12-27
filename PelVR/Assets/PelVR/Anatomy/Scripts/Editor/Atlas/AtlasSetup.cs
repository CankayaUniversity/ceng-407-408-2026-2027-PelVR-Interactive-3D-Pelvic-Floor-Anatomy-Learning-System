#if PELVR_BONE_MODEL
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PelVR.Anatomy.Explorer;
using PelVR.Anatomy.Explorer.EditorTools;
using PelVR.UI.Editor;
using UnityEditor;
using UnityEngine;

namespace PelVR.Anatomy.Atlas.EditorTools
{
    /// <summary>
    /// What the atlas needs on a computer and how to get it. The models and the education texts are not in Git: they come with the
    /// team's explorer package. Everything made from them locally is built here, with the landmarks of the package's own scene.
    /// </summary>
    public static class AtlasSetup
    {
        public const string CorePath = "Assets/PelVR/Anatomy/Data/Atlas/AtlasCore.asset";
        const string SampleScene = "Assets/_PelVRDistribution/Explorer/PelVR_AnatomyExplorer_V3_4_Sample.unity";
        const string BoneModel = "Assets/PelVR/Anatomy/Models/Bones_v1/PelVR_Bones.fbx";
        const string LocalPackage = "PelVR_AtlasLocalData_V3_4_1 (team only)";

        /// <summary>Whether something is there; if not, what is lost without it and how to get it.</summary>
        public readonly struct Item
        {
            public readonly string Name, Without, Fix;
            public readonly bool Present, Required;
            public Item(string name, bool present, bool required, string without, string fix) { Name = name; Present = present; Required = required; Without = without; Fix = fix; }
        }

        public static List<Item> Inspect()
        {
            var core = AssetDatabase.LoadAssetAtPath<AnatomyEducationCatalog>(CorePath);
            var education = AssetDatabase.LoadAssetAtPath<AnatomyEducationCatalog>(EducationV1DataImporter.AssetPath);
            var full = Resources.Load<GameObject>(FullModelLoader.ResourcePath);
            var atlas = Resources.Load<GameObject>(AtlasModelBuilder.ResourcePath);
            int landmarks = atlas != null ? atlas.GetComponentsInChildren<LandmarkMarker>(true).Length : 0;
            string prepare = "run PelVR > Atlas > 1 - Prepare Local Model";
            return new List<Item>
            {
                new Item("Atlas core data (in Git)", core != null && core.explorer.presets.Count > 0, true, "the atlas has no panels", "restore " + CorePath + " from Git"),
                new Item("Bone model", File.Exists(BoneModel), true, "the room has no anatomy model", "import the bones-only package or " + LocalPackage),
                new Item("Full model package", File.Exists(SampleScene), false, "bones only, no pelvimetry", "import " + LocalPackage),
                new Item("Education_v1 descriptions", education != null, false, "structure names without descriptions", "import " + LocalPackage),
                new Item("Full model prefab (built here)", full != null, false, "bones only, no pelvimetry", prepare),
                new Item($"Atlas model prefab with landmarks (built here, {landmarks} landmarks)", landmarks > 0, false, "no pelvimetry", prepare),
            };
        }

        [MenuItem("PelVR/Atlas/0 - Check Setup", priority = 89)]
        static void Check()
        {
            var items = Inspect();
            string report = Report(items);
            Debug.Log(report);
            EditorUtility.DisplayDialog("PelVR atlas", report, "OK");
        }

        static string Report(List<Item> items)
        {
            var text = new StringBuilder("PelVR atlas setup\n");
            foreach (var i in items)
                text.AppendLine(i.Present ? $"OK  {i.Name}" : $"{(i.Required ? "MISSING" : "Not installed")}  {i.Name}: {i.Without}. To add it, {i.Fix}.");
            text.Append(items.All(i => i.Present) ? "Everything is in place." : items.All(i => i.Present || !i.Required) ? "The atlas works, with the limits above." : "The atlas can't work yet.");
            return text.ToString();
        }

        [MenuItem("PelVR/Atlas/1 - Prepare Local Model (team only)", priority = 90)]
        public static void Prepare()
        {
            if (File.Exists(SampleScene) && Resources.Load<GameObject>(FullModelLoader.ResourcePath) == null) FullModelBuilder.Build();
            AtlasModelBuilder.Build();
            Debug.Log(Report(Inspect()));
        }

        /// <summary>Batch: prepares the local model from the imported package and reports; exit code 1 if something required is missing.</summary>
        public static void PrepareBatch()
        {
            Prepare();
            EditorApplication.Exit(Inspect().Any(i => i.Required && !i.Present) ? 1 : 0);
        }

        /// <summary>Takes interface texts, layers, presets and list order from Education_v1. No concept, description or source is copied.</summary>
        [MenuItem("PelVR/Atlas/Data/Update Atlas Core From Education Data", priority = 110)]
        public static void UpdateCore()
        {
            var education = AssetDatabase.LoadAssetAtPath<AnatomyEducationCatalog>(EducationV1DataImporter.AssetPath);
            if (education == null) { Debug.LogWarning("PelVR atlas: Education_v1 is not on this computer; the core data stays as it is."); return; }
            var core = AssetDatabase.LoadAssetAtPath<AnatomyEducationCatalog>(CorePath);
            bool created = core == null;
            if (created) core = ScriptableObject.CreateInstance<AnatomyEducationCatalog>();
            var part = Object.Instantiate(education);
            core.version = education.version + "_core";
            core.reviewStatus = education.reviewStatus;
            core.categories = part.categories;
            core.uiStrings = part.uiStrings;
            core.explorer = part.explorer;
            core.concepts.Clear();
            core.sources.Clear();
            Object.DestroyImmediate(part);
            if (created) AssetDatabase.CreateAsset(core, CorePath);
            EditorUtility.SetDirty(core);
            AssetDatabase.SaveAssetIfDirty(core);
            Debug.Log($"PelVR atlas core: {core.uiStrings.Count} texts, {core.explorer.layers.Count} layers, {core.explorer.presets.Count} presets.");
        }
    }
}
#endif
