using System;
using System.Collections;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Player self-test for the V3.3 scene. Runs only with "-pelvrLearningSelfTest [-pelvrSelfTestOut dir]".
    /// Clicks the real uGUI buttons (mode, categories, language, list item) and checks layout bounds at the current resolution.
    /// </summary>
    public class LearningRuntimeSelfTest : MonoBehaviour
    {
        private string outDir;
        private readonly StringBuilder log = new StringBuilder();
        private int fails;
        private ExplorerModeController mode;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var a = Environment.GetCommandLineArgs();
            if (Array.IndexOf(a, "-pelvrLearningSelfTest") < 0 && Array.IndexOf(a, "-pelvrLearningShots") < 0) return;
            if (FindAnyObjectByType<ExplorerModeController>() == null) return;
            new GameObject("LearningRuntimeSelfTest").AddComponent<LearningRuntimeSelfTest>();
        }

        private void Start()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-pelvrSelfTestOut");
            outDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.Combine(Application.persistentDataPath, "PelVR_LearningSelfTest");
            Directory.CreateDirectory(outDir);
            mode = FindAnyObjectByType<ExplorerModeController>();
            StartCoroutine(Array.IndexOf(args, "-pelvrLearningShots") >= 0 ? Shots() : Run());
        }

        private void Check(bool ok, string msg) { log.AppendLine((ok ? "OK    " : "FAIL  ") + msg); if (!ok) fails++; }
        private IEnumerator Frames(int n) { for (int k = 0; k < n; k++) yield return null; }

        private Button Find(string startsWith)
        {
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var cv = b.GetComponentInParent<Canvas>();
                if (cv != null && !cv.enabled) continue;
                var t = b.GetComponentInChildren<Text>();
                if (t != null && t.text.StartsWith(startsWith, StringComparison.Ordinal) && b.gameObject.activeInHierarchy) return b;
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
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name));
            yield return Frames(3);
        }

        /// <summary>Visible texts of the info card must not overlap each other.</summary>
        private void CheckInfoOverlap(string where)
        {
            var lui = FindAnyObjectByType<LearningModeUI>();
            var info = lui.Canvas.transform.Find("Learning/InfoPanel/InfoArea/Viewport/Content");
            if (info == null) { Check(false, "info content found"); return; }
            var rects = new System.Collections.Generic.List<Rect>();
            var c = new Vector3[4];
            foreach (Transform ch in info)
            {
                var t = ch.GetComponent<Text>();
                if (t == null || !ch.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) continue;
                t.rectTransform.GetWorldCorners(c);
                float h = Mathf.Max(c[2].y - c[0].y, t.preferredHeight * t.canvas.scaleFactor - 1);   // text taller than its rect also overlaps
                rects.Add(new Rect(c[0].x, c[2].y - h, c[2].x - c[0].x, h));
            }
            int overlaps = 0;
            for (int i = 0; i + 1 < rects.Count; i++) if (rects[i].yMin < rects[i + 1].yMax - 1) overlaps++;
            Check(overlaps == 0, $"{where}: {rects.Count} info texts, no overlap ({Screen.width}x{Screen.height})");
        }

        /// <summary>Atlas: the mode switch must not cover a Version 3 button.</summary>
        private void CheckModeSwitch()
        {
            var lui = FindAnyObjectByType<LearningModeUI>();
            var sw = lui.Canvas.transform.Find("ModeSwitch") as RectTransform;
            var c = new Vector3[4]; sw.GetWorldCorners(c);
            var r = Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
            int covered = 0;
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var cv = b.GetComponentInParent<Canvas>();
                if (cv == null || cv == lui.Canvas || !cv.enabled) continue;
                ((RectTransform)b.transform).GetWorldCorners(c);
                if (r.Overlaps(Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y))) covered++;
            }
            Check(covered == 0, $"Atlas: mode switch covers no Version 3 button ({Screen.width}x{Screen.height})");
        }

        private void CheckLayout(string where)
        {
            int outside = 0, overflow = 0;
            var lui = FindAnyObjectByType<LearningModeUI>();
            if (lui == null || lui.Canvas == null) { Check(false, "learning canvas exists"); return; }
            var corners = new Vector3[4];
            foreach (var t in lui.Canvas.GetComponentsInChildren<Text>(false))
            {
                if (!t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) continue;
                if (t.GetComponentInParent<ScrollRect>() != null) continue;   // scroll content may extend beyond the view by design
                t.rectTransform.GetWorldCorners(corners);
                if (corners[0].x < -1 || corners[0].y < -1 || corners[2].x > Screen.width + 1 || corners[2].y > Screen.height + 1) outside++;
                if (t.preferredWidth > t.rectTransform.rect.width + 2 && t.horizontalOverflow == HorizontalWrapMode.Overflow) overflow++;
            }
            Check(outside == 0 && overflow == 0, $"{where}: no fixed text outside the screen or overflowing ({Screen.width}x{Screen.height})");
        }

        private IEnumerator Measure(string label, Action setup)
        {
            setup();
            yield return Frames(20);
            using (var dc = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"))
            using (var tri = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"))
            using (var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count"))
            {
                var dts = new System.Collections.Generic.List<float>();
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 2f) { yield return null; dts.Add(Time.unscaledDeltaTime * 1000f); }
                dts.Sort();
                float avg = 0; foreach (var d in dts) avg += d; avg /= Mathf.Max(1, dts.Count);
                float p95 = dts.Count > 0 ? dts[(int)(dts.Count * 0.95f)] : 0;
                int vis = 0, cols = 0; long tris = 0;
                foreach (var b in mode.Explorer.Selection.Bindings)
                {
                    if (b.Renderer.enabled) { vis++; tris += b.TriangleCount; }
                    if (b.Collider != null && b.Collider.enabled) cols++;
                }
                // raycast + hit resolution cost: 500 rays across the model's screen area
                var cam = mode.Explorer.Orbit.Camera;
                var sw = System.Diagnostics.Stopwatch.StartNew(); int hits = 0;
                for (int i = 0; i < 500; i++)
                {
                    var p = new Vector2(Screen.width * (0.35f + 0.3f * ((i * 37) % 100) / 100f), Screen.height * (0.25f + 0.5f * ((i * 61) % 100) / 100f));
                    if (Physics.Raycast(cam.ScreenPointToRay(p), out var hit, 10f) && mode.Explorer.Selection.TryResolveHit(hit, out _)) hits++;
                }
                sw.Stop();
                log.AppendLine($"PERF  {label} @ {Screen.width}x{Screen.height}: frame avg {avg:F2} ms, p95 {p95:F2} ms; draw calls {dc.LastValue}, batches {batches.LastValue}, rendered triangles {tri.LastValue}; " +
                               $"visible region meshes {vis} ({tris} tris), active colliders {cols}; raycast+resolve {sw.Elapsed.TotalMilliseconds * 1000 / 500:F1} µs/ray ({hits}/500 hits)");
            }
        }

        /// <summary>Review screenshots (real overlay UI) for the documentation.</summary>
        private IEnumerator Shots()
        {
            yield return Frames(15);
            var ex = mode.Explorer; var cat = ex.Selection.Catalog;
            IEnumerator S(string name, AnatomicalView? view = null)
            {
                if (view.HasValue) ex.Orbit.SetView(view.Value);
                yield return Frames(4);
                yield return Shot(name);
            }
            ExplorerLanguage.Current = AnatomyLanguage.English;
            yield return S("p01_learning_start_EN.png");
            mode.SetCategory("bones"); mode.SelectConcept("hip_bone", "L");
            yield return S("p02_bones_hip_bone_card_EN.png", AnatomicalView.Anterior);
            mode.SetCategory("joints"); mode.SelectConcept("sacroiliac_joint");
            yield return S("p03_joints_sacroiliac_EN.png", AnatomicalView.Anterior);
            mode.SetCategory("muscles"); mode.SelectConcept("levator_ani");
            yield return S("p04_muscles_levator_ani_card_EN.png", AnatomicalView.Superior);
            mode.SetCategory("ligaments_support"); mode.SelectConcept("sacrotuberous_ligament");
            yield return S("p05_ligaments_sacrotuberous_card_EN.png", AnatomicalView.Posterior);
            mode.SetCategory("pelvimetry"); mode.SelectConcept("interspinous_diameter");
            yield return S("p06_pelvimetry_interspinous_EN.png");
            mode.SelectConcept("obstetric_conjugate");
            yield return S("p06b_pelvimetry_obstetric_conjugate_EN.png");
            mode.SetCategory("bones"); mode.SetSelectionLevel(SelectionLevel.Detail);
            ConceptEntry spine = null; foreach (var e in cat.Entries) if (e.ConceptId == "ischial_spine" && e.Side == "L") spine = e;
            if (spine != null) { ex.Orbit.SetView(AnatomicalView.Posterior, false); ex.Selection.Select(spine); ex.FocusSelection(); }
            yield return S("p07_detail_ischial_spine_EN.png");
            mode.SetSelectionLevel(SelectionLevel.WholeBone);
            ExplorerLanguage.Current = AnatomyLanguage.Turkish; mode.SetCategory("ligaments_support"); mode.SelectConcept("sacrospinous_ligament");
            yield return S("p08_TR_ligaments_sacrospinous.png", AnatomicalView.Posterior);
            ExplorerLanguage.Current = AnatomyLanguage.Portuguese; mode.SetCategory("muscles"); mode.SelectConcept("coccygeus");
            yield return S("p09_PT_muscles_coccygeus.png", AnatomicalView.Superior);
            ExplorerLanguage.Current = AnatomyLanguage.English; mode.SelectConcept("piriformis");
            yield return S("p10_missing_piriformis_info_only_EN.png");
            mode.SetMode(ExplorerMode.Atlas);
            yield return S("p11_atlas_full_anterior_EN.png", AnatomicalView.Anterior);
            ex.Selection.Select(cat.GetWhole("Iliolumbar_L")); ex.FocusSelection(); ex.Visibility.SetGhost(true);
            yield return S("p12_atlas_ghost_iliolumbar_EN.png", AnatomicalView.Anterior);
            ex.Visibility.SetGhost(false);
            ex.Selection.SetLevel(SelectionLevel.Detail); ex.Selection.Select(cat.Get("Sacrotuberous_L:sacrotuberous_ligament_contact_hip_bone.L") ?? cat.GetWhole("Sacrotuberous_L")); ex.FocusSelection();
            yield return S("p13_atlas_contact_mask_EN.png", AnatomicalView.Posterior);
            Application.Quit(0);
        }

        private IEnumerator Run()
        {
            yield return Frames(10);
            log.AppendLine($"PelVR V3.3 player self-test  {DateTime.Now}  {Screen.width}x{Screen.height}  {SystemInfo.graphicsDeviceName}");
            Check(mode != null && mode.Mode == ExplorerMode.Learning, "starts in Learning mode");
            CheckLayout("learning start");
            yield return Shot($"rt_{Screen.width}x{Screen.height}_01_learning.png");
            Check(mode.Category == ExplorerModeController.DefaultCategory, "starts in the Bones category");
            foreach (var c in mode.Education.categories)
            {
                var before = mode.Category;
                yield return Click(c.name.en);
                if (c.active) Check(mode.Category == c.id, "category button '" + c.name.en + "' sets " + c.id);
                else Check(mode.Category == before, "inactive category '" + c.name.en + "' does not change the view");
            }
            yield return Click("Ligaments");
            Check(mode.SelectConcept("sacrotuberous_ligament") && mode.SelectedConcept != null, "select sacrotuberous ligament");
            yield return Frames(3);
            CheckLayout("info card");
            CheckInfoOverlap("info card (ligament)");
            mode.SetCategory("muscles"); mode.SelectConcept("levator_ani"); yield return Frames(3);
            CheckInfoOverlap("info card (licence-pending muscle)");
            mode.SetCategory("ligaments_support"); mode.SelectConcept("sacrotuberous_ligament"); yield return Frames(3);
            yield return Shot($"rt_{Screen.width}x{Screen.height}_02_info.png");
            yield return Click("Region");
            Check(mode.Explorer.Selection.Level == SelectionLevel.Region, "Region level button");
            yield return Click("Detail");
            Check(mode.Explorer.Selection.Level == SelectionLevel.Detail, "Detail level button");
            yield return Click("Whole structure");
            Check(mode.Explorer.Selection.Level == SelectionLevel.WholeBone, "Whole structure level button");
            yield return Click("TR");
            Check(ExplorerLanguage.Current == AnatomyLanguage.Turkish, "TR language button");
            yield return Click("EN");
            yield return Click("Atlas");
            Check(mode.Mode == ExplorerMode.Atlas, "Atlas mode button");
            yield return Frames(3);
            CheckModeSwitch();
            yield return Frames(3);
            yield return Shot($"rt_{Screen.width}x{Screen.height}_03_atlas.png");
            yield return Click("Learning");
            Check(mode.Mode == ExplorerMode.Learning, "Learning mode button");
            // ---- desktop performance (not a Quest measurement)
            yield return Measure("Learning bones", () => { mode.SetMode(ExplorerMode.Learning); mode.SetCategory("bones"); });
            yield return Measure("Learning ligaments_support", () => mode.SetCategory("ligaments_support"));
            yield return Measure("Learning muscles", () => mode.SetCategory("muscles"));
            yield return Measure("Atlas all", () => mode.SetMode(ExplorerMode.Atlas));
            yield return Measure("Atlas ghost", () => { mode.Explorer.Selection.Select(mode.Explorer.Selection.Catalog.GetWhole("Sacrotuberous_L")); mode.Explorer.Visibility.SetGhost(true); });
            mode.Explorer.Visibility.SetGhost(false);
            mode.SetMode(ExplorerMode.Learning);
            log.AppendLine($"RESULT fails={fails}");
            File.WriteAllText(Path.Combine(outDir, $"learning_selftest_{Screen.width}x{Screen.height}.txt"), log.ToString(), new UTF8Encoding(false));
            Application.Quit(fails == 0 ? 0 : 2);
        }
    }
}
