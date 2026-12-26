using System;
using System.Collections;
using System.Collections.Generic;
using PelVR.Anatomy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>
    /// "Find the structure": names a structure and waits for the student to click it on the model.
    /// Practice: wrong clicks are explained, the hint button highlights the answer, and the question repeats
    /// until it is found. Assessment: one answer per question, no feedback until the results.
    /// </summary>
    public class IdentifyActivity : MonoBehaviour
    {
        [SerializeField] TMP_Text progressText;
        [SerializeField] TMP_Text promptText;
        [SerializeField] TMP_Text feedbackText;
        [SerializeField] Button hintButton;
        [SerializeField] Color correctColor = new Color(0.36f, 0.75f, 0.54f);
        [SerializeField] Color wrongColor = new Color(0.88f, 0.42f, 0.42f);
        [SerializeField] Color neutralColor = new Color(0.62f, 0.82f, 0.88f);

        readonly List<string> questions = new List<string>();
        readonly List<ActivityItemResult> results = new List<ActivityItemResult>();
        int index;
        bool practice, waiting, firstTry, finished;
        string feedbackKey;
        object[] feedbackArgs;
        Color feedbackColor;
        int firstTryCount;

        public event Action<IReadOnlyList<ActivityItemResult>> Finished;
        public IReadOnlyList<ActivityItemResult> Results => results;
        public string CurrentTarget => index < questions.Count ? questions[index] : string.Empty;

        public void Configure(TMP_Text progress, TMP_Text prompt, TMP_Text feedback, Button hint)
        {
            progressText = progress;
            promptText = prompt;
            feedbackText = feedback;
            hintButton = hint;
        }

        void Awake()
        {
            if (hintButton != null) hintButton.onClick.AddListener(ShowHint);
        }

        void OnEnable() => PelVREvents.OnLanguageChanged += OnLanguageChanged;

        void OnDisable()
        {
            PelVREvents.OnLanguageChanged -= OnLanguageChanged;
            Unsubscribe();
            StopAllCoroutines();
        }

        public void Begin(IList<string> ids, bool practiceMode)
        {
            questions.Clear();
            questions.AddRange(ids);
            results.Clear();
            practice = practiceMode;
            index = 0;
            firstTryCount = 0;
            finished = false;
            if (hintButton != null) hintButton.gameObject.SetActive(practice);
            Unsubscribe();
            if (AnatomySelection.Instance != null) AnatomySelection.Instance.Clicked += OnClicked;
            AskCurrent();
        }

        void Unsubscribe()
        {
            if (AnatomySelection.Instance != null) AnatomySelection.Instance.Clicked -= OnClicked;
        }

        void AskCurrent()
        {
            AnatomySelection.Instance?.ClearHints();
            if (index >= questions.Count)
            {
                Finish();
                return;
            }
            waiting = true;
            firstTry = true;
            SetFeedback(practice ? "find.instructions" : null, neutralColor);
            if (hintButton != null) hintButton.interactable = true;
            Refresh();
        }

        void OnClicked(string id)
        {
            if (!waiting || finished) return;
            string target = questions[index];
            bool correct = id == target;
            var selection = AnatomySelection.Instance;

            if (!practice)
            {
                results.Add(new ActivityItemResult
                    { kind = ActivityItemResult.Kind.Find, targetId = target, answeredId = id, answered = true, correct = correct });
                waiting = false;
                UIAudio.Play(UISound.Click);
                SetFeedback("find.recorded", neutralColor);
                StartCoroutine(Advance(0.5f));
                return;
            }

            if (correct)
            {
                waiting = false;
                if (firstTry) firstTryCount++;
                results.Add(new ActivityItemResult
                    { kind = ActivityItemResult.Kind.Find, targetId = target, answeredId = id, answered = true, correct = firstTry });
                selection?.Flash(id, true);
                UIAudio.Play(UISound.Success);
                SetFeedback("find.correct", correctColor);
                if (hintButton != null) hintButton.interactable = false;
                StartCoroutine(Advance(1.3f));
            }
            else
            {
                firstTry = false;
                selection?.Flash(id, false);
                UIAudio.Play(UISound.Error);
                SetFeedback("find.wrong", wrongColor, id);
            }
        }

        void ShowHint()
        {
            if (!practice || !waiting) return;
            firstTry = false;
            AnatomySelection.Instance?.SetHints(new[] { questions[index] });
            SetFeedback("find.hinted", neutralColor);
        }

        IEnumerator Advance(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            index++;
            AskCurrent();
        }

        void Finish()
        {
            finished = true;
            waiting = false;
            Unsubscribe();
            if (hintButton != null) hintButton.gameObject.SetActive(false);
            if (practice) SetFeedback("find.done", correctColor, firstTryCount, questions.Count);
            Refresh();
            Finished?.Invoke(results);
        }

        void SetFeedback(string key, Color color, params object[] args)
        {
            feedbackKey = key;
            feedbackArgs = args;
            feedbackColor = color;
            Refresh();
        }

        void OnLanguageChanged(Lang _) => Refresh();

        void Refresh()
        {
            int total = questions.Count;
            if (progressText != null)
                progressText.text = total == 0 ? string.Empty
                    : string.Format(LabStrings.Get("find.progress"), Mathf.Min(index + 1, total), total);
            if (promptText != null)
                promptText.text = finished || index >= total ? string.Empty
                    : string.Format(LabStrings.Get("find.prompt"), ActivityMode.Name(questions[index]));
            if (feedbackText != null)
            {
                feedbackText.color = feedbackColor;
                if (string.IsNullOrEmpty(feedbackKey)) feedbackText.text = string.Empty;
                else
                {
                    // Structure ids in the arguments are shown by name in the current language.
                    var args = new object[feedbackArgs?.Length ?? 0];
                    for (int i = 0; i < args.Length; i++)
                        args[i] = feedbackArgs[i] is string s ? ActivityMode.Name(s) : feedbackArgs[i];
                    feedbackText.text = string.Format(LabStrings.Get(feedbackKey), args);
                }
            }
        }
    }
}
