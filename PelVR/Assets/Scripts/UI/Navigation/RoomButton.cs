using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>Loads a room when the attached Button is clicked.</summary>
    [RequireComponent(typeof(Button))]
    public class RoomButton : MonoBehaviour
    {
        [SerializeField] Room room = Room.Lobby;

        public Room Room
        {
            get => room;
            set => room = value;
        }

        void Awake() => GetComponent<Button>().onClick.AddListener(() => SceneNavigator.Instance.GoTo(room));
    }
}
