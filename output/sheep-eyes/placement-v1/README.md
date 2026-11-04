# Human eyes on actual sheep — placement v1

2026-11-04. Derived offline from `output/sheep-rig/gait-v3/WoollyWanderer-walk-v3.blend`. No live Blender, Unity, source model, gait or atlas edits.

## Review

- `normal-quarter.png` / `cursed-quarter.png`: same actual mesh, camera and lights; recommended comparison.
- `normal-front.png` / `cursed-front.png`: world front (the rest head itself is angled).
- `normal-other.png` / `cursed-other.png`: opposite angle.
- `WoollyWanderer-cursed-eyes-v1.blend`: packed textures, derived review scene, rest pose, cursed state enabled.

These are Blender renders of the real imported sheep, not generated concept images. Original wool/face geometry and original atlas unchanged. Human eye PNG is sampled directly.

## Placement

Existing normal-eye centers measured by ray casts into rest mesh; local face normals averaged separately around each eye. Rest-coordinate vector attribute `CursedEyeRestPosition` travels with the original skinned geometry, and material nodes project each half of the approved human-eye atlas locally. Narrow dark socket masks cover the original golden eyes. Alpha threshold 0.1 suppresses faint texture specks. No extra polygons/cards, no floating geometry, no separate bone offset to drift.

Source material links the atlas to BOTH Base Color and Emission Color: both receive the same local eye replacement, preventing old pupils from showing through. Other channels remain original. `CursedEyeReveal` Value node switches 0=normal, 1=cursed. This is a Blender preview mechanism, not a Unity-ready shader or implementation of the charisma event.

## Reuse after review

`place_eyes_material.py` exports `apply_eyes(mesh)`; import without executing its main render block, then pass `bpy.data.objects['char1']` in a derived v4 file. Only use on the same local rest geometry/topology; gait animation and bone-weight changes are independent. Function copies body material, adds rest-position attribute and sets the two eye projections. Save a new derived file. Its main block assumes the review camera/lights in `probe.blend`; do not run main on a production scene blindly.

Validation: viewed the normal/cursed comparison and both opposite angles; no old horizontal pupils visible in cursed views, eyes remain attached to original face surface. Whole animated gait has not been rendered with this material yet. High-angle eye shape follows the coarse existing head surface; no eye sockets or lid geometry were remodeled. A close up needs user artistic evaluation. The front is not perfectly symmetric because the source rest head and mesh are asymmetric.


## Portable body atlas bake

`cursed-body-baked.png`: 2048×2048 alternate full-body atlas, baked by Blender Cycles EMIT from the actual local eye overlay into char1 original `uv` map. No manual image editing, source atlas untouched. `bake_body.py` reproduces this from the derived eye-placement blend.

Validated by replacing both Base Color and Emission inputs with the baked texture and rendering `baked-quarter.png` and `baked-other.png` using the same cameras/lights as their original overlay comparisons. Both eyes retain placement and ordinary pupils stay hidden; wool and face match closely. Numerical image differences recorded in `bake-validation.json`; small sampling differences are expected. These two views show no UV overlap conflicts, not a proof of all unseen body surfaces. Unity can swap normal/cursed base maps on the existing UV; ensure its material does not retain a separate old-eye emission map. Unity shader/animation verification is owned by the lab agent.
