# Handoff: Meshy hybrid locomotion

## Current State Summary

User requested supplied walk/run animations combined with existing procedural legs for terrain adaptation. Implemented on Herdr branch codex/meshy-hybrid-locomotion. Manual gameplay testing is explicitly left to user; no Unity gameplay run was performed.

## Important Context

Continues from 2026-11-03-014236-meshy-separated-recovery.md. The 15 separate clips are already imported in main. New Walking/Running base does not replace foot placement, movement physics or recovery. Primary checkout has unrelated dirty PortalFloor, packages/settings and game-design documents; preserve them. Do not run long gameplay/audio/visual tests unless asked. New canonical design details live in docs/game-design/hybrid-locomotion.md; existing design index/GDD have unrelated uncommitted work and were left untouched.

## Work Completed

HybridLocomotionPose samples a manual humanoid PlayableGraph at the common pose clock, caches rotations and supplies a fresh base every frame. FootPlanner tracks actual last-stepped side for phase alignment after emergency replants. ProceduralRig applies authored base before terrain hips/IK, keeps authored knee direction and mid-swing foot roll. SpringChain supports additive authored bases without accumulating previous output. NetPlayer and three explicit DarkFantasy_Test rigs reference Walking/Running. Source clips loop; PlayerZombieSetup and MeshyLocomotionSetup preserve/assign references.

## Decisions Made

Controller/root motion and supported foot targets remain authoritative. Existing procedural idle, sideways/backwards steps and airborne behavior remain, with smooth authored fade. Graph disposal on rig disable avoids conflict with ragdoll/recovery. Recovery standing-pose sampling bypasses this layer. Authored foot trajectories are adapted to procedural targets; not replayed unchanged. Existing springs/carry offsets add on top of authored rotations.

## Validation Performed

Runtime and editor C# sources compile using Unity's bundled Roslyn and existing project assembly references. Existing deprecation warnings only. This does not validate Unity Editor import, IL postprocessing, runtime or visuals. Read-only source review found three issues now fixed: hip sway accumulation, parity inversion on repeated-side terrain replants and partial spring-weight fallback erasing authored bases. Final source review found no remaining confirmed P1/P2 issue. No gameplay/performance/multiplayer tests or rendered captures.

## Immediate Next Steps

1. User checks forward walk/run in DarkFantasy_Test after Editor refresh and new Play session.
2. Assess stairs/slopes, transitions, carrying items and knockdown/get-up visually.
3. Tune source cycle alignment/weight only from actual symptoms. Timing-jitter and variable swing duration make lift-peak alignment approximate.

## Blockers And Open Questions

No implementation blocker. Final visual quality and slip/phase behavior need user acceptance. Source clips contain no sideways/backwards gait, so those directions deliberately retain procedural gait. New layer uses cached rest poses, never previous spring/IK output as the authored base.
