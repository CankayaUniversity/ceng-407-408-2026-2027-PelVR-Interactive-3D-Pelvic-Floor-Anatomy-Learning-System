using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Desktop UI for V3.4 (uGUI, built at runtime). Holds no anatomy logic: every action goes through ExplorerV34Controller.
    /// Layout: top bar (mode, language, selection level, labels, settings), collapsible left panel (whole model, layers, views,
    /// search, categories, structure tree / atlas list, additional info), collapsible right panel (card, selection, hidden list,
    /// pelvimetry), bottom toolbar (selection and camera tools) and an on-model label overlay.
    /// </summary>
    [DisallowMultipleComponent]
    public class ExplorerV34UI : MonoBehaviour
    {
        [SerializeField] private ExplorerV34Controller controller;
        [SerializeField] private int uiReferenceWidth = 1600;
        [SerializeField] private int uiReferenceHeight = 900;
        [SerializeField] private string[] preferredOsFonts = { "Segoe UI", "Arial" };

        private static readonly Color TopBarColor = new Color32(0x1E, 0x4D, 0x7B, 255);
        private static readonly Color PanelBg = new Color32(0xF7, 0xF9, 0xFC, 250);
        private static readonly Color SectionBg = new Color32(0xEC, 0xF1, 0xF7, 255);
        private static readonly Color TextDark = new Color32(0x14, 0x1E, 0x2B, 255);
        private static readonly Color TextGrey = new Color32(0x45, 0x50, 0x5E, 255);
        private static readonly Color ButtonBg = new Color32(0xE6, 0xEC, 0xF4, 255);
        private static readonly Color ButtonActive = new Color32(0x2E, 0x6D, 0xB4, 255);
        private static readonly Color Warning = new Color32(0xB8, 0x5C, 0x00, 255);
        private static readonly Color LabelInk = new Color32(0x0B, 0x2E, 0x5A, 255);

        private Font font;
        private Canvas canvas;
        private RectTransform root, topBar, leftPanel, rightPanel, bottomBar, labelLayer, leftCollapsed, rightCollapsed;
        private RectTransform leftContent, rightContent, listRoot, extraRoot, layerRoot, presetRoot, catRoot, cardRoot, selRoot, hiddenRoot, pelvRoot;
        private InputField search;
        private Text title, tooltip, hoverText, measureLabel;
        private RectTransform tooltipBox;
        private Selectable tooltipOwner;
        private bool leftOpen = true, rightOpen = true, extraOpen, showTechnical, presetsOpen = true, layersOpen = true;
        private EducationConcept infoOnly;
        private readonly HashSet<string> expanded = new HashSet<string>();
        private readonly HashSet<string> expandedLayers = new HashSet<string>();
        private readonly List<(Component owner, Action a)> refreshers = new List<(Component, Action)>();
        private readonly List<(RectTransform dot, RectTransform line, RectTransform box, Text text)> labelPool = new List<(RectTransform, RectTransform, RectTransform, Text)>();
        private int lastW, lastH;
        private Vector3 lastCamPos; private Quaternion lastCamRot;
        private bool labelsDirty = true;

        public Canvas Canvas => canvas;
        private AnatomyLanguage L => ExplorerLanguage.Current;
        private AnatomyEducationCatalog Edu => controller.Education;
        private string Ui(string key) { var s = Edu.uiStrings.Find(u => u.key == key); return s != null ? s.text.Get(L) : controller.Selection.Database.Ui(key, L); }

        private void Start() { if (canvas == null) Build(null); }
        private void OnDestroy() => Teardown();

        public void Teardown()
        {
            if (controller != null)
            {
                controller.ModeChanged -= OnMode; controller.CategoryChanged -= OnCategory; controller.LanguageChanged -= OnLanguage;
                controller.SelectionChanged -= OnSelection; controller.ViewChanged -= OnView; controller.ToolChanged -= OnTool;
                if (controller.Selection != null) controller.Selection.LevelChanged -= OnLevel;
            }
            if (canvas != null) { Kill(canvas.gameObject); canvas = null; }
        }

        // =================================================================== build
        public void Build(Camera renderCamera)
        {
            controller.Initialize();
            font = LoadFont();
            var cgo = new GameObject("ExplorerV34Canvas", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>();
            if (renderCamera != null) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = renderCamera; canvas.planeDistance = 0.19f; }
            else canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(uiReferenceWidth, uiReferenceHeight);
            scaler.matchWidthOrHeight = 0.5f;
            canvas.pixelPerfect = canvas.renderMode == RenderMode.ScreenSpaceOverlay;
            cgo.AddComponent<GraphicRaycaster>();
            root = (RectTransform)cgo.transform;

            labelLayer = Rect(root, "Labels", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            BuildTopBar();
            BuildLeft();
            BuildRight();
            BuildBottom();
            hoverText = Label(root, "", 13, TextDark, FontStyle.Bold, TextAnchor.MiddleLeft, 0);
            hoverText.gameObject.AddComponent<Outline>().effectColor = new Color(1, 1, 1, 0.9f);
            measureLabel = Label(labelLayer, "", 15, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter, 0);
            var mlBg = measureLabel.gameObject.AddComponent<Outline>(); mlBg.effectColor = new Color32(0x0B, 0x3D, 0x91, 255); mlBg.effectDistance = new Vector2(2, -2);
            tooltipBox = Rect(root, "Tooltip", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var tbg = tooltipBox.gameObject.AddComponent<Image>(); tbg.color = new Color(0.10f, 0.15f, 0.24f, 0.96f); tbg.raycastTarget = false;
            tooltip = Label(tooltipBox, "", 13, Color.white, FontStyle.Normal, TextAnchor.MiddleCenter, 0);
            tooltip.raycastTarget = false;
            Stretch(tooltip.rectTransform, Vector2.zero, Vector2.one, new Vector2(8, 3), new Vector2(-8, -3));
            tooltipBox.gameObject.SetActive(false);

            controller.ModeChanged += OnMode; controller.CategoryChanged += OnCategory; controller.LanguageChanged += OnLanguage;
            controller.SelectionChanged += OnSelection; controller.ViewChanged += OnView; controller.ToolChanged += OnTool;
            controller.Selection.LevelChanged += OnLevel;
            RebuildAll();
            UpdateViewport(true);
        }

        private Font LoadFont()
        {
            if (Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor ||
                Application.platform == RuntimePlatform.OSXEditor || Application.platform == RuntimePlatform.OSXPlayer)
            {
                var installed = Font.GetOSInstalledFontNames();
                foreach (var n in preferredOsFonts) if (Array.IndexOf(installed, n) >= 0) return Font.CreateDynamicFontFromOSFont(n, 16);
            }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void BuildTopBar()
        {
            topBar = Rect(root, "TopBar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -52), Vector2.zero);
            topBar.gameObject.AddComponent<Image>().color = TopBarColor;
            var row = HRow(topBar, 6, new RectOffset(12, 12, 8, 8));
            title = Label(row, "PelVR", 20, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft, 0);
            title.gameObject.AddComponent<LayoutElement>().minWidth = 70;
            Spacer(row, 8);
            foreach (var m in new[] { ExplorerMode.Learning, ExplorerMode.Atlas })
            {
                var mode = m;
                var b = Btn(row, "", () => controller.SetMode(mode), 96, 34);
                Bind(() => { b.Item2.text = Ui(mode == ExplorerMode.Learning ? "learning_mode" : "atlas_mode"); SetActive(b, controller.Mode == mode); });
            }
            Spacer(row, 14);
            foreach (AnatomyLanguage l in Enum.GetValues(typeof(AnatomyLanguage)))
            {
                var lang = l;
                var b = Btn(row, ExplorerLanguage.Code(lang), () => controller.SetLanguage(lang), 40, 34);
                Bind(() => SetActive(b, L == lang));
            }
            Spacer(row, 14);
            foreach (var lv in new[] { SelectionLevel.WholeBone, SelectionLevel.Region, SelectionLevel.Detail })
            {
                var level = lv;
                var b = Btn(row, "", () => controller.SetSelectionLevel(level), 104, 34);
                Bind(() => { b.Item2.text = Ui(level == SelectionLevel.WholeBone ? "level_whole" : level == SelectionLevel.Region ? "level_region" : "level_detail"); SetActive(b, controller.Selection.Level == level); });
            }
            var fill = new GameObject("Fill", typeof(RectTransform)); fill.transform.SetParent(row, false); fill.AddComponent<LayoutElement>().flexibleWidth = 1;
            var lb = Btn(row, "", () => controller.SetLabelMode((LabelMode)(((int)controller.Labels.Mode + 1) % 3)), 150, 34);
            Bind(() => lb.Item2.text = Ui(controller.Labels.Mode == LabelMode.Off ? "labels_off" : controller.Labels.Mode == LabelMode.Selected ? "labels_selected" : "labels_basic"));
            Tip(lb.Item1, "labels_selected");
            var lm = Btn(row, "", () => controller.ShowAllLandmarks(!controller.AllLandmarksShown), 170, 34);
            Bind(() => { lm.Item1.gameObject.SetActive(controller.Mode == ExplorerMode.Atlas); lm.Item2.text = Ui("show_all_landmarks"); SetActive(lm, controller.AllLandmarksShown); });
            var tech = Btn(row, "", () => { showTechnical = !showTechnical; RefreshCard(); }, 150, 34);
            Bind(() => { tech.Item1.gameObject.SetActive(controller.Mode == ExplorerMode.Atlas); tech.Item2.text = Ui("show_technical"); SetActive(tech, showTechnical); });
        }

        private void BuildLeft()
        {
            leftPanel = Rect(root, "LeftPanel", new Vector2(0, 0), new Vector2(0, 1), new Vector2(8, 8), new Vector2(368, -58));
            leftPanel.gameObject.AddComponent<Image>().color = PanelBg;
            var collapse = Btn(leftPanel, "‹", () => { leftOpen = false; ApplyPanels(); }, 0, 0);
            LeftCollapseButton = collapse.Item1;
            Stretch((RectTransform)collapse.Item1.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -30), new Vector2(-4, -4));
            var area = Rect(leftPanel, "LeftScroll", Vector2.zero, Vector2.one, new Vector2(0, 4), new Vector2(0, -32));
            leftContent = MakeScroll(area);
            var reopenL = Btn(root, "›", () => { leftOpen = true; ApplyPanels(); }, 0, 0);
            LeftReopenButton = reopenL.Item1;
            leftCollapsed = (RectTransform)reopenL.Item1.transform;
            Stretch(leftCollapsed, new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -96), new Vector2(34, -60));

            var whole = Btn(leftContent, "", () => controller.ShowWholeModel(), 0, 38);
            whole.Item2.fontStyle = FontStyle.Bold;
            Bind(() => { int n = 0; foreach (var kv in controller.View.MeshCountByLayer()) n += kv.Value; whole.Item2.text = Ui("whole_model") + $"  ({n})"; SetActive(whole, controller.ActivePresetId == "whole_model"); });
            Tip(whole.Item1, "whole_model");

            layerRoot = Section(leftContent, "layers", () => layersOpen, v => layersOpen = v);
            presetRoot = Section(leftContent, "views", () => presetsOpen, v => presetsOpen = v);
            search = MakeInput(leftContent);
            search.onValueChanged.AddListener(_ => RebuildList());
            catRoot = VBox(leftContent, "Categories", 3);
            var sugg = Btn(leftContent, "", () => controller.ApplyCategoryView(), 0, 30);
            Bind(() => { sugg.Item1.gameObject.SetActive(controller.Category != null && controller.Config.PresetForCategory(controller.Category) != null); sugg.Item2.text = "→ " + Ui("category_view"); });
            listRoot = VBox(leftContent, "List", 2);
            var extraHeader = Btn(leftContent, "", () => { extraOpen = !extraOpen; RebuildList(); }, 0, 30);
            extraHeader.Item2.alignment = TextAnchor.MiddleLeft;
            Bind(() => extraHeader.Item2.text = (extraOpen ? "▾ " : "▸ ") + Ui("extra_info"));
            extraRoot = VBox(leftContent, "Extra", 2);
        }

        private RectTransform Section(RectTransform parent, string key, Func<bool> isOpen, Action<bool> setOpen)
        {
            var header = Btn(parent, "", null, 0, 30);
            header.Item2.alignment = TextAnchor.MiddleLeft; header.Item2.fontStyle = FontStyle.Bold; header.Item3.color = SectionBg;
            var body = VBox(parent, key + "_body", 3);
            header.Item1.onClick.AddListener(() => { setOpen(!isOpen()); body.gameObject.SetActive(isOpen()); header.Item2.text = (isOpen() ? "▾ " : "▸ ") + Ui(key); });
            Bind(() => { header.Item2.text = (isOpen() ? "▾ " : "▸ ") + Ui(key); body.gameObject.SetActive(isOpen()); });
            return body;
        }

        private void BuildRight()
        {
            rightPanel = Rect(root, "RightPanel", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-408, 8), new Vector2(-8, -58));
            rightPanel.gameObject.AddComponent<Image>().color = PanelBg;
            var collapse = Btn(rightPanel, "›", () => { rightOpen = false; ApplyPanels(); }, 0, 0);
            Stretch((RectTransform)collapse.Item1.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(4, -30), new Vector2(30, -4));
            var area = Rect(rightPanel, "RightScroll", Vector2.zero, Vector2.one, new Vector2(0, 4), new Vector2(0, -32));
            rightContent = MakeScroll(area);
            rightContent.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(14, 14, 4, 10);
            rightContent.GetComponent<VerticalLayoutGroup>().spacing = 5;
            rightCollapsed = (RectTransform)Btn(root, "‹", () => { rightOpen = true; ApplyPanels(); }, 0, 0).Item1.transform;
            Stretch(rightCollapsed, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-34, -96), new Vector2(-8, -60));
            pelvRoot = VBox(rightContent, "Pelvimetry", 4);
            cardRoot = VBox(rightContent, "Card", 5);
            selRoot = VBox(rightContent, "Selected", 3);
            hiddenRoot = VBox(rightContent, "Hidden", 3);
        }

        private void BuildBottom()
        {
            bottomBar = Rect(root, "BottomBar", new Vector2(0, 0), new Vector2(1, 0), new Vector2(376, 8), new Vector2(-416, BottomBarTop));
            var bg = bottomBar.gameObject.AddComponent<Image>(); bg.color = new Color(0.97f, 0.98f, 0.99f, 0.92f);
            var col = VBoxStretch(bottomBar, 3, new RectOffset(4, 4, 4, 4));
            var r1 = HRowLayout(col, 3); var r2 = HRowLayout(col, 3);
            Tool(r1, "focus", () => controller.Focus(), () => controller.Multi.Items.Count > 0);
            Tool(r1, "hide", () => controller.HideSelected(), () => controller.Multi.Items.Count > 0);
            Tool(r1, "show", () => controller.ShowSelected(), () => controller.Multi.Items.Count > 0);
            Tool(r1, "isolate", () => controller.IsolateSelected(), () => controller.Multi.Items.Count > 0);
            Tool(r1, "ghost_others", () => controller.GhostOthers(), () => controller.Multi.Items.Count > 0);
            Tool(r1, "restore_view", () => controller.RestorePreviousVisibility(), () => controller.View.ActiveOverlay != AnatomyViewStateService.Overlay.None || controller.View.HasFocusOccluders);
            Tool(r1, "show_all", () => controller.ShowAll(), () => true);
            Tool(r1, "clear_selection", () => controller.ClearSelection(), () => controller.Multi.Items.Count > 0);
            var ms = Tool(r1, "multi_select", () => controller.SetMultiSelect(!controller.Multi.MultiMode), () => true);
            Bind(() => SetActive(ms, controller.Multi.MultiMode));
            Tool(r2, "undo", () => controller.Undo(), () => controller.View.CanUndo);
            Tool(r2, "redo", () => controller.Redo(), () => controller.View.CanRedo);
            Tool(r2, "back_view", () => controller.BackCamera(), () => controller.FocusService.CanGoBack);
            var views = new[] { (AnatomicalView.Anterior, "view_anterior"), (AnatomicalView.Posterior, "view_posterior"), (AnatomicalView.Superior, "view_superior"),
                                (AnatomicalView.Inferior, "view_inferior"), (AnatomicalView.LeftLateral, "view_left"), (AnatomicalView.RightLateral, "view_right") };
            foreach (var (v, key) in views) { var vv = v; Tool(r2, key, () => controller.SetCameraView(vv), () => true); }
            Tool(r2, "reset_camera", () => controller.ResetCamera(), () => true);
            Tool(r2, "reset_all", () => controller.ResetAll(), () => true);
        }

        private const float BottomBarTop = 104f;

        // Short toolbar captions where the full phrase does not fit two lines; the tooltip keeps the full phrase.
        private static readonly Dictionary<string, string[]> ShortTool = new Dictionary<string, string[]>
        {   //                    en                    tr                     pt                     la
            { "ghost_others",    new[] { "Others transparent", "Diğerleri saydam", "Outros transparentes", "Others transparent" } },
            { "restore_view",    new[] { "Restore view",     "Önceki görünüm",     "Repor vista",          "Restore view" } },
            { "clear_selection", new[] { "Clear selection",  "Seçimi kaldır",      "Limpar seleção",       "Clear selection" } },
            { "back_view",       new[] { "Previous camera",  "Önceki kamera",      "Câmara anterior",      "Previous camera" } },
            { "reset_camera",    new[] { "Reset camera",     "Kamerayı sıfırla",   "Repor câmara",         "Reset camera" } },
            { "reset_all",       new[] { "Reset all",        "Hepsini sıfırla",    "Repor tudo",           "Reset all" } },
        };

        private string ToolCaption(string key)
        {
            if (ShortTool.TryGetValue(key, out var v))
            {
                int i = L == AnatomyLanguage.Turkish ? 1 : L == AnatomyLanguage.Portuguese ? 2 : L == AnatomyLanguage.English ? 0 : 3;
                return v[i];
            }
            return Ui(key);
        }

        private (Button, Text, Image) Tool(RectTransform row, string key, Action a, Func<bool> enabled)
        {
            var b = Btn(row, "", a, 0, 42);
            var le = b.Item1.GetComponent<LayoutElement>(); le.flexibleWidth = 1; le.minWidth = 52; le.preferredWidth = 84;
            var t = b.Item2;
            Stretch(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(5, 3), new Vector2(-5, -3));
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;   // best fit shrinks only when overflow is clipped
            t.lineSpacing = 0.92f;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 11; t.resizeTextMaxSize = 14;
            Bind(() => { b.Item2.text = ToolCaption(key); b.Item1.interactable = enabled(); b.Item2.color = enabled() ? TextDark : new Color(0.6f, 0.63f, 0.68f); });
            Tip(b.Item1, key);
            return b;
        }

        // =================================================================== events
        private void OnMode(ExplorerMode _) { infoOnly = null; RebuildAll(); }
        private void OnCategory(string _) { RebuildList(); RefreshStates(); }
        private void OnLanguage(AnatomyLanguage _) { RebuildAll(); }
        private void OnSelection() { if (controller.Multi.Items.Count > 0) infoOnly = null; RefreshCard(); RefreshStates(); labelsDirty = true; }
        private bool sliderDragging;
        private void OnView() { if (!sliderDragging) RebuildLayers(); RefreshCard(); RefreshStates(); labelsDirty = true; }
        private void OnTool() { RefreshCard(); RefreshStates(); labelsDirty = true; }
        private void OnLevel(SelectionLevel _) => RefreshStates();

        public void RebuildAll()
        {
            if (canvas == null) return;
            RebuildLayers(); RebuildPresets(); RebuildCategories(); RebuildList(); RefreshCard(); RefreshStates();
            ((Text)search.placeholder).text = Ui("search");
            labelsDirty = true;
        }

        private void RefreshStates()
        {
            refreshers.RemoveAll(r => (object)r.owner != null && r.owner == null);   // destroyed owners
            foreach (var r in refreshers.ToArray()) r.a();
        }

        /// <summary>owner = null: permanent widget; otherwise the bind is dropped when the owner is destroyed (rebuilt lists).</summary>
        private void Bind(Action a, Component owner = null) { refreshers.Add((owner, a)); a(); }

        // ------------------------------------------------------------------ layers
        private void RebuildLayers()
        {
            if (layerRoot == null) return;
            Clear(layerRoot);
            var counts = controller.View.MeshCountByLayer();
            foreach (var def in controller.Config.layers)
            {
                var id = def.id;
                var s = controller.View.GetLayer(id);
                bool available = def.active && controller.View.LayerHasGeometry(id);
                var row = HRowLayout(layerRoot, 4);
                row.gameObject.AddComponent<LayoutElement>().minHeight = 30;
                var eye = Btn(row, s != null && s.visible && s.opacity > 0 ? "●" : "○", () => controller.SetLayerVisible(id, !(s.visible && s.opacity > 0)), 30, 28);
                Tip(eye.Item1, s != null && s.visible ? "hide" : "show");
                var exp = Btn(row, (expandedLayers.Contains(id) ? "▾ " : "▸ ") + def.name.Get(L) + (counts.TryGetValue(id, out var n) ? $" ({n})" : ""),
                    () => { if (!expandedLayers.Remove(id)) expandedLayers.Add(id); RebuildLayers(); }, 0, 28);
                exp.Item2.alignment = TextAnchor.MiddleLeft;
                var le = exp.Item1.GetComponent<LayoutElement>(); le.flexibleWidth = 1; le.minWidth = 110;
                if (!available)
                {
                    eye.Item1.interactable = false; exp.Item1.interactable = false; exp.Item2.color = TextGrey;
                    exp.Item2.text = def.name.Get(L) + " — " + Ui("coming_later");
                    continue;
                }
                var slider = MakeSlider(row, s.visible ? s.opacity : 0f, v => controller.SetLayerOpacity(id, v, false),
                    () => { sliderDragging = true; controller.View.BeginEdit(); }, () => { sliderDragging = false; controller.View.EndEdit(); });
                slider.GetComponent<LayoutElement>().preferredWidth = 92;
                var pct = Label(row, Mathf.RoundToInt((s.visible ? s.opacity : 0f) * 100) + "%", 12, TextGrey, FontStyle.Normal, TextAnchor.MiddleRight, 38);
                slider.onValueChanged.AddListener(v => pct.text = Mathf.RoundToInt(controller.View.Quantize(v) * 100) + "%");
                var lockB = Btn(row, s.selectable ? "✓" : "🔒", () => controller.SetLayerSelectable(id, !s.selectable), 30, 28);
                SetActive(lockB, s.selectable);
                Tip(lockB.Item1, "selectable");
                if (expandedLayers.Contains(id))
                {
                    foreach (var m in controller.Selection.Database.meshes)
                    {
                        if (m.layer != id) continue;
                        var e = controller.Selection.Catalog.GetWhole(m.structureId);
                        if (e == null) continue;
                        bool hidden = controller.View.IsStructureHidden(m.structureId);
                        var sub = Btn(layerRoot, (hidden ? "○  " : "●  ") + e.GetName(L), () =>
                        {
                            if (controller.View.IsStructureHidden(m.structureId)) controller.View.ShowEntries(new[] { e });
                            else controller.View.HideEntries(new[] { e }, false);
                        }, 0, 26, true, 40);
                        sub.Item2.alignment = TextAnchor.MiddleLeft; sub.Item2.fontSize = 13;
                        if (hidden) sub.Item2.color = TextGrey;
                    }
                }
            }
        }

        private void RebuildPresets()
        {
            Clear(presetRoot);
            // two columns keep the views compact so the structure tree stays visible without scrolling
            var grid = HRowWrap(presetRoot);
            var gl = grid.GetComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(166, 30); gl.constraintCount = 2;
            foreach (var p in controller.Config.presets)
            {
                var id = p.id;
                var b = Btn(grid, p.name.Get(L), () => controller.ApplyPreset(id), 0, 0);
                b.Item2.resizeTextForBestFit = true; b.Item2.resizeTextMinSize = 10; b.Item2.resizeTextMaxSize = b.Item2.fontSize;
                Bind(() => SetActive(b, controller.ActivePresetId == id), b.Item1);
            }
            var save = Btn(presetRoot, "+ " + Ui("save_custom"), () => { controller.SaveCustomView(); RebuildPresets(); }, 0, 28, true);
            save.Item2.fontStyle = FontStyle.Italic;
            if (controller.CustomView != null)
            {
                var cv = Btn(presetRoot, Ui("custom_view"), () => controller.ApplyPreset("custom"), 0, 28, true);
                Bind(() => SetActive(cv, controller.ActivePresetId == "custom"), cv.Item1);
            }
        }

        private void RebuildCategories()
        {
            Clear(catRoot);
            var row = HRowWrap(catRoot);
            var all = Chip(row, Ui("show_all"), () => controller.SetCategory(null));
            Bind(() => SetActive(all, controller.Category == null), all.Item1);
            foreach (var c in Edu.categories)
            {
                var id = c.id;
                var b = Chip(row, c.name.Get(L), () => { controller.SetCategory(id); if (id == "pelvimetry" && !controller.Pelvimetry.Active) controller.EnterPelvimetry(); });
                b.Item1.interactable = c.active;
                if (!c.active) b.Item2.color = TextGrey;
                Bind(() => { SetActive(b, controller.Category == id); if (!b.Item1.interactable) b.Item2.color = TextGrey; }, b.Item1);
            }
        }

        // ------------------------------------------------------------------ structure list
        private void RebuildList()
        {
            if (listRoot == null) return;
            Clear(listRoot); Clear(extraRoot);
            var q = search != null ? search.text : "";
            if (!string.IsNullOrWhiteSpace(q))
            {
                if (controller.Mode == ExplorerMode.Learning)
                    foreach (var c in Edu.Search(q, controller.Category)) ConceptRow(listRoot, c, 0, false);
                else
                {
                    var nq = AnatomyEducationCatalog.Normalize(q);
                    int n = 0;
                    foreach (var e in controller.Selection.Catalog.Entries)
                        if (n < 120 && AnatomyEducationCatalog.Normalize(e.GetName(L)).Contains(nq)) { EntryRow(listRoot, e, 0); n++; }
                }
            }
            else if (controller.Mode == ExplorerMode.Learning)
            {
                foreach (var sec in controller.Config.sections)
                {
                    if (controller.Category != null && controller.Category != sec) continue;
                    var cat = Edu.GetCategory(sec);
                    var h = Label(listRoot, cat != null ? cat.name.Get(L) : sec, 15, ButtonActive, FontStyle.Bold, TextAnchor.LowerLeft, 0);
                    h.gameObject.AddComponent<LayoutElement>().minHeight = 26;
                    foreach (var n in controller.BuildTree(sec)) TreeRow(n, 0, sec + "/");
                }
                if (controller.Category == "pelvimetry" || controller.Category == null) PelvimetryEntry();
            }
            else AtlasList();
            if (extraOpen)
                foreach (var c in controller.AdditionalInfo())
                {
                    if (controller.Category != null && c.category != controller.Category) continue;
                    var cc = c;
                    var b = Btn(extraRoot, c.name.Get(L), () => { infoOnly = cc; controller.ClearSelection(); RefreshCard(); }, 0, 26, true, 10);
                    b.Item2.alignment = TextAnchor.MiddleLeft; b.Item2.fontStyle = FontStyle.Italic; b.Item2.color = TextGrey; b.Item2.fontSize = 13;
                }
        }

        private void PelvimetryEntry()
        {
            var b = Btn(listRoot, "▸ " + Ui("pelvimetry_tool"), () => { controller.EnterPelvimetry(); }, 0, 30, true, 8);
            b.Item2.alignment = TextAnchor.MiddleLeft; b.Item2.fontStyle = FontStyle.Bold;
        }

        private void TreeRow(ExplorerV34Controller.TreeNode n, int depth, string path)
        {
            var key = path + n.Concept.conceptId;
            bool open = expanded.Contains(key);
            var row = HRowLayout(listRoot, 2);
            Spacer(row, 4 + depth * 16);
            if (n.Children.Count > 0)
            {
                var t = Btn(row, open ? "▾" : "▸", () => { if (!expanded.Remove(key)) expanded.Add(key); RebuildList(); }, 24, 26);
                t.Item3.color = new Color(0, 0, 0, 0);
            }
            else Spacer(row, 24);
            var c = n.Concept;
            var label = c.name.Get(L) + (n.IsSecondaryPlacement ? "  ↗" : "");
            var b = Btn(row, label, () =>
            {
                if (n.Selectable) controller.SelectConcept(c.conceptId, null, CtrlHeld());
                else if (!expanded.Remove(key)) { expanded.Add(key); RebuildList(); }
            }, 0, 26, true, 6);
            b.Item2.alignment = TextAnchor.MiddleLeft; b.Item2.fontSize = depth == 0 ? 14 : 13;
            if (depth == 0) b.Item2.fontStyle = FontStyle.Bold;
            if (!n.Selectable) { b.Item2.color = TextGrey; }
            b.Item1.GetComponent<LayoutElement>().flexibleWidth = 1;
            Bind(() => { bool on = IsSelected(c); b.Item3.color = on ? ButtonActive : ButtonBg; b.Item2.color = on ? Color.white : (n.Selectable ? TextDark : TextGrey); }, b.Item1);
            if (open) foreach (var ch in n.Children) TreeRow(ch, depth + 1, key + "/");
        }

        private bool IsSelected(EducationConcept c)
        {
            foreach (var e in controller.Multi.Items) if (controller.ConceptOf(e) == c) return true;
            return false;
        }

        private void ConceptRow(RectTransform parent, EducationConcept c, int depth, bool secondary)
        {
            var e = controller.ResolveConcept(c, null);
            var b = Btn(parent, c.name.Get(L) + (e == null ? "  — " + Ui("not_in_model") : ""), () =>
            {
                if (e != null) controller.SelectEntry(e, CtrlHeld());
                else { infoOnly = c; controller.ClearSelection(); RefreshCard(); }
            }, 0, 26, true, 8 + depth * 16);
            b.Item2.alignment = TextAnchor.MiddleLeft; b.Item2.fontSize = 13;
            if (e == null) { b.Item2.fontStyle = FontStyle.Italic; b.Item2.color = TextGrey; }
        }

        private void AtlasList()
        {
            var cat = controller.Selection.Catalog;
            foreach (var def in controller.Config.layers)
            {
                bool any = false;
                foreach (var m in controller.Selection.Database.meshes) if (m.layer == def.id) { any = true; break; }
                if (!any) continue;
                if (controller.Category != null && !LayerInCategory(def.id, controller.Category)) continue;
                var h = Label(listRoot, def.name.Get(L), 15, ButtonActive, FontStyle.Bold, TextAnchor.LowerLeft, 0);
                h.gameObject.AddComponent<LayoutElement>().minHeight = 26;
                foreach (var m in controller.Selection.Database.meshes)
                {
                    if (m.layer != def.id) continue;
                    var whole = cat.GetWhole(m.structureId);
                    if (whole == null) continue;
                    var key = "atlas/" + m.structureId;
                    bool open = expanded.Contains(key);
                    var subs = cat.Entries.FindAll(e => e.PrimaryStructureId == m.structureId && e.Parts.Count == 1 && e != whole);
                    var row = HRowLayout(listRoot, 2);
                    if (subs.Count > 0) { var t = Btn(row, open ? "▾" : "▸", () => { if (!expanded.Remove(key)) expanded.Add(key); RebuildList(); }, 24, 26); t.Item3.color = new Color(0, 0, 0, 0); }
                    else Spacer(row, 24);
                    var b = Btn(row, whole.GetName(L), () => controller.SelectEntry(whole, CtrlHeld()), 0, 26, true, 6);
                    b.Item2.alignment = TextAnchor.MiddleLeft; b.Item2.fontSize = 13; b.Item1.GetComponent<LayoutElement>().flexibleWidth = 1;
                    Bind(() => SetActive(b, controller.Multi.Contains(whole)), b.Item1);
                    if (open) foreach (var s in subs) EntryRow(listRoot, s, 1);
                }
            }
            var gh = Label(listRoot, Ui("atlas_entries"), 15, ButtonActive, FontStyle.Bold, TextAnchor.LowerLeft, 0);
            gh.gameObject.AddComponent<LayoutElement>().minHeight = 26;
            foreach (var e in cat.Entries)
                if (e.Kind == ConceptEntryKind.Group || e.Kind == ConceptEntryKind.JointGroup || e.Kind == ConceptEntryKind.Bilateral) EntryRow(listRoot, e, 0);
        }

        private static bool LayerInCategory(string layer, string category)
        {
            switch (category)
            {
                case "bones": return layer == "Bones";
                case "muscles": return layer == "Muscles";
                case "ligaments_support": return layer == "Ligaments" || layer == "ConnectiveTissue";
                case "joints": return layer == "Joints";
                case "pelvimetry": return layer == "Bones";
                default: return false;
            }
        }

        private void EntryRow(RectTransform parent, ConceptEntry e, int depth)
        {
            var b = Btn(parent, e.GetName(L) + (showTechnical ? "   [" + e.Key + "]" : ""), () => controller.SelectEntry(e, CtrlHeld()), 0, 24, true, 30 + depth * 16);
            b.Item2.alignment = TextAnchor.MiddleLeft; b.Item2.fontSize = 12;
            Bind(() => SetActive(b, controller.Multi.Contains(e)), b.Item1);
        }

        private static bool CtrlHeld()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
#else
            return false;
#endif
        }

        // ------------------------------------------------------------------ right panel
        public void RefreshCard()
        {
            if (cardRoot == null) return;
            Clear(cardRoot); Clear(selRoot); Clear(hiddenRoot); Clear(pelvRoot);
            if (controller.Pelvimetry.Active) PelvimetryPanel();
            var primary = controller.Multi.Primary;
            var c = primary != null ? controller.ConceptOf(primary) : infoOnly;
            if (primary == null && c == null)
            {
                if (!controller.Pelvimetry.Active) Flow(cardRoot, controller.Selection.Database.Ui("nothing_selected", L), 18, TextDark, FontStyle.Bold);
            }
            else Card(primary, c);
            SelectionList();
            HiddenList();
            LayoutRebuilder.ForceRebuildLayoutImmediate(rightContent);
        }

        private void Card(ConceptEntry primary, EducationConcept c)
        {
            var name = primary != null ? primary.GetName(L) : c.name.Get(L);
            Flow(cardRoot, name, 22, TextDark, FontStyle.Bold);
            var latin = c != null ? c.name.la : primary?.Name?.la;
            if (!string.IsNullOrEmpty(latin) && L != AnatomyLanguage.Latin) Flow(cardRoot, latin, 15, TextGrey, FontStyle.Italic);
            if (primary != null && c != null && controller.HasSides(c))
            {
                var row = HRowLayout(cardRoot, 4);
                foreach (var (side, key) in new[] { ((string)null, "both_sides"), ("L", "left"), ("R", "right") })
                {
                    var sd = side;
                    var b = Btn(row, Ui(key), () => controller.SetPrimarySide(sd), 0, 28);
                    b.Item1.GetComponent<LayoutElement>().flexibleWidth = 1;
                    bool on = sd == null ? primary.Side == "both" || primary.Kind == ConceptEntryKind.Bilateral : primary.Side == sd;
                    SetActive(b, on);
                }
            }
            if (primary != null)
            {
                var acts = HRowLayout(cardRoot, 3);
                foreach (var (key, a) in new (string, Action)[] { ("focus", () => controller.Focus()), ("hide", () => controller.HideSelected()), ("isolate", () => controller.IsolateSelected()), ("ghost_others", () => controller.GhostOthers()) })
                {
                    var b = Btn(acts, Ui(key), a, 0, 28); b.Item1.GetComponent<LayoutElement>().flexibleWidth = 1;
                    b.Item2.resizeTextForBestFit = true; b.Item2.resizeTextMinSize = 9; b.Item2.resizeTextMaxSize = 13;
                }
                Flow(cardRoot, Ui(controller.HideIsRegionLevel() ? "region_hide_note" : "mesh_hide_note"), 11, TextGrey, FontStyle.Italic);
            }
            if (c != null)
            {
                Flow(cardRoot, Ui("pending_review"), 12, Warning, FontStyle.Bold);
                bool any = false;
                if (c.hasDefinition) { Field("definition", c.definition.Get(L)); any = true; }
                if (c.hasLocation) { Field("location", c.location.Get(L)); any = true; }
                if (c.hasFunction) { Field("function", c.function.Get(L)); any = true; }
                if (!any && c.hasInfoText) { Flow(cardRoot, c.infoText.Get(L), 15, TextDark, FontStyle.Normal); any = true; }
                if (!any) Flow(cardRoot, Ui("no_description"), 14, TextGrey, FontStyle.Italic);
                if (!c.IsAvailable) Flow(cardRoot, Ui("not_in_model"), 13, TextGrey, FontStyle.Italic);
                var groups = new List<EducationConcept>();
                foreach (var p in c.parent) { var pc = Edu.Get(p); if (pc != null) groups.Add(pc); }
                RelatedBlock("group", groups);
                var rel = new List<EducationConcept>();
                foreach (var id in c.children) { var x = Edu.Get(id); if (x != null && AnatomyEducationCatalog.IsLearningItem(x)) rel.Add(x); }
                foreach (var id in c.modelContacts) { var x = Edu.Get(id); if (x != null && AnatomyEducationCatalog.IsLearningItem(x) && !rel.Contains(x)) rel.Add(x); }
                RelatedBlock("related", rel);
                if (!string.IsNullOrEmpty(c.coursePages)) Flow(cardRoot, Ui("course_pages") + ": " + c.coursePages, 13, TextDark, FontStyle.Normal);
                if (c.sources.Length > 0)
                {
                    var lines = new List<string>();
                    foreach (var s in c.sources) { var src = Edu.GetSource(s); lines.Add("• " + (src != null ? src.title : s) + (s.Contains(":") ? " (" + s.Substring(s.IndexOf(':') + 1) + ")" : "")); }
                    Collapsible("sources", string.Join("\n", lines));
                }
                var model = new List<string>();
                if (primary != null)
                {
                    var mesh = controller.Selection.Database.GetMesh(primary.PrimaryStructureId ?? (primary.Parts.Count > 0 ? primary.Parts[0].StructureId : ""));
                    if (mesh != null && !string.IsNullOrEmpty(mesh.geometrySource)) model.Add(mesh.geometrySource);
                    if (mesh != null && mesh.licensePending) model.Add(controller.Selection.Database.Ui("license_pending", L));
                }
                if (c.modelContacts.Length > 0) model.Add(Ui("model_contacts_note"));
                if (model.Count > 0) Collapsible("model_info", string.Join("\n", model));
                if (controller.Mode == ExplorerMode.Atlas && showTechnical)
                    Collapsible("show_technical", "concept_id: " + c.conceptId + (primary != null ? "\nselection: " + primary.Key + "\nmesh: " + string.Join(", ", controller.Selection.StructuresOf(primary)) : "") +
                        "\nmodel: " + c.modelStatus + " | " + c.licenseStatus + " | " + c.reviewStatus + (string.IsNullOrEmpty(c.infoNote) ? "" : "\n" + c.infoNote), true);
            }
            else if (controller.Mode == ExplorerMode.Atlas && showTechnical && primary != null)
                Collapsible("show_technical", "selection: " + primary.Key + "\nkind: " + primary.Kind + "\nmesh: " + string.Join(", ", controller.Selection.StructuresOf(primary)), true);
        }

        private void Field(string key, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Flow(cardRoot, Ui(key), 12, ButtonActive, FontStyle.Bold);
            Flow(cardRoot, text, 15, TextDark, FontStyle.Normal);
        }

        private void RelatedBlock(string key, List<EducationConcept> list)
        {
            if (list.Count == 0) return;
            Flow(cardRoot, Ui(key), 12, ButtonActive, FontStyle.Bold);
            foreach (var r in list)
            {
                var rc = r; var e = controller.ResolveConcept(rc, null);
                var b = Btn(cardRoot, r.name.Get(L) + (e == null ? "  — " + Ui("not_in_model") : ""), () =>
                {
                    if (e != null) controller.SelectEntry(e, CtrlHeld());
                    else { infoOnly = rc; controller.ClearSelection(); RefreshCard(); }
                }, 0, 26, true, 8);
                b.Item2.alignment = TextAnchor.MiddleLeft; b.Item2.fontSize = 13;
            }
        }

        private readonly HashSet<string> openCollapsibles = new HashSet<string>();

        private void Collapsible(string key, string body, bool technical = false)
        {
            bool open = openCollapsibles.Contains(key);
            var b = Btn(cardRoot, (open ? "▾ " : "▸ ") + Ui(key), () => { if (!openCollapsibles.Remove(key)) openCollapsibles.Add(key); RefreshCard(); }, 0, 26, true, 6);
            b.Item2.alignment = TextAnchor.MiddleLeft; b.Item2.fontSize = 13; b.Item3.color = SectionBg;
            if (open) Flow(cardRoot, body, technical ? 11 : 12, TextGrey, FontStyle.Normal);
        }

        private void SelectionList()
        {
            var items = controller.Multi.Items;
            if (items.Count < 2 && !controller.Multi.MultiMode) return;
            Flow(selRoot, Ui("selected_items") + $" ({items.Count})", 13, ButtonActive, FontStyle.Bold);
            foreach (var e in items)
            {
                var ee = e;
                var row = HRowLayout(selRoot, 3);
                var n = Btn(row, e.GetName(L), () => controller.Multi.Select(ee, false), 0, 24, true, 6);
                n.Item2.alignment = TextAnchor.MiddleLeft; n.Item2.fontSize = 12; n.Item1.GetComponent<LayoutElement>().flexibleWidth = 1;
                Btn(row, "×", () => controller.Deselect(ee), 26, 24);
            }
        }

        private void HiddenList()
        {
            var hidden = controller.View.Hidden;
            if (hidden.Count == 0) return;
            Flow(hiddenRoot, Ui("hidden_items") + $" ({hidden.Count})", 13, ButtonActive, FontStyle.Bold);
            foreach (var h in hidden)
            {
                var hh = h;
                var e = controller.Selection.Catalog.Get(h.key) ?? controller.Selection.Catalog.GetWhole(h.structureId);
                var row = HRowLayout(hiddenRoot, 3);
                var t = Label(row, (e != null ? e.GetName(L) : h.structureId) + (h.IsRegion ? " ◐" : ""), 12, TextDark, FontStyle.Normal, TextAnchor.MiddleLeft, 0);
                t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                Btn(row, Ui("show"), () => controller.View.ShowHidden(hh), 70, 24);
            }
            Btn(hiddenRoot, Ui("show_all_hidden"), () => controller.View.ShowAllHidden(), 0, 26);
        }

        private void PelvimetryPanel()
        {
            var tool = controller.Pelvimetry;
            Flow(pelvRoot, Ui("pelvimetry_tool"), 20, TextDark, FontStyle.Bold);
            var exit = Btn(pelvRoot, "✕ " + Ui("exit_pelvimetry"), () => controller.ExitPelvimetry(), 0, 28);
            exit.Item3.color = new Color32(0xF3, 0xE3, 0xD3, 255);
            foreach (var s in tool.States)
            {
                var st = s;
                var label = s.Record.name.Get(L) + (s.Supported ? "" : "  — " + Ui("measurement_not_computed"));
                var b = Btn(pelvRoot, label, () => controller.ShowMeasurement(st.Record.id), 0, 26, true, 8);
                b.Item2.alignment = TextAnchor.MiddleLeft; b.Item2.fontSize = 13;
                if (!s.Supported) { b.Item2.color = TextGrey; b.Item2.fontStyle = FontStyle.Italic; }
                SetActive(b, tool.Current == s);
                if (!s.Supported) b.Item2.color = tool.Current == s ? Color.white : TextGrey;
            }
            var cur = tool.Current;
            if (cur == null) return;
            Flow(pelvRoot, cur.Record.name.Get(L), 17, TextDark, FontStyle.Bold);
            Flow(pelvRoot, Ui("pending_review"), 12, Warning, FontStyle.Bold);
            if (cur.Supported) Flow(pelvRoot, Ui("model_value") + ": " + tool.ValueText(L), 15, TextDark, FontStyle.Normal);
            else Flow(pelvRoot, Ui("measurement_not_computed"), 14, TextGrey, FontStyle.Italic);
            if (!string.IsNullOrEmpty(cur.Record.textbookReference)) Flow(pelvRoot, Ui("textbook_reference") + ": " + cur.Record.textbookReference, 13, TextDark, FontStyle.Normal);
            if (cur.Supported) Btn(pelvRoot, Ui("suitable_view"), () => controller.ApplyMeasurementView(), 0, 26);
        }

        // =================================================================== panels, viewport, labels
        private void ApplyPanels()
        {
            leftPanel.gameObject.SetActive(leftOpen); leftCollapsed.gameObject.SetActive(!leftOpen);
            rightPanel.gameObject.SetActive(rightOpen); rightCollapsed.gameObject.SetActive(!rightOpen);
            bottomBar.offsetMin = new Vector2(leftOpen ? 376 : 44, 8);
            bottomBar.offsetMax = new Vector2(rightOpen ? -416 : -44, BottomBarTop);
            UpdateViewport(true);
        }

        private Rect ViewportPixels()
        {
            var cam = controller.Explorer.Orbit.Camera;
            float w = cam.pixelWidth, h = cam.pixelHeight;
            float x0 = leftOpen ? ScreenRect(leftPanel).xMax : ScreenRect(leftCollapsed).xMax;
            float x1 = rightOpen ? ScreenRect(rightPanel).xMin : ScreenRect(rightCollapsed).xMin;
            float y1 = ScreenRect(topBar).yMin, y0 = ScreenRect(bottomBar).yMax;
            return UnityEngine.Rect.MinMaxRect(Mathf.Clamp(x0, 0, w), Mathf.Clamp(y0, 0, h), Mathf.Clamp(x1, 0, w), Mathf.Clamp(y1, 0, h));
        }

        public void UpdateViewport(bool refit)
        {
            var cam = controller.Explorer.Orbit.Camera;
            if (cam == null || leftPanel == null) return;
            Canvas.ForceUpdateCanvases();
            var r = ViewportPixels();
            float w = cam.pixelWidth, h = cam.pixelHeight;
            controller.Explorer.Orbit.SetFreeViewport(UnityEngine.Rect.MinMaxRect(r.xMin / w, r.yMin / h, r.xMax / w, r.yMax / h), refit);
            lastW = Screen.width; lastH = Screen.height;
            labelsDirty = true;
        }

        private void LateUpdate()
        {
            if (canvas == null) return;
            if (Screen.width != lastW || Screen.height != lastH) UpdateViewport(false);
            var cam = controller.Explorer.Orbit.Camera;
            if (cam != null && (cam.transform.position != lastCamPos || cam.transform.rotation != lastCamRot)) { labelsDirty = true; lastCamPos = cam.transform.position; lastCamRot = cam.transform.rotation; }
            if (labelsDirty) { labelsDirty = false; RefreshLabels(); }
            if (tooltipOwner == null ? tooltipBox != null && tooltipBox.gameObject.activeSelf : !tooltipOwner.isActiveAndEnabled) HideTooltip(null);
            UpdateHover();
        }

        private void UpdateHover()
        {
            var h = controller.Selection.Hovered;
            bool show = h != null && !controller.Multi.Contains(h);
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (show && mouse != null)
            {
                hoverText.text = h.GetName(L);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, mouse.position.ReadValue() + new Vector2(16, 14), canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var lp);
                hoverText.rectTransform.anchorMin = hoverText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                hoverText.rectTransform.pivot = new Vector2(0, 0.5f);
                hoverText.rectTransform.sizeDelta = new Vector2(hoverText.preferredWidth + 4, 22);
                hoverText.rectTransform.anchoredPosition = lp;
            }
