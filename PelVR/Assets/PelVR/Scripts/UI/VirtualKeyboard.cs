using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
 
namespace PelVR.UI
{
    public class VirtualKeyboard : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("An inactive button with a TMP label child. It is copied for every key.")]
        [SerializeField] Button keyTemplate;
        [Tooltip("Rows of keys are created under this object.")]
        [SerializeField] RectTransform keyContainer;
        [Tooltip("Shows what has been typed so far.")]
        [SerializeField] TMP_Text display;
 
        [Header("Settings")]
        [SerializeField] string placeholder = "Use the keys to type your name";
        [SerializeField] int maxLength = 24;
        [Tooltip("Optional extra row for letters in your language, e.g. ÇĞİÖŞÜ or ÁÂÃÇÉÍÓÕÚ")]
        [SerializeField] string extraLetters = "";
        [SerializeField] float keySize = 62f;
        [SerializeField] float keySpacing = 6f;
        [Tooltip("Also type with the computer's keyboard. Off by default: the XR Interaction Simulator " +
                 "uses letter keys (W, A, S, D, T, G...) and Space as controls, so they would end up in the name.")]
        [SerializeField] bool allowPhysicalKeyboard = false;
 
        [Tooltip("Called with the typed text when OK (or Enter) is pressed.")]
        public UnityEvent<string> onSubmit = new UnityEvent<string>();
 
        static readonly string[] LetterRows = { "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
 
        readonly StringBuilder typed = new StringBuilder();
        bool keysBuilt;
 
        public string Text => typed.ToString();
 
        void Awake()
        {
            BuildKeys();
            Refresh();
        }
 
#if ENABLE_INPUT_SYSTEM
        void OnEnable()
        {
            if (allowPhysicalKeyboard && Keyboard.current != null)
                Keyboard.current.onTextInput += OnPhysicalKey;
        }
 
        void OnDisable()
        {
            if (Keyboard.current != null)
                Keyboard.current.onTextInput -= OnPhysicalKey;
        }
 
        void OnPhysicalKey(char c)
        {
            if (c == '\b')
                Backspace();
            else if (c == '\r' || c == '\n')
                Submit();
            else if (char.IsLetter(c) || c == '-' || c == '\'')
                Type(c);
        }
#endif
 
        public void Clear()
        {
            typed.Clear();
            Refresh();
        }
 
        public void Type(char c)
        {
            if (typed.Length >= maxLength)
                return;
 
            bool startOfWord = typed.Length == 0 || typed[typed.Length - 1] == ' ';
            if (c == ' ' && startOfWord)
                return;
 
            typed.Append(startOfWord ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));
            Refresh();
        }
 
        public void Backspace()
        {
            if (typed.Length == 0)
                return;
            typed.Length--;
            Refresh();
        }
 
        public void Submit() => onSubmit.Invoke(typed.ToString().Trim());
 
        void Refresh()
        {
            if (display == null)
                return;
            display.text = typed.Length == 0 ? $"<color=#8A8F98>{placeholder}</color>" : typed + "<color=#8A8F98>|</color>";
        }
 
        void BuildKeys()
        {
            if (keysBuilt || keyTemplate == null || keyContainer == null)
                return;
            keysBuilt = true;
            keyTemplate.gameObject.SetActive(false);
 
            if (keyContainer.GetComponent<VerticalLayoutGroup>() == null)
            {
                var column = keyContainer.gameObject.AddComponent<VerticalLayoutGroup>();
                column.childAlignment = TextAnchor.UpperCenter;
                column.spacing = keySpacing;
                column.childControlWidth = column.childControlHeight = true;
                column.childForceExpandWidth = column.childForceExpandHeight = false;
            }
 
            var rows = new List<string>(LetterRows);
            if (!string.IsNullOrEmpty(extraLetters))
                rows.Add(extraLetters);
 
            foreach (var letters in rows)
            {
                var row = CreateRow();
                foreach (char letter in letters)
                {
                    char c = letter;
                    CreateKey(row, c.ToString(), 1f, () => Type(c));
                }
            }
 
            var bottom = CreateRow();
            CreateKey(bottom, "Space", 4f, () => Type(' '));
            CreateKey(bottom, "Delete", 2f, Backspace);
            CreateKey(bottom, "OK", 2f, Submit);
        }
 
        Transform CreateRow()
        {
            var rowGo = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(keyContainer, false);
            var layout = rowGo.GetComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = keySpacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            return rowGo.transform;
        }
 
        void CreateKey(Transform row, string label, float widthInKeys, UnityAction onPress)
        {
            var key = Instantiate(keyTemplate, row);
            key.name = "Key_" + label;
            key.gameObject.SetActive(true);
 
            var element = key.GetComponent<LayoutElement>();
            if (element == null)
                element = key.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = keySize * widthInKeys + keySpacing * (widthInKeys - 1f);
            element.preferredHeight = keySize;
 
            var text = key.GetComponentInChildren<TMP_Text>(true);
            if (text != null)
                text.text = label;
 
            key.onClick.RemoveAllListeners();
            key.onClick.AddListener(onPress);
        }
    }
}
 