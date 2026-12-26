using System.Collections.Generic;
using PelVR.Anatomy;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>
    /// Guided learning in the Anatomy Laboratory: an activity menu, guided tours (the team's LearningSequence assets
    /// played by GuidedLearningPanel), "find the structure" practice and "place the muscles" practice.
    /// Lives on an always-active object because the panel itself is deactivated when closed.
    /// While the panel is open, info cards are hidden (the panel takes their place beside the model).
    /// </summary>
    public class GuidedLearningController : MonoBehaviour
    {
        enum View { Menu, Tour, Find, Place }

        [SerializeField] UIPanel panel;
        [SerializeField] GameObject menuView;
        [SerializeField] GameObject tourView;
        [SerializeField] GameObject findView;
        [SerializeField] GameObject placeView;
        [SerializeField] GuidedLearningPanel tour;
        [SerializeField] IdentifyActivity identify;
        [SerializeField] PlacementActivity placement;
        [SerializeField] Button bonyTourButton, floorTourButton, findButton, placeButton;
        [SerializeField] Button[] backButtons;
        [SerializeField] LearningSequence bonySequence, floorSequence;
        [SerializeField] int findQuestions = 6;
        [SerializeField] string placementLayer = "pelvic_floor";

        View view = View.Menu;

        public void Configure(UIPanel guidedPanel, GameObject menu, GameObject tourGo, GameObject findGo, GameObject placeGo,
            GuidedLearningPanel tourPanel, IdentifyActivity identifyActivity, PlacementActivity placementActivity,
            Button bony, Button floor, Button find, Button place, Button[] backs, LearningSequence bonySeq, LearningSequence floorSeq)
        {
            panel = guidedPanel;
            menuView = menu;
            tourView = tourGo;
            findView = findGo;
            placeView = placeGo;
            tour = tourPanel;
            identify = identifyActivity;
            placement = placementActivity;
            bonyTourButton = bony;
            floorTourButton = floor;
            findButton = find;
            placeButton = place;
            backButtons = backs;
            bonySequence = bonySeq;
            floorSequence = floorSeq;
        }

        void Awake()
        {
            Bind(bonyTourButton, () => StartTour(bonySequence));
            Bind(floorTourButton, () => StartTour(floorSequence));
            Bind(findButton, StartFind);
            Bind(placeButton, StartPlace);
            if (backButtons != null) foreach (var b in backButtons) Bind(b, ShowMenu);
            if (bonyTourButton != null) bonyTourButton.gameObject.SetActive(bonySequence != null);
            if (floorTourButton != null) floorTourButton.gameObject.SetActive(floorSequence != null);
        }

        static void Bind(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null) button.onClick.AddListener(action);
        }

        void OnEnable()
        {
            if (panel != null) panel.VisibilityChanged += OnPanelVisibility;
            PelVREvents.OnStepChanged += OnStepChanged;
            PelVREvents.OnSequenceFinished += OnSequenceFinished;
        }

        void OnDisable()
        {
            if (panel != null) panel.VisibilityChanged -= OnPanelVisibility;
            PelVREvents.OnStepChanged -= OnStepChanged;
            PelVREvents.OnSequenceFinished -= OnSequenceFinished;
        }

        void OnPanelVisibility(UIPanel _, bool open)
        {
            if (open)
            {
                AnatomyInfoPanel.Suppressed = true;
                ShowMenu();
            }
            else
            {
                StopActivities();
                ActivityMode.Exit();
            }
        }

        public void ShowMenu()
        {
            StopActivities();
            ActivityMode.Exit(keepInfoSuppressed: panel != null && panel.IsOpen);
            SetView(View.Menu);
        }

        void StartTour(LearningSequence sequence)
        {
            if (sequence == null || sequence.steps == null || sequence.steps.Length == 0) return;
            StopActivities();
            ActivityMode.Enter(hideNames: false);
            SetView(View.Tour);
            tour.StartSequence(sequence);
        }

        void StartFind()
        {
            StopActivities();
            ActivityMode.Enter(hideNames: true);
            SetView(View.Find);
            var ids = ActivityMode.AvailableIds();
            ActivityMode.Shuffle(ids);
            if (ids.Count > findQuestions) ids.RemoveRange(findQuestions, ids.Count - findQuestions);
            identify.Begin(ids, practiceMode: true);
        }

        void StartPlace()
        {
            StopActivities();
            ActivityMode.Enter(hideNames: false);
            SetView(View.Place);
            placement.Begin(ActivityMode.AvailableIds(placementLayer), practiceMode: true);
        }

        void StopActivities()
        {
            if (placement != null) placement.Stop();
            if (identify != null) identify.StopAllCoroutines();
        }

        void SetView(View next)
        {
            view = next;
            if (menuView != null) menuView.SetActive(next == View.Menu);
            if (tourView != null) tourView.SetActive(next == View.Tour);
            if (findView != null) findView.SetActive(next == View.Find);
            if (placeView != null) placeView.SetActive(next == View.Place);
        }

        // Tour steps: focus the step's structure, highlight its companions, isolate a layer when the step asks.
        void OnStepChanged(LearningStep step)
        {
            if (view != View.Tour || step == null) return;
            var selection = AnatomySelection.Instance;
            var layers = AnatomyLayerController.Instance;
            string iso = AnatomyDatabase.NormalizeId(step.isolateLayer);
            if (layers != null)
            {
                if (string.IsNullOrEmpty(iso)) layers.ShowAll();
                else foreach (var layer in layers.Layers) layers.SetVisible(layer, layer == iso);
            }
            if (selection == null) return;
            selection.Select(step.structureId);
            var extra = new List<string>();
            if (step.highlightIds != null) extra.AddRange(step.highlightIds);
            selection.SetHints(extra);
        }

        void OnSequenceFinished(LearningSequence _)
        {
            if (view == View.Tour) ShowMenu();
        }
    }
}
