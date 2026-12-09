using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>One key of the VirtualKeyboard. Character keys swap their label with Shift.</summary>
    [RequireComponent(typeof(Button))]
    public class VirtualKeyboardKey : MonoBehaviour
    {
        public enum KeyType { Character, Space, Backspace, Shift, Accents, Clear, Submit }

        [SerializeField] KeyType type = KeyType.Character;
        [SerializeField] string lower;
        [Tooltip("Explicit upper case (needed for Turkish i/İ and ı/I).")]
        [SerializeField] string upper;
        [SerializeField] TMP_Text label;

        VirtualKeyboard keyboard;

        public void Configure(KeyType newType, string newLower, string newUpper, TMP_Text newLabel)
        {
            type = newType;
            lower = newLower;
            upper = newUpper;
            label = newLabel;
        }

        void Awake()
        {
            keyboard = GetComponentInParent<VirtualKeyboard>(true);
            GetComponent<Button>().onClick.AddListener(Press);
        }

        void OnEnable()
        {
            if (keyboard == null) return;
            keyboard.ShiftChanged += UpdateLabel;
            UpdateLabel(keyboard.Shift);
        }

        void OnDisable()
        {
            if (keyboard != null) keyboard.ShiftChanged -= UpdateLabel;
        }

        void Press()
        {
            if (keyboard == null) return;
            switch (type)
            {
                case KeyType.Character: keyboard.Type(keyboard.Shift ? upper : lower); break;
                case KeyType.Space: keyboard.Type(" "); break;
                case KeyType.Backspace: keyboard.Backspace(); break;
                case KeyType.Shift: keyboard.ToggleShift(); break;
                case KeyType.Accents: keyboard.ToggleAccents(); break;
                case KeyType.Clear: keyboard.Clear(); break;
                case KeyType.Submit: keyboard.Submit(); break;
            }
        }

        void UpdateLabel(bool shift)
        {
            if (type != KeyType.Character || label == null) return;
            label.text = shift ? upper : lower;
        }
    }
}
