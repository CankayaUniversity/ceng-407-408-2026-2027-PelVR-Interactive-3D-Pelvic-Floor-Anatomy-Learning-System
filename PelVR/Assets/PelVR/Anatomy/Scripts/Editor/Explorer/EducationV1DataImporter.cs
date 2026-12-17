using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using static PelVR.Anatomy.Explorer.EditorTools.MiniJson;

namespace PelVR.Anatomy.Explorer.EditorTools
{
    /// <summary>Education_v1 JSON -> AnatomyEducationCatalog asset (menu: PelVR > Learning (V3.3) > Import Education Data).</summary>
    public static class EducationV1DataImporter
    {
        public const string DataFolder = "Assets/PelVR/Anatomy/Data/Education_v1";
        public const string JsonPath = DataFolder + "/PelVR_Anatomy_Education_v1.json";
        public const string AssetPath = DataFolder + "/PelVR_Anatomy_EducationCatalog.asset";

        [MenuItem("PelVR/Learning (V3.3)/1 - Import Education Data")]
        public static void ImportMenu()
        {
            if (!LocalAssetGuard.Ensure("Education data import", LocalAssetGuard.Education)) return;
            var log = new StringBuilder();
            Import(log);
            Debug.Log("[PelVR Learning] " + log);
        }

        private static LocalizedName Names(object o)
        {
            var d = Obj(o);
            return new LocalizedName { en = S(d, "en"), tr = S(d, "tr"), pt = S(d, "pt"), la = S(d, "la") };
        }

        private static LayerSetting Setting(string layer, Dictionary<string, object> d) => new LayerSetting
        {
            layer = layer, visible = B(d, "visible"), opacity = (float)N(d, "opacity", 1), selectable = B(d, "selectable"), concepts = Strings(Get(d, "concepts"))
        };

        private static void ImportExplorer(AnatomyEducationCatalog cat, Dictionary<string, object> ex, StringBuilder log)
        {
            var cfg = new ExplorerConfig();
            var dv = Obj(Get(ex, "default_view"));
            cfg.defaultPreset = S(dv, "preset"); cfg.defaultCamera = S(dv, "camera"); cfg.defaultMode = S(dv, "mode"); cfg.defaultLabels = S(dv, "labels");
            foreach (var o in Arr(Get(ex, "layers")))
            {
                var d = Obj(o);
                cfg.layers.Add(new LayerDef { id = S(d, "id"), name = Names(Get(d, "names")), active = B(d, "active") });
            }
            foreach (var o in Arr(Get(ex, "presets")))
            {
                var d = Obj(o);
                var p = new ViewPreset { id = S(d, "id"), name = Names(Get(d, "names")), opensTool = S(d, "opens_tool") };
                foreach (var kv in Obj(Get(d, "layers"))) p.layers.Add(Setting(kv.Key, Obj(kv.Value)));
                cfg.presets.Add(p);
            }
            foreach (var kv in Obj(Get(ex, "category_preset"))) cfg.categoryPreset.Add(new KeyValue { key = kv.Key, value = kv.Value as string });
            var tree = Obj(Get(ex, "tree"));
            foreach (var kv in Obj(Get(tree, "display_parent"))) cfg.displayParent.Add(new KeyValue { key = kv.Key, value = kv.Value as string });
            foreach (var kv in Obj(Get(tree, "extra_parents"))) foreach (var v in Strings(kv.Value)) cfg.extraParents.Add(new KeyValue { key = kv.Key, value = v });
            foreach (var o in Arr(Get(tree, "sections"))) cfg.sections.Add(S(Obj(o), "category"));
            var op = Obj(Get(ex, "opacity"));
            cfg.opacityStep = (float)N(op, "step", 0.05); cfg.ghostLevel = (float)N(op, "ghost_level", 0.2);
            foreach (var v in Arr(Get(op, "quest_levels"))) if (v is double dd) cfg.questOpacityLevels.Add((float)dd);
            var bl = Obj(Get(ex, "basic_labels"));
            cfg.basicLabelMax = (int)N(bl, "max", 8); cfg.basicLabelConcepts.AddRange(Strings(Get(bl, "concepts")));
            cat.explorer = cfg;
            log.AppendLine($"OK    explorer config: {cfg.layers.Count} layers, {cfg.presets.Count} view presets, default '{cfg.defaultPreset}', {cfg.displayParent.Count + cfg.extraParents.Count} tree placements");
        }

