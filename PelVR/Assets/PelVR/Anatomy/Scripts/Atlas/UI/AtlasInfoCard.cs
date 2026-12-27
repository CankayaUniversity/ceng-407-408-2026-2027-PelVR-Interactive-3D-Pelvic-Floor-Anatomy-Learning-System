using System;
using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using PelVR.UI;
using TMPro;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>What is known about the selected structure, as far as the data has it. Review states, course pages and sources stay in the data.</summary>
    public class AtlasInfoCard : AtlasPanel
    {
        readonly HashSet<string> open = new HashSet<string>();
        float scrolledTo;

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
            body.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().spacing = Kit.sectionSpacing;
            if (concept != null) Concept(body, primary, concept);
            else Label(body, Ui("no_description"), Kit.bodySize, ThemeColor.TextMuted, FontStyles.Italic);
            Selected(body);
            FitScroll(body);
            body.anchoredPosition = new Vector2(body.anchoredPosition.x, scrolledTo); // unfolding a list keeps the place in the text
            scrolledTo = 0f;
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
            var fields = StructureCard.Fields(concept, primary, Explorer.Selection.Database, Ui, Language);
            foreach (var field in fields)
            {
                var part = Column(body, 2f);
                if (field.Heading != null) Heading(part, field.InEnglish ? $"{field.Heading}  <size=80%><color=#{Faint}>{ExplorerLanguage.Code(AnatomyLanguage.English)}</color></size>" : field.Heading);
                Label(part, field.Text, Kit.bodySize, ThemeColor.TextPrimary).lineSpacing = Kit.bodyLineSpacing;
            }
            if (fields.Count == 0) Label(body, Ui(UI.Atlas.Session.HasDescriptions ? "no_description" : "no_descriptions"), Kit.bodySize, ThemeColor.TextMuted, FontStyles.Italic);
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
        }

        static string Faint => ColorUtility.ToHtmlStringRGB(Theme.Get(ThemeColor.TextMuted));

        void Heading(Transform parent, string text) => Label(parent, text, Kit.smallSize, ThemeColor.AccentSoft, FontStyles.Bold);

        const int ShownLinks = 4;

        /// <summary>Names of other structures, two in a row where they fit. A long list starts folded and says how many there are.</summary>
        void Links(RectTransform body, string key, List<EducationConcept> concepts)
        {
            if (concepts.Count == 0) return;
            var part = Column(body, 6f);
            bool folds = concepts.Count > ShownLinks + 1, all = !folds || open.Contains(key);
            Heading(part, folds ? $"{Ui(key)} ({concepts.Count})" : Ui(key));
            float half = (UI.Layout.Get(Id).width - 2f * Padding) * 0.5f - 24f;
            RectTransform row = null;
            int inRow = 0;
            for (int i = 0; i < concepts.Count && (all || i < ShownLinks); i++)
            {
                var c = concepts[i];
                var entry = Explorer.ResolveConcept(c, null);
                string name = c.name.Get(Language);
                bool wide = name.Length * Kit.buttonSize * UITheme.TextScale * 0.5f > half * 1.35f; // would need more than two lines
                if (row == null || inRow == 2 || wide) { row = EqualRow(part, 6f); inRow = 0; }
                var b = Button(row, name, () => { if (entry != null) Explorer.SelectEntry(entry); else UI.ShowInfo(c); }, width: wide ? half * 2f : half, height: Kit.rowHeight);
                inRow = wide ? 2 : inRow + 1;
                if (entry == null) b.Label.fontStyle = FontStyles.Italic;
            }
            if (folds) Button(part, all ? Ui("hide") : $"{Ui("show_all")} ({concepts.Count})", () => { if (!open.Remove(key)) open.Add(key); scrolledTo = body.anchoredPosition.y; Invalidate(); },
                all ? null : "down", height: Kit.rowHeight, ghost: true);
        }

        void Selected(RectTransform body)
        {
            var items = Explorer.Multi.Items;
            if (items.Count < 2 && !Explorer.Multi.MultiMode) return;
            var part = Column(body, 4f);
            Heading(part, $"{Ui("selected_items")} ({items.Count})");
            foreach (var item in items)
            {
                var e = item;
                var row = Row(part, 4f);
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
