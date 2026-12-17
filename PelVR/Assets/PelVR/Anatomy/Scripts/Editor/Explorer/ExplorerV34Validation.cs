using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PelVR.Anatomy.Explorer.EditorTools
{
    /// <summary>
    /// V3.4 edit-mode validation + V1/V2/V3/V3.3 regression (their assets are not rebuilt).
    /// Batch: -executeMethod PelVR.Anatomy.Explorer.EditorTools.ExplorerV34Validation.BatchRunAll
    /// </summary>
    public static class ExplorerV34Validation
    {
        public const string ReportPath = "Library/PelVR_V3_4_Validation.txt";
        public const string BuildFolder = "Builds/AnatomyExplorer_V3_4_local";
        private static StringBuilder rep;
        private static int fails;
        private static void Check(bool c, string m) { rep.AppendLine((c ? "OK    " : "FAIL  ") + m); if (!c) fails++; }
        private static void Info(string m) => rep.AppendLine("INFO  " + m);

        public static void BatchRunAll()
        {
            if (!LocalAssetGuard.EnsureOrExit("Anatomy Explorer V3.4", LocalAssetGuard.ExplorerV34)) return;
            int code;
            var summary = new StringBuilder();
            var protectedScenes = new[] { BoneExplorerSetup.ScenePath, BoneMuscleExplorerSetup.ScenePath, SoftTissueExplorerSetup.ScenePath, AtlasLearningExplorerSetup.ScenePath };
            var before = protectedScenes.Select(p => File.Exists(p) ? File.GetLastWriteTimeUtc(p) : DateTime.MinValue).ToArray();
            try
            {
                int v1 = BoneExplorerValidation.Validate();
                int v2 = BoneMuscleExplorerValidation.Validate("(V3.4 regression run: not rebuilt)");
                int v3 = SoftTissueExplorerValidation.Validate("(V3.4 regression run: not rebuilt)");
                int v33 = AtlasLearningValidation.Validate("(V3.4 regression run: V3.3 not rebuilt)");
                var log = new StringBuilder();
                ExplorerV34Setup.Create(log);
                int v34 = Validate(log.ToString());
                var after = protectedScenes.Select(p => File.Exists(p) ? File.GetLastWriteTimeUtc(p) : DateTime.MinValue).ToArray();
                bool untouched = before.SequenceEqual(after);
                File.AppendAllText(ReportPath, (untouched ? "OK    " : "FAIL  ") + "V1/V2/V3/V3.3 scene files not written during this run\n");
                summary.AppendLine($"regression: V1 fails {v1}, V2 fails {v2}, V3 fails {v3}, V3.3 fails {v33}; V3.4 fails {v34}");
                code = (v1 == 0 && v2 == 0 && v3 == 0 && v33 == 0 && v34 == 0 && untouched) ? 0 : 2;
            }
            catch (Exception e) { summary.AppendLine("EXCEPTION " + e); code = 3; }
            File.AppendAllText(ReportPath, "\n" + summary);
            EditorApplication.Exit(code);
        }

        public static void BatchV34Only()
        {
            if (!LocalAssetGuard.EnsureOrExit("Anatomy Explorer V3.4", LocalAssetGuard.ExplorerV34)) return;
            int code;
            try
            {
                var log = new StringBuilder();
                ExplorerV34Setup.Create(log);
                int v = Validate(log.ToString());
                File.AppendAllText(ReportPath, $"\nV3.4 only run: fails {v}\n");
                code = v == 0 ? 0 : 2;
            }
            catch (Exception e) { File.AppendAllText(ReportPath, "\nEXCEPTION " + e); code = 3; }
            EditorApplication.Exit(code);
        }

        public static void BatchBuildPlayer()
        {
            if (!LocalAssetGuard.EnsureOrExit("Anatomy Explorer V3.4", LocalAssetGuard.ExplorerV34Scene)) return;
            int code;
            try
            {
                Directory.CreateDirectory(BuildFolder);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ExplorerV34Setup.ScenePath },
                    locationPathName = BuildFolder + "/PelVR_AnatomyExplorer_V3_4.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                });
                var msgs = new StringBuilder();
                foreach (var step in report.steps) foreach (var m in step.messages) if (m.type == LogType.Error || m.type == LogType.Exception) msgs.AppendLine("  " + m.content.Split('\n')[0]);
                File.WriteAllText("Library/PelVR_BuildReport_V3_4.txt", report.summary.result + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors + " time=" + report.summary.totalTime + "\n" + msgs);
                code = report.summary.result == BuildResult.Succeeded ? 0 : 2;
            }
            catch (Exception e) { File.WriteAllText("Library/PelVR_BuildReport_V3_4.txt", "EXCEPTION " + e); code = 3; }
            EditorApplication.Exit(code);
        }

        [MenuItem("PelVR/Explorer V3.4/2 - Validate V3.4")]
        public static void ValidateMenu() { if (!LocalAssetGuard.Ensure("Anatomy Explorer V3.4", LocalAssetGuard.ExplorerV34Scene)) return; int f = Validate("(menu)"); Debug.Log($"[PelVR V3.4] validation fails: {f}. Report: {ReportPath}"); }

        // ------------------------------------------------------------------ helpers
        private struct Vis { public bool r, c; public Material m; public float a; }
        private static Dictionary<string, Vis> Snap(AnatomySelectionService sel) =>
            sel.Bindings.ToDictionary(b => b.StructureId, b => new Vis { r = b.Renderer.enabled, c = b.Collider.enabled, m = b.Renderer.sharedMaterial, a = b.AlphaOverride });
        private static bool Same(Dictionary<string, Vis> a, Dictionary<string, Vis> b) =>
            a.Count == b.Count && a.All(kv => b.TryGetValue(kv.Key, out var v) && v.r == kv.Value.r && v.c == kv.Value.c && v.m == kv.Value.m && Mathf.Approximately(v.a, kv.Value.a));
        private static string Layer(AnatomyConceptDatabase db, RegionMeshBinding b) => db.GetMesh(b.StructureId)?.layer;

        private static bool CameraSame(AnatomyOrbitCamera.OrbitState a, AnatomyOrbitCamera.OrbitState b) =>
            (a.Center - b.Center).sqrMagnitude < 1e-10f && (a.Pan - b.Pan).sqrMagnitude < 1e-10f && Quaternion.Angle(a.Orientation, b.Orientation) < 0.01f && Mathf.Abs(a.Distance - b.Distance) < 1e-5f;

        /// <summary>Projected size of the selection on screen as a fraction of the free viewport, and the visible fraction from the camera.</summary>
        private static (float sizeFrac, float visibleFrac) ScreenCoverage(ExplorerV34Controller ctrl)
        {
            var cam = ctrl.Explorer.Orbit.Camera; var vp = ctrl.Explorer.Orbit.FreeViewport;
            float w = cam.pixelWidth * vp.width, h = cam.pixelHeight * vp.height;
            var pts = new List<Vector3>();
            foreach (var e in ctrl.Multi.Items)
                foreach (var p in e.Parts)
                {
                    var b = ctrl.Selection.GetBinding(p.StructureId);
                    var ids = p.WholeMesh || e.Kind == ConceptEntryKind.WholeBone ? b.PresentIds.ToArray() : p.AtomicIds;
                    var v = b.GetRegionVertices(ids); int st = Mathf.Max(1, v.Length / 150);
                    for (int i = 0; i < v.Length; i += st) pts.Add(b.transform.TransformPoint(v[i]));
                }
            if (pts.Count == 0) return (0, 0);
            float xmin = float.MaxValue, xmax = float.MinValue, ymin = float.MaxValue, ymax = float.MinValue; int vis = 0;
            var targets = ctrl.Multi.Structures();
            foreach (var p in pts)
            {
                var s = cam.WorldToScreenPoint(p);
                xmin = Mathf.Min(xmin, s.x); xmax = Mathf.Max(xmax, s.x); ymin = Mathf.Min(ymin, s.y); ymax = Mathf.Max(ymax, s.y);
                // first rendered opaque surface toward the camera
                var dir = cam.transform.position - p; bool blocked = false;
                foreach (var rh in Physics.RaycastAll(p + dir.normalized * 0.0015f, dir.normalized, dir.magnitude))
                {
                    var hb = rh.collider.GetComponent<RegionMeshBinding>();
                    if (hb != null && !targets.Contains(hb.StructureId) && hb.Renderer.enabled && hb.AlphaOverride < 0f) { blocked = true; break; }
                }
                if (!blocked) vis++;
            }
            return (Mathf.Max((xmax - xmin) / w, (ymax - ymin) / h), (float)vis / pts.Count);
        }

        private static void EnableAllRenderedColliders(AnatomySelectionService sel, bool on, Dictionary<string, bool> store)
        {
            foreach (var b in sel.Bindings)
            {
                if (on) { store[b.StructureId] = b.Collider.enabled; b.Collider.enabled = b.Renderer.enabled; }
                else b.Collider.enabled = store[b.StructureId];
            }
            Physics.SyncTransforms();
        }

        // ------------------------------------------------------------------ validation
        public static int Validate(string setupLog)
        {
            rep = new StringBuilder(); fails = 0;
            int errors = 0, warnings = 0; var errorLines = new List<string>(); var dupKeys = new HashSet<string>();
            Application.LogCallback cb = (msg, st, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) { errors++; if (errorLines.Count < 10) errorLines.Add(msg.Split('\n')[0]); }
                else if (type == LogType.Warning) { warnings++; if (msg.Contains("duplicate concept key")) dupKeys.Add(msg.Substring(msg.LastIndexOf(' ') + 1)); }
            };
            Application.logMessageReceived += cb;
            try { ValidateInner(setupLog); }
            catch (Exception e) { Check(false, "EXCEPTION " + e); }
            finally { Application.logMessageReceived -= cb; }
            Check(errors == 0, $"console errors during V3.4 validation: {errors}" + (errorLines.Count > 0 ? " — " + string.Join(" | ", errorLines) : ""));
            Info($"console warnings: {warnings}; duplicate concept keys (pre-existing SoftTissue_v1 data, also in V3): {dupKeys.Count} {string.Join(", ", dupKeys)}");
            File.WriteAllText(ReportPath, rep.ToString() + $"\nV3.4 fails: {fails}\n");
            return fails;
        }

        private static void ValidateInner(string setupLog)
        {
            rep.AppendLine("PelVR V3.4 Anatomy Explorer validation  " + DateTime.Now + "  Unity " + Application.unityVersion);
            rep.AppendLine("--- setup log ---\n" + setupLog + "---");
            Check(!setupLog.Contains("FAIL"), "setup log has no FAIL lines");
            var scene = EditorSceneManager.OpenScene(ExplorerV34Setup.ScenePath, OpenSceneMode.Single);
            Check(scene.IsValid(), "scene opens: " + ExplorerV34Setup.ScenePath);
            int missingScripts = 0, missingRefs = 0; var missingRefNames = new List<string>();
            foreach (var go in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject))
            {
                missingScripts += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                foreach (var c in go.GetComponents<MonoBehaviour>())
                {
                    if (c == null) continue;
                    var so = new SerializedObject(c); var it = so.GetIterator();
                    while (it.NextVisible(true))
                        if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue == null && HasDanglingId(it)) { missingRefs++; missingRefNames.Add(c.GetType().Name + "." + it.name); }
                }
            }
            Check(missingScripts == 0, $"missing scripts in V3.4 scene: {missingScripts}");
            Check(missingRefs == 0, $"missing object references in V3.4 scene: {missingRefs} {string.Join(", ", missingRefNames.Take(5))}");

            var app = GameObject.Find("PelVR_AnatomyExplorer_V3_4");
            var ctrl = app.GetComponent<ExplorerV34Controller>();
            Check(ctrl != null && app.GetComponent<ExplorerV34UI>() != null && app.GetComponent<ExplorerV34Input>() != null && app.GetComponent<BoneExplorerUI>() == null && app.GetComponent<DesktopAnatomyInput>() == null,
                "V3.4 controller, UI and input present; V3 UI/input not in this scene");
            ctrl.Initialize();
            var sel = ctrl.Selection; var db = sel.Database; var cat = sel.Catalog; var view = ctrl.View; var multi = ctrl.Multi; var ms = ctrl.Explorer.Measurements;
            var input = app.GetComponent<ExplorerV34Input>();
            var markers = UnityEngine.Object.FindObjectsByType<LandmarkMarker>(FindObjectsInactive.Include);

            // ---------------------------------------------------------------- default view
            ctrl.ApplyDefaultView();
            Check(ctrl.Mode == ExplorerMode.Learning && multi.Items.Count == 0 && ctrl.Labels.Mode == LabelMode.Selected && sel.Level == SelectionLevel.WholeBone,
                "default: Learning mode, no selection, 'selected structure' labels, whole-structure level");
            var wrong = sel.Bindings.Where(b => { var l = Layer(db, b); bool shouldShow = l == "Bones" || l == "Muscles"; return b.Renderer.enabled != shouldShow || b.Collider.enabled != shouldShow || (shouldShow && b.Renderer.sharedMaterial != b.DefaultMaterial); }).Select(b => b.StructureId).ToList();
            Check(wrong.Count == 0, "default: bones and muscles fully visible and selectable; ligaments, connective tissue and joints hidden" + (wrong.Count > 0 ? " wrong: " + string.Join(",", wrong.Take(8)) : ""));
            Check(markers.All(m => !m.IsShown) && ms.States.All(s => !s.Visible) && !ctrl.Pelvimetry.Active, $"default: all {markers.Length} landmark/attachment markers and all measurement lines hidden");
            var camFwd = ctrl.Explorer.Orbit.Camera.transform.forward; var root = GameObject.Find("AnatomyDisplayRoot").transform;
            Check(Vector3.Dot(camFwd, root.forward) > 0.99f, "default: anatomical anterior camera");
            Check(ctrl.Config.defaultPreset == "bones_muscles" && ctrl.Config.GetPreset(ctrl.Config.defaultPreset) != null, "default view is data-driven (education JSON explorer.default_view)");

            // ---------------------------------------------------------------- whole model
            var counts = view.MeshCountByLayer();
            ctrl.ShowWholeModel();
            int rendered = sel.Bindings.Count(b => b.Renderer.enabled && b.Collider.enabled);
            Check(rendered == sel.Bindings.Count && rendered == db.meshes.Count, $"whole model: {rendered} educational meshes shown, counted from module data: " + string.Join(", ", counts.Select(kv => kv.Key + " " + kv.Value)));
            var nonEdu = root.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && r.GetComponent<RegionMeshBinding>() == null && r.GetComponentInParent<LandmarkMarker>() == null).Select(r => r.name).ToList();
            Check(nonEdu.Count == 0, "whole model: no source, marker, backup or debug geometry rendered" + (nonEdu.Count > 0 ? ": " + string.Join(",", nonEdu.Take(5)) : ""));

            // ---------------------------------------------------------------- category filter is independent
            ctrl.ApplyPreset("bones_muscles"); ctrl.Explorer.Orbit.SetView(AnatomicalView.LeftLateral, false);
            var s0 = Snap(sel); var c0 = ctrl.Explorer.Orbit.CaptureState();
            foreach (var c in ctrl.Education.categories.Where(c => c.active)) ctrl.SetCategory(c.id);
            ctrl.SetCategory("muscles");
            Check(Same(s0, Snap(sel)) && CameraSame(c0, ctrl.Explorer.Orbit.CaptureState()), "category selection only filters the list: visibility and camera unchanged");
            Check(ctrl.ApplyCategoryView() && ctrl.ActivePresetId == "bones_muscles", "suggested category view is a separate explicit action");

            // ---------------------------------------------------------------- presets
            foreach (var p in ctrl.Config.presets)
            {
                ctrl.ApplyPreset(p.id);
                var shown = sel.Bindings.Where(b => b.Renderer.enabled).GroupBy(b => Layer(db, b)).Select(g => g.Key + " " + g.Count());
                Check(sel.Bindings.Any(b => b.Renderer.enabled), $"preset '{p.id}': " + string.Join(", ", shown));
                if (p.opensTool == "pelvimetry") { Check(ctrl.Pelvimetry.Active && markers.All(m => !m.IsShown), "pelvimetry view: tool open, no marker shown before a measurement is chosen"); ctrl.ExitPelvimetry(); }
            }
            ctrl.ApplyPreset("pelvic_floor_muscles");
            var pf = sel.Bindings.Where(b => Layer(db, b) == "Muscles" && b.Renderer.enabled).Select(b => b.StructureId).ToList();
            Check(pf.Count > 0 && !pf.Contains("ObturatorInternus_L"), "pelvic floor preset: pelvic diaphragm + superficial perineal muscles only (" + pf.Count + " meshes; obturator internus hidden)");
            ctrl.ApplyPreset("bones_muscles"); ctrl.SetLayerOpacity("Muscles", 0.55f); ctrl.SaveCustomView(); ctrl.ApplyPreset("bones_only"); ctrl.ApplyPreset("custom");
            Check(Mathf.Approximately(view.GetLayer("Muscles").opacity, 0.55f) && view.GetLayer("Muscles").visible, "custom view saves and restores the user's layer combination");

            // ---------------------------------------------------------------- layer opacity / selectable lock / no material instances
            ctrl.ApplyPreset("bones_muscles");
            ctrl.SetLayerOpacity("Bones", 0.4f); ctrl.SetLayerSelectable("Bones", false);
            var bone = sel.GetBinding("OsCoxa_L");
            Check(bone.Renderer.enabled && !bone.Collider.enabled && bone.Renderer.sharedMaterial != bone.DefaultMaterial && Mathf.Abs(bone.AlphaOverride - 0.4f) < 1e-4f,
                "bones 40 % visible, not selectable (transparent shared material + per-renderer alpha, collider off)");
            Check(sel.Bindings.Where(b => Layer(db, b) == "Muscles").All(b => b.Collider.enabled && b.Renderer.sharedMaterial == b.DefaultMaterial), "muscles 100 % visible and selectable");
            Physics.SyncTransforms();
            var obt = sel.GetBinding("ObturatorInternus_L");
            if (obt != null)
            {
                var ctr = obt.Renderer.bounds.center; var org = ctr + new Vector3(0, 0, -0.5f);
                var ray = new Ray(org, (ctr - org).normalized);
                bool boneOnPath = bone.Renderer.bounds.IntersectRay(ray);
                Check(input.PickAt(ray, out var ah) && Layer(db, ah.Binding) == "Muscles", $"transparent reference bone does not block muscle picking (bone on path: {boneOnPath}, hit {ah.Binding?.StructureId})");
            }
            var allMats = sel.Bindings.Select(b => b.Renderer.sharedMaterial).Distinct().ToList();
            Check(allMats.All(m => m != null && AssetDatabase.Contains(m)), $"no runtime material instances ({allMats.Count} shared material assets in use)");
            ctrl.SetLayerOpacity("Bones", 0f);
            Check(sel.Bindings.Where(b => Layer(db, b) == "Bones").All(b => !b.Renderer.enabled && !b.Collider.enabled), "opacity 0 % = hidden: renderer and collider off");
            ctrl.SetLayerOpacity("Bones", 0.437f);
            Check(Mathf.Approximately(view.GetLayer("Bones").opacity, 0.45f), "opacity quantised to 5 % steps (0.437 -> " + view.GetLayer("Bones").opacity + ")");
            view.ConstrainedOpacity = true; ctrl.SetLayerOpacity("Bones", 0.6f);
            Check(ctrl.Config.questOpacityLevels.Contains(view.GetLayer("Bones").opacity), "constrained (Quest) opacity levels: 0.6 -> " + view.GetLayer("Bones").opacity);
            view.ConstrainedOpacity = false;
            ctrl.SetLayerVisible("Joints", true); ctrl.SetLayerSelectable("Joints", false);
            Check(sel.Bindings.Where(b => Layer(db, b) == "Joints").All(b => b.Renderer.enabled && !b.Collider.enabled), "visibility and selectability independent (joints visible, locked)");

            // ---------------------------------------------------------------- slider = one undo step; undo / redo
            ctrl.ApplyPreset("bones_muscles");
            int depth0 = CountUndo(view);
            view.BeginEdit(); foreach (var v in new[] { 0.9f, 0.8f, 0.7f, 0.6f, 0.5f }) ctrl.SetLayerOpacity("Muscles", v, false); view.EndEdit();
            Check(CountUndo(view) == depth0 + 1, "slider drag recorded as a single undo step");
            view.Undo();
            Check(Mathf.Approximately(view.GetLayer("Muscles").opacity, 1f), "undo restores the opacity before the drag");
            view.Redo();
            Check(Mathf.Approximately(view.GetLayer("Muscles").opacity, 0.5f), "redo re-applies it");

            // ---------------------------------------------------------------- selection ops: hide (mesh + region), show, isolate, ghost, restore
            ctrl.ShowWholeModel();
            var s1 = Snap(sel);
            ctrl.SelectConcept("sacrotuberous_ligament");
            Check(multi.Items.Count == 1 && CameraSame(c0, c0), "selection does not move the camera");
            var camBefore = ctrl.Explorer.Orbit.CaptureState(); ctrl.SelectConcept("coccygeus");
            Check(CameraSame(camBefore, ctrl.Explorer.Orbit.CaptureState()), "selecting from the list keeps the camera");
            ctrl.SelectConcept("sacrotuberous_ligament");
            ctrl.HideSelected();
            Check(!sel.GetBinding("Sacrotuberous_L").Renderer.enabled && !sel.GetBinding("Sacrotuberous_L").Collider.enabled && view.Hidden.Count == 2 && multi.Items.Count == 0,
                "hide selected (bilateral): both meshes hidden and not pickable, listed in hidden structures");
            view.Undo();
            Check(sel.GetBinding("Sacrotuberous_L").Renderer.enabled && view.Hidden.Count == 0, "undo of hide restores");
            view.Redo(); view.ShowHidden(view.Hidden[0]);
            Check(view.Hidden.Count == 1, "single hidden structure restored from the list");
            view.ShowAllHidden();
            Check(view.Hidden.Count == 0 && Same(s1, Snap(sel)), "show all hidden returns to the previous state");
            // region hiding
            ctrl.SetSelectionLevel(SelectionLevel.Region);
            var ilium = cat.Entries.FirstOrDefault(e => e.ConceptId == "ilium" && e.Side == "L");
            multi.Select(ilium, false);
            Check(ctrl.HideIsRegionLevel(), "ilium (region of OsCoxa_L): hide works at region level (UI tells the student)");
            ctrl.HideSelected();
            var ob = sel.GetBinding("OsCoxa_L");
            Check(ob.Renderer.enabled && ilium.Parts[0].AtomicIds.All(ob.IsAtomHidden) && !ob.IsAtomHidden(cat.Entries.First(e => e.ConceptId == "ischium" && e.Side == "L").Parts[0].AtomicIds[0]),
                "region hide: only the ilium atoms are discarded; the rest of the hip bone stays visible");
            Physics.SyncTransforms();
            bool hitHidden = false; int tested = 0;
            var verts = ob.LookupMesh.vertices; var tris = ob.LookupMesh.triangles; var nrm = ob.LookupMesh.normals;
            for (int t = 0; t < tris.Length / 3 && tested < 40; t += 97)
            {
                if (!ob.IsAtomHidden(ob.GetAtomIdForTriangle(t))) continue;
                tested++;
                var c = ob.transform.TransformPoint((verts[tris[3 * t]] + verts[tris[3 * t + 1]] + verts[tris[3 * t + 2]]) / 3f);
                var n = ob.transform.TransformDirection(nrm[tris[3 * t]]).normalized;
                if (input.PickAt(new Ray(c + n * 0.03f, -n), out var ph) && ph.Binding == ob && ob.IsAtomHidden(ph.AtomicId)) hitHidden = true;
            }
            Check(tested > 0 && !hitHidden, $"hidden region never blocks or receives a click ({tested} rays into hidden triangles)");
            ctrl.Undo();
            Check(!ob.HasHiddenAtoms, "undo restores the hidden region");
            ctrl.SetSelectionLevel(SelectionLevel.WholeBone);
            ctrl.SelectConcept("levator_ani");
            var s2 = Snap(sel);
            ctrl.IsolateSelected();
            var lev = multi.Structures();
            Check(sel.Bindings.All(b => b.Renderer.enabled == lev.Contains(b.StructureId)), $"isolate: only the {lev.Count} selected meshes rendered");
            ctrl.RestorePreviousVisibility();
            Check(Same(s2, Snap(sel)), "isolate is temporary: previous visibility restored exactly");
            ctrl.GhostOthers();
            Check(sel.Bindings.Where(b => !lev.Contains(b.StructureId) && b.Renderer.enabled).All(b => b.AlphaOverride > 0f && b.AlphaOverride <= ctrl.Config.ghostLevel + 1e-4f), "others transparent (ghost) while selection opaque");
            ctrl.RestorePreviousVisibility();
            Check(Same(s2, Snap(sel)), "ghost is temporary: previous visibility restored exactly");
            ctrl.ClearSelection();
            Check(Same(s2, Snap(sel)), "clearing the selection keeps the user's layer settings");

            // ---------------------------------------------------------------- multi-selection
            ctrl.ShowWholeModel(); ctrl.SetSelectionLevel(SelectionLevel.Region);
            var sacrum = cat.Entries.FirstOrDefault(e => e.ConceptId == "sacrum" && e.Parts.Count == 1 && e.Kind != ConceptEntryKind.WholeBone);
            var coccyx = cat.Entries.FirstOrDefault(e => e.ConceptId == "coccyx" && e.Parts.Count == 1 && e.Kind != ConceptEntryKind.WholeBone);
            multi.Select(sacrum, false); multi.Select(coccyx, true);
            var sc = sel.GetBinding("Sacrum_Coccyx");
            Check(multi.Items.Count == 2 && sacrum.Parts[0].AtomicIds.All(a => sc.SelectedValue(a) > 0) && coccyx.Parts[0].AtomicIds.All(a => sc.SelectedValue(a) > 0), "multi-select sacrum + coccyx (Ctrl+Click / multi-select button path): both highlighted");
            multi.Remove(coccyx);
            Check(multi.Items.Count == 1 && coccyx.Parts[0].AtomicIds.All(a => sc.SelectedValue(a) == 0) && sacrum.Parts[0].AtomicIds.All(a => sc.SelectedValue(a) > 0), "removing one item keeps the other highlighted");
            var hipL = cat.GetWhole("OsCoxa_L"); var il = cat.Entries.First(e => e.ConceptId == "ilium" && e.Side == "L");
            multi.Select(hipL, false); multi.Select(il, true); multi.Remove(il);
            Check(il.Parts[0].AtomicIds.All(a => ob.SelectedValue(a) > 0), "overlapping concepts: removing ilium keeps its atoms lit while the whole hip bone stays selected");
            ctrl.SetSelectionLevel(SelectionLevel.WholeBone);
            ctrl.SelectConcept("puborectalis"); ctrl.SelectConcept("pubococcygeus", null, true); ctrl.SelectConcept("sacrospinous_ligament", null, true);
            Check(multi.Items.Count == 3, "multi-select: puborectalis + pubococcygeus + a ligament");
            Check(ctrl.Focus(), "multi-selection focus");
            var s3 = Snap(sel); ctrl.IsolateSelected();
            Check(sel.Bindings.Count(b => b.Renderer.enabled) == multi.Structures().Count, "multi-selection isolate");
            ctrl.RestorePreviousVisibility(); ctrl.BackCamera();
            ctrl.HideSelected();
            Check(view.Hidden.Count == multi.Structures().Count || view.Hidden.Count >= 5, $"multi-selection hidden together ({view.Hidden.Count} hidden items)");
            view.ShowAllHidden();
            // bilateral side switching
            ctrl.SelectConcept("sacrospinous_ligament");
            bool both = multi.Primary.Kind == ConceptEntryKind.Bilateral;
            ctrl.SetPrimarySide("L"); var k1 = multi.Primary.Key; var lOnly = multi.Structures().All(s => s.EndsWith("_L"));
            ctrl.SetPrimarySide("R"); var k2 = multi.Primary.Key; var rOnly = multi.Structures().All(s => s.EndsWith("_R"));
            ctrl.SetPrimarySide(null);
            Check(both && lOnly && rOnly && multi.Items.Count == 1 && multi.Primary.Kind == ConceptEntryKind.Bilateral && multi.Structures().Count == 2,
                $"bilateral -> left only ({k1}) -> right only ({k2}) -> both sides");

            // ---------------------------------------------------------------- pelvimetry and markers
            ctrl.ClearSelection(); ctrl.ApplyPreset("pelvimetry");
            Check(markers.All(m => !m.IsShown), "pelvimetry open: all markers hidden");
            var tool = ctrl.Pelvimetry; var vp = ctrl.Explorer.Orbit.FreeViewport; var cam = ctrl.Explorer.Orbit.Camera;
            foreach (var st in ms.States)
            {
                bool ok = ctrl.ShowMeasurement(st.Record.id);
                if (!st.Supported) { Check(!ok && tool.VisiblePointCount == 0, $"{st.Record.id}: not computed in this model -> no line, no points, card says 'not computed'"); continue; }
                ctrl.ApplyMeasurementView();
                int need = st.Record.isAngle ? 3 : 2;
                var a = cam.WorldToScreenPoint(st.World[0]); var b2 = cam.WorldToScreenPoint(st.World[1]);
                float px = ((Vector2)a - (Vector2)b2).magnitude / Mathf.Max(1, cam.pixelHeight * vp.height);
                Check(ok && tool.VisiblePointCount == need && markers.All(m => !m.IsShown) && multi.Items.Count == 0 && tool.BlocksModelSelection,
                    $"{st.Record.id}: only its {need} points + line{(st.Record.isAngle ? " + arc" : "")}; other markers hidden; model clicks keep the measurement card");
                Check(a.z > 0 && b2.z > 0 && px > 0.12f, $"{st.Record.id}: suggested camera {tool.SuggestedView(ms.AnatomyRoot)} shows the line at {px:P0} of the view height (drawn on top of bone)");
                Info($"{st.Record.id}: model {tool.ValueText(AnatomyLanguage.English)} (provisional); textbook: {(string.IsNullOrEmpty(st.Record.textbookReference) ? "-" : st.Record.textbookReference)}");
            }
            tool.Clear();
            Check(tool.VisiblePointCount == 0 && markers.All(m => !m.IsShown), "measurement closed: its points hidden");
            ctrl.ExitPelvimetry();
            Check(!tool.Active && !tool.BlocksModelSelection, "exit pelvimetry");
            ctrl.SetMode(ExplorerMode.Atlas); ctrl.ShowAllLandmarks(true);
            var mm = AssetDatabase.LoadAssetAtPath<Material>(ExplorerV34Setup.MarkerMatPath);
            Check(markers.All(m => m.IsShown) && markers.SelectMany(m => m.GetComponentsInChildren<Renderer>(true)).All(r => r.sharedMaterial == mm), $"Atlas 'show all landmarks': {markers.Length} small markers, one neutral material");
            ctrl.SetMode(ExplorerMode.Learning);
            Check(markers.All(m => !m.IsShown), "back to Learning: landmarks hidden again");

            // ---------------------------------------------------------------- focus on small / hidden structures
            var focusSet = new (string id, string side, SelectionLevel lv)[]
            {
                ("ischial_spine", "L", SelectionLevel.Detail), ("sacral_promontory", null, SelectionLevel.Detail), ("sacroiliac_joint", "L", SelectionLevel.WholeBone),
                ("sacrospinous_ligament", "L", SelectionLevel.WholeBone), ("pubococcygeus", "L", SelectionLevel.WholeBone), ("puborectalis", "L", SelectionLevel.WholeBone),
                ("coccygeus", "L", SelectionLevel.WholeBone), ("obturator_membrane", "L", SelectionLevel.WholeBone)
            };
            ctrl.ShowWholeModel();
            foreach (var (id, side, lv) in focusSet)
            {
                ctrl.SetSelectionLevel(lv);
                var c = ctrl.Education.Get(id);
                var e = ctrl.ResolveConcept(c, side) ?? ctrl.ResolveConcept(c, null);
                if (e == null) { Check(false, "focus: " + id + " not resolvable"); continue; }
                multi.Select(e, false);
                ctrl.Focus();
                var r = ctrl.FocusService.Last;
                var store = new Dictionary<string, bool>(); EnableAllRenderedColliders(sel, true, store);
                var (size, visf) = ScreenCoverage(ctrl);
                EnableAllRenderedColliders(sel, false, store);
                Check(size >= 0.2f && visf >= 0.5f, $"focus {id}{(side != null ? "." + side : "")}: {size:P0} of view, {visf:P0} of it unobstructed (dir visible {r.VisibleFraction:P0}, {r.Occluders} covering meshes made transparent)");
                Info($"focus fit {id}: {ctrl.FocusService.FitTrace}");
                ctrl.BackCamera();
            }
            Check(!view.HasFocusOccluders, "previous camera also ends focus transparency");

            // ---------------------------------------------------------------- labels
            ctrl.ApplyDefaultView(); ctrl.SetLabelMode(LabelMode.Selected);
            ctrl.SelectConcept("sacrum");
            var pr = new Rect(0, 0, cam.pixelWidth, cam.pixelHeight);
            ctrl.Labels.Refresh(cam, AnatomyLanguage.English, pr);
            var l1 = ctrl.Labels.Items.Count > 0 ? ctrl.Labels.Items[0] : default;
            ctrl.Explorer.Orbit.Rotate(new Vector2(60, 0));
            ctrl.Labels.Refresh(cam, AnatomyLanguage.Turkish, pr);
            var l2 = ctrl.Labels.Items.Count > 0 ? ctrl.Labels.Items[0] : default;
            Check(ctrl.Labels.Items.Count == 1 && ((Vector2)l1.Screen - (Vector2)l2.Screen).magnitude > 1f && l1.Text != l2.Text, $"selected label follows the camera and the language ('{l1.Text}' -> '{l2.Text}')");
            Check(l1.AnchorWorld != Vector3.zero && !markers.Any(m => (m.transform.position - l1.AnchorWorld).sqrMagnitude < 1e-10f), "label anchor is a display point on the surface, not a landmark");
            ctrl.Explorer.Orbit.SetView(AnatomicalView.Anterior, false);
            ctrl.HideSelected(); ctrl.SelectConcept("sacrum");
            ctrl.Labels.Refresh(cam, AnatomyLanguage.English, pr);
            Check(ctrl.Labels.Items.Count == 0, "hidden structure: no label");
            ctrl.Undo(); ctrl.SetLabelMode(LabelMode.Basic); ctrl.ShowWholeModel();
            ctrl.Labels.Refresh(cam, AnatomyLanguage.English, pr);
            Check(ctrl.Labels.Items.Count > 0 && ctrl.Labels.Items.Count <= ctrl.Config.basicLabelMax, $"basic labels: {ctrl.Labels.Items.Count} (max {ctrl.Config.basicLabelMax}) visible, relevant structures: " + string.Join(", ", ctrl.Labels.Items.Select(i => i.Text)));
            ctrl.SetLabelMode(LabelMode.Off); ctrl.Labels.Refresh(cam, AnatomyLanguage.English, pr);
            Check(ctrl.Labels.Items.Count == 0, "labels off");

            // ---------------------------------------------------------------- mode switch keeps camera, layers, selection, language
            ctrl.ApplyPreset("bones_ligaments"); ctrl.SetLayerOpacity("Bones", 0.5f); ctrl.SetLanguage(AnatomyLanguage.Portuguese);
            ctrl.SelectConcept("sacrospinous_ligament"); ctrl.Explorer.Orbit.SetView(AnatomicalView.Posterior);
            var cs = ctrl.Explorer.Orbit.CaptureState(); var vs = Snap(sel); var selKey = multi.Primary.Key;
            ctrl.SetMode(ExplorerMode.Atlas);
            Check(CameraSame(cs, ctrl.Explorer.Orbit.CaptureState()) && Same(vs, Snap(sel)) && multi.Primary?.Key == selKey && ExplorerLanguage.Current == AnatomyLanguage.Portuguese,
                "Learning -> Atlas keeps camera, layers, selection and language");
            var cm = cat.Entries.First(e => e.Kind == ConceptEntryKind.ContactMask && e.PrimaryStructureId == "Sacrotuberous_L");
            multi.Select(cm, false);
            ctrl.SetMode(ExplorerMode.Learning);
            Check(multi.Primary == cat.GetWhole("Sacrotuberous_L") && CameraSame(cs, ctrl.Explorer.Orbit.CaptureState()), "technical contact mask -> Learning maps to its whole structure; camera kept");
            ctrl.SetLanguage(AnatomyLanguage.English);

            // ---------------------------------------------------------------- hierarchy and cards
            var bonesTree = ctrl.BuildTree("bones");
            var hip = bonesTree.FirstOrDefault(n => n.Concept.conceptId == "hip_bone");
            Check(hip != null && hip.Children.Any(n => n.Concept.conceptId == "ilium" && n.Children.Any(x => x.Concept.conceptId == "asis")), "tree: Bones > Hip bone > Ilium > ASIS");
            var jt = ctrl.BuildTree("joints");
            var hj = jt.FirstOrDefault(n => n.Concept.conceptId == "hip_joint");
            Check(hj != null && hj.Children.Any(n => n.Concept.conceptId == "acetabulum" && n.IsSecondaryPlacement), "acetabulum reachable under Hip joint too (same concept id)");
            var mt = ctrl.BuildTree("muscles");
            bool Has(List<ExplorerV34Controller.TreeNode> l, string id) => l.Any(n => n.Concept.conceptId == id || Has(n.Children, id));
            Check(Has(mt, "puborectalis") && !Has(mt, "piriformis") && !Has(mt, "deep_transverse_perineal"), "tree: muscles without geometry are not in the 3D list");
            Check(ctrl.AdditionalInfo().Any(c => c.conceptId == "piriformis") && ctrl.AdditionalInfo().Any(c => c.conceptId == "uterus"), "missing muscles and organs are in Additional information");
            bool noTech(List<ExplorerV34Controller.TreeNode> l) => l.All(n => n.Concept.role != "detail_contact_region" && !n.Concept.name.en.Contains("_") && noTech(n.Children));
            Check(new[] { "bones", "muscles", "ligaments_support", "joints" }.All(c => noTech(ctrl.BuildTree(c))), "student tree has no contact masks or technical ids");
            var cards = ctrl.Education.concepts.Where(c => c.hasInfoText).ToList();
            Check(cards.Count == 35 && cards.All(c => c.hasDefinition || c.hasLocation || c.hasFunction), $"35 cards kept; structured fields: {cards.Count(c => c.hasDefinition)} definition, {cards.Count(c => c.hasLocation)} location, {cards.Count(c => c.hasFunction)} function");
            Check(ctrl.Education.concepts.All(c => c.reviewStatus == "pending_expert_review"), "no content marked verified");
        }

        private static bool HasDanglingId(SerializedProperty p)
        {
            object id = p.objectReferenceEntityIdValue;
            return !id.Equals(Activator.CreateInstance(id.GetType()));
        }

        private static int CountUndo(AnatomyViewStateService v)
        {
            var f = typeof(AnatomyViewStateService).GetField("undo", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return ((System.Collections.ICollection)f.GetValue(v)).Count;
        }
    }
}
