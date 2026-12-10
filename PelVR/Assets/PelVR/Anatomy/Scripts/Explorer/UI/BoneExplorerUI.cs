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
        [SerializeField] private int referenceWidth = 1920;
        [SerializeField] private int referenceHeight = 1080;

        private static readonly Color TopBar = new Color32(0x1E, 0x4D, 0x7B, 255);
        private static readonly Color PanelBg = new Color32(0xF7, 0xF9, 0xFC, 242);
        private static readonly Color TextDark = new Color32(0x1F, 0x29, 0x33, 255);
        private static readonly Color TextGrey = new Color32(0x5F, 0x6B, 0x7A, 255);
        private static readonly Color ButtonBg = new Color32(0xE3, 0xEB, 0xF5, 255);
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
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var cgo = new GameObject("ExplorerCanvas", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>();
            if (renderCamera != null) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = renderCamera; canvas.planeDistance = 0.2f; }
            else canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(referenceWidth, referenceHeight);
            scaler.matchWidthOrHeight = 0.5f;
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
            var bar = Rect(root, "TopBar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -60), Vector2.zero);
            bar.gameObject.AddComponent<Image>().color = TopBar;
            var row = HRow(bar, 10, new RectOffset(16, 16, 10, 10));
            var title = Label(row, "", 22, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft, 470);
            Bind(() => title.text = Ui("app_title"));

            var langLabel = Label(row, "", 15, Color.white, FontStyle.Normal, TextAnchor.MiddleRight, 70);
            Bind(() => langLabel.text = Ui("language"));
            foreach (AnatomyLanguage lang in Enum.GetValues(typeof(AnatomyLanguage)))
            {
                var l = lang;
                var b = Btn(row, ExplorerLanguage.Code(l), () => ExplorerLanguage.Current = l, 52, 38);
                Bind(() => SetActive(b, ExplorerLanguage.Current == l));
            }
            Spacer(row, 24);
            var levelLabel = Label(row, "", 15, Color.white, FontStyle.Normal, TextAnchor.MiddleRight, 130);
            Bind(() => levelLabel.text = Ui("level"));
            foreach (var pair in new[] { (SelectionLevel.WholeBone, "level_whole"), (SelectionLevel.Region, "level_region"), (SelectionLevel.Detail, "level_detail") })
            {
                var lv = pair.Item1; var key = pair.Item2;
                var b = Btn(row, "", () => sel.SetLevel(lv), 120, 38);
                Bind(() => { b.Item2.text = Ui(key); SetActive(b, sel.Level == lv); });
            }
            Spacer(row, 24);
            var reset = Btn(row, "", explorer.ResetAll, 110, 38);
            Bind(() => reset.Item2.text = Ui("reset"));
        }

        private void BuildBottomBar(RectTransform root)
        {
            var bar = Rect(root, "BottomBar", new Vector2(0, 0), new Vector2(1, 0), new Vector2(400, 8), new Vector2(-460, 96));
            var row = HRow(bar, 6, new RectOffset(0, 0, 0, 0));
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
            var views = new[] { (AnatomicalView.Anterior, "view_anterior"), (AnatomicalView.Posterior, "view_posterior"), (AnatomicalView.LeftLateral, "view_left"),
                                (AnatomicalView.RightLateral, "view_right"), (AnatomicalView.Superior, "view_superior"), (AnatomicalView.Inferior, "view_inferior") };
            foreach (var v in views)
            {
                var view = v.Item1; var key = v.Item2;
                var b = Btn(row, "", () => explorer.Orbit.SetView(view), 128, 34);
                Bind(() => b.Item2.text = Ui(key));
            }
            var rv = Btn(row, "", explorer.Orbit.ResetView, 140, 34);
            Bind(() => rv.Item2.text = Ui("view_reset"));
            var hint = Label(bar, "", 13, TextGrey, FontStyle.Normal, TextAnchor.LowerCenter, 0);
            Stretch(hint.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 22));
            hint.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Bind(() => hint.text = Ui("hint"));
        }

        // ---------------------------------------------------------------- structure list
        private void BuildList(RectTransform root)
        {
            var panel = Rect(root, "StructureList", new Vector2(0, 0), new Vector2(0, 1), new Vector2(10, 10), new Vector2(390, -70));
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
            Header("group_bones");
            foreach (var m in OrderedMeshes())
            {
                AddItem(sel.Catalog.GetWhole(m.structureId), 0);
                var subs = sel.Catalog.Entries.FindAll(e => e.PrimaryStructureId == m.structureId && e.Parts.Count == 1 &&
                    e.Kind != ConceptEntryKind.WholeBone && e.Kind != ConceptEntryKind.Landmark);
                subs.Sort((a, b) => b.FaceCount != a.FaceCount ? b.FaceCount.CompareTo(a.FaceCount) : string.CompareOrdinal(a.Key, b.Key));
                foreach (var e in subs) AddItem(e, 1);
            }
            Header("group_bilateral");
            foreach (var e in sel.Catalog.Entries) if (e.Kind == ConceptEntryKind.Bilateral) AddItem(e, 0);
            Header("group_joints");
            foreach (var e in sel.Catalog.Entries) if (e.Kind == ConceptEntryKind.JointGroup) AddItem(e, 0);
            Header("group_landmarks");
            foreach (var e in sel.Catalog.Entries) if (e.Kind == ConceptEntryKind.Landmark) AddItem(e, 0);
        }

        /// <summary>Pelvis bones first, then context vertebrae, then femurs (stable within a group).</summary>
        private List<MeshRegionSet> OrderedMeshes()
        {
            var order = new List<string> { "pelvis", "vertebrae", "femurs" };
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
            var b = Btn(listContent, "", () => sel.Select(e), 0, 28);
            b.Item2.alignment = TextAnchor.MiddleLeft;
            b.Item2.fontSize = 14;
            b.Item2.rectTransform.offsetMin = new Vector2(10 + indent * 18, 0);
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
            RefreshListState();
        }

        private string Suffix(ConceptEntry e)
        {
            switch (e.Kind)
            {
                case ConceptEntryKind.ContactMask: return "  [mask]";
                case ConceptEntryKind.SchematicRegion: return "  [schematic]";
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
            var panel = Rect(root, "RightPanel", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-450, 10), new Vector2(-10, -70));
            panel.gameObject.AddComponent<Image>().color = PanelBg;
            var tabs = Rect(panel, "Tabs", new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, -48), new Vector2(-10, -8));
            var row = HRow(tabs, 6, new RectOffset(0, 0, 0, 0));
            var keys = new[] { "tab_info", "tab_visibility", "tab_measure" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i; var key = keys[i];
                var b = Btn(row, "", () => ShowTab(idx), 136, 38);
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
            infoMeta = Flow(infoPage, 14, TextDark, FontStyle.Normal);
            infoNote = Flow(infoPage, 13, TextGrey, FontStyle.Normal);
            infoDesc = Flow(infoPage, 14, TextDark, FontStyle.Italic);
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
            infoStatus.text = e.Kind == ConceptEntryKind.WholeBone ? "" : Ui("status_unverified");
            var structures = string.Join(", ", sel.StructuresOf(e));
            infoMeta.text = $"{Ui("type")}: {TypeText(e)}\n{Ui("structure")}: {structures}\n{Ui("side")}: {SideText(e.Side)}\n" +
                            $"{Ui("source")}: {(string.IsNullOrEmpty(e.SourcePages) ? "-" : e.SourcePages)}\nID: {e.Key}";
            infoNote.text = string.IsNullOrEmpty(e.Note) ? "" : "Data note (EN): " + e.Note;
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
                var b = Btn(relatedRoot, target.GetName(L), () => sel.Select(target), 0, 26);
                b.Item2.alignment = TextAnchor.MiddleLeft; b.Item2.fontSize = 13;
                if (target == sel.Selected) b.Item3.color = Highlight;
            }
        }

        private string TypeText(ConceptEntry e)
        {
            switch (e.Kind)
            {
                case ConceptEntryKind.WholeBone: return Ui("type_whole");
                case ConceptEntryKind.ContactMask: return Ui("type_contact");
                case ConceptEntryKind.SchematicRegion: return Ui("type_schematic");
                case ConceptEntryKind.Bilateral: return Ui("type_bilateral");
                case ConceptEntryKind.JointGroup: return Ui("type_joint");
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
            var h = Label(visPage, "", 15, ButtonActive, FontStyle.Bold, TextAnchor.LowerLeft, 0);
            h.gameObject.AddComponent<LayoutElement>().preferredHeight = 28;
            Bind(() => h.text = Ui("group_bones"));
            foreach (var m in OrderedMeshes())
            {
                var id = m.structureId;
                var whole = sel.Catalog.GetWhole(id);
                var b = Btn(visPage, "", () => vis.Toggle(id), 0, 30);
                b.Item2.alignment = TextAnchor.MiddleLeft;
                Bind(() => { b.Item2.text = whole.GetName(L) + " — " + Ui(vis.IsVisible(id) ? "visible" : "hidden"); SetActive(b, vis.IsVisible(id)); });
            }
            foreach (var g in new[] { ("vertebrae", "vertebrae"), ("femurs", "femurs") })
            {
                var group = g.Item1; var key = g.Item2;
                var b = Btn(visPage, "", () => vis.SetGroupVisible(group, !vis.IsGroupVisible(group)), 0, 30);
                b.Item2.alignment = TextAnchor.MiddleLeft;
                Bind(() => { b.Item2.text = Ui(key) + " — " + Ui(vis.IsGroupVisible(group) ? "visible" : "hidden"); SetActive(b, vis.IsGroupVisible(group)); });
            }
            Spacer(visPage, 8);
            var all = Btn(visPage, "", vis.ShowAll, 0, 30);
            var hide = Btn(visPage, "", vis.HideNonSelected, 0, 30);
            var iso = Btn(visPage, "", explorer.IsolateSelection, 0, 30);
            var ghost = Btn(visPage, "", () => vis.SetGhost(!vis.GhostMode), 0, 30);
            Bind(() =>
            {
                all.Item2.text = Ui("show_all"); hide.Item2.text = Ui("hide_others"); iso.Item2.text = Ui("isolate");
                ghost.Item2.text = Ui("ghost"); SetActive(ghost, vis.GhostMode);
            });
            Spacer(visPage, 8);
            var lh = Label(visPage, "", 15, ButtonActive, FontStyle.Bold, TextAnchor.LowerLeft, 0);
            lh.gameObject.AddComponent<LayoutElement>().preferredHeight = 28;
            var layers = Flow(visPage, 13, TextDark, FontStyle.Normal);
            Bind(() =>
            {
                lh.text = Ui("layers");
                layers.text = $"Bones — {Ui("layer_available")}\nJoints — {Ui("layer_joints_note")}\n" +
                              $"Ligaments — {Ui("layer_unavailable")}\nMuscles — {Ui("layer_unavailable")}\nOrgans — {Ui("layer_unavailable")}";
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
                var b = Btn(measPage, "", () => ms.SetVisible(state, !state.Visible), 0, 44);
                b.Item2.alignment = TextAnchor.MiddleLeft; b.Item2.fontSize = 13;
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
            if (on) hoverLabel.text = h.GetName(L);
        }

        private void LateUpdate()
        {
            if (canvas == null) return;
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

        private (Button, Text, Image) Btn(Transform parent, string text, Action onClick, float width, float height)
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
            Stretch(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(6, 0), new Vector2(-6, 0));
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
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
