# Handoff: Frank’s window lunge and the captive’s knockout

Continues from [the night capture implementation](2026-11-27-122442-frank-night-capture-implementation.md). Updated 27 November 2026 in the Herdr worktree for [PR #119](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/119), branch `codex/frank-night-capture`.

## Current State Summary

The user reviewed the full gameplay clip and asked for Frank to appear as a jump scare from the teammate’s view. Frank now pulls the first climber indoors, strikes them, and the captive wakes up in the locked basement cell without seeing the route. The other player can raise the ladder during the knockout.

## Codebase Understanding

### Architecture Overview

The capture shares one replicated clock across peers. The existing event focus releases at the threshold. A captive-only presentation frames the strike and hides the descent, and an independent action lease owns the escort. Cage arrival restores the ordinary camera and movement. Gameplay authority still owns the cage, ladder and optional rescue.

### Critical Files

- `Assets/Game/Scripts/FranksConveyor/ConveyorLevel.NightCapture.cs` owns the timings and local blackout.
- `Assets/Game/Scripts/Frank/FrankGrabPose.cs` frames the captive’s view and poses the punch.
- `Assets/Game/Editor/Tests/ConveyorNightScenePlayTests.cs` covers the actual solo loop from the first climb.
- `docs/game-design/farm/night-capture.md` records the accepted sequence.
- `docs/validation/frank-night-capture/README.md` collects the game camera evidence.

## Work Completed

Implemented the sudden lunge from the window, a positional cue, the private first-person strike and a blackout that lasts through the transfer. The cage ambience picks up when the owner arrives. Recorded full gameplay with both extraction branches from standalone Unity clients.

## Decisions Made

The shared camera stops at the house threshold so outside players can act while the captive is unconscious. The existing Frank model and farm setup are shared sources. The window cue and body impact reuse existing clips. Camera offsets and timings are initial playtest values.

## Pending Work

The scare’s subjective impact and live microphone with ordinary co-op traversal remain playtest items. PR review and merge remain with the team.

## Immediate Next Steps

1. Review the teammate and captive clips in PR #119 and the complete gameplay edit.
2. Play the normal cooperative farm route and tune the moment of the lunge and the duration of the cut if needed.
3. After a separately authorized merge, verify integration and clean up the worktree using Herdr.

## Important Context

The standalone recording staged positions between tested interactions and bypassed early deliveries. The actual mount, pull, ladder raise, cell interactions and portal transitions are part of the game. The capture helpers were temporary and do not belong in the commit.

## Validation Performed

Unity 6000.5.10f1 passed 53 focused EditMode checks. The final rescue capture used a standalone macOS host and client. The cooperative checks cover the two separate viewpoints, the raise during the private scene, subsequent cell arrival and both extraction choices. Exact results and evidence are in the PR.
