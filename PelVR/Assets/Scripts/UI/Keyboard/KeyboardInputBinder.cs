using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PelVR.UI
{
    /// <summary>
    /// Opens the scene's VirtualKeyboard when this input field is pointed at and selected,
    /// and suppresses the Android system keyboard (not available in an immersive Quest app).
    /// </summary>
    [RequireComponent(typeof(TMP_InputField))]
    public class KeyboardInputBinder : MonoBehaviour, IPointerClickHandler
    {
        TMP_InputField field;

        void Awake()
        {
            field = GetComponent<TMP_InputField>();
            field.shouldHideSoftKeyboard = true;
            field.shouldHideMobileInput = true;
            field.onSelect.AddListener(_ => OpenKeyboard());
        }

        public void OnPointerClick(PointerEventData eventData) => OpenKeyboard();

        public void OpenKeyboard()
        {
            var keyboard = VirtualKeyboard.Active;
            if (keyboard == null)
            {
                Debug.LogWarning("KeyboardInputBinder: no VirtualKeyboard in the scene.", this);
                return;
            }
            if (keyboard.Target != field) keyboard.Attach(field);
        }
    }
}
