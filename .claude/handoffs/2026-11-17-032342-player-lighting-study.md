# Handoff: Player-camera lighting study

## Session Metadata

- Created: 2026-11-17 03:23 (Asia/Almaty)
- Branch: `codex/player-lighting-study`; [draft PR #66](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/66), base `main` at `247651bb`.
- Isolated Herdr workspace: `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-player-lighting-study`.

## Handoff Chain

- Continues from `2026-11-17-031516-parallel-lighting.md` in the sibling `codex-frank-house-roof-texture/.claude/handoffs/` directory. Read for scope only. Frank's house and PR #57 belong to the parallel session.

## Current State Summary

A read-only source audit of FranksConveyor found separate knobs for sun, ambient fill and reflection, two independent fog paths, URP processing and the camera's Ashen Night pass. The isolated Play Mode capture harness is in the draft PR. Both Unity editor slots were in use; no captures, clip or listening test were produced in this state.

## Codebase Understanding

### Architecture Overview

`FranksConveyorVisualStudy` applies the daytime Ashen Overcast state; `FranksConveyorLook` applies its own copy of the Volume profile; `ConveyorLevel` changes lighting at mission state transitions. `ReadablePixelCanvas` owns the final game world target, and `FogController` resolves managed fog per camera and position. Both standard and managed fog are enabled in the saved daytime configuration, although their visible overlap remains to be measured. See [audit and reproduction](../../docs/testing/player-lighting-study.md).

### Critical Files

- [PlayerLightingStudy.cs](../../Assets/Game/Editor/PlayerLightingStudy.cs): real farm camera audit followed by a disposable scene with a fixed eye path, Watcher, and a camera-relative Ring Lantern.
- [Study notes](../../docs/testing/player-lighting-study.md): initial audit, frame numbers, settings and audio gap.
- [Accepted palette](../../docs/game-design/color-palette.md): eight stops, unchanged.

## Work Completed

- Created independent draft PR before its Herdr workspace; hydrated LFS in that workspace.
- Implemented diagnostic switches and 4 matched A/B and lantern captures. Ran the Unity bundled C# compiler against cached Unity and project assemblies, with no errors or warnings in the new file. This did not open the Unity Editor.
- Includes line-of-sight assertions for the hidden source before and after the turn; they run as part of capture and have not yet been executed.
- Checked the dirty original checkout without writing its files. No changes to farm or house assets, player prefab, shaders or pipeline.

## Decisions Made

- Keep exposure, palette and camera identical across lab takes. Use A as the daytime farm light transplanted to the lab without fog; audit fog separately in the live farm.
- B is an unapproved candidate: lower fill, deeper directional shadows, a tight threshold spot and short rim light for Watcher. No rollout.
- The existing bell is a delivery cue. The hidden work sound and directional listening test are outstanding.

## Immediate Next Steps

1. Count top-level Unity instances machine-wide, excluding child workers. Once a slot is free, run Unity 6000.5.10f1 on this worktree and choose Dark Fantasy → Lighting → Capture player lighting study. Batch mode is also an editor slot.
2. Check the capture output and log. Compare source isolation shots from the road and lower level; examine per-region contrast on the steps, Watcher and before the corner. Check for spill through the partition. Revise B if the visual acceptance checks fail.
3. Assemble matched panels for empty hand and lantern, and a 20 fps A/B clip. Verify the published assets from the GitHub PR as a reviewer. Keep draft if visual evidence is absent. Do not close the worktree before merge.
4. Test the hidden source with an approved positional cue before the visible reveal, including voice and footsteps. Document timing and any absent sound asset separately.

## Important Context

The user authorized only a lighting study. Do not change PR #57, working scenes, generators, shared palette, exposure or renderer. Preserve useful near-field orientation and a dark interval before the reveal. The camera capture is the world buffer before screen presentation; show final Game-view output too if presentation materially alters readability. No GPU timing is available.

## Environment State

Unity 6000.5.10f1. At preparation the two editor processes were on `main` and the Frank house worktree. Do not close another session's editor. The lighting worktree has an isolated copy of the import cache; it is not tracked. Cleanup remains pending until review, merge and verification.

## Related Resources

- [Game design notes: readability](../../notes/01_геймдизайн.md#уровни-пейсинг-читаемость)
- [Shared prefab and scene rules](../../docs/team/shared-prefabs-and-scenes.md)
