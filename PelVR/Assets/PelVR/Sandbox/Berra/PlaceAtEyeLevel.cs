using System.Collections;
using UnityEngine;

namespace PelVR.Sandbox
{
    /// <summary>
    /// Sandbox test: once head tracking is live, moves this object in front of the user at eye level, facing them.
    /// Uses the real head height, so it suits standing and seated users alike.
    /// </summary>
    public class PlaceAtEyeLevel : MonoBehaviour
    {
        [SerializeField, Tooltip("Metres in front of the eyes.")] float distance = 0.6f;
        [SerializeField, Tooltip("Metres below eye height (the model's centre sits about 1 cm above its root).")] float belowEyes = 0.06f;
        [SerializeField, Tooltip("Seconds to wait for a tracked head before placing anyway. Quest Link can take several seconds.")] float maxWait = 15f;
        [SerializeField, Tooltip("A head lower than this (metres) is treated as not tracked yet.")] float minEyeHeight = 0.5f;

        IEnumerator Start()
        {
            // Tracking poses arrive a few frames after load, and with Quest Link several seconds later.
            float until = Time.unscaledTime + maxWait;
            yield return new WaitForSecondsRealtime(0.3f);
            while (Time.unscaledTime < until && !HeadTracked()) yield return null;
            // Let the pose settle for a moment after tracking starts.
            yield return new WaitForSecondsRealtime(0.2f);
            Place();
        }

        bool HeadTracked()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            // Untracked, the camera sits at its parent's origin (on the floor in Floor tracking mode).
            return cam.transform.localPosition.sqrMagnitude > 1e-6f && cam.transform.position.y > minEyeHeight;
        }

        public void Place()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var head = cam.transform;
            var forward = head.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude < 1e-4f ? Vector3.forward : forward.normalized;
            transform.SetPositionAndRotation(head.position + forward * distance + Vector3.down * belowEyes,
                Quaternion.LookRotation(forward, Vector3.up));
            Debug.Log($"PlaceAtEyeLevel: t={Time.unscaledTime:0.00}s head world {head.position:F2} local {head.localPosition:F2} " +
                      $"offset {head.parent.localPosition:F2} -> model {transform.position:F2}", this);
        }
    }
}
