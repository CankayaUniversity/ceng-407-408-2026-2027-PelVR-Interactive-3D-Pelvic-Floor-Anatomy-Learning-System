using System;
using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>
    /// Holds the whole model with the grip: one hand moves and turns it, two hands also scale it (apart = larger, together =
    /// smaller). It stays where it is let go. Works on the presentation only, and knows nothing about panels or the atlas, so
    /// other stations can use it too.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SharedAnatomyModel), typeof(AnatomyModelPresenter))]
    public class AnatomyModelGrabber : MonoBehaviour
    {
        class Hold
        {
            public IAnatomyHand Hand;
            public Vector3 Point;        // where the model is held; the hand itself when near
            public float Gain;           // point movement per hand movement
            public Pose Start;
            public Vector3 Moved => Point + (Hand.Pose.position - Start.position) * Gain;
        }

        readonly List<Hold> holds = new List<Hold>();
        readonly HashSet<IAnatomyHand> gripping = new HashSet<IAnatomyHand>();
        readonly HashSet<Collider> modelColliders = new HashSet<Collider>();
        readonly Collider[] near = new Collider[64];
        SharedAnatomyModel model;
        AnatomyModelPresenter presenter;
        AnatomyModelPresenter.Placement start, goal;

        /// <summary>Raised when the first hand takes hold and when the last one lets go.</summary>
        public event Action<bool> HoldingChanged;

        public IAnatomyHandSource Source { get; set; }
        public bool IsHolding => holds.Count > 0;
        public int HandCount => holds.Count;

        void Awake()
        {
            model = GetComponent<SharedAnatomyModel>();
            presenter = GetComponent<AnatomyModelPresenter>();
        }

        void OnEnable()
        {
            modelColliders.Clear();
            if (model.Selection == null) return;
            foreach (var b in model.Selection.Bindings)
                if (b != null && b.Collider != null) modelColliders.Add(b.Collider);
        }

        void OnDisable()
        {
            bool was = IsHolding;
            holds.Clear();
            gripping.Clear();
            if (was) HoldingChanged?.Invoke(false);
        }

        void Update()
        {
            if (Source == null || !presenter.IsPresenting) return;
            int before = holds.Count;
            bool changed = holds.RemoveAll(h => !h.Hand.IsActive || !h.Hand.GripHeld) > 0;
            foreach (var hand in Source.Hands)
            {
                bool grip = hand.IsActive && hand.GripHeld;
                if (!grip) gripping.Remove(hand);
                else if (gripping.Add(hand) && holds.Count < 2 && TryHold(hand, out var hold)) // only a fresh press takes hold
                {
                    holds.Add(hold);
                    hand.SendHaptics(presenter.Settings.hapticStrength, presenter.Settings.hapticSeconds);
                    changed = true;
                }
            }
            if (changed) Rebase();
            if (before == 0 != (holds.Count == 0)) HoldingChanged?.Invoke(holds.Count > 0);
            if (holds.Count == 0) return;

            goal = holds.Count == 1 ? OneHand(holds[0]) : TwoHands(holds[0], holds[1]);
            float sharpness = presenter.Settings.followSharpness;
            float k = sharpness <= 0f ? 1f : 1f - Mathf.Exp(-sharpness * Time.unscaledDeltaTime);
            var now = presenter.Current;
            presenter.Place(new AnatomyModelPresenter.Placement
            {
                Center = Vector3.Lerp(now.Center, goal.Center, k),
                Rotation = Quaternion.Slerp(now.Rotation, goal.Rotation, k),
                Size = Mathf.Lerp(now.Size, goal.Size, k),
            });
        }

        // Everything is measured from the moment a hand joined or left, so neither makes the model jump.
        void Rebase()
        {
            start = goal = presenter.Current;
            foreach (var hold in holds)
            {
                hold.Point = hold.Moved;
                hold.Start = hold.Hand.Pose;
            }
        }

        AnatomyModelPresenter.Placement OneHand(Hold hold)
        {
            var turn = hold.Hand.Pose.rotation * Quaternion.Inverse(hold.Start.rotation);
            return new AnatomyModelPresenter.Placement
            {
                Center = hold.Moved + turn * (start.Center - hold.Point),
                Rotation = turn * start.Rotation,
                Size = start.Size,
            };
        }

        AnatomyModelPresenter.Placement TwoHands(Hold a, Hold b)
        {
            var settings = presenter.Settings;
            Vector3 before = b.Start.position - a.Start.position, now = b.Hand.Pose.position - a.Hand.Pose.position;
            float ratio = Mathf.Max(settings.minHandDistance, now.magnitude) / Mathf.Max(settings.minHandDistance, before.magnitude);
            float size = presenter.ClampSize(start.Size * ratio);
            var turn = settings.twoHandRotation && before.sqrMagnitude > 1e-6f && now.sqrMagnitude > 1e-6f
                ? Quaternion.FromToRotation(before, now) : Quaternion.identity;
            Vector3 middle = (a.Point + b.Point) * 0.5f;
            return new AnatomyModelPresenter.Placement
            {
                Center = (a.Moved + b.Moved) * 0.5f + turn * (start.Center - middle) * (size / start.Size),
                Rotation = turn * start.Rotation,
                Size = size,
            };
        }

        bool TryHold(IAnatomyHand hand, out Hold hold)
        {
            var settings = presenter.Settings;
            var pose = hand.Pose;
            hold = new Hold { Hand = hand, Start = pose, Point = pose.position, Gain = 1f };
            int count = Physics.OverlapSphereNonAlloc(pose.position, settings.nearReach, near, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (modelColliders.Contains(near[i])) return true;
            if (!settings.farGrab) return false;
            if (!Physics.Raycast(hand.Aim, out var hit, settings.farDistance, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (!modelColliders.Contains(hit.collider) || hand.IsBlockedByUI(hit.distance)) return false;
            hold.Point = hit.point;
            hold.Gain = settings.farMovement;
            return true;
        }
    }
}
