using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    [Serializable] public class KeyValue { public string key; public string value; }

    [Serializable]
    public class LayerDef
    {
        public string id;                 // Bones | Muscles | Ligaments | ConnectiveTissue | Joints | Organs
        public LocalizedName name = new LocalizedName();
        public bool active = true;        // false = shown in the panel but unavailable (Organs)
    }

    /// <summary>Visibility of one layer. Opacity 0 = hidden, 1 = opaque; selectable is independent of visibility.</summary>
    [Serializable]
    public class LayerSetting
    {
        public string layer;
        public bool visible = true;
        [Range(0f, 1f)] public float opacity = 1f;
        public bool selectable = true;
        /// <summary>Optional: only meshes of these education concepts are shown (e.g. pelvic floor muscles).</summary>
        public string[] concepts = Array.Empty<string>();

        public LayerSetting Clone() => new LayerSetting { layer = layer, visible = visible, opacity = opacity, selectable = selectable, concepts = (string[])concepts.Clone() };
    }

    [Serializable]
    public class ViewPreset
    {
        public string id;
        public LocalizedName name = new LocalizedName();
        public List<LayerSetting> layers = new List<LayerSetting>();
        public string opensTool;          // "pelvimetry" or empty
    }

    /// <summary>V3.4 explorer configuration stored in the education catalog (data-driven defaults, presets, tree).</summary>
    [Serializable]
    public class ExplorerConfig
    {
        public string defaultPreset = "bones_muscles";
        public string defaultCamera = "anterior";
        public string defaultMode = "learning";
        public string defaultLabels = "selected";
        public List<LayerDef> layers = new List<LayerDef>();
        public List<ViewPreset> presets = new List<ViewPreset>();
        public List<KeyValue> categoryPreset = new List<KeyValue>();
        public List<KeyValue> displayParent = new List<KeyValue>();
        public List<KeyValue> extraParents = new List<KeyValue>();
        public List<string> sections = new List<string>();
        public float opacityStep = 0.05f;
        public float ghostLevel = 0.2f;
        /// <summary>Allowed opacity levels on constrained platforms (e.g. Quest); empty = continuous with opacityStep.</summary>
        public List<float> questOpacityLevels = new List<float>();
        public int basicLabelMax = 8;
        public List<string> basicLabelConcepts = new List<string>();

        public ViewPreset GetPreset(string id) => presets.Find(p => p.id == id);
        public string PresetForCategory(string category) => categoryPreset.Find(k => k.key == category)?.value;
    }

    public enum LabelMode { Off = 0, Selected = 1, Basic = 2 }
}
