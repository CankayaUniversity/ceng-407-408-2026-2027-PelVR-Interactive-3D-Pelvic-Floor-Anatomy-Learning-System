using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace PelVR.Anatomy
{
    /// <summary>
    /// All structure content plus the list of model layers. Loaded from Resources/PelVR/AnatomyDatabase,
    /// so the lab, guided learning and assessment all read the same data.
    /// </summary>
    [CreateAssetMenu(fileName = "AnatomyDatabase", menuName = "PelVR/Anatomy Database")]
    public class AnatomyDatabase : ScriptableObject
    {
        [Serializable]
        public class LayerInfo
        {
            public string id;
            public LocalizedText displayName;
        }

        public const string ResourcePath = "PelVR/AnatomyDatabase";

        [Tooltip("Layer order here is the order of the layer toggles in the lab.")]
        public List<LayerInfo> layers = new List<LayerInfo>();
        public List<AnatomyStructureInfo> structures = new List<AnatomyStructureInfo>();

        static AnatomyDatabase current;
        // Names that come with the model, for structures that have no info card yet.
        static readonly Dictionary<string, (LocalizedText name, string latin)> modelNames =
            new Dictionary<string, (LocalizedText, string)>();
        Dictionary<string, AnatomyStructureInfo> lookup;

        public static AnatomyDatabase Current
        {
            get
            {
                if (current == null) current = Resources.Load<AnatomyDatabase>(ResourcePath);
                return current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            current = null;
            modelNames.Clear();
        }

        public static void SetModelName(string structureId, LocalizedText name, string latin) =>
            modelNames[NormalizeId(structureId)] = (name, latin);

        /// <summary>The structure's name and Latin term: from its info card, else from the model, else from its id.</summary>
        public static LocalizedText NamesOf(string structureId, out string latin)
        {
            var db = Current;
            if (db != null && db.TryGet(structureId, out var info) && info != null && !info.displayName.IsEmpty)
            {
                latin = info.latinName;
                return info.displayName;
            }
            if (modelNames.TryGetValue(NormalizeId(structureId), out var known))
            {
                latin = known.latin;
                return known.name;
            }
            latin = string.Empty;
            return default;
        }

        public static string NameOf(string structureId, Lang lang)
        {
            var names = NamesOf(structureId, out _);
            return names.IsEmpty ? PrettifyId(NormalizeId(structureId)) : names.Get(lang);
        }

        void OnValidate() => lookup = null;

        public bool TryGet(string structureId, out AnatomyStructureInfo info)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<string, AnatomyStructureInfo>();
                foreach (var s in structures)
                    if (s != null && !string.IsNullOrEmpty(s.Id)) lookup[s.Id] = s;
            }
            return lookup.TryGetValue(NormalizeId(structureId), out info);
        }

        public int LayerOrder(string layerId)
        {
            string id = NormalizeId(layerId);
            for (int i = 0; i < layers.Count; i++)
                if (NormalizeId(layers[i].id) == id) return i;
            return int.MaxValue;
        }

        public string LayerName(string layerId, Lang lang)
        {
            string id = NormalizeId(layerId);
            foreach (var layer in layers)
                if (NormalizeId(layer.id) == id && !layer.displayName.IsEmpty) return layer.displayName.Get(lang);
            return PrettifyId(id);
        }

        /// <summary>Ids are compared trimmed and lower-case, so "pubic_symphysis\t" still matches.</summary>
        public static string NormalizeId(string id) =>
            string.IsNullOrWhiteSpace(id) ? string.Empty : id.Trim().ToLowerInvariant();

        public static string PrettifyId(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(id.Replace('_', ' '));
        }
    }
}
