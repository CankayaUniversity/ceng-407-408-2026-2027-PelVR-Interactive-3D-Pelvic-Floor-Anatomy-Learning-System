using PelVR.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.Rooms
{
    public class RoomController : MonoBehaviour
    {
        [SerializeField] string roomDisplayName = "Treatment Room";
        [SerializeField] TMP_Text welcomeText;
        [SerializeField, TextArea] string welcomeTemplate = "Welcome to the {room}, {name}!";
        [SerializeField] Button backToLobbyButton;

        void Start()
        {
            var state = GameState.Instance;
            string studentName = state.HasName ? state.PlayerName : "student";

            if (welcomeText != null)
                welcomeText.text = welcomeTemplate.Replace("{room}", roomDisplayName).Replace("{name}", studentName);

            if (backToLobbyButton != null)
                backToLobbyButton.onClick.AddListener(() => SceneLoader.Load(SceneNames.Lobby));
        }
    }
}
