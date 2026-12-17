using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using static PelVR.Anatomy.Explorer.EditorTools.MiniJson;

namespace PelVR.Anatomy.Explorer.EditorTools
{
    /// <summary>
    /// Builds the combined Bones + Muscles database used by the local Bone &amp; Muscle Explorer:
    /// imports Bones_v1 into the local database, then appends the Muscles_v1 module (same schema, layer = Muscles).
    /// The Bones-only database and scene are not touched.
    /// </summary>
    public static class MusclesV1DataImporter
    {
        public const string LocalFolder = "Assets/PelVR/Sandbox/Burcu/LocalLicensePending";
        public const string MuscleFolder = LocalFolder + "/Muscles_v1";
        public const string CombinedDatabasePath = LocalFolder + "/PelVR_BonesMuscles_ConceptDatabase.asset";
        public const string UiStringsPath = "Assets/PelVR/Anatomy/Data/Explorer/PelVR_Explorer_UIStrings_Muscles.json";

        public static AnatomyConceptDatabase ImportCombined(StringBuilder log)
        {
            var db = BonesV1DataImporter.Import(log, CombinedDatabasePath);
            Append(db, log);
            db.InvalidateIndex();
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            return db;
        }

        /// <summary>Describes one soft-tissue data module (Regions / ExplorerIndex / Attachments / Terminology) in the shared schema.</summary>
        public sealed class Module
        {
            public string Label = "muscle";
            public string RegionsPath, IndexPath, AttachmentsPath, TerminologyPath, UiStringsPath;
            public string AssetStatusColumn = "asset_status_muscles_v1";
            public string DefaultLayer = "Muscles";
            public Func<Dictionary<string, object>, string> VisibilityGroup = m => "muscles_" + S(m, "depth_layer");
            /// <summary>Mesh filter (e.g. drop licence-pending meshes whose FBX is not present).</summary>
            public Func<Dictionary<string, object>, bool> Include = m => true;
            public int ExpectedMeshes = -1;
        }

        public static Module MuscleModule() => new Module
        {
            RegionsPath = MuscleFolder + "/PelVR_Muscles_Regions.json", IndexPath = MuscleFolder + "/PelVR_Muscles_ExplorerIndex.json",
            AttachmentsPath = MuscleFolder + "/PelVR_Muscles_Attachments.json", TerminologyPath = MuscleFolder + "/PelVR_Muscles_Terminology.csv",
            UiStringsPath = UiStringsPath, ExpectedMeshes = 17
        };

        public static void Append(AnatomyConceptDatabase db, StringBuilder log) => AppendModule(db, log, MuscleModule());

