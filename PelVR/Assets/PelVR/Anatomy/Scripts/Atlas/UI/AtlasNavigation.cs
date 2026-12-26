using System;
using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using PelVR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>Left navigation: a narrow rail that opens one section beside it.</summary>
    public class AtlasNavigation : AtlasPanel
    {
        static readonly (AtlasSection section, string key, string icon)[] Sections =
        {
            (AtlasSection.Layers, "layers", "layers"), (AtlasSection.Views, "views", "views"), (AtlasSection.Structures, "structures", "list"),
            (AtlasSection.Pelvimetry, "pelvimetry_tool", "ruler"), (AtlasSection.Assembly, "assembly", "parts"),
        };

        readonly HashSet<string> expanded = new HashSet<string>();
        readonly HashSet<string> expandedLayers = new HashSet<string>();
        RectTransform list, layers;
        string search = string.Empty;
        bool extraOpen, sliderHeld;

        public AtlasNavigation(AtlasUI ui) : base(ui, "navigation") { }

        bool Open => UI.Section != AtlasSection.None;
        protected override bool Horizontal => true;
        protected override float Padding => 20f;
        float ContentWidth => UI.Layout.Get("section").width;
        float ListHeight => UI.Layout.Get("section").maxHeight;

        protected override void Build()
        {
            list = layers = null;
            Root.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            var rail = Column(Root);
            foreach (var (section, key, icon) in Sections)
            {
                var s = section;
                var b = Open
                    ? Button(rail, null, () => Choose(s), icon, 72f, 76f)
                    : Button(rail, Ui(key), () => Choose(s), icon, 140f, 104f, stacked: true);
                Bind(b.Button, () => b.SetOn(UI.Section == s || (s == AtlasSection.Assembly && UI.Atlas.Disassembling)));
            }
            if (!Open) return;

            var content = Column(Root);
            Size(content.gameObject, ContentWidth);
            var header = Row(content);
            var title = Label(header, Ui(Array.Find(Sections, x => x.section == UI.Section).key), Kit.headingSize, ThemeColor.TextPrimary, FontStyles.Bold);
            Size(title.gameObject, flexible: 1f);
            Button(header, null, () => UI.Section = AtlasSection.None, "clear", 60f, 60f, ghost: true);

            switch (UI.Section)
            {
                case AtlasSection.Layers: BuildLayers(content); break;
                case AtlasSection.Views: BuildViews(content); break;
                case AtlasSection.Structures: BuildStructures(content); break;
                case AtlasSection.Pelvimetry: BuildPelvimetry(content); break;
                case AtlasSection.Assembly: BuildAssembly(content); break;
            }
        }

        void Choose(AtlasSection section) => UI.Section = UI.Section == section ? AtlasSection.None : section;

        // ------------------------------------------------------------------ layers

        void BuildLayers(Transform content)
        {
            var whole = Button(content, $"{Ui("whole_model")} ({Explorer.Selection.Bindings.Count})", Explorer.ShowWholeModel);
            Bind(whole.Button, () => whole.SetOn(Explorer.ActivePresetId == "whole_model"));
            layers = expandedLayers.Count > 0 || Explorer.View.Hidden.Count > 0 ? Scroll(content, ListHeight) : Column(content, 4f);
            FillLayers();
        }

        void FillLayers()
        {
            Clear(layers);
            var counts = Explorer.View.MeshCountByLayer();
            foreach (var def in Explorer.Config.layers)
            {
                var layer = def.id;
                if (!def.active || !Explorer.View.LayerHasGeometry(layer))
                {
                    Label(layers, $"{def.name.Get(Language)} — {Ui("coming_later")}", Kit.smallSize, ThemeColor.TextMuted, FontStyles.Italic).margin = new Vector4(12f, 8f, 0f, 8f);
                    continue;
                }
                LayerSetting State() => Explorer.View.GetLayer(layer);
                bool Visible() => State().visible && State().opacity > 0f;
                var row = Row(layers, 4f);
                var eye = Button(row, null, () => Explorer.SetLayerVisible(layer, !Visible()), "eye", 56f, Kit.rowHeight);
                Bind(eye.Button, () => eye.Icon.sprite = Kit.GetIcon(Visible() ? "eye" : "eyeoff"));
                counts.TryGetValue(layer, out int count);
                ListRow(row, $"{def.name.Get(Language)} ({count})", () => { if (!expandedLayers.Remove(layer)) expandedLayers.Add(layer); Invalidate(); });
                var slider = Slider(row, 150f, Visible() ? State().opacity : 0f, v => Explorer.SetLayerOpacity(layer, v, false),
                    () => { sliderHeld = true; Explorer.View.BeginEdit(); }, () => { sliderHeld = false; Explorer.View.EndEdit(); });
                Bind(slider, () => { if (!sliderHeld) slider.SetValueWithoutNotify(Visible() ? State().opacity : 0f); });
                var percent = Label(row, "", Kit.smallSize, ThemeColor.TextMuted, alignment: TextAlignmentOptions.MidlineRight);
                Size(percent.gameObject, 66f);
                Bind(percent, () => percent.text = Mathf.RoundToInt((Visible() ? State().opacity : 0f) * 100f) + "%");
                var pick = Button(row, null, () => Explorer.SetLayerSelectable(layer, !State().selectable), "check", 56f, Kit.rowHeight);
                Bind(pick.Button, () => { pick.Icon.sprite = Kit.GetIcon(State().selectable ? "check" : "lock"); pick.SetOn(State().selectable); });

                if (!expandedLayers.Contains(layer)) continue;
                foreach (var mesh in Explorer.Selection.Database.meshes)
                {
                    if (mesh.layer != layer) continue;
                    var entry = Explorer.Selection.Catalog.GetWhole(mesh.structureId);
                    if (entry == null) continue;
                    string id = mesh.structureId;
                    var item = Button(layers, entry.GetName(Language), () =>
                    {
                        if (Explorer.View.IsStructureHidden(id)) Explorer.View.ShowEntries(new[] { entry });
                        else Explorer.View.HideEntries(new[] { entry }, false);
                    }, "eye", height: Kit.rowHeight, ghost: true, alignment: TextAlignmentOptions.MidlineLeft);
                    Bind(item.Button, () => item.Icon.sprite = Kit.GetIcon(Explorer.View.IsStructureHidden(id) ? "eyeoff" : "eye"));
                }
            }
            HiddenItems();
        }

        void HiddenItems()
        {
            hiddenShown = Explorer.View.Hidden.Count;
            if (hiddenShown == 0) return;
            Label(layers, $"{Ui("hidden_items")} ({hiddenShown})", Kit.smallSize, ThemeColor.AccentSoft, FontStyles.Bold);
            foreach (var hidden in Explorer.View.Hidden)
            {
                var item = hidden;
                var entry = Explorer.Selection.Catalog.Get(item.key) ?? Explorer.Selection.Catalog.GetWhole(item.structureId);
                var row = Row(layers, 4f);
                var name = Label(row, entry != null ? entry.GetName(Language) : item.structureId, Kit.smallSize, ThemeColor.TextPrimary);
                Size(name.gameObject, flexible: 1f);
                Button(row, Ui("show"), () => Explorer.View.ShowHidden(item), height: Kit.rowHeight);
            }
            Button(layers, Ui("show_all_hidden"), Explorer.View.ShowAllHidden, height: Kit.rowHeight);
        }

        int hiddenShown;

        public void OnVisibilityChanged()
        {
            if (UI.Section == AtlasSection.Layers && !sliderHeld && hiddenShown != Explorer.View.Hidden.Count) Invalidate();
        }

        // ------------------------------------------------------------------ views

        void BuildViews(Transform content)
        {
            RectTransform row = null;
            int i = 0;
            foreach (var preset in Explorer.Config.presets)
            {
                if (i++ % 2 == 0) row = EqualRow(content);
                string id = preset.id;
                var b = Button(row, preset.name.Get(Language), () => Explorer.ApplyPreset(id), width: ContentWidth * 0.5f - 6f);
                Bind(b.Button, () => b.SetOn(Explorer.ActivePresetId == id));
            }
            Button(content, "+ " + Ui("save_custom"), () => { Explorer.SaveCustomView(); Invalidate(); }, ghost: true);
            if (Explorer.CustomView == null) return;
            var custom = Button(content, Ui("custom_view"), () => Explorer.ApplyPreset("custom"));
            Bind(custom.Button, () => custom.SetOn(Explorer.ActivePresetId == "custom"));
        }

        // ------------------------------------------------------------------ structures

        void BuildStructures(Transform content)
        {
            var input = UnityEngine.Object.Instantiate(Kit.inputPrefab, content, false).GetComponent<TMP_InputField>();
            Size(input.gameObject, height: Kit.buttonHeight);
            if (!input.TryGetComponent<KeyboardInputBinder>(out _)) input.gameObject.AddComponent<KeyboardInputBinder>();
            ((TMP_Text)input.placeholder).text = Ui("search");
            input.SetTextWithoutNotify(search);
            input.onValueChanged.AddListener(value => { search = value; RebuildList(); });

            RectTransform row = null;
            int i = 0;
            AtlasButton Chip(string text)
            {
                if (i++ % 3 == 0) row = EqualRow(content, 6f);
                return Button(row, text, null, width: ContentWidth / 3f - 6f, height: Kit.rowHeight);
            }
            var all = Chip(Ui("show_all"));
            all.Button.onClick.AddListener(() => { Explorer.SetCategory(null); UI.MarkChanged(); });
            Bind(all.Button, () => all.SetOn(Explorer.Category == null));
            foreach (var category in Explorer.Education.categories)
            {
                if (!category.active) continue; // organs: see the note under Layers
                string id = category.id;
                var chip = Chip(category.name.Get(Language));
                chip.Button.onClick.AddListener(() =>
                {
                    if (id == "pelvimetry") UI.Section = AtlasSection.Pelvimetry;
                    else Explorer.SetCategory(id);
                    UI.MarkChanged();
                });
                Bind(chip.Button, () => chip.SetOn(Explorer.Category == id));
            }
            var suggested = Button(content, Ui("category_view"), () => Explorer.ApplyCategoryView(), "view", height: Kit.rowHeight);
            Bind(suggested.Button, () => suggested.SetEnabled(Explorer.Category != null && Explorer.Config.PresetForCategory(Explorer.Category) != null));
            list = Scroll(content, ListHeight * 0.72f);
            RebuildList();
        }

        public void RebuildList()
        {
            if (list == null) return;
            Clear(list);
            if (!string.IsNullOrWhiteSpace(search)) SearchResults();
            else if (Explorer.Mode == ExplorerMode.Learning) LearningTree();
            else AtlasEntries();

            var extra = ListRow(list, Ui("extra_info"), () => { extraOpen = !extraOpen; RebuildList(); });
            extra.Label.fontStyle = FontStyles.Bold;
            if (!extraOpen) return;
            foreach (var concept in Explorer.AdditionalInfo())
            {
                if (Explorer.Category != null && concept.category != Explorer.Category) continue;
                var c = concept;
                ListRow(list, c.name.Get(Language), () => UI.ShowInfo(c), 1, () => UI.InfoOnly == c).Label.fontStyle = FontStyles.Italic;
            }
        }

        void Heading(string text) => Label(list, text, Kit.smallSize, ThemeColor.AccentSoft, FontStyles.Bold).margin = new Vector4(8f, 8f, 0f, 2f);

        const int MaxResults = 60;

        void SearchResults()
        {
            int shown = 0;
            if (Explorer.Mode == ExplorerMode.Learning)
            {
                foreach (var concept in Explorer.Education.Search(search, Explorer.Category))
                    if (shown++ < MaxResults) ConceptRow(concept, 0);
                return;
            }
            string wanted = AnatomyEducationCatalog.Normalize(search);
            foreach (var entry in Explorer.Selection.Catalog.Entries)
                if (shown < MaxResults && AnatomyEducationCatalog.Normalize(entry.GetName(Language)).Contains(wanted)) { EntryRow(entry, 0); shown++; }
        }

        void LearningTree()
        {
            foreach (var section in Explorer.Config.sections)
            {
                if (section == "pelvimetry" || (Explorer.Category != null && Explorer.Category != section)) continue;
                var category = Explorer.Education.GetCategory(section);
                Heading(category != null ? category.name.Get(Language) : section);
                foreach (var node in Explorer.BuildTree(section)) TreeRow(node, 0, section + "/");
            }
        }

        void TreeRow(ExplorerV34Controller.TreeNode node, int depth, string path)
        {
            var concept = node.Concept;
            string key = path + concept.conceptId;
            bool open = expanded.Contains(key);
            void ToggleOpen() { if (!expanded.Remove(key)) expanded.Add(key); RebuildList(); }
            var row = Row(list, 2f);
            row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(depth * 24, 0, 0, 0);
            if (node.Children.Count > 0) Button(row, null, ToggleOpen, open ? "down" : "right", 48f, Kit.rowHeight, ghost: true);
            else Size(NewObject("Space", row), 48f, 1f);
            var b = ListRow(row, concept.name.Get(Language), () =>
            {
                if (node.Selectable) Explorer.SelectConcept(concept.conceptId);
                else ToggleOpen();
            }, 0, () => IsSelected(concept));
            if (depth == 0) b.Label.fontStyle = FontStyles.Bold;
            if (open) foreach (var child in node.Children) TreeRow(child, depth + 1, key + "/");
        }

        bool IsSelected(EducationConcept concept)
        {
            foreach (var entry in Explorer.Multi.Items) if (Explorer.ConceptOf(entry) == concept) return true;
            return false;
        }

        void ConceptRow(EducationConcept concept, int depth)
        {
            var entry = Explorer.ResolveConcept(concept, null);
            var b = ListRow(list, concept.name.Get(Language) + (entry == null ? " — " + Ui("not_in_model") : ""),
                () => { if (entry != null) Explorer.SelectEntry(entry); else UI.ShowInfo(concept); }, depth, () => IsSelected(concept));
            if (entry == null) b.Label.fontStyle = FontStyles.Italic;
        }

        void EntryRow(ConceptEntry entry, int depth) =>
            ListRow(list, entry.GetName(Language) + (UI.ShowTechnical ? "  [" + entry.Key + "]" : ""), () => Explorer.SelectEntry(entry), depth, () => Explorer.Multi.Contains(entry));

        void AtlasEntries()
        {
            var catalog = Explorer.Selection.Catalog;
            foreach (var def in Explorer.Config.layers)
            {
                if (!Explorer.Selection.Database.HasLayer(def.id) || (Explorer.Category != null && !InCategory(def.id, Explorer.Category))) continue;
                Heading(def.name.Get(Language));
                foreach (var mesh in Explorer.Selection.Database.meshes)
                {
                    if (mesh.layer != def.id) continue;
                    var whole = catalog.GetWhole(mesh.structureId);
                    if (whole == null) continue;
                    string key = "atlas/" + mesh.structureId;
                    bool open = expanded.Contains(key);
                    var parts = catalog.Entries.FindAll(e => e.PrimaryStructureId == mesh.structureId && e.Parts.Count == 1 && e != whole);
                    var row = Row(list, 2f);
                    if (parts.Count > 0)
                        Button(row, null, () => { if (!expanded.Remove(key)) expanded.Add(key); RebuildList(); }, open ? "down" : "right", 48f, Kit.rowHeight, ghost: true);
                    else Size(NewObject("Space", row), 48f, 1f);
                    ListRow(row, whole.GetName(Language), () => Explorer.SelectEntry(whole), 0, () => Explorer.Multi.Contains(whole));
                    if (open) foreach (var part in parts) EntryRow(part, 2);
                }
            }
            Heading(Ui("atlas_entries"));
            foreach (var e in catalog.Entries)
                if (e.Kind == ConceptEntryKind.Group || e.Kind == ConceptEntryKind.JointGroup || e.Kind == ConceptEntryKind.Bilateral) EntryRow(e, 0);
        }

        // Same grouping as the desktop explorer's list.
        static bool InCategory(string layer, string category)
        {
            switch (category)
            {
                case "bones": case "pelvimetry": return layer == "Bones";
                case "muscles": return layer == "Muscles";
                case "ligaments_support": return layer == "Ligaments" || layer == "ConnectiveTissue";
                case "joints": return layer == "Joints";
                default: return false;
            }
        }

        // ------------------------------------------------------------------ pelvimetry

        void BuildPelvimetry(Transform content)
        {
            var tool = Explorer.Pelvimetry;
            var rows = Scroll(content, ListHeight * 0.55f);
            foreach (var state in tool.States)
            {
                var s = state;
                var b = ListRow(rows, s.Record.name.Get(Language) + (s.Supported ? "" : " — " + Ui("measurement_not_computed")),
                    () => Explorer.ShowMeasurement(s.Record.id), 0, () => tool.Current == s);
                if (!s.Supported) b.Label.fontStyle = FontStyles.Italic;
            }
            var current = tool.Current;
            if (current != null)
            {
                Label(content, current.Record.name.Get(Language), Kit.bodySize, ThemeColor.TextPrimary, FontStyles.Bold);
                Label(content, current.Supported ? $"{Ui("model_value")}: {tool.ValueText(Language)}" : Ui("measurement_not_computed"), Kit.bodySize, ThemeColor.TextPrimary);
                if (!string.IsNullOrEmpty(current.Record.textbookReference))
                    Label(content, $"{Ui("textbook_reference")}: {current.Record.textbookReference}", Kit.smallSize, ThemeColor.TextMuted);
                Label(content, Ui("pending_review"), Kit.smallSize, ThemeColor.AccentSoft, FontStyles.Bold);
                if (current.Supported) Button(content, Ui("suitable_view"), Explorer.ApplyMeasurementView, "view");
            }
            Button(content, Ui("exit_pelvimetry"), () => UI.Section = AtlasSection.None, "clear");
        }

        // ------------------------------------------------------------------ assembly

        void BuildAssembly(Transform content)
        {
            var atlas = UI.Atlas;
            var parts = atlas.Model.Parts;
            var modes = EqualRow(content);
            var explore = Button(modes, Ui("explore"), () => atlas.SetDisassembling(false), "hand");
            var take = Button(modes, Ui("disassemble"), () => atlas.SetDisassembling(true), "parts");
            Bind(explore.Button, () => explore.SetOn(!atlas.Disassembling));
            Bind(take.Button, () => take.SetOn(atlas.Disassembling));
            var hint = Label(content, "", Kit.smallSize, ThemeColor.TextMuted);
            Bind(hint, () => hint.text = Ui(atlas.Disassembling ? "disassemble_hint" : "explore_hint"));
            var count = Label(content, "", Kit.bodySize, ThemeColor.TextPrimary, FontStyles.Bold);
            Bind(count, () => count.text = string.Format(Ui("detached"), parts.DetachedCount));
            Button(content, Ui("spread"), () => { if (atlas.SetDisassembling(true)) parts.SpreadParts(); }, "parts");
            var last = Button(content, Ui("restore_last"), parts.ResetLastPart, "undo");
            Bind(last.Button, () => last.SetEnabled(parts.LastPart != null));
            var all = Button(content, Ui("restore_all"), parts.ResetAll, "whole");
            Bind(all.Button, () => all.SetEnabled(parts.DetachedCount > 0));
        }
    }
}