#endif
            hoverText.gameObject.SetActive(show);
        }

        /// <summary>Lays out on-model labels: leader line from a small anchor dot to a text box pushed outwards; boxes never overlap and stay inside the free viewport.</summary>
        public void RefreshLabels()
        {
            var cam = controller.Explorer.Orbit.Camera;
            if (cam == null) return;
            var vp = ViewportPixels();
            controller.Labels.Refresh(cam, L, vp);
            var items = controller.Labels.Items;
            float scale = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            var center = vp.center;
            var placed = new List<Rect>();
            int used = 0;
            foreach (var it in items)
            {
                var (dot, line, box, text) = LabelWidget(used++);
                text.text = it.Text;
                text.fontStyle = it.Primary ? FontStyle.Bold : FontStyle.Normal;
                var size = new Vector2(text.preferredWidth + 14, 24) * scale;
                Vector2 anchor = it.Screen;
                var dir = (anchor - center); if (dir.sqrMagnitude < 1f) dir = Vector2.up; dir.Normalize();
                Vector2 pos = anchor + dir * 70f * scale;
                var rect = new Rect(pos.x - (dir.x < 0 ? size.x : 0), pos.y - size.y * 0.5f, size.x, size.y);
                for (int k = 0; k < 12 && placed.Exists(p => p.Overlaps(rect)); k++) rect.y += (dir.y >= 0 ? 1 : -1) * (size.y + 4 * scale);
                rect.x = Mathf.Clamp(rect.x, vp.xMin + 4, vp.xMax - rect.width - 4);
                rect.y = Mathf.Clamp(rect.y, vp.yMin + 4, vp.yMax - rect.height - 4);
                placed.Add(rect);
                SetPixelRect(box, rect, scale);
                SetPixelRect(dot, new Rect(anchor.x - 3 * scale, anchor.y - 3 * scale, 6 * scale, 6 * scale), scale);
                var end = new Vector2(dir.x < 0 ? rect.xMax : rect.xMin, rect.center.y);
                var d = end - anchor; float len = d.magnitude;
                SetPixelRect(line, new Rect(anchor.x, anchor.y - 0.75f * scale, len, 1.5f * scale), scale);
                line.pivot = new Vector2(0, 0.5f);
                line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                dot.gameObject.SetActive(true); line.gameObject.SetActive(true); box.gameObject.SetActive(true);
            }
            for (int i = used; i < labelPool.Count; i++) { labelPool[i].dot.gameObject.SetActive(false); labelPool[i].line.gameObject.SetActive(false); labelPool[i].box.gameObject.SetActive(false); }
            // measurement value on the model
            var tool = controller.Pelvimetry;
            if (tool.Active && tool.Current != null && tool.Current.Supported)
            {
                var sp = cam.WorldToScreenPoint(tool.LabelWorld);
                measureLabel.text = tool.ValueText(L);
                var sz = new Vector2(measureLabel.preferredWidth + 12, 24) * scale;
                var r = new Rect(Mathf.Clamp(sp.x + 10 * scale, vp.xMin, vp.xMax - sz.x), Mathf.Clamp(sp.y + 10 * scale, vp.yMin, vp.yMax - sz.y), sz.x, sz.y);
                SetPixelRect(measureLabel.rectTransform, r, scale);
                measureLabel.gameObject.SetActive(sp.z > 0);
            }
            else measureLabel.gameObject.SetActive(false);
        }

        /// <summary>Opens tree branches by path ("bones/hip_bone", "bones/hip_bone/ilium") — for guided learning and screenshots.</summary>
        public void ExpandTree(params string[] keys) { foreach (var k in keys) expanded.Add(k); RebuildList(); }
        public void SetPanels(bool left, bool right) { leftOpen = left; rightOpen = right; ApplyPanels(); }
        public RectTransform LeftPanel => leftPanel;
        public Button LeftCollapseButton { get; private set; }
        public Button LeftReopenButton { get; private set; }
        public RectTransform RightPanel => rightPanel;
        public RectTransform CardRoot => cardRoot;

        public int VisibleLabelCount { get { int n = 0; foreach (var l in labelPool) if (l.box.gameObject.activeSelf) n++; return n; } }
        public IEnumerable<RectTransform> LabelBoxes { get { foreach (var l in labelPool) if (l.box.gameObject.activeSelf) yield return l.box; } }

        private (RectTransform, RectTransform, RectTransform, Text) LabelWidget(int i)
        {
            while (labelPool.Count <= i)
            {
                var line = Rect(labelLayer, "LeaderLine", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                line.gameObject.AddComponent<Image>().color = LabelInk;
                var dot = Rect(labelLayer, "Anchor", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                dot.gameObject.AddComponent<Image>().color = LabelInk;
                var box = Rect(labelLayer, "LabelBox", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                box.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.92f);
                var t = Label(box, "", 14, LabelInk, FontStyle.Normal, TextAnchor.MiddleCenter, 0);
                Stretch(t.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                labelPool.Add((dot, line, box, t));
            }
            return labelPool[i];
        }

        private void SetPixelRect(RectTransform rt, Rect px, float scale)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = rt.name == "LeaderLine" ? new Vector2(0, 0.5f) : Vector2.zero;
            rt.sizeDelta = new Vector2(px.width, px.height) / scale;
            rt.anchoredPosition = rt.name == "LeaderLine" ? new Vector2(px.x, px.y + px.height * 0.5f) / scale : new Vector2(px.x, px.y) / scale;
            if (rt.name != "LeaderLine") rt.localRotation = Quaternion.identity;
        }

        private readonly Vector3[] corners = new Vector3[4];
        private Rect ScreenRect(RectTransform rt)
        {
            rt.GetWorldCorners(corners);
            Vector2 a = corners[0], b = corners[2];
            if (canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                a = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, corners[0]);
                b = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, corners[2]);
            }
            return UnityEngine.Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        public void ForceLayoutForCapture()
        {
            RefreshStates();
            Canvas.ForceUpdateCanvases();
            UpdateViewport(false);
            RefreshLabels();
            Canvas.ForceUpdateCanvases();
        }

        // =================================================================== widgets
        private void Clear(RectTransform rt)
        {
            if (rt == null) return;
            for (int i = rt.childCount - 1; i >= 0; i--)
            {
                var go = rt.GetChild(i).gameObject;
                foreach (var c in go.GetComponentsInChildren<Component>(true)) refreshers.RemoveAll(r => (object)r.owner == c);
                Kill(go);
            }
        }

        private static void Kill(GameObject go) { if (Application.isPlaying) Destroy(go); else DestroyImmediate(go); }

        private void Tip(Selectable s, string key)
        {
            var trig = s.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(ev => ShowTooltip(s, Ui(key), ((PointerEventData)ev).position));
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => HideTooltip(s));
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(_ => HideTooltip(null));
            trig.triggers.Add(enter); trig.triggers.Add(exit); trig.triggers.Add(down);
        }

        // one tooltip at a time: a dark box with readable text, kept inside the screen, never under the pointer
        private void ShowTooltip(Selectable owner, string text, Vector2 screenPos)
        {
            if (tooltipBox == null || string.IsNullOrEmpty(text)) return;
            tooltipOwner = owner;
            tooltip.text = text;
            float scale = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            float w = Mathf.Min(tooltip.preferredWidth + 18f, 320f);
            tooltip.rectTransform.sizeDelta = Vector2.zero;
            var settings = tooltip.GetGenerationSettings(new Vector2(w - 16f, 0f));
            float h = tooltip.cachedTextGeneratorForLayout.GetPreferredHeight(text, settings) / tooltip.pixelsPerUnit + 8f;
            tooltipBox.sizeDelta = new Vector2(w, Mathf.Max(24f, h));
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            // above the pointer; below it near the top edge
            var p = screenPos + new Vector2(0, 26f * scale);
            if (p.y + tooltipBox.sizeDelta.y * scale > Screen.height - 4) p = screenPos - new Vector2(0, 30f * scale);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, p, cam, out var lp);
            var half = root.rect.size * 0.5f; var hs = tooltipBox.sizeDelta * 0.5f;
            lp.x = Mathf.Clamp(lp.x, -half.x + hs.x + 4, half.x - hs.x - 4);
            lp.y = Mathf.Clamp(lp.y, -half.y + hs.y + 4, half.y - hs.y - 4);
            tooltipBox.anchoredPosition = lp;
            tooltipBox.SetAsLastSibling();
            tooltipBox.gameObject.SetActive(true);
        }

        private void HideTooltip(Selectable owner)
        {
            if (tooltipBox == null) return;
            if (owner != null && owner != tooltipOwner) return;   // a late exit from another control must not hide the current tooltip
            tooltipOwner = null;
            tooltipBox.gameObject.SetActive(false);
        }

        private static void SetActive((Button, Text, Image) b, bool on) { b.Item3.color = on ? ButtonActive : ButtonBg; b.Item2.color = on ? Color.white : TextDark; }

        private RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.SetParent(parent, false); Stretch(rt, aMin, aMax, oMin, oMax); return rt;
        }

        private static void Stretch(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax) { rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax; }

        private RectTransform HRow(Transform parent, float spacing, RectOffset padding)
        {
            var rt = Rect(parent, "Row", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing; h.padding = padding; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            return rt;
        }

        private RectTransform HRowLayout(Transform parent, float spacing)
        {
            var go = new GameObject("Row", typeof(RectTransform)); go.transform.SetParent(parent, false);
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            return (RectTransform)go.transform;
        }

        private RectTransform HRowWrap(Transform parent)
        {
            var go = new GameObject("Chips", typeof(RectTransform)); go.transform.SetParent(parent, false);
            var g = go.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(108, 28); g.spacing = new Vector2(4, 4); g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 3;
            go.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return (RectTransform)go.transform;
        }

        private (Button, Text, Image) Chip(RectTransform parent, string text, Action a)
        {
            var b = Btn(parent, text, a, 0, 28);
            b.Item2.resizeTextForBestFit = true; b.Item2.resizeTextMinSize = 9; b.Item2.resizeTextMaxSize = 13;
            return b;
        }

        private RectTransform VBox(Transform parent, string name, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing; v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.childForceExpandWidth = true;
            return (RectTransform)go.transform;
        }

        private RectTransform VBoxStretch(RectTransform parent, float spacing, RectOffset pad)
        {
            var rt = Rect(parent, "Rows", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing; v.padding = pad; v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = true; v.childForceExpandWidth = true;
            return rt;
        }

        private void Spacer(Transform parent, float size)
        {
            var go = new GameObject("Spacer", typeof(RectTransform)); go.transform.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>(); le.preferredWidth = size; le.minWidth = size; le.preferredHeight = 1;
        }

        private Text Label(Transform parent, string text, int size, Color color, FontStyle style, TextAnchor anchor, float width)
        {
            var go = new GameObject("Text", typeof(RectTransform)); go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font; t.text = text; t.fontSize = size; t.color = color; t.fontStyle = style; t.alignment = anchor; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            if (width > 0) { var le = go.AddComponent<LayoutElement>(); le.preferredWidth = width; le.minWidth = width; }
            return t;
        }

        private Text Flow(Transform parent, string text, int size, Color color, FontStyle style) => Label(parent, text, size, color, style, TextAnchor.UpperLeft, 0);

        private (Button, Text, Image) Btn(Transform parent, string text, Action onClick, float width, float height, bool autoHeight = false, int indent = 6)
        {
            var go = new GameObject("Button", typeof(RectTransform)); go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>(); img.color = ButtonBg;
            var b = go.AddComponent<Button>(); b.targetGraphic = img;
            var colors = b.colors; colors.highlightedColor = new Color(0.92f, 0.95f, 1f); colors.pressedColor = new Color(0.8f, 0.86f, 0.95f); colors.disabledColor = new Color(0.94f, 0.95f, 0.96f); b.colors = colors;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            var le = go.AddComponent<LayoutElement>(); le.preferredHeight = height; le.minHeight = height;
            if (width > 0) { le.preferredWidth = width; le.minWidth = width; }
            var t = Label(go.transform, text, 14, TextDark, FontStyle.Normal, TextAnchor.MiddleCenter, 0);
            if (autoHeight)
            {
                var hlg = go.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(indent, 8, 4, 4);
                hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;
                le.preferredHeight = -1;
            }
            else Stretch(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(indent > 6 ? indent : 4, 0), new Vector2(-4, 0));
            return (b, t, img);
        }

        private Slider MakeSlider(Transform parent, float value, Action<float> onChange, Action begin, Action end)
        {
            var go = new GameObject("Opacity", typeof(RectTransform)); go.transform.SetParent(parent, false);
            go.AddComponent<LayoutElement>().preferredHeight = 20;
            var bg = Rect(go.transform, "Track", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -3), new Vector2(0, 3));
            bg.gameObject.AddComponent<Image>().color = new Color32(0xC9, 0xD3, 0xE0, 255);
            var fillArea = Rect(go.transform, "FillArea", new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -3), new Vector2(0, 3));
            var fill = Rect(fillArea, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fill.gameObject.AddComponent<Image>().color = ButtonActive;
            var handleArea = Rect(go.transform, "HandleArea", Vector2.zero, Vector2.one, new Vector2(6, 0), new Vector2(-6, 0));
            var handle = Rect(handleArea, "Handle", Vector2.zero, new Vector2(0, 1), new Vector2(-6, 0), new Vector2(6, 0));
            var himg = handle.gameObject.AddComponent<Image>(); himg.color = Color.white;
            handle.gameObject.AddComponent<Outline>().effectColor = ButtonActive;
            var s = go.AddComponent<Slider>();
            s.fillRect = fill; s.handleRect = handle; s.targetGraphic = himg; s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0; s.maxValue = 1; s.SetValueWithoutNotify(value);
            s.onValueChanged.AddListener(v => onChange(v));
            var trig = go.AddComponent<EventTrigger>();
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown }; down.callback.AddListener(_ => begin());
            var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp }; up.callback.AddListener(_ => end());
            trig.triggers.Add(down); trig.triggers.Add(up);
            return s;
        }

        private RectTransform MakeScroll(RectTransform area)
        {
            var sr = area.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false; sr.scrollSensitivity = 30f; sr.movementType = ScrollRect.MovementType.Clamped;
            var viewport = Rect(area, "Viewport", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.01f);
            var content = Rect(viewport, "Content", new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            content.pivot = new Vector2(0.5f, 1f);
            var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(8, 8, 6, 8); v.spacing = 4;
            v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.childForceExpandWidth = true;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = viewport; sr.content = content;
            return content;
        }

        private InputField MakeInput(RectTransform parent)
        {
            var go = new GameObject("Search", typeof(RectTransform)); go.transform.SetParent(parent, false);
            go.AddComponent<LayoutElement>().preferredHeight = 34;
            go.AddComponent<Image>().color = Color.white;
            var input = go.AddComponent<InputField>();
            var text = Label(go.transform, "", 14, TextDark, FontStyle.Normal, TextAnchor.MiddleLeft, 0);
            Stretch(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0)); text.supportRichText = false;
            var ph = Label(go.transform, "", 14, TextGrey, FontStyle.Italic, TextAnchor.MiddleLeft, 0);
            Stretch(ph.rectTransform, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0));
            input.textComponent = text; input.placeholder = ph;
            return input;
        }

#if UNITY_EDITOR
        public void EditorSetup(ExplorerV34Controller c) { controller = c; }
#endif
    }
}
