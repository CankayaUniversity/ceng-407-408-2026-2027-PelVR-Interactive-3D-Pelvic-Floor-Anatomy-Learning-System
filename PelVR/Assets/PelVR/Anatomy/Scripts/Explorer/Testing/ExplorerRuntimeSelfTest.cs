using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>
    /// Automated runtime check of a player build. Inactive unless the player is started with
    /// "-pelvrSelfTest -pelvrSelfTestOut &lt;folder&gt;". It drives the real scene: physics raycasts from the camera,
    /// UI button clicks through the EventSystem, language, visibility, ghost mode and reset, and saves screenshots.
    /// </summary>
    public class ExplorerRuntimeSelfTest : MonoBehaviour
    {
        [SerializeField] private BoneAnatomyExplorer explorer;
        private string outDir;
        private readonly StringBuilder log = new StringBuilder();
        private int fails;

        /// <summary>Lets the test run in any Explorer scene (V1 or V2) without adding it to the scene.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-pelvrSelfTest") < 0) return;
            if (FindAnyObjectByType<ExplorerRuntimeSelfTest>() != null || FindAnyObjectByType<BoneAnatomyExplorer>() == null) return;
            new GameObject("ExplorerRuntimeSelfTest").AddComponent<ExplorerRuntimeSelfTest>();
        }

        private void Start()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-pelvrSelfTest") < 0) { enabled = false; return; }
            int i = Array.IndexOf(args, "-pelvrSelfTestOut");
            outDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.Combine(Application.persistentDataPath, "PelVR_SelfTest");
            Directory.CreateDirectory(outDir);
            if (explorer == null) explorer = FindAnyObjectByType<BoneAnatomyExplorer>();
            StartCoroutine(Run());
        }

        private void Check(bool ok, string msg) { log.AppendLine((ok ? "OK    " : "FAIL  ") + msg); if (!ok) fails++; }

        private IEnumerator Frames(int n) { for (int k = 0; k < n; k++) yield return null; }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name));
            yield return Frames(3);
            log.AppendLine("SHOT  " + name);
        }

        private Button FindButton(string label)
        {
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Exclude))
            {
                var t = b.GetComponentInChildren<Text>();
                if (t != null && t.text.Trim() == label) return b;
            }
            return null;
        }

        private Button FindButtonStartingWith(string label)
        {
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Exclude))
            {
                var t = b.GetComponentInChildren<Text>();
                if (t != null && t.text.StartsWith(label, StringComparison.Ordinal)) return b;
            }
            return null;
        }

        private bool Click(Button b)
        {
            if (b == null) return false;
            var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(b.gameObject, data, ExecuteEvents.pointerClickHandler);
            return true;
        }

        /// <summary>Raycast from the camera through a visible surface point of the given structure.</summary>
        private bool ClickStructure(string structureId, out ConceptEntry selected)
        {
            selected = null;
            var sel = explorer.Selection;
            var b = sel.GetBinding(structureId);
            var cam = explorer.Orbit.Camera;
            var mesh = b.LookupMesh;
            var v = mesh.vertices; var n = mesh.normals;
            var tr = b.transform;
            float best = -1f; Vector3 point = Vector3.zero;
            for (int i = 0; i < v.Length; i += 7)
            {
                var w = tr.TransformPoint(v[i]);
                var nw = tr.TransformDirection(n[i]).normalized;
                var vp = cam.WorldToViewportPoint(w);
                if (vp.z <= 0 || vp.x < 0.25f || vp.x > 0.75f || vp.y < 0.1f || vp.y > 0.9f) continue;
                float facing = Vector3.Dot(nw, (cam.transform.position - w).normalized);
                if (facing > best)
                {
                    var ray = cam.ScreenPointToRay(cam.WorldToScreenPoint(w));
                    if (Physics.Raycast(ray, out var h, 10f) && sel.TryResolveHit(h, out var ah) && ah.Binding == b) { best = facing; point = w; }
                }
            }
            if (best < 0f) return false;
            var r = cam.ScreenPointToRay(cam.WorldToScreenPoint(point));
            if (!Physics.Raycast(r, out var hit, 10f)) return false;
            sel.SelectAtHit(hit);
            selected = sel.Selected;
            return selected != null;
        }

        /// <summary>Layout checks: controls on screen, panels not overlapping, no clipped labels, model framed in the free area.</summary>
        private void CheckLayout()
        {
            var canvas = FindAnyObjectByType<Canvas>();
            var root = (RectTransform)canvas.transform;
            var c = new Vector3[4];
            Rect R(RectTransform rt) { rt.GetWorldCorners(c); return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y); }
            var screen = new Rect(0, 0, Screen.width, Screen.height);
            var panels = new List<(string, Rect)>();
            foreach (var n in new[] { "TopBar", "StructureList", "RightPanel", "BottomBar" })
            {
                var t = root.Find(n) as RectTransform;
                if (t != null) panels.Add((n, R(t)));
            }
            int outside = 0, overlaps = 0, clipped = 0, checkedTexts = 0;
            foreach (var p in panels)
                if (p.Item2.xMin < -1 || p.Item2.yMin < -1 || p.Item2.xMax > screen.width + 1 || p.Item2.yMax > screen.height + 1) outside++;
            for (int i = 0; i < panels.Count; i++)
                for (int j = i + 1; j < panels.Count; j++)
                {
                    var a = panels[i].Item2; var b = panels[j].Item2;
                    if (a.Overlaps(b) && Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) > 2 && Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin) > 2) overlaps++;
                }
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Exclude))
            {
                var t = b.GetComponentInChildren<Text>();
                if (t == null || string.IsNullOrEmpty(t.text) || t.resizeTextForBestFit) continue;
                if (b.GetComponentInParent<ScrollRect>() == null && !screen.Overlaps(R((RectTransform)b.transform))) outside++;
                checkedTexts++;
                var rt = t.GetPixelAdjustedRect();   // the rect Text itself uses for layout and rendering
                var gen = t.GetGenerationSettings(new Vector2(rt.width, 0f));
                float need = t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, gen) / t.pixelsPerUnit;
                if (need > rt.height + 2f)
                {
                    clipped++;
                    if (clipped <= 5) log.AppendLine($"INFO  clipped label '{t.text}' needs {need:0.0} px, has {rt.height:0.0} px");
                }
            }
            var fv = explorer.Orbit.FreeViewport;
            Check(outside == 0, "no panels or fixed controls outside the screen");
            Check(overlaps == 0, "UI panels do not overlap");
            Check(clipped == 0, $"no clipped button labels ({checkedTexts} checked)");
            Check(fv.width >= 0.40f && fv.height >= 0.70f, $"free model viewport {fv.width * 100:0}% x {fv.height * 100:0}% of the screen");
            var cam = explorer.Orbit.Camera;
            var b0 = new Bounds(); bool any = false;
            foreach (var bd in explorer.Selection.Bindings) { if (!any) { b0 = bd.Renderer.bounds; any = true; } else b0.Encapsulate(bd.Renderer.bounds); }
            var vp = cam.WorldToViewportPoint(b0.center);
            Check(vp.x > fv.xMin && vp.x < fv.xMax && vp.y > fv.yMin && vp.y < fv.yMax, $"model centre inside the free viewport ({vp.x:0.00}, {vp.y:0.00})");
            var font = FindAnyObjectByType<Text>().font;
            log.AppendLine("INFO  font: " + (font != null ? font.name : "-") + ", canvas scale " + canvas.scaleFactor.ToString("0.00") + ", pixelPerfect " + canvas.pixelPerfect);
        }

        private IEnumerator RunBonesOnly()
        {
            var sel = explorer.Selection;
            explorer.Orbit.SetView(AnatomicalView.Superior);
            yield return Frames(3);
            Check(ClickStructure("OsCoxa_L", out var e1) && e1.PrimaryStructureId == "OsCoxa_L", "raycast click on left hip bone: " + e1?.Key);
            Check(Click(FindButton("TR")), "TR button clicked");
            yield return Frames(2);
            Check(ExplorerLanguage.Current == AnatomyLanguage.Turkish && sel.Selected == e1, "language switched, selection kept");
            yield return Shot("rt_03_turkish.png");
            sel.SelectByKey("bilateral:ischial_spine");
            yield return Frames(2);
            Check(sel.GetBinding("OsCoxa_L").IsHighlighted && sel.GetBinding("OsCoxa_R").IsHighlighted, "bilateral ischial spine");
            ExplorerLanguage.Current = AnatomyLanguage.English;
            yield return Frames(2);
            Check(Click(FindButton("Reset")), "Reset clicked");
            yield return Frames(3);
            Check(sel.Selected == null, "reset clears selection");
            Finish();
        }

        private void Finish()
        {
            log.Insert(0, "RESULT: " + (fails == 0 ? "PASS" : fails + " FAIL") + "\n");
            File.WriteAllText(Path.Combine(outDir, "runtime_selftest.txt"), log.ToString(), new UTF8Encoding(false));
            Application.Quit(fails == 0 ? 0 : 2);
        }

        private static bool IsSoft(string layer) => layer == "Ligaments" || layer == "ConnectiveTissue" || layer == "Joints";

        private int CountLit()
        {
            int n = 0; foreach (var b in explorer.Selection.Bindings) if (b.IsHighlighted) n++;
            return n;
        }

        /// <summary>Version 3: ligaments, connective tissue and joints on top of bones and muscles.</summary>
        private IEnumerator RunSoftTissue()
        {
            var sel = explorer.Selection; var vis = explorer.Visibility; var db = sel.Database;

            // frame time on this desktop (informative only; not a headset measurement)
            float t0 = Time.realtimeSinceStartup; yield return Frames(120);
            log.AppendLine($"INFO  desktop average frame time over 120 frames: {(Time.realtimeSinceStartup - t0) / 120f * 1000f:0.00} ms");

            explorer.Orbit.SetView(AnatomicalView.Posterior);
            yield return Frames(3);
            Check(ClickStructure("Sacrotuberous_L", out var e1) && e1.PrimaryStructureId == "Sacrotuberous_L", "raycast click selects left sacrotuberous ligament: " + e1?.Key);
            Check(CountLit() == 1 && sel.GetBinding("Sacrotuberous_L").IsHighlighted, "only the clicked ligament is highlighted (" + CountLit() + ")");
            yield return Shot("rt_02_click_sacrotuberous_L.png");

            var before = sel.Selected;
            Check(Click(FindButton("TR")), "TR button clicked");
            yield return Frames(2);
            Check(ExplorerLanguage.Current == AnatomyLanguage.Turkish && sel.Selected == before && before != null && before.GetName(AnatomyLanguage.Turkish).Contains("bağ"),
                "Turkish name shown, selection kept: " + before?.GetName(AnatomyLanguage.Turkish));
            Check(before != null && !string.IsNullOrEmpty(before.Name.pt) && !string.IsNullOrEmpty(before.Name.la), "PT / LA names: " + before?.Name.pt + " / " + before?.Name.la);
            yield return Shot("rt_03_turkish.png");

            var grp = sel.Catalog.Get("group:pubic_symphysis_complex");
            Check(grp != null && Click(FindButton(grp.GetName(ExplorerLanguage.Current))), "list button for the pubic symphysis group clicked");
            yield return Frames(2);
            var lit = new List<string>(); foreach (var b in sel.Bindings) if (b.IsHighlighted) lit.Add(b.StructureId);
            Check(grp != null && sel.Selected == grp && lit.Count == grp.Parts.Count && lit.Count >= 4, $"group highlights {lit.Count} meshes: {string.Join(",", lit)}");
            explorer.Orbit.SetView(AnatomicalView.Anterior);
            yield return Shot("rt_04_pubic_symphysis_group.png");

            sel.SelectByKey("bilateral:sacrospinous_ligament");
            yield return Frames(2);
            Check(sel.GetBinding("Sacrospinous_L").IsHighlighted && sel.GetBinding("Sacrospinous_R").IsHighlighted && CountLit() == 2, "bilateral sacrospinous highlights left and right only");

            ExplorerLanguage.Current = AnatomyLanguage.English;
            yield return Frames(2);
            var search = FindAnyObjectByType<InputField>();
            if (search != null) search.text = "sacrospinous";
            yield return Frames(3);
            int shown = 0, wrong = 0;
            var list = GameObject.Find("StructureList");
            if (list != null)
                foreach (var b in list.GetComponentsInChildren<Button>(false))
                {
                    var t = b.GetComponentInChildren<Text>(); if (t == null) continue;
                    shown++; if (t.text.ToLowerInvariant().IndexOf("sacrospinous", StringComparison.Ordinal) < 0) wrong++;
                }
            Check(search != null && shown >= 3 && wrong == 0, $"search 'sacrospinous' filters the list ({shown} items, {wrong} unrelated)");
            if (search != null) search.text = "";
            yield return Frames(2);

            Click(FindButton("Visibility"));
            yield return Frames(2);
            foreach (var layer in new[] { "Ligaments", "ConnectiveTissue", "Joints" })
            {
                string label = layer == "Ligaments" ? "Ligaments layer" : layer == "Joints" ? "Joints layer" : "Connective tissue layer";
                bool clicked = Click(FindButtonStartingWith(label));
                yield return Frames(2);
                bool ok = true;
                foreach (var b in sel.Bindings) if ((db.GetMesh(b.StructureId).layer == layer) == b.Renderer.enabled) ok = false;
                Check(clicked && ok, label + " toggle hides only that layer");
                if (layer == "Ligaments") { explorer.Orbit.SetView(AnatomicalView.Posterior); yield return Shot("rt_05_ligaments_hidden.png"); }
                Click(FindButtonStartingWith(label));
                yield return Frames(2);
            }
            vis.SetLayerVisible("Bones", false); vis.SetLayerVisible("Muscles", false);
            yield return Frames(2);
            explorer.Orbit.SetView(AnatomicalView.Anterior);
            yield return Shot("rt_06_soft_tissue_only.png");
            vis.ShowAll();
            yield return Frames(2);

            sel.SelectByKey("Iliolumbar_R:*");
            explorer.IsolateSelection();
            yield return Frames(2);
            int enabled = 0; foreach (var b in sel.Bindings) if (b.Renderer.enabled) enabled++;
            Check(enabled == 1 && sel.GetBinding("Iliolumbar_R").Renderer.enabled, "isolate shows only the right iliolumbar ligament (" + enabled + ")");
            vis.ShowAll(); vis.SetVisible("Inguinal_L", false);
            yield return Frames(2);
            Check(!sel.GetBinding("Inguinal_L").Renderer.enabled && sel.GetBinding("Inguinal_R").Renderer.enabled, "individual hide: left inguinal ligament");
            vis.ShowAll();

            sel.SelectByKey("Sacrospinous_R:*");
            Check(Click(FindButton("Ghost mode")), "Ghost mode clicked");
            yield return Frames(2);
            Check(sel.GetBinding("Sacrospinous_L").Renderer.sharedMaterial.renderQueue >= 3000 && sel.GetBinding("Sacrospinous_R").Renderer.sharedMaterial.renderQueue < 3000,
                "ghost: other structures transparent, selected ligament opaque");
            explorer.Orbit.SetView(AnatomicalView.Posterior);
            yield return Shot("rt_07_ghost_sacrospinous_R.png");
            Click(FindButton("Ghost mode"));
            yield return Frames(2);
            bool restored = true;
            foreach (var b in sel.Bindings) if (b.Renderer.sharedMaterial != b.DefaultMaterial) restored = false;
            Check(restored, "ghost off restores each mesh's own material");

            Check(Click(FindButton("Reset")), "Reset clicked");
            yield return Frames(3);
            Check(sel.Selected == null && !vis.GhostMode, "reset clears selection and ghost mode");
            yield return Shot("rt_08_after_reset.png");
            yield return Frames(5);
            Finish();
        }

        private IEnumerator Run()
        {
            yield return Frames(30);
            var sel = explorer.Selection;
            var vis = explorer.Visibility;
            var db = sel.Database;
            bool muscles = db.HasLayer("Muscles"), soft = db.HasLayer("Ligaments");
            int softCount = 0; foreach (var m in db.meshes) if (IsSoft(m.layer)) softCount++;
            log.AppendLine("PelVR runtime self-test  " + DateTime.Now + "  " + Application.unityVersion + "  " + Screen.width + "x" + Screen.height +
                           (soft ? "  V3 bones+muscles+soft tissue" : muscles ? "  V2 bones+muscles" : "  V1 bones"));
            Check(sel.Bindings.Count == (muscles ? 24 + softCount : 7), "region-aware meshes at runtime: " + sel.Bindings.Count);
            Check(FindAnyObjectByType<Canvas>() != null && EventSystem.current != null, "UI canvas and EventSystem present");
            yield return Frames(2);
            CheckLayout();
            yield return Shot("rt_01_startup.png");
            if (!muscles) { yield return RunBonesOnly(); yield break; }
            if (soft) { yield return RunSoftTissue(); yield break; }

            // 1. click on a muscle (region level -> whole muscle)
            explorer.Orbit.SetView(AnatomicalView.Superior);
            yield return Frames(3);
            Check(ClickStructure("ObturatorInternus_L", out var e1) && e1.PrimaryStructureId == "ObturatorInternus_L",
                "raycast click selects left obturator internus at region level: " + e1?.Key);
            yield return Shot("rt_02_click_obturator_internus_L.png");

            // 2. detail level on pubococcygeus -> contact mask or whole muscle of the same mesh
            sel.SetLevel(SelectionLevel.Detail);
            explorer.Orbit.SetView(AnatomicalView.Inferior);
            yield return Frames(3);
            Check(ClickStructure("Pubococcygeus_R", out var e2) && e2.PrimaryStructureId == "Pubococcygeus_R", "detail-level click on right pubococcygeus: " + e2?.Key);
            sel.SetLevel(SelectionLevel.Region);

            // 3. language via UI button (real EventSystem click); selection kept
            var before = sel.Selected;
            Check(Click(FindButton("TR")), "TR button clicked");
            yield return Frames(2);
            Check(ExplorerLanguage.Current == AnatomyLanguage.Turkish && sel.Selected == before, "language switched to Turkish, selection kept");
            yield return Shot("rt_03_turkish.png");

            // 4. group selection via the structure list button (levator ani)
            var lev = sel.Catalog.Get("group:levator_ani");
            Check(Click(FindButton(lev.GetName(ExplorerLanguage.Current))), "list button for levator ani clicked");
            yield return Frames(2);
            int highlighted = 0, boneHighlighted = 0;
            foreach (var b in sel.Bindings)
            {
                if (!b.IsHighlighted) continue;
                if (db.GetMesh(b.StructureId).layer == "Muscles") highlighted++; else boneHighlighted++;
            }
            Check(sel.Selected == lev && highlighted == 6 && boneHighlighted == 0, $"levator ani group highlights 6 muscle meshes ({highlighted}), bones {boneHighlighted}");
            explorer.Orbit.SetView(AnatomicalView.Inferior);
            yield return Shot("rt_04_levator_ani_group.png");

            // 5. bilateral
            sel.SelectByKey("bilateral:coccygeus");
            yield return Frames(2);
            Check(sel.GetBinding("Coccygeus_L").IsHighlighted && sel.GetBinding("Coccygeus_R").IsHighlighted, "bilateral coccygeus highlights left and right");

            // 6. layer visibility via UI (Visibility tab)
            ExplorerLanguage.Current = AnatomyLanguage.English;
            yield return Frames(2);
            Click(FindButton("Visibility"));
            yield return Frames(2);
            Check(Click(FindButtonStartingWith("Bones layer")), "Bones layer toggle clicked");
            yield return Frames(2);
            bool bonesHidden = true, musclesShown = true;
            foreach (var b in sel.Bindings)
            {
                bool muscle = db.GetMesh(b.StructureId).layer == "Muscles";
                if (!muscle && b.Renderer.enabled) bonesHidden = false;
                if (muscle && !b.Renderer.enabled) musclesShown = false;
            }
            Check(bonesHidden && musclesShown, "bones layer hidden, muscles still visible");
            explorer.Orbit.SetView(AnatomicalView.Superior);
            yield return Shot("rt_05_muscles_only.png");
            Click(FindButtonStartingWith("Bones layer"));
            yield return Frames(2);

            // 7. ghost mode with a muscle selected
            sel.SelectByKey("ObturatorInternus_R:*");
            Check(Click(FindButton("Ghost mode")), "Ghost mode clicked");
            yield return Frames(2);
            Check(sel.GetBinding("ObturatorInternus_L").Renderer.sharedMaterial.renderQueue >= 3000 &&
                  sel.GetBinding("ObturatorInternus_R").Renderer.sharedMaterial.renderQueue < 3000, "ghost: others transparent, selected muscle opaque");
            explorer.Orbit.SetView(AnatomicalView.RightLateral);
            yield return Shot("rt_06_ghost_obturator_R.png");
            Click(FindButton("Ghost mode"));
            yield return Frames(2);
            bool restored = true;
            foreach (var b in sel.Bindings) if (b.Renderer.sharedMaterial != b.DefaultMaterial) restored = false;
            Check(restored, "ghost off restores each mesh's own material");

            // 8. reset
            Check(Click(FindButton("Reset")), "Reset clicked");
            yield return Frames(3);
            Check(sel.Selected == null && !vis.GhostMode, "reset clears selection and ghost mode");
            yield return Shot("rt_07_after_reset.png");

            yield return Frames(5);
            Finish();
        }
    }
}
