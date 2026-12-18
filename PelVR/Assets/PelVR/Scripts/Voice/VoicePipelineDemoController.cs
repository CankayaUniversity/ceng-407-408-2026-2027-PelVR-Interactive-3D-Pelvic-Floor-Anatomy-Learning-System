using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace PelVR.Voice
{
    public class VoicePipelineDemoController : MonoBehaviour
    {
        [SerializeField] string serverUrl = "http://192.168.1.100:8001/voice-turn";
        [SerializeField] string language = "tr";
        [SerializeField] AudioSource audioSource;
        [SerializeField] Transform jawTransform;
        [SerializeField] float jawScale = 0.02f;
        [SerializeField] int recordingSeconds = 30;

        [Serializable]
        private class VoiceTurnResponse
        {
            public string transcribed_question;
            public string answer;
            public string[] sources;
            public string model_used;
            public string audio_base64;
        }

        AudioClip microphoneClip;
        string microphoneDevice;
        Vector3 jawClosedLocalPosition;

        void Awake()
        {
            if (jawTransform != null)
                jawClosedLocalPosition = jawTransform.localPosition;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
#endif
        }

        void Update()
        {
            if (audioSource == null || !audioSource.isPlaying || jawTransform == null)
                return;

            var samples = new float[256];
            audioSource.GetOutputData(samples, 0);
            float rms = 0f;
            foreach (var sample in samples)
                rms += sample * sample;
            rms = Mathf.Sqrt(rms / samples.Length);

            var position = jawClosedLocalPosition;
            position.y -= Mathf.Clamp(rms * 12f, 0f, 1f) * jawScale;
            jawTransform.localPosition = position;
        }

        public void StartRecording()
        {
            if (Microphone.devices.Length == 0)
            {
                Debug.LogError("No microphone device found.");
                return;
            }

            microphoneDevice = Microphone.devices[0];
            microphoneClip = Microphone.Start(microphoneDevice, false, recordingSeconds, 16000);
        }

        public void StopRecordingAndSend()
        {
            if (microphoneClip == null)
                return;

            int samplePosition = Microphone.GetPosition(microphoneDevice);
            Microphone.End(microphoneDevice);
            if (samplePosition <= 0)
                samplePosition = microphoneClip.samples;

            var wav = EncodeWav(microphoneClip, samplePosition);
            StartCoroutine(SendRecording(wav));
        }

        IEnumerator SendRecording(byte[] wav)
        {
            var form = new WWWForm();
            form.AddField("language", language);
            form.AddBinaryData("audio", wav, "question.wav", "audio/wav");

            using (var request = UnityWebRequest.Post(serverUrl, form))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"Voice pipeline request failed: {request.error}\n{request.downloadHandler.text}");
                    yield break;
                }

                var response = JsonUtility.FromJson<VoiceTurnResponse>(request.downloadHandler.text);
                Debug.Log($"STT: {response.transcribed_question}\nAnswer: {response.answer}");
                yield return PlayBase64Mp3(response.audio_base64);
            }
        }

        IEnumerator PlayBase64Mp3(string base64Audio)
        {
            if (string.IsNullOrEmpty(base64Audio))
                yield break;

            var path = Path.Combine(Application.persistentDataPath, "pelvr-answer.mp3");
            File.WriteAllBytes(path, Convert.FromBase64String(base64Audio));

            using (var request = UnityWebRequestMultimedia.GetAudioClip("file://" + path, AudioType.MPEG))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"MP3 load failed: {request.error}");
                    yield break;
                }

                var clip = DownloadHandlerAudioClip.GetContent(request);
                if (audioSource == null)
                    yield break;

                audioSource.clip = clip;
                audioSource.Play();
                yield return new WaitWhile(() => audioSource.isPlaying);
                if (jawTransform != null)
                    jawTransform.localPosition = jawClosedLocalPosition;
            }
        }

        static byte[] EncodeWav(AudioClip clip, int length)
        {
            var samples = new float[length * clip.channels];
            clip.GetData(samples, 0);
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.ASCII))
            {
                int bytesPerSample = 2;
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + length * bytesPerSample);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(16000);
                writer.Write(16000 * bytesPerSample);
                writer.Write((short)bytesPerSample);
                writer.Write((short)(bytesPerSample * 8));
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(length * bytesPerSample);

                for (int i = 0; i < length; i++)
                {
                    float mono = 0f;
                    for (int channel = 0; channel < clip.channels; channel++)
                        mono += samples[i * clip.channels + channel];
                    mono /= clip.channels;
                    short pcm = (short)(Mathf.Clamp(mono, -1f, 1f) * 32767f);
                    writer.Write(pcm);
                }

                writer.Flush();
                return stream.ToArray();
            }
        }
    }
}
