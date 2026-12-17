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
using static PelVR.Anatomy.Explorer.EditorTools.MiniJson;

namespace PelVR.Anatomy.Explorer.EditorTools
{
    /// <summary>
    /// Validation for the local Version 3 explorer (bones, muscles, ligaments, connective tissue, joints). Batch:
    /// -executeMethod PelVR.Anatomy.Explorer.EditorTools.SoftTissueExplorerValidation.BatchRunAll
    /// Runs the Version 1 and Version 2 regression first. Never saves scenes it modifies while testing.
    /// </summary>
    public static class SoftTissueExplorerValidation
    {
        public const string ReportPath = "Library/PelVR_SoftTissueValidation.txt";
        public const string ScreensFolder = "Library/PelVR_ScreensSoftTissue";
        public const string BuildFolder = "Builds/SoftTissueExplorer_local";
        private static StringBuilder rep;
        private static int fails;
        private static void Check(bool c, string m) { rep.AppendLine((c ? "OK    " : "FAIL  ") + m); if (!c) fails++; }
        private static void Info(string m) => rep.AppendLine("INFO  " + m);
        private static bool Soft(string layer) => Array.IndexOf(SoftTissueExplorerSetup.Layers, layer) >= 0;

        public static void BatchRunAll()
        {
            if (!LocalAssetGuard.EnsureOrExit("Version 3 explorer", LocalAssetGuard.SoftTissue)) return;
            int code = 0;
            try
            {
                int v1 = BoneExplorerValidation.Validate();
                File.Copy(BoneExplorerValidation.ReportPath, "Library/PelVR_V1_BonesValidation_rerun.txt", true);
                BoneExplorerValidation.CaptureScreenshots();
                var log = new StringBuilder();
                SoftTissueExplorerSetup.Create(log);   // also rebuilds Version 2
                int v2 = BoneMuscleExplorerValidation.Validate(log.ToString());
                BoneMuscleExplorerValidation.CaptureScreenshots();
                int v3 = Validate(log.ToString());
                CaptureScreenshots();
                File.AppendAllText(ReportPath, $"\nregression: V1 fails {v1}, V2 fails {v2}\n");
                code = (v1 == 0 && v2 == 0 && v3 == 0) ? 0 : 2;
            }
            catch (Exception e) { File.AppendAllText(ReportPath, "\nEXCEPTION " + e); code = 3; }
            EditorApplication.Exit(code);
        }

        public static void BatchBuildPlayer()
        {
            if (!LocalAssetGuard.EnsureOrExit("Version 3 explorer", LocalAssetGuard.SoftTissue)) return;
            int code = 0;
            try
            {
                Directory.CreateDirectory(BuildFolder);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { SoftTissueExplorerSetup.ScenePath },
                    locationPathName = BuildFolder + "/PelVR_SoftTissueExplorer.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                });
                File.WriteAllText("Library/PelVR_BuildReport_V3.txt", report.summary.result + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors);
                code = report.summary.result == BuildResult.Succeeded ? 0 : 2;
            }
            catch (Exception e) { File.WriteAllText("Library/PelVR_BuildReport_V3.txt", "EXCEPTION " + e); code = 3; }
            EditorApplication.Exit(code);
        }

