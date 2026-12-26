#if PELVR_BONE_MODEL
using PelVR.Anatomy.Explorer;
using PelVR.Anatomy.Modular;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>
    /// Replaces the bones-only model with Burcu's full model (muscles, ligaments, joints, connective tissue) when it is
    /// on this computer. The full model is shared inside the team only and its folder is ignored by Git, so the rooms
    /// never refer to it: they keep the bones-only model, which is what everyone without the package sees.
    /// PelVR > Anatomy > Build Full Model creates the prefab from the imported package.
    /// </summary>
    public static class FullModelLoader
    {
        public const string ResourcePath = "PelVR_LocalOnly/PelVR_FullModel";

        /// <summary>Puts the full model in place of the given one; returns the given one when it is not available.</summary>
        public static AnatomySelectionService Swap(AnatomySelectionService current, Transform root)
        {
            var source = root.GetComponentInParent<AnatomyModelSource>();
            var prefab = source != null ? Resources.Load<GameObject>(source.ResourcePath) : null;
            if (prefab == null) prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null || current == null) return current;

            var old = current.transform;
            while (old.parent != null && old.parent != root && old.parent.name != "Model") old = old.parent;
            if (old == root || old.parent == null) return current;

            var full = Object.Instantiate(prefab, old.parent, false);
            full.name = prefab.name;
            full.transform.SetLocalPositionAndRotation(old.localPosition, old.localRotation);
            full.transform.localScale = old.localScale;
            var service = full.GetComponentInChildren<AnatomySelectionService>(true);
            if (service == null)
            {
                Debug.LogError("PelVR: the full anatomy model has no AnatomySelectionService. Run PelVR > Anatomy > Build Full Model again.");
                Object.Destroy(full);
                return current;
            }
            old.gameObject.SetActive(false);
            Object.Destroy(old.gameObject);
            return service;
        }
    }
}
#endif
