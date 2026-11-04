# Relaxed idle arms — 2026-11-04

User identified idle arms/elbows/palms, while accepting side-run. Automatic approved-feature review inspected lateral profile correctness, masks, ownership, allocations and prior frame coverage; no new confirmed lateral defect. Approved gait retained.

Idle arm target formerly reverted to importer bind. New target selects each entire native Walking arm chain near a hanging hand, soft elbow and lateral palm plane. Selection is anatomical/model-space and runs only during the existing constructor bake. Existing motion tables/model-space filter retained, no perframe graph evaluations or allocations added. Inspector idleElbowDegrees is a preference for available native poses, not a forced joint angle. Selected actual elbow bends about37degrees.

Recovery standing sampling uses the same relaxed base with immediate weights/filter reset, and clears residual momentum so the sampled target is deterministic. Airborne base unchanged. Later springs, carry and clearance keep ownership.

Actual isolated Unity60Hz clean-sampler probe compared raw standing transition before/after:

| Metric | Left before→after | Right before→after |
|---|---|---|
| Lateral palm-plane component(absX) |.103→.969|.032→.941|
| Forward palm-plane component(absZ) |.994→.244|.999→.331|
| Fingers downward component |.526→.985|.516→.923|

Steady forward walk/run and side/back arm pose component differences≤0.0000015 (floating-point tolerance). Immediate standing target and settled idle component difference≤0.000011. Capture source/data under output/idle-arm-probe; no full game, final IK/carry/clearance or complete ragdoll transition tested.

Added EditMode regression StandingArmsHangWithMedialPalmsAndMatchRecoveryIdle. It would fail original bind normals/finger directions (before values above). Test compiled; NUnit not run, corresponding observable geometry checks executed in isolated probe. Runtime/Editor C# compiled, existing obsolete warnings only. Source integration is uncommitted; no commit/merge/push authorized.
