using System;
using System.Collections;
using PelVR.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PelVR
{
    public enum Room { Lobby, AnatomyLaboratory, AssessmentRoom, AIQARoom }

    /// <summary>
    /// Moves between rooms (scenes) with a fade to black, which avoids a jarring cut in VR.
    /// Created on first use and kept across scene loads.
    /// </summary>
    public class SceneNavigator : MonoBehaviour
    {
        const float FadeDuration = 0.35f;

        static SceneNavigator instance;

        Canvas fadeCanvas;
        CanvasGroup fadeGroup;

        public static SceneNavigator Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("[PelVR SceneNavigator]");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<SceneNavigator>();
                }
                return instance;
            }
        }

        public static event Action<Room> RoomLoaded;

        public bool IsLoading { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            RoomLoaded = null;
        }

        public static string SceneFor(Room room)
        {
            switch (room)
            {
                case Room.AnatomyLaboratory: return "AnatomyLearning";
                case Room.AssessmentRoom: return "AssessmentRoom";
                case Room.AIQARoom: return "AIQARoom";
                default: return "Lobby";
            }
        }

        public void GoTo(Room room)
        {
            if (IsLoading) return;
            string scene = SceneFor(room);
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"SceneNavigator: scene '{scene}' is not in the build profile's scene list.");
                UIAudio.Play(UISound.Error);
                return;
            }
            StartCoroutine(LoadRoutine(room, scene));
        }

        IEnumerator LoadRoutine(Room room, string scene)
        {
            IsLoading = true;
            yield return Fade(1f);

            var operation = SceneManager.LoadSceneAsync(scene);
            while (!operation.isDone) yield return null;
            yield return null; // let the new rig's camera initialise

            RoomLoaded?.Invoke(room);
            yield return Fade(0f);
            IsLoading = false;
        }

        IEnumerator Fade(float target)
        {
            EnsureFader();
            fadeCanvas.gameObject.SetActive(true);
            float start = fadeGroup.alpha;
            for (float t = 0f; t < FadeDuration; t += Time.unscaledDeltaTime)
            {
                fadeGroup.alpha = Mathf.Lerp(start, target, t / FadeDuration);
                yield return null;
            }
            fadeGroup.alpha = target;
            if (target <= 0f) fadeCanvas.gameObject.SetActive(false);
        }

        /// <summary>
        /// A screen-space-camera canvas renders in both eyes just in front of the camera.
        /// It is re-bound to the current scene's camera on every fade.
        /// </summary>
        void EnsureFader()
        {
            if (fadeCanvas == null)
            {
                var go = new GameObject("Fader", typeof(RectTransform));
                go.transform.SetParent(transform, false);
                fadeCanvas = go.AddComponent<Canvas>();
                fadeCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                fadeCanvas.sortingOrder = short.MaxValue;
                fadeGroup = go.AddComponent<CanvasGroup>();
                fadeGroup.alpha = 0f;
                fadeGroup.blocksRaycasts = false;
                fadeGroup.interactable = false;

                var image = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
                image.transform.SetParent(go.transform, false);
                image.color = Color.black;
                image.raycastTarget = false;
                var rect = (RectTransform)image.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }

            var cam = Camera.main;
            fadeCanvas.worldCamera = cam;
            fadeCanvas.planeDistance = cam != null ? Mathf.Max(cam.nearClipPlane * 2f, 0.05f) : 0.1f;
        }
    }
}
