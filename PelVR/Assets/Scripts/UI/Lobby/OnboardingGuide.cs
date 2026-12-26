using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>Step-by-step onboarding tips shown in the lobby's quick guide panel.</summary>
    public class OnboardingGuide : MonoBehaviour
    {
        [Serializable]
        public struct Step
        {
            public string title;
            [TextArea(2, 5)] public string body;
        }

        [SerializeField] Step[] steps =
        {
            new Step
            {
                title = "Quick guide",
                body = "Welcome to PelVR. Point a controller at a panel and pull the trigger to select."
            },
            new Step
            {
                title = "Move any panel",
                body = "Point at a panel's top bar, hold the trigger and move your hand to place it where it's comfortable."
            },
            new Step
            {
                title = "Getting around",
                body = "Use the left thumbstick to move and the right thumbstick to turn. Push the right thumbstick forward to teleport. You never need to walk."
            },
            new Step
            {
                title = "Zoom with your hands",
                body = "Hold the model with both grips (the side buttons), then pull to zoom in or push away to zoom out."
            },
            new Step
            {
                title = "Choose a room",
                body = "Explore the 3D pelvis in the Anatomy Laboratory or test yourself in the Assessment Room."
            }
        };

        [SerializeField] TMP_Text titleLabel;
        [SerializeField] TMP_Text bodyLabel;
        [SerializeField] TMP_Text stepLabel;
        [SerializeField] Button backButton;
        [SerializeField] Button nextButton;
        [SerializeField] TMP_Text nextLabel;
        [SerializeField] UIPanel panel;

        int index;

        public void Configure(TMP_Text title, TMP_Text body, TMP_Text step, Button back, Button next, TMP_Text nextText,
            UIPanel ownerPanel)
        {
            titleLabel = title;
            bodyLabel = body;
            stepLabel = step;
            backButton = back;
            nextButton = next;
            nextLabel = nextText;
            panel = ownerPanel;
        }

        void Awake()
        {
            backButton.onClick.AddListener(Back);
            nextButton.onClick.AddListener(Next);
            if (panel != null) panel.onOpened.AddListener(Restart);
        }

        void OnEnable() => Show();

        public void Restart()
        {
            index = 0;
            Show();
        }

        void Next()
        {
            if (index >= steps.Length - 1)
            {
                if (panel != null) panel.Close();
                return;
            }
            index++;
            Show();
        }

        void Back()
        {
            if (index == 0) return;
            index--;
            Show();
        }

        void Show()
        {
            if (steps == null || steps.Length == 0) return;
            index = Mathf.Clamp(index, 0, steps.Length - 1);
            titleLabel.text = steps[index].title;
            bodyLabel.text = steps[index].body;
            stepLabel.text = $"{index + 1} / {steps.Length}";
            backButton.interactable = index > 0;
            nextLabel.text = index == steps.Length - 1 ? "Got it" : "Next";
        }
    }
}
