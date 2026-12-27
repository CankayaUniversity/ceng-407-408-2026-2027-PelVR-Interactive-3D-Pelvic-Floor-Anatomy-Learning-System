# Anatomy atlas: setup

The atlas is part of the shared laboratory, `Assets/PelVR/Scenes/AnatomyLab.unity`: the prefab `Assets/PelVR/Prefabs/PelVR_Atlas.prefab`, six components on the room's `AnatomyModel` that let the one model be shared, and the take-apart buttons on the controls panel. `AnatomyLab_Atlas.unity` in this folder is only a test copy of that room. The scenes, the panels, the book and all scripts are in Git. The anatomy models and the Education_v1 descriptions are not; they come with a team-only package.

| Installed | What works |
|---|---|
| Bone model only (`PelVR_AnatomyExplorer_V3_4_1_BonesOnly`) | Atlas with the 7 bones: panels, names in four languages, holding, taking apart. No soft tissue, no pelvimetry. |
| Full model without Education_v1 | All 85 parts and every tool. Cards show names without most descriptions. |
| Full model and Education_v1 | Everything. |

## New computer

1. Check out the branch and open the project.
2. Import `PelVR_AtlasLocalData_V3_4_1_LOCAL_LICENSE_PENDING.unitypackage` (team only). It holds the 26 files of the V3.4.1 explorer package that are not in Git, with the same GUIDs, and no scripts.
3. Run `PelVR > Atlas > 1 - Prepare Local Model`. It builds `PelVR_FullModel` and `PelVR_AtlasModel` in the ignored `LocalLicensePending` folder. The 20 landmarks are copied from the package's sample scene, and only where the bone has the same mesh in the same place in both models.
4. Run `PelVR > Atlas > 0 - Check Setup`. It lists what is missing and what is lost without it.

If the older V3.4.1 explorer package is already imported, step 2 is not needed. Don't import that package over this branch: it also contains older versions of scripts that are in Git. If that happened, restore `Assets/PelVR/Anatomy/Scripts` from Git.

## Data

- `Data/Atlas/AtlasCore.asset` (in Git): interface texts, layers, view presets and list order. No descriptions, no sources.
- `Data/Education_v1` (not in Git): the descriptions with their sources and review states.
- After a change in Education_v1, `PelVR > Atlas > Data > Update Atlas Core From Education Data` brings the core up to date.

## The shared laboratory

- `PelVR > Integration > Add UI to Hospital Rooms` and the laboratory's own builder make the `PelVR_Lab` root anew, and with it the model and the controls panel. Afterwards open `AnatomyLab`, run `PelVR > Atlas > 4 - Install In Open Laboratory` and save the scene. The menu only adds what is missing, so running it twice changes nothing.
- On a computer without the bone package the book stays closed and the console says why. The rest of the room works as before.
- Batch check of the way between the rooms: `-executeMethod PelVR.Anatomy.Atlas.EditorTools.AtlasTestRunner.RunRoomsBatch -atlasOut <folder>`.
