using System;
using PelVR.UI;
using UnityEngine;

namespace PelVR
{
    /// <summary>
    /// Comfort and accessibility settings, saved locally (PlayerPrefs) and applied on startup.
    /// Currently: text size and interface volume. Locomotion, turning, vignette, seated mode
    /// and dominant hand are added in the comfort-settings phase.
    /// </summary>
    public static class ComfortSettings
    {
        public const float DefaultTextScale = 1f;
        public const float DefaultUIVolume = 0.8f;
        public const float MinTextScale = 0.8f;
        public const float MaxTextScale = 1.4f;

        const string TextScaleKey = "PelVR.Settings.TextScale";
        const string UIVolumeKey = "PelVR.Settings.UIVolume";

        static float textScale = DefaultTextScale;
        static float uiVolume = DefaultUIVolume;

        public static event Action Changed;

        public static float TextScale
        {
            get => textScale;
            set
            {
                textScale = Mathf.Clamp(value, MinTextScale, MaxTextScale);
                PlayerPrefs.SetFloat(TextScaleKey, textScale);
                ApplyAndNotify();
            }
        }

        public static float UIVolume
        {
            get => uiVolume;
            set
            {
                uiVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(UIVolumeKey, uiVolume);
                ApplyAndNotify();
            }
        }

        // Runs after the UITheme/UIAudio static resets (SubsystemRegistration) and before the first scene.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void LoadSaved()
        {
            Changed = null;
            textScale = Mathf.Clamp(PlayerPrefs.GetFloat(TextScaleKey, DefaultTextScale), MinTextScale, MaxTextScale);
            uiVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(UIVolumeKey, DefaultUIVolume));
            Apply();
        }

        public static void RestoreDefaults()
        {
            textScale = DefaultTextScale;
            uiVolume = DefaultUIVolume;
            PlayerPrefs.DeleteKey(TextScaleKey);
            PlayerPrefs.DeleteKey(UIVolumeKey);
            ApplyAndNotify();
        }

        static void ApplyAndNotify()
        {
            PlayerPrefs.Save();
            Apply();
            Changed?.Invoke();
        }

        static void Apply()
        {
            UITheme.SetTextScale(textScale);
            UIAudio.Volume = uiVolume;
        }
    }
}
