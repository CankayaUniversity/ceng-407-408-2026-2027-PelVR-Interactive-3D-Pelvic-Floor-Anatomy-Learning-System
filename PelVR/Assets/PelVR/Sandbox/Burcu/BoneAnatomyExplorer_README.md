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
Opening with 6000.6.9f1 changed: ProjectVersion.txt (6000.6.7f1 -> 6000.6.9f1), Packages/manifest.json + packages-lock.json (com.unity.collab-proxy 2.13.6 -> 2.14.0). Earlier: ProjectAuditorSettings.asset (key order), URPProjectSettings.asset (+ m_ProjectSettingFolderPath).

## XR readiness
XR Interaction Toolkit is not in this branch's manifest; no XR code was added. To connect later: an XR ray adapter calls `AnatomySelectionService.SelectAtHit(RaycastHit)` / `HoverAtHit` from the interactor's raycast hit; set the Explorer canvas to World Space. Headset compatibility and frame rate are untested.

## Muscle integration path
Export PelVR_Muscles.fbx with the same RegionID channel and JSON schema, import into its own Data folder, add its meshes to the database (meshes list) and bind them with RegionMeshBinding. Deformable muscles: add a SkinnedMeshRenderer binding that uses BakeMesh for collider/lookup and the same shader arrays; blend shapes keep uv3 unchanged.

