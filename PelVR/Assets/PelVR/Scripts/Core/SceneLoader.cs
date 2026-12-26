using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PelVR.Core
{
    // Loads scenes
  
    public static class SceneLoader
    {
        public static float FadeSeconds = 0.4f;
        public static bool IsLoading { get; private set; }
        public static string PreviousScene { get; private set; }

        public static void LoadMode(LearningMode mode) => Load(SceneNames.ForMode(mode));

        public static void Load(string sceneName)
        {
            if (IsLoading)
                return;

            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[PelVR] Scene '{sceneName}' is not in the build scene list. " +
                               "Run PelVR > Build Starter Scenes, or add it in File > Build Profiles.");
                return;
            }

            PreviousScene = SceneManager.GetActiveScene().name;
            GameState.Instance.StartCoroutine(LoadRoutine(sceneName));
        }

        static IEnumerator LoadRoutine(string sceneName)
        {
            IsLoading = true;
            yield return ScreenFader.Fade(0f, 1f, FadeSeconds);

            var op = SceneManager.LoadSceneAsync(sceneName);
            while (!op.isDone)
                yield return null;

            ScreenFader.SetAlpha(1f);
            yield return null;
            yield return ScreenFader.Fade(1f, 0f, FadeSeconds);
            IsLoading = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsLoading = false;
            PreviousScene = null;
        }
    }
}
