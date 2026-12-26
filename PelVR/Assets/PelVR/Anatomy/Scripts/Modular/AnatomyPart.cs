using PelVR.Anatomy.Explorer;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace PelVR.Anatomy.Modular
{
    /// <summary>
    /// One physical unit of the anatomy model: a whole mesh with its own collider and region ids. Regions such as the
    /// acetabulum stay painted inside the mesh, so they are selected on the part but never leave it.
    /// Remembers its place in the model and restores it exactly.
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomyPart : MonoBehaviour
    {
        Transform homeParent;
        Vector3 homePosition, homeScale;
        Quaternion homeRotation;
        int homeSibling;

        public RegionMeshBinding Binding { get; private set; }
        public string Id => Binding.StructureId;
        public string Layer { get; private set; }
        public XRGrabInteractable Grab { get; private set; }

        public bool IsHeld => Grab != null && Grab.isSelected;
        public bool IsShown => Binding.Renderer.enabled && Binding.Collider.enabled;

        /// <summary>True only for the exact original pose (Vector3's == would accept offsets of over a millimetre here).</summary>
        public bool IsHome => transform.parent == homeParent && transform.localPosition.Equals(homePosition)
            && transform.localRotation.Equals(homeRotation) && transform.localScale.Equals(homeScale);

        internal void Setup(RegionMeshBinding binding, string layer)
        {
            Binding = binding;
            Layer = layer;
            homeParent = transform.parent;
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;
            homeScale = transform.localScale;
            homeSibling = transform.GetSiblingIndex();
        }

        /// <summary>Adds the grab components the first time the model is taken apart.</summary>
        internal void EnsureGrab()
        {
            if (Grab != null) return;
            // Kinematic: the colliders are exact, non-convex meshes (region picking needs their triangles).
            if (!TryGetComponent<Rigidbody>(out var body)) body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            Grab = gameObject.AddComponent<XRGrabInteractable>();
            Grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            Grab.selectMode = InteractableSelectMode.Single;
            // Soft-tissue meshes have their origin at the model's centre, so the hand has to hold the point it touched.
            Grab.useDynamicAttach = true;
            Grab.matchAttachPosition = true;
            Grab.matchAttachRotation = true;
            Grab.snapToColliderVolume = false;
            Grab.reinitializeDynamicAttachEverySingleGrab = true;
            Grab.attachEaseInTime = 0f;
            Grab.trackScale = false;
            Grab.throwOnDetach = false;
            Grab.unparentTransformOnGrab = false;
            Grab.retainTransformParent = true;
        }

        /// <summary>Lets go of the part and puts it back exactly where it belongs.</summary>
        internal void ReturnHome()
        {
            if (IsHeld && Grab.interactionManager != null)
                Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)Grab);
            if (homeParent == null) return;
            if (transform.parent != homeParent)
            {
                transform.SetParent(homeParent, false);
                transform.SetSiblingIndex(homeSibling);
            }
            transform.localPosition = homePosition;
            transform.localRotation = homeRotation;
            transform.localScale = homeScale;
        }

        /// <summary>Whether the part lies close enough to its place to be fitted back in.</summary>
        internal bool IsNearHome(float distance, float angle)
        {
            if (homeParent == null || Quaternion.Angle(transform.localRotation, homeRotation) > angle) return false;
            var center = Binding.Renderer.localBounds.center;
            var home = homeParent.TransformPoint(homePosition + homeRotation * Vector3.Scale(homeScale, center));
            return Vector3.Distance(transform.TransformPoint(center), home) <= distance;
        }
    }
}
