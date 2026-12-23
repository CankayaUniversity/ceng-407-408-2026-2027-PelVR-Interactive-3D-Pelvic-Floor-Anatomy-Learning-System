# PelVR V3.4 — Unity packages

Unity 6000.6.9f1 · Universal Render Pipeline 17.6 · source branch `feature/anatomy-explorer`

## Packages

| Package | Use it for | Add to your scene | Sharing |
|---|---|---|---|
| `PelVR_AnatomyModel_V3_4_LOCAL_LICENSE_PENDING.unitypackage` | The full pelvic model only (85 meshes: bones 7, muscles 17, ligaments 41, connective tissue 7, joints 13). No scripts, camera, UI, input or XR objects. | `Assets/_PelVRDistribution/Model/PelVR_AnatomyModel_V3_4.prefab` | Team-internal only (licence pending) |
| `PelVR_AnatomyExplorer_V3_4_LOCAL_LICENSE_PENDING.unitypackage` | The V3.4 explorer: selection, visibility and layers, info cards, pelvimetry, Learning/Atlas modes, with its data and a sample scene. | Open `Assets/_PelVRDistribution/Explorer/PelVR_AnatomyExplorer_V3_4_Sample.unity` | Team-internal only (licence pending) |
| `PelVR_BoneModel_V3_4_Shareable.unitypackage` | Bones only (7 meshes, NIH model already on GitHub). No scripts. | `Assets/_PelVRDistribution/Shareable/PelVR_BoneModel_V3_4.prefab` | Shareable with attribution (CC BY-NC-SA 4.0) |
| `PelVR_AnatomyExplorer_V3_4_BonesOnly.unitypackage` | Interactive bone explorer: 7 NIH bones with their anatomical regions, click selection, yellow highlight, names in EN/TR/PT/LA, hide/show, isolate and ghost transparency. Uses the bone explorer (V1 interface) on the current shared code. | `Assets/_PelVRDistribution/BonesOnly/PelVR_BoneExplorer_V3_4_Rig.prefab` (or open `PelVR_BoneExplorer_V3_4_Sample.unity`) | Shareable with attribution (CC BY-NC-SA 4.0) |

## Requirements
- Unity 6000.6.9f1 with URP (`com.unity.render-pipelines.universal` 17.6.x) set as the active render pipeline.
- Explorer package also needs `com.unity.inputsystem` (Active Input Handling: *Input System Package* or *Both*) and `com.unity.ugui`.
- No other packages, no XR packages, no Project Settings changes.

## Import
1. *Assets > Import Package > Custom Package…* and pick the package.
2. Keep all items selected and press *Import*. Files keep their original paths and GUIDs.
3. Model packages: drag the prefab into your scene. The root sits at the origin in metres and can be moved, rotated and scaled as one object; the layer groups (Bones, Muscles, Ligaments, ConnectiveTissue, Joints) stay as child objects. Each structure has a MeshCollider for your own raycasts.
4. Explorer package: open the sample scene and press Play.

## Is the prefab alone enough?
- **Model prefabs** (`PelVR_AnatomyModel_V3_4`, `PelVR_BoneModel_V3_4`): yes for display. They contain meshes, materials and colliders only; selection, highlight and names need the explorer scripts.
- **Bones-only explorer**: drop `PelVR_BoneExplorer_V3_4_Rig.prefab` into any scene. The rig contains everything it needs: `BoneAnatomyExplorer` (selection, visibility, measurements), the bone model with region bindings, the concept database, its own camera (`AnatomyOrbitCamera`), `DesktopAnatomyInput`, the code-built UI and an EventSystem. If your scene already has a camera or an EventSystem, disable one of the two. Add your own light.
- **Full V3.4 explorer**: use the sample scene, or copy its `PelVR_AnatomyExplorer_V3_4`, `AnatomyDisplayRoot`, camera and EventSystem objects together.
- The V3.4 tools (presets, undo, focus, pelvimetry tool, Learning/Atlas) currently need the `Education_v1` catalog and are therefore only in the licence-pending explorer package.

## Using the explorer in your own UI / XR
- `ExplorerV34Controller` (on the `PelVR_AnatomyExplorer_V3_4` object) is the public API: modes, presets, layer visibility/opacity, selection, hide/isolate, focus, pelvimetry, labels, and events (`SelectionChanged`, `ViewChanged`, …).
- `ExplorerV34UI` and `ExplorerV34Input` are the desktop front end. They can be removed or disabled and replaced by your own UI or XR interactors that call the controller.
- `AnatomyOrbitCamera` provides the camera for focus and on-model labels in the sample.

## If the GitHub code is already in your project
The scripts, shaders and materials use the same paths and GUIDs as branch `feature/anatomy-explorer`. Importing over that branch replaces files with identical versions; nothing is duplicated. On older branches (e.g. the V1 bone module) the import updates the shared explorer scripts to the V3.4 versions, which stay compatible with the V1 scene.

## Licence and sharing status
- **LOCAL_LICENSE_PENDING packages** contain muscle and soft-tissue meshes derived from Pelvic Visualiser (University of West Bohemia; redistribution permission for the meshes not yet confirmed), ligament/joint meshes adapted from the University of Dundee model (CC BY 4.0) registered to the NIH bones (CC BY-NC-SA 4.0), and draft educational content pending expert review. Use them inside the PelVR team only; do not upload them to public repositories, stores or drives.
- **Shareable packages** (`PelVR_BoneModel_V3_4_Shareable`, `PelVR_AnatomyExplorer_V3_4_BonesOnly`): NIH 3D pelvis model (3DPX-014841), CC BY-NC-SA 4.0 — keep `ThirdPartyAttribution.md`, non-commercial use, share alike.
- Anatomical boundaries, attachments and measurements are proposed and not yet expert-verified.
