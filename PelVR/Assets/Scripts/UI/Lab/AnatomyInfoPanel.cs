using System;
using PelVR.Anatomy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.UI
{
    /// <summary>
    /// Fills the structure info card (name, TR/EN/PT/Latin terms, location, function, clinical relevance)
    /// from the AnatomyDatabase when a structure is selected. Lives on an always-active object because the
    /// card's panel is deactivated while closed.
    /// Cards can be turned off by the student (saved) or suppressed by an activity such as assessment.
    /// </summary>
    public class AnatomyInfoPanel : MonoBehaviour
    {
        const string CardsKey = "PelVR.Lab.InfoCards";

        [SerializeField] UIPanel panel;
        [SerializeField] TMP_Text latinName;
        [SerializeField] TMP_Text termTR, termEN, termPT, termLatin;
        [SerializeField] TMP_Text locationBody, functionBody, clinicalBody;
        [SerializeField] GameObject sections;
        [SerializeField] TMP_Text missingNotice;
        [SerializeField] GameObject draftNotice;
        [SerializeField] ScrollRect scroll;

        static bool suppressed;

        public static event Action CardsEnabledChanged;

        public static bool CardsEnabled
        {
            get => PlayerPrefs.GetInt(CardsKey, 1) == 1;
            set
            {
                if (CardsEnabled == value) return;
                PlayerPrefs.SetInt(CardsKey, value ? 1 : 0);
                PlayerPrefs.Save();
                CardsEnabledChanged?.Invoke();
            }
        }

        /// <summary>Set by activities that must hide information, e.g. assessment. Not saved.</summary>
        public static bool Suppressed
        {
            get => suppressed;
            set
            {
                if (suppressed == value) return;
                suppressed = value;
                CardsEnabledChanged?.Invoke();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            suppressed = false;
            CardsEnabledChanged = null;
        }

        public void Configure(UIPanel cardPanel, TMP_Text latin, TMP_Text tr, TMP_Text en, TMP_Text pt, TMP_Text la,
            TMP_Text location, TMP_Text function, TMP_Text clinical, GameObject sectionsRoot, TMP_Text missing,
            GameObject draft, ScrollRect scrollRect)
        {
            panel = cardPanel;
            latinName = latin;
            termTR = tr;
            termEN = en;
            termPT = pt;
            termLatin = la;
            locationBody = location;
            functionBody = function;
            clinicalBody = clinical;
            sections = sectionsRoot;
            missingNotice = missing;
            draftNotice = draft;
            scroll = scrollRect;
        }

        void OnEnable()
        {
            PelVREvents.OnLanguageChanged += OnLanguageChanged;
            CardsEnabledChanged += UpdateVisibility;
        }

        void Start()
        {
            if (AnatomySelection.Instance != null) AnatomySelection.Instance.SelectionChanged += OnSelectionChanged;
        }

        void OnDisable()
        {
            PelVREvents.OnLanguageChanged -= OnLanguageChanged;
            CardsEnabledChanged -= UpdateVisibility;
        }

        void OnDestroy()
        {
            if (AnatomySelection.Instance != null) AnatomySelection.Instance.SelectionChanged -= OnSelectionChanged;
        }

        static string SelectedId => AnatomySelection.Instance != null ? AnatomySelection.Instance.SelectedId : string.Empty;

        void OnSelectionChanged(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                Fill(id);
                if (scroll != null) scroll.verticalNormalizedPosition = 1f;
            }
            UpdateVisibility();
        }

        void OnLanguageChanged(Lang _)
        {
            if (!string.IsNullOrEmpty(SelectedId)) Fill(SelectedId);
        }

        void UpdateVisibility()
        {
            if (panel == null) return;
            bool show = CardsEnabled && !Suppressed && !string.IsNullOrEmpty(SelectedId);
            if (show && !panel.IsOpen) panel.Open();
            else if (!show && panel.IsOpen) panel.Close();
        }

        void Fill(string id)
        {
            var lang = PelVREvents.CurrentLang;
            var db = AnatomyDatabase.Current;
            AnatomyStructureInfo info = null;
            bool found = db != null && db.TryGet(id, out info) && info != null;

            panel.SetTitle(found ? info.Name(lang) : AnatomyDatabase.PrettifyId(id));
            Set(latinName, found ? info.latinName : string.Empty);
            Set(termTR, found ? info.displayName.tr : string.Empty);
            Set(termEN, found ? info.displayName.en : string.Empty);
            Set(termPT, found ? info.displayName.pt : string.Empty);
            Set(termLatin, found ? info.latinName : string.Empty);

            bool hasContent = found && !(info.location.IsEmpty && info.function.IsEmpty && info.clinicalRelevance.IsEmpty);
            if (sections != null) sections.SetActive(hasContent);
            if (missingNotice != null)
            {
                missingNotice.gameObject.SetActive(!hasContent);
                missingNotice.text = LabStrings.Get("info.missing", lang);
            }
            if (hasContent)
            {
                Set(locationBody, info.location.Get(lang));
                Set(functionBody, info.function.Get(lang));
                Set(clinicalBody, info.clinicalRelevance.Get(lang));
            }
            if (draftNotice != null) draftNotice.SetActive(found && info.status == ContentStatus.Draft);
        }

        static void Set(TMP_Text text, string value)
        {
            if (text == null) return;
            text.text = string.IsNullOrWhiteSpace(value) ? "–" : value.Trim();
        }
    }
}
