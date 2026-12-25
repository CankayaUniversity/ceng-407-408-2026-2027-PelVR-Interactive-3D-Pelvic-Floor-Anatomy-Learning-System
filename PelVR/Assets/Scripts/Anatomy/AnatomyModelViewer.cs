using System.Collections;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>
    /// Rotate, tilt, zoom and reset for the anatomy model, with smoothing so held buttons feel continuous.
    /// Put it on the model root; the model itself goes under the pivot child.
    /// On start the root is placed in front of the user at a height that suits seated or standing use.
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
        public void ZoomBy(float factor) => zoom = Mathf.Clamp(zoom * factor, minZoom, maxZoom);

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
        }
    }
}
