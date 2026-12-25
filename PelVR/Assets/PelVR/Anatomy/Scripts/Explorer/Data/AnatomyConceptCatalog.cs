using System;
using System.Collections.Generic;
using UnityEngine;

namespace PelVR.Anatomy.Explorer
{
    /// <summary>WholeBone = whole physical mesh of any layer (bone or muscle).</summary>
    public enum ConceptEntryKind { WholeBone, Region, ContactMask, SchematicRegion, Bilateral, JointGroup, Landmark, Group, SourceSubdivision }

    /// <summary>Atomic ids of one concept on one physical mesh.</summary>
    public sealed class ConceptPart
    {
        public readonly string StructureId;
        public readonly int[] AtomicIds;
        public readonly bool WholeMesh;
        public ConceptPart(string structureId, int[] atomicIds, bool wholeMesh)
        {
            StructureId = structureId; AtomicIds = atomicIds; WholeMesh = wholeMesh;
        }
    }

    /// <summary>
    /// One selectable item. A concept may span several meshes (joints, bilateral) and several atomic regions;
    /// it never assumes one concept = one mesh or one region.
    /// </summary>
    public sealed class ConceptEntry
    {
        public string Key;
        public ConceptEntryKind Kind;
        public string ConceptId;
        public string Side;               // L, R, midline, both
        public LocalizedName Name;
        public TermRecord Term;           // may be null (composite labels)
        public string SourcePages;
        public string ValidationStatus;
        public string Note;
        public string PrimaryStructureId;
        public string Layer = "Bones";
        public int FaceCount;
        public readonly List<ConceptPart> Parts = new List<ConceptPart>();
        public readonly List<ConceptEntry> PartOf = new List<ConceptEntry>();
        public readonly List<ConceptEntry> Contains = new List<ConceptEntry>();
        public LandmarkRecord Landmark;   // Kind == Landmark
        public string[] LandmarkIds = Array.Empty<string>();

        public string GetName(AnatomyLanguage language) => Name != null ? Name.Get(language) : Key;

        public bool TouchesStructure(string structureId)
        {
            foreach (var p in Parts) if (p.StructureId == structureId) return true;
            return false;
        }
    }

    /// <summary>
    /// Runtime index built from <see cref="AnatomyConceptDatabase"/>:
    /// keys, part-of/contains relations and (structureId, atomicId) -> concepts lookups.
    /// Pure C#: usable from desktop input, XR input, tests and editor tools.
    /// </summary>
    public sealed class AnatomyConceptCatalog
    {
        public readonly AnatomyConceptDatabase Database;
        public readonly List<ConceptEntry> Entries = new List<ConceptEntry>();
        private readonly Dictionary<string, ConceptEntry> byKey = new Dictionary<string, ConceptEntry>(StringComparer.Ordinal);
        private readonly Dictionary<string, ConceptEntry> wholeByStructure = new Dictionary<string, ConceptEntry>(StringComparer.Ordinal);
        private readonly Dictionary<string, Dictionary<int, List<ConceptEntry>>> byAtom =
            new Dictionary<string, Dictionary<int, List<ConceptEntry>>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Dictionary<int, int>> atomFaces = new Dictionary<string, Dictionary<int, int>>(StringComparer.Ordinal);
        private static readonly List<ConceptEntry> Empty = new List<ConceptEntry>();

        public AnatomyConceptCatalog(AnatomyConceptDatabase database)
        {
            Database = database;
            if (database == null) return;
            database.InvalidateIndex();
            Build();
        }

        public ConceptEntry Get(string key) => key != null && byKey.TryGetValue(key, out var e) ? e : null;
        public ConceptEntry GetWhole(string structureId) => structureId != null && wholeByStructure.TryGetValue(structureId, out var e) ? e : null;

        /// <summary>Region-level concepts (excluding the whole bone) containing the atomic region, any order.</summary>
        public List<ConceptEntry> ConceptsAt(string structureId, int atomId)
        {
            if (structureId != null && byAtom.TryGetValue(structureId, out var d) && d.TryGetValue(atomId, out var list)) return list;
            return Empty;
        }

