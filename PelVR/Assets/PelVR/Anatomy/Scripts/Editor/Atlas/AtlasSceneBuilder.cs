#if PELVR_BONE_MODEL
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PelVR.Anatomy.Explorer;
using PelVR.Anatomy.Explorer.EditorTools;
using PelVR.Anatomy.Modular;
using PelVR.UI;
using PelVR.UI.Editor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace PelVR.Anatomy.Atlas.EditorTools
{
    /// <summary>
    /// Puts the atlas (stand, book, panels, model handling) into an anatomy laboratory as one prefab. Settings assets are created once and never overwritten, so values tuned in the Inspector survive a rebuild.
    /// </summary>
    public static class AtlasSceneBuilder
    {
        const string LabScene = "Assets/PelVR/Scenes/AnatomyLab.unity";
        public const string ScenePath = "Assets/PelVR/Sandbox/Burcu/AnatomyLab_Atlas.unity";
        const string Art = "Assets/PelVR/Art/Atlas";
        const string Data = "Assets/PelVR/Anatomy/Data/Atlas";
        const string BookPrefab = Art + "/PelVR_AtlasBook.prefab";
        const string GhostPath = "Assets/PelVR/Anatomy/Materials/M_PelVR_BoneRegion_Ghost.mat";
        const string KeyboardPath = "Assets/Prefabs/UI/PelVR_VirtualKeyboard.prefab";
        const string RootName = "PelVR_Atlas";
        const string AtlasPrefab = "Assets/PelVR/Prefabs/PelVR_Atlas.prefab";

        // Measures of Atlas_BookStand.fbx and Atlas_Book.fbx (metres, degrees).
        const float StandTilt = 20f, BoardHeight = 0.0799f, BoardThickness = 0.014f, LedgeInset = 0.012f, BookGap = 0.0027f;

        [MenuItem("PelVR/Atlas/2 - Build Atlas Sandbox Scene", priority = 91)]
        static void BuildFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
        }

        /// <summary>The atlas test room: a fresh copy of the shared laboratory, with the atlas put in if the laboratory doesn't have it yet.</summary>
        public static void Build()
        {
            if (File.Exists(ScenePath)) File.Copy(LabScene, ScenePath, true); // keeps the scene's GUID
            else if (!AssetDatabase.CopyAsset(LabScene, ScenePath)) throw new IOException("Could not copy " + LabScene);
            AssetDatabase.ImportAsset(ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Install(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("PelVR/Atlas/4 - Install In Open Laboratory", priority = 93)]
        static void InstallFromMenu()
        {
            Install(UnityEngine.SceneManagement.SceneManager.GetActiveScene()); // not saved: look at it first
        }

        /// <summary>Batch: puts the atlas into the shared laboratory and saves it.</summary>
        public static void InstallInLab()
        {
            var scene = EditorSceneManager.OpenScene(LabScene, OpenSceneMode.Single);
            Install(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            EditorApplication.Exit(0);
        }

        /// <summary>
        /// Puts the atlas into a laboratory: one PelVR_Atlas prefab, the components that let the room's own model be shared, and the
        /// take-apart buttons. Nothing of the room is moved, replaced or removed. Running it again only fills in what is missing,
        /// for example after the laboratory's own builder has made the lab root anew.
        /// </summary>
        public static void Install(UnityEngine.SceneManagement.Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var lab = roots.First(g => g.name == "PelVR_Lab").transform;
            var environment = roots.First(g => g.name == "Environment").transform;
            var adapter = lab.GetComponentInChildren<BoneModelAdapter>(true);
            var shared = ShareModel(adapter);
            var table = environment.GetComponentsInChildren<Transform>(true).First(t => t.name == "LabTable").GetComponentInChildren<Collider>().bounds;

            var root = roots.FirstOrDefault(g => g.name == RootName);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AtlasPrefab);
            if (root == null && prefab != null) root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            if (root == null) root = CreateAtlas(table);
            Connect(root, shared, lab, environment, table);
            if (prefab == null)
            {
                UIKitBuilder.EnsureFolder(Path.GetDirectoryName(AtlasPrefab).Replace('\\', '/'));
                PrefabUtility.SaveAsPrefabAssetAndConnect(root, AtlasPrefab, InteractionMode.AutomatedAction);
                Connect(root, shared, lab, environment, table); // what belongs to the room is not part of the prefab
            }
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"PelVR atlas installed in {scene.path}.");
        }

        /// <summary>The room's one model gets an owner system and its parts; its own scripts stay as they are.</summary>
        static SharedAnatomyModel ShareModel(BoneModelAdapter adapter)
        {
            var model = adapter.gameObject;
            T Get<T>() where T : Component => model.TryGetComponent<T>(out var there) ? there : model.AddComponent<T>();
            if (!model.TryGetComponent<AnatomyModelSource>(out _)) Set(model.AddComponent<AnatomyModelSource>(), ("resourcePath", AtlasModelBuilder.ResourcePath));
            if (!model.TryGetComponent<ModularAnatomyController>(out var parts))
            {
                parts = model.AddComponent<ModularAnatomyController>();
                Set(parts, ("returnSeconds", 0.35f), ("fitDistance", 0.035f), ("fitAngle", 25f));
            }
            if (Object.FindAnyObjectByType<ModularControlButtons>(FindObjectsInactive.Include) == null) Modular.EditorTools.ModularAnatomyBuilder.AddButtons(parts);
            var shared = Get<SharedAnatomyModel>();
            Get<ClassroomModelClient>().Configure(new Behaviour[] { adapter });
            Get<AnatomyModelPresenter>().Configure(Asset<ModelManipulationSettings>("ModelManipulationSettings", null));
            Get<AnatomyModelGrabber>().enabled = false;
            return shared;
        }

        /// <summary>Everything of the atlas that doesn't depend on a room, for the prefab.</summary>
        static GameObject CreateAtlas(Bounds table)
        {
            var settings = Asset<AtlasSettings>("AtlasSettings", null);
            var layout = Asset<AtlasLayout>("AtlasLayout_ImmersiveLab", null);
            AddMissing(layout);
            var kit = Asset<AtlasUIKit>("AtlasUIKit", null);
            AddMissing(kit);
            var book = BuildBookPrefab(settings);
            if (AssetDatabase.LoadAssetAtPath<AnatomyEducationCatalog>(AtlasSetup.CorePath) == null) AtlasSetup.UpdateCore();
            AtlasSetup.EnsureCredits();

            var root = new GameObject(RootName);
            var atlas = root.AddComponent<AnatomyAtlasController>();
            var hands = root.AddComponent<AnatomyHands>();
            var session = root.AddComponent<AtlasExplorerSession>();
            var pointer = root.AddComponent<AtlasPointer>();
            pointer.Configure(settings);
            pointer.enabled = false;
            root.AddComponent<RoomDimmer>();
            root.AddComponent<ClassroomPanels>();

            var top = Child("TableTop", root.transform);
            top.position = new Vector3(table.center.x, table.max.y, table.center.z);

            var services = Child("ExplorerServices", root.transform).gameObject;
            services.SetActive(false);
            foreach (var type in new[] { typeof(BoneAnatomyExplorer), typeof(AnatomyMeasurementSystem), typeof(AnatomyViewStateService), typeof(AnatomyMultiSelection),
                typeof(AnatomyFocusService), typeof(AnatomyLabelService), typeof(PelvimetryTool), typeof(PelvimetryAlignmentGuard), typeof(ExplorerV34Controller) })
                services.AddComponent(type);
            var overlayShader = Shader.Find("PelVR/Anatomy/Overlay");
            session.Configure(services, AssetDatabase.LoadAssetAtPath<AnatomyEducationCatalog>(AtlasSetup.CorePath),
                AssetDatabase.LoadAssetAtPath<AnatomyEducationCatalog>(EducationV1DataImporter.AssetPath), AssetDatabase.LoadAssetAtPath<Material>(GhostPath),
                Material("M_Atlas_MeasureOverlay", overlayShader, m => { m.SetColor("_Color", new Color32(0x1D, 0x5F, 0xD1, 255)); m.renderQueue = 3050; }),
                Material("M_Atlas_Landmark", overlayShader, m => { m.SetColor("_Color", new Color32(0x0B, 0x3D, 0x91, 255)); m.renderQueue = 3050; }));

            Child("Labels", root.transform).gameObject.AddComponent<AtlasLabels>().enabled = false;
            var outline = Child("SelectionContour", root.transform).gameObject.AddComponent<AtlasSelectionOutline>();
            outline.Configure(Material("M_Atlas_SelectionContour", Shader.Find("PelVR/Anatomy/SelectionOutline"), m => { }));
            outline.enabled = false;
            Child("Interface", root.transform).gameObject.AddComponent<AtlasUI>().Configure(layout, kit);

            var station = (GameObject)PrefabUtility.InstantiatePrefab(book, root.transform);
            station.transform.SetPositionAndRotation(new Vector3(table.center.x + 0.64f, table.max.y, table.min.z + 0.31f), Quaternion.Euler(0f, 30f, 0f));
            BuildPrompt(root.transform, settings, atlas, station.GetComponentInChildren<AtlasBook>(), hands);

            Renderer BookPart(string part) => station.GetComponentsInChildren<Renderer>(true).First(r => r.name == part);
            root.AddComponent<AtlasBookPages>().Configure(atlas, Asset<AtlasBookContent>("AtlasBookContent", FillBook), BookPart("FrontCover"), BookPart("LeftPages"), BookPart("RightPages"));
            root.AddComponent<AtlasPanelSwitch>().Configure(atlas);

            var keyboard = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(KeyboardPath), root.transform);
            keyboard.name = "VirtualKeyboard";
            return root;
        }

        /// <summary>The few references from the atlas to the room it stands in.</summary>
        static void Connect(GameObject root, SharedAnatomyModel shared, Transform lab, Transform environment, Bounds table)
        {
            var settings = Asset<AtlasSettings>("AtlasSettings", null);
            var book = root.GetComponentInChildren<AtlasBook>(true);
            var station = root.transform.Cast<Transform>().First(t => book.transform.IsChildOf(t));
            var top = root.transform.Find("TableTop");
            var labels = root.GetComponentInChildren<AtlasLabels>(true);
            var dimmer = root.GetComponent<RoomDimmer>();
            var classroom = root.GetComponent<ClassroomPanels>();
            var atlas = root.GetComponent<AnatomyAtlasController>();

            var fading = environment.GetComponentsInChildren<TMP_Text>().Where(t => t.name == "WhiteboardText" || t.GetComponentInParent<Canvas>() != null && t.GetComponentInParent<Canvas>().name == "WhiteboardText").ToArray();
            dimmer.Configure(new[] { environment, station }, fading); // the open book is part of the room behind the panels
            var panels = lab.GetComponentsInChildren<UIPanel>(true).Where(p => p.name.StartsWith("Lab_")).ToArray();
            var others = lab.GetComponentsInChildren<Transform>(true).Where(t => t.name == "RoomNavBar").Select(t => t.gameObject).ToArray();
            classroom.Configure(panels, others);
            labels.Configure(settings, lab.GetComponentInChildren<StructureNameTag>(true),
                Material("M_Atlas_Leader", Shader.Find("Universal Render Pipeline/Unlit"), m => m.SetColor("_BaseColor", new Color32(0xF3, 0xF0, 0xFA, 255))));
            atlas.Configure(settings, shared, root.GetComponent<AnatomyHands>(), root.GetComponent<AtlasExplorerSession>(), root.GetComponent<AtlasPointer>(), labels,
                root.GetComponentInChildren<AtlasSelectionOutline>(true), root.GetComponentInChildren<AtlasUI>(true), book, dimmer, classroom, top);
            foreach (var changed in new Object[] { dimmer, classroom, labels, atlas }) PrefabUtility.RecordPrefabInstancePropertyModifications(changed);
        }

        // ------------------------------------------------------------------ assets

        static T Asset<T>(string name, System.Action<T> fill) where T : ScriptableObject
        {
            UIKitBuilder.EnsureFolder(Data);
            string path = $"{Data}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            fill?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static void Set(Object target, params (string name, object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach (var (name, value) in values)
            {
                var p = so.FindProperty(name);
                if (value is float f) p.floatValue = f;
                else p.stringValue = (string)value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material Material(string name, Shader shader, System.Action<Material> fill)
        {
            UIKitBuilder.EnsureFolder(Art + "/Materials");
            string path = $"{Art}/Materials/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(shader);
            fill(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // Panels and icons the assets don't have yet; what is there stays as it was tuned.
        static void AddMissing(AtlasLayout layout)
        {
            void Add(string id, float yaw, float distance, float height, bool top, float width, float max = 900f, float clear = 0.12f, float giveSide = 0f, float giveUp = 0f)
            {
                if (layout.panels.Exists(p => p.id == id)) return;
                layout.panels.Add(new AtlasLayout.PanelPose { id = id, yaw = yaw, distance = distance, height = height, fromTop = top, width = width, maxHeight = max, aboveTable = clear, give = new Vector2(giveSide, giveUp) });
                EditorUtility.SetDirty(layout);
            }
            // From concept C: eyes at 1.55 m, model in the middle, panels outside its outline.
            Add("topbar", 0f, 1.01f, 0.31f, false, 0f, giveUp: 7f);
            Add("navigation", -36f, 1.12f, 0.19f, true, 0f, giveSide: -10f);
            Add("section", 0f, 0f, 0f, false, 520f, 560f); // the open part of the navigation: width and list height
            Add("card", 37f, 1.12f, 0.19f, true, 540f, 470f, giveSide: 10f);
            Add("cardtab", 34f, 1.12f, 0.15f, true, 0f, giveSide: 10f);
            Add("toolbar", 0f, 0.66f, -0.50f, false, 0f, 900f, 0.06f);
            Add("tray", 0f, 0.72f, -0.32f, false, 0f, 900f, 0.06f);
            Add("settings", 22f, 0.74f, 0.17f, true, 560f);
            Add("hint", 0f, 0.66f, -0.44f, false, 520f, 900f, 0.06f);
        }

        static void AddMissing(AtlasUIKit kit)
        {
            kit.sliderPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UIKitBuilder.SliderPath);
            kit.inputPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UIKitBuilder.InputFieldPath);
            kit.scrollPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UIKitBuilder.ScrollViewPath);
            foreach (var path in Directory.GetFiles(Art + "/Icons", "*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p))
            {
                string id = Path.GetFileNameWithoutExtension(path).Substring("Atlas_".Length);
                if (kit.GetIcon(id) != null) continue;
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true; // small in the headset
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
                kit.icons.Add(new AtlasUIKit.Icon { id = id, sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path) });
                EditorUtility.SetDirty(kit);
            }
        }

        static void FillBook(AtlasBookContent content)
        {
            content.regular = Lettering("SourceSerif4-Regular");
            content.italic = Lettering("SourceSerif4-Italic");
            content.semiBold = Lettering("SourceSerif4-SemiBold");
        }

        /// <summary>A fixed font picture with the letters of the app's languages; nothing is added at run time.</summary>
        static TMP_FontAsset Lettering(string name)
        {
            string path = $"{Art}/Fonts/{name} SDF.asset";
            var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (asset != null) return asset;
            var font = AssetDatabase.LoadAssetAtPath<Font>($"{Art}/Fonts/{name}.ttf");
            asset = TMP_FontAsset.CreateFontAsset(font, 60, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 512, AtlasPopulationMode.Dynamic, false);
            var letters = new System.Text.StringBuilder();
            for (char c = ' '; c <= '~'; c++) letters.Append(c);
            letters.Append("ÇçĞğİıÖöŞşÜüÂâÎîÛûÁáÀàÃãÉéÊêÍíÓóÔôÕõÚúªº–—‘’“”…·°");
            if (!asset.TryAddCharacters(letters.ToString(), out string missing)) Debug.LogWarning($"PelVR atlas: {name} has no {missing}");
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            asset.name = name + " SDF";
            asset.atlasTexture.name = name + " Atlas";
            asset.material.name = name + " Material";
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            return asset;
        }

        // ------------------------------------------------------------------ book and stand

        static GameObject BuildBookPrefab(AtlasSettings settings)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(BookPrefab);
            if (existing != null) return existing;
            foreach (var file in new[] { "Atlas_Book", "Atlas_BookStand" })
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath($"{Art}/Models/{file}.fbx");
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importBlendShapeNormals = ModelImporterNormals.Calculate;
                importer.isReadable = false;
                importer.SaveAndReimport();
            }
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Textures/Atlas_{n}.png");
            Material Lit(string n, Color c, float smooth, Texture2D t, bool glows = false) => Material("M_Atlas_" + n, lit, m =>
            {
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", smooth);
                if (t != null) m.SetTexture("_BaseMap", t);
                if (!glows) return;
                m.EnableKeyword("_EMISSION"); // black until the book is pointed at
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            });
            var materials = new Dictionary<string, Material>
            {
                ["Cover"] = Lit("Cover", new Color32(0x3A, 0x2B, 0x63, 255), 0.35f, null, true),
                ["CoverArt"] = Lit("CoverArt", Color.white, 0.35f, Tex("Cover"), true),
                ["Paper"] = Lit("Paper", Color.white, 0.05f, Tex("PaperEdge")),
                ["PageLeft"] = Lit("PageLeft", Color.white, 0.08f, Tex("PageL")),
                ["PageRight"] = Lit("PageRight", Color.white, 0.08f, Tex("PageR")),
                ["Ribbon"] = Lit("Ribbon", new Color32(0x8B, 0x6F, 0xD6, 255), 0.4f, null),
                ["Wood"] = Lit("StandWood", Color.white, 0.25f, Tex("StandWood")),
            };
            // Which materials a mesh uses, in submesh order (as exported).
            var slots = new Dictionary<string, string[]>
            {
                ["BackCover"] = new[] { "Cover" }, ["FrontCover"] = new[] { "Cover", "CoverArt" }, ["SpineBoard"] = new[] { "Cover" }, ["Ribbon"] = new[] { "Ribbon" },
                ["RightPages"] = new[] { "Paper", "PageRight" }, ["LeftPages"] = new[] { "Paper", "PageLeft" },
                ["LoosePage1"] = new[] { "Paper" }, ["LoosePage2"] = new[] { "Paper" }, ["LoosePage3"] = new[] { "Paper" },
            };

            var root = new GameObject("PelVR_AtlasBook");
            var stand = Child("Stand", root.transform);
            foreach (var mesh in Meshes("Atlas_BookStand")) Part(mesh, stand, materials["Wood"]);

            // The book rests on the tilted board, its lower edge against the ledge.
            var rest = Child("BookRest", root.transform);
            rest.localRotation = Quaternion.Euler(-StandTilt, 0f, 0f);
            rest.localPosition = new Vector3(0f, BoardHeight, 0f) + rest.localRotation * new Vector3(0f, BoardThickness + BookGap, LedgeInset);
            var body = Child("Book", rest);
            var front = Child("FrontHalf", body);
            front.localPosition = new Vector3(0f, 0.017f, 0f);
            var spine = Child("Spine", body);
            var pages = new List<Transform>();
            var curved = new List<SkinnedMeshRenderer>();
            var glowing = new List<Renderer>();
            foreach (var mesh in Meshes("Atlas_Book").OrderBy(m => m.name))
            {
                bool loose = mesh.name.StartsWith("LoosePage");
                var parent = mesh.name == "FrontCover" || mesh.name == "LeftPages" ? front : mesh.name == "SpineBoard" ? spine : body;
                var part = Part(mesh, parent, slots[mesh.name].Select(n => materials[n]).ToArray());
                if (loose) { part.transform.localPosition = new Vector3(0f, 0.017f, 0f); pages.Add(part.transform); part.gameObject.SetActive(false); }
                if (part is SkinnedMeshRenderer skinned) curved.Add(skinned);
                if (slots[mesh.name][0] == "Cover") glowing.Add(part);
            }
            var target = root.AddComponent<BoxCollider>();
            Object.DestroyImmediate(target);
            target = rest.gameObject.AddComponent<BoxCollider>();
            target.center = new Vector3(0f, 0.018f, 0f);
            target.size = new Vector3(0.26f, 0.04f, 0.335f);
            var book = root.AddComponent<AtlasBook>();
            book.Configure(settings, body, front, spine, pages, curved, glowing, target, -0.123f);
            book.SetOpenness(0f);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, BookPrefab);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static Transform Child(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static IEnumerable<Mesh> Meshes(string file) => AssetDatabase.LoadAllAssetsAtPath($"{Art}/Models/{file}.fbx").OfType<Mesh>();

        static Renderer Part(Mesh mesh, Transform parent, params Material[] materials)
        {
            var go = Child(mesh.name, parent).gameObject;
            Renderer renderer;
            if (mesh.blendShapeCount > 0)
            {
                var skinned = go.AddComponent<SkinnedMeshRenderer>();
                skinned.sharedMesh = mesh;
                renderer = skinned;
            }
            else
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                renderer = go.AddComponent<MeshRenderer>();
            }
            renderer.sharedMaterials = materials;
            return renderer;
        }

        // ------------------------------------------------------------------ prompt

        static void BuildPrompt(Transform root, AtlasSettings settings, AnatomyAtlasController atlas, AtlasBook book, AnatomyHands hands)
        {
            var theme = UITheme.Current;
            Vector3 above = book.transform.position + Vector3.up * 0.36f + book.transform.forward * 0.10f;
            var place = Child("BookPromptPlace", root); // a canvas doesn't keep its own position reliably when it is saved from a script
            place.SetPositionAndRotation(above, Quaternion.LookRotation(above - new Vector3(0f, 1.55f, 0.15f), Vector3.up));
            var go = UIKitBuilder.NewUI("BookPrompt", place);
            go.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            go.AddComponent<TrackedDeviceGraphicRaycaster>();
            go.AddComponent<CanvasGroup>();
            var panel = go.AddComponent<UIPanel>();
            var so = new SerializedObject(panel);
            so.FindProperty("panelId").stringValue = "AtlasBookPrompt";
            so.FindProperty("startOpen").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(620f, 112f);
            rect.localScale = Vector3.one * (theme.worldCanvasScale * 0.8f);
            var background = UIKitBuilder.NewUI("Background", go.transform);
            UIKitBuilder.Stretch(background);
            UIKitBuilder.AddImage(background, theme.panelSprite, ThemeColor.PanelBackground);

            var title = UIKitBuilder.Label(go.transform, "Title", "PelVR", TextStyle.Heading, ThemeColor.TextPrimary, TextAlignmentOptions.BottomLeft);
            UIKitBuilder.Stretch(title.gameObject, 28f, 230f, 10f, 52f);
            var subtitle = UIKitBuilder.Label(go.transform, "Subtitle", "", TextStyle.Caption, ThemeColor.AccentSoft, TextAlignmentOptions.TopLeft);
            UIKitBuilder.Stretch(subtitle.gameObject, 28f, 226f, 58f, 8f);
            subtitle.enableAutoSizing = true;
            subtitle.fontSizeMin = 16f;
            subtitle.fontSizeMax = 24f;
            subtitle.gameObject.AddComponent<AtlasLocalizedText>().Configure("book_subtitle");
            var open = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(UIKitBuilder.PrimaryButtonPath), go.transform);
            var openRect = (RectTransform)open.transform;
            openRect.anchorMin = openRect.anchorMax = new Vector2(1f, 0.5f);
            openRect.sizeDelta = new Vector2(190f, 72f);
            openRect.anchoredPosition = new Vector2(-115f, 0f);
            open.transform.Find("Label").gameObject.AddComponent<AtlasLocalizedText>().Configure("open_book");

            root.gameObject.AddComponent<AtlasBookPrompt>().Configure(settings, atlas, book, hands, panel, open.GetComponent<Button>());
        }
    }
}
#endif
