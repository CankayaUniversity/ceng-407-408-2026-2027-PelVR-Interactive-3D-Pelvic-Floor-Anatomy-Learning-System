using System;
using System.Collections.Generic;
using PelVR.Anatomy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>
    /// "Place the muscles": the chosen structures are lifted onto a tray and dragged back into the model.
    /// Practice: targets are marked, correct drops snap and lock, wrong drops are explained.
    /// Assessment: no markers or feedback; the Check button scores every piece where it lies.
    /// </summary>
    public class PlacementActivity : MonoBehaviour
    {
        [SerializeField] TMP_Text instructionsText;
        [SerializeField] TMP_Text statusText;
        [SerializeField] TMP_Text feedbackText;
        [SerializeField] Button actionButton;
        [SerializeField] TMP_Text actionLabel;
        [SerializeField] Color correctColor = new Color(0.36f, 0.75f, 0.54f);
        [SerializeField] Color wrongColor = new Color(0.88f, 0.42f, 0.42f);

        readonly List<string> ids = new List<string>();
        readonly List<ActivityItemResult> results = new List<ActivityItemResult>();
        bool practice, finished, running;
        string feedbackKey, feedbackId;
        Color feedbackColor;

        public event Action<IReadOnlyList<ActivityItemResult>> Finished;

        public void Configure(TMP_Text instructions, TMP_Text status, TMP_Text feedback, Button action, TMP_Text actionText)
        {
            instructionsText = instructions;
            statusText = status;
            feedbackText = feedback;
            actionButton = action;
            actionLabel = actionText;
        }

        void Awake()
        {
            if (actionButton != null) actionButton.onClick.AddListener(OnAction);
        }

        void OnEnable() => PelVREvents.OnLanguageChanged += OnLanguageChanged;

        void OnDisable()
        {
            PelVREvents.OnLanguageChanged -= OnLanguageChanged;
            Stop();
        }

        /// <returns>False when the model has none of these structures.</returns>
        public bool Begin(IList<string> structureIds, bool practiceMode)
        {
            Stop();
            ids.Clear();
            ids.AddRange(structureIds);
            results.Clear();
            practice = practiceMode;
            finished = false;
            feedbackKey = null;

            var placement = AnatomyPlacement.Instance;
            running = placement != null && ids.Count > 0 && placement.Begin(ids, snapCorrectDrops: practice, showTargets: practice);
            if (running) placement.Dropped += OnDropped;
            else
            {
                feedbackKey = "place.none";
                feedbackColor = wrongColor;
            }
            if (actionButton != null) actionButton.gameObject.SetActive(running);
            Refresh();
            return running;
        }

        /// <summary>Ends the session and puts every piece back in the model.</summary>
        public void Stop()
        {
            var placement = AnatomyPlacement.Instance;
            if (placement != null)
            {
                placement.Dropped -= OnDropped;
                if (running) placement.End();
            }
            running = false;
        }

        void OnDropped(string id, bool correct)
        {
            if (finished) return;
            if (!practice)
            {
                Refresh(); // only the "moved" count changes; no feedback during assessment
                return;
            }
            var selection = AnatomySelection.Instance;
            selection?.Flash(id, correct);
            UIAudio.Play(correct ? UISound.Success : UISound.Error);
            feedbackKey = correct ? "place.correct" : "place.wrong";
            feedbackId = id;
            feedbackColor = correct ? correctColor : wrongColor;

            if (AnatomyPlacement.Instance.CountLocked() == ids.Count)
            {
                finished = true;
                feedbackKey = "place.done";
                feedbackColor = correctColor;
                if (actionButton != null) actionButton.gameObject.SetActive(false);
                foreach (var target in ids)
                    results.Add(new ActivityItemResult
                        { kind = ActivityItemResult.Kind.Place, targetId = target, answered = true, correct = true });
                Refresh();
                Finished?.Invoke(results);
                return;
            }
            Refresh();
        }

        void OnAction()
        {
            var placement = AnatomyPlacement.Instance;
            if (!running || finished || placement == null) return;
            if (practice)
            {
                placement.ReturnUnlockedToTray();
                feedbackKey = null;
                Refresh();
                return;
            }

            // Assessment: score every piece where it lies now.
            finished = true;
            foreach (var target in ids)
                results.Add(new ActivityItemResult
                {
                    kind = ActivityItemResult.Kind.Place, targetId = target,
                    answered = placement.HasMoved(target), correct = placement.HasMoved(target) && placement.IsCorrect(target)
                });
            Stop();
            Finished?.Invoke(results);
        }

        void OnLanguageChanged(Lang _) => Refresh();

        void Refresh()
        {
            var placement = AnatomyPlacement.Instance;
            if (instructionsText != null)
                instructionsText.text = LabStrings.Get(practice ? "place.instructions" : "place.instructions.assess");
            if (statusText != null)
            {
                int done = placement == null || !running ? 0 : practice ? placement.CountLocked() : placement.CountMoved();
                statusText.text = running ? string.Format(LabStrings.Get("place.status"), done, ids.Count) : string.Empty;
            }
            if (actionLabel != null) actionLabel.text = LabStrings.Get(practice ? "place.reset" : "place.check");
            if (feedbackText != null)
            {
                feedbackText.color = feedbackColor;
                feedbackText.text = string.IsNullOrEmpty(feedbackKey) ? string.Empty
                    : string.Format(LabStrings.Get(feedbackKey), ActivityMode.Name(feedbackId));
            }
        }
    }
}
