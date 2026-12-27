using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>
    /// What stands on the book's cover and open pages, by id. Every word comes from the anatomy data and the interface texts in the current
    /// language, so a page about another structure needs only other ids here.
    /// </summary>
    [CreateAssetMenu(fileName = "AtlasBookContent", menuName = "PelVR/Anatomy/Atlas Book Content")]
    public class AtlasBookContent : ScriptableObject
    {
        [Tooltip("Interface text under the PelVR name on the cover.")] public string subtitleKey = "book_subtitle";
        [Tooltip("Category named on the left page.")] public string category = "bones";
        [Tooltip("View named under the drawing.")] public string viewKey = "view_anterior";
        [Tooltip("Structure described on the right page.")] public string concept = "hip_bone";
        [Tooltip("Structures listed below; the page has room for six.")]
        public List<string> parts = new List<string> { "ilium", "ischium", "pubis", "acetabulum", "obturator_foramen", "ischiopubic_ramus" };

        [Header("Lettering")]
        public TMPro.TMP_FontAsset regular;
        public TMPro.TMP_FontAsset italic;
        public TMPro.TMP_FontAsset semiBold;
        public Color coverText = new Color32(0xF6, 0xEF, 0xE2, 255);
        public Color heading = new Color32(0x3A, 0x2B, 0x63, 255);
        public Color latin = new Color32(0x6B, 0x57, 0xA8, 255);
        public Color body = new Color32(0x2B, 0x21, 0x45, 255);
        [Tooltip("Size of a page's picture, in pixels. The pages are drawn again only when the language changes.")]
        public Vector2Int resolution = new Vector2Int(900, 1200);
    }
}
