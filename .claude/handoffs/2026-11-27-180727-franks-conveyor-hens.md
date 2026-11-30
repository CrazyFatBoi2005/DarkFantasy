# Handoff for the FranksConveyor hens

## Session Metadata

2026-11-27 Asia/Almaty. [Draft PR #120](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/120) uses Herdr branch `codex/franks-conveyor-hens` against `main`. The workspace is under the DarkFantasy Herdr worktrees. [Previous handoff](2026-11-27-005658-conveyor-sheep-yard.md).

## Current State Summary

The three chickens in FranksConveyor walk short loops, stop with their feet down, peck the ground two or three times, and move on. Each has its own grounded route and phase offset. The actual Unity Game view shows the original chicken art in motion with the farm's regular lighting.

## Important Context

The user authorized merging [sheep yard PR #118](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/118). It is in pushed main at `09d5fccffb06bab9b960d9fbccb362bec7e6d426`. The old Herdr checkout `wED` retains local recovery files and validation outputs, including the standalone playtest. Its worktree and local branch were retained to preserve those files.

## Architecture Overview

The shared livestock prefab has one skinned mesh and four bones. FarmHen samples the session clock for pose and world position. FarmHenSetup bakes scene routes onto the terrain, validates clearance, and is reused by the livestock importer and scene placement.

## Critical Files

- `Assets/Game/Scripts/FranksConveyor/FarmHen.cs`
- `Assets/Game/Editor/FranksConveyor/FarmHenSetup.cs`
- `Assets/Game/Art/FarmLivestock/Generated/LivestockPart01.prefab`
- `Assets/Game/Scenes/FranksConveyor.unity`
- `Assets/Game/Editor/Tests/FarmHenTests.cs`
- `docs/validation/franks-conveyor-hens/hen-walk-peck.gif`

## Files Modified

Shared chicken prefab and generated mesh, hen pose and route scripts, route overrides on the three scene instances, targeted tests, farm design notes, and one short gameplay GIF.

## Decisions Made

Keep the existing chicken shape and atlas. Animate feet, torso and neck as ambient movement, with independent timing for each bird. The routes loop locally inside the yard.

## Assumptions Made

The current route lengths and animation timing are tuning values for the farm as authored. Navigation and collision against actors are outside the ambient motion model.

## Potential Gotchas

If an author moves the fences or changes the terrain around the yard, revalidate the four waypoints for each hen. Rerunning the rig and route authoring tool restores the authored route values. The main checkout contains unrelated changes. Keep work in the PR's matching Herdr workspace.

## Validation

Unity 6000.5.10f1 saved the shared rig and validated all three route clearances. In a solo Unity session, all three hens moved at least 0.35 m and reached their peck pose. Eleven focused tests passed in headless Unity, and the remaining sheep-yard play test passed with graphics enabled. A 17-second Game view video shows a close-up and the group. A separate standalone client was not used to check hen visuals.

## Immediate Next Steps

Review the animation using the embedded GIF in PR #120. After the user authorizes merging, verify integration into pushed main and follow the normal Herdr cleanup. Check the old sheep workspace for any recovery files that still need to be retained before retrying its cleanup.
