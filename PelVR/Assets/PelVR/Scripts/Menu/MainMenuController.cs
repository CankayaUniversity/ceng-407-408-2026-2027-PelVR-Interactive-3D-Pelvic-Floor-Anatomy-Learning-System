using PelVR.Core;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.Menu
{
    //First screen of the app: Start goes to the hospital lobby, Quit closes the app.
  
    public class MainMenuController : MonoBehaviour
    {
        [SerializeField] Button startButton;
        [SerializeField] Button quitButton;

        void Awake()
        {
            startButton.onClick.AddListener(() => SceneLoader.Load(SceneNames.Lobby)); //lobby starting
            quitButton.onClick.AddListener(Quit);
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
