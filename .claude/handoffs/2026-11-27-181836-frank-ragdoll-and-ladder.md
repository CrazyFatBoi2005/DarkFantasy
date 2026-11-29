# Handoff: Frank's physical capture and ladder fall

Continues from [the window choreography revision](2026-11-27-175031-frank-window-pull.md), 27 November 2026. This is the existing Herdr branch and checkout for [PR #119](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/119).

## Current State Summary

The user asked to stop the Watcher from flying through the pull, keep Frank in the captive's first-person frame, remove the disliked cue and let the ladder fall under physics. Frank holds a driven shoulder joint on the existing parallel Watcher ragdoll. The body reacts to gravity and the sill. The captive’s event focus follows Frank until impact. The ladder receives a small outward impulse only after the body clears, then falls under gravity.

## Codebase Understanding

### Architecture Overview

The capture uses the shared Frank rig, house aperture marker and ladder. The ragdoll is a temporary presentation mode with its own grip joint. It does not enter the player's death state. The host simulates the ladder with a Rigidbody and publishes its pose to the client. Ladder interaction is restored on landing. The positional landing foley comes from the existing wood contacts.

### Critical Files

- `Assets/Game/Scripts/FranksConveyor/ConveyorLevel.NightCapture.cs` controls focus, clearance and the delayed release of the ladder.
- `Assets/Game/Scripts/Locomotion/PlayerRagdoll.Capture.cs` uses the canonical physics rig and owns the capture grip.
- `Assets/Game/Scripts/Frank/FrankGrabPose.cs` links Frank's hand, the shoulder target and the captive's camera.
- `Assets/Game/Scripts/FranksConveyor/HouseWindowLadder.cs` simulates the fall, displays the remote pose and restores the mount.
- `Assets/Game/Editor/Tests/ConveyorNightScenePlayTests.cs` exercises the saved farm scene.
- `docs/game-design/farm/night-capture.md` records the accepted behavior.

## Work Completed

Replaced the rigid pose and fixed rotation of the ladder. Preserved the two phase order and the physical opening. Removed the scream cue and the default event focus beep in this encounter. Kept only game world sounds and the private impact. Captured both views without editing between the beats.

## Decisions Made

Character audio remains nonverbal. The witness camera stays on the opening while the captive's focus follows Frank. The focus input lock and the temporary ragdoll have separate lifetimes. Cooperative scenes show one server ladder, with the Watcher ragdoll simulated on each peer.

## Pending Work

Timing and character weight can be reviewed during ordinary cooperative play. PR review and merge are with the team.

## Immediate Next Steps

1. Compare the continuous two views and the physics evidence in PR #119.
2. Play the complete farm route with two people and check the actual gameplay rhythm near the ladder.
3. After a separately authorized merge, verify integration and clean up the Herdr checkout.

## Important Context

Standalone verification stages the players near late delivery. Climb, capture, aim, fall, raise, sheep pickup, climb into the house and awakening run through the actual scene. Tests replace the temporary recording harness. Earlier runs on this PR verified the separate extraction outcomes.

## Validation Performed

Unity 6000.5.10f1 passed 70 focused EditMode checks. They cover the actual solo scene, the temporary ragdoll, captive gaze, physics ladder, cell and remount. The standalone host and client verify the real scripted capture, cleared opening, fall and raise.
