using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PelVR.Anatomy.Explorer.EditorTools
{
    /// <summary>
    /// Several explorer builds use assets that are kept out of the repository until their licensing is
    /// reviewed (muscle geometry, soft-tissue models and data, educational content, local scenes).
    /// Menu items and batch entry points check for them first and explain what is missing instead of failing.
    /// </summary>
    public static class LocalAssetGuard
    {
        public static string[] Muscles => new[] { MusclesV1DataImporter.MuscleFolder };

        public static string[] SoftTissue => Muscles
            .Concat(new[] { SoftTissueExplorerSetup.DataFolder })
            .Concat(SoftTissueV1FbxPostprocessor.SharedFbx).ToArray();

        public static string[] Education => new[] { EducationV1DataImporter.JsonPath };

        public static string[] LearningAtlas => Muscles
            .Concat(new[] { SoftTissueExplorerSetup.DataFolder })
            .Concat(AtlasLearningExplorerSetup.SharedFbx)
            .Concat(Education).ToArray();

        public static string[] LearningAtlasScene => new[] { AtlasLearningExplorerSetup.ScenePath };

        public static string[] ExplorerV34 => Education
            .Concat(new[] { AtlasLearningExplorerSetup.DatabasePath, AtlasLearningExplorerSetup.CombinedPrefabPath }).ToArray();

        public static string[] ExplorerV34Scene => new[] { ExplorerV34Setup.ScenePath };

        public static List<string> Missing(IEnumerable<string> paths) =>
            paths.Where(p => !File.Exists(p) && !Directory.Exists(p)).ToList();

        /// <summary>True when every path exists; otherwise logs a warning (and shows a dialog in the editor UI).</summary>
        public static bool Ensure(string feature, IEnumerable<string> paths)
        {
            var missing = Missing(paths);
            if (missing.Count == 0) return true;
            string message = $"{feature} needs local assets that are not part of the repository:\n- " +
                             string.Join("\n- ", missing) +
                             "\n\nThese files are kept locally until their licensing is reviewed. " +
                             "See Assets/PelVR/Sandbox/Burcu/BoneAnatomyExplorer_README.md.";
            Debug.LogWarning("[PelVR] SKIPPED: " + message);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("PelVR – local assets missing", message, "OK");
            return false;
        }

        /// <summary>Batch entry points: skip with exit code 0 and a clear log line when local assets are absent.</summary>
        public static bool EnsureOrExit(string feature, IEnumerable<string> paths)
        {
            if (Ensure(feature, paths)) return true;
            EditorApplication.Exit(0);
            return false;
        }
    }
}