        /// <summary>
        /// Deterministic concept choice for a hit atom.
        /// WholeBone -> the bone. Region -> the largest region concept (excluding contact masks and schematic bands).
        /// Detail -> the smallest concept of any kind. Ties -> ordinal key order.
        /// </summary>
        public ConceptEntry Resolve(string structureId, int atomId, SelectionLevel level)
        {
            var whole = GetWhole(structureId);
            if (level == SelectionLevel.WholeBone) return whole;
            ConceptEntry best = null;
            foreach (var e in ConceptsAt(structureId, atomId))
            {
                if (level == SelectionLevel.Region && e.Kind != ConceptEntryKind.Region) continue;
                if (best == null) { best = e; continue; }
                int cmp = level == SelectionLevel.Region ? e.FaceCount.CompareTo(best.FaceCount) : best.FaceCount.CompareTo(e.FaceCount);
                if (cmp > 0 || (cmp == 0 && string.CompareOrdinal(e.Key, best.Key) < 0)) best = e;
            }
            if (best == null && level == SelectionLevel.Region) return whole;   // e.g. muscles: region level = whole muscle
            return best ?? whole;
        }

        /// <summary>All concepts at a hit point, smallest first (for "choose a related concept").</summary>
        public List<ConceptEntry> CandidatesAt(string structureId, int atomId)
        {
            var list = new List<ConceptEntry>(ConceptsAt(structureId, atomId));
            list.Sort((a, b) => a.FaceCount != b.FaceCount ? a.FaceCount.CompareTo(b.FaceCount) : string.CompareOrdinal(a.Key, b.Key));
            var whole = GetWhole(structureId);
            if (whole != null) list.Add(whole);
            return list;
        }

        private void Add(ConceptEntry e)
        {
            if (byKey.ContainsKey(e.Key)) { Debug.LogWarning("[PelVR Explorer] duplicate concept key " + e.Key); return; }
            byKey[e.Key] = e;
            Entries.Add(e);
        }

        private static string Validation(string s) => string.IsNullOrEmpty(s) ? "proposed_unverified" : s;

        private void Build()
        {
            var db = Database;
            foreach (var m in db.meshes)
            {
                var faces = new Dictionary<int, int>();
                var all = new int[m.atoms.Count];
                for (int i = 0; i < m.atoms.Count; i++) { faces[m.atoms[i].id] = m.atoms[i].faces; all[i] = m.atoms[i].id; }
                atomFaces[m.structureId] = faces;
                byAtom[m.structureId] = new Dictionary<int, List<ConceptEntry>>();

                var whole = new ConceptEntry
                {
                    Key = m.structureId + ":*", Kind = ConceptEntryKind.WholeBone, ConceptId = m.wholeConceptId, Side = m.wholeSide,
                    Name = m.wholeName, Term = db.GetTerm(m.wholeConceptId), SourcePages = m.wholeSourcePages,
                    ValidationStatus = m.layer == "Bones" ? "registration_verified_geometry" : "proposed_unverified", Note = m.wholeNote,
                    PrimaryStructureId = m.structureId, FaceCount = m.faceCount, Layer = m.layer
                };
                whole.Parts.Add(new ConceptPart(m.structureId, all, true));
                Add(whole);
                wholeByStructure[m.structureId] = whole;

                foreach (var s in m.selections)
                {
                    var term = db.GetTerm(s.conceptId);
                    var kind = ConceptEntryKind.Region;
                    var st = !string.IsNullOrEmpty(s.selectionType) ? s.selectionType : (term != null ? term.selectionType : "");
                    if (st == "contact_region_mask") kind = ConceptEntryKind.ContactMask;
                    else if (st == "schematic_band") kind = ConceptEntryKind.SchematicRegion;
                    else if (st == "source_subdivision") kind = ConceptEntryKind.SourceSubdivision;
                    var e = new ConceptEntry
                    {
                        Key = s.selectionId, Kind = kind, ConceptId = s.conceptId, Side = s.side, Name = s.name, Term = term,
                        SourcePages = s.sourcePages, ValidationStatus = Validation(s.validationStatus),
                        Note = term != null ? term.implementationNote : "", PrimaryStructureId = m.structureId, FaceCount = s.faceCount, Layer = m.layer
                    };
                    e.Parts.Add(new ConceptPart(m.structureId, s.atomicIds, false));
                    Add(e);
                    foreach (var a in s.atomicIds)
                    {
                        if (!byAtom[m.structureId].TryGetValue(a, out var list)) byAtom[m.structureId][a] = list = new List<ConceptEntry>();
                        list.Add(e);
                    }
                }
            }

            // Part-of / contains within each mesh (strict atom subsets).
            foreach (var m in db.meshes)
            {
                var local = Entries.FindAll(x => x.PrimaryStructureId == m.structureId && x.Parts.Count == 1);
                foreach (var a in local)
                foreach (var b in local)
                {
                    if (a == b) continue;
                    if (IsStrictSubset(a.Parts[0].AtomicIds, b.Parts[0].AtomicIds)) { a.PartOf.Add(b); b.Contains.Add(a); }
                }
            }

            foreach (var g in db.bilateral) AddGroup(g, ConceptEntryKind.Bilateral);
            foreach (var g in db.jointGroups) AddGroup(g, g.groupKind == "structure_group" ? ConceptEntryKind.Group : ConceptEntryKind.JointGroup);

            foreach (var l in db.landmarks)
            {
                var e = new ConceptEntry
                {
                    Key = "landmark:" + l.id, Kind = ConceptEntryKind.Landmark, ConceptId = l.conceptId, Side = l.side, Name = l.name,
                    Term = db.GetTerm(l.conceptId), ValidationStatus = l.status, Note = l.note, PrimaryStructureId = l.parent, Landmark = l
                };
                var t = e.Term;
                e.SourcePages = t != null ? t.sourcePages : "";
                Add(e);
            }

            foreach (var e in Entries)
            {
                e.PartOf.Sort((a, b) => a.FaceCount.CompareTo(b.FaceCount));
                e.Contains.Sort((a, b) => b.FaceCount.CompareTo(a.FaceCount));
            }
        }