## Version 2 — Bone & Muscle Explorer (local module, licence pending)
- Version 1 (this scene, PelVR_Bones.prefab, Bones_v1 data) is unchanged and re-validated after the shared-code changes.
- Version 2 lives in `Assets/PelVR/Sandbox/Burcu/LocalLicensePending/` (excluded locally via `.git/info/exclude`): PelVR_Muscles.fbx + Muscles_v1 data, PelVR_Muscles.prefab, PelVR_BoneMuscle.prefab (nested bone + muscle prefabs), combined concept database, BoneMuscleAnatomyExplorer.unity. The muscle meshes come from Pelvic Visualiser (University of West Bohemia, MIT-licensed software record); redistribution permission for the mesh data is not yet confirmed, so none of these files may be committed or distributed. The folder's own `.meta` (GUID only) stays untracked because the project `.gitignore` re-includes `*.meta`; do not stage it.
- Build it: PelVR > Bones + Muscles (local) > 1 Import Combined Data, 2 Create Bone & Muscle Explorer. Batch validation: `-executeMethod PelVR.Anatomy.Explorer.EditorTools.BoneMuscleExplorerValidation.BatchRunAll`; player build: `...BatchBuildPlayer` (output in the git-ignored `Builds/` folder); runtime self-test: run the player with `-pelvrSelfTest -pelvrSelfTestOut <folder>`.
- Shared code (backward compatible): mesh layer, group and missing-structure data, per-mesh ghost/default materials, layer visibility, muscle list/groups/missing list and textbook + licence notes in the UI. Region level on a muscle selects the whole muscle; detail level selects model contact regions. Muscle contact regions are model proposals, not verified attachments.
- If the local folder is absent (e.g. on a teammate's clone), Version 1 compiles and runs unchanged.

## Version 3 — Bone, Muscle, Ligament & Joint Explorer (local)

- Menu: **PelVR > Bones + Muscles + Soft Tissue (local) > Create Version 3 Explorer**. It rebuilds Version 2 first and then creates the local scene `LocalLicensePending/BoneMuscleLigamentJointExplorer.unity` with `PelVR_BoneMuscleSoftTissue.prefab` (nested bone, muscle and soft-tissue prefabs).
- Soft-tissue geometry: ligaments, obturator membranes, joint capsules and discs adapted from the University of Dundee model (CC BY 4.0), registered to the NIH bones (CC BY-NC-SA 4.0), plus Pelvic Visualiser parts (licence pending). Expected locations: `Anatomy/Models/SoftTissue_v1/`, `Anatomy/Data/SoftTissue_v1/` and `LocalLicensePending/SoftTissue_v1/`. These files are not in the repository until the combined licensing is reviewed.
- Layers: Bones, Muscles, Ligaments, Connective tissue, Joints — each can be hidden from the Visibility tab. Selection, yellow highlight, groups, bilateral pairs, search, four languages and ghost mode use the same services as Versions 1 and 2.
- Version 1 does not depend on any of these files. If the licence-pending FBX is absent, Version 3 is built from the shared meshes only.
- Validation: `SoftTissueExplorerValidation.BatchRunAll` (runs the Version 1 and 2 regression first); player build: `SoftTissueExplorerValidation.BatchBuildPlayer`.
- All soft-tissue identifications and attachments are proposed and unverified.

## Version 3.3 — Learning and Atlas modes (local)

- Menus: **PelVR > Learning (V3.3) > 1 Import Education Data · 2 Create V3.3 Explorer · 3 Validate V3.3**. The scene `LocalLicensePending/PelVR_AnatomyExplorer_V3_3.unity` uses revised soft-tissue meshes (`Anatomy/Models/SoftTissue_v1_1/`) and the educational catalog (`Anatomy/Data/Education_v1/`).
- Learning mode groups structures into stable categories (bones, joints, muscles, ligaments and supporting structures, pelvimetry, organs placeholder). Atlas mode keeps the full technical structure list.
- Concept cards are drafts based on course material; every card is marked pending expert review.
- Batch: `AtlasLearningValidation.BatchRunAll` / `BatchV33Only` / `BatchBuildPlayer`; player self-test `-pelvrLearningSelfTest`.

## Version 3.4 — Anatomy Explorer (local)

- Menus: **PelVR > Explorer V3.4 > 1 Create V3.4 Explorer · 2 Validate V3.4**. Scene: `LocalLicensePending/PelVR_AnatomyExplorer_V3_4.unity`, built from the V3.3 database and prefab (read-only) and the education data.
- Opens in Learning mode with bones and muscles visible; layer panel (visibility, opacity, selectability), view presets, region-level hiding, isolate / see-through, runtime undo/redo, multi-selection, focus with temporary occluder fading, pelvimetry tool, on-model labels and a hierarchy tree.
- Logic lives in services (`Scripts/Explorer/V34`): `AnatomyViewStateService`, `AnatomyMultiSelection`, `AnatomyFocusService`, `PelvimetryTool`, `AnatomyLabelService`, with `ExplorerV34Controller` as the API for desktop and future XR interfaces. `ExplorerV34UI` and `ExplorerV34Input` are the desktop front end.
- Batch: `ExplorerV34Validation.BatchRunAll` / `BatchV34Only` / `BatchBuildPlayer`; player self-tests `-pelvrV34SelfTest`, `-pelvrV34Shots`, `-pelvrV34UiShots` (with `-pelvrSelfTestOut <folder>`).
- Measurement values are provisional model values, not clinical data.

## Local-only assets and clean clones

| Needed by | Local-only content |
|---|---|
| Version 2 and later | `LocalLicensePending/Muscles_v1`, muscle FBX, prefabs and combined databases (Pelvic Visualiser, licence pending) |
| Version 3 and later | `Anatomy/Models/SoftTissue_v1`, `Anatomy/Data/SoftTissue_v1`, `LocalLicensePending/SoftTissue_v1` |
| Version 3.3 and later | `Anatomy/Models/SoftTissue_v1_1`, `Anatomy/Data/Education_v1`, `LocalLicensePending/V3_3`, V3.3 scene |
| Version 3.4 | education data, V3.3 database and prefab, `LocalLicensePending/V3_4`, V3.4 scene |

- The repository contains the code, shaders, materials and UI strings for all versions. On a clone without the local assets the project compiles and the Version 1 Bone Anatomy Explorer works as before.
- Menu items and batch methods for Versions 2–3.4 check for their local assets first (`LocalAssetGuard`): menus show a dialog listing the missing paths, batch methods log a `SKIPPED` line and exit without error.
- `LocalLicensePending/` is excluded through `.git/info/exclude`; never stage it or its folder `.meta`.

