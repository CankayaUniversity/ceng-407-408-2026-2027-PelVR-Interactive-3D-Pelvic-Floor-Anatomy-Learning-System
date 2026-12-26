using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace PelVR.UI
{
    /// <summary>
    /// Placeholder guide character: floats gently, turns to face the user, and reopens its
    /// tips panel when selected with a controller ray. Replace the visuals with the final avatar.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class GuideAvatar : MonoBehaviour
    {
        [SerializeField] Transform visual;
        [SerializeField] UIPanel tipsPanel;
        [SerializeField] float bobHeight = 0.03f;
        [SerializeField] float bobSpeed = 1.2f;
        [SerializeField] float turnSpeed = 2f;

        Vector3 visualBase;
        Transform head;

        public void Configure(Transform newVisual, UIPanel newTipsPanel)
        {
            visual = newVisual;
            tipsPanel = newTipsPanel;
        }

        void Awake()
        {
            if (visual != null) visualBase = visual.localPosition;
            GetComponent<XRSimpleInteractable>().selectEntered.AddListener(OnSelected);
        }

        void OnSelected(SelectEnterEventArgs args)
        {
            if (tipsPanel == null) return;
            UIAudio.Play(UISound.Open);
            if (!tipsPanel.IsOpen)
            {
                tipsPanel.Open();
                return;
            }
            var guide = tipsPanel.GetComponent<OnboardingGuide>();
            if (guide != null) guide.Restart();
        }

        void Update()
        {
            if (visual != null)
                visual.localPosition = visualBase + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobHeight);

            if (head == null && Camera.main != null) head = Camera.main.transform;
            if (head == null) return;
            Vector3 toUser = head.position - transform.position;
            toUser.y = 0f;
            if (toUser.sqrMagnitude < 0.01f) return;
            var target = Quaternion.LookRotation(toUser, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
        }
    }
}
