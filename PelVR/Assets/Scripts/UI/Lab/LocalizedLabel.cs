using TMPro;
using UnityEngine;

namespace PelVR.UI
{
    /// <summary>Shows a LabStrings entry in the current language and follows language changes.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public class LocalizedLabel : MonoBehaviour
    {
        [SerializeField] string key;
        [Tooltip("Optional text around the translation, e.g. \"{0}:\"")]
        [SerializeField] string format = "{0}";

        TMP_Text label;

        public void Configure(string textKey, string textFormat = "{0}")
        {
            key = textKey;
            format = string.IsNullOrEmpty(textFormat) ? "{0}" : textFormat;
            Refresh();
        }

        void OnEnable()
        {
            PelVREvents.OnLanguageChanged += OnLanguageChanged;
            Refresh();
        }

        void OnDisable() => PelVREvents.OnLanguageChanged -= OnLanguageChanged;

        void OnLanguageChanged(Lang _) => Refresh();

        public void Refresh()
        {
            if (label == null) label = GetComponent<TMP_Text>();
            if (label == null || string.IsNullOrEmpty(key)) return;
            label.text = string.Format(format, LabStrings.Get(key));
        }
    }
}
