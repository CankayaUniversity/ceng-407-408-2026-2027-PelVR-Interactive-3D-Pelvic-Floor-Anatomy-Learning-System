using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>Building blocks of the atlas panels: icons, the shared PelVR controls it reuses, and text and row sizes. Colours come from UITheme.</summary>
    [CreateAssetMenu(fileName = "AtlasUIKit", menuName = "PelVR/Anatomy/Atlas UI Kit")]
    public class AtlasUIKit : ScriptableObject
    {
        [Serializable] public class Icon { public string id; public Sprite sprite; }

        [Header("Shared PelVR controls")]
        public GameObject sliderPrefab;
        public GameObject inputPrefab;
        public GameObject scrollPrefab;
        public List<Icon> icons = new List<Icon>();

        [Header("Panels")]
        [Range(0.5f, 1f)] public float panelAlpha = 0.88f;
        [Tooltip("Corner radius of panels and buttons: smaller values give rounder corners.")]
        public float panelCorner = 0.9f;
        public float controlCorner = 1f;
        public float padding = 18f;
        public float spacing = 8f;

        [Header("Text (mm)")]
        public float titleSize = 38f;
        public float headingSize = 30f;
        public float bodySize = 27f;
        public float buttonSize = 24f;
        public float smallSize = 22f;
        [Tooltip("Extra space between the lines of longer texts, in hundredths of the text size.")]
        public float bodyLineSpacing = 10f;
        [Tooltip("Space between the parts of the info card.")]
        public float sectionSpacing = 18f;
        [Tooltip("How long the note about bringing hidden panels back stays, seconds.")]
        public float hintSeconds = 4f;

        [Header("Controls (mm)")]
        public float buttonHeight = 64f;
        public float rowHeight = 56f;
        public float toolSize = 126f;
        public float toolHeight = 100f;
        public float iconSize = 34f;
        public float scrollbarWidth = 18f;

        public Sprite GetIcon(string id)
        {
            foreach (var i in icons) if (i.id == id) return i.sprite;
            return null;
        }
    }
}