        private void AddGroup(ConceptGroup g, ConceptEntryKind kind)
        {
            var e = new ConceptEntry
            {
                Key = g.key, Kind = kind, ConceptId = g.conceptId, Side = string.IsNullOrEmpty(g.side) ? "both" : g.side, Name = g.name,
                Term = Database.GetTerm(g.conceptId), SourcePages = g.sourcePages, ValidationStatus = "proposed_unverified", Note = g.note,
                LandmarkIds = g.landmarks ?? Array.Empty<string>()
            };
            if (kind == ConceptEntryKind.Bilateral)
            {
                // all sided selections of this concept, or the whole meshes for whole-bone concepts
                foreach (var m in Database.meshes)
                {
                    if (g.wholeMesh)
                    {
                        if (m.wholeConceptId == g.conceptId) Merge(e, GetWhole(m.structureId));
                        continue;
                    }
                    foreach (var s in m.selections)
                        if (s.conceptId == g.conceptId && (s.side == "L" || s.side == "R")) Merge(e, Get(s.selectionId));
                }
            }
            else
            {
                foreach (var id in g.members) Merge(e, Get(id));
            }
            if (e.Parts.Count == 0) { Debug.LogWarning("[PelVR Explorer] group without geometry: " + g.key); return; }
            e.PrimaryStructureId = e.Parts[0].StructureId;
            var firstMesh = Database.GetMesh(e.PrimaryStructureId);
            e.Layer = firstMesh != null ? firstMesh.layer : "Bones";
            Add(e);
            foreach (var p in e.Parts)
            {
                // a member region is "part of" the joint / bilateral concept
                foreach (var member in Entries)
                    if (member != e && member.Parts.Count == 1 && member.Parts[0].StructureId == p.StructureId &&
                        SameSet(member.Parts[0].AtomicIds, p.AtomicIds) && !member.PartOf.Contains(e))
                    { member.PartOf.Add(e); e.Contains.Add(member); }
            }
        }

        private static void Merge(ConceptEntry target, ConceptEntry src)
        {
            if (src == null) return;
            foreach (var p in src.Parts) target.Parts.Add(p);
            target.FaceCount += src.FaceCount;
        }

        private static bool IsStrictSubset(int[] a, int[] b)
        {
            if (a.Length >= b.Length) return false;
            foreach (var x in a) if (Array.IndexOf(b, x) < 0) return false;
            return true;
        }

        private static bool SameSet(int[] a, int[] b)
        {
            if (a.Length != b.Length) return false;
            foreach (var x in a) if (Array.IndexOf(b, x) < 0) return false;
            return true;
        }
    }
}
