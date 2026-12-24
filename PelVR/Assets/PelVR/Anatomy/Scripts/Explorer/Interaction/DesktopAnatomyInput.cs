using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Desktop adapter: mouse/keyboard -> camera + selection service. Contains no selection logic itself,
    /// so an XR ray adapter can drive the same <see cref="AnatomySelectionService"/> later.
    /// Left click: select · Left drag: rotate · Right/middle drag: pan · Wheel: zoom · F: focus · Esc: clear · R: reset.
    /// Clicks that start over UI never reach the model.
    /// </summary>
    [DisallowMultipleComponent]
    public class DesktopAnatomyInput : MonoBehaviour
    {
        [SerializeField] private AnatomySelectionService selection;
        [SerializeField] private AnatomyOrbitCamera orbit;
        [SerializeField] private BoneAnatomyExplorer explorer;
        [SerializeField] private float clickMaxPixels = 5f;
        [SerializeField] private float rayLength = 10f;

        private Vector2 pressPos;
        private bool leftDownOnModel;
        private bool dragging;
        private Vector2 lastHoverPos = new Vector2(-1, -1);

#if ENABLE_INPUT_SYSTEM
        private void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null || orbit == null || orbit.Camera == null) return;
            var pos = mouse.position.ReadValue();
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            if (mouse.leftButton.wasPressedThisFrame)
            {
                leftDownOnModel = !overUi;
                dragging = false;
                pressPos = pos;
            }
            if (leftDownOnModel && mouse.leftButton.isPressed)
            {
                if (!dragging && (pos - pressPos).magnitude > clickMaxPixels) dragging = true;
                if (dragging) orbit.Rotate(mouse.delta.ReadValue());
            }
            if (leftDownOnModel && mouse.leftButton.wasReleasedThisFrame)
            {
                if (!dragging)
                {
                    if (Physics.Raycast(orbit.Camera.ScreenPointToRay(pos), out var hit, rayLength)) selection.SelectAtHit(hit);
                    else selection.Clear();
                }
                leftDownOnModel = false;
            }

            if (!overUi && (mouse.rightButton.isPressed || mouse.middleButton.isPressed))
                orbit.Pan(mouse.delta.ReadValue());

            var scroll = mouse.scroll.ReadValue().y;
            if (!overUi && Mathf.Abs(scroll) > 0.01f) orbit.Zoom(Mathf.Sign(scroll));

            // hover preview (only when the pointer moved, never during drags)
            if (!overUi && !mouse.leftButton.isPressed && (pos - lastHoverPos).sqrMagnitude > 1f)
            {
                lastHoverPos = pos;
                if (Physics.Raycast(orbit.Camera.ScreenPointToRay(pos), out var hit, rayLength)) selection.HoverAtHit(hit);
                else selection.ClearHover();
            }
            else if (overUi && selection.Hovered != null) selection.ClearHover();

            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) selection.Clear();
            if (kb.fKey.wasPressedThisFrame && explorer != null) explorer.FocusSelection();
            if (kb.rKey.wasPressedThisFrame && explorer != null && !IsTypingInUi()) explorer.ResetAll();
        }

        private static bool IsTypingInUi()
        {
            var go = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return go != null && go.GetComponent<UnityEngine.UI.InputField>() != null;
        }
#endif

#if UNITY_EDITOR
        public void EditorSetup(AnatomySelectionService s, AnatomyOrbitCamera o, BoneAnatomyExplorer e)
        {
            selection = s; orbit = o; explorer = e;
        }
#endif
    }
}
