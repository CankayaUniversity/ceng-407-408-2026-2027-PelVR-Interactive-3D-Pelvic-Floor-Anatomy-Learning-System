using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>Loads a room when the attached Button is clicked. Hidden in the room it leads to.</summary>
    [RequireComponent(typeof(Button))]
    public class RoomButton : MonoBehaviour
    {
        [SerializeField] Room room = Room.Lobby;

        public Room Room
        {
            get => room;
            set => room = value;
        }

        void Awake()
        {
            GetComponent<Button>().onClick.AddListener(() => SceneNavigator.GoTo(room));
            if (gameObject.scene.name == SceneNavigator.SceneFor(room)) gameObject.SetActive(false);
        }
    }
}
