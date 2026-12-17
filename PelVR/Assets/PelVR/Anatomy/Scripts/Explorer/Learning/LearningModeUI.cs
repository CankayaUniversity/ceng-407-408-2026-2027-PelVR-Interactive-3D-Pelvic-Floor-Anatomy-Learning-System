using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Desktop Learning Mode panel (uGUI, built at runtime). Uses only ExplorerModeController's public API.
    /// Same panel geometry as BoneExplorerUI (left 10..370 px, right 430 px, top bar 56 px) so the model framing does not jump
    /// between modes. In Atlas Mode only the mode switch stays visible and the Version 3 BoneExplorerUI is shown.
    /// </summary>
    [DisallowMultipleComponent]
    public class LearningModeUI : MonoBehaviour
    {
        [SerializeField] private ExplorerModeController controller;
        [SerializeField] private BoneExplorerUI atlasUi;
        [SerializeField] private int uiReferenceWidth = 1600;
        [SerializeField] private int uiReferenceHeight = 900;
        [SerializeField] private string[] preferredOsFonts = { "Segoe UI", "Arial" };

        private static readonly Color TopBarColor = new Color32(0x1E, 0x4D, 0x7B, 255);
        private static readonly Color PanelBg = new Color32(0xF7, 0xF9, 0xFC, 250);
        private static readonly Color TextDark = new Color32(0x14, 0x1E, 0x2B, 255);
        private static readonly Color TextGrey = new Color32(0x45, 0x50, 0x5E, 255);
        private static readonly Color ButtonBg = new Color32(0xE6, 0xEC, 0xF4, 255);
        private static readonly Color ButtonActive = new Color32(0x2E, 0x6D, 0xB4, 255);
        private static readonly Color Warning = new Color32(0xB8, 0x5C, 0x00, 255);

        private Font font;
        private Canvas canvas;
        private RectTransform topBar, leftPanel, rightPanel, bottomStrip, learningRoot;
        private InputField search;
        private RectTransform listContent, infoContent, relatedRoot;
        private Text title, infoTitle, infoLatin, infoWhole, infoStatus, infoDesc, infoNote, infoCourse, infoSources, infoTech, listHeader;
        private readonly List<(string id, (Button, Text, Image) btn)> catButtons = new List<(string, (Button, Text, Image))>();
        private readonly List<(AnatomyLanguage lang, (Button, Text, Image) btn)> langButtons = new List<(AnatomyLanguage, (Button, Text, Image))>();
        private (Button, Text, Image) learnBtn, atlasBtn, resetBtn, techBtn;
        private readonly List<(SelectionLevel level, (Button, Text, Image) btn)> levelButtons = new List<(SelectionLevel, (Button, Text, Image))>();
        private bool showTechnical;
        private readonly List<(EducationConcept c, (Button, Text, Image) btn)> listItems = new List<(EducationConcept, (Button, Text, Image))>();
        private int lastW, lastH;

        public Canvas Canvas => canvas;
        private AnatomyLanguage L => ExplorerLanguage.Current;
        private AnatomyEducationCatalog Edu => controller.Education;
        private string Ui(string key) => Edu != null ? Edu.Ui(key, L) : key;

        private void Start()
        {
            if (canvas == null) Build(null);
        }

        private void OnDestroy() => Teardown();

        public void Teardown()
        {
            if (controller != null)
            {
                controller.ModeChanged -= OnMode; controller.CategoryChanged -= OnCategory;
                controller.LanguageChanged -= OnLanguage; controller.SelectionChanged -= OnSelection;
                if (controller.Explorer != null && controller.Explorer.Selection != null) controller.Explorer.Selection.LevelChanged -= OnLevel;
            }
            if (canvas != null)
            {
                if (Application.isPlaying) Destroy(canvas.gameObject); else DestroyImmediate(canvas.gameObject);
                canvas = null;
            }
        }

        public void Build(Camera renderCamera)
        {
            if (atlasUi != null && atlasUi.Canvas == null) atlasUi.Build(renderCamera);
            controller.Initialize();
            font = LoadFont();
            var cgo = new GameObject("LearningCanvas", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>();
            if (renderCamera != null) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = renderCamera; canvas.planeDistance = 0.19f; }
            else canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(uiReferenceWidth, uiReferenceHeight);
            scaler.matchWidthOrHeight = 0.5f;
            canvas.pixelPerfect = canvas.renderMode == RenderMode.ScreenSpaceOverlay;
            cgo.AddComponent<GraphicRaycaster>();
            var root = (RectTransform)cgo.transform;

            BuildModeSwitch(root);
            learningRoot = Rect(root, "Learning", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            BuildTopBar(learningRoot);
            BuildLeft(learningRoot);
            BuildRight(learningRoot);
            bottomStrip = Rect(learningRoot, "BottomStrip", new Vector2(0, 0), new Vector2(1, 0), new Vector2(380, 8), new Vector2(-440, 40));
            var hint = Label(bottomStrip, "", 13, TextGrey, FontStyle.Normal, TextAnchor.LowerCenter, 0);
            Stretch(hint.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            hintText = hint;

            controller.ModeChanged += OnMode;
            controller.CategoryChanged += OnCategory;
            controller.LanguageChanged += OnLanguage;
            controller.SelectionChanged += OnSelection;
            controller.Explorer.Selection.LevelChanged += OnLevel;
            ApplyMode();
        }

        private Text hintText;
        private RectTransform modeSwitch;

        private Font LoadFont()
        {
            if (Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor ||
                Application.platform == RuntimePlatform.OSXEditor || Application.platform == RuntimePlatform.OSXPlayer)
            {
                var installed = Font.GetOSInstalledFontNames();
                foreach (var name in preferredOsFonts)
                    if (Array.IndexOf(installed, name) >= 0) return Font.CreateDynamicFontFromOSFont(name, 16);
            }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // ---------------------------------------------------------------- layout
        private void BuildModeSwitch(RectTransform root)
        {
            var box = Rect(root, "ModeSwitch", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-236, -50), new Vector2(-12, -6));
            modeSwitch = box;
            var row = HRow(box, 4, new RectOffset(0, 0, 0, 0));
            learnBtn = Btn(row, "", () => controller.SetMode(ExplorerMode.Learning), 108, 36);
            atlasBtn = Btn(row, "", () => controller.SetMode(ExplorerMode.Atlas), 108, 36);
        }

        private void BuildTopBar(RectTransform root)
        {
            topBar = Rect(root, "TopBar", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -56), Vector2.zero);
            topBar.gameObject.AddComponent<Image>().color = TopBarColor;
            topBar.SetAsFirstSibling();
            var row = HRow(topBar, 8, new RectOffset(14, 250, 9, 9));
            title = Label(row, "", 21, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft, 0);
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            foreach (AnatomyLanguage l in Enum.GetValues(typeof(AnatomyLanguage)))
            {
                var lang = l;
                langButtons.Add((lang, Btn(row, ExplorerLanguage.Code(lang), () => controller.SetLanguage(lang), 46, 36)));
            }
            foreach (var lv in new[] { SelectionLevel.WholeBone, SelectionLevel.Region, SelectionLevel.Detail })
            {
                var level = lv;
                levelButtons.Add((level, Btn(row, "", () => controller.SetSelectionLevel(level), 128, 36)));
            }
            Spacer(row, 10);
            resetBtn = Btn(row, "", () => controller.ResetView(), 130, 36);
        }

        private void BuildLeft(RectTransform root)
        {
            leftPanel = Rect(root, "LearningList", new Vector2(0, 0), new Vector2(0, 1), new Vector2(10, 10), new Vector2(370, -64));
            leftPanel.gameObject.AddComponent<Image>().color = PanelBg;
            var cats = Rect(leftPanel, "Categories", new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, -226), new Vector2(-10, -8));
            var v = cats.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 3; v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.childForceExpandWidth = true;
            foreach (var c in Edu.categories)
            {
                var id = c.id;
                var b = Btn(cats, "", () => controller.SetCategory(id), 0, 33, false, 10);
                b.Item2.alignment = TextAnchor.MiddleLeft;
                b.Item1.interactable = c.active;
                catButtons.Add((id, b));
            }
            search = MakeInput(leftPanel, new Vector2(10, -270), new Vector2(-10, -232));
            search.onValueChanged.AddListener(_ => RefreshList());
            listHeader = Label(leftPanel, "", 13, TextGrey, FontStyle.Italic, TextAnchor.MiddleLeft, 0);
            Stretch(listHeader.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(14, -298), new Vector2(-10, -274));
            var area = Rect(leftPanel, "ListArea", Vector2.zero, Vector2.one, new Vector2(0, 6), new Vector2(0, -300));
            listContent = MakeScroll(area);
        }

        private void BuildRight(RectTransform root)
        {
            rightPanel = Rect(root, "InfoPanel", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-430, 10), new Vector2(-10, -64));
            rightPanel.gameObject.AddComponent<Image>().color = PanelBg;
            var area = Rect(rightPanel, "InfoArea", Vector2.zero, Vector2.one, new Vector2(0, 50), new Vector2(0, -4));
            infoContent = MakeScroll(area);
            infoContent.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(16, 16, 12, 12);
            infoContent.GetComponent<VerticalLayoutGroup>().spacing = 6;
            infoTitle = Label(infoContent, "", 24, TextDark, FontStyle.Bold, TextAnchor.UpperLeft, 0);
            infoLatin = Label(infoContent, "", 16, TextGrey, FontStyle.Italic, TextAnchor.UpperLeft, 0);
            infoWhole = Label(infoContent, "", 14, ButtonActive, FontStyle.Bold, TextAnchor.UpperLeft, 0);
            infoStatus = Label(infoContent, "", 13, Warning, FontStyle.Bold, TextAnchor.UpperLeft, 0);
            infoDesc = Label(infoContent, "", 16, TextDark, FontStyle.Normal, TextAnchor.UpperLeft, 0);
            infoNote = Label(infoContent, "", 13, TextGrey, FontStyle.Italic, TextAnchor.UpperLeft, 0);
            infoCourse = Label(infoContent, "", 13, TextDark, FontStyle.Normal, TextAnchor.UpperLeft, 0);
            infoSources = Label(infoContent, "", 13, TextDark, FontStyle.Normal, TextAnchor.UpperLeft, 0);
            var rel = new GameObject("Related", typeof(RectTransform));
            rel.transform.SetParent(infoContent, false);
            var rv = rel.AddComponent<VerticalLayoutGroup>();
            rv.spacing = 3; rv.childControlHeight = true; rv.childControlWidth = true; rv.childForceExpandHeight = false; rv.childForceExpandWidth = true;
            relatedRoot = (RectTransform)rel.transform;
            infoTech = Label(infoContent, "", 12, TextGrey, FontStyle.Normal, TextAnchor.UpperLeft, 0);
            var bottom = Rect(rightPanel, "InfoButtons", new Vector2(0, 0), new Vector2(1, 0), new Vector2(10, 8), new Vector2(-10, 44));
            var row = HRow(bottom, 6, new RectOffset(0, 0, 0, 0));
            techBtn = Btn(row, "", () => { showTechnical = !showTechnical; RefreshInfo(); }, 200, 34);
        }

        // ---------------------------------------------------------------- events
        private void OnMode(ExplorerMode _) => ApplyMode();
        private void OnCategory(string _) { if (search != null) search.SetTextWithoutNotify(""); RefreshAll(); }
        private void OnLanguage(AnatomyLanguage _) => RefreshAll();
        private void OnSelection(ConceptEntry e, EducationConcept c) => RefreshInfo();
        private void OnLevel(SelectionLevel _) => RefreshAll();

        private void ApplyMode()
        {
            bool learning = controller.Mode == ExplorerMode.Learning;
            learningRoot.gameObject.SetActive(learning);
            // Learning: right end of the learning top bar (kept free by its padding). Atlas: bottom-right corner of the Version 3
            // info panel, so no Version 3 top-bar control is covered.
            if (learning) { modeSwitch.anchorMin = modeSwitch.anchorMax = new Vector2(1, 1); modeSwitch.offsetMin = new Vector2(-236, -50); modeSwitch.offsetMax = new Vector2(-12, -6); }
            else { modeSwitch.anchorMin = modeSwitch.anchorMax = new Vector2(1, 0); modeSwitch.offsetMin = new Vector2(-250, 18); modeSwitch.offsetMax = new Vector2(-26, 56); }
            if (atlasUi != null && atlasUi.Canvas != null) atlasUi.Canvas.enabled = !learning;
            RefreshAll();
            UpdateViewport(true);
        }

        public void RefreshAll()
        {
            if (canvas == null) return;
            bool learning = controller.Mode == ExplorerMode.Learning;
            learnBtn.Item2.text = Ui("learning_mode"); atlasBtn.Item2.text = Ui("atlas_mode");
            SetActive(learnBtn, learning); SetActive(atlasBtn, !learning);
            title.text = "PelVR — " + Ui("learning_mode");
            resetBtn.Item2.text = Ui("reset_view");
            foreach (var (lang, btn) in langButtons) SetActive(btn, lang == L);
            foreach (var (id, btn) in catButtons)
            {
                var c = Edu.GetCategory(id);
                btn.Item2.text = c.name.Get(L) + (c.active ? "" : "  — " + Ui("coming_later"));
                SetActive(btn, id == controller.Category);
                if (!c.active) { btn.Item3.color = new Color32(0xEE, 0xEF, 0xF2, 255); btn.Item2.color = TextGrey; }
            }
            var lvl = controller.Explorer.Selection.Level;
            foreach (var (level, btn) in levelButtons)
            {
                btn.Item2.text = Ui(level == SelectionLevel.WholeBone ? "level_whole" : level == SelectionLevel.Region ? "level_region" : "level_detail");
                SetActive(btn, level == lvl);
            }
            ((Text)search.placeholder).text = Ui("search");
            hintText.text = Ui("pending_review");
            RefreshList();
            RefreshInfo();
        }

        private void RefreshList()
        {
            for (int i = listContent.childCount - 1; i >= 0; i--) Kill(listContent.GetChild(i).gameObject);
            listItems.Clear();
            var q = search != null ? search.text : "";
            List<EducationConcept> items;
            if (!string.IsNullOrWhiteSpace(q)) { items = controller.Search(q); listHeader.text = Ui("search") + ": " + items.Count; }
            else
            {
                items = Edu.InCategory(controller.Category ?? ExplorerModeController.DefaultCategory);
                listHeader.text = "";
            }
            items.Sort((a, b) =>
            {
                int ma = a.IsAvailable ? 0 : 1, mb = b.IsAvailable ? 0 : 1;
                if (ma != mb) return ma.CompareTo(mb);
                int ra = a.role == "group" ? 0 : a.role == "structure" ? 1 : 2, rb = b.role == "group" ? 0 : b.role == "structure" ? 1 : 2;
                if (ra != rb) return ra.CompareTo(rb);
                return string.Compare(a.name.Get(L), b.name.Get(L), StringComparison.CurrentCultureIgnoreCase);
            });
            foreach (var c in items)
            {
                var concept = c;
                var label = c.name.Get(L) + (c.IsAvailable ? "" : "  — " + Ui("not_in_model"));
                var b = Btn(listContent, label, () => OnListClick(concept), 0, 30, true, c.role == "region" ? 22 : 8);
                b.Item2.alignment = TextAnchor.MiddleLeft;
                if (!c.IsAvailable) { b.Item2.fontStyle = FontStyle.Italic; b.Item2.color = TextGrey; }
                listItems.Add((c, b));
            }
            RefreshListState();
        }

        private void RefreshListState()
        {
            var sel = controller.SelectedConcept;
            foreach (var (c, b) in listItems)
            {
                bool on = sel != null && sel == c;
                b.Item3.color = on ? ButtonActive : ButtonBg;
                b.Item2.color = on ? Color.white : (c.IsAvailable ? TextDark : TextGrey);
            }
        }

        private void OnListClick(EducationConcept c) => controller.SelectConcept(c.conceptId);

        private void RefreshInfo()
        {
            if (infoTitle == null) return;
            for (int i = relatedRoot.childCount - 1; i >= 0; i--) Kill(relatedRoot.GetChild(i).gameObject);
            var entry = controller.Explorer.Selection.Selected;
            var c = entry != null ? controller.SelectedConcept : controller.InfoOnlyConcept;
            techBtn.Item2.text = Ui("show_technical") + (showTechnical ? " ✓" : "");
            if (entry == null && c == null)
            {
                infoTitle.text = controller.Explorer.Selection.Database.Ui("nothing_selected", L);
                infoLatin.text = infoWhole.text = infoStatus.text = infoDesc.text = infoNote.text = infoCourse.text = infoSources.text = infoTech.text = "";
                RefreshListState();
                return;
            }
            infoTitle.text = entry != null ? entry.GetName(L) : c.name.Get(L);
            var latin = c != null ? c.name.la : entry.Name != null ? entry.Name.la : "";
            infoLatin.text = L != AnatomyLanguage.Latin && !string.IsNullOrEmpty(latin) ? latin : "";
            bool whole = entry != null && entry.Kind == ConceptEntryKind.WholeBone;
            infoWhole.text = whole ? WholeLabel() : "";
            infoStatus.text = Ui("pending_review");
            if (c != null && !c.IsAvailable) infoStatus.text += "\n" + Ui("not_in_model");
            infoDesc.text = c != null && c.hasInfoText ? c.infoText.Get(L) : Ui("no_description");
            if (c != null && c.role == "measurement")
            {
                var m = controller.DescribeMeasurement(c.conceptId);
                if (!string.IsNullOrEmpty(m)) infoDesc.text = m + "\n\n" + infoDesc.text;
            }
            var notes = new List<string>();
            if (c != null && c.licenseStatus == "license_pending") notes.Add(controller.Explorer.Selection.Database.Ui("license_pending", L));
            if (c != null && showTechnical && !string.IsNullOrEmpty(c.infoNote)) notes.Add(c.infoNote);
            infoNote.text = string.Join("\n", notes);
            infoCourse.text = c != null && !string.IsNullOrEmpty(c.coursePages) ? Ui("course_pages") + ": " + c.coursePages : "";
            infoSources.text = "";
            if (c != null && c.hasInfoText && c.sources.Length > 0)
            {
                var lines = new List<string>();
                foreach (var s in c.sources)
                {
                    var src = Edu.GetSource(s);
                    var page = s.Contains(":") ? " (" + s.Substring(s.IndexOf(':') + 1) + ")" : "";
                    lines.Add("• " + (src != null ? src.title : s) + page);
                }
                infoSources.text = Ui("sources") + ":\n" + string.Join("\n", lines);
            }
            if (c != null) AddRelated(c);
            infoTech.text = showTechnical
                ? "concept_id: " + (c != null ? c.conceptId : entry.ConceptId) + (entry != null ? "\nselection: " + entry.Key + "\nmesh: " + string.Join(", ", controller.Explorer.Selection.StructuresOf(entry)) : "") +
                  (c != null ? "\nmodel: " + c.modelStatus + " | licence: " + c.licenseStatus + " | " + c.reviewStatus : "")
                : "";
            RefreshListState();
            LayoutRebuilder.ForceRebuildLayoutImmediate(infoContent);
        }

        private string WholeLabel()
        {
            switch (L)
            {
                case AnatomyLanguage.Turkish: return "Yapının tamamı";
                case AnatomyLanguage.Portuguese: return "Estrutura completa";
                case AnatomyLanguage.Latin: return "Structura tota";
                default: return "Whole structure";
            }
        }

        private void AddRelated(EducationConcept c)
        {
            var groups = new[] { ("parent", c.parent), ("children", c.children), ("model_contacts", c.modelContacts) };
            foreach (var (key, ids) in groups)
            {
                var list = new List<EducationConcept>();
                foreach (var id in ids) { var r = Edu.Get(id); if (r != null && AnatomyEducationCatalog.IsLearningItem(r)) list.Add(r); }
                if (list.Count == 0) continue;
                var h = Label(relatedRoot, Ui(key), 14, ButtonActive, FontStyle.Bold, TextAnchor.LowerLeft, 0);
                h.gameObject.AddComponent<LayoutElement>().minHeight = 24;
                foreach (var r in list)
                {
                    var rc = r;
                    var b = Btn(relatedRoot, r.name.Get(L) + (r.IsAvailable ? "" : "  — " + Ui("not_in_model")), () => OnListClick(rc), 0, 28, true, 8);
                    b.Item2.alignment = TextAnchor.MiddleLeft; b.Item2.fontSize = 14;
                }
                if (key == "model_contacts")
                {
                    Label(relatedRoot, Ui("model_contacts_note"), 12, TextGrey, FontStyle.Italic, TextAnchor.UpperLeft, 0);
                }
            }
        }

        // ---------------------------------------------------------------- viewport
        private void LateUpdate()
        {
            if (canvas != null && (Screen.width != lastW || Screen.height != lastH)) UpdateViewport(false);
        }

        public void UpdateViewport(bool refit)
        {
            lastW = Screen.width; lastH = Screen.height;
            if (controller.Mode != ExplorerMode.Learning)
            {
                if (atlasUi != null && atlasUi.Canvas != null) atlasUi.UpdateViewport(refit);
                return;
            }
            var cam = controller.Explorer.Orbit.Camera;
            if (cam == null) return;
            Canvas.ForceUpdateCanvases();
            float w = cam.pixelWidth, h = cam.pixelHeight;
            float x0 = ScreenRect(leftPanel).xMax / w, x1 = ScreenRect(rightPanel).xMin / w;
            float y1 = ScreenRect(topBar).yMin / h, y0 = ScreenRect(bottomStrip).yMax / h;
            controller.Explorer.Orbit.SetFreeViewport(UnityEngine.Rect.MinMaxRect(x0, y0, x1, y1), refit);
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

        public void ForceLayoutForCapture()
        {
            RefreshAll();
            Canvas.ForceUpdateCanvases();
            UpdateViewport(false);
            Canvas.ForceUpdateCanvases();
        }

        // ---------------------------------------------------------------- widgets
        private static void Kill(GameObject go) { if (Application.isPlaying) Destroy(go); else DestroyImmediate(go); }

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
            if (width > 0) go.AddComponent<LayoutElement>().preferredWidth = width;
            return t;
        }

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
            if (autoHeight)
            {
                var hlg = go.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(indent, 8, 5, 5);
                hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;
                le.preferredHeight = -1;
            }
            else Stretch(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(indent, 0), new Vector2(-6, 0));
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

#if UNITY_EDITOR
        public void EditorSetup(ExplorerModeController c, BoneExplorerUI atlas)
        {
            controller = c; atlasUi = atlas;
        }
#endif
    }
}
