using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace PelVR.UI.Editor
{
    /// <summary>
    /// Builds the shared room prefabs (VR keyboard, settings panel, room nav bar), the Lobby scene,
    /// starter Assessment / AI Q&A room scenes, and the build profile scene list.
    /// </summary>
    public static class LobbyBuilder
    {
        public const string KeyboardPrefabPath = "Assets/Prefabs/UI/PelVR_VirtualKeyboard.prefab";
        public const string SettingsPrefabPath = "Assets/Prefabs/UI/PelVR_SettingsPanel.prefab";
        public const string NavBarPrefabPath = "Assets/Prefabs/UI/PelVR_RoomNavBar.prefab";
        internal const string MaterialDir = "Assets/Art/Materials";
        const string LobbyScenePath = "Assets/Scenes/Lobby.unity";
        internal const string AssessmentScenePath = "Assets/Scenes/AssessmentRoom.unity";
        const string AIScenePath = "Assets/Scenes/AIQARoom.unity";
        internal const string AnatomyScenePath = "Assets/Scenes/AnatomyLearning.unity";
        internal const float EyeHeight = 1.6f;
        internal const float SettingsDistance = 0.85f;

        static UITheme Theme => UITheme.Current;

        [MenuItem("PelVR/Lobby/Build Room Prefabs", priority = 40)]
        public static void BuildRoomPrefabs()
        {
            Save(BuildKeyboard(), KeyboardPrefabPath);
            Save(BuildSettingsPanel(), SettingsPrefabPath);
            Save(BuildNavBar(), NavBarPrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("PelVR room prefabs built: keyboard, settings panel, room nav bar.");
        }

        [MenuItem("PelVR/Lobby/Build Lobby and Room Scenes", priority = 41)]
        static void BuildScenesFromMenu()
        {
            bool overwrite = !File.Exists(LobbyScenePath) ||
                             EditorUtility.DisplayDialog("Rebuild Lobby", "Lobby.unity exists. Rebuild it from scratch?",
                                 "Rebuild", "Keep");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScenes(overwrite);
        }

        /// <summary>Room scenes are only created when missing, so later work in them is never overwritten.</summary>
        public static void BuildScenes(bool overwriteLobby)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(KeyboardPrefabPath) == null) BuildRoomPrefabs();

            if (overwriteLobby || !File.Exists(LobbyScenePath)) BuildLobbyScene();
            if (!File.Exists(AssessmentScenePath)) LearningBuilder.BuildAssessmentRoom();
            if (!File.Exists(AIScenePath))
                BuildRoomScene(AIScenePath, "AI Q&A Room",
                    "The AI assistant is being built and is not connected to a server yet. Use the bar below to return to the lobby.");

            UpdateBuildScenes();
            EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);
        }

        // ------------------------------------------------------------------ prefabs

        static GameObject BuildKeyboard()
        {
            var theme = Theme;
            var root = UIKitBuilder.BuildPanel(theme, "PelVR_VirtualKeyboard", "Keyboard", new Vector2(1200f, 670f));
            ConfigurePanel(root, "Keyboard", startOpen: false, group: null);
            root.GetComponent<PanelPlacement>().Configure(0.85f, 0f, -0.42f, false, true, false, 40f);
            var content = root.transform.Find("Content");
            content.GetComponent<VerticalLayoutGroup>().spacing = 10f;
            content.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;

            var previewBox = UIKitBuilder.NewUI("Preview", content);
            UIKitBuilder.AddImage(previewBox, theme.controlSprite, ThemeColor.PanelBackgroundStrong);
            Layout(previewBox, 76f);
            var preview = UIKitBuilder.Label(previewBox.transform, "Text", "", TextStyle.Heading, ThemeColor.TextPrimary,
                TextAlignmentOptions.MidlineLeft);
            UIKitBuilder.Stretch(preview.gameObject, 24f, 24f, 0f, 0f);
            preview.textWrappingMode = TextWrappingModes.NoWrap;
            preview.overflowMode = TextOverflowModes.Truncate;

            KeyRow(content, "Numbers", "1234567890", "1234567890");

            var letters = Stack(content, "Letters");
            KeyRow(letters, "Row1", "qwertyuıopğü", "QWERTYUIOPĞÜ");
            KeyRow(letters, "Row2", "asdfghjklşi", "ASDFGHJKLŞİ");
            KeyRow(letters, "Row3", "zxcvbnmöç-'", "ZXCVBNMÖÇ-'");

            var accents = Stack(content, "Accents");
            KeyRow(accents, "Row1", "áàâãéêíóôõ", "ÁÀÂÃÉÊÍÓÔÕ");
            KeyRow(accents, "Row2", "úüçñ.,-'()", "ÚÜÇÑ.,-'()");
            KeyRow(accents, "Row3", "@&/?!:;_", "@&/?!:;_");

            var bottom = Row(content, "Controls");
            SpecialKey(bottom, "Shift", "Shift", VirtualKeyboardKey.KeyType.Shift, 150f);
            SpecialKey(bottom, "Accents", "àé ?", VirtualKeyboardKey.KeyType.Accents, 150f);
            var space = SpecialKey(bottom, "Space", "Space", VirtualKeyboardKey.KeyType.Space, 300f);
            space.GetComponent<LayoutElement>().flexibleWidth = 1f;
            SpecialKey(bottom, "Clear", "Clear", VirtualKeyboardKey.KeyType.Clear, 130f, SelectableVariant.Ghost);
            SpecialKey(bottom, "Delete", "Delete", VirtualKeyboardKey.KeyType.Backspace, 150f);
            SpecialKey(bottom, "Done", "Done", VirtualKeyboardKey.KeyType.Submit, 150f, SelectableVariant.Primary);

            root.AddComponent<VirtualKeyboard>().Configure(preview, letters.gameObject, accents.gameObject);
            return root;
        }

        internal static Transform Stack(Transform parent, string name)
        {
            var go = UIKitBuilder.NewUI(name, parent);
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return go.transform;
        }

        internal static Transform Row(Transform parent, string name)
        {
            var go = UIKitBuilder.NewUI(name, parent);
            var layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return go.transform;
        }

        static void KeyRow(Transform parent, string name, string lower, string upper)
        {
            var row = Row(parent, name);
            for (int i = 0; i < lower.Length; i++)
            {
                string l = lower[i].ToString();
                string u = upper[i].ToString();
                var key = UIKitBuilder.BuildButton(Theme, $"Key_{l}", SelectableVariant.Secondary, l, 84f);
                key.transform.SetParent(row, false);
                var label = key.transform.Find("Label").GetComponent<TMP_Text>();
                key.AddComponent<VirtualKeyboardKey>().Configure(VirtualKeyboardKey.KeyType.Character, l, u, label);
            }
        }

        static GameObject SpecialKey(Transform row, string name, string text, VirtualKeyboardKey.KeyType type,
            float width, SelectableVariant variant = SelectableVariant.Secondary)
        {
            var key = UIKitBuilder.BuildButton(Theme, $"Key_{name}", variant, text, width);
            key.transform.SetParent(row, false);
            var label = key.transform.Find("Label").GetComponent<TMP_Text>();
            key.AddComponent<VirtualKeyboardKey>().Configure(type, null, null, label);
            return key;
        }

        static GameObject BuildSettingsPanel()
        {
            var theme = Theme;
            var root = UIKitBuilder.BuildPanel(theme, "PelVR_SettingsPanel", "Settings", new Vector2(760f, 600f));
            ConfigurePanel(root, "Settings", startOpen: false, group: "overlay");
            // Closer than every room panel (lab panels sit at 1.05 m), so it always opens in front of them
            // instead of cutting through whichever panel the user was looking at.
            root.GetComponent<PanelPlacement>().Configure(SettingsDistance, 0f, -0.15f, false);
            // Same navy as other panels but fully opaque, so room panels behind it don't show through.
            root.transform.Find("Background").GetComponent<ThemedGraphic>().Configure(ThemeColor.Primary);
            var content = root.transform.Find("Content");

            Text(content, "Changes are saved on this headset.", TextStyle.Caption, ThemeColor.TextMuted);
            var textSize = Prefab(UIKitBuilder.SliderPath, content, "TextSize");
            SetLabel(textSize, "Text size");
            var volume = Prefab(UIKitBuilder.SliderPath, content, "Volume");
            SetLabel(volume, "Interface volume");

            var row = Row(content, "Actions");
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            var recenter = Prefab(UIKitBuilder.GhostButtonPath, row, "Recenter");
            SetLabel(recenter, "Recenter panels");
            recenter.AddComponent<RecenterButton>();
            var restore = Prefab(UIKitBuilder.SecondaryButtonPath, row, "RestoreDefaults");
            SetLabel(restore, "Restore defaults");

            root.AddComponent<SettingsPanelController>().Configure(
                textSize.transform.Find("Slider").GetComponent<Slider>(),
                volume.transform.Find("Slider").GetComponent<Slider>(),
                restore.GetComponent<Button>());
            return root;
        }

        /// <summary>Small bar that follows the user at waist height: Lobby, Settings, Recenter.</summary>
        static GameObject BuildNavBar()
        {
            var theme = Theme;
            var root = UIKitBuilder.NewUI("PelVR_RoomNavBar", null);
            ((RectTransform)root.transform).sizeDelta = new Vector2(760f, 112f);
            root.transform.localScale = Vector3.one * theme.worldCanvasScale;
            root.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            root.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            root.AddComponent<TrackedDeviceGraphicRaycaster>();
            root.AddComponent<CanvasGroup>();
            root.AddComponent<UIPanel>();
            ConfigurePanel(root, "RoomNavBar", startOpen: true, group: null);
            root.AddComponent<PanelPlacement>().Configure(0.75f, 0f, -0.55f, true, true, true, 45f);

            var background = UIKitBuilder.NewUI("Background", root.transform);
            UIKitBuilder.Stretch(background);
            UIKitBuilder.AddImage(background, theme.pillSprite, ThemeColor.PanelBackground).raycastTarget = true;
            background.AddComponent<PanelDragHandle>();

            var row = Row(root.transform, "Buttons");
            UIKitBuilder.Stretch(row.gameObject, 20f, 20f, 20f, 20f);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;

            var lobby = Prefab(UIKitBuilder.SecondaryButtonPath, row, "Lobby");
            SetLabel(lobby, "Lobby");
            lobby.AddComponent<RoomButton>().Room = Room.Lobby;
            var settings = Prefab(UIKitBuilder.SecondaryButtonPath, row, "Settings");
            SetLabel(settings, "Settings");
            settings.AddComponent<PanelButton>().Configure(PanelButton.PanelAction.Toggle, null, "Settings");
            var recenter = Prefab(UIKitBuilder.GhostButtonPath, row, "Recenter");
            SetLabel(recenter, "Recenter");
            recenter.AddComponent<RecenterButton>();
            return root;
        }

        // ------------------------------------------------------------------ scenes

        static void BuildLobbyScene()
        {
            var scene = NewRoomScene(new Color(0.11f, 0.16f, 0.25f));
            BuildLobbyUI();
            EditorSceneManager.SaveScene(scene, LobbyScenePath);
        }

        /// <summary>
        /// The lobby UI (keyboard, settings, main panel with name and room tiles, guide with its avatar) in the active
        /// scene, laid out around a player standing at the world origin. Returns the root objects it created.
        /// </summary>
        internal static List<GameObject> BuildLobbyUI()
        {
            var scene = SceneManager.GetActiveScene();
            var before = new HashSet<GameObject>(scene.GetRootGameObjects());
            var theme = Theme;

            Prefab(KeyboardPrefabPath, null, "Keyboard");
            Prefab(SettingsPrefabPath, null, "Settings").SetActive(false);

            // Main panel, straight ahead.
            var main = ScenePanel("Lobby_Main", "Main Lobby", new Vector2(980f, 900f), 0f, 1.45f, -0.12f);
            main.transform.Find("Header/CloseButton").gameObject.SetActive(false);
            main.GetComponent<PanelPlacement>().Configure(1.45f, 0f, -0.12f, false, false, true);
            var content = main.transform.Find("Content");

            BuildLogo(content, theme);
            var welcome = Text(content, "Welcome to PelVR", TextStyle.Title, ThemeColor.TextPrimary);
            Text(content, "Learn the bones and muscles of the pelvis in 3D, practise with guided activities and check what you know.",
                TextStyle.Body, ThemeColor.TextMuted);

            Text(content, "YOUR NAME", TextStyle.Caption, ThemeColor.AccentSoft).fontStyle = FontStyles.Bold;
            var nameField = Prefab(UIKitBuilder.InputFieldPath, content, "NameField").GetComponent<TMP_InputField>();
            ((TMP_Text)nameField.placeholder).text = "Type your name";
            nameField.gameObject.AddComponent<KeyboardInputBinder>();
            var hint = Text(content, "", TextStyle.Caption, ThemeColor.TextMuted);

            var grid = UIKitBuilder.NewUI("Rooms", content);
            var gridLayout = grid.AddComponent<GridLayoutGroup>();
            gridLayout.cellSize = new Vector2(450f, 132f);
            gridLayout.spacing = new Vector2(16f, 16f);
            gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gridLayout.constraintCount = 2;
            gridLayout.childAlignment = TextAnchor.UpperCenter;
            Layout(grid, 280f);

            Tile(grid.transform, UIKitBuilder.PrimaryButtonPath, "AnatomyLaboratory", "Anatomy Laboratory",
                "Explore the 3D pelvis layer by layer", true).AddComponent<RoomButton>().Room = Room.AnatomyLaboratory;
            Tile(grid.transform, UIKitBuilder.SecondaryButtonPath, "AssessmentRoom", "Assessment Room",
                "Test your knowledge", false).AddComponent<RoomButton>().Room = Room.AssessmentRoom;
            Tile(grid.transform, UIKitBuilder.SecondaryButtonPath, "AIAssistant", "AI Assistant",
                "Ask questions about the anatomy", false).AddComponent<PanelButton>()
                .Configure(PanelButton.PanelAction.Open, null, AssistantPanelController.PanelId);
            Tile(grid.transform, UIKitBuilder.SecondaryButtonPath, "Settings", "Settings",
                "Comfort, text size and sound", false).AddComponent<PanelButton>()
                .Configure(PanelButton.PanelAction.Toggle, null, "Settings");

            main.AddComponent<LobbyController>().Configure(welcome, nameField, hint);

            BuildGuide(theme);
            return scene.GetRootGameObjects().Where(go => !before.Contains(go)).ToList();
        }

        static void BuildLogo(Transform parent, UITheme theme)
        {
            var row = Row(parent, "Logo");
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.spacing = 20f;
            Layout(row.gameObject, 96f);

            var emblem = UIKitBuilder.NewUI("Emblem", row);
            UIKitBuilder.AddImage(emblem, theme.circleSprite, ThemeColor.Accent);
            var emblemLayout = emblem.AddComponent<LayoutElement>();
            emblemLayout.preferredWidth = emblemLayout.preferredHeight = 84f;
            var letter = UIKitBuilder.Label(emblem.transform, "Letter", "P", TextStyle.Title, ThemeColor.TextOnAccent,
                TextAlignmentOptions.Center);
            UIKitBuilder.Stretch(letter.gameObject);

            var words = Stack(row, "Words");
            words.GetComponent<VerticalLayoutGroup>().spacing = 0f;
            string teal = ColorUtility.ToHtmlStringRGB(theme.teal);
            Text(words, $"Pel<color=#{teal}>VR</color>", TextStyle.Title, ThemeColor.TextPrimary);
            Text(words, "Interactive 3D Pelvic Floor Anatomy", TextStyle.Caption, ThemeColor.TextMuted);
        }

        static GameObject Tile(Transform parent, string prefabPath, string name, string title, string subtitle, bool primary)
        {
            var tile = Prefab(prefabPath, parent, name);
            var titleLabel = tile.transform.Find("Label").GetComponent<TMP_Text>();
            titleLabel.text = title;
            titleLabel.alignment = TextAlignmentOptions.BottomLeft;
            titleLabel.GetComponent<ThemedGraphic>().Style = TextStyle.Heading;
            UIKitBuilder.Stretch(titleLabel.gameObject, 28f, 20f, 16f, 66f);

            var sub = UIKitBuilder.Label(tile.transform, "Subtitle", subtitle, TextStyle.Caption,
                primary ? ThemeColor.TextOnAccent : ThemeColor.TextMuted, TextAlignmentOptions.TopLeft);
            UIKitBuilder.Stretch(sub.gameObject, 28f, 20f, 72f, 12f);
            return tile;
        }

        static void BuildGuide(UITheme theme)
        {
            const float yaw = -46f;
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

            // Tips panel above the avatar.
            var tips = ScenePanel("Lobby_Guide", "Hi, I'm your guide", new Vector2(640f, 440f), yaw + 4f, 1.6f, 0.02f);
            tips.GetComponent<PanelPlacement>().Configure(1.6f, yaw + 4f, 0.02f, false, false, false);
            var content = tips.transform.Find("Content");
            var body = Text(content, "", TextStyle.Body, ThemeColor.TextPrimary);
            body.GetComponent<LayoutElement>().flexibleHeight = 1f;
            var footer = Row(content, "Footer");
            var step = Text(footer, "1 / 4", TextStyle.Caption, ThemeColor.TextMuted);
            step.GetComponent<LayoutElement>().flexibleWidth = 1f;
            var back = Prefab(UIKitBuilder.GhostButtonPath, footer, "Back");
            SetLabel(back, "Back");
            SetWidth(back, 150f);
            var next = Prefab(UIKitBuilder.PrimaryButtonPath, footer, "Next");
            SetLabel(next, "Next");
            SetWidth(next, 170f);
            var titleLabel = tips.transform.Find("Header/Title").GetComponent<TMP_Text>();
            tips.AddComponent<OnboardingGuide>().Configure(titleLabel, body, step, back.GetComponent<Button>(),
                next.GetComponent<Button>(), next.transform.Find("Label").GetComponent<TMP_Text>(),
                tips.GetComponent<UIPanel>());

            // Placeholder avatar standing below the tips panel.
            var avatar = new GameObject("GuideAvatar");
            avatar.transform.position = dir * 1.95f;
            avatar.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
            var collider = avatar.AddComponent<CapsuleCollider>();
            collider.center = new Vector3(0f, 0.7f, 0f);
            collider.height = 1.4f;
            collider.radius = 0.3f;
            avatar.AddComponent<XRSimpleInteractable>();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(avatar.transform, false);
            Primitive(PrimitiveType.Capsule, "Body", visual, new Vector3(0f, 0.66f, 0f), new Vector3(0.42f, 0.42f, 0.42f),
                LitMaterial("PelVR_Guide_Body", theme.teal, 0.6f));
            Primitive(PrimitiveType.Sphere, "Head", visual, new Vector3(0f, 1.26f, 0f), Vector3.one * 0.34f,
                LitMaterial("PelVR_Guide_Head", theme.offWhite, 0.7f));
            Primitive(PrimitiveType.Cube, "Visor", visual, new Vector3(0f, 1.28f, 0.14f), new Vector3(0.24f, 0.07f, 0.08f),
                LitMaterial("PelVR_Guide_Visor", theme.navy, 0.9f));
            Primitive(PrimitiveType.Cylinder, "Base", avatar.transform, new Vector3(0f, 0.01f, 0f),
                new Vector3(0.7f, 0.01f, 0.7f), LitMaterial("PelVR_Guide_Base", theme.softCyan, 0.3f));

            avatar.AddComponent<GuideAvatar>().Configure(visual, tips.GetComponent<UIPanel>());
        }

        static void BuildRoomScene(string path, string title, string description)
        {
            var scene = NewRoomScene(new Color(0.12f, 0.15f, 0.2f));
            Prefab(SettingsPrefabPath, null, "Settings").SetActive(false);
            Prefab(NavBarPrefabPath, null, "RoomNavBar");
            BuildRoomInfoPanel(title, description);
            EditorSceneManager.SaveScene(scene, path);
        }

        /// <summary>Panel straight ahead of a player at the origin with the room's title and a short description.</summary>
        internal static GameObject BuildRoomInfoPanel(string title, string description)
        {
            var info = ScenePanel("Room_Info", title, new Vector2(820f, 380f), 0f, 1.5f, -0.05f);
            info.transform.Find("Header/CloseButton").gameObject.SetActive(false);
            info.GetComponent<PanelPlacement>().Configure(1.5f, 0f, -0.05f, false, false, true);
            Text(info.transform.Find("Content"), description, TextStyle.Body, ThemeColor.TextPrimary);
            return info;
        }

        static Scene NewRoomScene(Color floorColor)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            floor.GetComponent<Renderer>().sharedMaterial = LitMaterial($"PelVR_Floor_{ColorUtility.ToHtmlStringRGB(floorColor)}",
                floorColor, 0.25f);

            Prefab(XRSetupBuilder.RigPrefabPath, null, "PelVR_XRRig");
            Prefab(XRSetupBuilder.UISystemsPrefabPath, null, "PelVR_UISystems");
            return scene;
        }

        internal static GameObject ScenePanel(string id, string title, Vector2 size, float yaw, float distance, float height)
        {
            var go = Prefab(UIKitBuilder.PanelPrefabPath, null, id);
            ((RectTransform)go.transform).sizeDelta = size;
            go.GetComponent<UIPanel>().SetTitle(title);
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            go.transform.position = new Vector3(0f, EyeHeight + height, 0f) + dir * distance;
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            return go;
        }

        internal static void UpdateBuildScenes()
        {
            // The hospital rooms are the app; the UI's own room scenes stay in the project but out of the build.
            // The app opens on the lobby (its own UI replaces the hospital main menu, which stays last in the list).
            var names = PelVR.Core.SceneNames.All.Where(n => n != PelVR.Core.SceneNames.MainMenu)
                .Append(PelVR.Core.SceneNames.MainMenu);
            var ordered = names.Select(n => $"{HospitalRoomsBuilder.SceneFolder}/{n}.unity").ToArray();
            var scenes = ordered.Where(File.Exists).Select(p => new EditorBuildSettingsScene(p, true)).ToList();
            foreach (var existing in EditorBuildSettings.scenes)
                if (!ordered.Contains(existing.path))
                    scenes.Add(new EditorBuildSettingsScene(existing.path, false)); // keep, but out of the build
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------------ helpers

        internal static void ConfigurePanel(GameObject root, string id, bool startOpen, string group)
        {
            var so = new SerializedObject(root.GetComponent<UIPanel>());
            so.FindProperty("panelId").stringValue = id;
            so.FindProperty("startOpen").boolValue = startOpen;
            so.FindProperty("exclusiveGroup").stringValue = group ?? string.Empty;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static GameObject Prefab(string path, Transform parent, string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = parent == null && SceneManager.GetActiveScene().IsValid()
                ? (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene())
                : (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (parent != null) go.transform.SetParent(parent, false);
            go.name = name;
            return go;
        }

        internal static TMP_Text Text(Transform parent, string text, TextStyle style, ThemeColor color)
        {
            var label = Prefab(UIKitBuilder.TextPath, parent, "Text").GetComponent<TMP_Text>();
            label.text = text;
            label.GetComponent<ThemedGraphic>().ConfigureText(color, style);
            if (label.GetComponent<LayoutElement>() == null) label.gameObject.AddComponent<LayoutElement>();
            return label;
        }

        internal static void SetLabel(GameObject go, string text) =>
            go.transform.Find("Label").GetComponent<TMP_Text>().text = text;

        internal static void SetWidth(GameObject go, float width)
        {
            var element = go.GetComponent<LayoutElement>();
            element.preferredWidth = width;
            element.minWidth = width;
        }

        internal static void Layout(GameObject go, float height)
        {
            var element = go.GetComponent<LayoutElement>();
            if (element == null) element = go.AddComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;
        }

        static void Primitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale,
            Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        internal static Material LitMaterial(string name, Color color, float smoothness)
        {
            UIKitBuilder.EnsureFolder(MaterialDir);
            string path = $"{MaterialDir}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void Save(GameObject go, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }
    }
}
