using PelVR.Anatomy;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using L = PelVR.UI.Editor.LobbyBuilder;
using Lab = PelVR.UI.Editor.AnatomyLabBuilder;

namespace PelVR.UI.Editor
{
    /// <summary>
    /// Phase 5: guided learning panel in the Anatomy Laboratory (built by AnatomyLabBuilder.BuildLab) and the
    /// Assessment Room scene.
    /// </summary>
    public static class LearningBuilder
    {
        const string BonySequencePath = "Assets/Data/Seq_BonyPelvis.asset";
        const string FloorSequencePath = "Assets/Data/Seq_PelvicFloor.asset";

        static UITheme Theme => UITheme.Current;

        internal static Material TargetMaterial() =>
            L.LitMaterial("PelVR_Anatomy_Target", Theme.softCyan, 0.8f);

        // ------------------------------------------------------------------ lab guided panel

        internal static UIPanel BuildGuidedPanel(Transform lab, GameObject systems)
        {
            var panelGo = L.ScenePanel("Lab_Guided", "Guided learning", new Vector2(760f, 980f), 52f, 1.05f, -0.15f);
            Lab.Under(panelGo, lab);
            L.ConfigurePanel(panelGo, "GuidedLearning", startOpen: false, group: null);
            panelGo.GetComponent<PanelPlacement>().Configure(1.05f, 52f, -0.15f, false, false, true);
            panelGo.transform.Find("Header/Title").gameObject.AddComponent<LocalizedLabel>().Configure("lab.guided");
            var content = panelGo.transform.Find("Content");

            // Menu
            var menu = View(content, "MenuView");
            Lab.Localized(L.Text(menu, "", TextStyle.Body, ThemeColor.TextMuted), "guided.choose");
            var bony = Button(menu, UIKitBuilder.SecondaryButtonPath, "TourBony", "guided.tour.bony");
            var floor = Button(menu, UIKitBuilder.SecondaryButtonPath, "TourFloor", "guided.tour.floor");
            var find = Button(menu, UIKitBuilder.SecondaryButtonPath, "PracticeFind", "guided.find");
            var place = Button(menu, UIKitBuilder.SecondaryButtonPath, "PracticePlace", "guided.place");

            // Tour (the team's GuidedLearningPanel drives these fields)
            var tourGo = View(content, "TourView");
            var stepText = L.Text(tourGo, "", TextStyle.Caption, ThemeColor.AccentSoft);
            var title = L.Text(tourGo, "", TextStyle.Title, ThemeColor.TextPrimary);
            var latin = L.Text(tourGo, "", TextStyle.Heading, ThemeColor.AccentSoft);
            latin.fontStyle = FontStyles.Italic;
            var scroll = L.Prefab(UIKitBuilder.ScrollViewPath, tourGo, "Body");
            var body = L.Text(scroll.transform.Find("Viewport/Content"), "", TextStyle.Body, ThemeColor.TextPrimary);
            var nav = L.Row(tourGo, "StepButtons");
            var navLayout = nav.GetComponent<HorizontalLayoutGroup>();
            navLayout.spacing = 16f;
            navLayout.childForceExpandWidth = true;
            var prev = Button(nav, UIKitBuilder.SecondaryButtonPath, "Back", "guided.prev");
            var next = L.Prefab(UIKitBuilder.PrimaryButtonPath, nav, "Next");
            var tourBack = Button(tourGo, UIKitBuilder.GhostButtonPath, "BackToActivities", "guided.back");
            var tour = tourGo.gameObject.AddComponent<GuidedLearningPanel>();
            var so = new SerializedObject(tour);
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("latinText").objectReferenceValue = latin;
            so.FindProperty("bodyText").objectReferenceValue = body;
            so.FindProperty("stepIndicator").objectReferenceValue = stepText;
            so.FindProperty("backButton").objectReferenceValue = prev;
            so.FindProperty("nextButton").objectReferenceValue = next.GetComponent<Button>();
            so.FindProperty("nextButtonLabel").objectReferenceValue = next.transform.Find("Label").GetComponent<TMP_Text>();
            so.ApplyModifiedPropertiesWithoutUndo();

            // Find practice
            var findGo = View(content, "FindView");
            var identify = BuildIdentify(findGo, withHint: true);
            var findBack = Button(findGo, UIKitBuilder.GhostButtonPath, "BackToActivities", "guided.back");

            // Place practice
            var placeGo = View(content, "PlaceView");
            var placement = BuildPlacement(placeGo, UIKitBuilder.SecondaryButtonPath);
            var placeBack = Button(placeGo, UIKitBuilder.GhostButtonPath, "BackToActivities", "guided.back");

            menu.gameObject.SetActive(true);
            tourGo.gameObject.SetActive(false);
            findGo.gameObject.SetActive(false);
            placeGo.gameObject.SetActive(false);

            var panel = panelGo.GetComponent<UIPanel>();
            systems.AddComponent<GuidedLearningController>().Configure(panel, menu.gameObject, tourGo.gameObject,
                findGo.gameObject, placeGo.gameObject, tour, identify, placement, bony, floor, find, place,
                new[] { tourBack, findBack, placeBack },
                AssetDatabase.LoadAssetAtPath<LearningSequence>(BonySequencePath),
                AssetDatabase.LoadAssetAtPath<LearningSequence>(FloorSequencePath));
            return panel;
        }

