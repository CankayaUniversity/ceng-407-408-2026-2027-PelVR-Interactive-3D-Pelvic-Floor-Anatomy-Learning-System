using UnityEngine;

namespace PelVR.UI
{
    /// <summary>
    /// Places a world-space panel at a comfortable distance and angle relative to the user's head.
    /// Heights are relative to the eyes, so the same layout works seated and standing.
    /// Optional lazy follow re-places the panel only when the user turns well away from it.
    /// </summary>
    [DisallowMultipleComponent]
    public class PanelPlacement : MonoBehaviour
    {
        [SerializeField] bool placeOnOpen = true;
        [Tooltip("Re-place shortly after the scene starts, once head tracking is live (adapts to seated/standing height).")]
        [SerializeField] bool placeOnStart;
        [Tooltip("Metres from the eyes.")]
        [SerializeField, Range(0.4f, 4f)] float distance = 1.4f;
        [Tooltip("Degrees left (-) / right (+) of where the user is facing.")]
        [SerializeField, Range(-90f, 90f)] float yawOffset;
        [Tooltip("Metres above (+) / below (-) eye level.")]
        [SerializeField, Range(-1f, 1f)] float heightOffset = -0.15f;
        [Tooltip("Maximum tilt towards the user, in degrees.")]
        [SerializeField, Range(0f, 45f)] float maxPitch = 25f;

        [Header("Lazy follow")]
        [SerializeField] bool lazyFollow;
        [SerializeField, Range(10f, 90f)] float followAngleThreshold = 40f;
        [SerializeField, Range(0.5f, 10f)] float followSpeed = 3f;

        Transform head;
        bool userPlaced;
        bool following;
        bool dragging;
        Vector3 targetPosition;
        Quaternion targetRotation;

        public bool LazyFollow
        {
            get => lazyFollow;
            set => lazyFollow = value;
        }

        public void Configure(float newDistance, float newYawOffset, float newHeightOffset, bool newLazyFollow,
            bool newPlaceOnOpen = true, bool newPlaceOnStart = false, float newMaxPitch = 25f)
        {
            distance = newDistance;
            yawOffset = newYawOffset;
            heightOffset = newHeightOffset;
            lazyFollow = newLazyFollow;
            placeOnOpen = newPlaceOnOpen;
            placeOnStart = newPlaceOnStart;
            maxPitch = newMaxPitch;
        }

        System.Collections.IEnumerator Start()
        {
            if (!placeOnStart) yield break;
            // Tracking poses arrive a few frames after load; wait briefly before reading the head.
            float until = Time.unscaledTime + 0.3f;
            while (Time.unscaledTime < until) yield return null;
            if (!userPlaced) PlaceInFrontOfUser();
        }

        /// <summary>Called by UIPanel. Respects a position the user chose by dragging.</summary>
        public void OnPanelOpened()
        {
            if (placeOnOpen && !userPlaced) PlaceInFrontOfUser();
        }

        /// <summary>Forget any user drag and snap back in front of the user.</summary>
        public void Recenter()
        {
            userPlaced = false;
            PlaceInFrontOfUser();
        }

        public void BeginUserDrag() => dragging = true;

        public void EndUserDrag()
        {
            dragging = false;
            userPlaced = true;
            following = false;
        }

        public void PlaceInFrontOfUser()
        {
            if (!TryGetHead(out var h)) return;
            ComputePose(h, out var position, out var rotation);
            transform.SetPositionAndRotation(position, rotation);
            following = false;
        }

        /// <summary>Rotate so the panel faces the user (yaw + limited pitch), keeping its position.</summary>
        public void FaceUser()
        {
            if (!TryGetHead(out var h)) return;
            transform.rotation = FacingRotation(transform.position, h.position);
        }

        void LateUpdate()
        {
            if (!lazyFollow || dragging || userPlaced || !TryGetHead(out var h)) return;

            if (!following)
            {
                Vector3 toPanel = Flatten(transform.position - h.position);
                Vector3 facing = Quaternion.Euler(0f, yawOffset, 0f) * Flatten(h.forward);
                if (Vector3.Angle(toPanel, facing) < followAngleThreshold) return;
                following = true;
            }

            ComputePose(h, out targetPosition, out targetRotation);
            float k = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);
            transform.SetPositionAndRotation(
                Vector3.Lerp(transform.position, targetPosition, k),
                Quaternion.Slerp(transform.rotation, targetRotation, k));

            if ((transform.position - targetPosition).sqrMagnitude < 0.0004f) following = false;
        }

        void ComputePose(Transform h, out Vector3 position, out Quaternion rotation)
        {
            Vector3 forward = Flatten(h.forward);
            Vector3 direction = Quaternion.Euler(0f, yawOffset, 0f) * forward;
            position = h.position + direction * distance + Vector3.up * heightOffset;
            rotation = FacingRotation(position, h.position);
        }

        Quaternion FacingRotation(Vector3 panelPosition, Vector3 eyePosition)
        {
            // A world-space canvas reads correctly when its forward points away from the viewer.
            Vector3 away = panelPosition - eyePosition;
            Vector3 flat = Flatten(away);
            float pitch = Mathf.Clamp(Vector3.SignedAngle(flat, away, Vector3.Cross(Vector3.up, flat)), -maxPitch, maxPitch);
            return Quaternion.LookRotation(flat, Vector3.up) * Quaternion.Euler(pitch, 0f, 0f);
        }

        bool TryGetHead(out Transform h)
        {
            if (head == null && Camera.main != null) head = Camera.main.transform;
            h = head;
            return h != null;
        }

        static Vector3 Flatten(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized;
        }
    }
}
