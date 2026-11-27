# Handoff: Captive camera smoothing and earlier Frank strike

Continues from [the physical capture](2026-11-27-181836-frank-ragdoll-and-ladder.md), 27 November 2026. Work is on the existing Herdr checkout for [PR #119](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/119).

## Current State Summary

The user approved the rest of the encounter and asked to smooth the captive camera during the drag and remove the wait for the knockout. The eye and gaze now have separate damping. Frank starts the strike when the scripted pull is complete and the physical body is inside. The teammate keeps the original focus until the stand-alone ladder fall is visible.

## Architecture Overview

The capture stages share server time. A replicated knockout timestamp lets the owner transition from the shared window focus to the private camera without releasing the escort lock. The ladder continues using its separate replicated drop time and existing rigidbody. Camera damping is local and does not write into ragdoll physics.

## Critical Files

- `Assets/Game/Scripts/Frank/FrankGrabPose.cs` owns the local eye and gaze damping.
- `Assets/Game/Scripts/FranksConveyor/ConveyorLevel.NightCapture.cs` separates the strike and ladder milestones.
- `Assets/Game/Scripts/FranksConveyor/FarmSheepRound.NightCapture.cs` replicates the knockout timestamp.
- `Assets/Game/Editor/Tests/ConveyorNightScenePlayTests.cs` checks the actual saved scene.
- `docs/game-design/farm/night-capture.md` records the accepted scene.
- `docs/validation/frank-night-capture/README.md` links the comparative camera evidence.

## Work Completed

Smoothed the view during the window passage and camera handoff. Recorded the full captive scene with native sound. Blackout began at about 6.9 seconds and wake at 12.5 in the captured take, about 1.6 seconds earlier than the previous take.

## Decisions Made

Used the same body simulation and ladder timing. The punch motion begins on the room side and no longer waits for the teammate to finish watching the ladder. The previous audio and cage presentation still apply.

## Pending Work

Review and merge are with the team. Full cooperative play from the start of the farm still remains for playtest.

## Immediate Next Steps

1. Review the full updated first-person take and the before/after GIF in PR #119.
2. Play the ordinary cooperative route if timing or camera damping needs further feedback.
3. After a separately authorized merge, verify integration and clean up the Herdr worktree.

## Important Context

The recording staged both players at late delivery and used actual game interactions thereafter. Both peers checked that the strike begins through the window, the witness remains in focus, the ladder can be raised, and the captive wakes. The recording harness stays outside the commit.

## Validation Performed

The standalone macOS host and client passed. All 70 focused Unity 6000.5.10f1 checks passed, including the solo scene.
