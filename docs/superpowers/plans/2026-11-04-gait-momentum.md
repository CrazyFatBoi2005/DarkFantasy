# Gait momentum implementation plan

Goal: user-approved0.3s walk/run transition and restrained heavy inertia.
Architecture: preserve phase and planner contacts; ease mixer weights; feed bounded delayed acceleration to existing springs and a small clean-base upper torso lean.

- [x] Inspect HybridLocomotionPose and ProceduralRig composition.
- [x] Change mixer progress to0.3s with eased endpoints.
- [x] Add filtered horizontal drive and bounded lean; preserve vertical drive, masks and reset.
- [x] Compile runtime with bundled Unity Roslyn.
- [x] Independent source review and final compile (no confirmed P1/P2).
- [x] Integrate explicit files; leave visual game acceptance to user.
