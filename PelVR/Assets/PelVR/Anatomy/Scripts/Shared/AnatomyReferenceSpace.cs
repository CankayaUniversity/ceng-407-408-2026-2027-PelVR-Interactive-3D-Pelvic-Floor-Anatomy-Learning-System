using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>
    /// Marks the object of a model prefab whose space is the anatomical reference: life size in metres, superior +Y, anterior -Z,
    /// patient left +X. Part positions, landmarks and measurements are defined in it, whatever the presentation does above it.
    /// </summary>
    [DisallowMultipleComponent]
    public class AnatomyReferenceSpace : MonoBehaviour { }
}
