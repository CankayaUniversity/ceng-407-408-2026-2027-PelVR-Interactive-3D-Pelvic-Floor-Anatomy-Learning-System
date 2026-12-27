using PelVR.Anatomy.Explorer;
using PelVR.UI;
using TMPro;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>Name, explorer mode, selection level, language and label settings, close book.</summary>
    public class AtlasTopBar : AtlasPanel
    {
        public AtlasTopBar(AtlasUI ui) : base(ui, "topbar") { }
        protected override bool Horizontal => true;

        protected override void Build()
        {
            Label(Root, "PelVR", Kit.headingSize * 1.15f, ThemeColor.TextPrimary, FontStyles.Bold).textWrappingMode = TextWrappingModes.NoWrap;
            if (UI.Compact)
            {
                Button(Root, Ui("reset_view"), UI.ResetView, "reset");
                if (UI.SmallPanels) Button(Root, Ui("large_panels"), () => UI.SmallPanels = false, "expand");
                Button(Root, Ui("hide_panels"), () => UI.PanelsHidden = true, "panels");
                Button(Root, Ui("close_book"), UI.Atlas.Close, "book");
                return;
            }
            var modes = Row(Root, 6f);
            foreach (var mode in new[] { ExplorerMode.Learning, ExplorerMode.Atlas })
            {
                var m = mode;
                var b = Button(modes, Ui(m == ExplorerMode.Learning ? "learning_mode" : "atlas_mode"), () => Explorer.SetMode(m));
                Bind(b.Button, () => b.SetOn(Explorer.Mode == m));
            }
            var levels = Row(Root, 6f);
            foreach (var (level, key) in new[] { (SelectionLevel.WholeBone, "level_whole"), (SelectionLevel.Region, "level_region"), (SelectionLevel.Detail, "level_detail") })
            {
                var l = level;
                var b = Button(levels, Ui(key), () => Explorer.SetSelectionLevel(l));
                Bind(b.Button, () => b.SetOn(Explorer.Selection.Level == l));
            }
            var labels = Explorer.Labels.Mode;
            var settings = Button(Root, ExplorerLanguage.Code(Language) + " · " + Ui(AtlasTrayPanel.LabelKey(labels)),
                () => UI.Tray = UI.Tray == AtlasTray.Settings ? AtlasTray.None : AtlasTray.Settings, "down");
            Bind(settings.Button, () => settings.SetOn(UI.Tray == AtlasTray.Settings));
            var room = Row(Root, 6f);
            Button(room, null, UI.ResetView, "reset");
            Button(room, null, () => UI.SmallPanels = true, "compact");
            Button(room, null, () => UI.PanelsHidden = true, "panels");
            Button(Root, Ui("close_book"), UI.Atlas.Close, "book");
        }
    }

    /// <summary>Shown for a moment after the panels were hidden: how to get them back.</summary>
    public class AtlasHint : AtlasPanel
    {
        public AtlasHint(AtlasUI ui) : base(ui, "hint") { }
        public override bool Wanted => UI.HintWanted;
        protected override void Build() => Label(Root, Ui("panels_hint"), Kit.bodySize, ThemeColor.TextPrimary, alignment: TextAlignmentOptions.Center);
    }

    /// <summary>Tools for the selection and the view. Selection tools appear only while something is selected.</summary>
    public class AtlasToolbar : AtlasPanel
    {
        public AtlasToolbar(AtlasUI ui) : base(ui, "toolbar") { }
        protected override bool Horizontal => true;

        protected override void Build()
        {
            bool Any() => Explorer.Multi.Items.Count > 0;
            if (Any())
            {
                var actions = Row(Root, 6f);
                Tool(actions, Ui("focus"), "focus", () => Explorer.Focus(), Any);
                Tool(actions, Ui("hide"), "hide", Explorer.HideSelected, Any);
                Tool(actions, Ui("isolate"), "isolate", () => Overlay(AnatomyViewStateService.Overlay.Isolate), Any,
                    () => Explorer.View.ActiveOverlay == AnatomyViewStateService.Overlay.Isolate);
                Tool(actions, Ui("ghost_others"), "ghost", () => Overlay(AnatomyViewStateService.Overlay.GhostOthers), Any,
                    () => Explorer.View.ActiveOverlay == AnatomyViewStateService.Overlay.GhostOthers);
                Separator(Root);
            }
            var selection = Row(Root, 6f);
            Tool(selection, Ui("multi_select"), "multi", () => Explorer.SetMultiSelect(!Explorer.Multi.MultiMode), null, () => Explorer.Multi.MultiMode);
            if (Any()) Tool(selection, Ui("clear_selection"), "clear", Explorer.ClearSelection, Any);
            Separator(Root);
            var history = Row(Root, 6f);
            Tool(history, Ui("undo"), "undo", Explorer.Undo, () => Explorer.View.CanUndo);
            Tool(history, Ui("redo"), "redo", Explorer.Redo, () => Explorer.View.CanRedo);
            Separator(Root);
            var view = Row(Root, 6f);
            Tool(view, Ui(AtlasUI.ViewKey(UI.View)), "view", () => Toggle(AtlasTray.View), null, () => UI.Tray == AtlasTray.View);
            Tool(view, Ui("more"), "more", () => Toggle(AtlasTray.More), null, () => UI.Tray == AtlasTray.More);
        }

        void Toggle(AtlasTray tray) => UI.Tray = UI.Tray == tray ? AtlasTray.None : tray;

        // Pressing an active one again goes back to the user's own visibility.
        void Overlay(AnatomyViewStateService.Overlay overlay)
        {
            if (Explorer.View.ActiveOverlay == overlay) Explorer.RestorePreviousVisibility();
            else if (overlay == AnatomyViewStateService.Overlay.Isolate) Explorer.IsolateSelected();
            else Explorer.GhostOthers();
        }
    }

    /// <summary>Small panels opened from the bars: language and labels, view directions, and less used tools.</summary>
    public class AtlasTrayPanel : AtlasPanel
    {
        readonly AtlasTray tray;
        public AtlasTrayPanel(AtlasUI ui, AtlasTray which, string pose) : base(ui, pose) => tray = which;
        public override bool Wanted => UI.Tray == tray;

        public static string LabelKey(LabelMode mode) =>
            mode == LabelMode.Off ? "labels_off" : mode == LabelMode.Selected ? "labels_selected" : "labels_basic";

        protected override void Build()
        {
            if (tray == AtlasTray.Settings) BuildSettings();
            else if (tray == AtlasTray.Credits) BuildCredits();
            else if (tray == AtlasTray.View) BuildViews();
            else BuildMore();
        }

        void BuildSettings()
        {
            Label(Root, Ui("language"), Kit.smallSize, ThemeColor.AccentSoft, FontStyles.Bold);
            var languages = EqualRow(Root);
            foreach (var language in new[] { AnatomyLanguage.English, AnatomyLanguage.Turkish, AnatomyLanguage.Portuguese, AnatomyLanguage.Latin })
            {
                var l = language;
                var b = Button(languages, ExplorerLanguage.Code(l), () => Explorer.SetLanguage(l));
                Bind(b.Button, () => b.SetOn(Language == l));
            }
            Label(Root, Ui("labels"), Kit.smallSize, ThemeColor.AccentSoft, FontStyles.Bold);
            var labels = EqualRow(Root);
            foreach (var mode in new[] { LabelMode.Off, LabelMode.Selected, LabelMode.Basic })
            {
                var m = mode;
                var b = Button(labels, Ui(LabelKey(m)), () => { Explorer.SetLabelMode(m); UI.Invalidate<AtlasTopBar>(); });
                Bind(b.Button, () => b.SetOn(Explorer.Labels.Mode == m));
            }
            if (AnatomyCredits.Current != null) Button(Root, Ui("model_info"), () => UI.Tray = AtlasTray.Credits, "info", height: Kit.rowHeight, ghost: true);
            if (Explorer.Mode != ExplorerMode.Atlas) return;
            var landmarks = Button(Root, Ui("show_all_landmarks"), () => Explorer.ShowAllLandmarks(!Explorer.AllLandmarksShown));
            Bind(landmarks.Button, () => landmarks.SetOn(Explorer.AllLandmarksShown));
        }

        void BuildCredits()
        {
            var header = Row(Root);
            Size(Label(header, Ui("model_info"), Kit.headingSize, ThemeColor.TextPrimary, FontStyles.Bold).gameObject, flexible: 1f);
            Button(header, null, () => UI.Tray = AtlasTray.None, "clear", 60f, 60f, ghost: true);
            foreach (var entry in AnatomyCredits.Current.For(Explorer.Selection.Database))
            {
                Label(Root, entry.title, Kit.smallSize, ThemeColor.TextPrimary, FontStyles.Bold);
                Label(Root, $"{entry.creator}\n{entry.link}\n{entry.licence}. {entry.changes}", Kit.smallSize * 0.86f, ThemeColor.TextMuted);
            }
        }

        void BuildViews()
        {
            var views = new[] { AnatomicalView.Anterior, AnatomicalView.Posterior, AnatomicalView.Superior, AnatomicalView.Inferior, AnatomicalView.LeftLateral, AnatomicalView.RightLateral };
            for (int i = 0; i < views.Length; i += 3)
            {
                var row = EqualRow(Root);
                for (int k = i; k < i + 3; k++)
                {
                    var view = views[k];
                    var b = Button(row, Ui(AtlasUI.ViewKey(view)), () => { UI.SetView(view); UI.Tray = AtlasTray.None; }, width: 180f);
                    Bind(b.Button, () => b.SetOn(UI.View == view));
                }
            }
            var last = EqualRow(Root);
            var back = Button(last, Ui("previous_view"), Explorer.BackCamera);
            Bind(back.Button, () => back.SetEnabled(Explorer.FocusService.CanGoBack));
            Button(last, Ui("reset_view"), () => { UI.ResetView(); UI.Tray = AtlasTray.None; });
        }

        void BuildMore()
        {
            var first = EqualRow(Root);
            var show = Button(first, Ui("show"), Explorer.ShowSelected, width: 270f);
            Bind(show.Button, () => show.SetEnabled(Explorer.Multi.Items.Count > 0));
            var restore = Button(first, Ui("restore_view"), Explorer.RestorePreviousVisibility, width: 270f);
            Bind(restore.Button, () => restore.SetEnabled(Explorer.View.ActiveOverlay != AnatomyViewStateService.Overlay.None || Explorer.View.HasFocusOccluders));
            var panels = EqualRow(Root);
            Button(panels, Ui("hide_panels"), () => { UI.Tray = AtlasTray.None; UI.PanelsHidden = true; }, "panels", width: 270f);
            var small = Button(panels, Ui("small_panels"), () => UI.SmallPanels = !UI.SmallPanels, "compact", width: 270f);
            Bind(small.Button, () => small.SetOn(UI.SmallPanels));
            var second = EqualRow(Root);
            Button(second, Ui("show_all"), Explorer.ShowAll, width: 270f);
            Button(second, Ui("reset_all"), () => { UI.Atlas.Model.Parts.PutTogether(); Explorer.ResetAll(); UI.SetView(AnatomicalView.Anterior); UI.Tray = AtlasTray.None; }, width: 270f);
        }
    }
}
