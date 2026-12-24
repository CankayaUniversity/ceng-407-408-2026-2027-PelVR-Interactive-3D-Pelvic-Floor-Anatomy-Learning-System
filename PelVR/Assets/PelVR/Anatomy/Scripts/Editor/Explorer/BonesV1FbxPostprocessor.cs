using System;
using PelVR.Anatomy;
using UnityEditor;
using UnityEngine;

namespace PelVR.Anatomy.Explorer.EditorTools
{
    /// <summary>
    /// Import rules scoped ONLY to Assets/.../Bones_v1/PelVR_Bones.fbx. The existing PelvisFbxPostprocessor
    /// (PelVR_Pelvis_Master.fbx) is untouched and does not match this file.
    /// </summary>
    public class BonesV1FbxPostprocessor : AssetPostprocessor
    {
        // Increment whenever a change here, or in a component type this postprocessor adds (e.g. a class rename),
        // changes the imported result. Unity then reimports models already cached in existing Library folders.
        public override uint GetVersion() => 1;

        public const string FbxPath = "Assets/PelVR/Anatomy/Models/Bones_v1/PelVR_Bones.fbx";

        public static bool IsBonesFbx(string path) =>
            !string.IsNullOrEmpty(path) && path.Replace('\\', '/').EndsWith("/Bones_v1/PelVR_Bones.fbx", StringComparison.OrdinalIgnoreCase);

        /// <summary>Settings required for RegionID (uv3) preservation and region picking.</summary>
        public static void Configure(ModelImporter importer)
        {
            importer.globalScale = 1f;
            importer.useFileScale = true;          // FBX written in metres (UnitScaleFactor 100 cm) -> metres
            importer.bakeAxisConversion = true;    // same convention as the master FBX
            importer.preserveHierarchy = true;

            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.meshCompression = ModelImporterMeshCompression.Off;   // compression would quantise RegionID
            importer.generateSecondaryUV = false;  // would write lightmap UVs; RegionID lives in channel 2
            importer.isReadable = true;            // triangle -> region lookup and surface measurements read uv3/vertices
            importer.indexFormat = ModelImporterIndexFormat.Auto;
            importer.weldVertices = true;          // only merges vertices identical in ALL attributes incl. uv3
            importer.keepQuads = false;
            importer.addCollider = false;          // colliders are added by the setup tool on bone meshes only

            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
        }

        public static bool IsConfigured(ModelImporter i) =>
            i.isReadable && i.meshCompression == ModelImporterMeshCompression.Off && !i.generateSecondaryUV &&
            i.bakeAxisConversion && i.useFileScale && Mathf.Approximately(i.globalScale, 1f) && i.preserveHierarchy &&
            i.materialImportMode == ModelImporterMaterialImportMode.None && !i.addCollider;

        private void OnPreprocessModel()
        {
            if (!IsBonesFbx(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            if (importer.importSettingsMissing || !IsConfigured(importer)) Configure(importer);
        }

        private void OnPostprocessGameObjectWithUserProperties(GameObject go, string[] propNames, object[] values)
        {
            if (!IsBonesFbx(assetPath)) return;
            var props = ExplorerUtil.GetOrAdd<FbxUserProperties>(go);
            string id = null, nameEn = null, latin = null;
            for (int i = 0; i < propNames.Length; i++)
            {
                var value = values[i] == null ? "" : Convert.ToString(values[i], System.Globalization.CultureInfo.InvariantCulture);
                props.Set(propNames[i], value);
                if (propNames[i] == "structure_id") id = value;
                else if (propNames[i] == "display_name_en") nameEn = value;
                else if (propNames[i] == "latin_name") latin = value;
            }
            // Same rule as the master pipeline: only objects with structure_id AND display_name_en are anatomical structures.
            // Pivots, landmarks (LM_*), schematic markers (JM_*) and group empties never get PelvicAnatomyStructure.
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(nameEn)) return;
            var structure = ExplorerUtil.GetOrAdd<PelvicAnatomyStructure>(go);
            structure.EditorSetMetadata(id, nameEn, "", "", latin, AnatomyLayer.Bones);
        }
    }
}