        static IdentifyActivity BuildIdentify(Transform view, bool withHint)
        {
            var progress = L.Text(view, "", TextStyle.Caption, ThemeColor.AccentSoft);
            var prompt = L.Text(view, "", TextStyle.Title, ThemeColor.TextPrimary);
            var feedback = L.Text(view, "", TextStyle.Body, ThemeColor.TextPrimary);
            L.Layout(feedback.gameObject, 120f);
            Button hint = withHint ? Button(view, UIKitBuilder.SecondaryButtonPath, "Hint", "guided.hint") : null;
            var identify = view.gameObject.AddComponent<IdentifyActivity>();
            identify.Configure(progress, prompt, feedback, hint);
            return identify;
        }

        static PlacementActivity BuildPlacement(Transform view, string actionPrefab)
        {
            var instructions = L.Text(view, "", TextStyle.Body, ThemeColor.TextMuted);
            var status = L.Text(view, "", TextStyle.Heading, ThemeColor.TextPrimary);
            var feedback = L.Text(view, "", TextStyle.Body, ThemeColor.TextPrimary);
            L.Layout(feedback.gameObject, 90f);
            var action = L.Prefab(actionPrefab, view, "Action");
            var placement = view.gameObject.AddComponent<PlacementActivity>();
            placement.Configure(instructions, status, feedback, action.GetComponent<Button>(),
                action.transform.Find("Label").GetComponent<TMP_Text>());
            return placement;
        }

        // ------------------------------------------------------------------ assessment room

        [MenuItem("PelVR/Learning/Build Assessment Room", priority = 70)]
        static void BuildAssessmentRoomFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAssessmentRoom();
        }

