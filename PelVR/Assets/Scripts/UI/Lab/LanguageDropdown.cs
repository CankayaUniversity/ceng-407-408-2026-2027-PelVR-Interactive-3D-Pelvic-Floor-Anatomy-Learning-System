using System;
using TMPro;
using UnityEngine;

namespace PelVR.UI
{
    /// <summary>Dropdown that switches the content language (Turkish, English, Portuguese). The choice is saved.</summary>
    [RequireComponent(typeof(TMP_Dropdown))]
    public class LanguageDropdown : MonoBehaviour
    {
        static readonly Lang[] languages = { Lang.TR, Lang.EN, Lang.PT };
        static readonly string[] names = { "Türkçe", "English", "Português" };

        TMP_Dropdown dropdown;

        void Awake()
        {
            dropdown = GetComponent<TMP_Dropdown>();
            dropdown.ClearOptions();
            dropdown.AddOptions(new System.Collections.Generic.List<string>(names));
            dropdown.onValueChanged.AddListener(OnValueChanged);
        }

        void OnEnable()
        {
            PelVREvents.OnLanguageChanged += OnLanguageChanged;
            OnLanguageChanged(PelVREvents.CurrentLang);
        }

        void OnDisable() => PelVREvents.OnLanguageChanged -= OnLanguageChanged;

        void OnLanguageChanged(Lang lang)
        {
            int index = Array.IndexOf(languages, lang);
            if (index >= 0) dropdown.SetValueWithoutNotify(index);
        }

        void OnValueChanged(int index)
        {
            if (index >= 0 && index < languages.Length) PelVREvents.SetLanguage(languages[index]);
        }
    }
}
