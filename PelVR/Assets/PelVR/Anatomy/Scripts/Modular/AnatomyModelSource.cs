using UnityEngine;

namespace PelVR.Anatomy.Modular
{
    /// <summary>
    /// Put next to the room's model adapter to load another build of the anatomy model from Resources.
    /// Rooms without this component keep loading the default full model.
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomyModelSource : MonoBehaviour
    {
        public const string ModularModelPath = "PelVR_LocalOnly/PelVR_ModularModel";

        [SerializeField] string resourcePath = ModularModelPath;

        public string ResourcePath => resourcePath;
    }
}
