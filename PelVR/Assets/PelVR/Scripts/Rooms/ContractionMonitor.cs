using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.Rooms
{
    public class ContractionMonitor : MonoBehaviour
    {
        [System.Serializable]
        public class Profile
        {
            public float tonus = 10f;
            public float peak = 40f;
            public float perTenMinutes = 3f;
            public float durationSeconds = 50f;
            public int heartRate = 84;
            public int systolic = 118;
            public int diastolic = 74;

            public Profile() { }

            public Profile(float tonus, float peak, float perTenMinutes, float durationSeconds, int heartRate, int systolic, int diastolic)
            {
                this.tonus = tonus;
                this.peak = peak;
                this.perTenMinutes = perTenMinutes;
                this.durationSeconds = durationSeconds;
                this.heartRate = heartRate;
                this.systolic = systolic;
                this.diastolic = diastolic;
            }
        }

        [SerializeField] RawImage graph;
        [SerializeField] TMP_Text statusText;
        [SerializeField] TMP_Text statsText;
        [SerializeField] TMP_Text vitalsText;
        [SerializeField] float timeScale = 20f;
        [SerializeField] float maxPressure = 80f;

        const int Samples = 600;
        const int Height = 240;

        static readonly Color32 Background = new Color32(6, 26, 22, 255);
        static readonly Color32 GridMinor = new Color32(18, 52, 44, 255);
        static readonly Color32 GridMajor = new Color32(30, 80, 66, 255);
        static readonly Color32 Trace = new Color32(110, 240, 150, 255);

        readonly float[] buffer = new float[Samples];
        int head;
        float simTime;
        float sampleClock;
        float cycleStart;
        float redrawTimer;
        bool connected;
        Profile profile;
        Texture2D texture;
        Color32[] pixels;

        public void SetConnected(bool value)
        {
            connected = value;
            if (!value)
                ClearBuffer();
            RefreshTexts();
            Redraw();
        }

        public void SetProfile(Profile value)
        {
            profile = value;
            RefreshTexts();
        }

        void Awake()
        {
            texture = new Texture2D(Samples, Height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            pixels = new Color32[Samples * Height];
            if (graph != null)
                graph.texture = texture;
            ClearBuffer();
            RefreshTexts();
            Redraw();
        }

        void OnDestroy()
        {
            if (texture != null)
                Destroy(texture);
        }

        void Update()
        {
            if (connected && profile != null)
            {
                simTime += Time.deltaTime * timeScale;
                while (sampleClock < simTime)
                {
                    Push(Pressure(sampleClock));
                    sampleClock += 1f;
                }
            }

            redrawTimer -= Time.deltaTime;
            if (redrawTimer <= 0f)
            {
                redrawTimer = 0.1f;
                Redraw();
            }
        }

        float Pressure(float t)
        {
            float period = 600f / Mathf.Max(0.5f, profile.perTenMinutes);
            while (t - cycleStart >= period)
                cycleStart += period;
            float local = t - cycleStart;
            float value = profile.tonus;
            if (local < profile.durationSeconds)
            {
                float s = Mathf.Sin(Mathf.PI * local / profile.durationSeconds);
                value += (profile.peak - profile.tonus) * s * s;
            }
            return value + Mathf.PerlinNoise(t * 0.25f, 0.5f) * 1.6f - 0.8f;
        }

        void Push(float value)
        {
            buffer[head] = value;
            head = (head + 1) % Samples;
        }

        void ClearBuffer()
        {
            for (int i = 0; i < Samples; i++)
                buffer[i] = -1f;
            head = 0;
        }

        void Redraw()
        {
            if (texture == null)
                return;

            for (int y = 0; y < Height; y++)
            {
                float mmHg = y / (float)(Height - 1) * maxPressure;
                bool major = Mathf.Abs(mmHg % 20f) < maxPressure / Height;
                for (int x = 0; x < Samples; x++)
                {
                    Color32 c = Background;
                    if (x % 60 == 0)
                        c = GridMinor;
                    if (major)
                        c = GridMajor;
                    pixels[y * Samples + x] = c;
                }
            }

            int previous = -1;
            for (int i = 0; i < Samples; i++)
            {
                float v = buffer[(head + i) % Samples];
                if (v < 0f)
                {
                    previous = -1;
                    continue;
                }
                int y = Mathf.Clamp(Mathf.RoundToInt(v / maxPressure * (Height - 1)), 0, Height - 1);
                int from = previous < 0 ? y : Mathf.Min(previous, y);
                int to = previous < 0 ? y : Mathf.Max(previous, y);
                for (int yy = Mathf.Max(0, from - 1); yy <= Mathf.Min(Height - 1, to + 1); yy++)
                {
                    pixels[yy * Samples + i] = Trace;
                    if (i + 1 < Samples)
                        pixels[yy * Samples + i + 1] = Trace;
                }
                previous = y;
            }

            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        void RefreshTexts()
        {
            bool live = connected && profile != null;
            if (statusText != null)
                statusText.text = live
                    ? "<b>TOCO</b>   uterine pressure, last 10 minutes (0-80 mmHg)"
                    : "<b>TOCO</b>   tocodynamometer not connected";
            if (statsText != null)
                statsText.text = live
                    ? $"Tonus <b>{profile.tonus:0}</b> mmHg     Peak <b>{profile.peak:0}</b> mmHg     <b>{profile.perTenMinutes:0}</b> / 10 min     <b>{profile.durationSeconds:0}</b> s each"
                    : "Tonus --     Peak --     -- / 10 min";
            if (vitalsText != null)
                vitalsText.text = live
                    ? $"Mother   HR <b>{profile.heartRate}</b> bpm     BP <b>{profile.systolic}/{profile.diastolic}</b> mmHg"
                    : "Mother   HR --     BP --/--";
        }
    }
}
