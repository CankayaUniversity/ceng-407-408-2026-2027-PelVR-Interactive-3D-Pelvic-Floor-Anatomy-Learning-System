using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PelVR.Anatomy.Explorer.EditorTools
{
    /// <summary>
    /// V3.3 validation (edit mode) + Version 1/2/3 regression without rebuilding their assets.
    /// Batch: -executeMethod PelVR.Anatomy.Explorer.EditorTools.AtlasLearningValidation.BatchRunAll
    /// </summary>
    public static class AtlasLearningValidation
    {
        public const string ReportPath = "Library/PelVR_V3_3_Validation.txt";
        public const string ScreensFolder = "Library/PelVR_ScreensV3_3";
        public const string CompareFolder = "Library/PelVR_ScreensV3_vs_V3_3";
        public const string BuildFolder = "Builds/AnatomyExplorer_V3_3_local";
        private static StringBuilder rep;
        private static int fails;
        private static void Check(bool c, string m) { rep.AppendLine((c ? "OK    " : "FAIL  ") + m); if (!c) fails++; }
        private static void Info(string m) => rep.AppendLine("INFO  " + m);

        /// <summary>Regression of V1/V2/V3 (validation + screenshots, assets not rebuilt), then build + validate V3.3.</summary>
        public static void BatchRunAll()
        {
            if (!LocalAssetGuard.EnsureOrExit("Learning / Atlas explorer (V3.3)", LocalAssetGuard.LearningAtlas)) return;
            int code;
            var summary = new StringBuilder();
            try
            {
                int v1 = BoneExplorerValidation.Validate();
                BoneExplorerValidation.CaptureScreenshots();
                int v2 = BoneMuscleExplorerValidation.Validate("(V3.3 regression run: Version 2 assets not rebuilt)");
                BoneMuscleExplorerValidation.CaptureScreenshots();
                int v3 = SoftTissueExplorerValidation.Validate("(V3.3 regression run: Version 3 assets not rebuilt)");
                SoftTissueExplorerValidation.CaptureScreenshots();
                var log = new StringBuilder();
                AtlasLearningExplorerSetup.Create(log);
                int v33 = Validate(log.ToString());
                CaptureScreenshots();
                CaptureComparison();
                summary.AppendLine($"regression: V1 fails {v1}, V2 fails {v2}, V3 fails {v3}; V3.3 fails {v33}");
                code = (v1 == 0 && v2 == 0 && v3 == 0 && v33 == 0) ? 0 : 2;
            }
            catch (Exception e) { summary.AppendLine("EXCEPTION " + e); code = 3; }
            File.AppendAllText(ReportPath, "\n" + summary);
            EditorApplication.Exit(code);
        }

        /// <summary>V3.3 validation + screenshots only (after a BatchRunAll, e.g. when fixing V3.3).</summary>
        public static void BatchV33Only()
        {
            if (!LocalAssetGuard.EnsureOrExit("Learning / Atlas explorer (V3.3)", LocalAssetGuard.LearningAtlas)) return;
            int code;
            try
            {
                var log = new StringBuilder();
                AtlasLearningExplorerSetup.Create(log);
                int v33 = Validate(log.ToString());
                CaptureScreenshots();
                CaptureComparison();
                File.AppendAllText(ReportPath, $"\nV3.3 only run: fails {v33}\n");
                code = v33 == 0 ? 0 : 2;
            }
            catch (Exception e) { File.AppendAllText(ReportPath, "\nEXCEPTION " + e); code = 3; }
            EditorApplication.Exit(code);
        }

        public static void BatchBuildPlayer()
        {
            if (!LocalAssetGuard.EnsureOrExit("Learning / Atlas explorer (V3.3)", LocalAssetGuard.LearningAtlasScene)) return;
            int code;
            try
            {
                Directory.CreateDirectory(BuildFolder);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { AtlasLearningExplorerSetup.ScenePath },
                    locationPathName = BuildFolder + "/PelVR_AnatomyExplorer_V3_3.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                });
                File.WriteAllText("Library/PelVR_BuildReport_V3_3.txt", report.summary.result + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors + " time=" + report.summary.totalTime);
                code = report.summary.result == BuildResult.Succeeded ? 0 : 2;
            }
            catch (Exception e) { File.WriteAllText("Library/PelVR_BuildReport_V3_3.txt", "EXCEPTION " + e); code = 3; }
            EditorApplication.Exit(code);
        }

        [MenuItem("PelVR/Learning (V3.3)/3 - Validate V3.3")]
        public static void ValidateMenu()
        {
            if (!LocalAssetGuard.Ensure("Learning / Atlas explorer (V3.3)", LocalAssetGuard.LearningAtlasScene)) return;
            int f = Validate("(menu)");
            Debug.Log($"[PelVR V3.3] validation fails: {f}. Report: {ReportPath}");
        }

        private static bool IsBone(AnatomyConceptDatabase db, RegionMeshBinding b) => db.GetMesh(b.StructureId)?.layer == "Bones";

        public static int Validate(string setupLog)
        {
            rep = new StringBuilder(); fails = 0;
            rep.AppendLine("PelVR V3.3 (Learning + Atlas, SoftTissue_v1_1) validation  " + DateTime.Now + "  Unity " + Application.unityVersion);
            rep.AppendLine("--- setup log ---\n" + setupLog + "---");
            Check(!setupLog.Contains("FAIL"), "setup log has no FAIL lines");
            var edu = AssetDatabase.LoadAssetAtPath<AnatomyEducationCatalog>(EducationV1DataImporter.AssetPath);
            var db = AssetDatabase.LoadAssetAtPath<AnatomyConceptDatabase>(AtlasLearningExplorerSetup.DatabasePath);
            Check(edu != null && db != null, "education catalog and V3.3 database load");
            if (edu == null || db == null) { File.WriteAllText(ReportPath, rep.ToString()); return fails; }

            // ---------------------------------------------------------------- education data
            var ids = edu.categories.Select(c => c.id).ToArray();
            Check(ids.SequenceEqual(new[] { "bones", "joints", "muscles", "ligaments_support", "pelvimetry", "organs" }), "6 categories with stable ids: " + string.Join(", ", ids));
            Check(edu.categories.Where(c => c.id != "organs").All(c => c.active) && !edu.GetCategory("organs").active, "organs category present but inactive");
            Check(edu.concepts.All(c => c.reviewStatus == "pending_expert_review"), $"all {edu.concepts.Count} education concepts pending_expert_review (none verified)");
            var cards = edu.concepts.Where(c => c.hasInfoText).ToList();
            Check(cards.Count == 35, $"{cards.Count} info cards imported (expected 35)");
            Check(cards.All(c => c.sources.Length > 0 && c.infoText.Has(AnatomyLanguage.English) && c.infoText.Has(AnatomyLanguage.Turkish) && c.infoText.Has(AnatomyLanguage.Portuguese)),
                "every card has EN/TR/PT text and at least one source");
            var noLatin = cards.Where(c => !c.name.Has(AnatomyLanguage.Latin)).Select(c => c.conceptId).ToList();
            Check(cards.All(c => c.name.Has(AnatomyLanguage.English) && c.name.Has(AnatomyLanguage.Turkish) && c.name.Has(AnatomyLanguage.Portuguese)), "card concepts have EN/TR/PT names");
            Info("card concepts without a Latin name: " + (noLatin.Count == 0 ? "none" : string.Join(", ", noLatin)));
            Check(cards.All(c => !string.IsNullOrEmpty(c.coursePages) || c.sources.Any(s => s.StartsWith("COURSE"))), "every card has a course page reference");
            Check(edu.concepts.Where(c => !c.hasInfoText).All(c => c.infoStatus != "draft_from_sources"), "concepts without text fall back to 'no description' (not marked as drafted)");
            foreach (var id in new[] { "iliolumbar_ligament", "anterior_sacroiliac_ligament", "arcuate_pubic_ligament", "pelvic_fascia_arch" })
                Check(edu.Get(id) != null && !edu.Get(id).hasInfoText, id + ": description left empty (no accessed source)");
            var om = edu.Get("obturator_membrane");
            Check(om != null && om.layer == "ConnectiveTissue" && om.category == "ligaments_support", "obturator_membrane: layer ConnectiveTissue, learning category ligaments_support");
            var studentItems = edu.concepts.Where(AnatomyEducationCatalog.IsLearningItem).ToList();
            Check(studentItems.All(c => c.role != "detail_contact_region" && !string.IsNullOrEmpty(c.name.en) && c.name.en != c.conceptId && !c.name.en.Contains("_")),
                $"{studentItems.Count} student list items: no contact masks, no technical ids as names");

            // ---------------------------------------------------------------- SoftTissue_v1_1 meshes
            var soft = db.meshes.Where(m => Array.IndexOf(SoftTissueExplorerSetup.Layers, m.layer) >= 0).ToList();
            var paths = new List<string>(AtlasLearningExplorerSetup.SharedFbx);
            if (AtlasLearningExplorerSetup.LicensePendingAvailable) paths.Add(AtlasLearningExplorerSetup.LicensePendingFbx);
            var models = paths.Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)).ToList();
            Check(models.All(m => m != null), "SoftTissue_v1_1 FBX imported: " + string.Join(", ", paths.Select(Path.GetFileName)));
            foreach (var p in paths)
            {
                var imp = AssetImporter.GetAtPath(p) as ModelImporter;
                Check(imp != null && BonesV1FbxPostprocessor.IsConfigured(imp), Path.GetFileName(p) + " (v1_1) import settings identical to bones");
                Check(File.Exists(p + ".meta"), Path.GetFileName(p) + " (v1_1) has .meta");
            }
            long tv = 0, tt = 0, mem = 0; int bad = 0;
            foreach (var m in soft)
            {
                Transform t = null; foreach (var go in models) { if (go == null) continue; t = BoneExplorerSetup.FindDeep(go.transform, m.meshObject); if (t != null) break; }
                var mesh = t != null && t.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                if (mesh == null) { Check(false, m.structureId + " missing in SoftTissue_v1_1"); continue; }
                var uv = new List<Vector2>(); mesh.GetUVs(2, uv); var tris = mesh.triangles;
                int inc = 0; var ids2 = new HashSet<int>();
                if (uv.Count == mesh.vertexCount)
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        int a = Mathf.RoundToInt(uv[tris[i]].x), b = Mathf.RoundToInt(uv[tris[i + 1]].x), c = Mathf.RoundToInt(uv[tris[i + 2]].x);
                        if (a != b || a != c) inc++; ids2.Add(a);
                    }
                var exp = new HashSet<int>(m.atoms.Select(a => a.id));
                tv += mesh.vertexCount; tt += tris.Length / 3; mem += Profiler.GetRuntimeMemorySizeLong(mesh);
                if (uv.Count != mesh.vertexCount || inc > 0 || !ids2.SetEquals(exp)) { bad++; Check(false, $"{m.structureId}: uv3 {uv.Count}/{mesh.vertexCount}, inconsistent {inc}, regions {ids2.Count}/{exp.Count}"); }
            }
            Check(soft.Count > 0 && bad == 0, $"{soft.Count} SoftTissue_v1_1 meshes: RegionID channel complete, per-triangle consistent, atom sets equal to SoftTissue_v1 data");
            Info($"SoftTissue_v1_1 totals: {tv} vertices, {tt} triangles, {mem / 1024} KB mesh memory (editor, Read/Write on)");

            // ---------------------------------------------------------------- scene
            var scene = EditorSceneManager.OpenScene(AtlasLearningExplorerSetup.ScenePath, OpenSceneMode.Single);
            Check(scene.IsValid(), "scene opens: " + AtlasLearningExplorerSetup.ScenePath);
            var explorer = UnityEngine.Object.FindAnyObjectByType<BoneAnatomyExplorer>();
            var mode = explorer.GetComponent<ExplorerModeController>();
            Check(mode != null && explorer.GetComponent<LearningModeUI>() != null && explorer.GetComponent<BoneExplorerUI>() != null, "ExplorerModeController + LearningModeUI + BoneExplorerUI (Atlas) present");
            var so = new SerializedObject(mode);
            Check(so.FindProperty("startMode").enumValueIndex == (int)ExplorerMode.Learning && so.FindProperty("startCategory").stringValue == "bones", "scene starts in Learning mode, category bones");
            var sel = explorer.Selection; sel.Initialize(); var cat = sel.Catalog; var vis = explorer.Visibility; var ms = explorer.Measurements;
            mode.Initialize();
            Check(sel.Bindings.All(b => b.InconsistentTriangles == 0 && b.NonIntegerValues == 0), $"{sel.Bindings.Count} region lookups consistent");
            var model = GameObject.Find("AnatomyDisplayRoot").transform.Find("PelVR_BoneMuscleSoftTissue");
            var roots = model.GetComponentsInChildren<Transform>(true).Where(t => t.name == "PelvisRoot").ToList();
            float md = 0; foreach (var r in roots) for (int i = 0; i < 16; i++) md = Mathf.Max(md, Mathf.Abs(roots[0].localToWorldMatrix[i] - r.localToWorldMatrix[i]));
            Check(roots.Count >= 4 && md < 1e-6f, $"{roots.Count} PelvisRoot transforms identical (max diff {md}): real-world scale and registration kept");
            bool musclesLoaded = db.HasLayer("Muscles");
            int missingIds = 0, checkedIds = 0;
            foreach (var c in edu.concepts.Where(c => c.InModel))
            {
                if (c.licenseStatus == "license_pending" && (!musclesLoaded && c.layer == "Muscles" || !AtlasLearningExplorerSetup.LicensePendingAvailable && c.layer != "Muscles")) continue;
                foreach (var k in c.selectionIds) { checkedIds++; if (mode.ResolveKey(k) == null) { missingIds++; if (missingIds < 15) Info("selection id not in catalog: " + c.conceptId + " -> " + k); } }
            }
            Check(missingIds == 0, $"{checkedIds} education selection ids resolve in the V3.3 catalog");

            // ---------------------------------------------------------------- Learning: start state
            mode.SetMode(ExplorerMode.Learning);
            Check(mode.Mode == ExplorerMode.Learning && mode.Category == "bones" && sel.Level == SelectionLevel.WholeBone, "Learning start: category bones, whole-structure level");
            Check(sel.Bindings.All(b => IsBone(db, b) ? b.Renderer.enabled && b.Collider.enabled && !vis.IsReference(b.StructureId) : !b.Renderer.enabled && !b.Collider.enabled),
                "Learning start: only bones visible and pickable");
            Check(!mode.SetCategory("organs") && mode.Category == "bones", "organs category refused (passive), view unchanged");

            // ---------------------------------------------------------------- Learning: categories
            foreach (var c in edu.categories.Where(c => c.active))
            {
                Check(mode.SetCategory(c.id) && mode.Category == c.id, $"SetCategory({c.id})");
                var selectable = new HashSet<string>(mode.SelectableStructures);
                int refs = 0, refColliderOn = 0, hiddenPickable = 0, refNotGhost = 0, wrongLayerPickable = 0;
                foreach (var b in sel.Bindings)
                {
                    var layer = db.GetMesh(b.StructureId)?.layer;
                    if (vis.IsReference(b.StructureId))
                    {
                        refs++;
                        if (b.Collider != null && b.Collider.enabled) refColliderOn++;
                        if (!b.Renderer.enabled || b.Renderer.sharedMaterial == b.DefaultMaterial) refNotGhost++;
                    }
                    else if (!vis.IsVisible(b.StructureId) && b.Collider != null && b.Collider.enabled) hiddenPickable++;
                    if (b.Collider.enabled && Array.IndexOf(c.selectableLayers, layer) < 0) wrongLayerPickable++;
                }
                bool layerPresent = c.selectableLayers.Any(l => db.HasLayer(l));
                Check(refColliderOn == 0 && hiddenPickable == 0 && refNotGhost == 0 && wrongLayerPickable == 0 && (!layerPresent || selectable.Count > 0),
                    $"{c.id}: {selectable.Count} selectable meshes, {refs} reference meshes transparent + not pickable, no other layer pickable");
                Check(ms.LandmarksVisible == c.showLandmarks, $"{c.id}: landmarks {(c.showLandmarks ? "shown" : "hidden")}");
                var first = edu.InCategory(c.id).FirstOrDefault(x => x.InModel && x.selectionIds.Any(k => mode.ResolveKey(k) != null && sel.StructuresOf(mode.ResolveKey(k)).All(selectable.Contains)));
                if (c.id == "pelvimetry")
                {
                    // pelvimetry items are measurements/landmarks (model data); its pickable meshes are the bones
                    first = null;
                    var w0 = cat.GetWhole("OsCoxa_L");
                    Physics.SyncTransforms();
                    Check(w0 != null && BoneExplorerValidation.RayIntoConcept(sel, w0, out _, out _), "pelvimetry: ray picks OsCoxa_L (bones stay selectable)");
                }
                else if (first != null)
                {
                    var entry = first.selectionIds.Select(k => mode.ResolveKey(k)).First(e => e != null && sel.StructuresOf(e).All(selectable.Contains));
                    var whole = cat.GetWhole(sel.StructuresOf(entry).First());
                    Physics.SyncTransforms();
                    bool hitOk = whole != null && BoneExplorerValidation.RayIntoConcept(sel, whole, out _, out _);
                    Check(hitOk, $"{c.id}: ray picks {whole?.Key}");
                    Check(mode.SelectConcept(first.conceptId) && sel.Selected != null && mode.SelectedConcept != null, $"{c.id}: SelectConcept({first.conceptId}) -> {sel.Selected?.Key}");
                }
                else if (layerPresent && c.id != "pelvimetry") Check(false, $"{c.id}: no selectable in-model concept found");
                else Info($"{c.id}: layer geometry not present in this project state");
            }

            // reference bones do not block picking (ray path crosses a bone's bounds first)
            void PassThrough(string category, string structureId, Vector3 fromDir)
            {
                mode.SetCategory(category);
                var b = sel.GetBinding(structureId);
                if (b == null) { Info($"{category}: {structureId} not present"); return; }
                Physics.SyncTransforms();
                var center = b.Renderer.bounds.center;
                var origin = center + fromDir * 0.5f;
                var ray = new Ray(origin, (center - origin).normalized);
                var boneOnPath = sel.Bindings.Where(x => IsBone(db, x) && x.Renderer.bounds.IntersectRay(ray, out float d) && d < 0.5f).Select(x => x.StructureId).ToList();
                bool hit = Physics.Raycast(ray, out var rh, 1f) && sel.TryResolveHit(rh, out var ah) && !IsBone(db, ah.Binding);
                Check(hit, $"{category}: ray to {structureId} reaches soft tissue (reference bones on path: {string.Join(", ", boneOnPath)})");
            }
            PassThrough("ligaments_support", "AnteriorSacroiliac_L", new Vector3(0, 0, -1));
            PassThrough("ligaments_support", "Sacrospinous_L", new Vector3(0, 0, 1));
            PassThrough("muscles", "ObturatorInternus_L", new Vector3(0, 0, -1));
            PassThrough("muscles", "Iliococcygeus_L", new Vector3(0, 1, 0));
            PassThrough("joints", "SacroiliacJoint_L", new Vector3(0, 0, -1));

            // missing structures: information only, no 3D selection
            foreach (var id in new[] { "piriformis", "obturator_fascia", "uterosacral_ligament", "uterus" })
            {
                var c = edu.Get(id);
                if (c == null) { Info(id + " not in catalog"); continue; }
                bool r = mode.SelectConcept(id);
                Check(!r && sel.Selected == null && mode.InfoOnlyConcept == c && sel.Bindings.All(b => !b.IsHighlighted), $"missing '{id}': info only, no selection, no highlight");
            }
            // pelvimetry: measurement drawn, value text available
            mode.SetCategory("pelvimetry");
            bool drew = mode.SelectConcept("interspinous_diameter");
            var desc = mode.DescribeMeasurement("interspinous_diameter");
            Check(drew && ms.States.Count(s => s.Visible) == 1 && !string.IsNullOrEmpty(desc), "pelvimetry: interspinous diameter drawn: " + desc);
            mode.SetCategory("bones");
            Check(ms.States.All(s => !s.Visible), "leaving pelvimetry hides measurements");

            // selection levels on a bone (whole / region / detail)
            mode.SetCategory("bones");
            var spine = cat.Entries.FirstOrDefault(e => e.ConceptId == "ischial_spine" && e.Side == "L");
            if (spine != null && BoneExplorerValidation.RayIntoConcept(sel, spine, out _, out var sh))
            {
                var w = sel.ResolveConcept(sh, SelectionLevel.WholeBone);
                var rg = sel.ResolveConcept(sh, SelectionLevel.Region);
                var dt = sel.ResolveConcept(sh, SelectionLevel.Detail);
                Check(w != null && w.Kind == ConceptEntryKind.WholeBone && rg != null && rg != w && dt != null && dt.ConceptId == "ischial_spine",
                    $"levels at left ischial spine: whole={w?.Key}, region={rg?.Key}, detail={dt?.Key}");
                foreach (var lv in new[] { SelectionLevel.WholeBone, SelectionLevel.Region, SelectionLevel.Detail })
                {
                    mode.SetSelectionLevel(lv);
                    Physics.SyncTransforms();
                    if (Physics.Raycast(sh.Point + (sh.Point - sel.GetBinding("OsCoxa_L").Renderer.bounds.center).normalized * 0.02f,
                        (sel.GetBinding("OsCoxa_L").Renderer.bounds.center - sh.Point).normalized, out var rh2, 0.05f))
                    {
                        sel.SelectAtHit(rh2);
                        var info = mode.SelectedConcept;
                        Info($"level {lv}: click selects {sel.Selected?.Key} -> education concept {info?.conceptId ?? "(none)"}");
                    }
                }
                mode.SetSelectionLevel(SelectionLevel.WholeBone);
            }
            else Check(false, "left ischial spine region found for the level test");

            // related concepts clickable
            var related = mode.GetRelatedConcepts("sacrotuberous_ligament");
            Check(related.Count > 0 && related.All(AnatomyEducationCatalog.IsLearningItem), "related(sacrotuberous_ligament): " + string.Join(", ", related.Select(r => r.conceptId)));
            if (related.Count > 0)
            {
                foreach (var r0 in related.Where(r => r.InModel))
                {
                    mode.SetCategory("ligaments_support"); mode.SelectConcept("sacrotuberous_ligament");
                    bool ok = mode.SelectConcept(r0.conceptId) && sel.Selected != null && sel.StructuresOf(sel.Selected).Any(st => sel.GetBinding(st).Collider.enabled)
                              && sel.StructuresOf(sel.Selected).All(st => sel.GetBinding(st).Renderer.enabled && sel.GetBinding(st).IsHighlighted);
                    Check(ok, $"clicking related '{r0.conceptId}' selects it in 3D ({sel.Selected?.Key}, category {mode.Category})");
                }
            }

            // search and language
            var searches = new (string q, string expect)[]
            {
                ("sakrotüberöz", "sacrotuberous_ligament"), ("SAKROTUBEROZ", "sacrotuberous_ligament"), ("ligamento sacrotuberal", "sacrotuberous_ligament"),
                ("ilíaco", "hip_bone"), ("İLİUM", "ilium"), ("ılium", "ilium"), ("levator ani", "levator_ani"), ("Musculus coccygeus", "coccygeus"),
                ("membrana do períneo", "perineal_membrane"), ("interspinous", "interspinous_diameter")
            };
            foreach (var (q, expect) in searches)
            {
                var r = mode.Search(q);
                Check(r.Any(x => x.conceptId == expect), $"search '{q}' -> {expect} ({r.Count} results)");
            }
            bool langEvent = false; mode.LanguageChanged += _ => langEvent = true;
            foreach (AnatomyLanguage l in Enum.GetValues(typeof(AnatomyLanguage))) mode.SetLanguage(l);
            Check(langEvent, "SetLanguage cycles EN/TR/PT/LA and raises LanguageChanged");
            mode.SetLanguage(AnatomyLanguage.English);

            // ---------------------------------------------------------------- Atlas: Version 3 features
            mode.SetCategory("ligaments_support");
            mode.SetMode(ExplorerMode.Atlas);
            Check(sel.Bindings.All(b => vis.IsVisible(b.StructureId) && !vis.IsReference(b.StructureId) && b.Collider.enabled && b.Renderer.enabled && b.Renderer.sharedMaterial == b.DefaultMaterial)
                  && sel.Level == SelectionLevel.Region && !vis.GhostMode && !ms.LandmarksVisible && ms.States.All(s => !s.Visible) && sel.Bindings.All(b => !b.IsHighlighted),
                "Atlas after Learning: all meshes visible, opaque, pickable; region level; no ghost, measurement, landmark or highlight left over");
            var layers = db.meshes.Select(m => m.layer).Distinct().ToList();
            Check(layers.Contains("Bones") && layers.Contains("Ligaments") && layers.Contains("Joints") && layers.Contains("ConnectiveTissue") && (layers.Contains("Muscles") || !musclesLoaded),
                "Atlas layers: " + string.Join(", ", layers));
            int regions = cat.Entries.Count(e => e.Kind == ConceptEntryKind.Region), groups = cat.Entries.Count(e => e.Kind == ConceptEntryKind.Group || e.Kind == ConceptEntryKind.JointGroup),
                bil = cat.Entries.Count(e => e.Kind == ConceptEntryKind.Bilateral), contacts = cat.Entries.Count(e => e.Kind == ConceptEntryKind.ContactMask),
                lms = cat.Entries.Count(e => e.Kind == ConceptEntryKind.Landmark), wholes = cat.Entries.Count(e => e.Kind == ConceptEntryKind.WholeBone);
            Check(wholes == sel.Bindings.Count && regions > 0 && groups > 0 && bil > 0 && contacts > 0 && lms > 0,
                $"Atlas catalog: {wholes} whole structures, {regions} regions, {groups} groups, {bil} bilateral, {contacts} contact masks, {lms} landmarks");
            foreach (var key in new[] { "bilateral:sacrotuberous_ligament", "group:sacroiliac_and_sacropelvic_ligaments", "group:pubic_symphysis_complex" })
            {
                var e = cat.Get(key); sel.Select(e);
                Check(e != null && sel.Selected == e && sel.StructuresOf(e).All(s => sel.GetBinding(s).IsHighlighted), $"Atlas select {key}: highlighted on {sel.StructuresOf(e).Count} meshes");
            }
            var cm = cat.Entries.First(e => e.Kind == ConceptEntryKind.ContactMask);
            sel.Select(cm); Check(sel.GetBinding(sel.StructuresOf(cm).First()).IsHighlighted, "Atlas contact mask selectable: " + cm.Key);
            int supported = ms.States.Count(s => s.Supported);
            foreach (var s in ms.States) ms.SetVisible(s, true);
            Check(supported > 0 && ms.States.Count(s => s.Visible) == supported, $"Atlas measurements: {supported}/{ms.States.Count} computable and drawn");
            ms.SetLandmarksVisible(true); Check(ms.LandmarksVisible, "Atlas landmarks shown");
            ms.HideAll();
            var focus = cat.GetWhole("Sacrotuberous_L"); sel.Select(focus);
            Check(sel.TryGetBounds(focus, out _), "Atlas focus bounds");
            vis.SetGhost(true);
            Check(sel.Bindings.Where(b => b.StructureId != "Sacrotuberous_L").All(b => b.Renderer.sharedMaterial != b.DefaultMaterial), "Atlas ghost: non-selected meshes transparent");
            vis.SetGhost(false);
            explorer.IsolateSelection();
            Check(sel.Bindings.All(b => (b.StructureId == "Sacrotuberous_L") == (b.Renderer.enabled && b.Collider.enabled)), "Atlas isolate: only the selection visible and pickable");
            vis.ShowAll(); vis.SetVisible("OsCoxa_L", false);
            Check(!sel.GetBinding("OsCoxa_L").Collider.enabled, "Atlas hide: hidden mesh not pickable");
            vis.SetLayerVisible("Ligaments", false);
            Check(sel.Bindings.Where(b => db.GetMesh(b.StructureId).layer == "Ligaments").All(b => !b.Renderer.enabled && !b.Collider.enabled), "Atlas layer toggle hides ligaments");
            vis.SetGhost(true);
            mode.SetMode(ExplorerMode.Learning);
            var lc = edu.GetCategory(mode.Category);
            var sel2 = new HashSet<string>(mode.SelectableStructures);
            var issues = sel.Bindings.Where(b =>
            {
                var layer = db.GetMesh(b.StructureId).layer;
                bool shouldShow = lc.visibleLayers.Contains(layer) || lc.referenceLayers.Contains(layer);
                bool pick = sel2.Contains(b.StructureId);
                return b.Renderer.enabled != shouldShow || b.Collider.enabled != pick || (shouldShow && !pick) != vis.IsReference(b.StructureId)
                       || (pick && b.Renderer.sharedMaterial != b.DefaultMaterial) || b.IsHighlighted;
            }).Select(b => b.StructureId).ToList();
            Check(!vis.GhostMode && sel.Selected == null && issues.Count == 0,
                $"Atlas (hidden/ghost/isolate/selection) -> Learning ({mode.Category}): visibility, colliders, materials, highlight consistent" + (issues.Count > 0 ? "; wrong: " + string.Join(", ", issues.Take(10)) : ""));
            mode.SetCategory("bones");
            Check(sel.Bindings.All(b => IsBone(db, b) ? b.Renderer.enabled && b.Collider.enabled : !b.Renderer.enabled && !b.Collider.enabled), "then Bones: only bones visible and pickable");
            mode.SetMode(ExplorerMode.Atlas);
            Check(sel.Bindings.All(b => b.Renderer.enabled && b.Collider.enabled && b.Renderer.sharedMaterial == b.DefaultMaterial), "Learning -> Atlas again: everything restored");
            var names = new[] { AnatomyLanguage.English, AnatomyLanguage.Turkish, AnatomyLanguage.Portuguese, AnatomyLanguage.Latin }.Select(l => cat.GetWhole("Sacrotuberous_L").GetName(l)).ToList();
            Check(names.Distinct().Count() >= 3, "4 languages: " + string.Join(" | ", names));

            // ---------------------------------------------------------------- double-sided surfaces
            var open = AtlasLearningExplorerSetup.OpenSurfaces();
            int ds = sel.Bindings.Count(b => b.DefaultMaterial != null && b.DefaultMaterial.HasProperty("_Cull") && Mathf.Approximately(b.DefaultMaterial.GetFloat("_Cull"), (float)CullMode.Off));
            Check(ds == sel.Bindings.Count(b => open.Contains(b.StructureId)), $"{ds} open soft-tissue surfaces double-sided; closed meshes single-sided");
            var boneMat = sel.GetBinding("OsCoxa_L").DefaultMaterial;
            Check(boneMat != null && Mathf.Approximately(boneMat.GetFloat("_Cull"), (float)CullMode.Back), "bone material keeps back-face culling (shader default)");

            // ---------------------------------------------------------------- performance (editor counts; frame time in player self-test)
            void Stats(string label)
            {
                int vr = 0, cols = 0, ghost = 0; long tris = 0, memv = 0;
                foreach (var b in sel.Bindings)
                {
                    if (b.Renderer.enabled) { vr++; tris += b.TriangleCount; memv += Profiler.GetRuntimeMemorySizeLong(b.GetComponent<MeshFilter>().sharedMesh); if (b.Renderer.sharedMaterial != b.DefaultMaterial) ghost++; }
                    if (b.Collider.enabled) cols++;
                }
                Info($"perf {label}: visible meshes {vr} ({ghost} transparent), triangles {tris}, active colliders {cols}, visible mesh memory {memv / 1024} KB (editor)");
            }
            mode.SetMode(ExplorerMode.Atlas); Stats("Atlas all");
            sel.Select(cat.GetWhole("Sacrotuberous_L")); vis.SetGhost(true); Stats("Atlas ghost"); vis.SetGhost(false);
            mode.SetMode(ExplorerMode.Learning);
            foreach (var c in edu.categories.Where(c => c.active)) { mode.SetCategory(c.id); Stats("Learning " + c.id); }

            File.WriteAllText(ReportPath, rep.ToString() + $"\nV3.3 fails: {fails}\n");
            EditorSceneManager.OpenScene(AtlasLearningExplorerSetup.ScenePath, OpenSceneMode.Single);
            return fails;
        }

        // ==================================================================== screenshots
        private const int W = 1920, H = 1080;

        private static void Render(Camera cam, RenderTexture rt, string path)
        {
            var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
        }

        public static void CaptureScreenshots()
        {
            Directory.CreateDirectory(ScreensFolder);
            EditorSceneManager.OpenScene(AtlasLearningExplorerSetup.ScenePath, OpenSceneMode.Single);
            var explorer = UnityEngine.Object.FindAnyObjectByType<BoneAnatomyExplorer>();
            var atlas = explorer.GetComponent<BoneExplorerUI>();
            var lui = explorer.GetComponent<LearningModeUI>();
            var mode = explorer.GetComponent<ExplorerModeController>();
            var sel = explorer.Selection; sel.Initialize(); explorer.Measurements.Initialize(); mode.Initialize();
            var cam = explorer.Orbit.Camera; var cat = sel.Catalog;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt; explorer.Orbit.ResetView();
            lui.Build(cam);
            void Shot(string file, AnatomicalView? view = null)
            {
                // editor capture renders the canvas through the camera: re-frame with a standard view so the focus zoom does not shift the UI
                explorer.Orbit.SetView(view ?? AnatomicalView.Anterior, false);
                if (mode.Mode == ExplorerMode.Learning) lui.ForceLayoutForCapture(); else atlas.ForceLayoutForCapture();
                Render(cam, rt, Path.Combine(ScreensFolder, file));
            }
            try
            {
                ExplorerLanguage.Current = AnatomyLanguage.English;
                mode.SetMode(ExplorerMode.Learning);
                Shot("01_learning_start_EN.png");
                mode.SetCategory("bones"); mode.SelectConcept("hip_bone", "L");
                Shot("02_bones_hip_bone_card_EN.png");
                mode.SetCategory("joints"); mode.SelectConcept("sacroiliac_joint");
                Shot("03_joints_sacroiliac_EN.png");
                mode.SetCategory("muscles"); mode.SelectConcept("levator_ani");
                Shot("04_muscles_levator_ani_card_EN.png", AnatomicalView.Superior);
                mode.SetCategory("ligaments_support"); mode.SelectConcept("sacrotuberous_ligament");
                Shot("05_ligaments_support_sacrotuberous_card_EN.png", AnatomicalView.Posterior);
                mode.SetCategory("pelvimetry"); mode.SelectConcept("interspinous_diameter");
                Shot("06_pelvimetry_interspinous_EN.png", AnatomicalView.Superior);
                mode.SetCategory("bones"); mode.SetSelectionLevel(SelectionLevel.Detail);
                var spine = cat.Entries.FirstOrDefault(e => e.ConceptId == "ischial_spine" && e.Side == "L");
                if (spine != null) sel.Select(spine);
                Shot("07_detail_ischial_spine_EN.png", AnatomicalView.Posterior);
                mode.SetSelectionLevel(SelectionLevel.WholeBone);
                ExplorerLanguage.Current = AnatomyLanguage.Turkish; mode.SetCategory("ligaments_support"); mode.SelectConcept("sacrospinous_ligament");
                Shot("08_TR_ligaments_sacrospinous.png", AnatomicalView.Posterior);
                ExplorerLanguage.Current = AnatomyLanguage.Portuguese; mode.SetCategory("muscles"); mode.SelectConcept("coccygeus");
                Shot("09_PT_muscles_coccygeus.png", AnatomicalView.Superior);
                ExplorerLanguage.Current = AnatomyLanguage.English; mode.SelectConcept("piriformis");
                Shot("10_missing_piriformis_info_only_EN.png");
                mode.SetMode(ExplorerMode.Atlas);
                Shot("11_atlas_full_anterior_EN.png");
                sel.Select(cat.GetWhole("Iliolumbar_L")); explorer.Visibility.SetGhost(true);
                Shot("12_atlas_ghost_iliolumbar_EN.png");
                explorer.Visibility.SetGhost(false); sel.Clear();
            }
            finally
            {
                lui.Teardown(); atlas.Teardown(); cam.targetTexture = null; rt.Release(); ExplorerLanguage.Current = AnatomyLanguage.English;
                EditorSceneManager.OpenScene(AtlasLearningExplorerSetup.ScenePath, OpenSceneMode.Single);
            }
        }

        /// <summary>V3 vs V3.3 Atlas, same camera and UI, six views, nothing selected.</summary>
        public static void CaptureComparison()
        {
            Directory.CreateDirectory(CompareFolder);
            var views = new[] { AnatomicalView.Anterior, AnatomicalView.Posterior, AnatomicalView.Superior, AnatomicalView.Inferior, AnatomicalView.LeftLateral, AnatomicalView.RightLateral };
            foreach (var (scenePath, tag) in new[] { (SoftTissueExplorerSetup.ScenePath, "V3"), (AtlasLearningExplorerSetup.ScenePath, "V3_3") })
            {
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                var explorer = UnityEngine.Object.FindAnyObjectByType<BoneAnatomyExplorer>();
                var atlas = explorer.GetComponent<BoneExplorerUI>();
                var mode = explorer.GetComponent<ExplorerModeController>();
                var sel = explorer.Selection; sel.Initialize(); explorer.Measurements.Initialize();
                var cam = explorer.Orbit.Camera;
                var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
                cam.targetTexture = rt; explorer.Orbit.ResetView();
                try
                {
                    if (mode != null) { mode.Initialize(); mode.SetMode(ExplorerMode.Atlas); }
                    atlas.Build(cam);   // last: its viewport refit defines the framing, identical for V3 and V3.3
                    foreach (var v in views)
                    {
                        explorer.Orbit.SetView(v, false);
                        atlas.ForceLayoutForCapture();
                        Render(cam, rt, Path.Combine(CompareFolder, $"{tag}_{v}.png"));
                    }
                }
                finally { atlas.Teardown(); cam.targetTexture = null; rt.Release(); }
            }
            EditorSceneManager.OpenScene(AtlasLearningExplorerSetup.ScenePath, OpenSceneMode.Single);
        }
    }
}
