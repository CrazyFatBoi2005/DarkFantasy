# Arm animation frame comparison — 2026-11-04

## Observed defect

Actual Gloom prefab/native Walking sampled at60Hz contains compensating local arm twist changes. Native frames51→52: RightLowerArm179.06°, RightHand176.90°, but composed upper-arm/forearm/hand orientation changes only3.0° and wrist travels1.53cm. Frames53→54: upper arm175.87° and forearm176.97°, composed hand only4.7°. Similar changes occur on the left arm. These are not quaternion-sign changes: Quaternion.Angle uses the absolute dot. Independent per-joint local smoothing breaks the compensating factors and produces intermediate hand excursions.

## Correction

HybridLocomotionPose caches six arm bones' pure walk/run rotations relative to the model root in60Hz tables at construction. Arm poses blend in model space, independently of the local-rotation playable mixer. Own clean model-space rotations are smoothed and applied parent-first after the torso base. Controller heading remains outside the filter. Existing spring/inertia/clearance passes remain afterward. Torso keeps local smoothing, legs retain procedural IK. No extra graph evaluations or allocations are added per update; startup cache requires one evaluation per table frame.

## Before/after measurement

Isolated Unity6000.5.10f1 manual hybrid sampler, same actual Gloom prefab and native clips,60Hz, four repeated cycles, recording the final cycle. Walking speed1, running3, steady blended2 with thresholds1/3 (RunBlend0.5). Existing .09s smoothing and original24-point phase selection kept identical for this comparison. Maximum adjacent **wrist world-position distance**, not local quaternion angle:

| Case | Left before | Left after | Right before | Right after |
| --- | ---: | ---: | ---: | ---: |
| Walking |8.459cm |2.554cm |8.154cm |2.664cm |
| Running |4.404cm |4.422cm |3.684cm |3.685cm |
|50/50 blend |4.477cm |4.011cm |3.499cm |3.226cm |

Walking worst frame-to-frame wrist excursions decrease about68–70%; running motion is preserved. Raw before/after CSVs and summary are in disposable output/frame-review-upper. Native source evidence is documented separately in native-animation-frame-review.md.

## Limits

This checks actual native retargeting and HybridLocomotionPose, not the full ProceduralRig, physics, arm clearance, camera or rendered skinned silhouette. No subjective claim that all arm intersections are eliminated. Head/chest source changes were small and did not justify clip edits. Existing accepted inertia settings are unchanged. Full game acceptance remains with the user.
