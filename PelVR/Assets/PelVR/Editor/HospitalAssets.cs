using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PelVR.EditorTools
{
    public static class HospitalAssets
    {
        public const string Root = "Assets/PelVR/Art/Hospital";
        const string ModelFolder = Root + "/Models";
        const string TextureFolder = Root + "/Textures";
        const string MaterialFolder = Root + "/Materials";
        const string Prefix = "PelVR_";

        static readonly string[] Characters = { "Patient", "Receptionist" };
        static readonly string[] MatteModels = { "CeilingLight", "CeilingVent" };

        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        public static Material Get(string name) => materials[name];

        public static Material Tiled(string name, float x, float y)
        {
            var source = Get(name);
            var scale = new Vector2(x, y);
            if (source.mainTextureScale == scale) return source;
            var tiledName = FormattableString.Invariant($"{name}_{x}x{y}");
            var path = $"{MaterialFolder}/{Prefix}{tiledName}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            }
            material.CopyPropertiesFromMaterial(source);
            material.mainTextureScale = scale;
            EditorUtility.SetDirty(material);
            return material;
        }

        public static bool IsHospitalModel(Renderer renderer)
        {
            var filter = renderer.GetComponent<MeshFilter>();
            return filter != null && filter.sharedMesh != null
                && AssetDatabase.GetAssetPath(filter.sharedMesh).StartsWith(ModelFolder);
        }

        public static void Prepare()
        {
            ImportTextures();
            BuildMaterials();
            ImportModels();
        }

        public static GameObject Place(string model, Transform parent, Vector3 position, float yaw = 0f, float stretchX = 1f)
        {
            var path = $"{ModelFolder}/{Prefix}{model}.fbx";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var holder = new GameObject(model);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = position;
            holder.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            holder.transform.localScale = new Vector3(stretchX, 1f, 1f);
            if (asset == null)
            {
                Debug.LogError($"[PelVR] Model not found: {path}");
                return holder;
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            instance.transform.SetParent(holder.transform, false);
            SetLightAnchor(holder);
            return holder;
        }

        static void SetLightAnchor(GameObject holder)
        {
            var renderers = holder.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            var anchor = new GameObject("LightAnchor").transform;
            anchor.SetParent(holder.transform, false);
            anchor.position = new Vector3(bounds.center.x, Mathf.Clamp(bounds.max.y + 0.15f, 0.6f, 1.7f), bounds.center.z) + holder.transform.forward * 0.35f;
            foreach (var renderer in renderers) renderer.probeAnchor = anchor;
        }

        public static void AddCollider(GameObject holder)
        {
            var filters = holder.GetComponentsInChildren<MeshFilter>();
            if (filters.Length == 0) return;
            var toHolder = holder.transform.worldToLocalMatrix;
            var bounds = new Bounds();
            bool first = true;
            foreach (var filter in filters)
            {
                var b = filter.sharedMesh.bounds;
                var matrix = toHolder * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                    var point = matrix.MultiplyPoint3x4(corner);
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                    else bounds.Encapsulate(point);
                }
            }
            var box = holder.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
        }

        public static void WithoutShadows(GameObject holder)
        {
            foreach (var renderer in holder.GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void ImportTextures()
        {
            foreach (var path in Files(TextureFolder, ".png", ".jpg"))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer == null) continue;
                bool normal = path.Contains("_Normal");
                bool mask = path.Contains("_MetallicSmoothness");
                bool label = path.Contains("Medical_BaseColor") || path.Contains("Atlas_BaseColor") || path.Contains("ExamLab_BaseColor") || path.Contains("BedDetails") || path.Contains("ModernPictures");
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !normal && !mask;
                importer.alphaSource = mask ? TextureImporterAlphaSource.FromInput : importer.alphaSource;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.maxTextureSize = 1024;
                importer.wrapMode = path.Contains("Medical_") || path.Contains("RoomAtlas_") || path.Contains("ModernPictures") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                var android = importer.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.maxTextureSize = 1024;
                android.format = label ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
                importer.SetPlatformTextureSettings(android);
                if (EditorUtility.IsDirty(importer)) importer.SaveAndReimport();
            }
        }

        static void ImportModels()
        {
            foreach (var path in Files(ModelFolder, ".fbx"))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                if (importer == null) continue;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.CalculateMikk;
                importer.generateSecondaryUV = false;
                importer.importAnimation = false;
                bool character = Characters.Any(n => path.EndsWith($"{Prefix}{n}.fbx"));
                bool matte = MatteModels.Any(n => path.Contains(n));
                importer.animationType = character ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
                importer.importBlendShapes = character;
                importer.importBlendShapeNormals = ModelImporterNormals.Calculate;
                importer.importCameras = false;
                importer.importLights = false;
                importer.isReadable = false;
                importer.generateMeshLods = true;
                foreach (var material in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Renderer>().SelectMany(r => r.sharedMaterials))
                {
                    if (material == null || !material.name.StartsWith(Prefix)) continue;
                    var materialName = material.name.Substring(Prefix.Length);
                    if (materialName == "Oak") materialName = "LightOak";
                    if (matte && materialName.StartsWith("RoomAtlas")) materialName = "RoomAtlasMatte";
                    if (materials.TryGetValue(materialName, out var replacement))
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), material.name), replacement);
                    else
                        Debug.LogError($"[PelVR] No material set up for {material.name} in {path}");
                }
                if (EditorUtility.IsDirty(importer)) importer.SaveAndReimport();
            }
        }

        static IEnumerable<string> Files(string folder, params string[] extensions) =>
            Directory.Exists(folder)
                ? Directory.GetFiles(folder).Where(f => extensions.Contains(Path.GetExtension(f).ToLowerInvariant())).Select(f => f.Replace('\\', '/')).ToList()
                : new List<string>();

        static void BuildMaterials()
        {
            materials.Clear();
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder(Root, "Materials");

            Textured("Oak", "Oak", ".jpg", mask: true, normal: 1f);
            Textured("RoomAtlas", "RoomAtlas", ".jpg", mask: true);
            Emissive(Textured("WindowView", "RoomAtlas", ".jpg", mask: true), "RoomAtlas_BaseColor.jpg", Color.white * 0.9f);
            Emissive(Textured("LightDiffuser", "LightDiffuser", ".jpg", smoothness: 0.4f), "LightDiffuser_BaseColor.jpg", new Color(1.35f, 1.3f, 1.22f));
            Textured("CeilingTile", "CeilingTile", ".jpg", smoothness: 0.1f, normal: 1f).mainTextureScale = new Vector2(5f, 5f);
            Textured("PaintedWall", "PaintedWall", ".jpg", smoothness: 0.28f, normal: 0.6f).mainTextureScale = new Vector2(7f, 3f);
            Textured("VinylFloor", "VinylFloor", ".jpg", mask: true, normal: 1f).mainTextureScale = new Vector2(3.5f, 3.5f);

            WithTexture(Textured("WoodOak", "Wood", ".png", smoothness: 0.45f, normal: 1f), "LightWood_BaseColor.jpg");
            Textured("WoodDark", "Wood", ".png", tint: "6A5A55", mask: true, normal: 1f);
            Textured("FabricLavender", "Fabric", ".png", smoothness: 0.12f, normal: 1f);
            Textured("FabricMauve", "Fabric", ".png", tint: "AAA3AE", smoothness: 0.12f, normal: 1f);
            Plain("PlasticWhite", "F1EEE8", 0f, 0.55f);
            Plain("MetalSatin", "C4C6C9", 1f, 0.62f);
            Plain("RubberDark", "2B2C30", 0f, 0.3f);
            Plain("TableTopSlate", "74809A", 0f, 0.62f);
            Textured("Porcelain", "Porcelain", ".png", smoothness: 0.88f);
            Textured("Plant", "Plant", ".png", smoothness: 0.42f, normal: 1f);
            Textured("Basket", "Basket", ".png", smoothness: 0.25f, normal: 1f);
            Transparent(Plain("Glass", "E4F0F2", 0f, 0.95f), 0.22f);

            SetNormal(Plain("WarmWhitePlastic", "F1EDE5", 0f, 0.55f), "MouldedGrain_Normal.png", 0.5f);
            Plain("SatinGreyMetal", "C9CBCD", 0.6f, 0.58f);
            WithTexture(Textured("OakWood", "OakWood", ".png", smoothness: 0.45f, normal: 1f), "LightWood_BaseColor.jpg");
            Plain("DarkRubber", "34363A", 0f, 0.28f);
            Textured("BedDetails", "BedDetails", ".png", smoothness: 0.45f);
            Textured("WhiteLinen", "WhiteLinen", ".png", smoothness: 0.14f, normal: 1f);
            Textured("LavenderFabric", "LavenderFabric", ".png", smoothness: 0.1f, normal: 1f).SetFloat("_Cull", 0f);

            Textured("Medical", "Medical", ".png", mask: true, normal: 0.6f);
            Emissive(Plain("LampLight", "FFFBF3", 0f, 0.7f), null, Hex("FFF7E6") * 1.4f);
            Transparent(Plain("ClearPlastic", "E7F2F8", 0f, 0.92f), 0.24f);
            Plain("MonitorScreen", "1C212B", 0f, 0.88f);

            Textured("LobbyAtlas", "LobbyAtlas", ".png", smoothness: 0.5f);
            SetNormal(Plain("PlumPanel", "5A4880", 0f, 0.32f), "PaintedWall_Normal.png", 0.6f);
            Emissive(Plain("LavenderGlow", "A884FF", 0f, 0.5f), null, Hex("A884FF") * 0.95f);
            Textured("ExamLabAtlas", "ExamLab", ".png", smoothness: 0.4f);
            Plain("PlasticLavender", "A79AC6", 0f, 0.48f);
            Plain("WhiteboardSurface", "F6F6F3", 0f, 0.8f);
            Plain("ScreenSurface", "221D35", 0f, 0.72f);
            Transparent(Plain("CabinetGlass", "E4F0F2", 0f, 0.95f), 0.1f);
            Textured("RoomAtlasMatte", "RoomAtlas", ".jpg", smoothness: 0.4f);

            Textured("WarmStone", "WarmStone", ".jpg", smoothness: 0.62f);
            SetNormal(Textured("LightOak", "LightOak", ".jpg", smoothness: 0.42f), "Oak_Normal.png", 1f);
            Textured("WhiteMarble", "WhiteMarble", ".jpg", smoothness: 0.78f);
            Textured("FloorLight", "FloorLight", ".jpg", tint: "DAD8D7", smoothness: 0.66f);
            Textured("FloorPlum", "FloorPlum", ".jpg", smoothness: 0.66f);
            Plain("CeilingWhite", "F4F2EF", 0f, 0.15f);
            var band = Plain("LightBand", "FFF9F0", 0f, 0.3f);
            Emissive(band, null, Hex("FFF9F0") * 4.6f);
            band.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            Emissive(Textured("ModernPictures", "ModernPictures", ".jpg", smoothness: 0.7f), "ModernPictures_BaseColor.jpg", Color.white * 0.55f);
            Plain("SeatPlum", "54496E", 0f, 0.42f);

            foreach (var character in Characters)
            {
                Textured($"{character}_Skin", $"{character}_Skin", ".png", smoothness: 0.4f, normal: 1f);
                Textured($"{character}_Hair", $"{character}_Hair", ".png", smoothness: 0.48f, normal: 1f);
                Textured($"{character}_Eyes", $"{character}_Eyes", ".png", smoothness: 0.88f).SetFloat("_Cull", 0f);
                Textured($"{character}_Clothes", $"{character}_Clothes", ".png", smoothness: 0.2f, normal: 1f).SetFloat("_Cull", 0f);
            }
            Textured("Patient_Blanket", "Patient_Blanket", ".png", smoothness: 0.12f, normal: 0.6f).SetFloat("_Cull", 0f);
            Plain("Patient_IVLine", "E7EFF5", 0f, 0.8f);

            foreach (var material in materials.Values) EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var color);
            return color;
        }

        static Texture2D Texture(string file)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{Prefix}{file}");
            if (texture == null) Debug.LogWarning($"[PelVR] Texture not found: {file}");
            return texture;
        }

        static Material Plain(string name, string color, float metallic, float smoothness)
        {
            var path = $"{MaterialFolder}/{Prefix}{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = Hex(color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.enableInstancing = true;
            materials[name] = material;
            return material;
        }

        static Material Textured(string name, string set, string extension, string tint = "FFFFFF", float smoothness = 1f, bool mask = false, float normal = 0f)
        {
            var material = Plain(name, tint, 0f, smoothness);
            material.mainTexture = Texture($"{set}_BaseColor{extension}");
            if (mask)
            {
                material.SetTexture("_MetallicGlossMap", Texture($"{set}_MetallicSmoothness.png"));
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (normal > 0f) SetNormal(material, $"{set}_Normal.png", normal);
            return material;
        }

        static void WithTexture(Material material, string file)
        {
            material.mainTexture = Texture(file);
            material.SetTexture("_MetallicGlossMap", null);
            material.DisableKeyword("_METALLICSPECGLOSSMAP");
        }

        static void SetNormal(Material material, string file, float strength)
        {
            material.SetTexture("_BumpMap", Texture(file));
            material.SetFloat("_BumpScale", strength);
            material.EnableKeyword("_NORMALMAP");
        }

        static void Emissive(Material material, string map, Color color)
        {
            if (map != null) material.SetTexture("_EmissionMap", Texture(map));
            material.SetColor("_EmissionColor", color);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        static void Transparent(Material material, float alpha)
        {
            var color = material.color;
            color.a = alpha;
            material.color = color;
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
    }
}
