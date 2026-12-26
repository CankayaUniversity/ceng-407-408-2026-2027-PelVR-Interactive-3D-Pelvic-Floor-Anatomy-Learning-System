using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>Timing, positions and feedback of the atlas (book, transitions, pointing, labels). One asset per room.</summary>
    [CreateAssetMenu(fileName = "AtlasSettings", menuName = "PelVR/Anatomy/Atlas Settings")]
    public class AtlasSettings : ScriptableObject
    {
        [Header("Book")]
        public float bookOpenSeconds = 1.4f;
        public float bookCloseSeconds = 1.1f;
        public AnimationCurve bookMotion = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [ColorUsage(false)] public Color bookHoverGlow = new Color(0.20f, 0.15f, 0.34f);
        public float hoverFadeSpeed = 6f;
        [Tooltip("Seconds the open button stays after the ray has left the book.")]
        public float promptSeconds = 1.5f;
        public float pointDistance = 5f;

        [Header("Room while the atlas is open")]
        [Range(0.2f, 1f)] public float roomBrightness = 0.6f;
        public float dimSeconds = 0.7f;

        [Header("Model in front of the user (from the eyes, metres)")]
        public float inspectionDistance = 0.89f;
        public float inspectionHeight = -0.16f;
        [Tooltip("The middle of the model never goes below this height above the table top.")]
        public float minHeightAboveTable = 0.42f;
        public float modelMoveSeconds = 0.8f;
        [Tooltip("The atlas is laid out for a user at most this far from the table's middle, so nothing opens behind furniture.")]
        public Vector2 userDistance = new Vector2(0.75f, 1.35f);
        public Vector2 eyeHeight = new Vector2(1.15f, 1.85f);

        [Header("Pointing at structures (seconds)")]
        public float switchDelay = 0.06f;
        public float releaseDelay = 0.12f;
        public float selectHapticStrength = 0.25f;
        public float selectHapticSeconds = 0.05f;

        [Header("Labels")]
        public float labelInterval = 0.15f;
        [Tooltip("How far a label floats from the middle of the model, relative to the model's radius.")]
        public float labelReach = 1.15f;
        public float labelScale = 0.85f;
        [Tooltip("How far in front of its line a measured value floats, metres.")]
        public float valueInFront = 0.3f;
        public float leaderWidth = 0.0016f;
        public float anchorDotSize = 0.008f;
    }
}
