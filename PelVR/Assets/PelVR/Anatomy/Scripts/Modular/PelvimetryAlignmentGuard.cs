using PelVR.Anatomy.Explorer;
using UnityEngine;

namespace PelVR.Anatomy.Modular
{
    /// <summary>
    /// Pelvic diameters are computed from where the bones are now, so a moved bone would give a wrong value.
    /// Opening pelvimetry or showing a measurement puts the model together first and keeps it together; while the model
    /// is apart the measurement system rests and its values stay those of the assembled pelvis.
    /// </summary>
    [DisallowMultipleComponent]
    public class PelvimetryAlignmentGuard : MonoBehaviour
    {
        [SerializeField] ModularAnatomyController parts;
        [SerializeField] AnatomyMeasurementSystem measurements;
        [SerializeField] PelvimetryTool tool;
        bool checking;

        public void Configure(ModularAnatomyController controller, AnatomyMeasurementSystem system, PelvimetryTool pelvimetry)
        {
            parts = controller;
            measurements = system;
            tool = pelvimetry;
        }

        void OnEnable()
        {
            if (measurements == null || parts == null) return; // configured later, by the room
            if (tool != null) tool.Changed += Check;
            measurements.Changed += Check;
            parts.Changed += OnPartsChanged;
        }

        void OnDisable()
        {
            if (measurements == null || parts == null) return;
            if (tool != null) tool.Changed -= Check;
            measurements.Changed -= Check;
            parts.Changed -= OnPartsChanged;
            measurements.enabled = true;
        }

        bool MeasurementShown()
        {
            if (tool != null && tool.Active) return true;
            foreach (var state in measurements.States)
                if (state.Visible) return true;
            return false;
        }

        void Check()
        {
            if (checking) return;
            checking = true;
            bool shown = MeasurementShown();
            bool wasApart = parts.Separated || !parts.IsAligned;
            parts.SetBlocked(shown);
            if (shown && wasApart)
            {
                // The value and the line were just made from the displaced bones: make them again.
                string id = tool != null && tool.Current != null ? tool.Current.Record.id : null;
                measurements.Recalculate();
                if (id != null) tool.Show(id);
            }
            checking = false;
        }

        void OnPartsChanged() => measurements.enabled = !parts.Separated && parts.IsAligned;
    }
}
