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
    /// Validation for the local Bone &amp; Muscle Explorer. Batch:
    /// -executeMethod PelVR.Anatomy.Explorer.EditorTools.BoneMuscleExplorerValidation.BatchRunAll
    /// Never saves scenes it modifies while testing. Output: Library/PelVR_BoneMuscleValidation.txt, Library/PelVR_ScreensMuscles.
    /// </summary>
    public static class BoneMuscleExplorerValidation
    {
        public const string ReportPath = "Library/PelVR_BoneMuscleValidation.txt";
        public const string ScreensFolder = "Library/PelVR_ScreensMuscles";
        public const string BuildFolder = "Builds/BoneMuscleExplorer_local";
        private static StringBuilder rep;
        private static int fails;
        private static void Ok(string m) => rep.AppendLine("OK    " + m);
        private static void Fail(string m) { rep.AppendLine("FAIL  " + m); fails++; }
        private static void Check(bool c, string m) { if (c) Ok(m); else Fail(m); }
        private static void Info(string m) => rep.AppendLine("INFO  " + m);

        public static void BatchRunAll()
        {
            if (!LocalAssetGuard.EnsureOrExit("Bone & Muscle explorer", LocalAssetGuard.Muscles)) return;
            int code = 0;
            var log = new StringBuilder();
            try
            {
                int boneFails = BoneExplorerValidation.Validate();      // Version 1 (bones only) must still pass (read-only)
                File.Copy(BoneExplorerValidation.ReportPath, "Library/PelVR_V1_BonesValidation_rerun.txt", true);
                BoneExplorerValidation.CaptureScreenshots();               // Version 1 UI after shared-code changes
                log.AppendLine("bones-only validation fails: " + boneFails);
                BoneMuscleExplorerSetup.Create(log);
                int f = Validate(log.ToString());
                CaptureScreenshots();
                code = (boneFails == 0 && f == 0) ? 0 : 2;
            }
            catch (Exception e)
            {
                File.AppendAllText(ReportPath, "\nEXCEPTION " + e);
                code = 3;
            }
            EditorApplication.Exit(code);
        }

        /// <summary>Bones-only (V1) player, built from the committed V1 scene into a separate local folder.</summary>
        public static void BatchBuildPlayerV1()
        {
            int code = 0;
            try
            {
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/PelVR/Sandbox/Burcu/BoneAnatomyExplorer.unity" },
                    locationPathName = "Builds/BoneExplorer_V1_local/PelVR_BoneExplorer.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                });
                File.WriteAllText("Library/PelVR_BuildReport_V1.txt", report.summary.result + " errors=" + report.summary.totalErrors);
                code = report.summary.result == BuildResult.Succeeded ? 0 : 2;
            }
            catch (Exception e) { File.WriteAllText("Library/PelVR_BuildReport_V1.txt", "EXCEPTION " + e); code = 3; }
            EditorApplication.Exit(code);
        }

        /// <summary>Builds a Windows player of the local scene outside the repository (no build-settings change).</summary>
        public static void BatchBuildPlayer()
        {
            if (!LocalAssetGuard.EnsureOrExit("Bone & Muscle explorer", LocalAssetGuard.Muscles)) return;
            int code = 0;
            try
            {
                Directory.CreateDirectory(BuildFolder);
                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { BoneMuscleExplorerSetup.ScenePath },
                    locationPathName = BuildFolder + "/PelVR_BoneMuscleExplorer.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                };
                var report = BuildPipeline.BuildPlayer(opts);
                File.WriteAllText("Library/PelVR_BuildReport.txt", report.summary.result + " size=" + report.summary.totalSize + " time=" + report.summary.totalTime +
                    " errors=" + report.summary.totalErrors + " warnings=" + report.summary.totalWarnings);
                code = report.summary.result == BuildResult.Succeeded ? 0 : 2;
            }
            catch (Exception e) { File.WriteAllText("Library/PelVR_BuildReport.txt", "EXCEPTION " + e); code = 3; }
            EditorApplication.Exit(code);
        }

        public static int Validate(string setupLog)
        {
            rep = new StringBuilder(); fails = 0;
            rep.AppendLine("PelVR Bone & Muscle Explorer validation  " + DateTime.Now + "  Unity " + Application.unityVersion);
            rep.AppendLine("--- setup / import log ---\n" + setupLog + "---");
            var db = AssetDatabase.LoadAssetAtPath<AnatomyConceptDatabase>(MusclesV1DataImporter.CombinedDatabasePath);
            Check(db != null, "combined database " + MusclesV1DataImporter.CombinedDatabasePath);
            var imp = AssetImporter.GetAtPath(MusclesV1FbxPostprocessor.FbxPath) as ModelImporter;
            Check(imp != null && BonesV1FbxPostprocessor.IsConfigured(imp), "PelVR_Muscles.fbx import settings identical to bones (readable, compression off, no lightmap UV, baked axis, file scale)");

            // ---- imported muscle meshes
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(MusclesV1FbxPostprocessor.FbxPath);
            long tv = 0, tt = 0, mem = 0;
            foreach (var m in db.meshes.Where(x => x.layer == "Muscles"))
            {
                var t = BoneExplorerSetup.FindDeep(fbx.transform, m.meshObject);
                var mesh = t != null && t.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                if (mesh == null) { Fail(m.structureId + " missing in imported FBX"); continue; }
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
                Check(uv.Count == mesh.vertexCount && nonInt == 0 && inc == 0 && ids.SetEquals(exp) && tris.Length / 3 == m.faceCount && mesh.subMeshCount == 1,
                    $"{m.structureId}: verts {mesh.vertexCount}, tris {tris.Length / 3}/{m.faceCount}, uv3 ok, integer, per-triangle consistent (bad {inc}), region set {ids.Count}/{exp.Count}");
            }
            Info($"muscle totals: {tv} vertices, {tt} triangles, {mem / 1024} KB mesh memory");

            // ---- scene
            var scene = EditorSceneManager.OpenScene(BoneMuscleExplorerSetup.ScenePath, OpenSceneMode.Single);
            Check(scene.IsValid(), "scene opens: " + BoneMuscleExplorerSetup.ScenePath);
            var explorer = UnityEngine.Object.FindAnyObjectByType<BoneAnatomyExplorer>();
            var sel = explorer.Selection; sel.Initialize(); var cat = sel.Catalog;
            int nb = sel.Bindings.Count(b => db.GetMesh(b.StructureId)?.layer == "Bones"), nm = sel.Bindings.Count(b => db.GetMesh(b.StructureId)?.layer == "Muscles");
            Check(nb == 7 && nm == 17, $"region-aware meshes: {nb} bones + {nm} muscles");
            Check(sel.Bindings.All(b => b.InconsistentTriangles == 0 && b.NonIntegerValues == 0 && b.Collider != null && b.Collider.sharedMesh == b.GetComponent<MeshFilter>().sharedMesh),
                "all 24 lookups built from their own collider meshes");

            // alignment: both FBX roots identical, bone-contact markers lie on bone and muscle surfaces
            var display = GameObject.Find("AnatomyDisplayRoot").transform;
            var rb = BoneExplorerSetup.FindDeep(display, "PelVR_Bones"); var rm = BoneExplorerSetup.FindDeep(display, "PelVR_Muscles");
            Check(display.Find("PelVR_BoneMuscle") != null && PrefabUtility.GetCorrespondingObjectFromSource(display.Find("PelVR_BoneMuscle").gameObject) != null,
                "scene uses PelVR_BoneMuscle.prefab (nested bone + muscle prefabs)");
            var pb = BoneExplorerSetup.FindDeep(rb, "PelvisRoot"); var pm = BoneExplorerSetup.FindDeep(rm, "PelvisRoot");
            float md = 0; for (int i = 0; i < 16; i++) md = Mathf.Max(md, Mathf.Abs(pb.localToWorldMatrix[i] - pm.localToWorldMatrix[i]));
            Check(md < 1e-6f, "PelvisRoot transforms of bone and muscle prefabs identical (max diff " + md + ")");
            var att = Obj(Parse(File.ReadAllText(MusclesV1DataImporter.MuscleFolder + "/PelVR_Muscles_Attachments.json")));
            float worstM = 0, worstB = 0; int nMk = 0;
            Vector3[] Verts(string id) { var b = sel.GetBinding(id); var v = b.LookupMesh.vertices; for (int i = 0; i < v.Length; i++) v[i] = b.transform.TransformPoint(v[i]); return v; }
            var cache = new Dictionary<string, Vector3[]>();
            float Near(string id, Vector3 p) { if (!cache.TryGetValue(id, out var v)) cache[id] = v = Verts(id); float d = float.MaxValue; foreach (var x in v) d = Mathf.Min(d, (x - p).sqrMagnitude); return Mathf.Sqrt(d) * 1000f; }
            foreach (var ao in Arr(Get(att, "attachments")))
            {
                var a = Obj(ao); var sid = S(a, "structure_id");
                foreach (var co in Arr(Get(a, "model_contacts")))
                {
                    var c = Obj(co);
                    if (S(c, "target_kind") != "bone" || Get(c, "marker_rest_blender_mm") == null) continue;
                    var p = Arr(Get(c, "marker_rest_blender_mm"));
                    var w = new Vector3((float)(double)p[0], (float)(double)p[2], (float)(double)p[1]) / 1000f;
                    worstM = Mathf.Max(worstM, Near(sid, w)); worstB = Mathf.Max(worstB, Near(S(c, "target"), w)); nMk++;
                }
            }
            Check(nMk > 0 && worstB < 1.5f && worstM < 6f, $"native registration shared: {nMk} bone-contact markers within {worstB:0.00} mm of a bone vertex and {worstM:0.00} mm of a muscle vertex (no manual offsets)");

            // concept resolution, rays, levels
            int unresolved = 0;
            foreach (var m in db.meshes) foreach (var a in m.atoms) foreach (SelectionLevel lv in Enum.GetValues(typeof(SelectionLevel))) if (cat.Resolve(m.structureId, a.id, lv) == null) unresolved++;
            Check(unresolved == 0, "every (structure, atom, level) resolves");
            int ok = 0; var failed = new List<string>(); var occluded = new List<string>();
            foreach (var e in cat.Entries.Where(x => x.Layer == "Muscles" && x.Parts.Count == 1 && x.Kind != ConceptEntryKind.Landmark))
            {
                if (BoneExplorerValidation.RayIntoConcept(sel, e, out _, out _)) { ok++; continue; }
                if (OwnColliderRay(sel, e)) occluded.Add(e.Key); else failed.Add(e.Key);
            }
            Check(failed.Count == 0, $"ray hits resolve into every muscle concept: {ok} via scene raycast, {occluded.Count} occluded by neighbours but resolved on their own collider, failed: {string.Join(", ", failed)}");
            if (occluded.Count > 0) Info("occluded (select from list): " + string.Join(", ", occluded));
            var pc = cat.GetWhole("Pubococcygeus_L");
            if (BoneExplorerValidation.RayIntoConcept(sel, pc, out _, out var h))
            {
                var w = sel.ResolveConcept(h, SelectionLevel.WholeBone); var r = sel.ResolveConcept(h, SelectionLevel.Region); var d = sel.ResolveConcept(h, SelectionLevel.Detail);
                Check(w == pc && r == pc && d != null && d.PrimaryStructureId == "Pubococcygeus_L", $"muscle click levels: whole={w?.Key} region={r?.Key} detail={d?.Key}");
            }
            var spine = cat.Get("OsCoxa_L:ischial_spine.L");
            Check(BoneExplorerValidation.RayIntoConcept(sel, spine, out _, out var hb) && sel.ResolveConcept(hb, SelectionLevel.Detail) == spine, "bone detail selection unchanged with muscles present");

            // highlight exactness for every entry incl. groups / bilateral
            int leak = 0;
            foreach (var e in cat.Entries.Where(x => x.Kind != ConceptEntryKind.Landmark))
            {
                sel.Select(e);
                foreach (var b in sel.Bindings)
                {
                    var exp = new HashSet<int>(); foreach (var p in e.Parts) if (p.StructureId == b.StructureId) foreach (var id in p.AtomicIds) exp.Add(id);
                    for (int id = 0; id < RegionMeshBinding.MaxRegions; id++) if ((b.SelectedValue(id) > 0f) != exp.Contains(id)) leak++;
                }
            }
            Check(leak == 0, $"highlight masks exact for {cat.Entries.Count(x => x.Kind != ConceptEntryKind.Landmark)} entries (bones + muscles), mismatches {leak}");
            var lev = cat.Get("group:levator_ani"); sel.Select(lev);
            var levOn = sel.Bindings.Where(b => b.IsHighlighted).Select(b => b.StructureId).OrderBy(x => x).ToList();
            Check(levOn.Count == 6 && levOn.All(x => x.StartsWith("Pubococcygeus") || x.StartsWith("Puborectalis") || x.StartsWith("Iliococcygeus")), "levator ani group = 6 meshes: " + string.Join(",", levOn));
            var levL = cat.Get("group:levator_ani.L"); sel.Select(levL);
            Check(sel.Bindings.Count(b => b.IsHighlighted) == 3 && sel.Bindings.Where(b => b.IsHighlighted).All(b => b.StructureId.EndsWith("_L")), "left levator ani = 3 left meshes");
            var bil = cat.Get("bilateral:obturator_internus"); sel.Select(bil);
            Check(bil != null && sel.GetBinding("ObturatorInternus_L").IsHighlighted && sel.GetBinding("ObturatorInternus_R").IsHighlighted && sel.Bindings.Count(b => b.IsHighlighted) == 2, "bilateral obturator internus = 2 meshes");
            Check(pc.PartOf.Contains(cat.Get("group:levator_ani")) && pc.PartOf.Contains(cat.Get("bilateral:pubococcygeus")), "left pubococcygeus lists levator ani and bilateral pubococcygeus as parents");
            sel.Clear();
            Check(sel.Bindings.All(b => !b.IsHighlighted), "clear restores all 24 meshes");

            // visibility / layers / ghost
            var vis = explorer.Visibility;
            vis.SetLayerVisible("Muscles", false);
            Check(sel.Bindings.All(b => (db.GetMesh(b.StructureId).layer == "Muscles") != b.Renderer.enabled) && sel.Bindings.Where(b => db.GetMesh(b.StructureId).layer == "Muscles").All(b => !b.Collider.enabled),
                "muscle layer hidden (renderers + colliders), bones visible");
            vis.SetLayerVisible("Muscles", true); vis.SetLayerVisible("Bones", false);
            Check(sel.Bindings.All(b => (db.GetMesh(b.StructureId).layer == "Bones") != b.Renderer.enabled), "bone layer hidden, muscles visible");
            vis.ShowAll(); vis.SetVisible("Coccygeus_R", false);
            Check(!sel.GetBinding("Coccygeus_R").Renderer.enabled && sel.GetBinding("Coccygeus_L").Renderer.enabled, "individual muscle hide");
            vis.SetGroupVisible("muscles_superficial", false);
            Check(!vis.IsGroupVisible("muscles_superficial") && vis.IsGroupVisible("muscles_deep"), "superficial muscle group hidden, deep visible");
            vis.ShowAll();
            sel.SelectByKey("ObturatorInternus_R:*"); vis.SetGhost(true);
            Check(sel.GetBinding("ObturatorInternus_R").Renderer.sharedMaterial == sel.GetBinding("ObturatorInternus_R").DefaultMaterial &&
                  sel.GetBinding("Coccygeus_L").Renderer.sharedMaterial == sel.GetBinding("Coccygeus_L").GhostMaterial &&
                  sel.GetBinding("OsCoxa_L").Renderer.sharedMaterial.renderQueue >= 3000, "ghost: selected muscle opaque, other muscles use muscle ghost, bones use bone ghost");
            vis.SetGhost(false);
            Check(sel.Bindings.All(b => b.Renderer.sharedMaterial == b.DefaultMaterial), "ghost off restores bone and muscle materials");
            sel.Clear();

            // terminology
            int miss = 0; bool tr = false, pt = false;
            foreach (var e in cat.Entries.Where(x => x.Layer == "Muscles"))
            {
                foreach (var l in new[] { AnatomyLanguage.English, AnatomyLanguage.Turkish, AnatomyLanguage.Portuguese }) if (!e.Name.Has(l)) { miss++; rep.AppendLine("WARN  missing " + l + ": " + e.Key); }
                if (e.Name.tr.IndexOfAny("ıİğüşöçĞÜŞÖÇ".ToCharArray()) >= 0) tr = true;
                if (e.Name.pt.IndexOfAny("ãõáéíóúçâêô".ToCharArray()) >= 0) pt = true;
            }
            Check(miss == 0 && tr && pt, "muscle entries have EN/TR/PT names with Turkish/Portuguese characters (e.g. " + pc.Name.tr + " / " + pc.Name.pt + " / " + pc.Name.la + ")");
            Check(db.missing.Count == 5 && db.missing.All(x => !string.IsNullOrEmpty(x.name.tr)), "5 missing structures listed with names: " + string.Join(", ", db.missing.Select(x => x.conceptId)));
            Check(db.references.Count >= 8, "textbook attachment references: " + db.references.Count);
            Info("catalog: " + cat.Entries.Count + " entries; muscle entries " + cat.Entries.Count(x => x.Layer == "Muscles") + "; groups " + cat.Entries.Count(x => x.Kind == ConceptEntryKind.Group));

            rep.Insert(0, "RESULT: " + (fails == 0 ? "PASS" : fails + " FAIL") + "\n");
            File.WriteAllText(ReportPath, rep.ToString(), new UTF8Encoding(false));
            EditorSceneManager.OpenScene(BoneMuscleExplorerSetup.ScenePath, OpenSceneMode.Single);
            return fails;
        }

        /// <summary>Ray against the structure's own MeshCollider only (checks triangle -> atom mapping for occluded contact patches).</summary>
        internal static bool OwnColliderRay(AnatomySelectionService sel, ConceptEntry e)
        {
            var part = e.Parts[0]; var b = sel.GetBinding(part.StructureId); var mesh = b.LookupMesh;
            var v = mesh.vertices; var n = mesh.normals; var t = mesh.triangles; var tr = b.transform;
            for (int k = 0; k < t.Length / 3; k++)
            {
                if (Array.IndexOf(part.AtomicIds, b.GetAtomIdForTriangle(k)) < 0) continue;
                var c = tr.TransformPoint((v[t[3 * k]] + v[t[3 * k + 1]] + v[t[3 * k + 2]]) / 3f);
                var nw = tr.TransformDirection((n[t[3 * k]] + n[t[3 * k + 1]] + n[t[3 * k + 2]]).normalized).normalized;
                if (b.Collider.Raycast(new Ray(c + nw * 0.01f, -nw), out var hit, 0.02f) && sel.TryResolveHit(hit, out var h) && Array.IndexOf(part.AtomicIds, h.AtomicId) >= 0)
                    return true;
            }
            return false;
        }

        public static void CaptureScreenshots()
        {
            Directory.CreateDirectory(ScreensFolder);
            EditorSceneManager.OpenScene(BoneMuscleExplorerSetup.ScenePath, OpenSceneMode.Single);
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
                Shot("m01_startup_anterior_EN.png");
                sel.Select(cat.Get("group:levator_ani")); explorer.Orbit.SetView(AnatomicalView.Inferior); ExplorerLanguage.Current = AnatomyLanguage.Turkish;
                Shot("m02_levator_ani_inferior_TR.png");
                sel.Select(cat.GetWhole("Pubococcygeus_L")); explorer.Orbit.SetView(AnatomicalView.Superior); ExplorerLanguage.Current = AnatomyLanguage.Portuguese;
                Shot("m03_pubococcygeus_L_superior_PT.png");
                vis.SetLayerVisible("Bones", false); sel.Select(cat.Get("bilateral:obturator_internus")); explorer.Orbit.SetView(AnatomicalView.Superior); ExplorerLanguage.Current = AnatomyLanguage.Latin;
                Shot("m04_muscles_only_obturator_bilateral_LA.png");
                vis.ShowAll(); sel.Select(cat.Get("group:superficial_perineal_muscles")); explorer.Orbit.SetView(AnatomicalView.Inferior); ExplorerLanguage.Current = AnatomyLanguage.English;
                Shot("m05_superficial_perineal_inferior_EN.png");
                sel.Select(cat.GetWhole("Coccygeus_R")); vis.SetGhost(true); explorer.Orbit.SetView(AnatomicalView.Posterior);
                Shot("m06_coccygeus_R_ghost_posterior_EN.png");
                vis.SetGhost(false); vis.SetLayerVisible("Muscles", false); sel.Select(cat.Get("OsCoxa_L:ischial_spine.L")); explorer.Orbit.SetView(AnatomicalView.Superior);
                Shot("m07_muscles_hidden_bone_detail_EN.png");
            }
            finally
            {
                ui.Teardown(); cam.targetTexture = null; rt.Release(); ExplorerLanguage.Current = AnatomyLanguage.English;
                EditorSceneManager.OpenScene(BoneMuscleExplorerSetup.ScenePath, OpenSceneMode.Single);
            }
        }
    }
}
