# Handoff: Frank pulls the climber through the window

Continues from [the captive’s knockout](2026-11-27-132502-frank-night-knockout.md), 27 November 2026. This work is in the Herdr checkout on `codex/frank-night-capture` for [PR #119](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/119).

## Current State Summary

The user corrected the choreography after watching the cut footage. Frank appears with a short harsh grunt, braces against the sill, grabs the climber, raises them and retreats. The model follows the open window and the ladder falls after the player is inside. The teammate sees the sequence continuously.

## Architecture Overview

The capture uses the existing shared house’s `Office window clearance` transform, the window ladder and the canonical Frank rig. An independent scripted motion interval owns the captive from detach through confinement. Frank’s IK and the silhouette of the captive both use the same window path. The authoritative stage drives the delayed ladder fall and then releases group focus. The private strike and wake play at the end of that shared beat.

## Critical Files

- `Assets/Game/Scripts/FranksConveyor/ConveyorLevel.NightCapture.cs` owns the path, timing and voice.
- `Assets/Game/Scripts/Frank/FrankGrabPose.cs` owns the grip, the brace and the captive pose.
- `Assets/Game/Resources/FranksConveyor/FrankWindowScare.wav` is a wordless sound effect from the free itch.io pack.
- `Assets/Game/Editor/Tests/ConveyorNightScenePlayTests.cs` exercises the saved farm scene.
- `docs/game-design/farm/night-capture.md` records the user-approved order.
- `docs/validation/frank-night-capture/README.md` collects the game-camera comparisons.

## Work Completed

Implemented the ordered reveal, grab, pull and fall with a spatial sound effect. Frank leans through the opening and the captive folds and trails as the pair moves inside. The raven speaks after the group focus is released. Recorded a continuous shot from each of two connected standalone players with game audio.

## Decisions Made

Kept the observer’s camera on the whole window until the ladder has fallen. Used the same canonical rig and geometry with scene-specific timing. The temporary recording driver staged the approach to late delivery and then called the actual ladder, pickup and game interactions. The game’s character performances use nonverbal sounds, with written dialogue for words.

## Pending Work

Artistic timing can be assessed in the actual cooperative route with a physical microphone. PR review and merge are with the team.

## Immediate Next Steps

1. Review the observer’s continuous window sequence in PR #119.
2. Play the full normal route and check need for timing or contact adjustments at varied climb positions.
3. After a separately authorized merge, verify integration and clean up the existing Herdr checkout.

## Important Context

The two video views are separate takes from the same standalone run. The new capture proof stops after ladder reentry and the captive wake. Earlier standalone verification in the same PR covered the rescue and abandonment outcomes. Recording helpers and build settings churn stay outside the feature commit.

## Validation Performed

Unity 6000.5.10f1. The focused tests cover the centred path, actual ladder trigger, recovery of captive movement, solo latch and the shared Frank rig. The standalone test asserts that the ladder stays up on receipt of focus and that the captive is inside before the ladder falls on both peers. The latest footage and validation are in the PR.
