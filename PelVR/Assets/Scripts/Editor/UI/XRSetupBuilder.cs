using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace PelVR.UI.Editor
{
    /// <summary>
    /// Creates the shared XR prefabs (rig, UI systems) and a UI sandbox scene for testing the kit
    /// with Quest controllers or the XR Interaction Simulator.
    /// </summary>
    public static class XRSetupBuilder
    {
        const string StarterRigPath =
            "Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
        const string SimulatorPath =
            "Assets/Samples/XR Interaction Toolkit/3.6.1/XR Interaction Simulator/XR Interaction Simulator.prefab";

        public const string RigPrefabPath = "Assets/Prefabs/XR/PelVR_XRRig.prefab";
        public const string UISystemsPrefabPath = "Assets/Prefabs/UI/PelVR_UISystems.prefab";
        const string SandboxScenePath = "Assets/Scenes/Dev/UI_Sandbox.unity";

        // Assumed standing eye height when laying out panels in the editor; runtime placement is head-relative.
        const float EyeHeight = 1.6f;

        [MenuItem("PelVR/XR/Create Rig and UI Systems Prefabs", priority = 20)]
        public static void BuildXRPrefabs()
        {
            UIKitBuilder.EnsureFolder("Assets/Prefabs/XR");
            UIKitBuilder.EnsureFolder("Assets/Prefabs/UI");

            // Prefab variant of the XRI Starter Assets rig: near-far (ray + grab) interactors,
            // UI interaction, teleport, snap/smooth turn and move providers.
            var starter = AssetDatabase.LoadAssetAtPath<GameObject>(StarterRigPath);
            if (starter == null)
            {
                Debug.LogError($"XRI Starter Assets rig not found at {StarterRigPath}. Import the Starter Assets sample.");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath) == null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(starter);
                instance.name = "PelVR_XRRig";
                PrefabUtility.SaveAsPrefabAsset(instance, RigPrefabPath);
                Object.DestroyImmediate(instance);
            }
            ReplaceBrokenRigMaterials();

            // EventSystem driven by XR controllers (and mouse/touch in the editor) + the panel registry.
            var systems = new GameObject("PelVR_UISystems");
            systems.AddComponent<EventSystem>();
            var module = systems.AddComponent<XRUIInputModule>();
            module.enableXRInput = true;
            module.enableMouseInput = true;
            module.enableTouchInput = false;
            module.enableGamepadInput = false;
            module.enableBuiltinActionsAsFallback = true;
            // Lets the same XR ray + trigger that clicks UI also point at and click 3D objects (anatomy structures).
            systems.AddComponent<TrackedDevicePhysicsRaycaster>();
            systems.AddComponent<PanelManager>();
            PrefabUtility.SaveAsPrefabAsset(systems, UISystemsPrefabPath);
            Object.DestroyImmediate(systems);

            AssetDatabase.SaveAssets();
            Debug.Log("PelVR XR prefabs created: PelVR_XRRig, PelVR_UISystems.");
        }

        /// <summary>
        /// The Starter Assets "Unlit_Fresnel" Shader Graph fails to compile in this Unity version
        /// (renders magenta). Override those renderers in our rig variant with a plain URP Unlit material.
        /// </summary>
        static void ReplaceBrokenRigMaterials()
        {
            const string materialPath = "Assets/Art/Materials/PelVR_PokePointer.mat";
            UIKitBuilder.EnsureFolder("Assets/Art/Materials");
            var replacement = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (replacement == null)
            {
                replacement = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                var theme = UITheme.Current;
                replacement.SetColor("_BaseColor", theme != null ? theme.softCyan : Color.cyan);
                AssetDatabase.CreateAsset(replacement, materialPath);
            }

            var root = PrefabUtility.LoadPrefabContents(RigPrefabPath);
            int replaced = 0;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || !materials[i].shader.name.Contains("ErrorShader")) continue;
                    materials[i] = replacement;
                    changed = true;
                }
                if (!changed) continue;
                renderer.sharedMaterials = materials;
                replaced++;
            }
            if (replaced > 0) PrefabUtility.SaveAsPrefabAsset(root, RigPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
            if (replaced > 0) Debug.Log($"PelVR_XRRig: replaced {replaced} renderer material(s) using a broken shader.");
        }

        [MenuItem("PelVR/UI/Create UI Sandbox Scene", priority = 2)]
        public static void BuildSandboxScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(UIKitBuilder.PanelPrefabPath) == null) UIKitBuilder.BuildAll();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath) == null) BuildXRPrefabs();

            UIKitBuilder.EnsureFolder("Assets/Scenes/Dev");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(2f, 1f, 2f);

            Instantiate(RigPrefabPath);
            var systems = Instantiate(UISystemsPrefabPath);
            var manager = systems.GetComponent<PanelManager>();
            if (AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPath) != null) Instantiate(SimulatorPath);

            BuildDemoPanels(manager);

            EditorSceneManager.SaveScene(scene, SandboxScenePath);
            Debug.Log($"UI sandbox scene saved to {SandboxScenePath}.");
        }

        static void BuildDemoPanels(PanelManager manager)
        {
            // Left: controls.
            var controls = InstantiatePanel("Sandbox_Controls", "PelVR UI Kit", new Vector2(760f, 980f), -22f, 1.3f);
            var content = controls.transform.Find("Content");

            AddText(content, "Point with either controller and pull the trigger. Drag the header to move this panel.",
                TextStyle.Body, ThemeColor.TextMuted);

            var row = UIKitBuilder.NewUI("ButtonRow", content);
            var rowLayout = row.AddComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 16f;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = true;
            rowLayout.childForceExpandHeight = false;

            var status = AddText(content, "Last action: none", TextStyle.Caption, ThemeColor.AccentSoft);

            var primary = AddButton(UIKitBuilder.PrimaryButtonPath, row.transform, "Primary");
            var secondary = AddButton(UIKitBuilder.SecondaryButtonPath, row.transform, "Secondary");
            var ghost = AddButton(UIKitBuilder.GhostButtonPath, row.transform, "Ghost");
            BindStatus(primary, status, "Last action: Primary clicked");
            BindStatus(secondary, status, "Last action: Secondary clicked");
            BindStatus(ghost, status, "Last action: Ghost clicked");
            status.transform.SetAsLastSibling();

            SetLabel(Instantiate(UIKitBuilder.TogglePath, content), "Snap turning");
            var slider = Instantiate(UIKitBuilder.SliderPath, content);
            SetLabel(slider, "Volume");
            slider.transform.Find("Slider").GetComponent<Slider>().value = 0.8f;

            var dropdown = Instantiate(UIKitBuilder.DropdownPath, content).GetComponent<TMP_Dropdown>();
            dropdown.options.Clear();
            foreach (var option in new[] { "English", "Türkçe", "Português", "Latina" })
                dropdown.options.Add(new TMP_Dropdown.OptionData(option));
            dropdown.RefreshShownValue();

            var input = Instantiate(UIKitBuilder.InputFieldPath, content).GetComponent<TMP_InputField>();
            ((TMP_Text)input.placeholder).text = "Student name";

            var openInfo = AddButton(UIKitBuilder.SecondaryButtonPath, content, "Toggle info panel");
            openInfo.gameObject.AddComponent<PanelButton>()
                .Configure(PanelButton.PanelAction.Toggle, null, "Sandbox_Info");

            var recenter = AddButton(UIKitBuilder.GhostButtonPath, content, "Recenter panels");
            UnityEventTools.AddVoidPersistentListener(recenter.onClick, new UnityAction(manager.RecenterOpenPanels));

            // Right: scrolling list.
            var list = InstantiatePanel("Sandbox_Scroll", "Scrollable list", new Vector2(640f, 760f), 22f, 1.3f);
            var scroll = Instantiate(UIKitBuilder.ScrollViewPath, list.transform.Find("Content"));
            var scrollContent = scroll.transform.Find("Viewport/Content");
            for (int i = 1; i <= 16; i++)
            {
                var card = Instantiate(UIKitBuilder.CardPath, scrollContent);
                card.transform.Find("Heading").GetComponent<TMP_Text>().text = $"ITEM {i}";
                card.transform.Find("Body").GetComponent<TMP_Text>().text =
                    "Drag with the trigger held or use the thumbstick to scroll.";
            }

            // Hidden panel opened by the button, placed in front of the user when it opens.
            var info = InstantiatePanel("Sandbox_Info", "Info panel", new Vector2(640f, 360f), 0f, 1.0f);
            AddText(info.transform.Find("Content"),
                "Opened through PanelManager by id. Close it with × or the toggle button.",
                TextStyle.Body, ThemeColor.TextPrimary);
            SetStartOpen(info, false);
            info.SetActive(false); // keeps the editor view clean; UIPanel supports starting inactive
        }

        static GameObject InstantiatePanel(string id, string title, Vector2 size, float yaw, float distance)
        {
            var go = Instantiate(UIKitBuilder.PanelPrefabPath);
            go.name = id;
            ((RectTransform)go.transform).sizeDelta = size;
            go.GetComponent<UIPanel>().SetTitle(title);

            const float height = -0.2f;
            var placement = go.GetComponent<PanelPlacement>();
            placement.Configure(distance, yaw, height, false);

            // Author the same pose PanelPlacement would compute for a user at the origin facing +Z.
            var eye = new Vector3(0f, EyeHeight, 0f);
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            go.transform.position = eye + dir * distance + Vector3.up * height;
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            return go;
        }

        static void SetStartOpen(GameObject panel, bool open)
        {
            var so = new SerializedObject(panel.GetComponent<UIPanel>());
            so.FindProperty("startOpen").boolValue = open;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject Instantiate(string prefabPath, Transform parent = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        static Button AddButton(string prefabPath, Transform parent, string text)
        {
            var go = Instantiate(prefabPath, parent);
            go.name = text;
            go.transform.Find("Label").GetComponent<TMP_Text>().text = text;
            return go.GetComponent<Button>();
        }

        static TMP_Text AddText(Transform parent, string text, TextStyle style, ThemeColor color)
        {
            var go = Instantiate(UIKitBuilder.TextPath, parent);
            var label = go.GetComponent<TMP_Text>();
            label.text = text;
            go.GetComponent<ThemedGraphic>().ConfigureText(color, style);
            return label;
        }

        static void SetLabel(GameObject go, string text) =>
            go.transform.Find("Label").GetComponent<TMP_Text>().text = text;

        static void BindStatus(Button button, TMP_Text status, string message) =>
            UnityEventTools.AddStringPersistentListener(button.onClick, new UnityAction<string>(status.SetText), message);
    }
}
