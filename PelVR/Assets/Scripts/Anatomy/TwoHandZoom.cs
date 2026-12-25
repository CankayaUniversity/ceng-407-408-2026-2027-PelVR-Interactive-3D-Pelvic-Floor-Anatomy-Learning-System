using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace PelVR.Anatomy
{
    /// <summary>
    /// Zoom by holding the model with both hands: point at it (or reach into it), hold both grip buttons, then pull
    /// towards yourself to enlarge it or push away to shrink it. Works next to the zoom buttons and shares their limits.
    /// </summary>
    [RequireComponent(typeof(AnatomyModelViewer))]
    public class TwoHandZoom : MonoBehaviour
    {
        [Tooltip("How far both hands move towards the user to double the model's size, in metres.")]
        [SerializeField] float pullToDouble = 0.25f;
        [Tooltip("A hand this close to the model holds it without having to point at it, in metres.")]
        [SerializeField] float reach = 0.1f;
        [SerializeField] float maxRayDistance = 10f;

        class Hand
        {
            public NearFarInteractor interactor;
            public bool gripping, holding;
        }

        readonly Hand left = new Hand(), right = new Hand();
        AnatomyModelViewer viewer;
        Collider[] parts;
        float nextScan;
        bool zooming;
        float startZoom, startReach;
        Vector3 towardsModel;

        /// <summary>True while both hands hold the model.</summary>
        public bool IsZooming => zooming;

        void Awake()
        {
            viewer = GetComponent<AnatomyModelViewer>();
            parts = GetComponentsInChildren<Collider>(true);
        }

        void OnDisable()
        {
            zooming = left.holding = right.holding = left.gripping = right.gripping = false;
        }

        void Update()
        {
            FindHands();
            UpdateHand(left);
            UpdateHand(right);

            var cam = Camera.main;
            if (cam == null || !left.holding || !right.holding)
            {
                zooming = false;
                return;
            }

            // Measured from the head, so moving with the thumbstick (which carries head and hands together) doesn't zoom.
            Vector3 hands = (left.interactor.transform.position + right.interactor.transform.position) * 0.5f - cam.transform.position;
            if (!zooming)
            {
                towardsModel = Vector3.ProjectOnPlane(transform.position - cam.transform.position, Vector3.up);
                if (towardsModel.sqrMagnitude < 1e-4f) towardsModel = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                towardsModel.Normalize();
                startReach = Vector3.Dot(hands, towardsModel);
                startZoom = viewer.Zoom;
                zooming = true;
                left.interactor.SendHapticImpulse(0.3f, 0.08f);
                right.interactor.SendHapticImpulse(0.3f, 0.08f);
                return;
            }
            float pulled = startReach - Vector3.Dot(hands, towardsModel);
            viewer.SetZoom(startZoom * Mathf.Pow(2f, pulled / Mathf.Max(0.05f, pullToDouble)));
        }

        void FindHands()
        {
            if (left.interactor != null && right.interactor != null || Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 1f;
            foreach (var interactor in FindObjectsByType<NearFarInteractor>())
            {
                if (interactor.handedness == InteractorHandedness.Left) left.interactor = interactor;
                else if (interactor.handedness == InteractorHandedness.Right) right.interactor = interactor;
            }
        }

        // A hand takes hold when its grip is pressed on the model and keeps hold until the grip is released.
        void UpdateHand(Hand hand)
        {
            bool grip = hand.interactor != null && hand.interactor.isActiveAndEnabled && hand.interactor.selectInput.ReadIsPerformed();
            if (!grip) hand.holding = false;
            else if (!hand.gripping) hand.holding = IsOnModel(hand.interactor);
            hand.gripping = grip;
        }

        bool IsOnModel(NearFarInteractor interactor)
        {
            Vector3 position = interactor.transform.position;
            foreach (var part in parts)
                if (part != null && part.enabled && part.gameObject.activeInHierarchy && part.bounds.SqrDistance(position) <= reach * reach)
                    return true;

            var caster = interactor.farInteractionCaster;
            var origin = caster != null && caster.effectiveCastOrigin != null ? caster.effectiveCastOrigin : interactor.transform;
            if (!Physics.Raycast(origin.position, origin.forward, out var hit, maxRayDistance, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (!hit.collider.transform.IsChildOf(transform)) return false;
            // A UI panel in front of the model takes the ray.
            return !(interactor.TryGetCurrentUIRaycastResult(out var ui) && ui.isValid && ui.distance < hit.distance);
        }
    }
}
