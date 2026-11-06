# Sheep gait v4 — front hoof orientation and running lift

2026-11-04. Derived offline from `gait-v3/WoollyWanderer-walk-v3.blend`. Original/live Blender and the user's latest rest-bone positions were preserved. No eye textures changed.

## Changed

- **Walk:** retained stride, lift, four-beat timing and original body motion. Front lower/hoof bones now counterrotate rather than remaining locked. A three-segment solve places the ankle and keeps the lower segment approximately downward. Forward/back pitch changes continuously through stance/swing, avoiding the lift-off jump caused by abruptly forcing a fixed ankle angle.
- **Run:** real Hips translation raises the body by0–0.036 armature units during front-pair recovery. This is bone motion, not camera movement. Reduced front swing lift from.13 to.075 and stride from.19 to.15; front fold is less extreme. Rear lower segments remain locally stiff and tuck through the proximal joints. Run contact fraction42%, separate paired footfall pattern,36fps; walk remains24fps.
- **Confirmed torso-weight correction:**149 upper-torso vertices above restY.50 had more than3% limb influence; flank vertex930 had72% backleg influence above the hip joint. In the derived mesh, transferred above-joint limb weights smoothly to the corresponding torso parent (rear→Hips, front→chest) over restY.46–.54, within body longitudinal range-.46<Z<.32. Affected298 vertices including the transition region; weights remain normalized. This limits the torso being dragged inward by the recovering legs. Leg vertices below the joint region, bones and topology were not relocated.

## Actual checks

Both saved assets evaluated for all31 frames:

- Front lower-segment direction remains within about0–18.3° of armature down. Local ankle counterrotation is intentionally nonzero; rear lower local rotation remains0°.
- Maximum skeletal hoof endpoint target error <2.5e-7 armature units. Stance endpoint-height error <2e-7. No final target reach clamping.
- Run Hips lift peaks at.035984 armature units, approaching0 at cycle boundaries.
- Maximum mesh edge stretch versus rest:2.711× walk /2.710× run, reduced from v3's3.033× /3.059×. This is comparative evidence, not an all-artifacts guarantee.
- Zero unweighted vertices, zero invalid normalized weight totals, no non-finite evaluated positions.
- First/last-frame mesh difference remains3.2e-6m at tiny source scale (~0.32mm at100× review scale); inherited body action has this small seam.
- Rest-bone heads, tails and local matrices asserted unchanged.19 bones,1,582 vertices,3,162 triangles.

FBX roundtrip verified separately for walk and run at matching frame rates:19 bones,31 samples (Blender importer frames2–32 for exported1–31), textures present. Blend action names are `Sheep_Walk_v4` and `Sheep_Run_v4`; imported FBX take is `Armature|Scene`.

## Files

- `output/sheep-rig/gait-v4/WoollyWanderer-walk-v4.blend` / `.fbx`
- `output/sheep-rig/gait-v4/WoollyWanderer-run-v4.blend` / `.fbx`
- `gait-report.json`: per-frame joint, hoof-direction, endpoint-contact and body-lift measurements; all skin-weight changes.
- `walk-validation.json`, `run-validation.json`, `export-verification.json`; reproducible scripts and logs alongside.

Root agent performs the independent renders. Skeletal endpoint contact is not proof of mesh-sole contact or absence of skin self-intersection. In-game terrain, root-motion speed, physics and foot sliding remain untested. Existing source object scale0.01 and Hips scale~0.73 remain unchanged.
