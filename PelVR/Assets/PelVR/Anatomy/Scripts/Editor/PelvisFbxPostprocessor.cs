using System;
using System.Collections.Generic;
using PelVR.Anatomy;
using UnityEditor;
using UnityEngine;

namespace PelVR.EditorTools
{
    /// <summary>
    /// Import rules for PelVR_Pelvis_Master.fbx (exported from the Blender master file).
    /// - First import: applies the agreed import settings (meters, baked axis conversion, imported normals).
    /// - Every import: turns the FBX custom properties written in Blender
    ///   (structure_id, display_name_en, latin_name, layer) into PelvicAnatomyStructure components.
    /// </summary>
    public class PelvisFbxPostprocessor : AssetPostprocessor
    {
        // Increment whenever a change here, or in a component type this postprocessor adds (e.g. a class rename),
        // changes the imported result. Unity then reimports models already cached in existing Library folders.
        public override uint GetVersion() => 1;

        public const string FbxFileName = "PelVR_Pelvis_Master.fbx";

        // Turkish display names (standard anatomical terms). Educational text is left for the team.
        internal static readonly Dictionary<string, string> TurkishNames = new Dictionary<string, string>
        {
            { "OsCoxa_L", "Sol kalça kemiği" },
            { "OsCoxa_R", "Sağ kalça kemiği" },
            { "Sacrum_Coccyx", "Sakrum ve koksiks" }
        };

        // Portuguese display names (Brazilian Portuguese anatomical terms).
        internal static readonly Dictionary<string, string> PortugueseNames = new Dictionary<string, string>
        {
            { "OsCoxa_L", "Osso do quadril esquerdo" },
            { "OsCoxa_R", "Osso do quadril direito" },
            { "Sacrum_Coccyx", "Sacro e cóccix" }
        };

        public static bool IsPelvisFbx(string path)
        {
            return !string.IsNullOrEmpty(path) &&
                   path.Replace('\\', '/').EndsWith("/" + FbxFileName, StringComparison.OrdinalIgnoreCase);
        }

        public static void Configure(ModelImporter importer)
        {
            // Scale: the FBX is already in meters.
            importer.globalScale = 1f;
            importer.useFileScale = true;
            // Removes the -90 deg X rotation Blender->Unity would otherwise put on the root.
            importer.bakeAxisConversion = true;
            // Keep PelvisRoot as its own GameObject.
            importer.preserveHierarchy = true;

            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.indexFormat = ModelImporterIndexFormat.Auto; // > 65k vertices per bone
            importer.isReadable = false;
            importer.addCollider = false; // colliders are added by the setup tool

            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
        }

        private void OnPreprocessModel()
        {
            if (!IsPelvisFbx(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            if (importer.importSettingsMissing) Configure(importer);
        }

        private void OnPostprocessGameObjectWithUserProperties(GameObject go, string[] propNames, object[] values)
        {
            if (!IsPelvisFbx(assetPath)) return;

            string id = null, nameEn = null, latin = null, layerName = null;
            for (int i = 0; i < propNames.Length; i++)
            {
                var value = values[i] as string;
                switch (propNames[i])
                {
                    case "structure_id": id = value; break;
                    case "display_name_en": nameEn = value; break;
                    case "latin_name": latin = value; break;
                    case "layer": layerName = value; break;
                }
            }

            // Only real anatomical structures carry a display name (group empties do not).
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(nameEn)) return;

            var layer = AnatomyLayer.Bones;
            if (!string.IsNullOrEmpty(layerName)) Enum.TryParse(layerName, true, out layer);

            TurkishNames.TryGetValue(id, out var nameTr);
            PortugueseNames.TryGetValue(id, out var namePt);

            var structure = go.GetComponent<PelvicAnatomyStructure>();
            if (structure == null) structure = go.AddComponent<PelvicAnatomyStructure>();
            structure.EditorSetMetadata(id, nameEn, nameTr, namePt, latin, layer);
        }
    }
}
