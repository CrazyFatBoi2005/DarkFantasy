# Meshy locomotion with procedural terrain support

Accepted scope, 2026-11-03: use the supplied Walking and Running clips while retaining procedural legs and terrain adaptation. The desired experience is a recognizable authored zombie gait with supported feet on uneven ground. Exact visual quality is subject to manual playtesting.

`HybridLocomotionPose` samples humanoid rotations through a manual PlayableGraph, under `ProceduralRig`'s single bone-write order. The existing distance-driven foot planner supplies cycle phase; the two source cycles are aligned once by their left-foot lift. Speed determines the walk/run blend. Controller movement remains authoritative; animation root translation, bone length and hidden-head scale cannot change it. Source clips loop, while start/stop and walk/run transitions blend over approximately .15–.18 seconds (initial tuning).

The planter owns foot targets and support contacts. IK preserves the authored knee direction within the forward bend constraint and restores exact terrain contact; authored foot rotation contributes during mid-swing and fades out at lift-off/landing. Hips retain procedural height and terrain reach. This deliberately adapts authored leg rotations rather than replaying their original foot trajectories unchanged. Upper-body springs add acceleration/turn/carry response over the authored base and reduce their synthetic gait pump as clip weight increases.

Idle, backwards movement and sideways movement use the existing procedural pose. Forward-only source clips fade in with forward travel. Airborne behavior retains procedural tuck/reach with authored pose fading out. Actual last-stepped side keeps the clip phase aligned after emergency terrain replants. The animation graph is destroyed on rig disable, leaving knockdown/recovery in control; recovery's standing-pose sampler bypasses the locomotion layer.

Wired on NetPlayer and the three explicit rigs in DarkFantasy_Test. PlayerZombieSetup preserves the clip assignments when rebuilding possession. Existing network source switching remains unchanged; remote bodies use the same local pose rules, but no multiplayer session was run.

## Validation and manual acceptance

Runtime and editor sources compile using the Unity 6000.5.10f1 bundled Roslyn compiler with the project's existing assembly references; only existing deprecation warnings remain. This is a C# compile check, not an Editor import, IL postprocessing, runtime, graphics or frame-rate test. Source review caught and corrected hip-sway accumulation and left/right phase inversion after forced replants.

User requested manual gameplay tests be left to them. Check forward walk/run transitions, slopes/stairs, sideways/backwards movement, carrying a stone and knockdown/get-up in DarkFantasy_Test. Knee style, foot roll and phase alignment may need visual tuning. No claim of measured zero sliding or final animation quality.
