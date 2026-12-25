using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>Semantic colour roles. Components ask for a role, never a raw colour.</summary>
    public enum ThemeColor
    {
        PanelBackground,
        PanelBackgroundStrong,
        Surface,
        SurfaceAlt,
        Primary,
        Accent,
        AccentHover,
        AccentPressed,
        AccentSoft,
        TextPrimary,
        TextOnSurface,
        TextOnAccent,
        TextMuted,
        Success,
        Error,
        Disabled,
        Divider,
        Transparent
    }

    public enum TextStyle { Display, Title, Heading, Body, Caption, Button }

    /// <summary>Visual variants for buttons and other selectables.</summary>
    public enum SelectableVariant { Primary, Secondary, Ghost, Neutral, Success, Danger }

    /// <summary>
    /// Single source of truth for the PelVR UI look: palette, typography, sprites, motion.
    /// Loaded from Resources so runtime-built UI and prefabs share one asset.
    /// </summary>
    [CreateAssetMenu(fileName = "UITheme", menuName = "PelVR/UI Theme")]
    public class UITheme : ScriptableObject
    {
        public const string ResourcePath = "PelVR/UITheme";

        static UITheme current;
        static float textScale = 1f;

        /// <summary>The project theme (Resources/PelVR/UITheme).</summary>
        public static UITheme Current
        {
            get
            {
                if (current == null) current = Resources.Load<UITheme>(ResourcePath);
                return current;
            }
        }

        /// <summary>Global text size multiplier, driven by comfort settings.</summary>
        public static float TextScale => textScale;
        public static event Action TextScaleChanged;

        public static void SetTextScale(float scale)
        {
            scale = Mathf.Clamp(scale, 0.8f, 1.5f);
            if (Mathf.Approximately(scale, textScale)) return;
            textScale = scale;
            TextScaleChanged?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            textScale = 1f;
            TextScaleChanged = null;
        }

        [Header("Palette – navy")]
        public Color navy = Hex("0B1F3A");
        public Color navyStrong = Hex("12305A");
        public Color panelBackground = Hex("0B1F3A", 0.90f);
        public Color panelBackgroundStrong = Hex("102A4C", 0.96f);

        [Header("Palette – teal / cyan")]
        public Color teal = Hex("14B8A6");
        public Color tealHover = Hex("2DD4BF");
        public Color tealPressed = Hex("0D9488");
        public Color softCyan = Hex("7FD8E6");

        [Header("Palette – neutrals")]
        public Color offWhite = Hex("F4F7FA");
        public Color lightGray = Hex("D9E1EA");
        public Color mutedText = Hex("9FB3C8");
        public Color disabled = Hex("5B6B80");
        public Color divider = Hex("FFFFFF", 0.12f);

        [Header("Palette – feedback")]
        public Color success = Hex("4CAF7A");
        public Color error = Hex("E06B6B");

        [Header("Typography")]
        public TMP_FontAsset font;
        public float displaySize = 72f;
        public float titleSize = 52f;
        public float headingSize = 38f;
        public float bodySize = 30f;
        public float captionSize = 24f;
        public float buttonSize = 30f;

        [Header("Sprites (white, 9-sliced)")]
        public Sprite panelSprite;
        public Sprite controlSprite;
        public Sprite smallSprite;
        public Sprite pillSprite;
        [Tooltip("Thin bars (slider tracks, scrollbars, drag grips): a rectangle with softly rounded corners.")]
        public Sprite barSprite;
        public Sprite circleSprite;
        public Sprite outlineSprite;

        [Header("Motion")]
        public float panelFadeDuration = 0.18f;
        public float panelScaleFrom = 0.96f;
        public float hoverScale = 1.03f;
        public float pressScale = 0.97f;
        public float selectableScaleDuration = 0.08f;
        public float colorFadeDuration = 0.08f;

        [Header("Layout (canvas units, 1 unit = 1 mm at default scale)")]
        public float worldCanvasScale = 0.001f;
        public float panelPadding = 32f;
        public float spacing = 16f;
        public float controlHeight = 72f;
        public float headerHeight = 88f;

        public Color Get(ThemeColor role)
        {
            switch (role)
            {
                case ThemeColor.PanelBackground: return panelBackground;
                case ThemeColor.PanelBackgroundStrong: return panelBackgroundStrong;
                case ThemeColor.Surface: return offWhite;
                case ThemeColor.SurfaceAlt: return lightGray;
                case ThemeColor.Primary: return navy;
                case ThemeColor.Accent: return teal;
                case ThemeColor.AccentHover: return tealHover;
                case ThemeColor.AccentPressed: return tealPressed;
                case ThemeColor.AccentSoft: return softCyan;
                case ThemeColor.TextPrimary: return offWhite;
                case ThemeColor.TextOnSurface: return navy;
                case ThemeColor.TextOnAccent: return offWhite;
                case ThemeColor.TextMuted: return mutedText;
                case ThemeColor.Success: return success;
                case ThemeColor.Error: return error;
                case ThemeColor.Disabled: return disabled;
                case ThemeColor.Divider: return divider;
                case ThemeColor.Transparent: return new Color(1f, 1f, 1f, 0f);
                default: return Color.magenta;
            }
        }

        public float GetSize(TextStyle style)
        {
            float size;
            switch (style)
            {
                case TextStyle.Display: size = displaySize; break;
                case TextStyle.Title: size = titleSize; break;
                case TextStyle.Heading: size = headingSize; break;
                case TextStyle.Caption: size = captionSize; break;
                case TextStyle.Button: size = buttonSize; break;
                default: size = bodySize; break;
            }
            return size * textScale;
        }

        public void ApplyTextStyle(TMP_Text text, TextStyle style)
        {
            if (font != null) text.font = font;
            text.fontSize = GetSize(style);
            bool bold = style == TextStyle.Display || style == TextStyle.Title ||
                        style == TextStyle.Heading || style == TextStyle.Button;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        }

        /// <summary>Selectable state colours. The target graphic itself stays white so the tint is the final colour.</summary>
        public ColorBlock GetColorBlock(SelectableVariant variant)
        {
            var block = ColorBlock.defaultColorBlock;
            block.colorMultiplier = 1f;
            block.fadeDuration = colorFadeDuration;
            block.disabledColor = WithAlpha(disabled, 0.6f);

            switch (variant)
            {
                case SelectableVariant.Primary:
                    block.normalColor = teal;
                    block.highlightedColor = tealHover;
                    block.pressedColor = tealPressed;
                    break;
                case SelectableVariant.Secondary:
                    block.normalColor = navyStrong;
                    block.highlightedColor = Color.Lerp(navyStrong, teal, 0.25f);
                    block.pressedColor = navy;
                    break;
                case SelectableVariant.Ghost:
                    block.normalColor = new Color(1f, 1f, 1f, 0f);
                    block.highlightedColor = new Color(1f, 1f, 1f, 0.10f);
                    block.pressedColor = new Color(1f, 1f, 1f, 0.18f);
                    block.disabledColor = new Color(1f, 1f, 1f, 0f);
                    break;
                case SelectableVariant.Neutral:
                    block.normalColor = new Color(0.9f, 0.9f, 0.9f, 1f);
                    block.highlightedColor = Color.white;
                    block.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
                    break;
                case SelectableVariant.Success:
                    block.normalColor = success;
                    block.highlightedColor = Color.Lerp(success, Color.white, 0.2f);
                    block.pressedColor = Color.Lerp(success, Color.black, 0.15f);
                    break;
                case SelectableVariant.Danger:
                    block.normalColor = error;
                    block.highlightedColor = Color.Lerp(error, Color.white, 0.2f);
                    block.pressedColor = Color.Lerp(error, Color.black, 0.15f);
                    break;
            }

            // A clicked button keeps EventSystem selection in VR; don't leave it visibly "stuck".
            block.selectedColor = block.normalColor;
            return block;
        }

        public Color LabelColorFor(SelectableVariant variant)
        {
            switch (variant)
            {
                case SelectableVariant.Primary:
                    return offWhite;
                case SelectableVariant.Success:
                case SelectableVariant.Danger:
                    return navy;
                case SelectableVariant.Ghost:
                    return softCyan;
                default:
                    return offWhite;
            }
        }

        static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            c.a = alpha;
            return c;
        }
    }
}
