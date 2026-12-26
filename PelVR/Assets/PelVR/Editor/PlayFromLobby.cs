using PelVR.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PelVR.EditorTools
{
    [InitializeOnLoad]
    static class PlayFromLobby
    {
        const string MenuPath = "PelVR/Play Always Starts In Lobby";
        const string PrefKey = "PelVR.PlayFromLobby";

        static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        static PlayFromLobby()
        {
            if (!Application.isBatchMode) EditorApplication.delayCall += Apply;
        }

        [MenuItem(MenuPath, priority = 20)]
        static void Toggle()
        {
            Enabled = !Enabled;
            Apply();
        }

        [MenuItem(MenuPath, true)]
        static bool ToggleState()
        {
            UnityEditor.Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        static void Apply() =>
            EditorSceneManager.playModeStartScene = Enabled
                ? AssetDatabase.LoadAssetAtPath<SceneAsset>($"Assets/PelVR/Scenes/{SceneNames.Lobby}.unity")
                : null;
    }
}
