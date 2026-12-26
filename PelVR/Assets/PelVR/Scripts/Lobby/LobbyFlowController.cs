using System.Collections;
using System.Linq;
using PelVR.Core;
using PelVR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace PelVR.Lobby
{
    public class LobbyFlowController : MonoBehaviour
    {
        [Header("Scene references")]
        [SerializeField] ReceptionistAvatar receptionist;
        [SerializeField] GameObject namePanel;
        [Tooltip("Name field; selecting it opens the scene's VirtualKeyboard, whose Done key submits the name.")]
        [SerializeField] TMP_InputField nameField;
        [SerializeField] GameObject menuPanel;
        [SerializeField] TMP_Text menuTitle;
        [SerializeField] Button testButton;
        [SerializeField] Button learnAnatomyButton;
        [SerializeField] Button caseSimulationButton;
        [SerializeField] Button changeNameButton;

        [Header("Dialogue: {name} = student's name, {receptionist} = avatar's name")]
        [SerializeField, TextArea] string greetingLine = "Hello, and welcome to the PelVR Teaching Hospital! I'm {receptionist}, and I'll be helping you today.";
        [SerializeField, TextArea] string askNameLine = "Before we start, what's your name?";
        [SerializeField, TextArea] string emptyNameLine = "Sorry, I didn't catch that. Could you type your name?";
        [SerializeField, TextArea] string niceToMeetYouLine = "Nice to meet you, {name}! What would you like to do today?";
        [SerializeField, TextArea] string welcomeBackLine = "Welcome back, {name}! Where would you like to go next?";
        [SerializeField, TextArea] string menuTitleText = "What would you like to do, {name}?";
        [SerializeField, TextArea] string testChosenLine = "Good luck, {name}! The exam room is ready for you.";
        [SerializeField, TextArea] string learnChosenLine = "Great choice, {name}. Let's go to the anatomy lab.";
        [SerializeField, TextArea] string caseChosenLine = "A patient is waiting in the treatment room. Follow me, {name}.";

        [SerializeField] float startDelaySeconds = 1f;

        [SerializeField] Transform navBar;
        [SerializeField] float navBarNameY = 60f;
        [SerializeField] float navBarMenuY = -385f;

        bool busy;

        void Awake()
        {
            testButton.onClick.AddListener(() => Choose(LearningMode.Test));
            learnAnatomyButton.onClick.AddListener(() => Choose(LearningMode.LearnAnatomy));
            caseSimulationButton.onClick.AddListener(() => Choose(LearningMode.CaseSimulation));
            changeNameButton.onClick.AddListener(OnChangeName);
            nameField.onSubmit.AddListener(OnNameSubmitted);
            if (navBar == null)
            {
                var bar = GameObject.Find("RoomNavBar");
                if (bar != null) navBar = bar.transform;
            }
            if (navBar != null && navBar.TryGetComponent<HideWhileTyping>(out var hide)) hide.enabled = false;
        }

        IEnumerator Start()
        {
            busy = true;
            namePanel.SetActive(false);
            menuPanel.SetActive(false);
            bool showGuide = string.IsNullOrEmpty(SceneLoader.PreviousScene) || SceneLoader.PreviousScene == SceneNames.MainMenu;
            var guide = FindAnyObjectByType<OnboardingGuide>(FindObjectsInactive.Include);
            if (guide != null) guide.gameObject.SetActive(false);
            yield return new WaitForSeconds(startDelaySeconds);

            if (guide != null && showGuide)
                yield return RunGuide(guide);

            if (GameState.Instance.HasName)
            {
                yield return receptionist.Say(Format(welcomeBackLine));
                ShowMenu();
            }
            else
            {
                receptionist.Wave();
                yield return receptionist.Say(Format(greetingLine));
                yield return AskName();
            }
            busy = false;
        }

        IEnumerator AskName()
        {
            menuPanel.SetActive(false);
            nameField.text = string.Empty;
            yield return receptionist.Say(Format(askNameLine));
            namePanel.SetActive(true);
            PlaceNavBar(navBarNameY);
            OpenKeyboard();
        }

        void OnChangeName()
        {
            if (!busy)
                StartCoroutine(Run(AskName()));
        }

        void OnNameSubmitted(string typedName)
        {
            if (!busy)
                StartCoroutine(Run(HandleName(typedName)));
        }

        IEnumerator HandleName(string typedName)
        {
            if (string.IsNullOrWhiteSpace(typedName))
            {
                yield return receptionist.Say(Format(emptyNameLine));
                OpenKeyboard();
                yield break;
            }

            GameState.Instance.SetPlayerName(typedName.Trim());
            namePanel.SetActive(false);
            yield return receptionist.Say(Format(niceToMeetYouLine));
            ShowMenu();
        }

        void Choose(LearningMode mode)
        {
            if (!busy)
                StartCoroutine(Run(GoToRoom(mode)));
        }

        IEnumerator GoToRoom(LearningMode mode)
        {
            SetMenuInteractable(false);
            GameState.Instance.SetMode(mode);

            string line = mode switch
            {
                LearningMode.Test => testChosenLine,
                LearningMode.LearnAnatomy => learnChosenLine,
                _ => caseChosenLine
            };
            yield return receptionist.Say(Format(line));
            SceneLoader.LoadMode(mode);
        }

        void OpenKeyboard()
        {
            var binder = nameField.GetComponent<KeyboardInputBinder>();
            if (binder != null) binder.OpenKeyboard();
        }

        void ShowMenu()
        {
            menuTitle.text = Format(menuTitleText);
            SetMenuInteractable(true);
            menuPanel.SetActive(true);
            PlaceNavBar(navBarMenuY);
        }

        IEnumerator RunGuide(OnboardingGuide guide)
        {
            var head = Camera.main != null ? Camera.main.transform : null;
            if (head == null)
            {
                guide.gameObject.SetActive(true);
                yield break;
            }

            var panel = guide.GetComponent<UIPanel>();
            var close = guide.transform.Find("Header/CloseButton");
            var movers = FindObjectsByType<LocomotionProvider>(FindObjectsSortMode.None).Where(m => m.enabled).ToArray();
            foreach (var mover in movers) mover.enabled = false;
            if (close != null) close.gameObject.SetActive(false);
            if (navBar != null) navBar.gameObject.SetActive(false);

            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();
            panel.Open();
            guide.transform.SetPositionAndRotation(head.position + forward * 1.3f + Vector3.down * 0.1f,
                Quaternion.LookRotation(forward, Vector3.up));
            guide.Restart();

            while (panel.IsOpen) yield return null;

            foreach (var mover in movers) if (mover != null) mover.enabled = true;
            if (close != null) close.gameObject.SetActive(true);
            if (navBar != null) navBar.gameObject.SetActive(true);
        }

        void PlaceNavBar(float y)
        {
            if (navBar == null) return;
            var panel = namePanel.transform;
            navBar.SetPositionAndRotation(panel.TransformPoint(new Vector3(0f, y, -20f)), panel.rotation);
        }

        void SetMenuInteractable(bool interactable)
        {
            testButton.interactable = interactable;
            learnAnatomyButton.interactable = interactable;
            caseSimulationButton.interactable = interactable;
            changeNameButton.interactable = interactable;
        }

        IEnumerator Run(IEnumerator step)
        {
            busy = true;
            yield return step;
            busy = false;
        }

        string Format(string line) => line
            .Replace("{name}", GameState.Instance.PlayerName)
            .Replace("{receptionist}", receptionist.DisplayName);
    }
}
