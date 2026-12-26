using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>
    /// Points at and selects structures with the controllers while the atlas is open. Hidden regions let the ray through, a panel
    /// in front takes it, and short slips off a structure are ignored like in the classroom. Rests while something is held.
    /// </summary>
    [DisallowMultipleComponent]
    public class AtlasPointer : MonoBehaviour
    {
        class Pointing
        {
            public ConceptEntry Held, Next;
            public float NextSince;
        }

        [SerializeField] AtlasSettings settings;

        readonly Dictionary<IAnatomyHand, Pointing> pointings = new Dictionary<IAnatomyHand, Pointing>();
        readonly RaycastHit[] hits = new RaycastHit[24];
        ExplorerV34Controller explorer;
        IAnatomyHandSource source;
        System.Func<bool> busy;
        IAnatomyHand leading;

        public void Configure(AtlasSettings atlasSettings) => settings = atlasSettings;

        public void Begin(ExplorerV34Controller controller, IAnatomyHandSource hands, System.Func<bool> isBusy)
        {
            explorer = controller; source = hands; busy = isBusy;
            pointings.Clear();
            enabled = true;
        }

        public void End()
        {
            enabled = false;
            if (explorer != null) explorer.Selection.ClearHover();
        }

        void Update()
        {
            if (explorer == null || source == null) return;
            if (busy() || explorer.Pelvimetry.BlocksModelSelection)
            {
                pointings.Clear();
                explorer.Selection.ClearHover();
                return;
            }
            foreach (var hand in source.Hands)
            {
                if (!pointings.TryGetValue(hand, out var p)) pointings[hand] = p = new Pointing();
                if (!hand.IsActive) { p.Held = p.Next = null; continue; }
                var under = EntryAt(hand);
                if (Follow(p, under)) leading = hand;
                if (under == null || !hand.TriggerPressed) continue;
                p.Held = p.Next = under;
                leading = hand;
                hand.SendHaptics(settings.selectHapticStrength, settings.selectHapticSeconds);
                explorer.SelectEntry(under);
            }
            var shown = leading != null && pointings.TryGetValue(leading, out var lead) ? lead.Held : null;
            if (shown == null)
                foreach (var p in pointings.Values) shown ??= p.Held;
            explorer.Selection.SetHover(shown);
        }

        bool Follow(Pointing p, ConceptEntry under)
        {
            float now = Time.unscaledTime;
            if (under == p.Held) { p.Next = under; return false; }
            if (p.Next != under) { p.Next = under; p.NextSince = now; }
            float wait = p.Held == null ? 0f : under == null ? settings.releaseDelay : settings.switchDelay;
            if (now - p.NextSince < wait) return false;
            p.Held = under;
            return under != null;
        }

        /// <summary>The structure at the current selection level under the ray, or null.</summary>
        ConceptEntry EntryAt(IAnatomyHand hand)
        {
            int count = Physics.RaycastNonAlloc(hand.Aim, hits, settings.pointDistance, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            AnatomyHit found = default;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].distance >= nearest) continue;
                if (explorer.Selection.TryResolveHit(hits[i], out var hit))
                {
                    if (hit.Binding.IsAtomHidden(hit.AtomicId)) continue;
                    found = hit;
                }
                else found = default; // something else stands in front
                nearest = hits[i].distance;
            }
            if (!found.IsValid || hand.IsBlockedByUI(nearest)) return null;
            var entry = explorer.Selection.ResolveConcept(found, explorer.Selection.Level);
            return explorer.Mode == ExplorerMode.Learning ? explorer.LearningEquivalent(entry) ?? entry : entry;
        }
    }
}
