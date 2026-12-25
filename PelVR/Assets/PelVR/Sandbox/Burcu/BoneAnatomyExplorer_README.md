# PelVR — Bone Anatomy Explorer (Bones_v1) — handoff

Date: 2026-12-10 · Branch: `feature/bone-anatomy-explorer` (from `a03a5bf`, not committed) · Editor used: Unity 6000.6.9f1 (repo baseline 6000.6.7f1; no team decision on upgrading).
All anatomical boundaries, landmarks and measurements are PROPOSED / UNVERIFIED.

## Open and use
1. Open the project in Unity 6000.6.9f1 and open `Assets/PelVR/Sandbox/Burcu/BoneAnatomyExplorer.unity`. Press Play.
2. Controls: left click = select · left drag = rotate · right/middle drag = pan · wheel = zoom · F = focus · Esc = clear · R = reset.
3. Top bar: language EN/TR/PT/LA, selection level (Whole bone / Region / Detail), Reset. Left: searchable structure list. Right: Info / Visibility / Measurements tabs. Bottom: standard anatomical views.
4. Rebuild (idempotent): PelVR > Bones > 1 Apply import settings · 2 Import data · 3 Create Bone Anatomy Explorer · 4 Validate · 5 Capture screenshots.
   Batch: `Unity.exe -batchmode -projectPath <PelVR> -executeMethod PelVR.Anatomy.Explorer.EditorTools.BoneExplorerValidation.BatchRunAll`