        public static AnatomyEducationCatalog Import(StringBuilder log)
        {
            if (!File.Exists(JsonPath)) { log.AppendLine("FAIL  education JSON missing: " + JsonPath); return null; }
            var root = Obj(Parse(File.ReadAllText(JsonPath, Encoding.UTF8)));
            var cat = AssetDatabase.LoadAssetAtPath<AnatomyEducationCatalog>(AssetPath);
            bool created = cat == null;
            if (created) cat = ScriptableObject.CreateInstance<AnatomyEducationCatalog>();
            cat.version = S(root, "version");
            cat.reviewStatus = S(root, "review_status");
            cat.categories.Clear(); cat.concepts.Clear(); cat.sources.Clear(); cat.uiStrings.Clear();
            foreach (var kv in Obj(Get(root, "categories")))
            {
                var d = Obj(kv.Value); var p = Obj(Get(d, "preset"));
                cat.categories.Add(new EducationCategory
                {
                    id = kv.Key, order = (int)N(d, "order"), active = Get(d, "active") is bool a ? a : true, view = S(d, "view"),
                    showLandmarks = B(p, "landmarks"), name = Names(Get(d, "names")),
                    selectableLayers = Strings(Get(p, "selectable_layers")), visibleLayers = Strings(Get(p, "visible_layers")), referenceLayers = Strings(Get(p, "reference_layers"))
                });
            }
            cat.categories.Sort((a, b) => a.order.CompareTo(b.order));
            foreach (var kv in Obj(Get(root, "sources")))
            {
                var d = Obj(kv.Value);
                cat.sources.Add(new EducationSource { id = kv.Key, title = S(d, "title"), url = S(d, "url"), kind = S(d, "kind") });
            }
            foreach (var kv in Obj(Get(root, "ui_strings")))
                cat.uiStrings.Add(new UiString { key = kv.Key, text = Names(kv.Value) });
            int withText = 0;
            foreach (var o in Arr(Get(root, "concepts")))
            {
                var d = Obj(o); var info = Obj(Get(d, "info")); var rel = Obj(Get(d, "related")); var pages = Obj(Get(d, "course_pages"));
                var text = Get(info, "text");
                var c = new EducationConcept
                {
                    conceptId = S(d, "concept_id"), category = S(d, "category"), role = S(d, "role"), layer = S(d, "layer"), laterality = S(d, "laterality"),
                    name = Names(Get(d, "names")), hasWholeStructureLabel = Get(d, "whole_structure_label") != null,
                    modelStatus = S(d, "model_status"), licenseStatus = S(d, "license_status"), selectionIds = Strings(Get(d, "selection_ids")),
                    coursePages = S(pages, "all"), coursePagesText = Strings(Get(pages, "text")), coursePagesVisual = Strings(Get(pages, "visual")),
                    hasInfoText = text != null, infoText = text != null ? Names(text) : new LocalizedName(),
                    infoStatus = S(info, "status"), sources = Strings(Get(info, "sources")), infoNote = S(info, "note"), reviewStatus = S(info, "review_status"),
                    parent = Strings(Get(rel, "parent")), children = Strings(Get(rel, "children")), modelContacts = Strings(Get(rel, "model_contacts")),
                };
                var fl = Obj(Get(info, "fields"));
                if (Get(fl, "definition") != null) { c.hasDefinition = true; c.definition = Names(Get(fl, "definition")); }
                if (Get(fl, "location") != null) { c.hasLocation = true; c.location = Names(Get(fl, "location")); }
                if (Get(fl, "function") != null) { c.hasFunction = true; c.function = Names(Get(fl, "function")); }
                if (c.hasInfoText) withText++;
                cat.concepts.Add(c);
            }
            ImportExplorer(cat, Obj(Get(root, "explorer")), log);
            cat.InvalidateIndex();
            if (created) AssetDatabase.CreateAsset(cat, AssetPath);
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            log.AppendLine($"OK    education catalog: {cat.concepts.Count} concepts, {withText} info texts (all pending expert review), {cat.categories.Count} categories, {cat.sources.Count} sources");
            return cat;
        }
    }
}
