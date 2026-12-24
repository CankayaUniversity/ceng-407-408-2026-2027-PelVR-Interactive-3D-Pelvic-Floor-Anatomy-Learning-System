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
        const string TextureFolder = "Assets/PelVR/Materials/Textures";
        const string XrOriginPrefabName = "XR Origin (XR Rig)";
        const float TileSize = 0.6f;

        static readonly Color PanelColor = new Color(0.07f, 0.12f, 0.19f, 0.94f);
        static readonly Color ButtonColor = new Color(0.16f, 0.45f, 0.72f, 1f);
        static readonly Color KeyColor = new Color(0.22f, 0.29f, 0.38f, 1f);
        static readonly Color TextDark = new Color(0.1f, 0.12f, 0.15f, 1f);
        static readonly Color AccentColor = new Color(0.34f, 0.26f, 0.52f);

        static Material deskMat, wallMat, stripeMat, skirtingMat, woodMat, metalMat, fabricMat, scrubsMat, pantsMat,
            skinMat, darkMat, mattressMat, plantMat, plantDarkMat, potMat, soilMat, boneMat, boardMat, whiteMat,
            frameMat, lightPanelMat, accentMat, hairMat, eyeWhiteMat, lipsMat, rugMat, curtainMat, screenMat,
            clockFaceMat, artBlueMat, artSandMat, artCoralMat, artGreenMat, bookRedMat, bookBlueMat, bookGreenMat,
            bookYellowMat, ivBagMat, gownMat;
        static Texture2D floorTex, ceilingTex, woodTex;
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
            EnsureFolder(TextureFolder);
            LoadTextures();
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
            AccentPanel(env, new Vector3(0f, 1.95f, 3.99f), 0f, new Vector2(5.2f, 2.1f));
            Sign("HospitalSign", env, "PelVR Teaching Hospital", new Vector3(0f, 2.6f, 3.96f), 0f, 4f, Color.white, new Vector2(7f, 0.6f));
            Plant(env, new Vector3(-3.4f, 0f, 3.4f));
            Plant(env, new Vector3(3.4f, 0f, 3.4f));
            WallArt(env, "ArtLeft", new Vector3(-3.99f, 1.6f, 0.5f), 90f, new Vector2(1.2f, 0.8f), artBlueMat, artSandMat);
            WallArt(env, "ArtRight", new Vector3(3.99f, 1.6f, 0.5f), -90f, new Vector2(1.2f, 0.8f), artGreenMat, artCoralMat);
            Door(env, "EntranceDoor", new Vector3(0f, 0f, -3.98f), 0f);

            var canvas = WorldCanvas("MainMenuUI", null, new Vector3(0f, 1.5f, 1.2f), 0f, new Vector2(900f, 640f));
            var panel = Panel("Panel", canvas.transform);
            var title = UIText("Title", panel.transform, "<b>PelVR</b>", 96f, Color.white);
            Stretch(title.gameObject, 30f, top: 30f, height: 130f);
            var subtitle = UIText("Subtitle", panel.transform,
                "Interactive 3D Pelvic Floor Anatomy Learning System", 40f, new Color(0.8f, 0.86f, 0.92f));
            Stretch(subtitle.gameObject, 30f, top: 160f, height: 110f);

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
            Box("DeskBase", reception, new Vector3(0f, 0.5f, 2.35f), new Vector3(2.6f, 1.0f, 0.7f), woodMat);
            Box("DeskFront", reception, new Vector3(0f, 0.55f, 1.99f), new Vector3(2.5f, 0.7f, 0.02f), accentMat);
            Box("DeskTop", reception, new Vector3(0f, 1.02f, 2.35f), new Vector3(2.7f, 0.04f, 0.8f), whiteMat);
            Box("CounterSupport", reception, new Vector3(0f, 1.12f, 2.0f), new Vector3(2.7f, 0.18f, 0.04f), woodMat);
            Box("CounterTop", reception, new Vector3(0f, 1.22f, 1.95f), new Vector3(2.8f, 0.04f, 0.32f), whiteMat);
            Box("MonitorScreen", reception, new Vector3(0.75f, 1.42f, 2.45f), new Vector3(0.55f, 0.34f, 0.03f), darkMat);
            Box("MonitorDisplay", reception, new Vector3(0.75f, 1.42f, 2.465f), new Vector3(0.5f, 0.29f, 0.01f), screenMat);
            Box("MonitorStand", reception, new Vector3(0.75f, 1.15f, 2.47f), new Vector3(0.05f, 0.22f, 0.05f), metalMat);
            Box("MonitorFoot", reception, new Vector3(0.75f, 1.045f, 2.47f), new Vector3(0.22f, 0.01f, 0.16f), metalMat);
            Box("Keyboard", reception, new Vector3(0.75f, 1.05f, 2.7f), new Vector3(0.42f, 0.02f, 0.14f), darkMat);
            Box("Phone", reception, new Vector3(-0.8f, 1.07f, 2.55f), new Vector3(0.18f, 0.06f, 0.2f), darkMat);
            Primitive(PrimitiveType.Cylinder, "PenHolder", reception, new Vector3(-0.45f, 1.1f, 2.5f), new Vector3(0.07f, 0.06f, 0.07f), metalMat, false);
            Sign("ReceptionSign", reception, "Reception", new Vector3(0f, 0.72f, 1.975f), 0f, 2.5f, Color.white, new Vector2(2.4f, 0.4f));

            AccentPanel(env, new Vector3(0f, 1.95f, 4.99f), 0f, new Vector2(4.8f, 2.1f));
            Sign("HospitalSign", env, "PelVR Teaching Hospital", new Vector3(0.3f, 2.55f, 4.96f), 0f, 3.5f, Color.white, new Vector2(8f, 0.6f));
            MedicalCross(env, new Vector3(-2.0f, 2.55f, 4.97f), 0.4f);

            var waiting = Group("WaitingArea", env);
            Box("Rug", waiting, new Vector3(-3.2f, 0.005f, -3.0f), new Vector3(3.2f, 0.01f, 3.4f), rugMat);
            for (int i = 0; i < 4; i++)
                Chair(waiting, new Vector3(-4.3f, 0f, -2.2f + i * 0.65f), 90f);
            for (int i = 0; i < 3; i++)
                Chair(waiting, new Vector3(-2.2f + i * 0.65f, 0f, -4.3f), 0f);
            Box("CoffeeTable", waiting, new Vector3(-3.0f, 0.4f, -3.0f), new Vector3(0.9f, 0.04f, 0.6f), woodMat);
            foreach (var x in new[] { -0.4f, 0.4f })
                foreach (var z in new[] { -0.25f, 0.25f })
                    Box("TableLeg", waiting, new Vector3(-3.0f + x, 0.19f, -3.0f + z), new Vector3(0.04f, 0.38f, 0.04f), metalMat);
            Box("Magazine1", waiting, new Vector3(-3.15f, 0.43f, -3.05f), new Vector3(0.22f, 0.01f, 0.3f), artCoralMat);
            Box("Magazine2", waiting, new Vector3(-2.85f, 0.43f, -2.95f), new Vector3(0.22f, 0.01f, 0.3f), artBlueMat);
            Plant(waiting, new Vector3(-4.4f, 0f, 4.4f));
            Plant(waiting, new Vector3(4.4f, 0f, 4.4f));
            Plant(waiting, new Vector3(-4.4f, 0f, -4.4f));
            Sign("WaitingSign", waiting, "Waiting Room", new Vector3(-4.97f, 2.4f, -2.2f), -90f, 3f, TextDark, new Vector2(3f, 0.5f));
            WallArt(waiting, "ArtWaiting1", new Vector3(-4.99f, 1.55f, -1.4f), 90f, new Vector2(1.0f, 0.7f), artBlueMat, artSandMat);
            WallArt(waiting, "ArtWaiting2", new Vector3(-4.99f, 1.55f, -3.0f), 90f, new Vector2(1.0f, 0.7f), artGreenMat, artCoralMat);
            WallClock(env, new Vector3(-4.98f, 2.4f, 1.5f), 90f);

            var doors = Group("Doors", env);
            string[] doorNames = { "Treatment Room", "Anatomy Lab", "Exam Room" };
            for (int i = 0; i < doorNames.Length; i++)
            {
                float z = -2.5f + i * 2.5f;
                Door(doors, "Door_" + doorNames[i], new Vector3(4.98f, 0f, z), -90f);
                Sign("DoorSign_" + doorNames[i], doors, doorNames[i], new Vector3(4.92f, 2.45f, z), 90f, 2f, TextDark, new Vector2(1.6f, 0.35f));
            }
            Door(env, "EntranceDoor", new Vector3(2.5f, 0f, -4.98f), 0f);

            var receptionist = BuildReceptionist(new Vector3(0f, 0f, 3.0f), out var bubble, out var bubbleText);

            var canvas = WorldCanvas("LobbyUI", null, new Vector3(0.85f, 1.3f, 1.3f), 24f, new Vector2(820f, 620f));
            var namePanel = Panel("NamePanel", canvas.transform);
            Stretch(UIText("Title", namePanel.transform, "What's your name?", 54f, Color.white).gameObject, 20f, top: 20f, height: 70f);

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
            var menuTitle = UIText("Title", menuPanel.transform, "What would you like to do?", 50f, Color.white);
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

            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);

            foreach (var x in new[] { -0.09f, 0.09f })
            {
                Primitive(PrimitiveType.Capsule, "Leg", body, new Vector3(x, 0.45f, 0f), new Vector3(0.14f, 0.45f, 0.14f), pantsMat, false);
                Box("Shoe", body, new Vector3(x, 0.04f, 0.04f), new Vector3(0.11f, 0.08f, 0.24f), whiteMat).GetComponent<Collider>().enabled = false;
            }

            Primitive(PrimitiveType.Capsule, "Torso", body, new Vector3(0f, 1.2f, 0f), new Vector3(0.4f, 0.36f, 0.25f), scrubsMat, false);
            Primitive(PrimitiveType.Cylinder, "Neck", body, new Vector3(0f, 1.6f, 0f), new Vector3(0.085f, 0.05f, 0.085f), skinMat, false);
            var vNeck = Primitive(PrimitiveType.Cube, "NeckOpening", body, new Vector3(0f, 1.49f, 0.105f), new Vector3(0.09f, 0.09f, 0.02f), skinMat, false);
            vNeck.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Box("Badge", body, new Vector3(0.1f, 1.4f, 0.125f), new Vector3(0.06f, 0.04f, 0.005f), whiteMat).GetComponent<Collider>().enabled = false;
            Box("BadgeStripe", body, new Vector3(0.1f, 1.413f, 0.128f), new Vector3(0.06f, 0.012f, 0.003f), accentMat).GetComponent<Collider>().enabled = false;

            foreach (var side in new[] { -1f, 1f })
            {
                var sleeve = Primitive(PrimitiveType.Capsule, "UpperArm", body, new Vector3(0.235f * side, 1.36f, 0.02f), new Vector3(0.11f, 0.13f, 0.11f), scrubsMat, false);
                sleeve.transform.localRotation = Quaternion.Euler(0f, 0f, 12f * side);
                var upper = Primitive(PrimitiveType.Capsule, "Arm", body, new Vector3(0.25f * side, 1.24f, 0.04f), new Vector3(0.075f, 0.11f, 0.075f), skinMat, false);
                upper.transform.localRotation = Quaternion.Euler(-20f, 0f, 8f * side);
                var forearm = Primitive(PrimitiveType.Capsule, "Forearm", body, new Vector3(0.22f * side, 1.12f, 0.17f), new Vector3(0.07f, 0.13f, 0.07f), skinMat, false);
                forearm.transform.localRotation = Quaternion.Euler(80f, 0f, 0f);
                Primitive(PrimitiveType.Sphere, "Hand", body, new Vector3(0.2f * side, 1.1f, 0.31f), new Vector3(0.08f, 0.05f, 0.1f), skinMat, false);
            }

            Primitive(PrimitiveType.Sphere, "Head", body, new Vector3(0f, 1.76f, 0f), new Vector3(0.21f, 0.25f, 0.22f), skinMat, false);
            Primitive(PrimitiveType.Sphere, "Hair", body, new Vector3(0f, 1.81f, -0.035f), new Vector3(0.225f, 0.21f, 0.21f), hairMat, false);
            Primitive(PrimitiveType.Sphere, "HairBun", body, new Vector3(0f, 1.8f, -0.14f), new Vector3(0.11f, 0.11f, 0.1f), hairMat, false);
            Primitive(PrimitiveType.Sphere, "Nose", body, new Vector3(0f, 1.75f, 0.105f), new Vector3(0.03f, 0.045f, 0.03f), skinMat, false);
            Box("Mouth", body, new Vector3(0f, 1.705f, 0.097f), new Vector3(0.045f, 0.01f, 0.012f), lipsMat).GetComponent<Collider>().enabled = false;

            foreach (var x in new[] { -0.045f, 0.045f })
            {
                Primitive(PrimitiveType.Sphere, "EyeWhite", body, new Vector3(x, 1.78f, 0.094f), Vector3.one * 0.04f, eyeWhiteMat, false);
                Primitive(PrimitiveType.Sphere, "Pupil", body, new Vector3(x, 1.78f, 0.111f), Vector3.one * 0.02f, darkMat, false);
                Box("Eyebrow", body, new Vector3(x, 1.812f, 0.1f), new Vector3(0.042f, 0.008f, 0.012f), hairMat).GetComponent<Collider>().enabled = false;
                Primitive(PrimitiveType.Sphere, "Ear", body, new Vector3(x > 0 ? 0.105f : -0.105f, 1.76f, 0f), new Vector3(0.025f, 0.05f, 0.04f), skinMat, false);
            }

            var canvas = WorldCanvas("SpeechBubble", root.transform, new Vector3(0f, 2.15f, 0f), 180f, new Vector2(1400f, 420f), addRaycaster: false);
            bubble = canvas.gameObject;
            var background = Panel("Background", canvas.transform, new Color(1f, 1f, 1f, 0.97f));
            Stretch(background, 0f);
            var bubbleTmp = UIText("Text", background.transform, "", 76f, TextDark);
            bubbleTmp.enableAutoSizing = true;
            bubbleTmp.fontSizeMin = 50f;
            bubbleTmp.fontSizeMax = 76f;
            Stretch(bubbleTmp.gameObject, 28f);
            bubbleText = bubbleTmp;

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
            Box("Sheet", stretcher, new Vector3(0.3f, 0.905f, 0f), new Vector3(1.2f, 0.015f, 0.72f), curtainMat);
            foreach (var x in new[] { -0.9f, 0.9f })
                foreach (var z in new[] { -0.3f, 0.3f })
                {
                    Primitive(PrimitiveType.Cylinder, "Leg", stretcher, new Vector3(x, 0.36f, z), new Vector3(0.05f, 0.32f, 0.05f), metalMat, false);
                    var wheel = Primitive(PrimitiveType.Cylinder, "Wheel", stretcher, new Vector3(x, 0.05f, z), new Vector3(0.09f, 0.02f, 0.09f), darkMat, false);
                    wheel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }

            Box("SideTable", props, new Vector3(1.6f, 0.4f, 1f), new Vector3(0.6f, 0.8f, 0.5f), woodMat);
            Box("SideTableTop", props, new Vector3(1.6f, 0.81f, 1f), new Vector3(0.62f, 0.03f, 0.52f), whiteMat);
            var trolley = Group("InstrumentTrolley", props);
            trolley.localPosition = new Vector3(-1.6f, 0f, 1f);
            Box("TopShelf", trolley, new Vector3(0f, 0.85f, 0f), new Vector3(0.7f, 0.03f, 0.45f), metalMat);
            Box("BottomShelf", trolley, new Vector3(0f, 0.3f, 0f), new Vector3(0.7f, 0.03f, 0.45f), metalMat);
            Box("Tray", trolley, new Vector3(0f, 0.88f, 0f), new Vector3(0.4f, 0.03f, 0.3f), whiteMat);
            foreach (var x in new[] { -0.33f, 0.33f })
                foreach (var z in new[] { -0.2f, 0.2f })
                    Primitive(PrimitiveType.Cylinder, "Post", trolley, new Vector3(x, 0.44f, z), new Vector3(0.025f, 0.43f, 0.025f), metalMat, false);

            var iv = Group("IVStand", props);
            iv.localPosition = new Vector3(-1.1f, 0f, 1.75f);
            Primitive(PrimitiveType.Cylinder, "Base", iv, new Vector3(0f, 0.02f, 0f), new Vector3(0.45f, 0.02f, 0.45f), metalMat, false);
            Primitive(PrimitiveType.Cylinder, "Pole", iv, new Vector3(0f, 0.95f, 0f), new Vector3(0.025f, 0.95f, 0.025f), metalMat, false);
            Box("Hook", iv, new Vector3(0f, 1.88f, 0f), new Vector3(0.3f, 0.015f, 0.015f), metalMat).GetComponent<Collider>().enabled = false;
            Box("Bag", iv, new Vector3(0.12f, 1.72f, 0f), new Vector3(0.12f, 0.22f, 0.04f), ivBagMat).GetComponent<Collider>().enabled = false;

            var counter = Group("Counter", props);
            Box("LowerCabinet", counter, new Vector3(0f, 0.45f, 3.22f), new Vector3(2.2f, 0.9f, 0.55f), whiteMat);
            Box("CounterTop", counter, new Vector3(0f, 0.92f, 3.2f), new Vector3(2.3f, 0.04f, 0.6f), woodMat);
            Box("Sink", counter, new Vector3(0.55f, 0.93f, 3.18f), new Vector3(0.5f, 0.02f, 0.38f), metalMat);
            Primitive(PrimitiveType.Cylinder, "Tap", counter, new Vector3(0.55f, 1.05f, 3.42f), new Vector3(0.03f, 0.1f, 0.03f), metalMat, false);
            Box("UpperCabinet", counter, new Vector3(0f, 1.95f, 3.32f), new Vector3(2.2f, 0.7f, 0.35f), whiteMat);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.825f + i * 0.55f;
                Box("DoorLine", counter, new Vector3(x + 0.275f, 1.95f, 3.143f), new Vector3(0.01f, 0.66f, 0.005f), frameMat).GetComponent<Collider>().enabled = false;
                Box("Handle", counter, new Vector3(x + 0.2f, 1.7f, 3.135f), new Vector3(0.02f, 0.12f, 0.02f), metalMat).GetComponent<Collider>().enabled = false;
                Box("LowerHandle", counter, new Vector3(x + 0.2f, 0.78f, 2.935f), new Vector3(0.12f, 0.02f, 0.02f), metalMat).GetComponent<Collider>().enabled = false;
            }

            var curtain = Group("PrivacyCurtain", props);
            var rail = Primitive(PrimitiveType.Cylinder, "Rail", curtain, new Vector3(2.4f, 2.75f, 0.8f), new Vector3(0.03f, 1.6f, 0.03f), metalMat, false);
            rail.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 7; i++)
            {
                var fold = Box("Fold", curtain, new Vector3(2.4f + (i % 2 == 0 ? 0.04f : -0.04f), 1.65f, 1.9f + i * 0.12f), new Vector3(0.03f, 2.1f, 0.14f), curtainMat);
                fold.transform.localRotation = Quaternion.Euler(0f, i % 2 == 0 ? 25f : -25f, 0f);
                fold.GetComponent<Collider>().enabled = false;
            }

            var monitor = Group("VitalsMonitor", props);
            Box("Arm", monitor, new Vector3(-3.35f, 1.75f, 0.2f), new Vector3(0.3f, 0.04f, 0.04f), metalMat);
            Box("Body", monitor, new Vector3(-3.2f, 1.75f, 0.2f), new Vector3(0.08f, 0.36f, 0.5f), darkMat);
            Box("Display", monitor, new Vector3(-3.155f, 1.75f, 0.2f), new Vector3(0.01f, 0.3f, 0.44f), screenMat).GetComponent<Collider>().enabled = false;

            WallClock(env, new Vector3(3.48f, 2.2f, -1.2f), -90f);
            WallArt(env, "Poster", new Vector3(-3.49f, 1.6f, -1.6f), 90f, new Vector2(0.8f, 1.0f), artSandMat, artBlueMat);
            Door(env, "ExitDoor", new Vector3(2.2f, 0f, -3.48f), 0f);
            Sign("RoomSign", env, "Treatment Room", new Vector3(0f, 2.6f, 3.47f), 0f, 3.5f, TextDark, new Vector2(5f, 0.5f));

            var patientBody = BuildPatient(props, out var patientBubble, out var patientSpeech);
            var ctg = BuildCtgMonitor(props);
            BuildCasePanel(ctg, patientBody, patientBubble, patientSpeech);
            AddPlayer(new Vector3(0f, 0f, -2f), 0f);
            Save(scene, SceneNames.TreatmentRoom);
        }

        static Transform BuildPatient(Transform parent, out GameObject bubble, out TMP_Text speech)
        {
            var root = Group("Patient", parent);
            root.localPosition = new Vector3(0f, 1.02f, 1f);
            var body = Group("Body", root);

            Primitive(PrimitiveType.Sphere, "Head", body, new Vector3(-0.72f, 0.05f, 0f), new Vector3(0.24f, 0.21f, 0.21f), skinMat, false);
            Primitive(PrimitiveType.Sphere, "Hair", body, new Vector3(-0.77f, 0.02f, 0f), new Vector3(0.24f, 0.2f, 0.235f), hairMat, false);
            Primitive(PrimitiveType.Sphere, "HairTail", body, new Vector3(-0.88f, -0.02f, 0f), new Vector3(0.14f, 0.09f, 0.12f), hairMat, false);
            Primitive(PrimitiveType.Sphere, "Nose", body, new Vector3(-0.71f, 0.155f, 0f), new Vector3(0.045f, 0.03f, 0.03f), skinMat, false);
            Decor("Mouth", body, new Vector3(-0.665f, 0.146f, 0f), new Vector3(0.012f, 0.012f, 0.045f), lipsMat);
            foreach (var z in new[] { -0.045f, 0.045f })
            {
                Primitive(PrimitiveType.Sphere, "EyeWhite", body, new Vector3(-0.75f, 0.14f, z), Vector3.one * 0.04f, eyeWhiteMat, false);
                Primitive(PrimitiveType.Sphere, "Pupil", body, new Vector3(-0.75f, 0.158f, z), Vector3.one * 0.02f, darkMat, false);
                Decor("Eyebrow", body, new Vector3(-0.78f, 0.146f, z), new Vector3(0.008f, 0.012f, 0.042f), hairMat);
                Primitive(PrimitiveType.Sphere, "Ear", body, new Vector3(-0.73f, 0.05f, z > 0 ? 0.105f : -0.105f), new Vector3(0.05f, 0.04f, 0.025f), skinMat, false);
            }

            var neck = Primitive(PrimitiveType.Cylinder, "Neck", body, new Vector3(-0.59f, 0.01f, 0f), new Vector3(0.085f, 0.05f, 0.085f), skinMat, false);
            neck.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var torso = Primitive(PrimitiveType.Capsule, "Torso", body, new Vector3(-0.3f, -0.01f, 0f), new Vector3(0.22f, 0.26f, 0.38f), gownMat, false);
            torso.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Primitive(PrimitiveType.Sphere, "Belly", body, new Vector3(-0.02f, 0.06f, 0f), new Vector3(0.4f, 0.3f, 0.38f), gownMat, false);

            foreach (var side in new[] { -1f, 1f })
            {
                var upper = Primitive(PrimitiveType.Capsule, "UpperArm", body, new Vector3(-0.38f, 0f, 0.23f * side), new Vector3(0.09f, 0.13f, 0.09f), gownMat, false);
                upper.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                var forearm = Primitive(PrimitiveType.Capsule, "Forearm", body, new Vector3(-0.14f, 0.03f, 0.21f * side), new Vector3(0.07f, 0.13f, 0.07f), skinMat, false);
                forearm.transform.localRotation = Quaternion.Euler(0f, 0f, 80f);
                Primitive(PrimitiveType.Sphere, "Hand", body, new Vector3(0.02f, 0.06f, 0.18f * side), new Vector3(0.09f, 0.05f, 0.07f), skinMat, false);
            }

            Decor("Blanket", body, new Vector3(0.48f, -0.04f, 0f), new Vector3(0.9f, 0.15f, 0.5f), curtainMat);
            foreach (var z in new[] { -0.09f, 0.09f })
                Primitive(PrimitiveType.Sphere, "Foot", body, new Vector3(0.88f, 0.05f, z), new Vector3(0.1f, 0.17f, 0.11f), curtainMat, false);

            var canvas = WorldCanvas("SpeechBubble", root, new Vector3(-0.35f, 0.78f, 0.1f), 0f, new Vector2(1250f, 260f), addRaycaster: false);
            bubble = canvas.gameObject;
            var background = Panel("Background", canvas.transform, new Color(1f, 1f, 1f, 0.97f));
            Stretch(background, 0f);
            var text = UIText("Text", background.transform, "", 60f, TextDark);
            text.enableAutoSizing = true;
            text.fontSizeMin = 40f;
            text.fontSizeMax = 60f;
            text.fontStyle = FontStyles.Italic;
            Stretch(text.gameObject, 26f);
            speech = text;
            return body;
        }

        static ContractionMonitor BuildCtgMonitor(Transform props)
        {
            var position = new Vector3(1.55f, 1.21f, 0.95f);
            const float yaw = 28f;
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var forward = rotation * Vector3.forward;

            var device = Group("CtgMonitor", props);
            var frame = Box("Frame", device, position + forward * 0.035f, new Vector3(1.0f, 0.68f, 0.05f), darkMat);
            frame.transform.localRotation = rotation;
            var stand = Box("Stand", device, new Vector3(position.x, 0.85f, position.z) + forward * 0.05f, new Vector3(0.08f, 0.05f, 0.08f), metalMat);
            stand.transform.localRotation = rotation;
            var foot = Box("Foot", device, new Vector3(position.x, 0.832f, position.z) + forward * 0.05f, new Vector3(0.32f, 0.014f, 0.2f), metalMat);
            foot.transform.localRotation = rotation;

            var canvas = WorldCanvas("CtgMonitorUI", null, position, yaw, new Vector2(950f, 630f), addRaycaster: false);
            var panel = Panel("Screen", canvas.transform, new Color(0.02f, 0.07f, 0.06f, 1f));
            var status = UIText("Status", panel.transform, "", 30f, new Color(0.55f, 0.9f, 0.7f));
            status.alignment = TextAlignmentOptions.Left;
            Stretch(status.gameObject, 26f, top: 14f, height: 50f);

            var graphGo = new GameObject("Graph", typeof(RectTransform), typeof(RawImage));
            graphGo.transform.SetParent(panel.transform, false);
            graphGo.GetComponent<RawImage>().raycastTarget = false;
            Stretch(graphGo, 26f, top: 70f, height: 400f);

            var stats = UIText("Stats", panel.transform, "", 32f, Color.white);
            Stretch(stats.gameObject, 26f, top: 482f, height: 60f);
            var vitals = UIText("Vitals", panel.transform, "", 30f, new Color(0.6f, 0.85f, 1f));
            Stretch(vitals.gameObject, 26f, top: 548f, height: 56f);

            var monitor = canvas.gameObject.AddComponent<ContractionMonitor>();
            SetRef(monitor, "graph", graphGo.GetComponent<RawImage>());
            SetRef(monitor, "statusText", status);
            SetRef(monitor, "statsText", stats);
            SetRef(monitor, "vitalsText", vitals);
            return monitor;
        }

        static void BuildCasePanel(ContractionMonitor monitor, Transform patientBody, GameObject bubble, TMP_Text speech)
        {
            var canvas = WorldCanvas("CaseUI", null, new Vector3(-1.55f, 1.5f, -0.2f), -40f, new Vector2(1000f, 1100f));
            var panel = Panel("Panel", canvas.transform);

            var title = UIText("Title", panel.transform, "", 52f, Color.white);
            title.fontStyle = FontStyles.Bold;
            Stretch(title.gameObject, 40f, top: 24f, height: 70f);
            var narrative = UIText("Narrative", panel.transform, "", 32f, new Color(0.85f, 0.9f, 0.95f));
            narrative.alignment = TextAlignmentOptions.TopLeft;
            Stretch(narrative.gameObject, 40f, top: 105f, height: 175f);
            var question = UIText("Question", panel.transform, "", 34f, Color.white);
            question.fontStyle = FontStyles.Bold;
            question.alignment = TextAlignmentOptions.Left;
            Stretch(question.gameObject, 40f, top: 285f, height: 90f);

            var options = new Button[4];
            for (int i = 0; i < options.Length; i++)
            {
                var option = UIButton("Option" + i, panel.transform, "", 30f, new Vector2(900f, 82f), KeyColor, false);
                var rect = (RectTransform)option.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(0f, -(385f + i * 96f));
                options[i] = option;
            }

            var feedback = UIText("Feedback", panel.transform, "", 30f, Color.white);
            feedback.alignment = TextAlignmentOptions.TopLeft;
            Stretch(feedback.gameObject, 40f, top: 772f, height: 140f);

            var next = UIButton("ContinueButton", panel.transform, "Continue", 34f, new Vector2(520f, 80f), ButtonColor);
            var nextRect = (RectTransform)next.transform;
            nextRect.anchorMin = nextRect.anchorMax = new Vector2(0.5f, 0f);
            nextRect.pivot = new Vector2(0.5f, 0f);
            nextRect.anchoredPosition = new Vector2(0f, 100f);

            var back = UIButton("BackToLobbyButton", panel.transform, "Back to lobby", 28f, new Vector2(300f, 64f), KeyColor);
            var backRect = (RectTransform)back.transform;
            backRect.anchorMin = backRect.anchorMax = new Vector2(0.5f, 0f);
            backRect.pivot = new Vector2(0.5f, 0f);
            backRect.anchoredPosition = new Vector2(0f, 22f);

            var room = new GameObject("RoomController").AddComponent<RoomController>();
            SetString(room, "roomDisplayName", "Treatment Room");
            SetRef(room, "backToLobbyButton", back);

            var flow = new GameObject("PatientCase").AddComponent<PatientCase>();
            SetRef(flow, "titleText", title);
            SetRef(flow, "narrativeText", narrative);
            SetRef(flow, "questionText", question);
            SetRef(flow, "feedbackText", feedback);
            SetRefArray(flow, "optionButtons", options);
            SetRef(flow, "continueButton", next);
            SetRef(flow, "patientBubble", bubble);
            SetRef(flow, "patientSpeech", speech);
            SetRef(flow, "patientBody", patientBody);
            SetRef(flow, "monitor", monitor);
        }

        static void BuildAnatomyLab()
        {
            var scene = NewScene();
            var env = Group("Environment", null);
            RoomShell(env, 8f, 8f, 3f);
            var props = Group("AnatomyLabProps", env);

            var table = Group("LabTable", props);
            table.localPosition = new Vector3(0f, 0f, 1.2f);
            Box("Top", table, new Vector3(0f, 0.88f, 0f), new Vector3(2.2f, 0.05f, 1f), whiteMat);
            Box("Apron", table, new Vector3(0f, 0.8f, 0f), new Vector3(2.0f, 0.12f, 0.85f), accentMat);
            foreach (var x in new[] { -1.0f, 1.0f })
                foreach (var z in new[] { -0.42f, 0.42f })
                    Box("Leg", table, new Vector3(x, 0.43f, z), new Vector3(0.06f, 0.86f, 0.06f), metalMat);

            Primitive(PrimitiveType.Cylinder, "Pedestal", props, new Vector3(0f, 1.05f, 1.2f), new Vector3(0.3f, 0.15f, 0.3f), metalMat, true);
            Primitive(PrimitiveType.Sphere, "PelvisModelPlaceholder", props, new Vector3(0f, 1.38f, 1.2f), new Vector3(0.5f, 0.35f, 0.35f), boneMat, true);
            Sign("ModelLabel", props, "3D pelvis model goes here", new Vector3(0f, 0.8f, 0.765f), 0f, 1.2f, Color.white, new Vector2(2f, 0.12f));

            Box("WhiteboardFrame", props, new Vector3(0f, 1.6f, 3.985f), new Vector3(3.3f, 1.5f, 0.03f), metalMat);
            Box("Whiteboard", props, new Vector3(0f, 1.6f, 3.965f), new Vector3(3.2f, 1.4f, 0.02f), whiteMat);
            Box("MarkerTray", props, new Vector3(0f, 0.87f, 3.93f), new Vector3(1.2f, 0.03f, 0.08f), metalMat);
            Sign("WhiteboardText", props, "Pelvis & pelvic floor\n<size=60%>bones, ligaments, muscles</size>", new Vector3(0f, 1.98f, 3.95f), 0f, 3f, TextDark, new Vector2(3f, 0.6f));

            Bookshelf(props, new Vector3(-3.75f, 0f, 0f), 90f, 2.5f);
            WallArt(props, "AnatomyPoster1", new Vector3(3.99f, 1.6f, 1.6f), -90f, new Vector2(0.9f, 1.2f), artSandMat, artCoralMat);
            WallArt(props, "AnatomyPoster2", new Vector3(3.99f, 1.6f, 0.2f), -90f, new Vector2(0.9f, 1.2f), artBlueMat, artSandMat);
            Plant(props, new Vector3(3.4f, 0f, 3.4f));
            WallClock(env, new Vector3(3.98f, 2.3f, -1.4f), -90f);
            Door(env, "ExitDoor", new Vector3(2.5f, 0f, -3.98f), 0f);
            Sign("RoomSign", env, "Anatomy Lab", new Vector3(0f, 2.65f, 3.96f), 0f, 3.5f, TextDark, new Vector2(5f, 0.5f));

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

            Desk(props, "Desk", new Vector3(0f, 0f, -1.3f));
            Chair(props, new Vector3(0f, 0f, -1.9f), 0f);
            for (int i = 0; i < 3; i++)
            {
                Desk(props, "BackDesk" + i, new Vector3(-1.8f + i * 1.8f, 0f, 0.6f));
                Chair(props, new Vector3(-1.8f + i * 1.8f, 0f, 0f), 0f);
            }
            Box("BoardFrame", props, new Vector3(0f, 1.7f, 3.485f), new Vector3(3.5f, 1.6f, 0.03f), woodMat);
            Box("Board", props, new Vector3(0f, 1.7f, 3.465f), new Vector3(3.4f, 1.5f, 0.02f), boardMat);
            Sign("BoardText", props, "Exam\n<size=55%>Questions will appear here</size>", new Vector3(0f, 1.7f, 3.45f), 0f, 3.5f, Color.white, new Vector2(3.2f, 1.3f));
            Sign("RoomSign", env, "Exam Room", new Vector3(0f, 2.72f, 3.47f), 0f, 3f, TextDark, new Vector2(5f, 0.4f));

            Bookshelf(props, new Vector3(-3.27f, 0f, 1.5f), 90f, 1.6f);
            WallClock(env, new Vector3(3.48f, 2.2f, 0.5f), -90f);
            WallArt(env, "Poster", new Vector3(3.49f, 1.55f, 2.0f), -90f, new Vector2(0.8f, 1.0f), artGreenMat, artSandMat);
            Plant(props, new Vector3(-2.9f, 0f, -2.9f));
            Door(env, "ExitDoor", new Vector3(2.2f, 0f, -3.48f), 0f);

            RoomPanel("Exam Room", new Vector3(1.4f, 1.45f, -0.6f), 40f,
                "The quiz (multiple choice, labelling) will run here.");
            AddPlayer(new Vector3(0f, 0f, -2.4f), 0f);
            Save(scene, SceneNames.TestRoom);
        }

        static void RoomPanel(string roomName, Vector3 position, float yaw, string note)
        {
            var canvas = WorldCanvas("RoomUI", null, position, yaw, new Vector2(700f, 420f));
            var panel = Panel("Panel", canvas.transform);
            var welcome = UIText("Welcome", panel.transform, "Welcome!", 60f, Color.white);
            Stretch(welcome.gameObject, 24f, top: 24f, height: 110f);
            var body = UIText("Note", panel.transform, note, 40f, new Color(0.8f, 0.86f, 0.92f));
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
            light.intensity = 0.55f;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.6f;
            light.transform.rotation = Quaternion.Euler(78f, -30f, 0f);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.82f, 0.82f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.62f, 0.6f);
            RenderSettings.ambientGroundColor = new Color(0.4f, 0.38f, 0.36f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.fog = false;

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
            foreach (var camera in player.GetComponentsInChildren<Camera>(true))
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.85f, 0.86f, 0.86f);
            }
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

        static GameObject Decor(string name, Transform parent, Vector3 position, Vector3 size, Material material) =>
            Primitive(PrimitiveType.Cube, name, parent, position, size, material, false);

        static void NoShadows(GameObject go) => go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        static void RoomShell(Transform parent, float width, float depth, float height)
        {
            var shell = Group("RoomShell", parent);
            var tiling = new Vector2(width / TileSize, depth / TileSize);
            var floor = Box("Floor", shell, new Vector3(0f, -0.05f, 0f), new Vector3(width, 0.1f, depth),
                Mat($"Floor_{width}x{depth}", new Color(0.88f, 0.87f, 0.84f), 0.45f, 0f, floorTex, tiling));
            MakeTeleportable(floor);

            var ceiling = Decor("Ceiling", shell, new Vector3(0f, height + 0.05f, 0f), new Vector3(width, 0.1f, depth),
                Mat($"Ceiling_{width}x{depth}", Color.white, 0.1f, 0f, ceilingTex, tiling));
            NoShadows(ceiling);

            float t = 0.2f;
            NoShadows(Box("Wall_Back", shell, new Vector3(0f, height / 2f, depth / 2f + t / 2f), new Vector3(width + 2 * t, height, t), wallMat));
            NoShadows(Box("Wall_Front", shell, new Vector3(0f, height / 2f, -depth / 2f - t / 2f), new Vector3(width + 2 * t, height, t), wallMat));
            NoShadows(Box("Wall_Left", shell, new Vector3(-width / 2f - t / 2f, height / 2f, 0f), new Vector3(t, height, depth), wallMat));
            NoShadows(Box("Wall_Right", shell, new Vector3(width / 2f + t / 2f, height / 2f, 0f), new Vector3(t, height, depth), wallMat));

            const float stripeY = 1.0f, stripeH = 0.12f, s = 0.02f;
            Decor("Stripe_Back", shell, new Vector3(0f, stripeY, depth / 2f - s / 2f), new Vector3(width, stripeH, s), stripeMat);
            Decor("Stripe_Front", shell, new Vector3(0f, stripeY, -depth / 2f + s / 2f), new Vector3(width, stripeH, s), stripeMat);
            Decor("Stripe_Left", shell, new Vector3(-width / 2f + s / 2f, stripeY, 0f), new Vector3(s, stripeH, depth), stripeMat);
            Decor("Stripe_Right", shell, new Vector3(width / 2f - s / 2f, stripeY, 0f), new Vector3(s, stripeH, depth), stripeMat);

            const float skirtH = 0.12f, k = 0.025f;
            Decor("Skirting_Back", shell, new Vector3(0f, skirtH / 2f, depth / 2f - k / 2f), new Vector3(width, skirtH, k), skirtingMat);
            Decor("Skirting_Front", shell, new Vector3(0f, skirtH / 2f, -depth / 2f + k / 2f), new Vector3(width, skirtH, k), skirtingMat);
            Decor("Skirting_Left", shell, new Vector3(-width / 2f + k / 2f, skirtH / 2f, 0f), new Vector3(k, skirtH, depth), skirtingMat);
            Decor("Skirting_Right", shell, new Vector3(width / 2f - k / 2f, skirtH / 2f, 0f), new Vector3(k, skirtH, depth), skirtingMat);

            CeilingLights(shell, width, depth, height);
        }

        static void CeilingLights(Transform parent, float width, float depth, float height)
        {
            var lights = Group("CeilingLights", parent);
            int nx = width >= 9f ? 3 : 2;
            int nz = depth >= 9f ? 3 : 2;
            for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                {
                    float x = (ix + 0.5f) / nx * width - width / 2f;
                    float z = (iz + 0.5f) / nz * depth - depth / 2f;
                    NoShadows(Decor("LightFrame", lights, new Vector3(x, height - 0.01f, z), new Vector3(1.28f, 0.02f, 0.68f), whiteMat));
                    NoShadows(Decor("LightPanel", lights, new Vector3(x, height - 0.02f, z), new Vector3(1.2f, 0.02f, 0.6f), lightPanelMat));
                }

            float range = Mathf.Max(width, depth) * 0.8f;
            foreach (var fx in new[] { -0.25f, 0.25f })
                foreach (var fz in new[] { -0.25f, 0.25f })
                {
                    var go = new GameObject("CeilingLight");
                    go.transform.SetParent(lights, false);
                    go.transform.localPosition = new Vector3(fx * width, height - 0.35f, fz * depth);
                    var light = go.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.range = range;
                    light.intensity = 1.1f;
                    light.color = new Color(1f, 0.96f, 0.9f);
                    light.shadows = LightShadows.None;
                }
        }

        static void AccentPanel(Transform parent, Vector3 position, float yaw, Vector2 size)
        {
            var panel = Decor("AccentPanel", parent, position, new Vector3(size.x, size.y, 0.02f), accentMat);
            panel.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            NoShadows(panel);
        }

        static void MedicalCross(Transform parent, Vector3 position, float size)
        {
            var cross = Group("MedicalCross", parent);
            cross.localPosition = position;
            Decor("Vertical", cross, Vector3.zero, new Vector3(size * 0.32f, size, 0.02f), whiteMat);
            Decor("Horizontal", cross, Vector3.zero, new Vector3(size, size * 0.32f, 0.02f), whiteMat);
        }

        static void Door(Transform parent, string name, Vector3 position, float yaw)
        {
            var door = Group(name, parent);
            door.localPosition = position;
            door.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Box("Leaf", door, new Vector3(0f, 1.05f, 0f), new Vector3(1.0f, 2.1f, 0.05f), woodMat);
            Decor("FrameLeft", door, new Vector3(-0.56f, 1.1f, 0f), new Vector3(0.1f, 2.2f, 0.08f), frameMat);
            Decor("FrameRight", door, new Vector3(0.56f, 1.1f, 0f), new Vector3(0.1f, 2.2f, 0.08f), frameMat);
            Decor("FrameTop", door, new Vector3(0f, 2.15f, 0f), new Vector3(1.22f, 0.1f, 0.08f), frameMat);
            Decor("KickPlate", door, new Vector3(0f, 0.13f, 0.03f), new Vector3(0.9f, 0.2f, 0.01f), metalMat);
            Decor("Window", door, new Vector3(0f, 1.55f, 0.03f), new Vector3(0.22f, 0.6f, 0.01f), screenMat);
            Decor("HandleBase", door, new Vector3(0.38f, 1.0f, 0.035f), new Vector3(0.04f, 0.14f, 0.02f), metalMat);
            Decor("Handle", door, new Vector3(0.33f, 1.03f, 0.06f), new Vector3(0.13f, 0.025f, 0.025f), metalMat);
        }

        static void WallArt(Transform parent, string name, Vector3 position, float yaw, Vector2 size, Material background, Material shape)
        {
            var art = Group(name, parent);
            art.localPosition = position;
            art.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Decor("Frame", art, Vector3.zero, new Vector3(size.x + 0.08f, size.y + 0.08f, 0.03f), frameMat);
            Decor("Canvas", art, new Vector3(0f, 0f, 0.012f), new Vector3(size.x, size.y, 0.01f), background);
            Decor("ShapeA", art, new Vector3(-size.x * 0.15f, size.y * 0.1f, 0.018f), new Vector3(size.x * 0.45f, size.y * 0.5f, 0.005f), shape);
            Decor("ShapeB", art, new Vector3(size.x * 0.22f, -size.y * 0.2f, 0.02f), new Vector3(size.x * 0.25f, size.y * 0.25f, 0.005f), accentMat);
        }

        static void WallClock(Transform parent, Vector3 position, float yaw)
        {
            var clock = Group("WallClock", parent);
            clock.localPosition = position;
            clock.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Primitive(PrimitiveType.Cylinder, "Rim", clock, Vector3.zero, new Vector3(0.38f, 0.02f, 0.38f), darkMat, false)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Primitive(PrimitiveType.Cylinder, "Face", clock, new Vector3(0f, 0f, 0.012f), new Vector3(0.34f, 0.01f, 0.34f), clockFaceMat, false)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var hour = Decor("HourHand", clock, new Vector3(0.03f, 0.03f, 0.03f), new Vector3(0.015f, 0.1f, 0.005f), darkMat);
            hour.transform.localRotation = Quaternion.Euler(0f, 0f, -45f);
            var minute = Decor("MinuteHand", clock, new Vector3(0f, 0.06f, 0.032f), new Vector3(0.01f, 0.13f, 0.005f), darkMat);
            minute.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
        }

        static void Bookshelf(Transform parent, Vector3 position, float yaw, float width)
        {
            var shelf = Group("Bookshelf", parent);
            shelf.localPosition = position;
            shelf.localRotation = Quaternion.Euler(0f, yaw, 0f);
            const float height = 2f, depthSize = 0.4f;
            Box("Back", shelf, new Vector3(0f, height / 2f, -depthSize / 2f + 0.01f), new Vector3(width, height, 0.02f), woodMat);
            Box("SideL", shelf, new Vector3(-width / 2f + 0.02f, height / 2f, 0f), new Vector3(0.04f, height, depthSize), woodMat);
            Box("SideR", shelf, new Vector3(width / 2f - 0.02f, height / 2f, 0f), new Vector3(0.04f, height, depthSize), woodMat);
            var books = new[] { bookRedMat, bookBlueMat, bookGreenMat, bookYellowMat, whiteMat, bookBlueMat, bookRedMat };
            for (int level = 0; level < 5; level++)
            {
                float y = 0.05f + level * 0.48f;
                Box("Shelf", shelf, new Vector3(0f, y, 0f), new Vector3(width - 0.08f, 0.03f, depthSize), woodMat);
                if (level == 4)
                    continue;
                float x = -width / 2f + 0.1f;
                int i = level * 3;
                while (x < width / 2f - 0.3f)
                {
                    float w = 0.04f + Hash(i, level) * 0.04f;
                    float h = 0.24f + Hash(level, i) * 0.12f;
                    if (Hash(i * 7, level * 3) < 0.12f)
                    {
                        x += 0.15f;
                        i++;
                        continue;
                    }
                    Decor("Book", shelf, new Vector3(x + w / 2f, y + 0.015f + h / 2f, 0.02f), new Vector3(w, h, 0.26f), books[i % books.Length]);
                    x += w + 0.005f;
                    i++;
                }
            }
        }

        static void Desk(Transform parent, string name, Vector3 position)
        {
            var desk = Group(name, parent);
            desk.localPosition = position;
            Box("Top", desk, new Vector3(0f, 0.74f, 0f), new Vector3(1.2f, 0.04f, 0.6f), deskMat);
            Box("ModestyPanel", desk, new Vector3(0f, 0.5f, 0.27f), new Vector3(1.1f, 0.4f, 0.02f), whiteMat);
            foreach (var x in new[] { -0.56f, 0.56f })
                foreach (var z in new[] { -0.26f, 0.26f })
                    Box("Leg", desk, new Vector3(x, 0.36f, z), new Vector3(0.04f, 0.72f, 0.04f), metalMat);
        }

        static void Chair(Transform parent, Vector3 position, float yaw)
        {
            var chair = Group("Chair", parent);
            chair.localPosition = position;
            chair.localRotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (var x in new[] { -0.21f, 0.21f })
                foreach (var z in new[] { -0.21f, 0.21f })
                    Box("Leg", chair, new Vector3(x, 0.21f, z), new Vector3(0.035f, 0.42f, 0.035f), metalMat);
            Box("Seat", chair, new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.07f, 0.5f), fabricMat);
            Box("BackPost", chair, new Vector3(0f, 0.6f, -0.23f), new Vector3(0.04f, 0.26f, 0.03f), metalMat);
            Box("Back", chair, new Vector3(0f, 0.78f, -0.23f), new Vector3(0.48f, 0.32f, 0.06f), fabricMat);
        }

        static void Plant(Transform parent, Vector3 position)
        {
            var plant = Group("Plant", parent);
            plant.localPosition = position;
            Primitive(PrimitiveType.Cylinder, "Pot", plant, new Vector3(0f, 0.22f, 0f), new Vector3(0.42f, 0.22f, 0.42f), potMat, true);
            Primitive(PrimitiveType.Cylinder, "Soil", plant, new Vector3(0f, 0.44f, 0f), new Vector3(0.38f, 0.005f, 0.38f), soilMat, false);
            Primitive(PrimitiveType.Sphere, "Leaves", plant, new Vector3(0f, 0.85f, 0f), new Vector3(0.55f, 0.7f, 0.55f), plantMat, false);
            Primitive(PrimitiveType.Sphere, "LeavesA", plant, new Vector3(0.12f, 1.1f, 0.05f), new Vector3(0.4f, 0.5f, 0.4f), plantDarkMat, false);
            Primitive(PrimitiveType.Sphere, "LeavesB", plant, new Vector3(-0.12f, 1.0f, -0.08f), new Vector3(0.42f, 0.5f, 0.42f), plantMat, false);
            Primitive(PrimitiveType.Sphere, "LeavesC", plant, new Vector3(0.02f, 1.28f, -0.02f), new Vector3(0.3f, 0.35f, 0.3f), plantDarkMat, false);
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

        static UITheme Theme => UITheme.Current;

        static Color Themed(Color color)
        {
            var theme = Theme;
            if (theme == null) return color;
            if (color == PanelColor) return theme.panelBackgroundStrong;
            if (color == ButtonColor) return theme.teal;
            if (color == KeyColor) return theme.navyStrong;
            if (color == Color.white) return theme.offWhite;
            if (color.r > 0.75f && color.g > 0.8f && color.b > 0.85f && color.r < 0.9f) return theme.lightGray;
            return color;
        }

        static GameObject Panel(string name, Transform parent, Color? color = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = Theme != null && Theme.panelSprite != null ? Theme.panelSprite : roundedSprite;
            image.type = Image.Type.Sliced;
            image.color = Themed(color ?? PanelColor);
            Stretch(go, 0f);
            return go;
        }

        static TextMeshProUGUI UIText(string name, Transform parent, string text, float fontSize, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            if (Theme != null && Theme.font != null) tmp.font = Theme.font;
            tmp.fontSize = fontSize;
            tmp.color = Themed(color);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        static Button UIButton(string name, Transform parent, string label, float fontSize, Vector2 size, Color color,
            bool themedStates = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = size;

            var image = go.GetComponent<Image>();
            image.sprite = Theme != null && Theme.controlSprite != null ? Theme.controlSprite : roundedSprite;
            image.type = Image.Type.Sliced;
            image.color = Themed(color);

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
            if (themedStates && Theme != null)
            {
                go.AddComponent<ThemedSelectable>().Configure(
                    color == ButtonColor ? SelectableVariant.Primary : SelectableVariant.Secondary, text);
                go.AddComponent<UISelectableFeedback>();
            }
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

        static void LoadTextures()
        {
            floorTex = MakeTexture("FloorTile", 256, (x, y) =>
            {
                bool grout = x < 3 || y < 3;
                float n = Hash(x, y) * 0.04f + Mathf.PerlinNoise(x * 0.05f, y * 0.05f) * 0.05f;
                return grout ? new Color(0.66f, 0.65f, 0.62f) : new Color(0.97f - n, 0.96f - n, 0.93f - n);
            });
            ceilingTex = MakeTexture("CeilingTile", 256, (x, y) =>
            {
                bool grid = x < 3 || y < 3;
                float n = Hash(x * 3, y * 5) < 0.06f ? 0.08f : 0f;
                return grid ? new Color(0.8f, 0.8f, 0.8f) : new Color(0.98f - n, 0.98f - n, 0.97f - n);
            });
            woodTex = MakeTexture("WoodGrain", 256, (x, y) =>
            {
                float grain = Mathf.Sin(x * 0.35f + Mathf.PerlinNoise(x * 0.02f, y * 0.01f) * 8f) * 0.5f + 0.5f;
                float n = Mathf.PerlinNoise(x * 0.1f, y * 0.02f);
                float v = 0.82f + grain * 0.12f + n * 0.06f;
                return new Color(v, v * 0.97f, v * 0.94f);
            });
        }

        static Texture2D MakeTexture(string name, int size, System.Func<int, int, Color> pixel)
        {
            var path = $"{TextureFolder}/{name}.png";
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    texture.SetPixel(x, y, pixel(x, y));
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 256;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Hash(int x, int y)
        {
            float h = Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }

        static void LoadMaterials()
        {
            wallMat = Mat("Wall", new Color(0.93f, 0.92f, 0.88f), 0.15f);
            stripeMat = Mat("Stripe", new Color(0.45f, 0.36f, 0.66f), 0.3f);
            skirtingMat = Mat("Skirting", new Color(0.32f, 0.38f, 0.42f), 0.3f);
            woodMat = Mat("Wood", new Color(0.66f, 0.48f, 0.32f), 0.35f, 0f, woodTex, Vector2.one);
            metalMat = Mat("Metal", new Color(0.72f, 0.74f, 0.77f), 0.65f, 0.8f);
            fabricMat = Mat("Fabric", new Color(0.72f, 0.64f, 0.88f), 0.05f);
            deskMat = Mat("DeskCream", new Color(0.96f, 0.92f, 0.82f), 0.3f);
            scrubsMat = Mat("Scrubs", new Color(0.502f, 0f, 0.125f), 0.1f);
            pantsMat = Mat("ScrubPants", new Color(0.41f, 0f, 0.1f), 0.1f);
            skinMat = Mat("Skin", new Color(0.9f, 0.72f, 0.6f), 0.25f);
            darkMat = Mat("Dark", new Color(0.1f, 0.1f, 0.12f), 0.4f);
            mattressMat = Mat("Mattress", new Color(0.78f, 0.88f, 0.95f), 0.15f);
            plantMat = Mat("Plant", new Color(0.27f, 0.58f, 0.3f), 0.3f);
            plantDarkMat = Mat("PlantDark", new Color(0.17f, 0.42f, 0.22f), 0.3f);
            potMat = Mat("Pot", new Color(0.92f, 0.9f, 0.86f), 0.4f);
            soilMat = Mat("Soil", new Color(0.25f, 0.18f, 0.12f), 0.05f);
            boneMat = Mat("Bone", new Color(0.93f, 0.89f, 0.8f), 0.3f);
            boardMat = Mat("ChalkBoard", new Color(0.15f, 0.3f, 0.25f), 0.1f);
            whiteMat = Mat("White", new Color(0.97f, 0.97f, 0.97f), 0.35f);
            frameMat = Mat("Frame", new Color(0.82f, 0.83f, 0.84f), 0.3f);
            lightPanelMat = Mat("LightPanel", new Color(1f, 0.99f, 0.96f), 0.5f, 0f, null, null, new Color(1.2f, 1.17f, 1.1f));
            accentMat = Mat("Accent", AccentColor, 0.3f);
            hairMat = Mat("Hair", new Color(0.2f, 0.13f, 0.08f), 0.35f);
            eyeWhiteMat = Mat("EyeWhite", new Color(0.97f, 0.97f, 0.95f), 0.6f);
            lipsMat = Mat("Lips", new Color(0.72f, 0.38f, 0.38f), 0.4f);
            rugMat = Mat("Rug", new Color(0.55f, 0.62f, 0.66f), 0.02f);
            curtainMat = Mat("Curtain", new Color(0.74f, 0.68f, 0.86f), 0.05f);
            screenMat = Mat("Screen", new Color(0.08f, 0.15f, 0.2f), 0.8f, 0f, null, null, new Color(0.08f, 0.22f, 0.3f));
            clockFaceMat = Mat("ClockFace", Color.white, 0.5f);
            artBlueMat = Mat("ArtBlue", new Color(0.55f, 0.7f, 0.82f), 0.2f);
            artSandMat = Mat("ArtSand", new Color(0.9f, 0.82f, 0.66f), 0.2f);
            artCoralMat = Mat("ArtCoral", new Color(0.9f, 0.55f, 0.45f), 0.2f);
            artGreenMat = Mat("ArtGreen", new Color(0.55f, 0.72f, 0.55f), 0.2f);
            bookRedMat = Mat("BookRed", new Color(0.6f, 0.2f, 0.2f), 0.3f);
            bookBlueMat = Mat("BookBlue", new Color(0.2f, 0.3f, 0.55f), 0.3f);
            bookGreenMat = Mat("BookGreen", new Color(0.2f, 0.45f, 0.3f), 0.3f);
            bookYellowMat = Mat("BookYellow", new Color(0.85f, 0.7f, 0.3f), 0.3f);
            ivBagMat = Mat("IVBag", new Color(0.85f, 0.92f, 0.95f), 0.7f);
            gownMat = Mat("Gown", new Color(0.6f, 0.74f, 0.86f), 0.25f);
        }

        static Material Mat(string name, Color color, float smoothness = 0.2f, float metallic = 0f,
            Texture2D texture = null, Vector2? tiling = null, Color? emission = null)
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
            material.mainTexture = texture;
            material.mainTextureScale = tiling ?? Vector2.one;
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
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

        static void SetRefArray(Object target, string property, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(property);
            if (prop == null || !prop.isArray)
            {
                Debug.LogError($"[PelVR] {target.GetType().Name} has no serialized array '{property}'.");
                return;
            }
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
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
