using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PelVR.Anatomy
{
    /// <summary>
    /// Marks one selectable part of the anatomy model. Put it on each mesh (or mesh group) with a collider.
    /// Several pieces may share an id (e.g. left and right ilium): they highlight and select together.
    /// Selection uses the same trigger/click as UI buttons, through the XR UI ray
    /// (TrackedDevicePhysicsRaycaster on the EventSystem), so no extra interactables are needed.
    /// </summary>
    /// <summary>Why a structure is highlighted, strongest last (matches AnatomySelection's priority).</summary>
    public enum HighlightKind { None, Hover, Hint, Selected, Feedback }

    [DisallowMultipleComponent]
    public class AnatomyStructure : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        [SerializeField] string structureId;
        [SerializeField] string layerId;

        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<Collider> colliders = new List<Collider>();
        readonly List<Color> baseColors = new List<Color>();
        MaterialPropertyBlock block;
        Color currentTint = Color.clear;
        bool visible = true;

        public string Id => AnatomyDatabase.NormalizeId(structureId);
        public string Layer => AnatomyDatabase.NormalizeId(layerId);
        public virtual bool IsVisible => visible;

        /// <summary>
        /// False when the structure is only an area on another structure (e.g. a joint surface on a bone), so hiding
        /// it changes nothing on screen.
        /// </summary>
        public virtual bool HasOwnGeometry => true;

        public void Configure(string id, string layer)
        {
            structureId = id;
            layerId = layer;
        }

        protected virtual void Awake()
        {
            GetComponentsInChildren(true, renderers);
            GetComponentsInChildren(true, colliders);
            block = new MaterialPropertyBlock();
            foreach (var r in renderers)
            {
                var m = r.sharedMaterial;
                Color c = Color.white;
                if (m != null) c = m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : m.HasProperty(ColorId) ? m.GetColor(ColorId) : Color.white;
                baseColors.Add(c);
            }
            if (colliders.Count == 0)
                Debug.LogWarning($"AnatomyStructure '{Id}' has no collider, so it cannot be pointed at.", this);
        }

        void OnEnable() => AnatomySelection.Register(this);
        void OnDisable() => AnatomySelection.Unregister(this);

        /// <summary>
        /// False when something else already handles pointing and clicking. Reacting to Unity's pointer events as well
        /// would count one trigger press twice and undo the selection.
        /// </summary>
        protected virtual bool UsesPointerEvents => true;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (UsesPointerEvents) AnatomySelection.Instance?.SetHovered(Id, true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (UsesPointerEvents) AnatomySelection.Instance?.SetHovered(Id, false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!UsesPointerEvents || eventData.button != PointerEventData.InputButton.Left) return;
            AnatomySelection.Instance?.Click(Id);
        }

        public virtual void SetVisible(bool show)
        {
            visible = show;
            foreach (var r in renderers) r.enabled = show;
            foreach (var c in colliders) c.enabled = show;
        }

        /// <summary>Called by AnatomySelection with the highlight that applies now. Models that draw highlights their own way override it.</summary>
        public virtual void SetHighlight(HighlightKind kind, Color tint) => SetTint(tint);

        /// <summary>Blends the renderers towards tint.rgb by tint.a (0 = original colours).</summary>
        public virtual void SetTint(Color tint)
        {
            if (block == null || tint == currentTint) return;
            currentTint = tint;
            for (int i = 0; i < renderers.Count; i++)
            {
                var r = renderers[i];
                if (tint.a <= 0f)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }
                Color c = Color.Lerp(baseColors[i], tint, tint.a);
                c.a = baseColors[i].a;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, c);
                block.SetColor(ColorId, c);
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>World bounds of the visible renderers (for placing the name tag).</summary>
        public virtual bool TryGetBounds(out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var r in renderers)
            {
                if (!r.enabled) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return any;
        }
    }
}
