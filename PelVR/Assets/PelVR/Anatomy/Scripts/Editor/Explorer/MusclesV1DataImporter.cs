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

        public static void Append(AnatomyConceptDatabase db, StringBuilder log)
        {
            string Read(string f) => File.ReadAllText(f, new UTF8Encoding(false));
            var regions = Obj(Parse(Read(MuscleFolder + "/PelVR_Muscles_Regions.json")));
            var index = Obj(Parse(Read(MuscleFolder + "/PelVR_Muscles_ExplorerIndex.json")));
            var attach = Obj(Parse(Read(MuscleFolder + "/PelVR_Muscles_Attachments.json")));
            var csv = BonesV1DataImporter.ParseCsv(Read(MuscleFolder + "/PelVR_Muscles_Terminology.csv").TrimStart('\uFEFF'));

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
                    reviewStatus = C("review_status"), genderPt = C("gender_pt"), genderLa = C("gender_la"), assetStatus = C("asset_status_muscles_v1")
                };
                int i = db.terms.FindIndex(x => x.conceptId == t.conceptId);
                if (i >= 0) { db.terms[i] = t; replaced++; } else { db.terms.Add(t); added++; }
            }
            log.AppendLine($"INFO  muscle terminology: {added} added, {replaced} replaced");

            var wholeKey = new Dictionary<string, string>(StringComparer.Ordinal);
            int meshCount = 0, atomCount = 0;
            foreach (var mo in Arr(Get(regions, "meshes")))
            {
                var m = Obj(mo);
                var set = new MeshRegionSet
                {
                    structureId = S(m, "structure_id"), meshObject = S(m, "mesh_object"), faceCount = (int)N(m, "face_count"), layer = "Muscles",
                    visibilityGroup = "muscles_" + S(m, "depth_layer"), geometrySource = S(m, "geometry_source"), licensePending = true
                };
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
                    if (S(c, "selection_type") == "whole_muscle")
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
            string MapMember(string id) => wholeKey.TryGetValue(id, out var k) ? k : id;
            foreach (var go in Arr(Get(index, "groups")))
            {
                var g = Obj(go);
                var members = Strings(Get(g, "members"));
                for (int i = 0; i < members.Length; i++) members[i] = MapMember(members[i]);
                db.jointGroups.Add(new ConceptGroup
                {
                    key = S(g, "key"), conceptId = S(g, "concept_id"), side = S(g, "side"), members = members, groupKind = "structure_group",
                    name = BonesV1DataImporter.Names(Get(g, "names")), sourcePages = S(g, "source_pdf_pages"), note = S(g, "note")
                });
            }
            foreach (var bo in Arr(Get(index, "bilateral")))
            {
                var g = Obj(bo);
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
                var term = db.GetTerm(cid);
                db.missing.Add(new MissingStructure { conceptId = cid, reason = S(m, "reason"), name = term != null ? term.name : new LocalizedName { en = cid } });
            }
            foreach (var ao in Arr(Get(attach, "attachments")))
            {
                var a = Obj(ao);
                var tb = Get(a, "textbook_reference") as Dictionary<string, object>;
                if (tb == null) continue;
                db.references.Add(new StructureReference { structureId = S(a, "structure_id"), origin = S(tb, "origin"), insertion = S(tb, "insertion"), source = S(tb, "source"), url = S(tb, "url") });
            }
            if (File.Exists(UiStringsPath))
                foreach (var uo in Arr(Get(Obj(Parse(Read(UiStringsPath))), "ui_strings")))
                {
                    var u = Obj(uo);
                    db.uiStrings.RemoveAll(x => x.key == S(u, "key"));
                    db.uiStrings.Add(new UiString { key = S(u, "key"), text = BonesV1DataImporter.Names(Get(u, "names")) });
                }
            db.InvalidateIndex();
            Check(log, meshCount == 17, "17 muscle meshes appended (" + meshCount + ")");
            Check(log, wholeKey.Count == 17, "17 whole-muscle concepts (" + wholeKey.Count + ")");
            Info(log, "muscle atomic regions: " + atomCount + ", groups: " + db.jointGroups.FindAll(g => g.groupKind == "structure_group").Count + ", missing: " + db.missing.Count);
            var keys = new HashSet<string>();
            foreach (var m in db.meshes) { keys.Add(m.structureId + ":*"); foreach (var s in m.selections) keys.Add(s.selectionId); }
            foreach (var g in db.jointGroups) foreach (var id in g.members) if (!keys.Contains(id)) Check(log, false, "group " + g.key + " member " + id);
        }

        private static void Check(StringBuilder log, bool ok, string msg) => log.AppendLine((ok ? "OK    " : "FAIL  ") + msg);
        private static void Info(StringBuilder log, string msg) => log.AppendLine("INFO  " + msg);
    }
}
