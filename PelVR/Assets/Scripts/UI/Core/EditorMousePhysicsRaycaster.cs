using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace PelVR.UI
{
    /// <summary>
    /// Lets a desktop mouse point at and click 3D objects (anatomy structures) during editor testing.
    /// XR controller rays are handled by TrackedDevicePhysicsRaycaster; this one ignores them.
    /// Added to the main camera at runtime by EditorXRSimulatorBootstrap in the editor only.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public class EditorMousePhysicsRaycaster : PhysicsRaycaster
    {
        public override void Raycast(PointerEventData eventData, List<RaycastResult> resultAppendList)
        {
            if (eventData is TrackedDeviceEventData) return;
            base.Raycast(eventData, resultAppendList);
        }
    }
}
