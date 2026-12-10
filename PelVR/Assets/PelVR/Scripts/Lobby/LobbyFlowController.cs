using System.Collections;
using PelVR.Core;
using PelVR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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

        bool busy;

        void Awake()
        {
            testButton.onClick.AddListener(() => Choose(LearningMode.Test));
            learnAnatomyButton.onClick.AddListener(() => Choose(LearningMode.LearnAnatomy));
            caseSimulationButton.onClick.AddListener(() => Choose(LearningMode.CaseSimulation));
            changeNameButton.onClick.AddListener(OnChangeName);
            nameField.onSubmit.AddListener(OnNameSubmitted);
        }

        IEnumerator Start()
        {
            busy = true;
            namePanel.SetActive(false);
            menuPanel.SetActive(false);
            yield return new WaitForSeconds(startDelaySeconds);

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
