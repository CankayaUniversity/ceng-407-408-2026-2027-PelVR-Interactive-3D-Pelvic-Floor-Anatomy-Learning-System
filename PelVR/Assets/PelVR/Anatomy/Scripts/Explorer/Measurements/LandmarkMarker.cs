using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// On an imported landmark empty (LM_* / JM_*), child of its rigid bone or pivot, so it follows the bone.
    /// The small sphere visual is created by the setup tool (no runtime allocation).
    /// </summary>
    [DisallowMultipleComponent]
    public class LandmarkMarker : MonoBehaviour
    {
        [SerializeField] private string landmarkId;
        [SerializeField] private bool schematic;
        [SerializeField] private Renderer visual;

        private bool shown;
        private bool boneVisible = true;

        public string LandmarkId => landmarkId;
        public bool Schematic => schematic;
        public bool IsShown => shown && boneVisible;

        public void SetShown(bool on) { shown = on; Apply(); }
        public void SetBoneVisible(bool on) { boneVisible = on; Apply(); }

        private void Apply()
        {
            if (visual != null) visual.enabled = shown && boneVisible;
        }

        private void Awake() => Apply();

#if UNITY_EDITOR
        public void EditorSetup(string id, bool isSchematic, Renderer r)
        {
            landmarkId = id; schematic = isSchematic; visual = r;
        }
#endif
    }
}
