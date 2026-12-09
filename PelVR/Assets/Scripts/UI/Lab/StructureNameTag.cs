using PelVR.Anatomy;
using TMPro;
using UnityEngine;

namespace PelVR.UI
{
    /// <summary>
    /// Small floating label above the hovered or selected structure, facing the user.
    /// Hover wins so the student can read what they are pointing at before selecting it.
    /// </summary>
    public class StructureNameTag : MonoBehaviour
    {
        [SerializeField] TMP_Text label;
        [SerializeField] CanvasGroup group;
        [SerializeField] float gap = 0.03f;
        [SerializeField] float fadeSpeed = 10f;

        string shownId = string.Empty;

        /// <summary>Hides names while the student must find a structure on their own.</summary>
        public static bool Suppressed { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Suppressed = false;

        public void Configure(TMP_Text text, CanvasGroup canvasGroup)
        {
            label = text;
            group = canvasGroup;
        }

        void OnEnable() => PelVREvents.OnLanguageChanged += OnLanguageChanged;
        void OnDisable() => PelVREvents.OnLanguageChanged -= OnLanguageChanged;
        void OnLanguageChanged(Lang _) => SetText(shownId);

        void LateUpdate()
        {
            var selection = AnatomySelection.Instance;
            string id = selection == null || Suppressed ? string.Empty
                : !string.IsNullOrEmpty(selection.HoveredId) ? selection.HoveredId
                : selection.SelectedId;

            bool hasTarget = !string.IsNullOrEmpty(id) && AnatomySelection.TryGetBounds(id, out var bounds);
            if (hasTarget)
            {
                if (id != shownId) SetText(id);
                AnatomySelection.TryGetBounds(id, out bounds);
                transform.position = bounds.center + Vector3.up * (bounds.extents.y + gap);
                var cam = Camera.main;
                if (cam != null)
                {
                    Vector3 away = transform.position - cam.transform.position;
                    away.y = 0f;
                    if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away, Vector3.up);
                }
            }

            float target = hasTarget ? 1f : 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, target, fadeSpeed * Time.unscaledDeltaTime);
        }

        void SetText(string id)
        {
            shownId = id;
            if (string.IsNullOrEmpty(id)) return;
            var db = AnatomyDatabase.Current;
            label.text = db != null && db.TryGet(id, out var info) && info != null
                ? info.Name(PelVREvents.CurrentLang)
                : AnatomyDatabase.PrettifyId(id);
        }
    }
}
