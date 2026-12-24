using System;
using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace PelVR.UI
{
    public class AssistantPanelController : MonoBehaviour
    {
        public const string PanelId = "AIAssistant";

        [SerializeField] TMP_InputField questionField;
        [SerializeField] Button askButton;
        [SerializeField] TMP_Text questionEcho;
        [SerializeField] TMP_Text answerText;
        [SerializeField] TMP_Text statusText;
        [SerializeField] string serverUrl = "http://127.0.0.1:8000/ask";
        [SerializeField] string profile = "light";
        [SerializeField] int topK = 4;
        [SerializeField] int timeoutSeconds = 90;

        [SerializeField] string idleStatus = "Ask anything about the pelvis and pelvic floor.";
        [SerializeField] string thinkingStatus = "Thinking...";
        [SerializeField] string emptyQuestionStatus = "Type a question first.";
        [SerializeField] string offlineAnswer = "The AI assistant is not connected yet. Start the PelVR AI server on this computer and ask again.";

        Coroutine request;

        [Serializable]
        class QuestionRequest
        {
            public string question;
            public int top_k;
            public string profile;
        }

        [Serializable]
        class AnswerResponse
        {
            public string answer;
            public string[] sources;
            public string model_used;
        }

        public void Configure(TMP_InputField newQuestionField, Button newAskButton, TMP_Text newQuestionEcho,
            TMP_Text newAnswerText, TMP_Text newStatusText)
        {
            questionField = newQuestionField;
            askButton = newAskButton;
            questionEcho = newQuestionEcho;
            answerText = newAnswerText;
            statusText = newStatusText;
        }

        void Awake()
        {
            if (askButton != null) askButton.onClick.AddListener(Ask);
            if (questionField != null) questionField.onSubmit.AddListener(_ => Ask());
            SetStatus(idleStatus);
        }

        public void Ask()
        {
            if (request != null) return;
            string question = questionField != null ? questionField.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(question))
            {
                SetStatus(emptyQuestionStatus);
                return;
            }
            request = StartCoroutine(Send(question));
        }

        IEnumerator Send(string question)
        {
            if (questionEcho != null) questionEcho.text = question;
            if (answerText != null) answerText.text = string.Empty;
            if (questionField != null) questionField.text = string.Empty;
            SetStatus(thinkingStatus);
            if (askButton != null) askButton.interactable = false;

            var body = JsonUtility.ToJson(new QuestionRequest { question = question, top_k = topK, profile = profile });
            using (var web = new UnityWebRequest(serverUrl, UnityWebRequest.kHttpVerbPOST))
            {
                web.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                web.downloadHandler = new DownloadHandlerBuffer();
                web.SetRequestHeader("Content-Type", "application/json");
                web.timeout = timeoutSeconds;
                yield return web.SendWebRequest();

                if (web.result == UnityWebRequest.Result.Success)
                    ShowAnswer(web.downloadHandler.text);
                else
                {
                    if (answerText != null) answerText.text = offlineAnswer;
                    SetStatus(string.Empty);
                }
            }

            if (askButton != null) askButton.interactable = true;
            request = null;
        }

        void ShowAnswer(string json)
        {
            AnswerResponse response = null;
            try { response = JsonUtility.FromJson<AnswerResponse>(json); }
            catch (ArgumentException) { }

            if (response == null || string.IsNullOrEmpty(response.answer))
            {
                if (answerText != null) answerText.text = offlineAnswer;
                SetStatus(string.Empty);
                return;
            }

            if (answerText != null) answerText.text = response.answer;
            SetStatus(response.sources != null && response.sources.Length > 0
                ? "Sources: " + string.Join(", ", response.sources)
                : string.Empty);
        }

        void SetStatus(string text)
        {
            if (statusText != null) statusText.text = text;
        }
    }
}
