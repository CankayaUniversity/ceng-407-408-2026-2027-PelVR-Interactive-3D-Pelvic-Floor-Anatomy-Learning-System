using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>
    /// Applies theme state colours (normal / hover / pressed / disabled) to a Selectable
    /// and colours its label. The target graphic is kept white so the ColorTint is the final colour.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Selectable))]
    public class ThemedSelectable : MonoBehaviour
    {
        [SerializeField] SelectableVariant variant = SelectableVariant.Primary;
        [Tooltip("Optional label recoloured to contrast with the variant.")]
        [SerializeField] TMP_Text label;
        [Tooltip("Off when another script owns the target graphic colour (e.g. a toggle switch track).")]
        [SerializeField] bool resetTargetColor = true;

        Selectable selectable;

        public SelectableVariant Variant
        {
            get => variant;
            set { variant = value; Apply(); }
        }

        public void Configure(SelectableVariant newVariant, TMP_Text newLabel, bool resetTarget = true)
        {
            variant = newVariant;
            label = newLabel;
            resetTargetColor = resetTarget;
            Apply();
        }

        void OnEnable() => Apply();

#if UNITY_EDITOR
        void OnValidate() => Apply();
#endif

        public void Apply()
        {
            var theme = UITheme.Current;
            if (theme == null) return;
            if (selectable == null) selectable = GetComponent<Selectable>();
            if (selectable == null) return;

            selectable.transition = Selectable.Transition.ColorTint;
            selectable.colors = theme.GetColorBlock(variant);
            if (resetTargetColor && selectable.targetGraphic != null) selectable.targetGraphic.color = Color.white;
            if (label != null) label.color = theme.LabelColorFor(variant);
        }
    }
}
