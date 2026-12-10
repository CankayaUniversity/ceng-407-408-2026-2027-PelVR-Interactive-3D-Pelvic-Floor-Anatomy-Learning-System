using PelVR.Core;
using PelVR.Lobby;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using L = PelVR.UI.Editor.LobbyBuilder;
using Lab = PelVR.UI.Editor.AnatomyLabBuilder;

namespace PelVR.UI.Editor
{
    /// <summary>
    /// Puts the PelVR UI into the hospital room scenes (Assets/PelVR/Scenes, built by PelVRSceneBuilder): each room
    /// keeps its environment, player and scripts, and gets the UI added under one root object that is replaced on every
    /// run. Nothing of the room is deleted: objects the UI replaces are only switched off.
    /// </summary>
    public static class HospitalRoomsBuilder
    {
        internal const string SceneFolder = "Assets/PelVR/Scenes";
        const string UIRootName = "PelVR_UI";
        const string AssessmentRootName = "PelVR_Assessment";

        // Where the player starts in the anatomy lab: in front of the lab table, so the model floats above it.
        static readonly Vector3 LabPlayerPosition = new Vector3(0f, 0f, 0.2f);

        static string ScenePath(string sceneName) => $"{SceneFolder}/{sceneName}.unity";

        [MenuItem("PelVR/Integration/Add UI to Hospital Rooms", priority = 0)]
        static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAll();
        }

        public static void BuildAll()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(L.KeyboardPrefabPath) == null) L.BuildRoomPrefabs();

            EditScene(SceneNames.Lobby, scene =>
            {
                var root = SharedUI(scene, withNavBar: true);
                Under(L.Prefab(L.KeyboardPrefabPath, null, "Keyboard"), root);
                FixLobbyNameEntry(scene);
            });

            // The laboratory builder manages its own root (and its UI systems, settings and nav bar).
            Lab.BuildLabIn(ScenePath(SceneNames.AnatomyLab), standalone: false);
            EditScene(SceneNames.AnatomyLab, scene =>
            {
                SwitchOffOldEventSystems(scene);
                // The lab's own model stand is replaced by the anatomy model; its welcome panel by the nav bar.
                foreach (var name in new[] { "Pedestal", "PelvisModelPlaceholder", "ModelLabel", "RoomUI" })
                    SwitchOff(scene, name);
                var player = Find(scene, "XR Origin (XR Rig)");
                if (player != null) player.transform.position = LabPlayerPosition;
            });

            EditScene(SceneNames.TestRoom, scene =>
            {
                SwitchOffOldEventSystems(scene);
                // Its welcome panel sits behind the assessment panel; the nav bar's Lobby button replaces it.
                SwitchOff(scene, "RoomUI");
                LearningBuilder.BuildAssessmentIn(scene, AssessmentRootName);
            });

            EditScene(SceneNames.TreatmentRoom, scene => SharedUI(scene, withNavBar: true));

            L.UpdateBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("PelVR UI added to the hospital rooms: Lobby, AnatomyLab, TestRoom, TreatmentRoom.");
        }

        /// <summary>Opens the scene additively (open scenes and their unsaved edits are left alone), edits it and saves it.</summary>
        static void EditScene(string sceneName, System.Action<Scene> edit)
        {
            string path = ScenePath(sceneName);
            var previousActive = SceneManager.GetActiveScene();
            var existing = SceneManager.GetSceneByPath(path);
            bool wasOpen = existing.IsValid() && existing.isLoaded;
            var scene = wasOpen ? existing : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);

            edit(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (previousActive.IsValid() && previousActive != scene) SceneManager.SetActiveScene(previousActive);
            if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        }

        /// <summary>UI systems (event system + panel registry), the settings panel and optionally the room nav bar.</summary>
        static Transform SharedUI(Scene scene, bool withNavBar)
        {
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == UIRootName) Object.DestroyImmediate(go);
            SwitchOffOldEventSystems(scene);

            var root = new GameObject(UIRootName).transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            Under(L.Prefab(XRSetupBuilder.UISystemsPrefabPath, null, "PelVR_UISystems"), root);
            Under(L.Prefab(L.SettingsPrefabPath, null, "Settings"), root).SetActive(false);
            if (withNavBar) Under(L.Prefab(L.NavBarPrefabPath, null, "RoomNavBar"), root);
            return root;
        }

        /// <summary>The room's own EventSystem would compete with PelVR_UISystems (one input module per scene).</summary>
        static void SwitchOffOldEventSystems(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "EventSystem" && go.activeSelf) go.SetActive(false);
        }

        /// <summary>
        /// The lobby's name panel was built around a key grid whose script was replaced by the shared VR keyboard.
        /// Swaps the grid for a name field that opens that keyboard, and points LobbyFlowController at it.
        /// </summary>
        static void FixLobbyNameEntry(Scene scene)
        {
            var namePanel = Find(scene, "NamePanel");
            LobbyFlowController flow = null;
            foreach (var root in scene.GetRootGameObjects())
                if (flow == null) flow = root.GetComponentInChildren<LobbyFlowController>(true);
            if (namePanel == null || flow == null)
            {
                Debug.LogWarning("Lobby: NamePanel or LobbyFlowController not found; name entry not updated.");
                return;
            }
            foreach (var name in new[] { "NameDisplay", "Keys", "KeyTemplate", "NameField" })
            {
                var child = namePanel.transform.Find(name);
                if (child != null) Object.DestroyImmediate(child.gameObject);
            }
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(namePanel);

            var field = L.Prefab(UIKitBuilder.InputFieldPath, namePanel.transform, "NameField").GetComponent<TMP_InputField>();
            var rect = (RectTransform)field.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(40f, -180f);
            rect.offsetMax = new Vector2(-40f, -100f);
            ((TMP_Text)field.placeholder).text = "Type your name";
            field.characterLimit = 24;
            field.gameObject.AddComponent<KeyboardInputBinder>();

            var so = new SerializedObject(flow);
            so.FindProperty("nameField").objectReferenceValue = field;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject Under(GameObject go, Transform parent)
        {
            go.transform.SetParent(parent, true);
            return go;
        }

        static GameObject Find(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t.gameObject;
            return null;
        }

        static void SwitchOff(Scene scene, string name)
        {
            var go = Find(scene, name);
            if (go != null) go.SetActive(false);
        }
    }
}
