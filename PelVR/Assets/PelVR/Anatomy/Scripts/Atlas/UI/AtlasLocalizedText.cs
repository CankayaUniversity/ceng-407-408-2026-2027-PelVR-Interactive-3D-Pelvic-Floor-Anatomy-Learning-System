using TMPro;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>Keeps a fixed text (the book's prompt) in the app's language.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public class AtlasLocalizedText : MonoBehaviour
    {
        [SerializeField] string key;

        public void Configure(string textKey)
        {
            key = textKey;
            GetComponent<TMP_Text>().text = AtlasStrings.Get(key, Lang.EN);
        }

        void OnEnable()
        {
            PelVREvents.OnLanguageChanged += Apply;
            Apply(PelVREvents.CurrentLang);
        }

        void OnDisable() => PelVREvents.OnLanguageChanged -= Apply;
        void Apply(Lang language) => GetComponent<TMP_Text>().text = AtlasStrings.Get(key, language);
    }
}
