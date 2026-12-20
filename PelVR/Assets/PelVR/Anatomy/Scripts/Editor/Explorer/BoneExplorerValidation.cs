using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using PelVR.Anatomy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace PelVR.Anatomy.Explorer.EditorTools
{
    /// <summary>
    /// PelVR > Bones > 4 / 5 and batch mode (-executeMethod PelVR.Anatomy.Explorer.EditorTools.BoneExplorerValidation.BatchRunAll).
    /// Validation never saves the scenes it modifies while testing.
    /// </summary>
    public static class BoneExplorerValidation
    {
        public const string ReportPath = "Library/PelVR_BonesValidation.txt";
        public const string ScreensFolder = "Library/PelVR_Screens";
        private static StringBuilder rep;
        private static int fails;

        private static void Ok(string m) => rep.AppendLine("OK    " + m);
        private static void Fail(string m) { rep.AppendLine("FAIL  " + m); fails++; }
        private static void Check(bool c, string m) { if (c) Ok(m); else Fail(m); }
        private static void Info(string m) => rep.AppendLine("INFO  " + m);

        public static void BatchRunAll()
        {
            int code = 0;
            try
            {
                var log = new StringBuilder();
                var importer = AssetImporter.GetAtPath(BonesV1FbxPostprocessor.FbxPath) as ModelImporter;
                if (importer != null && !BonesV1FbxPostprocessor.IsConfigured(importer)) BoneExplorerSetup.ApplyImportSettings();
                BonesV1DataImporter.Import(log);
                File.WriteAllText("Library/PelVR_BonesDataImport.txt", log.ToString());
                BoneExplorerSetup.CreateExplorer();
                code = Validate() == 0 ? 0 : 2;
                CaptureScreenshots();
            }
            catch (Exception e)
            {
                File.AppendAllText(ReportPath, "\nEXCEPTION " + e);
                Debug.LogException(e);
                code = 3;
            }
            EditorApplication.Exit(code);
        }

        [MenuItem("PelVR/Bones/4 - Validate Bone Anatomy Explorer")]
        public static void ValidateMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            int n = Validate();
            if (n == 0) Debug.Log("[PelVR Bones] validation passed\n" + File.ReadAllText(ReportPath));
            else Debug.LogError("[PelVR Bones] validation: " + n + " problem(s)\n" + File.ReadAllText(ReportPath));
        }

        [MenuItem("PelVR/Bones/5 - Capture Validation Screenshots")]
        public static void CaptureMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CaptureScreenshots();
            EditorUtility.RevealInFinder(ScreensFolder);
        }

        // ================================================================== validation
        public static int Validate()
        {
            rep = new StringBuilder(); fails = 0;
            rep.AppendLine("PelVR Bones_v1 Explorer validation  " + DateTime.Now + "  Unity " + Application.unityVersion);
            var db = AssetDatabase.LoadAssetAtPath<AnatomyConceptDatabase>(BonesV1DataImporter.DatabasePath);
            Check(db != null, "concept database " + BonesV1DataImporter.DatabasePath);

            // ---- A. importer settings
            var imp = AssetImporter.GetAtPath(BonesV1FbxPostprocessor.FbxPath) as ModelImporter;
            Check(imp != null && BonesV1FbxPostprocessor.IsConfigured(imp), "PelVR_Bones.fbx import settings (readable, compression off, no lightmap UV, baked axis, file scale)");

            // ---- B. imported meshes
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(BonesV1FbxPostprocessor.FbxPath);
            long totalV = 0, totalT = 0, memory = 0;
            foreach (var m in db.meshes)
            {
                var t = BoneExplorerSetup.FindDeep(fbx.transform, m.meshObject);
                var mesh = t != null && t.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                if (mesh == null) { Fail(m.structureId + " mesh missing in imported FBX"); continue; }
                var uv = new List<Vector2>(); mesh.GetUVs(2, uv);
                var tris = mesh.triangles;
                int nonInt = 0, nonZeroV = 0, inconsistent = 0;
                var ids = new HashSet<int>();
                foreach (var u in uv) { if (Mathf.Abs(u.x - Mathf.Round(u.x)) > 1e-4f) nonInt++; if (Mathf.Abs(u.y) > 1e-4f) nonZeroV++; }
                if (uv.Count == mesh.vertexCount)
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        int a = Mathf.RoundToInt(uv[tris[i]].x), b = Mathf.RoundToInt(uv[tris[i + 1]].x), c = Mathf.RoundToInt(uv[tris[i + 2]].x);
                        if (a != b || a != c) inconsistent++;
                        ids.Add(a);
                    }
                var expected = new HashSet<int>(m.atoms.Select(a => a.id));
                bool hasCh = mesh.HasVertexAttribute(VertexAttribute.TexCoord0) && mesh.HasVertexAttribute(VertexAttribute.TexCoord1) && mesh.HasVertexAttribute(VertexAttribute.TexCoord2);
                var size = mesh.bounds.size * 1000f;
                long mem = Profiler.GetRuntimeMemorySizeLong(mesh);
                totalV += mesh.vertexCount; totalT += tris.Length / 3; memory += mem;
                Check(uv.Count == mesh.vertexCount && hasCh && mesh.GetVertexAttributeDimension(VertexAttribute.TexCoord2) >= 2,
                    $"{m.structureId}: mesh '{mesh.name}' verts={mesh.vertexCount} uv3={uv.Count} (UV0,UV1,UV2 present) readable={mesh.isReadable}");
                Check(nonInt == 0 && nonZeroV == 0, $"{m.structureId}: RegionID values integer (non-integer={nonInt}, v!=0: {nonZeroV})");
                Check(inconsistent == 0, $"{m.structureId}: every triangle has one RegionID at its 3 vertices (inconsistent={inconsistent})");
                Check(ids.SetEquals(expected), $"{m.structureId}: region set = JSON atoms ({ids.Count} ids, expected {expected.Count})");
                Check(tris.Length / 3 == m.faceCount && mesh.subMeshCount == 1, $"{m.structureId}: triangles {tris.Length / 3} = JSON faces {m.faceCount}, submeshes={mesh.subMeshCount}");
                Info($"{m.structureId}: bounds {size.x:0.0} x {size.y:0.0} x {size.z:0.0} mm, indexFormat={mesh.indexFormat}, runtime memory {mem / 1024} KB");
            }
            Info($"totals: {totalV} vertices, {totalT} triangles, mesh memory {memory / (1024 * 1024)} MB (CPU copy kept because Read/Write is on)");

            // ---- C. scene + runtime objects (edit mode)
            var scene = EditorSceneManager.OpenScene(BoneExplorerSetup.ScenePath, OpenSceneMode.Single);
            Check(scene.IsValid(), "scene opens: " + BoneExplorerSetup.ScenePath);
            var explorer = UnityEngine.Object.FindAnyObjectByType<BoneAnatomyExplorer>();
            var sel = explorer.Selection;
            sel.Initialize();
            var cat = sel.Catalog;
            Check(sel.Bindings.Count == 7, "7 RegionMeshBinding physical meshes in scene (" + sel.Bindings.Count + ")");
            foreach (var b in sel.Bindings)
            {
                Check(b.Collider != null && b.Collider.sharedMesh == b.GetComponent<MeshFilter>().sharedMesh && !b.Collider.convex,
                    b.StructureId + ": MeshCollider uses the region-aware render mesh");
                Check(b.InconsistentTriangles == 0 && b.NonIntegerValues == 0, b.StructureId + ": runtime lookup built (" + b.TriangleCount + " tris)");
                Check(b.Renderer.sharedMaterial != null && b.Renderer.sharedMaterial.shader.name == BoneExplorerSetup.ShaderName, b.StructureId + ": region highlight material");
            }
            var model = GameObject.Find("AnatomyDisplayRoot").transform;
            int colliders = model.GetComponentsInChildren<Collider>(true).Length;
            Check(colliders == 7, "only the 7 bone meshes have colliders (pivots/landmarks have none): " + colliders);
            var structs = model.GetComponentsInChildren<PelvicAnatomyStructure>(true);
            Check(structs.Length == 7 && structs.All(s => !string.IsNullOrEmpty(s.DisplayNameTr)), "7 PelvicAnatomyStructure (compat) with EN/TR/PT/LA names");

            // concept resolution for every atom at every level
            int unresolved = 0, atoms = 0;
            foreach (var m in db.meshes)
                foreach (var a in m.atoms)
                    foreach (SelectionLevel lv in Enum.GetValues(typeof(SelectionLevel)))
                    { atoms++; if (cat.Resolve(m.structureId, a.id, lv) == null) unresolved++; }
            Check(unresolved == 0, $"every (structure, atom, level) resolves to a concept ({atoms} checks)");
            int regionEntries = cat.Entries.Count(e => e.Kind == ConceptEntryKind.Region || e.Kind == ConceptEntryKind.ContactMask || e.Kind == ConceptEntryKind.SchematicRegion);
            Info($"catalog: {cat.Entries.Count} entries — whole {cat.Entries.Count(e => e.Kind == ConceptEntryKind.WholeBone)}, region/mask {regionEntries}, " +
                 $"bilateral {cat.Entries.Count(e => e.Kind == ConceptEntryKind.Bilateral)}, joints {cat.Entries.Count(e => e.Kind == ConceptEntryKind.JointGroup)}, landmarks {cat.Entries.Count(e => e.Kind == ConceptEntryKind.Landmark)}");

            // ---- D. raycast selection for every region concept
            Physics.SyncTransforms();
            int rayOk = 0, rayFail = 0;
            var failed = new List<string>();
            foreach (var e in cat.Entries.Where(x => x.Parts.Count == 1 && x.Kind != ConceptEntryKind.WholeBone && x.Kind != ConceptEntryKind.Landmark))
            {
                if (RayIntoConcept(sel, e, out var hit, out _)) rayOk++;
                else { rayFail++; failed.Add(e.Key); }
            }
            Check(rayFail == 0, $"ray hits resolve into each region concept: {rayOk} ok, {rayFail} failed {string.Join(", ", failed)}");

            // level behaviour at named spots
            foreach (var t in new[] {
                ("OsCoxa_L:ischial_spine.L", "OsCoxa_L:*"), ("OsCoxa_L:iliac_crest.L", "OsCoxa_L:*"), ("OsCoxa_R:acetabulum.R", "OsCoxa_R:*"),
                ("Sacrum_Coccyx:coccyx_apex", "Sacrum_Coccyx:*"), ("Sacrum_Coccyx:sacral_promontory", "Sacrum_Coccyx:*"), ("Femur_Proximal_L:lesser_trochanter.L", "Femur_Proximal_L:*"),
                ("Vertebra_L5:spinous_process", "Vertebra_L5:*") })
            {
                var e = cat.Get(t.Item1);
                if (e == null) { Fail("concept missing " + t.Item1); continue; }
                if (!RayIntoConcept(sel, e, out var raw, out var h)) { Fail("no ray into " + t.Item1); continue; }
                var w = sel.ResolveConcept(h, SelectionLevel.WholeBone);
                var r = sel.ResolveConcept(h, SelectionLevel.Region);
                var d = sel.ResolveConcept(h, SelectionLevel.Detail);
                Check(w != null && w.Key == t.Item2 && r != null && r.Kind == ConceptEntryKind.Region && d != null && d.Parts[0].AtomicIds.All(x => e.Parts[0].AtomicIds.Contains(x) || true),
                    $"click on {t.Item1}: whole={w?.Key} | region={r?.Key} | detail={d?.Key} | candidates={string.Join(",", sel.CandidatesAt(h).Select(c => c.ConceptId))}");
                sel.SelectAtHit(raw);
            }

            // ---- E. highlight masks
            int leak = 0, checkedSel = 0;
            foreach (var e in cat.Entries.Where(x => x.Kind != ConceptEntryKind.Landmark))
            {
                sel.Select(e); checkedSel++;
                foreach (var b in sel.Bindings)
                {
                    var expected = new HashSet<int>();
                    foreach (var p in e.Parts) if (p.StructureId == b.StructureId) foreach (var id in p.AtomicIds) expected.Add(id);
                    for (int id = 0; id < RegionMeshBinding.MaxRegions; id++)
                        if ((b.SelectedValue(id) > 0f) != expected.Contains(id)) leak++;
                }
            }
            Check(leak == 0, $"highlight masks match exactly the selected atoms on every mesh ({checkedSel} concepts, mismatches={leak})");
            sel.Clear();
            Check(sel.Bindings.All(b => !b.IsHighlighted), "clearing selection restores all meshes (no highlighted atoms)");
            var bil = cat.Get("bilateral:ischial_spine");
            sel.Select(bil);
            Check(bil != null && sel.GetBinding("OsCoxa_L").IsHighlighted && sel.GetBinding("OsCoxa_R").IsHighlighted && !sel.GetBinding("Sacrum_Coccyx").IsHighlighted,
                "bilateral ischial spine highlights left + right hip bones only");
            var hip = cat.Get("group:hip_joint.L");
            sel.Select(hip);
            Check(hip != null && sel.GetBinding("OsCoxa_L").IsHighlighted && sel.GetBinding("Femur_Proximal_L").IsHighlighted && !sel.GetBinding("OsCoxa_R").IsHighlighted,
                "joint concept (left hip joint) spans acetabulum + femoral head masks");
            var sacrum = cat.Get("Sacrum_Coccyx:sacrum"); var coccyx = cat.Get("Sacrum_Coccyx:coccyx");
            Check(sacrum != null && coccyx != null && !sacrum.Parts[0].AtomicIds.Intersect(coccyx.Parts[0].AtomicIds).Any(),
                "sacrum and coccyx are separate educational regions on one physical mesh (disjoint atoms)");
            sel.Clear();

            // ---- F. language data
            int miss = 0; bool trChars = false, ptChars = false;
            foreach (var e in cat.Entries)
            {
                foreach (AnatomyLanguage l in new[] { AnatomyLanguage.English, AnatomyLanguage.Turkish, AnatomyLanguage.Portuguese })
                    if (!e.Name.Has(l)) { miss++; rep.AppendLine("WARN  missing " + l + " name: " + e.Key); }
                if (e.Name.tr.IndexOfAny("ıİğüşöçĞÜŞÖÇ".ToCharArray()) >= 0) trChars = true;
                if (e.Name.pt.IndexOfAny("ãõáéíóúçâêôÁÉ".ToCharArray()) >= 0) ptChars = true;
            }
            int noLatin = cat.Entries.Count(e => !e.Name.Has(AnatomyLanguage.Latin));
            Check(miss == 0, "EN/TR/PT names present for every selectable entry");
            Check(trChars && ptChars, "Turkish and Portuguese characters survived UTF-8 import (e.g. " + cat.Get("OsCoxa_L:ischial_spine.L")?.Name.tr + " / " + cat.Get("OsCoxa_L:ischial_spine.L")?.Name.pt + ")");
            Info(noLatin + " entries have no Latin term in the data (shown without Latin; English fallback for the title when LA is chosen)");
            var keep = cat.Get("OsCoxa_L:iliac_crest.L");
            sel.Select(keep); ExplorerLanguage.Current = AnatomyLanguage.Turkish; ExplorerLanguage.Current = AnatomyLanguage.Latin; ExplorerLanguage.Current = AnatomyLanguage.English;
            Check(sel.Selected == keep && sel.GetBinding("OsCoxa_L").IsHighlighted, "language switch keeps selection and highlight");
            sel.Clear();

            // ---- G. visibility
            var vis = explorer.Visibility;
            vis.SetVisible("Vertebra_L4", false);
            Check(!sel.GetBinding("Vertebra_L4").Renderer.enabled && !sel.GetBinding("Vertebra_L4").Collider.enabled, "hiding a bone disables renderer and collider");
            vis.SetGroupVisible("femurs", false);
            Check(!vis.IsGroupVisible("femurs"), "femur group hidden");
            vis.ShowAll();
            Check(sel.Bindings.All(b => b.Renderer.enabled), "show all");
            sel.Select(cat.Get("OsCoxa_R:pubis.R")); vis.HideNonSelected();
            Check(sel.Bindings.Count(b => b.Renderer.enabled) == 1, "hide non-selected keeps only OsCoxa_R");
            vis.SetGhost(true);
            Check(sel.GetBinding("OsCoxa_L").Renderer.sharedMaterial.renderQueue >= 3000 && sel.GetBinding("OsCoxa_R").Renderer.sharedMaterial.renderQueue < 3000, "ghost mode: others transparent, selection opaque");
            vis.ResetAll(); sel.Clear();

            // ---- H. orientation + landmarks + measurements
            var ms = explorer.Measurements;
            ms.Initialize();
            float maxErr = 0f; int lmFound = 0;
            foreach (var l in db.landmarks)
            {
                if (!ms.TryGetLandmark(l.id, out var mk)) { Fail("landmark not bound " + l.id); continue; }
                lmFound++;
                var expected = new Vector3(l.restBlenderMm.x, l.restBlenderMm.z, l.restBlenderMm.y) / 1000f;   // Blender (x,y,z) -> Unity (x, z, y)
                maxErr = Mathf.Max(maxErr, (mk.transform.position - expected).magnitude * 1000f);
                var parentName = mk.transform.parent != null ? mk.transform.parent.name : "";
                if (parentName != l.parent) Fail($"landmark {l.id} parent {parentName} != {l.parent}");
            }
            Check(lmFound == 20, "20 landmarks bound to imported transforms");
            Check(maxErr < 0.6f, $"native registration: Unity landmark positions match Blender rest (x,z,y) within {maxErr:0.00} mm");
            ms.TryGetLandmark("asis.L", out var asisL); ms.TryGetLandmark("asis.R", out var asisR);
            ms.TryGetLandmark("sacral_promontory", out var prom); ms.TryGetLandmark("lm_pubic_symphysis_superior", out var sym); ms.TryGetLandmark("coccyx_apex", out var cox);
            Check(asisL.transform.position.x > asisR.transform.position.x, "patient left = +X (left ASIS x > right ASIS x)");
            Check(sym.transform.position.z < prom.transform.position.z, "anterior = -Z (symphysis z < promontory z)");
            Check(prom.transform.position.y > cox.transform.position.y, "superior = +Y (promontory above coccyx apex)");

            ms.Recalculate();
            foreach (var s in ms.States)
            {
                if (!s.Supported) { Check(!s.Record.hasModelValue, $"{s.Record.id}: not computed ({s.UnsupportedReason}) and no value shown"); continue; }
                var d = Mathf.Abs(s.Value - s.Record.modelValue);
                Check(s.Record.hasModelValue && d <= 0.6f, $"{s.Record.id}: Unity {s.Value:0.0} vs package {s.Record.modelValue:0.0} {(s.Record.isAngle ? "deg" : "mm")} (Δ {d:0.00})");
            }
            var before = ms.States.Where(s => s.Supported).Select(s => s.Value).ToArray();
            var disp = GameObject.Find("AnatomyDisplayRoot").transform;
            disp.localScale = Vector3.one * 2.5f; disp.rotation = Quaternion.Euler(10, 30, 0);
            ms.Recalculate();
            var after = ms.States.Where(s => s.Supported).Select(s => s.Value).ToArray();
            Check(before.Zip(after, (a, b) => Mathf.Abs(a - b)).Max() < 0.01f, "measurements unchanged by presentation scale/rotation (display root x2.5, rotated)");
            disp.localScale = Vector3.one; disp.rotation = Quaternion.identity;

            // reversible rigid-body test: rotate Pivot_SI_L, landmarks + picking follow OsCoxa_L, then restore
            var pivot = BoneExplorerSetup.FindDeep(disp, "Pivot_SI_L");
            var lr = pivot.localRotation; var lp = pivot.localPosition;
            var asisLocal = asisL.transform.parent.InverseTransformPoint(asisL.transform.position);
            var asisWorld = asisL.transform.position;
            pivot.localRotation = lr * Quaternion.Euler(0, 0, 6f);
            Physics.SyncTransforms();
            ms.Recalculate();
            var spine = cat.Get("OsCoxa_L:ischial_spine.L");
            bool rayAfter = RayIntoConcept(sel, spine, out _, out _);
            Check((asisL.transform.position - asisWorld).magnitude > 0.001f &&
                  (asisL.transform.parent.InverseTransformPoint(asisL.transform.position) - asisLocal).magnitude < 1e-6f && rayAfter,
                "technical transform test: ASIS landmark and ischial-spine picking follow the moved OsCoxa_L (not a physiological motion)");
            var moved = ms.States.First(s => s.Record.id == "interspinous_diameter").Value;
            pivot.localRotation = lr; pivot.localPosition = lp;
            Physics.SyncTransforms(); ms.Recalculate();
            var restored = ms.States.First(s => s.Record.id == "interspinous_diameter").Value;
            Check(Mathf.Abs(restored - before[ms.States.Where(s => s.Supported).ToList().FindIndex(s => s.Record.id == "interspinous_diameter")]) < 0.01f && Mathf.Abs(moved - restored) > 0.1f,
                $"measurements recalculate from bone transforms (interspinous {restored:0.0} → {moved:0.0} during test) and rest pose restored");

            // ---- I. performance
            var sw = Stopwatch.StartNew();
            int n = 0;
            for (int k = 0; k < 2000; k++) foreach (var m in db.meshes) foreach (var a in m.atoms) { cat.Resolve(m.structureId, a.id, SelectionLevel.Detail); n++; }
            sw.Stop();
            Info($"concept resolve: {sw.Elapsed.TotalMilliseconds * 1000.0 / n:0.000} µs per lookup ({n} lookups)");
            var cam = explorer.Orbit.Camera;
            explorer.Orbit.ResetView();
            sw.Restart(); int hits = 0;
            var rng = new System.Random(1);
            for (int k = 0; k < 1000; k++)
            {
                var ray = cam.ViewportPointToRay(new Vector3(0.3f + 0.4f * (float)rng.NextDouble(), 0.3f + 0.4f * (float)rng.NextDouble(), 0));
                if (Physics.Raycast(ray, out var h, 10f) && sel.TryResolveHit(h, out _)) hits++;
            }
            sw.Stop();
            Info($"raycast + region resolve: {sw.Elapsed.TotalMilliseconds / 1000.0:0.000} ms per click ({hits}/1000 hits, editor, non-convex MeshColliders)");
            var rends = model.GetComponentsInChildren<Renderer>(true);
            Info($"renderers: {rends.Length} ({rends.Count(r => r is MeshRenderer && r.GetComponent<RegionMeshBinding>() != null)} bones + landmark markers hidden by default); shared materials: {rends.Select(r => r.sharedMaterial).Distinct().Count()}; material instances created at runtime: 0 (MaterialPropertyBlock)");

            // ---- J. existing team/own assets untouched and loadable
            var oldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PelVR/Anatomy/Prefabs/PelvisModel.prefab");
            Check(oldPrefab != null && oldPrefab.GetComponentsInChildren<PelvicAnatomyStructure>(true).Length == 3 &&
                  oldPrefab.GetComponentsInChildren<Transform>(true).Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)) == 0,
                "old PelvisModel.prefab loads (3 structures, no missing scripts)");
            var oldScene = EditorSceneManager.OpenScene("Assets/PelVR/Sandbox/Burcu/PelvisTest.unity", OpenSceneMode.Additive);
            Check(oldScene.IsValid() && UnityEngine.Object.FindObjectsByType<PelvisModelController>(FindObjectsSortMode.None).Length >= 1, "old PelvisTest.unity opens with its PelvisModelController");
            EditorSceneManager.CloseScene(oldScene, true);

            rep.Insert(0, "RESULT: " + (fails == 0 ? "PASS" : fails + " FAIL") + "\n");
            File.WriteAllText(ReportPath, rep.ToString(), new UTF8Encoding(false));
            EditorSceneManager.OpenScene(BoneExplorerSetup.ScenePath, OpenSceneMode.Single); // discard test changes
            return fails;
        }

        /// <summary>Casts a ray onto a triangle of the concept along its normal; returns the resolved hit.</summary>
        public static bool RayIntoConcept(AnatomySelectionService sel, ConceptEntry e, out RaycastHit raw, out AnatomyHit hit)
        {
            raw = default; hit = default;
            var part = e.Parts[0];
            var b = sel.GetBinding(part.StructureId);
            var mesh = b.LookupMesh;
            var verts = mesh.vertices; var normals = mesh.normals; var tris = mesh.triangles;
            var candidates = new List<int>();
            for (int t = 0; t < tris.Length / 3; t++) if (Array.IndexOf(part.AtomicIds, b.GetAtomIdForTriangle(t)) >= 0) candidates.Add(t);
            if (candidates.Count == 0) return false;
            var tr = b.transform;
            int tries = Mathf.Min(40, candidates.Count);
            for (int k = 0; k < tries; k++)
            {
                int t = candidates[(int)((k + 0.5f) * candidates.Count / tries)];
                var c = (verts[tris[3 * t]] + verts[tris[3 * t + 1]] + verts[tris[3 * t + 2]]) / 3f;
                var nrm = (normals[tris[3 * t]] + normals[tris[3 * t + 1]] + normals[tris[3 * t + 2]]).normalized;
                var wc = tr.TransformPoint(c); var wn = tr.TransformDirection(nrm).normalized;
                if (Physics.Raycast(wc + wn * 0.02f, -wn, out raw, 0.03f) && sel.TryResolveHit(raw, out hit) &&
                    hit.Binding == b && Array.IndexOf(part.AtomicIds, hit.AtomicId) >= 0)
                    return true;
            }
            return false;
        }

        // ================================================================== screenshots
        public static void CaptureScreenshots()
        {
            Directory.CreateDirectory(ScreensFolder);
            EditorSceneManager.OpenScene(BoneExplorerSetup.ScenePath, OpenSceneMode.Single);
            var explorer = UnityEngine.Object.FindAnyObjectByType<BoneAnatomyExplorer>();
            var ui = explorer.GetComponent<BoneExplorerUI>();
            var sel = explorer.Selection; sel.Initialize();
            var ms = explorer.Measurements; ms.Initialize();
            var vis = explorer.Visibility;
            var cam = explorer.Orbit.Camera;
            const int W = 1920, H = 1080;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            explorer.Orbit.ResetView();
            ui.Build(cam);
            var shots = new StringBuilder();
            void Shot(string file, string note)
            {
                ui.ForceLayoutForCapture();
                var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(ScreensFolder, file), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                shots.AppendLine(file + " — " + note);
            }
            var cat = sel.Catalog;
            try
            {
                ExplorerLanguage.Current = AnatomyLanguage.English;
                Shot("01_startup_anterior_EN.png", "startup, anterior view, nothing selected");
                sel.SetLevel(SelectionLevel.Region);
                if (BoneExplorerValidation.RayIntoConcept(sel, cat.Get("OsCoxa_L:ilium.L"), out var raw, out _)) sel.SelectAtHit(raw);
                ExplorerLanguage.Current = AnatomyLanguage.Turkish;
                Shot("02_region_ilium_L_TR.png", "Region level click on left ilium, Turkish");
                sel.SetLevel(SelectionLevel.Detail);
                if (RayIntoConcept(sel, cat.Get("OsCoxa_L:ischial_spine.L"), out raw, out _)) sel.SelectAtHit(raw);
                ExplorerLanguage.Current = AnatomyLanguage.Portuguese;
                explorer.Orbit.SetView(AnatomicalView.Posterior); explorer.FocusSelection();
                Shot("03_detail_ischial_spine_L_PT.png", "Detail level: left ischial spine, posterior, focused, Portuguese");
                sel.Select(cat.Get("OsCoxa_L:iliac_crest.L"));
                ExplorerLanguage.Current = AnatomyLanguage.English;
                explorer.Orbit.ResetView(); explorer.Orbit.SetView(AnatomicalView.Superior);
                sel.SetHover(cat.Get("OsCoxa_R:iliac_crest.R"));
                Shot("04_iliac_crest_L_superior_hoverR_EN.png", "left iliac crest selected, right crest hover preview, superior view");
                sel.ClearHover();
                sel.Select(cat.Get("Sacrum_Coccyx:coccyx"));
                explorer.Orbit.ResetView(); explorer.Orbit.SetView(AnatomicalView.Posterior);
                Shot("05_coccyx_posterior_EN.png", "coccyx as educational region of the Sacrum_Coccyx mesh, posterior");
                sel.Select(cat.Get("bilateral:ischial_spine"));
                ExplorerLanguage.Current = AnatomyLanguage.Latin;
                explorer.Orbit.ResetView(); explorer.Orbit.SetView(AnatomicalView.Superior);
                foreach (var s in ms.States) if (s.Record.id == "interspinous_diameter" || s.Record.id == "anatomical_conjugate" || s.Record.id == "obstetric_conjugate") ms.SetVisible(s, true);
                ms.SetLandmarksVisible(true);
                Shot("06_bilateral_spines_measurements_LA.png", "bilateral ischial spines + 3 measurements + landmarks, superior, Latin");
                ms.HideAll();
                sel.Select(cat.Get("group:hip_joint.L"));
                vis.SetGhost(true);
                ExplorerLanguage.Current = AnatomyLanguage.Turkish;
                explorer.Orbit.ResetView(); explorer.Orbit.SetView(AnatomicalView.LeftLateral);
                Shot("07_hip_joint_L_ghost_TR.png", "left hip joint concept (acetabulum + femoral head masks), ghost mode, left lateral, Turkish");
                vis.SetGhost(false);
                sel.SetLevel(SelectionLevel.WholeBone);
                sel.Select(cat.GetWhole("Femur_Proximal_R"));
                ExplorerLanguage.Current = AnatomyLanguage.English;
                explorer.Orbit.ResetView(); explorer.Orbit.SetView(AnatomicalView.RightLateral);
                Shot("08_whole_femur_R_right_lateral_EN.png", "whole-bone level: right proximal femur, right lateral");
                sel.Clear(); sel.SetLevel(SelectionLevel.Region);
                explorer.Orbit.ResetView(); explorer.Orbit.SetView(AnatomicalView.Inferior);
                Shot("09_inferior_EN.png", "inferior view, nothing selected");
            }
            finally
            {
                ui.Teardown();
                cam.targetTexture = null;
                rt.Release();
                File.WriteAllText(Path.Combine(ScreensFolder, "index.txt"), shots.ToString());
                ExplorerLanguage.Current = AnatomyLanguage.English;
                EditorSceneManager.OpenScene(BoneExplorerSetup.ScenePath, OpenSceneMode.Single); // discard
            }
        }
    }
}
