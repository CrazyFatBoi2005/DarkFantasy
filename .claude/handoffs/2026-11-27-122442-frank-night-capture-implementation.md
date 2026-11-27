# Handoff: Implemented Frank’s night capture and optional rescue

## Current State Summary

The scene implementation is in [draft PR #119](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/119). Herdr workspace `wEE`, branch `codex/frank-night-capture`, checked out separately from the main workspace. The two pushed feature and evidence commits are `5484dcb40` and `c747641f0`; verify the latest PR head on resume.

## Codebase Understanding

### Architecture Overview

ConveyorLevel owns capture, patrol and evacuation state. FarmSheepRound replicates the captive and extraction state. The existing EventFocusSource owns the group lock, and Frank’s escort owns the captive lock independently. During split evacuation the server keeps Escape/Chase active until the free farm roster is empty. The authored capture escort follows the existing house NavMesh from the office to the workshop. Hearing is scoped to the existing floor plans through 17 authored zones.

## Critical Files

- `docs/game-design/farm/night-capture.md` specifies the accepted episode.
- `Assets/Game/Scenes/FranksConveyor.unity` binds the shared house and ladder with the capture props, room markers and Raven.
- `Assets/Game/Scripts/FranksConveyor/ConveyorLevel.NightCapture.cs` manages capture, confinement and the ladder.
- `Assets/Game/Scripts/FranksConveyor/ConveyorLevel.Extraction.cs` manages rescue and completion.
- `Assets/Game/Editor/Tests/ConveyorNightScenePlayTests.cs` exercises the Solo Playtest flow.
- `docs/validation/frank-night-capture/README.md` holds player-camera evidence.

## Work Completed

Implemented capture near the top of the existing ladder, synchronized fall and raise, independent escort lock, the cell and labeled keys, dark captive-only audio, Raven's mission line and abandonment recap. Added awake patrol and the 2–3 second room/source hearing decision. Added the split-portal outcome and checkpoint reset. Used three subagents for capture, hearing and portal work.

## Decisions Made

- The solo captive can reach the same physical latch from inside.
- One-handed items can travel through the escape ladder. If Frank grabs the sheep carrier, the sheep drops at the foot of the ladder.
- The scripted escort and its group focus use the same simulation clock for frame hitches.

## Important Context

The normal scene and prefab structures stay the authoritative sources. The PR does not merge or deploy gameplay. The original checkout contains unrelated work. Review any newer PR against main that also changes the Conveyor yard or scene. A temporary development build harness was used only for verification.

## Pending Work

## Immediate Next Steps

1. Review the embedded images and scene flow in PR #119.
2. Play the full route with voice on two players, compare how long rescuers need in the house and listen to the captive cue.
3. After a separately authorized merge, verify integration and clean up the Herdr worktree according to AGENTS.md.

## Validation Performed

The standard Solo Playtest passed the ladder mount with a one-handed lantern, capture focus, threshold release, sheep drop, confinement, captive-only audio, awake patrol and opening the solo latch. The three GitHub image files decode at 299×224 and match the exact local captures. The Unity macOS development build succeeded. Separate NGO host and client processes passed the rescue and abandonment outcomes, including the common focus, threshold release, owner-specific captive audio, remote cage interactions and final rally in the hub. The final focused Unity suite passed 47 of 47 on the saved scene, including reopening the gate, raising the ladder and mounting it again. The walkthroughs staged positions for interactions in the network app. Live voice and continuous duo traversal remain playtest topics.
