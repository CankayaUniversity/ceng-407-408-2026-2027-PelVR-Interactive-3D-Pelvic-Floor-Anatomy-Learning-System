using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace PelVR.UI
{
    /// <summary>
    /// Lets a desktop mouse click world-space PelVR panels during editor testing.
    /// The panels' TrackedDeviceGraphicRaycaster answers only XR controller rays; this one answers only
    /// mouse/pen events, so the two never report the same hit twice.
    /// Added at runtime by EditorXRSimulatorBootstrap in the editor only; it is never placed in scenes or builds.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public class EditorMouseUIRaycaster : GraphicRaycaster
    {
        public override void Raycast(PointerEventData eventData, System.Collections.Generic.List<RaycastResult> resultAppendList)
        {
            if (eventData is TrackedDeviceEventData) return;
            base.Raycast(eventData, resultAppendList);
        }
    }
}
