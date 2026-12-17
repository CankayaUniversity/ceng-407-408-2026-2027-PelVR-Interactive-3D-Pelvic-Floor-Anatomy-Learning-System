using System;
using UnityEditor;
using UnityEngine;

namespace PelVR.Anatomy.Explorer.EditorTools
{
    /// <summary>Import rules for the local, licence-pending PelVR_Muscles.fbx (same settings as PelVR_Bones.fbx).</summary>
    public class MusclesV1FbxPostprocessor : AssetPostprocessor
    {
        public const string FbxPath = MusclesV1DataImporter.MuscleFolder + "/PelVR_Muscles.fbx";

        public static bool IsMusclesFbx(string path) =>
            !string.IsNullOrEmpty(path) && path.Replace('\\', '/').EndsWith("/Muscles_v1/PelVR_Muscles.fbx", StringComparison.OrdinalIgnoreCase);

        private void OnPreprocessModel()
        {
            if (!IsMusclesFbx(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            if (importer.importSettingsMissing || !BonesV1FbxPostprocessor.IsConfigured(importer)) BonesV1FbxPostprocessor.Configure(importer);
        }

        private void OnPostprocessGameObjectWithUserProperties(GameObject go, string[] propNames, object[] values)
        {
            if (!IsMusclesFbx(assetPath)) return;
            var props = ExplorerUtil.GetOrAdd<FbxUserProperties>(go);
            for (int i = 0; i < propNames.Length; i++)
                props.Set(propNames[i], values[i] == null ? "" : Convert.ToString(values[i], System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
