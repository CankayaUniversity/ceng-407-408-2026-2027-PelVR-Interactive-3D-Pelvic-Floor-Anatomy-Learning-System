using Unity.XR.CoreUtils;
using UnityEngine;

namespace PelVR.Rooms
{
    [RequireComponent(typeof(XROrigin))]
    public class RoomPlayer : MonoBehaviour
    {
        const float SettleSeconds = 0.5f;
        const float WallMargin = 0.25f;
        const float FallDepth = 0.4f;

        [SerializeField] Vector2 roomSize = new Vector2(7f, 7f);

        XROrigin origin;
        CharacterController body;
        Vector3 startPosition;
        Vector3 startForward;
        float settleUntil;

        void Awake()
        {
            origin = GetComponent<XROrigin>();
            body = GetComponent<CharacterController>();
            startPosition = transform.position;
            startForward = transform.forward;
        }

        void Start() => settleUntil = Time.unscaledTime + SettleSeconds;

        void Update()
        {
            if (origin.Camera == null) return;
            if (Time.unscaledTime < settleUntil || transform.position.y < startPosition.y - FallDepth) ReturnToStart();
            else KeepInside();
        }

        public void ReturnToStart()
        {
            if (origin.Camera == null) return;
            bool wasEnabled = PauseBody();
            transform.position = new Vector3(transform.position.x, startPosition.y, transform.position.z);
            if (Vector3.ProjectOnPlane(origin.Camera.transform.forward, Vector3.up).sqrMagnitude > 0.01f)
                origin.MatchOriginUpCameraForward(Vector3.up, startForward);
            ShiftHeadTo(startPosition.x, startPosition.z);
            ResumeBody(wasEnabled);
        }

        void KeepInside()
        {
            var head = origin.Camera.transform.position;
            float halfWidth = roomSize.x / 2f - WallMargin, halfDepth = roomSize.y / 2f - WallMargin;
            float x = Mathf.Clamp(head.x, -halfWidth, halfWidth), z = Mathf.Clamp(head.z, -halfDepth, halfDepth);
            if (Mathf.Approximately(x, head.x) && Mathf.Approximately(z, head.z)) return;
            bool wasEnabled = PauseBody();
            ShiftHeadTo(x, z);
            ResumeBody(wasEnabled);
        }

        void ShiftHeadTo(float x, float z)
        {
            var head = origin.Camera.transform.position;
            transform.position += new Vector3(x - head.x, 0f, z - head.z);
        }

        bool PauseBody()
        {
            bool wasEnabled = body != null && body.enabled;
            if (wasEnabled) body.enabled = false;
            return wasEnabled;
        }

        void ResumeBody(bool wasEnabled)
        {
            if (wasEnabled) body.enabled = true;
        }
    }
}
