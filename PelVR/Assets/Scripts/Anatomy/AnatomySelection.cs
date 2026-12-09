using System;
using System.Collections.Generic;
using PelVR.UI;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>
    /// Scene-wide hover and selection state for the anatomy model. Raises PelVREvents.OnStructureSelected
    /// so guided learning and assessment can react to the same selection.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class AnatomySelection : MonoBehaviour
    {
        static readonly List<AnatomyStructure> structures = new List<AnatomyStructure>();

        [SerializeField] Color hoverTint = new Color(0.50f, 0.85f, 0.90f, 0.35f);
        [SerializeField] Color selectedTint = new Color(0.08f, 0.72f, 0.65f, 0.65f);

        public static AnatomySelection Instance { get; private set; }

        /// <summary>Selected structure id, or empty.</summary>
        public string SelectedId { get; private set; } = string.Empty;
        public string HoveredId { get; private set; } = string.Empty;

        /// <summary>Lets an activity (e.g. assessment) stop free selection.</summary>
        public bool SelectionEnabled { get; set; } = true;

        public event Action<string> SelectionChanged;
        public event Action<string> HoverChanged;

        public static IReadOnlyList<AnatomyStructure> Structures => structures;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            structures.Clear();
            Instance = null;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("Only one AnatomySelection per scene is used.", this);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        internal static void Register(AnatomyStructure s)
        {
            if (!structures.Contains(s)) structures.Add(s);
        }

        internal static void Unregister(AnatomyStructure s) => structures.Remove(s);

        public void SetHovered(string id, bool entering)
        {
            if (entering) HoveredId = id;
            else if (HoveredId == id) HoveredId = string.Empty;
            else return;
            if (entering) UIAudio.Play(UISound.Hover);
            RefreshHighlights();
            HoverChanged?.Invoke(HoveredId);
        }

        public void ToggleSelect(string id)
        {
            if (!SelectionEnabled) return;
            Select(id == SelectedId ? string.Empty : id);
        }

        public void Select(string id)
        {
            id = AnatomyDatabase.NormalizeId(id);
            if (id == SelectedId) return;
            SelectedId = id;
            UIAudio.Play(string.IsNullOrEmpty(id) ? UISound.Close : UISound.Click);
            RefreshHighlights();
            SelectionChanged?.Invoke(SelectedId);
            if (!string.IsNullOrEmpty(id)) PelVREvents.RaiseStructureSelected(id);
        }

        public void ClearSelection() => Select(string.Empty);

        /// <summary>True when at least one piece with this id is currently shown.</summary>
        public static bool IsVisible(string id)
        {
            foreach (var s in structures)
                if (s.Id == id && s.IsVisible) return true;
            return false;
        }

        public static bool TryGetBounds(string id, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var s in structures)
            {
                if (s.Id != id || !s.TryGetBounds(out var b)) continue;
                if (!any) { bounds = b; any = true; }
                else bounds.Encapsulate(b);
            }
            return any;
        }

        public void RefreshHighlights()
        {
            foreach (var s in structures)
            {
                var state = s.Id == SelectedId ? AnatomyStructure.Highlight.Selected
                    : s.Id == HoveredId ? AnatomyStructure.Highlight.Hover
                    : AnatomyStructure.Highlight.None;
                s.SetHighlight(state, hoverTint, selectedTint);
            }
        }
    }
}
