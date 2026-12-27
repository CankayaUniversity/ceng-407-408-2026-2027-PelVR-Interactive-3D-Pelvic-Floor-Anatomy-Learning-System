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

        const string CreditsPath = "Assets/Resources/" + AnatomyCredits.ResourcePath + ".asset";

        /// <summary>From the ThirdPartyAttribution files of the models. Created once; edit the asset afterwards.</summary>
        public static void EnsureCredits()
        {
            if (AssetDatabase.LoadAssetAtPath<AnatomyCredits>(CreditsPath) != null) return;
            var credits = ScriptableObject.CreateInstance<AnatomyCredits>();
            void Add(string source, string title, string creator, string link, string licence, string changes) =>
                credits.entries.Add(new AnatomyCredits.Entry { source = source, title = title, creator = creator, link = link, licence = licence, changes = changes });
            Add("3DPX-014841", "Pelvis Bone Set, Adult Female, Anatomical, Whole/Articulated", "MakerDoc20852, NIH 3D 3DPX-014841", "https://3d.nih.gov/entries/3DPX-014841",
                "CC BY-NC-SA 4.0", "Changed for PelVR: units, artifact cleanup, region data and pivots.");
            Add("Ligaments of the Female Pelvis", "Ligaments of the Female Pelvis", "University of Dundee School of Medicine",
                "https://sketchfab.com/3d-models/ligaments-of-the-female-pelvis-34f74adaf3ec4105b987f6162ed85eef",
                "CC BY 4.0", "Changed for PelVR: fitted to the bone model, simplified, region data and names added.");
            Add("Pelvic Visualiser v3", "Female Pelvic Floor Visualiser v3", "A. Talimian, H. Čechová, M. Jansová, L. Hynčík, University of West Bohemia in Pilsen", "https://doi.org/10.5281/zenodo.17423100",
                "MIT (licence of the Zenodo record)", "Changed for PelVR: units, fitted to the bone model, contact repairs, region data and names added.");
            AssetDatabase.CreateAsset(credits, CreditsPath);
            AssetDatabase.SaveAssetIfDirty(credits);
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
