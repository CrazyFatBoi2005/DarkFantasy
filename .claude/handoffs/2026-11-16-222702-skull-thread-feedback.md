# Handoff: Restore color and motion to skull threads

## Current State Summary

Follow-up to merged PR #62. The user played FranksConveyor from main and rejected the washed-out color, stiff strands, and weak jump compression. The fix is isolated in Herdr branch codex/skull-thread-feedback, based on 4505e0ed.

## Important Context

The user wants the original player-color identity and alive-looking strands, without the incorrect tether to the ashed body. This pass preserves ground acceleration, jump delay, jump velocities, death and return decisions. The requested improvement is how the same actions read in motion.

## Work Completed

Reused the player tint selection from NecromancerHeadVfx. Added optional independent moving strands to the existing binding renderer; living neck behavior retains its old defaults. The jump gathers a long loose fan to a small bright bundle with an ease-out curve, then opens quickly and relaxes on release. Updated player-death.md and added an Edit Mode test for the windup curve.

## Decisions Made

- Keep the same timing and player movement as PR #62 for this comparison.
- Use local shape, speed and player hue to distinguish pull, compression and release.
- Preserve the dead-body tether guard and use the same hue for the separate return effect.

## Critical Files

- Assets/Game/Scripts/Skeleton/SkeletonPartView.cs
- Assets/Game/Scripts/VFX/HeadBindingThreads.cs
- Assets/Game/Scripts/VFX/NecromancerHeadVfx.cs
- Assets/Game/Editor/Tests/HeadBindingThreadTests.cs
- docs/game-design/player-death.md

## Validation Performed

The runtime and editor sources compiled against the Unity 6000.5.10f1 assemblies; scoped diff whitespace checks passed. The in-game visual comparison requires a free Unity Editor slot.

## Blockers and Open Questions

Two Unity instances were occupied when the capture was queued. The capture helper is /tmp/SkullFeedbackCaptureTemporary.cs and should not be committed. The user may want further tuning after looking at the motion in the real game camera. Prior two-client gameplay acceptance remained open.

## Immediate Next Steps

1. Use a free editor slot to render the four comparison phases in the real farm scene; review them and attach labeled evidence to the draft PR.
2. Run HeadBindingThreadTests in Unity and verify that the living neck binding continues to use its existing defaults.
3. After merged integration, inspect the worktree for local changes and close out Herdr without force.

## Capture follow-up

Unity returned 31/31 targeted Edit Mode passes. The real solo farm supplied a matched pull comparison, a staged windup/release strip, and a 42-frame scripted live motion loop. The committed GitHub media sits under docs/testing/skull-thread-feedback and is embedded in draft PR #63. The helper was removed. Await player feedback; no merge has been authorized. Two-client visual acceptance remains pending.

## Direction change follow-up

The user liked the stronger effect but asked the strands to glide into the new direction rather than teleport. Render-only yaw now takes the short arc, with a brief hold of the previous heading between keys. Movement, jump and return inputs are unchanged. Unity 6000.5.10f1: 32/32 targeted tests passed. A real FranksConveyor solo capture switches from a left pull through a brief neutral frame to a right pull, then jumps; the loop is docs/testing/skull-thread-feedback/turn-and-jump.gif. Do not interpret this as a two-client test.
