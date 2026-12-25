using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>Shows a Slider's value in a text label, e.g. "75 %" or "1.2 m/s".</summary>
    public class SliderValueLabel : MonoBehaviour
    {
        [SerializeField] Slider slider;
        [SerializeField] TMP_Text label;
        [Tooltip("Value is multiplied by this before formatting (100 for percentages).")]
        [SerializeField] float multiplier = 100f;
        [Tooltip("string.Format pattern, {0} is the scaled value.")]
        [SerializeField] string format = "{0:0} %";

        public void Configure(Slider newSlider, TMP_Text newLabel, float newMultiplier, string newFormat)
        {
            slider = newSlider;
            label = newLabel;
            multiplier = newMultiplier;
            format = newFormat;
        }

        void OnEnable()
        {
            if (slider == null || label == null) return;
            slider.onValueChanged.AddListener(Refresh);
            Refresh(slider.value);
        }

        void OnDisable()
        {
            if (slider != null) slider.onValueChanged.RemoveListener(Refresh);
        }

        public void Refresh()
        {
            if (slider != null) Refresh(slider.value);
        }

        void Refresh(float value)
        {
            if (label != null) label.text = string.Format(format, value * multiplier);
        }
    }
}
