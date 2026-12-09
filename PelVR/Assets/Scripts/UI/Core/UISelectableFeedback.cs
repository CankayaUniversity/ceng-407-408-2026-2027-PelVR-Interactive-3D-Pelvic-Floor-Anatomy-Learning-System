using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>
    /// Subtle hover/press scale and click/hover sounds for any Selectable.
    /// Colour states come from ThemedSelectable; this adds motion and audio.
    /// </summary>
    [RequireComponent(typeof(Selectable))]
    public class UISelectableFeedback : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        [SerializeField] bool scaleOnHover = true;
        [SerializeField] bool playHoverSound = true;
        [SerializeField] UISound clickSound = UISound.Click;

        Selectable selectable;
        Vector3 baseScale;
        bool hovered;
        bool pressed;
        Coroutine scaleRoutine;

        void Awake()
        {
            selectable = GetComponent<Selectable>();
            baseScale = transform.localScale;
        }

        void OnDisable()
        {
            hovered = pressed = false;
            scaleRoutine = null;
            transform.localScale = baseScale;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!selectable.IsInteractable()) return;
            hovered = true;
            if (playHoverSound) UIAudio.Play(UISound.Hover);
            UpdateScale();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            pressed = false;
            UpdateScale();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!selectable.IsInteractable()) return;
            pressed = true;
            UpdateScale();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
            UpdateScale();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (selectable.IsInteractable() && clickSound != UISound.None) UIAudio.Play(clickSound);
        }

        void UpdateScale()
        {
            if (!scaleOnHover || !isActiveAndEnabled) return;
            var theme = UITheme.Current;
            float hover = theme != null ? theme.hoverScale : 1.03f;
            float press = theme != null ? theme.pressScale : 0.97f;
            float duration = theme != null ? theme.selectableScaleDuration : 0.08f;

            float factor = pressed ? press : hovered ? hover : 1f;
            if (scaleRoutine != null) StopCoroutine(scaleRoutine);
            scaleRoutine = StartCoroutine(ScaleTo(baseScale * factor, duration));
        }

        IEnumerator ScaleTo(Vector3 target, float duration)
        {
            Vector3 start = transform.localScale;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                transform.localScale = Vector3.Lerp(start, target, t / duration);
                yield return null;
            }
            transform.localScale = target;
            scaleRoutine = null;
        }
    }
}
