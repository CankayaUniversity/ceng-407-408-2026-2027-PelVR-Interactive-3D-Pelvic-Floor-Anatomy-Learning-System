using System;
using System.Collections.Generic;
using PelVR.UI;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>
    /// Scene-wide hover, selection and highlight state for the anatomy model. Raises PelVREvents.OnStructureSelected
    /// so guided learning and assessment can react to the same selection.
    /// Highlight priority: feedback flash (correct/wrong) > selected > hint > hover.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class AnatomySelection : MonoBehaviour
    {
        static readonly List<AnatomyStructure> structures = new List<AnatomyStructure>();

        [SerializeField] Color hoverTint = new Color(0.50f, 0.85f, 0.90f, 0.35f);
        [SerializeField] Color selectedTint = new Color(0.08f, 0.72f, 0.65f, 0.65f);
        [SerializeField] Color hintTint = new Color(0.50f, 0.85f, 0.90f, 0.70f);
        [SerializeField] Color correctTint = new Color(0.30f, 0.69f, 0.48f, 0.80f);
        [SerializeField] Color wrongTint = new Color(0.88f, 0.42f, 0.42f, 0.80f);
        [SerializeField] float flashSeconds = 0.9f;

        readonly HashSet<string> hinted = new HashSet<string>();
        readonly Dictionary<string, (bool correct, float until)> flashes = new Dictionary<string, (bool, float)>();
        readonly List<string> expired = new List<string>();

        public static AnatomySelection Instance { get; private set; }

        /// <summary>Selected structure id, or empty.</summary>
        public string SelectedId { get; private set; } = string.Empty;
        public string HoveredId { get; private set; } = string.Empty;

        /// <summary>Lets an activity stop free selection (e.g. while dragging muscles).</summary>
        public bool SelectionEnabled { get; set; } = true;

        public event Action<string> SelectionChanged;
        public event Action<string> HoverChanged;

        /// <summary>Every trigger click on a structure, even while free selection is off (used by activities).</summary>
        public event Action<string> Clicked;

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

        void Update()
        {
            if (flashes.Count == 0) return;
            expired.Clear();
            foreach (var pair in flashes)
                if (Time.unscaledTime >= pair.Value.until) expired.Add(pair.Key);
            if (expired.Count == 0) return;
            foreach (var id in expired) flashes.Remove(id);
            RefreshHighlights();
        }

        public void SetHovered(string id, bool entering)
        {
            if (entering) HoveredId = id;
            else if (HoveredId == id) HoveredId = string.Empty;
            else return;
            if (entering) UIAudio.Play(UISound.Hover);
            RefreshHighlights();
            HoverChanged?.Invoke(HoveredId);
        }

        /// <summary>Called by a structure when it is clicked.</summary>
        public void Click(string id)
        {
            Clicked?.Invoke(id);
            ToggleSelect(id);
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

        /// <summary>Highlights these structures as a hint or learning focus (replaces earlier hints).</summary>
        public void SetHints(IEnumerable<string> ids)
        {
            hinted.Clear();
            if (ids != null)
                foreach (var id in ids)
                {
                    string n = AnatomyDatabase.NormalizeId(id);
                    if (!string.IsNullOrEmpty(n)) hinted.Add(n);
                }
            RefreshHighlights();
        }

        public void ClearHints() => SetHints(null);

        /// <summary>Briefly tints a structure green (correct) or red (wrong).</summary>
        public void Flash(string id, bool correct)
        {
            id = AnatomyDatabase.NormalizeId(id);
            if (string.IsNullOrEmpty(id)) return;
            flashes[id] = (correct, Time.unscaledTime + flashSeconds);
            RefreshHighlights();
        }

        /// <summary>Clears selection, hints and flashes, e.g. when an activity starts or ends.</summary>
        public void ResetState()
        {
            flashes.Clear();
            hinted.Clear();
            SelectionEnabled = true;
            if (!string.IsNullOrEmpty(SelectedId))
            {
                SelectedId = string.Empty;
                SelectionChanged?.Invoke(SelectedId);
            }
            RefreshHighlights();
        }

        /// <summary>True when at least one piece with this id is currently shown.</summary>
        public static bool IsVisible(string id)
        {
            foreach (var s in structures)
                if (s.Id == id && s.IsVisible) return true;
            return false;
        }

        /// <summary>True when the scene's model has a piece with this id.</summary>
        public static bool Exists(string id)
        {
            id = AnatomyDatabase.NormalizeId(id);
            foreach (var s in structures)
                if (s.Id == id) return true;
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
                Color tint = Color.clear;
                var kind = HighlightKind.None;
                if (flashes.TryGetValue(s.Id, out var flash)) { tint = flash.correct ? correctTint : wrongTint; kind = HighlightKind.Feedback; }
                else if (s.Id == SelectedId) { tint = selectedTint; kind = HighlightKind.Selected; }
                else if (hinted.Contains(s.Id)) { tint = hintTint; kind = HighlightKind.Hint; }
                else if (s.Id == HoveredId) { tint = hoverTint; kind = HighlightKind.Hover; }
                s.SetHighlight(kind, tint);
            }
        }
    }
}
