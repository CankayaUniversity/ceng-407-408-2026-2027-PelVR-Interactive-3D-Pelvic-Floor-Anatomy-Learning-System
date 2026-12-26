using System.Collections.Generic;
using PelVR.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.Rooms
{
    public class PatientCase : MonoBehaviour
    {
        [SerializeField] TMP_Text titleText;
        [SerializeField] TMP_Text narrativeText;
        [SerializeField] TMP_Text questionText;
        [SerializeField] TMP_Text feedbackText;
        [SerializeField] Button[] optionButtons;
        [SerializeField] Button continueButton;
        [SerializeField] GameObject patientBubble;
        [SerializeField] TMP_Text patientSpeech;
        [SerializeField] Transform patientBody;
        [SerializeField] ContractionMonitor monitor;
        [SerializeField] string patientName = "Ana Silva";
        [SerializeField] float lateralAngle = 70f;

        static Color OptionColor => PelVR.UI.UITheme.Current != null ? PelVR.UI.UITheme.Current.navyStrong : new Color(0.22f, 0.29f, 0.38f, 1f);
        static Color CorrectColor => PelVR.UI.UITheme.Current != null ? PelVR.UI.UITheme.Current.success : new Color(0.2f, 0.62f, 0.35f, 1f);
        static Color WrongColor => PelVR.UI.UITheme.Current != null ? PelVR.UI.UITheme.Current.error : new Color(0.75f, 0.27f, 0.25f, 1f);
        static readonly Color CorrectText = new Color(0.55f, 0.95f, 0.65f);
        static readonly Color WrongText = new Color(1f, 0.62f, 0.58f);

        class Step
        {
            public string Title;
            public string Narrative;
            public string Patient;
            public string PatientAfter;
            public string Question;
            public string Action;
            public string[] Options;
            public string[] Explanations;
            public int Correct = -1;
            public ContractionMonitor.Profile Profile;
            public ContractionMonitor.Profile ProfileAfter;
            public bool? Lateral;
            public bool? LateralAfter;
            public bool IsQuestion => Options != null && Options.Length > 0;
        }

        readonly List<Step> steps = new List<Step>();
        int current;
        int score;
        int questionCount;
        bool answered;
        bool firstTry;
        bool lateral;
        float startTime;

        void Start()
        {
            BuildSteps();
            for (int i = 0; i < optionButtons.Length; i++)
            {
                int index = i;
                optionButtons[i].onClick.AddListener(() => Choose(index));
            }
            continueButton.onClick.AddListener(Next);
            Restart();
        }

        void Update()
        {
            if (patientBody == null)
                return;
            var target = Quaternion.Euler(lateral ? lateralAngle : 0f, 0f, 0f);
            patientBody.localRotation = Quaternion.Slerp(patientBody.localRotation, target, Time.deltaTime * 2.5f);
        }

        void Restart()
        {
            score = 0;
            startTime = Time.time;
            lateral = false;
            if (monitor != null)
                monitor.SetConnected(false);
            Show(0);
        }

        void Next()
        {
            if (current >= steps.Count - 1)
                Restart();
            else
                Show(current + 1);
        }

        void Show(int index)
        {
            current = index;
            var step = steps[index];
            answered = false;
            firstTry = true;

            if (index == steps.Count - 1)
                step.Narrative = Summary();

            titleText.text = step.Title;
            narrativeText.text = step.Narrative;
            feedbackText.text = string.Empty;
            Say(step.Patient);

            if (step.Profile != null && monitor != null)
            {
                monitor.SetProfile(step.Profile);
                monitor.SetConnected(true);
            }
            if (step.Lateral.HasValue)
                lateral = step.Lateral.Value;

            bool question = step.IsQuestion;
            questionText.text = question ? step.Question : string.Empty;
            for (int i = 0; i < optionButtons.Length; i++)
            {
                bool visible = question && i < step.Options.Length;
                var button = optionButtons[i];
                button.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                button.interactable = true;
                button.image.color = OptionColor;
                button.GetComponentInChildren<TMP_Text>().text = step.Options[i];
            }

            continueButton.gameObject.SetActive(!question);
            SetContinueLabel(question ? "Continue" : step.Action);
        }

        void Choose(int index)
        {
            var step = steps[current];
            if (answered || !step.IsQuestion)
                return;

            if (index == step.Correct)
            {
                answered = true;
                if (firstTry)
                    score++;
                optionButtons[index].image.color = CorrectColor;
                feedbackText.color = CorrectText;
                feedbackText.text = step.Explanations[index];

                if (step.ProfileAfter != null && monitor != null)
                    monitor.SetProfile(step.ProfileAfter);
                if (step.LateralAfter.HasValue)
                    lateral = step.LateralAfter.Value;
                if (!string.IsNullOrEmpty(step.PatientAfter))
                    Say(step.PatientAfter);

                SetContinueLabel("Continue");
                continueButton.gameObject.SetActive(true);
            }
            else
            {
                firstTry = false;
                optionButtons[index].image.color = WrongColor;
                optionButtons[index].interactable = false;
                feedbackText.color = WrongText;
                feedbackText.text = step.Explanations[index] + "\nTry again.";
            }
        }

        void Say(string line)
        {
            bool has = !string.IsNullOrEmpty(line);
            if (patientBubble != null)
                patientBubble.SetActive(has);
            if (patientSpeech != null)
                patientSpeech.text = has ? line : string.Empty;
        }

        void SetContinueLabel(string label)
        {
            var text = continueButton.GetComponentInChildren<TMP_Text>();
            if (text != null)
                text.text = label;
        }

        string Summary()
        {
            float seconds = Time.time - startTime;
            int minutes = Mathf.FloorToInt(seconds / 60f);
            int rest = Mathf.FloorToInt(seconds % 60f);
            return $"You answered <b>{score} of {questionCount}</b> questions correctly on the first try.\n" +
                   $"Time: <b>{minutes:00}:{rest:00}</b>\n\n" +
                   "Topics: uterine contractility, cervical effacement and dilatation, aortocaval compression, pelvic movements in labour.";
        }

        void BuildSteps()
        {
            var state = GameState.Instance;
            string nurse = state.HasName ? state.PlayerName : "nurse";

            var normal = new ContractionMonitor.Profile(10f, 40f, 3f, 50f, 84, 118, 74);
            var tachysystole = new ContractionMonitor.Profile(11f, 45f, 6f, 50f, 96, 124, 80);
            var supine = new ContractionMonitor.Profile(11f, 45f, 6f, 50f, 110, 94, 56);
            var recovered = new ContractionMonitor.Profile(10f, 42f, 4f, 50f, 88, 116, 72);
            var expulsive = new ContractionMonitor.Profile(12f, 50f, 4f, 60f, 98, 126, 80);

            steps.Clear();

            steps.Add(new Step
            {
                Title = "New patient",
                Narrative = $"<b>{patientName}</b>, 28, first pregnancy (G1 P0), 39 weeks.\n" +
                            "Painful contractions started this morning. She has just been brought to the treatment room.",
                Patient = $"Hello {nurse}... the pains started this morning and now they come every few minutes.",
                Action = "Connect the tocodynamometer"
            });

            steps.Add(new Step
            {
                Title = "Assess the contractions",
                Narrative = "The external tocodynamometer is now recording. Watch a few contractions on the monitor.",
                Patient = "Here comes another one...",
                Profile = normal,
                Question = "How do you interpret her uterine activity?",
                Options = new[] { "Normal labour contractions", "Braxton Hicks contractions", "Tachysystole", "Hypotonia" },
                Correct = 0,
                Explanations = new[]
                {
                    "Correct. Tonus 8-12 mmHg, peaks above 25 mmHg and 2-5 contractions in 10 minutes is a normal labour pattern.",
                    "No. Braxton Hicks contractions are weak (10-20 mmHg) and irregular. Hers reach 40 mmHg regularly.",
                    "No. Tachysystole means more than 5 contractions in 10 minutes. She has 3.",
                    "No. Hypotonia means a resting tone below 8 mmHg. Her tonus is 10 mmHg."
                }
            });

            steps.Add(new Step
            {
                Title = "Examine the cervix",
                Narrative = "You perform a vaginal examination.\nThe cervix is <b>80% effaced</b> and <b>3 cm dilated</b>.",
                Patient = "Is everything all right? How far along am I?",
                Question = "This is her first labour. How do effacement and dilatation usually progress?",
                Options = new[] { "Effacement first, then dilatation", "Dilatation first, then effacement", "Both at the same time", "Nothing changes until the pushing stage" },
                Correct = 0,
                Explanations = new[]
                {
                    "Correct. In a primipara the cervix usually effaces first and then dilates to 10 cm. In a multipara both happen together.",
                    "No. In a first labour the cervix shortens (effaces) before it opens.",
                    "That is typical of a multipara. In a first labour the cervix usually effaces first.",
                    "No. Effacement and dilatation happen during the first stage, before the pushing stage."
                }
            });

            steps.Add(new Step
            {
                Title = "Two hours later",
                Narrative = "The contractions have become much more frequent. Look at the monitor again.",
                Patient = "They don't stop! I can't rest between them!",
                Profile = tachysystole,
                Question = "What does the monitor show now?",
                Options = new[] { "Normal labour pattern", "Tachysystole", "Hypersystole", "Hypotonia" },
                Correct = 1,
                Explanations = new[]
                {
                    "No. Count the contractions: there are 6 in 10 minutes, more than the normal 2-5.",
                    "Correct. More than 5 contractions in 10 minutes is tachysystole.",
                    "No. Hypersystole means peaks above 50 mmHg. Her peaks are about 45 mmHg.",
                    "No. Hypotonia means a resting tone below 8 mmHg. Her tonus is 11 mmHg."
                }
            });

            steps.Add(new Step
            {
                Title = "Think about the baby",
                Narrative = "During every contraction the uterine muscle squeezes the blood vessels that supply the placenta.",
                Patient = "Is my baby okay?",
                Question = "Why is tachysystole a concern for the baby?",
                Options = new[] { "Less time for placental blood flow between contractions", "The pelvis cannot widen", "The cervix closes again", "It has no effect on the baby" },
                Correct = 0,
                Explanations = new[]
                {
                    "Correct. Placental perfusion falls during each contraction and the cord can be compressed. Short rests between contractions mean less oxygen for the baby.",
                    "No. Contraction frequency does not change pelvic size. The risk is reduced placental perfusion.",
                    "No. The cervix does not close because of frequent contractions. The risk is reduced placental perfusion.",
                    "No. Without enough rest between contractions the baby gets less oxygen."
                }
            });

            steps.Add(new Step
            {
                Title = "She feels unwell",
                Narrative = "She is lying flat on her back. Her heart rate has risen and her blood pressure has dropped.",
                Patient = "I feel dizzy and sick lying like this...",
                PatientAfter = "Oh... that's much better, thank you.",
                Profile = supine,
                Lateral = false,
                Question = "What do you do first?",
                Options = new[] { "Turn her onto her left side", "Keep her flat on her back", "Ask her to start pushing", "Raise the head of the bed and keep her supine" },
                Correct = 0,
                ProfileAfter = recovered,
                LateralAfter = true,
                Explanations = new[]
                {
                    "Correct. On her back the heavy uterus presses on the aorta and the inferior vena cava. Turning her to the left side relieves the pressure and restores blood flow to her and the baby.",
                    "No. On her back the uterus compresses the aorta and the inferior vena cava. That is why she feels dizzy.",
                    "No. She is not fully dilated yet, and pushing does not relieve the pressure on her vessels.",
                    "No. She is still supine, so the uterus keeps pressing on the aorta and the inferior vena cava."
                }
            });

            steps.Add(new Step
            {
                Title = "Pushing stage",
                Narrative = "The cervix is now <b>fully dilated (10 cm)</b>. The expulsive stage begins and contractions reach about 50 mmHg.",
                Patient = "I feel a strong urge to push!",
                Profile = expulsive,
                Question = "Which pelvic movement widens the pelvic outlet for the birth?",
                Options = new[] { "Nutation", "Counternutation", "Closing of the pubic symphysis", "None, the pelvis is rigid" },
                Correct = 0,
                Explanations = new[]
                {
                    "Correct. In nutation the sacral promontory tips forward and the coccyx moves back, so the outlet widens. This matters in the expulsive stage.",
                    "No. Counternutation widens the inlet but narrows the outlet. It helps early in labour, not now.",
                    "No. The pubic symphysis loosens and widens in labour, it does not close.",
                    "No. The sacroiliac joints and the symphysis loosen in pregnancy and let the pelvis move."
                }
            });

            steps.Add(new Step
            {
                Title = "Case complete",
                Patient = $"Thank you for taking care of me, {nurse}.",
                Action = "Restart case"
            });

            questionCount = 0;
            foreach (var step in steps)
                if (step.IsQuestion)
                    questionCount++;
        }
    }
}