## Files (all new, under Assets/PelVR)
- Models/Bones_v1: PelVR_Bones.fbx (+ ThirdPartyAttribution.md, NIH CC BY-NC-SA 4.0)
- Data/Bones_v1: Regions/Landmarks/Measurements/Manifest JSON, Terminology CSV, Import_Guide.md, PelVR_Bones_ExplorerIndex.json (derived: whole-bone names, joint groups, bilateral groups, landmark/measurement names, UI strings), PelVR_Bones_ConceptDatabase.asset (generated)
- Shaders/PelVR_AnatomyRegionHighlight.shader (URP; region id from TEXCOORD2 with nointerpolation; 64-entry select/hover float arrays via MaterialPropertyBlock; instancing + stereo macros; ForwardLit + DepthOnly)
- Materials: M_PelVR_BoneRegion, _Ghost, M_PelVR_Measurement, M_PelVR_Landmark, M_PelVR_SchematicMarker
- Prefabs/PelVR_Bones.prefab (prefab variant of the FBX)
- Scripts/Explorer (namespace PelVR.Anatomy.Explorer):
  - Data: AnatomyConceptDatabase (ScriptableObject), AnatomyConceptCatalog (keys, part-of/contains, (structure, atom) -> concepts, deterministic level rules), ExplorerLanguage (shared language state), FbxUserProperties, ExplorerUtil
  - Regions: RegionMeshBinding (triangle -> atom lookup from the collider mesh's own triangles + uv3, highlight MPB), AnatomyVisibilityController (show/hide, groups, hide non-selected, ghost)
  - Selection: AnatomySelectionService (input-independent; TryResolveHit / SelectAtHit / Select / SetLevel / hover)
  - Measurements: LandmarkMarker, AnatomyMeasurementSystem (values in model-root mm, recomputed from bone transforms)
  - Interaction: AnatomyOrbitCamera (presentation only), DesktopAnatomyInput (Input System; UI blocks clicks)
  - UI: BoneExplorerUI (uGUI built from code, LegacyRuntime font, no TMP / third-party UI)
  - BoneAnatomyExplorer (composition root, Reset)
- Scripts/Editor/Explorer (namespace PelVR.Anatomy.Explorer.EditorTools): BonesV1FbxPostprocessor (scoped to Bones_v1/PelVR_Bones.fbx only), BonesV1DataImporter + MiniJson, BoneExplorerSetup, BoneExplorerValidation
- Sandbox/Burcu/BoneAnatomyExplorer.unity
Not modified: PelVR_Pelvis_Master.fbx, PelvisModel.prefab, PelvisTest.unity, existing scripts, team folders.

## Data architecture
- Atomic region ids are mesh-local; key = (structure_id, atomic_id). A concept = list of (structure, atom ids) parts, so concepts can overlap, nest, span meshes (joints) or sides (bilateral).
- Levels: Whole bone -> bone; Region -> largest region concept at the hit (contact masks / schematic bands excluded); Detail -> smallest concept. Ties: ordinal key. Info panel lists all concepts at the clicked point, "part of" and "contains" for choosing related concepts.
- Entry kinds: whole bone (7), region / contact mask / schematic band (66), bilateral (22), joint concepts (8; masks only, no cartilage/disc geometry), landmarks (20; 2 are schematic disc markers).
- Existing PelvicAnatomyStructure is kept on each bone (EN/TR/PT/LA). PelvisModelController is not used in the new prefab (its MPB tint would conflict with region highlighting).

## Validation (Library/PelVR_BonesValidation.txt, RESULT: PASS)
- Unity-imported FBX: 7 meshes, UV0/UV1/UV2 present, uv3 count = vertex count, all RegionIDs integer, 0 inconsistent triangles, region sets = JSON, triangles = JSON faces, 1 submesh each.
- Native registration: landmark positions match Blender rest within 0.01 mm (Unity = Blender (x, z, y)); +X patient left, -Z anterior, +Y superior confirmed.
- Ray tests into all 68 single-mesh region concepts pass; level behaviour checked (e.g. ischial spine: OsCoxa_L / ischium.L / ischial_spine.L).
- Highlight masks exact for 103 concepts; clear restores; bilateral and joint concepts span the right meshes; sacrum/coccyx disjoint.
- Language data EN/TR/PT complete; 6 entries without Latin; switching language keeps selection + highlight.
- Visibility, hide non-selected, ghost mode; measurements equal package values (Δ ≤ 0.04 mm / 0.03°), unchanged by presentation scale/rotation, recomputed after a reversible test rotation of Pivot_SI_L (rest pose restored).
- Old PelvisModel.prefab and PelvisTest.unity load.
- Screenshots: pelvic_model/unity_explorer_review (rendered by the editor camera in batch mode, UI on a ScreenSpaceCamera canvas).

## Not tested / limitations
- Interactive Play-mode mouse use was not automated (batch mode); logic was exercised through the same API in edit mode. Please confirm by pressing Play.
- Performance: 815k vertices, 590k triangles, ~87 MB mesh memory incl. CPU copies (Read/Write on); editor raycast + resolve ~0.5 ms. Quest not profiled. Collider = full render mesh.
- MaterialPropertyBlock on 7 renderers breaks SRP Batcher batching for those renderers (acceptable at 7 draws).
- Transverse inlet diameter not computed (no linea terminalis surface). Measurement values are model values, not textbook values.
- Batch run logged URP global-settings resource errors (TraceRenderingLayerMask.urtshader) from the URP package when rendering in batch mode; not from Explorer code.
- One obsolete-API warning in BoneExplorerValidation (FindObjectsByType sort mode).

## Unity auto changes (not intentional, not to be committed without team decision)
Opening with 6000.6.9f1 changed: ProjectVersion.txt (6000.6.7f1 -> 6000.6.9f1), Packages/manifest.json + packages-lock.json (com.unity.collab-proxy 2.13.6 -> 2.14.0). Earlier: ProjectAuditorSettings.asset (key order), URPProjectSettings.asset (+ m_ProjectSettingFolderPath). Patch copy: C:\Dev\PelVR_backups_20261210\unity_auto_changes.patch.

## XR readiness
XR Interaction Toolkit is not in this branch's manifest; no XR code was added. To connect later: an XR ray adapter calls `AnatomySelectionService.SelectAtHit(RaycastHit)` / `HoverAtHit` from the interactor's raycast hit; set the Explorer canvas to World Space. Headset compatibility and frame rate are untested.

## Muscle integration path
Export PelVR_Muscles.fbx with the same RegionID channel and JSON schema, import into its own Data folder, add its meshes to the database (meshes list) and bind them with RegionMeshBinding. Deformable muscles: add a SkinnedMeshRenderer binding that uses BakeMesh for collider/lookup and the same shader arrays; blend shapes keep uv3 unchanged.
