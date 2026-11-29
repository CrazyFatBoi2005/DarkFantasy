# Handoff — eye glints and sparks on Frank’s Conveyor

## Session Metadata

- Date 2026-11-26
- Herdr workspace wED, branch codex/franks-conveyor-raven-eye-vfx
- [PR #115](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/115)
- Continues from [Raven sphere fit](2026-11-17-154341-raven-aura-fit.md).

## Current State Summary

The user chose to remove the aura from the perched Raven V19 in FranksConveyor and keep the red eye glints and sparks. The branch implements that choice and includes matched captures from the actual solo player camera. Unity 6000.5.10f1 with graphics passed all six focused checks on both the baseline and the feature branch. A separate run checked the approach and optional dialogue with a short capture of the sparks.

## Architecture Overview

The shared Readable renderer draws the original three eye glints and their stepped sparks for the farm encounter. It now restricts the inversion shell, feather matte, scene-colour copy and red-black eye threads to the separate portrait rendering path. The current party failure cutscene on main uses Red Moon. The existing Raven V19 prefab and authored FranksConveyor placement continue to supply the model and dialogue.

## Critical Files

| File | Purpose |
| --- | --- |
| Assets/Game/Rendering/FranksFarm/RavenAuraFeature.cs | Shared rendering entry point with the farm and portrait paths. |
| Assets/Game/Scripts/FranksConveyor/RavenArrivalLook.cs | Supplies the perched raven’s head transform and gaze. |
| Assets/Game/Editor/Tests/RavenArrivalTests.cs | Solo player-camera, gaze and dialogue coverage. |
| docs/game-design/vfx-audio-brief.md | Approved appearance and sound decision. |
| docs/game-design/references/raven-v19-prefab/conveyor-eye-vfx-comparison.png | Matched Unity player-camera frames. |

## Files Modified

The renderer stopped scheduling sphere inputs for world cameras, and the farm component stopped collecting renderers for the unused matte. The existing player-camera test now checks for red pixels around the eyes and checks that the previous widespread inversion is absent. The VFX brief records the approved visual.

## Decisions Made

Keep the original eye positions, red shader and stepped spark cadence. Limit the removal of the sphere and eye threads to the farm appearance. The existing sound decision leaves dialogue room without a continuous VFX loop.

## Important Context

The old render test used the feature toggle to compare the same farm camera with and without inversion. The updated test still uses the real world render target and launches the normal solo dialogue. Baseline and feature captures are from separate launches of the same scene and have the same camera framing. No C# compile or shader errors were reported in those runs.

## Assumptions Made

The request names Frank’s Conveyor, so this is the presentation of the perched arrival encounter. Co-op clients, a standalone build and a separate portrait-camera run were outside this local verification.

## Potential Gotchas

Several tracked assets were rewritten by Unity import in this branch. Those generated changes were excluded and the initial tracked state was restored. Use the Herdr checkout and preserve unrelated changes in other working copies. The eye effect is small by design, so compare the detail panels or the close video as well as the spawn view.

## Immediate Next Steps

Review the matched frames in PR #115 and merge only after authorization. After merge, fetch and verify integration, then check the Herdr workspace for local files worth keeping before removing the workspace and local branch.
