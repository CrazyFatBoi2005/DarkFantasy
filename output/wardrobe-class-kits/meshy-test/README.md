# Meshy accessory geometry test — 2026-11-03

User approved three untextured image-to-3D tasks, meshy-t2.5 Smart Topology, triangle output, FBX, total15credits. All succeeded,5credits each. No rigging, paid remesh, texture generation or other accessories submitted. Task IDs in tasks.json; original downloaded FBX files retained unchanged.

| ID | Item | Requested triangles | Actual Blender-imported triangles |
|---|---|---:|---:|
| S05 | Strongman shoe |120|118|
| M01 | Mage hat |160|164|
| R04 | Rogue belt/pouches |100|87|

The polygon target is approximate, not an exact output limit. inspect_models.py inspects imported meshes and creates neutral-clay previews; these are local renders of the actual generated geometry, not AI concept pictures or game screenshots. inspection.json records vertices and dimensions. Local renders add no Meshy cost.

Shoe and hat retain broad recognizable silhouettes but have deliberately coarse geometry. Belt render shows a solid interior surface rather than a verified wearable hole: needs local mesh cleanup before fitting to the zombie. No asset has been fitted, UV/textured, skinned, equipped in Unity or verified from all angles. Do not treat generation success as production readiness. One shoe is sufficient to prepare mirrored left/right class footwear after fitting.
