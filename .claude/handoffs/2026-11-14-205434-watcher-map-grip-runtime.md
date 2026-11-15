# Handoff: Watcher map grip and 8 FPS revival

## Session Metadata

- Created: 2026-11-14
- Branch: codex/watcher-map-revive-runtime
- Base: origin/main at 11079df4
- Project: /Users/1nternetdirector/.herdr/worktrees/DarkFantasy/codex-watcher-map-revive-runtime

## Current State Summary

The same Watcher prefab used in Frank’s farm now binds map draw/stow and ally revival. The map is available on P in FranksConveyor. The latest requested correction was the two-handed grip; the shared profile is editable in Grip Workshop with contact, wrist angles and squeeze adjustments for each hand. Follow-up: print only on the reading side, and reveal the map UI 1.25 seconds after opening instead of 1.75; the 8 Hz rhythm and shared grip are preserved.

## Codebase Understanding

## Architecture Overview

PlayerMapView opens on the game's input path, takes the existing action lease and starts WatcherMapPose. The map view waits for the unfolded frame; closing returns input at once, and the carried item's renderers return when stowing completes. Damage or losing an arm/head aborts both. The original item remains owned and its light stays active. SkeletonWorld still owns the five-second revival and health transfer; the arm, reconstructing body and docking skull use the same 8 Hz presentation timeline.

## Critical Files

| File | Purpose |
|---|---|
| Assets/Game/Prefabs/FranksFarm_WatcherPlayer.prefab | Game player with both presentation components |
| Assets/Game/Art/Watcher/Map/FieldMapGrip.asset | Shared profile edited in the Workshop and read by the prefab |
| Assets/Game/Scenes/Tests/GripWorkshop.unity | Map pose preview and contact adjustment |
| Assets/Game/Scripts/Map/WatcherMapPose.cs | Folded prop and two-hand contact solve |
| Assets/Game/Scripts/Map/PlayerMapView.cs | Map open, close, action locks and interruptions |
| docs/game-design/player-map-runtime.md | Use, binding and known limitations |
| output/watcher-motion-rework/runtime/README.md | Recorded Unity runs, pose traces and video |

### Key Patterns Discovered

Use the existing carry IK helpers for wrists and leave locomotion and the camera running independently. The actual profile lives on an asset and survives Play Mode. Use Unity APIs for serialized scene and prefab edits, in an isolated Herdr worktree.

## Work Completed

### Tasks Finished

- [x] Bind actual map open/close in FranksConveyor and to the Watcher prefab.
- [x] Adjust both contacts and expose the map grip in Grip Workshop.
- [x] Sample the visual revival at 8 Hz without altering gameplay.
- [x] Record the prefab in Play Mode, the FranksConveyor map and ally revival.
- [x] Run 18 targeted EditMode tests, including the Play Mode map lifecycle and deterministic pose cadence.

## Decisions Made

| Decision | Rationale |
|---|---|
| P in FranksConveyor | M already controls the microphone during the chase |
| Block actions until the map closes | The map is a stationary reading action; restore control immediately at close |
| Render clips at 24 FPS, track poses at 8 Hz | Show intentional pose holds without lowering the game frame rate |

## Pending Work

## Immediate Next Steps

1. In Unity open Dark Fantasy → Items → Open Grip Workshop. Press Play and choose the two-handed map.
2. Edit the per-hand settings in Inspector, or drag the two contacts in Scene view while the map is fully open. Save the shared asset.
3. Play FranksConveyor and use P to compare the map with the level.

### Blockers/Open Questions

- Co-op rendering of map reading by remote players was outside this pass. The map floor textures are schematic until final art is available.

## Context for Resuming Agent

## Important Context

FranksConveyor and FranksFarm share the player prefab, but a physical map action needs a MapSession in the active level. Only FranksConveyor is configured with a gameplay floor plan. Grip Workshop uses the same pose/checker, with existing torch, lantern, candle and skull profiles preserved.

## Environment State

### Tools/Services Used

Unity 6000.5.10f1 in a dedicated Herdr checkout. The Play Mode probes are WatcherMapGripProbe.Run / RunFarm and RevivePoseProbe.RunCapture. Test filter: PlayerMapIntegrationTests, PlayerMapTests, SkeletonRevivePoseTests. Verify report before extending test claims.
