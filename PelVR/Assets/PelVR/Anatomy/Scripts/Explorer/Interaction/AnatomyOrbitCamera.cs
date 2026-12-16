using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    public enum AnatomicalView { Anterior, Posterior, LeftLateral, RightLateral, Superior, Inferior }

    /// <summary>
    /// Presentation camera: orbits, pans and zooms around the anatomy. It never moves or scales the anatomy,
    /// so rest pose and measurements are unaffected. Anatomical axes (verified import convention):
    /// superior +Y, anterior -Z, patient left +X (of the display root).
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomyOrbitCamera : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Transform displayRoot;
        [SerializeField] private Renderer[] framedRenderers;
        [SerializeField] private float rotateDegreesPerPixel = 0.3f;
        [SerializeField] private float minDistance = 0.08f;
        [SerializeField] private float maxDistance = 2.5f;

        private Vector3 center;
        private Vector3 pan;
        private Quaternion orientation = Quaternion.identity;
        private float distance = 0.6f;
        private float defaultDistance = 0.6f;

        public Camera Camera => viewCamera;
        public float Distance => distance;

        private void Start() => ResetView();

        public void ResetView()
        {
            var b = ComputeBounds();
            center = b.center;
            pan = Vector3.zero;
            float half = Mathf.Max(b.extents.magnitude, 0.05f);
            float fov = (viewCamera != null ? viewCamera.fieldOfView : 40f) * 0.5f * Mathf.Deg2Rad;
            defaultDistance = half / Mathf.Sin(fov) * 1.02f;
            distance = defaultDistance;
            SetView(AnatomicalView.Anterior, false);
            Apply();
        }

        public void SetView(AnatomicalView view, bool keepDistance = true)
        {
            var root = displayRoot != null ? displayRoot : transform;
            Vector3 up = root.up, toCamera;
            switch (view)
            {
                case AnatomicalView.Posterior: toCamera = root.forward; break;
                case AnatomicalView.LeftLateral: toCamera = root.right; break;      // patient's left = +X
                case AnatomicalView.RightLateral: toCamera = -root.right; break;
                case AnatomicalView.Superior: toCamera = root.up; up = -root.forward; break;   // anterior at top of screen
                case AnatomicalView.Inferior: toCamera = -root.up; up = -root.forward; break;
                default: toCamera = -root.forward; break;                          // anterior = -Z
            }
            orientation = Quaternion.LookRotation(-toCamera, up);
            pan = Vector3.zero;
            if (!keepDistance) distance = defaultDistance;
            Apply();
        }

        public void Rotate(Vector2 pixelDelta)
        {
            var up = displayRoot != null ? displayRoot.up : Vector3.up;
            orientation = Quaternion.AngleAxis(pixelDelta.x * rotateDegreesPerPixel, up) * orientation;
            orientation = Quaternion.AngleAxis(-pixelDelta.y * rotateDegreesPerPixel, orientation * Vector3.right) * orientation;
            Apply();
        }

        public void Pan(Vector2 pixelDelta)
        {
            float k = distance * 0.0015f;
            pan += (-(orientation * Vector3.right) * pixelDelta.x - (orientation * Vector3.up) * pixelDelta.y) * k;
            Apply();
        }

        public void Zoom(float steps)
        {
            distance = Mathf.Clamp(distance * Mathf.Pow(0.9f, steps), minDistance, maxDistance);
            Apply();
        }

        /// <summary>Centres the orbit on bounds (e.g. the selected region) without changing the view direction.</summary>
        public void Focus(Bounds b)
        {
            center = b.center;
            pan = Vector3.zero;
            float half = Mathf.Max(b.extents.magnitude, 0.015f);
            float fov = (viewCamera != null ? viewCamera.fieldOfView : 40f) * 0.5f * Mathf.Deg2Rad;
            distance = Mathf.Clamp(half / Mathf.Sin(fov) * 1.6f, minDistance, maxDistance);
            Apply();
        }

        private void Apply()
        {
            if (viewCamera == null) return;
            var target = center + pan;
            viewCamera.transform.SetPositionAndRotation(target - orientation * Vector3.forward * distance, orientation);
            viewCamera.nearClipPlane = Mathf.Max(0.005f, distance * 0.02f);
            viewCamera.farClipPlane = distance * 10f + 1f;
        }

        private Bounds ComputeBounds()
        {
            var b = new Bounds(displayRoot != null ? displayRoot.position : Vector3.zero, Vector3.one * 0.3f);
            bool any = false;
            if (framedRenderers != null)
                foreach (var r in framedRenderers)
                {
                    if (r == null) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
            return b;
        }

#if UNITY_EDITOR
        public void EditorSetup(Camera cam, Transform root, Renderer[] renderers)
        {
            viewCamera = cam; displayRoot = root; framedRenderers = renderers;
        }
#endif
    }
}
