using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>
    /// Rotate, tilt, zoom and reset for the anatomy model, with smoothing so held buttons feel continuous.
    /// Put it on the model root; the model itself goes under the pivot child.
    /// On start the root is placed in front of the user at a height that suits seated or standing use. When the scene
    /// stands the model on a table instead, zoom and tilt keep its lowest point on the surface.
    /// </summary>
    public class AnatomyModelViewer : MonoBehaviour
    {
        [SerializeField] Transform pivot;
        [Header("Limits")]
        [SerializeField] float minZoom = 0.6f;
        [SerializeField] float maxZoom = 2.2f;
        [SerializeField] float maxTilt = 70f;
        [SerializeField] float smoothing = 12f;
        [Header("Placement")]
        [SerializeField] bool placeOnStart = true;
        [SerializeField] float distance = 0.85f;
        [SerializeField] float heightBelowEyes = 0.38f;

        float yaw, tilt, zoom = 1f;
        Vector3 baseScale = Vector3.one;
        Vector3 basePosition;
        float baseBottom;
        readonly List<Vector3> corners = new List<Vector3>(); // corners of each part's box, in pivot space

        public float Zoom => zoom;

        /// <summary>False when the scene puts the model somewhere fixed (e.g. on a lab table) instead of in front of the user.</summary>
        public bool PlaceOnStart
        {
            get => placeOnStart;
            set => placeOnStart = value;
        }

        public void Configure(Transform modelPivot, float placeDistance, float placeHeightBelowEyes)
        {
            pivot = modelPivot;
            distance = placeDistance;
            heightBelowEyes = placeHeightBelowEyes;
        }

        void Awake()
        {
            if (pivot == null) pivot = transform;
            baseScale = pivot.localScale;
            basePosition = pivot.localPosition;
            foreach (var part in pivot.GetComponentsInChildren<Renderer>())
            {
                // Parts with a collider are the anatomy itself; the rest are markers and effects.
                if (!part.enabled || part is ParticleSystemRenderer || part.GetComponent<Collider>() == null) continue;
                var toPivot = pivot.worldToLocalMatrix * part.transform.localToWorldMatrix;
                var box = part.localBounds;
                for (int i = 0; i < 8; i++)
                    corners.Add(toPivot.MultiplyPoint3x4(box.center + Vector3.Scale(box.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f))));
            }
            baseBottom = Bottom(pivot.localRotation, pivot.localScale);

            // Added here so every model prefab gets the two-handed zoom without being rebuilt.
            if (!TryGetComponent<TwoHandZoom>(out _)) gameObject.AddComponent<TwoHandZoom>();
        }

        /// <summary>Height of the model's lowest point relative to the pivot for a given rotation and scale.</summary>
        float Bottom(Quaternion rotation, Vector3 scale)
        {
            if (corners.Count == 0) return 0f;
            float lowest = float.MaxValue;
            foreach (var corner in corners) lowest = Mathf.Min(lowest, (rotation * Vector3.Scale(scale, corner)).y);
            return lowest;
        }

        IEnumerator Start()
        {
            if (!placeOnStart) yield break;
            // Quest Link can start tracking seconds after the scene loads; until then the camera sits at the floor.
            float until = Time.unscaledTime + 15f;
            yield return new WaitForSecondsRealtime(0.3f);
            while (Time.unscaledTime < until && !HeadTracked()) yield return null;
            yield return new WaitForSecondsRealtime(0.2f);
            PlaceInFrontOfUser();
        }

        static bool HeadTracked()
        {
            var cam = Camera.main;
            return cam != null && cam.transform.localPosition.sqrMagnitude > 1e-6f && cam.transform.position.y > 0.5f;
        }

        public void PlaceInFrontOfUser()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var head = cam.transform;
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            forward.Normalize();
            transform.position = head.position + forward * distance + Vector3.down * heightBelowEyes;
            transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        public void RotateBy(float degrees) => yaw = Mathf.Repeat(yaw + degrees + 180f, 360f) - 180f;
        public void TiltBy(float degrees) => tilt = Mathf.Clamp(tilt + degrees, -maxTilt, maxTilt);
        public void ZoomBy(float factor) => SetZoom(zoom * factor);
        public void SetZoom(float value) => zoom = Mathf.Clamp(value, minZoom, maxZoom);

        public void ResetView()
        {
            yaw = 0f;
            tilt = 0f;
            zoom = 1f;
        }

        void Update()
        {
            float k = 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime);
            // Yaw about world up, tilt about the axis pointing at the user, so controls stay intuitive.
            Quaternion target = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(tilt, Vector3.right);
            pivot.localRotation = Quaternion.Slerp(pivot.localRotation, target, k);
            pivot.localScale = Vector3.Lerp(pivot.localScale, baseScale * zoom, k);
            // Standing on a table: grow and tilt from the base, so the model never sinks into the surface.
            if (!placeOnStart)
                pivot.localPosition = basePosition + Vector3.up * (baseBottom - Bottom(pivot.localRotation, pivot.localScale));
        }
    }
}
