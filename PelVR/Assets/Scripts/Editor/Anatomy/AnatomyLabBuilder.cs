using System;
using System.Collections.Generic;
using System.IO;
using PelVR.Anatomy;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object = UnityEngine.Object;

namespace PelVR.UI.Editor
{
    /// <summary>
    /// Phase 4: Anatomy Laboratory.
    ///  - Imports the starter content seed into one editable asset per structure (never overwrites edits).
    ///  - Builds a clearly labelled schematic placeholder model until the team's anatomical model exists.
    ///  - Adds the lab (rig, panels, model, systems) to AnatomyLearning.unity; the scene's earlier objects are
    ///    deactivated, not deleted.
    /// </summary>
    public static class AnatomyLabBuilder
    {
        const string SeedPath = "Assets/Scripts/Editor/Anatomy/anatomy_content_seed.json";
        const string ContentDir = "Assets/Data/Anatomy";
        const string DatabasePath = "Assets/Resources/PelVR/AnatomyDatabase.asset";
        const string PlaceholderPrefabPath = "Assets/Prefabs/Anatomy/PelVR_PelvisPlaceholder.prefab";
        // Burcu's bone model is shared on Google Drive (no LFS), so it may be missing: the placeholder is the fallback.
        const string BoneRigPrefabPath = "Assets/_PelVRDistribution/BonesOnly/PelVR_BoneExplorer_V3_4_Rig.prefab";
        const string BoneModelPrefabPath = "Assets/Prefabs/Anatomy/PelVR_PelvisModel.prefab";
        const string BoneModelAdapterType = "PelVR.Anatomy.BoneModelAdapter, Assembly-CSharp";
        const float BoneModelScale = 1.7f; // the model is life-size; enlarged for study like the placeholder
        static readonly string[] BoneRigDesktopParts = { "DesktopAnatomyInput", "AnatomyOrbitCamera", "BoneExplorerUI" };

        static bool BoneModelAvailable =>
            AssetDatabase.LoadAssetAtPath<GameObject>(BoneRigPrefabPath) != null && Type.GetType(BoneModelAdapterType) != null;

        /// <summary>The anatomy model the rooms use: the bone model when its package is imported, else the placeholder.</summary>
        internal static string ModelPrefabPath => BoneModelAvailable ? BoneModelPrefabPath : PlaceholderPrefabPath;
        const string LabRootName = "PelVR_Lab";
        static readonly string[] LegacyRoots = { "XR Origin (VR)", "Canvas", "EventSystem" };

        static UITheme Theme => UITheme.Current;

        // ------------------------------------------------------------------ menus

        [MenuItem("PelVR/Anatomy/Import Content Seed", priority = 60)]
        public static void ImportContentSeed()
        {
            var seed = JsonUtility.FromJson<Seed>(File.ReadAllText(SeedPath));
            UIKitBuilder.EnsureFolder(ContentDir);
            UIKitBuilder.EnsureFolder(Path.GetDirectoryName(DatabasePath).Replace('\\', '/'));

            var db = AssetDatabase.LoadAssetAtPath<AnatomyDatabase>(DatabasePath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<AnatomyDatabase>();
                AssetDatabase.CreateAsset(db, DatabasePath);
            }

            int created = 0;
            foreach (var layer in seed.layers)
            {
                if (db.layers.Exists(l => AnatomyDatabase.NormalizeId(l.id) == layer.id)) continue;
                db.layers.Add(new AnatomyDatabase.LayerInfo { id = layer.id, displayName = new LocalizedText(layer.tr, layer.en, layer.pt) });
            }

            foreach (var s in seed.structures)
            {
                string path = $"{ContentDir}/{s.id}.asset";
                var info = AssetDatabase.LoadAssetAtPath<AnatomyStructureInfo>(path);
                if (info == null)
                {
                    info = ScriptableObject.CreateInstance<AnatomyStructureInfo>();
                    info.id = s.id;
                    info.layer = s.layer;
                    info.displayName = s.name;
                    info.latinName = s.latin;
                    info.location = s.location;
                    info.function = s.function;
                    info.clinicalRelevance = s.clinical;
                    info.status = ContentStatus.Draft;
                    info.source = "Starter draft written during UI development. Check against the ESEP course material, then set Status to Reviewed.";
                    AssetDatabase.CreateAsset(info, path);
                    created++;
                }
                if (!db.structures.Contains(info)) db.structures.Add(info);
            }

            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            Debug.Log($"PelVR anatomy content: {created} structure assets created, database has {db.structures.Count} structures.");
        }