        public static int Validate(string setupLog)
        {
            rep = new StringBuilder(); fails = 0;
            rep.AppendLine("PelVR Version 3 (bones, muscles, ligaments, connective tissue, joints) validation  " + DateTime.Now + "  Unity " + Application.unityVersion);
            rep.AppendLine("--- setup / import log ---\n" + setupLog + "---");
            var db = AssetDatabase.LoadAssetAtPath<AnatomyConceptDatabase>(SoftTissueExplorerSetup.DatabasePath);
            Check(db != null, "Version 3 database " + SoftTissueExplorerSetup.DatabasePath);
            var stMeshes = db.meshes.Where(m => Soft(m.layer)).ToList();
            var paths = new List<string>(SoftTissueV1FbxPostprocessor.SharedFbx);
            if (SoftTissueExplorerSetup.LicensePendingAvailable) paths.Add(SoftTissueV1FbxPostprocessor.LicensePendingFbx);
            foreach (var p in paths)
            {
                var imp = AssetImporter.GetAtPath(p) as ModelImporter;
                Check(imp != null && BonesV1FbxPostprocessor.IsConfigured(imp), Path.GetFileName(p) + " import settings identical to bones");
            }

            // ---- imported meshes: uv3 region channel
            var models = paths.Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)).ToList();
            long tv = 0, tt = 0, mem = 0; var perLayer = new Dictionary<string, (int n, long tris)>();
            foreach (var m in stMeshes)
            {
                Transform t = null; foreach (var go in models) { t = BoneExplorerSetup.FindDeep(go.transform, m.meshObject); if (t != null) break; }
                var mesh = t != null && t.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                if (mesh == null) { Check(false, m.structureId + " missing in imported FBX"); continue; }
                var uv = new List<Vector2>(); mesh.GetUVs(2, uv); var tris = mesh.triangles;
                int nonInt = 0, inc = 0; var ids = new HashSet<int>();
                foreach (var u in uv) if (Mathf.Abs(u.x - Mathf.Round(u.x)) > 1e-4f || Mathf.Abs(u.y) > 1e-4f) nonInt++;
                if (uv.Count == mesh.vertexCount)
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        int a = Mathf.RoundToInt(uv[tris[i]].x), b = Mathf.RoundToInt(uv[tris[i + 1]].x), c = Mathf.RoundToInt(uv[tris[i + 2]].x);
                        if (a != b || a != c) inc++; ids.Add(a);
                    }
                var exp = new HashSet<int>(m.atoms.Select(a => a.id));
                tv += mesh.vertexCount; tt += tris.Length / 3; mem += Profiler.GetRuntimeMemorySizeLong(mesh);
                perLayer.TryGetValue(m.layer, out var pl); perLayer[m.layer] = (pl.n + 1, pl.tris + tris.Length / 3);
                bool ok = uv.Count == mesh.vertexCount && nonInt == 0 && inc == 0 && ids.SetEquals(exp) && tris.Length / 3 == m.faceCount && mesh.subMeshCount == 1;
                if (!ok) Check(false, $"{m.structureId}: verts {mesh.vertexCount}, tris {tris.Length / 3}/{m.faceCount}, non-integer {nonInt}, inconsistent {inc}, regions {ids.Count}/{exp.Count}");
            }
            Check(stMeshes.Count > 0 && fails == 0, $"{stMeshes.Count} soft-tissue meshes: uv3 present, integer, per-triangle consistent, region sets and triangle counts match the JSON");
            foreach (var kv in perLayer) Info($"layer {kv.Key}: {kv.Value.n} meshes, {kv.Value.tris} triangles");
            Info($"soft-tissue totals: {tv} vertices, {tt} triangles, {mem / 1024} KB mesh memory (editor measurement, imported meshes with Read/Write on)");

            // ---- scene
            var scene = EditorSceneManager.OpenScene(SoftTissueExplorerSetup.ScenePath, OpenSceneMode.Single);
            Check(scene.IsValid(), "scene opens: " + SoftTissueExplorerSetup.ScenePath);
            var explorer = UnityEngine.Object.FindAnyObjectByType<BoneAnatomyExplorer>();
            var sel = explorer.Selection; sel.Initialize(); var cat = sel.Catalog;
            int nb = sel.Bindings.Count(b => db.GetMesh(b.StructureId)?.layer == "Bones"), nm = sel.Bindings.Count(b => db.GetMesh(b.StructureId)?.layer == "Muscles");
            int ns = sel.Bindings.Count(b => Soft(db.GetMesh(b.StructureId)?.layer));
            Check(nb == 7 && nm == 17 && ns == stMeshes.Count, $"region-aware meshes: {nb} bones + {nm} muscles + {ns} soft tissue");
            Check(sel.Bindings.All(b => b.InconsistentTriangles == 0 && b.NonIntegerValues == 0 && b.Collider != null && b.Collider.sharedMesh == b.GetComponent<MeshFilter>().sharedMesh),
                $"all {sel.Bindings.Count} lookups built from their own collider meshes");
            var display = GameObject.Find("AnatomyDisplayRoot").transform;
            var model = display.Find("PelVR_BoneMuscleSoftTissue");
            Check(model != null && PrefabUtility.GetCorrespondingObjectFromSource(model.gameObject) != null, "scene uses PelVR_BoneMuscleSoftTissue.prefab (nested bone, muscle and soft-tissue prefabs)");
            var roots = model.GetComponentsInChildren<Transform>(true).Where(t => t.name == "PelvisRoot").ToList();
            float md = 0; foreach (var r in roots) for (int i = 0; i < 16; i++) md = Mathf.Max(md, Mathf.Abs(roots[0].localToWorldMatrix[i] - r.localToWorldMatrix[i]));
            Check(roots.Count == 2 + paths.Count && md < 1e-6f, $"{roots.Count} PelvisRoot transforms identical (max diff {md}); no mesh is scaled or offset");

            // position and scale: model-contact markers (Blender coordinates) lie on both the soft tissue and the bone
            var att = Obj(Parse(File.ReadAllText(SoftTissueExplorerSetup.DataFolder + "/PelVR_SoftTissue_Attachments.json")));
            var cache = new Dictionary<string, Vector3[]>();
            Vector3[] Verts(string id) { var b = sel.GetBinding(id); var v = b.LookupMesh.vertices; for (int i = 0; i < v.Length; i++) v[i] = b.transform.TransformPoint(v[i]); return v; }
            float Near(string id, Vector3 p) { if (!cache.TryGetValue(id, out var v)) cache[id] = v = Verts(id); float d = float.MaxValue; foreach (var x in v) d = Mathf.Min(d, (x - p).sqrMagnitude); return Mathf.Sqrt(d) * 1000f; }
            float worstS = 0, worstB = 0; int nMk = 0;
            foreach (var ao in Arr(Get(att, "attachments")))
            {
                var a = Obj(ao); var sid = S(a, "structure_id");
                if (sel.GetBinding(sid) == null) continue;
                foreach (var co in Arr(Get(a, "model_contacts")))
                {
                    var c = Obj(co); var p = Arr(Get(c, "marker_rest_blender_mm"));
                    var w = new Vector3((float)(double)p[0], (float)(double)p[2], (float)(double)p[1]) / 1000f;
                    worstS = Mathf.Max(worstS, Near(sid, w)); worstB = Mathf.Max(worstB, Near(S(c, "target"), w)); nMk++;
                }
            }
            Info($"marker check: worst distance {worstS:0.00} mm to soft-tissue vertices, {worstB:0.00} mm to bone vertices");
            Check(nMk > 0 && worstS < 12f && worstB < 12f, $"position and scale shared with the bones: {nMk} contact markers lie on their soft tissue and bone (worst {worstS:0.0} / {worstB:0.0} mm, contact-patch centroids)");

            // ---- concepts, rays, highlight exactness
            int unresolved = 0;
            foreach (var m in db.meshes) foreach (var a in m.atoms) foreach (SelectionLevel lv in Enum.GetValues(typeof(SelectionLevel))) if (cat.Resolve(m.structureId, a.id, lv) == null) unresolved++;
            Check(unresolved == 0, "every (structure, atom, level) resolves");
            int okRay = 0; var failed = new List<string>(); var occluded = new List<string>();
            foreach (var e in cat.Entries.Where(x => Soft(x.Layer) && x.Parts.Count == 1 && x.Kind == ConceptEntryKind.WholeBone))
            {
                if (BoneExplorerValidation.RayIntoConcept(sel, e, out _, out _)) { okRay++; continue; }
                if (BoneMuscleExplorerValidation.OwnColliderRay(sel, e)) occluded.Add(e.Key); else failed.Add(e.Key);
            }
            Check(failed.Count == 0, $"every soft-tissue structure is selectable by ray: {okRay} via scene raycast, {occluded.Count} occluded by neighbours (own collider ok; selectable from the list), failed: {string.Join(", ", failed)}");
            if (occluded.Count > 0) Info("occluded at rest view: " + string.Join(", ", occluded));
            int leak = 0, entries = 0;
            foreach (var e in cat.Entries.Where(x => x.Kind != ConceptEntryKind.Landmark))
            {
                sel.Select(e); entries++;
                foreach (var b in sel.Bindings)
                {
                    var exp = new HashSet<int>(); foreach (var p in e.Parts) if (p.StructureId == b.StructureId) foreach (var id in p.AtomicIds) exp.Add(id);
                    for (int id = 0; id < RegionMeshBinding.MaxRegions; id++) if ((b.SelectedValue(id) > 0f) != exp.Contains(id)) leak++;
                }
            }
            Check(leak == 0, $"yellow highlight masks exact for {entries} entries (bones, muscles, soft tissue), mismatches {leak}");
            var st = cat.GetWhole("Sacrotuberous_L"); sel.Select(st);
            Check(sel.Bindings.Count(b => b.IsHighlighted) == 1 && sel.GetBinding("Sacrotuberous_L").IsHighlighted, "left sacrotuberous ligament highlights alone");
            var bil = cat.Get("bilateral:sacrotuberous_ligament"); sel.Select(bil);
            Check(bil != null && sel.Bindings.Count(b => b.IsHighlighted) == 2 && sel.GetBinding("Sacrotuberous_R").IsHighlighted, "bilateral sacrotuberous = 2 meshes");
            var g = cat.Get("group:sacrococcygeal_ligaments"); sel.Select(g);
            Check(g != null && sel.Bindings.Count(b => b.IsHighlighted) == 5, "sacrococcygeal ligament group = 5 meshes");
            var hipg = cat.Get("group:hip_joint_ligaments"); sel.Select(hipg);
            Check(hipg != null && sel.Bindings.Count(b => b.IsHighlighted) == 8, "hip joint capsule and ligaments group = 8 meshes");
            Check(st.PartOf.Contains(cat.Get("group:sacroiliac_and_sacropelvic_ligaments")) && st.PartOf.Contains(bil), "left sacrotuberous lists its group and bilateral pair as parents");
            int bilCount = cat.Entries.Count(x => x.Kind == ConceptEntryKind.Bilateral && x.Layer != "Bones" && x.Layer != "Muscles");
            Info($"soft-tissue bilateral pairs: {bilCount}; structure groups: {cat.Entries.Count(x => x.Kind == ConceptEntryKind.Group)}");
            sel.Clear();
            Check(sel.Bindings.All(b => !b.IsHighlighted), $"clear restores all {sel.Bindings.Count} meshes");

            // ---- layers, isolate, ghost
            var vis = explorer.Visibility;
            foreach (var layer in new[] { "Bones", "Muscles", "Ligaments", "ConnectiveTissue", "Joints" })
            {
                vis.ShowAll(); vis.SetLayerVisible(layer, false);
                bool ok = sel.Bindings.All(b => (db.GetMesh(b.StructureId).layer == layer) != b.Renderer.enabled) &&
                          sel.Bindings.Where(b => db.GetMesh(b.StructureId).layer == layer).All(b => !b.Collider.enabled);
                Check(ok, $"{layer} layer hidden (renderers and colliders), other layers visible");
            }
            vis.ShowAll();
            sel.SelectByKey("PosteriorPubic:*"); explorer.IsolateSelection();
            Check(sel.Bindings.Count(b => b.Renderer.enabled) == 1, "isolate: only the posterior pubic ligament visible");
            vis.ShowAll(); vis.SetVisible("Sacrospinous_L", false);
            Check(!sel.GetBinding("Sacrospinous_L").Renderer.enabled && sel.GetBinding("Sacrospinous_R").Renderer.enabled, "individual ligament hide");
            vis.ShowAll(); sel.SelectByKey("Sacrospinous_R:*"); vis.SetGhost(true);
            Check(sel.GetBinding("Sacrospinous_R").Renderer.sharedMaterial == sel.GetBinding("Sacrospinous_R").DefaultMaterial &&
                  sel.GetBinding("Sacrospinous_L").Renderer.sharedMaterial == sel.GetBinding("Sacrospinous_L").GhostMaterial &&
                  sel.GetBinding("Coccygeus_L").Renderer.sharedMaterial == sel.GetBinding("Coccygeus_L").GhostMaterial &&
                  sel.GetBinding("OsCoxa_L").Renderer.sharedMaterial.renderQueue >= 3000, "ghost: selected ligament opaque, every other layer uses its own ghost material");
            vis.SetGhost(false);
            Check(sel.Bindings.All(b => b.Renderer.sharedMaterial == b.DefaultMaterial), "ghost off restores every material");
            sel.Clear();

            // ---- terminology
            int miss = 0; bool tr = false, pt = false;
            foreach (var e in cat.Entries.Where(x => Soft(x.Layer)))
            {
                foreach (var l in new[] { AnatomyLanguage.English, AnatomyLanguage.Turkish, AnatomyLanguage.Portuguese }) if (!e.Name.Has(l)) { miss++; rep.AppendLine("WARN  missing " + l + ": " + e.Key); }
                if (e.Kind == ConceptEntryKind.WholeBone && !e.Name.Has(AnatomyLanguage.Latin)) { miss++; rep.AppendLine("WARN  missing Latin: " + e.Key); }
                if (e.Name.tr.IndexOfAny("ıİğüşöçĞÜŞÖÇ".ToCharArray()) >= 0) tr = true;
                if (e.Name.pt.IndexOfAny("ãõáéíóúçâêô".ToCharArray()) >= 0) pt = true;
            }
            Check(miss == 0 && tr && pt, $"soft-tissue entries have EN/TR/PT names (whole structures also Latin), e.g. {st.Name.en} / {st.Name.tr} / {st.Name.pt} / {st.Name.la}");
            Check(db.missing.Count >= 5 + 14, "missing structures listed: " + db.missing.Count + " (" + string.Join(", ", db.missing.Select(x => x.conceptId)) + ")");
            Info("catalog: " + cat.Entries.Count + " entries; soft-tissue entries " + cat.Entries.Count(x => Soft(x.Layer)));

            rep.Insert(0, "RESULT: " + (fails == 0 ? "PASS" : fails + " FAIL") + "\n");
            File.WriteAllText(ReportPath, rep.ToString(), new UTF8Encoding(false));
            EditorSceneManager.OpenScene(SoftTissueExplorerSetup.ScenePath, OpenSceneMode.Single);
            return fails;
        }

        public static void CaptureScreenshots()
        {
            Directory.CreateDirectory(ScreensFolder);
            EditorSceneManager.OpenScene(SoftTissueExplorerSetup.ScenePath, OpenSceneMode.Single);
            var explorer = UnityEngine.Object.FindAnyObjectByType<BoneAnatomyExplorer>();
            var ui = explorer.GetComponent<BoneExplorerUI>();
            var sel = explorer.Selection; sel.Initialize(); explorer.Measurements.Initialize();
            var vis = explorer.Visibility; var cam = explorer.Orbit.Camera; var cat = sel.Catalog;
            const int W = 1920, H = 1080;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt; explorer.Orbit.ResetView(); ui.Build(cam);
            void Shot(string file)
            {
                ui.ForceLayoutForCapture();
                var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(ScreensFolder, file), tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
            }
            try
            {
                ExplorerLanguage.Current = AnatomyLanguage.English;
                Shot("s01_startup_anterior_EN.png");
                sel.Select(cat.Get("bilateral:sacrotuberous_ligament")); explorer.Orbit.SetView(AnatomicalView.Posterior); ExplorerLanguage.Current = AnatomyLanguage.Turkish;
                Shot("s02_sacrotuberous_bilateral_posterior_TR.png");
                sel.Select(cat.Get("group:pubic_symphysis_complex")); explorer.Orbit.SetView(AnatomicalView.Anterior); ExplorerLanguage.Current = AnatomyLanguage.Portuguese;
                Shot("s03_pubic_symphysis_group_PT.png");
                vis.SetLayerVisible("Muscles", false); sel.Select(cat.Get("group:hip_joint_ligaments")); explorer.Orbit.SetView(AnatomicalView.RightLateral); ExplorerLanguage.Current = AnatomyLanguage.Latin;
                Shot("s04_hip_ligaments_right_lateral_LA.png");
                vis.ShowAll(); vis.SetLayerVisible("Bones", false); vis.SetLayerVisible("Muscles", false); sel.Clear(); explorer.Orbit.SetView(AnatomicalView.Posterior); ExplorerLanguage.Current = AnatomyLanguage.English;
                Shot("s05_soft_tissue_only_posterior_EN.png");
                vis.ShowAll(); sel.Select(cat.GetWhole("Iliolumbar_L")); vis.SetGhost(true); explorer.Orbit.SetView(AnatomicalView.Anterior);
                Shot("s06_iliolumbar_L_ghost_EN.png");
                vis.SetGhost(false); sel.Select(cat.Get("group:lumbar_spinal_joints")); explorer.Orbit.SetView(AnatomicalView.LeftLateral);
                Shot("s07_lumbar_joints_left_lateral_EN.png");
                vis.SetLayerVisible("Ligaments", false); vis.SetLayerVisible("ConnectiveTissue", false); vis.SetLayerVisible("Joints", false); sel.Select(cat.Get("group:levator_ani")); explorer.Orbit.SetView(AnatomicalView.Inferior);
                Shot("s08_soft_tissue_hidden_levator_EN.png");
            }
            finally
            {
                ui.Teardown(); cam.targetTexture = null; rt.Release(); ExplorerLanguage.Current = AnatomyLanguage.English;
                EditorSceneManager.OpenScene(SoftTissueExplorerSetup.ScenePath, OpenSceneMode.Single);
            }
        }
    }
}
