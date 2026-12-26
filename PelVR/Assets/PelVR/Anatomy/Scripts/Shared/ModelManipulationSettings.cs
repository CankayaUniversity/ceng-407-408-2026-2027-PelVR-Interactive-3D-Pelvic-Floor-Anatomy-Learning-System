using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>How the whole anatomy model is presented, held and scaled. Sizes are multiples of life size.</summary>
    [CreateAssetMenu(fileName = "ModelManipulationSettings", menuName = "PelVR/Anatomy/Model Manipulation Settings")]
    public class ModelManipulationSettings : ScriptableObject
    {
        [Header("Size (1 = life size)")]
        [Min(0.1f)] public float inspectionSize = 2.15f;
        [Min(0.1f)] public float minSize = 0.6f;
        [Min(0.1f)] public float maxSize = 6f;

        [Header("Holding with the grip")]
        [Tooltip("A hand this close to the model holds it without pointing at it, in metres.")]
        public float nearReach = 0.08f;
        [Tooltip("The model can also be held along the controller ray.")]
        public bool farGrab = true;
        public float farDistance = 5f;
        [Tooltip("How far a model held along the ray moves for one metre of hand movement.")]
        public float farMovement = 1.6f;
        [Tooltip("Two hands also turn the model, not only scale and move it.")]
        public bool twoHandRotation = true;
        [Tooltip("Hands closer together than this don't change the size, in metres.")]
        public float minHandDistance = 0.05f;
        [Tooltip("How quickly the model follows the hands (per second). Zero follows at once.")]
        public float followSharpness = 25f;
        public float hapticStrength = 0.3f;
        public float hapticSeconds = 0.06f;

        [Header("Views and focus")]
        public float viewSeconds = 0.5f;
        [Tooltip("Size a focused structure is shown at, in metres.")]
        public float focusedSize = 0.42f;
        [Min(0.1f)] public float maxFocusSize = 5f;
    }
}
