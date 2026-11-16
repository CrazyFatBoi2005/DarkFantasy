# Handoff: player regressions on Frank’s Farm

- Created: 2026-11-16
- Branch: codex/farm-player-playtest-regressions
- Base: origin/main at 865d7589 (merge of PR #31)
- Continues from: [Watcher reconciliation](2026-11-16-050138-consolidated-watcher-pr.md)

## Current State Summary

Fixed three related regressions against the actual Frank’s Conveyor scene and the co-op prefab spawned by its lobby. The feature branch contains the fix and comparable Unity Play Mode captures. The user's separate main playtest editor and the original project checkout were left intact.

## Important Context

The previous merge check validated a different player configuration and did not exercise the farm route and impact. The real lobby spawns `FarmCoopPlayer`: its legacy rig already serialized 8 fps, but the active UHPA rig disregarded it. An out-of-reach foot could drag the pelvis toward the ground on ordinary slopes. During horse impact the ragdoll itself stayed supported, but its camera could pass below the road; monitor the live pelvis only before recovery deactivates the physics skeleton.

## Decisions Made

Sample the existing root-relative locomotion pose at the configured 8 fps. Keep character translation, gait simulation, camera and physics live; do not replace the farm prefab or change the scene. Limit the maximum lowering an ordinary standing pose can request from a stale foot. Clamp the fallen camera against nearby solid surfaces during the ragdoll and rise, using the existing obstruction solver.

## Validation

Ran a solo host of the real scene in Unity Play Mode before and after. After: climbed 1.03 m, descended 0.91 m, and the pelvis stayed at least 0.798 m above the root in both runs. The shin held its local pose for 57/70 and 60/73 measured frames; the root continued moving. The actual horse collision knocked the player down, and the player stood and moved again. The minimum camera height over the road went from −0.058 m to +0.044 m. All 42 selected Edit Mode tests passed (camera obstruction, gait, ground contact, recovery, and lift cargo). Captures are in the review evidence below.

## Critical Files

- [UHPA host](../../Assets/Game/Scripts/Locomotion/WatcherUhpaLocomotion.cs)
- [Standing gait and cadence](../../Assets/Game/Scripts/Locomotion/WatcherStyleMotionSource.cs)
- [Ragdoll](../../Assets/Game/Scripts/Locomotion/PlayerRagdoll.cs) and [camera obstruction solver](../../Assets/Game/Scripts/Locomotion/CameraWallClamp.cs)
- [Slope comparison](../../docs/team/playtest-media/farm-player-regressions/slope.jpg) and [horse comparison](../../docs/team/playtest-media/farm-player-regressions/horse.jpg)

## Pending Work

A second client was not used for this verification. The PR targets main and awaits review; do not remove the Herdr worktree until the decision and remote target are verified. The before/after test is a solo host using the same prefab and actual wagon, not a check of every off-road collision or drop.

## Immediate Next Steps

1. Review the PR screenshots and, if requested, reproduce the climb, descent and horse impact as the joined client in a fresh session.
2. After authorized merge, verify the exact fix is on origin/main, then close the Herdr worktree after preserving local evidence.
