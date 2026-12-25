using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Desktop Explorer interface built from code with uGUI (no third-party UI, no TextMesh Pro essentials needed).
    /// The legacy runtime font renders Turkish and Portuguese characters. All texts are re-resolved on language change;
    /// selection, highlight and visibility are untouched by it. Can be switched to a world-space canvas for XR later.
    /// </summary>
    [DisallowMultipleComponent]
    public class BoneExplorerUI : MonoBehaviour
    {
        [SerializeField] private BoneAnatomyExplorer explorer;
        [Tooltip("CanvasScaler reference. 1600x900 keeps text readable from 1280x720 up to 2560x1440.")]
        [SerializeField] private int uiReferenceWidth = 1600;
        [SerializeField] private int uiReferenceHeight = 900;
        [Tooltip("Desktop: OS UI font when available (sharper hinting); falls back to Unity's built-in font.")]
        [SerializeField] private string[] preferredOsFonts = { "Segoe UI", "Arial" };

        private static readonly Color TopBar = new Color32(0x1E, 0x4D, 0x7B, 255);
        private static readonly Color PanelBg = new Color32(0xF7, 0xF9, 0xFC, 250);
        private static readonly Color TextDark = new Color32(0x14, 0x1E, 0x2B, 255);
        private static readonly Color TextGrey = new Color32(0x45, 0x50, 0x5E, 255);
        private static readonly Color ButtonBg = new Color32(0xE6, 0xEC, 0xF4, 255);
        private static readonly Color ButtonActive = new Color32(0x2E, 0x6D, 0xB4, 255);
        private static readonly Color Warning = new Color32(0xB8, 0x5C, 0x00, 255);
        private static readonly Color Highlight = new Color32(0xFF, 0xC2, 0x00, 255);

        private Font font;
        private Canvas canvas;
        private AnatomyConceptDatabase db;
        private AnatomySelectionService sel;
        private readonly List<Action> refreshers = new List<Action>();

        // list
        private InputField search;
        private RectTransform listContent;
        private readonly List<(ConceptEntry entry, GameObject go, Text text, Image image)> listItems = new List<(ConceptEntry, GameObject, Text, Image)>();
        private readonly List<(string header, Text text)> listHeaders = new List<(string, Text)>();

        // tabs
        private RectTransform infoPage, visPage, measPage;
        private int tab;
        private RectTransform relatedRoot;
        private Text infoTitle, infoLatin, infoMeta, infoStatus, infoNote, infoDesc;
        private Text hoverLabel;
        private RectTransform labelLayer;
        private readonly List<(AnatomyMeasurementSystem.MeasurementState s, Text t)> measLabels = new List<(AnatomyMeasurementSystem.MeasurementState, Text)>();
        private readonly List<(LandmarkMarker m, Text t, ConceptEntry e)> lmLabels = new List<(LandmarkMarker, Text, ConceptEntry)>();

        public Canvas Canvas => canvas;
        private AnatomyLanguage L => ExplorerLanguage.Current;
        private string Ui(string key) => db.Ui(key, L);

        private void Start()
        {
            if (canvas == null) Build(null);
        }

        private void OnDestroy() => Teardown();

        /// <summary>Unsubscribes from shared state (also used by editor screenshot capture).</summary>
        public void Teardown()
        {
            ExplorerLanguage.Changed -= OnLanguage;
            if (canvas != null)
            {
                if (Application.isPlaying) Destroy(canvas.gameObject); else DestroyImmediate(canvas.gameObject);
                canvas = null;
            }
        }

        /// <summary>Builds the UI. renderCamera != null -> ScreenSpaceCamera (used for editor screenshots).</summary>
        public void Build(Camera renderCamera)
        {
            sel = explorer.Selection;
            sel.Initialize();
            explorer.Measurements.Initialize();
            db = sel.Database;
            font = LoadFont();

            var cgo = new GameObject("ExplorerCanvas", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>();
            if (renderCamera != null) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = renderCamera; canvas.planeDistance = 0.2f; }
            else canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(uiReferenceWidth, uiReferenceHeight);
            scaler.matchWidthOrHeight = 0.5f;
            canvas.pixelPerfect = canvas.renderMode == RenderMode.ScreenSpaceOverlay;   // crisp text/edges on desktop
            cgo.AddComponent<GraphicRaycaster>();
            var root = (RectTransform)cgo.transform;

            labelLayer = Rect(root, "Labels", new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            BuildTopBar(root);
            BuildList(root);
            BuildRightPanel(root);
            BuildBottomBar(root);
            BuildOverlayLabels();

            sel.SelectionChanged += _ => { RefreshInfo(); RefreshListState(); };
            sel.HoverChanged += _ => RefreshHover();
            sel.LevelChanged += _ => RefreshAll();
            explorer.Visibility.Changed += RefreshAll;
            explorer.Measurements.Changed += RefreshMeasurementTexts;
            ExplorerLanguage.Changed += OnLanguage;
            ShowTab(0);
            RefreshAll();
            UpdateViewport(true);
        }

        // Segoe UI has a deep descender, so single-line labels sit slightly low in Unity's legacy Text; lift them a little.
        private int textNudge;

        private Font LoadFont()
        {
            if (Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor ||
                Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor)
            {
                var installed = Font.GetOSInstalledFontNames();
                foreach (var name in preferredOsFonts)
                    if (Array.IndexOf(installed, name) >= 0)
                    {
                        textNudge = name == "Segoe UI" ? 2 : 0;
                        return Font.CreateDynamicFontFromOSFont(name, 16);
                    }
            }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private RectTransform leftPanel, rightPanel, topBar, bottomBar;
        private int lastW, lastH;

        /// <summary>Tells the camera which screen area the side panels leave free, so the model is framed there.</summary>
        public void UpdateViewport(bool refit)
        {
            var cam = explorer.Orbit.Camera;
            if (cam == null || leftPanel == null) return;
            Canvas.ForceUpdateCanvases();
            float w = cam.pixelWidth, h = cam.pixelHeight;
            float x0 = ScreenRect(leftPanel).xMax / w, x1 = ScreenRect(rightPanel).xMin / w;
            float y1 = ScreenRect(topBar).yMin / h, y0 = ScreenRect(bottomBar).yMax / h;
            explorer.Orbit.SetFreeViewport(UnityEngine.Rect.MinMaxRect(x0, y0, x1, y1), refit);
            lastW = Screen.width; lastH = Screen.height;
        }

        private readonly Vector3[] corners = new Vector3[4];

        private UnityEngine.Rect ScreenRect(RectTransform rt)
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

        private void OnLanguage(AnatomyLanguage _) => RefreshAll();

        public void RefreshAll()
        {
            foreach (var r in refreshers) r();
            RefreshList();
            RefreshInfo();
            RefreshMeasurementTexts();
        }

        // ---------------------------------------------------------------- top / bottom
        private void BuildTopBar(RectTransform root)
        {
            var bar = Rect(root, "TopBar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -56), Vector2.zero);
            topBar = bar;
            bar.gameObject.AddComponent<Image>().color = TopBar;
            var row = HRow(bar, 8, new RectOffset(14, 14, 9, 9));
            var title = Label(row, "", 21, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft, 0);
            var tle = title.gameObject.AddComponent<LayoutElement>();
            tle.minWidth = 200; tle.preferredWidth = 470; tle.flexibleWidth = 1;
            title.resizeTextForBestFit = true; title.resizeTextMinSize = 13; title.resizeTextMaxSize = 21;
            title.horizontalOverflow = HorizontalWrapMode.Wrap; title.verticalOverflow = VerticalWrapMode.Truncate;
            Bind(() => title.text = Ui(db.HasLayer("Ligaments") ? "app_title_softtissue" : db.HasLayer("Muscles") ? "app_title_muscles" : "app_title"));

            var langLabel = Label(row, "", 15, Color.white, FontStyle.Normal, TextAnchor.MiddleRight, 78);
            langLabel.resizeTextForBestFit = true; langLabel.resizeTextMinSize = 10; langLabel.resizeTextMaxSize = 15;
            Bind(() => langLabel.text = Ui("language"));
            foreach (AnatomyLanguage lang in Enum.GetValues(typeof(AnatomyLanguage)))
            {
                var l = lang;
                var b = Btn(row, ExplorerLanguage.Code(l), () => ExplorerLanguage.Current = l, 46, 36);
                Bind(() => SetActive(b, ExplorerLanguage.Current == l));
            }
            Spacer(row, 16);
            var levelLabel = Label(row, "", 15, Color.white, FontStyle.Normal, TextAnchor.MiddleRight, 118);
            levelLabel.resizeTextForBestFit = true; levelLabel.resizeTextMinSize = 11; levelLabel.resizeTextMaxSize = 15;
            Bind(() => levelLabel.text = Ui("level"));
            foreach (var pair in new[] { (SelectionLevel.WholeBone, "level_whole"), (SelectionLevel.Region, "level_region"), (SelectionLevel.Detail, "level_detail") })
            {
                var lv = pair.Item1; var key = pair.Item2;
                var b = Btn(row, "", () => sel.SetLevel(lv), 108, 36);
                b.Item2.resizeTextForBestFit = true; b.Item2.resizeTextMinSize = 11; b.Item2.resizeTextMaxSize = 15;
                Bind(() => { b.Item2.text = Ui(key); SetActive(b, sel.Level == lv); });
            }
            Spacer(row, 16);
            var reset = Btn(row, "", explorer.ResetAll, 96, 36);
            Bind(() => reset.Item2.text = Ui("reset"));
        }

        private void BuildBottomBar(RectTransform root)
        {
            var bar = Rect(root, "BottomBar", new Vector2(0, 0), new Vector2(1, 0), new Vector2(380, 8), new Vector2(-440, 82));
            bottomBar = bar;
            var row = HRow(bar, 6, new RectOffset(6, 6, 0, 0));
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.UpperCenter; hl.childForceExpandWidth = true;
            Stretch(row, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 26), Vector2.zero);
            var views = new[] { (AnatomicalView.Anterior, "view_anterior"), (AnatomicalView.Posterior, "view_posterior"), (AnatomicalView.LeftLateral, "view_left"),
                                (AnatomicalView.RightLateral, "view_right"), (AnatomicalView.Superior, "view_superior"), (AnatomicalView.Inferior, "view_inferior") };
            foreach (var v in views)
            {
                var view = v.Item1; var key = v.Item2;
                var b = Btn(row, "", () => explorer.Orbit.SetView(view), 0, 34);
                FlexibleLabelButton(b);
                Bind(() => b.Item2.text = Ui(key));
            }
            var rv = Btn(row, "", explorer.Orbit.ResetView, 0, 34);
            FlexibleLabelButton(rv);
            Bind(() => rv.Item2.text = Ui("view_reset"));
            var hint = Label(bar, "", 13, TextGrey, FontStyle.Normal, TextAnchor.LowerCenter, 0);
            Stretch(hint.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 22));
            hint.resizeTextForBestFit = true; hint.resizeTextMinSize = 10; hint.resizeTextMaxSize = 13;
            hint.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Bind(() => hint.text = Ui("hint"));
        }

        // ---------------------------------------------------------------- structure list
        private void BuildList(RectTransform root)
        {
            var panel = Rect(root, "StructureList", new Vector2(0, 0), new Vector2(0, 1), new Vector2(10, 10), new Vector2(370, -64));
            leftPanel = panel;
            panel.gameObject.AddComponent<Image>().color = PanelBg;
            search = MakeInput(panel, new Vector2(10, -50), new Vector2(-10, -10));
            search.onValueChanged.AddListener(_ => RefreshList());
            Bind(() => ((Text)search.placeholder).text = Ui("search"));

            var scroll = Rect(panel, "Scroll", Vector2.zero, Vector2.one, new Vector2(6, 6), new Vector2(-6, -58));
            listContent = MakeScroll(scroll);

            void Header(string key)
            {
                var t = Label(listContent, "", 15, ButtonActive, FontStyle.Bold, TextAnchor.LowerLeft, 0);
                t.gameObject.AddComponent<LayoutElement>().preferredHeight = 30;
                listHeaders.Add((key, t));
            }
            foreach (var layer in ExplorerLayers)
            {
                var ms = OrderedMeshes().FindAll(m => m.layer == layer);
                if (ms.Count == 0) continue;
                Header(LayerHeader(layer));
                foreach (var m in ms)
                {
                    AddItem(sel.Catalog.GetWhole(m.structureId), 0);
                    var subs = sel.Catalog.Entries.FindAll(e => e.PrimaryStructureId == m.structureId && e.Parts.Count == 1 &&
                        e.Kind != ConceptEntryKind.WholeBone && e.Kind != ConceptEntryKind.Landmark);
                    subs.Sort((a, b) => b.FaceCount != a.FaceCount ? b.FaceCount.CompareTo(a.FaceCount) : string.CompareOrdinal(a.Key, b.Key));
                    foreach (var e in subs) AddItem(e, 1);
                }
            }
            if (sel.Catalog.Entries.Exists(e => e.Kind == ConceptEntryKind.Group))
            {
                Header(db.HasLayer("Ligaments") ? "group_structure_groups" : "group_muscle_groups");
                foreach (var e in sel.Catalog.Entries) if (e.Kind == ConceptEntryKind.Group) AddItem(e, 0);
            }
            Header("group_bilateral");
            foreach (var e in sel.Catalog.Entries) if (e.Kind == ConceptEntryKind.Bilateral) AddItem(e, 0);
            Header("group_joints");
            foreach (var e in sel.Catalog.Entries) if (e.Kind == ConceptEntryKind.JointGroup) AddItem(e, 0);
            Header("group_landmarks");
            foreach (var e in sel.Catalog.Entries) if (e.Kind == ConceptEntryKind.Landmark) AddItem(e, 0);
            if (db.missing.Count > 0)
            {
                Header("group_missing");
                foreach (var mi in db.missing)
                {
                    var t = Label(listContent, "", 13, TextGrey, FontStyle.Italic, TextAnchor.MiddleLeft, 0);
                    t.gameObject.AddComponent<LayoutElement>().preferredHeight = 24;
                    missingItems.Add((mi, t));
                }
            }
        }

        private readonly List<(MissingStructure m, Text t)> missingItems = new List<(MissingStructure, Text)>();

        private static readonly string[] ExplorerLayers = { "Bones", "Muscles", "Ligaments", "ConnectiveTissue", "Joints" };
        private static bool IsSoftTissue(string layer) => layer == "Ligaments" || layer == "ConnectiveTissue" || layer == "Joints";
        private static string LayerHeader(string l) =>
            l == "Bones" ? "group_bones" : l == "Muscles" ? "group_muscles" : l == "Ligaments" ? "group_ligaments" : l == "ConnectiveTissue" ? "group_connective" : "group_joints_mesh";
        private static string LayerToggleKey(string l) =>
            l == "Bones" ? "layer_bones" : l == "Muscles" ? "layer_muscles" : l == "Ligaments" ? "layer_ligaments" : l == "ConnectiveTissue" ? "layer_connective" : "layer_joints";

        private List<MeshRegionSet> OrderedMeshes()
        {
            var order = new List<string> { "pelvis", "vertebrae", "femurs", "muscles_deep", "muscles_pelvic_wall", "muscles_superficial" };
            var list = new List<MeshRegionSet>(db.meshes);
            var index = new Dictionary<MeshRegionSet, int>();
            for (int i = 0; i < list.Count; i++) index[list[i]] = i;
            list.Sort((a, b) =>
            {
                int ga = order.IndexOf(a.visibilityGroup), gb = order.IndexOf(b.visibilityGroup);
                return ga != gb ? ga.CompareTo(gb) : index[a].CompareTo(index[b]);
            });
            return list;
        }

        private void AddItem(ConceptEntry e, int indent)
        {
            if (e == null) return;
            var b = Btn(listContent, "", () => sel.Select(e), 0, 28, true, 10 + indent * 16);
            b.Item2.alignment = TextAnchor.MiddleLeft;
            b.Item2.fontSize = 15;
            listItems.Add((e, b.Item1.gameObject, b.Item2, b.Item3));
        }

        private void RefreshList()
        {
            if (listContent == null) return;
            var q = search != null ? search.text.Trim().ToLowerInvariant() : "";
            foreach (var h in listHeaders) h.text.text = Ui(h.header);
            foreach (var it in listItems)
            {
                var name = it.entry.GetName(L);
                it.text.text = name + Suffix(it.entry);
                bool show = q.Length == 0 || name.ToLowerInvariant().Contains(q) ||
                            it.entry.Name.en.ToLowerInvariant().Contains(q) || it.entry.Name.la.ToLowerInvariant().Contains(q) ||
                            it.entry.Key.ToLowerInvariant().Contains(q);
                it.go.SetActive(show);
            }
            foreach (var mi in missingItems)
            {
                var name = mi.m.name.Get(L);
                mi.t.text = "   " + name + " — " + Ui("missing_geometry");
                mi.t.gameObject.SetActive(q.Length == 0 || name.ToLowerInvariant().Contains(q) || mi.m.conceptId.Contains(q));
            }
            RefreshListState();
        }

        private string Suffix(ConceptEntry e)
        {
            switch (e.Kind)
            {
                case ConceptEntryKind.ContactMask: return "  [mask]";
                case ConceptEntryKind.SchematicRegion: return "  [schematic]";
                case ConceptEntryKind.SourceSubdivision: return "  [source subdivision]";
                case ConceptEntryKind.Landmark: return e.Landmark != null && e.Landmark.schematic ? "  [schematic]" : "";
                default: return "";
            }
        }

        private void RefreshListState()
        {
            foreach (var it in listItems)
            {
                bool on = sel.Selected == it.entry;
                it.image.color = on ? Highlight : ButtonBg;
            }
        }

        // ---------------------------------------------------------------- right panel
        private void BuildRightPanel(RectTransform root)
        {
            var panel = Rect(root, "RightPanel", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-430, 10), new Vector2(-10, -64));
            rightPanel = panel;
            panel.gameObject.AddComponent<Image>().color = PanelBg;
            var tabs = Rect(panel, "Tabs", new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, -48), new Vector2(-10, -8));
            var row = HRow(tabs, 6, new RectOffset(0, 0, 0, 0));
            var keys = new[] { "tab_info", "tab_visibility", "tab_measure" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i; var key = keys[i];
                var b = Btn(row, "", () => ShowTab(idx), 128, 36);
                b.Item2.resizeTextForBestFit = true; b.Item2.resizeTextMinSize = 11; b.Item2.resizeTextMaxSize = 15;
                Bind(() => { b.Item2.text = Ui(key); SetActive(b, tab == idx); });
            }
            var body = Rect(panel, "Body", Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-4, -56));
            infoPage = MakeScroll(Rect(body, "InfoPage", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero));
            visPage = MakeScroll(Rect(body, "VisibilityPage", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero));
            measPage = MakeScroll(Rect(body, "MeasurementPage", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero));
            BuildInfo();
            BuildVisibility();
            BuildMeasurements();
        }

        private void ShowTab(int i)
        {
            tab = i;
            infoPage.parent.parent.gameObject.SetActive(i == 0);
            visPage.parent.parent.gameObject.SetActive(i == 1);
            measPage.parent.parent.gameObject.SetActive(i == 2);
            foreach (var r in refreshers) r();
        }

        private void BuildInfo()
        {
            infoTitle = Flow(infoPage, 24, TextDark, FontStyle.Bold);
            infoLatin = Flow(infoPage, 16, TextGrey, FontStyle.Italic);
            infoStatus = Flow(infoPage, 14, Warning, FontStyle.Bold);
            infoMeta = Flow(infoPage, 15, TextDark, FontStyle.Normal);
            infoNote = Flow(infoPage, 14, TextGrey, FontStyle.Normal);
            infoDesc = Flow(infoPage, 15, TextDark, FontStyle.Italic);
            var row = HRow(infoPage, 6, new RectOffset(0, 0, 4, 4));
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 40;
            var focus = Btn(row, "", explorer.FocusSelection, 120, 32);
            var clear = Btn(row, "", sel.Clear, 120, 32);
            Bind(() => { focus.Item2.text = Ui("focus"); clear.Item2.text = Ui("clear"); });
            relatedRoot = Rect(infoPage, "Related", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var v = relatedRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.spacing = 3;
            relatedRoot.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private void RefreshInfo()
        {
            if (infoTitle == null) return;
            var e = sel.Selected;
            for (int i = relatedRoot.childCount - 1; i >= 0; i--)
            {
                var child = relatedRoot.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }
            if (e == null)
            {
                infoTitle.text = Ui("nothing_selected");
                infoLatin.text = infoStatus.text = infoMeta.text = infoNote.text = infoDesc.text = "";
                return;
            }
            infoTitle.text = e.GetName(L);
            infoLatin.text = L != AnatomyLanguage.Latin && e.Name.Has(AnatomyLanguage.Latin) ? Ui("latin") + ": " + e.Name.la : "";
            infoStatus.text = e.Kind == ConceptEntryKind.WholeBone && e.Layer == "Bones" ? "" : Ui("status_unverified");
            var structures = string.Join(", ", sel.StructuresOf(e));
            infoMeta.text = $"{Ui("type")}: {TypeText(e)}\n{Ui("structure")}: {structures}\n{Ui("side")}: {SideText(e.Side)}\n" +
                            $"{Ui("source")}: {(string.IsNullOrEmpty(e.SourcePages) ? "-" : e.SourcePages)}\nID: {e.Key}";
            var note = string.IsNullOrEmpty(e.Note) ? "" : "Data note (EN): " + e.Note;
            if (e.Layer == "Muscles" || IsSoftTissue(e.Layer))
            {
                var mesh = e.Parts.Count > 0 ? db.GetMesh(e.Parts[0].StructureId) : null;
                var reference = e.Parts.Count > 0 ? db.GetReference(e.Parts[0].StructureId) : null;
                if (reference != null && (e.Kind == ConceptEntryKind.WholeBone || e.Kind == ConceptEntryKind.ContactMask))
                    note += (note.Length > 0 ? "\n" : "") + Ui("textbook_attach") + ":\n" + Ui("origin") + ": " + reference.origin + "\n" + Ui("insertion") + ": " + reference.insertion;
                note += (note.Length > 0 ? "\n" : "") + Ui(IsSoftTissue(e.Layer) ? "composite_note_soft" : "composite_note");
                if (IsSoftTissue(e.Layer) && mesh != null && !mesh.licensePending) note += "\n" + Ui("identification_note") + "\n" + Ui("dundee_attribution");
                if (mesh == null || mesh.licensePending) note += "\n" + Ui("license_pending");
            }
            infoNote.text = note;
            infoDesc.text = Ui("no_description");

            if (sel.LastHit.IsValid && e.Kind != ConceptEntryKind.Landmark)
                AddRelated("at_point", sel.CandidatesAt(sel.LastHit), 8);
            AddRelated("part_of", e.PartOf, 8);
            AddRelated("contains", e.Contains, 10);
        }

        private void AddRelated(string key, List<ConceptEntry> list, int max)
        {
            if (list == null || list.Count == 0) return;
            var h = Label(relatedRoot, Ui(key), 14, ButtonActive, FontStyle.Bold, TextAnchor.LowerLeft, 0);
            h.gameObject.AddComponent<LayoutElement>().preferredHeight = 26;
            int n = 0;
            foreach (var r in list)
            {
                if (n++ >= max) break;
                var target = r;
                var b = Btn(relatedRoot, target.GetName(L), () => sel.Select(target), 0, 26, true);
                b.Item2.alignment = TextAnchor.MiddleLeft; b.Item2.fontSize = 14;
                if (target == sel.Selected) b.Item3.color = Highlight;
            }
        }

        private string TypeText(ConceptEntry e)
        {
            bool muscle = e.Layer == "Muscles", soft = IsSoftTissue(e.Layer);
            switch (e.Kind)
            {
                case ConceptEntryKind.WholeBone: return Ui(soft ? "type_whole_structure" : muscle ? "type_whole_muscle" : "type_whole");
                case ConceptEntryKind.ContactMask: return Ui(soft ? "type_soft_contact" : muscle ? "type_muscle_contact" : "type_contact");
                case ConceptEntryKind.SchematicRegion: return Ui("type_schematic");
                case ConceptEntryKind.SourceSubdivision: return Ui("type_source_subdivision");
                case ConceptEntryKind.Bilateral: return Ui("type_bilateral");
                case ConceptEntryKind.JointGroup: return Ui("type_joint");
                case ConceptEntryKind.Group: return Ui(soft ? "type_structure_group" : "type_group");
                case ConceptEntryKind.Landmark: return e.Landmark != null && e.Landmark.schematic ? Ui("type_schematic_marker") : Ui("type_landmark");
                default: return Ui("type_region");
            }
        }

        private string SideText(string side)
        {
            switch (side)
            {
                case "L": return Ui("left");
                case "R": return Ui("right");
                case "both": return Ui("both");
                default: return Ui("midline");
            }
        }

        private void BuildVisibility()
        {
            var vis = explorer.Visibility;
            void Head(string key)
            {
                var h = Label(visPage, "", 15, ButtonActive, FontStyle.Bold, TextAnchor.LowerLeft, 0);
                h.gameObject.AddComponent<LayoutElement>().preferredHeight = 28;
                Bind(() => h.text = Ui(key));
            }
            void Toggle(Func<string> label, Func<bool> isOn, Action click)
            {
                var b = Btn(visPage, "", click, 0, 30, true);
                b.Item2.alignment = TextAnchor.MiddleLeft;
                Bind(() => { b.Item2.text = label() + " — " + Ui(isOn() ? "visible" : "hidden"); SetActive(b, isOn()); });
            }
            Head("layers");
            foreach (var layer in ExplorerLayers)
            {
                if (!db.HasLayer(layer)) continue;
                var l = layer;
                Toggle(() => Ui(LayerToggleKey(l)), () => vis.IsLayerVisible(l), () => vis.SetLayerVisible(l, !vis.IsLayerVisible(l)));
            }
            foreach (var g in new[] { ("vertebrae", "vertebrae"), ("femurs", "femurs"), ("muscles_deep", "muscles_deep"), ("muscles_pelvic_wall", "muscles_wall"), ("muscles_superficial", "muscles_superficial") })
            {
                if (!vis.HasGroup(g.Item1)) continue;
                var group = g.Item1; var key = g.Item2;
                Toggle(() => Ui(key), () => vis.IsGroupVisible(group), () => vis.SetGroupVisible(group, !vis.IsGroupVisible(group)));
            }
            Spacer(visPage, 6);
            var all = Btn(visPage, "", vis.ShowAll, 0, 30);
            var hide = Btn(visPage, "", vis.HideNonSelected, 0, 30);
            var iso = Btn(visPage, "", explorer.IsolateSelection, 0, 30);
            var ghost = Btn(visPage, "", () => vis.SetGhost(!vis.GhostMode), 0, 30);
            Bind(() =>
            {
                all.Item2.text = Ui("show_all"); hide.Item2.text = Ui("hide_others"); iso.Item2.text = Ui("isolate");
                ghost.Item2.text = Ui("ghost"); SetActive(ghost, vis.GhostMode);
            });
            foreach (var layer in ExplorerLayers)
            {
                if (!db.HasLayer(layer)) continue;
                Head(LayerHeader(layer));
                foreach (var m in OrderedMeshes())
                {
                    if (m.layer != layer) continue;
                    var id = m.structureId;
                    var whole = sel.Catalog.GetWhole(id);
                    Toggle(() => whole.GetName(L), () => vis.IsVisible(id), () => vis.Toggle(id));
                }
            }
            Head("layers");
            var layers = Flow(visPage, 13, TextDark, FontStyle.Normal);
            Bind(() =>
            {
                string Av(ExplorerLayer l) => vis.IsLayerAvailable(l) ? Ui("layer_available") : Ui("layer_unavailable");
                layers.text = $"Bones — {Av(ExplorerLayer.Bones)}\nMuscles — {Av(ExplorerLayer.Muscles)}" +
                              (db.HasLayer("Muscles") ? " (" + Ui("license_pending") + ")" : "") +
                              (db.HasLayer("Joints") ? $"\nJoints — {Ui("layer_available")}" : $"\nJoints — {Ui("layer_joints_note")}") +
                              $"\nLigaments — {Av(ExplorerLayer.Ligaments)}" +
                              (db.HasLayer("ConnectiveTissue") ? $"\nConnective tissue — {Ui("layer_available")}" : "") +
                              $"\nOrgans — {Av(ExplorerLayer.Organs)}";
            });
        }

        private readonly List<(AnatomyMeasurementSystem.MeasurementState s, (Button, Text, Image) b)> measRows =
            new List<(AnatomyMeasurementSystem.MeasurementState, (Button, Text, Image))>();
        private (Button, Text, Image) landmarkButton;

        private void BuildMeasurements()
        {
            var ms = explorer.Measurements;
            var note = Flow(measPage, 13, Warning, FontStyle.Normal);
            Bind(() => note.text = Ui("measure_note"));
            landmarkButton = Btn(measPage, "", () => ms.SetLandmarksVisible(!ms.LandmarksVisible), 0, 32);
            foreach (var s in ms.States)
            {
                var state = s;
                var b = Btn(measPage, "", () => ms.SetVisible(state, !state.Visible), 0, 40, true);
                b.Item2.alignment = TextAnchor.MiddleLeft; b.Item2.fontSize = 14;
                b.Item2.horizontalOverflow = HorizontalWrapMode.Wrap;
                b.Item1.interactable = s.Supported;
                measRows.Add((s, b));
            }
        }

        private void RefreshMeasurementTexts()
        {
            if (landmarkButton.Item2 == null) return;
            var ms = explorer.Measurements;
            landmarkButton.Item2.text = Ui("landmarks_toggle");
            SetActive(landmarkButton, ms.LandmarksVisible);
            foreach (var r in measRows)
            {
                r.b.Item2.text = ms.Describe(r.s, L, db);
                SetActive(r.b, r.s.Visible);
                if (!r.s.Supported) r.b.Item3.color = new Color(0.85f, 0.85f, 0.85f);
            }
            foreach (var l in measLabels) l.t.text = ms.Describe(l.s, L, db);
            foreach (var l in lmLabels) l.t.text = l.e.GetName(L) + (l.m.Schematic ? " (schematic)" : "");
        }

        // ---------------------------------------------------------------- overlay labels
        private void BuildOverlayLabels()
        {
            foreach (var s in explorer.Measurements.States)
            {
                if (!s.Supported) continue;
                var t = Label(labelLayer, "", 13, new Color32(0x0B, 0x3D, 0x91, 255), FontStyle.Bold, TextAnchor.MiddleCenter, 0);
                t.rectTransform.sizeDelta = new Vector2(420, 22);
                AddBackdrop(t);
                measLabels.Add((s, t));
            }
            foreach (var e in sel.Catalog.Entries)
            {
                if (e.Kind != ConceptEntryKind.Landmark) continue;
                if (!explorer.Measurements.TryGetLandmark(e.Landmark.id, out var m)) continue;
                var t = Label(labelLayer, "", 11, TextDark, FontStyle.Normal, TextAnchor.MiddleLeft, 0);
                t.rectTransform.sizeDelta = new Vector2(260, 18);
                t.rectTransform.pivot = new Vector2(0, 0.5f);
                lmLabels.Add((m, t, e));
            }
            hoverLabel = Label(labelLayer, "", 14, TextDark, FontStyle.Bold, TextAnchor.MiddleLeft, 0);
            hoverLabel.rectTransform.sizeDelta = new Vector2(360, 24);
            hoverLabel.rectTransform.pivot = new Vector2(0, 0.5f);
            AddBackdrop(hoverLabel);
            hoverLabel.transform.parent.gameObject.SetActive(false);
        }

        private void AddBackdrop(Text t)
        {
            var holder = new GameObject(t.name + "_bg", typeof(RectTransform));
            var hr = (RectTransform)holder.transform;
            hr.SetParent(t.transform.parent, false);
            hr.sizeDelta = t.rectTransform.sizeDelta;
            hr.pivot = t.rectTransform.pivot;
            var img = holder.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.82f);
            img.raycastTarget = false;
            t.transform.SetParent(hr, false);
            Stretch(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(6, 0), new Vector2(-6, 0));
        }

        private void RefreshHover()
        {
            if (hoverLabel == null) return;
            var h = sel.Hovered;
            bool on = h != null && h != sel.Selected;
            hoverLabel.transform.parent.gameObject.SetActive(on);
            if (on)
            {
                hoverLabel.text = h.GetName(L);
                ((RectTransform)hoverLabel.transform.parent).sizeDelta = new Vector2(Mathf.Min(hoverLabel.preferredWidth + 16f, 420f), 24f);
            }
        }

        private void LateUpdate()
        {
            if (canvas == null) return;
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay && (Screen.width != lastW || Screen.height != lastH)) UpdateViewport(false);
            var cam = explorer.Orbit.Camera;
            foreach (var l in measLabels) Place(l.t.transform.parent as RectTransform ?? l.t.rectTransform, l.s.LabelWorld, l.s.Visible, cam, Vector2.zero);
            foreach (var l in lmLabels) Place(l.t.rectTransform, l.m.transform.position, l.m.IsShown, cam, new Vector2(8, 0));
            if (hoverLabel != null && hoverLabel.transform.parent.gameObject.activeSelf)
            {
#if ENABLE_INPUT_SYSTEM
                var mouse = UnityEngine.InputSystem.Mouse.current;
                if (mouse != null) ((RectTransform)hoverLabel.transform.parent).position = mouse.position.ReadValue() + new Vector2(18, -18);
#endif
            }
        }

        private void Place(RectTransform rt, Vector3 world, bool visible, Camera cam, Vector2 offset)
        {
            if (rt == null) return;
            var sp = cam.WorldToScreenPoint(world);
            bool show = visible && sp.z > 0;
            if (rt.gameObject.activeSelf != show) rt.gameObject.SetActive(show);
            if (!show) return;
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay) rt.position = (Vector2)sp + offset;
            else
            {
                RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)canvas.transform, (Vector2)sp + offset, canvas.worldCamera, out var w);
                rt.position = w;
            }
        }

        /// <summary>Editor screenshots: place overlay labels once without waiting for LateUpdate.</summary>
        public void ForceLayoutForCapture()
        {
            RefreshAll();
            Canvas.ForceUpdateCanvases();
            LateUpdate();
            Canvas.ForceUpdateCanvases();
        }

        // ---------------------------------------------------------------- widgets
        private void Bind(Action a) { refreshers.Add(a); }

        private static void SetActive((Button, Text, Image) b, bool on)
        {
            b.Item3.color = on ? ButtonActive : ButtonBg;
            b.Item2.color = on ? Color.white : TextDark;
        }

        private RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Stretch(rt, aMin, aMax, oMin, oMax);
            return rt;
        }

        private static void Stretch(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
        }

        private RectTransform HRow(Transform parent, float spacing, RectOffset padding)
        {
            var rt = Rect(parent, "Row", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing; h.padding = padding; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            return rt;
        }

        private void Spacer(Transform parent, float size)
        {
            var go = new GameObject("Spacer", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = size; le.preferredHeight = size;
        }

        private Text Label(Transform parent, string text, int size, Color color, FontStyle style, TextAnchor anchor, float width)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font; t.text = text; t.fontSize = size; t.color = color; t.fontStyle = style; t.alignment = anchor;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            if (width > 0)
            {
                var le = go.AddComponent<LayoutElement>();
                le.preferredWidth = width;
            }
            return t;
        }

        private Text Flow(Transform parent, int size, Color color, FontStyle style)
        {
            var t = Label(parent, "", size, color, style, TextAnchor.UpperLeft, 0);
            return t;
        }

        private void FlexibleLabelButton((Button, Text, Image) b)
        {
            var le = b.Item1.GetComponent<LayoutElement>();
            le.preferredWidth = 120; le.minWidth = 60; le.flexibleWidth = 1;
            b.Item2.resizeTextForBestFit = true; b.Item2.resizeTextMinSize = 10; b.Item2.resizeTextMaxSize = 15;
        }

        /// <summary>autoHeight: the button grows with wrapped text, so long anatomical names are never cut off.</summary>
        private (Button, Text, Image) Btn(Transform parent, string text, Action onClick, float width, float height, bool autoHeight = false, int indent = 6)
        {
            var go = new GameObject("Button", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = ButtonBg;
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = new Color(0.92f, 0.95f, 1f); colors.pressedColor = new Color(0.8f, 0.86f, 0.95f);
            b.colors = colors;
            b.onClick.AddListener(() => onClick());
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height; le.minHeight = height;
            if (width > 0) le.preferredWidth = width;
            var t = Label(go.transform, text, 15, TextDark, FontStyle.Normal, TextAnchor.MiddleCenter, 0);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            if (autoHeight)
            {
                var hlg = go.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(indent, 8, 5 - textNudge, 5 + textNudge);
                hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;
                le.preferredHeight = -1;
            }
            else Stretch(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(indent, textNudge), new Vector2(-6, textNudge));
            return (b, t, img);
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
            v.padding = new RectOffset(8, 8, 6, 6); v.spacing = 3;
            v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.childForceExpandWidth = true;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = viewport; sr.content = content;
            return content;
        }

        private InputField MakeInput(RectTransform parent, Vector2 oMin, Vector2 oMax)
        {
            var rt = Rect(parent, "Search", new Vector2(0, 1), new Vector2(1, 1), oMin, oMax);
            rt.gameObject.AddComponent<Image>().color = Color.white;
            var input = rt.gameObject.AddComponent<InputField>();
            var text = Label(rt, "", 15, TextDark, FontStyle.Normal, TextAnchor.MiddleLeft, 0);
            Stretch(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0));
            text.supportRichText = false;
            var ph = Label(rt, "", 15, TextGrey, FontStyle.Italic, TextAnchor.MiddleLeft, 0);
            Stretch(ph.rectTransform, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0));
            input.textComponent = text; input.placeholder = ph;
            return input;
        }
    }
}
