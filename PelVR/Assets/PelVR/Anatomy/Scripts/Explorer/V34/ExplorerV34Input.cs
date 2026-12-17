using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Desktop input for V3.4. Left drag rotates, right/middle drag pans, wheel zooms, click selects (Ctrl+Click or the UI
    /// multi-select toggle adds/removes). Picking skips hidden regions (discarded in the shader) so they never block a click.
    /// While a measurement is shown, model clicks do not replace the measurement card.
    /// Keys: F focus, Esc clear, H hide, I isolate, Ctrl+Z / Ctrl+Y undo / redo.
    /// </summary>
    public class ExplorerV34Input : MonoBehaviour
    {
        [SerializeField] private ExplorerV34Controller controller;
        [SerializeField] private float clickMaxPixels = 5f;
        [SerializeField] private float rayLength = 10f;

        private Vector2 pressPos;
        private bool leftDownOnModel, dragging;
        private Vector2 lastHoverPos = new Vector2(-1, -1);
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private readonly List<RaycastHit> sorted = new List<RaycastHit>(16);

        /// <summary>First pickable hit along the ray that is not in a hidden region.</summary>
        public bool PickAt(Ray ray, out AnatomyHit result)
        {
            result = default;
            int n = Physics.RaycastNonAlloc(ray, hits, rayLength);
            sorted.Clear();
            for (int i = 0; i < n; i++) sorted.Add(hits[i]);
            sorted.Sort((a, b) => a.distance.CompareTo(b.distance));
            var sel = controller.Selection;
            foreach (var h in sorted)
            {
                if (!sel.TryResolveHit(h, out var ah)) continue;
                if (ah.Binding.IsAtomHidden(ah.AtomicId)) continue;
                result = ah;
                return true;
            }
            return false;
        }

        public ConceptEntry EntryAt(Ray ray)
        {
            if (!PickAt(ray, out var ah)) return null;
            var e = controller.Selection.ResolveConcept(ah, controller.Selection.Level);
            if (controller.Mode == ExplorerMode.Learning) e = controller.LearningEquivalent(e) ?? e;
            return e;
        }

#if ENABLE_INPUT_SYSTEM
        private void Update()
        {
            var mouse = Mouse.current;
            var orbit = controller != null ? controller.Explorer.Orbit : null;
            if (mouse == null || orbit == null || orbit.Camera == null) return;
            var pos = mouse.position.ReadValue();
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            var kb = Keyboard.current;
            bool ctrl = kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);

            if (mouse.leftButton.wasPressedThisFrame) { leftDownOnModel = !overUi; dragging = false; pressPos = pos; }
            if (leftDownOnModel && mouse.leftButton.isPressed)
            {
                if (!dragging && (pos - pressPos).magnitude > clickMaxPixels) dragging = true;
                if (dragging) orbit.Rotate(mouse.delta.ReadValue());
            }
            if (leftDownOnModel && mouse.leftButton.wasReleasedThisFrame)
            {
                if (!dragging && !controller.Pelvimetry.BlocksModelSelection)
                {
                    var ray = orbit.Camera.ScreenPointToRay(pos);
                    if (PickAt(ray, out var ah))
                    {
                        var e = controller.Selection.ResolveConcept(ah, controller.Selection.Level);
                        if (controller.Mode == ExplorerMode.Learning) e = controller.LearningEquivalent(e) ?? e;
                        controller.SelectEntry(e, ctrl);
                    }
                    else if (!ctrl && !controller.Multi.MultiMode) controller.ClearSelection();
                }
                leftDownOnModel = false;
            }
            if (!overUi && (mouse.rightButton.isPressed || mouse.middleButton.isPressed)) orbit.Pan(mouse.delta.ReadValue());
            var scroll = mouse.scroll.ReadValue().y;
            if (!overUi && Mathf.Abs(scroll) > 0.01f) orbit.Zoom(Mathf.Sign(scroll));

            if (!overUi && !mouse.leftButton.isPressed && (pos - lastHoverPos).sqrMagnitude > 1f)
            {
                lastHoverPos = pos;
                controller.Selection.SetHover(controller.Pelvimetry.BlocksModelSelection ? null : EntryAt(orbit.Camera.ScreenPointToRay(pos)));
            }
            else if (overUi && controller.Selection.Hovered != null) controller.Selection.ClearHover();

            if (kb == null || IsTypingInUi()) return;
            if (kb.escapeKey.wasPressedThisFrame) { if (controller.Pelvimetry.Active) controller.ExitPelvimetry(); else controller.ClearSelection(); }
            if (kb.fKey.wasPressedThisFrame) controller.Focus();
            if (kb.hKey.wasPressedThisFrame) controller.HideSelected();
            if (kb.iKey.wasPressedThisFrame) controller.IsolateSelected();
            if (ctrl && kb.zKey.wasPressedThisFrame) controller.Undo();
            if (ctrl && kb.yKey.wasPressedThisFrame) controller.Redo();
        }

        private static bool IsTypingInUi()
        {
            var go = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return go != null && go.GetComponent<UnityEngine.UI.InputField>() != null;
        }
#endif

#if UNITY_EDITOR
        public void EditorSetup(ExplorerV34Controller c) { controller = c; }
#endif
    }
}
