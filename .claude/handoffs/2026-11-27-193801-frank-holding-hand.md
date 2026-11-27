# Handoff: Frank's holding hand in the window scene

Continues from [the captive camera and strike timing](2026-11-27-192108-frank-captive-camera-timing.md). The changes are in the existing Herdr checkout for [PR #119](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/119).

## Current State Summary

The user approved the camera and strike timing. They reported that the hand gripping Watcher looked crumpled during the drag. The original pose rotated the wrist toward a fixed world-space target, folding the weighted cuff as the elbow changed angle.

## Critical Files

- `Assets/Game/Scripts/Frank/FrankGrabPose.cs` poses the gripping hand through the window pull and strike.
- `Assets/Game/Scripts/Frank/FrankPunchFist.cs` derives the wrist's forearm-relative rest rotation from the skin bind pose.
- `Assets/Game/Editor/Tests/ConveyorNightScenePlayTests.cs` checks that the actual scene reaches the full grip and keeps the wrist within the configured range.
- `docs/validation/frank-night-capture/README.md` links the two close-up frames.

## Work Completed

Limited wrist swing and twist relative to the forearm and softened the finger curl. The grip continues to follow the ragdoll shoulder during the handoff to the strike. The new first-person take shows the sleeve and palm from the same camera as the reported defect.

## Decisions Made

The wrist uses the skin's bind pose as its reference because the cuff shares skin weights with the wrist. The angle limit and closure are scoped to the night window grip. The regular grab attack and punch still use their existing posing paths.

## Important Context

The before and after close-ups were captured at around 5.39 seconds in matched standalone recordings. The full after clip is `/Users/1nternetdirector/.codex/visualizations/2026/11/26/01a217aa-2cdb-7012-9dec-f96656b2db2c/frank-first-player-grip-fixed.mp4`. The capture harness and Unity's unrelated serialization output stay outside the commit.

## Validation Performed

All 70 focused Unity 6000.5.10f1 checks passed, including the new wrist-range assertion in the actual solo scene. Two standalone macOS clients passed the filmed capture, fall, ladder raise, sheep reentry and captive awakening. The complete captive recording contains game audio and runs 18.6 seconds. Blackout and awakening occur at 6.87 and 12.53 seconds in the new take.

## Pending Work

PR review and merge are with the team. Full cooperative play from the opening and live microphone remain broader playtest items.

## Immediate Next Steps

1. Review the revised grip on PR #119.
2. After a separately authorized merge, verify integration and clean up the existing Herdr checkout.

## Integration with main

The user approved merging PR #119 after validating the combined scene. The three conflicts preserved the shared farm HUD and six-sheep yard while keeping the captive blackout in the GUI event. Both decisions documentation entries survived. All 104 focused Unity checks passed, including the actual yard and the network gate test. A staged daytime two-client probe timed out on the first verdict after the coaching sequence and passed on the unchanged build on retry. Both night rescue and abandonment passed on two separate macOS processes. See `docs/validation/frank-night-capture/README.md` for the matched captures. Live microphone input was outside these checks.
