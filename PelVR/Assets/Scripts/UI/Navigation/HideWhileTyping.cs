using UnityEngine;
using UnityEngine.EventSystems;

namespace PelVR.UI
{
    /// <summary>Hides this canvas while the virtual keyboard is open: both sit at waist height in front of the user.</summary>
    [RequireComponent(typeof(Canvas))]
    public class HideWhileTyping : MonoBehaviour
    {
        Canvas canvas;
        VirtualKeyboard keyboard;
        UIPanel keyboardPanel;

        void Awake() => canvas = GetComponent<Canvas>();

        void LateUpdate()
        {
            if (keyboard != VirtualKeyboard.Active)
            {
                keyboard = VirtualKeyboard.Active;
                keyboardPanel = keyboard != null ? keyboard.GetComponent<UIPanel>() : null;
            }
            bool show = keyboardPanel == null || !keyboardPanel.IsOpen;
            if (canvas.enabled == show) return;
            canvas.enabled = show;
            // Fetched here because the editor adds a mouse raycaster after the scene has started.
            foreach (var r in GetComponents<BaseRaycaster>()) r.enabled = show;
        }
    }
}
