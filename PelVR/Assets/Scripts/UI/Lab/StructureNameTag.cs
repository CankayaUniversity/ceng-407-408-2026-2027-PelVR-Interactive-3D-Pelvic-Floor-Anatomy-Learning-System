using System.Collections.Generic;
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
        [SerializeField] float frontMargin = 0.04f;
        [SerializeField] float nearestDistance = 0.4f;

        readonly List<Renderer> modelParts = new List<Renderer>();
        string shownId = string.Empty;
        Vector3 baseScale;
        float nextPartScan;

        /// <summary>Hides names while the student must find a structure on their own.</summary>
        public static bool Suppressed { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Suppressed = false;

        public void Configure(TMP_Text text, CanvasGroup canvasGroup)
        {
            label = text;
            group = canvasGroup;
        }

        void Awake() => baseScale = transform.localScale;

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
                Vector3 anchor = bounds.center + Vector3.up * (bounds.extents.y + gap);
                transform.position = anchor;
                transform.localScale = baseScale;
                var cam = Camera.main;
                if (cam != null)
                {
                    BringToFront(anchor, cam.transform.position);
                    Vector3 away = transform.position - cam.transform.position;
                    away.y = 0f;
                    if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away, Vector3.up);
                }
            }

            float target = hasTarget ? 1f : 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, target, fadeSpeed * Time.unscaledDeltaTime);
        }

        void BringToFront(Vector3 anchor, Vector3 eye)
        {
            float full = Vector3.Distance(anchor, eye);
            if (full <= nearestDistance) return;
            if (Time.unscaledTime >= nextPartScan) FindModelParts();

            var rect = (RectTransform)transform;
            float halfWidth = rect.rect.width * 0.5f * transform.lossyScale.x;
            float height = rect.rect.height * transform.lossyScale.y;
            var ray = new Ray(eye, anchor - eye);
            float distance = full;
            foreach (var part in modelParts)
            {
                if (part == null || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                var box = part.bounds;
                box.Expand(new Vector3(halfWidth * 2f, height * 2f, halfWidth * 2f));
                if (box.Contains(eye)) distance = nearestDistance;
                else if (box.IntersectRay(ray, out float entry)) distance = Mathf.Min(distance, entry - frontMargin);
            }

            distance = Mathf.Clamp(distance, nearestDistance, full);
            transform.position = ray.GetPoint(distance);
            transform.localScale = baseScale * (distance / full);
        }

        void FindModelParts()
        {
            nextPartScan = Time.unscaledTime + 2f;
            modelParts.Clear();
            foreach (var viewer in FindObjectsByType<AnatomyModelViewer>())
                foreach (var part in viewer.GetComponentsInChildren<MeshRenderer>(true))
                    if (part.TryGetComponent<Collider>(out _)) modelParts.Add(part);
        }

        void SetText(string id)
        {
            shownId = id;
            if (string.IsNullOrEmpty(id)) return;
            label.text = AnatomyDatabase.NameOf(id, PelVREvents.CurrentLang);
        }
    }
}
