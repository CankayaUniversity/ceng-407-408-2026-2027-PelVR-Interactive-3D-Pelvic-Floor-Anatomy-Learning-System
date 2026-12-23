using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>Custom properties written in Blender, preserved on imported objects (bones, pivots, landmarks).</summary>
    [DisallowMultipleComponent]
    public class FbxUserProperties : MonoBehaviour
    {
        [Serializable]
        public struct Entry { public string key; public string value; }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => entries;

        public string Get(string key)
        {
            foreach (var e in entries) if (e.key == key) return e.value;
            return null;
        }

        public void Set(string key, string value)
        {
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].key == key) { entries[i] = new Entry { key = key, value = value }; return; }
            entries.Add(new Entry { key = key, value = value });
        }
    }
}
