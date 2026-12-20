# PelVR_Bones.fbx — Unity import guide (draft, not yet tested in Unity)
Suggested ModelImporter settings (same as current pelvis FBX): Scale Factor 1, Convert Units on, Bake Axis Conversion on.
Required for region selection:
- Mesh Compression: Off (UV quantisation could corrupt RegionID).
- Generate Lightmap UVs: Off (Unity writes lightmap UVs to channel 1; RegionID is channel 2 = mesh.uv3 / TEXCOORD2).
- Optimize Mesh / Weld Vertices may reorder or merge vertices: RegionID travels inside the mesh, so lookup via uv3 stays valid; do NOT use external triangle-index tables.
- Read/Write: On if C# reads uv3 for picking.
Selection: Raycast -> RaycastHit.triangleIndex -> vertex of that triangle -> uv3.x (round to int) -> atomic id -> concepts in PelVR_Bones_Regions.json (key = structure_id + atomic id; ids are MESH-LOCAL).
Highlight: shader compares round(uv3.x) with selected id set -> yellow #FFC200.
MeshCollider must use the render mesh (a simplified collider breaks triangleIndex). LODs: author in Blender and re-transfer RegionID (nearest face); never rely on automatic decimation.
Landmarks: Empties LM_* / JM_* are children of their bones (custom props landmark_id, concept_id, rig_status=provisional, anatomically_verified=false).
Hierarchy paths changed vs PelVR_Pelvis_Master.fbx (new Pivot_* parents, Landmarks): prefab overrides (fileIdsGeneration 2) may break -> rebuild via PelVR > Pelvis menu. PelvisFbxPostprocessor only creates PelvicAnatomyStructure for objects with structure_id AND display_name_en.
