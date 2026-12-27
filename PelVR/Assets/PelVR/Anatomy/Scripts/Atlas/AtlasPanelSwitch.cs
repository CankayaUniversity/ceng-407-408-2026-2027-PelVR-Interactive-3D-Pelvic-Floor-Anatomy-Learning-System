using UnityEngine;
using UnityEngine.InputSystem;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>
    /// Y on the left and B on the right controller hide all atlas panels and bring them back. The XR rig uses neither button
    /// (A jumps, the sticks move and turn, grip and trigger hold and select). Works only while the atlas is open.
    /// </summary>
    [DisallowMultipleComponent]
    public class AtlasPanelSwitch : MonoBehaviour
    {
        [SerializeField] AnatomyAtlasController atlas;
        [SerializeField] InputAction toggle = new InputAction("Toggle atlas panels", InputActionType.Button);

        public InputAction Action => toggle;

        public void Configure(AnatomyAtlasController controller)
        {
            atlas = controller;
            toggle = new InputAction("Toggle atlas panels", InputActionType.Button);
            toggle.AddBinding("<XRController>{LeftHand}/{SecondaryButton}");
            toggle.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
        }

        void OnEnable()
        {
            toggle.performed += OnToggle;
            atlas.StateChanged += OnState;
            OnState(atlas.State);
        }

        void OnDisable()
        {
            toggle.performed -= OnToggle;
            atlas.StateChanged -= OnState;
            toggle.Disable();
        }

        void OnState(AtlasState state)
        {
            if (state == AtlasState.Atlas) toggle.Enable();
            else toggle.Disable();
        }

        void OnToggle(InputAction.CallbackContext _) => atlas.UI.PanelsHidden = !atlas.UI.PanelsHidden;
    }
}
