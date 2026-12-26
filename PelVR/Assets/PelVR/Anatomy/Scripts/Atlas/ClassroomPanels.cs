using System.Collections.Generic;
using PelVR.UI;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>The room's own panels: closed while the atlas is open, and back as they were afterwards.</summary>
    [DisallowMultipleComponent]
    public class ClassroomPanels : MonoBehaviour
    {
        [SerializeField] List<UIPanel> panels = new List<UIPanel>();
        [Tooltip("Other classroom UI without a UIPanel, e.g. room signs or the navigation bar.")]
        [SerializeField] List<GameObject> objects = new List<GameObject>();

        readonly List<UIPanel> closed = new List<UIPanel>();
        readonly List<GameObject> hidden = new List<GameObject>();

        public void Configure(IEnumerable<UIPanel> roomPanels, IEnumerable<GameObject> others)
        {
            panels = new List<UIPanel>(roomPanels);
            objects = new List<GameObject>(others);
        }

        public void Close()
        {
            foreach (var panel in panels)
                if (panel != null && panel.IsOpen && !closed.Contains(panel))
                {
                    closed.Add(panel);
                    panel.Close();
                }
            foreach (var other in objects)
                if (other != null && other.activeSelf && !hidden.Contains(other))
                {
                    hidden.Add(other);
                    other.SetActive(false);
                }
        }

        public void Reopen()
        {
            foreach (var panel in closed) if (panel != null) panel.Open();
            foreach (var other in hidden) if (other != null) other.SetActive(true);
            closed.Clear();
            hidden.Clear();
        }
    }
}