        public static int AppendModule(AnatomyConceptDatabase db, StringBuilder log, Module mod)
        {
            string Read(string f) => File.ReadAllText(f, new UTF8Encoding(false));
            var regions = Obj(Parse(Read(mod.RegionsPath)));
            var index = Obj(Parse(Read(mod.IndexPath)));
            var attach = Obj(Parse(Read(mod.AttachmentsPath)));
            var csv = BonesV1DataImporter.ParseCsv(Read(mod.TerminologyPath).TrimStart('\uFEFF'));

            // terminology: muscle rows replace/extend catalog rows by concept id
            var header = csv[0];
            int Col(string n) => Array.IndexOf(header, n);
            int added = 0, replaced = 0;
            for (int r = 1; r < csv.Count; r++)
            {
                var row = csv[r];
                if (row.Length < header.Length || string.IsNullOrEmpty(row[0])) continue;
                string C(string n) { int c = Col(n); return c >= 0 && c < row.Length ? row[c] : ""; }
                var t = new TermRecord
                {
                    conceptId = C("concept_id"), layer = C("layer_proposed"), selectionType = C("selection_type"), laterality = C("laterality"),
                    parentConcept = C("parent_concept"), name = new LocalizedName { en = C("name_en"), pt = C("name_pt_pt"), tr = C("name_tr"), la = C("name_la") },
                    sourcePages = C("course_pdf_pages"), sourceKind = C("source_kind"), implementationNote = C("implementation_note"),
                    reviewStatus = C("review_status"), genderPt = C("gender_pt"), genderLa = C("gender_la"), assetStatus = C(mod.AssetStatusColumn)
                };
                int i = db.terms.FindIndex(x => x.conceptId == t.conceptId);
                if (i >= 0) { db.terms[i] = t; replaced++; } else { db.terms.Add(t); added++; }
            }
            log.AppendLine($"INFO  {mod.Label} terminology: {added} added, {replaced} replaced");

            var wholeKey = new Dictionary<string, string>(StringComparer.Ordinal);
            int meshCount = 0, atomCount = 0;
            var included = new HashSet<string>(StringComparer.Ordinal);
            foreach (var mo in Arr(Get(regions, "meshes")))
            {
                var m = Obj(mo);
                if (!mod.Include(m)) continue;
                var layer = S(m, "layer");
                var set = new MeshRegionSet
                {
                    structureId = S(m, "structure_id"), meshObject = S(m, "mesh_object"), faceCount = (int)N(m, "face_count"), layer = string.IsNullOrEmpty(layer) ? mod.DefaultLayer : layer,
                    visibilityGroup = mod.VisibilityGroup(m), geometrySource = S(m, "geometry_source"), licensePending = Get(m, "license_pending") is bool lp ? lp : true
                };
                included.Add(set.structureId);
                var faces = new Dictionary<int, int>();
                foreach (var kv in Obj(Get(m, "atomic_regions")))
                {
                    var a = Obj(kv.Value);
                    var atom = new AtomicRegion { id = int.Parse(kv.Key), part = S(a, "part"), details = Strings(Get(a, "details")), faces = (int)N(a, "faces") };
                    set.atoms.Add(atom); faces[atom.id] = atom.faces;
                }
                set.atoms.Sort((x, y) => x.id.CompareTo(y.id));
                atomCount += set.atoms.Count;
                foreach (var co in Arr(Get(m, "concepts")))
                {
                    var c = Obj(co);
                    var ids = new List<int>(); int fc = 0;
                    foreach (var x in Arr(Get(c, "atomic_ids"))) { int id = (int)(double)x; ids.Add(id); fc += faces.TryGetValue(id, out var f) ? f : 0; }
                    var st = S(c, "selection_type");
                    if (st == "whole_muscle" || st == "whole_structure")
                    {
                        set.wholeConceptId = S(c, "concept_id"); set.wholeSide = S(c, "side");
                        set.wholeName = BonesV1DataImporter.Names(Get(c, "names")); set.wholeSourcePages = S(c, "source_pdf_pages");
                        set.wholeNote = "Composite educational model; geometry " + set.geometrySource;
                        wholeKey[S(c, "selection_id")] = set.structureId + ":*";
                        continue;
                    }
                    set.selections.Add(new RegionSelection
                    {
                        selectionId = S(c, "selection_id"), conceptId = S(c, "concept_id"), side = S(c, "side"), sourceKey = S(c, "source_key"),
                        selectionType = S(c, "selection_type"), atomicIds = ids.ToArray(), faceCount = fc,
                        name = BonesV1DataImporter.Names(Get(c, "names")), sourcePages = S(c, "source_pdf_pages"), validationStatus = S(c, "validation_status")
                    });
                }
                db.meshes.RemoveAll(x => x.structureId == set.structureId);
                db.meshes.Add(set); meshCount++;
            }
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (var m in db.meshes) { known.Add(m.structureId + ":*"); foreach (var s in m.selections) known.Add(s.selectionId); }
            string MapMember(string id) => wholeKey.TryGetValue(id, out var k) ? k : id;
            int skippedMembers = 0;
            foreach (var go in Arr(Get(index, "groups")))
            {
                var g = Obj(go);
                var all = Strings(Get(g, "members"));
                var list = new List<string>();
                foreach (var x in all) { var id = MapMember(x); if (known.Contains(id)) list.Add(id); else skippedMembers++; }
                if (list.Count == 0) continue;
                var members = list.ToArray();
                db.jointGroups.Add(new ConceptGroup
                {
                    key = S(g, "key"), conceptId = S(g, "concept_id"), side = S(g, "side"), members = members, groupKind = "structure_group",
                    name = BonesV1DataImporter.Names(Get(g, "names")), sourcePages = S(g, "source_pdf_pages"), note = S(g, "note")
                });
            }
            foreach (var bo in Arr(Get(index, "bilateral")))
            {
                var g = Obj(bo);
                var bm = Strings(Get(g, "members"));
                if (bm.Length > 0 && Array.Exists(bm, x => !known.Contains(MapMember(x)))) continue;
                db.bilateral.Add(new ConceptGroup
                {
                    key = S(g, "key"), conceptId = S(g, "concept_id"), side = "both", wholeMesh = true,
                    name = BonesV1DataImporter.Names(Get(g, "names")), sourcePages = S(g, "source_pdf_pages")
                });
            }
            db.InvalidateIndex();
            foreach (var mo in Arr(Get(index, "missing")))
            {
                var m = Obj(mo);
                var cid = S(m, "concept_id");
                if (db.missing.Exists(x => x.conceptId == cid)) continue;
                var term = db.GetTerm(cid);
                var name = Get(m, "names") != null ? BonesV1DataImporter.Names(Get(m, "names")) : term != null ? term.name : new LocalizedName { en = cid };
                db.missing.Add(new MissingStructure { conceptId = cid, reason = S(m, "reason"), name = name });
            }
            foreach (var ao in Arr(Get(attach, "attachments")))
            {
                var a = Obj(ao);
                var tb = Get(a, "textbook_reference") as Dictionary<string, object>;
                if (tb == null || !included.Contains(S(a, "structure_id"))) continue;
                db.references.Add(new StructureReference { structureId = S(a, "structure_id"), origin = S(tb, "origin"), insertion = S(tb, "insertion"), source = S(tb, "source"), url = S(tb, "url") });
            }
            if (!string.IsNullOrEmpty(mod.UiStringsPath) && File.Exists(mod.UiStringsPath))
                foreach (var uo in Arr(Get(Obj(Parse(Read(mod.UiStringsPath))), "ui_strings")))
                {
                    var u = Obj(uo);
                    db.uiStrings.RemoveAll(x => x.key == S(u, "key"));
                    db.uiStrings.Add(new UiString { key = S(u, "key"), text = BonesV1DataImporter.Names(Get(u, "names")) });
                }
            db.InvalidateIndex();
            if (mod.ExpectedMeshes >= 0)
            {
                Check(log, meshCount == mod.ExpectedMeshes, $"{mod.ExpectedMeshes} {mod.Label} meshes appended ({meshCount})");
                Check(log, wholeKey.Count == mod.ExpectedMeshes, $"{mod.ExpectedMeshes} whole-structure {mod.Label} concepts ({wholeKey.Count})");
            }
            Info(log, $"{mod.Label} atomic regions: {atomCount}, groups: {db.jointGroups.FindAll(g => g.groupKind == "structure_group").Count}, missing: {db.missing.Count}, group members skipped (module not loaded): {skippedMembers}");
            var keys = new HashSet<string>();
            foreach (var m in db.meshes) { keys.Add(m.structureId + ":*"); foreach (var s in m.selections) keys.Add(s.selectionId); }
            foreach (var g in db.jointGroups) foreach (var id in g.members) if (!keys.Contains(id)) Check(log, false, "group " + g.key + " member " + id);
            return meshCount;
        }

        private static void Check(StringBuilder log, bool ok, string msg) => log.AppendLine((ok ? "OK    " : "FAIL  ") + msg);
        private static void Info(StringBuilder log, string msg) => log.AppendLine("INFO  " + msg);
    }
}
