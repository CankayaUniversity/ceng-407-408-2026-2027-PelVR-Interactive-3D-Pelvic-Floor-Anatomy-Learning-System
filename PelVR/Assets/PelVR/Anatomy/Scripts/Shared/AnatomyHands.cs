using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace PelVR.Anatomy
{
    /// <summary>One controller, as far as anatomy interactions need it. Kept apart from XRI so the interactions can be tested without a headset.</summary>
    public interface IAnatomyHand
    {
        bool IsActive { get; }
        Pose Pose { get; }
        Ray Aim { get; }
        bool GripHeld { get; }
        bool TriggerPressed { get; }

        /// <summary>A panel in front of something at this distance takes the ray.</summary>
        bool IsBlockedByUI(float distance);
        void SendHaptics(float strength, float seconds);
    }

    public interface IAnatomyHandSource
    {
        IReadOnlyList<IAnatomyHand> Hands { get; }
    }

    /// <summary>Both controllers of the room's XR rig, read from its near-far interactors.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public class AnatomyHands : MonoBehaviour, IAnatomyHandSource
    {
        [Tooltip("Seconds between searches while a controller is missing (they appear when tracking starts).")]
        [SerializeField] float searchInterval = 1f;

        readonly List<IAnatomyHand> hands = new List<IAnatomyHand>();
        float nextSearch;

        public IReadOnlyList<IAnatomyHand> Hands => hands;

        void Update()
        {
            hands.RemoveAll(h => ((XRHandle)h).Interactor == null);
            if (hands.Count >= 2 || Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + searchInterval;
            foreach (var interactor in FindObjectsByType<NearFarInteractor>())
                if (!hands.Exists(h => ((XRHandle)h).Interactor == interactor)) hands.Add(new XRHandle(interactor));
        }

        class XRHandle : IAnatomyHand
        {
            public readonly NearFarInteractor Interactor;
            public XRHandle(NearFarInteractor interactor) => Interactor = interactor;

            public bool IsActive => Interactor != null && Interactor.isActiveAndEnabled;
            public Pose Pose => new Pose(Interactor.transform.position, Interactor.transform.rotation);
            public bool GripHeld => Interactor.selectInput.ReadIsPerformed();
            public bool TriggerPressed => Interactor.uiPressInput.ReadWasPerformedThisFrame();

            public Ray Aim
            {
                get
                {
                    var caster = Interactor.farInteractionCaster;
                    var origin = caster != null && caster.effectiveCastOrigin != null ? caster.effectiveCastOrigin : Interactor.transform;
                    return new Ray(origin.position, origin.forward);
                }
            }

            // The UI system also reports solid objects, the model itself included: those don't count.
            public bool IsBlockedByUI(float distance) =>
                Interactor.TryGetCurrentUIRaycastResult(out var ui) && ui.isValid && !(ui.module is TrackedDevicePhysicsRaycaster) && ui.distance < distance;

            public void SendHaptics(float strength, float seconds) => Interactor.SendHapticImpulse(strength, seconds);
        }
    }
}
