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
    /// Converts the Bones_v1 package (Regions/Landmarks/Measurements JSON, Terminology CSV, ExplorerIndex JSON)
    /// into AnatomyConceptDatabase. UTF-8 throughout. Re-running overwrites the same asset (idempotent).
    /// </summary>
    public static class BonesV1DataImporter
    {
        public const string DataFolder = "Assets/PelVR/Anatomy/Data/Bones_v1";
        public const string DatabasePath = DataFolder + "/PelVR_Bones_ConceptDatabase.asset";

        public static AnatomyConceptDatabase Import(StringBuilder log) => Import(log, DatabasePath);

        /// <summary>Imports Bones_v1 into the database asset at dbPath (created if missing).</summary>
        public static AnatomyConceptDatabase Import(StringBuilder log, string dbPath)
        {
            string Read(string f) => File.ReadAllText(Path.Combine(DataFolder, f), new UTF8Encoding(false));
            var regions = Obj(Parse(Read("PelVR_Bones_Regions.json")));
            var landmarks = Obj(Parse(Read("PelVR_Bones_Landmarks.json")));
            var measures = Obj(Parse(Read("PelVR_Bones_Measurements.json")));
            var index = Obj(Parse(Read("PelVR_Bones_ExplorerIndex.json")));
            var csv = ParseCsv(Read("PelVR_Anatomy_Terminology.csv").TrimStart('\uFEFF'));

            var db = AssetDatabase.LoadAssetAtPath<AnatomyConceptDatabase>(dbPath);
            bool create = db == null;
            if (create) db = ScriptableObject.CreateInstance<AnatomyConceptDatabase>();
            db.terms.Clear(); db.meshes.Clear(); db.jointGroups.Clear(); db.bilateral.Clear();
            db.landmarks.Clear(); db.measurements.Clear(); db.uiStrings.Clear(); db.missing.Clear(); db.references.Clear();

            db.packageVersion = S(regions, "version");
            db.statusNote = S(regions, "all_status");
            db.idScope = S(Obj(Get(regions, "id_scheme")), "atomic_id_scope");

            // terminology
            var header = csv[0];
            int Col(string n) => Array.IndexOf(header, n);
            for (int r = 1; r < csv.Count; r++)
            {
                var row = csv[r];
                if (row.Length < header.Length || string.IsNullOrEmpty(row[0])) continue;
                string C(string n) { int c = Col(n); return c >= 0 && c < row.Length ? row[c] : ""; }
                db.terms.Add(new TermRecord
                {
                    conceptId = C("concept_id"), layer = C("layer_proposed"), selectionType = C("selection_type"), laterality = C("laterality"),
                    parentConcept = C("parent_concept"),
                    name = new LocalizedName { en = C("name_en"), pt = C("name_pt_pt"), tr = C("name_tr"), la = C("name_la") },
                    sourcePages = C("course_pdf_pages"), sourceKind = C("source_kind"), implementationNote = C("implementation_note"),
                    reviewStatus = C("review_status"), genderPt = C("gender_pt"), genderLa = C("gender_la"), assetStatus = C("asset_status_bones_v1")
                });
            }

            var whole = Obj(Get(index, "whole_mesh"));
            foreach (var mo in Arr(Get(regions, "meshes")))
            {
                var m = Obj(mo);
                var set = new MeshRegionSet { structureId = S(m, "structure_id"), meshObject = S(m, "mesh_object"), faceCount = (int)N(m, "face_count"), layer = "Bones", geometrySource = "NIH 3D 3DPX-014841" };
                var faces = new Dictionary<int, int>();
                foreach (var kv in Obj(Get(m, "atomic_regions")))
                {
                    var a = Obj(kv.Value);
                    var atom = new AtomicRegion { id = int.Parse(kv.Key), part = S(a, "part"), details = Strings(Get(a, "details")), faces = (int)N(a, "faces") };
                    set.atoms.Add(atom);
                    faces[atom.id] = atom.faces;
                }
                set.atoms.Sort((x, y) => x.id.CompareTo(y.id));
                foreach (var co in Arr(Get(m, "concepts")))
                {
                    var c = Obj(co);
                    var ids = new List<int>();
                    int fc = 0;
                    foreach (var x in Arr(Get(c, "atomic_ids"))) { int id = (int)(double)x; ids.Add(id); fc += faces.TryGetValue(id, out var f) ? f : 0; }
                    set.selections.Add(new RegionSelection
                    {
                        selectionId = S(c, "selection_id"), conceptId = S(c, "concept_id"), side = S(c, "side"), sourceKey = S(c, "source_key"),
                        atomicIds = ids.ToArray(), faceCount = fc, name = Names(Get(c, "names")), sourcePages = S(c, "source_pdf_pages"),
                        validationStatus = S(c, "validation_status")
                    });
                }
                var w = Obj(Get(whole, set.structureId));
                set.wholeConceptId = S(w, "concept_id"); set.wholeSide = S(w, "side"); set.visibilityGroup = S(w, "group");
                set.wholeName = Names(Get(w, "names")); set.wholeSourcePages = S(w, "source_pdf_pages"); set.wholeNote = S(w, "note");
                if (string.IsNullOrEmpty(set.wholeName.en)) log.AppendLine("FAIL  no whole-mesh name for " + set.structureId);
                db.meshes.Add(set);
            }

            foreach (var go in Arr(Get(index, "groups")))
            {
                var g = Obj(go);
                db.jointGroups.Add(new ConceptGroup
                {
                    key = S(g, "key"), conceptId = S(g, "concept_id"), side = S(g, "side"), members = Strings(Get(g, "members")),
                    landmarks = Strings(Get(g, "landmarks")), name = Names(Get(g, "names")), sourcePages = S(g, "source_pdf_pages"), note = S(g, "note")
                });
            }
            foreach (var bo in Arr(Get(index, "bilateral")))
            {
                var g = Obj(bo);
                db.bilateral.Add(new ConceptGroup
                {
                    key = S(g, "key"), conceptId = S(g, "concept_id"), side = "both", wholeMesh = B(g, "whole_mesh"),
                    name = Names(Get(g, "names")), sourcePages = S(g, "source_pdf_pages")
                });
            }

            var lmNames = Obj(Get(index, "landmark_names"));
            foreach (var lo in Arr(Get(landmarks, "landmarks")))
            {
                var l = Obj(lo);
                var p = Arr(Get(l, "rest_world_mm"));
                var obj = S(l, "object");
                db.landmarks.Add(new LandmarkRecord
                {
                    id = S(l, "id"), objectName = obj, parent = S(l, "parent"), conceptId = S(l, "concept"), side = S(l, "side"),
                    status = S(l, "status"), note = S(l, "note"), schematic = obj.StartsWith("JM_", StringComparison.Ordinal),
                    restBlenderMm = new Vector3((float)(double)p[0], (float)(double)p[1], (float)(double)p[2]),
                    name = Names(Get(lmNames, S(l, "id")))
                });
            }

            var mNames = Obj(Get(index, "measurement_names"));
            foreach (var mo in Arr(Get(measures, "measurements")))
            {
                var m = Obj(mo);
                bool angle = Get(m, "model_deg") != null || S(m, "id").EndsWith("angle", StringComparison.Ordinal);
                var val = Get(m, angle ? "model_deg" : "model_mm");
                db.measurements.Add(new MeasurementRecord
                {
                    id = S(m, "id"), isAngle = angle, points = Strings(Get(m, "points")), hasModelValue = val is double,
                    modelValue = val is double d ? (float)d : 0f, requiresSurface = B(m, "requires_surface"), status = S(m, "status"),
                    textbookReference = S(m, "textbook_reference"), note = S(m, "note"), name = Names(Get(mNames, S(m, "id")))
                });
            }

            foreach (var uo in Arr(Get(index, "ui_strings")))
            {
                var u = Obj(uo);
                db.uiStrings.Add(new UiString { key = S(u, "key"), text = Names(Get(u, "names")) });
            }

            // consistency checks
            db.InvalidateIndex();
            int atoms = 0; foreach (var m in db.meshes) atoms += m.atoms.Count;
            Check(log, db.meshes.Count == 7, "7 meshes in Regions.json (" + db.meshes.Count + ")");
            Check(log, atoms == 104, "104 mesh-local atomic regions (" + atoms + ")");
            Check(log, db.terms.Count == 116, "116 terminology records (" + db.terms.Count + ")");
            Check(log, db.landmarks.Count == 20, "20 landmarks (" + db.landmarks.Count + ")");
            var selIds = new HashSet<string>();
            foreach (var m in db.meshes) foreach (var s in m.selections) selIds.Add(s.selectionId);
            foreach (var g in db.jointGroups) foreach (var id in g.members) Check(log, selIds.Contains(id), "group " + g.key + " member " + id);
            foreach (var m in db.meshes)
                foreach (var s in m.selections)
                    foreach (var id in s.atomicIds)
                        if (!m.atoms.Exists(a => a.id == id)) Check(log, false, s.selectionId + " atom " + id + " missing");
            int missingTerm = 0;
            foreach (var m in db.meshes) foreach (var s in m.selections) if (db.GetTerm(s.conceptId) == null) { missingTerm++; log.AppendLine("WARN  no terminology row for " + s.conceptId); }
            Check(log, missingTerm == 0, "every region concept has a terminology row");

            if (create) AssetDatabase.CreateAsset(db, dbPath);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            log.AppendLine("INFO  database written: " + dbPath);
            return db;
        }

        private static void Check(StringBuilder log, bool ok, string msg) => log.AppendLine((ok ? "OK    " : "FAIL  ") + msg);

        internal static LocalizedName Names(object o)
        {
            var d = Obj(o);
            var pt = S(d, "pt");
            if (string.IsNullOrEmpty(pt)) pt = S(d, "pt_pt");
            return new LocalizedName { en = S(d, "en"), tr = S(d, "tr"), pt = pt, la = S(d, "la") };
        }

        /// <summary>RFC 4180 CSV (quoted fields, embedded commas/quotes/newlines).</summary>
        public static List<string[]> ParseCsv(string text)
        {
            var rows = new List<string[]>();
            var row = new List<string>();
            var sb = new StringBuilder();
            bool q = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (q)
                {
                    if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { sb.Append('"'); i++; }
                    else if (c == '"') q = false;
                    else sb.Append(c);
                }
                else if (c == '"') q = true;
                else if (c == ',') { row.Add(sb.ToString()); sb.Clear(); }
                else if (c == '\r') { }
                else if (c == '\n') { row.Add(sb.ToString()); sb.Clear(); rows.Add(row.ToArray()); row.Clear(); }
                else sb.Append(c);
            }
            if (sb.Length > 0 || row.Count > 0) { row.Add(sb.ToString()); rows.Add(row.ToArray()); }
            return rows;
        }
    }
}
