using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>Closes the app when the attached Button is clicked; on Quest the user returns to the headset's Home.</summary>
    [RequireComponent(typeof(Button))]
    public class QuitButton : MonoBehaviour
    {
        void Awake() => GetComponent<Button>().onClick.AddListener(Quit);

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
