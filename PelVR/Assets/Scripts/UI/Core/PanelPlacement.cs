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

        [Tooltip("Turn by the room's facing (the XR Origin's forward) instead of where the user happens to look, so room panels keep their place around the room's content.")]
        [SerializeField] bool anchorToRoom;
        [Tooltip("Move the panel up (or closer) when it would cut into room objects such as tables, walls or the floor.")]
        [SerializeField] bool avoidOverlap = true;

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

        public bool AnchorToRoom
        {
            get => anchorToRoom;
            set => anchorToRoom = value;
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
            // Tracking can start seconds after load (Quest Link); until then the camera sits at the floor.
            float until = Time.unscaledTime + 15f;
            yield return new WaitForSecondsRealtime(0.3f);
            while (Time.unscaledTime < until && !HeadTracked()) yield return null;
            yield return new WaitForSecondsRealtime(0.2f);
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
            Vector3 forward = Flatten(anchorToRoom && TryGetRoomForward(h, out var roomForward) ? roomForward : h.forward);
            Vector3 direction = Quaternion.Euler(0f, yawOffset, 0f) * forward;
            position = h.position + direction * distance + Vector3.up * heightOffset;
            rotation = FacingRotation(position, h.position);
            if (avoidOverlap) KeepClear(h.position, ref position, ref rotation);
        }

        static bool TryGetRoomForward(Transform h, out Vector3 forward)
        {
            var origin = h.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
            forward = origin != null ? origin.transform.forward : Vector3.forward;
            return origin != null;
        }

        static readonly Collider[] overlaps = new Collider[16];

        /// <summary>Raises the panel in small steps until it no longer cuts into scene objects; if that fails, brings it closer.</summary>
        void KeepClear(Vector3 eye, ref Vector3 position, ref Quaternion rotation)
        {
            if (!(transform is RectTransform rect)) return;
            Vector3 half = Vector3.Scale(new Vector3(rect.rect.width, rect.rect.height, 0f), transform.lossyScale) * 0.5f;
            half.z = 0.02f;
            const float step = 0.05f, maxRaise = 0.6f, minDistance = 0.5f;
            Vector3 start = position;
            for (float raised = 0f; raised <= maxRaise; raised += step)
            {
                position = start + Vector3.up * raised;
                if (!Overlaps(position, half, FacingRotation(position, eye))) { rotation = FacingRotation(position, eye); return; }
            }
            for (float d = distance - step; d >= minDistance; d -= step)
            {
                position = eye + (start - eye).normalized * d;
                if (!Overlaps(position, half, FacingRotation(position, eye))) { rotation = FacingRotation(position, eye); return; }
            }
            position = start; // nothing clear nearby: keep the configured place
        }

        bool Overlaps(Vector3 center, Vector3 halfExtents, Quaternion rotation)
        {
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var c = overlaps[i];
                // Other UI, the player's own rig and this panel don't count.
                if (c.transform.IsChildOf(transform) || c.GetComponentInParent<Canvas>() != null) continue;
                if (c.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue;
                return true;
            }
            return false;
        }

        static bool HeadTracked()
        {
            var cam = Camera.main;
            return cam != null && cam.transform.localPosition.sqrMagnitude > 1e-6f && cam.transform.position.y > 0.5f;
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
