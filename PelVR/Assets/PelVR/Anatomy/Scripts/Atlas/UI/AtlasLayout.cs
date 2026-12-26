using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>
    /// Where the atlas panels float around the user. Angles and distances are measured from the eyes, facing the table; one canvas
    /// unit is one millimetre. Change the asset in the Inspector to move or resize a panel; no code or scene edit is needed.
    /// </summary>
    [CreateAssetMenu(fileName = "AtlasLayout", menuName = "PelVR/Anatomy/Atlas Layout")]
    public class AtlasLayout : ScriptableObject
    {
        [Serializable]
        public class PanelPose
        {
            public string id;
            [Range(-90f, 90f)] public float yaw;
            [Tooltip("Horizontal distance from the eyes, metres.")] public float distance = 1.1f;
            [Tooltip("Height from the eyes, metres.")] public float height;
            [Tooltip("The height is that of the panel's top edge (panels that grow downwards) instead of its middle.")] public bool fromTop;
            [Tooltip("Width in canvas units (mm); 0 fits the content.")] public float width;
            [Tooltip("Tallest the panel may get, in canvas units; longer lists scroll.")] public float maxHeight = 900f;
            [Tooltip("Lowest height above the table top, metres.")] public float aboveTable = 0.12f;
        }

        public List<PanelPose> panels = new List<PanelPose>();

        public PanelPose Get(string id)
        {
            foreach (var p in panels) if (p.id == id) return p;
            Debug.LogWarning($"AtlasLayout: no pose for '{id}', using the default.", this);
            return new PanelPose { id = id };
        }

#if UNITY_EDITOR
        /// <summary>Raised when a value is changed in the Inspector, so an open atlas follows while it is being tuned.</summary>
        public event Action Edited;
        void OnValidate() => Edited?.Invoke();
#endif
    }
}
