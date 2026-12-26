using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Independent multi-selection on top of AnatomySelectionService (which keeps the primary = last selected entry, so Version 3
    /// code keeps working). Highlights are the union of all selected entries; removing one entry recomputes the union, so atoms
    /// shared by overlapping concepts stay lit while another selected concept still owns them.
    /// Input-agnostic: desktop Ctrl+Click, the UI multi-select toggle or an XR controller all call Select(entry, additive).
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomyMultiSelection : MonoBehaviour
    {
        [SerializeField] private AnatomySelectionService selection;

        public event Action Changed;
        public IReadOnlyList<ConceptEntry> Items => items;
        public ConceptEntry Primary => items.Count > 0 ? items[items.Count - 1] : null;
        public bool MultiMode { get; set; }
        public AnatomySelectionService Selection => selection;

        private readonly List<ConceptEntry> items = new List<ConceptEntry>();
        private bool syncing;
        private bool initialized;

        public void Initialize()
        {
            if (initialized) return;
            initialized = true;
            selection.Initialize();
            selection.SelectionChanged += OnPrimaryChanged;
            selection.HoverChanged += _ => ApplyHighlights();
        }

        private void OnDestroy()
        {
            if (selection != null) selection.SelectionChanged -= OnPrimaryChanged;
        }

        // selection made elsewhere (Version 3 code, measurement system): becomes a single selection
        private void OnPrimaryChanged(ConceptEntry e)
        {
            if (syncing) return;
            items.Clear();
            if (e != null) items.Add(e);
            ApplyHighlights();
            Changed?.Invoke();
        }

        public bool Contains(ConceptEntry e) => e != null && items.Contains(e);

        /// <summary>additive: toggle in the set (Ctrl+Click / multi-select mode); otherwise replace the selection.</summary>
        public void Select(ConceptEntry e, bool additive)
        {
            if (e == null) { if (!additive) Clear(); return; }
            additive |= MultiMode;
            if (!additive) { items.Clear(); items.Add(e); }
            else if (items.Contains(e)) items.Remove(e);
            else
            {
                // a child region inside an already selected whole structure (or the reverse) replaces it, so deselect works per concept
                items.RemoveAll(x => SameFootprint(x, e));
                items.Add(e);
            }
            Sync();
        }

        public void SetItems(IEnumerable<ConceptEntry> entries)
        {
            items.Clear();
            foreach (var e in entries) if (e != null && !items.Contains(e)) items.Add(e);
            Sync();
        }

        public void Remove(ConceptEntry e)
        {
            if (!items.Remove(e)) return;
            Sync();
        }

        public void Clear()
        {
            if (items.Count == 0 && selection.Selected == null) return;
            items.Clear();
            Sync();
        }

        /// <summary>Replace one entry (e.g. bilateral -> left side) keeping the others.</summary>
        public void Replace(ConceptEntry oldEntry, ConceptEntry newEntry)
        {
            int i = items.IndexOf(oldEntry);
            if (i < 0 || newEntry == null) return;
            items[i] = newEntry;
            Sync();
        }

        private static bool SameFootprint(ConceptEntry a, ConceptEntry b)
        {
            if (a.Parts.Count != b.Parts.Count) return false;
            for (int i = 0; i < a.Parts.Count; i++)
            {
                if (a.Parts[i].StructureId != b.Parts[i].StructureId) return false;
                if (a.Parts[i].AtomicIds.Length != b.Parts[i].AtomicIds.Length) return false;
                for (int k = 0; k < a.Parts[i].AtomicIds.Length; k++) if (a.Parts[i].AtomicIds[k] != b.Parts[i].AtomicIds[k]) return false;
            }
            return true;
        }

        private void Sync()
        {
            syncing = true;
            try { selection.Select(Primary); }
            finally { syncing = false; }
            ApplyHighlights();
            Changed?.Invoke();
        }

        public void ApplyHighlights()
        {
            foreach (var b in selection.Bindings) b.SetHighlight(items, selection.Hovered);
        }

        public HashSet<string> Structures()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var e in items) foreach (var s in selection.StructuresOf(e)) set.Add(s);
            return set;
        }

        public bool TryGetBounds(out Bounds bounds)
        {
            bounds = default; bool any = false;
            foreach (var e in items)
                if (selection.TryGetBounds(e, out var b)) { if (!any) { bounds = b; any = true; } else bounds.Encapsulate(b); }
            return any;
        }

/// <summary>Wires the service at runtime, before the object is first enabled (rooms that load the anatomy model at start).</summary>
        public void Configure(AnatomySelectionService s)
        {
            selection = s;
        }

#if UNITY_EDITOR
        public void EditorSetup(AnatomySelectionService s) => Configure(s);
#endif
    }
}
