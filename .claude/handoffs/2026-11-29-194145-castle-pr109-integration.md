# Handoff: Castle tutorial PR #109 integration

## Session Metadata

- Created on 2026-11-29.
- Branch: `codex/castle-tutorial-controls` in Herdr workspace `wE5`.
- **Continues from**: [Castle tutorial route lighting](2026-11-25-170856-castle-route-lighting.md).

## Current State Summary

Draft PR #109 was synchronized with `main` through `fb7e02740`. The established tutorial is the review scope. The follow-up makes authored castle text English and raises all eight beam openings to 1.4025 m. The edge strip remains a visual guide.

## Codebase Understanding

## Architecture Overview

NGO keeps the player object alive across scene transitions. A new `CastleTutorialController` spawns when PortalFloor reloads. The local CastlePlayerKit uses that controller to recognize a new entry. The castle server owns jump progress, rewards and retry decisions, and sends the retry pose to the owner.

## Critical Files

| File | Purpose |
| --- | --- |
| Assets/Game/Scripts/Castle/CastlePlayerKit.cs | Captures the OS cursor for each castle entry once window focus and gameplay allow it. |
| Assets/Game/Scripts/Castle/CastleTutorialController.cs | Chooses the retry point and publishes tutorial rewards. |
| Assets/Game/Scripts/Castle/CastleDimensions.cs | Sizes the opening between the shared player's crouched and standing heights. |
| Assets/Game/Resources/Castle/Locales/en.json | English castle copy with stable keys and numbered format arguments. |
| Assets/Game/Resources/Castle/Locales/en-hall.json | English hall dialogue keyed by the existing node and choice IDs. |
| Assets/Game/Scenes/Game/PortalFloor.unity | Playable scene and its four crouch stations. |
| Assets/Game/Scenes/Tests/CastleTutorialLab.unity | Test scene and its four crouch stations. |
| Assets/Game/Editor/Tests/CastleNetworkTests.cs | Exercises server authority and replication through a local host and a client NetworkManager. |

## Work Completed

- Integrated the two fetched `main` updates without conflicts. The feature work stays in its existing Herdr checkout.
- Scoped automatic cursor capture to the active castle controller. The same owner can return from another scene and regain mouse look.
- Expanded the existing network test to check both copies of the remote player, the practice start and moat run-up, and a second fall after the reward.
- The first post-integration suite passed 122 of 123 tests. All eight network tests passed, including late join. The solo walkthrough stopped at the low beam.
- Updated the eight saved openings from 1.1050 m to 1.2835 m and moved each edge marker and its world text with the beam. Unity serialized the changes using the current shared player measurements. The saved lab regression test checks all four corridors. The PortalFloor scene was checked with a live player and matched captures.
- The focused game probe measured a 1.105 m crouched capsule and identified Beam Edge Mark in the collision callbacks. The character moved beyond the beam after the strip collider was disabled. Removed the strip collider in both scenes and in the builders.
- A live run loaded Lobby, PortalFloor, Maze and PortalFloor. The same network player and kit survived both scene transitions and captured the released cursor again when the castle regained focus.
- Updated the full walkthrough to hold Ctrl before entering the passage and to wait for the guard's gaze before crossing. The crossing relies on the real sneak checks and detections.
- Unity's C# compiler accepted both changed assemblies. The GitHub PR HTML references all ten existing comparison images. All ten images downloaded from GitHub LFS into an empty cache and decoded as PNG or JPEG.

- Final Unity 6000.5.10f1 run passed all 124 castle tests. It covered the complete solo route, upright exposure to the guard, the four saved lab beams, late join, and recovery on the remote player's owner copy. The network fixture now waits for Play Mode and for the host player before using it.

- Moved castle hints, raven lines, hall dialogue, shop copy, and other tutorial text into English resources. Both saved castle scenes contain English previews. The shop and shared equipment UI use the English reading effect descriptions in the equipment assets.
- Raised the underside by 0.119 m in all eight saved passages and updated the builder to match. Moved the hint and visual marker with the collision boundary. The player still needs to use Ctrl to cross.
- The follow-up run passed all 128 castle tests in Unity 6000.5.10f1. The real-input walkthrough loaded with Russian selected in the saved menu preference, checked English UI, approached the beam while standing, and crossed crouched.
- Captured the two beam heights and the English raven subtitle in PortalFloor. A live QA harness opened the production orb UI under the Russian menu preference and checked all active labels, including the reading bonus. The lab walkthrough covers the ordinary orb entrance.

## Pending Work

## Immediate Next Steps

1. Verify torch ignition and fade on separate clients if the review reaches a multiplayer playtest.
2. After an authorized merge, fetch the target, confirm the branch work was integrated, and check workspace use and local files before Herdr cleanup.

## Important Context

- The network regression fixture tests replicated poses using controlled teleports and minimal player prefabs. The solo walkthrough exercises real virtual input and body physics. A two-client playthrough of the rendered level is a separate check.
- CastleTutorialLab and PortalFloor use the shared route torch prefab. The preceding handoff records their reviewed lighting and material settings.
- The user's primary checkout has unrelated local changes. Make PR edits in its existing Herdr worktree.

## Environment State

- Unity 6000.5.10f1. Count all machine-wide Unity Editors before launching another. The first batch run was stopped when a parallel editor launch filled the available slot. The later tests and live probes used the existing Herdr worktree.
- Herdr workspace `wE5` remains available while the PR is open. Preserve its local artifacts until closeout checks can run.

## Related Resources

- [Draft PR #109](https://github.com/CrazyFatBoi2005/DarkFantasy/pull/109)
- [Castle tutorial runtime](../../docs/game-design/castle-tutorial-runtime.md)