        [MenuItem("PelVR/Anatomy/Build Placeholder Model", priority = 61)]
        public static void BuildPlaceholderModel()
        {
            UIKitBuilder.EnsureFolder(Path.GetDirectoryName(PlaceholderPrefabPath).Replace('\\', '/'));
            var root = BuildPlaceholder();
            PrefabUtility.SaveAsPrefabAsset(root, PlaceholderPrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Makes sure the model prefab the rooms use exists.</summary>
        internal static void EnsureModelPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPrefabPath) != null) return;
            if (BoneModelAvailable) BuildBoneModel();
            else BuildPlaceholderModel();
        }

        /// <summary>
        /// Wraps the bone model rig for the rooms: viewer controls on the root, the rig enlarged and centred under the
        /// pivot, its desktop camera, event system, mouse input and screen UI switched off (the rooms use XR and
        /// PelVR's panels), and BoneModelAdapter connecting its regions to PelVR's selection.
        /// </summary>
        [MenuItem("PelVR/Anatomy/Build Bone Model", priority = 61)]
        public static void BuildBoneModel()
        {
            if (!BoneModelAvailable)
            {
                Debug.LogWarning("PelVR: the bone model package is not imported (or its scripts have not compiled yet).");
                return;
            }
            UIKitBuilder.EnsureFolder(Path.GetDirectoryName(BoneModelPrefabPath).Replace('\\', '/'));
            var root = new GameObject("PelVR_PelvisModel");
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(root.transform, false);
            var model = new GameObject("Model").transform;
            model.SetParent(pivot, false);
            model.localScale = Vector3.one * BoneModelScale;

            // The rig already faces its front towards -z, i.e. towards the user once the viewer turns the root to face away.
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BoneRigPrefabPath));
            rig.transform.SetParent(model, false);
            foreach (var name in new[] { "Main Camera", "EventSystem" })
            {
                var part = rig.transform.Find(name);
                if (part != null) part.gameObject.SetActive(false);
            }
            foreach (var behaviour in rig.GetComponentsInChildren<MonoBehaviour>(true))
                if (Array.IndexOf(BoneRigDesktopParts, behaviour.GetType().Name) >= 0) behaviour.enabled = false;

            // Centre the bones on the pivot so rotate and tilt turn the model about its middle.
            bool any = false;
            var bounds = new Bounds();
            foreach (var col in rig.GetComponentsInChildren<MeshCollider>(true))
            {
                if (!col.TryGetComponent<Renderer>(out var r)) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (any) rig.transform.position -= bounds.center - pivot.position;

            root.AddComponent(Type.GetType(BoneModelAdapterType));
            root.AddComponent<AnatomyModelViewer>().Configure(pivot, 0.8f, 0.12f);
            PrefabUtility.SaveAsPrefabAsset(root, BoneModelPrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("PelVR: bone model prefab built at " + BoneModelPrefabPath);
        }

        [MenuItem("PelVR/Anatomy/Build Anatomy Laboratory Scene", priority = 62)]
        static void BuildLabFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildLab();
        }

        public static void BuildLab() => BuildLabIn(LobbyBuilder.AnatomyScenePath, standalone: true);

        /// <summary>
        /// Builds the laboratory under one root in the given scene. Standalone adds its own floor and XR rig; otherwise
        /// the scene (a hospital room) provides the environment and player, and only its old EventSystem is switched off.
        /// </summary>
        internal static void BuildLabIn(string scenePath, bool standalone)
        {
            ImportContentSeed();
            EnsureModelPrefab();
            EnsurePhysicsRaycasterOnUISystems();

            // Opened additively so whatever is open in the editor (and any unsaved edits there) is left alone.
            var previousActive = SceneManager.GetActiveScene();
            var existing = SceneManager.GetSceneByPath(scenePath);
            bool wasOpen = existing.IsValid() && existing.isLoaded;
            var scene = wasOpen ? existing : EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == LabRootName) Object.DestroyImmediate(go);
                else if (Array.IndexOf(LegacyRoots, go.name) >= 0 && go.activeSelf)
                {
                    go.SetActive(false);
                    Debug.Log($"AnatomyLearning: deactivated earlier object '{go.name}' (kept in the scene).");
                }
            }

            var lab = new GameObject(LabRootName);
            SceneManager.MoveGameObjectToScene(lab, scene);
            if (standalone)
            {
                BuildEnvironment(lab.transform);
                Under(LobbyBuilder.Prefab(XRSetupBuilder.RigPrefabPath, null, "PelVR_XRRig"), lab.transform);
            }
            Under(LobbyBuilder.Prefab(XRSetupBuilder.UISystemsPrefabPath, null, "PelVR_UISystems"), lab.transform);
            var settings = LobbyBuilder.Prefab(LobbyBuilder.SettingsPrefabPath, null, "Settings");
            Under(settings, lab.transform);
            settings.SetActive(false);
            // In the lab the nav bar sits under the controls panel instead of following the user,
            // so it never covers the model.
            var navBar = LobbyBuilder.Prefab(LobbyBuilder.NavBarPrefabPath, null, "RoomNavBar");
            Under(navBar, lab.transform);
            navBar.GetComponent<PanelPlacement>().Configure(1.0f, -52f, -0.74f, false, false, true, 45f);
            AnchorToRoom(navBar);

            var systems = new GameObject("LabSystems");
            Under(systems, lab.transform);
            systems.AddComponent<AnatomySelection>();
            systems.AddComponent<AnatomyLayerController>();
            systems.AddComponent<AnatomyPlacement>().Configure(LearningBuilder.TargetMaterial());

            var model = LobbyBuilder.Prefab(ModelPrefabPath, null, "AnatomyModel");
            Under(model, lab.transform);
            model.transform.position = new Vector3(0f, LobbyBuilder.EyeHeight - 0.4f, 0.95f);
            var viewer = model.GetComponent<AnatomyModelViewer>();

            BuildNameTag(lab.transform);
            var guided = LearningBuilder.BuildGuidedPanel(lab.transform, systems);
            BuildControlsPanel(lab.transform, viewer, guided);
            var info = BuildInfoPanel(lab.transform);
            systems.AddComponent<AnatomyInfoPanel>().Configure(info.panel, info.latin, info.tr, info.en, info.pt, info.la,
                info.location, info.function, info.clinical, info.sections, info.missing, info.draft, info.scroll);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (!wasOpen && previousActive.IsValid() && previousActive != scene)
            {
                SceneManager.SetActiveScene(previousActive);
                EditorSceneManager.CloseScene(scene, true);
            }
            LobbyBuilder.UpdateBuildScenes();
            Debug.Log("PelVR Anatomy Laboratory built in AnatomyLearning.unity.");
        }

        /// <summary>
        /// Room panels keep their place around the room's content (turned by the room's facing, not where the user
        /// looked when the scene started). Set through SerializedObject so it is saved on prefab instances too.
        /// </summary>
        internal static void AnchorToRoom(GameObject panel)
        {
            var so = new SerializedObject(panel.GetComponent<PanelPlacement>());
            so.FindProperty("anchorToRoom").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ placeholder model

        enum Shape { Box, Capsule, Ellipsoid }

        static GameObject BuildPlaceholder()
        {
            var bone = LobbyBuilder.LitMaterial("PelVR_Anatomy_Bone", new Color(0.91f, 0.87f, 0.79f), 0.35f);
            var joint = LobbyBuilder.LitMaterial("PelVR_Anatomy_Joint", new Color(0.62f, 0.76f, 0.84f), 0.55f);
            var muscle = LobbyBuilder.LitMaterial("PelVR_Anatomy_Muscle", new Color(0.78f, 0.35f, 0.33f), 0.45f);
            var stand = LobbyBuilder.LitMaterial("PelVR_Anatomy_Stand", Theme.softCyan, 0.6f);

            var root = new GameObject("PelVR_PelvisPlaceholder");
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(root.transform, false);
            // Model space: +z anterior. Turned to face the user; scaled ~1.7x life size for study.
            var model = new GameObject("Model").transform;
            model.SetParent(pivot, false);
            model.localRotation = Quaternion.Euler(0f, 180f, 0f);
            model.localScale = Vector3.one * 1.7f;

            // Bones
            Piece(model, "Sacrum", "sacrum", "bones", bone, Shape.Box, new Vector3(0f, 0.02f, -0.085f), new Vector3(20f, 0f, 0f), new Vector3(0.095f, 0.11f, 0.035f));
            Piece(model, "Coccyx", "coccyx", "bones", bone, Shape.Capsule, new Vector3(0f, -0.055f, -0.088f), new Vector3(-35f, 0f, 0f), new Vector3(0.022f, 0.024f, 0.022f));
            Mirrored(model, "Ilium", "ilium", "bones", bone, Shape.Ellipsoid, new Vector3(0.10f, 0.06f, -0.035f), new Vector3(0f, 30f, -15f), new Vector3(0.02f, 0.11f, 0.13f));
            Mirrored(model, "Ischium", "ischium", "bones", bone, Shape.Capsule, new Vector3(0.065f, -0.05f, -0.005f), new Vector3(10f, 0f, 8f), new Vector3(0.035f, 0.045f, 0.035f));
            Mirrored(model, "Pubis", "pubis", "bones", bone, Shape.Capsule, new Vector3(0.04f, -0.03f, 0.055f), new Vector3(0f, 30f, 90f), new Vector3(0.026f, 0.05f, 0.026f));
            // Joints
            Piece(model, "PubicSymphysis", "pubic_symphysis", "joints", joint, Shape.Box, new Vector3(0f, -0.03f, 0.078f), Vector3.zero, new Vector3(0.014f, 0.04f, 0.024f));
            Mirrored(model, "SacroiliacJoint", "sacroiliac_joint", "joints", joint, Shape.Box, new Vector3(0.058f, 0.035f, -0.075f), new Vector3(20f, 25f, 0f), new Vector3(0.012f, 0.075f, 0.03f));
            // Pelvic floor
            Mirrored(model, "Puborectalis", "puborectalis", "pelvic_floor", muscle, Shape.Capsule, new Vector3(0.02f, -0.075f, 0.012f), new Vector3(90f, 13f, 0f), new Vector3(0.014f, 0.045f, 0.014f));
            Piece(model, "Puborectalis_Sling", "puborectalis", "pelvic_floor", muscle, Shape.Capsule, new Vector3(0f, -0.08f, -0.035f), new Vector3(0f, 0f, 90f), new Vector3(0.015f, 0.022f, 0.015f));
            Mirrored(model, "Pubococcygeus", "pubococcygeus", "pelvic_floor", muscle, Shape.Box, new Vector3(0.038f, -0.068f, 0f), new Vector3(-8f, 10f, 0f), new Vector3(0.018f, 0.006f, 0.12f));
            Mirrored(model, "Iliococcygeus", "iliococcygeus", "pelvic_floor", muscle, Shape.Box, new Vector3(0.07f, -0.058f, -0.035f), new Vector3(0f, 15f, 22f), new Vector3(0.05f, 0.006f, 0.085f));
            Mirrored(model, "Coccygeus", "coccygeus", "pelvic_floor", muscle, Shape.Box, new Vector3(0.04f, -0.045f, -0.075f), new Vector3(0f, -35f, 15f), new Vector3(0.05f, 0.006f, 0.03f));

            // Stand and notice move with the model placement but not with rotate/zoom.
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "Stand";
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.transform.SetParent(root.transform, false);
            disc.transform.localPosition = new Vector3(0f, -0.22f, 0f);
            disc.transform.localScale = new Vector3(0.42f, 0.006f, 0.42f);
            disc.GetComponent<Renderer>().sharedMaterial = stand;

            // Lies on the front edge of the stand, tilted up towards the user, below the model.
            var notice = WorldLabel(root.transform, "PlaceholderNotice", new Vector2(900f, 48f), TextStyle.Caption, ThemeColor.TextMuted);
            notice.canvas.transform.localPosition = new Vector3(0f, -0.2f, -0.24f);
            notice.canvas.transform.localRotation = Quaternion.Euler(60f, 0f, 0f);
            notice.gameObject.AddComponent<LocalizedLabel>().Configure("lab.placeholder");

            root.AddComponent<AnatomyModelViewer>().Configure(pivot, 0.95f, 0.4f);
            return root;
        }

        static void Mirrored(Transform parent, string name, string id, string layer, Material material, Shape shape,
            Vector3 rightPosition, Vector3 rightEuler, Vector3 scale)
        {
            Piece(parent, name + "_R", id, layer, material, shape, rightPosition, rightEuler, scale);
            Piece(parent, name + "_L", id, layer, material, shape,
                new Vector3(-rightPosition.x, rightPosition.y, rightPosition.z),
                new Vector3(rightEuler.x, -rightEuler.y, -rightEuler.z), scale);
        }

        static void Piece(Transform parent, string name, string id, string layer, Material material, Shape shape,
            Vector3 position, Vector3 euler, Vector3 scale)
        {
            var type = shape == Shape.Box ? PrimitiveType.Cube : shape == Shape.Capsule ? PrimitiveType.Capsule : PrimitiveType.Sphere;
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (shape != Shape.Box)
            {
                // Sphere/capsule colliders ignore non-uniform scale and would swallow neighbouring structures.
                var mesh = go.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            go.AddComponent<AnatomyStructure>().Configure(id, layer);
        }

        // ------------------------------------------------------------------ scene parts

        static void BuildEnvironment(Transform lab)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            Under(floor, lab);
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            floor.GetComponent<Renderer>().sharedMaterial =
                LobbyBuilder.LitMaterial("PelVR_Floor_1C2638", new Color(0.11f, 0.15f, 0.22f), 0.25f);
        }

        internal static void BuildNameTag(Transform lab)
        {
            var theme = Theme;
            var tag = UIKitBuilder.NewUI("StructureNameTag", lab);
            tag.transform.localScale = Vector3.one * theme.worldCanvasScale;
            tag.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            tag.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            var group = tag.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            var rect = (RectTransform)tag.transform;
            rect.sizeDelta = new Vector2(420f, 64f);
            rect.pivot = new Vector2(0.5f, 0f);
            var fitter = tag.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var layout = tag.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(28, 28, 10, 10);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            UIKitBuilder.AddImage(tag, theme.pillSprite, ThemeColor.PanelBackgroundStrong, 0.92f).raycastTarget = false;
            var label = UIKitBuilder.Label(tag.transform, "Name", "", TextStyle.Body, ThemeColor.TextPrimary, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            tag.AddComponent<StructureNameTag>().Configure(label, group);
        }

        static void BuildControlsPanel(Transform lab, AnatomyModelViewer viewer, UIPanel guidedPanel)
        {
            var panel = LobbyBuilder.ScenePanel("Lab_Controls", "Anatomy Laboratory", new Vector2(940f, 790f), -52f, 1.05f, -0.16f);
            Under(panel, lab);
            panel.transform.Find("Header/CloseButton").gameObject.SetActive(false);
            panel.GetComponent<PanelPlacement>().Configure(1.05f, -52f, -0.16f, false, false, true);
            AnchorToRoom(panel);
            panel.transform.Find("Header/Title").gameObject.AddComponent<LocalizedLabel>().Configure("lab.title");
            var content = panel.transform.Find("Content");

            Localized(LobbyBuilder.Text(content, "", TextStyle.Body, ThemeColor.TextMuted), "lab.hint");

            var columns = LobbyBuilder.Row(content, "Columns");
            var columnsLayout = columns.GetComponent<HorizontalLayoutGroup>();
            columnsLayout.spacing = 32f;
            columnsLayout.childAlignment = TextAnchor.UpperLeft;
            columnsLayout.childForceExpandWidth = true;

            // Left column: model controls.
            var left = Column(columns, "ModelControls");
            Section(left, "lab.model");
            ControlRow(left, "Rotate", "lab.rotate", viewer, ("←", ModelControlButton.ModelAction.RotateLeft), ("→", ModelControlButton.ModelAction.RotateRight));
            ControlRow(left, "Tilt", "lab.tilt", viewer, ("↑", ModelControlButton.ModelAction.TiltUp), ("↓", ModelControlButton.ModelAction.TiltDown));
            ControlRow(left, "Zoom", "lab.zoom", viewer, ("−", ModelControlButton.ModelAction.ZoomOut), ("+", ModelControlButton.ModelAction.ZoomIn));
            var reset = LobbyBuilder.Prefab(UIKitBuilder.SecondaryButtonPath, left, "ResetView");
            Localized(reset.transform.Find("Label").GetComponent<TMP_Text>(), "lab.reset");
            reset.AddComponent<ModelControlButton>().Configure(viewer, ModelControlButton.ModelAction.Reset);

            // Right column: layers and display.
            var right = Column(columns, "LayersAndDisplay");
            Section(right, "lab.layers");
            var layerList = LobbyBuilder.Stack(right, "LayerToggles");
            var template = LobbyBuilder.Prefab(UIKitBuilder.TogglePath, layerList, "LayerToggleTemplate");
            template.SetActive(false);
            right.gameObject.AddComponent<LayerToggleList>().Configure(template.GetComponent<Toggle>(), layerList);

            Section(right, "lab.display");
            var cards = LobbyBuilder.Prefab(UIKitBuilder.TogglePath, right, "InfoCards");
            Localized(cards.transform.Find("Label").GetComponent<TMP_Text>(), "lab.infocards");
            cards.AddComponent<InfoCardsToggle>();

            var languageRow = LobbyBuilder.Row(right, "Language");
            languageRow.GetComponent<HorizontalLayoutGroup>().spacing = 16f;
            var languageLabel = LobbyBuilder.Text(languageRow, "", TextStyle.Body, ThemeColor.TextPrimary);
            languageLabel.alignment = TextAlignmentOptions.MidlineLeft;
            Localized(languageLabel, "lab.language");
            languageLabel.GetComponent<LayoutElement>().flexibleWidth = 1f;
            var dropdown = LobbyBuilder.Prefab(UIKitBuilder.DropdownPath, languageRow, "LanguageDropdown");
            LobbyBuilder.SetWidth(dropdown, 260f);
            dropdown.AddComponent<LanguageDropdown>();

            var actions = LobbyBuilder.Row(content, "Actions");
            var actionsLayout = actions.GetComponent<HorizontalLayoutGroup>();
            actionsLayout.spacing = 16f;
            actionsLayout.childForceExpandWidth = true;
            var guided = LobbyBuilder.Prefab(UIKitBuilder.PrimaryButtonPath, actions, "GuidedLearning");
            Localized(guided.transform.Find("Label").GetComponent<TMP_Text>(), "lab.guided");
            guided.AddComponent<PanelButton>().Configure(PanelButton.PanelAction.Toggle, guidedPanel);
            var ai = LobbyBuilder.Prefab(UIKitBuilder.SecondaryButtonPath, actions, "AskAI");
            Localized(ai.transform.Find("Label").GetComponent<TMP_Text>(), "lab.askai");
            ai.AddComponent<RoomButton>().Room = Room.AIQARoom;
        }

        struct InfoRefs
        {
            public UIPanel panel;
            public TMP_Text latin, tr, en, pt, la, location, function, clinical, missing;
            public GameObject sections, draft;
            public ScrollRect scroll;
        }

        static InfoRefs BuildInfoPanel(Transform lab)
        {
            var theme = Theme;
            var refs = new InfoRefs();
            var panel = LobbyBuilder.ScenePanel("Lab_Info", "Structure info", new Vector2(760f, 980f), 52f, 1.05f, -0.15f);
            Under(panel, lab);
            LobbyBuilder.ConfigurePanel(panel, "AnatomyInfo", startOpen: false, group: null);
            panel.GetComponent<PanelPlacement>().Configure(1.05f, 52f, -0.15f, false, false, true);
            AnchorToRoom(panel);
            refs.panel = panel.GetComponent<UIPanel>();
            var content = panel.transform.Find("Content");

            refs.latin = LobbyBuilder.Text(content, "", TextStyle.Heading, ThemeColor.AccentSoft);
            refs.latin.fontStyle = FontStyles.Italic;

            var draft = UIKitBuilder.NewUI("DraftNotice", content);
            UIKitBuilder.AddImage(draft, theme.controlSprite, ThemeColor.Accent, 0.16f).raycastTarget = false;
            var draftLayout = draft.AddComponent<HorizontalLayoutGroup>();
            draftLayout.padding = new RectOffset(20, 20, 10, 10);
            draftLayout.childControlWidth = draftLayout.childControlHeight = true;
            draftLayout.childForceExpandWidth = true;
            draftLayout.childForceExpandHeight = false; // otherwise the notice soaks up the card's spare height
            var draftText = LobbyBuilder.Text(draft.transform, "", TextStyle.Caption, ThemeColor.AccentSoft);
            Localized(draftText, "info.draft");
            refs.draft = draft;

            var terms = LobbyBuilder.Prefab(UIKitBuilder.CardPath, content, "Terms");
            Localized(terms.transform.Find("Heading").GetComponent<TMP_Text>(), "info.terms");
            Object.DestroyImmediate(terms.transform.Find("Body").gameObject);
            refs.tr = TermRow(terms.transform, "TR");
            refs.en = TermRow(terms.transform, "EN");
            refs.pt = TermRow(terms.transform, "PT");
            refs.la = TermRow(terms.transform, "LA");

            refs.missing = LobbyBuilder.Text(content, "", TextStyle.Body, ThemeColor.TextMuted);
            refs.missing.gameObject.SetActive(false);

            var scrollGo = LobbyBuilder.Prefab(UIKitBuilder.ScrollViewPath, content, "Sections");
            refs.sections = scrollGo;
            refs.scroll = scrollGo.GetComponent<ScrollRect>();
            var scrollContent = scrollGo.transform.Find("Viewport/Content");
            refs.location = SectionCard(scrollContent, "Location", "info.location");
            refs.function = SectionCard(scrollContent, "Function", "info.function");
            refs.clinical = SectionCard(scrollContent, "Clinical", "info.clinical");
            return refs;
        }

        // ------------------------------------------------------------------ small builders

        internal static Transform Column(Transform parent, string name)
        {
            var column = LobbyBuilder.Stack(parent, name);
            column.GetComponent<VerticalLayoutGroup>().spacing = 14f;
            var element = column.gameObject.AddComponent<LayoutElement>();
            element.flexibleWidth = 1f;
            element.minWidth = 380f;
            return column;
        }

        internal static void Section(Transform parent, string key)
        {
            var label = LobbyBuilder.Text(parent, "", TextStyle.Caption, ThemeColor.AccentSoft);
            label.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            Localized(label, key);
        }

        internal static void ControlRow(Transform parent, string name, string key, AnatomyModelViewer viewer,
            params (string glyph, ModelControlButton.ModelAction action)[] buttons)
        {
            var row = LobbyBuilder.Row(parent, name);
            row.GetComponent<HorizontalLayoutGroup>().spacing = 12f;
            var label = LobbyBuilder.Text(row, "", TextStyle.Body, ThemeColor.TextPrimary);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.GetComponent<LayoutElement>().flexibleWidth = 1f;
            Localized(label, key);
            foreach (var (glyph, action) in buttons)
            {
                var button = LobbyBuilder.Prefab(UIKitBuilder.SecondaryButtonPath, row, action.ToString());
                LobbyBuilder.SetLabel(button, glyph);
                button.transform.Find("Label").GetComponent<ThemedGraphic>().Style = TextStyle.Heading;
                LobbyBuilder.SetWidth(button, 96f);
                button.AddComponent<ModelControlButton>().Configure(viewer, action);
            }
        }

        static TMP_Text TermRow(Transform card, string tag)
        {
            var row = LobbyBuilder.Row(card, $"Term_{tag}");
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            var tagLabel = LobbyBuilder.Text(row, tag, TextStyle.Caption, ThemeColor.Accent);
            tagLabel.fontStyle = FontStyles.Bold;
            LobbyBuilder.SetWidth(tagLabel.gameObject, 48f);
            var value = LobbyBuilder.Text(row, "", TextStyle.Body, ThemeColor.TextOnSurface);
            value.GetComponent<LayoutElement>().flexibleWidth = 1f;
            return value;
        }

        static TMP_Text SectionCard(Transform parent, string name, string key)
        {
            var card = LobbyBuilder.Prefab(UIKitBuilder.CardPath, parent, name);
            Localized(card.transform.Find("Heading").GetComponent<TMP_Text>(), key);
            var body = card.transform.Find("Body").GetComponent<TMP_Text>();
            body.text = "";
            return body;
        }

        static TMP_Text WorldLabel(Transform parent, string name, Vector2 size, TextStyle style, ThemeColor color)
        {
            var go = UIKitBuilder.NewUI(name, parent);
            go.transform.localScale = Vector3.one * Theme.worldCanvasScale;
            go.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            ((RectTransform)go.transform).sizeDelta = size;
            var label = UIKitBuilder.Label(go.transform, "Text", "", style, color, TextAlignmentOptions.Center);
            UIKitBuilder.Stretch(label.gameObject);
            label.raycastTarget = false;
            return label;
        }

        internal static void Localized(TMP_Text text, string key) => text.gameObject.AddComponent<LocalizedLabel>().Configure(key);

        internal static void Under(GameObject go, Transform parent) => go.transform.SetParent(parent, true);

        internal static void EnsurePhysicsRaycasterOnUISystems()
        {
            var contents = PrefabUtility.LoadPrefabContents(XRSetupBuilder.UISystemsPrefabPath);
            if (contents.GetComponent<TrackedDevicePhysicsRaycaster>() == null)
            {
                contents.AddComponent<TrackedDevicePhysicsRaycaster>();
                PrefabUtility.SaveAsPrefabAsset(contents, XRSetupBuilder.UISystemsPrefabPath);
            }
            PrefabUtility.UnloadPrefabContents(contents);
        }

        // ------------------------------------------------------------------ seed format

        [Serializable] class Seed { public List<SeedLayer> layers; public List<SeedStructure> structures; }
        [Serializable] class SeedLayer { public string id, tr, en, pt; }
        [Serializable]
        class SeedStructure
        {
            public string id, layer, latin;
            public LocalizedText name, location, function, clinical;
        }
    }
}
