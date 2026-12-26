using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>
    /// How every mesh of the model is drawn and whether it can be pointed at, to put back after another system used the model.
    /// Shared materials are only assigned, never changed or copied.
    /// </summary>
    public class AnatomyRenderSnapshot
    {
        struct Look
        {
            public RegionMeshBinding binding;
            public bool drawn, pickable;
            public Material material;
        }

        readonly List<Look> looks = new List<Look>();

        /// <summary>Remembers the current look and clears highlights and per-mesh colours, so the next user starts from the plain model.</summary>
        public void Capture(IReadOnlyList<RegionMeshBinding> bindings)
        {
            looks.Clear();
            foreach (var b in bindings)
            {
                if (b == null || b.Renderer == null) continue;
                looks.Add(new Look
                {
                    binding = b, drawn = b.Renderer.enabled, material = b.Renderer.sharedMaterial,
                    pickable = b.Collider != null && b.Collider.enabled,
                });
                Clear(b);
            }
        }

        public void Restore()
        {
            foreach (var look in looks)
            {
                var b = look.binding;
                if (b == null) continue;
                Clear(b);
                b.Renderer.sharedMaterial = look.material;
                b.Renderer.enabled = look.drawn;
                if (b.Collider != null) b.Collider.enabled = look.pickable;
            }
            looks.Clear();
        }

        static void Clear(RegionMeshBinding b)
        {
            b.Renderer.SetPropertyBlock(null);
            b.SetAlphaOverride(-1f);
            b.SetHiddenAtoms(null);
            b.SetHighlight((ConceptEntry)null, null);
        }
    }
}
