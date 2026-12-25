using System.Collections.Generic;
using PelVR.Anatomy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>
    /// Builds one on/off switch per layer found on the model, from an inactive template toggle. Layers with nothing
    /// of their own to hide get no switch.
    /// Swapping in a model with other layers needs no UI changes.
    /// </summary>
    public class LayerToggleList : MonoBehaviour
    {
        [SerializeField] Toggle template;
        [SerializeField] Transform container;

        readonly List<(string layer, Toggle toggle, TMP_Text label)> rows = new List<(string, Toggle, TMP_Text)>();

        public void Configure(Toggle toggleTemplate, Transform rowContainer)
        {
            template = toggleTemplate;
            container = rowContainer;
        }

        void OnEnable() => PelVREvents.OnLanguageChanged += OnLanguageChanged;
        void OnDisable() => PelVREvents.OnLanguageChanged -= OnLanguageChanged;

        void Start()
        {
            var layers = AnatomyLayerController.Instance;
            if (layers == null || template == null) return;
            template.gameObject.SetActive(false);

            foreach (string layer in layers.Layers)
            {
                if (!AnatomyLayerController.CanHide(layer)) continue;
                var toggle = Instantiate(template, container);
                toggle.name = $"Layer_{layer}";
                toggle.gameObject.SetActive(true);
                var label = toggle.transform.Find("Label")?.GetComponent<TMP_Text>();
                toggle.SetIsOnWithoutNotify(layers.IsVisible(layer));
                string captured = layer;
                toggle.onValueChanged.AddListener(on => layers.SetVisible(captured, on));
                rows.Add((layer, toggle, label));
            }
            layers.LayerVisibilityChanged += OnLayerVisibilityChanged;
            OnLanguageChanged(PelVREvents.CurrentLang);
        }

        void OnDestroy()
        {
            if (AnatomyLayerController.Instance != null)
                AnatomyLayerController.Instance.LayerVisibilityChanged -= OnLayerVisibilityChanged;
        }

        void OnLayerVisibilityChanged(string layer, bool visible)
        {
            foreach (var row in rows)
                if (row.layer == layer) row.toggle.SetIsOnWithoutNotify(visible);
        }

        void OnLanguageChanged(Lang lang)
        {
            var db = AnatomyDatabase.Current;
            foreach (var row in rows)
                if (row.label != null)
                    row.label.text = db != null ? db.LayerName(row.layer, lang) : AnatomyDatabase.PrettifyId(row.layer);
        }
    }
}
