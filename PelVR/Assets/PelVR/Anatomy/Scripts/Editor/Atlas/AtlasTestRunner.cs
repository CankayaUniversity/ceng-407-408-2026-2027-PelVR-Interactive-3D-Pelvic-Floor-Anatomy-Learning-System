#if PELVR_BONE_MODEL
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PelVR.Anatomy.Atlas.EditorTools
{
    /// <summary>Runs <see cref="AtlasSelfTest"/> in Play mode, from the menu or in batch mode.</summary>
    [InitializeOnLoad]
    static class AtlasTestRunner
    {
        const string RunningKey = "PelVR.AtlasTest", FolderKey = "PelVR.AtlasTestFolder", ExitKey = "PelVR.AtlasTestExit", NamesOnlyKey = "PelVR.AtlasTestNamesOnly", RoomsKey = "PelVR.AtlasTestRooms";

        static AtlasTestRunner()
        {
            if (SessionState.GetBool(RunningKey, false)) EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("PelVR/Atlas/3 - Run Atlas Self-Test", priority = 92)]
        static void RunFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Run(Path.Combine(Path.GetTempPath(), "PelVR_AtlasTest"), false);
        }

        /// <summary>Batch: builds the local model and the sandbox scene, then quits.</summary>
        public static void BuildAll()
        {
            AtlasSetup.Prepare();
            AtlasSceneBuilder.Build();
            EditorApplication.Exit(0); // no -quit: it waits for unrelated background tasks
        }

        public static void RunBatch()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-atlasOut");
            Run(args[i + 1], true);
        }

        /// <summary>Batch: only what must work without the education package.</summary>
        public static void RunBatchNamesOnly()
        {
            SessionState.SetBool(NamesOnlyKey, true);
            RunBatch();
        }

        /// <summary>Batch: walks between the lobby and the shared laboratory and opens the atlas on every visit.</summary>
        public static void RunRoomsBatch()
        {
            SessionState.SetBool(RoomsKey, true);
            RunBatch();
        }

        static void Run(string folder, bool exit)
        {
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(SessionState.GetBool(RoomsKey, false) ? "Assets/PelVR/Scenes/Lobby.unity" : AtlasSceneBuilder.ScenePath);
            EditorSceneManager.playModeStartScene = null; // this run only; "Play Always Starts In Lobby" is set again by its own script
            SessionState.SetBool(RunningKey, true);
            SessionState.SetString(FolderKey, folder);
            SessionState.SetBool(ExitKey, exit);
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            SessionState.SetBool(RunningKey, false);
            EditorApplication.playModeStateChanged -= OnPlayMode;
            string folder = SessionState.GetString(FolderKey, "");
            Action<int> finished = fails =>
            {
                Debug.Log($"PelVR atlas self-test finished, {fails} failed: {folder}");
                if (SessionState.GetBool(ExitKey, false)) EditorApplication.Exit(fails == 0 ? 0 : 1);
                else EditorApplication.ExitPlaymode();
            };
            if (SessionState.GetBool(RoomsKey, false))
            {
                SessionState.SetBool(RoomsKey, false);
                new GameObject("AtlasRoomTest").AddComponent<AtlasRoomTest>().Begin(folder, finished);
                return;
            }
            AtlasSelfTest.OutputFolder = folder;
            AtlasSelfTest.NamesOnly = SessionState.GetBool(NamesOnlyKey, false);
            SessionState.SetBool(NamesOnlyKey, false);
            AtlasSelfTest.Finished = finished;
            new GameObject("AtlasSelfTest").AddComponent<AtlasSelfTest>();
        }
    }
}
#endif
