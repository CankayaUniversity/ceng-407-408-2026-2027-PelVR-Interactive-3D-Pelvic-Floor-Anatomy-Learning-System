using PelVR.Core;
using PelVR.UI;
using UnityEngine;

namespace PelVR
{
    /// <summary>The rooms the PelVR UI can send the student to (room buttons and the nav bar store these).</summary>
    public enum Room { Lobby, AnatomyLaboratory, AssessmentRoom, AIQARoom, MainMenu }

    /// <summary>
    /// Maps the UI's rooms onto the hospital scenes and loads them through the hospital's SceneLoader, so the whole
    /// app has one loader and one fade. Also records the matching learning mode in GameState.
    /// </summary>
    public static class SceneNavigator
    {
        public static bool IsLoading => SceneLoader.IsLoading;

        public static string SceneFor(Room room) => room switch
        {
            Room.AnatomyLaboratory => SceneNames.AnatomyLab,
            Room.AssessmentRoom => SceneNames.TestRoom,
            // The AI assistant lives in the treatment room.
            Room.AIQARoom => SceneNames.TreatmentRoom,
            Room.MainMenu => SceneNames.MainMenu,
            _ => SceneNames.Lobby
        };

        static LearningMode ModeFor(Room room) => room switch
        {
            Room.AnatomyLaboratory => LearningMode.LearnAnatomy,
            Room.AssessmentRoom => LearningMode.Test,
            Room.AIQARoom => LearningMode.CaseSimulation,
            _ => LearningMode.None
        };

        public static void GoTo(Room room)
        {
            if (IsLoading) return;
            string scene = SceneFor(room);
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"SceneNavigator: scene '{scene}' is not in the build profile's scene list.");
                UIAudio.Play(UISound.Error);
                return;
            }
            if (room != Room.Lobby && room != Room.MainMenu) GameState.Instance.SetMode(ModeFor(room));
            SceneLoader.Load(scene);
        }
    }
}
