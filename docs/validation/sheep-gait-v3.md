# Sheep walk/run v3 — 2026-11-04

## Inputs and preserved data

Source: `output/sheep-rig/WoollyWanderer-bones-v3-snapshot.blend`, captured from the user's latest bone edits. This exact file contains **19 bones**, not the earlier23: the four `*leg2` hoof-tip bones are absent. `gait-v3/inspect.log` records all latest head/tail coordinates and hierarchy.

Compared mesh vertices and polygon vertex indices with the repaired donor `repair/WoollyWanderer-leg-fixed.blend`: identical topology and coordinates, maximum coordinate delta0. Copied the repaired weights by verified vertex ID. Weights belonging to removed `backleg2`, `R_backleg2`, `frontleg2`, `R_frontleg2` were merged into the corresponding surviving `*leg1` bone. No orphan groups or unweighted vertices remain.

Latest rest-bone heads, tails and matrices were asserted unchanged after authoring. Existing body, head, ear and tail action channels were retained. Original armature scale0.01 and inherited Hips pose scale~0.73 remain. Source/live Blender was not edited. Each derived blend is in POSE mode.

## Authored motion

Two actions were authored, not merely retimed from the old walk:

| | Walk | Run |
|---|---|---|
| Action | Sheep_Walk_v3 | Sheep_Run_v3 |
| Cycle | frames1–31, 24fps | frames1–31, 36fps |
| Contact fraction | 65% | 40% |
| Leg phases FL/FR/BL/BR | 0 / .5 / .25 / .75 | 0 / .08 / .48 / .56 |
| Stride, armature units | .105 | .19 |
| Front swing lift | .07 | .13 |
| Rear swing lift | .07 | .075 |
| Additional rear swing tuck | none | .02 forward toward body |

Walk has four separate footfalls. Run groups front/rear pairs with a small left/right stagger and larger front recovery. The hind feet recover under the body without curling the distal segment.

Used analytic two-joint inverse kinematics derived from the actual latest rest directions and lengths, not guessed local Euler axes. The proximal and middle bone orientations are solved toward a continuous hoof endpoint trajectory. Front elbow pole points backward; rear knee pole points forward. The last surviving lower/hoof bone's local rotation is held at identity; it follows its parent without an extra hoof bend. No constraints/helpers are required at playback: quaternion keys are baked every frame.

Stance endpoint travels backward linearly at constant height for an in-place locomotion clip. Swing returns forward with eased position and raised foot. Both front and rear run strides are .19, so their stance speeds match. Numerical values are authoring settings, not approved gameplay speed/balance.

## Measurements

Across all31 frames:

- Maximum skeletal hoof-target error <3e-7 armature units, with no unreachable-target clamping in final outputs.
- Maximum stance height error <2e-7 armature units.
- Lower/hoof local rotation:0° throughout both actions.
- Front upper-versus-combined-lower segment angle: about35–109° walk;20–147° run. Rear corresponding angle:73–146° walk;59–153° run. These measure the authored chain's bend, not a veterinary anatomical calibration.
- Mesh vertices/triangles preserved:1,582 /3,162. Zero unweighted or improperly normalized effective weight sets. No non-finite evaluated coordinates.
- Maximum deformed/rest edge ratio:3.03× walk,3.06× run, lower than the prior repaired animation's3.78×. This does not imply deformation everywhere is artistically approved.
- Maximum first/last-frame mesh vertex difference:3.2e-6 metres at the source's tiny scale (~0.32mm at100× review scale), due to inherited body-channel endpoint differences. The limb target cycle closes; exact whole-mesh zero seam is not claimed.

**Contact limitation:** the tiny contact error concerns the skeletal endpoint. Sole mesh contact, toe roll, terrain, root-motion matching and in-game foot sliding have not been certified. A common endpoint plane was chosen to allow elbow articulation; root agent's rendered side/front views must assess actual geometry and leg silhouettes. Body bounce was not newly authored for run, because body channels were deliberately preserved.

## Deliverables and roundtrip

- `output/sheep-rig/gait-v3/WoollyWanderer-walk-v3.blend` and `.fbx`
- `output/sheep-rig/gait-v3/WoollyWanderer-run-v3.blend` and `.fbx`

Both FBXs were independently reimported in empty background Blender processes at their matching frame rates. Each contains19 bones,1,582 vertices,3,162 triangles, texture images and a31-sample action (imported frames2–32 under Blender's default+1 offset). FBX importer calls the take `Armature|Scene`; the authored action names above remain in the blend files. Full31 frames exported with no added leaf bones.

Evidence: `gait-v3/gait-report.json`, `walk-validation.json`, `run-validation.json`, `export-verification.json`, scripts/logs beside them. Root agent owns independent final rendered previews. No Unity assets were changed by this authoring task.

## Root visual review
Root rendered full cycles in side and three-quarter views, viewed side frames1,8,16,24 for each action. No previous torn hindleg spike visible. Walk and run have distinct leg poses; final artistic gait acceptance remains with user. Review GIF/MP4 under output/sheep-rig/gait-v3: walk-review and run-review. No ground-contact or Unity locomotion verification claimed.
