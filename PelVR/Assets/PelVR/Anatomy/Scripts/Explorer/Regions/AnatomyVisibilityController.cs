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
        // Reference meshes (Learning Mode): drawn with the ghost material, collider off so picking passes through them.
        private readonly HashSet<string> reference = new HashSet<string>(StringComparer.Ordinal);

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
            if (b.Collider != null) b.Collider.enabled = on && !reference.Contains(structureId);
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

        /// <summary>Layer show/hide (Bones, Muscles, ... as stored on each mesh in the data).</summary>
        public void SetLayerVisible(string layer, bool on)
        {
            foreach (var m in selection.Database.meshes)
                if (m.layer == layer) SetVisible(m.structureId, on, false);
            Changed?.Invoke();
        }

        public bool IsLayerVisible(string layer)
        {
            foreach (var m in selection.Database.meshes)
                if (m.layer == layer && IsVisible(m.structureId)) return true;
            return false;
        }

        public bool HasGroup(string group) => selection.Database.meshes.Exists(m => m.visibilityGroup == group);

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

        /// <summary>Raises Changed once after a batch of calls made with notify = false.</summary>
        public void NotifyChanged() => Changed?.Invoke();

        public bool IsReference(string structureId) => reference.Contains(structureId);

        /// <summary>Reference display: visible, transparent (ghost material), not selectable. Off restores the normal state.</summary>
        public void SetReference(string structureId, bool on, bool notify = true)
        {
            var b = selection.GetBinding(structureId);
            if (b == null) return;
            if (on) reference.Add(structureId); else reference.Remove(structureId);
            if (b.Collider != null) b.Collider.enabled = IsVisible(structureId) && !on;
            ApplyGhost();
            if (notify) Changed?.Invoke();
        }

        public void ClearReferences()
        {
            if (reference.Count == 0) return;
            var ids = new List<string>(reference);
            reference.Clear();
            foreach (var id in ids)
            {
                var b = selection.GetBinding(id);
                if (b != null && b.Collider != null) b.Collider.enabled = IsVisible(id);
            }
            ApplyGhost();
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
                if (reference.Contains(b.StructureId)) ghost = true;
                var def = b.DefaultMaterial != null ? b.DefaultMaterial : opaqueMaterial;
                var gh = b.GhostMaterial != null ? b.GhostMaterial : ghostMaterial;
                b.Renderer.sharedMaterial = ghost && gh != null ? gh : def;
            }
        }

        public void ResetAll()
        {
            GhostMode = false;
            reference.Clear();
            ApplyGhost();
            ShowAll();
        }

        /// <summary>Layer availability: only layers backed by imported geometry report as available.</summary>
        public bool IsLayerAvailable(ExplorerLayer layer) =>
            layer == ExplorerLayer.Joints ? selection.Database.HasLayer("Bones") : selection.Database.HasLayer(layer.ToString());

#if UNITY_EDITOR
        public void EditorSetup(AnatomySelectionService s, Material opaque, Material ghost)
        {
            selection = s; opaqueMaterial = opaque; ghostMaterial = ghost;
        }
#endif
    }
}
