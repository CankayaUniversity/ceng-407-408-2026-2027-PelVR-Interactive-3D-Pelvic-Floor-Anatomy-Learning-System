using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>
    /// Sits on the root of the pelvis model. Single place for:
    /// selection + highlight, layer show/hide and resetting the model.
    /// Input (desktop mouse or XR) calls into this component.
    /// </summary>
    [DisallowMultipleComponent]
    public class PelvisModelController : MonoBehaviour
    {
        [Header("Layer groups (assigned by the setup tool)")]
        [SerializeField] private Transform bonesGroup;
        [SerializeField] private Transform ligamentsGroup;
        [SerializeField] private Transform musclesGroup;

        /// <summary>Raised whenever the selected structure changes (null = nothing selected).</summary>
        public event Action<PelvicAnatomyStructure> SelectionChanged;

        public PelvicAnatomyStructure Selected { get; private set; }

        private struct SavedPose
        {
            public Transform Transform;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;
            public Vector3 LocalScale;
            public bool ActiveSelf;
        }

        private readonly List<SavedPose> initialState = new List<SavedPose>();

        private void Awake()
        {
            CaptureInitialState();
        }

        /// <summary>Stores the current transforms/visibility as the "original" state used by ResetModel.</summary>
        public void CaptureInitialState()
        {
            initialState.Clear();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                initialState.Add(new SavedPose
                {
                    Transform = t,
                    LocalPosition = t.localPosition,
                    LocalRotation = t.localRotation,
                    LocalScale = t.localScale,
                    ActiveSelf = t.gameObject.activeSelf
                });
            }
        }

        /// <summary>Clears the selection and restores position, rotation, scale and layer visibility.</summary>
        public void ResetModel()
        {
            Select(null);
            foreach (var pose in initialState)
            {
                if (pose.Transform == null) continue;
                pose.Transform.localPosition = pose.LocalPosition;
                pose.Transform.localRotation = pose.LocalRotation;
                pose.Transform.localScale = pose.LocalScale;
                pose.Transform.gameObject.SetActive(pose.ActiveSelf);
            }
        }

        public void Select(PelvicAnatomyStructure structure)
        {
            if (Selected == structure) return;
            if (Selected != null) Selected.SetHighlighted(false);
            Selected = structure;
            if (Selected != null) Selected.SetHighlighted(true);
            SelectionChanged?.Invoke(Selected);
        }

        /// <summary>Selects the structure, or deselects it if it is already selected.</summary>
        public void ToggleSelect(PelvicAnatomyStructure structure)
        {
            Select(Selected == structure ? null : structure);
        }

        public Transform GetLayerRoot(AnatomyLayer layer)
        {
            switch (layer)
            {
                case AnatomyLayer.Bones: return bonesGroup;
                case AnatomyLayer.Ligaments: return ligamentsGroup;
                case AnatomyLayer.Muscles: return musclesGroup;
                default: return null;
            }
        }

        public bool IsLayerVisible(AnatomyLayer layer)
        {
            var root = GetLayerRoot(layer);
            return root != null && root.gameObject.activeSelf;
        }

        public void SetLayerVisible(AnatomyLayer layer, bool visible)
        {
            var root = GetLayerRoot(layer);
            if (root == null) return;
            root.gameObject.SetActive(visible);
            if (!visible && Selected != null && Selected.Layer == layer) Select(null);
        }

        public void ToggleLayer(AnatomyLayer layer)
        {
            SetLayerVisible(layer, !IsLayerVisible(layer));
        }

#if UNITY_EDITOR
        public void EditorAssignGroups(Transform bones, Transform ligaments, Transform muscles)
        {
            bonesGroup = bones;
            ligamentsGroup = ligaments;
            musclesGroup = muscles;
        }
#endif
    }
}
