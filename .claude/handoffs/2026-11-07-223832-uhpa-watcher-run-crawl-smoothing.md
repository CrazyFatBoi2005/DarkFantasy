# Handoff: UHPA — Watcher run/walk pelvis, crawl smoothing, knee front fix

## Session Metadata
- Created: 2026-11-07 22:38:32
- Project: /Users/mike/.herdr/worktrees/Dark Fantasy/codex-uhpa-foundation
- Branch: feature/uhpa-foundation (fast-forwarded into the user's worktree feature/uhpa-healthy-lab, which their Unity editor has open). Nothing pushed.
- Session duration: ~10 hours (one very long chat)

### Recent Commits (for context)
  - 0864cd89 fix(watcher): knee front faces forward; Watcher no longer kneels on its calves
  - 4bcbcdc1 fix(uhpa): body-specific crawl trunk pitch; full support weights
  - 6d4343cb fix(uhpa): crawl pelvis travels with the root horizontally
  - d7f9eaa0 fix(uhpa): remove crawl jerks at their sources
  - 3a90e1a8 fix(uhpa): arm swing amplitude blends across walk/run switches
  - 6a45c293 fix(uhpa): crawl liftoffs keep a diagonal support pair planted
  - b0524584 fix(uhpa): continuous pelvis across walk/run switches and walking heel strike
  - 339361bf fix(uhpa): spring-mass running pelvis height without stance-switch snaps

## Handoff Chain

- **Continues from**: [2026-11-07-135500-watcher-ground-contacts.md](./2026-11-07-135500-watcher-ground-contacts.md)
  - Previous title: Watcher ground contacts and smoother pelvis
- **Supersedes**: None

> Review the previous handoff for full context before filling this one.

## Current State Summary

User (Russian-speaking lead of DarkFantasy) reported choppy run, sliding/crossing turns, crawl sinking and jerks from screen recordings. Run, walk/run transitions, arm swing, crawl support loss, crawl jerk sources, crawl trunk pitch and Watcher's crawl shin penetration are fixed and accepted by the user as improvements ("Бег ок", "переход норм", "под землю не проваливается", "стало лучше"). The CEO decided the zombie is likely dropped: polish Watcher only. Open: remaining Watcher crawl trunk rotation jerks (pelvis/chest/head angular accel p99 ~1900 deg/s2 vs ~770-990 for the other bodies), crawl regression tests, turn-in-place stepping. The user verifies by hand in Unity; they asked that I verify with measurements only before calling them, and not send videos.

## Codebase Understanding

## Architecture Overview

- `GaitCycle` (managed, main thread) produces `UHPAGaitOutput`; `UHPAGaitMotionSource` converts it to `UHPAPoseInput`; `UHPAAnimationJob` (Burst job) solves IK. Crawl: `CrawlCycle` (support scheduling, landing planning) + `CrawlBodySolver` (whole-body pelvis pose) + `CrawlContact` (depths, kneeling foot, knee roll).
- Running pelvis height: spring-mass (Morin et al. 2005) in `GaitPose.RunningPelvisHeight`, blended with walking by `GaitMath.RunningWeight(duty)`; walking anticipates the landing leg's reach bound over the swing (`AnticipateTouchdown`); arm amplitude blends with `GaitMath.ArmRunningWeight`.
- Crawl body solver: Levenberg-Marquardt (Madsen/Nielsen/Tingleff 2004) on soft residuals; pelvis horizontal locked to the root; supports at full weight on continuously moving base points; nominal trunk pitch is body-specific (`CrawlBodySolver.NominalPitch`, cached in `UHPACrawlState.NominalPitch`); shoulder offsets are baked at 72 deg (`CrawlBodySolver.Baked`).
- Crawl liftoffs are requests (`UHPAFootGaitState.LiftPending`) gated by `StableAfterLift` (diagonal pair must remain); delayed swings resync (`SwingSpan`, min 0.3 s / max 0.55 s, Righetti 2015); knee roll is scheduled (`CrawlContact.KneeRoll`) and baked into the IK knee target (`CrawlCycle.KneeRollOffset`) and the solver (no IK root selection).

## Critical Files

| File | Purpose | Relevance |
|------|---------|-----------|
| Packages/com.uhpa.animation/Runtime/Gait/GaitPose.cs | Pelvis/arm pose for walk/run | Spring-mass run, walk anticipation, blends |
| Packages/com.uhpa.animation/Runtime/Gait/GaitMath.cs | RunningWeight, ArmRunningWeight | Walk/run blend weights |
| Packages/com.uhpa.animation/Runtime/Gait/CrawlCycle.cs | Crawl scheduling and landing | Liftoff guard, swing span, Cimmino palm projection, forecast caps |
| Packages/com.uhpa.animation/Runtime/Gait/CrawlBodySolver.cs | Crawl trunk pose | LM solver, locked horizontal, NominalPitch |
| Packages/com.uhpa.animation/Runtime/Gait/CrawlContact.cs | Knee roll, kneeling foot | KneeRoll schedule, RollDirection |
| Packages/com.uhpa.animation/Runtime/Animation/BurstTwoSegmentSolver.cs | IK | SolveRollingKnee now takes the rolled contact (no roll arg) |
| Assets/Game/Art/Watcher/WatcherAnatomy.asset | Watcher rig definition | Thigh bendAxis fixed to local -Z |
| Assets/UHPAPlayground/Tests/EditMode/KneeBendAxisTests.cs | Fixture test | Knee front must face forward |

### Key Patterns Discovered

- Root causes were mostly discontinuities: hard max/min switches, mode switches, fixed-iteration solvers, IK root selection, cyclic projections, thresholds, feedback loops (palms planned from the solved pelvis). Fix pattern: continuous functions of continuous inputs; no extra smoothing springs.
- Measure in the showcase with temporary PlayMode trace tests (scratchpad copies: ZzCrawlTrace.cs, zz/ZzMeshTrace.cs, zz/ZzShinTrace.cs, zz/ZzKneeTrace.cs, zz/ZzFloorTrace.cs) plus `jerk.py` (root-frame bone linear accel) and `ang.py` (angular accel of pelvis/chest/head). Never commit Zz* files.
- `UHPALimbTarget` is size-budgeted (512-byte pose packet test): do not add fields; bake into existing ones.

## Work Completed

### Tasks Finished

- [x] Run pelvis: spring-mass height (snap ~1400 -> <=18 m/s2)
- [x] Walk/run pelvis blend and walking heel-strike anticipation
- [x] Arm swing amplitude blend across walk/run (4280 -> within one-step bound)
- [x] Crawl liftoff diagonal-pair guard (body no longer collapses into the floor)
- [x] Crawl jerk sources: LM solver, scheduled knee roll, Cimmino palm projection, forecast horizon caps, nominal-pelvis palm planning
- [x] Crawl pelvis horizontally locked to root; body-specific nominal trunk pitch; full support weights
- [x] Watcher thigh bend axes fixed (shin no longer rolled 180 deg; leg mesh above floor)
- [x] Palms planned at the 151 deg stance arm (657c1315): no double right-hand steps, no over-reaching first steps after a stop
- [x] Profiled the user's editor: no in-game hitches (median 5.2 ms, max 6.5 ms); recording causes 33-67 ms hitches

## Files Modified

| File | Changes | Rationale |
|------|---------|-----------|
| GaitPose.cs, GaitMath.cs | spring-mass run, blends, anticipation | remove stance/mode switch snaps |
| CrawlCycle.cs, CrawlContact.cs, UHPAGaitData.cs | guard, swing span, roll, projection, caps, NominalPitch state | crawl stability and smoothness |
| CrawlBodySolver.cs | LM, locks, NominalPitch, full weights | trunk smoothness |
| BurstTwoSegmentSolver.cs, UHPAAnimationJob.cs | rolling knee without root selection | knee pops |
| WatcherAnatomy.asset | thigh bendAxis -Z | knee front was backwards |
| GaitCycleTests.cs, CrawlCycleTests.cs, KneeBendAxisTests.cs | new regression tests | run/transition/arm, diagonal pair, knee front |

## Decisions Made

| Decision | Options Considered | Rationale |
|----------|-------------------|-----------|
| Spring-mass run pelvis (Morin 2005) | spring smoothing; all-legs reach bound | physics-derived, no constants, keeps planted-reach guarantee |
| No global smoothing springs | spring everywhere | lag breaks contacts; recommend a single inertialization layer later |
| Pelvis horizontal follows root in crawl | 6-DOF chase of supports | trunk surged 10 cm; supports planned from nominal body |
| Body-specific nominal crawl pitch | one 72 deg for all | Watcher's shoulders sat at full arm reach |
| Fix Watcher data (bendAxis) + fixture test | runtime auto-flip | data bug; test catches any future model |
| Zombie deprioritized | reweight zombie skin | CEO decision; Watcher only |

## Pending Work

## Immediate Next Steps

1. Watcher crawl trunk pitch jerks (p99 ~1900 deg/s2, held variant ~955): all spikes are pitch, while a diagonal pair swings with the palm at u 0.8-0.9 — the SmootherStep peak deceleration of the swing palm's base point, which the soft stance-arm residual makes the trunk follow. Needs a design that decouples the trunk from the swinging hand without reintroducing support-weight chasing. Already tried and rejected (worse): hard thigh compression, knee-derived pelvis height, load-weighted swing knees, planted-only arm bound, kinematic Newton pose.
2. Done (c6f022d3): CrawlStaysSmoothThroughStopsAndTurnsOnTheSpot, PalmsArePlannedWithinTheStanceArm; turn tests in GaitCycleTests (90abef60). Showcase live tuning panel on Tab (bda6bc11), accepted by the user.
3. Turn-in-place (station 4) accepted by the user after f538faad (turn to rest 3.2 -> 2.1 s); partly fixed (9fa7f91e + predictive start): 2.5 steps per 180 deg, flat stance foot pivots with the body, swings aim at the body at touchdown, steps start before the stance feet lag 25 deg. Watcher stance heading lag max 125 -> 41 deg, crossing frames 52 -> 16. Remaining: residual crossing, heel/toe phases do not pivot (would need ball-pivot with the toe as the no-slip point), settle after a turn takes two slow steps (~0.6 s each).

### Blockers/Open Questions

- [ ] CrawlShowcaseTests.ThreeBodiesAndHeldVariants... still fails on the knee-model floor check (2.5 mm vs 2.25 mm limit; was failing before at 1.6 cm slide). User agreed to derive a justified slide/penetration threshold (screen-visible size) — not done yet.
- [ ] Optional: inertialization layer (Bollo GDC 2018 / UE5) as a final safety net — proposed, not approved.

### Deferred Items

- Zombie ankle and forearm skinning penetration (asset weights) — deprioritized by CEO decision.
- Walking double-support pelvis model (walk pelvis accel ~80-100 m/s2) — separate design.
- GaitCycle Burst job; hardcoded constants audit (torso lean 18 deg, head -80 deg, palm widening, solver weights).

## Context for Resuming Agent

## Important Context

- Reply to the user only in Russian; explain jargon in parentheses; never send videos; verify with measurements before calling them; call them with exact steps (Play, station keys 1-9, F to follow). Do not push. Branch work is in the Herdr worktree `codex-uhpa-foundation`; deploy by `git merge --ff-only feature/uhpa-foundation` inside `feature-uhpa-healthy-lab` (their open project; it has an unrelated local ProjectSettings.asset change — leave it).
- After batch Unity runs always `git checkout ProjectSettings/ProjectSettings.asset output` and delete new `Assets/UHPAPlayground/Tests/Generated/HealthyRunnerContext N.unity*` files.
- Pre-existing game test failures (10-17, AsciiRenderer rendering under -nographics, MeshyZombie, GloomSprout, Stone*, Recovery) are not regressions; compare against the baseline list before claiming.
- The user rejects invented numbers; cite sources (Morin 2005, Righetti 2015, Segers 2006, Madsen et al. 2004, Cavanagh & Lafortune 1980) or derive from body geometry/profile.

## Assumptions Made

- The showcase station 9 path is representative for crawl smoothness; root-frame bone accelerations and pelvis angular accel are the acceptance metrics.

## Potential Gotchas

- codedom (MCP `code`) needs `ref` for `in` parameters and dislikes shadowed lambda variable names.
- `CrawlShowcaseTests` floor/slide checks evaluate the knee contact model, not the skinned mesh; use ZzMeshTrace-style BakeMesh checks for real penetration.
- Changing `UHPALimbTarget` size breaks `PosePacketFitsThePerFrameCopyBudget`.

## Environment State

### Tools/Services Used

- Unity 6000.5.10f1 batch: `-runTests -testPlatform EditMode|PlayMode -testFilter ...`; MCP for Unity at http://127.0.0.1:8080/mcp via `tools/uhpa/unity_tool.py` (code/call); Herdr worktrees; ffmpeg for recordings (`-nostdin`).

### Active Processes

- Background: MCP for Unity HTTP server (uvx mcp-for-unity) and `herdr server` started in this session; the user's Unity editor (feature-uhpa-healthy-lab) is open.

### Environment Variables

- UHPA_MCP_URL

## Related Resources

- docs/uhpa/notes/phase-c-stealth-crawl.md (needs a revision entry for today's crawl changes)
- docs/uhpa/gait-showcase.md
- docs/game-design/decisions.md

---

**Security Reminder**: Before finalizing, run `validate_handoff.py` to check for accidental secret exposure.
