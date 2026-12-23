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

            // The lobby gets the PelVR lobby (name, room tiles, guide) in place of the reception flow. The receptionist
            // stays as part of the room, but her name/menu panels, speech bubble and flow are switched off.
            EditScene(SceneNames.Lobby, scene =>
            {
                // The lobby UI brings its own settings panel and keyboard.
                var root = SharedUI(scene, withNavBar: false, withSettings: false);
                SwitchOff(scene, "LobbyUI");
                SwitchOff(scene, "LobbyFlow");
                foreach (var go in scene.GetRootGameObjects())
                    foreach (var avatar in go.GetComponentsInChildren<ReceptionistAvatar>(true))
                    {
                        var bubble = new SerializedObject(avatar).FindProperty("speechBubble").objectReferenceValue as GameObject;
                        if (bubble != null) bubble.SetActive(false);
                    }
                AddAroundPlayer(scene, root, L.BuildLobbyUI);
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
                PutModelOnTable(scene, "LabTable");
            });

            EditScene(SceneNames.TestRoom, scene =>
            {
                SwitchOffOldEventSystems(scene);
                // Its welcome panel sits behind the assessment panel; the nav bar's Lobby button replaces it.
                SwitchOff(scene, "RoomUI");
                LearningBuilder.BuildAssessmentIn(scene, AssessmentRootName);
            });

            // The AI assistant goes in the treatment room; until it is built, an info panel says so.
            EditScene(SceneNames.TreatmentRoom, scene =>
            {
                var root = SharedUI(scene, withNavBar: true);
                SwitchOff(scene, "RoomUI");
                AddAroundPlayer(scene, root, () => new System.Collections.Generic.List<GameObject> { L.BuildRoomInfoPanel(
                    "AI Q&A Room",
                    "The AI assistant is being built and is not connected to a server yet. Use the bar below to return to the lobby.") });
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

        static GameObject Under(GameObject go, Transform parent)
        {
            go.transform.SetParent(parent, true);
            return go;
        }

        /// <summary>
        /// Stands the anatomy model on the room's table, facing the player, instead of placing it in front of the
        /// user at start. Leaves the default placement when the room has no such table.
        /// </summary>
        static void PutModelOnTable(Scene scene, string tableName)
        {
            var table = Find(scene, tableName);
            var model = Find(scene, "AnatomyModel");
            if (table == null || model == null || !table.TryGetComponent<Renderer>(out var top)) return;
            var viewer = model.GetComponent<PelVR.Anatomy.AnatomyModelViewer>();
            if (viewer != null)
            {
                // Through SerializedObject so it is saved as an override on the prefab instance.
                var so = new SerializedObject(viewer);
                so.FindProperty("placeOnStart").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            model.transform.SetPositionAndRotation(new Vector3(top.bounds.center.x, 0f, top.bounds.center.z), Quaternion.identity);
            bool any = false;
            var bounds = new Bounds();
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r.GetComponent<Collider>() == null) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (!any) return;
            const float clearance = 0.01f;
            model.transform.position += Vector3.up * (top.bounds.max.y + clearance - bounds.min.y);
            PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
            Debug.Log($"PelVR: anatomy model stands on {tableName} at {model.transform.position}.");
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
