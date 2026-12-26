using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PelVR.EditorTools
{
    public static class RoomSignBuilder
    {
        const string RootName = "RoomHangingSigns";

        static readonly (string name, float z)[] Rooms =
        {
            ("Anatomy Lab", -0.95f),
            ("Treatment Room", -3.45f)
        };

        [MenuItem("PelVR/Lobby/Add Room Hanging Signs", priority = 39)]
        public static void AddRoomSigns()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene($"Assets/PelVR/Scenes/{PelVR.Core.SceneNames.Lobby}.unity");
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == RootName) Object.DestroyImmediate(root);

            var parent = new GameObject(RootName).transform;
            foreach (var (name, z) in Rooms)
            {
                var position = new Vector3(2.75f, 3.12f, z);
                HospitalAssets.Place("HangingSign", parent, position, 180f).name = "HangingSign_" + name;
                Label(parent, name, "Front", position + new Vector3(-0.17f, -0.43f, -0.032f), 0f);
                Label(parent, name, "Back", position + new Vector3(-0.17f, -0.43f, 0.032f), 180f);
            }
            Label(parent, "Exam Room", "Back", new Vector3(2.58f, 2.69f, 1.582f), 180f);

            EditorSceneManager.SaveScene(scene);
            Debug.Log("PelVR room hanging signs added to the lobby.");
        }

        static void Label(Transform parent, string name, string side, Vector3 position, float yaw)
        {
            var go = new GameObject($"HangingSignText_{name}_{side}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var text = go.AddComponent<TextMeshPro>();
            text.text = name;
            text.fontSize = 1.1f;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(1.3f, 0.3f);
        }
    }
}
