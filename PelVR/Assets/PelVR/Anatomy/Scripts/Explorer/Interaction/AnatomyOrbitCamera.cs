using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PelVR.Anatomy.Explorer
{
    public enum AnatomicalView { Anterior, Posterior, LeftLateral, RightLateral, Superior, Inferior }

    /// <summary>
    /// Presentation camera: orbits, pans and zooms around the anatomy. It never moves or scales the anatomy,
    /// so rest pose and measurements are unaffected. Anatomical axes (verified import convention):
    /// superior +Y, anterior -Z, patient left +X (of the display root).
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomyOrbitCamera : MonoBehaviour, IAnatomyViewRig
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Transform displayRoot;
        [SerializeField] private Renderer[] framedRenderers;
        [SerializeField] private float rotateDegreesPerPixel = 0.3f;
        [SerializeField] private float minDistance = 0.08f;
        [Tooltip("V3.4: closest distance the Focus action may use for very small structures (user zoom keeps minDistance).")]
        [SerializeField] private float focusMinDistance = 0.035f;
        [SerializeField] private float maxDistance = 2.5f;
        [Tooltip("Desktop only: SMAA on this camera. Keep off for XR cameras (performance).")]
        [SerializeField] private bool desktopAntialiasing = true;
        [SerializeField] private float framingMargin = 1.08f;

        private Vector3 center;
        private Vector3 pan;
        private Quaternion orientation = Quaternion.identity;
        private float distance = 0.6f;
        private float defaultDistance = 0.6f;
        private Rect freeViewport = new Rect(0f, 0f, 1f, 1f);   // normalized screen area not covered by UI panels
        private float boundsRadius = 0.15f;

        public Camera Camera => viewCamera;

        /// <summary>Complete orbit state (for "back to previous view"; no per-frame allocation).</summary>
        public struct OrbitState { public Vector3 Center, Pan; public Quaternion Orientation; public float Distance; }

        public OrbitState CaptureState() => new OrbitState { Center = center, Pan = pan, Orientation = orientation, Distance = distance };

        public void RestoreState(OrbitState s)
        {
            center = s.Center; pan = s.Pan; orientation = s.Orientation; distance = Mathf.Clamp(s.Distance, Mathf.Min(minDistance, focusMinDistance), maxDistance);
            Apply();
        }

        /// <summary>Looks at the current orbit centre from the given direction (world space, centre -> camera).</summary>
        public void LookFrom(Vector3 toCamera, Vector3 up)
        {
            if (toCamera.sqrMagnitude < 1e-8f) return;
            orientation = Quaternion.LookRotation(-toCamera.normalized, up);
            Apply();
        }

        public object CaptureView() => CaptureState();
        public void RestoreView(object view) => RestoreState((OrbitState)view);

        public void FocusOn(Bounds structure, Vector3 toViewer, Vector3 up)
        {
            LookFrom(toViewer, up);
            Focus(structure, 1.45f);
        }

        /// <summary>Centres on bounds with an explicit radius margin (Focus uses 1.6).</summary>
        public void Focus(Bounds b, float margin)
        {
            center = b.center;
            pan = Vector3.zero;
            distance = Mathf.Max(FitDistanceUnclamped(Mathf.Max(b.extents.magnitude, 0.008f), margin), Mathf.Min(minDistance, focusMinDistance));
            distance = Mathf.Min(distance, maxDistance);
            Apply();
        }

        /// <summary>World-space centre the camera orbits around.</summary>
        public Vector3 OrbitCenter => center + pan;
        public float Distance => distance;

        private void Awake() => ConfigureCamera();

        private void Start() => ResetView();

        /// <summary>Camera-scoped quality settings (no shared URP asset changes).</summary>
        public void ConfigureCamera()
        {
            if (viewCamera == null || !desktopAntialiasing) return;
            var data = viewCamera.GetUniversalAdditionalCameraData();
            if (data == null) return;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.Medium;
            data.renderPostProcessing = true;
        }

        /// <summary>
        /// Area of the screen (normalized) where the model should be framed, e.g. between the side panels.
        /// The projection is shifted so the orbit centre appears in the middle of this area; the anatomy is never moved or scaled.
        /// </summary>
        public void SetFreeViewport(Rect normalized, bool refit)
        {
            normalized.xMin = Mathf.Clamp01(normalized.xMin); normalized.xMax = Mathf.Clamp(normalized.xMax, normalized.xMin + 0.1f, 1f);
            normalized.yMin = Mathf.Clamp01(normalized.yMin); normalized.yMax = Mathf.Clamp(normalized.yMax, normalized.yMin + 0.1f, 1f);
            freeViewport = normalized;
            if (refit) distance = FitDistance(boundsRadius, framingMargin);
            Apply();
        }

        public Rect FreeViewport => freeViewport;

        /// <summary>Distance at which a sphere of the given radius fits the free viewport (vertical and horizontal).</summary>
        private float FitDistance(float radius, float margin) => Mathf.Clamp(FitDistanceUnclamped(radius, margin), minDistance, maxDistance);

        private float FitDistanceUnclamped(float radius, float margin)
        {
            float vfov = (viewCamera != null ? viewCamera.fieldOfView : 35f) * 0.5f * Mathf.Deg2Rad;
            float aspect = viewCamera != null ? viewCamera.aspect : 16f / 9f;
            float tv = Mathf.Tan(vfov) * freeViewport.height;
            float th = Mathf.Tan(vfov) * aspect * freeViewport.width;
            float t = Mathf.Max(1e-3f, Mathf.Min(tv, th));
            return radius / t * margin;
        }

        public void ResetView()
        {
            var b = ComputeBounds();
            center = b.center;
            pan = Vector3.zero;
            boundsRadius = Mathf.Max(b.extents.magnitude * 0.82f, 0.05f);   // box corners are rarely all in view at once
            defaultDistance = FitDistance(boundsRadius, framingMargin);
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
            // after a close V3.4 focus the user can zoom out normally without a jump (older scenes never go below minDistance)
            distance = Mathf.Clamp(distance * Mathf.Pow(0.9f, steps), Mathf.Min(minDistance, distance), maxDistance);
            Apply();
        }

        /// <summary>Centres the orbit on bounds (e.g. the selected region) without changing the view direction.</summary>
        public void Focus(Bounds b)
        {
            center = b.center;
            pan = Vector3.zero;
            distance = FitDistance(Mathf.Max(b.extents.magnitude, 0.015f), 1.6f);
            Apply();
        }

        private void Apply()
        {
            if (viewCamera == null) return;
            var target = center + pan;
            viewCamera.transform.SetPositionAndRotation(target - orientation * Vector3.forward * distance, orientation);
            viewCamera.nearClipPlane = Mathf.Max(0.005f, distance * 0.02f);
            viewCamera.farClipPlane = distance * 10f + 1f;
            ApplyProjectionShift();
        }

        private Vector2 appliedShift;
        private float appliedAspect;

        /// <summary>Off-centre projection: the orbit centre appears in the middle of the free viewport.</summary>
        private void ApplyProjectionShift()
        {
            var shift = new Vector2(2f * freeViewport.center.x - 1f, 2f * freeViewport.center.y - 1f);
            viewCamera.ResetProjectionMatrix();
            if (shift.sqrMagnitude < 1e-8f) { appliedShift = shift; appliedAspect = viewCamera.aspect; return; }
            var m = viewCamera.projectionMatrix;
            m[0, 2] = -shift.x;
            m[1, 2] = -shift.y;
            viewCamera.projectionMatrix = m;
            appliedShift = shift; appliedAspect = viewCamera.aspect;
        }

        private void LateUpdate()
        {
            // window resize: keep the off-centre projection in sync with the current aspect ratio
            if (viewCamera != null && !Mathf.Approximately(appliedAspect, viewCamera.aspect)) Apply();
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
