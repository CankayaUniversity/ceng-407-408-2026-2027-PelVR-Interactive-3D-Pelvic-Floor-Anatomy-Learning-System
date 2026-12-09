using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>Opens, closes or toggles a panel when the attached Button is clicked.</summary>
    [RequireComponent(typeof(Button))]
    public class PanelButton : MonoBehaviour
    {
        public enum PanelAction { Open, Close, Toggle }

        [SerializeField] PanelAction action = PanelAction.Toggle;
        [Tooltip("Direct reference (preferred inside a prefab, e.g. a close button).")]
        [SerializeField] UIPanel target;
        [Tooltip("Used through PanelManager when no direct target is set.")]
        [SerializeField] string panelId;

        public void Configure(PanelAction newAction, UIPanel newTarget, string newPanelId = null)
        {
            action = newAction;
            target = newTarget;
            panelId = newPanelId;
        }

        void Awake() => GetComponent<Button>().onClick.AddListener(Execute);

        public void Execute()
        {
            if (target != null)
            {
                Apply(target);
                return;
            }

            var manager = PanelManager.Instance;
            if (manager == null || string.IsNullOrEmpty(panelId))
            {
                Debug.LogWarning($"PanelButton on {name}: no target panel or PanelManager.", this);
                return;
            }

            switch (action)
            {
                case PanelAction.Open: manager.Open(panelId); break;
                case PanelAction.Close: manager.Close(panelId); break;
                default: manager.Toggle(panelId); break;
            }
        }

        void Apply(UIPanel panel)
        {
            switch (action)
            {
                case PanelAction.Open: panel.Open(); break;
                case PanelAction.Close: panel.Close(); break;
                default: panel.Toggle(); break;
            }
        }
    }
}
