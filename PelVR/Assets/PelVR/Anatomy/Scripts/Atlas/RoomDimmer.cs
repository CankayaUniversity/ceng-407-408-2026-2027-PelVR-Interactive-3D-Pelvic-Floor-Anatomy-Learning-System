using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>
    /// Darkens the room behind the atlas. Each room mesh gets a darker colour through its property block, so lights, shared
    /// materials, the anatomy model and the panels keep their own colours. Texts such as the whiteboard's can fade out.
    /// </summary>
    [DisallowMultipleComponent]
    public class RoomDimmer : MonoBehaviour
    {
        [Tooltip("Everything below these objects is part of the room.")]
        [SerializeField] List<Transform> roomRoots = new List<Transform>();
        [Tooltip("Texts behind the model that fade out while the room is dark.")]
        [SerializeField] List<TMP_Text> fadingTexts = new List<TMP_Text>();

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        struct Surface
        {
            public Renderer renderer;
            public int index;
            public Color color, emission;
        }

        readonly List<Surface> surfaces = new List<Surface>();
        readonly List<float> textAlpha = new List<float>();
        MaterialPropertyBlock block;
        float brightness = 1f, fullDim = 0.6f;

        public float Brightness => brightness;

        public void Configure(IEnumerable<Transform> roots, IEnumerable<TMP_Text> texts)
        {
            roomRoots = new List<Transform>(roots);
            fadingTexts = new List<TMP_Text>(texts);
        }

        public IEnumerator Fade(float goal, float seconds)
        {
            if (surfaces.Count == 0) Collect();
            if (goal < 1f) fullDim = goal;
            float start = brightness;
            for (float t = 0f; t < 1f && seconds > 0f; t += Time.unscaledDeltaTime / seconds)
            {
                Apply(Mathf.Lerp(start, goal, Mathf.SmoothStep(0f, 1f, t)));
                yield return null;
            }
            Apply(goal);
        }

        public void ResetNow()
        {
            if (surfaces.Count > 0) Apply(1f);
        }

        void OnDisable() => ResetNow();

        void Collect()
        {
            foreach (var root in roomRoots)
            {
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                    if (r.TryGetComponent<TMP_Text>(out _)) continue;
                    var materials = r.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        var m = materials[i];
                        if (m == null || !m.HasProperty(BaseColorId)) continue;
                        surfaces.Add(new Surface
                        {
                            renderer = r, index = i, color = m.GetColor(BaseColorId),
                            emission = m.IsKeywordEnabled("_EMISSION") && m.HasProperty(EmissionId) ? m.GetColor(EmissionId) : Color.black,
                        });
                    }
                }
            }
            foreach (var text in fadingTexts) textAlpha.Add(text != null ? text.alpha : 1f);
        }

        void Apply(float value)
        {
            brightness = value;
            block ??= new MaterialPropertyBlock();
            foreach (var s in surfaces)
            {
                if (s.renderer == null) continue;
                if (value >= 1f)
                {
                    s.renderer.SetPropertyBlock(null, s.index);
                    continue;
                }
                block.Clear();
                block.SetColor(BaseColorId, new Color(s.color.r * value, s.color.g * value, s.color.b * value, s.color.a));
                block.SetColor(EmissionId, s.emission * value);
                s.renderer.SetPropertyBlock(block, s.index);
            }
            float visible = Mathf.InverseLerp(fullDim, 1f, value);
            for (int i = 0; i < fadingTexts.Count && i < textAlpha.Count; i++)
                if (fadingTexts[i] != null) fadingTexts[i].alpha = textAlpha[i] * visible;
        }
    }
}
