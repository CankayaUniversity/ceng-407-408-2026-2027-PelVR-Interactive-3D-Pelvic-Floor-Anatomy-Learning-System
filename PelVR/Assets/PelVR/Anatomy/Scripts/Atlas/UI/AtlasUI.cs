using System.Collections.Generic;
using PelVR.Anatomy.Explorer;
using PelVR.UI;
using UnityEngine;

namespace PelVR.Anatomy.Atlas
{
    public enum AtlasSection { None, Layers, Views, Structures, Pelvimetry, Assembly }
    public enum AtlasTray { None, Settings, View, More, Credits }

    /// <summary>
    /// The immersive lab interface: top bar, compact navigation with one section open at a time, info card for the selection and a
    /// toolbar that grows with it. It only calls the explorer's and the parts' public functions and holds no anatomy logic.
    /// </summary>
    [DisallowMultipleComponent]
    public class AtlasUI : MonoBehaviour
    {
        [SerializeField] AtlasLayout layout;
        [SerializeField] AtlasUIKit kit;

        readonly List<AtlasPanel> panels = new List<AtlasPanel>();
        AtlasSection section;
        AtlasTray tray;
        bool open, changed;
        ExplorerV34Controller explorer;

        public AtlasLayout Layout => layout;
        public AtlasUIKit Kit => kit;
        public ExplorerV34Controller Explorer => explorer;
        public AnatomyAtlasController Atlas { get; private set; }
        public Vector3 Eyes { get; private set; }
        public Vector3 Facing { get; private set; }
        public float TableHeight { get; private set; }
        public bool IsOpen => open;
        public IReadOnlyList<AtlasPanel> Panels => panels;

        readonly AtlasPanelArranger arranger = new AtlasPanelArranger();
        bool hidden, small, wasCompact;
        float hintUntil;

        /// <summary>
        /// Puts all panels away for a look at the model alone, and back as they were: open section, selection, layers, what the grip does and
        /// the model's place are not touched. A short note says how to get them back.
        /// </summary>
        public bool PanelsHidden
        {
            get => hidden;
            set
            {
                if (hidden == value) return;
                hidden = value;
                hintUntil = value ? Time.unscaledTime + kit.hintSeconds : 0f;
                if (value) CloseKeyboard();
                MarkChanged();
            }
        }

        public bool HintWanted => hidden && Time.unscaledTime < hintUntil;

        /// <summary>Small panels: the bar keeps only reset, panels and close, the navigation only its icons. Chosen by the user or because the model needs the room.</summary>
        public bool Compact => small || arranger.Crowded;
        public bool SmallPanels { get => small; set { small = value; MarkChanged(); } }

        /// <summary>Concept shown in the card without a selection (structures the model doesn't have).</summary>
        public EducationConcept InfoOnly { get; private set; }
        public bool CardOpen { get; private set; } = true;
        public AnatomicalView View { get; private set; }

        public AtlasSection Section
        {
            get => section;
            set
            {
                if (section == value) return;
                bool leaving = section == AtlasSection.Pelvimetry;
                section = value;
                if (value == AtlasSection.Pelvimetry && !explorer.Pelvimetry.Active) explorer.EnterPelvimetry();
                else if (leaving && explorer.Pelvimetry.Active) explorer.ExitPelvimetry();
                Invalidate<AtlasNavigation>();
                MarkChanged();
            }
        }

        public AtlasTray Tray
        {
            get => tray;
            set
            {
                tray = value;
                Invalidate<AtlasTrayPanel>();
                MarkChanged();
            }
        }

        public void Configure(AtlasLayout atlasLayout, AtlasUIKit uiKit) { layout = atlasLayout; kit = uiKit; }

        public void Show(ExplorerV34Controller controller, AnatomyAtlasController atlas, Vector3 eyes, Vector3 facing, float tableHeight)
        {
            explorer = controller; Atlas = atlas; Eyes = eyes; Facing = facing; TableHeight = tableHeight;
            if (panels.Count == 0)
            {
                panels.Add(new AtlasHint(this));
                panels.Add(new AtlasTopBar(this));
                panels.Add(new AtlasNavigation(this));
                panels.Add(new AtlasInfoCard(this));
                panels.Add(new AtlasInfoTab(this));
                panels.Add(new AtlasToolbar(this));
                panels.Add(new AtlasTrayPanel(this, AtlasTray.Settings, "settings"));
                panels.Add(new AtlasTrayPanel(this, AtlasTray.Credits, "settings"));
                panels.Add(new AtlasTrayPanel(this, AtlasTray.View, "tray"));
                panels.Add(new AtlasTrayPanel(this, AtlasTray.More, "tray"));
            }
            section = AtlasSection.None;
            tray = AtlasTray.None;
            InfoOnly = null;
            CardOpen = true;
            View = AnatomicalView.Anterior;
            hidden = small = false;
            arranger.Reset();
            open = true;
            explorer.ModeChanged += OnMode;
            explorer.CategoryChanged += OnCategory;
            explorer.LanguageChanged += OnLanguage;
            explorer.SelectionChanged += OnSelection;
            explorer.ViewChanged += OnView;
            explorer.ToolChanged += OnTool;
            explorer.Selection.LevelChanged += OnLevel;
            atlas.InteractionChanged += MarkChanged;
            atlas.Model.Parts.Changed += MarkChanged;
            UITheme.TextScaleChanged += InvalidateAll;
#if UNITY_EDITOR
            layout.Edited += InvalidateAll;
#endif
            InvalidateAll();
        }

