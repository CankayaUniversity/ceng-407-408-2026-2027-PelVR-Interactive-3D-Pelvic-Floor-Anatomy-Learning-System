using TMPro;
using UnityEngine;

namespace PelVR.UI
{
    /// <summary>Main lobby: greets the student and saves the name typed on the VR keyboard.</summary>
    public class LobbyController : MonoBehaviour
    {
        [SerializeField] TMP_Text welcomeLabel;
        [SerializeField] TMP_InputField nameField;
        [SerializeField] TMP_Text nameHint;

        public void Configure(TMP_Text welcome, TMP_InputField field, TMP_Text hint)
        {
            welcomeLabel = welcome;
            nameField = field;
            nameHint = hint;
        }

        void Awake()
        {
            nameField.characterLimit = StudentProfile.MaxNameLength;
            // Save on every change so closing the keyboard with × never loses the name.
            nameField.onValueChanged.AddListener(StudentProfile.SetName);
        }

        void OnEnable()
        {
            StudentProfile.NameChanged += OnNameChanged;
            nameField.SetTextWithoutNotify(StudentProfile.Name);
            Refresh();
        }

        void OnDisable() => StudentProfile.NameChanged -= OnNameChanged;

        void OnNameChanged(string _) => Refresh();

        // The hospital rooms read the name from GameState; keep it in step with the saved profile.
        void Start() => ShareName();

        static void ShareName()
        {
            if (StudentProfile.HasName) PelVR.Core.GameState.Instance.SetPlayerName(StudentProfile.Name);
        }

        void Refresh()
        {
            if (Application.isPlaying) ShareName();
            bool hasName = StudentProfile.HasName;
            welcomeLabel.text = hasName ? $"Welcome, {StudentProfile.Name}!" : "Welcome to PelVR";
            if (nameHint != null)
                nameHint.text = hasName
                    ? "Saved on this headset. Point at the field to change it."
                    : "Point at the field and pull the trigger to type your name.";
        }
    }
}
