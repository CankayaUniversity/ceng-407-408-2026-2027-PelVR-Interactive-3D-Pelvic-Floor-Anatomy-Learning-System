using System;
using UnityEditor;
using UnityEngine;

namespace PelVR.Anatomy.Explorer.EditorTools
{
    /// <summary>Import rules for the SoftTissue_v1 FBX files (same settings as PelVR_Bones.fbx).</summary>
    public class SoftTissueV1FbxPostprocessor : AssetPostprocessor
    {
        public const string ModelFolder = "Assets/PelVR/Anatomy/Models/SoftTissue_v1";
        public const string LocalFolder = MusclesV1DataImporter.LocalFolder + "/SoftTissue_v1";
        public static readonly string[] SharedFbx = { ModelFolder + "/PelVR_Ligaments.fbx", ModelFolder + "/PelVR_ConnectiveTissue.fbx", ModelFolder + "/PelVR_Joints.fbx" };
        public const string LicensePendingFbx = LocalFolder + "/PelVR_SoftTissue_PV.fbx";

        public static bool IsSoftTissueFbx(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            path = path.Replace('\\', '/');
            return (path.IndexOf("/SoftTissue_v1/", StringComparison.OrdinalIgnoreCase) >= 0 || path.IndexOf("/SoftTissue_v1_1/", StringComparison.OrdinalIgnoreCase) >= 0)
                   && path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
        }

        private void OnPreprocessModel()
        {
            if (!IsSoftTissueFbx(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            if (importer.importSettingsMissing || !BonesV1FbxPostprocessor.IsConfigured(importer)) BonesV1FbxPostprocessor.Configure(importer);
        }
    }
}
