using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PelVR.Anatomy
{
    /// <summary>
    /// Desktop test controls (no headset needed). Development only - XR input will replace this.
    /// On-screen text is English (the application's primary language).
    ///   Left click        : select / deselect a structure
    ///   Right mouse drag  : rotate the whole pelvis
    ///   Mouse wheel       : zoom (uniform scale of the whole pelvis)
    ///   R                 : reset to the original state
    ///   1 / 2 / 3         : show / hide Bones / Ligaments / Muscles
    /// </summary>
    public class PelvisDesktopInput : MonoBehaviour
    {
        [SerializeField] private PelvisModelController model;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private float rotateDegreesPerPixel = 0.3f;
        [SerializeField] private float zoomStep = 0.1f;
        [SerializeField] private float minScale = 0.5f;
        [SerializeField] private float maxScale = 3f;
        [SerializeField] private bool showOverlay = true;

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (model == null) return;
            if (viewCamera == null) viewCamera = Camera.main;

            var mouse = Mouse.current;
            if (mouse != null && viewCamera != null)
            {
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    var ray = viewCamera.ScreenPointToRay(mouse.position.ReadValue());
                    if (Physics.Raycast(ray, out var hit, 100f))
                        model.ToggleSelect(hit.collider.GetComponentInParent<PelvicAnatomyStructure>());
                    else
                        model.Select(null);
                }

                if (mouse.rightButton.isPressed)
                {
                    var delta = mouse.delta.ReadValue();
                    var t = model.transform;
                    t.Rotate(viewCamera.transform.up, -delta.x * rotateDegreesPerPixel, Space.World);
                    t.Rotate(viewCamera.transform.right, delta.y * rotateDegreesPerPixel, Space.World);
                }

                var scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    var t = model.transform;
                    var factor = 1f + Mathf.Sign(scroll) * zoomStep;
                    var s = Mathf.Clamp(t.localScale.x * factor, minScale, maxScale);
                    t.localScale = Vector3.one * s;
                }
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.rKey.wasPressedThisFrame) model.ResetModel();
                if (kb.digit1Key.wasPressedThisFrame) model.ToggleLayer(AnatomyLayer.Bones);
                if (kb.digit2Key.wasPressedThisFrame) model.ToggleLayer(AnatomyLayer.Ligaments);
                if (kb.digit3Key.wasPressedThisFrame) model.ToggleLayer(AnatomyLayer.Muscles);
            }
#endif
        }

        private void OnGUI()
        {
            if (!showOverlay || model == null) return;

            // English is the application's primary language. Turkish / Portuguese names are kept
            // on PelvicAnatomyStructure for the localization step that will be added later.
            var s = model.Selected;
            var text = s == null
                ? "Select a structure (left click)"
                : $"{s.DisplayNameEn}\n{s.LatinName}" +
                  (string.IsNullOrEmpty(s.EducationalInfo) ? "" : "\n\n" + s.EducationalInfo);

            GUI.Box(new Rect(10, 10, 600, 110), text);
            GUI.Label(new Rect(10, 125, 700, 22),
                "Left click: select | Right drag: rotate | Mouse wheel: zoom | R: reset | 1/2/3: Bones / Ligaments / Muscles");
        }

#if UNITY_EDITOR
        public void EditorSetup(PelvisModelController controller, Camera cam)
        {
            model = controller;
            viewCamera = cam;
        }
#endif
    }
}
