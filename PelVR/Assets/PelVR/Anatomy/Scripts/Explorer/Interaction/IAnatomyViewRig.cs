using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// What "look at the anatomy from there" means on a platform. The desktop explorer moves its camera around the model
    /// (<see cref="AnatomyOrbitCamera"/>); in VR the head stays free and the model is turned in front of the user.
    /// Neither may change the anatomical pose or the measurements.
    /// </summary>
    public interface IAnatomyViewRig
    {
        Camera Camera { get; }
        void ResetView();
        void SetView(AnatomicalView view, bool keepDistance = true);

        /// <summary>Shows a structure from a direction (world space, structure -> viewer).</summary>
        void FocusOn(Bounds structure, Vector3 toViewer, Vector3 up);

        object CaptureView();
        void RestoreView(object view);
    }
}
