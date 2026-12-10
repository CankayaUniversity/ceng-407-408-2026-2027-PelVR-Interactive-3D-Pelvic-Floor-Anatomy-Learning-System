using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Show/hide, isolate and ghost mode for physical meshes. Hidden meshes also disable their collider so they cannot be picked.
    /// Ghost mode swaps the shared material of non-focused meshes to a shared transparent material (no per-frame allocation).
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomyVisibilityController : MonoBehaviour
    {
        [SerializeField] private AnatomySelectionService selection;
        [SerializeField] private Material opaqueMaterial;
        [SerializeField] private Material ghostMaterial;

        public event Action Changed;
        public bool GhostMode { get; private set; }

        private readonly Dictionary<string, bool> visible = new Dictionary<string, bool>(StringComparer.Ordinal);

        private void Start()
        {
            if (selection != null) selection.SelectionChanged += _ => { if (GhostMode) ApplyGhost(); };
        }

        public bool IsVisible(string structureId) => !visible.TryGetValue(structureId, out var v) || v;

        public void SetVisible(string structureId, bool on, bool notify = true)
        {
            var b = selection.GetBinding(structureId);
            if (b == null) return;
            visible[structureId] = on;
            b.Renderer.enabled = on;
            if (b.Collider != null) b.Collider.enabled = on;
            foreach (var r in b.GetComponentsInChildren<LandmarkMarker>(true)) r.SetBoneVisible(on);
            if (notify) Changed?.Invoke();
        }

        public void Toggle(string structureId) => SetVisible(structureId, !IsVisible(structureId));

        /// <summary>Group from the data ("vertebrae", "femurs", "pelvis").</summary>
        public void SetGroupVisible(string group, bool on)
        {
            foreach (var m in selection.Database.meshes)
                if (m.visibilityGroup == group) SetVisible(m.structureId, on, false);
            Changed?.Invoke();
        }

        public bool IsGroupVisible(string group)
        {
            foreach (var m in selection.Database.meshes)
                if (m.visibilityGroup == group && IsVisible(m.structureId)) return true;
            return false;
        }

        public void ShowAll()
        {
            foreach (var b in selection.Bindings) SetVisible(b.StructureId, true, false);
            Changed?.Invoke();
        }

        /// <summary>Shows only the meshes touched by the current selection.</summary>
        public void HideNonSelected()
        {
            var keep = selection.StructuresOf(selection.Selected);
            if (keep.Count == 0) return;
            foreach (var b in selection.Bindings) SetVisible(b.StructureId, keep.Contains(b.StructureId), false);
            Changed?.Invoke();
        }

        public void SetGhost(bool on)
        {
            GhostMode = on;
            ApplyGhost();
            Changed?.Invoke();
        }

        private void ApplyGhost()
        {
            var focus = selection.StructuresOf(selection.Selected);
            foreach (var b in selection.Bindings)
            {
                bool ghost = GhostMode && focus.Count > 0 && !focus.Contains(b.StructureId);
                if (GhostMode && focus.Count == 0) ghost = false;
                b.Renderer.sharedMaterial = ghost && ghostMaterial != null ? ghostMaterial : opaqueMaterial;
            }
        }

        public void ResetAll()
        {
            GhostMode = false;
            ApplyGhost();
            ShowAll();
        }

        /// <summary>Layer availability: only layers backed by imported data report as available.</summary>
        public static bool IsLayerAvailable(ExplorerLayer layer) => layer == ExplorerLayer.Bones || layer == ExplorerLayer.Joints;

#if UNITY_EDITOR
        public void EditorSetup(AnatomySelectionService s, Material opaque, Material ghost)
        {
            selection = s; opaqueMaterial = opaque; ghostMaterial = ghost;
        }
#endif
    }
}
