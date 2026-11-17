# Handoff: Watcher fast fall animation

Continues from [first-person falls](./2026-11-17-054800-first-person-fall.md).

## Current State Summary

PR #84 builds on the merged shared fall effects. This work only changes the animation of the shared Watcher prefab. Another session owns the party failure cutscene.

## Important Context

No automatic ragdoll or camera pullback when falling. Preserve control, the four-edge speed streaks, shake and FOV. The same downward-speed thresholds drive the pose and visual feedback: start at 7 m/s, full at 12 m/s. Keep the authored 8 fps character presentation.

## Work Completed

Added a limb layer to WatcherClipAnimation over the existing jump and fall clips. Arm sweeps and leg kicks have different phases and grow with speed. A hand holding an item keeps its grip. As the ordinary landing pose starts, the layer fades; it clears on contact or when another system takes ownership of the body. The first-person camera and simulation rules are not modified.

## Decisions Made

Reuse the existing locomotion source for owner and remote body samples rather than adding animation network messages. Reuse the fall feedback strengths; Inspector controls tune the two limb amplitudes independently. Party rollback and the cutscene are outside this PR.

## Critical Files

- Assets/Game/Scripts/Locomotion/Clips/WatcherClipAnimation.cs
- Assets/Game/Scripts/Locomotion/PlayerRagdoll.Fall.cs
- Assets/Game/Editor/Tests/WatcherClipLocomotionTests.cs
- docs/game-design/fall-feedback.md

## Validation Performed

The first Unity run passed 37 targeted tests. A matched local-host capture on the Conveyor exercised the outside debug camera and first-person camera. The outside comparison uses the same drop with limb amplitude turned off for the baseline. The visual tuning pass widened the swing in the front plane so it reads from the front. Unity was started with Burst compilation disabled for verification after an editor crash on scene load.

## Blockers and Open Questions

A remote client has not been used to see another player's pose. See the current PR for the final result and attached proof. No merge has been requested.

## Immediate Next Steps

Review the limb motion in the attached clip and do a co-op playtest if approved. Merge only after authorization; prune the worktree per the project workflow.
