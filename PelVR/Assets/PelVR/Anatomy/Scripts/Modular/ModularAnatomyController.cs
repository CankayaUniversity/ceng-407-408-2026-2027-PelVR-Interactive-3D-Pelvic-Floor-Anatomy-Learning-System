using System;
using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using PelVR.UI;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;

namespace PelVR.Anatomy.Modular
{
    /// <summary>
    /// Takes the anatomy model apart and puts it together again.
    /// Assembled (default): nothing can be grabbed and the model behaves as it always did (trigger selects, both grips zoom).
    /// Separated: the grip picks up the bone, muscle or ligament the hand touches or points at; the trigger still selects
    /// regions. Two-handed zoom is off meanwhile because it uses the same grip buttons.
    /// Activities and measurements need the anatomical alignment, so they put the model together first.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-110)] // just before the XR interaction manager (-105) looks for something to grab
    public class ModularAnatomyController : MonoBehaviour
    {
        [Tooltip("Found under this object when empty (the rooms swap the model at start).")]
        [SerializeField] AnatomySelectionService selection;
        [Tooltip("Model layers that stay in place when the model is taken apart, e.g. Ligaments.")]
        [SerializeField] List<string> fixedLayers = new List<string>();
        [Tooltip("A part let go this close to its place fits back in, in metres and degrees.")]
        [SerializeField] float fitDistance = 0.02f;
        [SerializeField] float fitAngle = 12f;

        struct HandSettings
        {
            public NearFarInteractor.NearCasterSortingStrategy sorting;
            public CurveInteractionCaster.HitDetectionType farHits;
            public float nearRadius;
        }

        const float MaxReach = 0.1f;

        readonly List<AnatomyPart> parts = new List<AnatomyPart>();
        readonly Dictionary<Collider, AnatomyPart> byCollider = new Dictionary<Collider, AnatomyPart>();
        readonly Dictionary<NearFarInteractor, HandSettings> hands = new Dictionary<NearFarInteractor, HandSettings>();
        readonly HashSet<AnatomyPart> released = new HashSet<AnatomyPart>();
        readonly Collider[] reached = new Collider[96];
        CharacterController[] bodies = Array.Empty<CharacterController>();
        TwoHandZoom zoom;
        float nextHandScan;
        bool blocked;
        Vector3 nearestPosition;
        int nearestFrame = -1;
        AnatomyPart nearest;

        /// <summary>Raised when the model is taken apart or put together, and when a part is picked up, let go or put back.</summary>
        public event Action Changed;

        public IReadOnlyList<AnatomyPart> Parts => parts;
        public bool Separated { get; private set; }

        /// <summary>The part picked up last, until it is back in place.</summary>
        public AnatomyPart LastPart { get; private set; }

        /// <summary>True when every part is exactly in its anatomical place.</summary>
        public bool IsAligned
        {
            get
            {
                foreach (var part in parts)
                    if (!part.IsHome) return false;
                return true;
            }
        }

        /// <summary>False while an activity or a measurement needs the assembled model.</summary>
        public bool CanSeparate => parts.Count > 0 && !blocked && !ActivityRunning;

        static bool ActivityRunning =>
            ActivityMode.Active || (AnatomyPlacement.Instance != null && AnatomyPlacement.Instance.Active);

        void Start() => Initialize();

        void OnDisable()
        {
            if (Separated) SetSeparated(false);
        }

        /// <summary>Records every part's place. Runs after the room's adapter has swapped and grouped the model.</summary>
        public void Initialize()
        {
            if (parts.Count > 0) return;
            if (selection == null) selection = GetComponentInChildren<AnatomySelectionService>();
            if (selection == null)
            {
                Debug.LogError("ModularAnatomyController: no AnatomySelectionService under the model.", this);
                enabled = false;
                return;
            }
            selection.Initialize();
            zoom = GetComponentInChildren<TwoHandZoom>(true);
            foreach (var binding in selection.Bindings)
            {
                if (binding == null || binding.Collider == null) continue;
                var part = binding.TryGetComponent<AnatomyPart>(out var existing) ? existing : binding.gameObject.AddComponent<AnatomyPart>();
                var mesh = selection.Database.GetMesh(binding.StructureId);
                part.Setup(binding, mesh != null ? mesh.layer : string.Empty);
                parts.Add(part);
                byCollider[binding.Collider] = part;
            }
            Changed?.Invoke();
        }

