# Directional palm frame review — 2026-11-04

## Scope
Actual Gloom prefab and native Walking/Running, clean HybridLocomotionPose output at60Hz. Probe reads wrist/index/little/middle humanoid joints. Palm plane normal = normalized cross(wrist→index,wrist→little), fingers direction = wrist→middle, expressed in model frame. Use absolute normal components to compare plane orientation; winding differs between left/right and does not by itself identify the skin-facing side. Four cycles sampled, final cycle measured. This is bone/hand basis review, not full rig/mesh/gameplay acceptance.

## Root cause
The previous directional Weight reached0 for side/back, and the final six-bone arm model targets used that same Weight. Thus their whole clean arm pose returned exactly to bind pose: palms fore/aft, fingers splayed outward. The later shoulder pitch cannot repair forearm/hand twist. Independent ArmWeight retains the moving native arm basis without activating forward legs/torso.

## Measured before / after

| Side/back hand | Mean abs lateral palm normal X | Mean abs forward palm normal Z | Mean abs downward finger component | Max adjacent wrist displacement |
|---|---:|---:|---:|---:|
| LeftHand | 0.103→0.881 | 0.994→0.369 | 0.526→0.839 | 0.00→2.36cm |
| RightHand | 0.032→0.814 | 0.999→0.475 | 0.516→0.917 | 0.00→2.37cm |

Back produces the same corrected palm basis as side; native hand motion is allowed while lower-body authored Weight stays0. Forward walk/run hand positions, palm normals and finger directions match before exactly to measured max component difference 0; no loss of existing forward motion. Final settled idle matches original rest pose (no cumulative rotation).

## Evidence
- output/palm-pose-review/palms-before.csv / palms-after.csv: actual per-frame hand bases and wrist locations.
- output/palm-pose-review/probe/Assets/Editor/Probe.cs: isolated reproduction.
- Source patch supplied by root: independent ArmWeight in HybridLocomotionPose.

## Limits
Probe excludes ProceduralRig shoulder swing, springs, inertia, clearance, item carry and foot IK. Those layers remain later and should be assessed in game for final silhouette/intersections. Palm orientation now follows an existing natural native walking arm pose; no arbitrary wrist Euler angle or per-frame transform accumulation introduced. Idle hand orientation is preserved intentionally; this task addresses moving side/back arms.
