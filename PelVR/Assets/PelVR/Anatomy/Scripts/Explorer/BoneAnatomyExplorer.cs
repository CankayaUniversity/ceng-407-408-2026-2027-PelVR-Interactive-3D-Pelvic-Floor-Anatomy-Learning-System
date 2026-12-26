using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Composition root of the Bone Anatomy Explorer scene. Owns no anatomy logic; wires services and implements Reset.
    /// Future modules (muscles, ligaments, organs) register their own RegionMeshBinding-like components with the
    /// same selection service and database format instead of changing this class.
    /// </summary>
    [DisallowMultipleComponent]
    public class BoneAnatomyExplorer : MonoBehaviour
    {
        [SerializeField] private AnatomySelectionService selection;
        [SerializeField] private AnatomyVisibilityController visibility;
        [SerializeField] private AnatomyMeasurementSystem measurements;
        [SerializeField] private AnatomyOrbitCamera orbit;
        [SerializeField] private SelectionLevel startLevel = SelectionLevel.Region;

        public AnatomySelectionService Selection => selection;
        public AnatomyVisibilityController Visibility => visibility;
        public AnatomyMeasurementSystem Measurements => measurements;
        public AnatomyOrbitCamera Orbit => orbit;

        public void FocusSelection()
        {
            if (selection.TryGetBounds(selection.Selected, out var b)) orbit.Focus(b);
        }

        public void IsolateSelection()
        {
            visibility.HideNonSelected();
            FocusSelection();
        }

        /// <summary>Clears selection, visibility, ghost, measurements and camera. Language is kept.</summary>
        public void ResetAll()
        {
            selection.Clear();
            selection.ClearHover();
            selection.SetLevel(startLevel);
            visibility.ResetAll();
            measurements.HideAll();
            orbit.ResetView();
        }

/// <summary>Wires the service at runtime, before the object is first enabled (rooms that load the anatomy model at start).</summary>
        public void Configure(AnatomySelectionService s, AnatomyVisibilityController v, AnatomyMeasurementSystem m, AnatomyOrbitCamera o)
        {
            selection = s; visibility = v; measurements = m; orbit = o;
        }

#if UNITY_EDITOR
        public void EditorSetup(AnatomySelectionService s, AnatomyVisibilityController v, AnatomyMeasurementSystem m, AnatomyOrbitCamera o) => Configure(s, v, m, o);
#endif
    }
}
