using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// V3.4 player self-test ("-pelvrV34SelfTest") and review screenshots ("-pelvrV34Shots"); output folder "-pelvrSelfTestOut dir".
    /// Clicks real uGUI buttons where the check is about the UI; uses the controller API for setup.
    /// </summary>
    public class ExplorerV34SelfTest : MonoBehaviour
    {
        private string outDir;
        private readonly StringBuilder log = new StringBuilder();
        private int fails;
        private ExplorerV34Controller c;
        private ExplorerV34UI ui;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var a = Environment.GetCommandLineArgs();
            if (Array.IndexOf(a, "-pelvrV34SelfTest") < 0 && Array.IndexOf(a, "-pelvrV34Shots") < 0 && Array.IndexOf(a, "-pelvrV34UiShots") < 0) return;
            if (FindAnyObjectByType<ExplorerV34Controller>() == null) return;
            new GameObject("ExplorerV34SelfTest").AddComponent<ExplorerV34SelfTest>();
        }

        private void Start()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-pelvrSelfTestOut");
            outDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.Combine(Application.persistentDataPath, "PelVR_V34");
            Directory.CreateDirectory(outDir);
            c = FindAnyObjectByType<ExplorerV34Controller>();
            ui = FindAnyObjectByType<ExplorerV34UI>();
            StartCoroutine(Array.IndexOf(args, "-pelvrV34UiShots") >= 0 ? UiShots() : Array.IndexOf(args, "-pelvrV34Shots") >= 0 ? Shots() : Run());
        }

        private void Check(bool ok, string msg) { log.AppendLine((ok ? "OK    " : "FAIL  ") + msg); if (!ok) fails++; }
        private IEnumerator Frames(int n) { for (int k = 0; k < n; k++) yield return null; }

        private Button Find(string startsWith)
        {
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var t = b.GetComponentInChildren<Text>();
                if (t != null && t.text.StartsWith(startsWith, StringComparison.Ordinal) && b.gameObject.activeInHierarchy && b.interactable) return b;
            }
            return null;
        }

        private IEnumerator Click(string label)
        {
            var b = Find(label);
            Check(b != null, "button '" + label + "' present");
            if (b != null) b.onClick.Invoke();
            yield return Frames(3);
        }

        private IEnumerator Shot(string name)
        {
            yield return Frames(3);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name));
            yield return Frames(3);
        }

        private int Rendered(string layer = null)
        {
            int n = 0;
            foreach (var b in c.Selection.Bindings)
                if (b.Renderer.enabled && (layer == null || c.Selection.Database.GetMesh(b.StructureId)?.layer == layer)) n++;
            return n;
        }

        private string VisSignature()
        {
            var sb = new StringBuilder();
            foreach (var b in c.Selection.Bindings) sb.Append(b.Renderer.enabled ? '1' : '0').Append(b.Collider.enabled ? '1' : '0');
            return sb.ToString();
        }

        private void CheckLayout(string where)
        {
            int outside = 0;
            var corners = new Vector3[4];
            foreach (var t in ui.Canvas.GetComponentsInChildren<Text>(false))
            {
                if (!t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text) || t.GetComponentInParent<ScrollRect>() != null) continue;
                if (t.transform.parent != null && t.transform.parent.name == "LabelBox") continue;
                t.rectTransform.GetWorldCorners(corners);
                if (corners[0].x < -1 || corners[0].y < -1 || corners[2].x > Screen.width + 1 || corners[2].y > Screen.height + 1) outside++;
            }
            Check(outside == 0, $"{where}: no fixed text outside the screen ({Screen.width}x{Screen.height})");
        }

        private void CheckLabels(string where)
        {
            var rects = new List<Rect>(); var corners = new Vector3[4];
            foreach (var box in ui.LabelBoxes) { box.GetWorldCorners(corners); rects.Add(Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y)); }
            int overlaps = 0;
            for (int i = 0; i < rects.Count; i++) for (int j = i + 1; j < rects.Count; j++) if (rects[i].Overlaps(rects[j])) overlaps++;
            ui.LeftPanel.GetWorldCorners(corners); float leftEdge = corners[2].x;
            ui.RightPanel.GetWorldCorners(corners); float rightEdge = corners[0].x;
            int intoPanels = 0; foreach (var r in rects) if (r.xMin < leftEdge - 1 || r.xMax > rightEdge + 1) intoPanels++;
            Check(overlaps == 0 && intoPanels == 0, $"{where}: {rects.Count} labels, no overlap, none under the side panels");
        }

        private IEnumerator Run()
        {
            yield return Frames(15);
            log.AppendLine($"PelVR V3.4 player self-test  {DateTime.Now}  {Screen.width}x{Screen.height}  {SystemInfo.graphicsDeviceName}");
            var db = c.Selection.Database;
            Check(c.Mode == ExplorerMode.Learning && c.Multi.Items.Count == 0, "starts in Learning mode, nothing selected");
            Check(Rendered("Bones") > 0 && Rendered("Muscles") > 0 && Rendered("Ligaments") == 0 && Rendered("Joints") == 0 && Rendered("ConnectiveTissue") == 0, "default: bones + muscles shown, other layers hidden");
            bool anyMarker = false; foreach (var m in FindObjectsByType<LandmarkMarker>(FindObjectsSortMode.None)) anyMarker |= m.IsShown;
            Check(!anyMarker, "default: no landmark markers");
            CheckLayout("start");
            yield return Click("Whole model");
            Check(Rendered() == c.Selection.Bindings.Count, $"Whole model button: {Rendered()} meshes");
            var sig = VisSignature();
            yield return Click("Muscles");
            Check(VisSignature() == sig, "category 'Muscles' only filters the list (visibility unchanged)");
            yield return Click("Show all");   // category chip 'all' (first match: chip or toolbar) — both keep the list usable
            c.SetCategory(null); yield return Frames(2);
            yield return Click("Hip bone");
            Check(c.Multi.Primary != null && c.Multi.Primary.ConceptId == "hip_bone", "tree click selects the hip bone");
            bool tech = false; foreach (var t in ui.CardRoot.GetComponentsInChildren<Text>()) tech |= t.text.Contains("concept_id") || t.text.Contains("selection:") || t.text.Contains("OsCoxa_");
            Check(!tech, "Learning card shows no technical ids");
            yield return Click("Hide");
            Check(c.View.Hidden.Count > 0 && Rendered("Bones") < 7, "toolbar Hide hides the selection");
            yield return Click("Undo");
            Check(c.View.Hidden.Count == 0, "toolbar Undo restores");
            yield return Click("Redo");
            Check(c.View.Hidden.Count > 0, "toolbar Redo re-applies");
            c.View.ShowAllHidden(); yield return Frames(2);
            yield return Click("Multi-select");
            Check(c.Multi.MultiMode, "multi-select button turns multi-select on");
            yield return Click("Sacrum"); yield return Click("Coccyx");
            Check(c.Multi.Items.Count >= 2, $"multi-select: {c.Multi.Items.Count} items");
            yield return Click("Multi-select");
            c.SetLabelMode(LabelMode.Basic); yield return Frames(4);
            CheckLabels("basic labels");
            c.SetLabelMode(LabelMode.Selected); c.ClearSelection();
            yield return Click("Pelvimetry");
            Check(c.Pelvimetry.Active, "pelvimetry opens from its category");
            yield return Click("Interspinous");
            Check(c.Pelvimetry.VisiblePointCount == 2, "single measurement shows only its two points");
            yield return Click("✕ Exit pelvimetry");
            Check(!c.Pelvimetry.Active, "exit pelvimetry");
            yield return Click("Atlas");
            Check(c.Mode == ExplorerMode.Atlas, "Atlas mode");
            yield return Click("Learning");
            Check(c.Mode == ExplorerMode.Learning, "Learning mode");
            ui.LeftCollapseButton.onClick.Invoke(); yield return Frames(3);
            Check(!ui.LeftPanel.gameObject.activeSelf && ui.LeftReopenButton.gameObject.activeInHierarchy, "left panel collapses; a reopen button is shown");
            ui.LeftReopenButton.onClick.Invoke(); yield return Frames(3);
            Check(ui.LeftPanel.gameObject.activeSelf, "left panel opens again");
            CheckLayout("after interaction");

            // ---- desktop performance (not a Quest measurement)
            yield return Measure("Default (bones+muscles)", () => c.ApplyDefaultView());
            yield return Measure("Whole model", () => c.ShowWholeModel());
            yield return Measure("Whole model + others transparent", () => { c.SelectConcept("levator_ani"); c.GhostOthers(); });
            yield return Measure("Bones 40 % locked + muscles", () => { c.RestorePreviousVisibility(); c.ClearSelection(); c.ApplyPreset("bones_muscles"); c.SetLayerOpacity("Bones", 0.4f); c.SetLayerSelectable("Bones", false); });
            yield return Measure("Pelvimetry (interspinous)", () => { c.ApplyPreset("pelvimetry"); c.ShowMeasurement("interspinous_diameter"); });
            c.ApplyDefaultView();
            log.AppendLine($"RESULT fails={fails}");
            File.WriteAllText(Path.Combine(outDir, $"v34_selftest_{Screen.width}x{Screen.height}.txt"), log.ToString(), new UTF8Encoding(false));
            Application.Quit(fails == 0 ? 0 : 2);
        }

        private IEnumerator Measure(string label, Action setup)
        {
            setup();
            yield return Frames(20);
            using (var dc = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"))
            using (var tri = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"))
            {
                var dts = new List<float>(); float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 2f) { yield return null; dts.Add(Time.unscaledDeltaTime * 1000f); }
                dts.Sort(); float avg = 0; foreach (var d in dts) avg += d; avg /= Mathf.Max(1, dts.Count);
                float p95 = dts.Count > 0 ? dts[(int)(dts.Count * 0.95f)] : 0;
                int vis = 0, cols = 0, transp = 0; long tris = 0;
                foreach (var b in c.Selection.Bindings) { if (b.Renderer.enabled) { vis++; tris += b.TriangleCount; if (b.AlphaOverride >= 0) transp++; } if (b.Collider.enabled) cols++; }
                var input = FindAnyObjectByType<ExplorerV34Input>(); var cam = c.Explorer.Orbit.Camera;
                var sw = System.Diagnostics.Stopwatch.StartNew(); int hits = 0;
                for (int i = 0; i < 300; i++)
                {
                    var p = new Vector2(Screen.width * (0.35f + 0.3f * ((i * 37) % 100) / 100f), Screen.height * (0.25f + 0.5f * ((i * 61) % 100) / 100f));
                    if (input.EntryAt(cam.ScreenPointToRay(p)) != null) hits++;
                }
                sw.Stop();
                log.AppendLine($"PERF  {label} @ {Screen.width}x{Screen.height}: frame avg {avg:F2} ms, p95 {p95:F2} ms; draw calls {dc.LastValue}, rendered triangles {tri.LastValue}; " +
                               $"visible meshes {vis} ({transp} transparent, {tris} tris), active colliders {cols}; pick+resolve (hover cost) {sw.Elapsed.TotalMilliseconds * 1000 / 300:F1} µs/ray ({hits}/300 hits)");
            }
        }

        // ================================================================= toolbar / tooltip check (4 languages)
        private IEnumerator UiShots()
        {
            yield return Frames(15);
            log.AppendLine($"PelVR V3.4 UI check  {DateTime.Now}  {Screen.width}x{Screen.height}");
            c.ApplyPreset("bones_muscles"); c.SelectConcept("levator_ani");     // toolbar fully enabled
            var langs = new[] { AnatomyLanguage.English, AnatomyLanguage.Turkish, AnatomyLanguage.Portuguese, AnatomyLanguage.Latin };
            var corners = new Vector3[4];
            foreach (var lang in langs)
            {
                c.SetLanguage(lang); c.SelectConcept("levator_ani"); yield return Frames(4);
                // every toolbar caption fits its button (no clipped lines) at >= 11 px
                int bad = 0, minSize = 99; var badNames = new List<string>();
                foreach (var b in FindObjectsByType<Button>(FindObjectsSortMode.None))
                {
                    if (b.transform.parent == null || b.transform.parent.parent == null || b.transform.parent.parent.parent == null || b.transform.parent.parent.parent.name != "BottomBar") continue;
                    var t = b.GetComponentInChildren<Text>();
                    var gen = t.cachedTextGenerator;
                    int shown = gen.characterCountVisible, total = t.text.Replace(" ", "").Length;
                    minSize = Mathf.Min(minSize, gen.fontSizeUsedForBestFit > 0 ? gen.fontSizeUsedForBestFit : t.fontSize);
                    if (shown < t.text.Length) { bad++; badNames.Add(t.text); }
                }
                Check(bad == 0, $"{lang}: all toolbar captions fit" + (bad > 0 ? " — clipped: " + string.Join(", ", badNames) : ""));
                Check(minSize >= 11, $"{lang}: smallest toolbar text {minSize}px");
                // hover two buttons in a row: one tooltip, readable box, inside the screen
                Button ghost = null, reset = null;
                foreach (var b in FindObjectsByType<Button>(FindObjectsSortMode.None))
                {
                    var t = b.GetComponentInChildren<Text>(); if (t == null) continue;
                    if (b.transform.parent?.parent?.parent?.name != "BottomBar") continue;
                    if (ghost == null && b.transform.GetSiblingIndex() == 4 && b.transform.parent.GetSiblingIndex() == 0) ghost = b;
                    if (b.transform.parent.GetSiblingIndex() == 1 && b.transform.GetSiblingIndex() == b.transform.parent.childCount - 1) reset = b;
                }
                foreach (var target in new[] { ghost, reset })
                {
                    if (target == null) { Check(false, "toolbar button found"); continue; }
                    var rt = (RectTransform)target.transform; rt.GetWorldCorners(corners);
                    var pos = (Vector2)((corners[0] + corners[2]) * 0.5f);
                    var ped = new PointerEventData(EventSystem.current) { position = pos };
                    ExecuteEvents.Execute(target.gameObject, ped, ExecuteEvents.pointerEnterHandler);
                    yield return Frames(2);
                }
                int boxes = 0; RectTransform box = null;
                foreach (var t in ui.Canvas.GetComponentsInChildren<RectTransform>(false)) if (t.name == "Tooltip") { boxes++; box = t; }
                bool inside = false;
                if (box != null) { box.GetWorldCorners(corners); inside = corners[0].x >= 0 && corners[0].y >= 0 && corners[2].x <= Screen.width && corners[2].y <= Screen.height; }
                var tt = box != null ? box.GetComponentInChildren<Text>() : null;
                Check(boxes == 1 && inside && box.GetComponent<Image>() != null && tt != null && tt.GetComponent<Outline>() == null,
                    $"{lang}: exactly one tooltip ('{tt?.text}'), solid background, inside the screen");
                yield return Shot($"ui_{lang}_{Screen.width}x{Screen.height}.png");
                ExecuteEvents.Execute(reset.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
            }
            // layer rows: no tooltip text over the opacity sliders
            c.SetLanguage(AnatomyLanguage.English);
            log.AppendLine($"RESULT fails={fails}");
            File.WriteAllText(Path.Combine(outDir, $"v34_ui_{Screen.width}x{Screen.height}.txt"), log.ToString(), new UTF8Encoding(false));
            Application.Quit(fails == 0 ? 0 : 2);
        }

        // ================================================================= review screenshots
        private IEnumerator Shots()
        {
            yield return Frames(15);
            c.SetLanguage(AnatomyLanguage.English);
            yield return Shot("s01_default_open.png");
            c.ShowWholeModel(); yield return Shot("s02_whole_model.png");
            c.ApplyPreset("bones_muscles"); yield return Shot("s03_bones_and_muscles.png");
            c.ApplyPreset("bones_only"); yield return Shot("s04_bones_only.png");
            c.ApplyPreset("bones_muscles"); c.SetLayerVisible("Bones", false); yield return Shot("s05_muscles_only.png");
            c.ApplyPreset("bones_ligaments"); yield return Shot("s06_ligaments.png");
            c.ApplyPreset("bones_joints"); yield return Shot("s07_joints.png");
            c.ApplyPreset("pelvimetry"); c.SetCategory("pelvimetry"); yield return Shot("s08_pelvimetry_start.png");
            c.ShowMeasurement("interspinous_diameter"); c.ApplyMeasurementView(); yield return Shot("s09_measurement_interspinous.png");
            c.ShowMeasurement("subpubic_angle"); c.ApplyMeasurementView(); yield return Shot("s09b_measurement_subpubic_angle.png");
            c.ShowMeasurement("obstetric_conjugate"); c.ApplyMeasurementView(); yield return Shot("s09c_measurement_obstetric_conjugate.png");
            c.ExitPelvimetry(); c.SetCategory(null);
            c.ApplyPreset("bones_muscles"); c.ResetCamera(); c.SetSelectionLevel(SelectionLevel.Detail);
            c.SelectConcept("ischial_spine", "L"); c.Focus(); yield return Shot("s10_small_region_ischial_spine_focus.png");
            c.BackCamera(); c.SetSelectionLevel(SelectionLevel.WholeBone);
            c.SelectConcept("puborectalis"); c.SelectConcept("pubococcygeus", null, true); c.SelectConcept("coccygeus", null, true);
            c.SetCameraView(AnatomicalView.Inferior); yield return Shot("s11_multi_selection.png");
            c.ClearSelection(); c.SelectConcept("levator_ani"); c.IsolateSelected(); c.SetCameraView(AnatomicalView.Superior); yield return Shot("s12_isolated_muscle.png");
            c.RestorePreviousVisibility(); c.ClearSelection();
            c.ApplyPreset("bones_muscles"); c.SetLayerOpacity("Bones", 0.4f); c.SetLayerSelectable("Bones", false); c.SetCameraView(AnatomicalView.Anterior);
            yield return Shot("s13_transparent_bones_opaque_muscles.png");
            c.ShowWholeModel(); c.SetLabelMode(LabelMode.Basic); c.ResetCamera(); yield return Shot("s14_basic_labels.png");
            c.SetLabelMode(LabelMode.Selected); c.ApplyPreset("bones_muscles");
            ui.ExpandTree("bones/hip_bone", "bones/hip_bone/ilium", "muscles/pelvic_floor_muscles", "muscles/pelvic_floor_muscles/pelvic_diaphragm");
            c.SelectConcept("ilium", "L"); yield return Shot("s15_learning_mode_tree_label.png");
            c.SetMode(ExplorerMode.Atlas); c.ShowWholeModel(); yield return Shot("s16_atlas_mode.png");
            c.SetMode(ExplorerMode.Learning); c.ApplyPreset("bones_ligaments");
            c.SetLanguage(AnatomyLanguage.Turkish); c.SelectConcept("sacrospinous_ligament"); c.SetCameraView(AnatomicalView.Posterior); yield return Shot("s17_TR_card_sacrospinous.png");
            c.SetLanguage(AnatomyLanguage.Portuguese); c.ApplyPreset("bones_muscles"); c.SelectConcept("levator_ani"); c.SetCameraView(AnatomicalView.Superior); yield return Shot("s18_PT_card_levator_ani.png");
            c.SetLanguage(AnatomyLanguage.English);
            // focus checks (whole model, the hardest case)
            var focus = new (string id, string side, SelectionLevel lv)[] { ("ischial_spine", "L", SelectionLevel.Detail), ("sacral_promontory", null, SelectionLevel.Detail),
                ("sacroiliac_joint", "L", SelectionLevel.WholeBone), ("sacrospinous_ligament", "L", SelectionLevel.WholeBone), ("pubococcygeus", "L", SelectionLevel.WholeBone),
                ("puborectalis", "L", SelectionLevel.WholeBone), ("coccygeus", "L", SelectionLevel.WholeBone), ("obturator_membrane", "L", SelectionLevel.WholeBone) };
            int k = 19;
            foreach (var (id, side, lv) in focus)
            {
                c.ShowWholeModel(); c.ResetCamera(); c.SetSelectionLevel(lv);
                if (!c.SelectConcept(id, side)) c.SelectConcept(id);
                yield return Shot($"s{k}a_{id}_selected_whole_model.png");
                c.Focus(); yield return Shot($"s{k}b_{id}_focus.png");
                c.BackCamera(); k++;
            }
            c.SetSelectionLevel(SelectionLevel.WholeBone);
            Application.Quit(0);
        }
    }
}
