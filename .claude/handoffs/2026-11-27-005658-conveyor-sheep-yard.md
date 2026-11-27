# Handoff: FranksConveyor — sheep yard and Frank’s personal lesson

## Session Metadata

- Date: 2026-11-27 (Asia/Almaty).
- Worktree: `/Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-conveyor-sheep-yard` (Herdr `wED`).
- Branch: `codex/conveyor-sheep-yard`; base `origin/main` at `59be3044b`; [PR #118](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/118).
- The main checkout's unrelated local work was not changed. The PR is not merged.

## Current State Summary

FranksConveyor now contains six intake sheep, two working timber gates and three iron quarantine cages with enlarged interaction areas. Healthy sheep wander, yield to flockmates, and can escape through open gates. Healthy delivery is deeper than the entrance, and the flock is secured only when the healthy pen gate is shut. Frank gives an owner-only lesson during the first inspection, then the same sheep and head angles become controllable again.

## Important Context

The existing group briefing remains required. The lesson is additional and starts after 4.5 seconds, separately for each party member. During it the server rejects verdicts, release, and changes to sheep head orientation; another player can still act. DialogueSpeech supplies the existing voice and subtitle view, EventFocusPlayer owns the two turns, and HintSignal supplies the private destination marker. Healthy sheep resume roaming after delivery; an escaped healthy sheep must be brought in again. See the [accepted yard requirements](../../docs/game-design/farm/sheep-inspection.md#правки-двора-franksconveyor--27-ноября-2026).

## Architecture Overview

The farm round owns the server-side roster, independent lesson deadlines, and cage occupancy. In-scene network prefab instances reuse the base sheep art, NetworkTransform, and DoorInteract. Yard locations remain authored in the FranksConveyor scene. The underlying shared player, dialogue and Necromancer prefab assets were not changed.

## Critical Files

- `Assets/Game/Scenes/FranksConveyor.unity` — scene references, both gates, and pasture and pen waypoints.
- `Assets/Game/Scripts/FranksConveyor/FarmSheepRound.Yard.cs` — roaming destinations and occupancy interlocks.
- `Assets/Game/Scripts/FranksConveyor/FarmSheepRound.Coaching.cs` — per-player lesson and focus timing.
- `Assets/Game/Editor/Tests/FarmSheepYardTests.cs` — authoring assertions and the solo networked yard regression.
- `Assets/Game/Scripts/FranksConveyor/FarmSheepNetworkProof.Yard.cs` — standalone host/client proof entry.

## Files Modified

Scene objects were migrated through FarmSheepYardSetup to shared sheep, gate and cage assets. FarmSheepRound and FarmSheepActor validate movement, ownership and cages. Comparable camera captures are in [the validation folder](../../docs/validation/sheep-yard).

## Decisions Made

Use five healthy sheep plus one anomaly, with three available quarantine slots. The lesson teaches the actual diagnosis, so the first anomalous sheep gets the quarantine version. The first verdict waits for the lesson so a quick keypress cannot skip it. Physically clearing the deeper zone, not touching the threshold, releases the rope.

## Assumptions Made

The six-sheep count, walking speed, depth and timing are starting values for playtesting, not final pacing. This change is scoped to the surface intake in FranksConveyor, not the lower conveyor or other farm scenes.

## Potential Gotchas

A healthy sheep only leaves through an open gate if it walks up to the opening; it does not teleport out. Returning to checkpoints restores delivered status, cage occupancy, lesson eligibility, and gate state. Avoid rerunning the old two-sheep setup on the authored scene. Respect the machine-wide two-Editor limit.

## Validation

Unity 6000.5.10f1: 107 focused tests passed, including server-authoritative healthy delivery, both open-gate escapes, quarantine interlock, pause, and camera return to the same sheep. A macOS host/client probe passed in batch and again with a rendered remote client. The macOS build predates the last pasture-traffic-only fix; the final yard tests used the current scene and scripts. A simultaneously rendered two-window probe timed out once; no full cooperative route through the farm was performed.

The initial runs found sheep colliding at the pasture gate. The nearest now approaches first and the sheep can step around flockmates. GitHub's PR embeds the matched yard screenshots and the actual separate-client view of Frank, the quarantine marker and the resumed inspection.

## Immediate Next Steps

1. Review PR #118 on the target branch and play the surface intake normally with a partner to tune pacing if needed.
2. After an authorized merge, verify integration in pushed main and remove the clean Herdr worktree and local branch. Do not remove the remote branch.

## Follow-up after the video review

Frank’s authored lesson mark is outside the eastern pasture fence. The existing yard gate prefab now has two solid mirrored leaves and FarmPushGate; ordinary doors are unchanged. A player pushing the front while walking opens both leaves away from them, and a soft closer returns both leaves after the swept space around them has been clear for 2.35 seconds. Player and sheep positions hold or reopen the gate while they occupy that space. Stronger motion opens the leaves farther. Checkpoints preserve the target swing angle.

Both actual no-key passages and the new location during Frank’s lesson were recorded in Unity. Matched edit-mode views are under docs/validation/sheep-yard and are embedded in PR #118. The earlier full yard demonstration still depicts the old single-leaf gates.

With the updated scene, 108/108 targeted Unity checks passed. A separate in-process Unity Netcode host/client test covers a remote push, holding the gate while a player occupies the opening, and the gradual automatic return on both peers. A fresh full standalone build was not made for the follow-up; the 16-second follow-up video was captured from the Unity Game view and shows a complete automatic return at each gate. The PR embeds the matched frames and the recorded return animation.
