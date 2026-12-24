using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    public class AssistantOrb : MonoBehaviour
    {
        [SerializeField] RectTransform visual;
        [SerializeField] Graphic ring;
        [SerializeField] GameObject caption;
        [SerializeField] string assistantPanelId = AssistantPanelController.PanelId;
        [SerializeField] float bobHeight = 8f;
        [SerializeField] float bobSpeed = 1.6f;
        [SerializeField] float pulseSpeed = 1.1f;
        [SerializeField] float pulseScale = 0.28f;

        Vector2 visualBase;
        float ringAlpha;

        public void Configure(RectTransform newVisual, Graphic newRing, GameObject newCaption)
        {
            visual = newVisual;
            ring = newRing;
            caption = newCaption;
        }

        void Awake()
        {
            if (visual != null) visualBase = visual.anchoredPosition;
            if (ring != null) ringAlpha = ring.color.a;
        }

        void Update()
        {
            float t = Time.unscaledTime;
            if (visual != null)
                visual.anchoredPosition = visualBase + Vector2.up * (Mathf.Sin(t * bobSpeed) * bobHeight);

            bool open = PanelManager.Instance != null && PanelManager.Instance.IsOpen(assistantPanelId);
            if (caption != null && caption.activeSelf == open) caption.SetActive(!open);

            if (ring == null) return;
            float k = Mathf.Repeat(t * pulseSpeed, 1f);
            ring.rectTransform.localScale = Vector3.one * (1f + k * pulseScale);
            var c = ring.color;
            c.a = open ? 0f : ringAlpha * (1f - k);
            ring.color = c;
        }
    }
}
