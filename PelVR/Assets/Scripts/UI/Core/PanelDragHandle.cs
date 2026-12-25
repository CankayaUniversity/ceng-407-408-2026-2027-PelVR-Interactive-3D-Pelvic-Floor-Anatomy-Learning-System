using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace PelVR.UI
{
    /// <summary>
    /// Lets the user reposition a floating panel by pointing at this handle (e.g. the header),
    /// holding the trigger and moving the controller. The panel stays at the grab distance along
    /// the ray and keeps facing the user. Works with XR rays and with the mouse in the editor.
    /// </summary>
    public class PanelDragHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [Tooltip("Defaults to the root canvas of this handle.")]
        [SerializeField] Transform target;
        [SerializeField, Range(0.3f, 1f)] float minDistance = 0.5f;
        [SerializeField, Range(1f, 5f)] float maxDistance = 3f;

        PanelPlacement placement;
        float grabDistance;
        Vector3 grabOffset;
        bool dragging;

        void Awake()
        {
            if (target == null)
            {
                var canvas = GetComponentInParent<Canvas>();
                target = canvas != null ? canvas.rootCanvas.transform : transform;
            }
            placement = target.GetComponent<PanelPlacement>();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!TryGetRay(eventData, out var ray)) return;
            Vector3 hit = eventData.pointerCurrentRaycast.isValid
                ? eventData.pointerCurrentRaycast.worldPosition
                : target.position;

            grabDistance = Mathf.Clamp(Vector3.Distance(ray.origin, hit), minDistance, maxDistance);
            grabOffset = target.position - (ray.origin + ray.direction * grabDistance);
            dragging = true;
            if (placement != null) placement.BeginUserDrag();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging || !TryGetRay(eventData, out var ray)) return;
            target.position = ray.origin + ray.direction * grabDistance + grabOffset;
            if (placement != null) placement.FaceUser();
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging) return;
            dragging = false;
            if (placement != null) placement.EndUserDrag();
        }

        /// <summary>Pointer ray for XR controllers (from the ray points) or the mouse (from the camera).</summary>
        public static bool TryGetRay(PointerEventData eventData, out Ray ray)
        {
            // XR controller: the ray is described by its sampled points (straight ray: origin + direction).
            if (eventData is TrackedDeviceEventData tracked && tracked.rayPoints != null && tracked.rayPoints.Count >= 2)
            {
                Vector3 origin = tracked.rayPoints[0];
                ray = new Ray(origin, (tracked.rayPoints[1] - origin).normalized);
                return true;
            }

            var cam = eventData.pressEventCamera != null ? eventData.pressEventCamera : Camera.main;
            if (cam != null)
            {
                ray = cam.ScreenPointToRay(eventData.position);
                return true;
            }

            ray = default;
            return false;
        }
    }
}
