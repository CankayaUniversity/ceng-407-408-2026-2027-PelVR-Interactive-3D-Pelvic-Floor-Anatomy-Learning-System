namespace PelVR.Core
{
    public static class SceneNames
    {
        public const string MainMenu = "MainMenu";
        public const string Lobby = "Lobby";
        public const string TreatmentRoom = "TreatmentRoom";
        public const string AnatomyLab = "AnatomyLab";
        public const string TestRoom = "TestRoom";

        public static readonly string[] All = { MainMenu, Lobby, TreatmentRoom, AnatomyLab, TestRoom };

        public static string ForMode(LearningMode mode) => mode switch //returns the selected mode
        {
            LearningMode.Test => TestRoom,
            LearningMode.LearnAnatomy => AnatomyLab,
            LearningMode.CaseSimulation => TreatmentRoom,
            _ => Lobby
        };
    }
}