        public void Hide()
        {
            if (!open) return;
            open = false;
            // First what outlives the room, so nothing stays behind when it is unloaded with the atlas open.
            UITheme.TextScaleChanged -= InvalidateAll;
#if UNITY_EDITOR
            layout.Edited -= InvalidateAll;
#endif
            explorer.ModeChanged -= OnMode;
            explorer.CategoryChanged -= OnCategory;
            explorer.LanguageChanged -= OnLanguage;
            explorer.SelectionChanged -= OnSelection;
            explorer.ViewChanged -= OnView;
            explorer.ToolChanged -= OnTool;
            if (explorer.Explorer != null && explorer.Selection != null) explorer.Selection.LevelChanged -= OnLevel;
            Atlas.InteractionChanged -= MarkChanged;
            if (Atlas.Model != null && Atlas.Model.Parts != null) Atlas.Model.Parts.Changed -= MarkChanged;
            CloseKeyboard();
        }

        static void CloseKeyboard()
        {
            if (VirtualKeyboard.Active != null && VirtualKeyboard.Active.Target != null
                && VirtualKeyboard.Active.TryGetComponent<UIPanel>(out var keyboard)) keyboard.Close();
        }

        public void HideNow()
        {
            Hide();
            foreach (var panel in panels) panel.HideNow();
        }

        void OnDestroy() => Hide();

        void LateUpdate()
        {
            bool refresh = changed;
            changed = false;
            foreach (var panel in panels) panel.Step(open && (!hidden || panel is AtlasHint), refresh);
            if (!open) return;
            arranger.Step(panels, Atlas.Model, layout, Eyes, Facing, PointedAt);
            if (Compact == wasCompact) return;
            wasCompact = Compact;
            Invalidate<AtlasTopBar>();
            Invalidate<AtlasNavigation>();
        }

        // A panel stays where it is while a hand points at one, so buttons don't slip away under the ray.
        bool PointedAt
        {
            get
            {
                foreach (var hand in Atlas.Source.Hands) if (hand.IsActive && hand.IsBlockedByUI(float.MaxValue)) return true;
                return false;
            }
        }

        public void ResetView()
        {
            SetView(AnatomicalView.Anterior);
            explorer.ResetCamera();
        }

        /// <summary>Colours, texts and enabled states are refreshed at the end of the frame.</summary>
        public void MarkChanged() => changed = true;

        public void InvalidateAll()
        {
            foreach (var panel in panels) panel.Invalidate();
            changed = true;
        }

        public void Invalidate<T>() where T : AtlasPanel
        {
            foreach (var panel in panels) if (panel is T) panel.Invalidate();
            changed = true;
        }

        public T Panel<T>() where T : AtlasPanel => panels.Find(p => p is T) as T;

        void OnMode(ExplorerMode _) { InfoOnly = null; InvalidateAll(); }
        void OnCategory(string _) { if (section == AtlasSection.Structures) Panel<AtlasNavigation>().RebuildList(); MarkChanged(); }
        void OnLanguage(AnatomyLanguage _) => InvalidateAll();
        void OnLevel(SelectionLevel _) => MarkChanged();

        bool hadSelection;

        void OnSelection()
        {
            bool has = explorer.Multi.Items.Count > 0;
            if (has) { InfoOnly = null; CardOpen = true; }
            if (has != hadSelection) Invalidate<AtlasToolbar>();
            hadSelection = has;
            Invalidate<AtlasInfoCard>();
        }

        void OnView()
        {
            Panel<AtlasNavigation>().OnVisibilityChanged();
            MarkChanged();
        }

        void OnTool()
        {
            // The pelvimetry view preset opens the tool by itself, and selecting a structure can end a measurement.
            if (explorer.Pelvimetry.Active && section != AtlasSection.Pelvimetry) section = AtlasSection.Pelvimetry;
            else if (!explorer.Pelvimetry.Active && section == AtlasSection.Pelvimetry) section = AtlasSection.None;
            Invalidate<AtlasNavigation>();
        }

        public void ShowInfo(EducationConcept concept)
        {
            explorer.ClearSelection();
            InfoOnly = concept;
            CardOpen = true;
            Invalidate<AtlasInfoCard>();
        }

        public void SetCard(bool on) { CardOpen = on; MarkChanged(); }

        public void SetView(AnatomicalView view)
        {
            View = view;
            explorer.SetCameraView(view);
            Invalidate<AtlasToolbar>();
        }

        /// <summary>Closes one level: the tray, then the section, then a measurement or the selection.</summary>
        public void Back()
        {
            if (tray != AtlasTray.None) Tray = AtlasTray.None;
            else if (section != AtlasSection.None) Section = AtlasSection.None;
            else explorer.ClearSelection();
        }

        public string Text(string key)
        {
            var own = AtlasStrings.Get(key, ExplorerLanguage.Current);
            if (own != null) return own;
            var text = explorer.Education.uiStrings.Find(u => u.key == key);
            return text != null ? text.text.Get(ExplorerLanguage.Current) : explorer.Selection.Database.Ui(key, ExplorerLanguage.Current);
        }

        public static string ViewKey(AnatomicalView view)
        {
            switch (view)
            {
                case AnatomicalView.Posterior: return "view_posterior";
                case AnatomicalView.Superior: return "view_superior";
                case AnatomicalView.Inferior: return "view_inferior";
                case AnatomicalView.LeftLateral: return "view_left";
                case AnatomicalView.RightLateral: return "view_right";
                default: return "view_anterior";
            }
        }
    }
}
