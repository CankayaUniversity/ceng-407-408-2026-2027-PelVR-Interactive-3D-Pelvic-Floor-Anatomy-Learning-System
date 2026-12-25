using System.Collections.Generic;
using System.Text;
using PelVR.Anatomy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>
    /// Assessment Room flow: intro, then "find the structure" questions (one answer each, no hints, names or
    /// info cards), then placing the pelvic floor muscles, then a scored results screen with every item reviewed.
    /// Best and last scores are kept on the headset only (PlayerPrefs); nothing is sent anywhere.
    /// </summary>
    public class AssessmentController : MonoBehaviour
    {
        const string BestKey = "PelVR.Assessment.Best";
        const string LastKey = "PelVR.Assessment.Last";

        enum View { Intro, Find, Place, Results }

        [SerializeField] GameObject introView, findView, placeView, resultsView;
        [SerializeField] TMP_Text introText, recordText, scoreText, reviewText;
        [SerializeField] Button startButton, retryButton;
        [SerializeField] IdentifyActivity identify;
        [SerializeField] PlacementActivity placement;
        [SerializeField] int findQuestions = 8;
        [SerializeField] string placementLayer = "pelvic_floor";
        [SerializeField] Color correctColor = new Color(0.36f, 0.75f, 0.54f);
        [SerializeField] Color wrongColor = new Color(0.88f, 0.42f, 0.42f);

        readonly List<ActivityItemResult> results = new List<ActivityItemResult>();
        View view;

        public static int BestScore => PlayerPrefs.GetInt(BestKey, -1);
        public static int LastScore => PlayerPrefs.GetInt(LastKey, -1);

        public void Configure(GameObject intro, GameObject find, GameObject place, GameObject resultsGo,
            TMP_Text introLabel, TMP_Text recordLabel, TMP_Text scoreLabel, TMP_Text reviewLabel,
            Button start, Button retry, IdentifyActivity identifyActivity, PlacementActivity placementActivity)
        {
            introView = intro;
            findView = find;
            placeView = place;
            resultsView = resultsGo;
            introText = introLabel;
            recordText = recordLabel;
            scoreText = scoreLabel;
            reviewText = reviewLabel;
            startButton = start;
            retryButton = retry;
            identify = identifyActivity;
            placement = placementActivity;
        }

        void Awake()
        {
            if (startButton != null) startButton.onClick.AddListener(Begin);
            if (retryButton != null) retryButton.onClick.AddListener(Begin);
            if (identify != null) identify.Finished += OnFindFinished;
            if (placement != null) placement.Finished += OnPlaceFinished;
        }

        void OnEnable() => PelVREvents.OnLanguageChanged += OnLanguageChanged;
        void OnDisable() => PelVREvents.OnLanguageChanged -= OnLanguageChanged;

        void Start()
        {
            // No info cards anywhere in the assessment room.
            AnatomyInfoPanel.Suppressed = true;
            SetView(View.Intro);
        }

        void OnDestroy()
        {
            if (ActivityMode.Active) ActivityMode.Exit();
            AnatomyInfoPanel.Suppressed = false;
        }

        int FindCount => Mathf.Min(findQuestions, ActivityMode.AvailableIds().Count);
        int PlaceCount => ActivityMode.AvailableIds(placementLayer).Count;

        public void Begin()
        {
            results.Clear();
            ActivityMode.Enter(hideNames: true);
            var ids = ActivityMode.AvailableIds();
            ActivityMode.Shuffle(ids);
            if (ids.Count > findQuestions) ids.RemoveRange(findQuestions, ids.Count - findQuestions);
            if (ids.Count == 0)
            {
                StartPlacement();
                return;
            }
            SetView(View.Find);
            identify.Begin(ids, practiceMode: false);
        }

        void OnFindFinished(IReadOnlyList<ActivityItemResult> items)
        {
            if (view != View.Find) return;
            results.AddRange(items);
            StartPlacement();
        }

        void StartPlacement()
        {
            SetView(View.Place);
            if (!placement.Begin(ActivityMode.AvailableIds(placementLayer), practiceMode: false)) ShowResults();
        }

        void OnPlaceFinished(IReadOnlyList<ActivityItemResult> items)
        {
            if (view != View.Place) return;
            results.AddRange(items);
            ShowResults();
        }

        void ShowResults()
        {
            ActivityMode.Exit(keepInfoSuppressed: true);
            if (results.Count > 0)
            {
                int percent = Mathf.RoundToInt(100f * CorrectCount() / results.Count);
                PlayerPrefs.SetInt(LastKey, percent);
                if (percent > BestScore) PlayerPrefs.SetInt(BestKey, percent);
                PlayerPrefs.Save();
            }
            UIAudio.Play(UISound.Success);
            SetView(View.Results);
        }

        int CorrectCount()
        {
            int n = 0;
            foreach (var r in results) if (r.correct) n++;
            return n;
        }

        void SetView(View next)
        {
            view = next;
            introView.SetActive(next == View.Intro);
            findView.SetActive(next == View.Find);
            placeView.SetActive(next == View.Place);
            resultsView.SetActive(next == View.Results);
            Refresh();
        }

        void OnLanguageChanged(Lang _) => Refresh();

        void Refresh()
        {
            if (view == View.Intro)
            {
                bool hasModel = AnatomySelection.Structures.Count > 0;
                introText.text = hasModel
                    ? string.Format(LabStrings.Get("assess.intro"), FindCount, PlaceCount) + "\n\n" +
                      LabStrings.Get("assess.draft") + " " + LabStrings.Get("assess.local")
                    : LabStrings.Get("assess.empty");
                if (startButton != null) startButton.interactable = hasModel;
                recordText.text = BestScore >= 0 ? string.Format(LabStrings.Get("assess.best"), BestScore, LastScore) : string.Empty;
            }
            else if (view == View.Results)
            {
                int correct = CorrectCount(), total = results.Count;
                int percent = total == 0 ? 0 : Mathf.RoundToInt(100f * correct / total);
                scoreText.text = string.Format(LabStrings.Get("assess.score"), correct, total, percent);
                reviewText.text = BuildReview();
            }
        }

        string BuildReview()
        {
            var sb = new StringBuilder();
            string right = ColorUtility.ToHtmlStringRGB(correctColor), wrong = ColorUtility.ToHtmlStringRGB(wrongColor);
            foreach (var r in results)
            {
                sb.Append("<color=#").Append(r.correct ? right : wrong).Append("><b>")
                  .Append(LabStrings.Get(r.correct ? "assess.right" : "assess.wrongword")).Append("</b></color><pos=22%>"); // names line up after Correct/Wrong
                string name = ActivityMode.Name(r.targetId);
                if (r.kind == ActivityItemResult.Kind.Find)
                {
                    sb.Append(string.Format(LabStrings.Get("assess.item.find"), name));
                    if (!r.correct) sb.Append("  <alpha=#99>(").Append(string.Format(LabStrings.Get("assess.item.chose"), ActivityMode.Name(r.answeredId))).Append(")<alpha=#FF>");
                }
                else
                {
                    sb.Append(string.Format(LabStrings.Get("assess.item.place"), name));
                    if (!r.answered) sb.Append("  <alpha=#99>(").Append(LabStrings.Get("assess.item.notmoved")).Append(")<alpha=#FF>");
                }
                sb.Append('\n');
            }
            return sb.ToString().TrimEnd();
        }
    }
}
