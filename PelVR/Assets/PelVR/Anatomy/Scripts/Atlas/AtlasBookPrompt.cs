using PelVR.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>Pointing at the closed book lights it up and shows the panel with the open button; the trigger on the book opens it too.</summary>
    [DisallowMultipleComponent]
    public class AtlasBookPrompt : MonoBehaviour
    {
        [SerializeField] AtlasSettings settings;
        [SerializeField] AnatomyAtlasController atlas;
        [SerializeField] AtlasBook book;
        [SerializeField] AnatomyHands hands;
        [SerializeField] UIPanel panel;
        [SerializeField] Button openButton;

        float leaveAt;

        public void Configure(AtlasSettings atlasSettings, AnatomyAtlasController controller, AtlasBook atlasBook, AnatomyHands source, UIPanel prompt, Button open)
        {
            settings = atlasSettings; atlas = controller; book = atlasBook; hands = source; panel = prompt; openButton = open;
        }

        /// <summary>Replaces the controllers, e.g. in tests.</summary>
        public IAnatomyHandSource Source { get; set; }

        void Awake() => openButton.onClick.AddListener(atlas.Open);

        void Update()
        {
            bool available = atlas.State == AtlasState.Classroom && !ActivityMode.Active;
            bool waiting = atlas.State == AtlasState.Atlas && atlas.UI.PanelsHidden; // the open book also brings hidden panels back
            bool pointed = false, onPanel = false, pressed = false;
            if (available || waiting)
                foreach (var hand in (Source ?? hands).Hands)
                {
                    if (!hand.IsActive) continue;
                    var ray = hand.Aim;
                    if (panel.IsOpen && OverPanel(ray)) onPanel = true;
                    if (!Physics.Raycast(ray, out var hit, settings.pointDistance, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.collider != book.PointTarget || hand.IsBlockedByUI(hit.distance)) continue;
                    if (!book.Highlighted) hand.SendHaptics(settings.selectHapticStrength, settings.selectHapticSeconds);
                    pointed = true;
                    pressed |= hand.TriggerPressed;
                }

            if (pointed && !book.Highlighted) UIAudio.Play(UISound.Hover);
            book.Highlighted = pointed || onPanel;
            if (pointed || onPanel) leaveAt = Time.unscaledTime + settings.promptSeconds;
            bool show = available && (pointed || onPanel || Time.unscaledTime < leaveAt);
            if (show != panel.IsOpen) panel.SetOpen(show);
            if (!pressed) return;
            if (waiting) atlas.UI.PanelsHidden = false;
            else atlas.Open();
        }

        bool OverPanel(Ray ray)
        {
            var rect = (RectTransform)panel.transform;
            if (!new Plane(rect.forward, rect.position).Raycast(ray, out float distance)) return false;
            return rect.rect.Contains(rect.InverseTransformPoint(ray.GetPoint(distance)));
        }
    }
}
