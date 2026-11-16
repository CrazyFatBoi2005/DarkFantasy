# Handoff: fade skull threads after input

## Current State Summary

The user liked the merged pull, turn and jump effect from PR #63 and asked for fade-out when input stops. Draft PR #65 targets main in Herdr workspace wCS, branch codex/skull-thread-fade.

## Important Context

Use the existing shared SkullPartView and HeadBindingThreads renderer. This is a presentation change: movement, jump timing, player tint and the separate fall-return rendering remain as before. The local opacity falls over about 0.18 seconds and comes up from the current value when input resumes.

## Work Completed

Added the local fade envelope and applied it to both strands and motes. Cached yaw remains usable during a short idle so a new direction can sweep while the effect comes back. Normal attached head effects use default opacity. The farm capture and before/after comparison are under docs/testing/skull-thread-fade. The temporary capture source was removed.

## Decisions Made

Fade the existing renderer rather than add another effect. Preserve the previous direction during the fade and leave the fall-return blackout separate.

## Critical Files

- Assets/Game/Scripts/Skeleton/SkeletonPartView.cs
- Assets/Game/Scripts/VFX/HeadBindingThreads.cs
- Assets/Game/Editor/Tests/HeadBindingThreadTests.cs
- docs/testing/skull-thread-fade/README.md

## Validation Performed

C# compilation and scoped whitespace checks passed. The real FranksConveyor solo lobby was captured in Play Mode; opacity reached zero after release, and a second run confirmed re-input while the fade was in progress. No two-client gameplay proof in this follow-up.

## Blockers and Open Questions

Only player review and later integration remain. Do not clean up the worktree before verified merge; inspect local Unity importer artifacts before removal.

## Immediate Next Steps

1. Let the user review the GIF or playtest the draft branch.
2. Merge only when explicitly authorized, then verify remote main and close out the Herdr workspace if clean.

## Retraction follow-up

The user found the opacity-only fade too subtle and requested that the free ends retract toward the skull. The updated envelope shortens the visible offset and strand movement over about 0.34 s; opacity falls mainly in the second half. New input extends from the current length. Actual solo farm captures show partial retraction, reversal during retraction, and complete retraction. Replace the old PR evidence with docs/testing/skull-thread-fade/pull-and-retract.gif and retract-before-after.jpg.
