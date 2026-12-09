using System.Collections.Generic;
using UnityEngine;

namespace PelVR.UI
{
    /// <summary>
    /// Scene-level registry for UIPanels: open/close/toggle by id, exclusive groups,
    /// blocking (e.g. during assessments) and recentering in front of the user.
    /// One per scene; panels in the scene (active or not) are collected on Awake.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PanelManager : MonoBehaviour
    {
        public static PanelManager Instance { get; private set; }

        readonly Dictionary<string, UIPanel> panels = new Dictionary<string, UIPanel>();

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"PanelManager: more than one in the scene, ignoring {name}.", this);
                return;
            }
            Instance = this;

            foreach (var panel in FindObjectsByType<UIPanel>(FindObjectsInactive.Include))
                Register(panel);
        }

        void OnDestroy()
        {
            foreach (var panel in panels.Values)
                if (panel != null) panel.VisibilityChanged -= OnVisibilityChanged;
            if (Instance == this) Instance = null;
        }

        public void Register(UIPanel panel)
        {
            if (panel == null) return;
            if (panels.TryGetValue(panel.PanelId, out var existing) && existing != panel)
            {
                Debug.LogWarning($"PanelManager: duplicate panel id '{panel.PanelId}'.", panel);
                return;
            }
            panels[panel.PanelId] = panel;
            panel.VisibilityChanged -= OnVisibilityChanged;
            panel.VisibilityChanged += OnVisibilityChanged;
        }

        public bool TryGet(string id, out UIPanel panel) => panels.TryGetValue(id, out panel) && panel != null;

        public void Open(string id) { if (Find(id, out var p)) p.Open(); }
        public void Close(string id) { if (Find(id, out var p)) p.Close(); }
        public void Toggle(string id) { if (Find(id, out var p)) p.Toggle(); }
        public bool IsOpen(string id) => TryGet(id, out var p) && p.IsOpen;

        public void SetBlocked(string id, bool blocked) { if (Find(id, out var p)) p.SetBlocked(blocked); }

        public void CloseAll()
        {
            foreach (var panel in panels.Values)
                if (panel != null) panel.Close();
        }

        /// <summary>Moves every open panel that uses PanelPlacement back in front of the user.</summary>
        public void RecenterOpenPanels()
        {
            foreach (var panel in panels.Values)
            {
                if (panel == null || !panel.IsOpen) continue;
                var placement = panel.GetComponent<PanelPlacement>();
                if (placement != null) placement.Recenter();
            }
        }

        bool Find(string id, out UIPanel panel)
        {
            if (TryGet(id, out panel)) return true;
            Debug.LogWarning($"PanelManager: no panel with id '{id}'.", this);
            return false;
        }

        void OnVisibilityChanged(UIPanel panel, bool open)
        {
            if (!open || string.IsNullOrEmpty(panel.ExclusiveGroup)) return;
            foreach (var other in panels.Values)
            {
                if (other != null && other != panel && other.IsOpen && other.ExclusiveGroup == panel.ExclusiveGroup)
                    other.Close();
            }
        }
    }
}
