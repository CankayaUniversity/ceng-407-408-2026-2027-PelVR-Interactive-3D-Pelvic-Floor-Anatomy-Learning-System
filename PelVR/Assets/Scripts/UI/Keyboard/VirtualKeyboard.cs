using System;
using TMPro;
using UnityEngine;

namespace PelVR.UI
{
    /// <summary>
    /// Floating VR keyboard that types into a TMP_InputField. Text is edited at the end of the
    /// field (enough for names and short questions). Has a Turkish Q letter layer and an accent
    /// layer for Portuguese/Latin characters. One per scene; fields find it through <see cref="Active"/>.
    /// </summary>
    [RequireComponent(typeof(UIPanel))]
    // Awake must run before UIPanel's, which deactivates the closed keyboard and would skip ours.
    [DefaultExecutionOrder(-50)]
    public class VirtualKeyboard : MonoBehaviour
    {
        [SerializeField] TMP_Text preview;
        [SerializeField] GameObject letterLayer;
        [SerializeField] GameObject accentLayer;

        UIPanel panel;
        TMP_InputField target;

        public static VirtualKeyboard Active { get; private set; }

        public bool Shift { get; private set; }
        public bool AccentsVisible { get; private set; }
        public TMP_InputField Target => target;

        public event Action<bool> ShiftChanged;

        public void Configure(TMP_Text newPreview, GameObject newLetterLayer, GameObject newAccentLayer)
        {
            preview = newPreview;
            letterLayer = newLetterLayer;
            accentLayer = newAccentLayer;
        }

        void Awake()
        {
            Active = this;
            panel = GetComponent<UIPanel>();
            panel.onClosed.AddListener(Detach);
            ShowAccents(false);
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        /// <summary>Starts typing into <paramref name="field"/> and opens the keyboard.</summary>
        public void Attach(TMP_InputField field)
        {
            if (field == null) return;
            target = field;
            SetShift(string.IsNullOrEmpty(field.text)); // capitalise the first letter
            panel.Open();
            RefreshPreview();
        }

        public void Type(string text)
        {
            if (target == null || string.IsNullOrEmpty(text)) return;
            if (target.characterLimit > 0 && target.text.Length + text.Length > target.characterLimit)
            {
                UIAudio.Play(UISound.Error);
                return;
            }
            target.text += text;
            if (Shift) SetShift(false);
            RefreshPreview();
        }

        public void Backspace()
        {
            if (target == null || target.text.Length == 0) return;
            target.text = target.text.Substring(0, target.text.Length - 1);
            RefreshPreview();
        }

        public void Clear()
        {
            if (target == null) return;
            target.text = string.Empty;
            SetShift(true);
            RefreshPreview();
        }

        public void ToggleShift() => SetShift(!Shift);

        public void ToggleAccents() => ShowAccents(!AccentsVisible);

        /// <summary>Commits the text (fires the field's end-edit and submit events) and closes.</summary>
        public void Submit()
        {
            if (target != null)
            {
                target.onEndEdit.Invoke(target.text);
                target.onSubmit.Invoke(target.text);
            }
            UIAudio.Play(UISound.Success);
            panel.Close();
        }

        void Detach()
        {
            target = null;
            ShowAccents(false);
        }

        void SetShift(bool value)
        {
            Shift = value;
            ShiftChanged?.Invoke(value);
        }

        void ShowAccents(bool visible)
        {
            AccentsVisible = visible;
            if (letterLayer != null) letterLayer.SetActive(!visible);
            if (accentLayer != null) accentLayer.SetActive(visible);
        }

        void RefreshPreview()
        {
            if (preview == null) return;
            if (target == null || string.IsNullOrEmpty(target.text))
            {
                string hint = target != null && target.placeholder is TMP_Text placeholder ? placeholder.text : "";
                preview.text = $"<color=#9FB3C8>{hint}</color><color=#7FD8E6>|</color>";
            }
            else
            {
                preview.text = $"{EscapeRichText(target.text)}<color=#7FD8E6>|</color>";
            }
        }

        static string EscapeRichText(string s) => s.Replace("<", "<noparse><</noparse>");
    }
}
