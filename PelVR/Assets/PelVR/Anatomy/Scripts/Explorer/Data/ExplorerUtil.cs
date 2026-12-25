using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    public static class ExplorerUtil
    {
        /// <summary>GetComponent or AddComponent (avoids '??' on Unity's fake-null objects).</summary>
        public static T GetOrAdd<T>(GameObject go) where T : Component
        {
            return go.TryGetComponent<T>(out var c) ? c : go.AddComponent<T>();
        }
    }
}
