using System;
using UnityEngine;

namespace PelVR.Core
{
    public enum LearningMode
    {
        None,
        Test,
        LearnAnatomy,
        CaseSimulation
    }

    public class GameState : MonoBehaviour
    {
        static GameState instance;

        public static GameState Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindAnyObjectByType<GameState>();
                    if (instance == null)
                        new GameObject("[GameState]").AddComponent<GameState>();
                }
                return instance;
            }
        }

        public string PlayerName { get; private set; } = string.Empty;
        public LearningMode CurrentMode { get; private set; } = LearningMode.None;
        public bool HasName => !string.IsNullOrWhiteSpace(PlayerName);

        public event Action<string> PlayerNameChanged;
        public event Action<LearningMode> ModeChanged;

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public void SetPlayerName(string playerName)
        {
            PlayerName = playerName == null ? string.Empty : playerName.Trim();
            PlayerNameChanged?.Invoke(PlayerName);
        }

        public void SetMode(LearningMode mode)
        {
            CurrentMode = mode;
            ModeChanged?.Invoke(mode);
        }

        public void ResetSession()
        {
            SetPlayerName(string.Empty);
            SetMode(LearningMode.None);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;
    }
}
