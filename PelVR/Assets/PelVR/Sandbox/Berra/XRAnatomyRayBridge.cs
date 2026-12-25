using PelVR.Anatomy.Explorer;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace PelVR.Sandbox
{
    /// <summary>
    /// Sandbox test: drives Burcu's AnatomySelectionService with the XR controller rays.
    /// Pointing at a bone hovers its region; the UI press (trigger) selects it.
    /// Her selection service is input-independent, so this only feeds it physics hits, like her desktop mouse input does.
    /// </summary>
    public class XRAnatomyRayBridge : MonoBehaviour
    {
        [SerializeField] AnatomySelectionService selection;
        [SerializeField, Tooltip("Metres.")] float maxDistance = 10f;
        [SerializeField] LayerMask layers = ~0;

        NearFarInteractor[] interactors = System.Array.Empty<NearFarInteractor>();
        float nextScan;

        public void Configure(AnatomySelectionService service) => selection = service;

        void Update()
        {
            if (selection == null) return;

            // The rig's interactors can be swapped at runtime (e.g. the editor simulator), so look them up now and then.
            if (Time.unscaledTime >= nextScan)
            {
                interactors = FindObjectsByType<NearFarInteractor>();
                nextScan = Time.unscaledTime + 2f;
            }

            bool hovering = false;
            foreach (var interactor in interactors)
            {
                if (interactor == null || !interactor.isActiveAndEnabled) continue;
                var caster = interactor.farInteractionCaster;
                var origin = caster != null && caster.effectiveCastOrigin != null ? caster.effectiveCastOrigin : interactor.transform;

                if (!Physics.Raycast(origin.position, origin.forward, out var hit, maxDistance, layers, QueryTriggerInteraction.Ignore)) continue;
                if (!selection.TryResolveHit(hit, out _)) continue;

                hovering = true;
                selection.HoverAtHit(hit);
                if (interactor.uiPressInput.ReadWasPerformedThisFrame()) selection.SelectAtHit(hit);
            }

            if (!hovering && selection.Hovered != null) selection.ClearHover();
        }
    }
}
