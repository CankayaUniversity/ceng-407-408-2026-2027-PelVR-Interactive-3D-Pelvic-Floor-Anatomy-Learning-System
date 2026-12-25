using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>Shows and hides model layers (bones, joints, pelvic floor...). Layers come from the model itself.</summary>
    public class AnatomyLayerController : MonoBehaviour
    {
        readonly Dictionary<string, bool> visibility = new Dictionary<string, bool>();

        // Ligaments and connective tissue cover the muscles and bones, so they start switched off.
        static readonly HashSet<string> startHidden = new HashSet<string> { "ligaments", "connective_tissue" };

        public static AnatomyLayerController Instance { get; private set; }
        public event Action<string, bool> LayerVisibilityChanged;

        void Awake() => Instance = this;

        void Start() => ShowAll();

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Layers present on the model, in the database's order.</summary>
        public IReadOnlyList<string> Layers
        {
            get
            {
                var db = AnatomyDatabase.Current;
                return AnatomySelection.Structures.Select(s => s.Layer).Where(l => !string.IsNullOrEmpty(l)).Distinct()
                    .OrderBy(l => db != null ? db.LayerOrder(l) : 0).ThenBy(l => l).ToList();
            }
        }

        /// <summary>Whether hiding the layer changes anything on screen (joints painted on the bones have nothing to hide).</summary>
        public static bool CanHide(string layer)
        {
            layer = AnatomyDatabase.NormalizeId(layer);
            return AnatomySelection.Structures.Any(s => s.Layer == layer && s.HasOwnGeometry);
        }

        public bool IsVisible(string layer) =>
            !visibility.TryGetValue(AnatomyDatabase.NormalizeId(layer), out bool shown) || shown;

        public void SetVisible(string layer, bool show)
        {
            layer = AnatomyDatabase.NormalizeId(layer);
            if (IsVisible(layer) == show) return;
            visibility[layer] = show;
            foreach (var s in AnatomySelection.Structures)
                if (s.Layer == layer) s.SetVisible(show);

            var selection = AnatomySelection.Instance;
            if (selection != null)
            {
                if (!string.IsNullOrEmpty(selection.SelectedId) && !AnatomySelection.IsVisible(selection.SelectedId))
                    selection.ClearSelection();
                if (!string.IsNullOrEmpty(selection.HoveredId) && !AnatomySelection.IsVisible(selection.HoveredId))
                    selection.SetHovered(selection.HoveredId, false);
            }
            LayerVisibilityChanged?.Invoke(layer, show);
        }

        /// <summary>Back to the starting view: every layer shown except the covering ones.</summary>
        public void ShowAll()
        {
            foreach (var layer in Layers) SetVisible(layer, !startHidden.Contains(layer));
        }
    }
}
