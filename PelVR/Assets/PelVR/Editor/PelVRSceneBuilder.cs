using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using PelVR.Core;
using PelVR.Lobby;
using PelVR.Menu;
using PelVR.Rooms;
using PelVR.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PelVR.EditorTools
{
    public static class PelVRSceneBuilder
    {
        const string SceneFolder = "Assets/PelVR/Scenes";
        const string MaterialFolder = "Assets/PelVR/Materials/Greybox";
        const string XrOriginPrefabName = "XR Origin (XR Rig)";

        static readonly Color PanelColor = new Color(0.07f, 0.12f, 0.19f, 0.94f);
        static readonly Color ButtonColor = new Color(0.16f, 0.45f, 0.72f, 1f);
        static readonly Color KeyColor = new Color(0.22f, 0.29f, 0.38f, 1f);
        static readonly Color TextDark = new Color(0.1f, 0.12f, 0.15f, 1f);

        static Material floorMat, wallMat, stripeMat, woodMat, metalMat, fabricMat, scrubsMat,
            skinMat, darkMat, mattressMat, plantMat, boneMat, boardMat, whiteMat;
        static Sprite roundedSprite;

        [MenuItem("PelVR/Build Starter Scenes", priority = 0)]
        public static void BuildAll()
        {
            if (Resources.Load<TMP_Settings>("TMP Settings") == null)
            {
                EditorUtility.DisplayDialog("PelVR",
                    "TextMeshPro resources are missing.\n\nRun Window > TextMeshPro > Import TMP Essential Resources, " +
                    "then run PelVR > Build Starter Scenes again.", "OK");
                return;
            }

            var existing = SceneNames.All.Where(n => File.Exists(ScenePath(n))).ToList();
            if (existing.Count > 0 && !EditorUtility.DisplayDialog("PelVR",
                    "These scenes already exist and will be overwritten:\n\n" + string.Join("\n", existing) +
                    "\n\nContinue?", "Overwrite", "Cancel"))
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EnsureFolder(SceneFolder);
            EnsureFolder(MaterialFolder);
            LoadMaterials();
            roundedSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            BuildMainMenu();
            BuildLobby();
            BuildTreatmentRoom();
            BuildAnatomyLab();
            BuildTestRoom();
            UpdateBuildScenes();
            AssetDatabase.SaveAssets();

            EditorSceneManager.OpenScene(ScenePath(SceneNames.MainMenu));

            string message = "Built MainMenu, Lobby, TreatmentRoom, AnatomyLab and TestRoom, and added them to the build scene list.";
            if (FindXrOriginPrefab() == null)
                message += "\n\nWARNING: the XR Origin (XR Rig) prefab was not found, so each scene got a plain camera. " +
                           "Import XR Interaction Toolkit > Samples > Starter Assets and run the builder again.";
            EditorUtility.DisplayDialog("PelVR", message, "OK");
        }

        [MenuItem("PelVR/Open Main Menu Scene", priority = 20)]
        public static void OpenMainMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath(SceneNames.MainMenu));
        }

        [MenuItem("PelVR/Open Lobby Scene", priority = 21)]
        public static void OpenLobby()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath(SceneNames.Lobby));
        }

        static string ScenePath(string sceneName) => $"{SceneFolder}/{sceneName}.unity";

        static void BuildMainMenu()
        {
            var scene = NewScene();
            var env = Group("Environment", null);
            RoomShell(env, 8f, 8f, 3.2f);
            Sign("HospitalSign", env, "PelVR Teaching Hospital", new Vector3(0f, 2.6f, 3.97f), 0f, 4f, TextDark, new Vector2(7f, 0.6f));
            Plant(env, new Vector3(-3.4f, 0f, 3.4f));
            Plant(env, new Vector3(3.4f, 0f, 3.4f));

            var canvas = WorldCanvas("MainMenuUI", null, new Vector3(0f, 1.5f, 1.2f), 0f, new Vector2(900f, 640f));
            var panel = Panel("Panel", canvas.transform);
            var title = UIText("Title", panel.transform, "<b>PelVR</b>", 96f, Color.white);
            Stretch(title.gameObject, 30f, top: 30f, height: 130f);
            var subtitle = UIText("Subtitle", panel.transform,
                "Interactive 3D Pelvic Floor Anatomy Learning System", 32f, new Color(0.8f, 0.86f, 0.92f));
            Stretch(subtitle.gameObject, 30f, top: 160f, height: 60f);

            var start = UIButton("StartButton", panel.transform, "<b>Start</b>", 44f, new Vector2(420f, 110f), ButtonColor);
            var startRect = (RectTransform)start.transform;
            startRect.anchoredPosition = new Vector2(0f, -40f);
            var quit = UIButton("QuitButton", panel.transform, "Quit", 32f, new Vector2(260f, 70f), KeyColor);
            var quitRect = (RectTransform)quit.transform;
            quitRect.anchorMin = quitRect.anchorMax = new Vector2(0.5f, 0f);
            quitRect.pivot = new Vector2(0.5f, 0f);
            quitRect.anchoredPosition = new Vector2(0f, 40f);

            var menu = new GameObject("MainMenu").AddComponent<MainMenuController>();
            SetRef(menu, "startButton", start);
            SetRef(menu, "quitButton", quit);

            AddPlayer(new Vector3(0f, 0f, -1f), 0f);
            Save(scene, SceneNames.MainMenu);
        }

        static void BuildLobby()
        {
            var scene = NewScene();
            var env = Group("Environment", null);
            RoomShell(env, 10f, 10f, 3.2f);

            var reception = Group("Reception", env);
            Box("Desk", reception, new Vector3(0f, 0.55f, 2.3f), new Vector3(2.6f, 1.1f, 0.7f), woodMat);
            Box("DeskTop", reception, new Vector3(0f, 1.12f, 2.3f), new Vector3(2.7f, 0.04f, 0.8f), whiteMat);
            Box("Monitor", reception, new Vector3(0.7f, 1.35f, 2.45f), new Vector3(0.5f, 0.32f, 0.04f), darkMat);
            Sign("ReceptionSign", reception, "Reception", new Vector3(0f, 0.8f, 1.94f), 0f, 2.5f, Color.white, new Vector2(2.4f, 0.4f));
            Sign("HospitalSign", env, "PelVR Teaching Hospital", new Vector3(0f, 2.55f, 4.97f), 0f, 4f, TextDark, new Vector2(8f, 0.6f));

            var waiting = Group("WaitingArea", env);
            for (int i = 0; i < 4; i++)
                Chair(waiting, new Vector3(-4.3f, 0f, -2.2f + i * 0.65f), 90f);
            for (int i = 0; i < 3; i++)
                Chair(waiting, new Vector3(-2.2f + i * 0.65f, 0f, -4.3f), 0f);
            Box("CoffeeTable", waiting, new Vector3(-3.0f, 0.22f, -3.0f), new Vector3(0.9f, 0.44f, 0.6f), woodMat);
            Plant(waiting, new Vector3(-4.4f, 0f, 4.4f));
            Plant(waiting, new Vector3(4.4f, 0f, 4.4f));
            Plant(waiting, new Vector3(-4.4f, 0f, -4.4f));
            Sign("WaitingSign", waiting, "Waiting Room", new Vector3(-4.97f, 2.2f, -1.2f), -90f, 3f, TextDark, new Vector2(3f, 0.5f));

            var doors = Group("Doors", env);
            string[] doorNames = { "Treatment Room", "Anatomy Lab", "Exam Room" };
            for (int i = 0; i < doorNames.Length; i++)
            {
                float z = -2.5f + i * 2.5f;
                Box("Door_" + doorNames[i], doors, new Vector3(4.97f, 1.05f, z), new Vector3(0.06f, 2.1f, 1.0f), woodMat);
                Sign("DoorSign_" + doorNames[i], doors, doorNames[i], new Vector3(4.92f, 2.4f, z), 90f, 2f, TextDark, new Vector2(1.6f, 0.35f));
            }

            var receptionist = BuildReceptionist(new Vector3(0f, 0f, 3.0f), out var bubble, out var bubbleText);

            var canvas = WorldCanvas("LobbyUI", null, new Vector3(0.85f, 1.3f, 1.3f), 24f, new Vector2(820f, 620f));
            var namePanel = Panel("NamePanel", canvas.transform);
            Stretch(UIText("Title", namePanel.transform, "What's your name?", 44f, Color.white).gameObject, 20f, top: 20f, height: 70f);

            // Name field from the PelVR UI kit; selecting it opens the shared VR keyboard (PelVR_VirtualKeyboard).
            var nameField = ((GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(PelVR.UI.Editor.UIKitBuilder.InputFieldPath))).GetComponent<TMP_InputField>();
            nameField.name = "NameField";
            nameField.transform.SetParent(namePanel.transform, false);
            Stretch(nameField.gameObject, 40f, top: 100f, height: 80f);
            ((TMP_Text)nameField.placeholder).text = "Type your name";
            nameField.characterLimit = 24;
            nameField.gameObject.AddComponent<KeyboardInputBinder>();
            var keyboardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PelVR.UI.Editor.LobbyBuilder.KeyboardPrefabPath);
            if (keyboardPrefab != null) PrefabUtility.InstantiatePrefab(keyboardPrefab, scene);

            var menuPanel = Panel("MenuPanel", canvas.transform);
            var menuTitle = UIText("Title", menuPanel.transform, "What would you like to do?", 40f, Color.white);
            Stretch(menuTitle.gameObject, 20f, top: 20f, height: 80f);

            var buttonColumn = new GameObject("Options", typeof(RectTransform), typeof(VerticalLayoutGroup));
            buttonColumn.transform.SetParent(menuPanel.transform, false);
            var columnRect = (RectTransform)buttonColumn.transform;
            columnRect.sizeDelta = new Vector2(660f, 380f);
            columnRect.anchoredPosition = new Vector2(0f, -10f);
            var column = buttonColumn.GetComponent<VerticalLayoutGroup>();
            column.spacing = 18f;
            column.childAlignment = TextAnchor.MiddleCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = column.childForceExpandHeight = false;

            var testButton = UIButton("TestButton", buttonColumn.transform,
                "<b>Test</b>\n<size=65%>Check what you know with a short quiz</size>", 40f, new Vector2(640f, 110f), ButtonColor);
            var learnButton = UIButton("LearnAnatomyButton", buttonColumn.transform,
                "<b>Learn anatomy</b>\n<size=65%>Explore the pelvis and pelvic floor in 3D</size>", 40f, new Vector2(640f, 110f), ButtonColor);
            var caseButton = UIButton("CaseSimulationButton", buttonColumn.transform,
                "<b>Case simulation</b>\n<size=65%>Care for a patient in the treatment room</size>", 40f, new Vector2(640f, 110f), ButtonColor);

            var changeName = UIButton("ChangeNameButton", menuPanel.transform, "Not you? Change name", 26f, new Vector2(320f, 56f), KeyColor);
            var changeRect = (RectTransform)changeName.transform;
            changeRect.anchorMin = changeRect.anchorMax = new Vector2(0.5f, 0f);
            changeRect.pivot = new Vector2(0.5f, 0f);
            changeRect.anchoredPosition = new Vector2(0f, 20f);

            var flow = new GameObject("LobbyFlow").AddComponent<LobbyFlowController>();
            SetRef(flow, "receptionist", receptionist);
            SetRef(flow, "namePanel", namePanel);
            SetRef(flow, "nameField", nameField);
            SetRef(flow, "menuPanel", menuPanel);
            SetRef(flow, "menuTitle", menuTitle);
            SetRef(flow, "testButton", testButton);
            SetRef(flow, "learnAnatomyButton", learnButton);
            SetRef(flow, "caseSimulationButton", caseButton);
            SetRef(flow, "changeNameButton", changeName);

            AddPlayer(new Vector3(0f, 0f, -0.6f), 0f);
            Save(scene, SceneNames.Lobby);
        }

        static ReceptionistAvatar BuildReceptionist(Vector3 position, out GameObject bubble, out TMP_Text bubbleText)
        {
            var root = new GameObject("Receptionist");
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 180f, 0f));

            var body = new GameObject("PlaceholderBody (replace with a real character)").transform;
            body.SetParent(root.transform, false);
            Primitive(PrimitiveType.Capsule, "Torso", body, new Vector3(0f, 0.8f, 0f), new Vector3(0.45f, 0.8f, 0.32f), scrubsMat, false);
            Primitive(PrimitiveType.Sphere, "Head", body, new Vector3(0f, 1.72f, 0f), Vector3.one * 0.24f, skinMat, false);
            Primitive(PrimitiveType.Sphere, "EyeL", body, new Vector3(-0.05f, 1.75f, 0.11f), Vector3.one * 0.035f, darkMat, false);
            Primitive(PrimitiveType.Sphere, "EyeR", body, new Vector3(0.05f, 1.75f, 0.11f), Vector3.one * 0.035f, darkMat, false);

            var canvas = WorldCanvas("SpeechBubble", root.transform, new Vector3(0f, 2.2f, 0f), 180f, new Vector2(900f, 260f), addRaycaster: false);
            bubble = canvas.gameObject;
            var background = Panel("Background", canvas.transform, new Color(1f, 1f, 1f, 0.95f));
            Stretch(background, 0f);
            bubbleText = UIText("Text", background.transform, "", 34f, TextDark);
            Stretch(bubbleText.gameObject, 24f);

            var avatar = root.AddComponent<ReceptionistAvatar>();
            SetRef(avatar, "speechBubble", bubble);
            SetRef(avatar, "speechText", bubbleText);
            return avatar;
        }

        static void BuildTreatmentRoom()
        {
            var scene = NewScene();
            var env = Group("Environment", null);
            RoomShell(env, 7f, 7f, 3f);
            var props = Group("TreatmentRoomProps", env);

            var stretcher = Group("Stretcher", props);
            stretcher.localPosition = new Vector3(0f, 0f, 1f);
            Box("Frame", stretcher, new Vector3(0f, 0.72f, 0f), new Vector3(2.0f, 0.08f, 0.75f), metalMat);
            Box("Mattress", stretcher, new Vector3(0f, 0.83f, 0f), new Vector3(1.95f, 0.14f, 0.7f), mattressMat);
            Box("Pillow", stretcher, new Vector3(-0.75f, 0.95f, 0f), new Vector3(0.35f, 0.1f, 0.55f), whiteMat);
            foreach (var x in new[] { -0.9f, 0.9f })
                foreach (var z in new[] { -0.3f, 0.3f })
                    Primitive(PrimitiveType.Cylinder, "Leg", stretcher, new Vector3(x, 0.34f, z), new Vector3(0.05f, 0.34f, 0.05f), metalMat, false);

            Box("SideTable", props, new Vector3(1.6f, 0.4f, 1f), new Vector3(0.6f, 0.8f, 0.5f), woodMat);
            var trolley = Group("InstrumentTrolley", props);
            trolley.localPosition = new Vector3(-1.6f, 0f, 1f);
            Box("TopShelf", trolley, new Vector3(0f, 0.85f, 0f), new Vector3(0.7f, 0.03f, 0.45f), metalMat);
            Box("BottomShelf", trolley, new Vector3(0f, 0.3f, 0f), new Vector3(0.7f, 0.03f, 0.45f), metalMat);
            Box("Tray", trolley, new Vector3(0f, 0.88f, 0f), new Vector3(0.4f, 0.03f, 0.3f), whiteMat);
            Box("Cabinet", props, new Vector3(0f, 1f, 3.25f), new Vector3(2.2f, 2f, 0.45f), whiteMat);
            Primitive(PrimitiveType.Cylinder, "LampPole", props, new Vector3(1.1f, 0.9f, 2.2f), new Vector3(0.04f, 0.9f, 0.04f), metalMat, false);
            Primitive(PrimitiveType.Sphere, "LampHead", props, new Vector3(1.1f, 1.85f, 2.0f), new Vector3(0.35f, 0.12f, 0.35f), whiteMat, false);
            Sign("RoomSign", env, "Treatment Room", new Vector3(0f, 2.55f, 3.47f), 0f, 3.5f, TextDark, new Vector2(5f, 0.5f));

            RoomPanel("Treatment Room", new Vector3(-1.4f, 1.45f, -0.2f), -38f,
                "A patient case will start here. Team: build the case simulation in this scene.");
            AddPlayer(new Vector3(0f, 0f, -2f), 0f);
            Save(scene, SceneNames.TreatmentRoom);
        }

        static void BuildAnatomyLab()
        {
            var scene = NewScene();
            var env = Group("Environment", null);
            RoomShell(env, 8f, 8f, 3f);
            var props = Group("AnatomyLabProps", env);

            Box("LabTable", props, new Vector3(0f, 0.45f, 1.2f), new Vector3(2.2f, 0.9f, 1f), whiteMat);
            Primitive(PrimitiveType.Cylinder, "Pedestal", props, new Vector3(0f, 1.05f, 1.2f), new Vector3(0.3f, 0.15f, 0.3f), metalMat, true);
            Primitive(PrimitiveType.Sphere, "PelvisModelPlaceholder", props, new Vector3(0f, 1.38f, 1.2f), new Vector3(0.5f, 0.35f, 0.35f), boneMat, true);
            Sign("ModelLabel", props, "3D pelvis model goes here", new Vector3(0f, 1.8f, 1.2f), 0f, 1.5f, TextDark, new Vector2(2f, 0.3f));
            Box("Whiteboard", props, new Vector3(0f, 1.6f, 3.96f), new Vector3(3.2f, 1.4f, 0.05f), whiteMat);
            Sign("WhiteboardText", props, "Pelvis & pelvic floor\n<size=60%>bones, ligaments, muscles</size>", new Vector3(0f, 1.6f, 3.93f), 0f, 3f, TextDark, new Vector2(3f, 1.2f));
            Box("Shelf", props, new Vector3(-3.75f, 1f, 0f), new Vector3(0.45f, 2f, 2.5f), woodMat);
            Sign("RoomSign", env, "Anatomy Lab", new Vector3(0f, 2.6f, 3.97f), 0f, 3.5f, TextDark, new Vector2(5f, 0.5f));

            RoomPanel("Anatomy Lab", new Vector3(1.5f, 1.45f, -0.4f), 38f,
                "Interactive pelvis and pelvic floor models will go on the table.");
            AddPlayer(new Vector3(0f, 0f, -2.2f), 0f);
            Save(scene, SceneNames.AnatomyLab);
        }

        static void BuildTestRoom()
        {
            var scene = NewScene();
            var env = Group("Environment", null);
            RoomShell(env, 7f, 7f, 3f);
            var props = Group("TestRoomProps", env);

            Box("Desk", props, new Vector3(0f, 0.37f, -1.3f), new Vector3(1.2f, 0.74f, 0.6f), woodMat);
            Chair(props, new Vector3(0f, 0f, -1.9f), 0f);
            for (int i = 0; i < 3; i++)
            {
                Box("BackDesk" + i, props, new Vector3(-1.8f + i * 1.8f, 0.37f, 0.6f), new Vector3(1.2f, 0.74f, 0.6f), woodMat);
                Chair(props, new Vector3(-1.8f + i * 1.8f, 0f, 0f), 0f);
            }
            Box("Board", props, new Vector3(0f, 1.7f, 3.46f), new Vector3(3.4f, 1.5f, 0.05f), boardMat);
            Sign("BoardText", props, "Exam\n<size=55%>Questions will appear here</size>", new Vector3(0f, 1.7f, 3.43f), 0f, 3.5f, Color.white, new Vector2(3.2f, 1.3f));
            Sign("RoomSign", env, "Exam Room", new Vector3(0f, 2.7f, 3.47f), 0f, 3f, TextDark, new Vector2(5f, 0.4f));

            RoomPanel("Exam Room", new Vector3(1.4f, 1.45f, -0.6f), 40f,
                "The quiz (multiple choice, labelling) will run here.");
            AddPlayer(new Vector3(0f, 0f, -2.4f), 0f);
            Save(scene, SceneNames.TestRoom);
        }

        static void RoomPanel(string roomName, Vector3 position, float yaw, string note)
        {
            var canvas = WorldCanvas("RoomUI", null, position, yaw, new Vector2(700f, 420f));
            var panel = Panel("Panel", canvas.transform);
            var welcome = UIText("Welcome", panel.transform, "Welcome!", 40f, Color.white);
            Stretch(welcome.gameObject, 24f, top: 24f, height: 110f);
            var body = UIText("Note", panel.transform, note, 28f, new Color(0.8f, 0.86f, 0.92f));
            Stretch(body.gameObject, 30f, top: 145f, height: 130f);

            var back = UIButton("BackToLobbyButton", panel.transform, "Back to lobby", 32f, new Vector2(360f, 80f), ButtonColor);
            var backRect = (RectTransform)back.transform;
            backRect.anchorMin = backRect.anchorMax = new Vector2(0.5f, 0f);
            backRect.pivot = new Vector2(0.5f, 0f);
            backRect.anchoredPosition = new Vector2(0f, 28f);

            var controller = new GameObject("RoomController").AddComponent<RoomController>();
            SetString(controller, "roomDisplayName", roomName);
            SetRef(controller, "welcomeText", welcome);
            SetRef(controller, "backToLobbyButton", back);
        }

        static Scene NewScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.64f, 0.66f);
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");

            var eventSystem = new GameObject("EventSystem", typeof(EventSystem));
            if (AddComponentByName(eventSystem,
                    "UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule",
                    "UnityEngine.InputSystem.UI.InputSystemUIInputModule") == null)
                eventSystem.AddComponent<StandaloneInputModule>();

            return scene;
        }

        static void Save(Scene scene, string sceneName) => EditorSceneManager.SaveScene(scene, ScenePath(sceneName));

        static void AddPlayer(Vector3 position, float yaw)
        {
            var prefab = FindXrOriginPrefab();
            GameObject player;
            if (prefab != null)
            {
                player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            }
            else
            {
                player = new GameObject("Main Camera (no XR rig found)", typeof(Camera), typeof(AudioListener));
                player.tag = "MainCamera";
                position.y += 1.6f;
            }
            player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        }

        static GameObject FindXrOriginPrefab()
        {
            var paths = AssetDatabase.FindAssets("XR Origin t:Prefab")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileNameWithoutExtension(p) == XrOriginPrefabName)
                .OrderByDescending(p => p.Contains("XR Interaction Toolkit"))
                .ToList();
            return paths.Count > 0 ? AssetDatabase.LoadAssetAtPath<GameObject>(paths[0]) : null;
        }

        static void UpdateBuildScenes()
        {
            var ours = SceneNames.All.Select(n => new EditorBuildSettingsScene(ScenePath(n), true)).ToList();
            var others = EditorBuildSettings.scenes.Where(s => ours.All(o => o.path != s.path));
            EditorBuildSettings.scenes = ours.Concat(others).ToArray();
        }

        static Transform Group(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!keepCollider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material) =>
            Primitive(PrimitiveType.Cube, name, parent, position, size, material, true);

        static void RoomShell(Transform parent, float width, float depth, float height)
        {
            var shell = Group("RoomShell", parent);
            var floor = Box("Floor", shell, new Vector3(0f, -0.05f, 0f), new Vector3(width, 0.1f, depth), floorMat);
            MakeTeleportable(floor);

            float t = 0.2f;
            Box("Wall_Back", shell, new Vector3(0f, height / 2f, depth / 2f + t / 2f), new Vector3(width + 2 * t, height, t), wallMat);
            Box("Wall_Front", shell, new Vector3(0f, height / 2f, -depth / 2f - t / 2f), new Vector3(width + 2 * t, height, t), wallMat);
            Box("Wall_Left", shell, new Vector3(-width / 2f - t / 2f, height / 2f, 0f), new Vector3(t, height, depth), wallMat);
            Box("Wall_Right", shell, new Vector3(width / 2f + t / 2f, height / 2f, 0f), new Vector3(t, height, depth), wallMat);

            const float stripeY = 1.0f, stripeH = 0.12f, s = 0.02f;
            Primitive(PrimitiveType.Cube, "Stripe_Back", shell, new Vector3(0f, stripeY, depth / 2f - s / 2f), new Vector3(width, stripeH, s), stripeMat, false);
            Primitive(PrimitiveType.Cube, "Stripe_Front", shell, new Vector3(0f, stripeY, -depth / 2f + s / 2f), new Vector3(width, stripeH, s), stripeMat, false);
            Primitive(PrimitiveType.Cube, "Stripe_Left", shell, new Vector3(-width / 2f + s / 2f, stripeY, 0f), new Vector3(s, stripeH, depth), stripeMat, false);
            Primitive(PrimitiveType.Cube, "Stripe_Right", shell, new Vector3(width / 2f - s / 2f, stripeY, 0f), new Vector3(s, stripeH, depth), stripeMat, false);
        }

        static void Chair(Transform parent, Vector3 position, float yaw)
        {
            var chair = Group("Chair", parent);
            chair.localPosition = position;
            chair.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Box("Base", chair, new Vector3(0f, 0.21f, 0f), new Vector3(0.4f, 0.42f, 0.4f), metalMat);
            Box("Seat", chair, new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.08f, 0.5f), fabricMat);
            Box("Back", chair, new Vector3(0f, 0.72f, -0.22f), new Vector3(0.5f, 0.5f, 0.06f), fabricMat);
        }

        static void Plant(Transform parent, Vector3 position)
        {
            var plant = Group("Plant", parent);
            plant.localPosition = position;
            Primitive(PrimitiveType.Cylinder, "Pot", plant, new Vector3(0f, 0.2f, 0f), new Vector3(0.4f, 0.2f, 0.4f), whiteMat, true);
            Primitive(PrimitiveType.Sphere, "Leaves", plant, new Vector3(0f, 0.75f, 0f), new Vector3(0.6f, 0.8f, 0.6f), plantMat, false);
        }

        static void Sign(string name, Transform parent, string text, Vector3 position, float yaw, float fontSize, Color color, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = size;
        }

        static void MakeTeleportable(GameObject floor)
        {
            var area = AddComponentByName(floor,
                "UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea",
                "UnityEngine.XR.Interaction.Toolkit.TeleportationArea");
            if (area == null)
                return;

            try
            {
                var maskType = FindType("UnityEngine.XR.Interaction.Toolkit.InteractionLayerMask");
                var getMask = maskType?.GetMethod("GetMask", BindingFlags.Public | BindingFlags.Static);
                var fromInt = maskType?.GetMethod("op_Implicit", new[] { typeof(int) });
                var property = area.GetType().GetProperty("interactionLayers");
                if (getMask == null || fromInt == null || property == null)
                    return;
                int bits = (int)getMask.Invoke(null, new object[] { new[] { "Teleport" } });
                if (bits != 0)
                    property.SetValue(area, fromInt.Invoke(null, new object[] { bits }));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[PelVR] Could not set the Teleport interaction layer on the floor: " + e.Message);
            }
        }

        static Canvas WorldCanvas(string name, Transform parent, Vector3 localPosition, float yaw, Vector2 sizePx, bool addRaycaster = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;

            var rect = (RectTransform)go.transform;
            rect.sizeDelta = sizePx;
            rect.localPosition = localPosition;
            rect.localRotation = Quaternion.Euler(0f, yaw, 0f);
            rect.localScale = Vector3.one * 0.001f;

            if (addRaycaster)
            {
                AddComponentByName(go, "UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster");
                go.AddComponent<GraphicRaycaster>();
            }
            return canvas;
        }

        static GameObject Panel(string name, Transform parent, Color? color = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = roundedSprite;
            image.type = Image.Type.Sliced;
            image.color = color ?? PanelColor;
            Stretch(go, 0f);
            return go;
        }

        static TextMeshProUGUI UIText(string name, Transform parent, string text, float fontSize, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        static Button UIButton(string name, Transform parent, string label, float fontSize, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = size;

            var image = go.GetComponent<Image>();
            image.sprite = roundedSprite;
            image.type = Image.Type.Sliced;
            image.color = color;

            var button = go.GetComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(0.8f, 0.9f, 1f);
            colors.pressedColor = new Color(0.6f, 0.75f, 0.9f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
            button.colors = colors;

            var layout = go.GetComponent<LayoutElement>();
            layout.preferredWidth = size.x;
            layout.preferredHeight = size.y;

            var text = UIText("Label", go.transform, label, fontSize, Color.white);
            Stretch(text.gameObject, 6f);
            return button;
        }

        static void Stretch(GameObject go, float padding, float top = 0f, float height = 0f)
        {
            var rect = (RectTransform)go.transform;
            if (height > 0f)
            {
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.offsetMin = new Vector2(padding, -(top + height));
                rect.offsetMax = new Vector2(-padding, -top);
            }
            else
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(padding, padding);
                rect.offsetMax = new Vector2(-padding, -Mathf.Max(padding, top));
            }
        }

        static void LoadMaterials()
        {
            floorMat = Mat("Floor", new Color(0.80f, 0.83f, 0.86f));
            wallMat = Mat("Wall", new Color(0.94f, 0.95f, 0.93f));
            stripeMat = Mat("Stripe", new Color(0.18f, 0.55f, 0.62f));
            woodMat = Mat("Wood", new Color(0.62f, 0.47f, 0.33f));
            metalMat = Mat("Metal", new Color(0.70f, 0.72f, 0.75f));
            fabricMat = Mat("Fabric", new Color(0.20f, 0.45f, 0.60f));
            scrubsMat = Mat("Scrubs", new Color(0.16f, 0.55f, 0.55f));
            skinMat = Mat("Skin", new Color(0.87f, 0.70f, 0.58f));
            darkMat = Mat("Dark", new Color(0.10f, 0.10f, 0.12f));
            mattressMat = Mat("Mattress", new Color(0.78f, 0.88f, 0.95f));
            plantMat = Mat("Plant", new Color(0.25f, 0.55f, 0.30f));
            boneMat = Mat("Bone", new Color(0.93f, 0.89f, 0.80f));
            boardMat = Mat("ChalkBoard", new Color(0.15f, 0.30f, 0.25f));
            whiteMat = Mat("White", new Color(0.97f, 0.97f, 0.97f));
        }

        static Material Mat(string name, Color color)
        {
            var path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = color;
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static void SetRef(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(property);
            if (prop == null)
            {
                Debug.LogError($"[PelVR] {target.GetType().Name} has no serialized field '{property}'.");
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetString(Object target, string property, string value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(property);
            if (prop == null)
            {
                Debug.LogError($"[PelVR] {target.GetType().Name} has no serialized field '{property}'.");
                return;
            }
            prop.stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static readonly Dictionary<string, System.Type> typeCache = new Dictionary<string, System.Type>();

        static System.Type FindType(string fullName)
        {
            if (typeCache.TryGetValue(fullName, out var cached))
                return cached;
            System.Type found = null;
            foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                found = assembly.GetType(fullName, false);
                if (found != null)
                    break;
            }
            typeCache[fullName] = found;
            return found;
        }

        static Component AddComponentByName(GameObject go, params string[] typeNames)
        {
            foreach (var typeName in typeNames)
            {
                var type = FindType(typeName);
                if (type != null)
                    return go.AddComponent(type);
            }
            return null;
        }
    }
}
