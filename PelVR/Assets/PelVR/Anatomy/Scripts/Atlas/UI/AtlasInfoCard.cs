using System;
using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using PelVR.UI;
using TMPro;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>What is known about the selected structure, with the same fields and draft notice as the desktop explorer.</summary>
    public class AtlasInfoCard : AtlasPanel
    {
        readonly HashSet<string> open = new HashSet<string>();
        public AtlasInfoCard(AtlasUI ui) : base(ui, "card") { }

        public override bool Wanted => UI.CardOpen && HasContent(UI);
        public static bool HasContent(AtlasUI ui) => ui.Explorer.Multi.Primary != null || ui.InfoOnly != null;

        protected override void Build()
        {
            var primary = Explorer.Multi.Primary;
            var concept = primary != null ? Explorer.ConceptOf(primary) : UI.InfoOnly;
            if (primary == null && concept == null) return;

            var header = Row(Root);
            var title = Label(header, primary != null ? primary.GetName(Language) : concept.name.Get(Language), Kit.titleSize, ThemeColor.TextPrimary, FontStyles.Bold);
            Size(title.gameObject, flexible: 1f);
            Button(header, null, () => UI.SetCard(false), "right", 60f, 60f, ghost: true);
            string latin = concept != null ? concept.name.la : primary.Name?.la;
            if (!string.IsNullOrEmpty(latin) && Language != AnatomyLanguage.Latin) Label(Root, latin, Kit.bodySize, ThemeColor.AccentSoft, FontStyles.Italic);

            if (primary != null && concept != null && Explorer.HasSides(concept))
            {
                var sides = EqualRow(Root);
                foreach (var (side, key) in new[] { ((string)null, "both_sides"), ("L", "left"), ("R", "right") })
                {
                    var s = side;
                    var b = Button(sides, Ui(key), () => Explorer.SetPrimarySide(s), height: Kit.rowHeight);
                    b.SetOn(s == null ? primary.Side == "both" || primary.Kind == ConceptEntryKind.Bilateral : primary.Side == s);
                }
            }

            var body = Scroll(Root, UI.Layout.Get(Id).maxHeight);
            if (concept != null) Concept(body, primary, concept);
            else if (UI.ShowTechnical && Explorer.Mode == ExplorerMode.Atlas)
                Collapsible(body, "show_technical", $"selection: {primary.Key}\nkind: {primary.Kind}\nmesh: {string.Join(", ", Explorer.Selection.StructuresOf(primary))}");
            Selected(body);
            FitScroll(body);
        }

        // Short cards stay short; long ones scroll.
        void FitScroll(RectTransform body)
        {
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(Root);
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(body);
            var scroll = body.GetComponentInParent<UnityEngine.UI.ScrollRect>();
            Size(scroll.gameObject, height: Mathf.Min(body.rect.height + 4f, UI.Layout.Get(Id).maxHeight));
        }

        void Concept(RectTransform body, ConceptEntry primary, EducationConcept concept)
        {
            Label(body, Ui("pending_review"), Kit.smallSize, ThemeColor.AccentSoft, FontStyles.Bold);
            bool any = false;
            void Field(bool has, string key, LocalizedName text)
            {
                string value = has ? text.Get(Language) : null;
                if (string.IsNullOrEmpty(value)) return;
                Label(body, Ui(key), Kit.smallSize, ThemeColor.AccentSoft, FontStyles.Bold);
                Label(body, value, Kit.bodySize, ThemeColor.TextPrimary);
                any = true;
            }
            Field(concept.hasDefinition, "definition", concept.definition);
            Field(concept.hasLocation, "location", concept.location);
            Field(concept.hasFunction, "function", concept.function);
            if (!any && concept.hasInfoText)
            {
                Label(body, concept.infoText.Get(Language), Kit.bodySize, ThemeColor.TextPrimary);
                any = true;
            }
            if (!any) Label(body, Ui(UI.Atlas.Session.HasDescriptions ? "no_description" : "no_descriptions"), Kit.bodySize, ThemeColor.TextMuted, FontStyles.Italic);
            if (!concept.IsAvailable) Label(body, Ui("not_in_model"), Kit.smallSize, ThemeColor.TextMuted, FontStyles.Italic);

            var education = Explorer.Education;
            var groups = new List<EducationConcept>();
            foreach (var id in concept.parent) { var p = education.Get(id); if (p != null) groups.Add(p); }
            Links(body, "group", groups);
            var related = new List<EducationConcept>();
            void Relate(string[] ids)
            {
                foreach (var id in ids)
                {
                    var r = education.Get(id);
                    if (r != null && AnatomyEducationCatalog.IsLearningItem(r) && !related.Contains(r)) related.Add(r);
                }
            }
            Relate(concept.children);
            Relate(concept.modelContacts);
            Links(body, "related", related);
            if (!string.IsNullOrEmpty(concept.coursePages)) Label(body, $"{Ui("course_pages")}: {concept.coursePages}", Kit.smallSize, ThemeColor.TextMuted);

            if (concept.sources.Length > 0)
            {
                var lines = new List<string>();
                foreach (var s in concept.sources)
                {
                    var source = education.GetSource(s);
                    int colon = s.IndexOf(':');
                    lines.Add("• " + (source != null ? source.title : s) + (colon >= 0 ? " (" + s.Substring(colon + 1) + ")" : ""));
                }
                Collapsible(body, "sources", string.Join("\n", lines));
            }
            var model = new List<string>();
            if (primary != null)
            {
                var mesh = Explorer.Selection.Database.GetMesh(primary.PrimaryStructureId ?? (primary.Parts.Count > 0 ? primary.Parts[0].StructureId : ""));
                if (mesh != null && !string.IsNullOrEmpty(mesh.geometrySource)) model.Add(mesh.geometrySource);
                if (mesh != null && mesh.licensePending) model.Add(Explorer.Selection.Database.Ui("license_pending", Language));
            }
            if (concept.modelContacts.Length > 0) model.Add(Ui("model_contacts_note"));
            if (model.Count > 0) Collapsible(body, "model_info", string.Join("\n", model));
            if (Explorer.Mode == ExplorerMode.Atlas && UI.ShowTechnical)
                Collapsible(body, "show_technical", "concept_id: " + concept.conceptId
                    + (primary != null ? "\nselection: " + primary.Key + "\nmesh: " + string.Join(", ", Explorer.Selection.StructuresOf(primary)) : "")
                    + $"\nmodel: {concept.modelStatus} | {concept.licenseStatus} | {concept.reviewStatus}"
                    + (string.IsNullOrEmpty(concept.infoNote) ? "" : "\n" + concept.infoNote));
        }

        const int ShownLinks = 4;

        void Links(RectTransform body, string key, List<EducationConcept> concepts)
        {
            if (concepts.Count == 0) return;
            Label(body, Ui(key), Kit.smallSize, ThemeColor.AccentSoft, FontStyles.Bold);
            bool all = open.Contains(key) || concepts.Count <= ShownLinks + 1;
            RectTransform row = null;
            for (int i = 0; i < concepts.Count && (all || i < ShownLinks); i++)
            {
                if (i % 2 == 0) row = EqualRow(body, 6f);
                var c = concepts[i];
                var entry = Explorer.ResolveConcept(c, null);
                var b = Button(row, c.name.Get(Language), () => { if (entry != null) Explorer.SelectEntry(entry); else UI.ShowInfo(c); }, width: 200f, height: Kit.rowHeight);
                if (entry == null) b.Label.fontStyle = FontStyles.Italic;
            }
            if (!all) Button(body, "+" + (concepts.Count - ShownLinks), () => { open.Add(key); Invalidate(); }, height: Kit.rowHeight);
        }

        void Collapsible(RectTransform body, string key, string text)
        {
            bool shown = open.Contains(key);
            Button(body, Ui(key), () => { if (!open.Remove(key)) open.Add(key); Invalidate(); }, shown ? "down" : "right", height: Kit.rowHeight, alignment: TextAlignmentOptions.MidlineLeft);
            if (shown) Label(body, text, Kit.smallSize, ThemeColor.TextMuted);
        }

        void Selected(RectTransform body)
        {
            var items = Explorer.Multi.Items;
            if (items.Count < 2 && !Explorer.Multi.MultiMode) return;
            Label(body, $"{Ui("selected_items")} ({items.Count})", Kit.smallSize, ThemeColor.AccentSoft, FontStyles.Bold);
            foreach (var item in items)
            {
                var e = item;
                var row = Row(body, 4f);
                var name = Label(row, e.GetName(Language), Kit.smallSize, ThemeColor.TextPrimary);
                Size(name.gameObject, flexible: 1f);
                Button(row, null, () => Explorer.Deselect(e), "clear", 56f, Kit.rowHeight, ghost: true);
            }
        }
    }

    /// <summary>Brings a closed info card back.</summary>
    public class AtlasInfoTab : AtlasPanel
    {
        public AtlasInfoTab(AtlasUI ui) : base(ui, "cardtab") { }
        public override bool Wanted => !UI.CardOpen && AtlasInfoCard.HasContent(UI);
        protected override float Padding => 14f;
        protected override void Build() => Button(Root, Ui("definition"), () => UI.SetCard(true), "info", 140f, 104f, stacked: true);
    }
}
