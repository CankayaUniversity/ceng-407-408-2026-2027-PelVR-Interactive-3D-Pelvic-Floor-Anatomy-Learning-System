using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>Binds the settings panel controls to <see cref="ComfortSettings"/> (saved automatically).</summary>
    public class SettingsPanelController : MonoBehaviour
    {
        [SerializeField] Slider textSizeSlider;
        [SerializeField] Slider volumeSlider;
        [SerializeField] Button restoreDefaultsButton;

        public void Configure(Slider textSize, Slider volume, Button restoreDefaults)
        {
            textSizeSlider = textSize;
            volumeSlider = volume;
            restoreDefaultsButton = restoreDefaults;
        }

        void Awake()
        {
            textSizeSlider.minValue = ComfortSettings.MinTextScale;
            textSizeSlider.maxValue = ComfortSettings.MaxTextScale;
            volumeSlider.minValue = 0f;
            volumeSlider.maxValue = 1f;

            textSizeSlider.onValueChanged.AddListener(v => ComfortSettings.TextScale = v);
            volumeSlider.onValueChanged.AddListener(v => ComfortSettings.UIVolume = v);
            restoreDefaultsButton.onClick.AddListener(ComfortSettings.RestoreDefaults);
        }

        void OnEnable()
        {
            ComfortSettings.Changed += Refresh;
            Refresh();
        }

        void OnDisable() => ComfortSettings.Changed -= Refresh;

        void Refresh()
        {
            textSizeSlider.SetValueWithoutNotify(ComfortSettings.TextScale);
            volumeSlider.SetValueWithoutNotify(ComfortSettings.UIVolume);
            // SetValueWithoutNotify skips onValueChanged, so nudge the value labels directly.
            foreach (var label in GetComponentsInChildren<SliderValueLabel>(true)) label.Refresh();
        }
    }
}
