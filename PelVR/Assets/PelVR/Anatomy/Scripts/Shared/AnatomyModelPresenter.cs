using System;
using PelVR.Anatomy.Explorer;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>
    /// The presentation transform of the shared model: where it floats, how it is turned and how large it is shown.
    /// Only the model's root moves. The anatomical pose, the detached parts and the reference space below it are untouched, so
    /// measurements and the parts' places stay valid. Views and Focus turn the model towards the user; the user is never moved.
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomyModelPresenter : MonoBehaviour, IAnatomyViewRig
    {
        /// <summary>Position of the model's middle, rotation of its root, and size (1 = life size).</summary>
        public struct Placement
        {
            public Vector3 Center;
            public Quaternion Rotation;
            public float Size;
        }

        [SerializeField] ModelManipulationSettings settings;

        Vector3 homePosition, homeScale, middle; // middle: of the model, in the root's space
        Quaternion homeRotation, referenceInRoot;
        float sizeAtScaleOne;
        Vector3 inspectionCenter, viewpoint;
        Placement from, to;
        float time, duration;
        bool finishHome;

        public ModelManipulationSettings Settings => settings;
        public bool IsPresenting { get; private set; }
        public bool IsMoving => duration > 0f;
        public Placement Current { get; private set; }

        public Camera Camera => Camera.main;

        public void Configure(ModelManipulationSettings manipulation) => settings = manipulation;

        /// <summary>Starts from where the model stands now. The viewpoint is the user's eye position the views are turned to.</summary>
        public void Begin(SharedAnatomyModel model, Vector3 center, Vector3 eye)
        {
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;
            homeScale = transform.localScale;
            var reference = model.ReferenceSpace;
            referenceInRoot = Quaternion.Inverse(transform.rotation) * reference.rotation;
            sizeAtScaleOne = reference.lossyScale.x / Mathf.Max(1e-6f, transform.localScale.x);

            bool any = false;
            var bounds = new Bounds();
            foreach (var b in model.Selection.Bindings)
            {
                if (b == null || b.Renderer == null) continue;
                if (!any) { bounds = b.Renderer.bounds; any = true; }
                else bounds.Encapsulate(b.Renderer.bounds);
            }
            middle = any ? transform.InverseTransformPoint(bounds.center) : Vector3.zero;
            inspectionCenter = center;
            viewpoint = eye;
            IsPresenting = true;
            Current = new Placement { Center = transform.TransformPoint(middle), Rotation = transform.rotation, Size = sizeAtScaleOne * transform.localScale.x };
        }

        /// <summary>Moves the model back to where <see cref="Begin"/> found it, to the last bit.</summary>
        public void ReturnHome(float seconds)
        {
            if (!IsPresenting) return;
            var parent = transform.parent;
            var matrix = (parent != null ? parent.localToWorldMatrix : Matrix4x4.identity) * Matrix4x4.TRS(homePosition, homeRotation, homeScale);
            MoveTo(new Placement { Center = matrix.MultiplyPoint3x4(middle), Rotation = matrix.rotation, Size = sizeAtScaleOne * homeScale.x }, seconds);
            finishHome = true;
            if (seconds <= 0f) FinishHome();
        }

        void FinishHome()
        {
            transform.localPosition = homePosition;
            transform.localRotation = homeRotation;
            transform.localScale = homeScale;
            finishHome = false;
            IsPresenting = false;
            duration = 0f;
        }

        /// <summary>Places the model at once, e.g. while it is held.</summary>
        public void Place(Placement placement)
        {
            duration = 0f;
            finishHome = false;
            Apply(placement);
        }

        public void MoveTo(Placement placement, float seconds)
        {
            finishHome = false;
            if (seconds <= 0f)
            {
                Place(placement);
                return;
            }
            from = Current;
            to = placement;
            time = 0f;
            duration = seconds;
        }

        void Update()
        {
            if (duration <= 0f) return;
            time += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, time / duration);
            Apply(new Placement
            {
                Center = Vector3.Lerp(from.Center, to.Center, k),
                Rotation = Quaternion.Slerp(from.Rotation, to.Rotation, k),
                Size = Mathf.Lerp(from.Size, to.Size, k),
            });
            if (time < duration) return;
            duration = 0f;
            if (finishHome) FinishHome();
        }

        void Apply(Placement p)
        {
            Current = p;
            float scale = p.Size / sizeAtScaleOne;
            transform.localScale = homeScale * (scale / homeScale.x);
            transform.rotation = p.Rotation;
            transform.position = p.Center - p.Rotation * Vector3.Scale(transform.lossyScale, middle);
        }

        public float ClampSize(float size) => Mathf.Clamp(size, settings.minSize, settings.maxSize);

        // ------------------------------------------------------------------ views

        Vector3 ToViewer
        {
            get
            {
                var flat = Vector3.ProjectOnPlane(viewpoint - inspectionCenter, Vector3.up);
                return flat.sqrMagnitude < 1e-6f ? Vector3.back : flat.normalized;
            }
        }

        public void ResetView() => MoveTo(new Placement
        {
            Center = inspectionCenter, Rotation = RotationFor(AnatomicalView.Anterior), Size = ClampSize(settings.inspectionSize),
        }, settings.viewSeconds);

        public void SetView(AnatomicalView view, bool keepDistance = true)
        {
            var goal = duration > 0f && !finishHome ? to : Current;
            goal.Rotation = RotationFor(view);
            if (!keepDistance) goal.Size = ClampSize(settings.inspectionSize);
            MoveTo(goal, settings.viewSeconds);
        }

        // Axes of the reference space (see AnatomyOrbitCamera): superior +Y, anterior -Z, patient left +X.
        Quaternion RotationFor(AnatomicalView view)
        {
            Vector3 side, up = Vector3.up;
            switch (view)
            {
                case AnatomicalView.Posterior: side = Vector3.forward; break;
                case AnatomicalView.LeftLateral: side = Vector3.right; break;
                case AnatomicalView.RightLateral: side = Vector3.left; break;
                case AnatomicalView.Superior: side = Vector3.up; up = Vector3.back; break;
                case AnatomicalView.Inferior: side = Vector3.down; up = Vector3.back; break;
                default: side = Vector3.back; break;
            }
            var reference = Quaternion.LookRotation(ToViewer, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(side, up));
            return reference * Quaternion.Inverse(referenceInRoot);
        }

        public void FocusOn(Bounds structure, Vector3 toViewer, Vector3 up)
        {
            var turn = Quaternion.LookRotation(ToViewer, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(toViewer, up));
            float extent = Mathf.Max(0.001f, structure.size.magnitude);
            float size = Mathf.Clamp(Current.Size * settings.focusedSize / extent, settings.minSize, Mathf.Min(settings.maxSize, settings.maxFocusSize));
            var offset = turn * (structure.center - Current.Center) * (size / Current.Size);
            MoveTo(new Placement { Center = inspectionCenter - offset, Rotation = turn * Current.Rotation, Size = size }, settings.viewSeconds);
        }

        public object CaptureView() => duration > 0f && !finishHome ? to : Current;

        public void RestoreView(object view) => MoveTo((Placement)view, settings.viewSeconds);
    }
}
