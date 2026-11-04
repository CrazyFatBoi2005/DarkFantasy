# Corrected sheep rig — read-only audit, 2026-11-04

Inspected `output/sheep-rig/WoollyWanderer-corrected-review.blend`, the latest snapshot saved after flushing the user's Edit Mode corrections. The earlier `WoollyWanderer-bone-edit.blend` was inspected initially but is not the final evidence source. Separate background Blender 5.2.2 processes were used; no live Blender state or source file was changed or saved by this audit.

## Saved structure

- Armature: 23 bones, active action `Armature|Armature|Armature|Armature|Armature|Unreal Take|baselayer`, frames 1–31; no NLA tracks.
- Saved armature mode is REST. The active action exists but mesh deformation is not visible until POSE mode is selected.
- Mesh `char1`: 1,582 vertices, 3,162 triangles, one active Armature modifier targeting `Armature`.
- Armature object scale is 0.01, rotation approximately X=90°. Actual world-space rest mesh bounds are approximately 0.00650 × 0.01167 × 0.01006 metres. This is a centimetre-scale source; export and presentation scale must be handled explicitly.
- Saved Hips pose scale is approximately 0.730376 on all axes; other bone pose scales are unit. This contributes to the substantially smaller animated body compared with rest pose.

## Weight findings retained, not repaired

Four mesh vertices have no effective deform-bone weight. 583 vertices have effective deform weights summing outside 1±0.01. The saved source contains four vertex groups whose bones no longer exist: `tailstart`, `tail1`, `tail2`, `tail3`. These counts concern effective weights on existing deform bones, not merely the sum of all legacy groups.

These are confirmed rig cleanup concerns; automatic nearest-bone reassignment was not authorized by the audit task and was not performed. The report does not claim clean deformation because bounded geometry is not sufficient to prove it.

## Animation sampling

A second isolated process changed REST to POSE in memory only and evaluated every frame 1–31. All evaluated coordinates were finite; there was no bounds explosion. Animated bounds varied as follows:

| Axis | Minimum size | Maximum size |
|---|---:|---:|
| X | 0.004780 m | 0.004991 m |
| Y | 0.010242 m | 0.010332 m |
| Z | 0.007019 m | 0.007216 m |

The lowest Z ranged from -0.0000345 to 0.0001762 m. These values are at original tiny source scale and are not measurements of in-game foot penetration. First/last frame bounds nearly agree, but this is not a per-vertex loop-seam certification. Stable extremal vertices and incomplete weights require visual review around the tail/body.

## Export roundtrip

Reimported root-produced `output/sheep-rig/WoollyWanderer-corrected-walking.fbx` into a separate empty Blender process:

- 23 bones, 1,582 vertices, 3,162 triangles preserved.
- One imported action `Armature|Scene`, frames 2–32, 31 samples. Blender's FBX importer uses a default animation offset of 1; this corresponds to the full exported 1–31 source interval. Verified again after the root replaced the initial 30-frame export. The separate render uses frames 1–30 intentionally to avoid repeating the loop endpoint.
- Armature object scale 0.01 retained. Sampled bounds match source POSE within numerical precision when accounting for the frame offset.
- Four unweighted and 583 incompletely normalized effective-weight vertices remain. Export dropped orphan tail groups, but did not redistribute their influences to valid bones.
- Animation is present and affects evaluated geometry. No Unity import or in-engine skinning verification was performed by this audit.

## Evidence

- `output/sheep-rig/audit/corrected-rig-audit.json`: saved structure and REST measurements.
- `output/sheep-rig/audit/corrected-rig-pose-audit.json`: 31-frame POSE measurements.
- `output/sheep-rig/audit/export-roundtrip-audit.json`: final reimported FBX structure/31-frame measurements.
- Audit scripts and Blender logs are alongside those reports.

The root agent separately owns export and rendered animation review. No animation was invented or substituted by this audit.

Visual review by the root agent found a pronounced spike/stretch at the hindquarter. The finite/bounded measurements above do not clear that defect; the incomplete/orphan weights remain a plausible cause requiring targeted repair. Source corrections were preserved.
