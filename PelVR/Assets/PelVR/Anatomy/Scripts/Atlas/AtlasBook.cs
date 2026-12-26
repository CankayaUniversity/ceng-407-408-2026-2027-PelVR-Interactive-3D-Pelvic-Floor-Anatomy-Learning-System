using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>
    /// The atlas book on its stand. Opening turns the front half around the spine, lets the loose pages follow and slides the
    /// book sideways so the spine ends in the middle of the stand. Only the pose of its own parts changes.
    /// </summary>
    [DisallowMultipleComponent]
    public class AtlasBook : MonoBehaviour
    {
        [SerializeField] AtlasSettings settings;
        [Tooltip("Moves sideways while opening; holds all parts.")]
        [SerializeField] Transform body;
        [Tooltip("Front cover and the pages before the open spread, turning around the spine.")]
        [SerializeField] Transform frontHalf;
        [SerializeField] Transform spine;
        [Tooltip("Single pages that turn after the cover, first to last.")]
        [SerializeField] List<Transform> loosePages = new List<Transform>();
        [Tooltip("Meshes whose first blend shape curves the pages towards the spine when the book lies open.")]
        [SerializeField] List<SkinnedMeshRenderer> curvedPages = new List<SkinnedMeshRenderer>();
        [SerializeField] List<Renderer> glowing = new List<Renderer>();
        [SerializeField] Collider pointTarget;
        [Tooltip("Sideways position of the spine when closed (the book lies in the middle of the stand).")]
        [SerializeField] float closedOffset = -0.12f;
        [Tooltip("Part of the motion each loose page waits for the one before it.")]
        [SerializeField, Range(0f, 0.3f)] float pageDelay = 0.08f;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock block;
        float glow, glowGoal;

        /// <summary>0 = closed, 1 = lying open.</summary>
        public float Openness { get; private set; }
        public Collider PointTarget => pointTarget;
        public bool Highlighted { get => glowGoal > 0f; set => glowGoal = value ? 1f : 0f; }

        public void Configure(AtlasSettings atlas, Transform bookBody, Transform front, Transform bookSpine, IEnumerable<Transform> pages,
            IEnumerable<SkinnedMeshRenderer> curved, IEnumerable<Renderer> glowingParts, Collider target, float spineOffset)
        {
            settings = atlas; body = bookBody; frontHalf = front; spine = bookSpine; pointTarget = target; closedOffset = spineOffset;
            loosePages = new List<Transform>(pages);
            curvedPages = new List<SkinnedMeshRenderer>(curved);
            glowing = new List<Renderer>(glowingParts);
        }

        void Awake() => SetOpenness(0f);

        void Update()
        {
            if (Mathf.Approximately(glow, glowGoal)) return;
            glow = Mathf.MoveTowards(glow, glowGoal, settings.hoverFadeSpeed * Time.unscaledDeltaTime);
            block ??= new MaterialPropertyBlock();
            foreach (var r in glowing)
            {
                r.GetPropertyBlock(block);
                block.SetColor(EmissionId, settings.bookHoverGlow * glow);
                r.SetPropertyBlock(block);
            }
        }

        public IEnumerator Play(bool open)
        {
            float seconds = Mathf.Max(0.01f, open ? settings.bookOpenSeconds : settings.bookCloseSeconds);
            float start = Openness, goal = open ? 1f : 0f;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / seconds)
            {
                SetOpenness(Mathf.Lerp(start, goal, settings.bookMotion.Evaluate(t)));
                yield return null;
            }
            SetOpenness(goal);
        }

        /// <summary>Pose for any moment of the motion, also used by the builder and the tests.</summary>
        public void SetOpenness(float value)
        {
            Openness = Mathf.Clamp01(value);
            body.localPosition = new Vector3(Mathf.Lerp(closedOffset, 0f, Mathf.SmoothStep(0f, 1f, Openness)), 0f, 0f);
            float share = Mathf.Max(0.1f, 1f - pageDelay * loosePages.Count);
            frontHalf.localRotation = Turned(Mathf.Clamp01(Openness / share) * 180f);
            if (spine != null) spine.localRotation = Turned(Mathf.Clamp01(Openness / share) * 90f);
            for (int i = 0; i < loosePages.Count; i++)
            {
                float k = Mathf.Clamp01((Openness - pageDelay * (i + 1)) / share);
                loosePages[i].localRotation = Turned(k * 180f);
                loosePages[i].gameObject.SetActive(k > 0f && k < 1f); // at rest they are part of the two halves
            }
            float curve = Mathf.InverseLerp(0.8f, 1f, Openness) * 100f;
            foreach (var pages in curvedPages) pages.SetBlendShapeWeight(0, curve);
        }

        // The spine runs along z (towards the reader's top edge), pages lie in the xz plane with y out of the page.
        static Quaternion Turned(float degrees) => Quaternion.Euler(0f, 0f, degrees);
    }
}
