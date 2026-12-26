using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>
    /// Colours a Graphic (Image or TMP text) from a theme role and, for text,
    /// applies the theme text style. Re-applies when the global text scale changes.
    /// Do not put this on a Selectable's target graphic; use ThemedSelectable there.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Graphic))]
    public class ThemedGraphic : MonoBehaviour
    {
        [Tooltip("Off for labels whose colour is owned by a ThemedSelectable.")]
        [SerializeField] bool applyColor = true;
        [SerializeField] ThemeColor color = ThemeColor.TextPrimary;
        [SerializeField, Range(0f, 1f)] float alphaMultiplier = 1f;
        [SerializeField] bool applyTextStyle;
        [SerializeField] TextStyle textStyle = TextStyle.Body;

        Graphic graphic;

        public ThemeColor Color
        {
            get => color;
            set { color = value; Apply(); }
        }

        public TextStyle Style
        {
            get => textStyle;
            set { textStyle = value; applyTextStyle = true; Apply(); }
        }

        public void Configure(ThemeColor role, float alpha = 1f)
        {
            color = role;
            alphaMultiplier = alpha;
            Apply();
        }

        public void ConfigureText(ThemeColor role, TextStyle style, bool ownsColor = true)
        {
            applyColor = ownsColor;
            color = role;
            textStyle = style;
            applyTextStyle = true;
            Apply();
        }

        void OnEnable()
        {
            UITheme.TextScaleChanged += Apply;
            Apply();
        }

        void OnDisable() => UITheme.TextScaleChanged -= Apply;

#if UNITY_EDITOR
        void OnValidate() => Apply();
#endif

        public void Apply()
        {
            var theme = UITheme.Current;
            if (theme == null) return;
            if (graphic == null) graphic = GetComponent<Graphic>();
            if (graphic == null) return;

            if (applyColor)
            {
                var c = theme.Get(color);
                c.a *= alphaMultiplier;
                graphic.color = c;
            }

            if (applyTextStyle && graphic is TMP_Text text)
                theme.ApplyTextStyle(text, textStyle);
        }
    }
}
