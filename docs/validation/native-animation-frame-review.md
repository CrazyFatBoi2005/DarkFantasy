# Native Gloom locomotion frame review — 2026-11-04

Sampled the actual Gloom prefab with its current humanoid avatar and the imported native `Walking`/`Running` clips in an isolated Unity6000.5.10f1 project. Manual PlayableGraph sampling at60Hz,16 mapped joints, no root motion, no full game simulation. CSV records world joint positions and local quaternions for every sampled frame.

## Findings

- Walking length1.0333s,64 samples including endpoint; left-minus-right foot-height maximum at phase0.9032.
- Running length0.6333s,40 samples including endpoint; left-minus-right foot-height maximum at phase0.8421.
- Exact endpoint samples match the start (loop wrapping); this does **not** prove adjacent-frame continuity. Interior frames matter.
- Walking includes sixteen adjacent local arm-rotation jumps over45°, several around175–179°. Examples: LeftUpperArm frame24, RightUpperArm28/54, RightLowerArm28/30/52/54. RightLowerArm51→52 jumps179.064°,52→53 is4.31°,53→54 jumps176.968° back. Wrist world motion stays smooth around these frames (~0.015–0.017m/sample). These are compensating parent/child rotation decompositions; independently smoothing their local rotations can expose large artificial excursions even though raw joint positions are continuous. Do not delete native keys as if they were necessarily bad physical poses.
- Running has no local rotation jump over45°; maximum adjacent native rotation27.750° at RightFoot frame32.
- Actual old HybridLocomotionPose clean-output sampling over four cycles (last cycle measured, same planner phase input but no planner/IK/springs) produces maximum adjacent Walking wrist displacement0.08459m left and0.08154m right. Running0.04404m/0.03684m. This is a baseline for the upper-body agent's model-space filtering/mixing fix, not a full-game acceptance result.

## Evidence and reproduction

- `output/frame-review-native/probe/Walking-frames.csv`, `Running-frames.csv`: every actual sampled native joint pose.
- `output/frame-review-native/walking-contact-sheet.png`, `running-contact-sheet.png`: twelve actual pose frames each, side-projected skeleton (not rendered mesh or gameplay screenshots).
- `output/frame-review-native/probe/metrics.json`: measured neutral Gloom proportions; LegLength0.493244m,Thigh0.219002m,Shin0.151970m,HipToJointDrop0.042111m.
- `output/frame-review-native/probe/Assets/Editor/Probe.cs`: native and clean hybrid sampling code. Upper-body agent owns subsequent probe updates and before/after comparison. Old local-filter hybrid CSV baseline was handed off before updates.
- Run Unity with `-batchmode -nographics -quit -projectPath <worktree>/output/frame-review-native/probe -executeMethod Probe.Run -logFile /tmp/df-native-frame-probe.log`. Inspect only bounded error/status lines from log.

Recommendation: preserve native clips and procedural feet; blend/filter arm-chain orientation in model space so compensated local twist flips do not become false motion. The upper-body agent implements and validates that correction. Pose sheets show joint trajectories, not mesh intersections or subjective weight; game assessment remains with the user.
