using PelVR.Core;
using PelVR.Lobby;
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
        const string AssistantRootName = "PelVR_Assistant";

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
                var root = SharedUI(scene, withNavBar: false, withSettings: false);
                SwitchOn(scene, "LobbyUI");
                SwitchOn(scene, "LobbyFlow");
                foreach (var go in scene.GetRootGameObjects())
                    foreach (var avatar in go.GetComponentsInChildren<ReceptionistAvatar>(true))
                    {
                        var bubble = new SerializedObject(avatar).FindProperty("speechBubble").objectReferenceValue as GameObject;
                        if (bubble != null) bubble.SetActive(true);
                    }
                bool hadKeyboard = HasKeyboard(scene);
                AddAroundPlayer(scene, root, L.BuildLobbyUI);
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null) continue;
                    if (t.name == "Lobby_Main" || (hadKeyboard && t.name == "Keyboard"))
                        Object.DestroyImmediate(t.gameObject);
                }
                AddAssistant(scene);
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
                AddAssistant(scene);
            });

            EditScene(SceneNames.TestRoom, scene =>
            {
                SwitchOffOldEventSystems(scene);
                // Its welcome panel sits behind the assessment panel; the nav bar's Lobby button replaces it.
                SwitchOff(scene, "RoomUI");
                LearningBuilder.BuildAssessmentIn(scene, AssessmentRootName);
                AddAssistant(scene);
            });

            EditScene(SceneNames.TreatmentRoom, scene =>
            {
                SharedUI(scene, withNavBar: true);
                SwitchOff(scene, "RoomUI");
                AddAssistant(scene);
            });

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
        static Transform SharedUI(Scene scene, bool withNavBar, bool withSettings = true)
        {
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == UIRootName) Object.DestroyImmediate(go);
            SwitchOffOldEventSystems(scene);

            var root = new GameObject(UIRootName).transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            Under(L.Prefab(XRSetupBuilder.UISystemsPrefabPath, null, "PelVR_UISystems"), root);
            if (withSettings) Under(L.Prefab(L.SettingsPrefabPath, null, "Settings"), root).SetActive(false);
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
        /// Builds UI laid out for a player at the world origin, then moves it to where this room's player starts,
        /// so it surrounds the player the same way it does in the UI's own scenes.
        /// </summary>
        static void AddAroundPlayer(Scene scene, Transform root, System.Func<System.Collections.Generic.List<GameObject>> build)
        {
            var group = new GameObject("PlayerSpace").transform;
            group.SetParent(root, false);
            foreach (var go in build()) go.transform.SetParent(group, true);
            var player = Find(scene, "XR Origin (XR Rig)");
            if (player != null) group.SetPositionAndRotation(player.transform.position, player.transform.rotation);
        }

        static void AddAssistant(Scene scene)
        {
            AssistantBuilder.EnsurePrefabs();
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == AssistantRootName) Object.DestroyImmediate(go);

            var root = new GameObject(AssistantRootName).transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);

            if (!HasKeyboard(scene)) Under(L.Prefab(L.KeyboardPrefabPath, null, "Keyboard"), root);

            var player = Find(scene, "XR Origin (XR Rig)");
            var origin = player != null ? player.transform : null;
            Vector3 basePosition = origin != null ? origin.position : Vector3.zero;
            Quaternion baseRotation = origin != null ? Quaternion.Euler(0f, origin.eulerAngles.y, 0f) : Quaternion.identity;

            Spot(root, "ButtonSpot", basePosition, baseRotation, 38f, 0.9f, L.EyeHeight - 0.32f,
                AssistantBuilder.ButtonPrefabPath, "AssistantButton");
            Spot(root, "PanelSpot", basePosition, baseRotation, 0f, 1.1f, L.EyeHeight - 0.02f,
                AssistantBuilder.PanelPrefabPath, "AssistantPanel").SetActive(false);
        }

        static bool HasKeyboard(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
                if (go.GetComponentInChildren<VirtualKeyboard>(true) != null) return true;
            return false;
        }

        static GameObject Spot(Transform root, string name, Vector3 basePosition, Quaternion baseRotation, float yaw,
            float distance, float height, string prefabPath, string instanceName)
        {
            Vector3 dir = baseRotation * (Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            var spot = new GameObject(name).transform;
            spot.SetParent(root, false);
            spot.SetPositionAndRotation(basePosition + Vector3.up * height + dir * distance, Quaternion.LookRotation(dir, Vector3.up));
            var go = L.Prefab(prefabPath, null, instanceName);
            go.transform.SetParent(spot, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition3D = Vector3.zero;
            rect.localRotation = Quaternion.identity;
            return go;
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

        static void SwitchOn(Scene scene, string name)
        {
            var go = Find(scene, name);
            if (go != null) go.SetActive(true);
        }

        static void SwitchOff(Scene scene, string name)
        {
            var go = Find(scene, name);
            if (go != null) go.SetActive(false);
        }
    }
}
