using System;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>One piece of text in every UI language. Missing translations fall back to English, then Turkish.</summary>
    [Serializable]
    public struct LocalizedText
    {
        [TextArea(1, 6)] public string tr;
        [TextArea(1, 6)] public string en;
        [TextArea(1, 6)] public string pt;

        public LocalizedText(string tr, string en, string pt)
        {
            this.tr = tr;
            this.en = en;
            this.pt = pt;
        }

        public string Get(Lang lang)
        {
            string value = lang switch
            {
                Lang.TR => tr,
                Lang.PT => pt,
                _ => en
            };
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
            if (!string.IsNullOrWhiteSpace(en)) return en.Trim();
            return string.IsNullOrWhiteSpace(tr) ? string.Empty : tr.Trim();
        }

        public bool IsEmpty => string.IsNullOrWhiteSpace(tr) && string.IsNullOrWhiteSpace(en) && string.IsNullOrWhiteSpace(pt);
    }
}
