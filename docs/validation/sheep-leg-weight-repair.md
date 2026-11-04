# Sheep torn-leg repair — 2026-11-04

## Cause and change

Source: `output/sheep-rig/WoollyWanderer-corrected-review.blend`. The visible spike has a concrete cause: vertices **1113, 1114, 1498, 1508** had weights exclusively on deleted `tail1`/`tail2`/`tail3` bones. They stayed behind while neighbouring hindleg vertices animated. Despite the legacy names, those vertices are spatially on the hindleg; mapping them all to the surviving tail bone would be incorrect.

In an isolated background Blender process, inferred their weights from immediately connected mesh neighbours with valid deform weights, weighted by inverse rest-space distance. Existing valid donor weights were normalized before blending, so an orphan-heavy neighbour did not accidentally dominate. Deleted the four unused groups `tailstart`, `tail1`, `tail2`, `tail3` and normalized 583 remaining incomplete effective weight sets. No global re-rig, rest-pose change, bone repositioning or animation replacement.

Output:

- `output/sheep-rig/repair/WoollyWanderer-leg-fixed.blend`
- `output/sheep-rig/repair/WoollyWanderer-leg-fixed.fbx`
- Packed textures in blend; textures embedded/copied by FBX export.

Bone local head/tail/matrices, original action identity and armature scale were checked unchanged in the repair process. Hips pose scale ~0.73 and armature object scale0.01 were intentionally preserved. The derived blend is saved in POSE mode with frames1–31. Original source and live Blender were untouched.

## Measured deformation

Evaluated all31 frames before and after. Ratios below are posed edge length divided by its undeformed length, maximum across the cycle:

| Edge | Before | After |
|---|---:|---:|
| 1497–1498 | 23.89× | 1.38× |
| 1113–1101 | 19.22× | 1.39× |
| 1114–1105 | 17.08× | 1.60× |
| 1508–1507 | 3.41× | 0.82× |

Global maximum fell from23.89× to3.78×. The remaining maximum belongs to edge1146–1141 and already existed before repair (3.7774017× before, 3.7774036× after). It is not introduced by normalization and is not claimed fixed by this narrow repair. Root agent performs the independent rendered review; numerical bounds alone are not visual acceptance.

## Export roundtrip

Imported the resulting FBX into a new empty Blender process:

- 23 bones; 1,582 vertices; 3,162 triangles preserved.
- One action, 31 samples. Imported frames2–32 correspond to exported1–31 under Blender's default +1 FBX import offset.
- Zero unweighted vertices, zero effective weight sums outside tolerance, no orphan vertex groups.
- No non-finite coordinates in sampled animation.

Raw evidence: `output/sheep-rig/repair/repair-report.json`, `edges-before.json`, `edges-after.json`, `fixed-export-audit.json`, with reproducible scripts and logs alongside. This task did not modify Unity assets or claim in-engine skinning verification.

## Independent rendered review
Root rendered the repaired 30-frame cycle and inspected frames9 and24 (different leg poses): former elongated hindleg spike absent, legs connected. GIF/MP4: `output/sheep-rig/repair/walk-fixed.gif` and `walk-fixed.mp4`. Original bones and animation retained. This confirms the requested tear repair, not a full animation polish or Unity acceptance.