        /// <summary>Rebuilds AssessmentRoom.unity. Built in an additive scene so open scenes and their edits are untouched.</summary>
        public static void BuildAssessmentRoom()
        {
            Lab.ImportContentSeed();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Lab.ModelPrefabPath) == null) Lab.BuildPlaceholderModel();
            Lab.EnsurePhysicsRaycasterOnUISystems();

            var previousActive = SceneManager.GetActiveScene();
            var existing = SceneManager.GetSceneByPath(L.AssessmentScenePath);
            if (existing.IsValid() && existing.isLoaded)
            {
                if (SceneManager.sceneCount == 1) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                EditorSceneManager.CloseScene(existing, true);
                previousActive = SceneManager.GetActiveScene();
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var floorGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floorGo.name = "Floor";
            floorGo.transform.localScale = new Vector3(3f, 1f, 3f);
            floorGo.GetComponent<Renderer>().sharedMaterial = L.LitMaterial("PelVR_Floor_1C2638", new Color(0.11f, 0.15f, 0.22f), 0.25f);

            L.Prefab(XRSetupBuilder.RigPrefabPath, null, "PelVR_XRRig");
            BuildAssessmentContent(null);

            EditorSceneManager.SaveScene(scene, L.AssessmentScenePath);
            if (previousActive.IsValid() && previousActive != scene)
            {
                SceneManager.SetActiveScene(previousActive);
                EditorSceneManager.CloseScene(scene, true);
            }
            L.UpdateBuildScenes();
            Debug.Log("PelVR Assessment Room built.");
        }

        /// <summary>
        /// Adds the assessment (UI systems, settings, nav bar, model, controls and panel) to the active scene under
        /// <paramref name="root"/>, or at the scene root when null. The scene provides the environment and player.
        /// </summary>
        static void BuildAssessmentContent(Transform root)
        {
            GameObject Add(GameObject go)
            {
                if (root != null) Lab.Under(go, root);
                return go;
            }

            Add(L.Prefab(XRSetupBuilder.UISystemsPrefabPath, null, "PelVR_UISystems"));
            Add(L.Prefab(L.SettingsPrefabPath, null, "Settings")).SetActive(false);
            var navBar = Add(L.Prefab(L.NavBarPrefabPath, null, "RoomNavBar"));
            navBar.GetComponent<PanelPlacement>().Configure(1.0f, -52f, -0.62f, false, false, true, 45f);

            var systems = Add(new GameObject("AssessmentSystems"));
            systems.AddComponent<AnatomySelection>();
            systems.AddComponent<AnatomyLayerController>();
            systems.AddComponent<AnatomyPlacement>().Configure(TargetMaterial());

            var model = Add(L.Prefab(Lab.ModelPrefabPath, null, "AnatomyModel"));
            model.transform.position = new Vector3(0f, L.EyeHeight - 0.4f, 0.95f);
            var viewer = model.GetComponent<AnatomyModelViewer>();

            Add(BuildAssessmentControls(viewer));
            Add(BuildAssessmentPanel(systems));
        }

        /// <summary>Adds the assessment to an existing room scene (the hospital exam room) under one root object.</summary>
        internal static void BuildAssessmentIn(Scene scene, string rootName)
        {
            Lab.ImportContentSeed();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Lab.ModelPrefabPath) == null) Lab.BuildPlaceholderModel();
            Lab.EnsurePhysicsRaycasterOnUISystems();
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == rootName) Object.DestroyImmediate(go);
            var root = new GameObject(rootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            BuildAssessmentContent(root.transform);
        }

        static GameObject BuildAssessmentControls(AnatomyModelViewer viewer)
        {
            var panel = L.ScenePanel("Assess_Controls", "Model", new Vector2(620f, 560f), -52f, 1.05f, -0.16f);
            panel.transform.Find("Header/CloseButton").gameObject.SetActive(false);
            panel.GetComponent<PanelPlacement>().Configure(1.05f, -52f, -0.16f, false, false, true);
            panel.transform.Find("Header/Title").gameObject.AddComponent<LocalizedLabel>().Configure("lab.model");
            var content = panel.transform.Find("Content");
            Lab.ControlRow(content, "Rotate", "lab.rotate", viewer, ("←", ModelControlButton.ModelAction.RotateLeft), ("→", ModelControlButton.ModelAction.RotateRight));
            Lab.ControlRow(content, "Tilt", "lab.tilt", viewer, ("↑", ModelControlButton.ModelAction.TiltUp), ("↓", ModelControlButton.ModelAction.TiltDown));
            Lab.ControlRow(content, "Zoom", "lab.zoom", viewer, ("−", ModelControlButton.ModelAction.ZoomOut), ("+", ModelControlButton.ModelAction.ZoomIn));
            var reset = L.Prefab(UIKitBuilder.SecondaryButtonPath, content, "ResetView");
            Lab.Localized(reset.transform.Find("Label").GetComponent<TMP_Text>(), "lab.reset");
            reset.AddComponent<ModelControlButton>().Configure(viewer, ModelControlButton.ModelAction.Reset);

            var languageRow = L.Row(content, "Language");
            languageRow.GetComponent<HorizontalLayoutGroup>().spacing = 16f;
            var languageLabel = L.Text(languageRow, "", TextStyle.Body, ThemeColor.TextPrimary);
            languageLabel.alignment = TextAlignmentOptions.MidlineLeft;
            Lab.Localized(languageLabel, "lab.language");
            languageLabel.GetComponent<LayoutElement>().flexibleWidth = 1f;
            var dropdown = L.Prefab(UIKitBuilder.DropdownPath, languageRow, "LanguageDropdown");
            L.SetWidth(dropdown, 260f);
            dropdown.AddComponent<LanguageDropdown>();
            return panel;
        }

        static GameObject BuildAssessmentPanel(GameObject systems)
        {
            var panelGo = L.ScenePanel("Assess_Panel", "Assessment", new Vector2(760f, 980f), 52f, 1.05f, -0.15f);
            panelGo.transform.Find("Header/CloseButton").gameObject.SetActive(false);
            panelGo.GetComponent<PanelPlacement>().Configure(1.05f, 52f, -0.15f, false, false, true);
            panelGo.transform.Find("Header/Title").gameObject.AddComponent<LocalizedLabel>().Configure("assess.title");
            var content = panelGo.transform.Find("Content");

            var intro = View(content, "IntroView");
            var introText = L.Text(intro, "", TextStyle.Body, ThemeColor.TextPrimary);
            var recordText = L.Text(intro, "", TextStyle.Body, ThemeColor.AccentSoft);
            var start = Button(intro, UIKitBuilder.PrimaryButtonPath, "Start", "assess.start");

            var findGo = View(content, "FindView");
            var identify = BuildIdentify(findGo, withHint: false);

            var placeGo = View(content, "PlaceView");
            var placement = BuildPlacement(placeGo, UIKitBuilder.PrimaryButtonPath);

            var results = View(content, "ResultsView");
            Lab.Section(results, "assess.results");
            var score = L.Text(results, "", TextStyle.Title, ThemeColor.TextPrimary);
            var scroll = L.Prefab(UIKitBuilder.ScrollViewPath, results, "Review");
            var review = L.Text(scroll.transform.Find("Viewport/Content"), "", TextStyle.Body, ThemeColor.TextPrimary);
            review.lineSpacing = 12f;
            var row = L.Row(results, "Buttons");
            var rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 16f;
            rowLayout.childForceExpandWidth = true;
            var retry = Button(row, UIKitBuilder.SecondaryButtonPath, "Retry", "assess.retry");
            var reviewLab = Button(row, UIKitBuilder.PrimaryButtonPath, "ReviewInLab", "assess.review");
            reviewLab.gameObject.AddComponent<RoomButton>().Room = Room.AnatomyLaboratory;

            findGo.gameObject.SetActive(false);
            placeGo.gameObject.SetActive(false);
            results.gameObject.SetActive(false);

            systems.AddComponent<AssessmentController>().Configure(intro.gameObject, findGo.gameObject, placeGo.gameObject,
                results.gameObject, introText, recordText, score, review, start, retry, identify, placement);
            return panelGo;
        }

        // ------------------------------------------------------------------ helpers

        static Transform View(Transform content, string name)
        {
            var view = L.Stack(content, name);
            view.GetComponent<VerticalLayoutGroup>().spacing = 16f;
            view.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
            return view;
        }

        static Button Button(Transform parent, string prefab, string name, string key)
        {
            var go = L.Prefab(prefab, parent, name);
            Lab.Localized(go.transform.Find("Label").GetComponent<TMP_Text>(), key);
            return go.GetComponent<Button>();
        }
    }
}
