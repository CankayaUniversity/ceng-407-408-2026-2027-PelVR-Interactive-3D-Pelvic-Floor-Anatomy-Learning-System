using System.Collections;
using TMPro;
using UnityEngine;

namespace PelVR.Lobby
{
    public class ReceptionistAvatar : MonoBehaviour
    {
        [SerializeField] string displayName = "Ana";

        [Header("Speech bubble")]
        [SerializeField] GameObject speechBubble;
        [SerializeField] TMP_Text speechText;
        [SerializeField] float charactersPerSecond = 45f;
        [Tooltip("How long a line stays before the next one: min seconds + seconds per word.")]
        [SerializeField] float minHoldSeconds = 1.2f;
        [SerializeField] float holdSecondsPerWord = 0.18f;

        [Header("Behaviour")]
        [SerializeField] bool facePlayer = true;
        [SerializeField] float turnSpeed = 4f;
        [Tooltip("Optional. Trigger parameters named \"Talk\" and \"Wave\" are fired if they exist.")]
        [SerializeField] Animator animator;
        [Tooltip("Optional. Plays the clip passed to Say(), e.g. a recorded or text-to-speech line.")]
        [SerializeField] AudioSource voice;

        public string DisplayName => displayName;
        public bool IsSpeaking { get; private set; }

        void Awake()
        {
            if (speechBubble != null)
                speechBubble.SetActive(false);
        }

        void LateUpdate()
        {
            if (!facePlayer || Camera.main == null)
                return;

            var toPlayer = Camera.main.transform.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < 0.01f)
                return;

            var target = Quaternion.LookRotation(toPlayer);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, turnSpeed * Time.deltaTime);
        }

        public IEnumerator Say(string line, AudioClip clip = null)
        {
            IsSpeaking = true;
            if (speechBubble != null)
                speechBubble.SetActive(true);
            Trigger("Talk");
            if (voice != null && clip != null)
                voice.PlayOneShot(clip);

            if (speechText != null)
            {
                speechText.text = line;
                speechText.maxVisibleCharacters = 0;
                speechText.ForceMeshUpdate();
                int total = speechText.textInfo.characterCount;

                float shown = 0f;
                while (shown < total)
                {
                    shown += charactersPerSecond * Time.deltaTime;
                    speechText.maxVisibleCharacters = Mathf.Min(total, (int)shown);
                    yield return null;
                }
                speechText.maxVisibleCharacters = 99999;
            }

            int words = line.Split(' ').Length;
            yield return new WaitForSeconds(minHoldSeconds + words * holdSecondsPerWord);
            IsSpeaking = false;
        }

        public void Wave() => Trigger("Wave");

        void Trigger(string parameter)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
                return;
            foreach (var p in animator.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Trigger && p.name == parameter)
                {
                    animator.SetTrigger(parameter);
                    return;
                }
            }
        }
    }
}
