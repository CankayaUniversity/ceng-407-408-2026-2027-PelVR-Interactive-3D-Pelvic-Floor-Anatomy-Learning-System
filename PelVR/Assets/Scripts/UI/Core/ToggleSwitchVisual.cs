using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>
    /// Animates an on/off switch (track colour + sliding knob) for a Toggle. Follows the toggle's actual state, so
    /// silent changes (SetIsOnWithoutNotify, e.g. a layer hidden by a guided tour) are shown too.
    /// </summary>
    [RequireComponent(typeof(Toggle))]
    public class ToggleSwitchVisual : MonoBehaviour
    {
        [SerializeField] Image track;
        [SerializeField] RectTransform knob;
        [SerializeField] float knobTravel = 24f;
        [SerializeField] float duration = 0.12f;

        Toggle toggle;
        Coroutine routine;
        bool shown;

        public void Configure(Image newTrack, RectTransform newKnob, float travel)
        {
            track = newTrack;
            knob = newKnob;
            knobTravel = travel;
        }

        void Awake() => toggle = GetComponent<Toggle>();

        void OnEnable()
        {
            routine = null;
            Snap(toggle.isOn);
        }

        void Update()
        {
            if (toggle.isOn == shown) return;
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(AnimateTo(toggle.isOn));
        }

        void Snap(bool isOn)
        {
            shown = isOn;
            if (knob != null) knob.anchoredPosition = new Vector2(isOn ? knobTravel : -knobTravel, 0f);
            if (track != null) track.color = TrackColor(isOn);
        }

        IEnumerator AnimateTo(bool isOn)
        {
            shown = isOn;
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
