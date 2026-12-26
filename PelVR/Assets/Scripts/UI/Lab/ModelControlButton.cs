using PelVR.Anatomy;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>
    /// Button that drives the anatomy model viewer. Rotate, tilt and zoom repeat while the trigger is held;
    /// reset acts once per click.
    /// </summary>
    [RequireComponent(typeof(Selectable))]
    public class ModelControlButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public enum ModelAction { RotateLeft, RotateRight, TiltUp, TiltDown, ZoomIn, ZoomOut, Reset }

        [SerializeField] AnatomyModelViewer viewer;
        [SerializeField] ModelAction action;
        [SerializeField] float rotateStep = 15f;
        [SerializeField] float zoomStep = 1.1f;
        [SerializeField] float repeatDelay = 0.35f;
        [SerializeField] float repeatInterval = 0.07f;

        Selectable selectable;
        bool held;
        float nextRepeat;

        public void Configure(AnatomyModelViewer target, ModelAction buttonAction)
        {
            viewer = target;
            action = buttonAction;
        }

        void Awake()
        {
            selectable = GetComponent<Selectable>();
            if (action == ModelAction.Reset && selectable is Button button) button.onClick.AddListener(Step);
        }

        void OnDisable() => held = false;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (action == ModelAction.Reset || !selectable.IsInteractable()) return;
            held = true;
            Step();
            nextRepeat = Time.unscaledTime + repeatDelay;
        }

        public void OnPointerUp(PointerEventData eventData) => held = false;
        public void OnPointerExit(PointerEventData eventData) => held = false;

        void Update()
        {
            if (!held || Time.unscaledTime < nextRepeat) return;
            nextRepeat = Time.unscaledTime + repeatInterval;
            Step();
        }

        void Step()
        {
            if (viewer == null) return;
            switch (action)
            {
                case ModelAction.RotateLeft: viewer.RotateBy(rotateStep); break;
                case ModelAction.RotateRight: viewer.RotateBy(-rotateStep); break;
                case ModelAction.TiltUp: viewer.TiltBy(-rotateStep); break;
                case ModelAction.TiltDown: viewer.TiltBy(rotateStep); break;
                case ModelAction.ZoomIn: viewer.ZoomBy(zoomStep); break;
                case ModelAction.ZoomOut: viewer.ZoomBy(1f / zoomStep); break;
                case ModelAction.Reset: viewer.ResetView(); break;
            }
        }
    }
}
