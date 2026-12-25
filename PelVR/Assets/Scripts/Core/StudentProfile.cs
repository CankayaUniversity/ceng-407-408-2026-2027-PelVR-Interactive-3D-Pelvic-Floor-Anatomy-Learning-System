using System;
using UnityEngine;

namespace PelVR
{
    /// <summary>The current student's name, stored locally on the headset (PlayerPrefs).</summary>
    public static class StudentProfile
    {
        public const int MaxNameLength = 40;
        const string NameKey = "PelVR.StudentName";

        public static event Action<string> NameChanged;

        public static string Name => PlayerPrefs.GetString(NameKey, string.Empty);
        public static bool HasName => !string.IsNullOrWhiteSpace(Name);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => NameChanged = null;

        public static void SetName(string name)
        {
            name = (name ?? string.Empty).Trim();
            if (name.Length > MaxNameLength) name = name.Substring(0, MaxNameLength);
            if (name == Name) return;

            PlayerPrefs.SetString(NameKey, name);
            PlayerPrefs.Save();
            NameChanged?.Invoke(name);
        }
    }
}
