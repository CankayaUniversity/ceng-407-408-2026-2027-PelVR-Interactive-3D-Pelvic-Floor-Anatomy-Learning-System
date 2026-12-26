using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace PelVR.Editor
{
    /// <summary>
    /// The bone model package is shared on Google Drive, not in Git. This turns PELVR_BONE_MODEL on when the package
    /// is imported and off when it is missing, so the project compiles either way. It lives in its own assembly so it
    /// still runs when the main scripts don't compile (for example right after the package is removed).
    /// </summary>
    [InitializeOnLoad]
    static class BoneModelDefine
    {
        const string Define = "PELVR_BONE_MODEL";
        const string PackageMarker = "Assets/PelVR/Anatomy/Scripts/Explorer/Selection/AnatomySelectionService.cs";
        static readonly NamedBuildTarget[] Targets = { NamedBuildTarget.Standalone, NamedBuildTarget.Android };

        static BoneModelDefine() => EditorApplication.delayCall += Apply;

        static void Apply()
        {
            bool present = File.Exists(PackageMarker);
            foreach (var target in Targets)
            {
                var defines = PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Where(d => d.Length > 0).ToList();
                if (defines.Contains(Define) == present) continue;
                if (present) defines.Add(Define);
                else defines.Remove(Define);
                PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines));
                Debug.Log($"PelVR: bone model package {(present ? "found" : "not found")}, {Define} {(present ? "on" : "off")} for {target.TargetName}.");
            }
        }
    }
}
