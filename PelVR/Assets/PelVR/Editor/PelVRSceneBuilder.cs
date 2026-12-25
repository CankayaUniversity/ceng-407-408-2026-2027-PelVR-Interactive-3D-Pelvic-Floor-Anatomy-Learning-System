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
        const float BedZ = 2.2f;
        const float WallThickness = 0.032f;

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

            PrepareAssets();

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

        [MenuItem("PelVR/Rebuild Treatment Room Only", priority = 1)]
        public static void RebuildTreatmentRoomFromMenu()
        {
            if (!EditorUtility.DisplayDialog("PelVR", "The TreatmentRoom scene will be built again and its lighting baked. Continue?", "Rebuild", "Cancel"))
                return;
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                RebuildTreatmentRoom();
        }

        public static void RebuildLobby()
        {
            PrepareAssets();
            BuildLobby();
            PelVR.UI.Editor.HospitalRoomsBuilder.BuildLobbyRoomUI();
            HospitalLightingBaker.BakeScene(SceneNames.Lobby);
        }

        public static void RebuildTestRoom()
        {
            PrepareAssets();
            BuildTestRoom();
            PelVR.UI.Editor.HospitalRoomsBuilder.BuildTestRoomUI();
            HospitalLightingBaker.BakeScene(SceneNames.TestRoom);
        }

        public static void RebuildTreatmentRoom()
        {
            PrepareAssets();
            BuildTreatmentRoom();
            PelVR.UI.Editor.HospitalRoomsBuilder.BuildTreatmentRoomUI();
            HospitalLightingBaker.BakeScene(SceneNames.TreatmentRoom);
        }

        [MenuItem("PelVR/Rebuild All Rooms With UI And Lighting", priority = 2)]
        public static void RebuildEverythingFromMenu()
        {
            if (!EditorUtility.DisplayDialog("PelVR", "Main menu, lobby, treatment room, anatomy lab and exam room will be built again and their lighting baked. This takes a few minutes. Continue?", "Rebuild", "Cancel"))
                return;
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                RebuildEverything();
        }

        public static void RebuildEverything()
        {
            PrepareAssets();
            BuildMainMenu();
            BuildLobby();
            BuildTreatmentRoom();
            BuildAnatomyLab();
            BuildTestRoom();
            PelVR.UI.Editor.HospitalRoomsBuilder.BuildAll();
            foreach (var room in SceneNames.All)
                HospitalLightingBaker.BakeScene(room);
        }

        static void PrepareAssets()
        {
            EnsureFolder(SceneFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(TextureFolder);
            LoadTextures();
            LoadMaterials();
            HospitalAssets.Prepare();
            roundedSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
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
            const float face = 4f - WallThickness;
            ModernShell(env, 8f, 8f, 3.2f, "MainMenu_Ceiling", "MainMenu_Floor", 'R');
            FeatureWall(env, 4f);
            HospitalAssets.AddCollider(HospitalAssets.Place("Door", env, new Vector3(0f, 0f, -face)));
            HospitalAssets.Place("LightSwitch", env, new Vector3(-0.8f, 1.05f, -face));
            HospitalAssets.Place("TallWindow", env, new Vector3(-face, 0f, 0.2f), 90f, 0.93f);
            HospitalAssets.Place("TallPlant", env, new Vector3(-3.35f, 0f, 3.2f), 20f);
            HospitalAssets.Place("TallPlant", env, new Vector3(3.35f, 0f, 3.2f), 110f);
            HospitalAssets.AddCollider(HospitalAssets.Place("MetalBench", env, new Vector3(3.5f, 0f, 0.2f), -90f));
            HospitalAssets.AddCollider(HospitalAssets.Place("CurvedPouf", env, new Vector3(-2.45f, 0f, 1f), 120f));
            HospitalAssets.AddCollider(HospitalAssets.Place("RoundPouf", env, new Vector3(-2.35f, 0f, 2.05f)));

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

            AddPlayer(new Vector3(0f, 0f, -1f), 0f, 8f);
            Save(scene, SceneNames.MainMenu);
        }

        static void BuildLobby()
        {
            var scene = NewScene();
            var env = Group("Environment", null);
            const float half = 5f, face = half - WallThickness;
            ModernShell(env, 10f, 10f, 3.2f, "ModernCeiling", "ModernFloor", 'R', panelled: true);

            FeatureWall(env, half);

            var reception = Group("Reception", env);
            HospitalAssets.AddCollider(HospitalAssets.Place("ModernReceptionDesk", reception, new Vector3(0f, 0f, 2.4f), 180f));
            HospitalAssets.Place("Monitor", reception, new Vector3(0.8f, 0.75f, 2.42f), 15f);
            HospitalAssets.Place("KeyboardMouse", reception, new Vector3(0.78f, 0.75f, 2.67f), 10f);
            HospitalAssets.Place("DeskPhone", reception, new Vector3(-0.62f, 0.75f, 2.58f), -8f);
            HospitalAssets.Place("PenHolder", reception, new Vector3(-0.2f, 0.75f, 2.45f), 160f);
            HospitalAssets.Place("PaperTray", reception, new Vector3(1.22f, 0.75f, 2.58f));
            Sign("ReceptionSign", reception, "Reception", new Vector3(-0.42f, 0.915f, 1.943f), 0f, 1.3f, Color.white, new Vector2(1.6f, 0.3f));

            foreach (var x in new[] { -3.35f, 3.35f })
            {
                HospitalAssets.AddCollider(HospitalAssets.Place("Column", env, new Vector3(x, 0f, 3.55f)));
                HospitalAssets.Place("TallPlant", env, new Vector3(Mathf.Sign(x) * 4.09f, 0f, 4.42f), x * 40f);
            }
            HospitalAssets.Place("HangingSign", env, new Vector3(2.75f, 3.12f, 1.55f), 180f);
            Sign("DirectionSign", env, "Exam Room\n<size=60%>Anatomy Lab · Treatment Room</size>", new Vector3(2.58f, 2.69f, 1.518f), 0f, 1.1f, Color.white, new Vector2(1.3f, 0.3f));
            HospitalAssets.AddCollider(HospitalAssets.Place("CheckInKiosk", env, new Vector3(4.7f, 0f, 1.25f), -90f));

            var waiting = Group("WaitingArea", env);
            foreach (var z in new[] { -1.45f, -3.25f })
                HospitalAssets.AddCollider(HospitalAssets.Place("MetalBench", waiting, new Vector3(-4.55f, 0f, z), 90f));
            HospitalAssets.AddCollider(HospitalAssets.Place("CurvedPouf", waiting, new Vector3(-1.75f, 0f, -3.55f), -35f));
            HospitalAssets.AddCollider(HospitalAssets.Place("RoundPouf", waiting, new Vector3(-2.55f, 0f, -2.55f)));
            HospitalAssets.AddCollider(HospitalAssets.Place("LowTable", waiting, new Vector3(-3.25f, 0f, -2.2f), 90f));
            HospitalAssets.Place("Magazines", waiting, new Vector3(-3.25f, 0.42f, -2.2f), 90f);
            HospitalAssets.AddCollider(HospitalAssets.Place("LeafletStand", waiting, new Vector3(-4.7f, 0f, -0.3f), 90f));
            HospitalAssets.Place("TallPlant", waiting, new Vector3(-4.45f, 0f, -4.5f), 70f);
            HospitalAssets.Place("WallClock", waiting, new Vector3(-face, 2.235f, -2.35f), 90f);

            var doors = Group("Doors", env);
            string[] doorNames = { "Treatment Room", "Anatomy Lab", "Exam Room" };
            for (int i = 0; i < doorNames.Length; i++)
            {
                float z = -2.5f + i * 2.5f;
                var door = HospitalAssets.Place("Door", doors, new Vector3(face, 0f, z), -90f);
                door.name = "Door_" + doorNames[i];
                HospitalAssets.AddCollider(door);
                HospitalAssets.Place("RoomSignPlate", doors, new Vector3(face, 2.27f, z), -90f);
                Sign("DoorSign_" + doorNames[i], doors, doorNames[i], new Vector3(face - 0.022f, 2.37f, z - 0.03f), 90f, 0.8f, TextDark, new Vector2(0.74f, 0.18f));
            }
            HospitalAssets.Place("HandSanitiser", env, new Vector3(face, 1.2f, -1.25f), -90f);
            HospitalAssets.AddCollider(HospitalAssets.Place("Door", env, new Vector3(half / 2f, 0f, -face)));
            HospitalAssets.Place("LightSwitch", env, new Vector3(1.7f, 1.05f, -face));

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

            AddPlayer(new Vector3(0f, 0f, -0.6f), 0f, 10f);
            Save(scene, SceneNames.Lobby);
        }

        static ReceptionistAvatar BuildReceptionist(Vector3 position, out GameObject bubble, out TMP_Text bubbleText)
        {
            var root = new GameObject("Receptionist");
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 180f, 0f));

            var body = Group("Body", root.transform);
            HospitalAssets.Place("Receptionist", body, Vector3.zero);
            root.AddComponent<CharacterIdle>();

            var canvas = WorldCanvas("SpeechBubble", root.transform, new Vector3(1.05f, 1.8f, 0f), 180f, new Vector2(1400f, 420f), addRaycaster: false);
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
            TreatmentRoomShell(env);
            var props = Group("TreatmentRoomProps", env);

            var bed = HospitalAssets.Place("HospitalBed", props, new Vector3(0f, 0f, BedZ), 180f);
            HospitalAssets.AddCollider(bed);
            foreach (var part in bed.GetComponentsInChildren<MeshRenderer>())
                if (part.name.Contains("Blanket")) part.gameObject.SetActive(false);

            HospitalAssets.Place("Headwall", props, new Vector3(0f, 1.65f, 3.438f), 180f);
            HospitalAssets.Place("ExamLamp", props, new Vector3(0.35f, 2.92f, 2.45f), 180f);

            HospitalAssets.AddCollider(HospitalAssets.Place("BedsideCabinet", props, new Vector3(-1.3f, 0f, 3.13f), 180f));
            HospitalAssets.Place("VaseFlowers", props, new Vector3(-1.42f, 0.826f, 3.18f), 150f);
            HospitalAssets.Place("WaterGlass", props, new Vector3(-1.12f, 0.826f, 3.02f));
            HospitalAssets.Place("IVPole", props, new Vector3(-0.88f, 0f, 2.35f), 165f);
            HospitalAssets.AddCollider(HospitalAssets.Place("OverbedTable", props, new Vector3(-1.35f, 0f, 1.3f), 25f));
            HospitalAssets.Place("RollingStool", props, new Vector3(1f, 0f, 1.75f), 200f);

            HospitalAssets.AddCollider(HospitalAssets.Place("SideTable", props, new Vector3(3.1f, 0f, -0.55f), -90f));
            HospitalAssets.Place("VaseFlowers", props, new Vector3(3.16f, 0.7f, -0.45f), -60f);
            HospitalAssets.Place("WaterGlass", props, new Vector3(2.98f, 0.7f, -0.72f));
            HospitalAssets.AddCollider(HospitalAssets.Place("Armchair", props, new Vector3(3f, 0f, 0.35f), -100f));
            HospitalAssets.AddCollider(HospitalAssets.Place("Armchair", props, new Vector3(2.95f, 0f, -1.45f), -72f));
            HospitalAssets.Place("Wastebasket", props, new Vector3(3.24f, 0f, -2.15f));
            HospitalAssets.Place("PottedPlant", props, new Vector3(2.95f, 0f, 2.95f), 35f);

            HospitalAssets.Place("HandSanitiser", env, new Vector3(1.2f, 1.2f, WallThickness - 3.5f));
            HospitalAssets.Place("GloveBoxHolder", env, new Vector3(WallThickness - 3.5f, 1.35f, 2.4f), 90f);
            HospitalAssets.Place("WallClock", env, new Vector3(WallThickness - 3.5f, 2.05f, 0.6f), 90f);
            Sign("RoomSign", env, "Treatment Room", new Vector3(2.2f, 2.45f, -3.453f), 180f, 1.6f, TextDark, new Vector2(2.4f, 0.3f));

            var patientBody = BuildPatient(props, out var patientBubble, out var patientSpeech);
            var ctg = BuildCtgMonitor(props);
            BuildBedsideMonitor(props, ctg);
            BuildCasePanel(ctg, patientBody, patientBubble, patientSpeech);
            AddPlayer(new Vector3(0f, 0f, -2f), 0f, 7f);
            Save(scene, SceneNames.TreatmentRoom);
        }

        static void TreatmentRoomShell(Transform shell)
        {
            const float half = 3.5f - WallThickness, doorX = 2.2f;
            ModernShell(shell, 7f, 7f, 3f, "TreatmentRoom_Ceiling", "TreatmentRoom_Floor", 'B');
            HospitalAssets.Place("AccentPanel", shell, new Vector3(0f, 0f, half), 180f);
            HospitalAssets.Place("RoomWindow", shell, new Vector3(half, 0f, 1.35f), -90f);

            HospitalAssets.AddCollider(HospitalAssets.Place("Door", shell, new Vector3(doorX, 0f, -half)));
            HospitalAssets.Place("LightSwitch", shell, new Vector3(1.5f, 1.05f, -half));
            HospitalAssets.Place("FramedPicture", shell, new Vector3(half, 1.25f, -0.6f), -90f);
            HospitalAssets.Place("Socket", shell, new Vector3(half, 0.32f, -0.05f), -90f);
            HospitalAssets.Place("Socket", shell, new Vector3(-half, 0.32f, 0.4f), 90f);
        }

        static Transform BuildPatient(Transform parent, out GameObject bubble, out TMP_Text speech)
        {
            var root = Group("Patient", parent);
            root.localPosition = new Vector3(0f, 0.77f, BedZ + 0.21f);
            root.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var hips = new Vector3(0.08f, -0.12f, 0f);
            var backrest = Group("Backrest", root);
            backrest.localRotation = Quaternion.Euler(0f, 0f, -30f);
            backrest.localPosition = hips - backrest.localRotation * hips;
            var body = Group("Body", backrest);

            foreach (var blanket in new[] { false, true })
            {
                var model = HospitalAssets.Place("Patient", parent, new Vector3(0f, 0f, BedZ), 180f);
                model.name = blanket ? "Blanket" : "Model";
                if (blanket) model.transform.localScale = new Vector3(1.02f, 1.03f, 1f);
                model.transform.SetParent(blanket ? root : body, true);
                foreach (var part in model.GetComponentsInChildren<Renderer>())
                    part.gameObject.SetActive(!part.name.EndsWith("IVLine") && part.name.EndsWith("Blanket") == blanket);
            }
            root.gameObject.AddComponent<CharacterIdle>();

            var canvas = WorldCanvas("SpeechBubble", root, new Vector3(0f, 0.95f, -0.75f), -90f, new Vector2(1250f, 260f), addRaycaster: false);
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
            var position = new Vector3(1.7f, 1.42f, 0.95f);
            const float yaw = 28f;
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var forward = rotation * Vector3.forward;

            var device = Group("CtgMonitor", props);
            var frame = Box("Frame", device, position + forward * 0.035f, new Vector3(1.0f, 0.68f, 0.05f), darkMat);
            frame.transform.localRotation = rotation;
            var metal = HospitalAssets.Get("MetalSatin");
            var back = Box("BackCover", device, position + forward * 0.075f, new Vector3(0.5f, 0.34f, 0.04f), HospitalAssets.Get("PlasticWhite"));
            back.transform.localRotation = rotation;
            var ground = new Vector3(position.x, 0f, position.z) + forward * 0.12f;
            Primitive(PrimitiveType.Cylinder, "Post", device, ground + Vector3.up * 0.76f, new Vector3(0.05f, 0.74f, 0.05f), metal, false);
            foreach (var turn in new[] { 0f, 90f })
            {
                var leg = Box("Leg", device, ground + Vector3.up * 0.045f, new Vector3(0.66f, 0.03f, 0.06f), metal);
                leg.transform.localRotation = Quaternion.Euler(0f, yaw + 45f + turn, 0f);
                foreach (var end in new[] { -0.3f, 0.3f })
                    Primitive(PrimitiveType.Cylinder, "Castor", device, ground + leg.transform.localRotation * new Vector3(end, 0f, 0f) + Vector3.up * 0.016f, new Vector3(0.05f, 0.015f, 0.05f), darkMat, false);
            }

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

        static void BuildBedsideMonitor(Transform props, ContractionMonitor source)
        {
            const float width = 1100f, height = 619f;
            var device = HospitalAssets.Place("PatientMonitor", props, new Vector3(1.05f, 0f, 2.85f), 196f);
            HospitalAssets.AddCollider(device);
            var canvas = WorldCanvas("BedsideMonitorUI", device.transform, new Vector3(0f, 1.455f, 0.08f), 180f, new Vector2(width, height), addRaycaster: false);
            canvas.transform.localScale = Vector3.one * (0.5f / width);
            var panel = Panel("Screen", canvas.transform, new Color(0.02f, 0.07f, 0.06f, 1f));
            Stretch(panel, 0f);

            var graph = new GameObject("Graph", typeof(RectTransform), typeof(RawImage));
            graph.transform.SetParent(panel.transform, false);
            graph.GetComponent<RawImage>().raycastTarget = false;
            Stretch(graph, 24f, top: 24f, height: 430f);
            var stats = UIText("Stats", panel.transform, "", 34f, Color.white);
            Stretch(stats.gameObject, 24f, top: 464f, height: 60f);
            var vitals = UIText("Vitals", panel.transform, "", 34f, new Color(0.6f, 0.85f, 1f));
            Stretch(vitals.gameObject, 24f, top: 532f, height: 60f);

            var mirror = canvas.gameObject.AddComponent<MonitorMirror>();
            var sourceFields = new SerializedObject(source);
            SetRef(mirror, "sourceGraph", sourceFields.FindProperty("graph").objectReferenceValue);
            SetRef(mirror, "sourceStats", sourceFields.FindProperty("statsText").objectReferenceValue);
            SetRef(mirror, "sourceVitals", sourceFields.FindProperty("vitalsText").objectReferenceValue);
            SetRef(mirror, "graph", graph.GetComponent<RawImage>());
            SetRef(mirror, "stats", stats);
            SetRef(mirror, "vitals", vitals);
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
            SetFloat(flow, "lateralAngle", 45f);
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
            const float face = 4f - WallThickness;
            ModernShell(env, 8f, 8f, 3f, "AnatomyLab_Ceiling", "AnatomyLab_Floor", 'B');
            var props = Group("AnatomyLabProps", env);

            HospitalAssets.AddCollider(HospitalAssets.Place("LabTable", props, new Vector3(0f, 0f, 1.2f)));
            HospitalAssets.Place("LabStool", props, new Vector3(-0.65f, 0f, 2.1f), 20f);
            HospitalAssets.Place("LabStool", props, new Vector3(0.7f, 0f, 2.15f), 65f);
            HospitalAssets.Place("LabStool", props, new Vector3(-1.5f, 0f, 1.35f), 100f);

            Primitive(PrimitiveType.Cylinder, "Pedestal", props, new Vector3(0f, 1.05f, 1.2f), new Vector3(0.3f, 0.15f, 0.3f), metalMat, true);
            Primitive(PrimitiveType.Sphere, "PelvisModelPlaceholder", props, new Vector3(0f, 1.38f, 1.2f), new Vector3(0.5f, 0.35f, 0.35f), boneMat, true);
            Sign("ModelLabel", props, "3D pelvis model goes here", new Vector3(0f, 0.8f, 0.765f), 0f, 1.2f, Color.white, new Vector2(2f, 0.12f));

            HospitalAssets.Place("LabWhiteboard", props, new Vector3(0f, 0.904f, face), 180f);
            Sign("WhiteboardText", props, "Pelvis & pelvic floor\n<size=60%>bones, ligaments, muscles</size>", new Vector3(0f, 1.98f, face - 0.02f), 0f, 3f, TextDark, new Vector2(3f, 0.6f));

            HospitalAssets.AddCollider(HospitalAssets.Place("LabCabinet", props, new Vector3(-face, 0f, 0.63f), 90f));
            HospitalAssets.AddCollider(HospitalAssets.Place("Bookcase", props, new Vector3(-face, 0f, 1.95f), 90f));
            HospitalAssets.Place("RoomWindow", env, new Vector3(face, 0f, 1f), -90f);
            HospitalAssets.Place("PottedPlant", props, new Vector3(3.35f, 0f, 3.35f), 35f);
            HospitalAssets.Place("Wastebasket", props, new Vector3(3.7f, 0f, -0.9f));
            HospitalAssets.Place("GloveBoxHolder", env, new Vector3(-face, 1.35f, -0.35f), 90f);
            HospitalAssets.Place("WallClock", env, new Vector3(face, 2.05f, -0.75f), -90f);
            HospitalAssets.AddCollider(HospitalAssets.Place("Door", env, new Vector3(2.5f, 0f, -face)));
            HospitalAssets.Place("LightSwitch", env, new Vector3(1.8f, 1.05f, -face));
            HospitalAssets.Place("HandSanitiser", env, new Vector3(1.5f, 1.2f, -face));
            Sign("RoomSign", env, "Anatomy Lab", new Vector3(2.5f, 2.45f, 0.015f - face), 180f, 1.6f, TextDark, new Vector2(2.4f, 0.3f));

            RoomPanel("Anatomy Lab", new Vector3(1.5f, 1.45f, -0.4f), 38f,
                "Interactive pelvis and pelvic floor models will go on the table.");
            AddPlayer(new Vector3(0f, 0f, -2.2f), 0f, 8f);
            Save(scene, SceneNames.AnatomyLab);
        }

        static void BuildTestRoom()
        {
            var scene = NewScene();
            var env = Group("Environment", null);
            const float face = 3.5f - WallThickness;
            ModernShell(env, 7f, 7f, 3f, "ExamRoom_Ceiling", "ExamRoom_Floor", 'B');
            var props = Group("TestRoomProps", env);

            foreach (var place in new[] { new Vector3(0f, 0f, -1.3f), new Vector3(-1.8f, 0f, 0.6f), new Vector3(0f, 0f, 0.6f), new Vector3(1.8f, 0f, 0.6f) })
            {
                HospitalAssets.AddCollider(HospitalAssets.Place("StudentDesk", props, place));
                if (place.z > 0f) HospitalAssets.Place("StudentChair", props, place + new Vector3(0f, 0f, -0.55f));
            }
            HospitalAssets.Place("WallScreen", props, new Vector3(0f, 0.956f, face), 180f);
            Sign("BoardText", props, "Exam\n<size=55%>Questions will appear here</size>", new Vector3(0f, 1.72f, face - 0.07f), 0f, 3.5f, Color.white, new Vector2(3.2f, 1.3f));

            HospitalAssets.AddCollider(HospitalAssets.Place("Bookcase", props, new Vector3(-face, 0f, 1.5f), 90f));
            HospitalAssets.Place("PinBoard", props, new Vector3(face, 1.15f, 2f), -90f);
            HospitalAssets.Place("RoomWindow", env, new Vector3(face, 0f, -0.25f), -90f);
            HospitalAssets.Place("WallClock", env, new Vector3(face, 2.05f, 1.22f), -90f);
            HospitalAssets.Place("PottedPlant", props, new Vector3(-3f, 0f, 3f), 35f);
            HospitalAssets.Place("FramedPicture", props, new Vector3(-face, 1.25f, -0.8f), 90f);
            HospitalAssets.Place("Wastebasket", props, new Vector3(3.24f, 0f, -2.6f));
            HospitalAssets.AddCollider(HospitalAssets.Place("Door", env, new Vector3(2.2f, 0f, -face)));
            HospitalAssets.Place("LightSwitch", env, new Vector3(1.5f, 1.05f, -face));
            Sign("RoomSign", env, "Exam Room", new Vector3(2.2f, 2.45f, -3.453f), 180f, 1.6f, TextDark, new Vector2(2.4f, 0.3f));

            RoomPanel("Exam Room", new Vector3(1.4f, 1.45f, -0.6f), 40f,
                "The quiz (multiple choice, labelling) will run here.");
            AddPlayer(new Vector3(0f, 0f, -2.15f), 0f, 7f);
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

        static void AddPlayer(Vector3 position, float yaw, float roomWidth)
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
            if (prefab != null)
            {
                var bounds = new SerializedObject(player.AddComponent<RoomPlayer>());
                bounds.FindProperty("roomSize").vector2Value = new Vector2(roomWidth, roomWidth);
                bounds.ApplyModifiedPropertiesWithoutUndo();
            }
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

        static void FeatureWall(Transform parent, float wallZ)
        {
            HospitalAssets.Place("ModernFeatureWall", parent, new Vector3(0f, 0f, wallZ - 0.04f), 180f);
            HospitalAssets.Place("HospitalCross", parent, new Vector3(-1.27f, 2.36f, wallZ - 0.07f), 180f);
            Sign("HospitalSign", parent, "PelVR Teaching Hospital", new Vector3(0.22f, 2.55f, wallZ - 0.085f), 0f, 2f, Color.white, new Vector2(4f, 0.6f));
        }

        static void ModernShell(Transform parent, float width, float depth, float height, string ceiling, string floorModel, char woodWall,
            bool panelled = false)
        {
            const float t = 0.2f, thickness = 0.08f;
            var shell = Group("RoomShell", parent);
            var floor = Box("Floor", shell, new Vector3(0f, -0.05f, 0f), new Vector3(width, 0.1f, depth), HospitalAssets.Get("FloorLight"));
            MakeTeleportable(floor);
            var solids = new[]
            {
                floor,
                Box("Wall_Back", shell, new Vector3(0f, height / 2f, depth / 2f + t / 2f), new Vector3(width + 2 * t, height, t), HospitalAssets.Get("WarmStone")),
                Box("Wall_Front", shell, new Vector3(0f, height / 2f, -depth / 2f - t / 2f), new Vector3(width + 2 * t, height, t), HospitalAssets.Get("WarmStone")),
                Box("Wall_Left", shell, new Vector3(-width / 2f - t / 2f, height / 2f, 0f), new Vector3(t, height, depth), HospitalAssets.Get("WarmStone")),
                Box("Wall_Right", shell, new Vector3(width / 2f + t / 2f, height / 2f, 0f), new Vector3(t, height, depth), HospitalAssets.Get("WarmStone")),
            };
            foreach (var solid in solids) solid.GetComponent<MeshRenderer>().enabled = false;

            HospitalAssets.Place(floorModel, shell, Vector3.zero, 180f);
            HospitalAssets.WithoutShadows(HospitalAssets.Place(ceiling, shell, new Vector3(0f, height, 0f), 180f));

            if (panelled) WallModules(shell, width, depth, woodWall);
            else
            {
                var walls = Group("Walls", shell);
                foreach (var wall in "BFLR")
                {
                    float length = wall == 'B' || wall == 'F' ? width : depth;
                    var piece = HospitalAssets.Place($"{(wall == woodWall ? "WoodWall" : "StoneWall")}_{Mathf.RoundToInt(length)}m", walls, OnWall(wall, width, depth, 0f), WallYaw(wall));
                    piece.transform.localScale = new Vector3(1f, (height - thickness) / 2.92f, 1f);
                }
            }

            var lights = Group("CeilingLights", shell);
            int nx = Mathf.Max(1, Mathf.RoundToInt(width / 3.3f)), nz = Mathf.Max(1, Mathf.RoundToInt(depth / 3.3f));
            for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                    AddAreaLight(lights, new Vector3((ix - (nx - 1) / 2f) * 3f, height - 0.15f, (iz - (nz - 1) / 2f) * 3f));
        }

        static float WallYaw(char wall) => wall == 'B' ? 180f : wall == 'L' ? 90f : wall == 'R' ? -90f : 0f;

        static Vector3 OnWall(char wall, float width, float depth, float along) => wall switch
        {
            'B' => new Vector3(along, 0f, depth / 2f),
            'F' => new Vector3(along, 0f, -depth / 2f),
            'L' => new Vector3(-width / 2f, 0f, along),
            _ => new Vector3(width / 2f, 0f, along),
        };

        static void WallModules(Transform shell, float width, float depth, char woodWall)
        {
            const float module = 1.25f, windowCentre = 1.5f * module;
            var panels = Group("WallPanels", shell);
            HospitalAssets.Place("TallWindow", panels, OnWall('L', width, depth, windowCentre), 90f);
            foreach (var wall in "BFLR")
            {
                int count = Mathf.RoundToInt((wall == 'B' || wall == 'F' ? width : depth) / module);
                for (int i = 0; i < count; i++)
                {
                    float along = (i - (count - 1) / 2f) * module;
                    if (wall == 'L' && Mathf.Abs(windowCentre - along) < 1.5f * module) continue;
                    var model = wall == woodWall ? "WoodPanel" : (i * 5 + wall) % 3 == 0 ? "StonePanel_B" : "StonePanel_A";
                    HospitalAssets.Place(model, panels, OnWall(wall, width, depth, along), WallYaw(wall));
                }
            }
        }

        static void AddAreaLight(Transform parent, Vector3 position)
        {
            var go = new GameObject("AreaLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Rectangle;
            light.areaSize = new Vector2(1.6f, 1.6f);
            light.range = 9f;
            light.intensity = 1.05f;
            light.color = new Color(1f, 0.99f, 0.975f);
            light.lightmapBakeType = LightmapBakeType.Baked;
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

        static void SetFloat(Object target, string property, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).floatValue = value;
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
