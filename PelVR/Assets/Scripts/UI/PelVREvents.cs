using System;
using UnityEngine;

namespace PelVR
{
    // Append new languages at the end so stored values keep their meaning.
    public enum Lang { TR, EN, PT }


    public static class PelVREvents
    {
        public static event Action<LearningSequence> OnSequenceStarted;
        public static event Action<LearningStep> OnStepChanged;
        public static event Action<LearningSequence> OnSequenceFinished;
        public static event Action<string> OnStructureSelected;
        public static event Action<Lang> OnLanguageChanged;

        public static Lang CurrentLang { get; private set; } = Lang.TR;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            OnSequenceStarted = null; OnStepChanged = null; OnSequenceFinished = null;
            OnStructureSelected = null; OnLanguageChanged = null;
            CurrentLang = Lang.TR;
        }

        public static void RaiseSequenceStarted(LearningSequence s) => OnSequenceStarted?.Invoke(s);
        public static void RaiseStepChanged(LearningStep s) => OnStepChanged?.Invoke(s);
        public static void RaiseSequenceFinished(LearningSequence s) => OnSequenceFinished?.Invoke(s);
        public static void RaiseStructureSelected(string id) => OnStructureSelected?.Invoke(id);

        const string LanguageKey = "PelVR.Language";

        // Restores the language the student chose last time (saved on the headset).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void LoadSavedLanguage()
        {
            int saved = PlayerPrefs.GetInt(LanguageKey, (int)Lang.TR);
            if (Enum.IsDefined(typeof(Lang), saved)) CurrentLang = (Lang)saved;
        }

        public static void SetLanguage(Lang l)
        {
            if (CurrentLang == l) return;
            CurrentLang = l;
            PlayerPrefs.SetInt(LanguageKey, (int)l);
            PlayerPrefs.Save();
            OnLanguageChanged?.Invoke(l);
        }
    }
}