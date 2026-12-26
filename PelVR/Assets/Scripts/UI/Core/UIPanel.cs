using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace PelVR.UI
{
    /// <summary>
    /// A floating panel that can be opened, closed, blocked and re-titled at runtime.
    /// Fades and scales in/out on unscaled time (works while the game is paused).
    /// Leave the GameObject active in the scene; set <see cref="startOpen"/> to control initial visibility.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public class UIPanel : MonoBehaviour
    {
        [Tooltip("Id used by PanelManager and PanelButton. Defaults to the GameObject name.")]
        [SerializeField] string panelId;
        [Tooltip("Opening a panel closes the other open panels with the same group (empty = no group).")]
        [SerializeField] string exclusiveGroup;
        [SerializeField] bool startOpen = true;
        [SerializeField] bool animateScale = true;
        [SerializeField] TMP_Text titleLabel;

        public UnityEvent onOpened = new UnityEvent();
        public UnityEvent onClosed = new UnityEvent();

        /// <summary>Raised with (panel, isOpen) whenever visibility changes.</summary>
        public event Action<UIPanel, bool> VisibilityChanged;

        CanvasGroup canvasGroup;
        PanelPlacement placement;
        Vector3 baseScale;
        Coroutine animation;
        bool initialized;
        bool stateApplied;

        public string PanelId => string.IsNullOrEmpty(panelId) ? name : panelId;
        public string ExclusiveGroup => exclusiveGroup;
        public bool IsOpen { get; private set; }

        /// <summary>A blocked panel closes and refuses to open (e.g. info cards during an assessment).</summary>
        public bool IsBlocked { get; private set; }

        void Awake()
        {
            Initialize();
            // Open()/Close() may run before Awake when the panel starts inactive; they win.
            if (stateApplied) return;
            stateApplied = true;
            if (startOpen) ShowImmediate();
            else HideImmediate();
        }

        void Initialize()
        {
            if (initialized) return;
            initialized = true;
            canvasGroup = GetComponent<CanvasGroup>();
            placement = GetComponent<PanelPlacement>();
            baseScale = transform.localScale;
        }

        public void SetTitle(string title)
        {
            if (titleLabel != null) titleLabel.text = title;
        }

        public void Open()
        {
            Initialize();
            if (IsBlocked || (IsOpen && gameObject.activeSelf)) return;

            stateApplied = true;
            IsOpen = true;
            if (!gameObject.activeSelf) canvasGroup.alpha = 0f;
            gameObject.SetActive(true);
            if (placement != null) placement.OnPanelOpened();
            SetInteractive(true);
            Animate(1f, true);
            onOpened.Invoke();
            VisibilityChanged?.Invoke(this, true);
        }

        public void Close()
        {
            Initialize();
            stateApplied = true;
            if (!IsOpen)
            {
                if (gameObject.activeSelf && canvasGroup.alpha <= 0f) gameObject.SetActive(false);
                return;
            }

            IsOpen = false;
            SetInteractive(false);
            if (gameObject.activeInHierarchy) Animate(0f, false);
            else gameObject.SetActive(false);
            onClosed.Invoke();
            VisibilityChanged?.Invoke(this, false);
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void SetOpen(bool open)
        {
            if (open) Open();
            else Close();
        }

        public void SetBlocked(bool blocked)
        {
            IsBlocked = blocked;
            if (blocked) Close();
        }

        void ShowImmediate()
        {
            IsOpen = true;
            canvasGroup.alpha = 1f;
            transform.localScale = baseScale;
            SetInteractive(true);
        }

        void HideImmediate()
        {
            IsOpen = false;
            canvasGroup.alpha = 0f;
            SetInteractive(false);
            gameObject.SetActive(false);
        }

        void SetInteractive(bool interactive)
        {
            canvasGroup.interactable = interactive;
            canvasGroup.blocksRaycasts = interactive;
        }

        void Animate(float targetAlpha, bool keepActive)
        {
            if (animation != null) StopCoroutine(animation);
            animation = StartCoroutine(AnimateRoutine(targetAlpha, keepActive));
        }

        IEnumerator AnimateRoutine(float targetAlpha, bool keepActive)
        {
            var theme = UITheme.Current;
            float duration = theme != null ? theme.panelFadeDuration : 0.18f;
            float scaleFrom = theme != null ? theme.panelScaleFrom : 0.96f;

            float startAlpha = canvasGroup.alpha;
            Vector3 startScale = transform.localScale;
            Vector3 endScale = keepActive || !animateScale ? baseScale : baseScale * scaleFrom;
            if (keepActive && animateScale && startAlpha <= 0.01f) startScale = baseScale * scaleFrom;

            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, k);
                if (animateScale) transform.localScale = Vector3.Lerp(startScale, endScale, k);
                yield return null;
            }

            canvasGroup.alpha = targetAlpha;
            transform.localScale = baseScale;
            animation = null;
            if (!keepActive) gameObject.SetActive(false);
        }
    }
}