        public AnatomyPart GetPart(string structureId) => parts.Find(p => p.Id == structureId);

        public void Toggle() => SetSeparated(!Separated);

        /// <summary>Takes the model apart, or puts every part back and locks it.</summary>
        /// <returns>False when the model has to stay together now.</returns>
        public bool SetSeparated(bool on)
        {
            if (on == Separated) return true;
            if (on && !CanSeparate) return false;
            Separated = on;
            if (zoom != null) zoom.enabled = !on;
            if (on)
            {
                bodies = FindObjectsByType<CharacterController>();
                foreach (var part in parts)
                {
                    if (fixedLayers.Contains(part.Layer) || part.Grab != null) continue;
                    part.EnsureGrab();
                    part.Grab.getDistanceOverride = DistanceToHand;
                    part.Grab.selectEntered.AddListener(OnPickedUp);
                    part.Grab.selectExited.AddListener(OnLetGo);
                }
                UseHands();
            }
            else
            {
                foreach (var part in parts) part.ReturnHome();
                ReleaseHands();
                released.Clear();
                LastPart = null;
            }
            RefreshGrabs();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Keeps the model together while something depends on the anatomical alignment.</summary>
        public void SetBlocked(bool on)
        {
            if (blocked == on) return;
            blocked = on;
            if (on && Separated) SetSeparated(false);
            else Changed?.Invoke();
        }

        public void ResetPart(AnatomyPart part)
        {
            if (part == null) return;
            part.ReturnHome();
            released.Remove(part);
            if (LastPart == part) LastPart = null;
            Changed?.Invoke();
        }

        [ContextMenu("Reset last part")]
        public void ResetLastPart() => ResetPart(LastPart);

        [ContextMenu("Reset all parts")]
        public void ResetAll()
        {
            foreach (var part in parts) part.ReturnHome();
            released.Clear();
            LastPart = null;
            Changed?.Invoke();
        }

        [ContextMenu("Take apart / put together")]
        void ToggleFromMenu() => Toggle();

        void Update()
        {
            if (!Separated) return;
            if (ActivityRunning)
            {
                SetSeparated(false);
                return;
            }
            if (Time.unscaledTime >= nextHandScan) UseHands();
            RefreshGrabs();
            NarrowNearCasts();

            if (released.Count == 0) return;
            foreach (var part in released)
            {
                if (part.IsHeld || !part.IsNearHome(fitDistance, fitAngle)) continue; // held: passed to the other hand
                part.ReturnHome();
                if (LastPart == part) LastPart = null;
            }
            released.Clear();
            Changed?.Invoke();
        }

        // Only what is shown can be held; hiding a layer lets go of its parts.
        void RefreshGrabs()
        {
            foreach (var part in parts)
            {
                if (part.Grab == null) continue;
                bool on = Separated && part.IsShown;
                if (part.Grab.enabled == on) continue;
                part.Grab.enabled = on;
                if (on) IgnoreBodies(part);
            }
        }

        // A bone held close to the body must not push the player around.
        void IgnoreBodies(AnatomyPart part)
        {
            foreach (var body in bodies)
                if (body != null) Physics.IgnoreCollision(body, part.Binding.Collider);
        }

        void OnPickedUp(SelectEnterEventArgs args)
        {
            LastPart = args.interactableObject.transform.GetComponent<AnatomyPart>();
            IgnoreBodies(LastPart);
            Changed?.Invoke();
        }

        void OnLetGo(SelectExitEventArgs args)
        {
            if (Separated) released.Add(args.interactableObject.transform.GetComponent<AnatomyPart>());
        }

        // Near grabs normally go to the part whose origin is closest, but all soft-tissue meshes share one origin.
        // While the model is apart the hands ask the parts instead (see DistanceToHand). Far grabs use a plain ray instead
        // of the forgiving cone, so the grip takes the part that is highlighted and not its neighbour.
        void UseHands()
        {
            nextHandScan = Time.unscaledTime + 2f;
            foreach (var hand in FindObjectsByType<NearFarInteractor>())
            {
                if (hands.ContainsKey(hand)) continue;
                var settings = new HandSettings { sorting = hand.nearCasterSortingStrategy };
                hand.nearCasterSortingStrategy = NearFarInteractor.NearCasterSortingStrategy.InteractableBased;
                if (hand.farInteractionCaster is CurveInteractionCaster far)
                {
                    settings.farHits = far.hitDetectionType;
                    far.hitDetectionType = CurveInteractionCaster.HitDetectionType.Raycast;
                }
                if (hand.nearInteractionCaster is SphereInteractionCaster near) settings.nearRadius = near.castRadius;
                hands[hand] = settings;
            }
        }

        void ReleaseHands()
        {
            foreach (var pair in hands)
            {
                if (pair.Key == null) continue;
                pair.Key.nearCasterSortingStrategy = pair.Value.sorting;
                if (pair.Key.farInteractionCaster is CurveInteractionCaster far) far.hitDetectionType = pair.Value.farHits;
                if (pair.Key.nearInteractionCaster is SphereInteractionCaster near) near.castRadius = pair.Value.nearRadius;
            }
            hands.Clear();
        }

        // The near caster keeps a limited number of colliders, and around the pelvis more than that lie within its reach, so
        // the touched part could be left out. Its sphere is cut down to the nearest surface.
        void NarrowNearCasts()
        {
            foreach (var pair in hands)
            {
                var hand = pair.Key;
                if (hand == null || !hand.isActiveAndEnabled || hand.hasSelection) continue;
                if (!(hand.nearInteractionCaster is SphereInteractionCaster near)) continue;
                near.castRadius = NearestPart(near.effectiveCastOrigin.position, pair.Value.nearRadius, out float distance) != null
                    ? Mathf.Min(distance + 0.001f, pair.Value.nearRadius)
                    : pair.Value.nearRadius;
            }
        }

        DistanceInfo DistanceToHand(IXRInteractable interactable, Vector3 position)
        {
            if (nearestFrame != Time.frameCount || nearestPosition != position)
            {
                nearestFrame = Time.frameCount;
                nearestPosition = position;
                nearest = NearestPart(position, MaxReach, out _);
            }
            var part = interactable.transform.GetComponent<AnatomyPart>();
            var col = part.Binding.Collider;
            var point = col.bounds.ClosestPoint(position);
            float distance = part == nearest ? 0f : 1f + (point - position).sqrMagnitude;
            return new DistanceInfo { collider = col, point = point, distanceSqr = distance };
        }

        /// <summary>
        /// The part whose surface is closest to a point, and roughly how far it is. Non-convex colliders have no ClosestPoint,
        /// so a sphere is halved until one part is left in it (attached muscles lie right on the bone).
        /// </summary>
        AnatomyPart NearestPart(Vector3 position, float reach, out float distance)
        {
            distance = reach;
            int count = PartsWithin(position, reach, out var found);
            float clear = 0f;
            for (int i = 0; i < 12 && count > 1; i++)
            {
                float middle = (clear + distance) * 0.5f;
                int inside = PartsWithin(position, middle, out var closer);
                if (inside == 0) clear = middle;
                else
                {
                    distance = middle;
                    count = inside;
                    found = closer;
                }
            }
            return found;
        }

        int PartsWithin(Vector3 position, float radius, out AnatomyPart any)
        {
            any = null;
            int parts = 0;
            int count = Physics.OverlapSphereNonAlloc(position, radius, reached, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!byCollider.TryGetValue(reached[i], out var part) || part.Grab == null || !part.Grab.enabled) continue;
                any = part;
                parts++;
            }
            return parts;
        }

        public void Configure(AnatomySelectionService service) => selection = service;
    }
}
