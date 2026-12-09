using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>Animates a pill-shaped on/off switch (track colour + sliding knob) for a Toggle.</summary>
    [RequireComponent(typeof(Toggle))]
    public class ToggleSwitchVisual : MonoBehaviour
    {
        [SerializeField] Image track;
        [SerializeField] RectTransform knob;
        [SerializeField] float knobTravel = 24f;
        [SerializeField] float duration = 0.12f;

        Toggle toggle;
        Coroutine routine;

        public void Configure(Image newTrack, RectTransform newKnob, float travel)
        {
            track = newTrack;
            knob = newKnob;
            knobTravel = travel;
        }

        void Awake()
        {
            toggle = GetComponent<Toggle>();
            toggle.onValueChanged.AddListener(OnValueChanged);
        }

        void OnEnable() => Snap(GetComponent<Toggle>().isOn);

        void OnValueChanged(bool isOn)
        {
            if (!isActiveAndEnabled) { Snap(isOn); return; }
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(AnimateTo(isOn));
        }

        void Snap(bool isOn)
        {
            if (knob != null) knob.anchoredPosition = new Vector2(isOn ? knobTravel : -knobTravel, 0f);
            if (track != null) track.color = TrackColor(isOn);
        }

        IEnumerator AnimateTo(bool isOn)
        {
            Vector2 fromPos = knob != null ? knob.anchoredPosition : Vector2.zero;
            Vector2 toPos = new Vector2(isOn ? knobTravel : -knobTravel, 0f);
            Color fromColor = track != null ? track.color : Color.white;
            Color toColor = TrackColor(isOn);

            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                if (knob != null) knob.anchoredPosition = Vector2.Lerp(fromPos, toPos, k);
                if (track != null) track.color = Color.Lerp(fromColor, toColor, k);
                yield return null;
            }
            Snap(isOn);
            routine = null;
        }

        static Color TrackColor(bool isOn)
        {
            var theme = UITheme.Current;
            if (theme == null) return isOn ? Color.cyan : Color.gray;
            return isOn ? theme.Get(ThemeColor.Accent) : theme.Get(ThemeColor.Disabled);
        }
    }
}
