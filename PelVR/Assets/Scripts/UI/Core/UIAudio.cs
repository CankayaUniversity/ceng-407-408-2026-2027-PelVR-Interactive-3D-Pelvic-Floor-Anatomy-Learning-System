using UnityEngine;

namespace PelVR.UI
{
    public enum UISound { None, Hover, Click, Success, Error, Open, Close }

    /// <summary>
    /// Short, quiet interface sounds synthesised at startup (no audio assets needed).
    /// <see cref="Volume"/> is the UI volume set by comfort settings.
    /// </summary>
    public static class UIAudio
    {
        const int SampleRate = 44100;

        static AudioSource source;
        static AudioClip hover, click, success, error, open, close;
        static float volume = 0.8f;

        public static float Volume
        {
            get => volume;
            set
            {
                volume = Mathf.Clamp01(value);
                if (source != null) source.volume = volume;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            source = null;
            hover = click = success = error = open = close = null;
            volume = 0.8f;
        }

        public static void Play(UISound sound)
        {
            if (sound == UISound.None || !Application.isPlaying || volume <= 0f) return;
            EnsureSource();
            var clip = ClipFor(sound);
            if (clip != null) source.PlayOneShot(clip);
        }

        static void EnsureSource()
        {
            if (source != null) return;
            var go = new GameObject("[PelVR UI Audio]");
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = volume;

            hover = Tone("ui_hover", 1400f, 1400f, 0.025f, 0.10f);
            click = Tone("ui_click", 900f, 700f, 0.05f, 0.25f);
            open = Tone("ui_open", 600f, 900f, 0.09f, 0.18f);
            close = Tone("ui_close", 900f, 600f, 0.09f, 0.18f);
            success = Chord("ui_success", new[] { 660f, 880f }, 0.10f, 0.22f);
            error = Chord("ui_error", new[] { 320f, 260f }, 0.12f, 0.22f);
        }

        static AudioClip ClipFor(UISound sound)
        {
            switch (sound)
            {
                case UISound.Hover: return hover;
                case UISound.Click: return click;
                case UISound.Success: return success;
                case UISound.Error: return error;
                case UISound.Open: return open;
                case UISound.Close: return close;
                default: return null;
            }
        }

        /// <summary>Sine sweep with a fast attack and exponential decay.</summary>
        static AudioClip Tone(string name, float fromHz, float toHz, float seconds, float gain)
        {
            int count = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float hz = Mathf.Lerp(fromHz, toHz, t);
                phase += 2f * Mathf.PI * hz / SampleRate;
                float envelope = Mathf.Min(1f, t * 40f) * Mathf.Exp(-5f * t);
                data[i] = Mathf.Sin(phase) * envelope * gain;
            }
            var clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Notes played one after another (success rises, error falls).</summary>
        static AudioClip Chord(string name, float[] notes, float noteSeconds, float gain)
        {
            int perNote = Mathf.CeilToInt(noteSeconds * SampleRate);
            var data = new float[perNote * notes.Length];
            for (int n = 0; n < notes.Length; n++)
            {
                for (int i = 0; i < perNote; i++)
                {
                    float t = i / (float)perNote;
                    float envelope = Mathf.Min(1f, t * 30f) * Mathf.Exp(-4f * t);
                    data[n * perNote + i] = Mathf.Sin(2f * Mathf.PI * notes[n] * i / SampleRate) * envelope * gain;
                }
            }
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
