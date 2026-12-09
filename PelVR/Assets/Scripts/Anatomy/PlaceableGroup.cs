using PelVR.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PelVR.Anatomy
{
    /// <summary>
    /// One draggable structure group in a placement session. Point at any of its pieces, hold the trigger
    /// (or mouse button) and move: the group follows the ray at the grab distance.
    /// </summary>
    public class PlaceableGroup : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        AnatomyPlacement session;
        float grabDistance;
        Vector3 grabOffset;
        bool dragging;

        public string Id { get; private set; }
        public bool Locked { get; internal set; }
        public bool Moved { get; internal set; }

        internal void Init(AnatomyPlacement owner, string id)
        {
            session = owner;
            Id = id;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (Locked || !PanelDragHandle.TryGetRay(eventData, out var ray)) return;
            Vector3 hit = eventData.pointerCurrentRaycast.isValid ? eventData.pointerCurrentRaycast.worldPosition : transform.position;
            grabDistance = Vector3.Distance(ray.origin, hit);
            grabOffset = transform.position - (ray.origin + ray.direction * grabDistance);
            dragging = true;
            UIAudio.Play(UISound.Click);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging || !PanelDragHandle.TryGetRay(eventData, out var ray)) return;
            transform.position = ray.origin + ray.direction * grabDistance + grabOffset;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging) return;
            dragging = false;
            Moved = true;
            session.OnDropped(this);
        }
    }
}
